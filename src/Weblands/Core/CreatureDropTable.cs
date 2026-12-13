using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace Weblands.Core
{
    // Fixed drop amounts per star for Weblands creatures: (creature prefab, item prefab) -> the amount dropped at level 1, 2, 3...
    // (the game counts levels from 1, so 0 stars = level 1).
    //
    // CharacterDrop can only multiply an amount by 2^(level-1) (m_levelMultiplier), never give one amount per level. So a creature
    // registers its drop entry at the 0-star amount with m_levelMultiplier OFF, and a row here sets the amount for the higher
    // levels: a postfix on CharacterDrop.GenerateDropList replaces the amount of an entry whose prefab is the row's item, for a
    // creature whose prefab is the row's creature. Only the amount changes; the chance, the other entries and every creature without
    // a row are left as the game made them. A later Weblands creature adds a row in its own RegisterIdentity.
    //
    // Drops are generated where the creature is owned (CharacterDrop.OnDeath) and where its ragdoll saves its loot list, which can be
    // a dedicated server, so the table is filled in code on every machine, never from config.
    internal static class CreatureDropTable
    {
        private static readonly Dictionary<string, Dictionary<string, int[]>> Rows =
            new Dictionary<string, Dictionary<string, int[]>>(StringComparer.Ordinal);

        private static Harmony _harmony;
        private static ManualLogSource _log;

        // A level above the last row keeps the last amount (a spawn with a higher maxLevel, or a console spawn).
        internal static void Register(ManualLogSource log, string creaturePrefab, string itemPrefab, params int[] amountsByLevel)
        {
            if (string.IsNullOrEmpty(creaturePrefab) || string.IsNullOrEmpty(itemPrefab) || amountsByLevel == null || amountsByLevel.Length == 0)
                throw new ArgumentException("CreatureDropTable.Register needs a creature, an item and at least one amount.");
            _log = log;
            if (!Rows.TryGetValue(creaturePrefab, out Dictionary<string, int[]> items))
                Rows[creaturePrefab] = items = new Dictionary<string, int[]>(StringComparer.Ordinal);
            items[itemPrefab] = (int[])amountsByLevel.Clone();

            log.LogInfo($"Weblands registry: drop table {creaturePrefab}: {itemPrefab} {string.Join(" / ", amountsByLevel)} at " +
                        string.Join(" / ", Enumerable.Range(0, amountsByLevel.Length)) + " stars, fixed (no doubling).");
            if (_harmony != null) return;
            _harmony = new Harmony("weblands.core.creaturedroptable");
            _harmony.Patch(AccessTools.Method(typeof(CharacterDrop), nameof(CharacterDrop.GenerateDropList)),
                postfix: new HarmonyMethod(typeof(CreatureDropTable), nameof(GenerateDropListPostfix)));
        }

        internal static int AmountFor(int[] amountsByLevel, int level) =>
            amountsByLevel[Math.Max(0, Math.Min(level - 1, amountsByLevel.Length - 1))];

        // "RootTroll_Weblands(Clone)" -> "RootTroll_Weblands".
        private static string PrefabName(GameObject go)
        {
            string n = go != null ? go.name : "";
            int paren = n.IndexOf('(');
            return paren > 0 ? n.Substring(0, paren) : n;
        }

        private static void GenerateDropListPostfix(CharacterDrop __instance, ref List<KeyValuePair<GameObject, int>> __result)
        {
            try
            {
                if (__instance == null || __result == null) return;
                if (!Rows.TryGetValue(PrefabName(__instance.gameObject), out Dictionary<string, int[]> items)) return;
                // The game's own m_character is private; the Character sits on the same object (the game reads it the same way).
                Character character = __instance.GetComponent<Character>();
                if (character == null) return;
                int level = character.GetLevel();
                for (int i = 0; i < __result.Count; i++)
                {
                    GameObject item = __result[i].Key;
                    if (item != null && items.TryGetValue(item.name, out int[] amounts))
                        __result[i] = new KeyValuePair<GameObject, int>(item, AmountFor(amounts, level));
                }
            }
            catch (Exception e) { _log?.LogError("Weblands registry: drop table failed, the registered amounts are kept: " + e.Message); }
        }
    }
}
