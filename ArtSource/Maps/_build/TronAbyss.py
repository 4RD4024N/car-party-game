# -*- coding: utf-8 -*-
# TRON map 2 - "Derin Okyanus Cukuru" (docs/MapPlan.md 3.17.2): the abyssal sea floor. A round floor 196 m across (dead
# flat: the trails are judged in 2D), a rock rim round it, four coral pillars as obstacles, jellyfish, black-smoker
# vents outside the rim, anglerfish in the dark and the trench's walls rising far off into the black water.
# Usage: blender -b --factory-startup --python ArtSource/Maps/_build/TronAbyss.py
# Out:   Assets/_Game/Art/Resources/Party/TronAbyss*.fbx, ArtSource/Maps/TronAbyss.blend, ArtSource/Maps/_build/TronAbyss_report.json
# Sizes are (X, Y, Z) = Unity box (x, z, y). A model's front is Blender +Y (ArenaKit turns it to the box's +Z).
# TronAbyssArena.cs places these: keep CoralTips, the vent mouth and the angler's lure in step with it.
import bpy, math, os, sys, json

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402

A = F.A
TAU = 2 * math.pi


def wob(a, b, c=0.0):
    """Repeatable smooth noise, about -1..1."""
    return (math.sin(a * 1.7 + b * 2.3 + c) + math.sin(a * 3.1 - b * 1.3 + 1.7 + c * 2.0) * 0.6
            + math.sin(a * 0.9 + b * 4.7 + 4.1 - c)) * 0.385


def hash01(i, salt=0):
    v = math.sin(i * 12.9898 + salt * 78.233) * 43758.5453
    return v - math.floor(v)


def polar(r, t, z):
    return (r * math.cos(t), r * math.sin(t), z)


def knob(mb, x, y, z, r, col, n=6, top=None):
    """A little rounded blob (no degenerate poles: they would weld into broken faces)."""
    prof = [(0.01, z - r), (r * 0.72, z - r * 0.6), (r, z), (r * 0.72, z + r * 0.6), (0.01, z + r)]
    F.revolve(mb, prof, n, [col, col, top or col, top or col], cx=x, cy=y)


def limb(mb, p0, p1, r0, r1, n, col, cap=True):
    """A tapered tube from p0 to p1, closed at the far end."""
    d = [p1[i] - p0[i] for i in range(3)]
    ln = math.sqrt(sum(v * v for v in d)) or 1.0
    d = [v / ln for v in d]
    ref = (0.0, 0.0, 1.0) if abs(d[2]) < 0.9 else (1.0, 0.0, 0.0)
    a = (d[1] * ref[2] - d[2] * ref[1], d[2] * ref[0] - d[0] * ref[2], d[0] * ref[1] - d[1] * ref[0])
    al = math.sqrt(sum(v * v for v in a)) or 1.0
    a = tuple(v / al for v in a)
    b = (d[1] * a[2] - d[2] * a[1], d[2] * a[0] - d[0] * a[2], d[0] * a[1] - d[1] * a[0])
    ring = lambda p, r, t: tuple(p[i] + r * (math.cos(t) * a[i] + math.sin(t) * b[i]) for i in range(3))
    mid = tuple((p0[i] + p1[i]) / 2 for i in range(3))
    for i in range(n):
        t0, t1 = TAU * i / n, TAU * (i + 1) / n
        mb.face([ring(p0, r0, t0), ring(p0, r0, t1), ring(p1, r1, t1), ring(p1, r1, t0)], col, away=mid)
    if cap:
        mb.face([ring(p1, r1, TAU * i / n) for i in range(n)], col, hint=tuple(d))


def lumpy_tube(mb, cx, cy, stations, n, colfn, salt=0.0, lump=0.12):
    """A loft of rings up a vertical axis, every vertex pushed in a little. colfn(k, i) colours a quad."""
    rings = []
    for k, (z, r) in enumerate(stations):
        row = []
        for i in range(n):
            t = TAU * i / n
            rr = r * (1.0 - lump * (0.5 + 0.5 * wob(i * 0.9, k * 1.3, salt)))
            row.append((cx + rr * math.cos(t), cy + rr * math.sin(t), z))
        rings.append(row)
    zmid = sum(s[0] for s in stations) / len(stations)
    for k in range(len(rings) - 1):
        for i in range(n):
            j = (i + 1) % n
            mb.face([rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]], colfn(k, i), away=(cx, cy, rings[k][i][2] * 0.5 + rings[k + 1][i][2] * 0.5))
    return rings


# ------------------------------------------------------------------ floor
SILT = ["#16223A", "#1A2E4D", "#1E2E52", "#2F4468", "#172438", "#2A3A47"]


def floor(mb):
    """A disc, top dead flat at z 0: rings and sectors share edges and never overlap, so nothing can fight."""
    R = 98.0
    n = 72
    edges = [0, 6, 13, 21, 29, 37, 45, 53, 61, 69, 76, 83, 90, R]
    def colour(k, i):
        rm = (edges[k] + edges[k + 1]) * 0.5
        t = TAU * (i + 0.5) / n
        v = wob(rm * math.cos(t) * 0.035, rm * math.sin(t) * 0.035)
        ripple = 0.28 * math.sin(rm * 0.42)
        v += ripple
        idx = 0 if v < -0.62 else 4 if v < -0.2 else 1 if v < 0.25 else 2 if v < 0.72 else 5 if v < 1.05 else 3
        return SILT[idx]
    for k in range(len(edges) - 1):
        r0, r1 = edges[k], edges[k + 1]
        for i in range(n):
            t0, t1 = TAU * i / n, TAU * (i + 1) / n
            if r0 == 0:
                mb.face([(0, 0, 0), polar(r1, t0, 0), polar(r1, t1, 0)], colour(k, i), hint=(0, 0, 1))
            else:
                mb.face([polar(r0, t0, 0), polar(r1, t0, 0), polar(r1, t1, 0), polar(r0, t1, 0)], colour(k, i), hint=(0, 0, 1))
    for i in range(n):
        t0, t1 = TAU * i / n, TAU * (i + 1) / n
        tm = (t0 + t1) / 2
        mb.face([polar(R, t0, 0), polar(R, t1, 0), polar(R, t1, -1), polar(R, t0, -1)], "#172438", hint=(math.cos(tm), math.sin(tm), 0))


# ------------------------------------------------------------------ coral pillar
CORAL_A = ["#5A1618", "#7A2024", "#963028", "#D64C6B", "#D64C6B", "#F0B8C0"]
CORAL_B = ["#40335A", "#5A4A7A", "#7A4FC9", "#9A7FD6", "#CDB7E6", "#E0C2FF"]
# The arm tips (x, y, z from the base's middle): TronAbyssArena.CoralTips glows on these.
TIPS = [(2.72, 0, 5.3), (-2.72, 0, 5.3), (0, 2.72, 3.9), (0, -2.72, 3.9), (1.25, 1.1, 7.3), (-1.25, -1.1, 7.3), (-1.1, 1.25, 7.0), (1.1, -1.25, 7.0)]


def coral(mb):
    """6 x 6 x 8. At car height the trunk stays inside the two crossed collider boxes (a 5.2 m octagon); arms start above."""
    st = [(0.0, 2.6), (0.75, 2.52), (1.6, 2.45), (2.6, 2.3), (3.7, 2.1), (4.9, 1.8), (6.0, 1.45), (6.9, 1.0), (7.5, 0.5)]
    n = 12
    cols = lambda k, i: (CORAL_A if (i + k // 2) % 3 else CORAL_B)[min(k * len(CORAL_A) // (len(st) - 1), len(CORAL_A) - 1)]
    lumpy_tube(mb, 0, 0, st, n, cols, salt=0.7, lump=0.1)
    F.cyl(mb, 0, 0, 7.5, 7.72, 0.46, 0.3, 8, "#F0B8C0", top="#E0C2FF", bottom=False)
    knob(mb, 0, 0, 7.72, 0.28, "#E0C2FF", n=8, top="#FAD940")
    for (x, y, z), col, tip in zip(TIPS[:4], ["#D64C6B", "#D64C6B", "#7A4FC9", "#7A4FC9"], ["#F0B8C0", "#F0B8C0", "#CDB7E6", "#CDB7E6"]):
        rootx, rooty = x * 0.62, y * 0.62
        elbow = (x * 0.86, y * 0.86, z - 0.9)
        limb(mb, (rootx, rooty, z - 2.0), elbow, 0.5, 0.36, 6, col, cap=False)
        limb(mb, elbow, (x, y, z), 0.36, 0.2, 6, tip, cap=False)
        knob(mb, x, y, z, 0.28, tip, n=8, top="#FAD940")
    for (x, y, z) in TIPS[4:]:
        limb(mb, (x * 0.35, y * 0.35, z - 1.7), (x, y, z), 0.3, 0.14, 5, "#9A7FD6", cap=False)
        knob(mb, x, y, z, 0.2, "#E0C2FF", n=6, top="#B859FF")
    # Polyps round the trunk, above the bumper line.
    pal = ["#F28C26", "#FAD940", "#B859FF", "#FF2BD6", "#22E6FF"]
    for i in range(15):
        z = 1.6 + hash01(i, 1) * 4.8
        t = hash01(i, 2) * TAU
        r = 2.42 - (z - 1.6) * 0.17
        knob(mb, r * math.cos(t), r * math.sin(t), z, 0.15 + hash01(i, 3) * 0.1, pal[i % len(pal)], n=5)


# ------------------------------------------------------------------ jellyfish
def jelly(mb):
    """3.2 x 3.2 x 5: a bell over trailing tentacles. In game it wears one see-through glow, so the shape is everything."""
    prof = [(0.01, 4.1), (0.5, 3.9), (1.2, 3.25), (1.6, 3.0), (1.55, 3.45), (1.25, 4.2), (0.7, 4.8), (0.01, 5.0)]
    F.revolve(mb, prof, 12, ["#7A3CFF", "#7A3CFF", "#B859FF", "#22E6FF", "#22E6FF", "#BFF3FF", "#D2FCFF"])
    for i in range(8):
        t = TAU * i / 8 + 0.2
        pts = []
        for s in range(5):
            f = s / 4.0
            sway = 0.34 * math.sin(f * 5.0 + i * 1.3) * f
            r = 1.22 - 0.25 * f
            pts.append((r * math.cos(t) + sway * -math.sin(t), r * math.sin(t) + sway * math.cos(t), 3.15 - f * (3.15 if i % 3 == 0 else 2.55)))
        for s in range(4):
            limb(mb, pts[s], pts[s + 1], 0.07 - s * 0.012, 0.055 - s * 0.012, 3, "#BFF3FF", cap=s == 3)
    # The frilly arms under the middle.
    for i in range(4):
        t = TAU * i / 4 + 0.6
        p0 = (0.28 * math.cos(t), 0.28 * math.sin(t), 3.8)
        p1 = (0.5 * math.cos(t + 0.5), 0.5 * math.sin(t + 0.5), 2.75)
        p2 = (0.26 * math.cos(t + 1.0), 0.26 * math.sin(t + 1.0), 1.7)
        limb(mb, p0, p1, 0.17, 0.13, 5, "#FF2BD6", cap=False)
        limb(mb, p1, p2, 0.13, 0.05, 5, "#F2268C")


# ------------------------------------------------------------------ black smoker
ROCK = ["#1F1F24", "#26262E", "#2A2A2E", "#3A3C41", "#45454A", "#4A4E54"]


def vent(mb):
    """8 x 8 x 12: a mineral mound, a tall chimney with its mouth at (0, 0, 12), two lesser ones, tube worms round them."""
    mound = [(4.0, 0.0), (3.35, 0.75), (2.6, 1.3), (1.8, 2.0), (1.2, 2.5)]
    F.revolve(mb, mound, 16, [ROCK[3], ROCK[1], ROCK[4], ROCK[2]])
    hot = "#FF591A"
    main = [(2.4, 1.28), (3.6, 1.1), (5.0, 0.98), (6.4, 0.86), (7.8, 0.72), (9.2, 0.62), (10.6, 0.58), (11.4, 0.74), (12.0, 0.8)]
    def band(k, i):
        if k == 5 and i % 2 == 0:
            return "#C9661A"
        if k >= 6:
            return ROCK[5] if i % 3 else "#E8502A"
        return ROCK[(k * 2 + i) % 4]
    rings = lumpy_tube(mb, 0, 0, main, 10, band, salt=2.1, lump=0.1)
    # The mouth: a glowing throat going down from the lip.
    lip = rings[-1]
    throat = [(0.42 * math.cos(TAU * i / 10), 0.42 * math.sin(TAU * i / 10), 11.2) for i in range(10)]
    for i in range(10):
        j = (i + 1) % 10
        mb.face([lip[i], lip[j], throat[j], throat[i]], hot, hint=(-lip[i][0], -lip[i][1], 1))
    mb.face(throat, "#FFE27A", hint=(0, 0, 1))
    for cx, cy, h, r, salt in ((2.1, -1.2, 8.2, 0.62, 3.3), (-1.9, 1.5, 6.3, 0.54, 5.1)):
        st = [(1.2, r * 1.5), (h * 0.45, r * 1.05), (h * 0.8, r * 0.78), (h, r * 0.9)]
        lumpy_tube(mb, cx, cy, st, 8, lambda k, i: ROCK[(k + i) % 5] if k < 2 or i % 2 else "#C9661A", salt=salt, lump=0.12)
        F.cyl(mb, cx, cy, h, h + 0.02, r * 0.85, r * 0.5, 8, "#E8502A", top=hot, bottom=False)
    for i in range(16):
        t = TAU * i / 16 + hash01(i, 5)
        r = 1.9 + hash01(i, 6) * 1.5
        x, y = r * math.cos(t), r * math.sin(t)
        z0 = 1.15 - (r - 1.9) * 0.6
        h = 1.0 + hash01(i, 7) * 1.1
        limb(mb, (x, y, z0), (x * 1.04, y * 1.04, z0 + h), 0.08, 0.07, 4, "#EFEFEA", cap=False)
        knob(mb, x * 1.04, y * 1.04, z0 + h + 0.12, 0.17, "#E63326", n=5, top="#D62828")


# ------------------------------------------------------------------ the rim
def rim(mb):
    """200 x 200 x 5.8 (z -1.6 .. 4.2 here): the floor's rock lip. Its crest is 3 m above the floor, teeth up to 4.2."""
    n = 72
    Z0 = -1.6
    cols = ["#2A3A47", "#30475C", "#3A444F", "#2A3A47"]
    def prof(i):
        t = TAU * i / n
        crest = 3.0 - 0.3 * (0.5 + 0.5 * wob(t * 3.0, 0.4))
        back = 2.9 - 0.45 * (0.5 + 0.5 * wob(t * 4.0, 1.9))
        return [(92.4, Z0), (92.5, 0.9), (93.1, crest), (96.2, back), (100.0, Z0)]
    for i in range(n):
        j = (i + 1) % n
        pa, pb = prof(i), prof(j)
        t0, t1 = TAU * i / n, TAU * j / n if j else TAU
        tm = (t0 + t1) / 2
        for k in range(4):
            q = [polar(pa[k][0], t0, pa[k][1]), polar(pa[k + 1][0], t0, pa[k + 1][1]), polar(pb[k + 1][0], t1, pb[k + 1][1]), polar(pb[k][0], t1, pb[k][1])]
            hint = (-math.cos(tm), -math.sin(tm), 0.0) if k < 2 else (0.0, 0.0, 1.0) if k == 2 else (math.cos(tm), math.sin(tm), 0.6)
            mb.face(q, cols[(k + (i // 3)) % 4], hint=hint)
    # Teeth of rock, tube sponges, the odd bright anemone along the crest.
    for i in range(46):
        t = TAU * (i + hash01(i, 11) * 0.7) / 46
        r = 93.6 + hash01(i, 12) * 2.4
        x, y = r * math.cos(t), r * math.sin(t)
        h = 3.3 + hash01(i, 13) * 0.75
        kind = i % 4
        if kind in (0, 2):
            F.cyl(mb, x, y, 2.2, h, 0.72 + hash01(i, 14) * 0.5, 0.14, 5, cols[i % 3], rot=hash01(i, 15) * 6, bottom=False)
        elif kind == 1:
            for s in range(3):
                a = t + s * 0.018
                rr = r + (s - 1) * 0.42
                F.cyl(mb, rr * math.cos(a), rr * math.sin(a), 2.2, 3.2 + s * 0.28, 0.24, 0.3, 6, "#7A4FC9" if i % 8 == 1 else "#4AA58E",
                      top="#40335A", rot=s * 0.5, bottom=False)
        else:
            F.cyl(mb, x, y, 2.3, 3.08, 0.26, 0.42, 7, "#D64C6B", bottom=False, top="#F0B8C0")
    F.cyl(mb, 94.5, 0.0, 2.2, 4.2, 0.9, 0.12, 5, cols[1], bottom=False, rot=0.4)


# ------------------------------------------------------------------ the trench round it
def seabed_h(r, t):
    """Height over the lowest point: flat under the rim, then the trench's walls rising far off."""
    if r <= 125:
        return 0.2 + 0.18 * wob(t * 6.0, r * 0.1)
    f = min(1.0, (r - 125.0) / 325.0)
    h = 58.0 * f ** 1.7
    return h + (2.0 + 10.0 * f) * (0.5 + 0.5 * wob(t * 5.0, r * 0.012))


def seabed(mb):
    """900 x 900 x 90: no collider. Its inner lip lies under the floor, and the far walls go off into the fog."""
    n = 48
    edges = [94.0, 108.0, 125.0, 150.0, 185.0, 230.0, 285.0, 345.0, 405.0, 450.0]
    cols = ["#172438", "#172438", "#2A3A47", "#172438", "#30475C", "#2A3A47", "#26262E", "#2A3A47", "#30475C"]
    for k in range(len(edges) - 1):
        for i in range(n):
            j = (i + 1) % n
            t0, t1 = TAU * i / n, TAU * j / n if j else TAU
            # Vertices come from i and j so that the seam closes; the outermost and the innermost keep exact radii.
            q = [polar(edges[k], t0, seabed_h(edges[k], TAU * i / n)), polar(edges[k + 1], t0, seabed_h(edges[k + 1], TAU * i / n)),
                 polar(edges[k + 1], t1, seabed_h(edges[k + 1], TAU * j / n)), polar(edges[k], t1, seabed_h(edges[k], TAU * j / n))]
            mb.face(q, cols[(k + i // 5) % len(cols)], hint=(0, 0, 1))
    # The lowest point, under everything.
    F.cyl(mb, 0.0, 0.0, 0.0, 0.05, 94.0, 93.9, 24, "#172438", bottom=False, top="#172438")
    # Rock spires breaking the skyline.
    for i in range(30):
        t = TAU * (i + hash01(i, 21)) / 30
        r = 150.0 + hash01(i, 22) * 240.0
        x, y = r * math.cos(t), r * math.sin(t)
        base = seabed_h(r, t) - 1.5
        h = 16.0 + hash01(i, 23) * 26.0 + r * 0.03
        w = 6.0 + hash01(i, 24) * 9.0
        F.cyl(mb, x, y, base, min(88.0, base + h * 0.55), w, w * 0.55, 6, ["#26262E", "#2A3A47", "#3A444F"][i % 3], rot=hash01(i, 25) * 6, bottom=False)
        F.cyl(mb, x + w * 0.1, y, min(88.0, base + h * 0.55), min(89.5, base + h), w * 0.5, w * 0.08, 5, "#2A3A47", rot=hash01(i, 26) * 6, bottom=False)
    F.cyl(mb, 0.0, 430.0, seabed_h(430.0, TAU * 0.25) - 2.0, 90.0, 14.0, 1.5, 6, "#26262E", bottom=False)


# ------------------------------------------------------------------ anglerfish
def angler(mb):
    """2.4 x 6 x 3.6, its front +Y: a dark body, a gaping toothed mouth, the lure on its stalk (lit by the code's bulb)."""
    dark, mid, belly = "#1F1F24", "#26262E", "#2A3A47"
    # (y, half width, half height, z of its middle)
    st = [(-2.1, 0.12, 0.16, 0.0), (-1.3, 0.5, 0.72, 0.05), (-0.4, 0.92, 1.25, 0.05), (0.6, 1.02, 1.4, 0.0), (1.5, 0.95, 1.35, -0.08), (2.05, 0.82, 1.18, -0.12)]
    n = 10
    ring = lambda s, i: (s[1] * math.cos(TAU * i / n), s[0], s[3] + s[2] * math.sin(TAU * i / n))
    for k in range(len(st) - 1):
        cy = (st[k][0] + st[k + 1][0]) / 2
        for i in range(n):
            j = (i + 1) % n
            low = math.sin(TAU * (i + 0.5) / n) < -0.3
            mb.face([ring(st[k], i), ring(st[k], j), ring(st[k + 1], j), ring(st[k + 1], i)], belly if low else (dark if (i + k) % 2 else mid),
                    away=(0, cy, st[k][3]))
    # The mouth: a dark red throat closing the head's end.
    mb.face([ring(st[0], i) for i in range(n)], dark, hint=(0, -1, 0))
    m = st[-1]
    inner = (1.55, m[1] * 0.62, m[2] * 0.62, m[3])
    for i in range(n):
        j = (i + 1) % n
        mb.face([ring(m, i), ring(m, j), ring(inner, j), ring(inner, i)], "#6E2330", away=(0, 2.6, m[3]))
    mb.face([ring(inner, i) for i in range(n)], "#5A1618", hint=(0, 1, 0))
    # Teeth round the mouth's rim.
    for i in range(n * 2):
        a = TAU * i / (n * 2)
        if abs(math.cos(a)) > 0.86:
            continue
        x, z = m[1] * 0.94 * math.cos(a), m[3] + m[2] * 0.94 * math.sin(a)
        back = 2.0
        toward = (x * 0.55, back + 0.34, m[3] + (z - m[3]) * 0.55)
        limb(mb, (x, back, z), toward, 0.09, 0.012, 3, "#F2F2ED", cap=False)
    # Eyes.
    for sx in (-1, 1):
        knob(mb, sx * 0.88, 1.28, 0.5, 0.17, "#E8E4D4", n=6, top="#121214")
    # Tail fin, side fins, dorsal spines.
    fin = [(-2.1, 0.12), (-3.0, 1.0), (-2.75, 0.0), (-3.0, -1.0), (-2.1, -0.12)]
    for sx in (-1, 1):
        mb.face([(sx * 0.03, y, z) for y, z in fin], mid, hint=(sx, 0, 0))
    for (y0, z0), (y1, z1) in zip(fin, fin[1:]):
        mb.face([(-0.03, y0, z0), (0.03, y0, z0), (0.03, y1, z1), (-0.03, y1, z1)], dark, away=(0, -2.4, 0))
    for sx in (-1, 1):
        mb.face([(sx * 0.92, 0.5, -0.2), (sx * 1.2, -0.45, 0.18), (sx * 1.18, -0.55, -0.58), (sx * 0.92, 0.0, -0.75)], belly, hint=(sx, 0, 0))
    for i in range(4):
        y = -0.95 + i * 0.5
        zt = 0.05 + (0.62 + i * 0.22)
        limb(mb, (0, y, zt), (0, y - 0.32, zt + 0.5), 0.08, 0.02, 3, dark, cap=False)
    # The lure: a stalk off the brow out over the mouth; its bulb is at y 2.75, z 1.85 (TronAbyssArena.LureLocal).
    a, b, c = (0, 0.75, 1.32), (0, 1.75, 2.1), (0, 2.75, 1.98)
    limb(mb, a, b, 0.07, 0.05, 4, mid, cap=False)
    limb(mb, b, c, 0.05, 0.035, 4, mid, cap=False)
    knob(mb, 0, 2.75, 1.85, 0.25, "#FFE27A", n=8, top="#FFF2BF")
    # The chin barbel takes the body to its lowest point.
    limb(mb, (0, 1.2, -1.3), (0, 1.0, -1.5), 0.06, 0.02, 3, dark, cap=False)


PARTS = [
    ("TronAbyssFloor", floor, (196, 196, 1.0)),
    ("TronAbyssCoral", coral, (6, 6, 8)),
    ("TronAbyssJelly", jelly, (3.2, 3.2, 5)),
    ("TronAbyssVent", vent, (8, 8, 12)),
    ("TronAbyssRim", rim, (200, 200, 5.8)),
    ("TronAbyssSeabed", seabed, (900, 900, 90)),
    ("TronAbyssAngler", angler, (2.4, 6, 3.6)),
]
TRI_MAX = {"TronAbyssFloor": 9000, "TronAbyssSeabed": 9000, "TronAbyssRim": 4000}
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "TronAbyss.blend")
OUT_REPORT = os.path.join(HERE, "TronAbyss_report.json")


def main():
    A.new_scene()
    objs = []
    for key, fn, dims in PARTS:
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
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        rep.append({"key": key, "target": list(dims), "raw": [round(v, 2) for v in raw], "tris": tris,
                    "tris_ok": tris <= TRI_MAX.get(key, 1500), "uv_in_cells": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)
    print("REPORT_WRITTEN", OUT_REPORT)


if __name__ == "__main__":
    main()
