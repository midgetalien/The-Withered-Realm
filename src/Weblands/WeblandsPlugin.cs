
using System;
using System.IO;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using Jotunn.Managers;
using UnityEngine;
using Weblands.Core;
using Weblands.Features;

namespace Weblands
{
    [BepInPlugin(PluginGUID, PluginName, PluginVersion)]
    [BepInDependency("com.jotunn.jotunn")]
    public class WeblandsPlugin : BaseUnityPlugin
    {
        public const string PluginGUID = "weblands.core";
        public const string PluginName = "Weblands";
        public const string PluginVersion = "0.2.12";

        internal static AssetBundle WeblandsAssets;

        private void Awake()
        {
            Logger.LogInfo("Weblands is loading...");

            ApplyHarmonyPatches();

            // Without the bundle the prefabs still register, with their
            // vanilla looks, so saved Duskwood objects are never deleted.
            if (!LoadAssetBundle())
            {
                Logger.LogError("Weblands asset loading failed.");
            }

            PrefabManager.OnVanillaPrefabsAvailable += RegisterItems;

            // After the Duskwood subscription on purpose, and never skipped: the registry runs even when the
            // bundle is missing, so Duskwood and the registry's prefab names (save keys) still register.
            StartRegistry();

            if (WeblandsAssets != null)
                Logger.LogInfo("Weblands loaded successfully.");
            else
                Logger.LogWarning("Weblands loaded without its asset bundle; Duskwood keeps the vanilla looks.");
        }

        private void RegisterItems()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= RegisterItems;

            Logger.LogInfo("Registering Weblands items...");

            DuskwoodItems.Register(WeblandsAssets, Logger);
            DuskwoodTrees.Register(WeblandsAssets, Logger);
        }

        // Registry features (see Core/README.md). Duskwood stays on its own path above until its migration.
        private void StartRegistry()
        {
            try
            {
                WeblandsRegistry.Init(this, WeblandsAssets, Logger);
                // Features are added here, in a fixed order, e.g.:
                // WeblandsRegistry.AddFeature(new GloamOreFeature());
                WeblandsRegistry.AddFeature(new Features.RootTrollFeature());
                WeblandsRegistry.AddFeature(new WidowberryFeature());
                WeblandsRegistry.AddFeature(new GloamOreFeature());
            }
            catch (Exception exception)
            {
                Logger.LogError($"Weblands registry start failed: {exception}");
            }
        }

        // Weblands' Harmony instance. Patches only the listed classes, never the whole assembly.
        // Runs with or without the bundle: a dedicated server needs the headless pick guard either way.
        private void ApplyHarmonyPatches()
        {
            try
            {
                Harmony harmony = new Harmony(PluginGUID);
                harmony.PatchAll(typeof(Weblands.Patches.Pickable_RPC_Pick_HeadlessPatch));
            }
            catch (Exception exception)
            {
                Logger.LogError($"Weblands Harmony patches failed: {exception}");
            }
        }

        private bool LoadAssetBundle()
        {
            try
            {
                Assembly assembly = Assembly.GetExecutingAssembly();

                string resourceName = Array.Find(
                    assembly.GetManifestResourceNames(),
                    name => name.EndsWith(
                        ".weblands_assets",
                        StringComparison.OrdinalIgnoreCase));

                if (resourceName == null)
                {
                    Logger.LogError(
                        "Embedded Weblands AssetBundle not found.");
                    return false;
                }

                using (Stream stream =
                    assembly.GetManifestResourceStream(resourceName))
                {
                    using (MemoryStream memory = new MemoryStream())
                    {
                        stream.CopyTo(memory);

                        WeblandsAssets =
                            AssetBundle.LoadFromMemory(memory.ToArray());
                    }
                }

                if (WeblandsAssets == null)
                {
                    Logger.LogError(
                        "Unity could not load the Weblands AssetBundle.");
                    return false;
                }

                Logger.LogInfo(
                    "Weblands AssetBundle loaded successfully.");

                string[] assets = WeblandsAssets.GetAllAssetNames();

                Logger.LogInfo(
                    $"Weblands AssetBundle contains {assets.Length} assets.");

                foreach (string asset in assets)
                {
                    Logger.LogInfo($"Weblands asset: {asset}");
                }

                return true;
            }
            catch (Exception exception)
            {
                Logger.LogError(
                    $"AssetBundle loading exception: {exception}");

                return false;
            }
        }
    }
}
