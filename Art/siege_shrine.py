"""Builds the shrine that a Siege run defends.

Run (from the repo root):
    blender -b --python Art/siege_shrine.py                      # writes Assets/Models/SiegeShrine.fbx
    blender -b --python Art/siege_shrine.py -- --render DIR      # also renders preview PNGs into DIR

Its front faces -Y in Blender, which is +Z in Unity. Everything that never moves is one mesh; the crystal, the ring round it
and the eight votive flames are objects of their own, found by name in SiegeShrine, which turns them, colours them and puts
the flames out one by one as the shrine fails. Nothing may stand further out than SiegeShrine.Radius (1.5): that is where
bodies stop. The game's camera looks down at 55 degrees, so tops matter more than fronts.
"""
import math
import os
import random
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import bpy  # noqa: E402
from mathutils import Euler, Vector  # noqa: E402

import common as c  # noqa: E402
from common import limb, prim  # noqa: E402

HERE = os.path.dirname(os.path.abspath(__file__))
NAME = "SiegeShrine"
PATH = os.path.normpath(os.path.join(HERE, "..", "Assets", "Models", NAME + ".fbx"))

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
RENDER_DIR = argv[argv.index("--render") + 1] if "--render" in argv else None

B = "Prop"  # no bones; the helpers want a name
LOW, HIGH = 0.24, 0.5             # the tops of the two steps
RIM, UPPER = 1.5, 1.14            # how far out their corners are
FIRES, FIRE_AT = 8, 1.29          # the votive bowls stand at the corners of the lower step
BOWL = LOW + 0.24
GEM_AT = 2.36
rng = random.Random(4)            # the same chips and candles every time


def make_materials():
    m = c.mat
    m("stone", (0.115, 0.115, 0.135), rough=0.85)
    m("stone_light", (0.17, 0.165, 0.175), rough=0.85)
    m("mortar", (0.02, 0.02, 0.026), rough=0.95)
    m("marble", (0.47, 0.41, 0.32), rough=0.7)
    m("marble_dark", (0.27, 0.23, 0.18), rough=0.75)
    m("shadow", (0.012, 0.01, 0.012), rough=1.0)
    m("gold", (0.95, 0.6, 0.12), metallic=0.3, rough=0.3)
    m("brass", (0.5, 0.31, 0.1), metallic=0.4, rough=0.35)
    m("steel", (0.42, 0.45, 0.5), metallic=0.4, rough=0.3)
    m("red", (0.3, 0.02, 0.022), rough=0.85)
    m("red_dark", (0.17, 0.012, 0.018), rough=0.85)
    m("cream", (0.47, 0.36, 0.22), rough=0.9)
    m("parchment", (0.72, 0.6, 0.4), rough=0.9)
    m("moss", (0.05, 0.095, 0.03), rough=0.95)
    m("ember", (0.75, 0.2, 0.03), emit=(0.9, 0.25, 0.03), emit_strength=0.6)
    m("flame", (1.0, 0.62, 0.2), emit=(1.0, 0.55, 0.16), emit_strength=1.0)
    m("glow", (1.0, 0.75, 0.3), emit=(1.0, 0.62, 0.2), emit_strength=0.9)
    m("crystal", (0.95, 0.5, 0.08), rough=0.12, emit=(1.0, 0.42, 0.05), emit_strength=0.3)


# ---------------------------------------------------------------- shared pieces

def turned(degrees):
    return c.pivot_rotation((0, 0, 0), (0, 0, degrees))


def box(loc, size, material, rot=(0, 0, 0), bevel=0.0, xf=None):
    return prim("cube", loc, size, material, B, rot=rot, bevel=bevel, xf=xf)


def ball(loc, size, material, verts=14, rot=(0, 0, 0), xf=None):
    size = size if isinstance(size, tuple) else (size,) * 3
    return prim("sphere", loc, size, material, B, rot=rot, verts=verts, xf=xf)


def rod(a, b, r, material, r2=None, verts=10, xf=None):
    return limb(a, b, r, r if r2 is None else r2, material, B, xf=xf, verts=verts)


def drum(r, z0, z1, material, r2=None, verts=8, bevel=0.0):
    """An upright drum whose flat sides face the four ways and the diagonals."""
    bpy.ops.mesh.primitive_cone_add(radius1=r * c.S, radius2=(r if r2 is None else r2) * c.S, depth=(z1 - z0) * c.S, vertices=verts)
    o = bpy.context.active_object
    o.location = c.v(0, 0, (z0 + z1) / 2)
    o.rotation_euler = (0, 0, math.pi / verts if verts == 8 else 0)
    return c.finish(o, material, B, bevel)


def slab(pts, z0, z1, material, bevel=0.0):
    """A flat stone: its outline from above, anticlockwise."""
    n = len(pts)
    verts = [tuple(c.v(x, y, z0)) for x, y in pts] + [tuple(c.v(x, y, z1)) for x, y in pts]
    faces = [list(range(n - 1, -1, -1)), list(range(n, 2 * n))] + [[i, (i + 1) % n, n + (i + 1) % n, n + i] for i in range(n)]
    me = bpy.data.meshes.new("slab")
    me.from_pydata(verts, [], faces)
    me.update()
    o = bpy.data.objects.new("slab", me)
    bpy.context.collection.objects.link(o)
    bpy.context.view_layer.objects.active = o
    return c.finish(o, material, B, bevel)


def octagon(r, along):
    """A point on the outline of an octagon with corners at r: `along` counts its sides, from the middle of the front one."""
    side = math.floor(along)
    a, b = (math.radians(-112.5 + 45 * (side + k)) for k in (0, 1))
    t = along - side
    return (r * (math.cos(a) * (1 - t) + math.cos(b) * t), r * (math.sin(a) * (1 - t) + math.sin(b) * t))


def course(inner, outer, z0, z1, materials, stones, gap=0.012, chipped=True):
    """A ring of cut stones, `stones` to a side, none quite level with the next."""
    for i in range(8 * stones):
        a, b = i / stones + gap, (i + 1) / stones - gap
        lift = rng.uniform(-0.014, 0.006) if chipped else 0.0
        out = outer - (rng.uniform(0.0, 0.025) if chipped else 0.0)
        slab([octagon(inner, a), octagon(out, a), octagon(out, b), octagon(inner, b)], z0, z1 + lift, rng.choice(materials), 0.022)


def candle(x, y, z, h):
    r = 0.042
    rod((x, y, z), (x, y, z + h), r * 1.1, "parchment", r, verts=9)
    ball((x, y, z + 0.012), (r * 3.4, r * 3.0, 0.04), "parchment", 8)
    rod((x, y, z + h), (x, y, z + h + 0.1), 0.026, "flame", 0.002, verts=7)


# ---------------------------------------------------------------- the shrine

def build_steps():
    drum(RIM * 0.965, 0.0, LOW - 0.05, "mortar")
    course(0.9, RIM - 0.01, 0.0, LOW, ("stone", "stone", "stone_light"), 2)
    drum(UPPER * 0.96, LOW - 0.05, HIGH - 0.05, "mortar")
    course(0.42, UPPER, LOW - 0.02, HIGH, ("marble", "marble", "marble_dark"), 2)
    # An inlaid band runs round the foot of the upper step, and a thin one along its edge.
    course(UPPER + 0.03, UPPER + 0.085, LOW - 0.03, LOW + 0.018, ("gold",), 1, 0.0, False)
    course(UPPER - 0.1, UPPER - 0.065, HIGH - 0.03, HIGH + 0.012, ("brass",), 1, 0.0, False)
    # Moss where the stones meet the floor and in a joint or two.
    for along, r, z, s in ((0.86, 1.43, 0.05, 0.2), (2.2, 1.44, 0.04, 0.24), (3.55, 1.4, LOW, 0.16), (4.9, 1.43, 0.06, 0.26), (6.4, 1.44, 0.04, 0.2),
                           (7.3, 1.36, LOW, 0.15), (1.7, 1.2, LOW, 0.14), (5.45, 1.21, LOW, 0.17)):
        x, y = octagon(r - 0.03, along)
        ball((x, y, z), (s, s * 0.8, s * 0.35), "moss", 9, rot=(0, 0, along * 70))


def build_cloth(turn):
    """A runner that falls from the pedestal down both steps, like the rugs in the merchant's room."""
    xf = turned(turn)
    wide = 0.36
    flat_low, flat_high = -RIM * math.cos(math.pi / 8), -UPPER * math.cos(math.pi / 8)

    def run(w, thick, material):
        box((0, (flat_high - 0.4) / 2, HIGH + thick / 2), (w, -flat_high - 0.4 + 0.03, thick), material, xf=xf)
        box((0, flat_high - 0.012 - thick / 2, (HIGH + LOW) / 2 + 0.01), (w, thick, HIGH - LOW + 0.02 + thick), material, xf=xf)
        box((0, (flat_low + flat_high) / 2 - 0.01, LOW + 0.02 + thick / 2), (w, flat_high - flat_low + 0.02, thick), material, xf=xf)
        box((0, flat_low - 0.012 - thick / 2 + 0.02, 0.17), (w, thick, 0.2), material, xf=xf)

    run(wide, 0.022, "cream")
    run(wide - 0.075, 0.032, "red")
    for y, z in ((-0.72, HIGH + 0.034), (flat_low + 0.17, LOW + 0.054)):
        box((0, y, z), (0.15, 0.15, 0.012), "gold", rot=(0, 0, 45), xf=xf)
        box((0, y, z + 0.004), (0.075, 0.075, 0.012), "red_dark", rot=(0, 0, 45), xf=xf)


def build_pedestal():
    drum(0.5, HIGH - 0.02, HIGH + 0.1, "marble_dark", bevel=0.02)
    drum(0.44, HIGH + 0.1, HIGH + 0.16, "gold", 0.4)
    drum(0.38, HIGH + 0.16, 1.36, "marble", 0.33)
    drum(0.36, 1.33, 1.38, "gold", 0.4)
    drum(0.4, 1.38, 1.52, "marble", 0.53, bevel=0.015)
    drum(0.55, 1.52, 1.6, "gold", 0.55, bevel=0.015)
    drum(0.45, 1.6, 1.612, "shadow")
    drum(0.33, 1.61, 1.625, "ember", 0.3)
    for turn in (0, 90, 180, 270):
        xf = turned(turn)
        # A lit sign cut into each face that shows between the guardians.
        box((0, -0.345, 1.0), (0.2, 0.05, 0.5), "shadow", bevel=0.01, xf=xf)
        box((0, -0.372, 1.0), (0.13, 0.02, 0.13), "glow", rot=(0, 45, 0), xf=xf)
        box((0, -0.38, 1.0), (0.085, 0.02, 0.085), "shadow", rot=(0, 45, 0), xf=xf)
        for z, size in ((1.0, 0.04), (1.155, 0.035), (0.845, 0.035)):
            box((0, -0.386, z), (size, 0.02, size), "glow", rot=(0, 45, 0), xf=xf)
        # Claws that seem to have held the crystal once.
        way = [(0, -0.47, 1.56), (0, -0.63, 1.74), (0, -0.66, 1.98), (0, -0.55, 2.2), (0, -0.46, 2.29)]
        for i, (a, b) in enumerate(zip(way, way[1:])):
            rod(a, b, 0.07 - i * 0.014, "gold", 0.056 - i * 0.014, xf=xf)
            ball(b, 0.112 - i * 0.028, "gold", 10, xf=xf)
        ball((0, -0.52, 1.57), (0.2, 0.17, 0.15), "gold", 12, xf=xf)


def build_guardian(turn):
    """A hooded figure on one knee, both hands on the sword planted before it."""
    xf = turned(turn)
    y, z = -0.72, HIGH

    def b(loc, size, material, rot=(0, 0, 0), verts=14):
        ball((loc[0], y + loc[1], z + loc[2]), size, material, verts, rot, xf)

    def r(a, e, r1, material, r2=None, verts=10):
        rod((a[0], y + a[1], z + a[2]), (e[0], y + e[1], z + e[2]), r1, material, r2, verts, xf)

    # The robe pools on the step; one knee is up.
    r((0, 0.02, 0), (0, 0.03, 0.4), 0.3, "marble", 0.17, 14)
    b((0, 0.04, 0.03), (0.68, 0.58, 0.12), "marble_dark")
    b((-0.12, -0.13, 0.25), (0.21, 0.27, 0.3), "marble")
    r((-0.12, -0.2, 0.27), (-0.13, -0.22, 0.0), 0.085, "marble", 0.11)
    b((0.14, -0.06, 0.12), (0.24, 0.42, 0.22), "marble")
    for x in (-0.2, -0.07, 0.08, 0.21):  # folds down the back
        r((x * 0.6, 0.12, 0.46), (x * 1.15, 0.24, 0.02), 0.035, "marble_dark", 0.05, 8)
    r((0, 0.02, 0.36), (0, -0.01, 0.68), 0.17, "marble", 0.19, 14)
    r((0, 0.02, 0.37), (0, 0.02, 0.42), 0.185, "gold", 0.18, 14)
    # Mantle and hood, the head bowed over the hilt.
    b((0, 0.0, 0.7), (0.54, 0.34, 0.24), "marble", verts=16)
    b((-0.21, -0.01, 0.7), (0.2, 0.25, 0.22), "marble_dark")
    b((0.21, -0.01, 0.7), (0.2, 0.25, 0.22), "marble_dark")
    b((0, 0.0, 0.89), (0.29, 0.33, 0.34), "marble", (24, 0, 0), 16)
    r((0, 0.0, 0.94), (0, 0.12, 1.13), 0.135, "marble", 0.015, 14)      # the cowl's peak falls back
    b((0, -0.1, 0.86), (0.25, 0.14, 0.31), "marble_dark", (24, 0, 0), 14)  # its rim, and the dark inside it
    b((0, -0.135, 0.85), (0.165, 0.11, 0.225), "shadow", (24, 0, 0), 12)
    r((0, -0.06, 0.72), (0, 0.0, 0.8), 0.19, "marble_dark", 0.13, 14)
    # Arms, hands, sword.
    for s in (-1, 1):
        r((0.22 * s, -0.03, 0.68), (0.2 * s, -0.17, 0.52), 0.075, "marble", 0.065)
        r((0.2 * s, -0.17, 0.52), (0.035 * s, -0.3, 0.6), 0.07, "marble", 0.045)
        b((0.03 * s, -0.31, 0.615), (0.085, 0.085, 0.095), "marble_dark", verts=10)
    at = -0.32
    box((0, y + at, z + 0.25), (0.085, 0.026, 0.52), "steel", xf=xf)
    box((0, y + at - 0.008, z + 0.27), (0.024, 0.026, 0.46), "brass", xf=xf)
    box((0, y + at, z + 0.52), (0.3, 0.06, 0.05), "gold", bevel=0.012, xf=xf)
    r((0, at, 0.54), (0, at, 0.7), 0.026, "red_dark")
    b((0, at, 0.72), 0.085, "gold", verts=10)


def build_offerings():
    """What people left here: candles burnt down to all heights, scrolls, coins and a wreath."""
    for along, r in ((0.8, 0.99), (1.23, 1.0), (2.75, 0.98), (3.24, 1.0), (4.78, 0.99), (5.2, 1.0), (6.77, 0.98), (7.22, 1.0)):
        for _ in range(2):
            x, y = octagon(r + rng.uniform(-0.05, 0.02), along + rng.uniform(-0.05, 0.05))
            candle(x + rng.uniform(-0.045, 0.045), y + rng.uniform(-0.045, 0.045), HIGH - 0.01, rng.uniform(0.07, 0.24))
    for along in (0.27, 1.62, 2.3, 3.7, 4.3, 5.68, 6.3, 7.72):
        x, y = octagon(1.31 + rng.uniform(-0.03, 0.03), along)
        candle(x, y, LOW - 0.01, rng.uniform(0.08, 0.2))
    for x, y, turn in ((0.33, -1.25, 24), (-0.4, 1.24, -15)):
        xf = c.pivot_rotation((x, y, LOW), (0, 0, turn))
        rod((x - 0.12, y, LOW + 0.035), (x + 0.12, y, LOW + 0.035), 0.036, "parchment", xf=xf)
        rod((x - 0.02, y, LOW + 0.035), (x + 0.02, y, LOW + 0.035), 0.041, "red", xf=xf)
    for x, y in ((-0.33, -1.27), (-0.27, -1.22), (-0.36, -1.2), (1.24, 0.31), (1.19, 0.25)):
        prim("cyl", (x, y, LOW + 0.02), (0.1, 0.1, 0.022), "gold", B, rot=(rng.uniform(-8, 8), rng.uniform(-8, 8), 0), verts=12)
    for i in range(14):  # the wreath, against the step on the right of the front
        a = i / 14 * math.tau
        ball((0.36 + 0.115 * math.cos(a), -1.13, LOW + 0.14 + 0.115 * math.sin(a)), (0.075, 0.05, 0.06), "moss" if i % 4 else "red", 8)


def build_bowls():
    for i in range(FIRES):
        x, y = (FIRE_AT * f(math.radians(-112.5 + 45 * i)) for f in (math.cos, math.sin))
        rod((x, y, LOW - 0.02), (x, y, LOW + 0.03), 0.11, "marble_dark", 0.095, 12)
        rod((x, y, LOW + 0.03), (x, y, LOW + 0.12), 0.04, "gold", 0.05, 10)
        rod((x, y, LOW + 0.11), (x, y, BOWL), 0.055, "brass", 0.13, 12)
        rod((x, y, BOWL - 0.02), (x, y, BOWL + 0.012), 0.142, "gold", 0.142, 12)
        rod((x, y, BOWL + 0.008), (x, y, BOWL + 0.02), 0.11, "shadow", 0.1, 12)


# ---------------------------------------------------------------- what moves

def take(name, origin, material=None):
    """Joins the parts built since the last call into an object of their own that turns about `origin`."""
    bpy.ops.object.select_all(action="DESELECT")
    for o in c.parts:
        o.vertex_groups.clear()
        o.select_set(True)
    bpy.context.view_layer.objects.active = c.parts[0]
    bpy.ops.object.join()
    o = bpy.context.active_object
    o.name = o.data.name = name
    bpy.context.scene.cursor.location = c.v(*origin)
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    c.parts.clear()
    return o


def facets(o):
    """Flat shading: a cut stone has edges."""
    bpy.ops.object.select_all(action="DESELECT")
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.shade_flat()


def build_gem():
    z = GEM_AT
    for (r1, r2, a, b) in ((0.02, 0.4, z - 0.66, z - 0.08), (0.4, 0.4, z - 0.08, z + 0.1), (0.4, 0.02, z + 0.1, z + 0.68)):
        o = limb((0, 0, a), (0, 0, b), r1, r2, "crystal", B, verts=6)
        facets(o)


def build_ring():
    bpy.ops.mesh.primitive_torus_add(major_radius=0.66 * c.S, minor_radius=0.03 * c.S, major_segments=40, minor_segments=8)
    o = bpy.context.active_object
    o.location = c.v(0, 0, GEM_AT)
    c.finish(o, "gold", B)
    for i in range(8):
        a = i * math.pi / 4
        at = (0.66 * math.cos(a), 0.66 * math.sin(a), GEM_AT)
        if i % 2 == 0:
            ball(at, 0.13, "gold", 10)
            ball((at[0] * 1.06, at[1] * 1.06, GEM_AT + 0.03), 0.08, "glow", 8)
        else:
            box(at, (0.085, 0.085, 0.085), "brass", rot=(45, 0, math.degrees(a)))


def build_flame(x, y):
    z = BOWL + 0.01
    ball((x, y, z + 0.1), (0.22, 0.22, 0.2), "flame", 10)
    rod((x, y, z + 0.13), (x, y, z + 0.42), 0.105, "flame", 0.003, verts=10)


# ---------------------------------------------------------------- output

def views():
    """Front, three-quarter and from the game's camera, which stands south of the shrine and looks down at 55 degrees."""
    scene = bpy.context.scene
    bpy.ops.mesh.primitive_plane_add(size=40, location=(0, 0, -0.002))
    floor = bpy.data.materials.new("floor")
    floor.use_nodes = True
    floor.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.08, 0.082, 0.09, 1)
    bpy.context.active_object.data.materials.append(floor)
    world = bpy.data.worlds.new("w")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.5, 0.55, 0.65, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.7
    scene.world = world
    for energy, rot in ((3.2, (38, 0, 38)), (0.7, (60, 0, -110))):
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
    focus = Vector((0, 0, 1.35))
    for view, way in (("front", (0.0, -1.0, 0.18)), ("quarter", (0.75, -1.0, 0.5)),
                      ("game", (0.0, -math.cos(math.radians(55)), math.sin(math.radians(55))))):
        far = Vector(way).normalized() * 10.5
        cam_data.lens = 85
        cam.location = focus + far
        cam.rotation_euler = (-far).to_track_quat("-Z", "Y").to_euler()
        scene.render.resolution_x, scene.render.resolution_y = 900, 900
        scene.render.filepath = os.path.join(RENDER_DIR, f"{NAME}-{view}.png")
        bpy.ops.render.render(write_still=True)


c.configure(1.0)
make_materials()
build_steps()
for turn in (0, 90, 180, 270):
    build_cloth(turn)
    build_guardian(turn + 45)
build_pedestal()
build_offerings()
build_bowls()
shown = [take("Stone", (0, 0, 0))]
build_gem()
shown.append(take("Crystal", (0, 0, GEM_AT)))
build_ring()
shown.append(take("Ring", (0, 0, GEM_AT)))
for i in range(FIRES):
    x, y = (FIRE_AT * f(math.radians(-112.5 + 45 * i)) for f in (math.cos, math.sin))
    build_flame(x, y)
    shown.append(take(f"Flame{i}", (x, y, BOWL + 0.01)))

reach = max(math.hypot(*(o.matrix_world @ v.co).xy) for o in shown for v in o.data.vertices)
assert reach <= 1.5, f"stands {reach:.3f} m out, further than bodies stop"
for o in shown:
    o.data.calc_loop_triangles()
print("TRIS", NAME, sum(len(o.data.loop_triangles) for o in shown), f"reach {reach:.3f} top {max((o.matrix_world @ v.co).z for o in shown for v in o.data.vertices):.2f}")

# Kept under an empty, so that Unity's model has a plain root.
bpy.ops.object.empty_add(location=(0, 0, 0))
top = bpy.context.active_object
top.name = NAME
bpy.ops.object.select_all(action="DESELECT")
for o in shown:
    o.parent = top
    o.select_set(True)
top.select_set(True)
bpy.ops.export_scene.fbx(filepath=PATH, use_selection=True, object_types={"EMPTY", "MESH"}, bake_anim=False,
                         apply_scale_options="FBX_SCALE_ALL", mesh_smooth_type="OFF", path_mode="AUTO")
print("Exported", PATH)
if RENDER_DIR:
    views()
