using System;
using System.Collections.Generic;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using Weblands.Core;

namespace Weblands.Features
{
    // Root Troll star colours as a _Color multiply (see RootTrollFeature.StarColorFactors for why not the shader's hue/saturation/value).
    //
    // LevelEffects.SetupLevelVisualization(level), for level 2+, puts a per-level COPY of material slot 0 on m_mainRender (created once
    // and cached in a static dictionary keyed by prefab name + level, then reused). Our postfix sets that copy's _Color to
    // base x factor(level). The copy is shared by every Root Troll of that level, so setting it again is harmless (same value).
    // The base material is never changed: if LevelEffects returned early (no setup for that level), slot 0 is still the base and is skipped.
    //
    // The ragdoll has no LevelEffects: Ragdoll.Awake gives m_mainModel its own material instance and reads the level from the ZDO;
    // the owner calls Ragdoll.Setup(..., level) after Awake. Both get a postfix that sets the same _Color on that instance.
    //
    // Client only: enabled from the visuals stage, which does not run on a headless server; the postfixes also return when headless.
    internal static class RootTrollStarColor
    {
        private static Harmony _harmony;
        private static Material _baseMaterial;
        private static Color _baseColor;
        private static ManualLogSource _log;
        private static readonly HashSet<string> Logged = new HashSet<string>();

        internal static void Enable(Material baseMaterial, ManualLogSource log)
        {
            _log = log;
            if (baseMaterial == null || !baseMaterial.HasProperty("_Color"))
            {
                log.LogWarning("[RootTroll] body material has no _Color; star colours are not applied (stars keep the base look).");
                return;
            }
            _baseMaterial = baseMaterial;
            _baseColor = baseMaterial.GetColor("_Color");
            log.LogInfo($"[RootTroll] star colours (PROVISIONAL): base _Color {_baseColor}; 1★ x {RootTrollFeature.StarColorFactors[0]} = {ColorFor(2)}; " +
                        $"2★ x {RootTrollFeature.StarColorFactors[1]} = {ColorFor(3)}.");
            if (_harmony != null) return;

            _harmony = new Harmony("weblands.core.roottroll.starcolor");
            _harmony.Patch(AccessTools.Method(typeof(LevelEffects), nameof(LevelEffects.SetupLevelVisualization)),
                postfix: new HarmonyMethod(typeof(RootTrollStarColor), nameof(LevelEffectsPostfix)));
            _harmony.Patch(AccessTools.Method(typeof(Ragdoll), "Awake"),
                postfix: new HarmonyMethod(typeof(RootTrollStarColor), nameof(RagdollAwakePostfix)));
            _harmony.Patch(AccessTools.Method(typeof(Ragdoll), nameof(Ragdoll.Setup)),
                postfix: new HarmonyMethod(typeof(RootTrollStarColor), nameof(RagdollSetupPostfix)));
        }

        internal static Color ColorFor(int level)
        {
            if (level <= 1) return _baseColor;
            Color[] f = RootTrollFeature.StarColorFactors;
            Color k = f[Math.Min(level - 2, f.Length - 1)];
            return new Color(_baseColor.r * k.r, _baseColor.g * k.g, _baseColor.b * k.b, _baseColor.a);
        }

        private static bool Headless => SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null;

        private static bool Is(GameObject go, string prefabName)
        {
            if (go == null) return false;
            string n = go.name;
            return n == prefabName || n.StartsWith(prefabName + "(", StringComparison.Ordinal);
        }

        private static void LevelEffectsPostfix(LevelEffects __instance, int level)
        {
            try
            {
                if (Headless || _baseMaterial == null || level <= 1 || __instance == null) return;
                Character c = __instance.GetComponentInParent<Character>();
                if (c == null || !Is(c.gameObject, WeblandsIds.RootTroll)) return;
                Renderer r = __instance.m_mainRender;
                if (r == null) return;
                Material m = r.sharedMaterials.Length > 0 ? r.sharedMaterials[0] : null;
                if (m == null || m == _baseMaterial || !m.HasProperty("_Color")) return;   // never the base material
                Color col = ColorFor(level);
                m.SetColor("_Color", col);
                LogOnce("creature level " + level, $"[RootTroll] creature level {level}: _Color {col} on '{m.name}'.");
            }
            catch (Exception e) { _log?.LogError("[RootTroll] star colour (creature) failed: " + e.Message); }
        }

        private static void RagdollAwakePostfix(Ragdoll __instance)
        {
            if (Headless || _baseMaterial == null || __instance == null || !Is(__instance.gameObject, WeblandsIds.RootTrollRagdoll)) return;
            ZNetView nview = __instance.GetComponent<ZNetView>();
            ZDO zdo = nview != null ? nview.GetZDO() : null;
            ApplyRagdoll(__instance, zdo != null ? zdo.GetInt(ZDOVars.s_level, 1) : 1);
        }

        private static void RagdollSetupPostfix(Ragdoll __instance, int level)
        {
            if (Headless || _baseMaterial == null || __instance == null || !Is(__instance.gameObject, WeblandsIds.RootTrollRagdoll)) return;
            ApplyRagdoll(__instance, level);
        }

        private static void ApplyRagdoll(Ragdoll rd, int level)
        {
            try
            {
                Renderer r = rd.m_mainModel;
                if (r == null) return;
                Material m = r.material;   // this renderer's own instance (Ragdoll.Awake already made it); never the shared base
                if (m == null || m == _baseMaterial || !m.HasProperty("_Color")) return;
                Color col = ColorFor(level);
                m.SetColor("_Color", col);
                LogOnce("ragdoll level " + level, $"[RootTroll] ragdoll level {level}: _Color {col}.");
            }
            catch (Exception e) { _log?.LogError("[RootTroll] star colour (ragdoll) failed: " + e.Message); }
        }

        private static void LogOnce(string key, string line)
        {
            if (Logged.Add(key)) _log?.LogInfo(line);
        }
    }
}
