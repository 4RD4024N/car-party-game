# -*- coding: utf-8 -*-
# spleef map "Uzay İstasyonu" (parts for the code-built arena, SpleefMode.Map.SpaceStation.cs): open deck of a station in orbit
# run: blender -b --factory-startup --python ArtSource/Maps/_build/SpleefSpaceStation.py
# out: Assets/_Game/Art/Resources/Party/SpleefStation<Part>.fbx, ArtSource/Maps/SpleefSpaceStation.blend, SpleefSpaceStation_report.json
# dims = (X, Y, Z) in Blender = (Unity x, z, height); None keeps the size a part is built at (the report has it, the C# sizes are copied from there)
# SPLEEF_STATION_RENDER=<png> : also one contact sheet of the parts, each scaled into its own square
import bpy, bmesh, math, os, sys, json, random
from mathutils import Vector, noise

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402
A = F.A

OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "SpleefSpaceStation.blend")
OUT_REPORT = os.path.join(HERE, "SpleefSpaceStation_report.json")

PLATE = ["#8F979F", "#9AA1A9", "#7C828A", "#9AA0A8"]
SEAM = "#2C2E33"
FRAME = "#4A4F57"
RIB = "#3A3C41"
GRIP = "#5A5F66"
BOLT = "#C9CDD2"
WHITE = "#E6E6EA"
HULL = "#C9CDD2"
HULL_D = "#9AA1A9"
GREY = "#8F979F"
GREY_D = "#5A5F66"
DARK = "#33373D"
GOLD = "#D9A441"
GOLD_L = "#E8C547"
GLASS = "#1E2E52"
WARM = "#FFE9A8"
CYAN = "#33F2FF"
HZ_Y = "#F2C230"
HZ_K = "#2B2B2B"
SOLAR = ["#1E2E52", "#1A2E4D", "#16223A", "#24204F"]

# the planet: the cap of a sphere this big that the arena can see (the C# stands it off to one side and below, its limb over the deck's horizon)
EARTH_R = 1766.0
EARTH_CAP = math.radians(34.5)
EARTH_STEP = 24.0
EARTH_STATS = {}
ARM_STATS = {}


def J(seed):
    r = random.Random(seed)
    return lambda a, b: r.uniform(a, b)


def icosphere(sub, r):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=r)
    tris = [[Vector(v.co) for v in f.verts] for f in bm.faces]
    bm.free()
    return tris


# CELL 8 x 8 x 1: four grip plates on a frame, top flat at z = 1
def cell(mb):
    F.b2(mb, -4, 4, -4, 4, 0.26, 0.94, FRAME, top=SEAM, bot=RIB)
    for y in (-2.7, 0.0, 2.7):
        F.b2(mb, -4, 4, y - 0.2, y + 0.2, 0.0, 0.26, RIB, skip=("+z",))
    g = 0.05
    spans = ((-3.94, -g), (g, 3.94))
    for ix, (x0, x1) in enumerate(spans):
        for iy, (y0, y1) in enumerate(spans):
            F.b2(mb, x0, x1, y0, y1, 0.94, 1.0, PLATE[ix * 2 + iy], skip=("-z",))
            along_x = (ix + iy) % 2 == 0
            for k in range(5):
                t = 0.6 + k * (3.89 - 1.2) / 4
                if along_x:
                    F.b2(mb, x0 + 0.6, x1 - 0.6, y0 + t - 0.07, y0 + t + 0.07, 1.0, 1.006, GRIP, skip=("-z",))
                else:
                    F.b2(mb, x0 + t - 0.07, x0 + t + 0.07, y0 + 0.6, y1 - 0.6, 1.0, 1.006, GRIP, skip=("-z",))
            for bx in (x0 + 0.24, x1 - 0.24):
                for by in (y0 + 0.24, y1 - 0.24):
                    mb.face([(bx - 0.09, by - 0.09, 1.004), (bx + 0.09, by - 0.09, 1.004), (bx + 0.09, by + 0.09, 1.004), (bx - 0.09, by + 0.09, 1.004)],
                            BOLT, hint=(0, 0, 1))


# HAZARD 7 x 1 x 0.014: a striped strip laid on a cell
def hazard(mb):
    F.b2(mb, -3.5, 3.5, -0.5, 0.5, 0.0, 0.008, HZ_K, skip=("-z",))
    F.stripes(mb, (0, 0, 0.014), (1, 0, 0), (0, 1, 0), -3.42, 3.42, -0.42, 0.42, 0.5, (HZ_Y, HZ_K), (0, 0, 1))


# LIGHT 3 x 0.5 x 0.06: a deck light bar, lens up
def light(mb):
    F.b2(mb, -1.5, 1.5, -0.25, 0.25, 0.0, 0.045, DARK, skip=("-z",))
    F.b2(mb, -1.34, 1.34, -0.12, 0.12, 0.045, 0.06, CYAN, skip=("-z",))
    for x in (-1.42, 1.42):
        mb.face([(x - 0.04, -0.18, 0.05), (x + 0.04, -0.18, 0.05), (x + 0.04, 0.18, 0.05), (x - 0.04, 0.18, 0.05)], BOLT, hint=(0, 0, 1))


# HATCH 2.6 x 2.6 x 0.03: a flush service hatch
def hatch(mb):
    F.b2(mb, -1.3, 1.3, -1.3, 1.3, 0.0, 0.014, FRAME, skip=("-z",))
    F.b2(mb, -1.1, 1.1, -1.1, 1.1, 0.014, 0.024, "#B6BDC4", skip=("-z",))
    F.b2(mb, -0.4, 0.4, -0.1, 0.1, 0.024, 0.03, DARK, skip=("-z",))
    for sx in (-1, 1):
        for sy in (-1, 1):
            F.bs(mb, sx * 1.28, sx * 0.98, sy * 1.28, sy * 1.14, 0.014, 0.02, HZ_Y, skip=("-z",))


# TRUSS 32 x 4 x 4, along X
def truss(mb):
    L, h, c = 16.0, 2.0 - 0.18, 0.36
    for sy in (-1, 1):
        for sz in (-1, 1):
            F.b2(mb, -L, L, sy * h - c / 2, sy * h + c / 2, sz * h - c / 2, sz * h + c / 2, HULL)
    n = 8
    xs = [-L + 2 * L * k / n for k in range(n + 1)]
    corners = [(h, -h), (h, h), (-h, h), (-h, -h)]
    for x in xs:
        x = min(max(x, -L + 0.13), L - 0.13)
        for f in range(4):
            a, b = corners[f], corners[(f + 1) % 4]
            F.beam(mb, (x, a[0], a[1]), (x, b[0], b[1]), 0.26, GREY)
    for k in range(n):
        for f in range(4):
            a, b = corners[f], corners[(f + 1) % 4]
            if (k + f) % 2:
                a, b = b, a
            F.beam(mb, (xs[k], a[0], a[1]), (xs[k + 1], b[0], b[1]), 0.2, GREY_D)
    F.b2(mb, -6.0, -3.6, -1.1, 1.1, -1.1, 1.1, GOLD, top=GOLD_L)
    F.b2(mb, 7.0, 8.4, -0.8, 0.8, -1.3, 0.2, WHITE, top=HULL)


# MODULE 30 x 12 x 12, along X: a pressurised module, a docking collar at both ends
def module(mb):
    n = 16
    half = [(15.0, 2.4), (14.3, 2.45), (14.25, 3.1), (13.5, 3.15), (12.0, 5.7), (11.4, 5.85)]
    ribs = (-8.9, -4.4, 0.0, 4.4, 8.9)
    st = [(-x, r) for x, r in half]
    for x in ribs:
        st += [(x - 0.32, 5.85), (x - 0.28, 6.0), (x + 0.28, 6.0), (x + 0.32, 5.85)]
    st += [(x, r) for x, r in reversed(half)]

    def col(i, k):
        xm = (st[k][0] + st[k + 1][0]) / 2
        if st[k][1] > 5.95 and st[k + 1][1] > 5.95:
            return GREY
        if abs(xm) > 14.2:
            return DARK
        if abs(xm) > 13.4:
            return GREY
        if abs(xm) > 11.4:
            return HULL_D
        if -4.4 < xm < 0.0:
            return GOLD if i % 2 else GOLD_L
        return WHITE if (i + int((xm + 12.0) // 4.4)) % 2 else HULL

    F.loftX(mb, st, 0.0, 0.0, n, col, cap0=DARK, cap1=DARK)
    a = 5.85 * math.cos(math.pi / n)
    for s in (-1, 1):
        for x, lit in ((-6.65, True), (2.2, False), (6.65, True)):
            F.bs(mb, x - 0.65, x + 0.65, s * (a - 0.05), s * (a + 0.07), -0.65, 0.65, GREY)
            F.bs(mb, x - 0.42, x + 0.42, s * (a + 0.07), s * (a + 0.11), -0.42, 0.42, WARM if lit and s > 0 else GLASS)
    F.b2(mb, -7.6, -5.6, -0.8, 0.8, a - 0.05, 5.98, HULL_D, top=GREY)
    F.b2(mb, 5.4, 7.8, -0.5, 0.5, a - 0.05, 5.9, GOLD, top=GOLD_L)


# NODE 13 x 13 x 13: a hub, a port on every side
def node(mb):
    n = 12
    rot = -math.pi / n
    prof = [(2.6, -6.5), (2.6, -5.6), (4.9, -3.9), (5.9, -1.6), (5.9, 1.6), (4.9, 3.9), (2.6, 5.6), (2.6, 6.5)]
    F.revolve(mb, prof, n, [DARK, HULL_D, WHITE, HULL, WHITE, HULL_D, DARK], rot=rot)
    ring = [(2.6 * math.cos(rot + 2 * math.pi * i / n), 2.6 * math.sin(rot + 2 * math.pi * i / n)) for i in range(n)]
    mb.face([(x, y, 6.5) for x, y in ring], DARK, hint=(0, 0, 1))
    mb.face([(x, y, -6.5) for x, y in ring], DARK, hint=(0, 0, -1))
    F.loftX(mb, [(5.3, 2.6), (6.5, 2.6)], 0.0, 0.0, n, lambda i, k: GREY, cap1=DARK)
    F.loftX(mb, [(-6.5, 2.6), (-5.3, 2.6)], 0.0, 0.0, n, lambda i, k: GREY, cap0=DARK)
    F.cylY(mb, 0.0, 0.0, 5.3, 6.5, 2.6, n, GREY, cap=DARK)
    F.cylY(mb, 0.0, 0.0, -6.5, -5.3, 2.6, n, GREY)


# SOLAR 24 x 60 x 1: an array wing along Y, its root at -Y, cells up
def solar(mb):
    F.b2(mb, -0.45, 0.45, -30, 30, -0.38, 0.38, HULL)
    F.b2(mb, -1.3, 1.3, -30, -28.2, -0.5, 0.5, GREY, top=HULL_D)
    rows = 10
    for r in range(rows):
        y0 = -27.6 + r * 5.72
        y1 = y0 + 5.5
        for s in (-1, 1):
            for c, (xa, xb) in enumerate(((1.0, 6.3), (6.5, 12.0))):
                F.bs(mb, s * xa, s * xb, y0, y1, -0.06, 0.06, GREY, top=SOLAR[(r + c + (s > 0)) % 4], bot=GOLD)
        if r % 2 == 0:
            F.b2(mb, -12, 12, y0 - 0.2, y0 - 0.02, -0.14, 0.14, GREY)
    F.b2(mb, -12, 12, 29.62, 29.8, -0.14, 0.14, GREY)


# ARM: a jointed arm in the YZ plane, its foot on z = 0, reaching towards +Y
def arm(mb):
    by = -10.0
    F.cyl(mb, 0.0, by, 0.0, 1.6, 2.4, 2.0, 10, DARK, top=GREY)
    F.cyl(mb, 0.0, by, 1.6, 3.2, 1.3, 1.3, 10, HULL, top=HULL_D, bottom=False)
    shoulder, elbow, wrist, hand = (0.0, by, 4.0), (0.0, -3.0, 22.0), (0.0, 10.0, 15.0), (0.0, 13.0, 11.5)
    for p, r, w in ((shoulder, 1.15, 1.4), (elbow, 1.0, 1.25), (wrist, 0.85, 1.05)):
        F.loftX(mb, [(-w, r), (w, r)], p[1], p[2], 10, lambda i, k: GREY, cap0=DARK, cap1=DARK)
    F.beam(mb, shoulder, elbow, 1.3, WHITE)
    F.beam(mb, elbow, wrist, 1.1, WHITE)
    F.beam(mb, wrist, hand, 0.9, HULL_D)
    grip = Vector(hand) + (Vector(hand) - Vector(wrist)).normalized() * 1.4
    F.beam(mb, hand, tuple(grip), 1.5, GREY)
    for a, b, w in ((shoulder, elbow, 1.46), (elbow, wrist, 1.26)):
        a, b = Vector(a), Vector(b)
        for t in (0.3, 0.7):
            m = a + (b - a) * t
            d = (b - a).normalized()
            F.beam(mb, tuple(m - d * 0.6), tuple(m + d * 0.6), w, GOLD)


# DISH: a tilted dish on a mast, the mast on the middle of its turntable (it turns about the mast)
def dish(mb):
    F.pprism(mb, F.octagon(0.0, 0.0, 7.0, 8, math.pi / 8), 0.0, 0.6, GREY, top=HULL_D)
    F.cyl(mb, 0.0, 0.0, 0.6, 9.0, 0.9, 0.6, 8, HULL, bottom=False)
    F.b2(mb, -1.0, 1.0, -1.0, 1.0, 9.0, 10.6, DARK)
    tilt = math.radians(35.0)
    v0 = Vector((0.0, 0.0, 11.2))
    a = Vector((0.0, math.sin(tilt), math.cos(tilt)))
    u = Vector((1.0, 0.0, 0.0))
    v = Vector((0.0, math.cos(tilt), -math.sin(tilt)))
    n = 16
    radii = [0.6, 1.8, 3.0, 4.0, 5.0]

    def P(r, i, back=0.0):
        t = 2 * math.pi * i / n
        return v0 + a * (1.5 * (r / 5.0) ** 2 - back) + (u * math.cos(t) + v * math.sin(t)) * r

    F.beam(mb, tuple(v0 - a * 1.0), tuple(v0 - a * 0.05), 1.0, HULL_D)
    for back, hint, cols in ((0.0, a, (WHITE, HULL)), (0.08, -a, (GREY, GREY))):
        mb.face([tuple(P(radii[0], i, back)) for i in range(n)], cols[0], hint=tuple(hint))
        for k in range(len(radii) - 1):
            for i in range(n):
                mb.face([tuple(P(radii[k], i, back)), tuple(P(radii[k], i + 1, back)), tuple(P(radii[k + 1], i + 1, back)), tuple(P(radii[k + 1], i, back))],
                        cols[(i + k) % 2], hint=tuple(hint))
    focus = v0 + a * 3.4
    for i in (1, 6, 11):
        F.beam(mb, tuple(P(5.0, i)), tuple(focus), 0.12, GREY)
    F.beam(mb, tuple(focus - a * 0.7), tuple(focus), 0.55, DARK)


# CAPSULE: a crew capsule on its trunk, nose up
def capsule(mb):
    prof = [(0.0001, -2.6), (1.9, -2.6), (1.9, 0.0), (2.2, 0.35), (2.2, 0.7), (1.0, 3.6), (1.0, 4.1), (0.7, 4.1), (0.0001, 4.1)]
    F.revolve(mb, prof, 12, [DARK, HULL, DARK, HULL_D, WHITE, GREY, GREY, DARK], rot=-math.pi / 12)
    for s in (-1, 1):
        F.bs(mb, s * 1.8, s * 3.4, -0.05, 0.05, -2.3, -0.4, GREY, top=GREY)
        mb.face([(s * 1.85, 0.06, -2.25), (s * 3.35, 0.06, -2.25), (s * 3.35, 0.06, -0.45), (s * 1.85, 0.06, -0.45)], SOLAR[0], hint=(0, 1, 0))
        mb.face([(s * 1.85, -0.06, -2.25), (s * 3.35, -0.06, -2.25), (s * 3.35, -0.06, -0.45), (s * 1.85, -0.06, -0.45)], GOLD, hint=(0, -1, 0))


# EARTH: the planet's cap, its pole (the point nearest the arena) the box's top; clouds a little over it
def earth(mb):
    rim = EARTH_R * math.sin(EARTH_CAP)
    n = int(rim // EARTH_STEP)
    land_at, cloud_at = 0.08, 0.2
    off, off2, off3 = Vector((3.1, 7.7, 1.3)), Vector((11.0, 2.0, 5.0)), Vector((5.0, 9.0, 21.0))

    def on(x, y, r):
        z = math.sqrt(max(0.0, EARTH_R * EARTH_R - x * x - y * y))
        k = r / EARTH_R
        return (x * k, y * k, z * k)

    cells = land = cloudy = 0
    for i in range(-n, n):
        for j in range(-n, n):
            x0, y0 = i * EARTH_STEP, j * EARTH_STEP
            x1, y1 = x0 + EARTH_STEP, y0 + EARTH_STEP
            if max(abs(x0), abs(x1)) ** 2 + max(abs(y0), abs(y1)) ** 2 > rim * rim:
                continue
            d = Vector(on((x0 + x1) / 2, (y0 + y1) / 2, EARTH_R)).normalized()
            h = noise.fractal(d * (EARTH_R / 400.0) + off, 1.0, 2.0, 5)
            m = noise.noise(d * (EARTH_R / 90.0) + off2)
            cells += 1
            if h > land_at:
                land += 1
                if h > 0.45:
                    col = "8d8478" if m > 0.0 else "7d746a"
                elif m > 0.22:
                    col = "e6d3a8" if m > 0.4 else "b5a784"
                else:
                    col = "6ead4d" if m > -0.12 else "3f7a3a"
            elif h > land_at - 0.05:
                col = "58a6b8"
            elif h > land_at - 0.18:
                col = "3380bf"
            else:
                col = "1f47b8" if m > 0.0 else "1a4f8c"
            mb.face([on(x0, y0, EARTH_R), on(x1, y0, EARTH_R), on(x1, y1, EARTH_R), on(x0, y1, EARTH_R)], col, hint=(0, 0, 1))
            if noise.fractal(d * (EARTH_R / 200.0) + off3, 1.0, 2.0, 4) > cloud_at:
                cloudy += 1
                r = EARTH_R + 8.0
                white = "efefea" if noise.noise(d * 60.0 + off2) > -0.1 else "d9d9d3"
                mb.face([on(x0, y0, r), on(x1, y0, r), on(x1, y1, r), on(x0, y1, r)], white, hint=(0, 0, 1))
    EARTH_STATS.update(cells=cells, land_share=round(land / cells, 3), cloud_share=round(cloudy / cells, 3))


# AIR 1950 x 1950 x 6: three flat rings one over the other, stood just behind the planet's limb; see-through in Unity (thicker towards the limb)
AIR_IN = 862.0


def air(mb):
    n = 128
    for ro, z in ((975.0, 0.0), (935.0, 3.0), (905.0, 6.0)):
        for i in range(n):
            t0, t1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            mb.face([(AIR_IN * math.cos(t0), AIR_IN * math.sin(t0), z), (ro * math.cos(t0), ro * math.sin(t0), z),
                     (ro * math.cos(t1), ro * math.sin(t1), z), (AIR_IN * math.cos(t1), AIR_IN * math.sin(t1), z)], "8cbfe6", hint=(0, 0, 1))


# MOON 2 x 2 x 2
def moon(mb):
    off = Vector((2.0, 5.0, 9.0))
    for tri in icosphere(4, 1.0):
        c = (tri[0] + tri[1] + tri[2]).normalized()
        h = noise.fractal(c * 2.6 + off, 1.0, 2.0, 4)
        mb.face([tuple(p) for p in tri], "b8b8b2" if h > 0.25 else ("9e9e98" if h > -0.05 else ("8e8e88" if h > -0.3 else "6c6e63")), away=(0, 0, 0))


# METEOR 2.2 x 2.2 x 2.2: a lump of rock, hot in patches
def meteor(mb):
    off = Vector((4.0, 1.0, 6.0))

    def lump(p):
        d = p.normalized()
        return d * (0.82 + 0.3 * noise.noise(d * 1.7 + off))

    for tri in icosphere(3, 1.0):
        c = (tri[0] + tri[1] + tri[2]).normalized()
        h = noise.noise(c * 3.1 + off)
        col = ("ff8a1f" if h > 0.42 else "ff591a") if h > 0.2 else ("5b5146" if h > -0.15 else ("3b322c" if h > -0.4 else "2a231f"))
        mb.face([tuple(lump(p)) for p in tri], col, away=(0, 0, 0))


# TARGET 7 x 7 x 0.02: the mark on a cell a meteor is coming for (glows in Unity)
def target(mb):
    n = 40
    for r0, r1 in ((3.05, 3.5), (1.2, 1.5)):
        for i in range(n):
            t0, t1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            mb.face([(r0 * math.cos(t0), r0 * math.sin(t0), 0.0), (r1 * math.cos(t0), r1 * math.sin(t0), 0.0),
                     (r1 * math.cos(t1), r1 * math.sin(t1), 0.0), (r0 * math.cos(t1), r0 * math.sin(t1), 0.0)], "ff591a", hint=(0, 0, 1))
    for ux, uy in ((1, 0), (0, 1), (-1, 0), (0, -1)):
        vx, vy = -uy, ux
        mb.face([(ux * r + vx * w, uy * r + vy * w, 0.02) for r, w in ((1.9, -0.16), (2.85, -0.16), (2.85, 0.16), (1.9, 0.16))], "ff8a1f", hint=(0, 0, 1))


PARTS = [
    ("SpleefStationCell", cell, (8, 8, 1)),
    ("SpleefStationHazard", hazard, (7, 1, 0.014)),
    ("SpleefStationLight", light, (3, 0.5, 0.06)),
    ("SpleefStationHatch", hatch, (2.6, 2.6, 0.03)),
    ("SpleefStationTruss", truss, (32, 4, 4)),
    ("SpleefStationModule", module, (30, 12, 12)),
    ("SpleefStationNode", node, (13, 13, 13)),
    ("SpleefStationSolar", solar, (24, 60, 1)),
    ("SpleefStationArm", arm, None),
    ("SpleefStationDish", dish, None),
    ("SpleefStationCapsule", capsule, None),
    ("SpleefStationEarth", earth, None),
    ("SpleefStationAir", air, (1950, 1950, 6)),
    ("SpleefStationMoon", moon, (2, 2, 2)),
    ("SpleefStationMeteor", meteor, (2.2, 2.2, 2.2)),
    ("SpleefStationTarget", target, (7, 7, 0.02)),
]
SMOOTH = {"SpleefStationEarth", "SpleefStationMoon"}
TRI_MAX = {"SpleefStationCell": 500, "SpleefStationHazard": 120, "SpleefStationLight": 60, "SpleefStationHatch": 120, "SpleefStationTruss": 1000,
           "SpleefStationModule": 1400, "SpleefStationNode": 500, "SpleefStationSolar": 700, "SpleefStationArm": 500, "SpleefStationDish": 700,
           "SpleefStationCapsule": 300, "SpleefStationEarth": 17000, "SpleefStationAir": 800, "SpleefStationMoon": 1300,
           "SpleefStationMeteor": 330, "SpleefStationTarget": 200}


def fit(ob, dims):
    """Centres the mesh on its box and scales it to dims (None: left at the size it was built)."""
    me = ob.data
    mn = [min(v.co[i] for v in me.vertices) for i in range(3)]
    mx = [max(v.co[i] for v in me.vertices) for i in range(3)]
    raw = [mx[i] - mn[i] for i in range(3)]
    c = [(mx[i] + mn[i]) / 2 for i in range(3)]
    k = [1.0 if dims is None or raw[i] < 1e-9 else dims[i] / raw[i] for i in range(3)]
    for v in me.vertices:
        v.co = Vector(((v.co[i] - c[i]) * k[i] for i in range(3)))
    me.update()
    return raw, c, tuple(round(raw[i] * k[i], 4) for i in range(3))


def render_sheet(objs, path):
    """Every part scaled into a 10 m square of a grid, one picture: proportions and face directions at a glance."""
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_WORKBENCH"
    sc.display.shading.light = "STUDIO"
    sc.display.shading.color_type = "TEXTURE"
    sc.display.shading.show_backface_culling = True
    sc.render.resolution_x, sc.render.resolution_y = 1800, 1350
    sc.render.image_settings.file_format = "PNG"
    sc.view_settings.view_transform = "Standard"
    cols = 4
    for n, (key, ob, dims, raw, rc) in enumerate(objs):
        k = 9.0 / max(dims)
        ob.scale = (k, k, k)
        ob.location = ((n % cols) * 11.0, -(n // cols) * 11.0, dims[2] * k / 2)
    rows = (len(objs) + cols - 1) // cols
    ctr = Vector(((cols - 1) * 5.5, -(rows - 1) * 5.5, 2.0))
    cd = bpy.data.cameras.new("Cam")
    cd.type = "ORTHO"
    cd.ortho_scale = max(cols, rows) * 12.5
    cd.clip_end = 1000
    cam = bpy.data.objects.new("Cam", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam
    cam.location = ctr + Vector((0.55, -1.0, 0.8)).normalized() * 200.0
    cam.rotation_euler = (ctr - cam.location).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)


def main():
    A.new_scene()
    objs = []
    for key, fn, dims in PARTS:
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
        if key in SMOOTH:
            ob.data.polygons.foreach_set("use_smooth", [True] * len(ob.data.polygons))
            ob.data.update()
        raw, rc, size = fit(ob, dims)
        objs.append((key, ob, size, raw, rc))
        if key == "SpleefStationArm":
            ARM_STATS.update(foot_from_middle_y=round(-10.0 - rc[1], 3))
    x = 0.0
    for key, ob, dims, raw, rc in objs:
        x += dims[0] / 2
        ob.location = (x, 0, dims[2] / 2)
        x += dims[0] / 2 + 8
    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    new_cells = A.finish(OUT_BLEND)
    F.export_all(objs)
    rep = []
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        rep.append({"key": key, "dims": list(dims), "raw": [round(v, 3) for v in raw],
                    "dev_pct": [round((raw[i] / dims[i] - 1) * 100, 2) if dims[i] > 1e-9 else 0.0 for i in range(3)],
                    "tris": tris, "tris_ok": tris <= TRI_MAX.get(key, 3000), "uv_in_cells": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as fh:
        json.dump({"parts": rep, "earth": EARTH_STATS, "arm": ARM_STATS, "new_palette_cells": new_cells}, fh, indent=1)
    for r in rep:
        print("STATION_PART", r["key"], r["dims"], r["dev_pct"], r["tris"], r["tris_ok"], r["uv_in_cells"])
    print("STATION_EARTH", EARTH_STATS, "ARM", ARM_STATS, "NEW_PALETTE_CELLS", new_cells)
    sheet = os.environ.get("SPLEEF_STATION_RENDER")
    if sheet:
        render_sheet(objs, sheet)


if __name__ == "__main__":
    main()
