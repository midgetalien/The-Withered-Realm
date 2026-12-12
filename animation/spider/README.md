# Small Spider — rigging and animation prototype

A rig and two looping clips for the existing Weblands small spider. This is a
prototype to judge animation quality before the same approach is applied to the
Greater Spider and the Broodmother. **No gameplay code, no creature
registration, no spawning.**

Source model: `models/creatures/Spider.glb`. It is read only and is not
modified by anything here.

## What is in this folder

| Path | What it is |
|---|---|
| `scripts/spider_common.py` | Measured joint table and shared helpers |
| `scripts/01_rig_spider.py` | Import the GLB, build the armature, weight it |
| `scripts/01b_fix_abdomen_weights.py` | Take the rear legs off the top of the abdomen |
| `scripts/02_animate_spider.py` | Build and bake the Idle and Walk clips |
| `scripts/03_export_fbx.py` | Export the Unity-ready FBX |
| `exports/SmallSpider_rigged.blend` | Rigged and animated Blender file |
| `exports/SmallSpider_animated.fbx` | Unity FBX, both clips, textures embedded |
| `reference/` | Renders used to check the work |

Reproduce from scratch, from the repository root:

```
blender --background --python animation/spider/scripts/01_rig_spider.py -- \
    --glb models/creatures/Spider.glb \
    --out animation/spider/exports/SmallSpider_rigged.blend

blender --background --python animation/spider/scripts/01b_fix_abdomen_weights.py \
    animation/spider/exports/SmallSpider_rigged.blend -- \
    --out animation/spider/exports/SmallSpider_rigged.blend

blender --background --python animation/spider/scripts/02_animate_spider.py -- \
    --blend animation/spider/exports/SmallSpider_rigged.blend

blender --background --python animation/spider/scripts/03_export_fbx.py -- \
    --blend animation/spider/exports/SmallSpider_rigged.blend \
    --out animation/spider/exports/SmallSpider_animated.fbx
```

Built and verified in Blender 5.2.5 LTS.

## The model

2,425 vertices, 3,000 triangles, one material, three 2048px maps (base colour,
normal, metallic/roughness) embedded in the GLB. Leg span 1.90 units, body
0.89 tall, all eight feet resting on one plane at y = -0.4462. The head is at
+Z, the abdomen at -Z, and the mesh is bilaterally symmetric about X = 0.

Two things about it shaped the whole job:

- **There are 2,425 vertices for only 1,502 unique positions.** The duplicates
  are UV seams. They must be given identical weights or the shell splits open
  along the seams when posed.
- **The body is one continuous mass with no pedicel.** There is no waist to put
  a joint in, so the cephalothorax/abdomen division is a weight blend.

## The rig

29 bones:

```
root                      transform handle on the floor, does not deform
└── body                  cephalothorax; carries the legs and fangs
    ├── abdomen
    ├── fang.L  fang.R
    └── femur.<leg> → tibia.<leg> → tarsus.<leg>     x8
```

Legs are named `R1`..`R4` and `L1`..`L4`, front to back. Three bones per leg,
which is what the measured geometry supports and as much as 3,000 triangles can
carry. Joint positions were measured from the mesh, not placed by eye: leg
vertices were grouped into angular wedges and the centroid taken in radial
bands. Every leg shows the same profile — out and slightly down from the body,
up to a raised knee at r ≈ 0.56, then down to the foot. Left and right segment
lengths agree to within 4 mm.

Automatic weights alone were not good enough, and three corrections were
applied. Each fixed something visible when the rig was posed:

1. **Cross-leg bleed.** Legs pass within centimetres of each other, so heat
   weighting gave one leg influence over its neighbour.
2. **Body capture.** Surrounded by eight femurs and two fangs, the `body` bone
   won only 18 vertices and the legs dragged the shell with them. After the fix
   `body` and `abdomen` own 328 vertices between them, and posing all eight legs
   hard moves the body core by 6 cm at worst and 0.6 cm on average.
3. **Split UV seams.** Coincident vertices had different weights and pulled
   apart, opening a crack across the abdomen. Weights are now averaged across
   each cluster of coincident vertices. `reference/pose_*.png` and
   `reference/fixed_*.png` are the before and after.

Every vertex ends with at most four influences, which is what Unity skins by
default, and none are left unweighted.

### The legs attach in the wrong places, and what follows from it

Measured on the source GLB, the body vertices edge-adjacent to each leg:

| Leg | Attachment ring (glTF z) | Mean | Where that is |
|---|---|---|---|
| R1 / L1 | +0.33 … +0.81 | +0.55 / +0.53 | wrapped around the head and fangs |
| R2 / L2 | +0.03 … +0.47 | +0.24 | cephalothorax, correct |
| R3 / L3 | −0.21 … +0.16 | 0.00 / −0.03 | straddling the waist |
| R4 / L4 | −0.69 … −0.26 | −0.45 / −0.48 | behind the waist, on the abdomen |

The waist sits near z −0.15 to −0.20. Anatomically all eight legs should meet
the cephalothorax; this model grows the rear pair from the abdomen and pushes
the front pair past the head. The mesh is one connected shell — 1,502 unique
positions, a single component — so there is no seam anywhere to separate leg
from body.

The consequence is worth stating plainly, because it is easy to rediscover the
hard way: **no weighting rule based on spatial proximity can work on this
mesh.** Radius-and-angle hands the abdomen roof to the rear legs. Distance to
the bone chain hands the face to the front legs. Both are proximity, and at
both ends of the animal, body geometry is genuinely close to a leg bone.

`01b_fix_abdomen_weights.py` therefore does not re-weight anything. It lifts
leg influence off the top band of the abdomen and hands it to `abdomen`/`body`,
feathered by a smoothstep over 0.10 units of height so there is no step at the
lower edge of the patch — a hard edge there shows up as a notch where the rear
leg emerges. 38 of 2,425 vertices change. The other 2,387 keep their weights
to the bit, which is what guarantees the front of the spider is unaffected.

Measured as the share of edge-frames stretching more than 25% of rest length:

| Region | Clip | Before | After |
|---|---|---|---|
| abdomen dome | Walk | 9.67% | **1.60%** |
| abdomen dome | Idle | 3.68% | **0.68%** |
| abdomen | Walk | 4.16% | 4.86% |
| cephalothorax / legs | Walk | 5.74% | 5.74% |
| face / fangs | Walk | 5.48% | 5.48% |

## The clips

Both are driven by temporary IK targets at the feet and then **baked to plain
bone rotations**, so what ships is ordinary FK. No constraints survive in the
exported file.

| | Frames | Length at 24 fps |
|---|---|---|
| `SpiderIdle` | 1–73 | 3.0 s |
| `SpiderWalk` | 1–25 | 1.0 s |

The last frame of each repeats the first, so set both to loop in Unity. Loop
closure was measured at 0.0.

**Walk** uses the alternating tetrapod gait: `R1 L2 R3 L4` swing while
`L1 R2 L3 R4` carry the body, then they trade. Four feet are always down. The
body bobs twice per cycle with a slight roll and yaw, and the abdomen lags
behind it.

**Idle** breathes once per loop through the abdomen with the body
counter-moving, and two legs — `R2` and `L3` — lift 5.5 cm and shuffle at
different points so it does not look frozen. The other six stay exactly
planted. The fangs twitch once near the end.

### Foot sliding, and the speed the engine has to honour

During stance a foot slides backwards by **exactly one stride length**, so the
foot is motionless against the ground if the character advances one stride per
cycle:

```
ground speed (model units/s) = 0.36 x cycles per second
```

At source scale and one cycle per second that is 0.36 units/s, on a spider
whose legs span 1.90 units. Scale the model and this scales with it: at 0.3
import scale it is about 0.108 m/s per cycle. **Set the animator's playback
speed in proportion to the creature's real move speed or the feet will skate.**
This is the one number to carry into the gameplay work.

Every planted foot travels the same distance, so no leg slips relative to any
other.

### Why the stance is gathered

In the bind pose the front legs are nearly straight: their knees sit only 2 cm
above the hip-to-foot line, and pushed any further the IK solver flips them the
wrong way. Both clips therefore start from a slightly gathered stance, each foot
drawn in radially (30 cm for the front pair, down to 10 cm at the back). With
that, across every frame of both clips the worst knee clearance is 7.2 cm and no
foot misses its target by more than 0.1 mm.

Both clips share that neutral stance, so Idle and Walk blend without a pop.

## Importing into Unity

1. Drop `SmallSpider_animated.fbx` into the project. Textures are embedded, so
   use **Materials → Extract Textures** if you want them as assets.
2. **Rig tab:** set **Animation Type** to **Generic**. Set **Root node** to
   `root`. Do not use Humanoid; this skeleton is nothing like a biped and the
   retargeting will mangle it.
3. **Animation tab:** two clips arrive, `SpiderIdle` and `SpiderWalk`. Tick
   **Loop Time** on both. Leave **Root Transform Position (Y)** baked into pose
   so the body bob is not treated as root motion.
4. **Scale factor** is 1 and the model is ~1.9 units across the legs. Decide the
   in-game size here rather than scaling the source model, and remember it
   changes the ground speed above.
5. Drag the FBX into a scene, make an Animator Controller with the two clips,
   and check the walk against a moving floor before judging the sliding.

The feet rest on z = 0 and the pivot is on the floor at the body centre, so the
prefab sits correctly on terrain without an offset.

## Eventually getting this into Valheim

Not implemented, and deliberately so — this is a note of what the gameplay work
will need, from Jötunn's creature documentation
(<https://valheim-modding.github.io/Jotunn/tutorials/creatures.html>).

- A creature prefab's root needs at least two children: **`EyePos`**, which the
  `Character` component requires, and **`Visual`**, which holds the armature and
  model. The FBX here is the contents of `Visual`; everything else is prefab
  assembly that has not been done.
- A spider that attacks needs **`Humanoid` + `MonsterAI`**. `Character` +
  `AnimalAI` is for passive creatures, and anything using `Tameable` or
  `Procreation` needs `Humanoid` + `MonsterAI` regardless.
- Jötunn's validation looks for an **`Animator`** and a **`CharacterAnimEvent`**
  anywhere in the hierarchy.
- Jötunn puts the root and its first level of children on the `character` layer
  itself, so that does not need doing by hand.

Two things specific to this creature that will need settling, and which I could
not confirm from the documentation:

- **This is a custom skeleton, not a vanilla one.** The Root Troll in #26 works
  by reusing the vanilla Troll's bone names so it can play vanilla clips. A
  spider cannot do that — nothing in Valheim has eight legs — so it needs its
  own `AnimatorController` with its own states. That is a different and larger
  piece of work than the Root Troll's animation.
- **The parameter names Valheim's own code drives** on a creature's Animator
  (for speed, attacking, and so on) are not in the Jötunn docs. They need
  reading out of `assembly_valheim` before the controller is built, because the
  controller has to expose exactly what `Character` and `MonsterAI` set.

## Known limitations

- Judged from stills and numbers, not from watching it move. The numbers are
  good — exact IK tracking, no knee flips, exact loop closure — but the final
  call on whether the walk reads well needs playback in Blender or Unity.
- The fang bones influence more of the front shell than they ideally would, a
  consequence of the chelicerae sitting flush against the body. It does not show
  because the fangs barely move in either clip, but a big fang animation would
  drag the face.
- Stride is limited by the front legs' reach. A faster, longer-striding run
  would want its own gathered stance, more bent again than this one.
- **The head and fangs distort under the front legs.** Around 5.5% of face
  edges stretch past 25% of rest length during Walk. This is the same
  attachment problem as the abdomen, at the other end: the front legs' roots
  wrap around the head, so automatic weights give them face geometry. It is
  present in the original rig and is untouched by the abdomen repair. Fixing it
  needs either geodesic selection grown along the surface from the fang bones,
  or hand-painted weights — not another proximity rule. Tracked as separate
  work.
- No attack, hurt, death or turn clips. Idle and Walk only, as asked.
