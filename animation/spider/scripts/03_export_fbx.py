"""Phase 3: export the animated spider as a Unity-ready FBX.

    blender --background --python animation/spider/scripts/03_export_fbx.py -- \
        --blend animation/spider/exports/SmallSpider_rigged.blend \
        --out animation/spider/exports/SmallSpider_animated.fbx

Both actions are written as FBX takes, so Unity imports SpiderWalk and
SpiderIdle as separate clips off one file.

The settings that matter, and why:

add_leaf_bones=False
    Blender otherwise appends a childless tip bone to every chain. Unity
    imports them as real bones, which inflates the skeleton and confuses
    anything that walks it by name.
primary_bone_axis='Y', secondary_bone_axis='X'
    Matches how the bones were rolled, so the baked curves survive the trip.
armature_nodetype='NULL'
    Keeps the armature from arriving as a deforming node of its own.
apply_scale_options='FBX_SCALE_NONE'
    Leaves scale to Unity's import settings rather than baking a factor in.
embed_textures=True
    The three 2048px maps live inside the source GLB, not as loose files, so
    embedding them is the only way the FBX arrives looking like the spider.
    It is most of the file size.
"""

import argparse
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from spider_common import MESH_NAME, RIG_NAME


def parse_args():
    argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    ap = argparse.ArgumentParser()
    ap.add_argument('--blend', required=True)
    ap.add_argument('--out', required=True)
    return ap.parse_args(argv)


def main():
    args = parse_args()
    bpy.ops.wm.open_mainfile(filepath=bpy.path.abspath(args.blend))

    mesh, arm = bpy.data.objects[MESH_NAME], bpy.data.objects[RIG_NAME]
    bpy.ops.object.select_all(action='DESELECT')
    mesh.select_set(True)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm

    out = bpy.path.abspath(args.out)
    os.makedirs(os.path.dirname(out), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=out,
        use_selection=True,
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_NONE',
        axis_forward='-Z', axis_up='Y',
        object_types={'ARMATURE', 'MESH'},
        use_mesh_modifiers=False,
        mesh_smooth_type='FACE',
        add_leaf_bones=False,
        primary_bone_axis='Y', secondary_bone_axis='X',
        armature_nodetype='NULL',
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=True,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
        path_mode='COPY',
        embed_textures=True,
    )
    print(f'[export] {out} ({os.path.getsize(out)} bytes)')
    print(f'[export] takes: {[a.name for a in bpy.data.actions]}')


if __name__ == '__main__':
    main()
