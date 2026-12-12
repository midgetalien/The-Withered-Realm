using System;
using System.Collections.Generic;
using BepInEx.Logging;
using UnityEngine;

namespace Weblands.Core
{
    internal enum RegistryStage
    {
        NotStarted,
        Identity,
        Visuals,
        Done
    }

    // What a feature gets in RegisterIdentity and ApplyVisuals. One per session.
    // Methods throw on failure; the registry catches per feature and stage, so a throw only stops that stage.
    internal sealed class RegistryContext
    {
        private readonly IRegistryBackend _backend;
        private readonly Dictionary<string, GameObject> _clones = new Dictionary<string, GameObject>(StringComparer.Ordinal);
        private readonly HashSet<string> _conversionKeys = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<string[]> _pendingConversions = new List<string[]>();

        internal RegistryContext(AssetBundle bundle, ManualLogSource log, IRegistryBackend backend)
        {
            if (log == null) throw new ArgumentNullException("log");
            if (backend == null) throw new ArgumentNullException("backend");
            Bundle = bundle;
            Log = log;
            _backend = backend;
        }

        // May be null if the bundle failed to load: identity must still work without it.
        internal AssetBundle Bundle { get; }

        internal ManualLogSource Log { get; }

        // Which stage is running; set by WeblandsRegistry.
        internal RegistryStage Stage { get; set; }

        // Null-safe: returns null (and logs a warning) if the bundle is missing or the asset is not in it.
        internal T LoadAsset<T>(string path) where T : UnityEngine.Object
        {
            if (!Bundle)
            {
                Log.LogWarning("Weblands registry: no asset bundle loaded, cannot load '" + path + "'.");
                return null;
            }
            try
            {
                T asset = Bundle.LoadAsset<T>(path);
                if (asset) return asset;
                Log.LogWarning("Weblands registry: asset '" + path + "' (" + typeof(T).Name + ") is not in the bundle.");
            }
            catch (Exception ex)
            {
                Log.LogWarning("Weblands registry: loading asset '" + path + "' failed: " + ex.Message);
            }
            return null;
        }

        // Donor lookup (vanilla or already registered). Throws if missing.
        internal GameObject GetVanilla(string prefabName)
        {
            if (string.IsNullOrEmpty(prefabName)) throw new ArgumentException("Donor prefab name is empty.");
            return Require(prefabName);
        }

        // For a prefab this feature depends on (Duskwood_Weblands, a vanilla donor, another feature's clone).
        // Looks it up by name, so nothing relies on handler order. A missing prefab logs an explicit ERROR and
        // throws, so only the calling feature's stage stops, loudly.
        internal GameObject Require(string prefabName)
        {
            GameObject prefab = Get(prefabName);
            if (prefab) return prefab;
            string message = "Required prefab '" + prefabName + "' not found. Check the name against the game version, "
                + "and that whatever registers it has run.";
            Log.LogError("Weblands registry: " + message);
            throw new InvalidOperationException(message);
        }

        // Any registered prefab, ours included (Duskwood_Weblands too). Null if missing; use Require for a dependency.
        // Null if missing.
        internal GameObject Get(string prefabName)
        {
            if (string.IsNullOrEmpty(prefabName)) return null;
            GameObject prefab;
            if (_clones.TryGetValue(prefabName, out prefab) && prefab) return prefab;
            prefab = _backend.FindPrefab(prefabName);
            return prefab ? prefab : null;
        }

        // Identity-first item clone: renamed, m_name/m_description set to the tokens (used verbatim, so pass
        // "$item_<thing>_weblands"), m_dropPrefab set to the clone, registered in ObjectDB + ZNetScene, no recipe.
        // Calling it again with the same name returns the existing clone.
        internal GameObject CloneItem(string newName, string donor, string nameToken, string descToken)
        {
            GameObject existing = Existing(newName, "CloneItem");
            if (existing)
            {
                if (!existing.GetComponent<ItemDrop>())
                    throw new InvalidOperationException("'" + newName + "' already exists and is not an item.");
                return existing;
            }

            GameObject donorPrefab = GetVanilla(donor);
            if (!donorPrefab.GetComponent<ItemDrop>())
                throw new InvalidOperationException("Donor '" + donor + "' has no ItemDrop; CloneItem needs an item donor.");

            GameObject clone = _backend.CloneItem(newName, donor, prefab =>
            {
                ItemDrop drop = prefab.GetComponent<ItemDrop>();
                drop.m_itemData.m_shared.m_name = nameToken;
                drop.m_itemData.m_shared.m_description = descToken;
                // [NonSerialized]: null on a fresh clone. Without it a dropped stack cannot be rebuilt from the item.
                drop.m_itemData.m_dropPrefab = prefab;
            });

            _clones[newName] = clone;
            Log.LogInfo("Weblands registry: item " + newName + " cloned from " + donor + " (" + nameToken + ").");
            return clone;
        }

        // Identity-first world prefab clone (rock, bush, ragdoll ...), registered in ZNetScene. Idempotent by name.
        internal GameObject ClonePrefab(string newName, string donor)
        {
            GameObject existing = Existing(newName, "ClonePrefab");
            if (existing) return existing;

            GameObject donorPrefab = GetVanilla(donor);
            if (!donorPrefab.GetComponent<ZNetView>())
                Log.LogWarning("Weblands registry: donor '" + donor + "' has no ZNetView; '" + newName + "' will not be saved in worlds.");

            GameObject clone = _backend.ClonePrefab(newName, donor, null);
            _clones[newName] = clone;
            Log.LogInfo("Weblands registry: prefab " + newName + " cloned from " + donor + ".");
            return clone;
        }

        // Identity-first creature clone: keeps the donor's AI, animator, ragdoll reference and Character.m_name.
        // Set Character.m_name to "$enemy_<thing>_weblands" yourself in RegisterIdentity. NO spawn config:
        // spawns live in YAML only. Idempotent by name.
        internal GameObject CloneCreature(string newName, string donor)
        {
            GameObject existing = Existing(newName, "CloneCreature");
            if (existing)
            {
                if (!existing.GetComponent<Character>())
                    throw new InvalidOperationException("'" + newName + "' already exists and is not a creature.");
                return existing;
            }

            GameObject donorPrefab = GetVanilla(donor);
            if (!donorPrefab.GetComponent<Character>())
                throw new InvalidOperationException("Donor '" + donor + "' has no Character; CloneCreature needs a creature donor.");

            GameObject clone = _backend.ClonePrefab(newName, donor, null);
            _clones[newName] = clone;
            Log.LogInfo("Weblands registry: creature " + newName + " cloned from " + donor + ".");
            return clone;
        }

        // De-duplicated. Applied after every feature's identity stage (so features may add conversions in any order),
        // and only if the station and both items exist: a null Smelter.m_from would match every item.
        internal void AddSmelterConversion(string stationPrefab, string fromItem, string toItem)
        {
            if (string.IsNullOrEmpty(stationPrefab) || string.IsNullOrEmpty(fromItem) || string.IsNullOrEmpty(toItem))
                throw new ArgumentException("AddSmelterConversion needs a station, a from item and a to item.");

            if (!_conversionKeys.Add(stationPrefab + "|" + fromItem + "|" + toItem)) return;
            _pendingConversions.Add(new[] { stationPrefab, fromItem, toItem });
            if (Stage == RegistryStage.Done) FlushConversions();
        }

        // Keys without '$' (a leading '$' is stripped with a warning). Language starts with a capital: "English".
        internal void AddTranslations(string language, IDictionary<string, string> tokens)
        {
            if (string.IsNullOrEmpty(language)) throw new ArgumentException("Language is empty.");
            if (tokens == null) throw new ArgumentNullException("tokens");

            Dictionary<string, string> clean = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> pair in tokens)
            {
                if (string.IsNullOrEmpty(pair.Key)) continue;
                string key = pair.Key;
                if (key[0] == '$')
                {
                    Log.LogWarning("Weblands registry: translation key '" + key + "' starts with '$'; keys are written without it.");
                    key = key.TrimStart('$');
                }
                clean[key] = pair.Value;
            }
            _backend.AddTranslations(language, clean);
        }

        internal void SetIcon(GameObject item, Sprite icon)
        {
            if (!item) throw new ArgumentNullException("item");
            ItemDrop drop = item.GetComponent<ItemDrop>();
            if (!drop) throw new InvalidOperationException("'" + item.name + "' has no ItemDrop; SetIcon needs an item.");
            if (!icon)
            {
                Log.LogWarning("Weblands registry: no icon for " + item.name + "; it keeps the donor icon.");
                return;
            }
            drop.m_itemData.m_shared.m_icons = new[] { icon };
        }

        // Applies queued smelter conversions whose station and items exist. Called by WeblandsRegistry.
        internal void FlushConversions()
        {
            if (_pendingConversions.Count == 0) return;
            string[][] pending = _pendingConversions.ToArray();
            _pendingConversions.Clear();

            foreach (string[] c in pending)
            {
                string label = c[1] + " -> " + c[2] + " in " + c[0];
                try
                {
                    GameObject station = Get(c[0]);
                    GameObject from = Get(c[1]);
                    GameObject to = Get(c[2]);
                    if (!station || !station.GetComponent<Smelter>())
                        Log.LogError("Weblands registry: conversion " + label + " skipped: station '" + c[0] + "' not found or has no Smelter.");
                    else if (!from || !from.GetComponent<ItemDrop>() || !to || !to.GetComponent<ItemDrop>())
                        Log.LogError("Weblands registry: conversion " + label + " skipped: an item is missing (a conversion with a missing item would accept every item).");
                    else if (_backend.AddSmelterConversion(c[0], c[1], c[2]))
                        Log.LogInfo("Weblands registry: conversion " + label + " added.");
                    else
                        Log.LogWarning("Weblands registry: conversion " + label + " was refused by the backend (see above).");
                }
                catch (Exception ex)
                {
                    Log.LogError("Weblands registry: conversion " + label + " failed: " + ex);
                }
            }
        }

        // Validates a new name and returns the clone if this session already made (or registered) it.
        private GameObject Existing(string newName, string caller)
        {
            if (string.IsNullOrEmpty(newName)) throw new ArgumentException(caller + ": the new prefab name is empty.");
            if (newName.IndexOf(' ') >= 0 || newName.IndexOf('(') >= 0)
                throw new ArgumentException(caller + ": '" + newName + "' contains a space or '('; prefab names must not.");

            GameObject clone;
            if (_clones.TryGetValue(newName, out clone) && clone) return clone;

            if (Stage != RegistryStage.Identity)
                Log.LogWarning("Weblands registry: " + caller + "(" + newName + ") called outside the identity stage; clone in RegisterIdentity.");
            if (!newName.EndsWith("_Weblands", StringComparison.Ordinal))
                Log.LogWarning("Weblands registry: '" + newName + "' does not end in _Weblands.");
            if (!WeblandsIds.IsKnown(newName))
                Log.LogWarning("Weblands registry: '" + newName + "' is not listed in WeblandsIds; add it (the list is append-only).");

            clone = _backend.FindRegistered(newName);
            if (clone)
            {
                Log.LogInfo("Weblands registry: " + newName + " is already registered; reusing it.");
                _clones[newName] = clone;
                return clone;
            }
            return null;
        }
    }
}
