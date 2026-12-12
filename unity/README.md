# Unity authoring project — Weblands

The owner supplied a Unity project archive (`unity.zip`) on 7 December 2026 for review.

**Local project name:** `WeblandAssets`  
**Unity editor:** `6000.0.85f2`  
**glTF importer:** `com.unity.cloud.gltfast` version `6.21.0`

## Reviewed source archive

- `unity/Assets/Weblands/Models/`: 7 project-authored Duskwood GLB exports
- `unity/Assets/Weblands/Textures/Optimised/`: 12 Duskwood albedo/normal PNGs
- `unity/Assets/Weblands/Materials/`: 6 Duskwood materials
- `unity/Assets/Weblands/Prefabs/`: 5 Duskwood prefab wrappers
- `unity/Assets/Weblands/Icons/`: Duskwood inventory icon
- `unity/Assets/Weblands/Scripts/Editor/`: 3 Unity editor tools for bundle building, asset analysis and texture optimisation
- `unity/Assets/Scenes/`: sample scene
- `unity/Packages/`: Unity package manifest and lock
- `unity/ProjectSettings/`: project settings
- `unity/AssetBundles/`: build outputs including `weblands_assets`

The ZIP contained **133 entries**, approximately **130 MB uncompressed**, with GLBs 7–16.5 MB, tree textures up to 9.2 MB and the game-ready asset bundle around 11.3 MB.

## Current publication status

**Textures.zip completed (7 Dec 2026):** 12 `Textures/Optimised/*.png.meta` files plus `Textures/Optimised.meta` committed and SHA-verified. The 12 original PNGs (26,816,146 bytes total) were committed on 7 Dec 2026 and SHA-verified. See [the texture inventory](Assets/Weblands/Textures/README.md). **All Unity asset binaries (PNGs, GLBs via Git LFS, and the compiled bundle) are now committed.**

**Icons.zip review (7 Dec 2026):** contains `unity/Assets/Weblands/Icons/DuskWoodIcon.png` (1,248,901 bytes, PNG 1254×1254, SHA-256 `3fb579e25b46fcd717277800326409104635e8d21f705fc32c537d3354bd0185`) and its `.meta` file. The `.meta` file was committed and its Git blob hash verified. **The original PNG was committed on 7 Dec 2026** at the same relative path as its `.meta` file, SHA-256 verified. The Unity importer marks it as a Sprite and assigns it to `weblands_assets`. Keep the original PNG dimensions and bytes; Unity's import settings control final texture resizing.

**Latest asset import (7 Dec 2026):** all six `unity/Assets/Weblands/Materials/*.mat` and their matching `.meta` files are committed and verified against `Materials.zip`; `Animations.zip` and `AssetBundles(1).zip` contained only empty subfolders (their `.meta` files were previously committed). The Icons, Models and Textures payloads have since been committed (Models via Git LFS), so all Unity material and prefab references can resolve.


**Uploaded and verified from the owner's smaller ZIPs:** `unity/Packages/manifest.json`, `unity/Packages/packages-lock.json`, and `unity/ProjectSettings/ProjectVersion.txt` (Unity editor `6000.0.85f2`). The remaining `ProjectSettings` files were committed on 7 Dec 2026 as originals, except `ProjectSettings.asset`, where `cloudProjectId` and `organizationId` were blanked for the public repository.

The source archive was inspected, but **its binary models, textures, prefabs and complete `.meta` GUID set are not committed here yet**. The GitHub connection used to author documentation cannot safely perform this entire binary file/Unity metadata transfer in one operation.

**Do not treat this folder as a complete reconstructible Unity project until the original files have been imported and checked.** To transfer, clone the repository in GitHub Desktop and copy the extracted `unity/Assets`, `unity/Packages` and `unity/ProjectSettings` folders into the clone, retaining the exact relative file layout and every `.meta` file. Use Git LFS according to `.gitattributes`, confirm rights to original GLBs/textures and review the compiled `unity/AssetBundles` files before publishing.

The project-authoring assets contain Duskwood objects only; **Root Troll work is intentionally excluded** pending playable integration and a clean asset-rights audit.

## AssetBundles.zip review (7 December 2026)

The separately uploaded `AssetBundles.zip` contains four files. Its two plaintext manifest files are now committed under [`unity/AssetBundles/`](AssetBundles/). Both binary files are now committed:

| Binary | Size | SHA-256 |
|---|---:|---|
| `AssetBundles/AssetBundles` | 1,574 bytes | `b8c8d0db8b4b10c2752359903ef988579b3cce3b5e4169633df23e6cd2761cd0` |
| `AssetBundles/weblands_assets` | 11,277,890 bytes | `1a49125f9c794fabb90cd39aeda0e4024ab30cfab2b780296decfb365419717a` |

The `weblands_assets.manifest` lists five project Duskwood prefabs and one Duskwood inventory icon, with no other asset-bundle dependencies. A static name scan found no Root Troll references; this is **not** conclusive proof of asset ownership. Before publication, verify the bundle was built exclusively from the project's original Unity assets. **Both bundle binaries were committed on 7 Dec 2026** and match the SHA-256 hashes above. An identical copy of `weblands_assets` is also committed at `src/Weblands/weblands_assets`, where `Weblands.csproj` embeds it.

## Building the asset bundle

Unity menu: `Weblands > Build AssetBundles`. Output directory `AssetBundles/` at the project root; the editor script targets Windows 64-bit and chunk-based compression. Built bundles should be checked against published project-authored assets and should not include ripped game files. The C# project embeds `weblands_assets` as a build resource.

### Review checklist

- Confirm project GUIDs are preserved after import into Unity 6000.0.85f2
- Confirm all 5 Duskwood prefabs resolve imported materials, models and texture paths
- Confirm `com.unity.cloud.gltfast` package imports GLBs correctly
- Inspect asset bundle contents for only original assets
- Confirm visual result and tree/log harvesting in a local Valheim test world
- Keep proprietary game assemblies and recorded vanilla animation references outside repository

## Contributed assets: Gloam Ore set and Widowberries

A contribution pull request adds eight approved assets to this project: **Gloam Ore**, **Gloamsteel Ingot**, the **Gloam Ore vein**, the **Widowberries** item, the **Widowberry bush**, and three inventory icons. Nothing that already existed was changed: no existing asset, prefab, material, texture or `.meta` GUID was edited. Everything new keeps its `.meta` file and GUID.

After `Weblands > Build AssetBundles`, `weblands_assets` holds **14 assets**: the original 6 plus these 8. The plugin loads them by these paths (the constants are in `GloamOreFeature.cs` and `WidowberryFeature.cs`; Unity lower-cases bundle paths):

| Asset | Bundle path |
|---|---|
| Gloam Ore item | `assets/weblands/prefabs/gloamore_weblands.prefab` |
| Gloamsteel Ingot item | `assets/weblands/prefabs/gloamsteelingot_weblands.prefab` |
| Gloam Ore vein | `assets/weblands/prefabs/gloamorevein_weblands.prefab` |
| Widowberries item | `assets/weblands/prefabs/widowberries_weblands.prefab` |
| Widowberry bush | `assets/weblands/prefabs/widowberrybush_weblands.prefab` |
| Icons | `assets/weblands/icons/gloamore.png`, `gloamsteelingot.png`, `widowberries.png` |

Materials and textures are pulled into the bundle as dependencies; they are not tagged themselves. See the README next to each asset folder for the file lists, sizes and hashes.

**The compiled bundle was not rebuilt in this pull request.** `unity/AssetBundles/` and `src/Weblands/weblands_assets` still hold the original 6-asset bundle. To get the new assets into the mod:

1. Open `unity` in Unity 6000.0.85f2 (with a graphics device: do not use `-nographics`, which bakes blank textures).
2. Run `Weblands > Build AssetBundles`.
3. Copy `unity/AssetBundles/weblands_assets` to `src/Weblands/weblands_assets` and rebuild the plugin.

Do not change the count or order of the vein's six hit areas, and do not rename any prefab, once a release has shipped them (see "Things a rebuild must never change" in `docs/ASSET_PIPELINE.md`).
