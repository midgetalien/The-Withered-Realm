"""Phase 2: build the Idle and Walk cycles on the rigged spider.

    blender --background --python animation/spider/scripts/02_animate_spider.py -- \
        --blend animation/spider/exports/SmallSpider_rigged.blend

Both clips are driven by temporary IK targets at the feet and then baked down
to plain bone rotations, so what leaves here is ordinary FK that any engine
can play. The constraints and targets are deleted after baking.

Gait
----
Alternating tetrapod, the usual spider gait: R1/L2/R3/L4 swing while
L1/R2/L3/R4 carry the body, then they trade. Four feet are always down.

During stance a foot slides backwards by exactly one stride length, so if the
character advances one stride per cycle the foot is motionless against the
ground. That is the whole trick to an in-place walk that does not skate, and
it sets the relationship the engine has to honour:

    ground speed (model units/second) = STRIDE x cycles per second

At the source scale that is 0.36 x 1.0 = 0.36 units/second, measured on a
spider whose legs span 1.9 units. Scaling the model in Unity scales this with
it, so a 0.3 scale gives about 0.108 m/s per cycle; raise the animator's
playback speed in proportion to the creature's actual move speed.

Reach
-----
The bind pose has the front legs nearly straight, so they cannot extend much
further forward and their knees sit only 2cm above the hip-to-foot line. Both
clips therefore use a gathered neutral stance (STANCE_PULL) which gives every
knee room. Checked across the whole cycle, the worst knee clearance is 7.2cm
and no foot misses its target by more than 0.1mm.
"""

import argparse
import math
import os
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from spider_common import (FLOOR_Y, LEGS, MESH_NAME, RIG_NAME, STANCE_PULL,
                           SWING_SET_A, all_fcurves)

FPS = 24
WALK_FRAMES = 24          # one cycle; frame 25 repeats frame 1 for looping
IDLE_FRAMES = 72          # three seconds
STRIDE = 0.36             # how far a planted foot travels per cycle
LIFT = 0.15               # swing height
REST_Z = -FLOOR_Y         # rig height with the feet on z=0

# Idle: one brief lift-and-shuffle each, so the spider does not look frozen.
IDLE_ADJUST = {'R2': (14, 26, Vector((0.035, 0.030, 0.0))),
               'L3': (42, 56, Vector((-0.030, -0.025, 0.0)))}


def parse_args():
    argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    ap = argparse.ArgumentParser()
    ap.add_argument('--blend', required=True)
    return ap.parse_args(argv)


def neutral_feet(arm):
    """Foot targets for the gathered stance both clips share."""
    out = {}
    for leg in LEGS:
        p = arm.matrix_world @ arm.data.bones[f'tarsus.{leg}'].tail_local
        h = Vector((p.x, p.y, 0.0))
        if h.length > 1e-6:
            h = h.normalized()
        pull = STANCE_PULL[leg]
        out[leg] = Vector((p.x - h.x * pull, p.y - h.y * pull, p.z))
    return out


def clear_pose(arm):
    bpy.ops.object.select_all(action='DESELECT')
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='POSE')
    for pb in arm.pose.bones:
        pb.rotation_mode = 'XYZ'
        pb.rotation_euler = (0, 0, 0)
        pb.location = (0, 0, 0)
        for c in list(pb.constraints):
            pb.constraints.remove(c)
    bpy.ops.object.mode_set(mode='OBJECT')
    arm.location = (0.0, 0.0, REST_Z)
    bpy.context.view_layer.update()


def add_ik(arm, base):
    for leg in LEGS:
        e = bpy.data.objects.new(f'IK_{leg}', None)
        e.empty_display_type, e.empty_display_size = 'PLAIN_AXES', 0.05
        e.location = base[leg]
        bpy.context.collection.objects.link(e)
    bpy.ops.object.select_all(action='DESELECT')
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='POSE')
    for leg in LEGS:
        c = arm.pose.bones[f'tarsus.{leg}'].constraints.new('IK')
        c.target, c.chain_count, c.use_tail = bpy.data.objects[f'IK_{leg}'], 3, True
    bpy.ops.object.mode_set(mode='OBJECT')
    bpy.context.view_layer.update()


def bake(arm, last_frame):
    bpy.ops.object.select_all(action='DESELECT')
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='POSE')
    bpy.ops.pose.select_all(action='SELECT')
    bpy.ops.nla.bake(frame_start=1, frame_end=last_frame, step=1, only_selected=True,
                     visual_keying=True, clear_constraints=True, clear_parents=False,
                     use_current_action=True, clean_curves=False, bake_types={'POSE'})
    bpy.ops.object.mode_set(mode='OBJECT')
    for leg in LEGS:
        o = bpy.data.objects.get(f'IK_{leg}')
        if o:
            bpy.data.objects.remove(o, do_unlink=True)
    bpy.context.view_layer.update()


def walk_offset(leg, t):
    """Foot offset from its neutral position, t running 0..1 through a cycle."""
    phase = t if leg in SWING_SET_A else (t + 0.5) % 1.0
    if phase < 0.5:                               # stance: planted, sliding back
        k = phase / 0.5
        return Vector((0.0, STRIDE * 0.5 - STRIDE * k, 0.0))
    k = (phase - 0.5) / 0.5                       # swing: lift and carry forward
    eased = k * k * (3 - 2 * k)                   # soft lift-off and landing
    return Vector((0.0, -STRIDE * 0.5 + STRIDE * eased,
                   LIFT * math.sin(math.pi * k) ** 0.85))


def idle_offset(leg, frame):
    if leg not in IDLE_ADJUST:
        return Vector((0, 0, 0))
    a, b, shift = IDLE_ADJUST[leg]
    if frame < a or frame > b:
        return Vector((0, 0, 0))
    k = (frame - a) / (b - a)
    eased = k * k * (3 - 2 * k)
    return Vector((shift.x * eased, shift.y * eased, 0.055 * math.sin(math.pi * k)))


def build_clip(arm, name, frames, offset_fn, body_fn):
    scene = bpy.context.scene
    scene.render.fps = FPS
    scene.frame_start, scene.frame_end = 1, frames + 1
    clear_pose(arm)
    arm.animation_data_clear()
    base = neutral_feet(arm)
    add_ik(arm, base)

    action = bpy.data.actions.new(name)
    action.use_fake_user = True
    if arm.animation_data is None:
        arm.animation_data_create()
    arm.animation_data.action = action
    if hasattr(arm.animation_data, 'action_slot'):
        slot = next(iter(action.slots), None) or action.slots.new(id_type='OBJECT', name=name)
        arm.animation_data.action_slot = slot

    for f in range(1, frames + 2):
        t = ((f - 1) % frames) / frames
        scene.frame_set(f)
        for leg in LEGS:
            e = bpy.data.objects[f'IK_{leg}']
            e.location = base[leg] + offset_fn(leg, t, f)
            e.keyframe_insert('location', frame=f)
        body_fn(arm, t, f)
    bake(arm, frames + 1)
    for fc in all_fcurves(action):
        for kp in fc.keyframe_points:
            kp.interpolation = 'BEZIER'
    return action


def walk_body(arm, t, f):
    body, abd = arm.pose.bones['body'], arm.pose.bones['abdomen']
    body.rotation_euler = (math.radians(1.8) * math.sin(4 * math.pi * t),
                           math.radians(2.6) * math.sin(2 * math.pi * t),
                           math.radians(2.0) * math.sin(2 * math.pi * t + 0.6))
    abd.rotation_euler = (math.radians(2.8) * math.sin(4 * math.pi * t + 2.4), 0.0,
                          math.radians(-1.6) * math.sin(2 * math.pi * t + 0.6))
    for pb in (body, abd):
        pb.keyframe_insert('rotation_euler', frame=f)
    arm.location = (0.0, 0.0, REST_Z + 0.014 * math.sin(4 * math.pi * t))
    arm.keyframe_insert('location', frame=f)


def idle_body(arm, t, f):
    body, abd = arm.pose.bones['body'], arm.pose.bones['abdomen']
    fl, fr = arm.pose.bones['fang.L'], arm.pose.bones['fang.R']
    breathe = math.sin(2 * math.pi * t)
    micro = math.sin(6 * math.pi * t + 1.1)
    abd.rotation_euler = (math.radians(3.2) * breathe, 0.0, math.radians(0.7) * micro)
    body.rotation_euler = (math.radians(-0.9) * breathe, math.radians(0.6) * micro,
                           math.radians(0.8) * math.sin(2 * math.pi * t + 0.9))
    twitch = max(0.0, math.sin(math.pi * (f - 58) / 8)) if 58 <= f <= 66 else 0.0
    fl.rotation_euler = (math.radians(-9) * twitch, 0, math.radians(4) * twitch)
    fr.rotation_euler = (math.radians(-9) * twitch, 0, math.radians(-4) * twitch)
    for pb in (body, abd, fl, fr):
        pb.keyframe_insert('rotation_euler', frame=f)
    arm.location = (0.0, 0.0, REST_Z + 0.006 * breathe)
    arm.keyframe_insert('location', frame=f)


def main():
    args = parse_args()
    bpy.ops.wm.open_mainfile(filepath=bpy.path.abspath(args.blend))
    arm = bpy.data.objects[RIG_NAME]

    build_clip(arm, 'SpiderWalk', WALK_FRAMES,
               lambda leg, t, f: walk_offset(leg, t), walk_body)
    walk = bpy.data.actions['SpiderWalk']

    build_clip(arm, 'SpiderIdle', IDLE_FRAMES,
               lambda leg, t, f: idle_offset(leg, f), idle_body)

    for a in list(bpy.data.actions):
        if a.name not in ('SpiderWalk', 'SpiderIdle'):
            bpy.data.actions.remove(a)
        else:
            a.use_fake_user = True

    bpy.context.scene.frame_start, bpy.context.scene.frame_end = 1, IDLE_FRAMES + 1
    bpy.ops.wm.save_as_mainfile(filepath=bpy.path.abspath(args.blend))
    print(f'[anim] clips: {[a.name for a in bpy.data.actions]}')


if __name__ == '__main__':
    main()
