# Missing original model sources

Two Root Troll source models exist only as unhydrated Git LFS pointer files. Their LFS objects
are not in this repository's store, and the branch they came from (`feature/root-troll`) does not
exist on `origin`, so they cannot be fetched. The pointer files have been removed rather than
committed, because a committed pointer that nobody can resolve breaks `git lfs pull` for every
clone.

Everything needed to build the asset bundle is present; these are the editable sources only.

## What is missing

| File | Unity GUID | LFS oid (sha256) | Size when hydrated |
|---|---|---|---|
| `unity/Assets/Weblands/Models/RootTroll/RootTroll_Body.fbx` | `0e6a44a326c187146b51410dd120785d` | `dfd27698067332be0fe850b8b01ee650fff418b351a210538883e88c9a31feb1` | 667,500 bytes |
| `unity/Assets/Weblands/Models/RootTroll/TrophyRootTroll.fbx` | `448b149a5d540e24eb681af0e02679e4` | `15f180bfb4b7165215f70298472894f386fbd985a89dcbae246f4dcef3238701` | 92,316 bytes |

A dependency scan of all 198 text assets in the Unity project found **zero** references to either
GUID outside the files' own `.meta` files, so nothing breaks by their absence.

## What survives, and must not be touched

The prefabs reference baked native meshes, not the FBX files:

* `unity/Assets/Weblands/Models/RootTroll/RootTroll_Body.asset` — 1,978,740 bytes
* `unity/Assets/Weblands/Models/RootTroll/TrophyRootTroll_faceZ.asset` — 278,413 bytes
* `unity/Assets/Weblands/Models/RootTroll/roottrolltrophy.glb` — a real file, not a pointer
* `unity/Assets/Weblands/Prefabs/RootTroll_Body.prefab`
* `unity/Assets/Weblands/Prefabs/TrophyRootTroll_Weblands_Model.prefab`

The bundle therefore rebuilds correctly, and the Root Troll is unaffected in game.

## How to restore them later

1. Obtain the two `.fbx` files from whoever produced the Root Troll model, or from the fork that
   held `feature/root-troll`. Verify each against the sha256 oid above before use.
2. Drop them into `unity/Assets/Weblands/Models/RootTroll/`.
3. Recreate their `.meta` files with the GUIDs in the table, so existing references stay valid.
   Do not let Unity assign fresh GUIDs.
4. Let Unity import them, then confirm that `RootTroll_Body.prefab` still points at
   `RootTroll_Body.asset` and has not been re-pointed at a mesh inside the newly imported FBX.
5. Rebuild the bundle and verify the asset inventory is unchanged.

## Note on the live Unity project

The pointer files are still present in the working project at `C:\Users\midge\WeblandAssets`.
They are harmless there -- Unity logs an import error for each and nothing references them -- but
they are the reason that project and this repository will show two extra files when compared.

## The same pattern elsewhere

In `WeblandAssets` the Gloam Ore and Widowberry model sources are also unhydrated pointers, while
this repository holds them hydrated. They are deliberately left alone: replacing them in the
working project would make Unity re-import those models, which could regenerate the baked meshes
the prefabs depend on.
