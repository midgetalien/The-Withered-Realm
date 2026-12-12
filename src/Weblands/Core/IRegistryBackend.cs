using System;
using System.Collections.Generic;
using UnityEngine;

namespace Weblands.Core
{
    // The seam between the registry and the modding framework. Today: JotunnBackend (Jotunn 2.30.3).
    // A possible Harmony-only backend (see issue #22) could replace it; feature code and the public API would not change.
    // Implementations throw on failure (with a message saying what failed) and never return a half-registered clone.
    internal interface IRegistryBackend
    {
        // Calls run once, the first time vanilla prefabs can be cloned (main menu), then unhooks itself.
        void HookVanillaPrefabsAvailable(Action run);

        // Any prefab by name (custom first, then vanilla); null if none.
        GameObject FindPrefab(string name);

        // A prefab already registered as custom by the backend under this name; null if none.
        GameObject FindRegistered(string name);

        // Clones an item, lets configure set identity fields, then registers it (ObjectDB + ZNetScene). No recipe.
        GameObject CloneItem(string newName, string donor, Action<GameObject> configure);

        // Clones a networked world prefab (or a creature), lets configure run, then registers it in ZNetScene.
        GameObject ClonePrefab(string newName, string donor, Action<GameObject> configure);

        // Both items and the station are known to exist when this is called.
        bool AddSmelterConversion(string station, string fromItem, string toItem);

        void AddTranslations(string language, Dictionary<string, string> tokens);
    }
}
