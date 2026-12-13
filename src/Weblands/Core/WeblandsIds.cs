using System;
using System.Collections.Generic;
using System.Reflection;

namespace Weblands.Core
{
    // Every prefab name Weblands registers. These names are SAVE KEYS: a world stores each placed object
    // and each inventory item by its prefab name, and a server that cannot resolve a saved name deletes
    // that object for good (ZNetScene.CreateObjectsSorted).
    //
    // APPEND-ONLY. Never rename, remove or reuse an entry. New prefabs are named "<Name>_Weblands",
    // with no spaces and no '('. Add one const per prefab, grouped under a comment naming the feature.
    internal static class WeblandsIds
    {
        // Duskwood (0.2.x). Still registered by DuskwoodItems/DuskwoodTrees, not by the registry.
        internal const string Duskwood = "Duskwood_Weblands";
        internal const string TreeDuskwood = "TreeDuskwood_Weblands";
        internal const string LogDuskwood = "LogDuskwood_Weblands";
        internal const string LogDuskwoodShort = "LogDuskwoodShort_Weblands";
        internal const string StumpDuskwood = "StumpDuskwood_Weblands";

        // Features append below this line.

        // Root Troll (#1, Phase 4a): RootTrollFeature.
        internal const string RootTroll = "RootTroll_Weblands";
        internal const string RootTrollRagdoll = "RootTroll_ragdoll_Weblands";
        internal const string TrophyRootTroll = "TrophyRootTroll_Weblands";
        // Widowberries (#3, Features/WidowberryFeature.cs).
        internal const string Widowberries = "Widowberries_Weblands";
        internal const string WidowberryBush = "WidowberryBush_Weblands";

        // Gloam Ore (#2).
        internal const string GloamOre = "GloamOre_Weblands";
        internal const string GloamsteelIngot = "GloamsteelIngot_Weblands";
        internal const string GloamOreVein = "GloamOreVein_Weblands";

        private static HashSet<string> _all;

        // Every const string declared above, read once by reflection (so a new name needs one line, not two).
        internal static ICollection<string> All
        {
            get
            {
                if (_all == null)
                {
                    HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
                    foreach (FieldInfo field in typeof(WeblandsIds).GetFields(
                        BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
                    {
                        if (field.IsLiteral && field.FieldType == typeof(string))
                            names.Add((string)field.GetRawConstantValue());
                    }
                    _all = names;
                }
                return _all;
            }
        }

        internal static bool IsKnown(string prefabName)
        {
            return prefabName != null && All.Contains(prefabName);
        }
    }
}
