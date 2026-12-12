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

Weighting is not left to Blender's automatic weights alone. Three corrections
are applied afterwards, each of which fixed a defect that was visible when
the rig was posed:

1. Cross-leg bleed. At this resolution two legs pass within a few centimetres
   of each other, so heat weighting gives one leg influence over its
   neighbour. Vertices inside one leg's angular wedge have the other legs
   removed.
2. Body capture. With eight femurs and two fangs surrounding it, the body bone
   won only 18 vertices and the legs dragged the shell around with them.
   Vertices inside the body are restricted to body/abdomen.
3. Split UV seams. The mesh has 2,425 vertices for 1,502 unique positions.
   Coincident pairs received different weights and pulled apart, opening a
   visible crack across the abdomen. Weights are averaged across every
   cluster of coincident vertices.
"""

import argparse
import math
import os
import sys
from collections import defaultdict

import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from spider_common import (BODY, FANGS, FLOOR_Y, JOINTS, LEG_SEGMENTS, LEGS,
                           MESH_NAME, RIG_NAME, b2g, g2b, leg_of_point)

SEG_PREFIXES = ('femur.', 'tibia.', 'tarsus.')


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

    # Roll every bone so its local Z points up. The knee then bends about
    # local X, which keeps the baked curves readable.
    bpy.ops.armature.select_all(action='SELECT')
    bpy.ops.armature.calculate_roll(type='GLOBAL_POS_Z')
    bpy.ops.object.mode_set(mode='OBJECT')
    data.bones['root'].use_deform = False
    return arm


def allowed_bones(co):
    """Which bones may influence a vertex, by region. None = leave alone."""
    gx, gy, gz = b2g(co)
    r = math.hypot(gx, gz)
    ang = math.degrees(math.atan2(gz, gx)) % 360
    if 76 <= ang <= 106 and 0.42 <= r <= 0.80 and gy < 0.26:
        return {'fang.L', 'fang.R', 'body'}          # chelicerae cluster
    if r < 0.34:
        return {'body', 'abdomen'}                   # solidly inside the body
    leg = leg_of_point(co, inner=0.45)
    if leg is not None and r > 0.45:
        return {f'{p}{leg}' for p in SEG_PREFIXES} | {'body'}
    return None                                      # transition band


def seg_distance(p, a, b):
    ab = b - a
    t = 0.0 if ab.length_squared == 0 else max(0.0, min(1.0, (p - a).dot(ab) / ab.length_squared))
    return (p - (a + ab * t)).length


def bind_and_fix(mesh, arm):
    bpy.ops.object.select_all(action='DESELECT')
    mesh.select_set(True)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.parent_set(type='ARMATURE_AUTO')

    groups = {g.name: g for g in mesh.vertex_groups}
    mw = mesh.matrix_world

    # (1) and (2): restrict each region to the bones that belong to it
    for v in mesh.data.vertices:
        allow = allowed_bones(mw @ v.co)
        if allow is None:
            continue
        for name, vg in groups.items():
            if name in allow:
                continue
            try:
                vg.weight(v.index)
            except RuntimeError:
                continue
            vg.remove([v.index])

    # anything left with no weight gets the two nearest allowed bones
    deform = {b.name: (arm.matrix_world @ b.head_local, arm.matrix_world @ b.tail_local)
              for b in arm.data.bones if b.use_deform}
    for v in mesh.data.vertices:
        if [g for g in v.groups if g.weight > 1e-4]:
            continue
        p = mw @ v.co
        allow = (allowed_bones(p) or set(deform)) & set(deform)
        near = sorted((seg_distance(p, *deform[n]), n) for n in allow)[:2]
        inv = [(1.0 / max(d, 1e-4), n) for d, n in near]
        total = sum(w for w, _ in inv)
        for w, n in inv:
            groups[n].add([v.index], w / total, 'REPLACE')

    bpy.ops.object.select_all(action='DESELECT')
    mesh.select_set(True)
    bpy.context.view_layer.objects.active = mesh
    bpy.ops.object.vertex_group_normalize_all(lock_active=False)
    bpy.ops.object.mode_set(mode='WEIGHT_PAINT')
    bpy.ops.object.vertex_group_smooth(group_select_mode='ALL', factor=0.5, repeat=2)
    bpy.ops.object.mode_set(mode='OBJECT')

    # (3): coincident vertices must share weights or the shell splits open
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
