"""Bake each Wild Hunt death in place without a gameplay root displacement.

blender -b --factory-startup --python-exit-code 1 -P wild_hunt_deaths.py -- <WildHuntUnity/Blender> <output-dir>
Requires Blender 5.2 and the six source .blend files in the supplied Wild Hunt pack.
"""
import math
import sys
from pathlib import Path

import bpy
import numpy as np
from mathutils import Euler, Matrix, Vector


def smooth(start, stop, f):
    t = min(1, max(0, (f - start) / (stop - start)))
    return t * t * (3 - 2 * t)


def lowest(mesh):
    evaluated = mesh.evaluated_get(bpy.context.evaluated_depsgraph_get())
    xyz = np.empty(len(evaluated.data.vertices) * 3, dtype=np.float32)
    evaluated.data.vertices.foreach_get("co", xyz)
    up = evaluated.matrix_world[2]
    return float((xyz.reshape(-1, 3) @ up.xyz + up.w).min())


def pose(name, rig, mesh, f, start_pose):
    # Each bone in this pack points up, regardless of its anatomical direction.
    # Express our relative rotations in the model's reference axes.
    bones = rig.pose.bones

    def turn(key, pitch=0, roll=0, yaw=0):
        bone = bones[key]
        basis = bone.bone.matrix_local.to_quaternion()
        delta = Euler(tuple(math.radians(a) for a in (pitch, roll, yaw))).to_quaternion()
        rotation = basis.inverted() @ delta @ basis
        bone.matrix_basis = Matrix.LocRotScale(bone.location, rotation, bone.scale)

    for bone in bones:
        bone.matrix_basis = Matrix.Identity(4)
    recoil = smooth(0, 3, f) - smooth(3, 7, f)
    snap = smooth(7, 9, f) - smooth(9, 12, f)
    end = smooth(12, 18, f)
    lift = 0
    if name == "Pitweaver":
        # Draw all eight legs inward in a travelling wave. The pincers close last.
        turn("Body", -8 * recoil + 6 * snap, -6 * recoil, -8 * smooth(2, 11, f))
        turn("Maw", -12 * recoil + 7 * snap)
        for side, sign in (("R", -1), ("L", 1)):
            turn("Pincer" + str(sign), 0, 0, sign * (19 * recoil - 29 * smooth(5, 12, f)))
            for i in range(4):
                delay = 0.5 * i + (sign + 1) * 0.35
                fold = smooth(1 + delay, 9 + delay, f)
                key = "Leg%d.%s" % (i, side)
                turn(key, 0, sign * (-31 * fold + 2 * recoil), sign * (i - 1.5) * 8 * fold)
                turn(key + "Tip", 0, sign * 78 * fold)
    elif name == "Veilskate":
        # Hit the ground nose-first. The fins lose lift, flare, then flatten.
        descent = min(1, f / 10)
        lift = 0.67 * (1 - descent * descent) + 0.045 * (smooth(10, 11, f) - smooth(11, 13, f))
        dive = smooth(0, 7, f) - smooth(7, 12, f)
        turn("Body", 13 * dive, -11 * dive, 9 * descent)
        for sign in (-1, 1):
            flair = smooth(2, 8, f) - smooth(8, 13, f)
            turn("Wing" + str(sign), -6 * dive, sign * (7 * recoil - 48 * flair - 1 * descent), sign * 13 * descent)
        for i in range(8):
            curl = smooth(1 + i * 0.45, 8 + i * 0.45, f)
            turn("Tail%d" % i, curl * (5 + 5 * dive), 0, 12 * curl)
    else:
        # Front and rear knees hinge in opposite directions. Each species has
        # its own fall side, contact timing, neck response and tail follow-through.
        if name == "Cindermaw":
            # The forelegs give way first, then the flank hits and the jaw goes slack.
            fore, rear = smooth(1, 7, f), smooth(4, 10, f)
            roll, head, tail, splay = 57 * smooth(2, 10, f) - 6 * snap, 17, -12, 14
        elif name == "Goreplough":
            # A heavy, short kneeling collapse with a single tusk rebound.
            fore, rear = smooth(2, 8, f), smooth(5, 11, f)
            roll, head, tail, splay = -9 * smooth(3, 10, f), 11, 6, 22
        elif name == "Spinebile":
            # Low belly drop, legs splay wide, poison tail curls after impact.
            fore, rear = smooth(3, 8, f), smooth(1, 6, f)
            roll, head, tail, splay = 10 * recoil - 6 * rear, 7, 21, 35
        elif name == "Rimehart":
            # Buckle at the haunches, then tip the antlers down and to one side.
            fore, rear = smooth(5, 11, f), smooth(1, 8, f)
            roll, head, tail, splay = -46 * smooth(4, 12, f), 29, 9, 15
        else:
            raise ValueError(name)
        turn("Body", (fore - rear) * 18 - 4 * recoil, roll, roll * 0.16)
        turn("Skull", -13 * recoil + head * fore - 5 * snap, 0, -roll * 0.48)
        turn("Jaw", 9 * recoil + 12 * fore)
        for i in range(6):
            drag = smooth(2 + i * 0.45, 10 + i * 0.5, f)
            turn("Tail%d" % i, 4 * drag + 5 * recoil, 0, tail * drag)
        for side, sign in (("R", -1), ("L", 1)):
            for key, bend, flex in (("Fore.", 1, fore), ("Hind.", -1, rear)):
                a = key + side
                angle = bend * flex
                turn(a, 45 * angle, -sign * splay * flex)
                turn(a + "Knee", -86 * angle)
                turn(a + "Hock", 55 * angle)
                turn(a + "Paw", -15 * angle)

    # Begin at the supplied idle's initial pose, including its actual hover height.
    blend = smooth(0, 3, f)
    for b in bones:
        b.matrix_basis = start_pose[b.name].lerp(b.matrix_basis, blend)
    # Measure the deformed surface to keep limbs, horns and jaws on the floor.
    # During flight, lower the centre of mass ballistically until ground contact.
    bpy.context.view_layer.update()
    up = bones["Body"].bone.matrix_local.to_quaternion().inverted() @ Vector((0, 0, 1))
    bones["Body"].location += up * ((lift - lowest(mesh)) * blend)
    bones["Root"].scale = (1 - 0.999 * end,) * 3
    bpy.context.view_layer.update()


def bake(src, dst):
    bpy.ops.wm.open_mainfile(filepath=str(src), load_ui=False, use_scripts=False)
    scene = bpy.context.scene
    rig = next(obj for obj in scene.objects if obj.type == "ARMATURE")
    mesh = next(obj for obj in scene.objects if obj.type == "MESH")
    assert scene.render.fps == 24 and rig.pose.bones.get("Mouth")
    ad = rig.animation_data
    ad.action = bpy.data.actions["Idle"]
    scene.frame_set(0)
    initial = {b.name: b.matrix_basis.copy() for b in rig.pose.bones}
    death = bpy.data.actions.new(name="Death")
    death.use_fake_user = True
    ad.action = death
    for frame in range(19):
        scene.frame_set(frame)
        pose(src.stem, rig, mesh, frame, initial)
        for bone in rig.pose.bones:
            rotation = {"QUATERNION": "rotation_quaternion", "AXIS_ANGLE": "rotation_axis_angle"}.get(bone.rotation_mode, "rotation_euler")
            for attr in ("location", rotation, "scale"):
                bone.keyframe_insert(data_path=attr, frame=frame, group=bone.name)
        print("POSE", src.stem, frame, round(lowest(mesh), 3), round(rig.pose.bones["Body"].head.z, 3))
    # Death keys include a final Root shrink. Clear all channels before export
    # so this scale cannot leak into the bind pose and pre-existing actions.
    ad.action = None
    for bone in rig.pose.bones:
        bone.matrix_basis = Matrix.Identity(4)
    ad.action = bpy.data.actions["Idle"]
    scene.frame_set(0)
    assert tuple(death.frame_range) == (0, 18)
    bpy.ops.export_scene.fbx(
        filepath=str(dst / (src.stem + ".fbx")), object_types={"MESH", "ARMATURE"},
        apply_scale_options="FBX_SCALE_UNITS", add_leaf_bones=False,
        bake_anim=True, bake_anim_use_nla_strips=False, bake_anim_use_all_actions=True,
        bake_anim_simplify_factor=0, axis_forward="-Z", axis_up="Y",
    )


if __name__ == "__main__":
    source, target = map(Path, sys.argv[sys.argv.index("--") + 1:])
    target.mkdir(exist_ok=True, parents=True)
    for model in sorted(source.glob("*.blend")):
        bake(model, target)
