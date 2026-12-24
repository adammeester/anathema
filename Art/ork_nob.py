"""Builds the Ork Nob: a hulking, hunched greenskin in bolted scrap-plate 'eavy armour over a leather jerkin, red eyes
over a bolted-on iron jaw, a red-painted glyph plate on his chest, a fan of trophy spikes on his back (one skewering a
Space Marine helmet), a jagged big choppa in his right fist and a power klaw on his left arm with a kombi-shoota
bolted to its outer side.

    blender -b --python Art/ork_nob.py                     # writes Assets/Models/OrkNob.fbx
    blender -b --python Art/ork_nob.py -- --render DIR     # also renders preview PNGs into DIR

Same skeleton naming as the other characters (Hips, Spine, Head, UpperArm_L, Thigh_L, ...) so ProceduralWalk and the
pose scripts work unchanged, plus prop bones: Choppa (on Hand_R) and Klaw (on Hand_L). The left forearm is the klaw housing, with no bare arm.
Roughly 2.6 m tall: hunched, so he reads a little shorter than the Bullgryn.
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import bpy  # noqa: E402
import common as c  # noqa: E402
from common import flat_poly, limb, mat, prim  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

OUT_FBX = os.path.normpath(os.path.join(HERE, "..", "Assets", "Models", "OrkNob.fbx"))
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
RENDER_DIR = argv[argv.index("--render") + 1] if "--render" in argv else None
OUT_FBX = argv[argv.index("--out") + 1] if "--out" in argv else OUT_FBX

c.configure(1.0)

mat("skin", (0.2, 0.42, 0.12), rough=0.7)                     # ork green
mat("skin_dark", (0.12, 0.27, 0.07), rough=0.75)
mat("leather", (0.32, 0.18, 0.09), rough=0.8)                 # jerkin and straps
mat("cloth", (0.4, 0.25, 0.12), rough=0.9)                     # trousers: dusty brown
mat("boot", (0.08, 0.06, 0.05), rough=0.7)
mat("iron", (0.22, 0.21, 0.2), metallic=0.8, rough=0.55)      # scrap plate
mat("rust", (0.42, 0.2, 0.08), metallic=0.5, rough=0.8)
mat("steel", (0.55, 0.55, 0.56), metallic=0.9, rough=0.3)     # choppa edge, rivets
mat("brass", (0.62, 0.45, 0.16), metallic=0.85, rough=0.4)
mat("red", (0.62, 0.06, 0.04), rough=0.5)                     # red paint: it goes fasta
mat("check_k", (0.04, 0.04, 0.04), rough=0.6)
mat("check_w", (0.85, 0.82, 0.74), rough=0.6)
mat("bone", (0.85, 0.8, 0.65), rough=0.6)                     # tusks, trophies
mat("eye", (1.0, 0.15, 0.05), emit=(1.0, 0.15, 0.05), emit_strength=6.0)
mat("klaw", (0.075, 0.08, 0.125), metallic=0.7, rough=0.45)     # the klaw's blue-black slab
mat("marine", (0.55, 0.05, 0.04), metallic=0.3, rough=0.35)                    # trophy helmet: glossy red
mat("lens", (0.05, 0.2, 0.06), metallic=0.4, rough=0.15)                       # its dead eye lenses


def box_along(a, b, w, h, material, bone, bevel=0.0, xf=None):
    """Box from point a to point b (its length), w x h across. Like `limb`, but square-sectioned."""
    a, b = c.v(*a), c.v(*b)
    d = b - a
    bpy.ops.mesh.primitive_cube_add(size=1)
    o = bpy.context.active_object
    o.location = (a + b) / 2
    o.scale = (w * c.S, h * c.S, d.length)
    up = "Y" if abs(d.y) < 0.9 * d.length else "X"
    o.rotation_euler = d.to_track_quat("Z", up).to_euler()
    return c.finish(o, material, bone, bevel, xf)


def rivets(points, y, bone, size=0.045):
    for x, z in points:
        prim("sphere", (x, y, z), (size, size * 0.7, size), "steel", bone, verts=8)


# --------------------------------------------------------------------------------------------------- body

def legs():
    for s, side in ((1, "L"), (-1, "R")):
        x = 0.34 * s
        # Big clompy boots with iron toecaps and a black-and-white check cuff.
        prim("cube", (x, -0.1, 0.12), (0.44, 0.66, 0.24), "boot", f"Foot_{side}", bevel=0.08)
        prim("cube", (x, -0.36, 0.13), (0.4, 0.16, 0.22), "iron", f"Foot_{side}", bevel=0.05)
        prim("cube", (x, -0.1, 0.02), (0.46, 0.68, 0.04), "iron", f"Foot_{side}")
        rivets([(x - 0.1, 0.16), (x + 0.1, 0.16)], -0.45, f"Foot_{side}", 0.035)
        limb((x, 0, 0.18), (x, 0, 0.42), 0.27, 0.27, "boot", f"Shin_{side}")
        for i in range(10):
            a = i / 10 * math.tau
            prim("cube", (x + math.cos(a) * 0.27, math.sin(a) * 0.27, 0.42), (0.09, 0.09, 0.1),
                 "check_k" if i % 2 else "check_w", f"Shin_{side}", rot=(0, 0, math.degrees(a)))
        # Baggy trousers, slightly bowed: the knee sits outside the hip and foot.
        limb((x, 0, 0.42), (x * 1.08, -0.02, 0.62), 0.27, 0.3, "cloth", f"Shin_{side}")
        prim("cube", (x * 1.08, -0.2, 0.64), (0.32, 0.14, 0.26), "iron", f"Shin_{side}", rot=(-10, 0, 8 * s), bevel=0.03)
        rivets([(x * 1.08 - 0.09, 0.68), (x * 1.08 + 0.09, 0.68)], -0.28, f"Shin_{side}", 0.035)
        limb((x * 1.08, -0.02, 0.62), (x * 0.95, 0, 1.0), 0.31, 0.34, "cloth", f"Thigh_{side}")
        # Check strip down the outside of the thigh.
        for i in range(4):
            z = 0.66 + i * 0.08
            prim("cube", (x * 1.04 + 0.3 * s, 0, z), (0.02, 0.12, 0.08), "check_k" if i % 2 else "check_w", f"Thigh_{side}")


def torso():
    # Hips, belt with a big iron buckle (a glyph jaw), a loincloth of leather flaps.
    prim("cube", (0, 0.02, 1.04), (0.94, 0.64, 0.32), "cloth", "Hips", bevel=0.1)
    prim("cube", (0, 0.0, 1.2), (0.98, 0.7, 0.1), "leather", "Hips", bevel=0.03)
    prim("sphere", (0, -0.38, 1.18), (0.2, 0.06, 0.18), "iron", "Hips", verts=14)
    prim("cube", (0, -0.43, 1.16), (0.16, 0.03, 0.06), "check_k", "Hips")
    for dx in (-0.08, 0.0, 0.08):
        prim("cube", (dx, -0.44, 1.12), (0.03, 0.03, 0.05), "steel", "Hips")
    for dx in (-0.2, 0.2):
        prim("cube", (dx, -0.35, 0.96), (0.24, 0.04, 0.36), "leather", "Hips", rot=(-6, 0, 0), bevel=0.01)

    # Barrel chest and gut, leaning forward into a hunch.
    prim("sphere", (0, -0.12, 1.42), (1.0, 0.8, 0.6), "skin", "Spine", verts=24)
    prim("sphere", (0, -0.06, 1.84), (1.32, 0.96, 0.84), "leather", "Spine", verts=24, rot=(-12, 0, 0))

    # 'Eavy armour: bolted scrap plates over the chest, one painted red with a glyph.
    prim("cube", (0.24, -0.52, 1.84), (0.52, 0.08, 0.52), "iron", "Spine", rot=(-20, 0, -6), bevel=0.02)
    prim("cube", (-0.26, -0.51, 1.78), (0.48, 0.08, 0.58), "red", "Spine", rot=(-20, 0, 8), bevel=0.02)
    prim("cube", (-0.26, -0.56, 1.84), (0.2, 0.02, 0.14), "check_k", "Spine", rot=(-20, 0, 8))
    prim("cube", (-0.26, -0.55, 1.7), (0.16, 0.02, 0.06), "check_k", "Spine", rot=(-20, 0, 8))
    for s in (-1, 1):
        prim("cube", (-0.26 + 0.05 * s, -0.575, 1.85), (0.05, 0.02, 0.05), "red", "Spine", rot=(-20, 0, 8))
    rivets([(0.04, 2.04), (0.44, 2.04), (0.04, 1.64), (0.44, 1.64)], -0.59, "Spine")
    rivets([(-0.46, 2.0), (-0.06, 2.0), (-0.46, 1.54), (-0.06, 1.54)], -0.58, "Spine")
    prim("cube", (0, -0.42, 1.5), (0.9, 0.07, 0.18), "rust", "Spine", rot=(-8, 0, 0), bevel=0.02)

    # Back: a slab of scrap plate, the base the trophy spikes are bolted to.
    prim("cube", (0, 0.4, 1.94), (1.0, 0.16, 0.74), "iron", "Spine", rot=(14, 0, 0), bevel=0.03)
    prim("cube", (0.16, 0.49, 1.78), (0.4, 0.05, 0.3), "rust", "Spine", rot=(14, 0, 12), bevel=0.01)
    rivets([(-0.4, 2.2), (0.4, 2.2), (-0.4, 1.66), (0.4, 1.66)], 0.5, "Spine")


def skull(loc, bone, scale=1.0, tilt=(0, 0, 0)):
    x, y, z = loc
    k = scale
    prim("sphere", (x, y, z), (0.15 * k, 0.14 * k, 0.15 * k), "bone", bone, verts=12, rot=tilt)
    prim("cube", (x, y - 0.06 * k, z - 0.1 * k), (0.15 * k, 0.12 * k, 0.07 * k), "bone", bone, rot=tilt)
    for s in (-1, 1):
        prim("sphere", (x + 0.045 * k * s, y - 0.12 * k, z + 0.01 * k), (0.035 * k, 0.02 * k, 0.035 * k),
             "check_k", bone, verts=6)


def marine_helmet(loc, bone, tilt=(0, 0, 0), k=1.0):
    """A dented red power-armour helmet, a trophy off some dead beakie: rounded dome, a flat faceplate, two dark round
    lenses and a vented mouth grille. Faces -Y (forward), so it stares out over his head."""
    x, y, z = loc
    xf = c.pivot_rotation(loc, tilt)

    def L(dx, dy, dz):
        return (x + dx * k, y + dy * k, z + dz * k)

    def S(a, b, cc):
        return (a * k, b * k, cc * k)

    prim("sphere", L(0, 0, 0.03), S(0.3, 0.32, 0.32), "marine", bone, xf=xf, verts=20)
    prim("cube", L(0, -0.12, -0.07), S(0.26, 0.16, 0.2), "marine", bone, xf=xf, bevel=0.04)
    prim("cube", L(0, -0.21, -0.1), S(0.12, 0.06, 0.1), "iron", bone, xf=xf, bevel=0.02)       # grille
    for dz in (-0.13, -0.1, -0.07):
        prim("cube", L(0, -0.245, dz), S(0.1, 0.01, 0.012), "check_k", bone, xf=xf)
    for sx in (-1, 1):
        prim("sphere", L(0.075 * sx, -0.155, 0.02), S(0.06, 0.03, 0.05), "lens", bone, xf=xf, verts=10)
    prim("cube", L(0, 0.02, 0.2), S(0.05, 0.3, 0.06), "check_w", bone, xf=xf)                 # crest stripe
    prim("sphere", L(-0.14, -0.12, 0.12), S(0.05, 0.03, 0.04), "iron", bone, xf=xf, verts=6)  # a dent, bare metal


def back_trophies():
    """A fan of iron spikes bolted to the back plate. The tall middle one skewers a Space Marine helmet; the others carry
    skulls and a scrap of red banner."""
    base_y, base_z = 0.48, 1.98
    # Middle: the helmet spike.
    limb((0, base_y, base_z), (0.0, base_y + 0.16, 3.0), 0.09, 0.06, "iron", "Spine", verts=8)
    marine_helmet((0.0, base_y + 0.14, 2.86), "Spine", tilt=(10, 0, 10), k=1.7)
    limb((0.0, base_y + 0.16, 3.0), (0.0, base_y + 0.2, 3.5), 0.06, 0.0, "steel", "Spine", verts=8)  # tip out the top
    # Flanking spikes, fanned out and back.
    for s in (-1, 1):
        a = (0.3 * s, base_y, base_z - 0.05)
        b = (0.72 * s, base_y + 0.28, 2.72)
        limb(a, b, 0.08, 0.0, "iron", "Spine", verts=8)
        skull((0.56 * s, base_y + 0.22, 2.5), "Spine", 1.3, tilt=(0, 0, 25 * s))
        # Short outer spikes.
        limb((0.42 * s, base_y, 1.76), (0.86 * s, base_y + 0.22, 2.06), 0.05, 0.0, "rust", "Spine", verts=8)
    # A rag of banner lashed to the left spike.
    prim("cube", (0.66, base_y + 0.3, 2.66), (0.03, 0.26, 0.2), "red", "Spine", rot=(0, 0, 30), bevel=0.01)
    prim("cube", (0.66, base_y + 0.29, 2.66), (0.035, 0.1, 0.1), "check_k", "Spine", rot=(0, 0, 30))
    # Crossed bones lashed at the base.
    for z in (2.26, 2.16):
        limb((-0.24, base_y + 0.12, z), (0.24, base_y + 0.12, z - 0.04), 0.022, 0.022, "bone", "Spine", verts=6)


def pauldrons():
    # Mismatched shoulders: a big spiked iron dome on the right (choppa arm), a heavy red slab on the klaw arm.
    prim("sphere", (-0.74, -0.06, 2.14), (0.64, 0.72, 0.46), "iron", "UpperArm_R", verts=20)
    prim("sphere", (-0.74, -0.06, 2.08), (0.68, 0.76, 0.3), "rust", "UpperArm_R", verts=20)
    for dx, dy in ((-0.12, -0.15), (0.02, 0.15), (-0.18, 0.12)):
        limb((-0.74 + dx, dy - 0.06, 2.3), (-0.8 + dx * 1.6, dy * 1.4 - 0.06, 2.62), 0.06, 0.0, "steel", "UpperArm_R", verts=8)
    prim("cube", (0.76, -0.06, 2.14), (0.56, 0.76, 0.18), "red", "UpperArm_L", rot=(0, 20, 0), bevel=0.03)
    prim("cube", (0.96, -0.06, 1.96), (0.1, 0.72, 0.32), "iron", "UpperArm_L", rot=(0, 20, 0), bevel=0.02)
    rivets([(0.66, 2.22), (0.86, 2.18)], -0.42, "UpperArm_L", 0.04)


ARMS = {
    # Long, heavy arms slung forward of the hunched body. The left carries the klaw out in front.
    "L": dict(sh=(0.74, -0.06, 1.94), el=(1.0, -0.2, 1.44), wr=(0.9, -0.66, 1.32)),
    "R": dict(sh=(-0.74, -0.06, 1.94), el=(-1.02, -0.14, 1.42), wr=(-0.94, -0.56, 1.2)),
}


def arms():
    for side, a in ARMS.items():
        sh, el, wr = Vector(a["sh"]), Vector(a["el"]), Vector(a["wr"])
        limb(a["sh"], a["el"], 0.25, 0.21, "skin", f"UpperArm_{side}")
        prim("sphere", tuple(sh.lerp(el, 0.45) + Vector((0, -0.08, 0))), (0.4, 0.34, 0.44), "skin",
             f"UpperArm_{side}", verts=16)  # bicep
        prim("sphere", a["el"], (0.33, 0.33, 0.33), "skin_dark", f"UpperArm_{side}", verts=14)
        if side == "L":
            continue  # the klaw's housing is the forearm
        limb(a["el"], a["wr"], 0.23, 0.19, "skin", f"Forearm_{side}")
        d = (wr - el).normalized()
        box_along(tuple(el.lerp(wr, 0.4)), tuple(wr - d * 0.02), 0.38, 0.38, "leather", f"Forearm_{side}", bevel=0.03)
        box_along(tuple(el.lerp(wr, 0.6)), tuple(el.lerp(wr, 0.7)), 0.4, 0.4, "iron", f"Forearm_{side}")
        prim("sphere", tuple(wr + d * 0.12), (0.34, 0.34, 0.32), "skin", f"Hand_{side}", verts=16)  # fist


def head():
    # Big head slung low and forward of the shoulders: heavy brow, red eyes, and the lower jaw is gone, replaced by a
    # bolted-on iron jaw full of steel teef, hinged on pistons.
    hz, hy = 2.18, -0.66
    k = 1.15
    prim("sphere", (0, hy + 0.06, hz + 0.08), (0.5 * k, 0.52 * k, 0.42 * k), "skin", "Head", verts=24)  # cranium
    prim("cube", (0, hy - 0.2, hz + 0.12), (0.5 * k, 0.15, 0.11), "skin_dark", "Head", bevel=0.04, rot=(-10, 0, 0))
    prim("sphere", (0, hy - 0.28, hz + 0.0), (0.17, 0.15, 0.12), "skin", "Head", verts=12)          # nose
    for s in (-1, 1):
        prim("sphere", (0.14 * s, hy - 0.25, hz + 0.06), (0.08, 0.04, 0.05), "eye", "Head", verts=8)
        limb((0.26 * s, hy + 0.04, hz + 0.08), (0.56 * s, hy + 0.22, hz + 0.2), 0.1, 0.01, "skin", "Head", verts=8)
    # Upper lip and top teef.
    prim("cube", (0, hy - 0.22, hz - 0.08), (0.46, 0.22, 0.08), "skin", "Head", bevel=0.03)
    for dx in (-0.15, -0.05, 0.05, 0.15):
        prim("cube", (dx, hy - 0.32, hz - 0.14), (0.05, 0.03, 0.06), "bone", "Head")
    # The iron jaw: wider than the face, thrust forward, mouth open.
    prim("cube", (0, hy - 0.2, hz - 0.36), (0.66, 0.46, 0.16), "iron", "Head", bevel=0.05, rot=(10, 0, 0))
    prim("cube", (0, hy - 0.44, hz - 0.3), (0.6, 0.06, 0.14), "rust", "Head", bevel=0.02, rot=(10, 0, 0))
    for i in range(6):
        dx = -0.22 + i * 0.088
        limb((dx, hy - 0.4, hz - 0.28), (dx, hy - 0.42, hz - 0.17), 0.035, 0.0, "steel", "Head", verts=6)  # steel teef
    for s in (-1, 1):
        # Tusk spikes welded to the jaw's corners.
        limb((0.27 * s, hy - 0.38, hz - 0.3), (0.32 * s, hy - 0.46, hz - 0.04), 0.05, 0.0, "steel", "Head", verts=8)
        # Hinge bolts and pistons up to the cheek.
        prim("sphere", (0.33 * s, hy - 0.04, hz - 0.22), (0.07, 0.07, 0.07), "brass", "Head", verts=10)
        limb((0.33 * s, hy - 0.04, hz - 0.22), (0.34 * s, hy - 0.02, hz + 0.04), 0.035, 0.035, "steel", "Head", verts=8)
        limb((0.33 * s, hy - 0.06, hz - 0.36), (0.33 * s, hy - 0.04, hz - 0.22), 0.05, 0.05, "iron", "Head", verts=8)
    rivets([(-0.2, hz - 0.33), (0.0, hz - 0.33), (0.2, hz - 0.33)], hy - 0.48, "Head", 0.03)
    # A dented iron skull-cap bolted on, with a red stripe.
    prim("sphere", (0, hy + 0.1, hz + 0.2), (0.48 * k, 0.48 * k, 0.3), "iron", "Head", verts=20)
    prim("cube", (0, hy - 0.08, hz + 0.27), (0.09, 0.36, 0.09), "red", "Head", bevel=0.02)
    rivets([(-0.2, hz + 0.2), (0.2, hz + 0.2)], hy - 0.08, "Head", 0.035)


# --------------------------------------------------------------------------------------------------- weapons

def big_choppa():
    """A chain-choppa: a long, square-ended slab of a blade with a chain of jagged teef running round its front edge,
    tip and back, a riveted chequered panel down the flat, a chunky motor housing over the grip and a squared
    knuckle-loop guard behind the hand. Held upright, leaning forward, with the cutting edge facing forward."""
    a = ARMS["R"]
    g = Vector(a["wr"]) + (Vector(a["wr"]) - Vector(a["el"])).normalized() * 0.12
    px, py, pz = g
    bone = "Choppa"
    # Drawn in the XZ plane with the cutting edge on -X, then spun 90 degrees about Z (edge to -Y, forward) and leaned
    # forward about X.
    piv = c.v(px, py, pz)
    spin = Matrix.Rotation(math.radians(90), 4, "Z")
    lean = Matrix.Rotation(math.radians(25), 4, "X")
    xf = Matrix.Translation(piv) @ lean @ spin @ Matrix.Translation(-piv)

    # Grip, pommel and the knuckle loop (behind the hand, +X before the spin).
    prim("cyl", (px, py, pz), (0.11, 0.11, 0.4), "leather", bone, xf=xf, verts=10)
    prim("cube", (px, py, pz - 0.23), (0.14, 0.14, 0.07), "iron", bone, xf=xf, bevel=0.02)
    for q0, q1 in (((px, pz - 0.23), (px + 0.2, pz - 0.23)), ((px + 0.2, pz - 0.23), (px + 0.2, pz + 0.2))):
        box_along((q0[0], py, q0[1]), (q1[0], py, q1[1]), 0.05, 0.05, "steel", bone, xf=xf)
    # Motor housing over the top of the grip, with an exhaust stack and a sprocket hub.
    prim("cube", (px + 0.02, py, pz + 0.3), (0.42, 0.18, 0.2), "iron", bone, xf=xf, bevel=0.03)
    prim("cube", (px + 0.02, py - 0.1, pz + 0.3), (0.3, 0.02, 0.12), "red", bone, xf=xf)
    limb((px + 0.18, py, pz + 0.36), (px + 0.24, py, pz + 0.5), 0.035, 0.035, "rust", bone, xf=xf, verts=8)
    prim("cyl", (px - 0.1, py, pz + 0.3), (0.15, 0.15, 0.24), "brass", bone, rot=(90, 0, 0), xf=xf, verts=12)  # sprocket hub
    # The blade.
    x0, x1, z0, z1 = px - 0.17, px + 0.15, pz + 0.4, pz + 1.56
    flat_poly([(x0, z0), (x1, z0), (x1, z1), (x0, z1)], py, 0.07, "iron", bone, xf=xf)
    flat_poly([(x0 - 0.03, z0), (x0 + 0.02, z0), (x0 + 0.02, z1 + 0.03), (x0 - 0.03, z1 + 0.03)], py, 0.09, "check_k", bone, xf=xf)  # chain track
    flat_poly([(x1 - 0.02, z0), (x1 + 0.03, z0), (x1 + 0.03, z1 + 0.03), (x1 - 0.02, z1 + 0.03)], py, 0.09, "check_k", bone, xf=xf)
    flat_poly([(x0 - 0.03, z1), (x1 + 0.03, z1), (x1 + 0.03, z1 + 0.05), (x0 - 0.03, z1 + 0.05)], py, 0.09, "check_k", bone, xf=xf)
    # Chequered panel down both flats, with rivets.
    rows = 7
    for i in range(rows):
        for j in range(2):
            zc = z0 + 0.12 + i * 0.14
            xc = px - 0.07 + j * 0.12
            mat_ = "check_w" if (i + j) % 2 else "rust"
            for side in (-1, 1):
                prim("cube", (xc, py + 0.04 * side, zc), (0.11, 0.01, 0.13), mat_, bone, xf=xf)
    for zc in (z0 + 0.04, z1 - 0.06):
        for xc in (px - 0.12, px + 0.1):
            for side in (-1, 1):
                prim("sphere", (xc, py + 0.045 * side, zc), (0.035, 0.02, 0.035), "steel", bone, xf=xf, verts=8)
    # Chain teef: forward edge (the cutting edge), round the tip, and down the back.
    t = 0.09
    z = z0 + 0.02
    while z < z1:
        flat_poly([(x0 - 0.03, z), (x0 - 0.13, z + 0.02), (x0 - 0.03, z + t)], py, 0.05, "steel", bone, xf=xf)
        flat_poly([(x1 + 0.03, z), (x1 + 0.1, z + 0.02), (x1 + 0.03, z + t)], py, 0.05, "steel", bone, xf=xf)
        z += 0.1
    xx = x0
    while xx < x1:
        flat_poly([(xx, z1 + 0.05), (xx + 0.02, z1 + 0.14), (xx + t, z1 + 0.05)], py, 0.05, "steel", bone, xf=xf)
        xx += 0.1
    return tuple(g)


KLAW_SHIFT = 0.12   # how far the klaw and its gun sit out from the arm's axis, clear of his thigh


def power_klaw():
    """The power klaw: a long slab of blue-black iron over the whole forearm, studded, rusty at the edges, with a check
    band along its lower flanks. Two great hooked talons in front, a short hooked jaw below, a hydraulic ram along the
    top, ribbed hoses looped underneath and an elbow plate painted with a white flame. A kombi-shoota is bolted to the
    outer side.

    Drawn in its own frame, then moved onto the arm: X runs forward along the forearm from the wrist, Y outward, Z up."""
    a = ARMS["L"]
    el, wr = Vector(a["el"]), Vector(a["wr"])
    fwd = (wr - el).normalized()
    side = fwd.cross(Vector((0, 0, 1))).normalized()
    if side.x < 0:
        side = -side  # +X, outward on the left arm
    up = side.cross(fwd).normalized()
    if up.z < 0:
        up = -up
    flip = 1 if fwd.cross(side).dot(up) > 0 else -1  # keeps the frame right-handed, so no mesh is mirrored inside out
    o = wr + side * KLAW_SHIFT
    y = side * flip
    xf = Matrix(((fwd.x, y.x, up.x, o.x), (fwd.y, y.y, up.y, o.y), (fwd.z, y.z, up.z, o.z), (0, 0, 0, 1)))

    def box(f0, f1, u0, u1, s0, s1, material, bone, bevel=0.0, rot=(0, 0, 0)):
        prim("cube", ((f0 + f1) / 2, flip * (s0 + s1) / 2, (u0 + u1) / 2), (f1 - f0, abs(s1 - s0), u1 - u0),
             material, bone, rot=rot, bevel=bevel, xf=xf)

    def rod(p0, p1, r0, r1, material, bone, verts=12):
        limb((p0[0], flip * p0[1], p0[2]), (p1[0], flip * p1[1], p1[2]), r0, r1, material, bone, xf=xf, verts=verts)

    def ball(f, s, u, size, material, bone):
        prim("sphere", (f, flip * s, u), size, material, bone, xf=xf, verts=8)

    def slab(pts, s, thick, material, bone):
        flat_poly(pts, flip * s, thick, material, bone, xf=xf)

    def hook(outer, inner, s, thick, material, bone, taper=0.0):
        """A curved blade as a strip of quads between its outer and inner edges, given from root to tip. It loses `taper`
        of its thickness on the way there."""
        for i in range(len(outer) - 1):
            pts = [outer[i], outer[i + 1], inner[i + 1], inner[i]]
            if outer[i + 1] == inner[i + 1]:
                pts = [outer[i], outer[i + 1], inner[i]]
            slab(pts, s, thick * (1 - taper * i / max(1, len(outer) - 2)), material, bone)

    # --- The housing. The rear block stays on his arm; the front slab flies out with the talons.
    arm, bone = "Forearm_L", "Klaw"
    box(-0.56, 0.0, -0.3, 0.34, -0.3, 0.3, "klaw", arm, bevel=0.04)
    box(-0.5, -0.06, -0.37, -0.28, -0.22, 0.22, "iron", arm, bevel=0.02)
    slab([(-0.02, -0.36), (0.42, -0.36), (0.46, -0.08), (0.66, 0.08), (0.66, 0.26), (0.6, 0.32), (-0.02, 0.32)], 0, 0.66, "klaw", bone)
    box(-0.03, 0.03, -0.37, 0.33, -0.345, 0.345, "iron", bone, bevel=0.01)
    box(0.0, 0.44, -0.385, -0.33, -0.32, 0.32, "rust", bone, bevel=0.01)
    for sd in (-1, 1):
        # Check band along the lower flank, three rows deep.
        for i in range(6):
            for j in range(3):
                box(0.04 + i * 0.066, 0.104 + i * 0.066, -0.31 + j * 0.066, -0.246 + j * 0.066, sd * 0.325, sd * 0.338,
                    "check_k" if (i + j) % 2 else "check_w", bone)
        # Studs, and rust eating the plate edges.
        for f, u in ((0.12, 0.23), (0.3, 0.23), (0.48, 0.23), (0.2, 0.05), (0.38, 0.05), (0.56, 0.1)):
            ball(f, sd * 0.335, u, (0.06, 0.04, 0.06), "steel", bone)
        for f, u in ((-0.48, 0.25), (-0.12, 0.25), (-0.48, -0.2), (-0.12, -0.2), (-0.12, 0.02)):
            ball(f, sd * 0.305, u, (0.075, 0.05, 0.075), "rust", arm)
        box(-0.42, -0.2, -0.1, -0.04, sd * 0.3, sd * 0.32, "brass", arm)

    # --- Talons: two great hooks side by side, dark along the back with a bare steel cutting edge inside the curve.
    outer = [(0.5, 0.33), (0.88, 0.4), (1.2, 0.33), (1.46, 0.12), (1.58, -0.16), (1.55, -0.52)]
    inner = [(0.5, 0.06), (0.84, 0.13), (1.08, 0.1), (1.26, -0.04), (1.38, -0.22), (1.55, -0.52)]
    for sp, df in ((0.18, 0.0), (-0.18, -0.08)):
        back = [(f + df, u) for f, u in outer]
        edge = [(f + df, u) for f, u in inner]
        mid = [((f0 + 2 * f1) / 3, (u0 + 2 * u1) / 3) for (f0, u0), (f1, u1) in zip(back, edge)]
        low = [(f - 0.05, u - 0.05) for f, u in edge[:-1]] + [edge[-1]]
        fine = lambda pts: [pts[0]] + [q for p0, p1 in zip(pts, pts[1:])                          # halve the steps
                                       for q in (((p0[0] + p1[0]) / 2, (p0[1] + p1[1]) / 2), p1)]
        hook(fine(back), fine(edge), sp, 0.22, "iron", bone, taper=0.8)
        hook(fine(mid[1:]), fine(low[1:]), sp, 0.14, "steel", bone, taper=0.8)
        slab([(0.5 + df, 0.345), (0.8 + df, 0.4), (0.7 + df, 0.33), (0.5 + df, 0.25)], sp, 0.23, "rust", bone)

    # --- The lower jaw: a stubby hook hinged under the front of the slab, curling up to meet the talons.
    slab([(0.12, -0.34), (0.46, -0.34), (0.44, -0.56), (0.2, -0.66)], 0, 0.36, "iron", bone)
    hook([(0.2, -0.66), (0.56, -0.8), (0.86, -0.78), (1.1, -0.5)], [(0.44, -0.46), (0.56, -0.6), (0.8, -0.63), (1.1, -0.5)],
         0, 0.28, "iron", bone, taper=0.6)
    hook([(0.5, -0.64), (0.82, -0.69), (1.1, -0.5)], [(0.52, -0.54), (0.78, -0.59), (1.1, -0.5)], 0, 0.2, "steel", bone, taper=0.6)
    for sd in (-1, 1):
        ball(0.28, sd * 0.185, -0.46, (0.1, 0.05, 0.1), "brass", bone)

    # --- The hydraulic ram along the top, pulling on a brass knuckle at the root of the talons.
    box(0.56, 0.7, 0.3, 0.5, -0.12, 0.12, "brass", bone, bevel=0.04)
    for sd in (-1, 1):
        ball(0.63, sd * 0.12, 0.41, (0.08, 0.05, 0.08), "red", bone)
    rod((0.24, 0, 0.42), (0.58, 0, 0.42), 0.045, 0.045, "steel", bone)
    rod((0.02, 0, 0.42), (0.34, 0, 0.42), 0.08, 0.08, "iron", bone)
    rod((-0.36, 0, 0.42), (0.0, 0, 0.42), 0.13, 0.13, "klaw", arm, verts=16)
    for f in (-0.3, -0.08):
        rod((f, 0, 0.42), (f + 0.05, 0, 0.42), 0.145, 0.145, "steel", arm, verts=16)
    for sd in (-1, 1):
        box(-0.2, -0.1, 0.2, 0.46, sd * 0.12, sd * 0.2, "red", arm, bevel=0.015)                  # red tag over the collar

    # --- Ribbed hoses slung underneath, red-and-black and plain rubber.
    for sp, drop, f0, f1, stripe in ((0.1, 0.3, -0.5, 0.0, True), (-0.1, 0.38, -0.44, -0.02, False)):
        n = 16
        pts = [((f0 + f1) / 2 - math.cos(i / n * math.pi) * (f1 - f0) / 2, sp, -0.34 - math.sin(i / n * math.pi) * drop)
               for i in range(n + 1)]
        for i in range(n):
            dark = i % 2 or not stripe
            r = 0.042 if stripe and i % 2 else 0.05
            rod(pts[i], pts[i + 1], r, r, "boot" if dark else "red", arm, verts=10)

    # --- The elbow plate, flaring up and back off the housing, with a white flame daubed on it.
    slab([(-0.42, 0.14), (-0.5, 0.42), (-0.7, 0.56), (-0.98, 0.5), (-0.86, 0.36), (-0.78, 0.14)], 0.3, 0.09, "klaw", arm)
    slab([(-0.42, 0.14), (-0.5, 0.42), (-0.54, 0.45), (-0.47, 0.14)], 0.3, 0.1, "rust", arm)
    for tip, root0, root1 in (((-0.93, 0.48), (-0.6, 0.42), (-0.62, 0.32)), ((-0.84, 0.36), (-0.58, 0.34), (-0.6, 0.24)),
                              ((-0.77, 0.24), (-0.57, 0.27), (-0.57, 0.18))):
        slab([tip, root0, root1], 0.35, 0.012, "check_w", arm)

    # --- The kombi-shoota, bolted to the outer flank so it reads from the game camera: twin shoota barrels over one fat
    # tube (the burna or rokkit half). It rides the forearm: the gun stays on his arm when the klaw flies out on its
    # chain. KustomShoota's muzzle offsets are where these barrels end once the arm is raised.
    g, h = 0.5, 0.2
    box(-0.38, -0.02, h - 0.24, h + 0.12, 0.29, 0.36, "iron", arm, bevel=0.015)                   # mounting plate
    for f in (-0.34, -0.1):
        box(f, f + 0.06, h - 0.2, h + 0.15, 0.32, g + 0.15, "steel", arm, bevel=0.01)             # clamps
        for u in (h - 0.13, h + 0.08):
            rod((f + 0.03, g + 0.14, u), (f + 0.03, g + 0.18, u), 0.035, 0.035, "brass", arm, verts=6)
    box(-0.42, 0.3, h - 0.07, h + 0.13, g - 0.13, g + 0.13, "red", arm, bevel=0.025)              # receiver
    box(-0.36, 0.16, h + 0.12, h + 0.17, g - 0.07, g + 0.07, "iron", arm, bevel=0.01)             # top rail
    box(-0.54, -0.4, h - 0.05, h + 0.1, g - 0.09, g + 0.09, "rust", arm, bevel=0.02)              # breech
    for ds in (-0.068, 0.068):
        rod((0.28, g + ds, h + 0.04), (0.98, g + ds, h + 0.04), 0.05, 0.05, "iron", arm)
        rod((0.92, g + ds, h + 0.04), (1.04, g + ds, h + 0.04), 0.066, 0.066, "brass", arm)
        rod((1.035, g + ds, h + 0.04), (1.045, g + ds, h + 0.04), 0.042, 0.042, "check_k", arm)   # bore
    box(0.62, 0.68, h - 0.03, h + 0.11, g - 0.14, g + 0.14, "rust", arm, bevel=0.01)              # barrel clamp
    rod((-0.24, g, h - 0.16), (0.72, g, h - 0.16), 0.1, 0.1, "rust", arm, verts=14)               # the fat second tube
    rod((0.68, g, h - 0.16), (0.88, g, h - 0.16), 0.1, 0.135, "iron", arm, verts=14)
    rod((0.875, g, h - 0.16), (0.885, g, h - 0.16), 0.105, 0.105, "check_k", arm, verts=14)
    rod((-0.08, g + 0.12, h), (-0.08, g + 0.28, h), 0.15, 0.15, "iron", arm, verts=16)            # drum mag, outside
    rod((-0.08, g + 0.27, h), (-0.08, g + 0.3, h), 0.1, 0.1, "brass", arm, verts=16)
    box(0.08, 0.12, h + 0.15, h + 0.23, g - 0.025, g + 0.025, "brass", arm)                       # sight
    global MUZZLES
    MUZZLES = [tuple(xf @ Vector((1.04, flip * g, h + 0.04))), tuple(xf @ Vector((0.88, flip * g, h - 0.16)))]
    return tuple(wr + fwd * 0.06)


BONES = [
    ("Root", None, (0, 0, 0), (0, 0, 0.2)),
    ("Hips", "Root", (0, 0, 1.0), (0, 0, 1.22)),
    ("Spine", "Hips", (0, 0, 1.22), (0, -0.16, 2.0)),
    ("Head", "Spine", (0, -0.42, 1.98), (0, -0.58, 2.34)),
]
for _side, _a in ARMS.items():
    _wr = Vector(_a["wr"])
    _dir = (_wr - Vector(_a["el"])).normalized()
    BONES += [
        (f"UpperArm_{_side}", "Spine", _a["sh"], _a["el"]),
        (f"Forearm_{_side}", f"UpperArm_{_side}", _a["el"], _a["wr"]),
        (f"Hand_{_side}", f"Forearm_{_side}", _a["wr"], tuple(_wr + _dir * 0.18)),
    ]
for _s, _side in ((1, "L"), (-1, "R")):
    BONES += [
        (f"Thigh_{_side}", "Hips", (0.33 * _s, 0, 1.0), (0.33 * _s, 0, 0.6)),
        (f"Shin_{_side}", f"Thigh_{_side}", (0.33 * _s, 0, 0.6), (0.33 * _s, 0, 0.2)),
        (f"Foot_{_side}", f"Shin_{_side}", (0.33 * _s, 0, 0.2), (0.33 * _s, -0.32, 0.05)),
    ]

legs()
torso()
pauldrons()
arms()
head()
back_trophies()
_gc = big_choppa()
_gk = power_klaw()
BONES += [
    ("Choppa", "Hand_R", _gc, (_gc[0], _gc[1], _gc[2] + 0.4)),
    ("Klaw", "Hand_L", _gk, (_gk[0], _gk[1] - 0.4, _gk[2])),
]

armature = c.build_armature(BONES)
mesh = c.assemble("OrkNob", armature)
c.export_fbx(OUT_FBX, armature, mesh)
if RENDER_DIR:
    c.render_previews(RENDER_DIR, focus_z=1.4, distance=1.3)
