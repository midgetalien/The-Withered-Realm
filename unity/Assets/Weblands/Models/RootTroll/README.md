# Root Troll models and import settings

Two models for the Root Troll, with the Unity settings that matter. The plugin loads only the three bundle assets in the last table; the FBX files are the sources they were made from.

## Files

| File | Bytes | SHA-256 | What it is |
|---|---:|---|---|
| `RootTroll_Body.fbx` (Git LFS) | 667,500 | `dfd27698067332be0fe850b8b01ee650fff418b351a210538883e88c9a31feb1` | The body: one skinned mesh, 8,000 tris, 57 bones with the vanilla Troll's bone **names** and hierarchy, root `Root`, no animation clips, no texture paths |
| `RootTroll_Body.asset` | 1,978,740 | `fc4e9ac1e42103a6b97912a4dda613f81218ae281efe938ce6cd13ac78a2a22b` | A readable copy of the body mesh that the prefab uses (see "Frame fix") |
| `TrophyRootTroll.fbx` (Git LFS) | 92,316 | `15f180bfb4b7165215f70298472894f386fbd985a89dcbae246f4dcef3238701` | The trophy: one static mesh, 2,180 tris, one material slot `TrophyRootTroll_Bark`, no skeleton |
| `TrophyRootTroll_faceZ.asset` | 278,413 | `09a6506f3f62dcf2970d4d4ffbfa57f2c78e5df11a8cd2f5bfff2d9c5369e5e0` | The trophy mesh turned so the face looks along +Z (see below) |

Textures are in `Textures/Optimised/`:

| File | Size | Bytes | SHA-256 |
|---|---|---:|---|
| `RootTroll_Albedo.png` | 2048² | 6,241,771 | `d725541f2ba6c85f2ad601840d6e75830ee2fcfc93a0b0e81de1df5deee7d491` |
| `RootTroll_Normal.png` | 2048² | 7,253,412 | `1c1b1862486b3ddb526843cc5a9d97c6b2e635ad833673c43f9d1e8ac324d2b8` |
| `TrophyRootTroll_Albedo.png` | 1024² | 1,729,290 | `563b58aedbb62e9e099bba90a3dbf6361d54d270551fdfe0b857e85005ec7965` |
| `TrophyRootTroll_Normal.png` | 1024² | 1,628,705 | `1b317d20723ab6ce2dc2dd29a199a42d1d67072512af7cb0dcad814eec8b91ac` |

Normal maps are OpenGL (+Y) and imported as normal maps. The icon is `Icons/TrophyRootTroll.png` (256 × 256 Sprite, crunch off, 54,183 bytes, SHA-256 `ef11fa7d36b08306725b9109d678da99b19d154e4e50cc41f37166e19a07379a`).

## Body import settings (saved in `RootTroll_Body.fbx.meta`)

- **Rig:** Generic, no avatar, no animation import, no Animator kept. Bone transforms are not optimised away, because the plugin matches bones **by name**.
- **Read/Write on** (the plugin copies the mesh to write bind poses computed from the player's own Troll bones). Mesh compression off. No blend shapes. Four bone influences per vertex.
- **Scale Factor 100/130 (0.7692308), Use File Scale on, Bake Axis Conversion off.** The FBX armature imports at scale 100 while the vanilla Troll's armature is 130, so with the default factor every bone's local position comes out 1.3 times too large. With 100/130 the local positions equal the table in the export's skeleton file (3.5e-8 maximum difference) and the rest rotations match the vanilla ones (0.0000°). Turning Bake Axis Conversion on flips the root by 180° and the plugin refuses it.

## Frame fix

The plugin checks that our armature's rotation relative to the mesh node equals the vanilla Troll's. As exported, the two differ by 180°. The mesh node in `RootTroll_Body.prefab` is turned by 180° and the opposite turn is baked into `RootTroll_Body.asset` (vertices, normals and tangents; bind poses recomputed from the rest bones). Every vertex stays where it was relative to the bones: the largest difference is under 1e-6 units. The bind poses are those of our own armature; the plugin recomputes them from the cloned Troll at runtime anyway.

## Trophy facing

As exported, the trophy's face looks along Unity −Z; the plugin expects +Z. `TrophyRootTroll_faceZ.asset` is the mesh turned 180° about Y (a root rotation would not survive: the plugin resets the root's rotation when it attaches a model). Size 1.24 × 0.73 × 1.16 m (width × height × depth), pivot at the bottom centre.

## What the bundle holds

| Prefab / asset | Bundle path the plugin loads |
|---|---|
| `Prefabs/RootTroll_Body.prefab` (one SkinnedMeshRenderer, 57 bone transforms, one material; never instantiated, the plugin reads its mesh, bone names, root bone, bounds and textures) | `assets/weblands/prefabs/roottroll_body.prefab` |
| `Prefabs/TrophyRootTroll_Weblands_Model.prefab` (one MeshFilter and one MeshRenderer, no colliders) | `assets/weblands/prefabs/trophyroottroll_weblands_model.prefab` |
| `Icons/TrophyRootTroll.png` | `assets/weblands/icons/trophyroottroll.png` |

Materials `RootTroll_Body_Material` and `TrophyRootTroll_Material` (Standard shader, albedo and normal map, no emission) come into the bundle as dependencies. At runtime the plugin keeps the vanilla Troll's own shader and takes only the two textures from the body material.

## Export audit

The body FBX was checked before it was committed: no animation clips, exactly one mesh and one skin, the 57 expected bone names with the expected parents, no embedded or referenced textures, no vanilla textures, and no mesh that is a near-copy of the vanilla Troll (0 near-identical out of 34 comparisons). 7 of 7 checks pass. The trophy has no skeleton by design, so the two skin checks do not apply to it; its other 5 checks pass.
