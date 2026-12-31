"""Bake the six Ashen Choir enemies with a fourth, one-shot Death animation.

blender -b --factory-startup --disable-autoexec --python-exit-code 1 -P ashen_choir_deaths.py -- <AshenChoirUnity/Blender> <output folder>
Uses Blender 5.2 and the artist's original .blend sources. Leaves the sources untouched.
"""
import math
from pathlib import Path
import sys

import bpy
from mathutils import Vector


# Each row supplies the pose at impact. Axes on this rig are pitch forward, turn
# about vertical, and roll to the character's right, respectively. Values below are
# in degrees. Keep weapon gestures separate so long shafts come down broadside.
#                      contact, hips,        chest,       head,       right arm,     left arm,     right elbow, left elbow, right hand,   left hand
POSES = {
    # Buckle on the lead knee, roll forwards and let the two knives fan out.
    "CinderKnives": (10, (65, 23, 4), (26, -12, 3), (-15, 33, 9), (-55, 0, 51), (-66, -11, -34), (-18, 13, 4), (-16, -15, 2), (2, 6, 42), (18, 7, -54)),
    # Recoil into a seated fall. The crossbows splay to either side of the head.
    "Rotshot": (11, (-73, -14, 2), (-19, 8, -4), (8, -27, -2), (19, -2, 43), (8, 0, -56), (44, -15, 0), (36, 18, 0), (-44, 6, 20), (-22, -5, -27)),
    # Crumple behind the shield as the spear tips out to the right.
    "Tollguard": (12, (56, -10, -7), (31, 7, 2), (-13, -26, 9), (-39, -3, 19), (-51, 16, -34), (-25, 8, 0), (-35, -8, -7), (-15, -15, 64), (12, -16, -25)),
    # A heavy backward impact with a delayed axe drop.
    "IronAbbot": (12, (-65, 9, 4), (-25, 2, -1), (5, -17, 0), (16, 8, 32), (18, -14, -40), (30, -19, -3), (40, 23, -6), (-28, 6, 49), (-18, 19, 0)),
    # The caster loses lift and pitches past the staff.
    "FrostWick": (10, (68, 16, 6), (20, -14, 2), (-9, 30, 7), (-46, 5, 41), (-74, 15, -32), (-34, 15, -12), (-19, -15, 0), (-20, -4, 46), (16, -13, -18)),
    # Sink backwards as the spell hand reaches up and folds.
    "VeilMother": (12, (-72, -22, -5), (-18, 17, 5), (4, 18, -8), (14, 4, 39), (-8, 0, -54), (35, -21, 7), (39, 12, -11), (-15, 7, 57), (24, -14, 35)),
}


def ease(t):
    t = min(max(t, 0.0), 1.0)
    return t * t * (3 - 2 * t)


def pose(rig, mesh, idle, name, f):
    contact, hips, chest, head, right, left, re, le, rh, lh = POSES[name]
    start = 3 if name in ("IronAbbot", "Tollguard") else 2
    forward = 1 if hips[0] > 0 else -1
    t = min(1, max(0, (f - start) / (contact - start)))
    fall = t ** 1.65
    recoil = ease(f / start) * (1 - ease(t * 1.5))
    buckle = ease((f - start + 1) / (contact - start - 1))
    sweep = ease((f - 1) / (contact - 2))
    # The larger bodies land heavily and settle with less spring.
    bounce = math.sin(math.pi * min(1, max(0, (f - contact) / 3)))
    weight = 0.45 if name in ("IronAbbot", "Tollguard") else 1.0
    relax = ease((f - contact) / 3)
    bones = rig.pose.bones
    for b in bones:
        b.matrix_basis = idle[b.name]

    def turn(bone, angles, factor=1):
        r = bones[bone].rotation_euler
        for i, a in enumerate(angles):
            r[i] += math.radians(a * factor)

    turn("Hips", hips, fall)
    turn("Hips", (-4 * forward, 1, 1), recoil)
    turn("Hips", (-5 * forward, 1, 0), bounce * weight)
    turn("Chest", chest, buckle)
    turn("Chest", (-11, -5, 4), recoil)
    turn("Head", head, sweep)
    turn("Head", (-18, 8, 0), ease(f / 3) * (1 - ease(t * 2)))
    turn("Head", (7 * forward, -8, 0), relax)

    for side, arm, elbow, hand, outward in (("R", right, re, rh, 1), ("L", left, le, lh, -1)):
        arm_delay = 1 if side == "L" else 0
        swing = ease((f - 1 - arm_delay) / (contact - 2 - arm_delay))
        turn("Arm." + side, arm, swing)
        turn("Arm." + side, (-11, outward * 6, outward * 15), recoil)
        turn("Elbow." + side, elbow, sweep)
        turn("Elbow." + side, (-19, 0, 0), recoil)
        turn("Hand." + side, hand, ease((f - 3) / (contact - 3)))
        turn("Hand." + side, (4 * forward, 5, outward * 8), relax)
        if side == "L" and name == "VeilMother":
            turn("Arm.L", (-32, 0, -20), math.sin(math.pi * t))
        if side == "R" and name == "IronAbbot":
            turn("Hand.R", (17, 0, -14), math.sin(math.pi * t))

    # Counter-rotate the thighs as the hips tip. The front knee buckles first.
    if "Thigh1" in bones:
        for suffix, sign in (("-1", 1), ("1", -1)):
            knee = ease((f - start + sign) / 5)
            turn("Thigh" + suffix, (-34 - 6 * sign, 0, 5 * sign), knee)
            turn("Thigh" + suffix, (21 if forward > 0 else 31, 0, 3 * sign), fall)
            turn("Shin" + suffix, (66 + 9 * sign, 0, 0), knee)
            turn("Shin" + suffix, (-60 if forward > 0 else -34, 0, 0), fall)
            turn("Foot" + suffix, (-32 - 3 * sign, sign * 10, 0), knee)
            turn("Foot" + suffix, (13 if forward > 0 else 22, 0, 0), fall)

    # Ground the lowest skinned point of the changing silhouette before shrinking.
    # Z in model space is Y on the pose bones. Only the skeleton is animated.
    height = bones["Hips"].bone.head_local.z
    bones["Root"].location.z += height * forward * (0.22 * buckle + 0.43 * fall)
    bones["Root"].location.x += height * (0.13 if hips[1] > 0 else -0.13) * sweep
    bpy.context.view_layer.update()
    deformed = mesh.evaluated_get(bpy.context.evaluated_depsgraph_get()).data
    bottom = min(v.co.z for v in deformed.vertices)
    bones["Root"].location.y -= bottom * ease(f / 2)
    size = 1 - 0.99 * ease((f - 14) / 4)
    bones["Root"].location *= size
    bones["Root"].scale = (size,) * 3


def export(source, target, name):
    bpy.ops.wm.open_mainfile(filepath=str(source / (name + ".blend")), load_ui=False)
    scene = bpy.context.scene
    rig = scene.objects[name + "Rig"]
    mesh = scene.objects[name]
    assert scene.render.fps == 24 and rig.animation_data.action.name == "Idle"
    scene.frame_set(0)
    idle = {b.name: b.matrix_basis.copy() for b in rig.pose.bones}
    death = bpy.data.actions.new("Death")
    death.use_fake_user = True
    # Sample first with no bound action. Inserting keys while solving the floor
    # can cause Blender to re-evaluate earlier keys on the same dependency graph.
    rig.animation_data.action = None
    baked = []
    for frame in range(19):
        pose(rig, mesh, idle, name, frame)
        baked.append({b.name: b.matrix_basis.copy() for b in rig.pose.bones})
    rig.animation_data.action = death
    for frame, state in enumerate(baked):
        for bone in rig.pose.bones:
            bone.matrix_basis = state[bone.name]
            for prop in ("location", "rotation_euler", "scale"):
                bone.keyframe_insert(data_path=prop, frame=frame)
    # Other takes omit channels such as scale. Return them to the original pose.
    for bone in rig.pose.bones:
        bone.matrix_basis = idle[bone.name]
    rig.animation_data.action = bpy.data.actions["Idle"]
    scene.frame_set(0)
    bpy.ops.export_scene.fbx(
        filepath=str(target / (name + ".fbx")), object_types={"MESH", "ARMATURE"},
        apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
        add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True,
        bake_anim_use_nla_strips=False, bake_anim_simplify_factor=0.0,
    )


if __name__ == "__main__":
    source_path, output_path = (Path(p).resolve() for p in sys.argv[sys.argv.index("--") + 1:])
    output_path.mkdir(parents=True, exist_ok=True)
    for enemy in POSES:
        export(source_path, output_path, enemy)
