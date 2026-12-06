# Preview renders of the temple maze kit: a small assembled patch from the game camera and a beauty angle, or single pieces.
#   blender -b ArtSource/Maze/MazeKit_Temple.blend -t 4 --python ArtSource/Maze/_build/MazeKit_Temple_render.py -- out=<dir> [game] [game2] [beauty] [piece=WallA,...] [res=960x540]
import bpy, sys, os, math
from mathutils import Vector, Euler

args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = next((a[4:] for a in args if a.startswith("out=")), os.path.dirname(bpy.data.filepath))
RES = next((a[4:] for a in args if a.startswith("res=")), "960x540")
RX, RY = (int(v) for v in RES.split("x"))
PIECES = next((a[6:].split(",") for a in args if a.startswith("piece=")), [])
FOG = (0.16, 0.11, 0.07)
CELL = 7.0


def lin(c):
    return tuple(v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4 for v in c)


scene = bpy.context.scene
src = {o.name[len("MZ_TPL_"):]: o for o in scene.objects if o.name.startswith("MZ_TPL_")}
for o in src.values():
    o.hide_render = True
    o.hide_viewport = True
patch = bpy.data.collections.new("Patch")
scene.collection.children.link(patch)


def put(name, x, y, rot=0.0, z=0.0, coll=None):
    o = bpy.data.objects.new(name, src[name].data)
    o.location = (x, y, z)
    o.rotation_euler = (0, 0, math.radians(rot))
    (coll or patch).objects.link(o)
    return o


def fog_materials(start, end):
    for mat in bpy.data.materials:
        if not mat.use_nodes:
            continue
        nt = mat.node_tree
        out = next((n for n in nt.nodes if n.type == "OUTPUT_MATERIAL"), None)
        if not out or not out.inputs["Surface"].links:
            continue
        old = nt.nodes.get("FogMix")
        shader = out.inputs["Surface"].links[0].from_socket if not old else old.inputs[1].links[0].from_socket
        if old:
            nt.nodes.remove(old)
            for n in ("FogCam", "FogMap", "FogEm"):
                nt.nodes.remove(nt.nodes[n])
        cam = nt.nodes.new("ShaderNodeCameraData"); cam.name = "FogCam"
        mp = nt.nodes.new("ShaderNodeMapRange"); mp.name = "FogMap"
        mp.inputs["From Min"].default_value = start
        mp.inputs["From Max"].default_value = end
        em = nt.nodes.new("ShaderNodeEmission"); em.name = "FogEm"
        em.inputs["Color"].default_value = lin(FOG) + (1,)
        mix = nt.nodes.new("ShaderNodeMixShader"); mix.name = "FogMix"
        nt.links.new(cam.outputs["View Z Depth"], mp.inputs["Value"])
        nt.links.new(mp.outputs["Result"], mix.inputs[0])
        nt.links.new(shader, mix.inputs[1])
        nt.links.new(em.outputs[0], mix.inputs[2])
        nt.links.new(mix.outputs[0], out.inputs["Surface"])


def lighting(sun_strength=0.72 * math.pi, ambient=1.0, neutral=False):
    # the game's DriftAtmosphere for the temple: sun euler (66, 32, 0), colour (1, .74, .46) x 0.72; ambient sky/equator/ground
    world = bpy.data.worlds.new("TempleDusk")
    scene.world = world
    world.use_nodes = True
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
    el[0].position, el[0].color = 0.0, lin((0.34, 0.25, 0.18)) + (1,)      # incoming -Z = looking up: sky
    el[1].position, el[1].color = 1.0, lin((0.22, 0.15, 0.1)) + (1,)
    mid = el.new(0.5)
    mid.color = lin((0.6, 0.4, 0.22)) + (1,)
    lp = nt.nodes.new("ShaderNodeLightPath")
    mixc = nt.nodes.new("ShaderNodeMix"); mixc.data_type = "RGBA"
    nt.links.new(lp.outputs["Is Camera Ray"], mixc.inputs[0])
    nt.links.new(ramp.outputs["Color"], mixc.inputs[6])
    mixc.inputs[7].default_value = lin(FOG) + (1,)
    nt.links.new(mixc.outputs[2], bg.inputs["Color"])
    bg.inputs["Strength"].default_value = ambient
    if neutral:
        for l in list(bg.inputs["Color"].links):
            nt.links.remove(l)
        bg.inputs["Color"].default_value = (0.5, 0.52, 0.56, 1)
    sun = bpy.data.lights.new("Sun", "SUN")
    sun.energy = sun_strength
    sun.color = (1.0, 0.96, 0.9) if neutral else lin((1.0, 0.74, 0.46))
    sun.angle = math.radians(2.0)
    so = bpy.data.objects.new("Sun", sun)
    scene.collection.objects.link(so)
    d = Vector((math.sin(math.radians(32)) * math.cos(math.radians(66)), math.cos(math.radians(32)) * math.cos(math.radians(66)), -math.sin(math.radians(66))))
    so.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    return so


def point(x, y, z, colour, watts, radius=0.3):
    l = bpy.data.lights.new("P", "POINT")
    l.energy = watts
    l.color = colour
    l.shadow_soft_size = radius
    o = bpy.data.objects.new("P", l)
    o.location = (x, y, z)
    scene.collection.objects.link(o)
    return o


def camera(name, loc, rot_deg, fov_v):
    cam = bpy.data.cameras.new(name)
    cam.sensor_fit = "VERTICAL"
    cam.angle_y = math.radians(fov_v)
    cam.clip_start, cam.clip_end = 0.1, 400
    o = bpy.data.objects.new(name, cam)
    o.location = loc
    o.rotation_euler = tuple(math.radians(v) for v in rot_deg)
    scene.collection.objects.link(o)
    return o


def look_at(o, target):
    o.rotation_euler = (Vector(target) - o.location).to_track_quat("-Z", "Y").to_euler()


def render(cam, name, rx=RX, ry=RY):
    scene.camera = cam
    scene.render.resolution_x, scene.render.resolution_y = rx, ry
    scene.render.filepath = os.path.join(OUT, name)
    bpy.ops.render.render(write_still=True)
    print("RENDERED", scene.render.filepath)


# ----------------------------------------------------------------------------- the patch: 4 x 3 cells
V = {(0, 0): "A", (0, 1): "A", (0, 2): "A",
     (1, 0): "A", (1, 1): "B", (1, 2): "A",
     (2, 0): "C", (2, 1): "X", (2, 2): "A",
     (3, 0): "A", (3, 2): "B",
     (4, 0): "A", (4, 1): "A", (4, 2): "A"}                    # walls along Y from node (i, j) to (i, j + 1); X = smashed
Hh = {(0, 0): "A", (1, 0): "A", (2, 0): "A", (3, 0): "A",
      (0, 3): "A", (2, 3): "A", (3, 3): "C",
      (0, 2): "A", (1, 1): "A", (2, 1): "D", (3, 2): "A"}                   # walls along X from node (i, j) to (i + 1, j); D = doorway
EXIT = (1, 3)


def build_patch():
    have = set(src)
    for (i, j), v in V.items():
        x, y = i * CELL, (j + 0.5) * CELL
        if v == "X":
            if "WallBroken" in have:
                put("WallBroken", x, y)
        else:
            put("Wall" + v, x, y)
    for (i, j), v in Hh.items():
        x, y = (i + 0.5) * CELL, j * CELL
        if v == "D":
            if "DoorSill" in have:
                put("DoorSill", x, y, rot=90)
                put("DoorSlabA", x - 4.4, y, rot=90)              # sliding out of the wall beside the doorway
        else:
            put("Wall" + v, x, y, rot=90)
    posts = {(2, 1), (3, 1)} if "DoorPost" in have else set()
    arms_of = {}
    for (i, j), v in V.items():
        if v != "X":
            arms_of.setdefault((i, j), set()).add("N")
            arms_of.setdefault((i, j + 1), set()).add("S")
    for (i, j), v in Hh.items():
        if v != "D":
            arms_of.setdefault((i, j), set()).add("E")
            arms_of.setdefault((i + 1, j), set()).add("W")
    base = {"NodeEnd": {"S"}, "NodeStraight": {"S", "N"}, "NodeCorner": {"S", "E"}, "NodeTee": {"S", "N", "E"}, "NodeCross": {"S", "N", "E", "W"}}
    turn = {"N": "W", "W": "S", "S": "E", "E": "N"}             # counter-clockwise quarter turn
    for (i, j), arms in arms_of.items():
        if (i, j) in posts:
            put("DoorPost", i * CELL, j * CELL)
            continue
        done = False
        for name, b in base.items():
            cur = set(b)
            for q in range(4):
                if cur == arms:
                    put(name, i * CELL, j * CELL, rot=90 * q)
                    done = True
                    break
                cur = {turn[a] for a in cur}
            if done:
                break
    for ti in range(3):
        for tj in range(3):
            put("FloorB" if (ti + tj) % 3 == 2 else "FloorA", ti * 14.0, tj * 14.0)
    if "ExitFloor" in have:
        put("ExitFloor", (EXIT[0] + 0.5) * CELL, EXIT[1] * CELL)
        for n in (EXIT[0], EXIT[0] + 1):
            put("ExitBeacon", n * CELL, EXIT[1] * CELL + 0.6)
    if "Rim" in have:
        for k in range(-1, 5):
            put("Rim", (k + 0.5) * CELL, 3 * CELL + 14.0, rot=90)
    extra = []
    if "Brazier" in have:
        put("Brazier", 3.5 * CELL, 1.5 * CELL)
        put("Flame", 3.5 * CELL, 1.5 * CELL, z=2.3)
        extra.append(point(3.5 * CELL, 1.5 * CELL, 3.6, lin((1.0, 0.6, 0.28)), 2600))
    if "Dial" in have:
        put("Dial", 2.5 * CELL, 2.5 * CELL, z=0.015)
        put("Needle", 2.5 * CELL, 2.5 * CELL, z=0.095, rot=-70)
    if "Pool" in have:
        put("Pool", 3.5 * CELL - 0.5, 0.5 * CELL + 0.5, z=0.015)
    if "Treasure" in have:
        put("Treasure", 0.5 * CELL, 2.5 * CELL + 1.5, rot=180)
        put("Statue", 0.5 * CELL, 0.5 * CELL - 1.5)
        put("Urn", 0.5 * CELL + 1.9, 1.5 * CELL + 2.0)
    return extra


def studio(names):
    """Single pieces on a neutral ground: front three-quarter and the game camera's angle."""
    lighting(sun_strength=2.6, ambient=0.9, neutral=True)
    fog_materials(200, 400)
    for name in names:
        coll = bpy.data.collections.new("One")
        scene.collection.children.link(coll)
        o = put(name, 0, 0, coll=coll)
        dims = src[name].dimensions
        size = max(dims.x, dims.y, min(dims.z, 9.0))
        zc = min(dims.z, 9.0) * 0.45 + src[name].bound_box[0][2] * 0.5
        dist = size * 1.5 + 2.0
        for tag, az, el in (("a", 35, 22), ("b", 215, 22), ("top", 20, 68)):
            cam = camera("c", (0, 0, 0), (0, 0, 0), 40)
            a, e = math.radians(az), math.radians(el)
            cam.location = (dist * math.cos(e) * math.sin(a), -dist * math.cos(e) * math.cos(a), zc + dist * math.sin(e))
            look_at(cam, (0, 0, zc))
            render(cam, "piece_%s_%s.png" % (name, tag), 720, 720)
            bpy.data.objects.remove(cam)
        bpy.data.objects.remove(o)
        scene.collection.children.unlink(coll)


def sheet(names, tag):
    """Two views of each piece (three-quarter and from above) tiled into one image."""
    import numpy as np
    lighting(sun_strength=2.6, ambient=0.9, neutral=True)
    fog_materials(200, 400)
    T = 400
    tiles = []
    for name in names:
        coll = bpy.data.collections.new("One")
        scene.collection.children.link(coll)
        o = put(name, 0, 0, coll=coll)
        dims = src[name].dimensions
        zmin = min(c[2] for c in src[name].bound_box)
        hz = min(dims.z, 9.0)
        size = max(dims.x, dims.y, hz)
        zc = zmin + hz * 0.45
        dist = size * 1.45 + 1.2
        for az, el in ((32, 24), (205, 62)):
            cam = camera("c", (0, 0, 0), (0, 0, 0), 40)
            a_, e_ = math.radians(az), math.radians(el)
            cam.location = (dist * math.cos(e_) * math.sin(a_), -dist * math.cos(e_) * math.cos(a_), zc + dist * math.sin(e_))
            look_at(cam, (0, 0, zc))
            scene.camera = cam
            scene.render.resolution_x = scene.render.resolution_y = T
            path = os.path.join(OUT, "_tile.png")
            scene.render.filepath = path
            bpy.ops.render.render(write_still=True)
            img = bpy.data.images.load(path)
            px = np.array(img.pixels[:], dtype=np.float32).reshape(T, T, 4)
            tiles.append(px.copy())
            bpy.data.images.remove(img)
            bpy.data.objects.remove(cam)
        bpy.data.objects.remove(o)
        scene.collection.children.unlink(coll)
    cols = 4
    rows = (len(tiles) + cols - 1) // cols
    out = np.zeros((rows * T, cols * T, 4), dtype=np.float32)
    out[..., 3] = 1
    for i, t in enumerate(tiles):
        r, c = rows - 1 - i // cols, i % cols
        out[r * T:(r + 1) * T, c * T:(c + 1) * T] = t
    img = bpy.data.images.new("sheet", cols * T, rows * T)
    img.pixels.foreach_set(out.ravel())
    img.filepath_raw = os.path.join(OUT, "sheet_%s.png" % tag)
    img.file_format = "PNG"
    img.save()
    print("RENDERED", img.filepath_raw)


scene.render.engine = "BLENDER_EEVEE"
scene.eevee.taa_render_samples = 24
scene.view_settings.view_transform = "Standard"
scene.view_settings.look = "None"
scene.render.image_settings.file_format = "PNG"
try:
    scene.eevee.use_raytracing = True
    scene.eevee.use_shadows = True
except Exception as ex:
    print("eevee option", ex)

SHEET = next((a[6:] for a in args if a.startswith("sheet=")), None)
if SHEET:
    names = SHEET.split(",")
    sheet(names, names[0])
elif PIECES:
    studio(PIECES)
else:
    build_patch()
    sun = lighting()
    views = [a for a in args if a in ("game", "game2", "game3", "beauty", "beauty2", "over")] or ["game", "beauty"]
    for v in views:
        if v.startswith("game"):
            fog_materials(5.0, 22.0)
            cx, cy = {"game": (1.5, 1.75), "game2": (2.5, 1.55), "game3": (1.5, 2.72)}[v]
            cam = camera(v, (cx * CELL, cy * CELL - 10.0 / math.tan(math.radians(78)), 10.0), (12, 0, 0), 72)
            render(cam, "tpl_%s.png" % v)
        elif v == "over":
            fog_materials(60.0, 200.0)
            cam = camera(v, (14, -16, 34), (0, 0, 0), 50)
            look_at(cam, (14, 10, 3))
            render(cam, "tpl_over.png")
        else:
            fog_materials(9.0, 46.0)
            if v == "beauty":
                cam = camera(v, (1.5 * CELL + 1.9, 1.0 * CELL + 1.2, 2.3), (0, 0, 0), 64)
                look_at(cam, (1.5 * CELL - 0.9, 3 * CELL, 5.0))
            else:
                cam = camera(v, (2.5 * CELL + 2.0, 2.5 * CELL + 1.5, 3.0), (0, 0, 0), 66)
                look_at(cam, (2.5 * CELL - 2.5, 1.0 * CELL, 3.0))
            render(cam, "tpl_%s.png" % v)
