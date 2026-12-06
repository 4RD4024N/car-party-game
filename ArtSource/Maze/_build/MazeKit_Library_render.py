# Preview renders of the library maze kit: a small assembled patch from the game camera and beauty angles, or single pieces.
#   blender -b ArtSource/Maze/MazeKit_Library.blend -t 4 --python ArtSource/Maze/_build/MazeKit_Library_render.py -- out=<dir> [game] [game2] [beauty] [beauty2] [over] [sheet=WallA,...] [res=960x540]
import bpy, sys, os, math
from mathutils import Vector

args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = next((a[4:] for a in args if a.startswith("out=")), os.path.dirname(bpy.data.filepath))
RES = next((a[4:] for a in args if a.startswith("res=")), "960x540")
RX, RY = (int(v) for v in RES.split("x"))
FOG = (0.07, 0.06, 0.10)
CELL = 7.0
CAM_H, CAM_FOV, CAM_PITCH = 3.85, 118.0, 78.0


def lin(c):
    return tuple(v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4 for v in c)


scene = bpy.context.scene
src = {o.name[len("MZ_LIB_"):]: o for o in scene.objects if o.name.startswith("MZ_LIB_")}
for o in src.values():
    o.hide_render = True
    o.hide_viewport = True
patch = bpy.data.collections.new("Patch")
scene.collection.children.link(patch)


def put(name, x, y, rot=0.0, z=0.0, coll=None):
    if name not in src:
        return None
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


def lighting(neutral=False, moon=0.38, ambient=1.0):
    # the game's DriftAtmosphere for the library: moon euler (58, -30, 0), colour (.6, .68, 1) x 0.38; ambient sky / equator / ground
    world = bpy.data.worlds.new("LibraryNight")
    scene.world = world
    world.use_nodes = True
    nt = world.node_tree
    bg = next(n for n in nt.nodes if n.type == "BACKGROUND")
    if neutral:
        bg.inputs["Color"].default_value = (0.5, 0.52, 0.56, 1)
        bg.inputs["Strength"].default_value = 0.9
    else:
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
        el[0].position, el[0].color = 0.0, lin((0.26, 0.28, 0.42)) + (1,)       # incoming -Z = looking up: sky
        el[1].position, el[1].color = 1.0, lin((0.18, 0.13, 0.10)) + (1,)
        mid = el.new(0.5)
        mid.color = lin((0.38, 0.30, 0.22)) + (1,)
        lp = nt.nodes.new("ShaderNodeLightPath")
        mixc = nt.nodes.new("ShaderNodeMix"); mixc.data_type = "RGBA"
        nt.links.new(lp.outputs["Is Camera Ray"], mixc.inputs[0])
        nt.links.new(ramp.outputs["Color"], mixc.inputs[6])
        mixc.inputs[7].default_value = lin(FOG) + (1,)
        nt.links.new(mixc.outputs[2], bg.inputs["Color"])
        bg.inputs["Strength"].default_value = ambient
    sun = bpy.data.lights.new("Moon", "SUN")
    sun.energy = 2.6 if neutral else moon * math.pi
    sun.color = (1.0, 0.96, 0.9) if neutral else lin((0.6, 0.68, 1.0))
    sun.angle = math.radians(2.0)
    so = bpy.data.objects.new("Moon", sun)
    scene.collection.objects.link(so)
    p, yw = math.radians(58), math.radians(-30)
    d = Vector((math.sin(yw) * math.cos(p), math.cos(yw) * math.cos(p), -math.sin(p)))
    if neutral:
        d = Vector((0.35, 0.45, -0.82))
    so.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    return so


def point(x, y, z, colour=(0.72, 1.0, 0.58), watts=300.0, radius=0.25):
    l = bpy.data.lights.new("P", "POINT")
    l.energy = watts
    l.color = lin(colour)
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
V = {(0, 0): "A", (0, 1): "A", (0, 2): "C",
     (1, 0): "A", (1, 1): "B", (1, 2): "A",
     (2, 0): "C", (2, 1): "X", (2, 2): "A",
     (3, 0): "A", (3, 2): "B",
     (4, 0): "A", (4, 1): "B", (4, 2): "A"}                    # walls along Y from node (i, j) to (i, j + 1); X = smashed
Hh = {(0, 0): "A", (1, 0): "A", (2, 0): "A", (3, 0): "A",
      (0, 3): "A", (2, 3): "C", (3, 3): "A",
      (0, 2): "A", (1, 1): "A", (2, 1): "D", (3, 2): "A"}      # walls along X from node (i, j) to (i + 1, j); D = pivot doorway
EXIT = (1, 3)
LAMP_Z = 2.725


def sconce(x, y, face, lights):
    """A lamp on a wall face. face: the way the wall looks (unit x, y)."""
    rot = {(1, 0): -90, (-1, 0): 90, (0, 1): 0, (0, -1): 180}[face]
    put("Lamp", x + face[0] * 0.295, y + face[1] * 0.295, rot=rot, z=LAMP_Z - 0.375)
    lights.append(point(x + face[0] * 0.795, y + face[1] * 0.795, LAMP_Z - 0.4))


def build_patch():
    lights = []
    for (i, j), v in V.items():
        x, y = i * CELL, (j + 0.5) * CELL
        if v == "X":
            put("WallBroken", x, y)
        else:
            put("Wall" + v, x, y)
    for (i, j), v in Hh.items():
        x, y = (i + 0.5) * CELL, j * CELL
        if v == "D":
            # shut pivot, push side to the south, and its floor mark; a second one ajar would hide the doorway
            put("Pivot", x, y, z=0.01)
            put("PivotMark", x, y - 2.0, z=0.03)
            lights.append(point(x, y - 0.9, 3.1))
        else:
            put("Wall" + v, x, y, rot=90)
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
            put("FloorB" if (ti, tj) in ((0, 1), (2, 0)) else "FloorA", ti * 14.0 - 0.0, tj * 14.0)
    put("ExitFloor", (EXIT[0] + 0.5) * CELL, EXIT[1] * CELL, z=0.002)
    for n in (EXIT[0], EXIT[0] + 1):
        put("ExitBeacon", n * CELL, EXIT[1] * CELL + 0.65)
    for k in range(-1, 5):
        put("Rim", (k + 0.5) * CELL, 3 * CELL + 14.0, rot=90)
    # dressing as the game lays it
    sconce(7.5, 17.5 + 1.2, (1, 0), lights)                    # cell (1, 2), west wall
    sconce(10.5 + 1.4, 7.5, (0, 1), lights)                    # cell (1, 1), south wall
    sconce(13.5, 10.5 - 1.0, (-1, 0), lights) if False else None
    sconce(20.5, 17.5, (-1, 0), lights)                        # cell (2, 2), east wall
    sconce(27.5, 3.5 + 1.0, (-1, 0), lights)                   # cell (3, 0), east wall
    put("Ladder", 7.5 + 0.295, 10.5 - 0.8, rot=-90)            # cell (1, 1), west wall
    put("Ladder", 14.5 + 0.295, 17.5 + 0.9, rot=-90)           # cell (2, 2), west wall
    put("Desk", 17.5, 17.5 + 2.35, rot=180)                    # dead end of cell (2, 2)
    lights.append(point(17.5, 17.5 + 2.15, 1.5 + 0.6))
    put("GlobeStand", 3.5, 3.5 - 1.6)
    put("GlobeBall", 3.5, 3.5 - 1.6, z=1.45, rot=25)
    put("BookPile", 3.5, 17.5 + 1.9, rot=180)
    put("Rug", 24.5, 5.2, rot=90, z=0.025)
    put("BookPile", 24.5 + 1.2, 10.5 + 1.2, rot=140)
    return lights


def sheet(names, tag):
    """Two views of each piece (three-quarter and from above) tiled into one image."""
    import numpy as np
    lighting(neutral=True)
    fog_materials(200, 400)
    T = 400
    tiles = []
    for name in names:
        coll = bpy.data.collections.new("One")
        scene.collection.children.link(coll)
        o = put(name, 0, 0, coll=coll)
        bb = [Vector(c) for c in src[name].bound_box]
        lo = Vector((min(c[i] for c in bb) for i in range(3)))
        hi = Vector((max(c[i] for c in bb) for i in range(3)))
        dims = hi - lo
        ctr = (lo + hi) / 2
        size = max(dims.x, dims.y, dims.z)
        dist = size * 1.25 + 0.6
        for az, el in ((32, 22), (212, 55)):
            cam = camera("c", (0, 0, 0), (0, 0, 0), 40)
            a_, e_ = math.radians(az), math.radians(el)
            cam.location = ctr + Vector((dist * math.cos(e_) * math.sin(a_), -dist * math.cos(e_) * math.cos(a_), dist * math.sin(e_)))
            look_at(cam, ctr)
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


def closeup(name, tag, loc, target, fov=45):
    """One piece under the neutral light from a chosen eye point."""
    coll = bpy.data.collections.new("One")
    scene.collection.children.link(coll)
    o = put(name, 0, 0, coll=coll)
    cam = camera("c", loc, (0, 0, 0), fov)
    look_at(cam, target)
    render(cam, "close_%s_%s.png" % (name, tag), 960, 600)
    bpy.data.objects.remove(cam)
    bpy.data.objects.remove(o)
    scene.collection.children.unlink(coll)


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
CLOSE = next((a[6:] for a in args if a.startswith("close=")), None)
if SHEET:
    names = SHEET.split(",")
    sheet(names, names[0])
elif CLOSE:
    lighting(neutral=True)
    fog_materials(200, 400)
    for name in CLOSE.split(","):
        closeup(name, "a", (4.2, -2.6, 3.3), (0.4, 0.0, 1.5), 50)
        closeup(name, "b", (2.4, 1.2, 1.5), (0.45, 0.3, 1.25), 50)
else:
    build_patch()
    lighting()
    views = [a for a in args if a in ("game", "game2", "game3", "game4", "beauty", "beauty2", "beauty3", "over")] or ["game", "beauty"]
    back = CAM_H / math.tan(math.radians(CAM_PITCH))
    for v in views:
        if v.startswith("game"):
            fog_materials(5.0, 21.0)
            cx, cy = {"game": (1.5, 1.72), "game2": (2.5, 2.2), "game3": (2.5, 0.62), "game4": (3.5, 0.6)}[v]
            cam = camera(v, (cx * CELL, cy * CELL - back, CAM_H), (90 - CAM_PITCH, 0, 0), CAM_FOV)
            render(cam, "lib_%s.png" % v)
        elif v == "over":
            fog_materials(60.0, 200.0)
            cam = camera(v, (14, -12, 26), (0, 0, 0), 50)
            look_at(cam, (14, 9, 1))
            render(cam, "lib_over.png")
        else:
            fog_materials(7.0, 34.0)
            if v == "beauty":
                cam = camera(v, (1.5 * CELL + 1.9, 1.0 * CELL + 1.6, 1.9), (0, 0, 0), 62)
                look_at(cam, (1.5 * CELL - 1.2, 3 * CELL, 1.9))
            elif v == "beauty2":
                cam = camera(v, (2.5 * CELL + 2.2, 1.2 * CELL, 2.0), (0, 0, 0), 64)
                look_at(cam, (2.5 * CELL - 1.5, 2.9 * CELL, 1.4))
            else:
                cam = camera(v, (2.5 * CELL + 1.5, 0.5 * CELL - 2.2, 2.2), (0, 0, 0), 66)
                look_at(cam, (2.5 * CELL - 0.6, 1.0 * CELL, 1.6))
            render(cam, "lib_%s.png" % v)
