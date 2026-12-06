# Preview stills of the corn-field maze kit: a small test maze laid out the way the game lays the kit out, and line-ups of the pieces.
#   blender -b ArtSource/Maze/MazeKit_Corn.blend -t 4 --python ArtSource/Maze/_build/MazeKit_Corn_render.py -- <out dir> [view ...] [res=960x540] [samples=24] [cycles]
# The .blend is not saved. Views: game (the in-game camera: 10 m up, 78 deg pitch, 72 deg FOV, the field's linear fog 8-28 m), and the others below.
# "final" writes mazekit_corn_game.png and mazekit_corn_beauty.png into the out dir.
import math
import os
import random
import sys

import bpy
from mathutils import Vector

CELL = 7.0
FOG = (0.86, 0.74, 0.52)
FOG_RANGE = (8.0, 28.0)
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = ARGS[0]
RES = next((tuple(int(v) for v in a[4:].split("x")) for a in ARGS if a.startswith("res=")), (960, 540))
SAMPLES = next((int(a[8:]) for a in ARGS if a.startswith("samples=")), 24)
CYCLES = "cycles" in ARGS
ONLY = [a for a in ARGS[1:] if "=" not in a and a != "cycles"]
N = 6  # cells a side of the test maze
CLEAR = (3, 0)  # south-west cell of the 3 x 3 clearing


def lin(c):
    return tuple(v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4 for v in c)


def prep_materials():
    """The game's linear fog in the material; magenta on any opaque face seen from behind (Unity would cull it);
    leaf cards keep their authored normals on both sides, as URP Lit does."""
    for mat in bpy.data.materials:
        if not mat.name.startswith("MZ_CRN_"):
            continue
        nt = mat.node_tree
        out = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL")
        bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
        geo = nt.nodes.new("ShaderNodeNewGeometry")
        surface = bsdf.outputs[0]
        cut = mat.name.endswith("Cut")
        if cut:
            nm = next((n for n in nt.nodes if n.type == "NORMAL_MAP"), None)
            sign = nt.nodes.new("ShaderNodeMath")
            sign.operation = "MULTIPLY_ADD"
            sign.inputs[1].default_value = -2.0
            sign.inputs[2].default_value = 1.0
            nt.links.new(geo.outputs["Backfacing"], sign.inputs[0])
            scale = nt.nodes.new("ShaderNodeVectorMath")
            scale.operation = "SCALE"
            nt.links.new(nm.outputs["Normal"] if nm else geo.outputs["Normal"], scale.inputs[0])
            nt.links.new(sign.outputs[0], scale.inputs["Scale"])
            nt.links.new(scale.outputs[0], bsdf.inputs["Normal"])
        else:
            warn = nt.nodes.new("ShaderNodeEmission")
            warn.inputs["Color"].default_value = (1.0, 0.0, 1.0, 1.0)
            warn.inputs["Strength"].default_value = 3.0
            mixb = nt.nodes.new("ShaderNodeMixShader")
            nt.links.new(geo.outputs["Backfacing"], mixb.inputs["Fac"])
            nt.links.new(surface, mixb.inputs[1])
            nt.links.new(warn.outputs[0], mixb.inputs[2])
            surface = mixb.outputs[0]
            mat.use_backface_culling = False
        cam = nt.nodes.new("ShaderNodeCameraData")
        ramp = nt.nodes.new("ShaderNodeMapRange")
        ramp.inputs["From Min"].default_value = FOG_RANGE[0]
        ramp.inputs["From Max"].default_value = FOG_RANGE[1]
        ramp.label = "fog"
        ramp.name = "fog"
        nt.links.new(cam.outputs["View Distance"], ramp.inputs["Value"])
        fog = nt.nodes.new("ShaderNodeEmission")
        fog.inputs["Color"].default_value = (*lin(FOG), 1.0)
        mix = nt.nodes.new("ShaderNodeMixShader")
        nt.links.new(ramp.outputs[0], mix.inputs["Fac"])
        nt.links.new(surface, mix.inputs[1])
        nt.links.new(fog.outputs[0], mix.inputs[2])
        final = mix.outputs[0]
        if cut:
            alpha = bsdf.inputs["Alpha"].links[0].from_socket
            nt.links.remove(bsdf.inputs["Alpha"].links[0])
            hole = nt.nodes.new("ShaderNodeBsdfTransparent")
            cutm = nt.nodes.new("ShaderNodeMixShader")
            nt.links.new(alpha, cutm.inputs["Fac"])
            nt.links.new(hole.outputs[0], cutm.inputs[1])
            nt.links.new(final, cutm.inputs[2])
            final = cutm.outputs[0]
        nt.links.new(final, out.inputs["Surface"])


def set_fog(on):
    for mat in bpy.data.materials:
        if mat.name.startswith("MZ_CRN_"):
            n = mat.node_tree.nodes.get("fog")
            n.inputs["To Max"].default_value = 1.0 if on else 0.0


def place(coll, key, loc, rot=0.0, scale=None):
    src = bpy.data.objects["MZ_CRN_" + key]
    o = bpy.data.objects.new(key, src.data)
    o.location = loc
    o.rotation_euler = (0.0, 0.0, rot)
    if scale:
        o.scale = scale
    coll.objects.link(o)
    return o


def collection(name):
    c = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(c)
    return c


def crow(coll, loc, heading, flap=0.8):
    place(coll, "Crow", loc, heading)
    place(coll, "CrowWing", (loc[0], loc[1], loc[2] - 0.02), heading, scale=(1.0, 1.0, flap))


LAYOUT = [
    "+---+---+   +---+---+---+",
    "|           |           |",
    "+   +---+---+   +---+   +",
    "|   |       |   |       |",
    "+   +   +   +   +   +---+",
    "|   |   |       |       |",
    "+   +   +---+---+---+   +",
    "|   |       |           |",
    "+   +---+   +           +",
    "|           |           |",
    "+---+   +   +           +",
    "|       |   |           |",
    "+---+---+---+---+---+---+",
]


def build_maze(coll, n=N, seed=7):
    """A hand-drawn 6 x 6 patch with a 3 x 3 clearing, dressed with the kit the way LabyrinthMode will."""
    rng = random.Random(seed)
    hwall, vwall = set(), set()  # edge from corner (i, j) to (i + 1, j); to (i, j + 1)
    for r, line in enumerate(LAYOUT):
        j = n - r // 2
        if r % 2 == 0:
            for i in range(n):
                if line[i * 4 + 1:i * 4 + 4] == "---":
                    hwall.add((i, j))
        else:
            for i in range(n + 1):
                if line[i * 4] == "|":
                    vwall.add((i, j - 1))
    c0, c1 = CLEAR
    exit_edge = (2, n)
    hwall.discard(exit_edge)
    broken = (2, 3)
    vwall.discard(broken)
    place(coll, "WallBroken", (broken[0] * CELL, broken[1] * CELL + 3.5, 0))
    kinds = ("WallA", "WallA", "WallA", "WallB", "WallA", "WallC")
    for (i, j) in sorted(vwall):
        place(coll, rng.choice(kinds), (i * CELL, j * CELL + 3.5, 0), rng.choice((0.0, math.pi)))
    for (i, j) in sorted(hwall):
        place(coll, rng.choice(kinds), (i * CELL + 3.5, j * CELL, 0), rng.choice((math.pi / 2, -math.pi / 2)))
    shapes = {"NodeEnd": {"S"}, "NodeStraight": {"S", "N"}, "NodeCorner": {"S", "E"}, "NodeTee": {"S", "N", "E"}, "NodeCross": {"S", "N", "E", "W"}}
    turn = {"S": "E", "E": "N", "N": "W", "W": "S"}
    for i in range(n + 1):
        for j in range(n + 1):
            d = set()
            if (i, j) in vwall:
                d.add("N")
            if (i, j - 1) in vwall:
                d.add("S")
            if (i, j) in hwall:
                d.add("E")
            if (i - 1, j) in hwall:
                d.add("W")
            for key, arms in shapes.items():
                cur = set(arms)
                for k in range(4):
                    if cur == d:
                        place(coll, key, (i * CELL, j * CELL, 0), k * math.pi / 2)
                        break
                    cur = {turn[a] for a in cur}
                else:
                    continue
                break
    for a in range(-1, 5):
        for b in range(-1, 5):
            place(coll, "FloorB" if (a * 7 + b * 3) % 4 == 0 else "FloorA", (a * 14.0 + 7.0, b * 14.0 + 7.0, 0))
    ex = (exit_edge[0] * CELL + 3.5, n * CELL, 0)
    place(coll, "ExitFloor", ex)
    place(coll, "ExitBeacon", (exit_edge[0] * CELL, n * CELL + 0.6, 0))
    place(coll, "ExitBeacon", ((exit_edge[0] + 1) * CELL, n * CELL + 0.6, 0))
    # the clearing's crop circle, scarecrow and crows
    mid = ((c0 + 1.5) * CELL, (c1 + 1.5) * CELL)
    place(coll, "CropCircleA", (mid[0], mid[1], 0.03))
    place(coll, "Scarecrow", (mid[0] + 3.5, mid[1] + 3.5, 0), math.radians(-10))
    for k in range(3):
        a = 0.6 + k * 2.1
        r = 7.4 - 0.5 * k
        crow(coll, (mid[0] + r * math.cos(a), mid[1] + r * math.sin(a), 6.6 + 0.2 * k), a, flap=(0.9, 0.35, 1.1)[k])
    # dead ends get a bale or a crate
    cells = {}
    for cx in range(n):
        for cy in range(n):
            cells[(cx, cy)] = {"W": (cx, cy) in vwall, "E": (cx + 1, cy) in vwall, "S": (cx, cy) in hwall, "N": (cx, cy + 1) in hwall}
    k = 0
    for (cx, cy), walls in sorted(cells.items()):
        if sum(walls.values()) != 3:
            continue
        open_side = next(s for s, w in walls.items() if not w)
        back = {"N": (0, -1), "S": (0, 1), "E": (-1, 0), "W": (1, 0)}[open_side]
        rot = {"N": 0.0, "W": math.pi / 2, "S": math.pi, "E": -math.pi / 2}[open_side]
        mx, my = cx * CELL + 3.5, cy * CELL + 3.5
        place(coll, "HayBale" if k % 2 == 0 else "CobCrate", (mx + back[0] * CELL * 0.22, my + back[1] * CELL * 0.22, 0), rot)
        k += 1
    return hwall, vwall, broken, cells


def car(coll, loc, colour=(0.75, 0.08, 0.06, 1.0), rot=0.0):
    """A stand-in car for scale: 1.9 x 4.4 x 1.35 m."""
    mat = bpy.data.materials.new("CarProxy")
    mat.use_nodes = True
    b = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = colour
    b.inputs["Roughness"].default_value = 0.35
    for size, z in (((1.9, 4.4, 0.75), 0.55), ((1.6, 2.2, 0.55), 1.1)):
        bpy.ops.mesh.primitive_cube_add(size=1.0, location=(loc[0], loc[1] - (0.2 if z > 1 else 0), z))
        o = bpy.context.active_object
        o.scale = size
        o.rotation_euler = (0, 0, rot)
        o.data.materials.append(mat)
        for c in o.users_collection:
            c.objects.unlink(o)
        coll.objects.link(o)


def camera(name, loc, target=None, fov=50.0, euler=None):
    cam = bpy.data.cameras.new(name)
    cam.sensor_fit = "VERTICAL"
    cam.angle_y = math.radians(fov)
    cam.clip_start, cam.clip_end = 0.1, 600.0
    o = bpy.data.objects.new(name, cam)
    o.location = loc
    if euler is not None:
        o.rotation_euler = euler
    else:
        d = Vector(target) - Vector(loc)
        o.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.collection.objects.link(o)
    return o


def lighting(sc):
    # the game's atmosphere for the field: sun euler (24, -60, 0), colour (1, .82, .58) x 1.55; ambient sky / equator / ground x 1.05
    world = bpy.data.worlds.new("GoldenHour")
    world.use_nodes = True
    sc.world = world
    nt = world.node_tree
    bg = next(n for n in nt.nodes if n.type == "BACKGROUND")
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    mp = nt.nodes.new("ShaderNodeMapRange")
    mp.inputs["From Min"].default_value = -1
    mp.inputs["From Max"].default_value = 1
    nt.links.new(geo.outputs["Incoming"], sep.inputs[0])
    nt.links.new(sep.outputs["Z"], mp.inputs["Value"])
    nt.links.new(mp.outputs["Result"], ramp.inputs["Fac"])
    el = ramp.color_ramp.elements
    el[0].position, el[0].color = 0.0, lin((0.62, 0.66, 0.82)) + (1,)  # incoming -Z = looking up: sky
    el[1].position, el[1].color = 1.0, lin((0.6, 0.5, 0.36)) + (1,)
    mid = el.new(0.5)
    mid.color = lin((1.0, 0.82, 0.62)) + (1,)
    lp = nt.nodes.new("ShaderNodeLightPath")
    mixc = nt.nodes.new("ShaderNodeMix")
    mixc.data_type = "RGBA"
    nt.links.new(lp.outputs["Is Camera Ray"], mixc.inputs[0])
    nt.links.new(ramp.outputs["Color"], mixc.inputs[6])
    mixc.inputs[7].default_value = lin(FOG) + (1,)
    nt.links.new(mixc.outputs[2], bg.inputs["Color"])
    bg.inputs["Strength"].default_value = 1.05 * AMBIENT
    sun = bpy.data.lights.new("Sun", "SUN")
    sun.energy = 1.55 * math.pi * SUN
    sun.color = lin((1.0, 0.82, 0.58))
    sun.angle = math.radians(3.0)
    so = bpy.data.objects.new("Sun", sun)
    sc.collection.objects.link(so)
    el_, yaw = math.radians(24.0), math.radians(-60.0)
    d = Vector((math.sin(yaw) * math.cos(el_), math.cos(yaw) * math.cos(el_), -math.sin(el_)))
    so.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()


SUN = next((float(a[4:]) for a in ARGS if a.startswith("sun=")), 1.0)
AMBIENT = next((float(a[4:]) for a in ARGS if a.startswith("amb=")), 1.0)


def main():
    os.makedirs(OUT, exist_ok=True)
    sc = bpy.context.scene
    prep_materials()
    for o in bpy.data.objects:
        if o.name.startswith("MZ_CRN_"):
            o.hide_render = True
    maze = collection("Maze")
    hwall, vwall, broken, cells = build_maze(maze)
    for cy in range(N - 1, -1, -1):
        print("".join("%s%s%s " % ("|" if cells[(cx, cy)]["W"] else " ", "_" if cells[(cx, cy)]["S"] else " ", "^" if cells[(cx, cy)]["N"] else " ") for cx in range(N)))
    print("broken", broken)
    mid = ((CLEAR[0] + 1.5) * CELL, (CLEAR[1] + 1.5) * CELL)
    car(maze, (3.5, 24.5, 0))
    car(maze, (mid[0] - 2.0, mid[1] - 1.0, 0), (0.1, 0.25, 0.7, 1.0), rot=0.5)
    walls = collection("Walls")
    for key, y in zip(["WallA", "NodeStraight", "WallB", "NodeTee", "WallC", "NodeCross", "WallA"], (3.0, 6.5, 10.0, 13.5, 17.0, 20.5, 24.0)):
        place(walls, key, (200.0, y, 0.0))
    place(walls, "NodeEnd", (200.0, -0.5, 0), math.pi)
    place(walls, "NodeEnd", (200.0, 27.5, 0), 0.0)
    place(walls, "WallA", (203.5, 20.5, 0), math.pi / 2)
    place(walls, "NodeCorner", (207.0, 20.5, 0), math.pi)
    place(walls, "WallB", (207.0, 24.0, 0), 0)
    place(walls, "NodeEnd", (207.0, 27.5, 0), 0.0)
    place(walls, "WallC", (203.5, 13.5, 0), math.pi / 2)
    place(walls, "NodeEnd", (207.0, 13.5, 0), -math.pi / 2)
    for a in range(13, 16):
        for b in range(-1, 3):
            place(walls, "FloorA" if (a + b) % 3 else "FloorB", (a * 14.0 + 7.0, b * 14.0 + 7.0, 0))
    car(walls, (204.0, 6.0, 0))
    props = collection("Props")
    place(props, "HayBale", (400.0, 0.0, 0))
    place(props, "CobCrate", (404.0, 0.5, 0))
    place(props, "Scarecrow", (396.0, 6.0, 0), math.pi)
    place(props, "ScarecrowBlue", (404.0, 6.0, 0), math.pi)
    place(props, "ExitBeacon", (393.5, 0.0, 0), math.pi)
    place(props, "ExitFloor", (400.0, -7.5, 0))
    place(props, "Rim", (409.0, 2.0, 0), 0.0)
    place(props, "Rim", (409.0, -5.0, 0), 0.0)
    place(props, "RimCorner", (409.0, 5.5, 0), 0.0)
    place(props, "WallBroken", (392.0, -7.0, 0), math.pi / 2)
    crow(props, (400.0, -3.0, 1.2), 0.3, flap=1.0)
    crow(props, (402.2, -3.4, 1.0), -0.5, flap=0.3)
    for a in range(27, 30):
        for b in range(-2, 2):
            place(props, "FloorA" if (a + b) % 2 else "FloorB", (a * 14.0 + 7.0, b * 14.0 + 7.0, 0))
    car(props, (405.5, -6.0, 0), (0.1, 0.25, 0.7, 1.0))
    circles = collection("Circles")
    place(circles, "CropCircleA", (600.0, 0.0, 0.03))
    place(circles, "CropCircleB", (621.0, 0.0, 0.03))
    for a in range(42, 46):
        for b in range(-1, 1):
            place(circles, "FloorA" if (a + b) % 2 else "FloorB", (a * 14.0 + 7.0, b * 14.0 + 7.0, 0))
    car(circles, (610.5, 0.0, 0), (0.1, 0.25, 0.7, 1.0))

    lighting(sc)
    if CYCLES:
        sc.render.engine = "CYCLES"
        sc.cycles.device = "CPU"
        sc.cycles.samples = SAMPLES
        sc.cycles.use_adaptive_sampling = False
        sc.cycles.use_denoising = True
        sc.cycles.max_bounces = 3
        sc.cycles.transparent_max_bounces = 16
    else:
        try:
            sc.render.engine = "BLENDER_EEVEE"
        except TypeError:
            sc.render.engine = "BLENDER_EEVEE_NEXT"
        sc.eevee.taa_render_samples = SAMPLES
        try:
            sc.eevee.use_shadows = True
            sc.eevee.use_raytracing = False
        except Exception as ex:
            print("eevee option", ex)
    sc.render.threads_mode = "FIXED"
    sc.render.threads = 4
    sc.render.resolution_x, sc.render.resolution_y = RES
    sc.render.resolution_percentage = 100
    sc.render.image_settings.file_format = "PNG"
    sc.view_settings.view_transform = "Standard"
    sc.view_settings.look = "None"
    sc.render.film_transparent = False

    game_rot = (math.radians(12.0), 0.0, 0.0)  # 78 deg below the horizon, north up
    mid = ((CLEAR[0] + 1.5) * CELL, (CLEAR[1] + 1.5) * CELL)
    views = {
        "game": (camera("game", (3.5, 24.5, 10.0), fov=72.0, euler=game_rot), True),
        "game2": (camera("game2", (mid[0] - 2.0, mid[1] - 1.0, 10.0), fov=72.0, euler=game_rot), True),
        "game3": (camera("game3", (17.5, 37.5, 10.0), fov=72.0, euler=game_rot), True),
        "game4": (camera("game4", (10.5, 5.5, 10.0), fov=72.0, euler=game_rot), True),
        "game5": (camera("game5", (4.5, 3.5, 10.0), fov=72.0, euler=game_rot), True),
        "gamewalls": (camera("gamewalls", (203.5, 9.0, 10.0), fov=72.0, euler=game_rot), True),
        "map": (camera("map", (21.0, 21.0, 74.0), fov=40.0, euler=(0, 0, 0)), False),
        "beauty": (camera("beauty", (4.3, 9.0, 2.1), (3.2, 34.0, 4.6), fov=62.0), False),
        "beauty2": (camera("beauty2", (mid[0] + 8.0, mid[1] - 8.5, 5.2), (mid[0] - 3.0, mid[1] + 3.0, 2.6), fov=58.0), False),
        "walls": (camera("walls", (213.5, 12.0, 4.2), (200.0, 12.5, 3.4), fov=62.0), False),
        "wallsclose": (camera("wallsclose", (204.6, 1.6, 1.9), (200.0, 3.2, 2.3), fov=62.0), False),
        "wallb": (camera("wallb", (206.5, 10.0, 3.0), (200.0, 10.0, 2.9), fov=58.0), False),
        "wallc": (camera("wallc", (206.5, 17.0, 3.2), (200.0, 17.0, 3.2), fov=62.0), False),
        "nodes": (camera("nodes", (211.0, 30.0, 9.0), (203.0, 18.0, 3.5), fov=58.0), False),
        "nodeend": (camera("nodeend", (211.5, 10.5, 2.6), (207.6, 13.5, 3.3), fov=66.0), False),
        "tops": (camera("tops", (212.0, 2.0, 21.0), (201.0, 14.0, 12.0), fov=50.0), False),
        "props": (camera("props", (402.0, -4.6, 2.6), (402.0, 0.5, 1.0), fov=58.0), False),
        "scare": (camera("scare", (400.0, -2.5, 3.4), (400.0, 6.0, 3.3), fov=58.0), False),
        "scareback": (camera("scareback", (400.0, 13.5, 3.4), (400.0, 6.0, 3.3), fov=58.0), False),
        "crow": (camera("crow", (401.0, -5.2, 2.3), (401.0, -3.1, 1.1), fov=50.0), False),
        "exit": (camera("exit", (396.0, -13.5, 5.5), (398.5, -7.0, 0.3), fov=58.0), False),
        "beacon": (camera("beacon", (392.0, -6.0, 3.6), (393.5, 0.0, 3.4), fov=62.0), False),
        "rim": (camera("rim", (402.5, -1.0, 2.6), (409.0, 1.5, 2.4), fov=62.0), False),
        "broken": (camera("broken", (387.0, -11.5, 4.2), (392.0, -7.0, 0.5), fov=58.0), False),
        "brokengame": (camera("brokengame", (broken[0] * CELL - 1.0, broken[1] * CELL + 2.5, 10.0), fov=72.0, euler=game_rot), True),
        "circles": (camera("circles", (610.5, 0.0, 34.0), fov=50.0, euler=(0, 0, 0)), False),
        "circlelow": (camera("circlelow", (600.0, -13.0, 4.5), (600.0, 0.0, 0.0), fov=58.0), False),
        "circlegame": (camera("circlegame", (621.0, -2.0, 10.0), fov=72.0, euler=game_rot), True),
    }
    if "sweep" in ONLY:
        for cx in range(N):
            for cy in range(N):
                mx, my = cx * CELL + 3.5, cy * CELL + 3.5
                views["sw_%d%d_g" % (cx, cy)] = (camera("g", (mx, my - 1.0, 10.0), fov=72.0, euler=game_rot), False)
    final = "final" in ONLY
    for name, (cam, fog) in views.items():
        if name.startswith("sw_"):
            set_fog(False)
            sc.camera = cam
            sc.render.filepath = os.path.join(OUT, "sweep", name + ".png")
            bpy.ops.render.render(write_still=True)
            continue
        if final:
            if name not in ("game", "beauty"):
                continue
        elif ONLY and name not in ONLY:
            continue
        set_fog(fog or final)
        sc.camera = cam
        sc.render.filepath = os.path.join(OUT, ("mazekit_corn_%s.png" if final else "crn_%s.png") % name)
        bpy.ops.render.render(write_still=True)
        print("rendered", name, flush=True)


main()
