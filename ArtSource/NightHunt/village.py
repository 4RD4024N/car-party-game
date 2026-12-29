"""Night hunt's cursed village -> Assets/_Game/Art/NightHunt/Village.fbx.

  blender -b --factory-startup -P village.py

Measures are NightHuntMode's: the mode keeps plain boxes as colliders and lays these on them, so nothing sticks out of its box at a car's height.
A stretch of wall runs along +y from 0, its foot at 0 and its thickness across x; everything else stands on the middle of its box, front to +y.
"""
import sys, os, math, random, bpy, bmesh
from mathutils import noise
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.join(HERE, "..", "_lib"))
import shape_kit as kit, masonry
from shape_kit import Part, V, M, skin, UP
from masonry import split, courses

OUT = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "_Game", "Art", "NightHunt", "Village.fbx"))
kit.setup("NH_", {
    "Stone1": ((.3, .29, .27), 0, .8), "Stone2": ((.24, .23, .22), 0, .8), "Joint": ((.07, .07, .075), 0, .9), "Trim": ((.45, .43, .38), 0, .7), "Plaster": ((.5, .46, .37), 0, .8),
    "Slate1": ((.1, .12, .17), 0, .6), "Slate2": ((.075, .09, .13), 0, .6), "Timber1": ((.22, .13, .075), 0, .7), "Timber2": ((.17, .1, .055), 0, .7), "Char": ((.05, .045, .045), 0, .9),
    "Brick": ((.27, .11, .075), 0, .8), "Straw1": ((.55, .4, .12), 0, .8), "Straw2": ((.45, .31, .08), 0, .8), "Iron": ((.07, .085, .1), .3, .5), "Rust": ((.3, .11, .04), 0, .7),
    "Bark1": ((.16, .11, .08), 0, .9), "Bark2": ((.12, .085, .065), 0, .9), "Sawn": ((.6, .4, .2), 0, .7), "Leaf1": ((.05, .11, .05), 0, .8), "Leaf2": ((.08, .15, .05), 0, .8),
    "Earth": ((.12, .08, .05), 0, .9), "Dark": ((.02, .02, .025), 0, .9), "Glass": ((.7, .4, .1), 0, .3), "Lamp": ((.9, .85, .4), 0, .3), "Cloth": ((.18, .2, .12), 0, .8), "Red": ((.35, .05, .04), 0, .7),
    "Steel": ((.45, .47, .5), .4, .4), "Paint": ((.12, .25, .3), 0, .5)}, ("Glass", "Lamp"))
rng = masonry.rng = random.Random(6661)
X, Y = V((1, 0, 0)), V((0, 1, 0)); STONE = ["Stone1", "Stone1", "Stone2"]; TIMBER = ["Timber1", "Timber1", "Timber2"]
def stones(*a, **k): masonry.stones(*a, light=True, **k)


def pick(c): return rng.choice(c)


def faces(p, o, u, n, w, rows, size=1.6, paints=STONE, deep=.06):
    """a face of laid stone w long from o along u, looking along n"""
    f = []; stones(f, o, u, UP, n, courses(0, w, rows, size), paints, "Joint", deep, .035); skin(p, f)


def rows(z0, z1, each, wild=.12):
    n = max(1, round((z1 - z0) / each)); return list(zip(*(lambda s: (s[:-1], s[1:]))(split(z0, z1, (z1 - z0) / n, wild))))


def boards(p, o, u, n, w, h, each=.42, thick=.09, paints=TIMBER, gone=0, wild=.05):
    """planks lying one over another on a face"""
    k = max(1, round(h / each)); s = h / k
    for i in range(k):
        if rng.random() < gone: continue
        a, b = rng.uniform(0, wild), w - rng.uniform(0, wild); c = o + u * ((a + b) / 2) + UP * (i * s + s / 2) - n * (thick / 2 + rng.uniform(0, .025))
        t = rng.uniform(-.008, .008); d = (u + UP * t).normalized(); p.beam(c - d * (b - a) / 2, c + d * (b - a) / 2, s - .035, thick, pick(paints), 0, n)


def post(p, x, y, z0, z1, w, paint="Timber2", bevel=.03): p.box((x - w / 2, y - w / 2, z0), (x + w / 2, y + w / 2, z1), paint, bevel, seg=1)


def arch(w, z0, z1, n=6):
    """a pointed arch's outline from its left foot over the top to its right one: across, up"""
    h = w * .5; spring = max(z0 + .1, z1 - w * .85); r = [(-h, z0)]
    for i in range(n + 1): t = i / n; r.append((-h * math.cos(t * math.pi / 2) ** .8 if i < n else 0, spring + (z1 - spring) * math.sin(t * math.pi / 2) ** .85))
    return r + [(-x, z) for x, z in r[-2::-1]]


def window(p, o, u, n, w, h, w1, z0, z1, wall, trim="Trim", pane="Glass", deep=.22):
    """a wall's face from o (w along u, h up) with a pointed window let into it"""
    a = arch(w1, z0, z1); mid = w / 2; P = lambda x, z, k=0: o + u * (mid + x) + UP * z - n * k; f = []
    rim = [(x * (1 + .5 / w1), z0 - .22 if i in (0, len(a) - 1) else z + (.22 if abs(x) < .01 else .16)) for i, (x, z) in enumerate(a)]
    # out to the face's edge: straight left and right of it, and up
    f += [([P(-mid, 0), P(mid, 0), P(mid, z0 - .22), P(-mid, z0 - .22)], wall, n)]
    top = len(a) // 2
    for s in (range(0, top), range(top, len(a) - 1)):
        for i in s:
            (x0, y0), (x1, y1) = rim[i], rim[i + 1]; e = -mid if i < top else mid; f.append(([P(e, y0), P(x0, y0), P(x1, y1), P(e, y1)], wall, n))
    f.append(([P(-mid, rim[top][1]), P(mid, rim[top][1]), P(mid, h), P(-mid, h)], wall, n))
    m = len(a)
    for i in range(m):
        j = (i + 1) % m; q, r, s, t = P(*rim[i], -.07), P(*rim[j], -.07), P(*a[j], -.07), P(*a[i], -.07)
        c = P(0, (z0 + z1) / 2, 0); f.append(([q, r, s, t], trim, n)); f.append(([q, r, P(*rim[j]), P(*rim[i])], trim, (0, c))); f.append(([t, s, P(*a[j], deep), P(*a[i], deep)], trim, (c - (t + s) / 2).normalized()))
    f.append(([P(x, z, deep) for x, z in a], pane, n)); skin(p, f)
    p.beam(P(0, z0, deep - .05), P(0, z1 - .1, deep - .05), .11, .08, "Iron", 0, n)
    for z in (z0 + (z1 - z0) * .3, z0 + (z1 - z0) * .58): p.beam(P(-w1 / 2, z, deep - .05), P(w1 / 2, z, deep - .05), .09, .08, "Iron", 0, n)


def slates(p, foot, along, up, w, h, each=.75, wide=1.3, paints=("Slate1", "Slate1", "Slate2"), gone=0, thick=.1):
    """a roof's side: rows of slates, each row over the one under it; foot: its lower corner"""
    n = along.cross(up).normalized(); n = n if n.z > 0 else -n; k = round(h / each); s = h / k; f = []
    for i in range(k):
        x = split(0, w, wide, .15)
        for a, b in zip(x, x[1:]):
            if rng.random() < gone: continue
            t = rng.uniform(.0, .04); lo, hi = i * s - .12 + rng.uniform(-.04, .04), (i + 1) * s
            q = [foot + along * (a + .02) + up * lo + n * (thick + t), foot + along * (b - .02) + up * lo + n * (thick + t), foot + along * (b - .02) + up * hi + n * .02, foot + along * (a + .02) + up * hi + n * .02]; paint = pick(paints)
            f.append((q, paint, n)); f.append(([q[0], q[1], q[1] - n * thick, q[0] - n * thick], paint, -up))
    skin(p, f)


# ---- walls

def wall():
    p = Part("Wall"); L = 10
    faces(p, V((.52, 1.2, 0)), Y, X, L - 1.2, rows(0, 4.55, 1.1), 2.2)   # only its inside is ever seen
    p.box((-.6, 1.15, 4.5), (.6, L + .02, 4.8), "Trim", 0); p.box((-.6, 0, 0), (.6, 1.25, 5), "Stone2", .08, seg=1); p.box((-.6, -.05, 5), (.6, 1.3, 5.3), "Trim", .06, seg=1)
    p.lathe([(.3, 5.3), (.28, 5.45), (.45, 5.75), (.36, 6.08), (0, 6.25)], "Trim", 8, (0, .62, 0), "z"); return p


def chapel_wall():
    p = Part("ChapelWall"); L, h = 7.5, 8
    for s in (-1, 1):
        window(p, V((s * .36, .5, 0)), Y, X * s, L - 1, h, 2.1, 2.3, 6.6, "Plaster"); f = []
        for y, z, w, t in ((.55, 1.25, 1.1, .5), (.6, 5.6, .9, .45), (5.7, 3.6, 1.2, .5), (6.0, 3.05, .95, .5), (.55, 6.1, 1.3, .5), (5.4, 6.9, 1.4, .45)):
            f += [([V((s * .39, y, z)), V((s * .39, y + w, z)), V((s * .39, y + w, z + t)), V((s * .39, y, z + t))], pick(STONE), X * s)]
        skin(p, f); p.box((min(s * .3, s * .46), .4, 0), (max(s * .3, s * .46), L - .4, .9), "Stone2", .05, seg=1)
    for y in (0, L - .5):
        p.box((-.5, y, 0), (.5, y + .5, 5.4), "Stone1", .05, seg=1); p.box((-.43, y, 5.4), (.43, y + .5, h), "Stone1", .05, seg=1)
    p.box((-.46, 0, h - .3), (.46, L, h), "Trim", .04, seg=1); return p


def gable(p, y0, y1, w, h, door, low, look):
    """the wall under a roof's end, with the arch over the doorway below it; both from the walls' top"""
    a = arch(door, low, -.35); pts = [(-w, 0), (-door / 2, 0)] + [(x, z) for x, z in a] + [(door / 2, 0), (w, 0), (0, h)]
    p.plate(pts, y0, y1, "Plaster", 0)
    rim = [(x * 1.13, z + .3 if 0 < i < len(a) - 1 else z) for i, (x, z) in enumerate(a)]
    y = y0 if look < 0 else y1; p.plate(rim + a[::-1], min(y, y + look * .1), max(y, y + look * .1), "Trim", 0)


def chapel_roof():
    p = Part("ChapelRoof"); w, l, h = 12, 16, 8.2; run = V((w, 0, h)).length
    for s in (-1, 1):
        up = V((-s * w, 0, h)).normalized(); foot = V((s * w, -l, -.35)); slates(p, foot, Y, up, 2 * l, run, .95, 1.7, gone=.02)
        skin(p, [([foot, foot + Y * 2 * l, foot + Y * 2 * l + up * run, foot + up * run], "Timber2", V((-s * .1, 0, -1)))])
        p.beam(foot + V((0, 0, .02)), foot + Y * 2 * l + V((0, 0, .02)), .3, .25, "Timber2", 0, X)
        for y in (-l + .12, l - .12): p.beam(V((s * w, y, -.35)), V((0, y, h - .3)), .4, .24, "Timber2", 0, Y)
    p.beam(V((0, -l - .1, h - .18)), V((0, l + .1, h - .18)), .45, .4, "Slate2", .08, X)
    for y in (-9, -3, 3, 9):
        for s in (-1, 1): p.beam(V((s * 11, y, .1)), V((0, y, h - .75)), .36, .34, "Timber1", 0, Y); p.beam(V((s * 5.6, y, 3.6)), V((0, y, 1.4)), .26, .26, "Timber2", 0, Y)
        p.box((-11, y - .18, .0), (11, y + .18, .38), "Timber1", 0); p.box((-.18, y - .17, .3), (.18, y + .17, h - .8), "Timber1", 0)
    gable(p, -15.5, -14.5, 11.3, 7.5, 7, -2.6, -1); gable(p, 14.5, 15.5, 11.3, 7.5, 4, -2.6, 1)
    # the rose over the front door
    p.lathe([(1.75, 0), (1.75, -.14), (2.15, -.14), (2.25, 0)], "Trim", 24, (0, -15.5, 3)); p.lathe([(0, -.05), (1.75, -.05)], "Glass", 24, (0, -15.5, 3))
    for k in range(4): a = math.pi * k / 4; d = V((math.cos(a), 0, math.sin(a))) * 1.75; p.beam(V((0, -15.6, 3)) - d, V((0, -15.6, 3)) + d, .13, .08, "Iron", 0, Y)
    p.lathe([(0, -.2), (.4, -.2), (.4, 0)], "Trim", 12, (0, -15.5, 3)); return p


def steeple():
    p = Part("Steeple")
    for k, (d, u) in enumerate(((X, Y), (-X, -Y), (Y, -X), (-Y, X))):
        o = d * 2.72 - u * 2.4; faces(p, o, u, d, 4.8, rows(.9, 12, 1.2), 2.2); window(p, o + UP * 12.4, u, d, 4.8, 5.0, 2.3, .7, 4.3, "Plaster", pane="Dark", deep=.5)
        for z in range(4): p.beam(o + u * 1.35 + UP * (13.5 + z * .7) - d * .1, o + u * 3.45 + UP * (13.5 + z * .7) - d * .1, .1, .5, "Timber2", 0, (d + UP * .8).normalized())
    for sx in (-1, 1):
        for sy in (-1, 1): x, y = sx * 2.6, sy * 2.6; p.box((x - .4, y - .4, 0), (x + .4, y + .4, 17.4), "Stone1", .06, seg=1); p.lathe([(.42, 18), (.3, 18.3), (.34, 18.5), (0, 19.9)], "Slate1", 4, (x, y, 0), "z", angle=10)
    for z, t, w in ((0, .95, 2.95), (6, .3, 2.92), (12.05, .4, 2.98), (17.35, .3, 2.98), (17.6, .42, 3)): p.box((-w, -w, z), (w, w, z + t), "Trim" if z else "Stone2", .06, seg=1)
    p.lathe([(3.0, 18), (2.7, 18.35), (1.3, 22.4), (.3, 26.2), (0, 27)], "Slate1", 8, (0, 0, 0), "z", angle=10)
    p.box((-.11, -.11, 26.4), (.11, .11, 29), "Iron", 0); p.box((-.7, -.1, 27.8), (.7, .1, 28.05), "Iron", 0); return p


def altar():
    p = Part("Altar"); p.box((-2.3, -.8, .16), (2.3, .8, .98), "Stone1", .05); p.box((-2.5, -1, 0), (2.5, 1, .18), "Stone2", .05); p.box((-2.5, -1, .96), (2.5, 1, 1.2), "Trim", .05)
    for x in (-1.45, 0, 1.45): p.box((x - .55, -.86, .3), (x + .55, .86, .84), "Stone2", .04)
    p.box((-.7, -1.01, .55), (.7, 1.01, 1.215), "Red", .01, seg=1)
    for x in (-1.9, 1.9): p.lathe([(0, 1.2), (.16, 1.2), (.09, 1.3), (.09, 1.62), (0, 1.68)], "Trim", 8, (x, 0, 0), "z")
    return p


def pew():
    p = Part("Pew")
    for x in (-2.92, 0, 2.92): p.plate([(-.55, 0), (.5, 0), (.5, .5), (-.3, .52), (-.42, 1), (-.58, 1)], -.07, .07, "Timber2", .015); p.obs[-1].data.transform(M.Translation((x, 0, 0)) @ M.Rotation(math.pi / 2, 4, "Z"))
    p.box((-3, -.32, .43), (3, .48, .53), "Timber1", .02, seg=1); p.beam((-3, -.46, .78), (3, -.46, .78), .36, .08, "Timber1", .015, (0, 1, .2)); return p


# ---- the graveyard

def graves():
    r = lambda w, top, n=8: [(-w, .2)] + [(-w * math.cos(math.pi * i / n), top - w * .85 + w * .85 * math.sin(math.pi * i / n)) for i in range(n + 1)] + [(w, .2)]
    for k, pts in enumerate((r(.38, 1.4), [(-.4, .2), (-.4, 1.05), (-.22, 1.08), (-.16, 1.4), (.16, 1.4), (.22, 1.08), (.4, 1.05), (.4, .2)], [(-.42, .2), (-.42, 1.2), (-.1, 1.3), (.08, 1.02), (.42, .86), (.42, .2)])):
        p = Part(f"Grave{k}"); p.plate(pts, -.11, .11, "Stone1" if k else "Trim", .035); p.box((-.5, -.17, -.25), (.5, .17, .24), "Stone2", .04, seg=1)
        for s in (-1, 1):
            if k < 2: p.box((-.24, min(s * .1, s * .135), .5), (.24, max(s * .1, s * .135), .56), "Joint", 0); p.box((-.24, min(s * .1, s * .135), .68), (.24, max(s * .1, s * .135), .74), "Joint", 0)
        p.done()
    p = Part("Cross"); p.box((-.14, -.115, -.3), (.14, .115, 2.2), "Trim", .03, seg=1); p.box((-.6, -.105, 1.4), (.6, .105, 1.68), "Trim", .03, seg=1)
    p.lathe([(.33, -.08), (.46, -.08), (.46, .08), (.33, .08), (.33, -.08)], "Stone1", 16, (0, 0, 1.54)); p.box((-.32, -.125, -.3), (.32, .125, .22), "Stone2", .03, seg=1); p.done()


def gravehole():
    p = Part("GraveHole"); bm = bmesh.new(); n = 20; ring = []
    for i in range(n):
        a = 2 * math.pi * i / n; c, s = math.cos(a), math.sin(a); e = (abs(c) ** 4 + abs(s) ** 4) ** -.25; j = 1 + .1 * noise.noise(V((c * 2, s * 2, 4)))
        side = .34 if c > .2 else .12
        ring.append([bm.verts.new((c * e * u * j, s * e * v * j, z)) for u, v, z in ((1, 1.75, -.02), (.86, 1.55, side + .1 * noise.noise(V((c * 3, s * 3, 1)))), (.66, 1.32, side * .8), (.58, 1.22, .03))])
    for i in range(n):
        a, b = ring[i], ring[(i + 1) % n]
        for k in range(3): bm.faces.new((a[k], b[k], b[k + 1], a[k + 1]))
    p.take(bm, "Earth", angle=40); p.obs[-1].data.update()
    p.lathe([(0, .035), (1, .035)], "Dark", 16, (0, 0, 0), "z"); p.obs[-1].data.transform(M.Diagonal((.62, 1.26, 1, 1)))
    p.beam((.72, .5, .1), (.98, .75, 1.5), .07, .07, "Timber1", 0); p.beam((.66, .44, -.05), (.75, .52, .35), .3, .05, "Iron", .01); return p


def crypt():
    p = Part("Crypt")
    for d, u, w, o in ((X, Y, 7, 4.6), (-X, -Y, 7, 4.6), (-Y, X, 9.2, 3.5)): faces(p, d * o - u * w / 2, u, d, w, rows(.4, 3.9, .88), 1.8)
    faces(p, V((4.6, 3.5, 0)), -X, Y, 3.2, rows(.4, 3.9, .88), 1.6); faces(p, V((-1.4, 3.5, 0)), -X, Y, 3.2, rows(.4, 3.9, .88), 1.6)
    p.box((-5, -4, 0), (5, 4, .4), "Stone2", .05, seg=1)
    for sx in (-1, 1):
        for sy in (-1, 1): p.box((sx * 4.55 - .4, sy * 3.5 - .4, .4), (sx * 4.55 + .4, sy * 3.5 + .4, 3.9), "Trim", .05, seg=1)
        p.lathe([(.42, .4), (.42, .6), (.3, .7), (.26, 3.3), (.4, 3.45), (.4, 3.7)], "Trim", 12, (sx * 1.75, 3.6, 0), "z")
    p.box((-1.4, 3.2, .4), (1.4, 3.4, 3.2), "Dark", 0)
    for x in (-.68, .68): p.box((x - .6, 3.35, .45), (x + .6, 3.47, 3.1), "Iron", .03, seg=1); [p.box((x - .5, 3.45, z), (x + .5, 3.52, z + .14), "Rust", 0) for z in (.8, 1.7, 2.6)]
    p.box((-1.45, 3.1, 3.2), (1.45, 3.75, 3.7), "Trim", .04, seg=1); p.box((-5, -4, 3.7), (5, 4, 4.1), "Trim", .07, seg=1)
    p.plate([(-4.7, 4.1), (4.7, 4.1), (0, 5.75)], -3.6, 3.7, "Stone1", 0)
    for s in (-1, 1): slates(p, V((s * 5, -4, 4.05)), Y, V((-s * 5, 0, 1.85)).normalized(), 8, V((5, 0, 1.85)).length, .9, 1.6)
    p.lathe([(0, 0), (.42, 0), (.42, .06), (0, .06)], "Joint", 16, (0, 3.7, 4.75)); return p


def bigcrypt():
    p = Part("BigCrypt"); R = rows(.5, 6, 1.1)
    for s in (-1, 1): faces(p, V((s * 5.92, -7, 0)), Y, X * s, 14, R, 2.2); faces(p, V((s * 5, -6, 0)), Y, -X * s, 12, R, 2.2); faces(p, V((min(s * 2.5, s * 6), 6.9, 0)), X, Y, 3.5, R, 1.8); p.box((min(s * 2.5, s * 2.6), 6, 0), (max(s * 2.5, s * 2.6), 6.95, 6), "Trim", 0); faces(p, V((min(s * 2.5, s * 5), 6.05, 0)), X, -Y, 2.5, R, 1.4)
    faces(p, V((-6, -6.92, 0)), X, -Y, 12, R, 2.2); faces(p, V((-5, -6, 0)), X, Y, 10, R, 2.2)
    for s in (-1, 1):
        a, b = sorted((s * 5.85, s * 6)); p.box((a, -7, 0), (b, 7, .5), "Stone2", 0); a, b = sorted((s * 2.6, s * 3.5)); p.box((a, 6.6, 0), (b, 7, 6), "Trim", .05, seg=1); p.box((a - .1, 6.5, 0), (b + .1, 7.0, .6), "Stone2", .04, seg=1)
        a, b = sorted((s * 5.1, s * 6)); p.box((a, 6.6, 0), (b, 7, 6), "Trim", .05, seg=1)
    p.box((-6, -7, 6), (6, 7, 6.6), "Trim", .08, seg=1); p.box((-5.8, -6.8, 6.55), (5.8, 6.8, 7), "Stone1", .06, seg=1); p.plate([(-5.9, 7), (5.9, 7), (0, 9.4)], 5.8, 6.9, "Stone1", .05); p.plate([(-4.2, 7.25), (4.2, 7.25), (0, 8.9)], 6.88, 6.95, "Stone2", 0)
    for s in (-1, 1): p.beam((s * 6.1, 6.4, 7.05), (0, 6.4, 9.55), .3, 1.4, "Trim", .04, Y)
    p.lathe([(0, 0), (.62, 0), (.62, .12), (0, .12)], "Trim", 16, (0, 6.95, 7.95)); p.lathe([(0, .12), (.4, .12), (.4, .16), (0, .16)], "Joint", 16, (0, 6.95, 7.95)); return p


def culvert():
    p = Part("Culvert"); a = [(1.9 * math.cos(math.radians(t)), 2.1 + 1.9 * math.sin(math.radians(t))) for t in range(0, 181, 15)]
    kit.drawn(p, [(-2.42, 0), (-2.42, 4.5), (2.42, 4.5), (2.42, 0), (1.9, 0)] + a + [(-1.9, 0)], -5.9, 5.9, "Stone2", 30)
    for s in (-1, 1): faces(p, V((s * 2.5, -6, 0)), Y, X * s, 12, rows(0, 4.6, 1.15), 2.2)
    f = []; stones(f, V((-2.5, -6, 4.6)), X, Y, UP, courses(0, 5, [(k * 1.5, k * 1.5 + 1.5) for k in range(8)], 1.6), STONE, "Joint", .06, .035); skin(p, f)
    for y in (-6, 5.6):
        for k in range(9):                                       # the ring of stones round its mouths
            t0, t1 = math.radians(k * 20 + 1), math.radians(k * 20 + 19); q = lambda r, t: (r * math.cos(t), 2.1 + r * math.sin(t)); p.plate([q(1.9, t0), q(2.42, t0), q(2.42, t1), q(1.9, t1)], y, y + .4, pick(["Trim", "Stone1"]), .03)
        for s in (-1, 1): a_, b_ = sorted((s * 1.9, s * 2.45)); p.box((a_, y, 0), (b_, y + .4, 2.08), "Trim", .03, seg=1)
    return p


def fence():
    p = Part("Fence"); L = 4; p.box((-.15, 0, 0), (.15, .4, 1.12), "Stone1", .03, seg=1); p.box((-.17, -.03, 1.1), (.17, .43, 1.22), "Trim", .03, seg=1)
    for z in (.22, .9): p.box((-.045, .38, z), (.045, L + .02, z + .09), "Iron", 0)
    for k in range(10):
        y = .62 + k * .355; t = rng.uniform(-.05, .05) if k != 6 else .3; h = rng.uniform(1.08, 1.2)
        p.beam((0, y - t * .3, .06), (0, y + t, h - .14), .07, .07, "Iron", 0, X); p.lathe([(.075, h - .16), (0, h + .04)], "Rust" if k % 4 == 1 else "Iron", 4, (0, y + t, 0), "z", angle=10)
    return p


def paling():
    p = Part("Paling"); post(p, 0, .12, 0, 1.2, .22); post(p, 0, 2.1, 0, 1.15, .22)
    for z in (.35, .85): p.beam((.05, 0, z + rng.uniform(-.05, .05)), (.05, 4, z + rng.uniform(-.05, .05)), .2, .08, "Timber1", 0, X)
    for k in range(9):
        if k == 5: continue
        y = .4 + k * .42; t = rng.uniform(-.04, .04); p.beam((-.06, y, .05), (-.06, y + t, rng.uniform(.95, 1.18)), .3, .07, pick(TIMBER), 0, X)
    return p


# ---- timber houses

def shed():
    p = Part("Shed"); w, d, h = 7, 8, 3.6
    for s in (-1, 1): boards(p, V((s * 3.68, -4, .05)), Y, X * s, 8, h - .1, gone=.04); boards(p, V((s * 3.32, -4, .05)), Y, -X * s, 8, h - .1, .6)
    boards(p, V((-3.5, 4.18, .05)), X, Y, 7, h - .1, gone=.04); boards(p, V((-3.5, 3.82, .05)), X, -Y, 7, h - .1, .6)
    for s in (-1, 1):
        for y in (-3.9, 0, 3.95): post(p, s * 3.5, y, 0, h, .38)
    for y in (-3.9, 0, 3.95):
        p.box((-3.7, y - .13, h - .05), (3.7, y + .13, h + .22), "Timber2", 0)
        for s in (-1, 1): p.beam((s * 4, y, h + .1), (0, y, h + 1.5), .22, .2, "Timber2", 0, Y)
    for s in (-1, 1): slates(p, V((s * 4.2, -4.4, h + .12)), Y, V((-s * 4.2, 0, 1.62)).normalized(), 8.8, V((4.2, 0, 1.62)).length, .8, 1.2, ("Timber1", "Timber2", "Rust"), .05); skin(p, [([V((s * 4.2, -4.4, h + .1)), V((s * 4.2, 4.4, h + .1)), V((0, 4.4, h + 1.7)), V((0, -4.4, h + 1.7))], "Timber2", -UP)])
    p.plate([(-3.7, h + .2), (3.7, h + .2), (0, h + 1.55)], 3.86, 4.1, "Timber1", 0); p.beam((0, -4.45, h + 1.72), (0, 4.45, h + 1.72), .4, .16, "Timber2", 0, X); return p


def barn():
    p = Part("Barn"); w, l, h = 7, 10, 6; red = ["Red", "Red", "Timber1"]
    for s in (-1, 1): boards(p, V((s * 7.23, -10, .7)), Y, X * s, 20, h - .7, .55, paints=red, gone=.03); boards(p, V((s * 6.77, -10, .7)), Y, -X * s, 20, h - .7, .9); p.box((s * 7 - .25, -10.2, 0), (s * 7 + .25, 10.2, .7), "Stone1", .05, seg=1)
    for e in (-1, 1):
        for s in (-1, 1):
            a = 3 if s > 0 else -7; boards(p, V((a, e * 10.23, .7)), X, Y * e, 4, h - .7, .55, paints=red, gone=.04); boards(p, V((a, e * 9.77, .7)), X, -Y * e, 4, h - .7, .9); p.box((a, e * 10 - .24, 0), (a + 4, e * 10 + .24, .7), "Stone1", .05, seg=1)
            post(p, s * 3.05, e * 10, 0, h, .46, "Trim"); post(p, s * 6.98, e * 10, 0, h, .5, "Trim"); p.beam((s * 3.3, e * 10.27, .9), (s * 6.8, e * 10.27, 5.7), .24, .06, "Trim", 0, Y)
        n = 7
        for i in range(n):                                       # boards of the end, up to the ridge, a hay door in the middle
            z = h + i * .72; b = 7.2 * (1 - (i * .72) / 5.3) - .15
            if b > .3: [p.box((x0, e * 10 - .12, z), (x1, e * 10 + .12, z + .69), pick(red), 0) for x0, x1 in (((-b, -1), (1, b)) if 1 <= i <= 3 and b > 1.3 else ((-b, b),))]
        p.box((-1.15, e * 10 - .16, h + .6), (1.15, e * 10 + .16, h + .82), "Trim", 0); p.box((-1.15, e * 10 - .16, h + 2.8), (1.15, e * 10 + .16, h + 3), "Trim", 0); [post(p, x, e * 10, h + .6, h + 3, .24, "Trim") for x in (-1.08, 1.08)]
    for y in (-9.6, -4.8, 0, 4.8, 9.6):
        for s in (-1, 1): p.beam((s * 7.3, y, h - .1), (0, y, h + 5), .3, .26, "Timber2", 0, Y)
        p.box((-7, y - .14, h - .1), (7, y + .14, h + .22), "Timber1", 0); p.box((-.14, y - .13, h), (.14, y + .13, h + 4.8), "Timber2", 0)
    for s in (-1, 1): up = V((-s * 7.7, 0, 5.4)); foot = V((s * 7.7, -10.6, h - .15)); slates(p, foot, Y, up.normalized(), 21.2, up.length, .95, 1.7, gone=.06); skin(p, [([foot, foot + Y * 21.2, foot + Y * 21.2 + up, foot + up], "Timber2", V((0, 0, -1)))])
    p.beam((0, -10.7, h + 5.3), (0, 10.7, h + 5.3), .5, .3, "Slate2", .05, X); return p


def ruins():
    """burnt walls three metres long; their ends are as high as the next one's, a hole or a beam between"""
    for name, h in (("Ruin2", 2), ("Ruin3", 3.2), ("Ruin4", 4.5)):
        for k in range(2):
            p = Part(f"{name}{'ab'[k]}"); L, n = 3, 12; tops = [h * (.8 if i in (0, n) else .8 + .2 * noise.noise(V((i * .9, k * 7 + h, 2))) * 1.6 + (.12 if 3 < i < 8 else 0) * (1 if k else -1.6)) for i in range(n + 1)]; tops = [min(h, max(h * .42, t)) for t in tops]; f = []; step = L / n
            for s in (-1, 1):
                z = 0; r = 0
                while z < h - .05:
                    t = min(h, z + .5)
                    for i in range(0, n, 3):
                        a, b = i * step + (r % 2) * step * 1.5, (i + 3) * step + (r % 2) * step * 1.5; b = min(b, L); a = a if i else 0
                        top = min(tops[round(a / step)], tops[min(n, round(b / step))])
                        if z >= top - .1: continue
                        e = min(t, top + rng.uniform(0, .12)); stones(f, V((s * .38, 0, 0)), Y, UP, X * s, [(a, b, z, min(e, h))], ["Char"] * 5 + ["Stone2", "Brick"], "Joint", .05, .03)
                    z = t; r += 1
            skin(p, f)
            for i in range(0, n, 2): t = min(tops[i:i + 3]); p.box((-.33, i * step, 0 if i in (0, n - 2) else t * .4), (.33, (i + 2) * step, t - .02), "Char", 0)
            if k: post(p, 0, 1.5, 0, h, .3, "Char"); p.beam((0, 1.5, h * .92), (0, 2.6, h * .8), .24, .24, "Char", 0, X)
            p.done()


def ruincorner():
    p = Part("RuinCorner"); mix = ["Char"] * 4 + ["Stone2", "Brick"]; R = rows(0, 4, .55)
    def jag(o, u, n, w, fall):
        f = []
        for k, (c, d) in enumerate(R):
            m = w * min(1, max(.25, 1.25 - k * fall + rng.uniform(-.06, .06))); stones(f, o, u, UP, n, courses(0, m, [(c, d)], .95), mix, "Joint", .06, .03)
        skin(p, f)
    jag(V((-3.5, -3.5, 0)), X, -Y, 7, .0); jag(V((-3.5, -2.7, 0)), X, Y, 7, .0)
    for s in (-1, 1): jag(V((s * 3.5, -3.5, 0)), Y, X * s, 3.4, .14); jag(V((s * 2.7, -3.5, 0)), Y, -X * s, 3.4, .14)
    p.box((-3.42, -3.42, 0), (3.42, -2.78, 3.9), "Char", 0)
    for s in (-1, 1): [p.box((s * 3.1 - .33, -2.8 + i * .75, 0), (s * 3.1 + .33, -2.05 + i * .75, z), "Char", 0) for i, z in enumerate((3.2, 2.1, 1.0))]
    for d, u, o in ((X, Y, .75), (-X, -Y, .75), (Y, -X, .75), (-Y, X, .75)): f = []; stones(f, V((0, -2.75, 0)) + d * o - u * .75, u, UP, d, courses(0, 1.5, rows(0, 6.4, .42), .75), ["Brick", "Brick", "Char"], "Joint", .05, .025); skin(p, f)
    p.box((-.75, -3.5, 6.35), (.75, -2, 6.7), "Stone2", .04, seg=1); p.box((-.45, -3.2, 6.7), (.45, -2.3, 7), "Brick", .03, seg=1)
    p.box((-.5, -2.02, 0), (.5, -1.98, 1.1), "Dark", 0); p.box((-.75, -2.05, 1.1), (.75, -1.94, 1.35), "Stone2", .02, seg=1); return p


# ---- the farm

def straw(p, lo, hi, along):
    """a bound bale: soft edges and two strings round it"""
    p.box(lo, hi, pick(["Straw1", "Straw1", "Straw2"]), .1, seg=1); (a, b, c), (d, e, f) = lo, hi; g = .012
    for t in (.28, .72):
        if along == "y": y = b + (e - b) * t; p.box((a - g, y - .035, c - g), (d + g, y + .035, f + g), "Timber2", .1, seg=1)
        else: x = a + (d - a) * t; p.box((x - .035, b - g, c - g), (x + .035, e + g, f + g), "Timber2", .1, seg=1)


def haywall():
    p = Part("HayWall")
    for x0, x1, z, y0 in ((-1.49, -.01, 0, 0), (.01, 1.49, 0, 0), (-1.47, -.02, 1, -.0), (.0, 1.46, 1, 0), (-1.42, .02, 2, 0), (.05, 1.44, 2, 0)): j = rng.uniform(-.03, .03); straw(p, (x0 + j * .4, y0 + .03, z + .01), (x1 + j * .4, y0 + 2.47, z + .99), "y")
    return p


def hay():
    p = Part("Hay"); prof = [(0, -1.42), (.78, -1.44), (.93, -1.36), (.99, -1.2), (.99, 1.2), (.93, 1.36), (.78, 1.44), (0, 1.42)]
    p.lathe(prof, "Straw1", 20, (0, 0, .96), "x"); [p.lathe([(r, x), (r, x + .05), (0, x + .05)], "Straw2", 20, (0, 0, .96), "x") for r, x in ((.6, 1.42), (.34, 1.45))]; [p.lathe([(r, x - .05), (0, x - .05)][::-1] + [(r, x)], "Straw2", 20, (0, 0, .96), "x") for r, x in ((.6, -1.42), (.34, -1.45))]
    for x in (-.8, 0, .8): p.lathe([(.98, x - .04), (1.005, x - .04), (1.005, x + .04), (.98, x + .04)], "Timber2", 20, (0, 0, .96), "x")
    return p


def scarecrow():
    p = Part("Scarecrow"); p.beam((0, 0, -.1), (0, .02, 2.3), .13, .13, "Timber1", .01); p.beam((-.8, .02, 1.86), (.8, -.02, 1.92), .1, .1, "Timber1", .01)
    p.lathe([(0, .85), (.42, .8), (.36, 1.3), (.3, 1.75), (.22, 1.98), (0, 2.02)], "Cloth", 9, (0, 0, 0), "z", angle=20); p.obs[-1].data.transform(M.Diagonal((1, .62, 1, 1)))
    for s in (-1, 1): p.tube([(s * .2, 0, 1.84), (s * .5, 0, 1.87), (s * .72, 0, 1.84)], .13, "Cloth", 7); [p.beam((s * .7, 0, 1.86), (s * (.9 + .02 * k), .05 * k - .05, 1.74 + k * .07), .035, .035, "Straw1", 0) for k in range(4)]
    p.lathe([(0, 2.0), (.16, 2.02), (.23, 2.18), (.21, 2.36), (.1, 2.46), (0, 2.48)], "Straw2", 10, (0, 0, 0), "z"); p.lathe([(0, 2.4), (.42, 2.36), (.42, 2.4), (.2, 2.46), (.15, 2.72), (0, 2.8)], "Timber2", 10, (0, 0, 0), "z", angle=25)
    for x in (-.085, .085): p.box((x - .035, .17, 2.24), (x + .035, .235, 2.31), "Dark", 0)
    p.box((-.09, .18, 2.12), (.09, .228, 2.15), "Dark", 0); return p


# ---- what grows

def limb(p, a, d, r, l, depth, paint, r_):
    pts, n = [V(a)], (4, 3, 1)[depth]; d = V(d).normalized()
    for i in range(n): d = (d + V((r_.uniform(-.28, .28), r_.uniform(-.28, .28), r_.uniform(-.05, .3)))).normalized(); pts.append(pts[-1] + d * l / n)
    bm = bmesh.new(); last = None; sides = 7 if depth == 0 else 3; x = None
    for i, q in enumerate(pts):
        t = (pts[min(i + 1, n)] - pts[max(i - 1, 0)]).normalized(); x = (x - t * x.dot(t)).normalized() if x else t.orthogonal().normalized(); y = t.cross(x); rad = r * (1 - .72 * i / n) * (1.75 if depth == 0 and i == 0 else 1)
        ring = [bm.verts.new(q + (x * math.cos(k) + y * math.sin(k)) * rad * (1 + (.22 * (j % 2) if depth == 0 else 0))) for j, k in enumerate(2 * math.pi * j / sides for j in range(sides))]
        if last: [bm.faces.new((last[j], last[(j + 1) % sides], ring[(j + 1) % sides], ring[j])) for j in range(sides)]
        last = ring
    bm.faces.new(last); p.take(bm, paint, angle=35); return pts, d


def trees():
    """nine and a half metres, bare; the branches start over a car's roof"""
    for k in range(4):
        r = random.Random(41 + k * 7); p = Part(f"Tree{k}"); pts, d = limb(p, (0, 0, -.2), (r.uniform(-.1, .1), r.uniform(-.1, .1), 1), .42, 6.6, 0, "Bark1" if k % 2 else "Bark2", r); paint = "Bark1" if k % 2 else "Bark2"
        for i in range(6 + k % 2):
            a = i * 2.4 + r.uniform(-.4, .4); s = .5 + .5 * i / 6; j = min(3, int(s * 4)); b = pts[j].lerp(pts[j + 1], s * 4 - j) if j < 3 else pts[3].lerp(pts[4], r.uniform(.2, 1)); q, e = limb(p, b, (math.cos(a), math.sin(a), .75), .17, r.uniform(2.2, 3.3), 1, paint, r)
            for m in range(2): limb(p, q[1 + m], e + V((r.uniform(-1, 1), r.uniform(-1, 1), .3)), .07, r.uniform(1, 1.7), 2, paint, r)
        for i in range(4): a = i * 1.57 + r.uniform(-.3, .3); p.tube([(math.cos(a) * .3, math.sin(a) * .3, .45), (math.cos(a) * .62, math.sin(a) * .62, .08), (math.cos(a) * .95, math.sin(a) * .95, -.12)], .13, paint, 3, False)
        p.done()


def bush():
    """a car hides in it: a ring of dark clumps, thorny sticks through them"""
    p = Part("Bush"); r = random.Random(9)
    for x, y, z, s in ((0, 0, .72, .95), (-.9, .3, .5, .75), (.85, .45, .55, .78), (.3, -.95, .5, .74), (-.65, -.8, .42, .62), (.1, 1.0, .45, .66)):
        bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1)
        for v in bm.verts: c = v.co.copy(); j = 1 + .55 * noise.noise(c * 2.2 + V((x * 3, y * 3, 1))) + r.uniform(-.09, .09); v.co = V((x, y, z)) + V((c.x * s, c.y * s, c.z * s * .85)) * j; v.co.z = max(-.05, v.co.z)
        p.take(bm, r.choice(["Leaf1", "Leaf1", "Leaf2"]), angle=22)
    for i in range(12): a = i * .53 + r.uniform(-.1, .1); q = V((math.cos(a), math.sin(a), 0)); p.beam(q * .3 + UP * .3, q * r.uniform(1.3, 1.7) + UP * r.uniform(.7, 1.65), .05, .05, "Bark1", 0, (0, .1, 1))
    return p


def grass():
    p = Part("Grass"); r = random.Random(4); f = []
    for i in range(170):
        a, d = r.uniform(0, 6.28), 3 * math.sqrt(r.random()) * .97; o = V((math.cos(a) * d, math.sin(a) * d, -.03)); h = r.uniform(1.0, 1.8); t = r.uniform(0, 6.28); w = V((math.cos(t), math.sin(t), 0)) * r.uniform(.07, .12); lean = V((-w.y, w.x, 0)).normalized() * r.uniform(.15, .5); m = o + lean * .3 + UP * h * .6; paint = r.choice(["Straw2", "Straw2", "Leaf2"])
        for s in (1, -1): f += [([o - w, o + w, m + w * .7, m - w * .7], paint, lean * -s + UP * .01), ([m - w * .7, m + w * .7, o + lean + UP * h], paint, lean * -s + UP * .01)]
    bm = bmesh.new(); names = sorted({q[1] for q in f}); me = bpy.data.meshes.new("Grass"); [me.materials.append(kit.mat(n)) for n in names]
    for pts, paint, look in f:
        q = bm.faces.new([bm.verts.new(c) for c in pts]); q.normal_update(); q.material_index = names.index(paint)
        if q.normal.dot(look) < 0: q.normal_flip()
    bm.to_mesh(me); bm.free(); ob = bpy.data.objects.new("Grass", me); bpy.context.collection.objects.link(ob); p.obs.append(ob); return p


# ---- the mill and what lies about

def log(p, a, b, r, paint, cut=True):
    """a trunk: bark in ridges, rings on its ends"""
    a, b = V(a), V(b); d = (b - a).normalized(); x = d.orthogonal().normalized(); y = d.cross(x); n = 12; bm = bmesh.new(); t0 = rng.uniform(0, 1)
    ring = [[bm.verts.new(c + (x * math.cos(t0 + 2 * math.pi * k / n) + y * math.sin(t0 + 2 * math.pi * k / n)) * r * (1 if k % 2 else .93)) for k in range(n)] for c in (a, b)]
    for k in range(n): bm.faces.new((ring[0][k], ring[0][(k + 1) % n], ring[1][(k + 1) % n], ring[1][k]))
    p.take(bm, paint, angle=15); f = []
    for c, s in ((a, -1), (b, 1)):
        for rr, col, h in ((.95, "Bark2", 0), (.84, "Sawn", .015), (.5, "Timber1", .02), (.42, "Sawn", .025), (.12, "Timber1", .03)): f.append(([c + d * s * h + (x * math.cos(t0 + 2 * math.pi * k / n) + y * math.sin(t0 + 2 * math.pi * k / n)) * r * rr for k in range(n)], col, d * s))
    skin(p, f)


def logs():
    """stacks of trunks a metre thick and five long: scaled to the pile's own thickness"""
    for name, n in (("Logs2", 2), ("Logs3", 3)):
        p = Part(name)
        for row in range(n):
            for i in range(n - row): x = i - (n - row - 1) / 2; e = ((row * 3 + i * 5) % 4 - 1.5) * .07; log(p, (x, -2.43 + e, .5 + row * .866), (x, 2.43 + e, .5 + row * .866), .49, "Bark1" if (row + i) % 2 == 0 else "Bark2")
        p.done()


def sawshed():
    p = Part("SawShed"); w, l, h = 8, 6, 5.5
    for sx in (-1, 1):
        for sy in (-1, 1):
            x, y = sx * 7.6, sy * 5.6; post(p, x, y, 0, h, .5, "Timber2", .05); p.box((x - .25, y - .25, 0), (x + .25, y + .25, .35), "Stone1", .03, seg=1)
            p.beam((x, y, 4.1), (x - sx * 1.6, y, h), .26, .26, "Timber1", 0, Y); p.beam((x, y, 4.1), (x, y - sy * 1.6, h), .26, .26, "Timber1", 0, X)
    for sy in (-1, 1): p.box((-8.3, sy * 5.6 - .22, h - .05), (8.3, sy * 5.6 + .22, h + .35), "Timber1", 0)
    for x in (-7.6, -2.55, 2.55, 7.6):
        p.box((x - .18, -5.6, h + .05), (x + .18, 5.6, h + .38), "Timber2", 0); p.box((x - .15, -.15, h + .3), (x + .15, .15, h + 3), "Timber2", 0)
        for s in (-1, 1): p.beam((x, s * 6.4, h), (x, 0, h + 3.1), .28, .24, "Timber2", 0, X)
    for s in (-1, 1): up = V((0, -s * 6.8, 3.25)); foot = V((-8.7, s * 6.8, h - .05)); slates(p, foot, X, up.normalized(), 17.4, up.length, .95, 1.8, ("Rust", "Timber1", "Timber2"), .03); skin(p, [([foot, foot + X * 17.4, foot + X * 17.4 + up, foot + up], "Timber2", -UP)])
    p.beam((-8.8, 0, h + 3.25), (8.8, 0, h + 3.25), .45, .22, "Timber2", 0, Y)
    # the bench: the blade stands in a slot in it, the trunk lies on its carriage
    p.box((-3.5, -.9, .74), (3.5, .9, 1), "Sawn", .03, seg=1); [p.box((x - .2, -.8, 0), (x + .2, .8, .76), "Timber2", .03, seg=1) for x in (-3.2, -1, 1, 3.2)]; p.box((.1, -.07, .98), (2.7, .07, 1.012), "Dark", 0)
    teeth = [(q * math.cos(t), 1.15 + q * math.sin(t)) for k in range(26) for q, t in ((1.3, 2 * math.pi * k / 26), (1.14, 2 * math.pi * (k + .25) / 26))]; p.plate([(1.4 + x, z) for x, z in teeth], -.04, .04, "Steel", 0)
    p.lathe([(0, -.12), (.26, -.12), (.26, .12), (0, .12)], "Iron", 12, (1.4, 0, 1.15)); log(p, (-3.5, 0, 1.42), (-.5, 0, 1.42), .4, "Bark1")
    for y in (-.55, .55): p.box((-3.5, y - .05, 1), (3.5, y + .05, 1.07), "Iron", 0)
    p.lathe([(0, .55), (.35, .5), (.9, .2), (1.25, -.02)], "Sawn", 12, (1.4, 1.9, 0), "z", angle=50); p.obs[-1].data.transform(M.Diagonal((1.2, 1, .8, 1))); return p


def planks():
    p = Part("Planks")
    for z in range(3):
        for i in range(3): j = rng.uniform(-.05, .05); p.box((-.5 + i / 3 + .015, -1.45 + j, z * .2 + .04), (-.5 + (i + 1) / 3 - .015, 1.45 + j, z * .2 + .17), pick(["Sawn", "Sawn", "Timber1"]), 0)
        for y in (-1, 1): p.box((-.48, y - .06, z * .2), (.48, y + .06, z * .2 + .045), "Timber2", 0)
    return p


def crate():
    p = Part("Crate"); p.box((-.44, -.44, .06), (.44, .44, .94), "Timber2", 0)
    for sx in (-1, 1):
        for sy in (-1, 1): post(p, sx * .43, sy * .43, 0, 1, .14, "Timber1", .015)
    for d, u in ((X, Y), (-X, Y), (Y, X), (-Y, X)):
        for z in (.09, .91): p.beam(d * .455 - u * .42 + UP * z, d * .455 + u * .42 + UP * z, .16, .07, "Timber1", 0, d)
        p.beam(d * .45 - u * .36 + UP * .14, d * .45 + u * .36 + UP * .86, .13, .05, "Timber1", 0, d)
    for i in range(4): p.box((-.48, -.48 + i * .24 + .01, .93), (.48, -.48 + (i + 1) * .24 - .01, .995), pick(TIMBER), 0)
    return p


def well():
    p = Part("Well"); n = 12; f = []
    for r, (z0, z1) in enumerate(((0, .36), (.36, .72), (.72, 1.02))):
        for k in range(n): a0, a1 = 2 * math.pi * (k + r * .5) / n, 2 * math.pi * (k + 1 + r * .5) / n; q = lambda a, z, R=1.45: V((R * math.sin(a), R * math.cos(a), z)); m = (a0 + a1) / 2; f.append(([q(a0 + .02, z0 + .015), q(a1 - .02, z0 + .015), q(a1 - .02, z1 - .015), q(a0 + .02, z1 - .015)], pick(STONE), q(m, 0)))
    skin(p, f); p.lathe([(1.4, 0), (1.4, 1.0), (1.5, 1.0), (1.5, 1.2), (1.05, 1.2), (1.05, .2)], "Trim", 24, (0, 0, 0), "z", angle=30); p.lathe([(0, .5), (1.1, .5)], "Dark", 24, (0, 0, 0), "z")
    for s in (-1, 1): post(p, s * 1.22, 0, 1.1, 3.1, .2, "Timber1")
    p.lathe([(0, -1.2), (.13, -1.2), (.13, 1.2), (0, 1.2)], "Timber1", 8, (0, 0, 2.2), "x"); p.lathe([(.18, -.3), (.2, .3)], "Straw2", 8, (0, 0, 2.2), "x"); p.beam((.2, 0, 2.1), (.2, 0, 1.55), .05, .05, "Straw2", 0); p.lathe([(0, 1.2), (.17, 1.2), (.22, 1.55), (.17, 1.55)], "Timber2", 10, (.2, 0, 0), "z")
    for s in (-1, 1): up = V((0, -s * 1.35, .85)); foot = V((-1.6, s * 1.35, 2.95)); slates(p, foot, X, up.normalized(), 3.2, up.length, .55, .8, ("Timber1", "Timber2")); skin(p, [([foot, foot + X * 3.2, foot + X * 3.2 + up, foot + up], "Timber2", -UP)])
    return p


def lamp():
    p = Part("Lamp"); p.lathe([(0, 0), (.3, 0), (.3, .18), (.2, .3), (.13, .55), (.1, 1.2), (.1, 4.1), (.17, 4.18), (.1, 4.26), (.1, 4.4), (0, 4.4)], "Iron", 10, (0, 0, 0), "z"); p.lathe([(0, 4.36), (.26, 4.36), (.3, 4.46), (0, 4.46)], "Iron", 6, (0, 0, 0), "z", angle=10)
    p.lathe([(.2, 4.46), (.3, 5.0)], "Lamp", 6, (0, 0, 0), "z", angle=10); p.lathe([(0, 5.38), (.1, 5.3), (.14, 5.2), (.4, 5.04), (.4, 4.98), (0, 4.98)], "Iron", 6, (0, 0, 0), "z", angle=10)
    for k in range(6): a = math.radians(k * 60); p.beam((.21 * math.sin(a), .21 * math.cos(a), 4.46), (.31 * math.sin(a), .31 * math.cos(a), 5.0), .045, .045, "Iron", 0)
    return p


def tarp():
    p = Part("Tarp")
    for x in (-3.3, 3.3):
        for y in (-4.3, 4.3): post(p, x, y, 0, 3.02, .2, "Timber1", .02); p.tube([(x, y, 2.9), (x * 1.12, y * 1.1, 2.1), (x * 1.13, y * 1.11, 1.9)], .03, "Straw2", 4)
    n, m = 12, 14; bm = bmesh.new(); g = []
    for j in range(m + 1):
        row = []
        for i in range(n + 1): u, v = i / n * 2 - 1, j / m * 2 - 1; edge = max(abs(u), abs(v)); z = 3.08 - .5 * (1 - u * u) * (1 - v * v) - (.32 * (.5 + .5 * math.sin(i * 1.9 + j * 2.3)) + .1) * (edge > .99) + .04 * noise.noise(V((u * 3, v * 3, 2))); row.append(bm.verts.new((u * 3.55, v * 4.55, z)))
        g.append(row)
    for j in range(m):
        for i in range(n): bm.faces.new((g[j][i], g[j][i + 1], g[j + 1][i + 1], g[j + 1][i]))
    ret = bmesh.ops.duplicate(bm, geom=bm.faces[:]); under = [e for e in ret["geom"] if isinstance(e, bmesh.types.BMFace)]
    for q in bm.faces: q.normal_update()
    for q in bm.faces:
        if q.normal.z < 0: q.normal_flip()
    bmesh.ops.reverse_faces(bm, faces=under); [setattr(v.co, "z", v.co.z - .03) for v in {v for q in under for v in q.verts}]
    me = bpy.data.meshes.new("t"); bm.to_mesh(me); bm.free(); me.materials.append(kit.mat("Cloth")); ob = bpy.data.objects.new("t", me); bpy.context.collection.objects.link(ob); [setattr(q, "use_smooth", True) for q in me.polygons]; p.obs.append(ob)
    for x, y, w, l in ((-1.2, 1.6, 1.3, 1.1), (1.7, -2, 1, 1.4)): z = 3.1 - .5 * (1 - (x / 3.55) ** 2) * (1 - (y / 4.55) ** 2); p.box((x - w / 2, y - l / 2, z - .02), (x + w / 2, y + l / 2, z + .02), "Straw2", 0)
    return p


def bus():
    p = Part("Bus"); L = 5.45; prof = [(-1.26, .55), (-1.3, .8), (-1.3, 2.55), (-1.16, 2.98), (-.85, 3.18), (.85, 3.18), (1.16, 2.98), (1.3, 2.55), (1.3, .8), (1.26, .55)]
    kit.drawn(p, prof, -L, L, "Paint", 40); f = []
    for s in (-1, 1):
        for k in range(6): y = -4.7 + k * 1.62; f.append(([V((s * 1.308, y, 1.62)), V((s * 1.308, y + 1.36, 1.62)), V((s * 1.308, y + 1.36, 2.52)), V((s * 1.308, y, 2.52))], "Dark", X * s))
        f.append(([V((s * 1.306, -L, 1.2)), V((s * 1.306, L, 1.2)), V((s * 1.306, L, 1.42)), V((s * 1.306, -L, 1.42))], "Trim", X * s))
        for y, z, a, b in ((-3.1, .62, 1.2, .5), (1.9, .7, .9, .42), (4.2, .6, .8, .55)): f.append(([V((s * 1.31, y, z)), V((s * 1.31, y + a, z + .08)), V((s * 1.31, y + a * .8, z + b)), V((s * 1.31, y + .1, z + b * .8))], "Rust", X * s))
    for s in (-1, 1): f.append(([V((-1.05, s * 5.46, 1.55)), V((1.05, s * 5.46, 1.55)), V((1.0, s * 5.46, 2.75)), V((-1.0, s * 5.46, 2.75))], "Dark", Y * s))
    f += [([V((-.8, -2.5, 3.19)), V((.3, -2.2, 3.19)), V((.6, -.6, 3.19)), V((-.6, -.9, 3.19))], "Rust", UP), ([V((-.2, 2.1, 3.19)), V((.8, 2.3, 3.19)), V((.5, 3.8, 3.19)), V((-.5, 3.4, 3.19))], "Rust", UP)]; skin(p, f)
    for s in (-1, 1):
        p.box((-1.3, min(s * 5.3, s * 5.5), .5), (1.3, max(s * 5.3, s * 5.5), .82), "Iron", .05, seg=1)
        for x in (-.95, .95): p.lathe([(0, 0), (.17, 0), (.17, s * .05), (0, s * .05)], "Trim" if s > 0 else "Red", 10, (x, s * 5.45, 1.08))
        for y in (-3.4, 3.4):
            if (s, y) == (1, 3.4): continue
            x = s * 1.02; p.lathe([(0, -.17), (.3, -.17), (.33, -.12), (.52, -.15), (.55, -.08), (.55, .08), (.52, .15), (.33, .12), (.3, .17), (0, .17)], "Dark", 16, (x, y, .52), "x"); p.lathe([(0, s * .16), (.27, s * .16), (.27, s * .19), (0, s * .19)], "Rust", 10, (x, y, .52), "x")
    return p


for made in (wall, chapel_wall, chapel_roof, steeple, altar, pew, gravehole, crypt, bigcrypt, culvert, fence, paling, shed, barn, ruincorner, haywall, hay, scarecrow, bush, grass, sawshed, planks, crate, well, lamp, tarp, bus): made().done()
graves(); ruins(); trees(); logs()
names = [o.name for o in bpy.data.objects if o.type == "MESH"]
for n in names:
    me = bpy.data.objects[n].data; bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4]); bm.to_mesh(me); bm.free()
    me.calc_loop_triangles(); c = [v.co for v in me.vertices]; print("PIECE", n, len(me.loop_triangles), [(round(min(v[i] for v in c), 2), round(max(v[i] for v in c), 2)) for i in range(3)])
kit.export(names, OUT)
