"""The pit lane's sections -> Assets/_Game/Art/PitSections/PitSections.fbx.

  blender -b --factory-startup -P pit_sections.py [-- --shots <folder>]

Each lies along x about its origin, its front (the lane) towards -y, and joins the next one at its ends: PitSections.Lay repeats
it along a line and bends it with the line, so nothing may reach past the section's length and long faces are cut across (CUT).
  Wall 6 m, Cap 3 m, Kerb 3 m, Drain 3 m, Lip 3 m; Board and the tyre bay (tyre_bay.py) stand alone.
"""
import sys, os, math, bpy, bmesh
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.path.join(HERE, "..", "_lib")]
import shape_kit as kit
from shape_kit import Part, V
import tyre_bay

OUT = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "_Game", "Art", "PitSections", "PitSections.fbx"))
kit.setup("PS_", {
    "Concrete": ((.55, .55, .53), 0, .85), "Red": ((.62, .03, .025), 0, .5), "White": ((.8, .8, .76), 0, .5), "Dark": ((.03, .033, .04), 0, .7),
    "Steel": ((.4, .42, .45), .8, .4), "Yellow": ((.85, .5, .02), 0, .5), "Navy": ((.02, .035, .08), 0, .5), "State": ((1, .55, .02), 0, .4)})


def run(p, prof, x0, x1, paint, cut=1.0, ends=True, angle=30):
    """an outline in y, z drawn along x, cut across every `cut` metres so it can bend"""
    bm = bmesh.new(); n = max(1, round((x1 - x0) / cut)); rows = [[bm.verts.new((x0 + (x1 - x0) * i / n, y, z)) for y, z in prof] for i in range(n + 1)]
    for a, b in zip(rows, rows[1:]):
        for k in range(len(prof)): bm.faces.new((a[k], a[(k + 1) % len(prof)], b[(k + 1) % len(prof)], b[k]))
    if ends: bm.faces.new(rows[0]); bm.faces.new(rows[-1][::-1])
    return p.take(bm, paint, angle=angle)


def bars(p, boxes, paint):
    """flat bars lying in a channel: their tops and long sides, the ends and undersides are never seen"""
    bm = bmesh.new()
    for (x0, y0), (x1, y1), z0, z1 in boxes:
        q = [bm.verts.new((x, y, z)) for x, z in ((x0, z0), (x0, z1), (x1, z1), (x1, z0)) for y in (y0, y1)]
        for i in range(0, 6, 2): bm.faces.new((q[i], q[i + 2], q[i + 3], q[i + 1]))
    # open strips: the outside is up, not what the recalculation guesses
    ob = p.take(bm, paint); me = ob.data
    bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
    for i in range(0, len(bm.faces), 3):
        if bm.faces[i + 1].normal.z < 0: bmesh.ops.reverse_faces(bm, faces=bm.faces[i:i + 3])
    bm.to_mesh(me); bm.free()


def mirror(prof): return prof + [(-y, z) for y, z in reversed(prof)]


def wall():
    """two cast blocks bolted together in the middle: the blocks' far halves meet the next section's"""
    p = Part("Wall"); g = .02
    prof = mirror([(-.275, -.3), (-.275, .2), (-.262, .235), (-.215, .4), (-.2, .46), (-.19, 1.12), (-.16, 1.15)])
    core = mirror([(-.25, -.3), (-.25, .18), (-.19, .4), (-.165, 1.1)])
    run(p, core, -3, 3, "Dark", ends=False)
    run(p, prof, -3, -g, "Concrete"); run(p, prof, g, 3, "Concrete")
    for s in (-1, 1):
        # the fork lift's pockets, framed in steel
        for x in (-1.95, -1.05, 1.05, 1.95):
            p.box((x - .19, s * .277 - .012, .015), (x + .19, s * .277 + .012, .165), "Steel", 0)
            p.box((x - .15, s * .287 - .008, .035), (x + .15, s * .287 + .008, .145), "Dark", 0)
        # the plate over the joint
        p.box((-.3, s * .203 - .02, .62), (.3, s * .203 + .02, .9), "Steel", 0)
        for x in (-.2, .2):
            for z in (.69, .83): p.bolt((x, s * .223, z), .03, "Steel", .03, way=s)
    # the lane's side: a cable tray under the cap, on brackets, and a box where the stands plug in
    run(p, [(-.27, .97), (-.27, 1.07), (-.185, 1.07), (-.185, .97)], -3, 3, "Dark", ends=False)
    for x in (-2.4, -1.2, 1.2, 2.4): p.box((x - .045, -.285, .94), (x + .045, -.18, 1.1), "Steel", 0)
    p.box((1.35, -.3, .5), (1.75, -.19, .86), "Navy", .02); p.box((1.4, -.312, .72), (1.7, -.295, .82), "Steel", 0)
    for x in (1.47, 1.63): p.lathe([(0, 0), (.045, 0), (.045, -.035), (.03, -.045), (0, -.045)], "Yellow", 10, (x, -.3, .61))
    p.tube([(1.55, -.24, .84), (1.55, -.24, 1.0)], .022, "Dark", 8)
    return p


def cap():
    """the painted coping, half red and half white; also laid on the race tracks' own barrier"""
    p = Part("Cap"); prof = mirror([(-.295, 0), (-.295, .085), (-.265, .12), (-.12, .13)]); g = .012
    core = mirror([(-.27, .01), (-.27, .075), (-.1, .11)])
    run(p, core, -1.5, 1.5, "Dark", .75, False)
    run(p, prof, -1.5 + g, -g, "Red", .75); run(p, prof, g, 1.5 - g, "White", .75)
    return p


def kerb():
    """1.1 m across from the line at y 0, a block of each colour; low enough to be driven over"""
    p = Part("Kerb"); prof = [(0, -.05), (0, .004), (.22, .036), (.5, .046), (.84, .046), (1.1, .004), (1.1, -.05)]; g = .012
    run(p, [(.01, -.05), (.02, .0), (.22, .024), (.84, .034), (1.09, .0), (1.09, -.05)], -1.5, 1.5, "Dark", .5, False)
    run(p, prof, -1.5 + g, -g, "Red", .5); run(p, prof, g, 1.5 - g, "White", .5)
    return p


def drain():
    """a channel with its iron grating, flush but for a finger's width"""
    p = Part("Drain")
    run(p, [(-.2, -.05), (-.2, .004), (.2, .004), (.2, -.05)], -1.5, 1.5, "Dark", .5, False)
    for s in (-1, 1): run(p, [(s * .25, -.05), (s * .25, .006), (s * .235, .016), (s * .175, .016), (s * .175, -.05)], -1.5, 1.5, "Concrete", .5, False)
    for k in range(3):
        x0 = -1.5 + k
        for s in (-1, 1): p.box((x0 + .012, s * .15 - .02, 0), (x0 + .988, s * .15 + .02, .014), "Steel", 0)
        bars(p, [((x0 + .03 + i * .08, -.14), (x0 + .066 + i * .08, .14), 0, .013) for i in range(12)], "Steel")
    return p


def lip():
    """before a garage: a steel ramp up to its floor (5 cm, its back at y 0), ribbed, yellow at both edges"""
    p = Part("Lip"); top = lambda y: .052 * (y + .6) / .6 + .004
    run(p, [(-.6, -.05), (-.6, top(-.6)), (0, top(0)), (.03, top(0)), (.03, -.05)], -1.5, 1.5, "Dark", 1.5, False)
    for a, b, paint in ((-.57, -.47, "Yellow"), (-.1, .02, "Yellow")):
        run(p, [(a, top(a) - .01), (a + .008, top(a) + .006), (b - .008, top(min(b, 0)) + .006), (b, top(min(b, 0)) - .01)], -1.5, 1.5, paint, 1.5, False)
    for i in range(3):
        y = -.4 + i * .1
        run(p, [(y - .025, top(y) - .012), (y - .012, top(y) + .008), (y + .012, top(y) + .008), (y + .025, top(y) - .008)], -1.5, 1.5, "Steel", 1.5, False)
    for x in (-1.35, -.45, .45, 1.35):
        for y in (-.52, -.04): p.lathe([(0, 0), (.022, 0), (.016, .008), (0, .01)], "Steel", 8, (x, y, top(y) + .005), "z")
    return p


def board():
    """told before the lane opens; its word is written by the game on the front, 4.4 x 2 m about z 4.1"""
    p = Part("Board")
    for s in (-1, 1):
        x = s * 1.5
        p.box((x - .42, -.38, -.3), (x + .42, .5, .34), "Concrete", .05)
        p.box((x - .3, -.24, .33), (x + .3, .36, .37), "Steel", .01)
        for a in (-.22, .22):
            for b in (-.16, .28): p.bolt((x + a, b, .37), .032, "Steel", .05, "z", 1)
        p.box((x - .13, -.07, .36), (x + .13, .19, 5.0), "Navy", .025)
        p.beam((x, .15, 1.5), (x, .95, .1), .13, .13, "Navy", .02, (1, 0, 0)); p.box((x - .28, .72, -.3), (x + .28, 1.2, .14), "Concrete", .04)
    p.box((-2.2, -.17, 3.1), (2.2, -.06, 5.1), "Navy", .03)
    for lo, hi in (((-2.3, -.24, 3.0), (2.3, -.04, 3.12)), ((-2.3, -.24, 5.08), (2.3, -.04, 5.2)), ((-2.3, -.24, 3.0), (-2.18, -.04, 5.2)), ((2.18, -.24, 3.0), (2.3, -.04, 5.2))):
        p.box(lo, hi, "White", .025)
    for z in (3.5, 4.7): p.box((-2.1, -.07, z - .06), (2.1, .0, z + .06), "Steel", .01)
    # the chequered strip under the panel
    for r in range(2):
        for k in range(22): p.box((-2.2 + k * .2, -.16, 2.58 + r * .2), (-2.0 + k * .2, -.08, 2.78 + r * .2), "White" if (k + r) % 2 else "Dark", 0)
    p.box((-2.24, -.1, 2.54), (2.24, -.05, 3.02), "Steel", .01)
    return p


NAMES = ["Wall", "Cap", "Kerb", "Drain", "Lip", "Board", "TyreBay", "TyreBayState", "TyreBayWheel"]
for f in (wall, cap, kerb, drain, lip, board, *tyre_bay.PARTS): f().done()
for n in NAMES:
    o = bpy.data.objects[n]; me = o.data; me.calc_loop_triangles(); xs = [v.co.x for v in me.vertices]
    print("PIECE", n, "tris", len(me.loop_triangles), "mats", len(me.materials), "x %.3f..%.3f" % (min(xs), max(xs)))
kit.export(NAMES, OUT)
