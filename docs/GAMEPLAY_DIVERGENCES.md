# Gameplay divergences carried from the working 0.2.13 build

The working source at `WeblandsDev\Weblands` was branched from a 0.2.12-era base rather than
from `main`, so when the Root Troll was reconciled onto `main` two gameplay behaviours did not
match what shipped in PR #25 and PR #27. Both are **retained as they are in the tested 0.2.13
build** by decision, and recorded here so they can be reviewed on their own.

Neither has been re-tested since reconciliation.

## 1. Gloam Ore vein health is fixed at 40

`src/Weblands/Features/GloamOreFeature.cs`

| | |
|---|---|
| `main` (c907cdc) | `rock.m_health *= factor;` |
| working 0.2.13, retained | `rock.m_health = 40f;` |

`factor` is `donorAreas / ourAreas`, so `main` scales the donor rock's health in proportion to
the number of destructible areas our vein has. The retained line ignores the donor entirely and
sets an absolute 40. The surrounding drop-count scaling by `factor` is unchanged in both.

Open question: was 40 a deliberate tuning value or a test value left in place?

## 2. The Widowberry bush ships without its berry LOD

This is **one change in two files**, not two separate ones.

`src/Weblands/Features/WidowberryFeature.cs`

| | |
|---|---|
| `main` | `SwapToVegetation(visual, berries, donorVegetation);` |
| working 0.2.13, retained | `SwapToVegetation(visual, null, donorVegetation);` |

`unity/Assets/Weblands/Prefabs/WidowberryBush_Weblands.prefab` was changed to match, in the
version that actually built the 0.2.13 bundle:

* `LODGroup` reduced from two LOD levels to one.
* `screenRelativeHeight` 0.35 -> 0.02624869 on the remaining level.
* The LOD1 renderers (fileID 9121959816343066452 and 1061973169991627289) removed from the group.
* Two GameObjects set `m_IsActive: 1` -> `0`.

So the code no longer passes the berries object and the prefab no longer has an active berry LOD
layer. Taken together this reads as a deliberate fix to a berry-LOD visual problem rather than an
accident, but the reason was not recorded at the time.

Open question: confirm this was intentional, and whether the single remaining LOD level at
`screenRelativeHeight` 0.02624869 is the intended culling distance.

## 3. Not a divergence: `WeblandsPlugin.cs`

The working copy had inlined `main`'s `ApplyHarmonyPatches()` helper back into `Awake` and
dropped its explanatory comments. The Harmony behaviour is identical either way -- both patch
only `Pickable_RPC_Pick_HeadlessPatch` -- so `main`'s structure and comments were kept, and only
the version bump and the `RootTrollFeature` registration were applied on top.

## 4. Unhydrated Git LFS pointers

`unity/Assets/Weblands/Models/RootTroll/RootTroll_Body.fbx` (667,500 bytes when hydrated) and
`TrophyRootTroll.fbx` (92,316 bytes) are 131- and 130-byte LFS pointer files. Their objects are
not in this repository's LFS store and `feature/root-troll` does not exist on `origin`, so they
cannot be fetched here. Unity logs an import error for both.

Nothing depends on them: the prefabs reference the baked native meshes `RootTroll_Body.asset`
(1,978,740 bytes) and `TrophyRootTroll_faceZ.asset` (278,413 bytes), which are intact. The bundle
therefore rebuilds correctly without them.

Decision needed before committing: either supply the real files, or drop the two pointers rather
than commit LFS references that nobody can resolve.

The same applies in `WeblandAssets` to the Gloam and Widowberry model sources, which are pointers
there while this repository holds them hydrated. They are deliberately left as pointers: replacing
them would make Unity re-import those models, which could regenerate the baked meshes the prefabs
depend on.
