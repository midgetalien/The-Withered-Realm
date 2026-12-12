"""Targeted repair: take the rear legs off the top of the abdomen.

Run after 01_rig_spider.py and before 02_animate_spider.py:

    blender -b rig.blend -P 01b_fix_abdomen_weights.py -- --out fixed.blend

WHY THIS EXISTS

Meshy grew the rear pair of legs out of the abdomen rather than the
cephalothorax. Measured on the source GLB, the body vertices edge-adjacent to
R4 and L4 sit at glTF z -0.69..-0.26 (mean -0.45 and -0.48), while the waist is
around z -0.15 to -0.20 -- so the rear legs attach well behind it, on the
abdomen itself. The mesh is a single connected shell (1,502 unique positions,
one component), so there is no seam to separate leg from body.

Automatic weights therefore hand part of the abdomen roof to femur.R4 and
femur.L4, at weights up to 0.855. Every time a rear leg swings it drags that
patch with it and the surface folds into a triangular pinch.

WHAT THIS DOES, AND WHAT IT DELIBERATELY DOES NOT DO

It is a local patch, not a re-weight. An earlier attempt replaced the whole
weighting scheme with a global distance mask; that cleared the abdomen but
doubled the leg weight on the face, because the front legs attach alongside the
head (R1/L1 ring at z +0.33..+0.81) and no proximity rule can tell "near the
front leg" from "part of the front leg" on a continuous shell. Anything global
breaks one end of the spider to fix the other.

So: on the top band of the abdomen only, leg-bone weight is moved onto
``abdomen``/``body`` in proportion to what those bones already hold. The band is
feathered by a smoothstep over 0.10 units of height so there is no step at its
lower edge -- a hard edge there produces a visible notch where the rear leg
emerges. 38 of 2,425 vertices change; every other vertex keeps its weights
exactly.

The test is positional, so coincident UV-seam vertices are treated identically
and the shell cannot split along a seam.
"""

import argparse
import math
import sys

import bpy

TOP, BOT, RMIN = 0.30, 0.20, 0.42       # glTF height band, and minimum radius
SEG_PREFIXES = ('femur.', 'tibia.', 'tarsus.')
HOSTS = ('abdomen', 'body')


def parse_args():
    argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    ap = argparse.ArgumentParser()
    ap.add_argument('--out', required=True)
    ap.add_argument('--mesh', default='SmallSpider')
    return ap.parse_args(argv)


def band_factor(co):
    """1 inside the patch, 0 outside, smoothstepped across the feather."""
    gy = co.z                            # Blender z is glTF y
    r = math.hypot(co.x, -co.y)
    if r < RMIN or gy < BOT:
        return 0.0
    if gy >= TOP:
        return 1.0
    t = (gy - BOT) / (TOP - BOT)
    return t * t * (3 - 2 * t)


def main():
    args = parse_args()
    mesh = bpy.data.objects[args.mesh]
    groups = {g.name: g for g in mesh.vertex_groups}
    name_of = {g.index: g.name for g in mesh.vertex_groups}

    def weights(v):
        return {name_of[g.group]: g.weight for g in v.groups if g.weight > 1e-4}

    before = {v.index: weights(v) for v in mesh.data.vertices}
    full = feathered = 0

    for v in mesh.data.vertices:
        f = band_factor(v.co)
        if f <= 0.0:
            continue
        w = dict(before[v.index])
        leg = {n: x for n, x in w.items() if n.startswith(SEG_PREFIXES)}
        if not leg:
            continue
        moved = sum(x * f for x in leg.values())
        if moved < 1e-5:
            continue
        for n, x in leg.items():
            keep = x * (1.0 - f)
            if keep > 1e-5:
                w[n] = keep
            else:
                w.pop(n, None)
        host = {n: w.get(n, 0.0) for n in HOSTS}
        total = sum(host.values())
        if total < 1e-5:                 # nothing to hand it to: abdomen takes it
            host, total = {'abdomen': 1.0}, 1.0
        for n, x in host.items():
            w[n] = w.get(n, 0.0) + moved * x / total
        s = sum(w.values()) or 1.0
        w = {n: x / s for n, x in w.items()}

        for n in set(before[v.index]) | set(w):
            if n in groups:
                try:
                    groups[n].remove([v.index])
                except Exception:
                    pass
        for n, x in w.items():
            if x > 1e-5:
                groups[n].add([v.index], x, 'REPLACE')
        if f >= 0.999:
            full += 1
        else:
            feathered += 1

    after = {v.index: weights(v) for v in mesh.data.vertices}
    changed = sum(1 for i in before
                  if set(before[i]) != set(after[i])
                  or any(abs(before[i].get(k, 0) - after[i].get(k, 0)) > 1e-4
                         for k in set(before[i]) | set(after[i])))
    print(f'fully corrected {full}, feathered {feathered}, '
          f'changed {changed}, untouched {len(before) - changed}')
    assert all(len(after[i]) <= 4 for i in after), 'a vertex exceeded 4 influences'
    assert all(after[i] for i in after), 'a vertex was left unweighted'

    bpy.ops.wm.save_as_mainfile(filepath=bpy.path.abspath(args.out))


if __name__ == '__main__':
    main()
