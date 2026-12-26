"""The grandstands' fans: eight people in four poses, modelled round and simple, drawn onto one sheet of cards.

  /Applications/Blender.app/Contents/MacOS/Blender -b -P make_crowd.py   -> Assets/_Game/Art/TrackKit/T_Crowd.png

8 columns (people) x 4 rows from the top: sitting, sitting and cheering, standing, standing and cheering. A cell is 1.1 x 2.2 m,
the feet at its bottom middle. The sheet holds no colour: R light and shade, G skin, B second colour (hair, trousers), G and B
both: white; neither: the shirt. CarParty/Race Crowd gives every fan colours of their own.
"""
import math, os
import bpy
import numpy as np
from mathutils import Vector as V, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "..", "Assets", "_Game", "Art", "TrackKit", "T_Crowd.png")
TMP = os.environ.get("CROWD_TMP", "/tmp")
CW, CH, COLS, ROWS, SIZE = 1.1, 2.2, 8, 4, 2048
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene

IDS = {"shirt": (0, 0, 0), "skin": (0, 1, 0), "second": (0, 0, 1), "white": (0, 1, 1)}


def material(name):
    m = bpy.data.materials.new(name); m.use_nodes = True
    return m


MATS = {k: material(k) for k in IDS}


def look(ids):
    for k, m in MATS.items():
        nt = m.node_tree; nt.nodes.clear()
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        if ids:
            s = nt.nodes.new("ShaderNodeEmission"); s.inputs[0].default_value = (*IDS[k], 1)
        else:
            s = nt.nodes.new("ShaderNodeBsdfDiffuse"); s.inputs[0].default_value = (.8, .8, .8, 1)
        nt.links.new(s.outputs[0], out.inputs[0])


class Figure:
    def __init__(self, col, row, yaw):
        self.m = Matrix.Translation(((col - COLS / 2 + .5) * CW, 0, (ROWS - 1 - row) * CH)) @ Matrix.Rotation(math.radians(7), 4, "X") @ Matrix.Rotation(yaw, 4, "Z")

    def add(self, ob, mat):
        ob.data.materials.append(MATS[mat])
        for p in ob.data.polygons: p.use_smooth = True
        ob.matrix_world = self.m @ ob.matrix_world
        return ob

    def ball(self, at, r, mat, scale=(1, 1, 1), rot=(0, 0, 0)):
        bpy.ops.mesh.primitive_uv_sphere_add(segments=24, ring_count=14, radius=1, location=at, rotation=rot)
        ob = bpy.context.object; ob.scale = [r * s for s in scale]
        bpy.context.view_layer.update()
        return self.add(ob, mat)

    def limb(self, a, b, r0, r1, mat):
        a, b = V(a), V(b); d = b - a
        bpy.ops.mesh.primitive_cone_add(vertices=20, radius1=r0, radius2=r1, depth=d.length, location=(a + b) / 2, rotation=d.to_track_quat("Z", "Y").to_euler())
        bpy.context.view_layer.update()
        self.add(bpy.context.object, mat)
        self.ball(a, r0, mat); self.ball(b, r1, mat)

    def box(self, at, size, mat, rot=(0, 0, 0), bevel=.02):
        bpy.ops.mesh.primitive_cube_add(size=1, location=at, rotation=rot)
        ob = bpy.context.object; ob.scale = size
        bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
        b = ob.modifiers.new("b", "BEVEL"); b.width = bevel; b.segments = 3
        bpy.context.view_layer.update()
        return self.add(ob, mat)


# -y looks out of the sheet
def person(who, pose, col, row):
    sit, cheer = pose in (0, 1), pose in (1, 3)
    yaw = math.radians((-16, 10, 4, -8, 18, -4, 12, -12)[who] * (.5 if cheer else 1))
    f = Figure(col, row, yaw)
    k = (1, .96, 1.03, .98, 1.0, .8, 1.04, .94)[who]            # height
    wide = (1, .88, 1.12, .9, 1.0, .82, 1.2, .9)[who]
    hip = (.50 if sit else .84) * k
    leg = .085 * wide
    lean = -.03 if not cheer else .02
    # legs and shoes
    for s in (-1, 1):
        x = s * .105 * wide
        if sit:
            knee = (x * 1.35, -.40 * k, hip + .02)
            foot = (x * 1.3, -.36 * k, .07)
            f.limb((x, 0, hip), knee, leg * 1.1, leg * .92, "second")
        else:
            step = s * .05
            knee = (x * 1.1, -.03 + step, .45 * k); foot = (x * 1.25, step, .07)
            f.limb((x, 0, hip), knee, leg * 1.1, leg * .85, "second")
        f.limb(knee, foot, leg * .88, leg * .66, "second")
        f.ball((foot[0], foot[1] - .05, .055), .062, "white", (1, 1.9, .85))
    # body
    sh = hip + .47 * k
    f.limb((0, 0, hip + .06), (0, lean, sh - .11), .165 * wide, .175 * wide, "shirt")
    f.ball((0, 0, hip + .0), .176 * wide, "second", (1, 1, .8 if sit else .95))      # the trousers' seat, over the shirt's round end
    f.ball((0, lean, sh - .07), .2 * wide, "shirt", (1.08, .8, .62))
    if who in (1, 4): f.box((0, lean - .155 * wide, sh - .16), (.17, .05, .14), "white", bevel=.02)                   # a print on the shirt
    if who == 6:                                                                                                          # stripes
        for z in (.1, .23): f.limb((0, lean * z, hip + z), (0, lean * z, hip + z + .035), .181 * wide, .181 * wide, "white")
    if who == 3: f.limb((-.1, lean - .08, sh + .0), (.1, lean - .08, sh + .0), .055, .055, "white"); f.box((.09, lean - .19, sh - .17), (.085, .035, .3), "white")  # scarf
    # neck and head, a size too big
    f.limb((0, lean, sh - .02), (0, lean - .01, sh + .07), .06, .055, "skin")
    hz = sh + .215 * (1 if who != 5 else 1.0); hy = lean - .03; R = .158
    f.ball((0, hy, hz), R, "skin", (.93, .95, 1.06))
    for s in (-1, 1):
        f.ball((s * R * .93, hy + .01, hz - .01), .034, "skin", (.6, 1, 1.2))
        f.ball((s * .057, hy - R * .885, hz + .015), .0185, "second", (1, .6, 1.35))
    f.ball((0, hy - R * .97, hz - .03), .022, "skin")
    if cheer: f.ball((0, hy - R * .86, hz - .082), .04, "second", (1.15, .5, .95)); f.ball((0, hy - R * .925, hz - .066), .027, "white", (1.2, .4, .4))
    else: f.limb((-.035, hy - R * .87, hz - .078), (.035, hy - R * .87, hz - .078), .0085, .0085, "second")
    # hair and hats
    if who == 0:      # cap in the shirt's colour
        f.ball((0, hy + .012, hz + .06), R * 1.05, "shirt", (.97, 1, .9)); f.ball((0, hy - .155, hz + .085), .115, "shirt", (1.0, 1.0, .16))
        f.ball((0, hy + .035, hz - .0), R * 1.0, "second", (.97, .93, .95))
    elif who == 1:    # long hair
        f.ball((0, hy + .035, hz + .035), R * 1.1, "second", (1, .98, 1.02)); f.limb((-.1, hy + .06, hz), (-.125, hy + .04, hz - .24), .07, .045, "second"); f.limb((.1, hy + .06, hz), (.125, hy + .04, hz - .24), .07, .045, "second"); f.limb((0, hy + .1, hz), (0, hy + .09, hz - .25), .11, .08, "second")
    elif who == 2:    # short hair and a beard
        f.ball((0, hy + .035, hz + .045), R * 1.05, "second", (1, 1, .98)); f.ball((0, hy - .045, hz - .085), .118, "second", (1, .82, .72))
    elif who == 3:    # beanie with a bobble
        f.ball((0, hy + .01, hz + .1), R * 1.05, "shirt", (.98, 1, .9)); f.limb((0, hy + .008, hz + .08), (0, hy + .008, hz + .11), R * .98, R * .95, "shirt"); f.ball((0, hy + .01, hz + .255), .045, "white"); f.ball((0, hy + .035, hz), R * 1.0, "second", (.97, .93, .95))
    elif who == 4:    # a bun
        f.ball((0, hy + .035, hz + .04), R * 1.07, "second", (1, 1, 1)); f.ball((0, hy + .05, hz + .205), .068, "second")
    elif who == 5:    # a child with a cap
        f.ball((0, hy + .012, hz + .045), R * 1.06, "white", (.97, 1, .92)); f.ball((0, hy - .155, hz + .07), .11, "shirt", (1.0, 1.0, .16))
    elif who == 6:    # bald, glasses, headphones
        for s in (-1, 1): f.box((s * .06, hy - R * .93, hz + .018), (.088, .025, .06), "second", bevel=.012); f.ball((s * R * .98, hy, hz), .055, "shirt", (.55, 1, 1.1))
        f.limb((-R * .7, hy, hz + R * .82), (R * .7, hy, hz + R * .82), .018, .018, "shirt"); f.ball((0, hy, hz + R * .98), .02, "shirt", (4.5, 1, 1))
    else:             # a wide sun hat over a bob
        f.ball((0, hy + .03, hz + .0), R * 1.1, "second", (1.02, .95, 1.05)); f.ball((0, hy, hz + .085), .27, "white", (1, 1, .1)); f.ball((0, hy + .01, hz + .1), R * .98, "white", (1, 1, .85)); f.limb((0, hy + .008, hz + .105), (0, hy + .008, hz + .125), R * 1.0, R * .985, "shirt")
    # arms
    sx, sz, ar = .205 * wide, sh - .075, .056 * (.5 + .5 * wide)

    def arm(s, elbow, hand):
        a = (s * sx, lean, sz)
        f.limb(a, elbow, ar * 1.15, ar * .98, "shirt")
        f.limb(elbow, hand, ar * .82, ar * .72, "skin"); f.ball(hand, ar * 1.12, "skin")
    if cheer:
        out = (.34, .27, .36, .30, .24, .28, .33, .29)[who]
        up = (.46, .5, .42, .47, .52, .44, .4, .48)[who]
        for s in (-1, 1):
            h = up * (1 if s > 0 or who in (0, 4, 5) else .82)
            arm(s, (s * (sx + .13), lean - .05, sz + h * .38), (s * out, lean - .07, sz + h))
        if who in (0, 5):   # a foam hand
            x, z = out + .0, sz + up + .13
            f.box((x, lean - .07, z), (.19, .075, .2), "shirt", bevel=.035); f.box((x - .03, lean - .07, z + .15), (.065, .07, .2), "shirt", bevel=.03)
        if who in (2, 7):   # a little flag
            x, z = -out, sz + up * .82
            f.limb((x, lean - .09, z - .08), (x + .02, lean - .09, z + .42), .011, .011, "second"); f.box((x + .14, lean - .09, z + .31), (.25, .014, .17), "shirt", (0, -.05, 0), .004); f.box((x + .14, lean - .1, z + .31), (.25, .014, .05), "white", (0, -.05, 0), .004)
        if who == 3: f.limb((-out, lean - .1, sz + up * .82 + .04), (out, lean - .1, sz + up + .04), .035, .035, "white")
    elif sit:
        if who in (0, 4):    # a drink
            arm(1, (sx + .07, lean - .07, sz - .23), (.12, -.33, sz - .16)); arm(-1, (-sx - .06, lean - .06, sz - .24), (-.13, -.3, hip + .11))
            f.limb((.12, -.39, sz - .2), (.12, -.39, sz - .05), .036, .047, "white")
        elif who in (2, 6):  # arms folded
            arm(1, (sx + .07, lean - .08, sz - .2), (-.07, -.24, sz - .15)); arm(-1, (-sx - .07, lean - .08, sz - .2), (.07, -.25, sz - .19))
        else:                # hands on the knees
            for s in (-1, 1): arm(s, (s * (sx + .07), lean - .08, sz - .22), (s * .14, -.32, hip + .11))
    else:
        if who in (1, 5):    # filming on a phone
            for s in (-1, 1): arm(s, (s * (sx + .05), lean - .12, sz - .17), (s * .06, -.36, sz + .06))
            f.box((0, -.4, sz + .11), (.17, .02, .095), "second", bevel=.01)
        elif who in (0, 3, 7):  # clapping
            arm(1, (sx + .09, lean - .1, sz - .18), (.035, -.3, sz + .0)); arm(-1, (-sx - .09, lean - .1, sz - .18), (-.035, -.3, sz + .01))
        else:                # a hand on the hip, one waving
            arm(-1, (-sx - .17, lean, sz - .2), (-.17, -.06, hip + .08)); arm(1, (sx + .14, lean - .06, sz + .02), (sx + .16, lean - .1, sz + .28))


for row in range(ROWS):
    for who in range(COLS): person(who, row, who, row)

scene.world = bpy.data.worlds.new("w"); scene.world.use_nodes = True
cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); scene.collection.objects.link(cam)
cam.data.type = "ORTHO"; cam.data.ortho_scale = COLS * CW
cam.location = (0, -20, ROWS * CH / 2); cam.rotation_euler = (math.pi / 2, 0, 0); scene.camera = cam
sun = bpy.data.objects.new("s", bpy.data.lights.new("s", "SUN")); scene.collection.objects.link(sun)
sun.data.angle = .6; sun.rotation_euler = (math.radians(42), 0, math.radians(-28))
scene.render.engine = "CYCLES"; scene.cycles.device = "CPU"
scene.render.resolution_x = scene.render.resolution_y = SIZE
scene.render.film_transparent = True
scene.view_settings.view_transform = "Raw"
scene.render.image_settings.file_format = "PNG"; scene.render.image_settings.color_mode = "RGBA"; scene.render.image_settings.color_depth = "16"
px = {}
for name, ids, samples in (("shade", False, 20), ("ids", True, 8)):
    look(ids)
    scene.world.node_tree.nodes["Background"].inputs[0].default_value = (0, 0, 0, 1) if ids else (1, 1, 1, 1)
    scene.world.node_tree.nodes["Background"].inputs[1].default_value = .55
    sun.data.energy = 0 if ids else 1.9
    scene.cycles.samples = samples; scene.cycles.use_denoising = False; scene.cycles.max_bounces = 2
    scene.render.filepath = os.path.join(TMP, f"crowd_{name}.png"); bpy.ops.render.render(write_still=True)
    im = bpy.data.images.load(scene.render.filepath); im.colorspace_settings.name = "Non-Color"
    px[name] = np.array(im.pixels[:], np.float32).reshape(SIZE, SIZE, 4)
a = px["ids"][..., 3]
un = lambda p: p[..., :3] / np.maximum(p[..., 3:4], 1e-3)
shade = np.clip(un(px["shade"])[..., 0] / max(np.percentile(un(px["shade"])[..., 0][a > .9], 97), 1e-3), 0, 1)
ids = np.clip(un(px["ids"]), 0, 1)
out = np.dstack([shade, ids[..., 1], ids[..., 2], a])
# colours run on past the outline, so mips draw no dark hem
solid = a > .5
for _ in range(12):
    grown = np.zeros_like(out[..., :3]); n = np.zeros(a.shape, np.float32)
    for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        s = np.roll(solid, (dy, dx), (0, 1)); grown += np.roll(out[..., :3], (dy, dx), (0, 1)) * s[..., None]; n += s
    new = (~solid) & (n > 0)
    out[new, :3] = grown[new] / n[new, None]; solid = solid | new
out[~solid, :3] = (.6, 0, 0)
im = bpy.data.images.new("o", SIZE, SIZE, alpha=True); im.colorspace_settings.name = "Non-Color"; im.alpha_mode = "CHANNEL_PACKED"
im.pixels = out.astype(np.float32).ravel(); im.filepath_raw = os.path.abspath(OUT); im.file_format = "PNG"; im.save()
print("crowd saved", OUT)
