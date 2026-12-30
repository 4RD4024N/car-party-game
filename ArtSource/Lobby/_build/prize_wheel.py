"""The lobby's prize wheel: a giant racing wheel on a stand, a sprung crash pad for a button, a pit board beside it.

  blender -b --factory-startup -P prize_wheel.py [-- --shots <folder>]   -> Assets/_Game/Art/PrizeWheel/PrizeWheel.fbx

Metres, z up; seen from the front one looks along +y, x to the right. Every part keeps the origin it moves about; PrizeWheel.Model.cs
places them, sets one spoke per slice and makes the slices themselves, so their number follows the game's car list.
"""
import bpy, bmesh, math, os, sys
from mathutils import Vector as V, Matrix as M

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.normpath(os.path.join(HERE, "..", "..", "..", "Assets", "_Game", "Art", "PrizeWheel", "PrizeWheel.fbx"))
PAINT = {  # colour, metallic, roughness
    "Rubber": ((.022, .022, .025), 0, .62), "Band": ((.80, .56, .05), 0, .5), "Steel": ((.46, .48, .50), 1, .36),
    "Chrome": ((.78, .79, .80), 1, .14), "Frame": ((.50, .035, .025), 0, .32), "Dark": ((.03, .033, .04), 0, .45),
    "White": ((.80, .78, .72), 0, .38), "Pad": ((.9, .9, .9), 0, .5), "Lamp": ((1, .42, .04), 0, .2), "Panel": ((.012, .013, .016), 0, .55)}
CENTRE = 5.2          # the axle's height
SIZE = 1.6            # the wheel and its stand are drawn at 1 and made this much larger; the pad, its seat and the board keep a car's size
SLICES = 42           # only for the shots: the game has one for each car a player can drive
FACE_IN, FACE_OUT, R_IN, R_OUT = -.14, -.40, .58, 2.78   # the slices' dish: depth at the hub and at the rim

sys.path.append(os.path.join(HERE, "..", "..", "_lib"))
import shape_kit
def grown(part):
    for o in part.obs: o.data.transform(M.Scale(SIZE, 4))
from shape_kit import Part, arc, bend, mat
shape_kit.setup("PW_", PAINT, ("Lamp",))


# ---- the wheel (turns): tyre, rim, centre-lock hub
w = Part("Wheel")
half = .72
side = [(2.92, -.50), (2.96, -.58), (3.06, -.655), (3.22, -.70), (3.42, -.705), (3.52, -.69), (3.535, -.672), (3.56, -.672), (3.575, -.685), (3.66, -.64), (3.73, -.55), (3.765, -.44)]
tread = []
for g in (-.27, 0, .27): tread += [(3.785, g - .045), (3.735, g - .03), (3.735, g + .03), (3.785, g + .045)]
w.lathe(side + tread + [(r, -y) for r, y in side[::-1]], "Rubber", 72, angle=28)
# paint on the sidewall in three lengths: it shows the wheel turning
w.lathe([(3.245, -.700), (3.25, -.712), (3.40, -.716), (3.405, -.703)], "Band", 72, arcs=[(8, 104), (128, 224), (248, 344)])
w.lathe([(2.90, .52), (2.97, .52), (2.985, .47), (2.90, .40), (2.86, .30), (2.86, -.28), (2.90, -.40), (2.985, -.47), (2.985, -.53), (2.965, -.555), (2.93, -.555), (2.905, -.53), (2.86, -.46), (2.77, -.43), (2.755, -.37), (2.82, -.28), (2.82, .30), (2.86, .46), (2.90, .52)], "Chrome", 72)
w.lathe([(0, .16), (2.87, .16), (2.87, .10), (0, .10)], "Dark", 48)
for i in range(6): w.beam((math.sin(i * math.pi / 3) * .4, .2, math.cos(i * math.pi / 3) * .4), (math.sin(i * math.pi / 3) * 2.8, .2, math.cos(i * math.pi / 3) * 2.8), .26, .14, "Steel", .03)
w.lathe([(.66, -.10), (.66, -.30), (.63, -.35), (.56, -.37), (.50, -.37), (.48, -.35)], "Steel", 48)
w.lathe([(.48, -.35), (.46, -.34), (.40, -.34)], "Dark", 32)
for i in range(10): w.bolt((math.sin((i + .5) * math.pi / 5) * .575, -.365, math.cos((i + .5) * math.pi / 5) * .575), .034, "Chrome", .035)
nut = [(.40, -.32), (.40, -.60), (.36, -.65), (.27, -.65), (.25, -.63), (.25, -.52), (0, -.52)]
w.lathe(nut, "Frame", 12, angle=20)
w.lathe([(.17, -.51), (.17, -.70), (.14, -.74), (0, -.74)], "Chrome", 24)
grown(w); w.done()

# ---- one spoke, straight up from the axle: a rib along it, bolted to the rim; slim, so that some forty stand side by side
s = Part("Spoke")
def face(r): return FACE_IN + (FACE_OUT - FACE_IN) * (r - R_IN) / (R_OUT - R_IN)
bm = bmesh.new(); rows = []
for r, wide, high in ((.56, .038, .10), (1.0, .034, .09), (1.8, .036, .08), (2.45, .042, .075), (2.66, .062, .07), (2.86, .075, .065)):
    y = face(r); rows.append([bm.verts.new(p) for p in ((-wide, y + .05, r), (-wide, y - high * .45, r), (-wide * .45, y - high, r), (wide * .45, y - high, r), (wide, y - high * .45, r), (wide, y + .05, r))])
for p, q in zip(rows, rows[1:]):
    for k in range(5): bm.faces.new((p[k], p[k + 1], q[k + 1], q[k]))
bm.faces.new(rows[-1]); bm.faces.new(rows[0][::-1])
s.take(bm, "Steel", .008, 1, 30)
s.bolt((0, face(2.74) - .065, 2.74), .042, "Chrome", .06)
grown(s); s.done()

# ---- the stand (does not move), all of it behind the wheel but the pad's seat
f = Part("Frame")
hubY = .98
for sx in (-1, 1):
    f.beam((sx * .22, hubY, CENTRE + .25), (sx * 3.0, hubY, .10), .34, .30, "Frame", .04)
    f.beam((sx * .20, hubY + .12, CENTRE - .35), (sx * 1.9, 3.3, .10), .24, .24, "Frame", .035, up=(1, 0, 0))
    for x, y, hw in ((sx * 3.02, hubY, .48), (sx * 1.92, 3.33, .38)):
        f.box((x - hw, y - .38, 0), (x + hw, y + .38, .07), "Steel", .015)
        for bx in (-1, 1):
            for by in (-1, 1): f.bolt((x + bx * (hw - .10), y + by * .28, .07), .045, "Chrome", .06, "z", 1)
    # gussets on the feet
    f.plate([(sx * 2.42, .07), (sx * 2.92, .07), (sx * 2.62, .72)], hubY - .05, hubY + .05, "Frame", .01)
f.beam((-2.35, hubY, 1.22), (2.35, hubY, 1.22), .26, .24, "Frame", .035)
f.beam((-1.62, hubY, 2.60), (1.62, hubY, 2.60), .20, .20, "Frame", .03)
f.plate([(-.62, CENTRE - .75), (.62, CENTRE - .75), (.50, CENTRE + .45), (.22, CENTRE + .72), (-.22, CENTRE + .72), (-.50, CENTRE + .45)], hubY - .24, hubY - .16, "Frame", .015)
for x, z in ((-.38, -.5), (.38, -.5), (-.34, .3), (.34, .3)): f.bolt((x, hubY - .24, CENTRE + z), .05, "Chrome", .06)
f.lathe([(.30, .12), (.30, .62), (.38, .66), (.38, .80), (.30, .84), (.30, 1.24), (.24, 1.30), (0, 1.30)], "Steel", 32, (0, 0, CENTRE))
# gooseneck over the top, carrying the flapper and the beacon
f.tube(bend([(0, hubY + .02, CENTRE + .5), (0, hubY + .02, CENTRE + 4.28), (0, -.98, CENTRE + 4.28), (0, -.98, CENTRE + 3.72)], .55), .125, "Frame", 16)
f.lathe([(.17, -.05), (.17, .16), (.13, .19)], "Steel", 20, (0, hubY + .02, CENTRE + .72), "z")
f.tube([(0, hubY, CENTRE + 2.9), (0, .22, CENTRE + 4.2)], .06, "Frame", 10)
f.lathe([(.10, -.14), (.155, -.14), (.17, -.12), (.17, .12), (.155, .14), (.10, .14)], "Steel", 24, (0, -.98, CENTRE + 3.66))
grown(f)
# the pad's seat: back plate, struts to the floor and to the stand
f.box((-1.42, -1.16, .22), (1.42, -1.02, 1.66), "Dark", .03)
for sx in (-1, 1):
    f.beam((sx * 1.0, -1.02, 1.32), (sx * 1.0, .10, .10), .16, .16, "Frame", .025, up=(1, 0, 0))
    f.box((sx * 1.0 - .28, -1.22, 0), (sx * 1.0 + .28, .32, .06), "Steel", .012)
    f.beam((sx * 1.0, -1.09, .05), (sx * 1.0, -1.09, .30), .30, .14, "Frame", .02)
    for by in (-1.14, .24): 
        for bx in (-.2, .2): f.bolt((sx * 1.0 + bx, by, .06), .04, "Chrome", .05, "z", 1)
    for z in (.52, 1.30): f.lathe([(.23, -1.16), (.23, -1.21), (.10, -1.22), (.10, -1.62), (.07, -1.64), (0, -1.64)], "Steel", 20, (sx * 1.16, 0, z))
f.done()

# ---- a spring between seat and pad: from y 0 (seat) to -.56, squeezed by its scale
g = Part("Spring")
turns, n = 5, 90
g.tube([(math.sin(2 * math.pi * turns * i / n) * .165, -.02 - .52 * i / n, math.cos(2 * math.pi * turns * i / n) * .165) for i in range(n + 1)], .034, "Band", 6)
g.done()

# ---- the pad a car runs into: rubber frame, painted face (tinted in the game), bolts
p = Part("Pad")
def rounded(hw, z0, z1, r): return arc(hw - r, z1 - r, r, 0, 90, 5) + arc(-hw + r, z1 - r, r, 90, 180, 5) + arc(-hw + r, z0 + r, r, 180, 270, 5) + arc(hw - r, z0 + r, r, 270, 360, 5)
p.plate(rounded(1.50, .16, 1.78, .20), -2.02, -1.80, "Rubber", .06)
p.plate(rounded(1.30, .34, 1.60, .10), -2.065, -1.98, "Pad", .025)
edge = rounded(1.20, .44, 1.50, .06)
p.tube([(x, -2.068, z) for x, z in edge + edge[:1]], .017, "White", 6, caps=False)
p.box((-1.36, -1.80, .30), (1.36, -1.72, 1.64), "Steel", .02)
for sx in (-1, 1):
    for z in (.25, 1.69): p.bolt((sx * 1.40, -2.015, z), .034, "Chrome", .04)
p.done()

# ---- the flapper: a spring steel leaf with a painted tip, hung on its pin
h = Part("Flapper")
h.plate([(-.15, .06), (.15, .06), (.24, -.12), (.24, -.36), (.0, -1.26), (-.24, -.36), (-.24, -.12)], -.10, .04, "Frame", .022)
h.plate([(-.075, -.16), (.075, -.16), (.10, -.34), (0, -.66), (-.10, -.34)], -.118, -.09, "White", .006)
h.lathe([(.13, -.13), (.13, -.18), (.10, -.21), (0, -.21)], "Chrome", 6, angle=20)
grown(h); h.done()

b = Part("Beacon")
b.lathe([(.19, 0), (.19, .07), (.16, .09)], "Dark", 24, axis="z")
b.lathe([(.15, .09), (.155, .26), (.13, .34), (.07, .385), (0, .395)], "Lamp", 24, axis="z")
grown(b); b.done()

# ---- the pit board on its own foot
q = Part("Board")
q.box((-.55, -.42, 0), (.55, .42, .06), "Steel", .014)
for bx in (-.43, .43):
    for by in (-.3, .3): q.bolt((bx, by, .06), .04, "Chrome", .05, "z", 1)
q.tube([(0, .02, .05), (0, .02, 3.9)], .10, "Frame", 16)
q.lathe([(.16, 0), (.16, .22), (.11, .27)], "Frame", 16, (0, .02, .06), "z")
q.box((-1.32, -.17, 1.92), (1.32, -.07, 4.02), "Dark", .03)
for z0, z1 in ((3.36, 3.92), (2.02, 3.26)): q.box((-1.20, -.185, z0), (1.20, -.15, z1), "Panel", .012)
for z in (1.90, 3.31, 4.04): q.box((-1.36, -.215, z - .035), (1.36, -.05, z + .035), "Steel", .012)
for x in (-1.34, 1.34): q.box((x - .035, -.215, 1.87), (x + .035, -.05, 4.07), "Steel", .012)
q.tube(bend([(-.62, -.12, 4.05), (-.62, -.12, 4.30), (.62, -.12, 4.30), (.62, -.12, 4.05)], .1, 5), .035, "Steel", 10)
for z in (2.4, 3.6): q.box((-.2, -.08, z - .07), (.2, .15, z + .07), "Steel", .015)
q.done()

names = ["Wheel", "Spoke", "Frame", "Spring", "Pad", "Flapper", "Beacon", "Board"]
total = 0
for nme in names:
    o = bpy.data.objects[nme]; o.data.calc_loop_triangles(); t = len(o.data.loop_triangles); total += t * (SLICES if nme == "Spoke" else 4 if nme == "Spring" else 1)
    print("PW", nme, t, [m.name for m in o.data.materials], [round(d, 2) for d in o.dimensions])
print("PW total as placed", total)
shape_kit.export(names, OUT)

if "--shots" in sys.argv:
    folder = sys.argv[sys.argv.index("--shots") + 1]
    COLS = [0xC8372A, 0xEFE4CB, 0x2B4F9E, 0xE6AE2E, 0x2C7A4B, 0xE57A25, 0x63B4D6, 0x6A3C80, 0x9DAE3C, 0x2A9A92]
    lin = lambda c: ((c / 255 + .055) / 1.055) ** 2.4
    def put(name, m):
        o = bpy.data.objects[name].copy(); bpy.context.collection.objects.link(o); o.matrix_world = m; return o
    axle = M.Translation((0, 0, CENTRE * SIZE)); bpy.data.objects["Wheel"].matrix_world = axle
    step = 360 / SLICES
    for i in range(SLICES):
        a = i * step
        put("Spoke", axle @ M.Rotation(math.radians(a + step / 2), 4, "Y"))
        bm = bmesh.new()
        for c in range(5):
            t = [math.radians(a - step / 2 + step * (c + e) / 5) for e in (0, 1)]
            bm.faces.new([bm.verts.new((math.sin(x) * r * SIZE, y * SIZE, math.cos(x) * r * SIZE)) for x, r, y in ((t[0], R_IN, FACE_IN), (t[1], R_IN, FACE_IN), (t[1], R_OUT, FACE_OUT), (t[0], R_OUT, FACE_OUT))])
        me = bpy.data.meshes.new("s"); bm.to_mesh(me); o = bpy.data.objects.new("s", me); bpy.context.collection.objects.link(o); o.matrix_world = axle
        m = bpy.data.materials.new("s"); m.use_nodes = True; n = m.node_tree.nodes["Principled BSDF"]; h = COLS[i % len(COLS)]
        n.inputs["Base Color"].default_value = (lin(h >> 16), lin(h >> 8 & 255), lin(h & 255), 1); n.inputs["Roughness"].default_value = .28; me.materials.append(m)
    bpy.data.objects["Spoke"].hide_render = True
    for sx in (-1, 1):
        for z in (.52, 1.30): put("Spring", M.Translation((sx * 1.16, -1.19, z)))
    bpy.data.objects["Spring"].hide_render = True
    bpy.data.objects["Flapper"].matrix_world = M.Translation(V((0, -.98, CENTRE + 3.66)) * SIZE); bpy.data.objects["Beacon"].matrix_world = M.Translation(V((0, 0, CENTRE + 4.39)) * SIZE)
    bpy.data.objects["Board"].matrix_world = M.Translation((5.8, -1.9, 0)) @ M.Rotation(math.radians(-14), 4, "Z")
    mat("Pad").node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (.03, .42, .10, 1)
    bpy.ops.mesh.primitive_plane_add(size=200); m = bpy.data.materials.new("g"); m.use_nodes = True; m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (.27, .29, .31, 1); bpy.context.object.data.materials.append(m)
    sc = bpy.context.scene; sc.world = bpy.data.worlds.new("w"); sc.world.use_nodes = True; bg = sc.world.node_tree.nodes.get("Background") or sc.world.node_tree.nodes.new("ShaderNodeBackground")
    bg.inputs[0].default_value = (.42, .60, .85, 1); bg.inputs[1].default_value = .7
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN")); sun.data.energy = 3.6; sun.data.angle = .02; sun.rotation_euler = (math.radians(48), 0, math.radians(-38)); sc.collection.objects.link(sun)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
    sc.render.engine = "BLENDER_EEVEE"; sc.eevee.taa_render_samples = 32; sc.render.resolution_x, sc.render.resolution_y = 1100, 900; sc.view_settings.view_transform = "Standard"
    for nme, at, to, lens in (("front", (0.6, -29, 5), (.6, 0, 7.6), 42), ("three", (-14, -19, 3.4), (.5, 0, 7), 40), ("pad", (-3.8, -6.2, 1.7), (.2, -1.2, 1.4), 38), ("top", (0, -9, 13), (0, 0, 12.5), 40), ("back", (12, 22, 6), (0, 0, 7), 40)):
        cam.location = at; cam.rotation_euler = (V(to) - V(at)).to_track_quat("-Z", "Y").to_euler(); cam.data.lens = lens
        sc.render.filepath = os.path.join(folder, "b_" + nme + ".png"); bpy.ops.render.render(write_still=True)
