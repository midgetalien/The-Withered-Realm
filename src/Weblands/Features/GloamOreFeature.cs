using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Weblands.Core;

namespace Weblands.Features
{
    /// <summary>
    /// Bundle asset paths for Gloam Ore, kept in one place so they can be aligned with the Unity project.
    /// Paths are lower-case, as AssetBundle.GetAllAssetNames() reports them.
    /// </summary>
    internal static class GloamOreAssets
    {
        // TODO: align with the prefab and icon paths the bundle build produces.
        internal const string OrePrefab = "assets/weblands/prefabs/gloamore_weblands.prefab";
        internal const string IngotPrefab = "assets/weblands/prefabs/gloamsteelingot_weblands.prefab";
        internal const string VeinPrefab = "assets/weblands/prefabs/gloamorevein_weblands.prefab";
        internal const string OreIcon = "assets/weblands/icons/gloamore.png";
        internal const string IngotIcon = "assets/weblands/icons/gloamsteelingot.png";

        // Materials: the bundle's own materials are used as they are. The donors (MineRock_Iron "iron_ore", IronScrap, Iron)
        // use Unity's built-in Standard shader in 1.0.32, the same shader the bundle materials use, so there is no
        // Valheim-only shader to borrow from a donor material.
    }

    /*
     * BUNDLE PREFAB LAYOUT for GloamOreVein_Weblands (what the model and the bundle prefab must provide)
     * ---------------------------------------------------------------------------------------------
     * MineRock (single-piece rock, donor MineRock_Iron) shows m_baseModel while the rock is whole. When the FIRST area breaks
     * it hides m_baseModel and enables the MeshRenderers that sit ON each remaining area collider's GameObject. Each area has
     * its own health ("Health<i>" on the ZDO, i = order of Collider in GetComponentsInChildren under m_areaRoot), and drops the
     * full drop table when it breaks. The rock is removed when all areas are gone.
     *
     *   gloamorevein_weblands            (root; pivot at ground level, +Y up, metres; no components needed besides Transform)
     *   ├── base                         MeshFilter + MeshRenderer: the whole, unbroken vein (about 1.5-3k tris). NO collider.
     *   └── areas                        empty Transform
     *       ├── area_0                   MeshFilter + MeshRenderer + MeshCollider (or Box/Sphere collider), one chunk of the vein
     *       ├── area_1                   same
     *       └── area_<n>                 same; 6 chunks, area_0..area_5 (our proposal; another count works too), together covering the base model's shape
     *
     * Rules:
     *  - Each area's Collider and MeshRenderer must be on the SAME GameObject (MineRock reads GetComponents<MeshRenderer>() from
     *    the collider's object). One collider per area object; no colliders deeper down.
     *  - Area colliders must NOT be triggers. A non-convex MeshCollider is fine (no Rigidbody). Keep collider meshes simple.
     *  - Area renderers may be left enabled in Unity; the code turns them off at load (MineRock turns them on after the first break).
     *  - Layers and tags do not matter: the code copies the donor's area/base layers.
     *  - Materials: whatever the bundle ships is kept (Standard shader, like the vanilla iron vein).
     *  - Once released, KEEP THE NUMBER AND ORDER OF AREAS STABLE: a partly mined vein in a save stores health by area index.
     *
     * Items (gloamore_weblands, gloamsteelingot_weblands): a plain model (MeshFilter + MeshRenderer, pivot at the centre, sized
     * like vanilla iron scrap / an iron bar). It is attached under the donor's "attach" child; the donor's colliders and Rigidbody
     * are kept, so any collider inside the bundle model is disabled. Icons: Sprite import, 128 or 256 px.
     */

    internal sealed class GloamOreFeature : IWeblandsFeature
    {
        private const string OreDonor = "IronScrap";
        private const string IngotDonor = "Iron";
        private const string VeinDonor = "MineRock_Iron";

        private const string OreName = "$item_gloamore_weblands";
        private const string OreDesc = "$item_gloamore_weblands_desc";
        private const string IngotName = "$item_gloamsteel_weblands";
        private const string IngotDesc = "$item_gloamsteel_weblands_desc";
        // "$piece_" like the vanilla ore deposits' $piece_deposit_* tokens (MineRock hover names), so it stays consistent.
        private const string VeinName = "$piece_gloamorevein_weblands";

        // Donor drop entries that become Gloam Ore. Everything else (Stone) is kept as the donor has it.
        // MineRock_Iron (1.0.32) drops, rolled 1-2 times per hit area: IronOre 1 (weight 0.5) or Stone 1 (weight 1).
        private static readonly string[] DonorOreDrops = { "IronOre", "IronScrap" };

        // Used only if the donor table has no iron entry to replace. PROVISIONAL (see docs/DESIGN_BIBLE.md, iron-equivalent).
        private const int FallbackOreMin = 1; // PROVISIONAL
        private const int FallbackOreMax = 2; // PROVISIONAL

        public string Name => "GloamOre";

        public void RegisterIdentity(RegistryContext ctx)
        {
            // Order matters: the vein is the risky step (donor lookup, MineRock), so it comes LAST. If it fails, the
            // items are still complete: named, translated and smeltable.

            // 1. Items. Donors are iron-tier, so stack size, weight and "not teleportable" start iron-equivalent.
            //    1.0.32: IronScrap weight 10, stack 30; Iron weight 12, stack 30; neither teleportable.
            GameObject ore = ctx.CloneItem(WeblandsIds.GloamOre, OreDonor, OreName, OreDesc);
            ctx.CloneItem(WeblandsIds.GloamsteelIngot, IngotDonor, IngotName, IngotDesc);

            // 2. Smelter.
            ctx.AddSmelterConversion("smelter", WeblandsIds.GloamOre, WeblandsIds.GloamsteelIngot);

            // 3. English strings.
            ctx.AddTranslations("English", new Dictionary<string, string>
            {
                { "item_gloamore_weblands", "Gloam Ore" },
                // PROVISIONAL lore text
                { "item_gloamore_weblands_desc", "Charcoal-black ore shot through with veins of dusk purple. It is cold in the hand, as if it still remembers the dark it was cut from." },
                { "item_gloamsteel_weblands", "Gloamsteel Ingot" },
                // PROVISIONAL lore text
                { "item_gloamsteel_weblands_desc", "Gloam ore smelted down to a dark, dense metal, as strong as good iron. However long it is worked, a faint purple sheen stays in the steel." },
                { "piece_gloamorevein_weblands", "Gloam Ore Vein" },
            });

            // 4. Vein (last).
            GameObject vein = ctx.ClonePrefab(WeblandsIds.GloamOreVein, VeinDonor);
            MineRock rock = vein.GetComponent<MineRock>();
            if (rock == null)
                throw new InvalidOperationException(VeinDonor + " clone has no MineRock component");

            rock.m_name = VeinName;
            // PROVISIONAL: keep the donor's m_minToolTier (1 = Bronze pickaxe; Antler 0 / Bronze 1 / Iron 2). Confirmed on #2.
            // Health and damage modifiers are the donor's too (1.0.32: 40 per hit area, pickaxe damage only). With the bundle
            // model, ApplyVeinVisual rescales health and drop rolls to the new number of hit areas (see ScaleToAreaCount).
            rock.m_dropItems = BuildDropTable(ctx, rock.m_dropItems, ore);
            ctx.Log.LogInfo($"[{Name}] {WeblandsIds.GloamOreVein}: minToolTier {rock.m_minToolTier}, health {rock.m_health}, drops {Describe(rock.m_dropItems)}");
        }

        public void ApplyVisuals(RegistryContext ctx)
        {
            // Each part is independent: a missing asset leaves that prefab with the donor look.
            ApplyItemVisual(ctx, WeblandsIds.GloamOre, GloamOreAssets.OrePrefab, GloamOreAssets.OreIcon);
            ApplyItemVisual(ctx, WeblandsIds.GloamsteelIngot, GloamOreAssets.IngotPrefab, GloamOreAssets.IngotIcon);
            ApplyVeinVisual(ctx);
        }

        // ---------------------------------------------------------------- identity helpers

        private static DropTable BuildDropTable(RegistryContext ctx, DropTable donor, GameObject ore)
        {
            // New table and list: never share the donor's list (DropTable.Clone is a memberwise copy).
            DropTable table = donor != null ? donor.Clone() : new DropTable();
            table.m_drops = new List<DropTable.DropData>();

            bool replaced = false;
            if (donor != null && donor.m_drops != null)
            {
                foreach (DropTable.DropData entry in donor.m_drops)
                {
                    DropTable.DropData copy = entry;
                    string itemName = entry.m_item != null ? entry.m_item.name : null;
                    if (itemName != null && (Array.IndexOf(DonorOreDrops, itemName) >= 0 || itemName == WeblandsIds.GloamOre))
                    {
                        // Same stack sizes and weight as the donor's iron entry. PROVISIONAL.
                        copy.m_item = ore;
                        replaced = true;
                    }
                    table.m_drops.Add(copy);
                }
            }

            if (!replaced)
            {
                ctx.Log.LogWarning($"[GloamOre] {VeinDonor} drop table had no iron entry; adding Gloam Ore {FallbackOreMin}-{FallbackOreMax}.");
                table.m_drops.Add(new DropTable.DropData
                {
                    m_item = ore,
                    m_stackMin = FallbackOreMin, // PROVISIONAL
                    m_stackMax = FallbackOreMax, // PROVISIONAL
                    m_weight = 1f,
                });
            }

            return table;
        }

        private static string Describe(DropTable table)
        {
            if (table == null) return "(none)";
            StringBuilder sb = new StringBuilder();
            sb.Append($"rolls {table.m_dropMin}-{table.m_dropMax}, chance {table.m_dropChance}, oneOfEach {table.m_oneOfEach}:");
            foreach (DropTable.DropData d in table.m_drops)
                sb.Append($" {(d.m_item != null ? d.m_item.name : "null")} {d.m_stackMin}-{d.m_stackMax} w{d.m_weight};");
            return sb.ToString();
        }

        // ---------------------------------------------------------------- item visuals

        private void ApplyItemVisual(RegistryContext ctx, string prefabName, string modelPath, string iconPath)
        {
            GameObject item = ctx.Get(prefabName);
            if (item == null)
            {
                ctx.Log.LogError($"[{Name}] {prefabName} is not registered; visuals skipped.");
                return;
            }

            Sprite icon = ctx.LoadAsset<Sprite>(iconPath);
            if (icon != null)
                ctx.SetIcon(item, icon);
            else
                ctx.Log.LogWarning($"[{Name}] {prefabName}: icon '{iconPath}' missing; donor icon kept.");

            GameObject model = ctx.LoadAsset<GameObject>(modelPath);
            if (model == null)
            {
                ctx.Log.LogWarning($"[{Name}] {prefabName}: model '{modelPath}' missing; donor look kept.");
                return;
            }

            // Hide the donor first, then attach: HideRenderers must not hit our own model.
            Visuals.HideRenderers(item);
            string attachPath = item.transform.Find("attach") != null ? "attach" : null;
            GameObject visual = Visuals.AttachModel(item, model, attachPath);

            // The donor's colliders and Rigidbody stay in charge of physics.
            foreach (Collider collider in visual.GetComponentsInChildren<Collider>(true))
                collider.enabled = false;

            ctx.Log.LogInfo($"[{Name}] {prefabName}: bundle model attached under '{attachPath ?? "(root)"}'.");
        }

        // ---------------------------------------------------------------- vein visual

        private void ApplyVeinVisual(RegistryContext ctx)
        {
            GameObject vein = ctx.Get(WeblandsIds.GloamOreVein);
            MineRock rock = vein != null ? vein.GetComponent<MineRock>() : null;
            if (rock == null)
            {
                ctx.Log.LogError($"[{Name}] {WeblandsIds.GloamOreVein} is not registered or has no MineRock; visuals skipped.");
                return;
            }

            GameObject model = ctx.LoadAsset<GameObject>(GloamOreAssets.VeinPrefab);
            if (model == null)
            {
                ctx.Log.LogWarning($"[{Name}] vein model '{GloamOreAssets.VeinPrefab}' missing; donor look kept.");
                return;
            }

            // 1. Validate the bundle layout BEFORE touching the prefab, so a bad bundle leaves the donor intact.
            Transform srcBase = model.transform.Find("base");
            Transform srcAreas = model.transform.Find("areas");
            string problem = ValidateVeinLayout(srcBase, srcAreas);
            if (problem != null)
            {
                ctx.Log.LogError($"[{Name}] vein model layout invalid ({problem}); donor look kept. See the layout spec in GloamOreFeature.cs.");
                return;
            }

            // Layers the game expects on hit areas and the base model (taken from the donor before it is removed).
            int areaLayer = DonorAreaLayer(rock, vein);
            int baseLayer = rock.m_baseModel != null ? rock.m_baseModel.layer : areaLayer;
            Collider[] donorColliders = vein.GetComponentsInChildren<Collider>(true);
            Renderer[] donorRenderers = vein.GetComponentsInChildren<Renderer>(true);
            LODGroup[] donorLods = vein.GetComponentsInChildren<LODGroup>(true);
            GameObject donorAreaRoot = rock.m_areaRoot;
            GameObject donorBase = rock.m_baseModel;
            // Count BEFORE step 3: a destroyed collider compares equal to null.
            int donorAreaCount = CountDonorAreas(donorColliders, donorAreaRoot);
            ctx.Log.LogInfo($"[{Name}] {WeblandsIds.GloamOreVein}: replacing donor base '{PathOf(donorBase, vein)}', area root '{PathOf(donorAreaRoot, vein)}', "
                + $"{donorColliders.Length} donor colliders [{string.Join(", ", Array.ConvertAll(donorColliders, c => PathOf(c.gameObject, vein)))}], "
                + $"{donorLods.Length} LODGroups disabled.");

            // 2. Attach our model and point MineRock at it.
            GameObject visual = Visuals.AttachModel(vein, model, null);   // named "weblands_visual"
            GameObject newBase = visual.transform.Find("base").gameObject;
            GameObject newAreas = visual.transform.Find("areas").gameObject;

            SetLayerRecursive(newBase, baseLayer);
            SetLayerRecursive(newAreas, areaLayer);
            foreach (Collider area in newAreas.GetComponentsInChildren<Collider>(true))
            {
                area.isTrigger = false;
                area.enabled = true;
                // MineRock enables these after the first area breaks; while whole, only the base model shows.
                foreach (MeshRenderer r in area.GetComponents<MeshRenderer>())
                    r.enabled = false;
            }

            rock.m_areaRoot = newAreas;
            rock.m_baseModel = newBase;

            // 3. Retire the donor visuals. Renderers are disabled (never SetActive(false)); donor colliders are removed,
            //    otherwise they would block hits outside m_areaRoot ("Invalid hit area") or, with a null areaRoot, count as areas.
            foreach (Renderer r in donorRenderers)
                if (r != null) r.enabled = false;
            // Donor LODGroups would keep pointing at destroyed renderers.
            foreach (LODGroup lod in donorLods)
                if (lod != null) lod.enabled = false;
            foreach (Collider c in donorColliders)
                if (c != null) UnityEngine.Object.DestroyImmediate(c);
            if (donorAreaRoot != null && donorAreaRoot != vein)
                UnityEngine.Object.DestroyImmediate(donorAreaRoot);
            if (donorBase != null && donorBase != vein && donorBase != donorAreaRoot)
                UnityEngine.Object.DestroyImmediate(donorBase);

            int areaCount = newAreas.GetComponentsInChildren<Collider>(true).Length;
            ScaleToAreaCount(ctx, rock, donorAreaCount, areaCount);
            ctx.Log.LogInfo($"[{Name}] {WeblandsIds.GloamOreVein}: bundle vein attached, {areaCount} hit areas, area layer {LayerMask.LayerToName(areaLayer)}, "
                + $"health {rock.m_health} per area, drops {Describe(rock.m_dropItems)}.");
            Visuals.Dump(WeblandsIds.GloamOreVein, vein, ctx.Log);
        }

        private static string PathOf(GameObject go, GameObject root)
        {
            if (go == null) return "(none)";
            if (go == root) return "(root)";
            string path = go.name;
            for (Transform t = go.transform.parent; t != null && t != root.transform; t = t.parent)
                path = t.name + "/" + path;
            return path;
        }

        private static string ValidateVeinLayout(Transform srcBase, Transform srcAreas)
        {
            if (srcBase == null) return "no 'base' child";
            if (srcAreas == null) return "no 'areas' child";
            if (srcBase.GetComponentInChildren<Renderer>(true) == null) return "'base' has no renderer";
            if (srcBase.GetComponentInChildren<Collider>(true) != null) return "'base' must not carry colliders";

            Collider[] colliders = srcAreas.GetComponentsInChildren<Collider>(true);
            if (colliders.Length == 0) return "'areas' has no colliders";
            foreach (Collider c in colliders)
            {
                if (c.GetComponent<MeshRenderer>() == null)
                    return $"area '{c.name}' has a collider but no MeshRenderer on the same object";
                if (c.GetComponents<Collider>().Length > 1)
                    return $"area '{c.name}' has more than one collider";
            }
            return null;
        }

        private static int DonorAreaLayer(MineRock rock, GameObject vein)
        {
            GameObject root = rock.m_areaRoot != null ? rock.m_areaRoot : vein;
            Collider first = root.GetComponentInChildren<Collider>(true);
            return first != null ? first.gameObject.layer : vein.layer;
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform)
                SetLayerRecursive(child.gameObject, layer);
        }

        // The donor's hit areas: its colliders under m_areaRoot, or under the root when m_areaRoot is null
        // (MineRock_Iron in 1.0.32: null, 24 sphere colliders "stone".."stone (23)").
        private static int CountDonorAreas(Collider[] donorColliders, GameObject donorAreaRoot)
        {
            int n = 0;
            foreach (Collider c in donorColliders)
                if (c != null && (donorAreaRoot == null || c.transform.IsChildOf(donorAreaRoot.transform))) n++;
            return n;
        }

        // MineRock rolls its whole drop table and has full health PER HIT AREA. The donor has 24 small areas; the bundle
        // vein has a few big chunks. To keep one vein worth the same as the donor vein (about 12 ore and 24 stone, and the
        // same total mining effort: 24 x 40 = 960 HP), health and drop rolls per area are multiplied by donor areas / our areas.
        // PROVISIONAL (see docs/PROGRESSION.md: iron-equivalent). Runs on every peer (no headless skip): the values must match.
        // A count that does not divide 24 drifts slightly after rounding (5 chunks: 37.5 rolls per vein instead of 36).
        private void ScaleToAreaCount(RegistryContext ctx, MineRock rock, int donorAreas, int ourAreas)
        {
            if (donorAreas <= 0 || ourAreas <= 0)
            {
                ctx.Log.LogWarning($"[{Name}] {WeblandsIds.GloamOreVein}: cannot scale health and drops ({donorAreas} donor areas, {ourAreas} ours); "
                    + "each chunk keeps the donor's per-area values.");
                return;
            }
            if (donorAreas == ourAreas) return;
            float factor = (float)donorAreas / ourAreas;
            rock.m_health *= factor;
            DropTable table = rock.m_dropItems.Clone();     // new table; the list is not changed, only the roll counts
            table.m_dropMin = Mathf.Max(1, Mathf.RoundToInt(table.m_dropMin * factor));
            table.m_dropMax = Mathf.Max(table.m_dropMin, Mathf.RoundToInt(table.m_dropMax * factor));
            rock.m_dropItems = table;
            ctx.Log.LogInfo($"[{Name}] {WeblandsIds.GloamOreVein}: {donorAreas} donor areas -> {ourAreas}, health and drop rolls x{factor:0.##}.");
        }
    }
}
