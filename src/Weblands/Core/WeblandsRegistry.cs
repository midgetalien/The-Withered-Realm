using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Logging;
using UnityEngine;

namespace Weblands.Core
{
    // Runs every feature in two stages, once per session, when vanilla prefabs can be cloned:
    //   1. every feature's RegisterIdentity, each in its own try/catch; then queued smelter conversions;
    //   2. every feature's ApplyVisuals (only for features whose identity succeeded), each in its own try/catch.
    // A failed visuals stage logs ERROR and leaves the donor look: the prefab still exists, so saves are never deleted.
    internal static class WeblandsRegistry
    {
        private static readonly List<IWeblandsFeature> Features = new List<IWeblandsFeature>();
        private static RegistryContext _context;
        private static bool _ran;

        // Call once from WeblandsPlugin.Awake. bundle may be null (the bundle failed to load).
        // Hooks the backend so RunAll runs on the first "vanilla prefabs available" event.
        internal static void Init(BaseUnityPlugin plugin, AssetBundle bundle, ManualLogSource log)
        {
            if (plugin == null) throw new ArgumentNullException("plugin");
            if (log == null) throw new ArgumentNullException("log");
            if (_context != null)
            {
                log.LogWarning("Weblands registry: Init called twice; ignored.");
                return;
            }

            IRegistryBackend backend = new JotunnBackend();
            _context = new RegistryContext(bundle, log, backend);
            backend.HookVanillaPrefabsAvailable(RunAll);

            BepInPlugin metadata = MetadataHelper.GetMetadata(plugin);
            log.LogInfo("Weblands registry: initialised for " + (metadata != null ? metadata.GUID : plugin.name)
                + (bundle ? "" : " (no asset bundle: identity only, visuals will keep donor looks)") + ".");
        }

        // Call from WeblandsPlugin.Awake, after Init or before it, but before the main menu loads.
        internal static void AddFeature(IWeblandsFeature feature)
        {
            if (feature == null) throw new ArgumentNullException("feature");
            if (Features.Contains(feature)) return;
            if (_ran && _context != null)
                _context.Log.LogWarning("Weblands registry: feature " + NameOf(feature) + " added after the run; it will not run this session.");
            Features.Add(feature);
        }

        // Called by the backend hook. Runs once per session; later calls do nothing (every clone is also idempotent by name).
        internal static void RunAll()
        {
            if (_context == null) throw new InvalidOperationException("WeblandsRegistry.Init was not called.");
            if (_ran) return;
            _ran = true;

            RegistryContext ctx = _context;
            ManualLogSource log = ctx.Log;
            List<IWeblandsFeature> identityOk = new List<IWeblandsFeature>();
            List<string> failed = new List<string>();
            int visualsOk = 0;

            ctx.Stage = RegistryStage.Identity;
            foreach (IWeblandsFeature feature in Features)
            {
                try
                {
                    feature.RegisterIdentity(ctx);
                    identityOk.Add(feature);
                }
                catch (Exception ex)
                {
                    failed.Add(NameOf(feature) + " identity");
                    log.LogError("Weblands registry: " + NameOf(feature) + " identity stage FAILED (its visuals are skipped): " + ex);
                }
            }
            ctx.FlushConversions();

            ctx.Stage = RegistryStage.Visuals;
            foreach (IWeblandsFeature feature in identityOk)
            {
                try
                {
                    feature.ApplyVisuals(ctx);
                    visualsOk++;
                }
                catch (Exception ex)
                {
                    failed.Add(NameOf(feature) + " visuals");
                    log.LogError("Weblands registry: " + NameOf(feature) + " visuals stage FAILED; its prefabs stay registered with the donor look: " + ex);
                }
            }

            ctx.Stage = RegistryStage.Done;
            ctx.FlushConversions();

            string summary = "Weblands registry: " + Features.Count + " features, " + identityOk.Count + " identity OK, "
                + visualsOk + " visuals OK, " + failed.Count + " failed";
            if (failed.Count == 0) log.LogInfo(summary);
            else log.LogWarning(summary + " (" + string.Join(", ", failed.ToArray()) + ")");
        }

        private static string NameOf(IWeblandsFeature feature)
        {
            try
            {
                string name = feature.Name;
                return string.IsNullOrEmpty(name) ? feature.GetType().Name : name;
            }
            catch
            {
                return feature.GetType().Name;
            }
        }
    }
}
