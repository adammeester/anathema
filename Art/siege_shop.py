"""Builds the shop of the Siege map: the merchant's counter, the merchant, and what stands along the walls of the room.

Run (from the repo root):
    blender -b --python Art/siege_shop.py                          # writes the FBX files into Assets/Models
    blender -b --python Art/siege_shop.py -- --render DIR          # also renders preview PNGs into DIR
    blender -b --python Art/siege_shop.py -- --only Shopkeeper     # one model (or several, separated by commas)

Everything faces -Y in Blender, which is +Z in Unity. The furniture stands with its front on y = 0 and is one rigid mesh; the
merchant is skinned to a small armature like the champions and posed in code (SiegeStall). The game's camera looks down at
55 degrees, so tops matter more than fronts, and small wares are drawn larger than life: a metre is 70 pixels on screen.
"""
import math
import os
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import bpy  # noqa: E402
from mathutils import Euler, Vector  # noqa: E402

import common as c  # noqa: E402
from common import flat_poly, limb, prim, torus  # noqa: E402

HERE = os.path.dirname(os.path.abspath(__file__))
MODELS = os.path.normpath(os.path.join(HERE, "..", "Assets", "Models"))

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
RENDER_DIR = argv[argv.index("--render") + 1] if "--render" in argv else None
ONLY = argv[argv.index("--only") + 1].split(",") if "--only" in argv else None

B = "Prop"  # the furniture has no bones; the helpers want a name


def make_materials():
    m = c.mat
    m("wood", (0.27, 0.14, 0.065), rough=0.7)
    m("wood_dark", (0.11, 0.055, 0.03), rough=0.75)
    m("wood_light", (0.43, 0.25, 0.115), rough=0.65)
    m("iron", (0.07, 0.07, 0.08), metallic=0.4, rough=0.45)
    m("steel", (0.42, 0.45, 0.5), metallic=0.4, rough=0.3)
    m("steel_dark", (0.17, 0.19, 0.22), metallic=0.4, rough=0.4)
    m("brass", (0.5, 0.31, 0.1), metallic=0.4, rough=0.35)
    m("gold", (0.95, 0.6, 0.12), metallic=0.3, rough=0.3)
    m("red", (0.26, 0.018, 0.02), rough=0.85)
    m("red_dark", (0.17, 0.012, 0.018), rough=0.85)
    m("cream", (0.47, 0.36, 0.22), rough=0.9)
    m("blue", (0.05, 0.12, 0.3), rough=0.6)
    m("velvet", (0.13, 0.02, 0.17), rough=0.9)
    m("leather", (0.2, 0.095, 0.04), rough=0.6)
    m("leather_dark", (0.075, 0.038, 0.024), rough=0.6)
    m("parchment", (0.72, 0.6, 0.4), rough=0.9)
    m("canvas", (0.33, 0.27, 0.17), rough=0.9)
    m("robe", (0.022, 0.095, 0.1), rough=0.9)
    m("robe_dark", (0.01, 0.042, 0.046), rough=0.95)
    m("ochre", (0.36, 0.17, 0.035), rough=0.85)
    m("fur", (0.2, 0.14, 0.095), rough=0.95)
    m("beard", (0.46, 0.43, 0.37), rough=0.9)
    m("skin", (0.36, 0.19, 0.115), rough=0.65)
    m("shadow", (0.012, 0.01, 0.012), rough=1.0)
    m("clay", (0.33, 0.13, 0.06), rough=0.75)
    m("clay_pale", (0.45, 0.36, 0.25), rough=0.75)
    m("green", (0.07, 0.17, 0.06), rough=0.7)
    m("potion_red", (0.75, 0.03, 0.03), rough=0.15, emit=(0.8, 0.03, 0.02), emit_strength=0.5)
    m("potion_blue", (0.04, 0.2, 0.85), rough=0.15, emit=(0.03, 0.2, 0.9), emit_strength=0.5)
    m("potion_green", (0.08, 0.6, 0.14), rough=0.15, emit=(0.06, 0.6, 0.12), emit_strength=0.5)
    m("potion_violet", (0.4, 0.06, 0.7), rough=0.15, emit=(0.4, 0.05, 0.7), emit_strength=0.5)
    m("flame", (1.0, 0.62, 0.2), emit=(1.0, 0.55, 0.16), emit_strength=1.0)
    m("lens", (0.95, 0.42, 0.06), rough=0.2, emit=(0.9, 0.3, 0.03), emit_strength=0.5)


# ---------------------------------------------------------------- shared pieces

def box(loc, size, material, rot=(0, 0, 0), bevel=0.0, bone=B, xf=None):
    return prim("cube", loc, size, material, bone, rot=rot, bevel=bevel, xf=xf)


def ball(loc, size, material, bone=B, verts=14, rot=(0, 0, 0), xf=None):
    size = size if isinstance(size, tuple) else (size,) * 3
    return prim("sphere", loc, size, material, bone, rot=rot, verts=verts, xf=xf)


def rod(a, b, r, material, r2=None, bone=B, verts=10, xf=None):
    return limb(a, b, r, r if r2 is None else r2, material, bone, xf=xf, verts=verts)


def disc(loc, r, thick, material, rot=(90, 0, 0), bone=B, verts=20, xf=None):
    return prim("cyl", loc, (r * 2, r * 2, thick), material, bone, rot=rot, verts=verts, xf=xf)


def pointed(x, z, w, h, spring=0.55, steps=6):
    """The outline of a pointed arch standing on (x, z), for flat_poly."""
    right = []
    for i in range(steps + 1):
        t = i / steps
        right.append((x + w * 0.5 * math.cos(t * math.pi * 0.5) ** 0.75, z + h * (spring + (1 - spring) * math.sin(t * math.pi * 0.5) ** 1.15)))
    left = [(2 * x - px, pz) for px, pz in reversed(right[:-1])]
    return [(x + w * 0.5, z)] + right + left + [(x - w * 0.5, z)]


def coin(loc, r, rot=(90, 0, 0), bone=B, thick=0.05):
    """The merchant's mark: a gold coin with a raised rim and a square hole."""
    disc(loc, r, thick, "gold", rot, bone, 24)
    n = Euler([math.radians(a) for a in rot]).to_matrix() @ Vector((0, 0, 1))
    for side in (1, -1):
        at = tuple(Vector(loc) + n * side * thick * 0.5)
        torus(at, r * 0.86, r * 0.1, "brass", bone, rot=rot)
        prim("cube", at, (r * 0.5, r * 0.5, thick * 0.3), "leather_dark", bone, rot=rot)


def flask(x, y, z, material, s=1.0):
    ball((x, y, z + 0.13 * s), 0.27 * s, material, verts=16)
    rod((x, y, z + 0.22 * s), (x, y, z + 0.36 * s), 0.055 * s, material, 0.045 * s)
    torus((x, y, z + 0.35 * s), 0.052 * s, 0.016 * s, "brass", B)
    rod((x, y, z + 0.35 * s), (x, y, z + 0.42 * s), 0.04 * s, "wood_light", 0.048 * s)


def vial(x, y, z, material, s=1.0):
    rod((x, y, z), (x, y, z + 0.3 * s), 0.085 * s, material, 0.075 * s, verts=12)
    rod((x, y, z + 0.3 * s), (x, y, z + 0.38 * s), 0.075 * s, material, 0.04 * s, verts=12)
    rod((x, y, z + 0.38 * s), (x, y, z + 0.46 * s), 0.04 * s, "wood_light", 0.05 * s)
    torus((x, y, z + 0.06 * s), 0.086 * s, 0.012 * s, "brass", B)


def lantern(x, y, z, s=1.0, bone=B):
    """Hangs from (x, y, z)."""
    torus((x, y, z - 0.05 * s), 0.045 * s, 0.012 * s, "iron", bone, rot=(90, 0, 0))
    rod((x, y, z - 0.09 * s), (x, y, z - 0.24 * s), 0.05 * s, "iron", 0.2 * s, bone, verts=6)
    prim("cyl", (x, y, z - 0.25 * s), (0.42 * s, 0.42 * s, 0.035 * s), "brass", bone, verts=6)
    prim("cyl", (x, y, z - 0.44 * s), (0.27 * s, 0.27 * s, 0.34 * s), "flame", bone, verts=6)
    for i in range(6):
        a = i * math.pi / 3
        px, py = x + math.cos(a) * 0.16 * s, y + math.sin(a) * 0.16 * s
        rod((px, py, z - 0.62 * s), (px, py, z - 0.25 * s), 0.016 * s, "iron", None, bone, verts=6)
    prim("cyl", (x, y, z - 0.64 * s), (0.42 * s, 0.42 * s, 0.06 * s), "iron", bone, verts=6)
    ball((x, y, z - 0.7 * s), 0.09 * s, "brass", bone, 10)


def candle(x, y, z, h=0.16):
    rod((x, y, z), (x, y, z + h), 0.045, "parchment", 0.04, verts=10)
    rod((x, y, z + h), (x, y, z + h + 0.11), 0.028, "flame", 0.002, verts=8)


def barrel(x, y, z, r=0.32, h=0.85, material="wood"):
    rod((x, y, z), (x, y, z + h * 0.5), r * 0.84, material, r, verts=16)
    rod((x, y, z + h * 0.5), (x, y, z + h), r, material, r * 0.84, verts=16)
    for t, k in ((0.1, 0.89), (0.36, 0.985), (0.64, 0.985), (0.9, 0.89)):
        prim("cyl", (x, y, z + h * t), (r * 2 * k + 0.03, r * 2 * k + 0.03, 0.05), "iron", B, verts=16)
    prim("cyl", (x, y, z + h), (r * 1.5, r * 1.5, 0.02), "wood_dark", B, verts=16)


def crate(x, y, z, w, d, h, turn=0.0):
    xf = c.pivot_rotation((x, y, z), (0, 0, turn))
    box((x, y, z + h * 0.5), (w * 0.94, d * 0.94, h * 0.94), "wood", xf=xf)
    e = 0.07
    for sx in (-1, 1):
        for sy in (-1, 1):
            box((x + sx * (w - e) * 0.5, y + sy * (d - e) * 0.5, z + h * 0.5), (e + 0.014, e + 0.014, h + 0.014), "wood_light", xf=xf)  # proud of the rails
    for sz in (0.5 * e, h - 0.5 * e):
        for s in (-1, 1):
            box((x, y + s * (d - e) * 0.5, z + sz), (w, e, e), "wood_light", xf=xf)
            box((x + s * (w - e) * 0.5, y, z + sz), (e, d, e), "wood_light", xf=xf)
    box((x, y, z + h * 0.985), (0.09, d * 0.92, 0.03), "wood_dark", xf=xf)


def sack(x, y, z, s=1.0, material="canvas"):
    ball((x, y, z + 0.2 * s), (0.56 * s, 0.5 * s, 0.46 * s), material, verts=14)
    rod((x, y, z + 0.36 * s), (x + 0.03 * s, y, z + 0.5 * s), 0.1 * s, material, 0.13 * s, verts=10)
    torus((x, y, z + 0.4 * s), 0.09 * s, 0.022 * s, "leather", B)


def helmet(x, y, z, metal="steel", crest="red"):
    """A closed helm with a brass brow and a crest, on a wooden stand."""
    rod((x, y, z), (x, y, z + 0.14), 0.13, "wood_dark", 0.07)
    ball((x, y, z + 0.36), (0.42, 0.46, 0.5), metal, verts=20)
    rod((x, y, z + 0.13), (x, y, z + 0.32), 0.2, metal, 0.21, verts=20)
    torus((x, y, z + 0.14), 0.2, 0.024, "brass", B)
    box((x, y - 0.21, z + 0.36), (0.3, 0.07, 0.05), "shadow")
    box((x, y - 0.225, z + 0.33), (0.05, 0.05, 0.3), "brass", bevel=0.008)
    box((x, y - 0.2, z + 0.43), (0.38, 0.08, 0.045), "brass", bevel=0.01)
    for i in range(7):
        a = math.radians(-35 + i * 25)
        box((x, y - 0.24 * math.cos(a) + 0.03, z + 0.4 + 0.27 * math.sin(a) + 0.02), (0.07, 0.13, 0.13), crest, rot=(math.degrees(a), 0, 0))


def sword(at, turn, length=1.0, blade="steel", hilt="gold", tilt=0.0):
    """Lies on its flat at `at` (the guard), pointing along +X turned by `turn` degrees."""
    x, y, z = at
    xf = c.pivot_rotation(at, (0, tilt, turn))
    w = 0.065 + 0.03 * length
    pts = [(x, y - w), (x + length * 0.86, y - w * 0.75), (x + length, y), (x + length * 0.86, y + w * 0.75), (x, y + w)]
    lay(pts, z, 0.03, blade, xf)
    box((x + length * 0.42, y, z + 0.016), (length * 0.7, 0.028, 0.012), "steel_dark", xf=xf)
    box((x - 0.02, y, z), (0.07, 0.4 * min(1.0, length / 0.8), 0.06), hilt, bevel=0.015, xf=xf)
    rod((x - 0.04, y, z), (x - 0.27, y, z), 0.032, "leather_dark", xf=xf)
    ball((x - 0.3, y, z), 0.1, hilt, verts=10, xf=xf)


def lay(pts, z, thick, material, xf=None, bone=B):
    """flat_poly, but lying down: the points are (x, y)."""
    n = len(pts)
    verts = [(px * c.S, py * c.S, (z - thick / 2) * c.S) for px, py in pts] + [(px * c.S, py * c.S, (z + thick / 2) * c.S) for px, py in pts]
    faces = [list(range(n - 1, -1, -1)), list(range(n, 2 * n))] + [[i, (i + 1) % n, n + (i + 1) % n, n + i] for i in range(n)]
    me = bpy.data.meshes.new("poly")
    me.from_pydata(verts, [], faces)
    me.update()
    o = bpy.data.objects.new("poly", me)
    bpy.context.collection.objects.link(o)
    bpy.context.view_layer.objects.active = o
    return c.finish(o, material, bone, 0.0, xf)


def shield(x, y, z, r=0.42, face="blue", lean=14):
    """Stands on its rim at (x, y, z), leaning back."""
    xf = c.pivot_rotation((x, y, z), (-lean, 0, 0))
    disc((x, y - 0.04, z + r), r, 0.07, "brass", xf=xf, verts=24)
    disc((x, y - 0.065, z + r), r * 0.86, 0.07, face, xf=xf, verts=24)
    box((x, y - 0.1, z + r), (r * 1.7, 0.03, 0.09), "brass", xf=xf)
    box((x, y - 0.1, z + r), (0.09, 0.03, r * 1.7), "brass", xf=xf)
    ball((x, y - 0.1, z + r), (0.26, 0.16, 0.26), "gold", xf=xf)


# ---------------------------------------------------------------- the counter

COUNTER_W, COUNTER_H = 5.0, 1.0  # the top adds a little to both


def build_stall():
    # A long timber box: a stone-dark plinth, five panels with pointed arches between iron-shod posts, a thick worn top.
    box((0, 0.52, 0.07), (COUNTER_W + 0.24, 1.04, 0.14), "wood_dark", bevel=0.025)
    box((0, 0.54, 0.55), (COUNTER_W, 0.86, 0.9), "wood_dark")
    panels = 5
    step = COUNTER_W / panels
    for i in range(panels):
        x = -COUNTER_W * 0.5 + (i + 0.5) * step
        box((x, 0.1, 0.55), (step - 0.18, 0.06, 0.78), "wood", bevel=0.012)
        flat_poly(pointed(x, 0.24, 0.62, 0.66), 0.065, 0.03, "brass", B)
        flat_poly(pointed(x, 0.27, 0.53, 0.58), 0.05, 0.03, "wood_dark", B)
        box((x, 0.03, 0.5), (0.05, 0.03, 0.46), "wood_light")
        box((x, 0.03, 0.58), (0.46, 0.03, 0.05), "wood_light")
    for i in range(panels + 1):
        x = -COUNTER_W * 0.5 + i * step
        box((x, 0.08, 0.57), (0.17, 0.16, 0.92), "wood_light", bevel=0.02)
        for z in (0.2, 0.92):
            box((x, 0.07, z), (0.2, 0.17, 0.13), "iron", bevel=0.012)
            ball((x, -0.02, z), 0.06, "brass", verts=8)
    top = 1.06
    for i in range(4):  # four planks
        box((0, 0.1 + i * 0.285, top), (COUNTER_W + 0.44, 0.275, 0.12), ("wood_light", "wood", "wood_light", "wood")[i], bevel=0.018)
    for s in (-1, 1):
        for i, y in enumerate((0.0, 1.05)):
            box((s * (COUNTER_W * 0.5 + 0.12), y + (0.06 if i == 0 else -0.06), top), (0.28, 0.26, 0.145), "iron", bevel=0.015)
        box((s * (COUNTER_W * 0.5 - 0.35), 0.52, top + 0.06), (0.08, 1.14, 0.025), "iron")

    top = 1.125
    # The cloth over the middle, its points hanging down the front, with the merchant's mark.
    box((0, 0.42, top + 0.008), (1.7, 1.1, 0.022), "red")
    for s in (-1, 1):
        box((s * 0.79, 0.42, top + 0.014), (0.06, 1.1, 0.022), "gold")
    drop = [(-0.85, 1.13), (-0.85, 0.62), (-0.57, 0.36), (-0.285, 0.6), (0.0, 0.3), (0.285, 0.6), (0.57, 0.36), (0.85, 0.62), (0.85, 1.13)]
    for z0, z1 in ((0, 1), (1, 2), (2, 3), (3, 4), (4, 5), (5, 6), (6, 7), (7, 8)):  # in strips: the outline is not convex
        a, b = drop[z0], drop[z1]
        if a[0] == b[0]:
            continue
        flat_poly([a, b, (b[0], 1.13), (a[0], 1.13)], -0.13, 0.025, "red", B)
        rod((a[0], -0.145, a[1]), (b[0], -0.145, b[1]), 0.022, "gold", verts=6)
    coin((0, -0.16, 0.8), 0.23)

    # Two posts at the back corners carry the lanterns.
    for s in (-1, 1):
        x = s * (COUNTER_W * 0.5 + 0.17)
        box((x, 1.2, 0.12), (0.34, 0.34, 0.24), "iron", bevel=0.03)
        box((x, 1.2, 1.5), (0.19, 0.19, 2.9), "wood", bevel=0.025)
        for z in (0.95, 2.1):
            box((x, 1.2, z), (0.23, 0.23, 0.12), "iron", bevel=0.012)
        box((x, 1.2, 2.98), (0.3, 0.3, 0.1), "iron", bevel=0.02)
        rod((x, 1.2, 3.02), (x, 1.2, 3.34), 0.11, "brass", 0.01, verts=8)
        rod((x, 1.2, 2.72), (x, 0.42, 2.86), 0.035, "iron", verts=8)   # the arm over the counter
        rod((x, 1.2, 2.25), (x, 0.72, 2.8), 0.028, "iron", verts=8)
        ball((x, 0.4, 2.86), 0.1, "brass", verts=10)
        rod((x, 0.5, 2.84), (x, 0.5, 2.68), 0.012, "iron", verts=6)
        lantern(x, 0.5, 2.7, 1.05)

    awning()
    wares(top)


def awning():
    """Over the merchant's back only: it starts behind the head, so nothing comes between it and the camera."""
    stripes, width = 9, 5.7
    each = width / stripes
    front, back, low, high = 2.15, 2.98, 3.0, 3.62  # y and z of the lower and the upper edge
    slope = math.degrees(math.atan2(high - low, back - front))
    length = math.hypot(high - low, back - front)
    for i in range(stripes):
        x = -width * 0.5 + (i + 0.5) * each
        m = "red" if i % 2 == 0 else "cream"
        box((x, (front + back) * 0.5, (low + high) * 0.5), (each * 0.995, length, 0.05), m, rot=(slope, 0, 0))
        half = each * 0.497
        scallop = [(x + half * math.cos(a), low - 0.2 + half * math.sin(a)) for a in (math.pi * (1 + k / 8) for k in range(9))]
        flat_poly([(x - half, low + 0.02)] + scallop + [(x + half, low + 0.02)], front, 0.04, m, B)
        ball((x, front - 0.01, low - 0.2 - half), 0.07, "gold", verts=8)
    rod((-width * 0.5 - 0.1, front, low + 0.03), (width * 0.5 + 0.1, front, low + 0.03), 0.045, "wood_dark", verts=8)
    for s in (-1, 1):
        x = s * (COUNTER_W * 0.5 + 0.17)
        rod((x, 1.2, 2.86), (x, 2.95, 3.5), 0.05, "wood_dark", verts=8)
        ball((s * (width * 0.5 + 0.12), front, low + 0.03), 0.13, "gold", verts=10)


def wares(top):
    # Potions at the left end, in a rack.
    box((-2.1, 0.62, top + 0.03), (0.95, 0.62, 0.06), "wood_dark", bevel=0.01)
    box((-2.1, 0.84, top + 0.14), (0.95, 0.12, 0.2), "wood_dark", bevel=0.01)
    vial(-2.42, 0.84, top + 0.24, "potion_green", 0.9)
    vial(-2.2, 0.84, top + 0.24, "potion_violet", 1.0)
    vial(-1.98, 0.84, top + 0.24, "potion_blue", 0.9)
    vial(-1.76, 0.84, top + 0.24, "potion_red", 1.0)
    flask(-2.36, 0.48, top + 0.06, "potion_red", 1.1)
    flask(-2.02, 0.45, top + 0.06, "potion_blue", 0.95)
    flask(-1.76, 0.5, top + 0.06, "potion_green", 0.8)

    # Rings on a stepped velvet tray, amulets on a stand behind it.
    box((-1.2, 0.36, top + 0.04), (0.62, 0.46, 0.08), "brass", bevel=0.01)
    box((-1.2, 0.36, top + 0.075), (0.54, 0.38, 0.06), "velvet", bevel=0.02)
    for (x, y), gem in zip(((-1.36, 0.28), (-1.04, 0.28), (-1.2, 0.46)), ("potion_red", "potion_blue", "potion_green")):
        torus((x, y, top + 0.16), 0.075, 0.021, "gold", B, rot=(72, 0, 0))
        ball((x, y + 0.025, top + 0.25), 0.075, gem, verts=8)
    rod((-1.2, 0.84, top), (-1.2, 0.84, top + 0.05), 0.16, "wood_dark", 0.14, verts=14)
    rod((-1.2, 0.84, top + 0.04), (-1.2, 0.84, top + 0.62), 0.028, "wood_light")
    rod((-1.52, 0.84, top + 0.6), (-0.88, 0.84, top + 0.6), 0.028, "wood_light")
    for x, gem in ((-1.44, "potion_violet"), (-1.2, "potion_red"), (-0.96, "potion_blue")):
        rod((x - 0.05, 0.81, top + 0.61), (x, 0.79, top + 0.32), 0.012, "gold", verts=6)
        rod((x + 0.05, 0.81, top + 0.61), (x, 0.79, top + 0.32), 0.012, "gold", verts=6)
        disc((x, 0.78, top + 0.27), 0.082, 0.035, "gold", verts=14)
        ball((x, 0.755, top + 0.27), (0.085, 0.05, 0.085), gem, verts=8)

    # The ledger, a pair of scales and the takings on the cloth.
    for s in (-1, 1):
        box((-0.36 + s * 0.15, 0.55, top + 0.055), (0.29, 0.4, 0.05), "parchment", rot=(0, s * 7, 0), bevel=0.01)
    box((-0.36, 0.55, top + 0.03), (0.64, 0.45, 0.025), "leather_dark")
    for i in range(4):
        box((-0.52, 0.42 + i * 0.08, top + 0.092), (0.17, 0.015, 0.006), "shadow", rot=(0, -7, 0))
    rod((0.34, 0.5, top), (0.34, 0.5, top + 0.05), 0.15, "brass", 0.11, verts=14)
    rod((0.34, 0.5, top + 0.04), (0.34, 0.5, top + 0.58), 0.026, "brass")
    ball((0.34, 0.5, top + 0.6), 0.08, "gold", verts=10)
    rod((0.08, 0.5, top + 0.5), (0.6, 0.5, top + 0.57), 0.018, "brass")
    for x, z in ((0.08, 0.5), (0.6, 0.57)):
        for dx in (-0.09, 0.09):
            rod((x, 0.5, top + z), (x + dx, 0.5, top + z - 0.27), 0.007, "brass", verts=6)
        rod((x, 0.5, top + z - 0.3), (x, 0.5, top + z - 0.26), 0.06, "brass", 0.125, verts=14)
    for i, (x, y, n) in enumerate(((0.12, 0.2, 5), (0.27, 0.13, 3), (0.3, 0.27, 7), (0.45, 0.17, 4), (-0.02, 0.1, 2))):
        for k in range(n):
            prim("cyl", (x + 0.008 * ((k * 7 + i) % 3 - 1), y, top + 0.035 + k * 0.032), (0.14, 0.14, 0.026), "gold" if (k + i) % 3 else "brass", B, verts=12)
    ball((0.08, 0.62, top + 0.05), 0.08, "gold", verts=8)

    # Blades on a rack of two blocks.
    for x in (1.1, 1.62):
        box((x, 0.5, top + 0.05), (0.1, 0.9, 0.1), "wood_dark", bevel=0.015)
    sword((1.02, 0.22, top + 0.13), 4, 0.95, "steel", "gold")
    sword((1.12, 0.52, top + 0.13), 0, 0.78, "steel_dark", "brass")
    sword((1.2, 0.8, top + 0.13), -3, 0.5, "steel", "red")

    # A helm and a gauntlet at the right end.
    helmet(2.24, 0.62, top)
    rod((2.42, 0.2, top + 0.08), (2.2, 0.18, top + 0.1), 0.1, "steel", 0.075, verts=12)
    ball((2.12, 0.17, top + 0.1), (0.17, 0.17, 0.13), "steel", verts=10)
    for i in range(4):
        rod((2.06, 0.11 + i * 0.04, top + 0.1), (1.95, 0.1 + i * 0.045, top + 0.05), 0.024, "steel_dark", verts=6)
    torus((2.42, 0.2, top + 0.08), 0.1, 0.018, "brass", B, rot=(0, 90, 0))

    # Leaning against the front, flat enough not to be walked into.
    shield(1.98, -0.1, 0.02, 0.4, "blue", 8)


# ---------------------------------------------------------------- along the walls

def shelf_frame(w, h, d, boards):
    for s in (-1, 1):
        box((s * (w * 0.5 - 0.05), d * 0.5, h * 0.5), (0.1, d, h), "wood", bevel=0.012)
        rod((s * (w * 0.5 - 0.05), d * 0.5, h), (s * (w * 0.5 - 0.05), d * 0.5, h + 0.2), 0.09, "brass", 0.01, verts=8)
    box((0, d - 0.03, h * 0.5), (w - 0.1, 0.05, h), "wood_dark")
    flat_poly([(x, z + h - 0.02) for x, z in ((-w * 0.5, 0), (-w * 0.5, 0.12), (-w * 0.2, 0.17), (0, 0.42), (w * 0.2, 0.17), (w * 0.5, 0.12), (w * 0.5, 0))], d - 0.05, 0.08, "wood", B)
    coin((0, d - 0.1, h + 0.14), 0.1, thick=0.03)
    for z in boards:
        box((0, d * 0.5, z), (w - 0.18, d * 0.94, 0.06), "wood_light", bevel=0.01)


def jar(x, y, z, s, material, lid="cream"):
    rod((x, y, z), (x, y, z + 0.13 * s), 0.09 * s, material, 0.14 * s, verts=12)
    rod((x, y, z + 0.13 * s), (x, y, z + 0.28 * s), 0.14 * s, material, 0.075 * s, verts=12)
    prim("cyl", (x, y, z + 0.29 * s), (0.18 * s, 0.18 * s, 0.05 * s), lid, B, verts=12)


def books(x, y, z, n, start=0):
    for i in range(n):
        m = ("red", "blue", "green", "leather", "velvet", "ochre")[(i + start) % 6]
        h = 0.32 + 0.06 * ((i * 5 + start) % 3)
        box((x + i * 0.095, y, z + h * 0.5), (0.085, 0.27, h), m, rot=(0, 9 if i == n - 1 else 0, 0), bevel=0.008)
        box((x + i * 0.095, y - 0.137, z + h * 0.72), (0.088, 0.01, 0.03), "gold", rot=(0, 9 if i == n - 1 else 0, 0))


def scrolls(x, y, z):
    for dx, dz in ((-0.11, 0.055), (0.0, 0.055), (0.11, 0.055), (-0.055, 0.15), (0.055, 0.15), (0, 0.245)):
        rod((x + dx, y - 0.2, z + dz), (x + dx, y + 0.2, z + dz), 0.052, "parchment", verts=10)
        rod((x + dx, y - 0.205, z + dz), (x + dx, y - 0.17, z + dz), 0.057, "red", verts=10)


def build_shelf():
    """Potions, jars, books and scrolls."""
    shelf_frame(2.2, 2.1, 0.55, (0.12, 0.72, 1.32, 1.9))
    y = 0.27
    crate(-0.62, y, 0.15, 0.6, 0.4, 0.4)
    sack(0.1, y, 0.15, 0.85)
    barrel(0.7, y, 0.15, 0.2, 0.5)
    books(-0.95, y, 0.75, 6)
    scrolls(-0.12, y, 0.75)
    jar(0.28, y, 0.75, 1.25, "clay")
    jar(0.62, y, 0.75, 1.1, "clay_pale", "red")
    jar(0.9, y, 0.75, 1.3, "blue")
    for i, m in enumerate(("potion_red", "potion_green", "potion_blue", "potion_violet", "potion_red")):
        flask(-0.88 + i * 0.29, y - 0.03, 1.35, m, 0.85 + 0.1 * (i % 2))
    books(0.6, y, 1.35, 4, 2)
    # On top, which is what the camera sees most of.
    jar(-0.86, y, 1.93, 1.4, "clay", "cream")
    jar(-0.5, y - 0.05, 1.93, 1.1, "green", "cream")
    candle(-0.22, y - 0.08, 1.93, 0.2)
    candle(-0.1, y + 0.03, 1.93, 0.12)
    box((0.3, y, 2.04), (0.5, 0.36, 0.2), "leather", bevel=0.02)
    box((0.3, y, 2.15), (0.52, 0.38, 0.05), "brass", bevel=0.01)
    flask(0.82, y, 1.93, "potion_violet", 1.15)


def build_armoury():
    """Helms, shields and blades."""
    shelf_frame(2.2, 2.1, 0.55, (0.12, 1.12, 1.9))
    y = 0.27
    shield(-0.62, 0.32, 0.16, 0.43, "red", 6)
    shield(0.42, 0.32, 0.16, 0.43, "green", 6)
    helmet(-0.72, y, 1.15, "steel", "blue")
    helmet(-0.02, y, 1.15, "steel_dark", "red")
    helmet(0.68, y, 1.15, "brass", "cream")
    sword((-0.75, 0.14, 1.96), 3, 1.25, "steel", "gold")
    sword((-0.6, 0.4, 1.96), -2, 1.05, "steel_dark", "brass")
    ball((0.86, y, 2.05), (0.3, 0.3, 0.24), "steel", verts=14)
    torus((0.86, y, 1.96), 0.16, 0.025, "brass", B)


def build_rack():
    """Long weapons leaning in a frame, and a suit of armour on a post beside them."""
    for s in (-1, 1):
        box((-0.45 + s * 0.72, 0.42, 0.75), (0.12, 0.12, 1.5), "wood", rot=(-6, 0, 0), bevel=0.015)
        box((-0.45 + s * 0.72, 0.32, 0.06), (0.14, 0.62, 0.12), "wood_dark", bevel=0.02)
    box((-0.45, 0.36, 1.2), (1.56, 0.1, 0.11), "wood_light", bevel=0.015)
    box((-0.45, 0.22, 0.22), (1.56, 0.2, 0.09), "wood_light", bevel=0.015)

    def shaft(x, z, m="wood_light"):
        rod((x, 0.16, 0.26), (x, 0.16 + 0.14 * z / 1.2, z), 0.032, m, verts=8)
        return 0.16 + 0.14 * z / 1.2

    y = shaft(-1.0, 2.0)  # a spear
    flat_poly([(-1.0, 2.5), (-1.11, 2.13), (-1.0, 1.96), (-0.89, 2.13)], y, 0.04, "steel", B)
    torus((-1.0, y, 1.96), 0.045, 0.018, "red", B)
    y = shaft(-0.62, 1.85, "wood_dark")  # an axe
    flat_poly([(-0.6, 1.8), (-0.32, 1.93), (-0.22, 1.66), (-0.34, 1.38), (-0.6, 1.55)], y - 0.02, 0.05, "steel", B)
    flat_poly([(-0.64, 1.75), (-0.84, 1.68), (-0.64, 1.6)], y - 0.02, 0.05, "steel_dark", B)
    y = shaft(-0.1, 1.55)  # a mace
    ball((-0.1, y, 1.68), 0.22, "steel_dark", verts=12)
    for i in range(6):
        a = i * math.pi / 3
        box((-0.1 + math.cos(a) * 0.11, y + math.sin(a) * 0.11, 1.68), (0.12, 0.035, 0.24), "steel", rot=(0, 0, math.degrees(a)))

    x = 0.78  # the armour
    box((x, 0.34, 0.05), (0.62, 0.5, 0.1), "wood_dark", bevel=0.02)
    rod((x, 0.34, 0.1), (x, 0.34, 1.5), 0.05, "wood")
    prim("sphere", (x, 0.3, 1.18), (0.66, 0.46, 0.72), "steel", B, verts=18)
    rod((x, 0.31, 0.62), (x, 0.31, 0.95), 0.36, "red_dark", 0.27, verts=18)
    box((x, 0.08, 1.2), (0.05, 0.05, 0.5), "brass", bevel=0.01)
    torus((x, 0.31, 0.95), 0.27, 0.035, "brass", B)
    for s in (-1, 1):
        ball((x + s * 0.36, 0.31, 1.42), (0.34, 0.36, 0.26), "steel_dark", verts=14)
        torus((x + s * 0.36, 0.31, 1.38), 0.165, 0.022, "brass", B)
    helmet(x, 0.31, 1.45, "steel", "red")


def build_stock():
    """Barrels, crates and sacks in a corner."""
    barrel(-0.62, 0.42, 0, 0.36, 0.95)
    barrel(0.12, 0.36, 0, 0.32, 0.82, "wood_dark")
    crate(0.78, 0.42, 0, 0.72, 0.66, 0.6, 8)
    crate(0.74, 0.46, 0.6, 0.5, 0.48, 0.42, -14)
    sack(0.36, 0.12, 0, 0.7)
    # A barrel of spare blades, hilts up.
    for i, (dx, dy, m) in enumerate(((-0.12, 0.02, "gold"), (0.08, 0.1, "brass"), (0.05, -0.1, "red"), (-0.04, 0.14, "gold"))):
        x, y = -0.62 + dx, 0.42 + dy
        rod((x, y, 0.9), (x + dx * 0.5, y + dy * 0.5, 1.32), 0.03, "leather_dark", verts=8)
        box((x + dx * 0.2, y + dy * 0.2, 1.1), (0.3, 0.06, 0.05), m, rot=(0, 0, i * 47), bevel=0.01)
        ball((x + dx * 0.5, y + dy * 0.5, 1.36), 0.09, m, verts=8)
    # Rolls of cloth stand in the other.
    for dx, dy, m, h in ((-0.1, 0.0, "blue", 0.5), (0.09, -0.06, "ochre", 0.38), (0.04, 0.12, "velvet", 0.62)):
        rod((0.12 + dx, 0.36 + dy, 0.75), (0.12 + dx * 1.5, 0.36 + dy * 1.5, 0.82 + h), 0.085, m, verts=12)
        rod((0.12 + dx * 1.5, 0.36 + dy * 1.5, 0.82 + h), (0.12 + dx * 1.5, 0.36 + dy * 1.5, 0.825 + h), 0.05, "cream", verts=10)


def build_low_stock():
    """For the wall on the camera's side: nothing here reaches a hero's knee."""
    crate(-0.72, 0.3, 0, 0.62, 0.46, 0.36, 4)
    sack(-0.1, 0.28, 0, 0.85)
    sack(0.36, 0.33, 0, 0.75, "leather")
    prim("cyl", (0.95, 0.28, 0.17), (0.34, 0.34, 0.7), "wood", B, rot=(0, 90, 6), verts=16)
    for dx in (-0.24, 0.0, 0.24):
        prim("cyl", (0.95 + dx, 0.28 + dx * 0.1, 0.17), (0.37, 0.37, 0.05), "iron", B, rot=(0, 90, 6), verts=16)
    jar(-0.62, 0.3, 0.36, 0.8, "clay")


def build_table():
    """A long table for the side wall: from the game's camera only its top is seen."""
    top = 0.82
    for x in (-1.15, 1.15):
        for y in (0.1, 0.56):
            box((x, y, top * 0.5), (0.11, 0.11, top), "wood", bevel=0.015)
        box((x, 0.33, 0.2), (0.07, 0.42, 0.08), "wood_dark")
    box((0, 0.33, 0.2), (2.3, 0.07, 0.08), "wood_dark")
    for i in range(3):
        box((0, 0.11 + i * 0.22, top), (2.6, 0.212, 0.08), ("wood_light", "wood", "wood_light")[i], bevel=0.012)
    top += 0.045
    # A runner, folded cloaks, boots, a jewel box and a set of knives.
    box((-0.1, 0.33, top), (1.0, 0.7, 0.018), "velvet")
    for s in (-1, 1):
        box((-0.1 + s * 0.46, 0.33, top + 0.004), (0.05, 0.7, 0.018), "gold")
    for i, m in enumerate(("blue", "ochre", "green")):
        box((-0.92, 0.34, top + 0.05 + i * 0.085), (0.46 - i * 0.03, 0.42 - i * 0.03, 0.08), m, rot=(0, 0, i * 5 - 4), bevel=0.03)
    box((-0.3, 0.4, top + 0.09), (0.4, 0.28, 0.16), "wood_dark", bevel=0.015)
    box((-0.3, 0.4, top + 0.165), (0.34, 0.22, 0.03), "velvet")
    for i, m in enumerate(("potion_red", "gold", "potion_blue", "gold", "potion_green", "gold")):
        ball((-0.42 + (i % 3) * 0.12, 0.34 + (i // 3) * 0.12, top + 0.2), 0.085, m, verts=8)
    xf = c.pivot_rotation((-0.3, 0.54, top + 0.17), (-58, 0, 0))
    box((-0.3, 0.4, top + 0.19), (0.4, 0.28, 0.05), "wood_dark", bevel=0.012, xf=xf)
    candle(0.12, 0.5, top, 0.22)
    candle(0.22, 0.42, top, 0.13)
    for i in range(3):
        sword((0.55 + i * 0.17, 0.52, top + 0.03), -90, 0.32 + 0.05 * i, "steel", ("gold", "brass", "red")[i])
    for x in (1.05, 1.2):
        rod((x, 0.4, top), (x, 0.42, top + 0.32), 0.07, "leather", 0.085, verts=12)
        box((x, 0.33, top + 0.045), (0.13, 0.28, 0.09), "leather", bevel=0.03)
        torus((x, 0.42, top + 0.31), 0.085, 0.02, "fur", B)


def build_sign():
    """Hangs from a wall at the origin, 1.05 m out over the doorway and square to the camera."""
    box((0, 0.0, 0.05), (0.2, 0.1, 0.9), "iron", bevel=0.02)
    rod((0, 0, 0.32), (0, -1.2, 0.32), 0.045, "iron", verts=8)
    rod((0, 0, -0.3), (0, -0.7, 0.3), 0.035, "iron", verts=8)
    ball((0, -1.24, 0.32), 0.13, "brass", verts=10)
    torus((0, -0.28, 0.12), 0.13, 0.022, "iron", B, rot=(0, 90, 0))
    y = -1.02
    rod((-0.42, y, 0.3), (0.42, y, 0.3), 0.03, "iron", verts=8)
    for s in (-1, 1):
        rod((s * 0.36, y, 0.3), (s * 0.36, y, 0.08), 0.018, "iron", verts=6)
    # A shield-shaped board with the coin on it.
    outline = [(-0.52, 0.1), (0.52, 0.1), (0.52, -0.5), (0.3, -0.85), (0, -1.05), (-0.3, -0.85), (-0.52, -0.5)]
    flat_poly(outline, y, 0.08, "brass", B)
    flat_poly([(px * 0.88, -0.44 + (pz + 0.44) * 0.88) for px, pz in outline], y - 0.012, 0.1, "red_dark", B)
    coin((0, y - 0.07, -0.4), 0.33)


# ---------------------------------------------------------------- the merchant

def build_keeper():
    # Boots and a long patched robe, wide enough to hide how he walks.
    for s in (-1, 1):
        prim("cube", (0.19 * s, -0.16, 0.08), (0.24, 0.42, 0.17), "leather_dark", "Hips", rot=(0, 0, 8 * s), bevel=0.05)
        ball((0.21 * s, -0.33, 0.1), (0.22, 0.2, 0.16), "leather_dark", "Hips", 12)
    limb((0, 0.02, 0.1), (0, 0.0, 0.98), 0.52, 0.37, "robe", "Hips", verts=24)
    torus((0, 0.02, 0.15), 0.515, 0.035, "ochre", "Hips")
    for i in range(12):  # folds
        a = math.radians(i * 30 + 12)
        limb((math.cos(a) * 0.51, 0.02 + math.sin(a) * 0.51, 0.12), (math.cos(a) * 0.36, math.sin(a) * 0.36, 0.95), 0.045, 0.02, "robe_dark", "Hips", verts=8)
    for x, z, m, r in ((0.44, 0.34, "ochre", 14), (-0.45, 0.42, "canvas", -10), (0.37, 0.68, "robe_dark", 22)):  # patches
        y = -math.sqrt(max((0.535 - 0.15 * (z - 0.1) / 0.88) ** 2 - x * x, 0.0))
        prim("cube", (x, y + 0.01, z), (0.17, 0.035, 0.17), m, "Hips", rot=(-9, r, math.degrees(math.atan2(x, -y))))

    # A stout body, stooped under the pack.
    prim("sphere", (0, -0.03, 1.13), (0.86, 0.74, 0.74), "robe", "Spine", verts=24)
    limb((0, -0.02, 1.2), (0, -0.1, 1.56), 0.42, 0.25, "robe", "Spine", verts=20)
    # The apron: a bib over the belly and a skirt with pockets, tools and a cloth.
    c.clipped_ellipsoid((0, -0.045, 1.13), (0.8, 0.8, 0.8), -0.36, 0.27, "leather", "Spine", half=-1)
    apron = c.pivot_rotation((0, -0.38, 0.95), (-11, 0, 0))
    for turn, low in ((0, 0.27), (-31, 0.36), (31, 0.36)):  # three panels, round the front of the robe
        xf = c.pivot_rotation((0, 0.02, 0.95), (0, 0, turn)) @ apron
        prim("cube", (0, -0.4, (0.95 + low) * 0.5), (0.31, 0.04, 0.95 - low), "leather", "Hips", bevel=0.012, xf=xf)
        prim("cube", (0, -0.405, low + 0.02), (0.32, 0.045, 0.045), "leather_dark", "Hips", xf=xf)
    for s in (-1, 1):
        prim("cube", (0.14 * s, -0.43, 0.62), (0.2, 0.06, 0.2), "leather_dark", "Hips", bevel=0.015, xf=apron)
        prim("cube", (0.14 * s, -0.455, 0.71), (0.21, 0.06, 0.035), "brass", "Hips", xf=apron)
    rod((-0.18, -0.44, 0.66), (-0.21, -0.44, 0.9), 0.035, "parchment", None, "Hips", xf=apron)
    rod((-0.1, -0.44, 0.66), (-0.09, -0.44, 0.86), 0.028, "red", None, "Hips", xf=apron)
    rod((0.13, -0.44, 0.66), (0.15, -0.44, 0.88), 0.016, "steel", 0.03, "Hips", xf=apron)
    prim("cyl", (0, -0.02, 0.93), (0.84, 0.78, 0.1), "leather_dark", "Hips", verts=24)
    prim("cube", (0, -0.415, 0.93), (0.17, 0.05, 0.14), "brass", "Hips", bevel=0.02)
    for x, y in ((0.34, -0.27), (-0.38, -0.2)):  # purses
        ball((x, y, 0.8), (0.2, 0.19, 0.24), "leather", "Hips", 12)
        torus((x, y, 0.89), 0.055, 0.018, "gold", "Hips")
    torus((-0.2, -0.43, 0.82), 0.07, 0.012, "iron", "Hips", rot=(90, 0, 0))  # keys
    for dx in (-0.05, 0.0, 0.05):
        rod((-0.2 + dx, -0.44, 0.76), (-0.2 + dx * 1.6, -0.44, 0.62), 0.012, "brass", None, "Hips", verts=6)
    for s in (-1, 1):  # pack straps
        limb((0.24 * s, -0.28, 1.46), (0.3 * s, -0.36, 1.1), 0.045, 0.045, "leather_dark", "Spine", verts=8)
        ball((0.27 * s, -0.345, 1.28), 0.09, "brass", "Spine", 8)

    # A mantle with a ragged edge, and a collar of fur.
    limb((0, -0.03, 1.3), (0, -0.12, 1.62), 0.54, 0.27, "ochre", "Spine", verts=20)
    for i in range(14):
        a = 2 * math.pi * (i + 0.5) / 14
        x, y = math.cos(a) * 0.53, -0.03 + math.sin(a) * 0.53
        limb((x * 0.98, y, 1.33), (x * 1.05, -0.03 + (y + 0.03) * 1.05, 1.14 - 0.04 * (i % 3)), 0.115, 0.012, "ochre", "Spine", verts=6)
    for i in range(15):
        a = 2 * math.pi * i / 15
        ball((math.cos(a) * 0.29, -0.13 + math.sin(a) * 0.27, 1.6 - 0.05 * math.sin(a) ** 2 - 0.05 * max(0.0, -math.sin(a))), (0.21, 0.2, 0.17), "fur", "Spine", 8)

    head()
    arms()
    pack()


def head():
    """A deep hood tipped back far enough for the spectacles to catch the light."""
    H = "Head"
    xf = c.pivot_rotation((0, -0.16, 1.62), (-12, 0, 0))
    prim("sphere", (0, -0.17, 1.86), (0.62, 0.66, 0.66), "robe", H, verts=24, xf=xf)
    limb((0, 0.0, 2.06), (0.02, 0.27, 2.2), 0.21, 0.12, "robe", H, xf=xf, verts=14)
    ball((0.02, 0.27, 2.2), 0.24, "robe", H, 12, xf=xf)
    limb((0.02, 0.27, 2.2), (0.06, 0.47, 2.04), 0.12, 0.035, "robe", H, xf=xf, verts=12)
    ball((0.065, 0.49, 2.02), 0.1, "gold", H, 8, xf=xf)
    # The opening: darkness inside a rolled brim.
    prim("sphere", (0, -0.33, 1.83), (0.46, 0.4, 0.5), "shadow", H, verts=20, xf=xf)
    o = torus((0, 0, 0), 0.245, 0.062, "ochre", H)
    o.matrix_world = xf @ c.Matrix.Translation(c.v(0, -0.42, 1.83)) @ Euler((math.radians(78), 0, 0)).to_matrix().to_4x4() @ c.Matrix.Diagonal((0.95, 1.12, 1.0, 1.0))
    bpy.ops.object.select_all(action="DESELECT")
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    # What there is to see of the face.
    ball((0, -0.44, 1.83), (0.32, 0.24, 0.34), "skin", H, 16, xf=xf)
    ball((0, -0.575, 1.79), (0.11, 0.17, 0.12), "skin", H, 12, xf=xf)
    for s in (-1, 1):
        prim("cyl", (0.088 * s, -0.555, 1.865), (0.15, 0.15, 0.035), "lens", H, rot=(84, 0, 6 * s), verts=16, xf=xf)
        prim("cyl", (0.088 * s, -0.545, 1.865), (0.185, 0.185, 0.03), "brass", H, rot=(84, 0, 6 * s), verts=16, xf=xf)
        prim("cube", (0.095 * s, -0.545, 1.965), (0.16, 0.07, 0.05), "beard", H, rot=(0, -12 * s, 0), bevel=0.015, xf=xf)
        limb((0.03 * s, -0.56, 1.745), (0.17 * s, -0.53, 1.7), 0.05, 0.012, "beard", H, xf=xf, verts=10)  # moustache
    # A long beard in two braids.
    prim("sphere", (0, -0.5, 1.66), (0.34, 0.2, 0.28), "beard", H, verts=16, xf=xf)
    for s in (-1, 1):
        p = [(0.07 * s, -0.55, 1.58), (0.1 * s, -0.59, 1.45), (0.1 * s, -0.59, 1.33), (0.095 * s, -0.57, 1.23)]
        for i, r in enumerate((0.085, 0.07, 0.058)):
            ball(tuple((Vector(p[i]) + Vector(p[i + 1])) * 0.5), (r * 2, r * 2, 0.17), "beard", H, 10, xf=xf)
        torus(p[3], 0.045, 0.02, "gold", H)
        limb(p[3], (0.09 * s, -0.55, 1.11), 0.05, 0.008, "beard", H, xf=xf, verts=8)


# The left hand rests on the counter; the right holds up a coin.
ARMS = {
    "L": dict(sh=(0.36, -0.08, 1.42), el=(0.6, -0.26, 1.16), wr=(0.42, -0.62, 1.2)),
    "R": dict(sh=(-0.36, -0.08, 1.42), el=(-0.62, -0.24, 1.14), wr=(-0.46, -0.52, 1.38)),
}


def arms():
    for side, a in ARMS.items():
        sh, el, wr = (Vector(a[k]) for k in ("sh", "el", "wr"))
        along = (wr - el).normalized()
        limb(tuple(sh), tuple(el), 0.17, 0.15, "robe", f"UpperArm_{side}")
        ball(tuple(el), 0.31, "robe", f"Forearm_{side}", 14)
        limb(tuple(el), tuple(wr - along * 0.05), 0.145, 0.19, "robe", f"Forearm_{side}")  # a wide sleeve
        limb(tuple(wr - along * 0.1), tuple(wr - along * 0.04), 0.2, 0.2, "ochre", f"Forearm_{side}")
        limb(tuple(wr - along * 0.1), tuple(wr + along * 0.04), 0.075, 0.07, "leather", f"Hand_{side}", verts=10)
        ball(tuple(wr + along * 0.08), (0.17, 0.17, 0.14), "leather", f"Hand_{side}", 12)
        for i in range(4):  # fingerless gloves
            off = Vector(((i - 1.5) * 0.043, 0, 0))
            tip = wr + along * 0.15 + off + (Vector((0, -0.1, -0.035)) if side == "L" else Vector((0, -0.04, 0.1)))
            limb(tuple(wr + along * 0.1 + off), tuple(tip), 0.026, 0.02, "skin", f"Hand_{side}", verts=8)
    x, y, z = COIN_AT
    disc((x, y, z), 0.13, 0.035, "gold", (78, 0, 0), "Coin", 20)
    prim("cube", (x, y - 0.018, z), (0.07, 0.03, 0.07), "brass", "Coin", rot=(-12, 0, 0))
    prim("cube", (x, y + 0.018, z), (0.07, 0.03, 0.07), "brass", "Coin", rot=(-12, 0, 0))


COIN_AT = (-0.44, -0.68, 1.62)
POLE_END = (0.7, -0.1, 2.62)


def pack():
    """Bigger than its owner: a stuffed sack in a wooden frame, with everything he could tie to it."""
    P = "Pack"
    prim("cube", (0, 0.55, 1.36), (0.86, 0.52, 0.94), "canvas", P, bevel=0.14)
    prim("cube", (0, 0.55, 1.84), (0.92, 0.6, 0.16), "leather", P, bevel=0.05)  # the flap
    for s in (-1, 1):
        limb((0.36 * s, 0.33, 0.78), (0.4 * s, 0.33, 2.14), 0.04, 0.04, "wood", P, verts=8)
        prim("cube", (0.2 * s, 0.55, 1.5), (0.07, 0.62, 0.8), "leather_dark", P, bevel=0.01)
        prim("cube", (0.2 * s, 0.86, 1.6), (0.13, 0.04, 0.12), "brass", P, bevel=0.01)
        prim("cube", (0.5 * s, 0.55, 1.2), (0.2, 0.4, 0.42), "leather", P, bevel=0.05)  # side pockets
        prim("cube", (0.5 * s, 0.55, 1.42), (0.22, 0.42, 0.07), "leather_dark", P, bevel=0.02)
    for z in (0.86, 1.95):
        limb((-0.46, 0.33, z), (0.46, 0.33, z), 0.035, 0.035, "wood", P, verts=8)
    # A bedroll across the top.
    prim("cyl", (0, 0.6, 2.06), (0.36, 0.36, 1.24), "red", P, rot=(0, 90, 0), verts=20)
    for x in (-0.63, 0.63):
        torus((x, 0.6, 2.06), 0.1, 0.05, "cream", P, rot=(0, 90, 0))
    for x in (-0.32, 0.32):
        torus((x, 0.6, 2.06), 0.182, 0.024, "leather_dark", P, rot=(0, 90, 0))
    # Scroll tubes, a sword nobody has bought yet, a pan and a kettle.
    limb((-0.3, 0.62, 1.8), (-0.42, 0.72, 2.5), 0.075, 0.075, "leather", P, verts=12)
    limb((-0.415, 0.717, 2.47), (-0.425, 0.725, 2.54), 0.085, 0.085, "brass", P, verts=12)
    limb((-0.13, 0.72, 1.8), (-0.18, 0.84, 2.42), 0.055, 0.055, "parchment", P, verts=10)
    limb((0.12, 0.74, 1.8), (0.2, 0.86, 2.36), 0.028, 0.028, "leather_dark", P, verts=8)
    prim("cube", (0.17, 0.82, 2.14), (0.3, 0.07, 0.06), "gold", P, rot=(0, 8, 0), bevel=0.012)
    ball((0.21, 0.87, 2.39), 0.1, "gold", P, 8)
    disc((-0.64, 0.56, 1.02), 0.2, 0.05, "steel_dark", (0, 90, 0), P, 18)
    limb((-0.64, 0.56, 1.2), (-0.64, 0.56, 1.5), 0.02, 0.02, "steel_dark", P, verts=6)
    ball((0.68, 0.58, 0.98), (0.26, 0.28, 0.26), "brass", P, 14)
    limb((0.68, 0.45, 1.0), (0.68, 0.32, 1.1), 0.035, 0.02, "brass", P, verts=8)
    torus((0.68, 0.58, 1.11), 0.09, 0.013, "iron", P, rot=(90, 0, 0))
    # A crooked pole that carries his lantern out over the shoulder.
    way = [(0.44, 0.5, 1.0), (0.52, 0.48, 1.9), (0.6, 0.36, 2.52), (0.68, 0.1, 2.72), POLE_END]
    for i, (a, b) in enumerate(zip(way, way[1:])):
        limb(a, b, 0.045 - i * 0.006, 0.039 - i * 0.006, "wood_dark", P, verts=8)
        ball(b, 0.08 - i * 0.012, "wood_dark", P, 8)
    lantern(*POLE_END, s=0.95, bone="Lantern")


def keeper_bones():
    bones = [
        ("Root", None, (0, 0, 0), (0, 0, 0.2)),
        ("Hips", "Root", (0, 0, 0.9), (0, 0, 1.05)),
        ("Spine", "Hips", (0, 0, 1.0), (0, -0.1, 1.55)),
        ("Head", "Spine", (0, -0.16, 1.62), (0, -0.2, 2.1)),
        ("Pack", "Spine", (0, 0.3, 1.45), (0, 0.6, 1.45)),
        ("Lantern", "Pack", POLE_END, (POLE_END[0], POLE_END[1], POLE_END[2] - 0.5)),
    ]
    for side, a in ARMS.items():
        wr, el = Vector(a["wr"]), Vector(a["el"])
        bones += [
            (f"UpperArm_{side}", "Spine", a["sh"], a["el"]),
            (f"Forearm_{side}", f"UpperArm_{side}", a["el"], a["wr"]),
            (f"Hand_{side}", f"Forearm_{side}", a["wr"], tuple(wr + (wr - el).normalized() * 0.18)),
        ]
    x, y, z = COIN_AT
    return bones + [("Coin", "Hand_R", COIN_AT, (x, y, z + 0.12))]


# ---------------------------------------------------------------- output

def export_prop(name):
    """One rigid mesh with its origin on the floor. Kept under an empty, so that Unity's model has a plain root."""
    bpy.ops.object.select_all(action="DESELECT")
    for o in c.parts:
        o.vertex_groups.clear()
        o.select_set(True)
    bpy.context.view_layer.objects.active = c.parts[0]
    bpy.ops.object.join()
    body = bpy.context.active_object
    body.name = body.data.name = name + "Mesh"
    bpy.context.scene.cursor.location = (0, 0, 0)
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    bpy.ops.object.empty_add(location=(0, 0, 0))
    root = bpy.context.active_object
    root.name = name
    body.parent = root
    body.select_set(True)
    root.select_set(True)
    path = os.path.join(MODELS, name + ".fbx")
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"EMPTY", "MESH"}, bake_anim=False,
                             apply_scale_options="FBX_SCALE_ALL", mesh_smooth_type="OFF", path_mode="AUTO")
    print("Exported", path)
    return body


def triangles(body):
    body.data.calc_loop_triangles()
    return len(body.data.loop_triangles)


def views(name, height, width, extra=()):
    """Front, three-quarter and from the game's camera, which stands south of everything here and looks down at 55 degrees."""
    scene = bpy.context.scene
    bpy.ops.mesh.primitive_plane_add(size=40, location=(0, 0, -0.002))
    floor = bpy.data.materials.new("floor")
    floor.use_nodes = True
    floor.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.1, 0.075, 0.055, 1)
    bpy.context.active_object.data.materials.append(floor)
    world = bpy.data.worlds.new("w")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.55, 0.56, 0.62, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.9
    scene.world = world
    for energy, rot in ((3.5, (48, 0, -32)), (1.0, (60, 0, 110))):
        light = bpy.data.lights.new("sun", "SUN")
        light.energy = energy
        o = bpy.data.objects.new("sun", light)
        o.rotation_euler = Euler([math.radians(a) for a in rot])
        scene.collection.objects.link(o)
    cam_data = bpy.data.cameras.new("cam")
    cam = bpy.data.objects.new("cam", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 32
    scene.cycles.use_denoising = True
    os.makedirs(RENDER_DIR, exist_ok=True)

    size = max(height, width)
    focus = Vector((0, 0.3, height * 0.5)) if name != "ShopSign" else Vector((0, -0.6, -0.3))
    bpy.data.objects["Plane"].location.z = -0.002 if name != "ShopSign" else -3
    for view, way, res in (("front", (0.0, -1.0, 0.18), (900, 800)), ("quarter", (0.75, -1.0, 0.45), (900, 800)), ("rear", (-0.8, 1.0, 0.45), (900, 800)),
                           ("game", (0.0, -math.cos(math.radians(55)), math.sin(math.radians(55))), (900, 800))):
        far = Vector(way).normalized() * size * 3.1
        cam_data.lens = 85
        cam.location = focus + far
        cam.rotation_euler = (-far).to_track_quat("-Z", "Y").to_euler()
        scene.render.resolution_x, scene.render.resolution_y = res
        scene.render.filepath = os.path.join(RENDER_DIR, f"{name}-{view}.png")
        bpy.ops.render.render(write_still=True)


PROPS = {  # name: (what builds it, height and width for the camera)
    "ShopStall": (build_stall, 3.6, 5.8),
    "ShopShelf": (build_shelf, 2.4, 2.2),
    "ShopArmoury": (build_armoury, 2.4, 2.2),
    "ShopRack": (build_rack, 2.5, 2.2),
    "ShopStock": (build_stock, 1.6, 2.2),
    "ShopLowStock": (build_low_stock, 0.6, 2.4),
    "ShopTable": (build_table, 1.2, 2.7),
    "ShopSign": (build_sign, 1.4, 1.4),
}

for prop, (build, tall, wide) in PROPS.items():
    if ONLY and prop not in ONLY:
        continue
    c.configure(1.0)
    make_materials()
    build()
    print("TRIS", prop, triangles(export_prop(prop)))
    if RENDER_DIR:
        views(prop, tall, wide)

if not ONLY or "Shopkeeper" in ONLY:
    c.configure(0.93)
    make_materials()
    build_keeper()
    armature = c.build_armature(keeper_bones())
    mesh = c.assemble("Shopkeeper", armature)
    c.export_fbx(os.path.join(MODELS, "Shopkeeper.fbx"), armature, mesh)
    print("TRIS Shopkeeper", triangles(mesh))
    if RENDER_DIR:
        views("Shopkeeper", 2.5, 1.9)
