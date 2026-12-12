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

Automatic weights alone are not good enough, and they are reshaped rather than
patched. For each vertex, `d` is the distance to the nearest leg's three-bone
chain and

```
s = smoothstep(FAR -> NEAR)(d)        NEAR = 0.13, FAR = 0.30
```

is how much that vertex belongs to that leg: 1 on the leg itself, falling
smoothly to 0 by `FAR`. Its own leg's bones are scaled by `s`, every other
leg's bones by 0, and `body`/`abdomen` by `(1 - s)`. A light smooth follows,
then the seam fix below, then a limit of four influences.

Two things make the mask the shape it is:

1. **Distance to the leg chain, not radius and angle.** Distance is what
   actually distinguishes a leg from the body. See "The deformation bug".
2. **Continuous, not banded.** Every version of this that used hard regions put
   a crease or a notch exactly on a region boundary — the abdomen flattened
   where the band ended, or the shell dented where a rear leg swung. A
   continuous mask has no boundary to crease on.

Two corrections sit outside the mask:

- **Split UV seams.** The mesh carries 2,425 vertices for 1,502 unique
  positions. Coincident vertices given different weights pull apart, opening a
  crack across the abdomen. Weights are averaged over each cluster of
  coincident vertices. `reference/pose_*.png` and `reference/fixed_*.png` are
  the before and after.
- **Four influences.** Unity skins four bones per vertex by default, so weights
  are limited to four and renormalised.

Posing all eight legs hard moves the body core by 8.8 cm at worst and 1.0 cm on
average, and no vertex is left unweighted.

### The deformation bug

The first version of this rig produced a pinched, folded triangle of geometry
where the rear legs meet the abdomen, visible in both clips but worst at the
extremes of a stride.

**Cause.** The first mask classified each vertex by its radius from centre and
its angle around the body, and never by where it actually sat. The rear legs
leave the body at 228° and 314°, and their angular wedges keep widening as the
radius grows — so past r ≈ 0.45 they swept across the rear flank and the top of
the abdomen. 45 vertices as high as the abdomen dome ended up dominated by
`femur.L4` and `femur.R4`, at weights up to 0.78. Every time a rear leg
swung, it pulled a patch of the abdomen roof with it, and the surface folded
along the edge of the wedge.

Radius and angle were never the right test. A vertex belongs to a leg when it
is *near that leg*, which is a distance to the bone chain, and the dome is
0.337 away from the nearest leg chain while leg-surface vertices sit at a
median of 0.067 — the two separate cleanly on distance and not at all on angle.

**Fix.** The continuous mask above. After it, no vertex on the abdomen dome
carries any leg weight, and the fold is gone from both clips.
`reference/defect_before_*.png` and `reference/defect_after_*.png` are the
before and after, at idle frame 72 and walk frame 18.

**Also worth knowing**, because it cost two failed attempts: bind with the mesh
and the armature both at the origin. The rig is lifted by 0.4462 so the feet
rest on z = 0, and if that lift is applied before binding, `parent_set` writes a
compensating `matrix_parent_inverse` and the mesh binds that far below its own
bones. The legs then shatter into spikes. `01_rig_spider.py` binds at the
origin, forces an identity parent inverse, and lifts afterwards.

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
- No attack, hurt, death or turn clips. Idle and Walk only, as asked.
