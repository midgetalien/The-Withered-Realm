# Asset licensing and redistribution review

**Status: audit required. The publication of an asset does not establish permission to redistribute underlying third-party material.**

| Asset group | Ownership / status | May publish? |
|---|---|---|
| Original project C# source | Project-authored; intended MIT | Yes after licence review |
| Original concept art, renders and icons | Source and rights must be checked | Pending review |
| Meshy-generated 3D models and textures | Verify user account terms and rights for each asset | Pending review |
| Original Blender modifications to project artwork | Verify no embedded third-party geometry/skeleton/clips | Pending review |
| Valheim-extracted textures/meshes/prefabs | Iron Gate/third-party proprietary | **Do not upload** |
| Recorded vanilla Troll animation clips | Iron Gate-derived | **Do not upload** |
| Extracted vanilla skeleton/ragdoll exports | Iron Gate-derived; separately audit any clean rig export | **Do not upload without permission** |
| Valheim/BepInEx/Jötunn/other dependency DLLs | Third-party | **Do not upload** absent permission |

The repository may link to external dependencies and document how a user with their own Valheim installation obtains them; it should not ship proprietary assets.

## Review checklist for each asset

- Author/source and date identified
- Original or third-party input references documented
- Meshy licence/plan usage reviewed where applicable
- Derivative content ownership examined
- Export checked for embedded vanilla bones, actions, textures, geometry and asset references
- Licence and attribution selected
- Large-file handling (Git LFS) assessed

**Default:** Hold an asset out of the public repository when its redistribution status is unclear. An MIT `LICENSE` file applies only to software owned and released by its rightsholders; it does not relicense third-party game data or all images automatically.

## Contributed assets: Gloam Ore set and Widowberries

These rows cover the files added by the contribution pull request for the Gloam Ore, Gloamsteel Ingot, Gloam Ore vein, Widowberries item, Widowberry bush and their icons. They follow the review checklist above. **Status for every row: the author confirms ownership and the licence.** "Reviewed: No" below means exactly that; it is not a claim that rights are settled.

| Asset | Files | Origin | Derived from | What was done | Generative input | Reviewed |
|---|---|---|---|---|---|---|
| Widowberries item | `Models/Widowberries.glb`, `Textures/Optimised/Widowberries_Albedo.png`, `Widowberries_MetallicGloss.png`, mesh `Models/Scaled/Widowberries_*` | Original model and textures by the contributor (RGlabs84), modelled in Blender with a script, textures painted procedurally; contributed under this repository's MIT licence | The author's design renders `art/renders/food-and-mead/Widowberries/` were used as a visual reference (shape and colours only); no geometry or pixels were copied | 992 tris, 512 px textures, scaled by 1.5 | None | No |
| Widowberry bush | `Models/WidowberryBush.glb`, `Textures/Optimised/WidowberryBush_Albedo.png`, meshes `Models/Scaled/WidowberryBush_*` | Original model and texture by the contributor (RGlabs84), Blender with a script, procedural 1024 px atlas; contributed under this repository's MIT licence | Visual reference only: the author's renders `art/renders/resources/Widowberry_Bush/` | LOD0 2,816 tris, LOD1 1,196 tris, scaled by 1.3 | None | No |
| Gloam Ore | `Models/Gloam/GloamOre.fbx`, `Textures/Optimised/GloamOre_*.png`, mesh `Models/Gloam/Meshes/GloamOre_0.asset` | The author's own Meshy model | `models/resources/GloamOre.glb` (SHA-256 `ff663dd4503496cda388a85daa3132f08f0de76d6aaf71f50525e5fd8175a543`) | The 200-tri mesh is unchanged apart from a uniform scale to 0.35 m on its longest side and a pivot at the centre; the textures are the author's Meshy maps reduced from 2048 to 512 and repacked to Unity's metallic/smoothness layout | None added by the contributor (Meshy terms as for the source) | No |
| Gloamsteel Ingot | `Models/Gloam/GloamsteelIngot.fbx`, `Textures/Optimised/GloamsteelIngot_*.png`, mesh `Models/Gloam/Meshes/GloamsteelIngot_0.asset` | The author's own Meshy model | `models/resources/GloamSteelIngot.glb` (SHA-256 `fea062ef5980a96eb1cb3f5ba5e3c715d054394abb71457a2c50f33c6244d32c`) | As the ore (uniform scale to 0.40 m long); plus a metallic value of 0.7 and a lower smoothness on the top face so it does not glare | None added | No |
| Gloam Ore vein | `Models/Gloam/GloamOreVein_Weblands.fbx`, `GloamOreVein_colliders.fbx`, `Textures/Optimised/GloamOreVein_*.png`, meshes `Models/Scaled/GloamOreVein_*` | The author's own Meshy model, cut into hit areas by the contributor | `models/resources/GloamOreVien.glb` (SHA-256 `1da952623e8b9d9fb8a7fac251fe9ed378232dd2251462b7e6bfa7b923efc458`) | The 2,000-tri `base` keeps the Meshy mesh and UVs; six closed wedge-shaped hit areas (3,108 tris) and six convex collider hulls were cut and added; base maps reduced 2048 to 1024; the area texture atlas is baked from the Meshy maps on the outer faces plus a procedural stone texture on the cut faces; the purple veins were pushed toward a stronger purple; sunk 10 cm; scaled by 1.3 | None added | No |
| Icons | `Icons/GloamOre.png`, `GloamsteelIngot.png`, `Widowberries.png` | The author's own icon PNGs | `art/icons/resources/Gloam ore.png` (SHA-256 `abba4c927f84ca68c7d1ac75a6b87b6e0559858d9ed7ee1f2f1af07d019ff503`), `Gloamsteel Ingot.png` (`bf7ad81b25f7aa691659cdb923759729dd125b8a79b9c76aada0236f67c88310`), `Low-poly widowberry cluster.png` (`38f062261ac48570e503a802eff6ae88d323cef58f81129770836a3423623891`) | Stray alpha cleaned, cropped to the artwork, downscaled to 256 × 256 with a Lanczos filter; no repainting | None | No |

No Valheim file, vanilla mesh, texture or animation is included, and none of these files embeds one. The Root Troll body and the Root Troll trophy are **not** part of this pull request.
