# -*- coding: utf-8 -*-
# AKROBASI YARISI map "Mini Bahce" (docs/MapPlan.md 3.23.5): a tiny car in a garden.
# Parts for the code-built track (Assets/_Game/Scripts/Runtime/Modes/Party/StuntGardenTrack*.cs).
# Usage: blender -b --factory-startup --python ArtSource/Maps/_build/StuntGarden.py
# Out: Assets/_Game/Art/Resources/Party/StuntGarden*.fbx, ArtSource/Maps/StuntGarden.blend, ArtSource/Maps/_build/StuntGarden_report.json
# dims (X, Y, Z) = ArenaKit box (x, z, y). Blender +X = box +X and Blender +Y = box +Z once ArenaKit has turned the model.
# The C# repeats: the dims of each part, the house's tap outlet (x 240 from its middle, y -30, z 34).
import bpy, math, os, sys, json
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402

A = F.A
b2, cyl, pprism = F.b2, F.cyl, F.pprism

OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "StuntGarden.blend")
OUT_REPORT = os.path.join(BASE, "ArtSource", "Maps", "_build", "StuntGarden_report.json")

# ---- palette cells
STEM, STEM_D, STEM_L = "4f8f45", "3a7a3a", "6fae59"
LEAF_V = "78b35e"
PETAL_W, PETAL_C = "f2f2ed", "e8e4d4"
YOLK, YOLK_D, YOLK_O = "fad940", "e6c35a", "f28c26"
TULIP, TULIP_D = "d62828", "a82a22"
SUN_P, SUN_D, SEED, SEED_D = "f5cc1a", "e0b030", "4b3524", "38261a"
TERRA, TERRA_D, TERRA_L = "c66a3d", "9c4f32", "c46a45"
SOIL = "403326"
HOSE, HOSE_Y = "3e8a48", "fad940"
BRASS, BRASS_L = "b58a20", "e0b030"
BODY, BODY_D = "d9c79e", "b5a784"
SHELL, SHELL_D, SHELL_L = "9a5a3c", "6e4330", "f0e6d0"
EYE = "1a1a1c"
FENCE, FENCE_D = "f0ece0", "cfc8b6"
BRICK, BRICK_D = "8f4230", "7a3e30"
WHITE, GLASS, STONE, ROOF = "f4ecd8", "3b4f60", "b5ad98", "45454a"
RED, BLUE, BLUE_D, BLACK = "e63326", "2a5fa8", "1e2e52", "2a2a2a"
SKIN, CAP, CAP_D = "fadbbd", "d62828", "a82a22"
CANE, CANE_D = "b8a56a", "8e7f4c"
ROCK, ROCK_L = "7d746a", "9e9c94"
CAN, CAN_L = "337342", "e0b030"
WING, WING_D = "ff731a", "2a2a2a"


def basis(axis):
    a = Vector(axis).normalized()
    h = Vector((1, 0, 0)) if abs(a.x) < 0.9 else Vector((0, 1, 0))
    u = a.cross(h).normalized()
    return a, u, a.cross(u).normalized()


def lathe(mb, c, axis, prof, n, cols, rot=0.0):
    """prof: (r, h) along the axis, the outside on the right walking it. cols: one per segment or a single one."""
    a, u, v = basis(axis)
    c = Vector(c)
    if isinstance(cols, str):
        cols = [cols] * (len(prof) - 1)
    for k in range(len(prof) - 1):
        r0, h0 = prof[k]
        r1, h1 = prof[k + 1]
        dr, dh = r1 - r0, h1 - h0
        for i in range(n):
            t0 = rot + 2 * math.pi * i / n
            t1 = rot + 2 * math.pi * (i + 1) / n
            tm = (t0 + t1) / 2
            e0 = u * math.cos(t0) + v * math.sin(t0)
            e1 = u * math.cos(t1) + v * math.sin(t1)
            em = u * math.cos(tm) + v * math.sin(tm)
            pts = [c + e0 * r0 + a * h0, c + e1 * r0 + a * h0, c + e1 * r1 + a * h1, c + e0 * r1 + a * h1]
            mb.face([tuple(p) for p in pts], cols[min(k, len(cols) - 1)], hint=tuple(em * dh - a * dr))


def tube(mb, pts, radii, n, col, cap=None):
    """A round tube along a polyline, radii per point; parallel transported rings, both ends closed."""
    pts = [Vector(p) for p in pts]
    if isinstance(radii, (int, float)):
        radii = [radii] * len(pts)
    t0 = (pts[1] - pts[0]).normalized()
    _, u, v = basis(t0)
    rings = []
    tang = t0
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        q = tang.rotation_difference(t)
        u = (q @ u).normalized()
        v = (q @ v).normalized()
        tang = t
        rings.append([p + (u * math.cos(2 * math.pi * k / n) + v * math.sin(2 * math.pi * k / n)) * radii[i] for k in range(n)])
    for i in range(len(pts) - 1):
        for k in range(n):
            j = (k + 1) % n
            mid = (pts[i] + pts[i + 1]) / 2
            f = [rings[i][k], rings[i][j], rings[i + 1][j], rings[i + 1][k]]
            mb.face([tuple(q) for q in f], col, away=tuple(mid))
    d0, d1 = (pts[0] - pts[1]), (pts[-1] - pts[-2])
    mb.face([tuple(q) for q in rings[0]], cap or col, hint=tuple(d0))
    mb.face([tuple(q) for q in rings[-1]], cap or col, hint=tuple(d1))


def blade(mb, path, thick, col, under=None):
    """A thin blade (petal, leaf): path = [(point, half width, normal)]; closed, a little thick."""
    n = len(path)
    L, R, Lb, Rb = [], [], [], []
    for i, (p, w, nrm) in enumerate(path):
        p = Vector(p)
        nrm = Vector(nrm).normalized()
        t = (Vector(path[min(i + 1, n - 1)][0]) - Vector(path[max(i - 1, 0)][0])).normalized()
        s = t.cross(nrm).normalized()
        L.append(p - s * w + nrm * thick / 2)
        R.append(p + s * w + nrm * thick / 2)
        Lb.append(p - s * w - nrm * thick / 2)
        Rb.append(p + s * w - nrm * thick / 2)
    for i in range(n - 1):
        nm = tuple(Vector(path[i][2]))
        mb.face([tuple(L[i]), tuple(R[i]), tuple(R[i + 1]), tuple(L[i + 1])], col, hint=nm)
        mb.face([tuple(Lb[i]), tuple(Rb[i]), tuple(Rb[i + 1]), tuple(Lb[i + 1])], under or col, hint=tuple(-Vector(nm)))
        mid = tuple((Vector(path[i][0]) + Vector(path[i + 1][0])) / 2)
        mb.face([tuple(L[i]), tuple(Lb[i]), tuple(Lb[i + 1]), tuple(L[i + 1])], under or col, away=mid)
        mb.face([tuple(R[i]), tuple(Rb[i]), tuple(Rb[i + 1]), tuple(R[i + 1])], under or col, away=mid)
    mb.face([tuple(L[0]), tuple(R[0]), tuple(Rb[0]), tuple(Lb[0])], under or col, away=tuple(Vector(path[1][0])))
    mb.face([tuple(L[-1]), tuple(R[-1]), tuple(Rb[-1]), tuple(Lb[-1])], under or col, away=tuple(Vector(path[-2][0])))


def petal(mb, c, ang, r0, r1, w, tilt, col, under=None, thick=0.3):
    """A petal going out from the axis at the point c, in a frame whose +Z is the flower's front."""
    cu, su = math.cos(ang), math.sin(ang)
    out = Vector((cu, su, 0))
    up = Vector((0, 0, 1))
    d = out * math.cos(tilt) + up * math.sin(tilt)
    nrm = up * math.cos(tilt) - out * math.sin(tilt)
    c = Vector(c)
    L = r1 - r0
    st = [(0.0, 0.45), (0.35, 1.0), (0.75, 0.8), (1.0, 0.16)]
    blade(mb, [(tuple(c + out * r0 + d * (L * t)), w * s, tuple(nrm)) for t, s in st], thick, col, under)


def sword_leaf(mb, base, ang, length, rise, w, col, under=None):
    out = Vector((math.cos(ang), math.sin(ang), 0))
    up = Vector((0, 0, 1))
    base = Vector(base)
    path = []
    for t, s in ((0.0, 0.35), (0.3, 1.0), (0.65, 0.75), (1.0, 0.08)):
        x = length * t
        z = rise * math.sin(t * math.pi * 0.72)
        slope = rise * math.pi * 0.72 * math.cos(t * math.pi * 0.72) / length
        nrm = (up - out * slope).normalized()
        path.append((tuple(base + out * x + up * z), w * s, tuple(nrm)))
    blade(mb, path, 0.3, col, under)


# ---------------------------------------------------------------- flowers
def make_flower(mb):
    # A daisy, 68 tall, the head flat to the sky, the petals reaching 14 from the stalk.
    tube(mb, [(0, 0, 0), (0.5, 0, 18), (0.2, 0.4, 38), (0, 0, 60)], [1.5, 1.3, 1.15, 1.0], 8, STEM)
    lathe(mb, (0, 0, 57), (0, 0, 1), [(1.0, 0), (4.5, 3.0), (5.2, 4.0)], 12, STEM_D)
    for k in range(16):
        tilt = math.radians(14 if k % 2 == 0 else 24)
        petal(mb, (0, 0, 61 if k % 2 == 0 else 60.6), 2 * math.pi * k / 16, 3.0, 14.05, 2.2, tilt, PETAL_W if k % 2 == 0 else PETAL_C, PETAL_C)
    lathe(mb, (0, 0, 60), (0, 0, 1), [(5.2, 0), (5.6, 2.2), (4.2, 5.0), (2.2, 7.2), (0.01, 8.0)], 12, [YOLK_D, YOLK, YOLK, YOLK_O])
    sword_leaf(mb, (0.3, 0, 18), 0.4, 13.2, 9, 2.6, STEM_L, STEM_D)
    sword_leaf(mb, (0.3, 0, 30), 3.4, 12.5, 8, 2.3, STEM, STEM_D)


def make_tulip(mb):
    # A red tulip, 60 tall: a cup of six pointed petals on a stalk, two long sword leaves.
    tube(mb, [(0, 0, 0), (0, 0.4, 22), (0, 0, 44)], [1.3, 1.1, 1.0], 8, STEM)
    lathe(mb, (0, 0, 43), (0, 0, 1), [(1.0, 0), (5.6, 2.4), (7.1, 6.0)], 12, TULIP_D)
    for k in range(6):
        a = 2 * math.pi * k / 6 + (0.26 if k % 2 else 0.0)
        r = 7.3 if k % 2 == 0 else 6.2
        out = Vector((math.cos(a), math.sin(a), 0))
        up = Vector((0, 0, 1))
        path = []
        for z, rr, w in ((44.0, r * 0.8, 2.4), (49.0, r, 3.5), (55.0, r * 0.92, 2.8), (60.0, r * 0.5, 0.5)):
            nrm = (out + up * 0.2).normalized()
            path.append((tuple(out * rr + up * z), w, tuple(nrm)))
        blade(mb, path, 0.5, TULIP if k % 2 == 0 else TULIP_D, TULIP_D)
    sword_leaf(mb, (0, 0, 2), 0.9, 8.0, 34, 2.0, STEM_L, STEM_D)
    sword_leaf(mb, (0, 0, 2), 4.0, 8.0, 28, 1.8, STEM, STEM_D)


def make_sunflower(mb):
    # The pot's sunflower, 130 tall (from the soil): a thick stalk, big leaves high up, a head 56 across leaning to -Y.
    tube(mb, [(0, 0, 0), (0, 0.6, 30), (0, 0.2, 62), (0, -1.5, 92), (0, -4, 104)], [3.0, 2.7, 2.4, 2.0, 1.8], 8, STEM)
    for z, a in ((44, 0.5), (60, 3.5), (74, 1.9), (84, 5.0)):
        sword_leaf(mb, (0, 0, z), a, 25, 11, 6.0, STEM_L if z % 3 else STEM, STEM_D)
    tilt = math.radians(32)
    axis = Vector((0, -math.sin(tilt), math.cos(tilt)))
    c = Vector((0, -5, 104))
    lathe(mb, c - axis * 3, axis, [(1.8, -1.0), (10.0, 1.0), (13.0, 3.0)], 14, STEM_D)
    lathe(mb, c, axis, [(13.0, 0.0), (13.4, 1.2), (11.0, 2.4), (5.0, 3.4), (0.01, 3.6)], 18, [SEED_D, SEED_D, SEED, SEED])
    # Petals in the head's own plane: rotate the frame by hand.
    a_, u, v = axis, Vector((1, 0, 0)), axis.cross(Vector((1, 0, 0))).normalized()
    for ring, (n, r0, r1, w, t) in enumerate(((20, 11.0, 28.0, 3.2, 0.16), (20, 10.5, 24.0, 3.0, 0.30))):
        for k in range(n):
            ang = 2 * math.pi * (k + 0.5 * ring) / n
            out = u * math.cos(ang) + v * math.sin(ang)
            tt = t + (0.04 if k % 2 else 0.0)
            d = out * math.cos(tt) + a_ * math.sin(tt)
            nrm = a_ * math.cos(tt) - out * math.sin(tt)
            L = r1 - r0
            base = c + out * r0 + a_ * (0.6 - 0.5 * ring)
            blade(mb, [(tuple(base + d * (L * q)), w * s, tuple(nrm)) for q, s in ((0, .55), (.4, 1), (.78, .75), (1, .12))], 0.4,
                  SUN_P if ring == 0 else SUN_D, SUN_D)


def make_leaf(mb):
    # A big leaf lying flat, 26 x 70: raised along its rib, the edges falling away, veins, a stalk end.
    ys = [-35 + 70 * i / 12 for i in range(13)]

    def hw(y):
        return max(0.08, 13.0 * math.sin(math.pi * (y + 35) / 70) ** 0.75)

    def rib(y):
        return 3.4 * (1 - (y / 35) ** 2)

    for i in range(12):
        y0, y1 = ys[i], ys[i + 1]
        w0, w1 = hw(y0), hw(y1)
        z0, z1 = rib(y0), rib(y1)
        for s in (-1, 1):
            # Inner half, outer half: the edge falls 2.2.
            pts = [(s * w0 * 0.5, y0, z0 - 0.5), (s * w1 * 0.5, y1, z1 - 0.5), (s * w1, y1, z1 - 2.2), (s * w0, y0, z0 - 2.2)]
            inner = [(0, y0, z0), (0, y1, z1), (s * w1 * 0.5, y1, z1 - 0.5), (s * w0 * 0.5, y0, z0 - 0.5)]
            mb.face(pts, STEM, hint=(0, 0, 1))
            mb.face(inner, STEM_L if i % 2 else STEM, hint=(0, 0, 1))
            low = lambda q: (q[0], q[1], q[2] - 0.35)
            mb.face([low(q) for q in pts], STEM_D, hint=(0, 0, -1))
            mb.face([low(q) for q in inner], STEM_D, hint=(0, 0, -1))
            mb.face([pts[3], pts[2], low(pts[2]), low(pts[3])], STEM_D, hint=(s, 0, 0))
    tube(mb, [(0, y, rib(y) + 0.02) for y in ys[1:-1]], [0.55 - abs(y) * 0.012 for y in ys[1:-1]], 6, LEAF_V)
    # Veins just proud of the top.
    for i in range(2, 11, 2):
        y0 = ys[i]
        for s in (-1, 1):
            w = hw(y0 + 3.0) * 0.86
            z0 = rib(y0)
            a = (s * 0.3, y0, z0 + 0.1)
            m = (s * w * 0.5, y0 + 1.5, rib(y0 + 1.5) - 0.5 + 0.1)
            b = (s * w, y0 + 3.0, rib(y0 + 3.0) - 0.5 - 1.7 * (w / hw(y0 + 3.0) - 0.5) / 0.5 * 1.0 + 0.1)
            nrm = (0, 0, 1)
            blade(mb, [(a, 0.28, nrm), (m, 0.2, nrm), (b, 0.08, nrm)], 0.06, LEAF_V)


def make_hose(mb):
    # A brass coupling that slips over the giant hose's end (the hose is 14 across, swept in code), along Y: 16 x 12 x 16.
    prof = [(6.0, -6.0), (7.6, -6.0), (8.0, -5.4), (8.0, -2.8), (7.5, -2.3), (7.5, -1.2), (8.0, -0.7), (8.0, 1.8), (7.5, 2.3), (7.5, 4.8), (7.9, 5.3), (7.9, 6.0), (6.0, 6.0)]
    lathe(mb, (0, 0, 0), (0, 1, 0), prof, 14, [BRASS_L, BRASS_L, BRASS, BRASS_L, BRASS, BRASS_L, BRASS, BRASS_L, BRASS, BRASS_L, BRASS, BRASS_L])
    # The dark inside and a closing disc inside it.
    lathe(mb, (0, 0, 0), (0, -1, 0), [(0.01, -5.0), (6.0, -5.0)], 14, BLACK)
    lathe(mb, (0, 0, 0), (0, 1, 0), [(0.01, -5.0), (6.0, -5.0)], 14, BLACK)


def make_snail(mb):
    # 5 x 11 x 6.5, its head to +Y. The shell's axis is X.
    c = (0, -1.2, 3.7)
    n = 16
    prof = [(0.01, -2.5), (1.0, -2.4), (1.15, -2.1), (2.0, -1.85), (2.15, -1.5), (2.65, -1.0), (2.8, 0.0), (2.65, 1.0), (2.15, 1.5), (2.0, 1.85), (1.15, 2.1), (1.0, 2.4), (0.01, 2.5)]
    cols = [SHELL_L, SHELL_D, SHELL, SHELL_D, SHELL_L, SHELL, SHELL, SHELL_L, SHELL_D, SHELL, SHELL_D, SHELL_L]
    lathe(mb, c, (1, 0, 0), prof, n, cols)
    # The foot and the neck: one long rounded body.
    pts = [(0, -5.5, 0.28), (0, -4.2, 0.42), (0, -2.0, 0.62), (0, 0.5, 0.72), (0, 2.6, 0.8), (0, 3.9, 1.3), (0, 4.6, 2.2), (0, 4.95, 3.0)]
    rad = [0.2, 0.42, 0.62, 0.72, 0.8, 0.78, 0.68, 0.55]
    # Wider than it is round where it rests on the road (the foot's skirt below).
    tube(mb, pts, rad, 8, BODY)
    skirt = [(-1.2, -4.0), (1.2, -4.0), (1.5, -1.0), (1.4, 2.0), (0.9, 3.8), (-0.9, 3.8), (-1.4, 2.0), (-1.5, -1.0)]
    pprism(mb, skirt, 0.0, 0.3, BODY_D, top=BODY)
    # Eye stalks.
    for s in (-1, 1):
        tube(mb, [(s * 0.2, 4.95, 3.2), (s * 0.5, 5.15, 4.2), (s * 0.7, 5.25, 5.1)], [0.17, 0.14, 0.11], 6, BODY)
        lathe(mb, (s * 0.7, 5.25, 5.1), (0, 0, 1), [(0.01, 0.0), (0.24, 0.1), (0.24, 0.34), (0.01, 0.46)], 6, [EYE, EYE, EYE])
    # Its mouth end.
    lathe(mb, (0, 4.95, 3.1), (0, 0, 1), [(0.55, -0.1), (0.5, 0.25), (0.01, 0.45)], 8, BODY)


def make_pot(mb):
    # The terracotta pot the spiral climbs around: 38 across, 48 tall, its soil at z = 45.
    prof = [(0.01, 0), (13.0, 0), (14.0, 12), (14.3, 12.4), (14.6, 16.0), (14.4, 16.4), (17.0, 40), (19.0, 40), (19.0, 48), (17.2, 48), (16.6, 45), (0.01, 45)]
    cols = [TERRA_D, TERRA, TERRA_D, TERRA_D, TERRA_D, TERRA, TERRA_D, TERRA_L, TERRA_L, TERRA_D, SOIL]
    lathe(mb, (0, 0, 0), (0, 0, 1), prof, 24, cols)
    # Clods on the soil.
    for x, y, r in ((6, 3, 2.2), (-5, 6, 1.8), (-7, -5, 2.5), (4, -8, 1.9), (10, -3, 1.6)):
        lathe(mb, (x, y, 44.9), (0, 0, 1), [(r, 0), (r * 0.8, r * 0.5), (0.01, r * 0.8)], 6, "2b261f", rot=x)


def make_mushroom(mb):
    # A red toadstool, 14 x 14 x 18.
    lathe(mb, (0, 0, 0), (0, 0, 1), [(0.01, 0), (2.8, 0), (2.2, 4), (1.9, 9), (2.4, 9.8), (0.01, 9.8)], 10, [FENCE_D, FENCE, FENCE, FENCE_D, FENCE])
    lathe(mb, (0, 0, 9.4), (0, 0, 1), [(0.01, 0), (7.0, 0.0), (7.0, 1.0), (5.8, 4.2), (3.2, 7.2), (0.01, 8.6)], 16, [FENCE_D, CAP_D, CAP, CAP, CAP])
    for k in range(7):
        a = 2 * math.pi * k / 7 + 0.3
        rr = 3.6 if k % 2 else 5.0
        h = 15.75 if k % 2 else 13.8
        x, y = rr * math.cos(a), rr * math.sin(a)
        cyl(mb, x, y, h - 0.9, h + 0.28, 0.95, 0.75, 7, PETAL_W, top=PETAL_W, bottom=False)
    cyl(mb, 0, 0, 17.4, 18.0, 1.0, 0.8, 7, PETAL_W, top=PETAL_W, bottom=False)


def make_can(mb):
    # A watering can: the body at the back, the spout to +Y, a rose at its end. 28 x 62 x 40.
    c = (0, -12, 0)
    lathe(mb, c, (0, 0, 1), [(0.01, 0), (14, 0), (14, 1.2), (13.2, 1.8), (13.2, 25), (14, 25.6), (14, 27), (12.8, 27), (12.2, 25.2), (0.01, 25.2)], 18,
          [CAN, CAN_L, CAN, CAN, CAN_L, CAN_L, CAN_L, BLACK, BLACK])
    tube(mb, [(0, -1, 4), (0, 8, 11), (0, 20, 22), (0, 31, 33)], [3.0, 2.3, 1.8, 1.5], 8, CAN)
    axis = Vector((0, 0.72, 0.69)).normalized()
    lathe(mb, Vector((0, 31, 33)), axis, [(1.4, 0), (5.2, 3.6), (5.4, 4.2), (0.01, 4.6)], 12, [CAN, CAN_L, BLUE_D])
    # The carrying hoop over the top, the side handle behind.
    arc = [(14 * math.cos(a) * 0.86, -12 + 14 * math.sin(a) * 0.0, 26 + 13 * math.sin(a)) for a in [math.pi * i / 10 for i in range(11)]]
    tube(mb, arc, 0.85, 6, CAN_L)
    tube(mb, [(0, -25.5, 22), (0, -29.5, 19), (0, -30.0, 13), (0, -28.5, 7), (0, -25.5, 5)], 0.85, 6, CAN_L)


def make_gnome(mb):
    # A garden gnome, 14 x 14 x 28, looking along +Y.
    for s in (-1, 1):
        lathe(mb, (s * 2.4, 0.8, 0), (0, 0, 1), [(0.01, 0), (2.3, 0), (2.2, 1.6), (1.6, 2.6), (0.01, 2.6)], 8, SEED, rot=0.2)
    lathe(mb, (0, 0, 2.2), (0, 0, 1), [(4.9, 0), (5.4, 3.0), (5.2, 3.6), (5.0, 4.0), (3.8, 9.6), (3.0, 11), (0.01, 11)], 12, [BLUE, BLUE_D, BLACK, BLUE, BLUE])
    lathe(mb, (0, 0, 11.6), (0, 0, 1), [(0.01, 0), (2.4, 0.4), (3.1, 2.6), (2.5, 4.6), (0.01, 5.6)], 10, SKIN)
    lathe(mb, (0, 2.0, 13.7), (0, 1, 0.3), [(0.01, 0), (0.9, 0.3), (0.8, 1.0), (0.01, 1.8)], 8, "f0b8c0")
    # The beard: a cone on the chest.
    a = Vector((0, 0.34, -1)).normalized()
    lathe(mb, Vector((0, 1.0, 13.6)), a, [(0.3, -0.5), (3.1, 0.6), (2.5, 5.0), (0.01, 9.4)], 10, PETAL_W)
    lathe(mb, (0, 0, 15.2), (0, 0, 1), [(3.9, 0), (3.9, 0.7), (3.3, 2.0), (1.4, 8.8), (0.01, 12.8)], 12, [CAP_D, CAP, CAP, CAP])
    for s in (-1, 1):
        tube(mb, [(s * 4.4, 0, 10.8), (s * 6.4, 0.6, 7.6), (s * 5.2, 1.8, 6.0)], [1.2, 1.1, 1.0], 6, BLUE_D)
        lathe(mb, (s * 5.2, 1.8, 5.4), (0, 0, 1), [(0.01, 0), (1.25, 0.2), (1.2, 0.9), (0.01, 1.4)], 7, SKIN)
    # Make the bounds full: its tall feet stand on a thin base disc, as gnomes do.
    lathe(mb, (0, 0, -0.0), (0, 0, 1), [(0.01, -0.5), (7.0, -0.5), (7.0, -0.1), (0.01, -0.1)], 14, "8a8a85")


def make_fence(mb):
    # One 60 m bay of a giant picket fence, 110 tall: five pickets on two rails, the rails meet the next bay's.
    for k in range(5):
        x0 = -30 + 12 * k + 1.0
        x1 = x0 + 10
        xm = (x0 + x1) / 2
        pprism(mb, [(x0, -1.5), (x1, -1.5), (x1, 0.5), (x0, 0.5)], 0, 98, FENCE, bottom=False, top=None) if False else None
        ring = [(x0, 0), (x1, 0), (x1, 100), (xm, 110), (x0, 100)]
        mb.face([(p[0], -1.5, p[1]) for p in ring], FENCE, hint=(0, -1, 0))
        mb.face([(p[0], 0.5, p[1]) for p in ring], FENCE_D, hint=(0, 1, 0))
        for i in range(5):
            a, b = ring[i], ring[(i + 1) % 5]
            mid = (xm, -0.5, 60)
            mb.face([(a[0], -1.5, a[1]), (b[0], -1.5, b[1]), (b[0], 0.5, b[1]), (a[0], 0.5, a[1])], FENCE_D, away=mid)
    for z0, z1 in ((22, 30), (72, 80)):
        b2(mb, -30, 30, 0.2, 1.5, z0, z1, FENCE_D, skip=("-x", "+x"))


def make_house(mb):
    # The house wall behind the garden: 700 wide, 320 tall, the wall face at y = -4, the tap standing out to y = -30.
    b2(mb, -349.5, 349.5, -4, 5, 0, 320, BRICK, skip=("+z", "-z"))
    # The footing and the eave, proud of the wall (the wall's own ends are inside them).
    b2(mb, -350, 350, -5.5, 5, -2, 20, STONE, skip=("-z", "+y"))
    b2(mb, -350, 350, -8, 5, 300, 320, WHITE, skip=("+y",))
    b2(mb, -350, 350, -9.5, 5, 296, 300, FENCE_D, skip=("+y", "+z"))
    # Courses of darker brick.
    for z in range(40, 296, 40):
        b2(mb, -349.5, 349.5, -4.15, -3.9, z, z + 3.2, BRICK_D, skip=("+y", "-x", "+x"))
    # Three big windows.
    for cx in (-220, 0, 220):
        x0, x1, z0, z1 = cx - 60, cx + 60, 90, 262
        b2(mb, x0, x1, -4.7, -3.8, z0, z1, GLASS, skip=("+y",))
        for fx0, fx1, fz0, fz1 in ((x0 - 6, x0 + 3, z0 - 6, z1 + 6), (x1 - 3, x1 + 6, z0 - 6, z1 + 6), (cx - 2.5, cx + 2.5, z0 + 1, z1 - 1)):
            b2(mb, fx0, fx1, -6.5, -3.7, fz0, fz1, WHITE, skip=("+y",))
        for fz0, fz1 in ((z0 - 6, z0 + 3), (z1 - 3, z1 + 6), (172, 178)):
            b2(mb, x0 + 3, x1 - 3, -6.0, -3.6, fz0, fz1, WHITE, skip=("+y",))
        b2(mb, x0 - 12, x1 + 12, -10, -3.5, z0 - 12, z0 - 6.2, STONE, skip=("+y",))
    # A drainpipe.
    tube(mb, [(120, -7, 0), (120, -7, 296)], 3.0, 8, FENCE_D)
    # The tap: a pipe out of the wall at z = 34, a valve wheel on top, the outlet looking along -Y at x = 240.
    tube(mb, [(240, 0, 34), (240, -30, 34)], 7.0, 12, BRASS)
    lathe(mb, (240, -26, 34), (0, 1, 0), [(7.0, -2), (8.6, -1.4), (8.6, 1.4), (7.0, 2)], 12, BRASS_L)
    tube(mb, [(240, -14, 40), (240, -14, 52)], 1.6, 8, BRASS)
    lathe(mb, (240, -14, 50), (0, 0, 1), [(0.01, 0), (8.0, 0), (8.0, 1.8), (0.01, 1.8)], 10, RED)


def make_tuft(mb):
    # A clump of grass taller than the road's rails by far: 30 x 30 x 26.
    blades = [(0.2, 15.0, 26.0, STEM), (1.1, 12.0, 21.0, STEM_L), (2.1, 14.8, 24.0, STEM_D), (3.0, 11.0, 19.0, STEM), (3.9, 14.8, 25.0, STEM_L), (4.8, 12.0, 20.0, STEM_D), (5.6, 14.5, 23.0, STEM)]
    for bi, (a, reach, h, col) in enumerate(blades):
        out = Vector((math.cos(a), math.sin(a), 0))
        up = Vector((0, 0, 1))
        pts = []
        for t, w in ((0.0, 1.9), (0.35, 1.7), (0.7, 1.05), (1.0, 0.08)):
            x = reach * t * t
            z = h * (1 - (1 - t) ** 1.6)
            d = out * (2 * reach * t) + up * (1.6 * h * (1 - t) ** 0.6)
            nrm = (up * d.dot(out) * 0.9 + out * (-d.z)).normalized() if d.length > 0 else up
            nrm = (out.cross(up).cross(d)).normalized()
            pts.append((tuple(out * (x + 0.3) + up * (z + 0.05 * bi)), w, tuple(nrm)))
        blade(mb, pts, 0.25, col, STEM_D)
    # Keeps the bounds square however the blades fall: a low mound of turf.
    lathe(mb, (0, 0, 0), (0, 0, 1), [(0.01, -0.3), (15.0, -0.3), (15.0, 0.0), (6.0, 1.5), (0.01, 1.6)], 10, ["3f7a3a", "3f7a3a", "4c7a38", "4c7a38"])


def make_pebble(mb):
    # A garden pebble, 30 x 30 x 12.
    lathe(mb, (0, 0, 0), (0, 0, 1), [(0.01, 0), (14, 0), (15, 3.5), (12, 8), (7, 11), (0.01, 12)], 7, [ROCK, ROCK, ROCK, ROCK_L, ROCK_L], rot=0.3)


def make_sprinkler(mb):
    # The arm over the road (the sweeper's bar): 10.2 x 0.9 x 1.2, nozzles up, its middle over the hub.
    lathe(mb, (0, 0, -0.15), (1, 0, 0), [(0.01, -5.1), (0.3, -5.1), (0.45, -4.9), (0.45, 4.9), (0.3, 5.1), (0.01, 5.1)], 8, [BLUE_D, BLUE, BLUE, BLUE, BLUE_D])
    lathe(mb, (0, 0, -0.15), (1, 0, 0), [(0.46, -0.7), (0.46, 0.7)], 8, YOLK)
    for x in (-4.4, -2.6, 2.6, 4.4):
        cyl(mb, x, 0, 0.1, 0.45, 0.2, 0.18, 6, YOLK, top=RED, bottom=False)


def make_sprinkler_hub(mb):
    # 1.2 x 1.2 x 2: what the arm turns on.
    lathe(mb, (0, 0, 0), (0, 0, 1), [(0.01, 0), (0.6, 0), (0.6, 0.3), (0.42, 0.5), (0.42, 1.5), (0.55, 1.65), (0.55, 1.85), (0.01, 2.0)], 10,
          [BLACK, BLACK, YOLK, YOLK, YOLK, RED, RED])


def make_cane(mb):
    # A checkpoint post: a garden cane, its top a little flower. 1.4 x 1.4 x 5.6.
    cyl(mb, 0, 0, 0, 4.7, 0.2, 0.17, 6, CANE, top=CANE_D)
    for z in (1.2, 2.6, 3.9):
        cyl(mb, 0, 0, z, z + 0.2, 0.25, 0.25, 6, CANE_D, bottom=False)
    for k in range(6):
        a = 2 * math.pi * k / 6
        petal(mb, (0, 0, 4.8 + 0.03 * k), a, 0.12, 0.7, 0.2, math.radians(18 + 8 * (k % 2)), PETAL_W, PETAL_C, thick=0.05)
    lathe(mb, (0, 0, 4.7), (0, 0, 1), [(0.28, 0), (0.28, 0.35), (0.01, 0.9)], 7, YOLK)


def make_wing(mb):
    # One butterfly wing, lying flat, its hinge along the Y axis at x = 0: 3.0 x 2.6 x 0.14.
    out = [(0, -1.3), (1.2, -1.3), (2.4, -0.7), (3.0, 0.3), (2.3, 1.1), (1.1, 1.3), (0, 0.6)]
    pprism(mb, out, 0, 0.08, WING, top=WING)
    for x, y, r, col in ((1.9, 0.2, 0.5, WING_D), (0.9, -0.6, 0.32, WING_D), (0.9, 0.6, 0.3, WING_D)):
        cyl(mb, x, y, 0.06, 0.14, r, r, 7, col, top=col, bottom=False)


PARTS = [
    ("StuntGardenFlower", make_flower, (27.5, 27.5, 68.0), 1500),
    ("StuntGardenTulip", make_tulip, (14.7, 16.6, 60.0), 700),
    ("StuntGardenSunflower", make_sunflower, (55.6, 54.5, 122.2), 2200),
    ("StuntGardenLeaf", make_leaf, (26.0, 70.0, 6.5), 700),
    ("StuntGardenHose", make_hose, (15.6, 12.0, 16.0), 500),
    ("StuntGardenSnail", make_snail, (5.0, 11.0, 6.5), 900),
    ("StuntGardenPot", make_pot, (38.0, 38.0, 48.0), 800),
    ("StuntGardenMushroom", make_mushroom, (14.0, 14.0, 18.0), 500),
    ("StuntGardenCan", make_can, (27.6, 68.6, 39.8), 900),
    ("StuntGardenGnome", make_gnome, (14.75, 14.0, 28.5), 800),
    ("StuntGardenFence", make_fence, (60.0, 3.0, 110.0), 200),
    ("StuntGardenHouse", make_house, (700.0, 35.0, 322.0), 900),
    ("StuntGardenTuft", make_tuft, (29.0, 30.0, 26.4), 500),
    ("StuntGardenPebble", make_pebble, (28.9, 29.2, 12.0), 150),
    ("StuntGardenSprinkler", make_sprinkler, (10.2, 0.92, 1.06), 300),
    ("StuntGardenSprinklerHub", make_sprinkler_hub, (1.14, 1.2, 2.0), 200),
    ("StuntGardenCane", make_cane, (1.33, 1.21, 5.6), 400),
    ("StuntGardenWing", make_wing, (3.0, 2.6, 0.14), 100),
]


def main():
    A.new_scene()
    objs = []
    for key, fn, dims, _ in PARTS:
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
        raw, rc = F.fit(ob, dims)
        objs.append((key, ob, dims, raw, rc))
    x = 0.0
    for key, ob, dims, raw, rc in objs:
        x += dims[0] / 2
        ob.location = (x, 0, dims[2] / 2)
        x += dims[0] / 2 + 8
    A.finish(OUT_BLEND)
    F.export_all(objs)
    rep = []
    limits = {p[0]: p[3] for p in PARTS}
    bad = 0
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        off = max(abs(raw[i] - dims[i]) / max(dims[i], 1e-6) for i in range(3))
        flag_ = "" if off <= 0.03 and tris <= limits[key] and uv_ok else " <<<"
        bad += 1 if flag_ else 0
        rep.append({"key": key, "target": list(dims), "raw": [round(v, 3) for v in raw], "center": [round(v, 3) for v in rc], "tris": tris, "uv_in_cells": uv_ok})
        print("PART", key, "raw", [round(v, 2) for v in raw], "tris", tris, "c", [round(v, 2) for v in rc], flag_, flush=True)
    print("PARTS_FLAGGED", bad, flush=True)
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)


if __name__ == "__main__":
    main()
