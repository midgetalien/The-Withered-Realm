"""Phase 1: import Spider.glb and build the rig.

    blender --background --python animation/spider/scripts/01_rig_spider.py -- \
        --glb models/creatures/Spider.glb \
        --out animation/spider/exports/SmallSpider_rigged.blend

The source GLB is only read; nothing about it is changed.

What this produces
------------------
29 bones: root, body, abdomen, two fangs, and eight legs of femur/tibia/tarsus.
``root`` is a transform handle on the floor and does not deform; Unity drives
the character from it. The rig is lifted so the feet rest on z=0.

Weighting is not left to Blender's automatic weights alone. They are reshaped
by a continuous mask, and the mask is continuous on purpose: every version of
this that used hard regions produced a crease or a notch exactly on the region
boundary.

For each vertex, d is the distance to the nearest leg's three-bone chain, and

    s = smoothstep(FAR -> NEAR)(d)

is how much that vertex belongs to that leg: 1 on the leg itself, falling to 0
by FAR. Its own leg's bones are scaled by s, every other leg's bones by 0, and
body and abdomen by (1 - s). Distance to the leg chain is the right test
because it is what actually distinguishes a leg from the body; radius and angle
do not, which is how the first version of this handed the top of the abdomen to
femur.R4 and femur.L4 (see "The deformation bug" in the README).

Two further corrections:

- Split UV seams. The mesh has 2,425 vertices for 1,502 unique positions.
  Coincident pairs given different weights pull apart, opening a crack across
  the abdomen. Weights are averaged over each cluster of coincident vertices.
- Unity skins at most four bones per vertex, so weights are limited to four and
  renormalised.

Binding happens with the mesh and armature both at the origin. If the armature
is lifted first, parent_set writes a compensating parent-inverse matrix and the
mesh binds offset from its own bones, which tears the legs apart.
"""

import argparse
import math
import os
import sys
from collections import defaultdict

import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from spider_common import (BODY, FANGS, FLOOR_Y, JOINTS, LEG_SEGMENTS, LEGS,
                           MESH_NAME, RIG_NAME, g2b)

SEG_PREFIXES = ('femur.', 'tibia.', 'tarsus.')
NEAR, FAR = 0.13, 0.30      # fully leg / fully body, in model units


def parse_args():
    argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    ap = argparse.ArgumentParser()
    ap.add_argument('--glb', required=True)
    ap.add_argument('--out', required=True)
    ap.add_argument('--keep-origin', action='store_true',
                    help='leave the pivot where the GLB has it instead of '
                         'lifting the rig so the feet rest on z=0')
    return ap.parse_args(argv)


def import_glb(path):
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj, do_unlink=True)
    bpy.ops.import_scene.gltf(filepath=path)
    meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    if len(meshes) != 1:
        raise RuntimeError(f'expected one mesh in {path}, found {len(meshes)}')
    mesh = meshes[0]
    mesh.name, mesh.data.name = MESH_NAME, MESH_NAME + 'Mesh'
    if mesh.parent is not None:
        world = mesh.matrix_world.copy()
        mesh.parent = None
        mesh.matrix_world = world
    for obj in list(bpy.context.scene.objects):
        if obj.type == 'EMPTY':
            bpy.data.objects.remove(obj, do_unlink=True)
    bpy.ops.object.select_all(action='DESELECT')
    mesh.select_set(True)
    bpy.context.view_layer.objects.active = mesh
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return mesh


def build_armature():
    data = bpy.data.armatures.new(RIG_NAME + 'Armature')
    arm = bpy.data.objects.new(RIG_NAME, data)
    bpy.context.collection.objects.link(arm)
    bpy.ops.object.select_all(action='DESELECT')
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='EDIT')
    eb = data.edit_bones

    def bone(name, head, tail, parent=None, connect=False):
        b = eb.new(name)
        b.head, b.tail = g2b(head), g2b(tail)
        if parent is not None:
            b.parent, b.use_connect = parent, connect
        return b

    root = bone('root', BODY['root'], (0.0, FLOOR_Y + 0.18, 0.0))
    body = bone('body', BODY['hips'], BODY['thorax_tip'], root)
    bone('abdomen', BODY['hips'], BODY['abdomen_tip'], body)
    for side, f in FANGS.items():
        bone(f'fang.{side}', f['head'], f['tail'], body)
    for leg, j in JOINTS.items():
        parent = body
        for seg, a, b in LEG_SEGMENTS:
            parent = bone(f'{seg}.{leg}', j[a], j[b], parent, connect=(seg != 'femur'))

    bpy.ops.armature.select_all(action='SELECT')
    bpy.ops.armature.calculate_roll(type='GLOBAL_POS_Z')
    bpy.ops.object.mode_set(mode='OBJECT')
    data.bones['root'].use_deform = False
    return arm


def seg_distance(p, a, b):
    ab = b - a
    t = 0.0 if ab.length_squared == 0 else max(0.0, min(1.0, (p - a).dot(ab) / ab.length_squared))
    return (p - (a + ab * t)).length


def bind_and_fix(mesh, arm):
    """Bind, then reshape the automatic weights with a continuous leg mask.

    Mesh-local and armature-local coordinates share a frame here, so bone
    head_local/tail_local can be compared with vertex coordinates directly.
    """
    bpy.ops.object.select_all(action='DESELECT')
    mesh.select_set(True)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.parent_set(type='ARMATURE_AUTO')
    mesh.matrix_parent_inverse = Matrix.Identity(4)
    mesh.location = (0.0, 0.0, 0.0)
    bpy.context.view_layer.update()

    chain = {leg: [(arm.data.bones[f'{s}.{leg}'].head_local,
                    arm.data.bones[f'{s}.{leg}'].tail_local)
                   for s in ('femur', 'tibia', 'tarsus')] for leg in LEGS}
    bone_seg = {b.name: (b.head_local, b.tail_local)
                for b in arm.data.bones if b.use_deform}
    groups = {g.name: g for g in mesh.vertex_groups}
    name_of = {g.index: g.name for g in mesh.vertex_groups}

    for v in mesh.data.vertices:
        p = v.co
        d, leg = min((min(seg_distance(p, a, b) for a, b in chain[k]), k) for k in LEGS)
        t = max(0.0, min(1.0, (FAR - d) / (FAR - NEAR)))
        s = t * t * (3 - 2 * t)
        gx, gy, gz = p.x, p.z, -p.y
        r = math.hypot(gx, gz)
        ang = math.degrees(math.atan2(gz, gx)) % 360
        fang_zone = (76 <= ang <= 106 and 0.42 <= r <= 0.80 and gy < 0.26)
        own = {f'{sg}.{leg}' for sg in ('femur', 'tibia', 'tarsus')}

        new = {}
        for g in v.groups:
            n, w = name_of[g.group], g.weight
            if w <= 1e-5:
                continue
            if n.startswith(SEG_PREFIXES):
                new[n] = w * s if n in own else 0.0
            elif n.startswith('fang.'):
                new[n] = w if fang_zone else 0.0
            else:
                new[n] = w * (1.0 - s)
        total = sum(new.values())
        if total < 1e-5:                      # nothing survived: nearest bones
            pool = (own | {'body', 'abdomen'}) if s > 0.5 else {'body', 'abdomen'}
            near = sorted((seg_distance(p, *bone_seg[b]), b) for b in pool)[:2]
            inv = [(1.0 / max(dd, 1e-4), b) for dd, b in near]
            tt = sum(w for w, _ in inv)
            new, total = {b: w / tt for w, b in inv}, 1.0
        for g in list(v.groups):
            groups[name_of[g.group]].remove([v.index])
        for n, w in new.items():
            if w > 1e-5:
                groups[n].add([v.index], w / total, 'REPLACE')

    bpy.ops.object.select_all(action='DESELECT')
    mesh.select_set(True)
    bpy.context.view_layer.objects.active = mesh
    bpy.ops.object.vertex_group_normalize_all(lock_active=False)
    bpy.ops.object.mode_set(mode='WEIGHT_PAINT')
    bpy.ops.object.vertex_group_smooth(group_select_mode='ALL', factor=0.35, repeat=2)
    bpy.ops.object.mode_set(mode='OBJECT')

    # coincident vertices must share weights or the shell splits at UV seams
    buckets = defaultdict(list)
    for v in mesh.data.vertices:
        buckets[(round(v.co.x, 5), round(v.co.y, 5), round(v.co.z, 5))].append(v.index)
    by_index = {g.index: g for g in mesh.vertex_groups}
    for idxs in (ix for ix in buckets.values() if len(ix) > 1):
        acc = defaultdict(float)
        for i in idxs:
            for g in mesh.data.vertices[i].groups:
                acc[g.group] += g.weight
        avg = {k: w / len(idxs) for k, w in acc.items() if w / len(idxs) > 1e-5}
        total = sum(avg.values()) or 1.0
        for i in idxs:
            for g in list(mesh.data.vertices[i].groups):
                by_index[g.group].remove([i])
            for k, w in avg.items():
                by_index[k].add([i], w / total, 'REPLACE')

    bpy.ops.object.vertex_group_limit_total(limit=4)   # Unity skins 4 bones
    bpy.ops.object.vertex_group_normalize_all(lock_active=False)


def main():
    args = parse_args()
    mesh = import_glb(bpy.path.abspath(args.glb))
    arm = build_armature()
    arm.location = (0.0, 0.0, 0.0)      # bind with mesh and rig coincident
    bind_and_fix(mesh, arm)
    if not args.keep_origin:
        mesh.location = (0.0, 0.0, 0.0)        # the mesh follows its parent
        arm.location = (0.0, 0.0, -FLOOR_Y)
    bpy.context.view_layer.update()

    unweighted = sum(1 for v in mesh.data.vertices
                     if not [g for g in v.groups if g.weight > 1e-4])
    print(f'[rig] {len(arm.data.bones)} bones, {unweighted} unweighted vertices')
    bpy.ops.wm.save_as_mainfile(filepath=bpy.path.abspath(args.out))
    print(f'[rig] saved {args.out}')


if __name__ == '__main__':
    main()
