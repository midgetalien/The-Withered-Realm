# Duskwood optimised textures

The owner's 7 December 2026 `Textures.zip` contains the twelve original PNG textures below, arranged as six albedo/normal pairs. **All twelve original `.png.meta` importer settings plus `Textures/Optimised.meta` have been uploaded and their Git object hashes verified against the ZIP**. All twelve original PNG binaries from `Textures.zip` were committed on 7 December 2026 and verified against the SHA-256 hashes below.

The texture PNGs must be transferred as original binaries to this directory via GitHub Desktop, preserving the filenames and GUID files. **Do not replace the PNGs with generated previews or recompressed versions.** Git LFS may track these PNGs according to the repository configuration; confirm LFS has been installed before adding them.

| Texture filename | Bytes | SHA-256 of original PNG |
|---|---:|---|
| `DuskwoodCutSurface_Albedo.png` | 283,465 | `ee898ee794fed28ae2ae1ca2f05fcd2f30b91cc7d388275b34536048319c7a4b` |
| `DuskwoodCutSurface_Normal.png` | 259,831 | `1155cecdc414411f7d00c8aa7dce178034101dcfca58bcb5d93a773c9bbb6550` |
| `DuskwoodLog_Albedo.png` | 1,867,342 | `9caf2bf128c518f8597648d760abb1a9d6f3f32ed5586fd304413e02d397b37f` |
| `DuskwoodLog_Normal.png` | 2,090,237 | `0dc1563bc42bb73e1edc8039fd12f3bf9fecd761dd1a129dd16f93d8d0364e3b` |
| `DuskwoodShortLog_Albedo.png` | 1,110,918 | `a6fcd5dc307de36d205e0cd236397619f200c475357faf524f0e8cd68ab824ba` |
| `DuskwoodShortLog_Normal.png` | 1,237,114 | `71c6130a7e1c9a5c53f80e16ad119c9fec84c63e33e13ba612828627b0fd0d99` |
| `DuskwoodStump_Albedo.png` | 1,543,691 | `73b0a9430e172bb092ad07c4fcc308a67c3e1663ef0d54b048ae3787c2961c47` |
| `DuskwoodStump_Normal.png` | 1,625,393 | `af7ee0e506b0dc042638618e9c2646b0e218cd16251cbf301352b8d5e7c3a571` |
| `DuskwoodTree_Albedo.png` | 6,845,135 | `145a8db3061c7d1a5267544f6f7e3cca5c21ca1216110988b06ba333e97d833f` |
| `DuskwoodTree_Normal.png` | 9,240,194 | `aaa216c8e960ba351298cf2c380f332bed3e6ddac8c8709046cb0c7603007e32` |
| `Duskwood_Albedo.png` | 336,652 | `0ec1c853bb5f767e8813f466b49e6e251a2162b2ae4c1d623ccae3d47a63b85a` |
| `Duskwood_Normal.png` | 376,174 | `e34220e3d2c50f4b2b4a0795bb36814d80d6c14c6e85e120bfb19d20b553fd17` |

Total original PNG bytes: 26,816,146. The Unity project uses these textures in six Duskwood materials. The `_Normal` maps are imported as normal textures, not colour textures. The original importer settings distinguish the maps; do not discard them.

These files do not include Root Troll assets.

## Verification of individual PNG uploads (7 December 2026)

The owner also supplied all 12 PNGs individually. A local pixel-by-pixel comparison against the archived `Textures.zip` originals confirmed **identical pixel data and dimensions for all twelve textures**. Four individual files (the CutSurface pair and Duskwood pair) are byte-for-byte identical; the other eight have different PNG byte encodings and file sizes, despite identical pixels.

For reproducibility, the SHA-256 hashes in the inventory above continue to refer to the **original files in `Textures.zip`**. The individual PNGs are visually equivalent but must not be mistaken for byte-identical versions. The committed PNGs are the **original `Textures.zip` files**, byte-for-byte matching the hashes above.


## Contributed textures: Gloam Ore set and Widowberries

All in `Optimised/`, added in a contribution pull request. Normal maps use OpenGL (+Y) tangent space and are imported as normal textures; `_MetallicSmoothness` and `_MetallicGloss` maps are linear (sRGB off) with metallic in R and smoothness in A. No emission.

| File | Size | Bytes | SHA-256 |
|---|---|---:|---|
| `GloamOre_Albedo.png` | 512² | 238,014 | `8222c52ed78feb328a4d807083885b6f909d9a9e492d50cba6c47b9c55877b73` |
| `GloamOre_Normal.png` | 512² | 269,168 | `30c9ced228eed953701d60b544f278fb2fce9fe6f96e4cee5fae8fe823b53c9d` |
| `GloamOre_MetallicSmoothness.png` | 512² | 129,124 | `d4ca9fc4471af84cf670dcb4f738d3b48e7bed512161a230272fd093d2045ad7` |
| `GloamsteelIngot_Albedo.png` | 512² | 251,603 | `717f8696cfe65deff406209b116a34a0dfe01afac275c8e0eb57f517da4759dc` |
| `GloamsteelIngot_Normal.png` | 512² | 179,536 | `99293f6388f055e0e68ac9343727f57b9dd2bd0c134b694993e5d2bf759d3e2c` |
| `GloamsteelIngot_MetallicSmoothness.png` | 512² | 108,117 | `e0d1d196396c7402b8d83ce9b32324c4c0d68dfd20f16ed70e734638883ce184` |
| `GloamOreVein_Base_Albedo.png` | 1024² | 1,482,889 | `ffbee703a8561fd26d3ee79857ef9c7cb1333721386017b55199e306af5a4d45` |
| `GloamOreVein_Base_Normal.png` | 1024² | 1,426,539 | `622759123e3a1fac3f63cb6ee3daa3ed7e61fd3459f444817f217c405f3c13b4` |
| `GloamOreVein_Base_MetallicSmoothness.png` | 1024² | 537,052 | `6e28b323e58c51afc2280c6507a46ace6c2958c3e0d9a2bdf813868edf17866d` |
| `GloamOreVein_Areas_Albedo.png` | 1024² | 1,840,881 | `f05a7cb0cdf03b375d6c246918c48978bf25951f3d07d88b378107eccd4b9273` |
| `GloamOreVein_Areas_Normal.png` | 1024² | 1,948,969 | `6ec42b4ed9359724d271e2511a4e247eab06069d4e2d6889864709e891881374` |
| `GloamOreVein_Areas_MetallicSmoothness.png` | 1024² | 606,181 | `118add8e9fa8a2230ba3e77a3756a18e213890a36bcd04f67ffc09e14ef2df07` |
| `Widowberries_Albedo.png` | 512² | 256,941 | `7a396c4c5c4a93ce083ac1b2cb5bb846cd8d3b7e0f5d57dcf8d5fbfbd68f4e25` |
| `Widowberries_MetallicGloss.png` | 512² | 7,100 | `54261e78eb08b204056ef30daf281669bf089f2070452c3fa3b395236edc0acf` |
| `WidowberryBush_Albedo.png` | 1024² | 696,288 | `9711f65ef90048d6c619ae7b2c51fdca3acde29b482b4ebf537c3bd1e6edbf05` |

`WidowberryBush_Albedo.png` carries the leaf cut-out in its alpha channel. It is imported with "Alpha Is Transparency" and "Mip Maps Preserve Coverage" on, so the leaf cards do not thin out with distance. The bush and the berry item share one atlas layout on purpose.

The icons (`Icons/GloamOre.png`, `GloamsteelIngot.png`, `Widowberries.png`, each 256 × 256) are Sprites with crunch compression off.
