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

## Abdomen repair

`rep_original_*.png` and `rep_repaired_*.png` are the same frames before and
after `01b_fix_abdomen_weights.py`: the abdomen from the rear three-quarter at
Walk 6, Walk 18, Idle 59 and Idle 72, and the head from the front at Walk 20
and Idle 62. The head pair is pixel-identical below the abdomen line, which is
the visual form of the claim that the repair changes nothing forward of the
waist.

`defect_before_*.png` are from the original report of the pinch.
