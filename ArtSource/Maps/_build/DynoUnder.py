# -*- coding: utf-8 -*-
# DynoUnder.py - DYNO: Yeralti Tuning Garaji (kodla kurulan salonun parcalari, FBX)
# Calistir: blender -b --factory-startup --python ArtSource/Maps/_build/DynoUnder.py
# Cikti: Assets/_Game/Art/Resources/Party/DynoUnder*.fbx, ArtSource/Maps/DynoUnder.blend, ArtSource/Maps/_build/DynoUnder_report.json
# Olculer (X, Y, Z) = Unity'de kutunun (x, z, y) boyutu; Blender X -> Unity x, Y -> z, Z -> y (ArenaKit.Dress).
# Kurallar: ayni duzlemde ust uste binen yuz yok; yuzeye konan seyler en az 4 mm onde; gizli yuz yok.
import bpy, math, os, sys, json, random

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.abspath(os.path.join(HERE, "..", "..", "Party", "_build")))
import build_bomb_factory as F  # noqa: E402

A = F.A
b2, cyl, pprism, revolve, beam = F.b2, F.cyl, F.pprism, F.revolve, F.beam

C = {
    "floor": ["#2F2C2A", "#2D2B29", "#333339", "#33333B", "#29292E"], "rubber": "#141417", "rubber2": "#1A1A1C", "oil": "#1F1D1C",
    "blk": ["#55555B", "#5A5A60", "#62626A", "#6B6B70", "#4A4D55"], "blk_d": ["#45423D", "#3A3A40", "#4A4D55"],
    "slab": ["#3A3A40", "#45423D", "#4A4D55"], "slab_d": "#232428",
    "navy": "#2F4468", "plum": "#40335A", "wine": "#6E2330",
    "yellow": "#F5CC1A", "black": "#18181A", "ink": "#121214", "orange": "#FFA81F", "red": "#CC1F1A", "red_d": "#9E2E24",
    "steel": "#8E949B", "steel_l": "#B6BDC4", "steel_m": "#5A5F66", "steel_d": "#3A3C41", "steel_dd": "#2A2A2E", "duct": "#7C828A",
    "rust": "#8C3D24", "rust2": "#A65C2A", "copper": "#C9661A", "white": "#F2F2ED", "cream": "#E8E4D4",
    "screen": ["#172438", "#121214", "#1F1F24"], "lit": "#FFF2BF", "lamp": "#FFE27A", "glass": "#3B4F60",
    "n_pink": "#FF2BD6", "n_cyan": "#22E6FF", "n_purple": "#B859FF", "n_rose": "#F2268C", "n_violet": "#7A3CFF", "n_orange": "#FF591A", "n_blue": "#4D99FF",
    "tarp": "#3E8A48", "tarp_d": "#4E5E48", "tarp_l": "#56603A", "wood": "#5E4A36", "blue": "#264CB2", "cone": "#2B2D33", "cone2": "#1F1F24", "cab": "#26262E",
}


def rf(mb, ax, s, c, u0, u1, v0, v1, col):
    """An axis-aligned rectangle on plane ax=c, facing sign s (x: u=y v=z; y: u=x v=z; z: u=x v=y)."""
    if u1 - u0 < 1e-6 or v1 - v0 < 1e-6:
        return
    if ax == "x":
        pts, n = [(c, u0, v0), (c, u1, v0), (c, u1, v1), (c, u0, v1)], (s, 0, 0)
    elif ax == "y":
        pts, n = [(u0, c, v0), (u1, c, v0), (u1, c, v1), (u0, c, v1)], (0, s, 0)
    else:
        pts, n = [(u0, v0, c), (u1, v0, c), (u1, v1, c), (u0, v1, c)], (0, 0, s)
    mb.face(pts, col, hint=n)


def pipe_y(mb, cx, cz, y0, y1, r, n, col):
    """A pipe along Y, open at both ends (the next tile carries it on)."""
    ring = [(cx + r * math.cos(2 * math.pi * i / n), cz + r * math.sin(2 * math.pi * i / n)) for i in range(n)]
    for i in range(n):
        j = (i + 1) % n
        mb.face([(ring[i][0], y0, ring[i][1]), (ring[j][0], y0, ring[j][1]), (ring[j][0], y1, ring[j][1]), (ring[i][0], y1, ring[i][1])],
                col, away=(cx, (y0 + y1) / 2, cz))


def miter(pts, w, closed):
    """Left and right offset points of a polyline (u, v), half width w, mitred at the bends."""
    n = len(pts)
    L, R = [], []
    for i in range(n):
        p = pts[i]
        a = pts[(i - 1) % n] if (closed or i > 0) else p
        b = pts[(i + 1) % n] if (closed or i < n - 1) else p
        d0 = (p[0] - a[0], p[1] - a[1])
        d1 = (b[0] - p[0], b[1] - p[1])
        l0 = math.hypot(*d0) or 1.0
        l1 = math.hypot(*d1) or 1.0
        d0 = (d0[0] / l0, d0[1] / l0) if (closed or i > 0) else (d1[0] / l1, d1[1] / l1)
        d1 = (d1[0] / l1, d1[1] / l1) if (closed or i < n - 1) else d0
        t = (d0[0] + d1[0], d0[1] + d1[1])
        lt = math.hypot(*t) or 1.0
        t = (t[0] / lt, t[1] / lt)
        nx, ny = -t[1], t[0]
        k = max(0.55, nx * (-d0[1]) + ny * d0[0])
        L.append((p[0] + nx * w / k, p[1] + ny * w / k))
        R.append((p[0] - nx * w / k, p[1] - ny * w / k))
    return L, R


def tube(mb, pts, w, y0, y1, col, closed=False):
    """A neon tube drawn in the XZ plane: a mitred ribbon at y1 facing +Y with its two side walls back to y0 (no overlaps)."""
    L, R = miter(pts, w, closed)
    n = len(pts)
    for i in range(n if closed else n - 1):
        j = (i + 1) % n
        mb.face([(L[i][0], y1, L[i][1]), (R[i][0], y1, R[i][1]), (R[j][0], y1, R[j][1]), (L[j][0], y1, L[j][1])], col, hint=(0, 1, 0))
        c = ((pts[i][0] + pts[j][0]) / 2, (y0 + y1) / 2, (pts[i][1] + pts[j][1]) / 2)
        for S in (L, R):
            mb.face([(S[i][0], y0, S[i][1]), (S[j][0], y0, S[j][1]), (S[j][0], y1, S[j][1]), (S[i][0], y1, S[i][1])], col, away=c)
    if not closed:
        for k in (0, n - 1):
            c = (pts[k - 1 if k else 1][0], (y0 + y1) / 2, pts[k - 1 if k else 1][1])
            mb.face([(L[k][0], y0, L[k][1]), (R[k][0], y0, R[k][1]), (R[k][0], y1, R[k][1]), (L[k][0], y1, L[k][1])], col, away=c)


def ribbon_x(mb, x, pts, w, col):
    """A flat painted ribbon on a wall plane x = const facing +X (pts are (y, z)), mitred so it never overlaps itself."""
    L, R = miter(pts, w, False)
    for i in range(len(pts) - 1):
        mb.face([(x, L[i][0], L[i][1]), (x, R[i][0], R[i][1]), (x, R[i + 1][0], R[i + 1][1]), (x, L[i + 1][0], L[i + 1][1])], col, hint=(1, 0, 0))


def poly_y(mb, y, pts, col):
    """A flat polygon facing +Y (pts are (x, z))."""
    mb.face([(p[0], y, p[1]) for p in pts], col, hint=(0, 1, 0))


# ---------------------------------------------------------------- floor, walls, ceiling

def floor(mb):
    """A floor tile: 22.4 wide, 5.3 long; concrete top at z = 0 with stains, tyre streaks, the aisle's yellow lanes, a curb at each wall."""
    R = random.Random(11)
    xs = [-11.2 + 22.4 * i / 10 for i in range(11)]
    ys = [-2.65 + 5.3 * j / 3 for j in range(4)]
    for i in range(10):
        for j in range(3):
            rf(mb, "z", 1, 0.0, xs[i], xs[i + 1], ys[j], ys[j + 1], R.choice(C["floor"]))
    # the aisle's lanes (+12 mm) and the drain in the middle
    for s in (-1, 1):
        b2(mb, s * 2.35 - 0.07, s * 2.35 + 0.07, -2.65, 2.65, 0.0, 0.012, C["yellow"], skip=("-z", "+y", "-y"))
    b2(mb, -0.3, 0.3, -0.55, 0.55, 0.0, 0.014, C["steel_d"], skip=("-z",))
    for k in range(5):
        b2(mb, -0.24, 0.24, -0.44 + k * 0.2, -0.36 + k * 0.2, 0.014, 0.02, C["ink"], skip=("-z",))
    # tyre streaks across the aisle (+6 mm), oil spots (+8 mm)
    for y, x0, x1 in ((-1.7, -2.6, -0.5), (-1.25, -2.4, -0.2), (1.1, 0.5, 2.7), (1.55, 0.3, 2.45)):
        tube_pts = [(x0, y), ((x0 + x1) / 2, y + 0.14), (x1, y - 0.03)]
        L, Rr = miter(tube_pts, 0.1, False)
        for i in range(2):
            mb.face([(L[i][0], L[i][1], 0.006), (Rr[i][0], Rr[i][1], 0.006), (Rr[i + 1][0], Rr[i + 1][1], 0.006), (L[i + 1][0], L[i + 1][1], 0.006)],
                    C["rubber"], hint=(0, 0, 1))
    for cx, cy, r in ((-8.8, 1.3, 0.55), (7.1, -1.4, 0.7), (-4.9, -0.2, 0.35), (4.6, 0.6, 0.3)):
        pts = F.octagon(cx, cy, r, 9, rot=0.3)
        mb.face([(p[0], p[1], 0.008) for p in pts], C["oil"], hint=(0, 0, 1))
    # the curbs at the walls
    for s in (-1, 1):
        x0, x1 = sorted((s * 10.9, s * 11.2))
        b2(mb, x0, x1, -2.65, 2.65, 0.0, 0.06, C["steel_d"], skip=("-z", "+y", "-y"))


def wall(mb, tag):
    """A side wall tile: surface at x = 0 facing +X, 5.3 long, 9.4 high, up to 0.25 of relief (pipes)."""
    R = random.Random(23 + tag)
    Y0, Y1 = -2.65, 2.65
    # a hazard band along the floor, its surface 2 cm out
    rows = 22
    h = (9.4 - 0.5) / rows
    for r in range(rows):
        z0 = 0.5 + r * h
        off = 0.0 if r % 2 == 0 else 0.55
        brk = [Y0] + [Y0 + off + 1.1 * k for k in range(0 if off else 1, 6) if Y0 < Y0 + off + 1.1 * k < Y1] + [Y1]
        for i in range(len(brk) - 1):
            if r in (4, 5):
                col = C["navy"] if r == 4 else C["plum"]
            else:
                col = R.choice(C["blk"]) if z0 > 3.0 or R.random() < 0.7 else R.choice(C["blk_d"])
            rf(mb, "x", 1, 0.0, brk[i], brk[i + 1], z0, z0 + h, col)
    n = 8
    for k in range(n):
        y0 = Y0 + (Y1 - Y0) * k / n
        y1 = Y0 + (Y1 - Y0) * (k + 1) / n
        rf(mb, "x", 1, 0.02, y0, y1, 0.0, 0.5, C["yellow"] if k % 2 else C["black"])
    mb.face([(0, Y0, 0.5), (0.02, Y0, 0.5), (0.02, Y1, 0.5), (0, Y1, 0.5)], C["black"], hint=(0, 0, 1))
    # pipes under the ceiling, a thin conduit at knee height; open ends: the next tile carries them on
    pipe_y(mb, 0.13, 8.45, Y0, Y1, 0.12, 8, C["rust"])
    pipe_y(mb, 0.09, 8.05, Y0, Y1, 0.08, 8, C["copper"])
    pipe_y(mb, 0.05, 1.32, Y0, Y1, 0.03, 6, C["steel_m"])
    for y in (-1.6, 1.6):
        b2(mb, 0.0, 0.25, y - 0.05, y + 0.05, 7.92, 8.62, C["steel_d"], skip=("-x",))
    jy = -1.0 if tag == 0 else 0.9
    b2(mb, 0.0, 0.11, jy - 0.16, jy + 0.16, 1.14, 1.5, C["steel_d"], skip=("-x",))
    b2(mb, 0.0, 0.05, jy - 0.02, jy + 0.02, 1.5, 2.2, C["steel_m"], skip=("-x", "-z"))
    # the tag on the second tile
    if tag == 1:
        ribbon_x(mb, 0.005, [(-1.9, 2.6), (-1.5, 3.3), (-1.2, 2.5), (-0.8, 3.2), (-0.4, 2.55), (0.1, 3.05)], 0.06, C["n_pink"])
        ribbon_x(mb, 0.009, [(-1.7, 2.3), (-0.6, 2.42), (0.4, 2.28)], 0.04, C["n_cyan"])
    else:
        # damp running down from a pipe
        ribbon_x(mb, 0.005, [(1.1, 7.8), (1.15, 6.4), (1.05, 5.1)], 0.13, C["blk_d"][1])


def wall_a(mb):
    wall(mb, 0)


def wall_b(mb):
    wall(mb, 1)


def end_wall(mb):
    """The wall behind the screen: surface at y = 0 facing +Y, 22.4 wide, 9.4 high."""
    R = random.Random(5)
    X0, X1 = -11.2, 11.2
    rows = 11
    h = (9.4 - 0.5) / rows
    for r in range(rows):
        z0 = 0.5 + r * h
        off = 0.0 if r % 2 == 0 else 1.2
        brk = [X0] + [X0 + off + 2.4 * k for k in range(0, 10) if X0 < X0 + off + 2.4 * k < X1] + [X1]
        for i in range(len(brk) - 1):
            rf(mb, "y", 1, 0.0, brk[i], brk[i + 1], z0, z0 + h, R.choice(C["blk_d"] + C["blk"][:2]))
    for k in range(32):
        x0 = X0 + (X1 - X0) * k / 32
        x1 = X0 + (X1 - X0) * (k + 1) / 32
        rf(mb, "y", 1, 0.02, x0, x1, 0.0, 0.5, C["yellow"] if k % 2 else C["black"])
    mb.face([(X0, 0, 0.5), (X1, 0, 0.5), (X1, 0.02, 0.5), (X0, 0.02, 0.5)], C["black"], hint=(0, 0, 1))
    # conduit over the screen, cable trunks down the sides
    b2(mb, X0 + 0.3, X1 - 0.3, 0.0, 0.22, 8.75, 8.95, C["steel_d"], skip=("-y",))
    for s in (-1, 1):
        x0, x1 = sorted((s * 10.75, s * 10.95))
        b2(mb, x0, x1, 0.0, 0.14, 0.52, 8.7, C["steel_m"], skip=("-y",))


def back_wall(mb):
    """The back wall with the roller door up the ramp: surface y = 0, facing +Y."""
    R = random.Random(9)
    X0, X1, Dx, Dz = -11.2, 11.2, 4.2, 5.2
    rows = 11
    h = (9.4 - 0.5) / rows
    for r in range(rows):
        z0 = 0.5 + r * h
        z1 = z0 + h
        off = 0.0 if r % 2 == 0 else 1.2
        brk = [X0] + [X0 + off + 2.4 * k for k in range(0, 10) if X0 < X0 + off + 2.4 * k < X1] + [X1]
        for i in range(len(brk) - 1):
            col = R.choice(C["blk"])
            a, b = brk[i], brk[i + 1]
            if z0 >= Dz:
                rf(mb, "y", 1, 0.0, a, b, z0, z1, col)
            else:
                # stops at the door's opening
                if a < -Dx:
                    rf(mb, "y", 1, 0.0, a, min(b, -Dx), z0, min(z1, Dz), col)
                if b > Dx:
                    rf(mb, "y", 1, 0.0, max(a, Dx), b, z0, min(z1, Dz), col)
                if z1 > Dz:
                    rf(mb, "y", 1, 0.0, max(a, -Dx), min(b, Dx), Dz, z1, col)
    # hazard band, broken by the door
    for k in range(32):
        x0 = X0 + (X1 - X0) * k / 32
        x1 = X0 + (X1 - X0) * (k + 1) / 32
        if x1 <= -Dx or x0 >= Dx:
            rf(mb, "y", 1, 0.02, x0, x1, 0.0, 0.5, C["yellow"] if k % 2 else C["black"])
    # the roller door, 12 cm back into a frame that stands out
    for k in range(14):
        z0 = Dz * k / 14
        rf(mb, "y", 1, -0.12, -Dx, Dx, z0, z0 + Dz / 14 - 0.03, C["steel_m"] if k % 2 else "#4A4F57")
        rf(mb, "y", 1, -0.135, -Dx, Dx, z0 + Dz / 14 - 0.03, z0 + Dz / 14, C["steel_dd"])
    for s in (-1, 1):
        x0, x1 = sorted((s * Dx, s * (Dx + 0.4)))
        b2(mb, x0, x1, -0.14, 0.32, 0.0, Dz + 0.4, C["yellow"] if s > 0 else C["orange"], skip=("-z",))
    b2(mb, -Dx, Dx, -0.14, 0.32, Dz, Dz + 0.4, C["steel_d"], skip=("+x", "-x"))
    # a steel side door and a vent; big painted level mark
    b2(mb, -9.0, -7.7, 0.0, 0.1, 0.0, 2.3, C["red_d"], skip=("-y", "-z"))
    b2(mb, -8.0, -7.86, 0.1, 0.16, 1.05, 1.17, C["steel_l"], skip=("-y",))
    b2(mb, 7.2, 8.8, 0.0, 0.14, 2.6, 3.4, C["steel_d"], skip=("-y",))
    for k in range(5):
        b2(mb, 7.3, 8.7, 0.14, 0.18, 2.68 + k * 0.14, 2.76 + k * 0.14, C["ink"], skip=("-y",))
    # conduit across the top
    pipe_x = [(X0, X1)]
    for x0, x1 in pipe_x:
        n = 8
        for i in range(n):
            a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            mb.face([(x0, 0.12 + 0.1 * math.cos(a0), 8.5 + 0.1 * math.sin(a0)), (x0, 0.12 + 0.1 * math.cos(a1), 8.5 + 0.1 * math.sin(a1)),
                     (x1, 0.12 + 0.1 * math.cos(a1), 8.5 + 0.1 * math.sin(a1)), (x1, 0.12 + 0.1 * math.cos(a0), 8.5 + 0.1 * math.sin(a0))],
                    C["rust"], away=(0, 0.12, 8.5))


def ceiling(mb):
    """A ceiling tile: underside of the slab at z = 0.9, a cross beam down to z = 0.15, ducts and trays below."""
    R = random.Random(31)
    xs = [-11.2 + 22.4 * i / 6 for i in range(7)]
    ys = [-2.65, -0.4, 0.4, 2.65]
    for i in range(6):
        for j in (0, 2):
            rf(mb, "z", -1, 0.9, xs[i], xs[i + 1], ys[j], ys[j + 1], R.choice(C["slab"]))
    # the cross beam
    b2(mb, -11.2, 11.2, -0.4, 0.4, 0.15, 0.9, C["slab_d"], skip=("+x", "-x", "+z"))
    # the two long ducts over the bays, passing under the beam
    for s in (-1, 1):
        x0, x1 = sorted((s * 6.2, s * 7.4))
        b2(mb, x0, x1, -2.65, 2.65, 0.0, 0.14, C["duct"], skip=("+y", "-y"))
        for y in (-1.8, 1.8):
            b2(mb, x0 + 0.05, x1 - 0.05, y - 0.03, y + 0.03, 0.14, 0.9, C["steel_d"], skip=("+z", "-z"))
    # the cable tray along the aisle
    b2(mb, -0.3, 0.3, -2.65, 2.65, 0.1, 0.14, C["steel_d"], skip=("+y", "-y"))


def column(mb):
    """A square pillar with chamfered corners, hazard wrap at the foot, a painted band."""
    w, c = 0.4, 0.06
    ring = [(w - c, -w), (w, -w + c), (w, w - c), (w - c, w), (-w + c, w), (-w, w - c), (-w, -w + c), (-w + c, -w)]
    def band(z0, z1, colf):
        for i in range(8):
            j = (i + 1) % 8
            mb.face([(ring[i][0], ring[i][1], z0), (ring[j][0], ring[j][1], z0), (ring[j][0], ring[j][1], z1), (ring[i][0], ring[i][1], z1)],
                    colf(i), away=(0, 0, (z0 + z1) / 2))
    n = 6
    for k in range(n):
        z0 = 1.2 * k / n
        z1 = 1.2 * (k + 1) / n
        band(z0, z1, lambda i: (C["yellow"] if (k + i) % 2 else C["black"]))
    band(1.2, 2.6, lambda i: C["blk"][3])
    band(2.6, 3.2, lambda i: C["wine"])
    band(3.2, 9.4, lambda i: C["blk"][i % 3])


# ---------------------------------------------------------------- the bay

def bay(mb):
    """The dyno plate: 4.6 wide, 7.6 long, top at 0.28, a pit for the rollers (model y = car z - 0.6), rails either side."""
    X, Y0, Y1 = 2.3, -3.8, 3.8
    PX, PY0, PY1 = 1.5, -3.0, 1.8
    T = 0.28
    # slopes up onto the plate on the long sides
    sl = 0.22
    for s in (-1, 1):
        x0, x1 = s * (X - sl), s * X
        mb.face([(x0, Y0, T), (x1, Y0, 0.0), (x1, Y1, 0.0), (x0, Y1, T)], C["steel_d"], hint=(s * 0.3, 0, 1))
    # ends: closed down to the floor
    for s, y in ((-1, Y0), (1, Y1)):
        mb.face([(-X, y, 0.0), (X, y, 0.0), (X - sl, y, T), (-X + sl, y, T)], C["steel_dd"], hint=(0, s, 0))
    # the top: diamond plate cells round the pit
    R = random.Random(3)
    tones = ["#4A4F57", "#4A5560", "#525459", "#595961"]
    xs = [-X + sl, -PX, -0.75, 0.0, 0.75, PX, X - sl]
    ys = [Y0, Y0 + 0.4, PY0, -1.8, -0.6, 0.6, PY1, 2.6, Y1]
    for i in range(len(xs) - 1):
        for j in range(len(ys) - 1):
            inside = xs[i] >= -PX and xs[i + 1] <= PX and ys[j] >= PY0 and ys[j + 1] <= PY1
            if not inside:
                rf(mb, "z", 1, T, xs[i], xs[i + 1], ys[j], ys[j + 1], R.choice(tones))
    # the pit: floor and walls
    rf(mb, "z", 1, 0.1, -PX, PX, PY0, PY1, C["ink"])
    rf(mb, "y", 1, PY0, -PX, PX, 0.1, T, C["steel_dd"])
    rf(mb, "y", -1, PY1, -PX, PX, 0.1, T, C["steel_dd"])
    rf(mb, "x", 1, -PX, PY0, PY1, 0.1, T, C["steel_dd"])
    rf(mb, "x", -1, PX, PY0, PY1, 0.1, T, C["steel_dd"])
    # the guide rails, standing a little proud
    for s in (-1, 1):
        x0, x1 = sorted((s * 1.72, s * 1.86))
        b2(mb, x0, x1, PY0, PY1, T, 0.34, C["steel"], top=C["steel_l"], skip=("-z",))
    # chevrons on the plate's nose (+6 mm), the fan's foot plate stays clear
    for k in range(5):
        x = -1.75 + k * 0.72
        mb.face([(x, 2.0, T + 0.006), (x + 0.3, 2.0, T + 0.006), (x + 0.48, 2.3, T + 0.006), (x + 0.18, 2.3, T + 0.006)], C["yellow"], hint=(0, 0, 1))
    # the rear: a stop block either side
    for s in (-1, 1):
        x0, x1 = sorted((s * 0.75, s * 1.35))
        b2(mb, x0, x1, -3.5, -3.2, T, 0.34, C["red_d"], skip=("-z",))


def roller(mb):
    """A dyno drum along X: facets in two tones so its spin shows, a red band each end, axle stubs."""
    n, r, L = 12, 0.23, 2.4
    bands = [(-1.2, -1.05, "red"), (-1.05, 1.05, None), (1.05, 1.2, "red")]
    for x0, x1, kind in bands:
        for i in range(n):
            a0 = 2 * math.pi * i / n
            a1 = 2 * math.pi * (i + 1) / n
            col = C["red"] if kind else (C["steel_l"] if i % 3 == 0 else C["steel_m"])
            mb.face([(x0, r * math.cos(a0), r * math.sin(a0)), (x0, r * math.cos(a1), r * math.sin(a1)),
                     (x1, r * math.cos(a1), r * math.sin(a1)), (x1, r * math.cos(a0), r * math.sin(a0))], col, away=(0.5 * (x0 + x1), 0, 0))
    for s in (-1, 1):
        mb.face([(s * L / 2, r * math.cos(2 * math.pi * i / n), r * math.sin(2 * math.pi * i / n)) for i in range(n)], C["steel_d"], hint=(s, 0, 0))


def fan(mb):
    """The cooling fan's stand: a shroud on two legs and a foot; the rotor sits at z = 0.85."""
    W, D, Rr, Rc = 0.8, 0.35, 0.56, 0.85
    n = 16
    # the shroud ring: outside, inside, front and back annuli
    Ro = 0.66
    for i in range(n):
        a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        c0, s0, c1, s1 = math.cos(a0), math.sin(a0), math.cos(a1), math.sin(a1)
        mb.face([(Ro * c0, -D, Rc + Ro * s0), (Ro * c1, -D, Rc + Ro * s1), (Ro * c1, D, Rc + Ro * s1), (Ro * c0, D, Rc + Ro * s0)], C["steel_d"],
                away=(0, 0, Rc))
        mb.face([(Rr * c0, -D, Rc + Rr * s0), (Rr * c1, -D, Rc + Rr * s1), (Rr * c1, D, Rc + Rr * s1), (Rr * c0, D, Rc + Rr * s0)], C["steel_dd"],
                hint=(-c0, 0, -s0))
        for y, sgn in ((D, 1), (-D, -1)):
            mb.face([(Rr * c0, y, Rc + Rr * s0), (Rr * c1, y, Rc + Rr * s1), (Ro * c1, y, Rc + Ro * s1), (Ro * c0, y, Rc + Ro * s0)],
                    C["orange"] if i % 4 == 0 else C["steel_m"], hint=(0, sgn, 0))
    # foot and legs
    b2(mb, -W, W, -0.35, 0.35, 0.0, 0.1, C["steel_dd"], skip=("-z",))
    for s in (-1, 1):
        x0, x1 = sorted((s * 0.3, s * 0.55))
        b2(mb, x0, x1, -0.16, 0.16, 0.1, 0.32, C["steel_m"], skip=("-z", "+z"))
    # a grille of three bars at the car's side
    for z in (Rc - 0.3, Rc, Rc + 0.3):
        hw = math.sqrt(Rr * Rr - (z - Rc) ** 2) + 0.02
        b2(mb, -hw, hw, -D - 0.03, -D, z - 0.012, z + 0.012, C["steel_l"], skip=("+y",))
    # the top lifts to Z 1.51
    b2(mb, -0.12, 0.12, -0.08, 0.08, Rc + Ro - 0.02, Rc + Ro + 0.0, C["yellow"], skip=("-z",))


def rotor(mb):
    """Five blades and a hub, axis along Y (Unity z). Bright tips so the spin reads."""
    H = 0.08
    for i in range(5):
        a = 2 * math.pi * i / 5
        def P(r, da):
            return (r * math.cos(a + da), r * math.sin(a + da))
        pts = [P(0.12, -0.5), P(0.5, -0.2), P(0.5, 0.28), P(0.12, 0.5)]
        y0 = -0.04 + 0.016 * i - 0.03
        # each blade a thin slab: top and bottom faces at their own y, so none shares a plane
        mb.face([(p[0], y0 + 0.05, p[1]) for p in pts], C["orange"] if i == 0 else C["steel_l"], hint=(0, 1, 0))
        mb.face([(p[0], y0, p[1]) for p in pts], C["steel_m"], hint=(0, -1, 0))
    n = 8
    ring = [(0.13 * math.cos(2 * math.pi * k / n), 0.13 * math.sin(2 * math.pi * k / n)) for k in range(n)]
    for k in range(n):
        j = (k + 1) % n
        mb.face([(ring[k][0], -H, ring[k][1]), (ring[j][0], -H, ring[j][1]), (ring[j][0], H, ring[j][1]), (ring[k][0], H, ring[k][1])], C["red"], away=(0, 0, 0))
    mb.face([(p[0], H, p[1]) for p in ring], C["steel_l"], hint=(0, 1, 0))
    mb.face([(p[0], -H, p[1]) for p in ring], C["steel_d"], hint=(0, -1, 0))
    # the blades' reach defines the box: tip plates at 0.5
    b2(mb, -0.5, -0.48, -0.02, 0.02, -0.03, 0.03, C["steel_l"], skip=())


# ---------------------------------------------------------------- neon, posters

def neon_board(mb):
    """The sign's dark board with its brackets and the transformer: board front y = 0.06; tubes go in front of it in code."""
    W, H = 2.2, 1.0
    b2(mb, -W, W, -0.06, 0.06, -H, H, C["steel_dd"], top=C["steel_d"], skip=("-y",))


def tube_a(mb):
    """The neon frame: a rounded rectangle and two speed lines."""
    W, H, c = 1.95, 0.75, 0.16
    frame = [(W - c, H), (W, H - c), (W, -H + c), (W - c, -H), (-W + c, -H), (-W, -H + c), (-W, H - c), (-W + c, H)]
    tube(mb, frame, 0.03, -0.03, 0.03, "#FF2BD6", closed=True)
    tube(mb, [(-1.7, -0.55), (1.7, -0.55)], 0.022, -0.03, 0.03, "#FF2BD6")


def tube_b(mb):
    """The turbo snail, a lightning bolt and a piston, all in one tube colour."""
    pts = []
    cx, cz = -1.0, 0.1
    for i in range(30):
        t = i / 29
        a = t * 3.1 * math.pi * 2
        r = 0.08 + 0.46 * t
        pts.append((cx + r * math.cos(a), cz + r * math.sin(a)))
    tube(mb, pts + [(-0.4, 0.5), (-0.34, 0.62)], 0.022, -0.03, 0.03, "#22E6FF")
    bolt = [(0.22, 0.62), (-0.12, 0.08), (0.14, 0.08), (-0.2, -0.46)]
    tube(mb, bolt, 0.03, -0.03, 0.03, "#22E6FF")
    px = 1.05
    tube(mb, [(px - 0.42, 0.6), (px + 0.42, 0.6), (px + 0.42, 0.12), (px - 0.42, 0.12)], 0.024, -0.03, 0.03, "#22E6FF", closed=True)
    tube(mb, [(px, 0.085), (px, -0.245)], 0.024, -0.03, 0.03, "#22E6FF")
    tube(mb, [(px - 0.16, -0.44), (px + 0.16, -0.44), (px + 0.16, -0.28), (px - 0.16, -0.28)], 0.02, -0.03, 0.03, "#22E6FF", closed=True)
    # small dashes keep the box symmetric about the sign's middle
    for s in (-1, 1):
        tube(mb, [(s * 1.8, 0.66), (s * 1.8, 0.5)], 0.022, -0.03, 0.03, "#22E6FF")
        tube(mb, [(s * 1.8, -0.66), (s * 1.8, -0.5)], 0.022, -0.03, 0.03, "#22E6FF")


def poster_base(mb, col):
    W, H = 0.6, 0.85
    rf(mb, "y", 1, 0.0, -W, W, -H, H, col)
    rf(mb, "y", -1, -0.006, -W, W, -H, H, C["slab_d"])  # (thin back, off the wall)
    # tape at the corners (+12 mm)
    for sx in (-1, 1):
        for sz in (-1, 1):
            x, z = sx * (W - 0.11), sz * (H - 0.11)
            d = 0.05
            mb.face([(x - d, 0.012, z - d * sx * sz), (x + d, 0.012, z + d * sx * sz), (x + d - 0.035, 0.012, z + d * sx * sz + 0.035), (x - d - 0.035, 0.012, z - d * sx * sz + 0.035)],
                    C["cream"], hint=(0, 1, 0))
    # a sliver to fix the depth of the box
    b2(mb, W - 0.02, W, 0.012, 0.024, -H, -H + 0.02, col, skip=("-y",))


def poster_a(mb):
    """A retro sun over a low car."""
    W, H = 0.6, 0.85
    poster_base(mb, C["plum"])
    # the sun in bands (+4 mm)
    n = 14
    cx, cz, r = 0.0, 0.12, 0.42
    bands = [(0.0, 0.42, "#FF731A"), (-0.08, 0.0, "#F2268C"), (-0.17, -0.1, "#F2268C"), (-0.28, -0.2, "#D64C6B")]
    for z0, z1, col in bands:
        pts = []
        for i in range(n + 1):
            a = math.pi * i / n
            x, z = r * math.cos(a), r * math.sin(a)
            pts.append((x, z))
        def clip_chord(z):
            return math.sqrt(max(0.0, r * r - z * z))
        if z0 >= 0.0:
            poly_y(mb, 0.004, [(cx + p[0], cz + p[1]) for p in pts], col)
        else:
            a, b = clip_chord(z0), clip_chord(z1)
            poly_y(mb, 0.004, [(cx - a, cz + z0), (cx + a, cz + z0), (cx + b, cz + z1), (cx - b, cz + z1)], col)
    # the ground grid and the car (+8 mm)
    poly_y(mb, 0.004, [(-W, -H), (W, -H), (W, -0.34), (-W, -0.34)], "#24204F")
    car = [(-0.46, -0.5), (0.46, -0.5), (0.5, -0.36), (0.26, -0.33), (0.1, -0.16), (-0.18, -0.16), (-0.32, -0.33), (-0.5, -0.36)]
    poly_y(mb, 0.008, car, C["ink"])
    for s in (-1, 1):
        pts = F.octagon(s * 0.27, -0.52, 0.09, 8)
        poly_y(mb, 0.013, [(p[0], p[1]) for p in pts], C["n_cyan"])
    for i in range(3):
        poly_y(mb, 0.008, [(-0.58 + i * 0.04, -0.68 - i * 0.05), (0.58 - i * 0.04, -0.68 - i * 0.05), (0.58 - i * 0.04, -0.66 - i * 0.05), (-0.58 + i * 0.04, -0.66 - i * 0.05)], C["n_pink"])


def poster_b(mb):
    """A hazard-yellow boost poster with a turbo snail."""
    W, H = 0.6, 0.85
    poster_base(mb, C["yellow"])
    for k in range(6):
        z = H - 0.1 - k * 0.09
        poly_y(mb, 0.004, [(-W + 0.06, z - 0.05), (-W + 0.06 + 0.24 + k * 0.12, z - 0.05), (-W + 0.06 + 0.24 + k * 0.12, z), (-W + 0.06, z)], C["black"])
    pts = []
    cx, cz = 0.0, -0.22
    for i in range(24):
        t = i / 23
        a = t * 2.5 * math.pi * 2
        r = 0.05 + 0.36 * t
        pts.append((cx + r * math.cos(a), cz + r * math.sin(a)))
    L, Rr = miter(pts, 0.03, False)
    for i in range(len(pts) - 1):
        mb.face([(L[i][0], 0.004, L[i][1]), (Rr[i][0], 0.004, Rr[i][1]), (Rr[i + 1][0], 0.004, Rr[i + 1][1]), (L[i + 1][0], 0.004, L[i + 1][1])], C["black"], hint=(0, 1, 0))


def poster_c(mb):
    """A race number: two slanted stripes and a big seven on a roundel."""
    W, H = 0.6, 0.85
    poster_base(mb, "#1A2E4D")
    poly_y(mb, 0.004, [(-W, 0.3), (-W, 0.56), (W, H - 0.2 + 0.02), (W, 0.46 - 0.06)], "#F23333")
    poly_y(mb, 0.004, [(-W, 0.14), (-W, 0.26), (W, 0.36), (W, 0.24)], "#F2F2F7")
    pts = F.octagon(0.0, -0.28, 0.42, 16)
    poly_y(mb, 0.004, [(p[0], p[1]) for p in pts], "#F2F2F7")
    poly_y(mb, 0.008, [(-0.22, -0.05), (0.26, -0.05), (0.26, -0.15), (0.0, -0.58), (-0.14, -0.58), (0.09, -0.16), (-0.22, -0.16)], C["ink"])


# ---------------------------------------------------------------- the end wall's kit

def speaker(mb):
    """A bass cabinet with two woofers' mounting rings (the cones are their own parts), a port, steel corners."""
    W, D, Hh = 1.0, 0.45, 2.0
    # the body: open at the front's rings? one front face, the rings stand 1 cm proud
    b2(mb, -W, W, -D, D, 0.0, Hh, C["cab"], top=C["steel_dd"], skip=("-z",))
    for zc in (0.54, 1.46):
        n = 14
        ro, ri = 0.44, 0.38
        for i in range(n):
            a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            mb.face([(ri * math.cos(a0), D + 0.01, zc + ri * math.sin(a0)), (ri * math.cos(a1), D + 0.01, zc + ri * math.sin(a1)),
                     (ro * math.cos(a1), D + 0.01, zc + ro * math.sin(a1)), (ro * math.cos(a0), D + 0.01, zc + ro * math.sin(a0))], C["steel_m"], hint=(0, 1, 0))
            mb.face([(ro * math.cos(a0), D, zc + ro * math.sin(a0)), (ro * math.cos(a1), D, zc + ro * math.sin(a1)),
                     (ro * math.cos(a1), D + 0.01, zc + ro * math.sin(a1)), (ro * math.cos(a0), D + 0.01, zc + ro * math.sin(a0))], C["steel_d"],
                    away=(0, D + 0.005, zc))
    # steel corners, proud of every face they sit on
    for sx in (-1, 1):
        for sz in (0, 1):
            xa, xb = sorted((sx * (W - 0.1), sx * (W + 0.0)))
            z0, z1 = (0.0, 0.1) if sz == 0 else (Hh - 0.1, Hh)
            b2(mb, xa, xb, D, D + 0.012, z0, z1, C["steel"], skip=("-y",))
    # ports at the sides of the top woofer
    for sx in (-1, 1):
        pts = F.octagon(sx * 0.74, 1.0, 0.1, 10)
        mb.face([(p[0], D + 0.006, p[1]) for p in pts], C["ink"], hint=(0, 1, 0))


def cone(mb):
    """A woofer cone: its dust cap to the front (+Y), revolved round Y."""
    n = 14
    prof = [(0.4, -0.09), (0.36, -0.04), (0.3, -0.05), (0.14, 0.03), (0.13, 0.05), (0.09, 0.09), (0.0, 0.09)]
    for k in range(len(prof) - 1):
        r0, y0 = prof[k]
        r1, y1 = prof[k + 1]
        col = C["rubber2"] if k < 2 else (C["cone"] if k % 2 else C["cone2"])
        if k >= 3:
            col = C["steel_l"] if k == 4 else C["cone"]
        for i in range(n):
            a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            P = [(r0 * math.cos(a0), y0, r0 * math.sin(a0)), (r0 * math.cos(a1), y0, r0 * math.sin(a1)),
                 (r1 * math.cos(a1), y1, r1 * math.sin(a1)), (r1 * math.cos(a0), y1, r1 * math.sin(a0))]
            if r1 < 1e-5:
                P = P[:3]
            mb.face(P, col, hint=(math.cos(a0) * 0.2, 1, math.sin(a0) * 0.2))


def screen(mb):
    """The megascreen: front panel of dark LED tiles inside a steel frame that stands 3 cm proud; a truss bar over it."""
    W, H, D = 10.3, 3.2, 0.175
    Fw = 0.2
    R = random.Random(2)
    nx, nz = 16, 6
    ix, iz = W - Fw, H - Fw
    for i in range(nx):
        for j in range(nz):
            x0 = -ix + 2 * ix * i / nx
            x1 = -ix + 2 * ix * (i + 1) / nx
            z0 = -iz + 2 * iz * j / nz
            z1 = -iz + 2 * iz * (j + 1) / nz
            rf(mb, "y", 1, D - 0.03, x0, x1, z0, z1, R.choice(C["screen"]))
    # the frame: four bars with a front at D
    b2(mb, -W, W, -D, D, iz, H, C["steel_d"], skip=("-y",))
    b2(mb, -W, W, -D, D, -H, -iz, C["steel_d"], skip=("-y",))
    b2(mb, -W, -ix, -D, D, -iz, iz, C["steel_d"], skip=("-y", "+z", "-z"))
    b2(mb, ix, W, -D, D, -iz, iz, C["steel_d"], skip=("-y", "+z", "-z"))
    # bolted corner plates, proud of the frame's front by 5 mm; the D of the box stays with them
    for sx in (-1, 1):
        for sz in (-1, 1):
            xa, xb = sorted((sx * (W - 0.14), sx * (W - 0.02)))
            za, zb = sorted((sz * (H - 0.14), sz * (H - 0.02)))
            rf(mb, "y", 1, D + 0.005, xa, xb, za, zb, C["steel"])


def desk(mb):
    """The tuner's bench under the screen: a table, three monitors, a laptop, cables to the floor."""
    b2(mb, -2.1, 2.1, -0.5, 0.5, 0.72, 0.8, C["wood"], skip=())
    for sx in (-1, 1):
        for sy in (-1, 1):
            x0, x1 = sorted((sx * 2.0, sx * 1.88))
            y0, y1 = sorted((sy * 0.42, sy * 0.3))
            b2(mb, x0, x1, y0, y1, 0.0, 0.72, C["steel_d"], skip=("-z", "+z"))
    for i, x in enumerate((-1.2, 0.0, 1.2)):
        b2(mb, x - 0.08, x + 0.08, -0.32, -0.2, 0.8, 0.95, C["steel_dd"], skip=("-z",))
        b2(mb, x - 0.46, x + 0.46, -0.3, -0.24, 0.95, 1.25, C["ink"], skip=())
        col = ["#22E6FF", "#FF2BD6", "#FF591A"][i]
        rf(mb, "y", 1, -0.235, x - 0.42, x + 0.42, 0.98, 1.22, col)
    b2(mb, 0.4, 0.95, 0.05, 0.4, 0.8, 0.83, C["steel_m"], skip=("-z",))
    for x, z in ((-1.8, 0.8), (1.75, 0.8)):
        b2(mb, x - 0.03, x + 0.03, 0.44, 0.5, 0.0, 0.72, C["ink"], skip=("-z", "+z"))


def smoke_machine(mb):
    """A fog machine on a road case: a nozzle to the front (+Y)."""
    b2(mb, -0.45, 0.45, -0.3, 0.3, 0.0, 0.34, C["steel_dd"], top=C["steel_m"], skip=("-z",))
    for sx in (-1, 1):
        x0, x1 = sorted((sx * 0.46, sx * 0.34))
        b2(mb, x0, x1, 0.3, 0.31, 0.0, 0.34, C["steel"], skip=("-y", "-z"))
    b2(mb, -0.28, 0.28, -0.2, 0.2, 0.34, 0.54, C["ink"], top=C["steel_d"], skip=("-z",))
    b2(mb, -0.08, 0.08, 0.2, 0.3, 0.42, 0.5, C["steel_l"], skip=("-y",))
    b2(mb, -0.2, -0.1, 0.2, 0.206, 0.46, 0.51, C["red"], skip=("-y",))
    cyl(mb, 0.14, 0.0, 0.54, 0.6, 0.08, 0.08, 8, C["orange"], bottom=False)


def chest(mb):
    """A red roller chest with drawers."""
    W, D, Hh = 0.85, 0.35, 1.2
    b2(mb, -W, W, -D, D, 0.12, Hh, C["red_d"], top=C["steel_d"], skip=("-z",))
    for k in range(5):
        z0 = 0.2 + k * 0.19
        x = 0.74
        b2(mb, -x, x, D, D + 0.015, z0, z0 + 0.15, C["red"], skip=("-y",))
        b2(mb, -0.3, 0.3, D + 0.015, D + 0.03, z0 + 0.09, z0 + 0.12, C["steel_l"], skip=("-y",))
    for sx in (-1, 1):
        for sy in (-1, 1):
            x, y = sx * (W - 0.1), sy * (D - 0.08)
            cyl(mb, x, y, 0.0, 0.12, 0.07, 0.07, 6, C["rubber2"], bottom=False)
            # the pad is under the chest's bottom; no top needed but harmless


def tyres(mb):
    """A stack of four tyres, one leaning: dark rubber with a grey rim hole."""
    n = 10
    for k in range(4):
        z0 = 0.34 * k + 0.0
        z1 = z0 + 0.33
        ox, oy = [(0, 0), (0.03, -0.02), (-0.03, 0.02), (0.02, 0.03)][k]
        ring0 = [(ox + 0.42 * math.cos(2 * math.pi * i / n), oy + 0.42 * math.sin(2 * math.pi * i / n)) for i in range(n)]
        hole = [(ox + 0.18 * math.cos(2 * math.pi * i / n), oy + 0.18 * math.sin(2 * math.pi * i / n)) for i in range(n)]
        for i in range(n):
            j = (i + 1) % n
            mb.face([(ring0[i][0], ring0[i][1], z0), (ring0[j][0], ring0[j][1], z0), (ring0[j][0], ring0[j][1], z1), (ring0[i][0], ring0[i][1], z1)],
                    C["rubber"] if i % 2 else C["rubber2"], away=(ox, oy, (z0 + z1) / 2))
            mb.face([(hole[i][0], hole[i][1], z1), (hole[j][0], hole[j][1], z1), (ring0[j][0], ring0[j][1], z1), (ring0[i][0], ring0[i][1], z1)],
                    "#2E2C2A", hint=(0, 0, 1))
    pts = F.octagon(0.0, 0.0, 0.42, 10)
    # the hole's dark bottom, 12 cm down inside the top tyre
    mb.face([(0.02 + 0.18 * math.cos(2 * math.pi * i / 10), 0.03 + 0.18 * math.sin(2 * math.pi * i / 10), 1.2) for i in range(10)], C["ink"], hint=(0, 0, 1))


def vent(mb):
    """A round wall vent: a duct ring with brackets; a rotor spins inside it."""
    n = 16
    Ro, Ri, D = 0.8, 0.66, 0.25
    for i in range(n):
        a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        c0, s0, c1, s1 = math.cos(a0), math.sin(a0), math.cos(a1), math.sin(a1)
        mb.face([(Ro * c0, 0, Ro * s0), (Ro * c1, 0, Ro * s1), (Ro * c1, D, Ro * s1), (Ro * c0, D, Ro * s0)], C["steel_d"], away=(0, D / 2, 0))
        mb.face([(Ri * c0, D, Ri * s0), (Ri * c1, D, Ri * s1), (Ro * c1, D, Ro * s1), (Ro * c0, D, Ro * s0)], C["steel_m"], hint=(0, 1, 0))
        mb.face([(Ri * c0, 0.04, Ri * s0), (Ri * c1, 0.04, Ri * s1), (Ri * c1, D, Ri * s1), (Ri * c0, D, Ri * s0)], C["steel_dd"], hint=(-c0, 0, -s0))
    # the dark back
    mb.face([(Ri * math.cos(2 * math.pi * i / n), 0.04, Ri * math.sin(2 * math.pi * i / n)) for i in range(n)], C["ink"], hint=(0, 1, 0))


def tarp_car(mb):
    """The project car on jack stands, under a green tarp: lofted from rounded sections, the hem hanging; +Y its nose."""
    secs = []
    # (y, half width, sill z, shoulder z, roof z, roof half)
    prof = [(-2.2, 0.55, 0.55, 0.85, 0.95, 0.3), (-1.9, 0.92, 0.5, 1.02, 1.08, 0.55), (-1.1, 0.98, 0.48, 1.02, 1.4, 0.6), (-0.1, 1.0, 0.5, 1.04, 1.62, 0.66),
            (0.7, 1.0, 0.48, 1.02, 1.55, 0.66), (1.2, 0.98, 0.5, 0.98, 1.15, 0.7), (1.9, 0.92, 0.52, 0.86, 0.94, 0.56), (2.25, 0.6, 0.6, 0.78, 0.82, 0.3)]
    for (y, hw, sill, sh, rf_z, rh) in prof:
        secs.append([(-hw, y, sill), (-hw - 0.03, y, (sill + sh) / 2), (-hw + 0.02, y, sh), (-rh, y, rf_z), (0, y, rf_z + 0.03), (rh, y, rf_z), (hw - 0.02, y, sh), (hw + 0.03, y, (sill + sh) / 2), (hw, y, sill)])
    k = len(secs[0])
    tones = ["#4E5E48", "#56603A", "#3E8A48", "#4E5E48"]
    for s in range(len(secs) - 1):
        for i in range(k - 1):
            P = [secs[s][i], secs[s + 1][i], secs[s + 1][i + 1], secs[s][i + 1]]
            mb.face(P, tones[(s + i) % 4], away=(0, (secs[s][0][1] + secs[s + 1][0][1]) / 2, 0.75))
    mb.face(list(secs[0]), tones[0], hint=(0, -1, 0))
    mb.face(list(secs[-1]), tones[1], hint=(0, 1, 0))
    # rope ties over it
    # four jack stands under the sill
    for sx in (-1, 1):
        for y in (-1.3, 1.3):
            x = sx * 0.72
            pprism(mb, F.octagon(x, y, 0.22, 4, rot=math.pi / 4), 0.0, 0.06, C["red"], bottom=False)
            cyl(mb, x, y, 0.06, 0.52, 0.16, 0.05, 4, C["red_d"], rot=math.pi / 4, bottom=False)


PARTS = [
    ("DynoUnderFloor", floor, (22.4, 5.3, 0.06)),
    ("DynoUnderWall", wall_a, (0.25, 5.3, 9.4)),
    ("DynoUnderWallTag", wall_b, (0.25, 5.3, 9.4)),
    ("DynoUnderEndWall", end_wall, (22.4, 0.22, 9.4)),
    ("DynoUnderBackWall", back_wall, (22.4, 0.46, 9.4)),
    ("DynoUnderCeiling", ceiling, (22.4, 5.3, 0.9)),
    ("DynoUnderColumn", column, (0.8, 0.8, 9.4)),
    ("DynoUnderBay", bay, (4.6, 7.6, 0.34)),
    ("DynoUnderRoller", roller, (2.4, 0.46, 0.46)),
    ("DynoUnderFan", fan, (1.6, 0.73, 1.51)),
    ("DynoUnderFanRotor", rotor, (0.99, 0.16, 0.996)),
    ("DynoUnderNeon", neon_board, (4.4, 0.12, 2.0)),
    ("DynoUnderNeonTubeA", tube_a, (3.96, 0.06, 1.56)),
    ("DynoUnderNeonTubeB", tube_b, (3.64, 0.06, 1.32)),
    ("DynoUnderPoster", poster_a, (1.2, 0.03, 1.7)),
    ("DynoUnderPosterB", poster_b, (1.2, 0.03, 1.7)),
    ("DynoUnderPosterC", poster_c, (1.2, 0.03, 1.7)),
    ("DynoUnderSpeaker", speaker, (2.0, 0.912, 2.0)),
    ("DynoUnderSpeakerCone", cone, (0.8, 0.18, 0.78)),
    ("DynoUnderScreen", screen, (20.6, 0.35, 6.4)),
    ("DynoUnderDesk", desk, (4.2, 1.0, 1.25)),
    ("DynoUnderSmoke", smoke_machine, (0.92, 0.61, 0.6)),
    ("DynoUnderChest", chest, (1.7, 0.73, 1.2)),
    ("DynoUnderTyres", tyres, (0.9, 0.85, 1.35)),
    ("DynoUnderVent", vent, (1.6, 0.25, 1.6)),
    ("DynoUnderTarp", tarp_car, (2.06, 4.45, 1.65)),
]
TRI_MAX = {"DynoUnderFloor": 9000, "DynoUnderWall": 2500, "DynoUnderWallTag": 2500, "DynoUnderEndWall": 2500, "DynoUnderBackWall": 2500, "DynoUnderCeiling": 2500}

OUT_BLEND = os.path.join(F.BASE, "ArtSource", "Maps", "DynoUnder.blend")
OUT_REPORT = os.path.join(F.BASE, "ArtSource", "Maps", "_build", "DynoUnder_report.json")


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
    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    A.finish(OUT_BLEND)
    F.export_all(objs)
    rep = []
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        rep.append({"key": key, "target": list(dims), "raw": [round(v, 3) for v in raw], "center": [round(v, 3) for v in rc],
                    "dev_pct": [round((raw[i] / dims[i] - 1) * 100, 1) for i in range(3)], "tris": tris, "tris_ok": tris <= TRI_MAX.get(key, 1500), "uv": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)
    for e in rep:
        print("PART", e["key"], e["raw"], e["center"], e["dev_pct"], e["tris"], e["tris_ok"], e["uv"])


if __name__ == "__main__":
    main()
