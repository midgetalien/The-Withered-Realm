using System;
using System.Collections.Generic;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace Weblands.Core
{
    // The ONLY file in Core that calls Jotunn. Behaviour matches what WeblandsPlugin/Duskwood do today:
    // clones are made from PrefabManager.OnVanillaPrefabsAvailable (unsubscribed on the first call),
    // items through CustomItem + ItemManager.AddItem, world prefabs through CreateClonedPrefab + AddPrefab.
    // Creatures are plain CustomPrefabs: no CustomCreature (it overwrites Character.m_name) and no
    // CreatureConfig spawns (EWD replaces Jotunn's spawn lists; placement lives in YAML only).
    internal sealed class JotunnBackend : IRegistryBackend
    {
        private Action _run;

        public void HookVanillaPrefabsAvailable(Action run)
        {
            _run = run;
            PrefabManager.OnVanillaPrefabsAvailable += OnVanillaPrefabsAvailable;
        }

        // The event fires on every main-menu start; like WeblandsPlugin.RegisterItems, run once per session.
        // Jotunn keeps its custom prefabs (and re-injects them into ObjectDB/ZNetScene) for the whole session.
        private void OnVanillaPrefabsAvailable()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= OnVanillaPrefabsAvailable;
            Action run = _run;
            _run = null;
            if (run != null) run();
        }

        public GameObject FindPrefab(string name)
        {
            GameObject prefab = PrefabManager.Instance.GetPrefab(name);
            return prefab ? prefab : null;
        }

        public GameObject FindRegistered(string name)
        {
            return CustomPrefab.IsCustomPrefab(name) ? FindPrefab(name) : null;
        }

        public GameObject CloneItem(string newName, string donor, Action<GameObject> configure)
        {
            // No ItemConfig: no recipe, and Jotunn does not touch m_name/m_description.
            CustomItem item = new CustomItem(newName, donor);
            if (!item.ItemPrefab)
                throw new InvalidOperationException(
                    "Jotunn could not clone item '" + donor + "' as '" + newName + "' (see the Jotunn warning above).");

            if (configure != null) configure(item.ItemPrefab);

            if (!ItemManager.Instance.AddItem(item))
                throw new InvalidOperationException(
                    "Jotunn refused to register item '" + newName + "' (see the Jotunn warning above).");

            return item.ItemPrefab;
        }

        public GameObject ClonePrefab(string newName, string donor, Action<GameObject> configure)
        {
            GameObject clone = PrefabManager.Instance.CreateClonedPrefab(newName, donor);
            if (!clone)
                throw new InvalidOperationException(
                    "Jotunn could not clone '" + donor + "' as '" + newName + "' (see the Jotunn warning above).");

            if (configure != null) configure(clone);

            PrefabManager.Instance.AddPrefab(new CustomPrefab(clone, false));
            if (!CustomPrefab.IsCustomPrefab(newName))
                throw new InvalidOperationException(
                    "Jotunn refused to register prefab '" + newName + "' (see the Jotunn warning above).");

            return clone;
        }

        public bool AddSmelterConversion(string station, string fromItem, string toItem)
        {
            return ItemManager.Instance.AddItemConversion(new CustomItemConversion(new SmelterConversionConfig
            {
                Station = station,
                FromItem = fromItem,
                ToItem = toItem
            }));
        }

        public void AddTranslations(string language, Dictionary<string, string> tokens)
        {
            LocalizationManager.Instance.GetLocalization().AddTranslation(language, tokens);
        }
    }
}
