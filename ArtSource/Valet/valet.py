"""Blind valet's roof car park, the hotel under it and the town round it -> Assets/_Game/Art/Valet/Valet.fbx.

  blender -b --factory-startup -P valet.py

Measures are ValetMode's: the origin on the middle of the deck, the asphalt at 0, three double rows of bays along x. The mode keeps plain
boxes as colliders and lays these on them. Along the edge a piece runs down +y with the outside on -x; what stands on the rim looks along -y.
No words: signs are blank panels, the game writes them.
"""
import sys, os, math, random, bpy, bmesh
from mathutils import noise
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.join(HERE, "..", "_lib"))
import shape_kit as kit
from shape_kit import Part, V, M, arc, bend, skin, flat, drawn, UP

OUT = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "_Game", "Art", "Valet", "Valet.fbx"))
kit.setup("VL_", {
    "Asphalt": ((.06, .07, .09), 0, .8), "FieldBlue": ((.05, .1, .24), 0, .8), "FieldPink": ((.2, .06, .16), 0, .8), "FieldOrange": ((.22, .11, .06), 0, .8),
    "Blue": ((.02, .14, .85), 0, .4), "Pink": ((.78, .05, .3), 0, .4), "Orange": ((.95, .22, .02), 0, .4), "White": ((.85, .85, .82), 0, .5),
    "Yellow": ((.9, .52, .02), 0, .5), "Dark": ((.02, .022, .03), 0, .7), "Concrete": ((.55, .53, .48), 0, .8), "Cream": ((.8, .73, .6), 0, .7),
    "Slab1": ((.6, .56, .47), 0, .7), "Slab2": ((.53, .49, .41), 0, .7), "Brand": ((.03, .1, .5), 0, .5), "Steel": ((.45, .47, .5), .4, .4), "Brass": ((.75, .45, .12), .5, .3),
    "Glass": ((.03, .07, .16), 0, .15), "Timber": ((.42, .2, .08), 0, .6), "Soil": ((.08, .04, .02), 0, .9), "Leaf1": ((.05, .27, .04), 0, .8), "Leaf2": ((.1, .38, .05), 0, .8),
    "Cypress": ((.02, .13, .04), 0, .8), "Red": ((.62, .03, .03), 0, .5), "Lens": ((.9, .88, .78), 0, .3),
    "Sand": ((.8, .68, .48), 0, .8), "Clay": ((.62, .2, .1), 0, .8), "Sky": ((.2, .33, .52), 0, .6), "Roof": ((.15, .17, .2), 0, .9)})
HALF, ROW, DEPTH, BAY, N = 38, 28.8, 6, 3.2, 18
INNER, OUTER = 39.1, 47
ROWS, LINES, CORE = (-22, 0, 22), (-33, -11, 11, 33), 10


def strip(p, items, z, paint):
    """painted marks: middle x, y, size across, size along, yaw in degrees (clockwise from +y)"""
    out = []
    for x, y, w, l, yaw in items:
        a = math.radians(yaw); f, r = V((math.sin(a), math.cos(a), 0)), V((math.cos(a), -math.sin(a), 0)); c = V((x, y, z))
        out.append(([c - r * w / 2 - f * l / 2, c + r * w / 2 - f * l / 2, c + r * w / 2 + f * l / 2, c - r * w / 2 + f * l / 2], paint, UP))
    skin(p, out)


def deck():
    p = Part("Deck"); e = HALF + 2
    flat(p, [(-e, e, -e, e)], 0, "Asphalt"); p.box((-e, -e, -1), (e, e, -.02), "Concrete", 0)
    marks, heads = [], []
    def arrow(x, y, dx, dy):
        yaw = math.degrees(math.atan2(dx, dy)); marks.append((x - dx * .5, y - dy * .5, .34, 2.2, yaw)); s = V((dy, -dx, 0)); c = V((x, y, .02)); d = V((dx, dy, 0))
        heads.append(([c + d * 1.55, c + d * .5 + s * .62, c + d * .5 - s * .62], "White", UP))
    for z in LINES:
        cross = 0 if abs(z) < 20 else math.copysign(CORE, z)
        marks += [(x, z, 2, .15, 0) for x in range(-28, 29, 4) if abs(x - cross) > 2.6]; s = math.copysign(1, z)
        for x in (-18, 18): arrow(x - 1, z + s * 1.6, 1, 0); arrow(x + 1, z - s * 1.6, -1, 0)
    for s in (-1, 1):
        x = s * 34.6; marks += [(x, z, .15, 2, 0) for z in range(-28, 29, 4)]
        for z in (-11, 11): arrow(x + s * 1.6, z + s, 0, -s); arrow(x - s * 1.6, z - s, 0, s)
        marks += [(0, s * (DEPTH + .5 + 1.05 * k), 2.6, .52, 0) for k in range(9)]; marks += [(s * CORE, s * (28.5 + 1.05 * k), 2.6, .52, 0) for k in range(9)]
    strip(p, marks, .02, "White"); skin(p, heads)
    for sx in (-1, 1):                                           # the frame a booth stands in, corner on
        for sy in (-1, 1):
            for d in (-2.1, 2.1):
                q = math.sqrt(.5); strip(p, [(sx * 34.5 + d * q, sy * 34.5 + d * q, 4.5, .3, 45), (sx * 34.5 + d * q, sy * 34.5 - d * q, 3.9, .3, 135)], .016, "Yellow")
    for z in (-15.45, 15.45):                                    # a slotted drain along the rows' mouths
        p.box((-ROW, z - .16, -.05), (ROW, z + .16, .012), "Steel", 0); strip(p, [(-ROW + .4 + .8 * k, z, .5, .1, 0) for k in range(72)], .016, "Dark")
    return p


def row(name, field, paint):
    """one double row: the coloured field, the lines, wheel stops, the kerbed islands at its ends"""
    p = Part(name); e, d = ROW + .3, DEPTH + .2; r = .9
    pts = [V((sx * (e - r) + r * math.cos(math.radians(a)), sy * (d - r) + r * math.sin(math.radians(a)), .008)) for sx, sy, a0 in ((1, 1, 0), (-1, 1, 90), (-1, -1, 180), (1, -1, 270)) for a in range(a0, a0 + 91, 18)]
    skin(p, [(pts, field, UP)])
    strip(p, [((k - N / 2) * BAY, s * 3.07, .14, DEPTH - .14, 0) for k in range(N + 1) for s in (-1, 1)], .02, "White")
    strip(p, [(0, 0, 2 * ROW, .26, 0)], .022, paint)
    for k in range(N):
        for s in (-1, 1):
            x, y = (k - (N - 1) / 2) * BAY, s * .5
            for a, b, c in ((-.9, -.62, "Concrete"), (-.62, -.42, "Yellow"), (-.42, .42, "Concrete"), (.42, .62, "Yellow"), (.62, .9, "Concrete")):
                bm = bmesh.new()
                f = [[bm.verts.new((x + q, y + u, z)) for u, z in ((-.14, 0), (-.13, .1), (-.07, .15), (.07, .15), (.13, .1), (.14, 0))] for q in (a, b)]
                for i in range(5): bm.faces.new((f[0][i], f[0][i + 1], f[1][i + 1], f[1][i]))
                bm.faces.new(f[0]); bm.faces.new(f[1]); p.take(bm, c)
    for s in (-1, 1):
        x = s * (ROW + 1.4); w, l, r = 1.2, 6, 1.1
        def ring(k, z): return [V((x + sx * (w - r) + (r - k) * math.cos(math.radians(a)), sy * (l - r) + (r - k) * math.sin(math.radians(a)), z)) for sx, sy, a0 in ((1, 1, 0), (-1, 1, 90), (-1, -1, 180), (1, -1, 270)) for a in range(a0, a0 + 91, 15)]
        R = [ring(0, 0), ring(0, .11), ring(.05, .16), ring(.3, .16)]; m = len(R[0])
        skin(p, [([a[i], a[(i + 1) % m], b[(i + 1) % m], b[i]], "Yellow", (0, V((x, a[i].y * .9, -.3)))) for a, b in zip(R, R[1:]) for i in range(m)], 40)
        skin(p, [(ring(.3, .16), "Dark", UP)])
        q = []                                                   # slanted bars inside the rim
        for k in range(-5, 6):
            y0 = k * 1.0; q.append(([V((x - .84, y0 - .6, .168)), V((x + .84, y0 + .1, .168)), V((x + .84, y0 + .55, .168)), V((x - .84, y0 - .15, .168))], "Yellow", UP))
        skin(p, q)
    return p


def pillar(name, paint):
    """a lamp column between the bays, .8 m square and 4 m high as its collider"""
    p = Part(name); p.box((-.36, -.36, 0), (.36, .36, 3.7), "Concrete", .05)
    p.box((-.4, -.4, 0), (.4, .4, .3), "Dark", .04); p.box((-.4, -.4, .32), (.4, .4, .62), "Yellow", .04); p.box((-.4, -.4, .64), (.4, .4, .94), "Dark", .04)
    p.box((-.39, -.39, 1.03), (.39, .39, 1.28), "White", .03); p.box((-.4, -.4, 1.42), (.4, .4, 3.35), paint, .06, seg=3)
    p.box((-.3, -.3, 3.68), (.3, .3, 3.8), "Lens", .02); p.box((-.62, -.62, 3.78), (.62, .62, 4), paint, .09, seg=3)
    return p


def edge():
    """four metres of the wall round the deck, a metre thick and 1.2 m high: outside on -x"""
    p = Part("Edge"); w = .5
    drawn(p, [(-w, 0), (w, 0), (w, .28), (w - .14, .42), (w - .2, 1.04), (-w + .2, 1.04), (-w + .1, .3), (-w, .2)], .02, 3.98, "Concrete", 25)
    p.box((-.34, 0, 1.02), (.34, 4, 1.2), "Yellow", .05)
    p.box((-.3, -.04, 0), (.3, .04, 1.02), "Dark", 0)
    for y in (1, 3): p.box((w - .16, y - .3, .56), (w - .1, y + .3, .74), "White", .015)
    for y in (.5, 3.5): p.bolt((0, y, 1.2), .07, "Steel", .05, "z", 1)
    return p


def paving(p, x0, x1, y0, y1, z, seed):
    rnd = random.Random(seed); n, m = round((x1 - x0) / .98), round((y1 - y0) / 1.0); a, b = (x1 - x0) / n, (y1 - y0) / m; by = {"Slab1": [], "Slab2": []}
    for i in range(n):
        for j in range(m): by[rnd.choice(("Slab1", "Slab1", "Slab2"))].append((x0 + i * a + .02, x0 + (i + 1) * a - .02, y0 + j * b + .02, y0 + (j + 1) * b - .02))
    for k, rects in by.items(): flat(p, rects, z, k)
    p.box((x0, y0, -.05), (x1, y1, z - .012), "Roof", 0)


def rim():
    """six metres of the walk round the deck and the parapet at its outer edge"""
    p = Part("Rim"); w = OUTER - INNER; paving(p, -w + .7, 0, 0, 6, .15, 2)
    p.box((-w, 0, -.05), (-w + .7, 6, 1.22), "Cream", 0); p.box((-w - .1, 0, 1.2), (-w + .8, 6, 1.4), "Brand", .05)
    for y in (0, 3): p.box((-w + .66, y + .14, .3), (-w + .76, y + 2.86, 1.05), "Cream", .04)
    p.box((-w + .7, 0, .1), (-w + .82, 6, .26), "Concrete", 0)
    return p


def corner():
    """the corner of the walk: x and y from 0 out to the parapets"""
    p = Part("Corner"); w = OUTER - INNER; paving(p, 0, w - .7, 0, w - .7, .15, 5)
    for a, b in (((w - .7, 0), (w, w)), ((0, w - .7), (w - .7, w))): p.box((*a, -.05), (*b, 1.22), "Cream", 0)
    p.box((w - .8, 0, 1.2), (w + .1, w + .1, 1.4), "Brand", .05); p.box((0, w - .8, 1.2), (w - .8, w + .1, 1.4), "Brand", .05)
    c = 3.6; tub(p, c, c, 4.6, 4.6)
    for x, y, h, r in ((.5, .5, 7.4, 1.15), (-1.3, 1.1, 4.6, .8), (1.2, -1.3, 4, .72)): cypress(p, c + x, c + y, .85, h, r)
    for k, (x, y) in enumerate(((-1.4, -1.4), (-.2, -1.6), (-1.6, -.1))): bush(p, c + x, c + y, .95, .62, k)
    return p


def tub(p, x, y, w, l):
    p.box((x - w / 2, y - l / 2, .1), (x + w / 2, y + l / 2, .92), "Concrete", .1, seg=3); p.box((x - w / 2 + .08, y - l / 2 + .08, .12), (x + w / 2 - .08, y + l / 2 - .08, .2), "Dark", 0)
    p.box((x - w / 2 + .18, y - l / 2 + .18, .9), (x + w / 2 - .18, y + l / 2 - .18, .95), "Soil", 0)


def bush(p, x, y, z, r, seed, paint=None):
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=3, radius=1)
    for v in bm.verts:
        d = v.co.normalized(); s = r * (1 + .2 * noise.noise(d * 2.1 + V((seed * 7.3, 0, 0))) + .13 * noise.noise(d * 5 + V((0, seed * 3.1, 0))))
        v.co = V((x + d.x * s * 1.15, y + d.y * s, z + max(d.z, -.35) * s * .95 + r * .3))
    p.take(bm, paint or ("Leaf1" if seed % 2 else "Leaf2"), angle=24)


def cypress(p, x, y, z, h, r):
    p.lathe([(0, z - .1), (.16, z - .1), (.13, z + .8), (0, z + .8)], "Timber", 8, (x, y, 0), "z")
    bm = bmesh.new(); prof = [(0, .02), (.62, .05), (.92, .16), (1, .3), (.9, .5), (.7, .68), (.44, .84), (.2, .95), (0, 1)]; n = 16; rows = []
    for a, t in prof:
        rows.append([bm.verts.new((x + math.cos(k * 2 * math.pi / n + t * 1.5) * a * r * (1 + .16 * (k % 2) + .1 * noise.noise((k, t * 9, x))), y + math.sin(k * 2 * math.pi / n + t * 1.5) * a * r * (1 + .16 * (k % 2) + .1 * noise.noise((k, t * 9, x))), z + .45 + t * (h - .45))) for k in range(n)])
    for a, b in zip(rows, rows[1:]):
        for k in range(n): bm.faces.new((a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]))
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4); p.take(bm, "Cypress", angle=22)


def planter(name, seed):
    p = Part(name); tub(p, 0, 0, 6, 1.6)
    rnd = random.Random(seed)
    for k in range(5): bush(p, -2.3 + k * 1.15, rnd.uniform(-.12, .12), .95, rnd.uniform(.5, .7), seed + k)
    return p


def bench():
    p = Part("Bench")
    for x in (-.8, .8): p.box((x - .09, -.3, .15), (x + .09, .3, .58), "Dark", .03)
    for y in (-.24, -.08, .08, .24): p.box((-1.15, y - .065, .57), (1.15, y + .065, .65), "Timber", .02)
    for z in (.85, 1.03): p.box((-1.15, .28, z - .07), (1.15, .35, z + .07), "Timber", .02)
    for x in (-.8, .8): p.box((x - .05, .34, .5), (x + .05, .42, 1.12), "Dark", .02)
    return p


def lift():
    """the lift and stair house, 6 x 5.2 x 5.6 m: steel doors under a canopy, a tall stair window, the blank blue sign (x 1.3, z 4, 2.4 m square)"""
    p = Part("LiftHouse"); w, d, h, z = 3, 2.6, 5.6, .15
    p.box((-w, -d, z), (w, d, z + h), "Cream", .06); p.box((-w - .06, -d - .06, z), (w + .06, d + .06, z + .4), "Concrete", .04)
    p.box((-w - .12, -d - .12, z + h - .45), (w + .12, d + .12, z + h + .1), "Brand", .07)
    p.box((-w + .3, -d + .3, z + h), (w - .3, d - .3, z + h + .14), "Roof", 0)
    p.box((-1.9, -.8, z + h + .1), (-.1, .9, z + h + 1), "Steel", .08); p.lathe([(0, z + h + 1), (.55, z + h + 1), (.55, z + h + 1.14), (.45, z + h + 1.2), (0, z + h + 1.2)], "Dark", 20, (-1, 0, 0), "z")
    for k in range(5): p.box((-1.75 + k * .36, -.86, z + h + .25), (-1.6 + k * .36, -.79, z + h + .85), "Dark", 0)
    p.box((.6, .4, z + h + .1), (2, 1.6, z + h + .7), "Steel", .06)
    f = -d
    p.box((-2.55, f - .1, z), (-.45, f + .1, z + 2.72), "Steel", .04); p.box((-2.35, f - .13, z + .04), (-.65, f + .1, z + 2.5), "Dark", 0)
    for a, b in ((-2.32, -1.515), (-1.485, -.68)): p.box((a, f - .16, z + .05), (b, f, z + 2.46), "Steel", .02)
    p.box((-.32, f - .08, z + 1.1), (-.12, f, z + 1.5), "Dark", .02); p.lathe([(0, 0), (.05, 0), (.05, -.04), (0, -.04)], "Yellow", 10, (-.22, f - .08, z + 1.38)); p.lathe([(0, 0), (.05, 0), (.05, -.04), (0, -.04)], "White", 10, (-.22, f - .08, z + 1.22))
    p.box((-2.75, f - 1.35, z + 2.85), (-.25, f, z + 3.05), "Brand", .05)
    for x in (-2.55, -.45): p.beam((x, f - 1.2, z + 3), (x, f, z + 3.75), .06, .06, "Steel", 0, (1, 0, 0))
    p.box((-2.2, f - .06, z + 3.75), (-.8, f + .1, z + 4.75), "Glass", .02)
    p.box((.06, f - .14, z + 2.61), (2.54, f, z + 5.09), "White", .06); p.box((.14, f - .17, z + 2.69), (2.46, f, z + 5.01), "Brand", .04)
    p.box((.5, f - .5, z + .3), (2.3, f - .05, z + .42), "Timber", .03)
    for x in (.7, 2.1): p.box((x - .05, f - .45, z), (x + .05, f - .1, z + .32), "Dark", 0)
    for s in (-1, 1):
        p.box((min(s * w, s * (w + .05)), -1.1, z + 1.2), (max(s * w, s * (w + .05)), 1.1, z + 4.6), "Glass", 0)
        for zz in (2.0, 2.85, 3.7): p.box((min(s * w, s * (w + .1)), -1.15, z + zz), (max(s * w, s * (w + .1)), 1.15, z + zz + .08), "Cream", 0)
    return p


def valet():
    """the valet's stand: a counter, the board the keys hang on, an umbrella over both"""
    p = Part("ValetStand"); z = .15
    p.box((-.75, -.35, z), (.75, .35, z + 1.05), "Brand", .05); p.box((-.85, -.45, z + 1.03), (.85, .45, z + 1.13), "Timber", .04); p.box((-.78, -.38, z), (.78, .38, z + .1), "Brass", .02)
    for x in (-.45, 0, .45): p.box((x - .19, -.38, z + .22), (x + .19, -.34, z + .92), "Brass", .02); p.box((x - .16, -.4, z + .25), (x + .16, -.36, z + .89), "Brand", .02)
    p.lathe([(0, 0), (.13, 0), (.12, .05), (.06, .11), (0, .12)], "Brass", 16, (.55, -.1, z + 1.13), "z")          # the bell
    p.box((-.6, -.25, z + 1.13), (-.1, .1, z + 1.17), "White", .01)
    p.box((-1, 1.1, z + .5), (1, 1.22, z + 2.1), "Timber", .04); p.box((-.92, 1.06, z + .58), (.92, 1.12, z + 2.02), "Cream", .02)
    for x in (-.85, .85): p.box((x - .06, 1.12, z), (x + .06, 1.26, z + 2), "Timber", .02)
    rnd = random.Random(4)
    for r in range(4):
        for c in range(7):
            x, zz = -.75 + c * .25, z + 1.88 - r * .34; p.box((x - .015, .98, zz), (x + .015, 1.07, zz + .03), "Brass", 0)
            if rnd.random() < .7: p.box((x - .055, .99, zz - .2), (x + .055, 1.03, zz - .02), rnd.choice(("Blue", "Pink", "Orange")), .01)
    u = (0, .55)                                                  # the umbrella, eight cloths, red and white
    p.lathe([(0, z), (.42, z), (.42, z + .1), (.12, z + .18), (0, z + .18)], "Dark", 20, (*u, 0), "z"); p.tube([(*u, z), (*u, z + 3.25)], .07, "White", 12)
    out, R, n = [], 1.85, 16
    prof = [(0, 3.3), (.6, 3.12), (1.25, 2.82), (R, 2.48), (R, 2.28)]
    for k in range(n):
        a, b = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n
        for (r0, h0), (r1, h1) in zip(prof, prof[1:]):
            g = lambda r, h, t: V((u[0] + math.cos(t) * r, u[1] + math.sin(t) * r, z + h)); q = [g(r0, h0, a), g(r1, h1, a), g(r1, h1, b), g(r0, h0, b)]; q = q if r0 else q[:3]
            c = V((math.cos((a + b) / 2), math.sin((a + b) / 2), 1 if r0 != r1 else 0)); paint = "Red" if (k // 2) % 2 else "White"
            out.append((q, paint, c)); out.append(([v - c.normalized() * .02 for v in q], paint, -c))
    skin(p, out, 20); p.lathe([(0, z + 3.28), (.07, z + 3.28), (.09, z + 3.38), (0, z + 3.5)], "Brass", 10, (*u, 0), "z")
    return p


def trolley():
    """a hotel's brass luggage trolley with somebody's cases still on it"""
    p = Part("Trolley"); z = .15
    p.box((-.95, -.5, z + .22), (.95, .5, z + .34), "Brass", .05); p.box((-.88, -.43, z + .33), (.88, .43, z + .37), "Red", .01)
    for x in (-.7, .7):
        for y in (-.38, .38): p.lathe([(0, -.05), (.11, -.05), (.11, .05), (0, .05)], "Dark", 14, (x, y, z + .11), "y")
    for y in (-.42, .42): p.tube(bend([(-.86, y, z + .3), (-.86, y, z + 1.95), (.86, y, z + 1.95), (.86, y, z + .3)], .7, 8), .045, "Brass", 10)
    for x in (-.55, 0, .55): p.tube([(x, -.42, z + 1.95), (x, .42, z + 1.95)], .035, "Brass", 8)
    for x0, x1, y0, y1, h0, h1, c in ((-.75, .1, -.32, .32, .37, .72, "Brand"), (.18, .72, -.3, .3, .37, 1.02, "Red"), (-.65, 0, -.26, .26, .73, 1.02, "Timber")):
        p.box((x0, y0, z + h0), (x1, y1, z + h1), c, .06, seg=3); m = (x0 + x1) / 2
        for f in (.25, .75): p.box((x0 + (x1 - x0) * f - .03, y0 - .012, z + h0 + .02), (x0 + (x1 - x0) * f + .03, y1 + .012, z + h1 + .012), "Cream", 0)
        p.tube(bend([(m - .11, y0 - .01, z + (h0 + h1) / 2), (m - .11, y0 - .07, z + (h0 + h1) / 2), (m + .11, y0 - .07, z + (h0 + h1) / 2), (m + .11, y0 - .01, z + (h0 + h1) / 2)], .04, 3), .018, "Dark", 6)
    return p


def booth():
    """the pay booth, 3 m each way: glazed on every side, a window to pay at, its barrier arm raised"""
    p = Part("Booth"); w = 1.3
    p.box((-1.5, -1.5, 0), (1.5, 1.5, .16), "Yellow", .06); p.box((-w, -w, .14), (w, w, 1.05), "Brand", .06); p.box((-w - .03, -w - .03, .86), (w + .03, w + .03, 1), "White", .03)
    p.box((-w + .1, -w + .1, 1), (w - .1, w - .1, 2.5), "Glass", 0)
    for x in (-1, 1):
        for y in (-1, 1): p.box((x * w - .1 if x > 0 else -w, y * w - .1 if y > 0 else -w, 1), (w if x > 0 else -w + .1, w if y > 0 else -w + .1, 2.55), "White", .02)
        p.box((min(x * w, x * (w - .06)), -.04, 1), (max(x * w, x * (w - .06)), .04, 2.55), "White", 0)
    p.box((-.05, w - .06, 1), (.05, w, 2.55), "White", 0)
    p.box((-.75, -w - .3, .98), (.75, -w + .05, 1.08), "Timber", .03); p.box((-.7, -w, 1.1), (.7, -w + .12, 1.16), "White", 0); p.box((-.7, -w, 2.1), (.7, -w + .12, 2.2), "White", 0)
    p.box((-1.5, -1.5, 2.52), (1.5, 1.5, 2.78), "White", .08, seg=3); p.box((-1.2, -1.2, 2.76), (1.2, 1.2, 2.88), "Brand", .05); p.box((-.4, -.3, 2.86), (.4, .4, 3), "Steel", .04)
    p.box((1.05, -1.48, .14), (1.42, -1.12, 1.15), "Orange", .05); a, b = V((1.23, -1.42, .95)), V((-.55, -1.42, 2.72))
    for k in range(6): p.beam(a.lerp(b, k / 6), a.lerp(b, (k + 1) / 6), .13, .07, "Red" if k % 2 == 0 else "White", 0)
    return p


def lamp():
    """seven metres high, leaning out over the deck (-y) with two broad heads"""
    p = Part("Lamp"); p.box((-.2, -.2, 0), (.2, .2, .7), "Yellow", .05); p.lathe([(0, .6), (.16, .6), (.1, 6.7), (0, 6.7)], "Dark", 14, axis="z")
    p.box((-.14, -.14, 6.5), (.14, .14, 6.95), "Dark", .04)
    for s in (-1, 1):
        p.beam((0, 0, 6.72), (s * .75, -.5, 6.85), .1, .1, "Dark", .02, (0, 0, 1)); t = M.Translation((s * .95, -.72, 6.9)) @ M.Rotation(s * -.95, 4, "Z")
        p.box((-.24, -.5, -.06), (.24, .5, .08), "Dark", .05, t); p.box((-.18, -.42, -.085), (.18, .42, -.05), "Lens", .01, t)
    return p


def face():
    """one side of the hotel under the deck (looks along +y, which here is out): storeys of windows between piers, coarser further down"""
    p = Part("Face"); w, y, H, deep = 47, 0, 3.2, 115
    out = []
    def slab(x0, x1, y0, y1, z0, z1, paint, top=True):
        out.append(([V((x0, y1, z0)), V((x1, y1, z0)), V((x1, y1, z1)), V((x0, y1, z1))], paint, V((0, 1, 0))))
        for a, d in ((x0, -1), (x1, 1)): out.append(([V((a, y0, z0)), V((a, y1, z0)), V((a, y1, z1)), V((a, y0, z1))], paint, V((d, 0, 0))))
        for a, d in ((z0, -1), (z1, 1)): out.append(([V((x0, y0, a)), V((x1, y0, a)), V((x1, y1, a)), V((x0, y1, a))], paint, V((0, 0, d))))
    slab(-w, w, -2, -.75, -deep, 0, "Glass")
    for k in range(int(deep / H)):
        z = -.05 - k * H; slab(-w, w, -.8, 0, z - .95, z, "Cream"); slab(-w, w, -.8, .12, z - 1.05, z - .92, "Concrete")
        if k < 14:
            for i in range(47):
                x = -46 + i * 2
                if i % 6: slab(x - .07, x + .07, -.8, -.35, z - H + .05, z - .95, "Cream")
            for i in range(8):                                    # a balcony here and there, a parasol's worth of colour on it
                x = -41.4 + i * 12 + 6 * (k % 2)
                if x < 42 and k: slab(x - 2, x + 2, -.5, 1.1, z - 1.05, z - .9, "Concrete"); slab(x - 2, x + 2, 1, 1.08, z - .9, z + .05, "Sky")
    for i in range(9): x = -46.4 + i * 11.6; slab(x - .6, x + .6, -.8, .4, -deep, .05, "Slab1")
    slab(-w, w, -.8, .5, -.55, -.02, "Brand"); skin(p, out); return p


def tower(name, w, d, body, trim, kind):
    """a building of the town, its roof at 0 and its foot 175 m under it"""
    p = Part(name); deep, out = 175, []
    def block(x0, x1, y0, y1, z0, z1, paint):
        for a, n in ((x0, -1), (x1, 1)): out.append(([V((a, y0, z0)), V((a, y1, z0)), V((a, y1, z1)), V((a, y0, z1))], paint, V((n, 0, 0))))
        for a, n in ((y0, -1), (y1, 1)): out.append(([V((x0, a, z0)), V((x1, a, z0)), V((x1, a, z1)), V((x0, a, z1))], paint, V((0, n, 0))))
        out.append(([V((x0, y0, z1)), V((x1, y0, z1)), V((x1, y1, z1)), V((x0, y1, z1))], paint, UP))
        if z0 > -deep: out.append(([V((x0, y0, z0)), V((x1, y0, z0)), V((x1, y1, z0)), V((x0, y1, z0))], paint, -UP))
    a, b = w / 2, d / 2; shown = 95                                # below that only the walls: haze and other roofs hide it
    def core(a, b, z): block(-a, a, -b, b, -deep, z, "Glass")
    def cap(a, b, z):
        block(-a - .3, a + .3, -b - .3, b + .3, z - 1.2, z + .5, trim); block(-a + .4, a - .4, -b + .4, b - .4, z + .4, z + .55, "Roof")
        block(-a * .35, a * .25, -b * .5, b * .1, z, z + 3.2, body); block(a * .35, a * .7, b * .1, b * .55, z, z + 2, "Steel"); block(-a * .7, -a * .45, b * .3, b * .7, z, z + 1.6, "Steel")
    def corners(a, b, i, o, z0, z1):
        for sx in (-1, 1):
            for sy in (-1, 1): block(min(sx * (a - i), sx * (a + o)), max(sx * (a - i), sx * (a + o)), min(sy * (b - i), sy * (b + o)), max(sy * (b - i), sy * (b + o)), z0, z1, body)
    if kind == "bands":
        core(a, b, 0); z = -1.2
        while z > -shown: block(-a - .25, a + .25, -b - .25, b + .25, z - 3.9, z - 2.1, body); z -= 3.9
        for sx in (-1, 1):
            for sy in (-1, 1): block(sx * a - .9, sx * a + .9, sy * b - .9, sy * b + .9, -deep, -.6, body)
        cap(a, b, 0)
    elif kind == "piers":
        core(a, b, 0); n, m = max(3, round(w / 3)), max(3, round(d / 3))
        corners(a, b, .35, .45, -deep, -.6)
        for i in range(1, n): x = -a + i * w / n; block(x - .35, x + .35, -b - .45, b + .45, -deep, -.6, body)
        for i in range(1, m): y = -b + i * d / m; block(-a - .45, a + .45, y - .35, y + .35, -deep, -.6, body)
        z = -1.2
        while z > -shown: block(-a - .15, a + .15, -b - .15, b + .15, z - 4, z - 3, trim); z -= 4
        cap(a, b, 0)
    elif kind == "flats":
        block(-a, a, -b, b, -deep, 0, body); z = -1.4; n = max(2, round(w / 6)); m = max(2, round(d / 6))
        while z > -shown:
            for i in range(n):
                x = -a + (i + .5) * w / n
                for s in (-1, 1): block(x - 1.6, x + 1.6, min(s * b, s * (b + .08)), max(s * b, s * (b + .08)), z - 2.4, z - .3, "Glass"); block(x - 2, x + 2, min(s * b, s * (b + 1.3)), max(s * b, s * (b + 1.3)), z - 2.75, z - 1.75, trim)
            for i in range(m):
                y = -b + (i + .5) * d / m
                for s in (-1, 1): block(min(s * a, s * (a + .08)), max(s * a, s * (a + .08)), y - 1.1, y + 1.1, z - 2.2, z - .5, "Glass")
            z -= 3.5
        cap(a, b, 0)
    else:                                                         # the landmark, stepped back twice to a blue crown
        for k, (a, b, z) in enumerate(((17, 17, -54), (12, 12, -24), (7, 7, 0))):
            low = -deep if k == 0 else (-54, -24)[k - 1]; block(-a, a, -b, b, low, z, "Glass"); n = round(a * 2 / 3.4)
            corners(a, a, .4, .5, low, z)
            for i in range(1, n):
                x = -a + i * 2 * a / n; block(x - .4, x + .4, -a - .5, a + .5, low, z, body); block(-a - .5, a + .5, x - .4, x + .4, low, z, body)
            zz = z
            while zz > max(low, -110): block(-a - .2, a + .2, -a - .2, a + .2, zz - 4, zz - 3.1, body); zz -= 4
            block(-a - .7, a + .7, -a - .7, a + .7, z - .8, z + .6, trim)
        for k in range(4): r = 5.4 - k * 1.3; block(-r, r, -r, r, .5 + k * 2.4, 2.9 + k * 2.4, "Brand" if k % 2 == 0 else "White")
        block(-.5, .5, -.5, .5, 10, 19, "White")
    skin(p, out); return p


parts = [deck(), row("RowBlue", "FieldBlue", "Blue"), row("RowPink", "FieldPink", "Pink"), row("RowOrange", "FieldOrange", "Orange"),
         pillar("PillarBlue", "Blue"), pillar("PillarPink", "Pink"), pillar("PillarOrange", "Orange"), edge(), rim(), corner(), planter("PlanterA", 1), planter("PlanterB", 8), bench(),
         lift(), valet(), trolley(), booth(), lamp(), face(), tower("TowerSand", 22, 18, "Sand", "Cream", "bands"), tower("TowerClay", 18, 18, "Clay", "Cream", "flats"), tower("TowerSky", 24, 16, "Sky", "White", "piers"),
         tower("TowerCream", 26, 17, "Cream", "Sand", "flats"), tower("TowerWhite", 19, 19, "White", "Sky", "bands"), tower("Landmark", 34, 34, "Cream", "Brand", "steps")]
names = []
for p in parts:
    o = p.done(); names.append(o.name); me = o.data; me.calc_loop_triangles()
    print("PIECE", o.name, "tris", len(me.loop_triangles), "mats", len(me.materials), "size %.2f %.2f %.2f" % tuple(o.dimensions))
os.makedirs(os.path.dirname(OUT), exist_ok=True); kit.export(names, OUT)
