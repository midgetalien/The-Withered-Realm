"""Shared data and helpers for the Weblands small-spider rig.

Every number in JOINTS was measured from models/creatures/Spider.glb rather
than eyeballed. Leg vertices were grouped into 17-degree wedges around the
body axis and the centroid of each wedge taken in radial bands; all eight
legs show the same profile -- out and slightly down from the body, up to a
raised knee at about r=0.56, then down to a foot on the floor plane. That
is what gives three bones per leg, which is also as much as 3,000 triangles
can carry.

Coordinates here are in the GLB's own glTF space (Y up, +Z toward the head),
so they can be checked directly against the source model. Blender is Z up,
and its glTF importer maps (x, y, z) to (x, -z, y); g2b() does that.
"""

import math

try:
    from mathutils import Vector
except ImportError:                       # allows importing outside Blender
    Vector = None

FLOOR_Y = -0.4462                         # every foot rests on this plane

JOINTS = {
    'R1': dict(hip=(+0.1380, +0.0988, +0.2480), knee=(+0.2099, -0.0597, +0.4996),
               ankle=(+0.4066, -0.1994, +0.7310), foot=(+0.4414, -0.4462, +0.9325)),
    'L1': dict(hip=(-0.1644, +0.0779, +0.2281), knee=(-0.2243, -0.0615, +0.4892),
               ankle=(-0.4159, -0.2038, +0.7267), foot=(-0.4833, -0.4462, +0.9168)),
    'R2': dict(hip=(+0.2879, -0.1607, +0.1305), knee=(+0.4889, -0.0567, +0.3037),
               ankle=(+0.7091, -0.1740, +0.4046), foot=(+0.8522, -0.4462, +0.5408)),
    'L2': dict(hip=(-0.2920, -0.1680, +0.1203), knee=(-0.4883, -0.0714, +0.2812),
               ankle=(-0.7271, -0.1735, +0.3863), foot=(-0.8980, -0.4462, +0.4798)),
    'R3': dict(hip=(+0.2715, -0.1355, -0.0133), knee=(+0.5543, -0.0311, -0.0002),
               ankle=(+0.8097, -0.2099, -0.0471), foot=(+0.9492, -0.4462, -0.0626)),
    'L3': dict(hip=(-0.2655, -0.1193, -0.0274), knee=(-0.5503, -0.0271, -0.0317),
               ankle=(-0.7956, -0.1934, -0.1156), foot=(-0.9494, -0.4462, -0.1495)),
    'R4': dict(hip=(+0.2238, -0.1010, -0.1970), knee=(+0.4389, -0.0395, -0.3837),
               ankle=(+0.5933, -0.1587, -0.5723), foot=(+0.7258, -0.4462, -0.7562)),
    'L4': dict(hip=(-0.2261, -0.0555, -0.1781), knee=(-0.4291, -0.0232, -0.3982),
               ankle=(-0.5735, -0.1551, -0.5835), foot=(-0.7186, -0.4462, -0.7725)),
}

LEGS = ['R1', 'L1', 'R2', 'L2', 'R3', 'L3', 'R4', 'L4']

# Angular centre of each leg, degrees anticlockwise from +X in the glTF XZ
# plane. Used to decide which vertices belong to which leg.
LEG_ANGLE = {'R1': 64, 'L1': 118, 'R2': 31, 'L2': 151,
             'R3': 356, 'L3': 189, 'R4': 314, 'L4': 228}

# Alternating tetrapod: these four swing while the other four carry the body.
SWING_SET_A = {'R1', 'L2', 'R3', 'L4'}

LEG_SEGMENTS = (('femur', 'hip', 'knee'),
                ('tibia', 'knee', 'ankle'),
                ('tarsus', 'ankle', 'foot'))

BODY = dict(
    root=(0.0, FLOOR_Y, 0.0),
    hips=(0.0, -0.10, -0.05),
    thorax_tip=(0.0, -0.06, +0.34),
    abdomen_tip=(0.0, +0.02, -0.42),
)

FANGS = dict(
    L=dict(head=(-0.055, +0.02, +0.50), tail=(-0.075, -0.24, +0.66)),
    R=dict(head=(+0.045, +0.02, +0.50), tail=(+0.060, -0.24, +0.66)),
)

# How far each foot is drawn in, radially, for the animation's neutral stance.
# The bind pose has the front legs nearly straight, so without this the IK
# solver pushes their knees through the flip point mid-stride. Pulling them in
# gives the knee room to stay above the hip-to-foot line.
STANCE_PULL = {'R1': 0.30, 'L1': 0.30, 'R2': 0.16, 'L2': 0.16,
               'R3': 0.10, 'L3': 0.10, 'R4': 0.12, 'L4': 0.12}

MESH_NAME = 'SmallSpider'
RIG_NAME = 'SmallSpiderRig'


def g2b(p):
    """glTF (x, y, z) -> Blender (x, -z, y)."""
    return Vector((p[0], -p[2], p[1]))


def b2g(co):
    """Blender vector -> glTF (x, y, z)."""
    return (co.x, co.z, -co.y)


def leg_of_point(co, inner=0.42, spread=26.0):
    """Which leg a Blender-space point belongs to, or None for the body."""
    gx, _, gz = b2g(co)
    if math.hypot(gx, gz) < inner:
        return None
    ang = math.degrees(math.atan2(gz, gx)) % 360
    best, best_d = None, 999.0
    for leg, centre in LEG_ANGLE.items():
        d = abs((ang - centre + 180) % 360 - 180)
        if d < best_d:
            best, best_d = leg, d
    return best if best_d < spread else None


def all_fcurves(action):
    """Blender 5 moved fcurves into action layers/strips/channelbags."""
    if hasattr(action, 'fcurves'):
        return list(action.fcurves)
    out = []
    for layer in action.layers:
        for strip in layer.strips:
            for bag in getattr(strip, 'channelbags', []):
                out.extend(bag.fcurves)
    return out
