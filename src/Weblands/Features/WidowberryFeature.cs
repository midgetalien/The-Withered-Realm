using System;
using System.Collections.Generic;
using BepInEx.Logging;
using UnityEngine;
using Weblands.Core;

namespace Weblands.Features
{
    // Widowberries (#3): a forage berry and the regrowing bush it is picked from.
    //
    // Identity stage: clones only (Blueberries -> Widowberries_Weblands, BlueberryBush -> WidowberryBush_Weblands),
    // the Pickable pointed at the new item, and the English tokens. Works without the bundle.
    // Visuals stage: the bundle bush model and berry item model, a Custom/Vegetation material cloned from the donor
    // bush, the icon. Any missing bundle asset leaves the donor look; the prefabs still exist, so saves are kept.
    //
    // Placement lives ONLY in config/expand_world/expand_vegetation_weblands.yaml (no CustomVegetation here).
    // Persistence and multiplayer come from vanilla Pickable ZDO state (s_picked / s_pickedTime); nothing custom.
    //
    // ---------------------------------------------------------------------------------------------------------
    // BUNDLE LAYOUT (what the Unity project must put in weblands_assets):
    //
    //   assets/weblands/prefabs/widowberrybush_weblands.prefab
    //     WidowberryBush_Weblands            root: no components needed (no ZNetView, no Pickable: those come from the donor)
    //     └─ model                           MeshFilter+MeshRenderer (or LOD children), LODGroup, CapsuleCollider
    //        └─ Berries                      separate mesh, its own renderer(s). Exact name "Berries".
    //                                         This is the part that vanishes when picked.
    //   Pivot at the ground, +Y up, metres; sized against vanilla BlueberryBush bounds.
    //   Material slots by name: WB_Stem, WB_Leaf (alpha-cut), WB_Berry. Any shader is fine in Unity: at runtime each
    //   slot becomes a clone of the donor's Custom/Vegetation material with the slot's _MainTex (and _BumpMap if
    //   set; vanilla AG packing) swapped in, so the bush sways with the wind. Put leaf alpha in _MainTex alpha.
    //
    //   assets/weblands/prefabs/widowberries_weblands.prefab
    //     root → mesh child(ren). The dropped-item look. Used with its own materials (as Duskwood is).
    //     Colliders on it are disabled at runtime; the donor Blueberries physics collider is kept.
    //
    //   assets/weblands/icons/widowberries.png      imported as Sprite (Single), 64² or larger.
    // ---------------------------------------------------------------------------------------------------------
    internal sealed class WidowberryFeature : IWeblandsFeature
    {
        // Donors. BlueberryBush on 1.0.32: respawn 300 min, hides its "model/Berrys" child when picked. RaspberryBush
        // is identical apart from the item, so either works. The respawn time, amount and hidden child are logged at startup.
        private const string ItemDonor = "Blueberries";
        private const string BushDonor = "BlueberryBush";

        // Bundle paths: the ONE place they are written.
        private const string BushModelPath = "assets/weblands/prefabs/widowberrybush_weblands.prefab";
        private const string BerryModelPath = "assets/weblands/prefabs/widowberries_weblands.prefab";
        private const string BerryIconPath = "assets/weblands/icons/widowberries.png";
        private const string BerriesChildName = "Berries";
        private const string VegetationShader = "Custom/Vegetation";

        // Tokens (keys without '$' go to AddTranslations).
        private const string ItemNameKey = "item_widowberries_weblands";
        private const string ItemDescKey = "item_widowberries_weblands_desc";
        private const string BushNameKey = "prop_widowberrybush_weblands";

        public string Name => "Widowberry";

        public void RegisterIdentity(RegistryContext ctx)
        {
            ManualLogSource log = ctx.Log;

            // --- Item ---
            GameObject item = ctx.CloneItem(WeblandsIds.Widowberries, ItemDonor, "$" + ItemNameKey, "$" + ItemDescKey);
            ItemDrop itemDrop = item.GetComponent<ItemDrop>();
            if (itemDrop == null)
            {
                throw new InvalidOperationException($"{WeblandsIds.Widowberries} has no ItemDrop (donor {ItemDonor}).");
            }

            // The donor's food stats, stack, weight and teleportable flag follow Blueberries by the author's decision
            // (#25), so they are kept unchanged on purpose (Blueberries on 1.0.32: 8 HP, 25 stamina, regen 1, 600 s,
            // stack 50, weight 0.1, teleportable; logged at startup).
            ItemDrop.ItemData.SharedData shared = itemDrop.m_itemData.m_shared;
            log.LogInfo($"{WeblandsIds.Widowberries}: food follows {ItemDonor}: hp {shared.m_food}, stamina {shared.m_foodStamina}, " +
                        $"eitr {shared.m_foodEitr}, burn {shared.m_foodBurnTime}s, regen {shared.m_foodRegen}, stack {shared.m_maxStackSize}, weight {shared.m_weight}.");

            // --- English, before the bush: if the bush clone fails, the item still shows its name ---
            ctx.AddTranslations("English", new Dictionary<string, string>
            {
                { ItemNameKey, "Widowberries" },
                // PROVISIONAL lore text (for the author to review).
                { ItemDescKey, "Dusk-dark berries from the withered thickets of the Weblands. Sweet, with a bitter bite under the skin." },
                { BushNameKey, "Widowberry bush" },
            });

            // --- Bush, last: the step most likely to fail if a game update changes the donor ---
            GameObject bush = ctx.ClonePrefab(WeblandsIds.WidowberryBush, BushDonor);
            Pickable pickable = bush.GetComponent<Pickable>();
            if (pickable == null)
            {
                throw new InvalidOperationException($"{WeblandsIds.WidowberryBush} has no Pickable (donor {BushDonor}).");
            }

            pickable.m_itemPrefab = item;
            pickable.m_overrideName = "$" + BushNameKey;

            // The donor's m_respawnTimeMinutes and m_amount follow BlueberryBush by the author's decision (#25)
            // (BlueberryBush on 1.0.32: 300 min, amount 1, no extra drops; logged at startup). Chopping keeps the donor's Destructible (30 HP)
            // and DropOnDestroyed (Wood, rolled 1-2 times): an open question for the author (#3).
            // A regrowing bush needs BOTH m_respawnTimeMinutes > 0 AND m_hideWhenPicked, or vanilla destroys a picked
            // bush (vanilla Pickable.Awake and Pickable.SetPicked). Fail loudly if the donor ever changes that.
            if (pickable.m_respawnTimeMinutes <= 0f || pickable.m_hideWhenPicked == null)
            {
                log.LogError($"{WeblandsIds.WidowberryBush}: donor {BushDonor} is not a regrowing bush " +
                             $"(respawn {pickable.m_respawnTimeMinutes} min, hideWhenPicked {(pickable.m_hideWhenPicked != null ? pickable.m_hideWhenPicked.name : "null")}). " +
                             "A picked bush would be destroyed.");
            }
            else
            {
                log.LogInfo($"{WeblandsIds.WidowberryBush}: respawn {pickable.m_respawnTimeMinutes} min, amount {pickable.m_amount}, " +
                            $"hides '{RelativePath(bush.transform, pickable.m_hideWhenPicked.transform)}' when picked.");
            }
        }

        public void ApplyVisuals(RegistryContext ctx)
        {
            // Each part tolerates its own missing assets; the registry wraps the whole stage in its own try/catch too.
            ApplyBushVisuals(ctx);
            ApplyItemVisuals(ctx);
        }

        private static void ApplyBushVisuals(RegistryContext ctx)
        {
            ManualLogSource log = ctx.Log;
            GameObject bush = ctx.Get(WeblandsIds.WidowberryBush);
            GameObject model = ctx.LoadAsset<GameObject>(BushModelPath);
            if (bush == null || model == null)
            {
                log.LogWarning($"{WeblandsIds.WidowberryBush}: no bundle model at {BushModelPath}; keeping the donor look.");
                return;
            }

            Pickable pickable = bush.GetComponent<Pickable>();
            GameObject donorHide = pickable != null ? pickable.m_hideWhenPicked : null;

            // Donor materials first, by shader name, before our model is under the clone.
            Material donorVegetation = null;
            try
            {
                donorVegetation = Visuals.CloneDonorMaterial(ctx.GetVanilla(BushDonor), VegetationShader);
            }
            catch (InvalidOperationException ex)
            {
                log.LogWarning($"{WeblandsIds.WidowberryBush}: {ex.Message}");
            }

            // Attach first: if attaching throws, the donor look is still there (never an invisible, pickable bush).
            GameObject visual = Visuals.AttachModel(bush, model);
            visual.name = "WidowberryVisual";

            // Then hide the donor look, everything except our model: renderer.enabled = false only, never
            // SetActive(false). The donor hide object must stay toggleable by vanilla, and with its renderers disabled
            // the toggle can never reveal donor berries (the Duskwood code uses the same pattern).
            foreach (Renderer renderer in bush.GetComponentsInChildren<Renderer>(true))
            {
                if (!renderer.transform.IsChildOf(visual.transform))
                {
                    renderer.enabled = false;
                }
            }

            // Our berries must vanish with vanilla's toggle: put them UNDER the donor hide object (world pose kept), so
            // m_hideWhenPicked keeps pointing at the donor object other mods may also know. If the donor has none,
            // re-point m_hideWhenPicked at our berries instead.
            Transform berries = FindDeep(visual.transform, BerriesChildName);
            if (berries == null)
            {
                log.LogWarning($"{WeblandsIds.WidowberryBush}: bundle model has no '{BerriesChildName}' child; picking will not hide any berries.");
            }
            else if (donorHide != null)
            {
                berries.SetParent(donorHide.transform, true);
            }
            else if (pickable != null)
            {
                pickable.m_hideWhenPicked = berries.gameObject;
            }

            // One collider set: use the bundle's (it fits our mesh) when it has one, else keep the donor's.
            UseBundleColliders(bush, visual, berries, log);

            if (donorVegetation == null)
            {
                log.LogWarning($"{WeblandsIds.WidowberryBush}: donor {BushDonor} has no {VegetationShader} material; bundle materials kept (no wind sway).");
                return;
            }

            int swapped = SwapToVegetation(visual, berries, donorVegetation);
            log.LogInfo($"{WeblandsIds.WidowberryBush}: bundle model attached, {swapped} material slot(s) on {VegetationShader}.");
        }

        private static void ApplyItemVisuals(RegistryContext ctx)
        {
            ManualLogSource log = ctx.Log;
            GameObject item = ctx.Get(WeblandsIds.Widowberries);
            if (item == null)
            {
                return;
            }

            Sprite icon = ctx.LoadAsset<Sprite>(BerryIconPath);
            if (icon != null)
            {
                ctx.SetIcon(item, icon);
            }
            else
            {
                log.LogWarning($"{WeblandsIds.Widowberries}: no icon at {BerryIconPath}; keeping the donor icon.");
            }

            GameObject model = ctx.LoadAsset<GameObject>(BerryModelPath);
            if (model == null)
            {
                log.LogWarning($"{WeblandsIds.Widowberries}: no bundle model at {BerryModelPath}; keeping the donor look.");
                return;
            }

            // Attach first, then hide the donor renderers outside our model (same reason as the bush).
            Transform attach = item.transform.Find("attach");
            GameObject visual = Visuals.AttachModel(item, model, attach != null ? "attach" : null);
            visual.name = "WidowberriesVisual";
            foreach (Renderer renderer in item.GetComponentsInChildren<Renderer>(true))
            {
                if (!renderer.transform.IsChildOf(visual.transform))
                {
                    renderer.enabled = false;
                }
            }

            // Keep the donor's physics (Rigidbody + collider tuned for item drops); ours would double it.
            foreach (Collider collider in visual.GetComponentsInChildren<Collider>(true))
            {
                collider.enabled = false;
            }
        }

        // The donor BlueberryBush (1.0.32) has three solid colliders: a capsule on `model` (the bush body, layer 20),
        // a `viewblock` sphere (its own layer: blocks creature sight) and `model/Sphere` (another layer). Only the body
        // collider is replaced by ours; the other two keep their vanilla jobs. Ours takes the body collider's layer:
        // hover, the pick prompt and axe hits all depend on it.
        private static void UseBundleColliders(GameObject bush, GameObject visual, Transform berries, ManualLogSource log)
        {
            var ours = new List<Collider>();
            foreach (Collider collider in visual.GetComponentsInChildren<Collider>(true))
            {
                if (collider.enabled && !collider.isTrigger)
                {
                    ours.Add(collider);
                }
            }
            if (ours.Count == 0)
            {
                return;
            }

            var donor = new List<Collider>();
            foreach (Collider collider in bush.GetComponentsInChildren<Collider>(true))
            {
                bool isOurs = collider.transform.IsChildOf(visual.transform) || (berries != null && collider.transform.IsChildOf(berries));
                if (!isOurs && collider.enabled && !collider.isTrigger)
                {
                    donor.Add(collider);
                }
            }

            // The body collider: the one on `model`, else the first solid one. Replace every donor collider on its layer.
            Collider body = donor.Find(c => c.gameObject.name == "model") ?? (donor.Count > 0 ? donor[0] : null);
            int layer = body != null ? body.gameObject.layer : bush.layer;
            int disabled = 0;
            foreach (Collider collider in donor)
            {
                if (collider.gameObject.layer == layer)
                {
                    collider.enabled = false;
                    disabled++;
                }
            }

            foreach (Collider collider in ours)
            {
                collider.gameObject.layer = layer;
            }
            log.LogInfo($"{WeblandsIds.WidowberryBush}: using the bundle collider on layer '{LayerMask.LayerToName(layer)}'; " +
                        $"{disabled} donor body collider(s) disabled, {donor.Count - disabled} other donor collider(s) kept.");
        }

        // Every slot on our model (berries included, wherever they now sit) becomes a copy of the donor's
        // Custom/Vegetation material carrying the slot's own textures. One copy per source material.
        // Note: vanilla bush bodies use Custom/Vegetation but vanilla berries use Standard. Ours are on Custom/Vegetation
        // too, so they sway with the branches they hang from; revisit only if they look wrong in game.
        private static int SwapToVegetation(GameObject visual, Transform berries, Material template)
        {
            var renderers = new List<Renderer>(visual.GetComponentsInChildren<Renderer>(true));
            if (berries != null && !berries.IsChildOf(visual.transform))
            {
                renderers.AddRange(berries.GetComponentsInChildren<Renderer>(true));
            }

            var copies = new Dictionary<Material, Material>();
            int slots = 0;
            foreach (Renderer renderer in renderers)
            {
                Material[] mats = renderer.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material source = mats[i];
                    if (source == null)
                    {
                        continue;
                    }
                    if (!copies.TryGetValue(source, out Material copy))
                    {
                        copy = MakeVegetationCopy(template, source);
                        copies[source] = copy;
                    }
                    mats[i] = copy;
                    slots++;
                }
                renderer.sharedMaterials = mats;
            }
            return slots;
        }

        private static Material MakeVegetationCopy(Material template, Material source)
        {
            var copy = new Material(template) { name = source.name + "_weblands_veg" };

            if (source.HasProperty("_MainTex") && source.mainTexture != null)
            {
                copy.SetTexture("_MainTex", source.mainTexture);
            }
            if (source.HasProperty("_BumpMap") && source.GetTexture("_BumpMap") != null)
            {
                copy.SetTexture("_BumpMap", source.GetTexture("_BumpMap")); // must use vanilla AG normal packing (x = R*A, y = G)
            }
            else
            {
                copy.SetTexture("_BumpMap", null); // the donor's normal map does not fit our UVs
            }
            if (source.HasProperty("_Cutoff"))
            {
                copy.SetFloat("_Cutoff", source.GetFloat("_Cutoff"));
            }
            copy.SetColor("_Color", Color.white); // _Color.a < 1 would alpha-test the mesh away
            copy.SetTextureScale("_MainTex", Vector2.one);
            copy.SetTextureOffset("_MainTex", Vector2.zero);

            // Custom/Vegetation's _EmissiveTex defaults to WHITE: unbound, the whole bush glows. Bind black.
            copy.SetTexture("_EmissiveTex", Texture2D.blackTexture);
            copy.SetColor("_EmissionColor", Color.black);
            return copy;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (string.Equals(t.name, name, StringComparison.OrdinalIgnoreCase))
                {
                    return t;
                }
            }
            return null;
        }

        private static string RelativePath(Transform root, Transform t)
        {
            string path = t.name;
            for (Transform p = t.parent; p != null && p != root; p = p.parent)
            {
                path = p.name + "/" + path;
            }
            return path;
        }
    }
}
