# Reference renders

Workbench renders made while building the rig, kept as the record of what was
checked rather than claimed.

| File | What it shows |
|---|---|
| `rig_pose_before_seamfix.png` | The test pose before the UV-seam weight fix. The crack across the abdomen is the defect. |
| `rig_pose_side.png`, `rig_pose_threequarter.png`, `rig_pose_top.png` | The same pose afterwards: front-right leg lifted and folded, abdomen raised, fangs open. |
| `walk_01.png` … `walk_22.png` | Eight frames spread across the 24-frame walk cycle, from a front three-quarter view. |

The pose in the rig images is a deliberately hard one — further than either clip
goes — so that weighting problems show up.

## Deformation fix

`defect_before_*.png` and `defect_after_*.png` are the same two poses before
and after the rear-leg/abdomen fix: idle frame 72 seen from the right rear, and
walk frame 18 seen from the left rear (close and wide). The before shots show
the fold the mask bug caused. See "The deformation bug" in `../README.md`.
