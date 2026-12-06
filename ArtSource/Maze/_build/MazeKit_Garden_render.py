# Preview stills of the hedge-garden maze kit: a small test maze laid out the way the game lays the kit out, and line-ups of the pieces.
#   blender -b ArtSource/Maze/MazeKit_Garden.blend -t 4 --python ArtSource/Maze/_build/MazeKit_Garden_render.py -- <out dir> [view ...] [res=960x540] [samples=24] [cycles]
# The .blend is not saved. Views: game (the in-game camera: 10 m up, 78 deg pitch, 72 deg FOV, the garden's linear fog 6-24 m), and the others below.
import math
import os
import random
import sys

import bpy
from mathutils import Vector

CELL = 7.0
FOG = (0.52, 0.55, 0.60)
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = ARGS[0]
RES = next((tuple(int(v) for v in a[4:].split("x")) for a in ARGS if a.startswith("res=")), (960, 540))
SAMPLES = next((int(a[8:]) for a in ARGS if a.startswith("samples=")), 24)
CYCLES = "cycles" in ARGS
ONLY = [a for a in ARGS[1:] if "=" not in a and a != "cycles"]


def prep_materials():
    """The game's linear fog in the material; magenta on any opaque face seen from behind (Unity would cull it);
    leaf cards keep their authored normals on both sides, as URP Lit does."""
    for mat in bpy.data.materials:
        if not mat.name.startswith("MZ_GDN_"):
            continue
        nt = mat.node_tree
        out = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL")
        bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
        geo = nt.nodes.new("ShaderNodeNewGeometry")
        surface = bsdf.outputs[0]
        if mat.name.endswith("Cut"):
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
        ramp.inputs["From Min"].default_value = 6.0
        ramp.inputs["From Max"].default_value = 24.0
        ramp.label = "fog"
        ramp.name = "fog"
        nt.links.new(cam.outputs["View Distance"], ramp.inputs["Value"])
        fog = nt.nodes.new("ShaderNodeEmission")
        fog.inputs["Color"].default_value = (*FOG, 1.0)
        mix = nt.nodes.new("ShaderNodeMixShader")
        nt.links.new(ramp.outputs[0], mix.inputs["Fac"])
        nt.links.new(surface, mix.inputs[1])
        nt.links.new(fog.outputs[0], mix.inputs[2])
        final = mix.outputs[0]
        if mat.name.endswith("Cut"):
            # cut-outs stay holes under the fog
            alpha = bsdf.inputs["Alpha"].links[0].from_socket
            nt.links.remove(bsdf.inputs["Alpha"].links[0])
            hole = nt.nodes.new("ShaderNodeBsdfTransparent")
            cut = nt.nodes.new("ShaderNodeMixShader")
            nt.links.new(alpha, cut.inputs["Fac"])
            nt.links.new(hole.outputs[0], cut.inputs[1])
            nt.links.new(final, cut.inputs[2])
            final = cut.outputs[0]
        nt.links.new(final, out.inputs["Surface"])


def set_fog(on):
    for mat in bpy.data.materials:
        if mat.name.startswith("MZ_GDN_"):
            n = mat.node_tree.nodes.get("fog")
            n.inputs["To Max"].default_value = 1.0 if on else 0.0


def place(coll, key, loc, rot=0.0):
    src = bpy.data.objects["MZ_GDN_" + key]
    o = bpy.data.objects.new(key, src.data)
    o.location = loc
    o.rotation_euler = (0.0, 0.0, rot)
    coll.objects.link(o)
    return o


def collection(name):
    c = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(c)
    return c


def build_maze(coll, n=5, seed=4):
    """A perfect maze on n x n cells plus a couple of extra openings, dressed with the kit the way LabyrinthMode will."""
    rng = random.Random(seed)
    hwall = {(i, j) for i in range(n) for j in range(n + 1)}  # edge from corner (i, j) to (i + 1, j)
    vwall = {(i, j) for i in range(n + 1) for j in range(n)}  # edge from corner (i, j) to (i, j + 1)
    seen, stack = {(0, 0)}, [(0, 0)]
    while stack:
        cx, cy = stack[-1]
        opts = [(dx, dy) for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)) if 0 <= cx + dx < n and 0 <= cy + dy < n and (cx + dx, cy + dy) not in seen]
        if not opts:
            stack.pop()
            continue
        dx, dy = rng.choice(opts)
        if dx:
            vwall.discard((cx + max(dx, 0), cy))
        else:
            hwall.discard((cx, cy + max(dy, 0)))
        seen.add((cx + dx, cy + dy))
        stack.append((cx + dx, cy + dy))
    exit_edge = (2, n)
    hwall.discard(exit_edge)
    inner_v = sorted(e for e in vwall if 0 < e[0] < n)
    inner_h = sorted(e for e in hwall if 0 < e[1] < n)
    broken = rng.choice(inner_v)
    vwall.discard(broken)
    place(coll, "WallBroken", (broken[0] * CELL, broken[1] * CELL + 3.5, 0))
    for (i, j) in sorted(vwall):
        place(coll, rng.choice(("WallA", "WallA", "WallA", "WallA", "WallB", "WallC")), (i * CELL, j * CELL + 3.5, 0), 0.0)
    for (i, j) in sorted(hwall):
        place(coll, rng.choice(("WallA", "WallA", "WallA", "WallA", "WallB", "WallC")), (i * CELL + 3.5, j * CELL, 0), math.pi / 2)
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
    for a in range(-1, 4):
        for b in range(-1, 4):
            place(coll, "FloorB" if (a * 7 + b * 3) % 4 == 0 else "FloorA", (a * 14.0 + 7.0, b * 14.0 + 7.0, 0))
    ex = (exit_edge[0] * CELL + 3.5, n * CELL, 0)
    place(coll, "ExitFloor", ex)
    place(coll, "ExitBeacon", (exit_edge[0] * CELL, n * CELL + 0.6, 0))
    place(coll, "ExitBeacon", ((exit_edge[0] + 1) * CELL, n * CELL + 0.6, 0))
    # dead ends get the garden props
    cells = {}
    for cx in range(n):
        for cy in range(n):
            walls = {"W": (cx, cy) in vwall, "E": (cx + 1, cy) in vwall, "S": (cx, cy) in hwall, "N": (cx, cy + 1) in hwall}
            cells[(cx, cy)] = walls
    kinds = ["Fountain", "Bench", "Topiary", "Bench", "Fountain", "Topiary"]
    k = 0
    for (cx, cy), walls in sorted(cells.items()):
        if sum(walls.values()) != 3:
            continue
        open_side = next(s for s, w in walls.items() if not w)
        back = {"N": (0, -1), "S": (0, 1), "E": (-1, 0), "W": (1, 0)}[open_side]
        rot = {"N": 0.0, "W": math.pi / 2, "S": math.pi, "E": -math.pi / 2}[open_side]
        mx, my = cx * CELL + 3.5, cy * CELL + 3.5
        kind = kinds[k % len(kinds)]
        k += 1
        if kind == "Fountain":
            place(coll, "Fountain", (mx + back[0] * 0.8, my + back[1] * 0.8, 0))
        elif kind == "Bench":
            place(coll, "Bench", (mx + back[0] * 2.4, my + back[1] * 2.4, 0), rot)
            side = (-back[1], back[0])
            place(coll, "Topiary", (mx + back[0] * 1.9 + side[0] * 2.0, my + back[1] * 1.9 + side[1] * 2.0, 0))
        else:
            side = (-back[1], back[0])
            for s in (-1, 1):
                place(coll, "Topiary", (mx + back[0] * 1.8 + side[0] * 1.7 * s, my + back[1] * 1.8 + side[1] * 1.7 * s, 0))
    return hwall, vwall, broken, cells


def car(coll, loc, colour=(0.75, 0.08, 0.06, 1.0)):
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
        o.data.materials.append(mat)
        for c in o.users_collection:
            c.objects.unlink(o)
        coll.objects.link(o)


def lineup(coll, keys, spacing, origin=(0.0, 0.0), rot=0.0, floor=True):
    x = origin[0]
    for key in keys:
        place(coll, key, (x, origin[1], 0), rot)
        x += spacing
    if floor:
        for a in range(-1, int(x // 14) + 2):
            for b in (-1, 0):
                place(coll, "FloorA", (origin[0] + a * 14.0 + 7.0, origin[1] + b * 14.0 + 7.0, 0))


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


def main():
    os.makedirs(OUT, exist_ok=True)
    sc = bpy.context.scene
    prep_materials()
    kit = [o for o in bpy.data.objects if o.name.startswith("MZ_GDN_")]
    for o in kit:
        o.hide_render = True
    maze = collection("Maze")
    hwall, vwall, broken, cells = build_maze(maze)
    # print the map: which cells are corridors running north-south
    for cy in range(4, -1, -1):
        print("".join("%s%s%s " % ("|" if cells[(cx, cy)]["W"] else " ", "_" if cells[(cx, cy)]["S"] else " ", "^" if cells[(cx, cy)]["N"] else " ") for cx in range(5)))
    print("broken", broken)
    walls = collection("Walls")
    lineup(walls, ["WallA", "NodeStraight", "WallB", "NodeTee", "WallC", "NodeCross", "WallA"], 0.0, floor=False)
    for o, y in zip(walls.objects, (3.0, 6.5, 10.0, 13.5, 17.0, 20.5, 24.0)):
        o.location = (200.0, y, 0.0)
    place(walls, "NodeEnd", (200.0, -0.5, 0), math.pi)
    place(walls, "NodeEnd", (200.0, 27.5, 0), 0.0)
    place(walls, "WallA", (203.5, 20.5, 0), math.pi / 2)
    place(walls, "NodeCorner", (207.0, 20.5, 0), math.pi)
    place(walls, "WallA", (207.0, 24.0, 0), 0)
    place(walls, "NodeEnd", (207.0, 27.5, 0), 0.0)
    place(walls, "WallA", (203.5, 13.5, 0), math.pi / 2)
    place(walls, "NodeEnd", (207.0, 13.5, 0), -math.pi / 2)
    for a in range(13, 16):
        for b in range(-1, 3):
            place(walls, "FloorA" if (a + b) % 3 else "FloorB", (a * 14.0 + 7.0, b * 14.0 + 7.0, 0))
    car(walls, (204.0, 6.0, 0))
    props = collection("Props")
    place(props, "Fountain", (400.0, 0.0, 0))
    place(props, "Topiary", (404.0, 0.5, 0))
    place(props, "Bench", (397.0, 3.2, 0), math.pi)
    place(props, "ExitBeacon", (393.5, 0.0, 0), math.pi)
    place(props, "ExitFloor", (400.0, -7.5, 0))
    place(props, "Rim", (408.0, 2.0, 0), 0.0)
    place(props, "RimCorner", (408.0, 5.5, 0), 0.0)
    place(props, "WallBroken", (392.0, -7.0, 0), math.pi / 2)
    for a in range(27, 30):
        for b in range(-2, 2):
            place(props, "FloorA" if (a + b) % 2 else "FloorB", (a * 14.0 + 7.0, b * 14.0 + 7.0, 0))
    car(props, (404.5, -6.0, 0), (0.1, 0.25, 0.7, 1.0))

    sun = bpy.data.lights.new("Sun", "SUN")
    sun.energy = 1.7
    sun.color = (1.0, 0.97, 0.92)
    sun.angle = math.radians(18.0)
    so = bpy.data.objects.new("Sun", sun)
    so.rotation_euler = (math.radians(38.0), 0.0, math.radians(35.0))
    sc.collection.objects.link(so)
    world = bpy.data.worlds.new("Overcast")
    world.use_nodes = True
    bg = world.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = (0.6, 0.66, 0.74, 1.0)
    bg.inputs["Strength"].default_value = 0.7
    sc.world = world

    if CYCLES:
        sc.render.engine = "CYCLES"
        sc.cycles.device = "CPU"
        sc.cycles.samples = SAMPLES
        sc.cycles.use_adaptive_sampling = False
        sc.cycles.use_denoising = True
        sc.cycles.max_bounces = 3
        sc.cycles.transparent_max_bounces = 12
    else:
        try:
            sc.render.engine = "BLENDER_EEVEE"
        except TypeError:
            sc.render.engine = "BLENDER_EEVEE_NEXT"
        sc.eevee.taa_render_samples = SAMPLES
    sc.render.threads_mode = "FIXED"
    sc.render.threads = 4
    sc.render.resolution_x, sc.render.resolution_y = RES
    sc.render.resolution_percentage = 100
    sc.render.image_settings.file_format = "PNG"
    sc.view_settings.view_transform = "Standard"
    sc.render.film_transparent = False

    game_rot = (math.radians(12.0), 0.0, 0.0)  # 78 deg below the horizon, north up
    views = {
        # name: (camera, fog, collections shown)
        "game": (camera("game", (10.5, 12.0, 10.0), fov=72.0, euler=game_rot), True),
        "game2": (camera("game2", (24.5, 23.0, 10.0), fov=72.0, euler=game_rot), True),
        "game3": (camera("game3", (17.5, 30.0, 10.0), fov=72.0, euler=game_rot), True),
        "gamewalls": (camera("gamewalls", (203.5, 9.0, 10.0), fov=72.0, euler=game_rot), True),
        "map": (camera("map", (17.5, 17.5, 62.0), fov=40.0, euler=(0, 0, 0)), False),
        "beauty": (camera("beauty", (10.5, 1.5, 2.2), (10.5, 20.0, 3.6), fov=58.0), False),
        "beauty2": (camera("beauty2", (3.0, 25.0, 7.5), (22.0, 34.0, 1.0), fov=55.0), False),
        "walls": (camera("walls", (213.5, 12.0, 4.2), (200.0, 12.5, 3.4), fov=62.0), False),
        "wallsclose": (camera("wallsclose", (204.6, 8.6, 1.9), (200.0, 10.2, 2.3), fov=62.0), False),
        "wallb": (camera("wallb", (206.5, 10.0, 3.0), (200.0, 10.0, 2.9), fov=58.0), False),
        "wallc": (camera("wallc", (206.5, 17.0, 3.2), (200.0, 17.0, 3.2), fov=62.0), False),
        "nodes": (camera("nodes", (211.0, 30.0, 9.0), (203.0, 18.0, 3.5), fov=58.0), False),
        "props": (camera("props", (401.0, -9.5, 4.2), (400.5, 1.0, 1.0), fov=58.0), False),
        "props2": (camera("props2", (392.0, 7.5, 3.4), (398.5, 0.5, 1.2), fov=58.0), False),
        "exit": (camera("exit", (396.0, -13.5, 5.5), (398.5, -7.0, 0.3), fov=58.0), False),
        "exitgame": (camera("exitgame", (17.5, 31.0, 10.0), fov=72.0, euler=game_rot), True),
        "broken": (camera("broken", (9.6, 15.4, 4.6), (14.0, 18.2, 0.3), fov=62.0), False),
        "brokengame": (camera("brokengame", (12.0, 15.5, 10.0), fov=72.0, euler=game_rot), True),
        "nodeend": (camera("nodeend", (211.5, 10.5, 2.6), (207.6, 13.5, 3.3), fov=66.0), False),
        "topiary": (camera("topiary", (406.5, -3.0, 2.4), (404.0, 0.5, 1.5), fov=50.0), False),
        "beacon": (camera("beacon", (392.0, -6.0, 3.6), (393.5, 0.0, 3.2), fov=62.0), False),
        "rim": (camera("rim", (402.5, 9.0, 3.2), (408.0, 3.0, 2.6), fov=58.0), False),
    }
    if "sweep" in ONLY:
        # every cell from the game camera and level in four directions, fog off: any magenta is a face Unity would cull
        for cx in range(5):
            for cy in range(5):
                mx, my = cx * CELL + 3.5, cy * CELL + 3.5
                views["sw_%d%d_g" % (cx, cy)] = (camera("g", (mx, my - 1.0, 10.0), fov=72.0, euler=game_rot), False)
                for k, (dx, dy) in enumerate(((0, 1), (1, 0), (0, -1), (-1, 0))):
                    views["sw_%d%d_%d" % (cx, cy, k)] = (camera("l", (mx - dx * 2.0, my - dy * 2.0, 4.5), (mx + dx * 3.0, my + dy * 3.0, 3.0), fov=85.0), False)
        for k in range(8):
            a = k * math.pi / 4
            views["sw_out_%d" % k] = (camera("o", (17.5 + 44 * math.cos(a), 17.5 + 44 * math.sin(a), 16.0), (17.5, 17.5, 5.0), fov=50.0), False)
            views["sw_props_%d" % k] = (camera("p", (399.0 + 17 * math.cos(a), -2.0 + 17 * math.sin(a), 2.0 + 5.0 * (k % 2)), (399.0, -2.0, 1.2), fov=55.0), False)
    for name, (cam, fog) in views.items():
        if name.startswith("sw_") and "sweep" not in ONLY:
            continue
        if name.startswith("sw_"):
            set_fog(False)
            sc.camera = cam
            sc.render.filepath = os.path.join(OUT, "sweep", name + ".png")
            bpy.ops.render.render(write_still=True)
            continue
        if ONLY and name not in ONLY:
            continue
        set_fog(fog)
        sc.camera = cam
        sc.render.filepath = os.path.join(OUT, "gdn_%s.png" % name)
        bpy.ops.render.render(write_still=True)
        print("rendered", name, flush=True)


main()
