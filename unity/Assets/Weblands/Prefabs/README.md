# Duskwood prefabs — transfer status

Five Unity-authored Duskwood prefabs exist in the owner's uploaded `Prefabs.zip` (7 Dec 2026):

| Source prefab | Size | Intended role |
|---|---:|---|
| `Duskwood01_Weblands.prefab` | 4,988 bytes | Duskwood item visual |
| `DuskwoodLog_Weblands.prefab` | 5,011 bytes | Falling log visual |
| `DuskwoodShortLog_Weblands.prefab` | 5,022 bytes | Split log visual |
| `DuskwoodStump_Weblands.prefab` | 5,841 bytes | Cut stump visual |
| `DuskwoodTree_Weblands.prefab` | 6,201 bytes | Harvestable tree visual |

The five `.prefab` YAML files and their corresponding `.prefab.meta` files **are committed and were verified against the supplied original files**. Four other Weblands folder metadata files (`Animations.meta`, `AssetBundles.meta`, `Models.meta`, `Textures.meta`) supplied in `Weblands(1).zip` are committed and verified too.

**The five `.prefab` YAML files have now been committed (7 December 2026), with matching Git blob hashes verified against the uploaded originals.** Unity still needs the associated GLB models, materials and texture assets with their original GUIDs; these are not all committed yet, so a full playable Unity rebuild is still pending.

The public repository intentionally excludes Root Troll rigging and animation experiments until approved for gameplay integration and redistribution.

## Contributed prefabs: Gloam Ore set and Widowberries

Five prefabs were added in a contribution pull request. Each is tagged `weblands_assets` and keeps its `.meta` GUID. The path in the last column is the asset path the plugin loads from the built bundle (Unity lower-cases bundle paths).

| Prefab | What it is | Tris | Bundle path the plugin loads |
|---|---|---:|---|
| `GloamOre_Weblands.prefab` | Gloam Ore item | 200 | `assets/weblands/prefabs/gloamore_weblands.prefab` |
| `GloamsteelIngot_Weblands.prefab` | Gloamsteel Ingot item | 200 | `assets/weblands/prefabs/gloamsteelingot_weblands.prefab` |
| `GloamOreVein_Weblands.prefab` | Mineable Gloam Ore vein: `base` plus `areas/area_0` to `area_5` | 2,000 + 3,108 | `assets/weblands/prefabs/gloamorevein_weblands.prefab` |
| `Widowberries_Weblands.prefab` | Widowberries dropped item (berry cluster) | 992 | `assets/weblands/prefabs/widowberries_weblands.prefab` |
| `WidowberryBush_Weblands.prefab` | Widowberry bush: `model` with LOD1, `Berries` with LOD1, capsule collider | 2,816 (LOD0) / 1,196 (LOD1) | `assets/weblands/prefabs/widowberrybush_weblands.prefab` |

Layout rules the plugin relies on:

- **Vein:** `GloamOreVein_Weblands` has a `base` child (renderer, no collider) and an `areas` child. Under `areas` are `area_0` to `area_5`, each with a MeshFilter, a MeshRenderer and exactly one convex MeshCollider. **Never change the number or order of the six areas** once a world has used the vein (see "Things a rebuild must never change" in the asset pipeline).
- **Bush:** the berries sit in a child named exactly `Berries` (the plugin moves it under the donor's hide object, so `Berries_LOD1` must stay under `Berries`). The `LODGroup` and the `CapsuleCollider` are on `model`.
- **Items:** one MeshFilter and one MeshRenderer under `model`; no colliders (the plugin keeps the donor item's physics).
- The mesh sizes are baked into the mesh assets, not set as a root scale (the plugin resets the root scale when it attaches a model): Widowberries 1.5, bush 1.3, vein 1.3. Ore and ingot are 1.0.
- Sizes are provisional until compared with vanilla in game.

The prefab files do not reference the source models; they use the readable mesh copies under `Models/Gloam/Meshes` and `Models/Scaled`.
