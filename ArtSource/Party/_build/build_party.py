# Car Party - party mini-game arena visual parts (24 single meshes on the city palette).
# Run (headless, from anywhere):
#   blender --background --factory-startup --python ArtSource/Party/_build/build_party.py
# Output:
#   ArtSource/Party/Party.blend                 source (all parts laid out in a row)
#   Assets/_Game/Art/Resources/Party/<Key>.fbx            one FBX per part, pivot at origin
#   ArtSource/Renders/party_<Key>.png           preview renders
#   ArtSource/Party/_build/party_report.json    measured bbox / tris / manifold / UV / FBX readback
# Visual meshes only: no colliders, cameras, lights or armatures. Fully procedural, re-running gives the same result.
import sys, os, math, json
import bpy, bmesh
from mathutils import Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
LIB = os.path.join(ROOT, "ArtSource", "Arenas", "_build")
sys.path.insert(0, LIB)
import arena_lib as L
from arena_lib import MB

PARTY = os.path.join(ROOT, "ArtSource", "Party")
BUILD = os.path.join(PARTY, "_build")
BLEND = os.path.join(PARTY, "Party.blend")
FBX_DIR = os.path.join(ROOT, "Assets", "_Game", "Art", "Resources", "Party")
RENDER_DIR = os.path.join(ROOT, "ArtSource", "Renders")
for _d in (BUILD, FBX_DIR, RENDER_DIR):
    os.makedirs(_d, exist_ok=True)


class C:
    ICE = "#5CC8F2"; ICE_FRAME = "#BFEAFA"; WHITE = "#F2F2ED"; NAVY = "#1E2E52"; NAVY_D = "#16223A"
    OFFWHITE = "#E6E6EA"; DGRAY = "#3A3D44"
    HEDGE_A = "#3B5A35"; HEDGE_B = "#2F4A2B"; HEDGE_CAP = "#4E7343"; HEDGE_TOP = "#557A48"
    STONE = "#8A8A85"; STONE_L = "#9E9E98"
    DIRT = "#8C7F6B"; DIRT_D = "#5B5146"
    EXIT = "#4CF26A"; EXIT_D = "#2E9E45"
    GRASS = "#6B9E5C"; GRASS_D = "#4F7A44"
    CONC = "#B8B8B2"; CONC_D = "#8E8E88"; RED = "#E63C32"
    CONT_TOP = "#7A8FA0"; CONT = "#6F8496"; CONT_RAIL = "#4A5866"; CONT_CORNER = "#3A444F"
    YEL = "#F2C230"; BLK = "#1F1F24"; RAMP_SIDE = "#2A2A2E"
    HUB = "#2B2D33"
    EPOXY = "#47494F"; WALKWAY = "#3A3C41"
    WALL = "#34363C"; WALL_B = "#2C2E33"; GROOVE = "#232428"; COPING = "#4A4D55"
    ORANGE = "#FF8A1F"; ORANGE_D = "#C9661A"
    SCREEN = "#1A4F8C"; LED = "#9FF3FF"
    STEEL = "#9AA0A8"; STEEL_D = "#7C828A"
    POST = "#7E8189"; LIGHT = "#FFE27A"; GOLD = "#E8C547"


TEAM = {"Red": ("#E63C32", "#A82A22"), "Blue": ("#2878F0", "#1C56AA")}

# ------------------------------------------------------------------ geometry helpers

def ring4(hx, z, hy=None):
    hy = hx if hy is None else hy
    return [(hx, -hy, z), (hx, hy, z), (-hx, hy, z), (-hx, -hy, z)]


def ring8(hx, hy, c, z):
    return [(hx, -hy + c, z), (hx, hy - c, z), (hx - c, hy, z), (-hx + c, hy, z),
            (-hx, hy - c, z), (-hx, -hy + c, z), (-hx + c, -hy, z), (hx - c, -hy, z)]


def circle(r, z, n, cx=0.0, cy=0.0):
    return [(cx + r * math.cos(2 * math.pi * i / n), cy + r * math.sin(2 * math.pi * i / n), z) for i in range(n)]


def loft(mb, rings, seg, cap0, cap1):
    """Rings CCW around the axis, ordered along +axis -> faces come out outward by vertex order."""
    n = len(rings[0])
    for k in range(len(rings) - 1):
        r0, r1 = rings[k], rings[k + 1]
        col = seg[k]
        for i in range(n):
            j = (i + 1) % n
            mb.face([r0[i], r0[j], r1[j], r1[i]], col(i) if callable(col) else col)
    if cap0:
        mb.face(list(reversed(rings[0])), cap0)
    if cap1:
        mb.face(list(rings[-1]), cap1)


def lathe(mb, prof, n, cap0, cap1, cx=0.0, cy=0.0):
    loft(mb, [circle(r, z, n, cx, cy) for r, z, _ in prof], [p[2] for p in prof[:-1]], cap0, cap1)


def zstack(mb, prof, ringfn, cap0, cap1):
    loft(mb, [ringfn(h, z) for h, z, _ in prof], [p[2] for p in prof[:-1]], cap0, cap1)


def prism(mb, zs, lo, hi, clo, chi, ccap, top, bot, axis, L0, L1):
    """Profile u in [lo,hi] over strictly increasing zs, extruded along axis ('X'/'Y') from L0 to L1."""
    if axis == "Y":
        P = lambda u, z, l: (u, l, z)
    else:
        P = lambda u, z, l: (l, u, z)
    for k in range(len(zs) - 1):
        z0, z1 = zs[k], zs[k + 1]
        a0, a1, b0, b1 = lo[k], lo[k + 1], hi[k], hi[k + 1]
        dz = z1 - z0
        mb.face([P(a0, z0, L0), P(a0, z0, L1), P(a1, z1, L1), P(a1, z1, L0)], clo[k], hint=P(-dz, a1 - a0, 0))
        mb.face([P(b0, z0, L0), P(b0, z0, L1), P(b1, z1, L1), P(b1, z1, L0)], chi[k], hint=P(dz, -(b1 - b0), 0))
        mb.face([P(a0, z0, L0), P(b0, z0, L0), P(b1, z1, L0), P(a1, z1, L0)], ccap[k], hint=P(0, 0, -1))
        mb.face([P(a0, z0, L1), P(b0, z0, L1), P(b1, z1, L1), P(a1, z1, L1)], ccap[k], hint=P(0, 0, 1))
    zt, zb = zs[-1], zs[0]
    mb.face([P(lo[-1], zt, L0), P(hi[-1], zt, L0), P(hi[-1], zt, L1), P(lo[-1], zt, L1)], top, hint=P(0, 1, 0))
    mb.face([P(lo[0], zb, L0), P(hi[0], zb, L0), P(hi[0], zb, L1), P(lo[0], zb, L1)], bot, hint=P(0, -1, 0))


def sym_prism(mb, prof, top, bot, axis, half_len):
    zs = [p[1] for p in prof]
    hi = [p[0] for p in prof]
    lo = [-h for h in hi]
    cols = [p[2] for p in prof[:-1]]
    prism(mb, zs, lo, hi, cols, cols, cols, top, bot, axis, -half_len, half_len)


def _area(p):
    return sum(p[i][0] * p[(i + 1) % len(p)][1] - p[(i + 1) % len(p)][0] * p[i][1] for i in range(len(p)))


def _k(p):
    return (round(p[0], 5), round(p[1], 5))


XY = (lambda u, v, w: (u, v, w), lambda a, b, c: (a, b, c))


def FRONT(f):   # draw on a plane facing -Y at y=f, readable from -Y; w grows towards -Y
    return (lambda u, v, w: (u, f - w, v), lambda a, b, c: (a, -c, b))


def BACK(f):    # draw on a plane facing +Y at y=f, readable from +Y (u mirrored)
    return (lambda u, v, w: (-u, f + w, v), lambda a, b, c: (-a, c, b))


def slab(mb, parts, zs, mapping, side, bot=None):
    """Extrude 2D convex parts (pts, top_color, tag) that share whole edges. Walls only on the outline.
    zs: extrusion levels (bands); side(tag, band) -> color; bot: color, None (=top colour) or False (open)."""
    M, Mv = mapping
    parts = [(p if _area(p) > 0 else list(reversed(p)), c, t) for p, c, t in parts]
    edges = set()
    for p, c, t in parts:
        for i in range(len(p)):
            edges.add((_k(p[i]), _k(p[(i + 1) % len(p)])))
    w0, w1 = zs[0], zs[-1]
    for p, c, t in parts:
        mb.face([M(u, v, w1) for u, v in p], c, hint=Mv(0, 0, 1))
        if bot is not False:
            mb.face([M(u, v, w0) for u, v in p], bot or c, hint=Mv(0, 0, -1))
        n = len(p)
        for i in range(n):
            a, b = p[i], p[(i + 1) % n]
            if (_k(b), _k(a)) in edges:
                continue
            du, dv = b[0] - a[0], b[1] - a[1]
            for k in range(len(zs) - 1):
                mb.face([M(a[0], a[1], zs[k]), M(b[0], b[1], zs[k]), M(b[0], b[1], zs[k + 1]), M(a[0], a[1], zs[k + 1])],
                        side(t, k), hint=Mv(dv, -du, 0))


def slab_steps(mb, parts, w0, mapping, side, bot):
    """Like slab() but each part (pts, top_color, tag, top_w) has its own top level: one closed solid where a
    higher part meets a lower neighbour gets a step wall from the neighbour's top to its own (no overlapping shells)."""
    M, Mv = mapping
    parts = [(p if _area(p) > 0 else list(reversed(p)), c, t, h) for p, c, t, h in parts]
    owner = {}
    for idx, (p, c, t, h) in enumerate(parts):
        for i in range(len(p)):
            owner[(_k(p[i]), _k(p[(i + 1) % len(p)]))] = idx
    for p, c, t, h in parts:
        mb.face([M(u, v, h) for u, v in p], c, hint=Mv(0, 0, 1))
        mb.face([M(u, v, w0) for u, v in p], bot, hint=Mv(0, 0, -1))
        n = len(p)
        for i in range(n):
            a, b = p[i], p[(i + 1) % n]
            nb = owner.get((_k(b), _k(a)))
            lo = w0 if nb is None else parts[nb][3]
            if lo >= h - 1e-9:
                continue
            du, dv = b[0] - a[0], b[1] - a[1]
            mb.face([M(a[0], a[1], lo), M(b[0], b[1], lo), M(b[0], b[1], h), M(a[0], a[1], h)], side, hint=Mv(dv, -du, 0))


def rect(x0, y0, x1, y1):
    return [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]


def grid(xs, ys, fn):
    out = []
    for i in range(len(xs) - 1):
        for j in range(len(ys) - 1):
            r = fn(i, j, (xs[i] + xs[i + 1]) / 2, (ys[j] + ys[j + 1]) / 2)
            if r:
                out.append((rect(xs[i], ys[j], xs[i + 1], ys[j + 1]), r[0], r[1]))
    return out


def annulus(r_out, r_in, n, col, tag, cx=0.0, cy=0.0):
    o = circle(r_out, 0, n, cx, cy)
    i_ = circle(r_in, 0, n, cx, cy)
    return [([o[k][:2], o[(k + 1) % n][:2], i_[(k + 1) % n][:2], i_[k][:2]], col, tag) for k in range(n)]


def clip(poly, nx, ny, c, keep_ge):
    out = []
    n = len(poly)
    f = lambda p: nx * p[0] + ny * p[1] - c
    for i in range(n):
        a, b = poly[i], poly[(i + 1) % n]
        fa, fb = f(a), f(b)
        ina = fa >= -1e-9 if keep_ge else fa <= 1e-9
        inb = fb >= -1e-9 if keep_ge else fb <= 1e-9
        if ina:
            out.append(a)
        if ina != inb:
            t = fa / (fa - fb)
            out.append((a[0] + t * (b[0] - a[0]), a[1] + t * (b[1] - a[1])))
    return L.dedupe(out)


# pixel font: no glyph has two cells touching only at a corner, so letter shells stay manifold
FONT = {
    "D": ["11110", "10011", "10001", "10001", "10001", "10011", "11110"],
    "Y": ["10001", "10001", "10001", "11111", "00100", "00100", "00100"],
    "N": ["10001", "11001", "11101", "10111", "10011", "10001", "10001"],
    "O": ["11111", "10001", "10001", "10001", "10001", "10001", "11111"],
    "F": ["11111", "10000", "10000", "11110", "10000", "10000", "10000"],
    "I": ["111", "010", "010", "010", "010", "010", "111"],
    "S": ["11111", "10000", "10000", "11111", "00001", "00001", "11111"],
}


def text_cells(glyphs, cw, ch, vtop):
    """glyphs: list of row-lists (all same height). Returns rects centred on u=0, top at vtop."""
    total = sum(len(g[0]) for g in glyphs) + len(glyphs) - 1
    u = -total * cw / 2
    cells = []
    for g in glyphs:
        for r, row in enumerate(g):
            for c, ch_ in enumerate(row):
                if ch_ == "1":
                    cells.append(rect(u + c * cw, vtop - (r + 1) * ch, u + (c + 1) * cw, vtop - r * ch))
        u += (len(g[0]) + 1) * cw
    return cells


# ------------------------------------------------------------------ parts

def b_SpleefCell():
    mb = MB()
    prof = [(3.72, -0.50, C.NAVY), (3.96, -0.24, C.NAVY), (3.96, 0.00, C.WHITE), (3.96, 0.38, C.WHITE),
            (3.84, 0.50, C.ICE_FRAME), (3.36, 0.50, None)]
    zstack(mb, prof, lambda h, z: ring8(h, h, 0.30, z), C.NAVY_D, C.ICE)
    return mb


def b_NumberCell():
    mb = MB()
    prof = [(2.40, -0.50, C.DGRAY), (2.46, -0.42, C.DGRAY), (2.46, 0.44, C.DGRAY), (2.40, 0.50, C.DGRAY), (2.31, 0.50, None)]
    zstack(mb, prof, lambda h, z: ring8(h, h, 0.12, z), C.DGRAY, C.OFFWHITE)
    return mb


def hedge_profile(hs):
    z0 = -7.0
    p = [(hs, z0, C.STONE), (hs, z0 + 0.68, C.STONE_L), (hs - 0.04, z0 + 0.80, C.STONE_L)]
    zb = [-6.15 + 2.55 * i for i in range(6)]
    for i in range(5):
        col = C.HEDGE_A if i % 2 == 0 else C.HEDGE_B
        p.append((hs - 0.08, zb[i], col))
        p.append((hs - 0.04, zb[i] + 0.12, col))
        p.append((hs - 0.04, zb[i + 1] - 0.12, col))
    p += [(hs - 0.08, 6.60, C.HEDGE_CAP), (hs - 0.03, 6.68, C.HEDGE_CAP), (hs - 0.03, 6.90, C.HEDGE_CAP), (hs - 0.11, 7.0, None)]
    return p


def b_MazeWall():
    mb = MB()
    sym_prism(mb, hedge_profile(0.5), C.HEDGE_TOP, C.STONE, "Y", 3.5)
    return mb


def b_MazeBlock():
    mb = MB()
    zstack(mb, hedge_profile(3.5), lambda h, z: ring4(h, z), C.STONE, C.HEDGE_TOP)
    return mb


def b_MazeFloor():
    mb = MB()
    prof = [(111.8, -0.5, C.DIRT_D), (112.0, -0.4, C.DIRT_D), (112.0, 0.5, C.DIRT_D), (110.8, 0.5, None)]
    zstack(mb, prof, lambda h, z: ring4(h, z), C.DIRT_D, C.DIRT)
    return mb


def b_MazeExit():
    mb = MB()
    a, b = 3.15, 2.85
    parts = grid([-a, -b, b, a], [-a, -b, b, a], lambda i, j, x, y: None if (i == 1 and j == 1) else (C.EXIT, "f"))
    w, th = 1.5, 0.5
    for k in range(3):
        t = 2.1 - 1.1 * k
        parts.append(([(0, t), (0, t - th), (w, t - w - th), (w, t - w)], C.EXIT, "c"))
        parts.append(([(0, t), (-w, t - w), (-w, t - w - th), (0, t - th)], C.EXIT, "c"))
    slab(mb, parts, [-0.03, 0.03], XY, lambda t, k: C.EXIT_D, bot=C.EXIT_D)
    return mb


def b_CtfFloor():
    mb = MB()
    prof = [(69.8, -0.5, C.GRASS_D), (70.0, -0.42, C.GRASS_D), (70.0, 0.48, None)]
    loft(mb, [ring4(h, z, h - 32.0) for h, z, _ in prof], [p[2] for p in prof[:-1]], C.GRASS_D, C.GRASS)
    parts = [(rect(-0.2, -37.4, 0.2, 37.4), C.WHITE, "l")]
    for cx in (-56.0, 56.0):
        parts += annulus(8.0, 7.7, 12, C.WHITE, "l", cx, 0.0)
    # raised 2 cm lines, sunk 1 cm into the turf (bottoms hidden inside the slab)
    slab(mb, parts, [0.47, 0.50], XY, lambda t, k: C.WHITE, bot=False)
    return mb


def b_CtfWall():
    mb = MB()
    prof = [(0.50, -1.50, C.CONC_D), (0.50, -1.40, C.CONC), (0.36, -1.05, C.CONC), (0.205, 0.50, C.RED),
            (0.19, 0.78, C.WHITE), (0.177, 1.04, C.RED), (0.165, 1.30, C.CONC), (0.165, 1.42, C.CONC), (0.125, 1.50, None)]
    sym_prism(mb, prof, C.CONC, C.CONC_D, "Y", 5.0)
    return mb


def b_CtfBlock():
    mb = MB()
    xs = [-4, -3.85, -3.6, 3.6, 3.85, 4]
    ys = [-7, -6.85, -6.6, 6.6, 6.85, 7]

    def f(i, j, x, y):
        corner = abs(x) > 3.6 and abs(y) > 6.6
        body = abs(x) < 3.85 and abs(y) < 6.85
        if corner:
            return (C.CONT_CORNER, "c")
        if body:
            return (C.CONT_TOP, "b")
        return None
    slab(mb, grid(xs, ys, f), [-1.5, -1.25, -1.15, 1.15, 1.25, 1.5], XY,
         lambda t, k: C.CONT_CORNER if t == "c" else (C.CONT if k == 2 else C.CONT_RAIL), bot=C.CONT_RAIL)
    return mb


def b_CtfRamp():
    mb = MB()
    r = rect(-5, -4, 5, 4)
    parts = []
    b = [-9.0 + 1.5 * i for i in range(13)]
    for i in range(len(b) - 1):
        p = clip(clip(r, 1, 1, b[i], True), 1, 1, b[i + 1], False)
        if len(p) >= 3:
            parts.append((p, C.YEL if i % 2 == 0 else C.BLK, "s"))
    slab(mb, parts, [-0.25, 0.25], XY, lambda t, k: C.RAMP_SIDE, bot=C.RAMP_SIDE)
    return mb


def b_CtfBase(team):
    col, dark = TEAM[team]
    mb = MB()
    n = 32
    parts = annulus(8.0, 6.7, n, col, "o") + annulus(6.7, 6.4, n, C.WHITE, "o")
    parts.append(([p[:2] for p in circle(6.4, 0, n)], C.HUB, "o"))
    slab(mb, parts, [-0.03, 0.01], XY, lambda t, k: dark, bot=C.HUB)
    shield = [(-2.6, 2.6), (-2.2, 3.0), (2.2, 3.0), (2.6, 2.6), (2.6, 0.2), (0.0, -3.4), (-2.6, 0.2)]
    slab(mb, [(shield, col, "s")], [0.0, 0.022], XY, lambda t, k: C.WHITE, bot=dark)
    cy, R, r = 0.15, 1.9, 0.76
    kites = []
    for i in range(5):
        a0 = math.radians(90 + 72 * i)
        tip = (R * math.cos(a0), cy + R * math.sin(a0))
        il = (r * math.cos(a0 - math.radians(36)), cy + r * math.sin(a0 - math.radians(36)))
        ir = (r * math.cos(a0 + math.radians(36)), cy + r * math.sin(a0 + math.radians(36)))
        kites.append(([(0.0, cy), il, tip, ir], C.WHITE, "k"))
    slab(mb, kites, [0.018, 0.03], XY, lambda t, k: C.WHITE, bot=C.WHITE)
    return mb


def b_Flag(team):
    col, dark = TEAM[team]
    mb = MB()
    lathe(mb, [(0.6, 0.0, C.DGRAY), (0.6, 0.03, C.DGRAY), (0.55, 0.05, None)], 16, C.DGRAY, C.DGRAY)   # base disk
    lathe(mb, [(0.075, 0.02, C.WHITE), (0.075, 4.0, None)], 8, C.WHITE, C.WHITE)                       # pole
    R, zc = 0.11, 4.09
    angs = [-67.5, -22.5, 22.5, 67.5]
    lathe(mb, [(R * math.cos(math.radians(a)), zc + R * math.sin(math.radians(a)), C.GOLD) for a in angs], 8, C.GOLD, C.GOLD)
    ys = [0.0, 0.5, 0.9, 1.3, 1.775]
    zs = [2.85, 3.125, 3.4, 3.675, 3.95]
    xw = [0.0, 0.06, -0.04, 0.06, -0.02]
    t = 0.02
    F = lambda ci, ri, s: (xw[ci] + s * t, ys[ci], zs[ri])
    W = C.WHITE
    for s in (1, -1):
        h = (s, 0, 0)
        for ci in range(4):
            for ri in range(4):
                A, B, Cc, D = F(ci, ri, s), F(ci + 1, ri, s), F(ci + 1, ri + 1, s), F(ci, ri + 1, s)
                if (ci, ri) == (1, 1):
                    mb.face([D, B, Cc], W, hint=h); mb.face([A, B, D], col, hint=h)
                elif (ci, ri) == (2, 1):
                    mb.face([A, Cc, D], W, hint=h); mb.face([A, B, Cc], col, hint=h)
                elif (ci, ri) == (1, 2):
                    mb.face([A, B, Cc], W, hint=h); mb.face([A, Cc, D], col, hint=h)
                elif (ci, ri) == (2, 2):
                    mb.face([A, B, D], W, hint=h); mb.face([B, Cc, D], col, hint=h)
                else:
                    mb.face([A, B, Cc, D], col, hint=h)
    for ci in range(4):
        mb.face([F(ci, 4, 1), F(ci + 1, 4, 1), F(ci + 1, 4, -1), F(ci, 4, -1)], dark, hint=(0, 0, 1))
        mb.face([F(ci, 0, 1), F(ci + 1, 0, 1), F(ci + 1, 0, -1), F(ci, 0, -1)], dark, hint=(0, 0, -1))
    for ri in range(4):
        mb.face([F(4, ri, 1), F(4, ri + 1, 1), F(4, ri + 1, -1), F(4, ri, -1)], dark, hint=(0, 1, 0))
        mb.face([F(0, ri, 1), F(0, ri + 1, 1), F(0, ri + 1, -1), F(0, ri, -1)], dark, hint=(0, -1, 0))
    return mb


def b_DynoFloor():
    mb = MB()
    ys = [-15, -14.6, -14.35, -12.55, -12.3, 15]
    cols = [C.EPOXY, C.YEL, C.WALKWAY, C.YEL, C.EPOXY]
    slab(mb, grid([-31, 31], ys, lambda i, j, x, y: (cols[j], "f")), [-0.5, 0.5], XY, lambda t, k: C.DGRAY, bot=C.DGRAY)
    return mb


def b_DynoWall():
    mb = MB()
    p = [(-0.50, -5.0, C.COPING), (-0.50, -4.45, C.COPING)]
    zb = [-4.38 + 2.19 * i for i in range(5)]
    for i in range(4):
        col = C.WALL if i % 2 == 0 else C.WALL_B
        if i == 0:
            p.append((-0.38, zb[0], col))
        else:
            p.append((-0.34, zb[i], C.GROOVE))
            p.append((-0.38, zb[i] + 0.06, col))
        if i < 3:
            p.append((-0.38, zb[i + 1] - 0.06, C.GROOVE))
    p += [(-0.38, 4.38, C.COPING), (-0.50, 4.45, C.COPING), (-0.50, 4.85, C.COPING), (-0.40, 5.0, None)]
    zs = [q[1] for q in p]
    lo = [q[0] for q in p]
    hi = [0.5] * len(p)
    cols = [q[2] for q in p[:-1]]
    prism(mb, zs, lo, hi, cols, [C.WALL_B] * len(cols), [C.WALL_B] * len(cols), C.COPING, C.WALL_B, "X", -31.0, 31.0)
    return mb


def b_DynoScreen():
    mb = MB()
    xs = [-24.8, -24.45, 24.45, 24.8]
    zs = [-2.0, -1.65, -1.6, -1.5, -1.45, 0.45, 0.50, 0.58, 0.63, 1.65, 2.0]

    def f(i, j, x, y):
        if i == 1 and j in (2, 6):
            return (C.LED, "s")
        if i == 1 and j == 4:
            return (C.NAVY_D, "s")
        if i == 1 and j == 8:
            return (C.NAVY, "s")
        return (C.BLK, "s")
    # zfix: panel and bezel frame are one closed solid. The frame used to be a second slab (w 0.05..0.10) that
    # overlapped the panel (w -0.1..0.06) by 1 cm, so 1 cm strips of their outer walls were coplanar. Now the
    # border cells of the panel grid are simply extruded to the frame's front (w=0.10, HUB) and a 4 cm step wall
    # drops to the screen face (w=0.06) - same look, no hidden doubled faces.
    def g(i, j, x, y):
        if i in (0, 2) or j in (0, len(zs) - 2):
            return (C.HUB, "f", 0.10)
        c, t = f(i, j, x, y)
        return (c, t, 0.06)
    cells = []
    for i in range(len(xs) - 1):
        for j in range(len(zs) - 1):
            c, t, h = g(i, j, (xs[i] + xs[i + 1]) / 2, (zs[j] + zs[j + 1]) / 2)
            cells.append((rect(xs[i], zs[j], xs[i + 1], zs[j + 1]), c, t, h))
    slab_steps(mb, cells, -0.1, FRONT(0.0), C.BLK, C.BLK)
    return mb


def b_DynoBay():
    mb = MB()
    xs = [-2.9] + [-2.7 + 0.6 * i for i in range(10)] + [2.9]
    ys = [-3.5] + [-3.3 + 0.6 * i for i in range(12)] + [3.5]
    nx, ny = len(xs) - 1, len(ys) - 1

    def f(i, j, x, y):
        ex = i in (0, nx - 1)
        ey = j in (0, ny - 1)
        if ex and ey:
            return (C.YEL, "b")
        if ey:
            return (C.YEL if i % 2 else C.BLK, "b")
        if ex:
            return (C.YEL if j % 2 else C.BLK, "b")
        if abs(x) < 1.5 and 0.9 < abs(y) < 1.5:
            return (C.HUB, "r")
        return (C.EPOXY, "i")
    slab(mb, grid(xs, ys, f), [-0.01, 0.01], XY, lambda t, k: C.BLK, bot=C.EPOXY)
    return mb


def b_DynoRoller():
    mb = MB()
    prof = [(0.12, -1.20, C.HUB), (0.16, -1.16, C.HUB), (0.16, -1.12, C.STEEL_D), (0.22, -1.12, C.STEEL_D), (0.25, -1.08, C.STEEL)]
    gz = [-0.8, -0.4, 0.0, 0.4, 0.8]
    for g in gz:
        prof += [(0.25, g - 0.03, C.STEEL_D), (0.232, g, C.STEEL_D), (0.25, g + 0.03, C.STEEL)]
    prof += [(0.25, 1.08, C.STEEL_D), (0.22, 1.12, C.STEEL_D), (0.16, 1.12, C.HUB), (0.16, 1.16, C.HUB), (0.12, 1.20, None)]
    lathe(mb, prof, 16, C.HUB, C.HUB)
    return mb


def b_DynoPost():
    mb = MB()
    prof = [(0.15, -1.0, C.DGRAY), (0.15, -0.86, C.DGRAY), (0.12, -0.80, C.POST), (0.12, 0.66, C.YEL),
            (0.15, 0.72, C.YEL), (0.15, 0.92, C.YEL), (0.11, 1.0, None)]
    sym_prism(mb, prof, C.YEL, C.DGRAY, "Y", 3.0)
    return mb


def b_DynoFanStand():
    mb = MB()
    xs = [-0.90, -0.60, -0.30, 0.0, 0.30, 0.60, 0.90]
    ys = [-0.50, -0.38, 0.38, 0.50]

    def base_f(i, j, x, y):
        if j in (0, 2):
            return (C.YEL if i % 2 == 0 else C.BLK, "hz")
        return (C.DGRAY, "b")
    slab(mb, grid(xs, ys, base_f), [-0.80, -0.66], XY, lambda t, k: C.YEL if t == "hz" else C.HUB, bot=C.BLK)
    for sgn in (-1, 1):
        x0, x1 = (0.74, 0.90) if sgn > 0 else (-0.90, -0.74)
        mb.box(x0, x1, -0.26, 0.26, -0.64, 0.14, C.DGRAY, top=C.YEL)
    shroud = annulus(0.72, 0.58, 16, C.ORANGE, "sh", cx=0.0, cy=0.08)
    slab(mb, shroud, [-0.42, -0.32, 0.32, 0.42], FRONT(0.0),
         lambda t, k: C.ORANGE if k in (0, 2) else C.DGRAY, bot=C.ORANGE_D)
    return mb


def b_DynoFanRotor():
    mb = MB()
    hub_pts = [(0.18 * math.cos(2 * math.pi * i / 8), 0.18 * math.sin(2 * math.pi * i / 8)) for i in range(8)]
    slab(mb, [(hub_pts, C.ORANGE, "h")], [-0.12, 0.12], FRONT(0.0), lambda t, k: C.HUB, bot=C.HUB)
    blades = []
    hw = 0.055
    for k in range(8):
        ang = k * math.pi / 4.0
        ca, sa = math.cos(ang), math.sin(ang)
        na, nb = -sa, ca

        def pt(r, w):
            return (r * ca + w * na, r * sa + w * nb)
        blades.append(([pt(0.20, -hw), pt(0.45, -hw * 1.15), pt(0.45, hw * 1.15), pt(0.20, hw)], C.STEEL, "bl"))
        blades.append(([pt(0.45, -hw * 1.15), pt(0.55, -hw), pt(0.55, hw), pt(0.45, hw * 1.15)], C.YEL, "tip"))
    slab(mb, blades, [-0.05, 0.05], FRONT(0.0), lambda t, k: C.YEL if t == "tip" else C.STEEL_D, bot=C.STEEL_D)
    return mb


def cyl_axis(mb, axis, prof, n, cap0, cap1, c1=0.0, c2=0.0, rot_deg=0.0):
    """Lathe a profile [(r, s, col), ...] along axis ('X', 'Y', or 'Z') with outward normals."""
    rot = math.radians(rot_deg)
    rings = []
    for r, s, _ in prof:
        ring = []
        for i in range(n):
            a = 2 * math.pi * i / n + rot
            ca, sa = math.cos(a), math.sin(a)
            if axis == "Z":
                ring.append((c1 + r * ca, c2 + r * sa, s))
            elif axis == "X":
                ring.append((s, c1 + r * ca, c2 + r * sa))
            else:  # "Y": (X, Y, Z) with (Z, X) CCW around +Y -> sin for X, cos for Z
                ring.append((c1 + r * sa, s, c2 + r * ca))
        rings.append(ring)
    loft(mb, rings, [p[2] for p in prof[:-1]], cap0, cap1)


def strut_3d(mb, p0, p1, r, n, col, cap=True):
    """Closed n-sided tubular strut between arbitrary 3D points p0 and p1."""
    v0, v1 = Vector(p0), Vector(p1)
    d = v1 - v0
    if d.length < 1e-6:
        return
    w = d.normalized()
    up = Vector((0, 0, 1)) if abs(w.z) < 0.9 else Vector((1, 0, 0))
    u = up.cross(w).normalized()
    v = w.cross(u).normalized()
    rings = []
    for pt in (v0, v1):
        ring = []
        for i in range(n):
            a = 2 * math.pi * i / n
            p = pt + u * (r * math.cos(a)) + v * (r * math.sin(a))
            ring.append((p.x, p.y, p.z))
        rings.append(ring)
    loft(mb, rings, [col], col if cap else None, col if cap else None)


def b_DynoTruss():
    mb = MB()
    # Bolted end connector frames setting exact outer bounds: 4.6 x 1.2 x 1.1
    for sx in (-1, 1):
        x0, x1 = (-2.30, -2.18) if sx < 0 else (2.18, 2.30)
        for sy in (-1, 1):
            for sz in (-1, 1):
                yc, zc = sy * 0.48, sz * 0.43
                mb.box(x0, x1, yc - 0.12, yc + 0.12, zc - 0.12, zc + 0.12, C.YEL)
        # zfix: plates inset 3 mm from the blocks' x faces (they ran through the blocks with coplanar x faces)
        mb.box(x0 + 0.003, x1 - 0.003, -0.50, 0.50, 0.34, 0.46, C.STEEL_D)
        mb.box(x0 + 0.003, x1 - 0.003, -0.50, 0.50, -0.46, -0.34, C.STEEL_D)
    # 4 octagonal main tubular chords along X
    for sy in (-1, 1):
        for sz in (-1, 1):
            yc, zc = sy * 0.48, sz * 0.43
            cyl_axis(mb, "X", [(0.075, -2.16, C.STEEL), (0.075, 2.16, None)], 8, C.STEEL_D, C.STEEL_D, yc, zc, 22.5)
    # Intermediate node collars + vertical/horizontal struts
    nodes_x = (-1.62, -0.54, 0.54, 1.62)
    for x in nodes_x:
        for sy in (-1, 1):
            yc = sy * 0.48
            mb.box(x - 0.06, x + 0.06, yc - 0.06, yc + 0.06, -0.32, 0.32, C.STEEL_D)
            mb.box(x - 0.09, x + 0.09, yc - 0.09, yc + 0.09, -0.08, 0.08, C.YEL)
        for sz in (-1, 1):
            zc = sz * 0.43
            mb.box(x - 0.06, x + 0.06, -0.37, 0.37, zc - 0.06, zc + 0.06, C.STEEL_D)
    # True 3D diagonal Warren X-bracing on front, back, and top truss planes
    span_pairs = ((-2.10, -1.68), (-1.56, -0.60), (-0.48, 0.48), (0.60, 1.56), (1.68, 2.10))
    for idx, (xa, xb) in enumerate(span_pairs):
        za, zb = (-0.30, 0.30) if idx % 2 == 0 else (0.30, -0.30)
        for sy in (-1, 1):
            yc = sy * 0.48
            strut_3d(mb, (xa, yc, za), (xb, yc, zb), 0.036, 6, C.STEEL)
        ya, yb = (-0.36, 0.36) if idx % 2 == 0 else (0.36, -0.36)
        strut_3d(mb, (xa, ya, 0.43), (xb, yb, 0.43), 0.034, 6, C.STEEL_D)
    # Segmented cyan & gold LED light bar along the front lower chord
    for i in range(6):
        lx0 = -1.95 + i * 0.66
        lx1 = lx0 + 0.54
        # zfix: back face 5 mm in front of the vertical struts' faces (y=-0.42), so they don't coincide
        mb.box(lx0, lx1, -0.58, -0.425, -0.28, -0.15, C.LED if i % 2 == 0 else C.LIGHT)
    # 4 underslung cylindrical stage Par-Can spotlights with cooling fins & barn-door shutters
    for xc in (-1.62, -0.54, 0.54, 1.62):
        # Yoke mounting bracket
        mb.box(xc - 0.16, xc + 0.16, -0.14, 0.14, -0.31, -0.22, C.DGRAY)
        for sx in (-1, 1):
            mb.box(xc + sx * 0.15 - 0.02, xc + sx * 0.15 + 0.02, -0.08, 0.08, -0.44, -0.23, C.DGRAY)
        # Stepped cylindrical lamp housing + glowing Fresnel lens
        prof = [
            (0.14, -0.53, C.BLK),
            (0.22, -0.50, C.BLK),
            (0.22, -0.34, C.STEEL_D),
            (0.18, -0.32, C.BLK),
            (0.18, -0.24, None),
        ]
        cyl_axis(mb, "Z", prof, 10, C.LIGHT, C.BLK, xc, 0.0)
        # 4 barn-door light shutter flaps around the spotlight rim
        # zfix: flap tops at -0.495 (not -0.49): the +/-y flaps touched the bottom of the lower cross strut back to back
        for s in (-1, 1):
            mb.box(xc + s * 0.21 - 0.02, xc + s * 0.21 + 0.02, -0.14, 0.14, -0.55, -0.495, C.BLK)
            mb.box(xc - 0.14, xc + 0.14, s * 0.21 - 0.02, s * 0.21 + 0.02, -0.55, -0.495, C.BLK)
    return mb


def b_DynoCabinet():
    mb = MB()
    # Heavy steel base frame & caster pads setting exact X/Y/bottom-Z bounds: 1.4 x 4.8 x 2.6
    mb.box(-0.70, 0.70, -2.40, 2.40, -1.30, -1.16, C.DGRAY, top=C.BLK)
    # 4 heavy-duty cylindrical caster wheels under the base
    for yc in (-2.05, -0.70, 0.65, 2.00):
        cyl_axis(mb, "X", [(0.08, -0.62, C.BLK), (0.08, -0.48, None)], 8, C.STEEL, C.STEEL, yc, -1.21)
        cyl_axis(mb, "X", [(0.08, 0.48, C.BLK), (0.08, 0.62, None)], 8, C.STEEL, C.STEEL, yc, -1.21)
    # Main red powder-coated mechanic tool cabinet body
    mb.box(-0.64, 0.64, -2.32, 0.96, -1.15, 0.06, C.RED, top=TEAM["Red"][1])
    # Brushed steel corner bumper guards
    for sx in (-1, 1):
        for yc in (-2.30, 0.94):
            x0, x1 = (0.65, 0.69) if sx > 0 else (-0.69, -0.65)
            mb.box(x0, x1, yc - 0.06, yc + 0.06, -1.14, 0.05, C.STEEL_D)
    # 3 columns x 4 graduated tool drawers with chrome pull handles & gold lock cylinders on both sides
    drawer_z = ((-1.08, -0.78), (-0.74, -0.50), (-0.46, -0.24), (-0.20, 0.01))
    for sx in (-1, 1):
        # zfix: inner face at |x|=0.655 (not 0.65) so the outer drawers don't share a plane with the corner bumpers
        dx0, dx1 = (0.655, 0.68) if sx > 0 else (-0.68, -0.655)
        hx0, hx1 = (0.69, 0.70) if sx > 0 else (-0.70, -0.69)
        for yc in (-1.78, -0.68, 0.42):
            for z0, z1 in drawer_z:
                mb.box(dx0, dx1, yc - 0.48, yc + 0.48, z0, z1, TEAM["Red"][1])
                mb.box(hx0, hx1, yc - 0.38, yc + 0.38, z1 - 0.07, z1 - 0.02, C.OFFWHITE)
            # Top drawer key lock
            mb.box(hx0, hx1, yc + 0.40, yc + 0.45, -0.09, -0.04, C.GOLD)
    # Stainless steel workbench counter top
    mb.box(-0.70, 0.70, -2.36, 1.04, 0.07, 0.19, C.STEEL, top=C.OFFWHITE)
    # 3D Bench Vise + Open Diagnostic Laptop on the front end of the workbench (y in [-2.32, -1.55])
    mb.box(-0.62, -0.22, -2.26, -1.86, 0.20, 0.34, C.NAVY, top=C.STEEL)
    mb.box(-0.58, -0.26, -2.24, -2.12, 0.35, 0.48, C.STEEL)
    mb.box(-0.58, -0.26, -1.98, -1.86, 0.35, 0.48, C.STEEL)
    cyl_axis(mb, "Y", [(0.035, -2.34, C.OFFWHITE), (0.035, -1.80, None)], 8, C.GOLD, C.GOLD, -0.42, 0.28)
    # Open Diagnostic Laptop on the counter (right side)
    mb.box(0.18, 0.58, -2.24, -1.72, 0.20, 0.24, C.BLK, top=C.STEEL_D)
    mb.box(0.18, 0.23, -2.22, -1.74, 0.25, 0.56, C.BLK)
    mb.box(0.24, 0.26, -2.18, -1.78, 0.28, 0.52, C.LED)
    # Upper Dyno Telemetry Console Hutch (y in [-1.50, 0.92])
    mb.box(-0.48, 0.48, -1.50, 0.92, 0.20, 1.14, C.DGRAY, top=C.BLK)
    # Overhanging sloped sun-visor canopy hood on top of the telemetry console
    mb.box(-0.62, 0.62, -1.56, 0.98, 1.15, 1.22, C.BLK, top=C.DGRAY)
    # Twin cylindrical warning strobe beacons on top of the canopy (reaches exact top Z = 1.30)
    for yc, bcol in ((-1.10, C.ORANGE), (0.50, C.YEL)):
        cyl_axis(mb, "Z", [(0.16, 1.23, C.DGRAY), (0.14, 1.25, bcol), (0.11, 1.30, None)], 10, C.DGRAY, C.LIGHT, 0.0, yc)
    # Dual recessed telemetry screens + 3D live horsepower bar graphs + E-stop button on both -X and +X faces
    for sx in (-1, 1):
        bx0, bx1 = (0.49, 0.53) if sx > 0 else (-0.53, -0.49)
        gx0, gx1 = (0.54, 0.57) if sx > 0 else (-0.57, -0.54)
        # Left screen: Navy oscilloscope with 6 3D telemetry bars
        mb.box(bx0, bx1, -1.40, -0.34, 0.38, 1.06, C.NAVY)
        bar_cols = (C.LED, C.LED, C.EXIT, C.YEL, C.ORANGE, C.RED)
        bar_h = (0.52, 0.62, 0.74, 0.86, 0.96, 1.02)
        for bi in range(6):
            by0 = -1.32 + bi * 0.155
            mb.box(gx0, gx1, by0, by0 + 0.11, 0.42, bar_h[bi], bar_cols[bi])
        # Right screen: Cyan dyno curve monitor + status LEDs
        mb.box(bx0, bx1, -0.22, 0.82, 0.38, 1.06, C.SCREEN)
        mb.box(gx0, gx1, -0.14, 0.74, 0.68, 0.75, C.LED)
        mb.box(gx0, gx1, -0.14, 0.42, 0.82, 0.96, C.YEL)
        mb.box(gx0, gx1, 0.48, 0.74, 0.82, 0.96, C.RED)
        # Lower control shelf with red E-Stop mushroom button & rotary knobs
        mb.box(bx0, gx1, -1.40, 0.82, 0.22, 0.33, C.STEEL_D)
        for ky, kcol in ((-1.20, C.RED), (-0.85, C.YEL), (-0.50, C.EXIT), (0.20, C.OFFWHITE), (0.55, C.OFFWHITE)):
            mb.box(gx0, gx1, ky - 0.06, ky + 0.06, 0.34, 0.36, kcol)
    # Rear Deck (y in [1.06, 2.38]): Twin 12-sided cylindrical Nitro/Air Tanks + Ribbed 55-Gallon Fuel Barrel
    for xc, tcol in ((-0.36, C.ORANGE), (0.36, C.YEL)):
        t_prof = [
            (0.22, -1.14, C.DGRAY),
            (0.22, -1.04, tcol),
            (0.22, 0.62, tcol),
            (0.17, 0.76, tcol),
            (0.08, 0.84, C.STEEL),
            (0.05, 0.98, C.GOLD),
            (0.09, 1.04, C.GOLD),
            (0.04, 1.12, None),
        ]
        cyl_axis(mb, "Z", t_prof, 12, C.DGRAY, C.GOLD, xc, 1.44)
        # Round pressure gauge on each bottle
        gx_s = -0.26 if xc < 0 else 0.26
        gx_e = -0.32 if xc < 0 else 0.32
        cyl_axis(mb, "X", [(0.07, min(gx_s, gx_e), C.WHITE), (0.07, max(gx_s, gx_e), None)], 8, C.WHITE, C.WHITE, 1.44, 0.94)
    # Steel clamping strap across both tanks
    mb.box(-0.62, 0.62, 1.18, 1.70, 0.12, 0.22, C.STEEL_D)
    # 12-sided ribbed 55-gallon Motorsport Racing Fuel Drum at the back (y = 2.04)
    drum_prof = [
        (0.32, -1.14, C.RED),
        (0.32, -0.86, C.YEL),
        (0.34, -0.82, C.YEL),
        (0.32, -0.78, C.RED),
        (0.32, -0.48, C.WHITE),
        (0.34, -0.44, C.WHITE),
        (0.32, -0.40, C.RED),
        (0.32, -0.12, C.YEL),
        (0.34, -0.08, C.YEL),
        (0.32, -0.04, None),
    ]
    cyl_axis(mb, "Z", drum_prof, 12, C.DGRAY, C.STEEL, 0.0, 2.04)
    return mb


def b_DynoRamp():
    mb = MB()
    # Bevelled trapezoid pit curbs, tubular steel guide rails, and sloped wheel chocks: 4.0 x 6.6 x 0.28
    for sx in (-1, 1):
        # 5 alternating Yellow / Black bevelled trapezoid hazard curbs along Y: [-3.30, 3.30]
        lo_x = [-2.00, -1.96] if sx < 0 else [1.62, 1.66]
        hi_x = [-1.62, -1.66] if sx < 0 else [2.00, 1.96]
        for i in range(5):
            y0 = -3.30 + i * 1.325
            y1 = y0 + 1.30
            col = C.YEL if i % 2 == 0 else C.BLK
            top_col = C.YEL if i % 2 == 0 else C.DGRAY
            prism(mb, [-0.14, 0.08], lo_x, hi_x, [col], [col], [col], top_col, C.DGRAY, "Y", y0, y1)
            # Anchor bolt heads on top of curb
            bx = -1.81 if sx < 0 else 1.81
            for by in (y0 + 0.30, y1 - 0.30):
                mb.box(bx - 0.05, bx + 0.05, by - 0.05, by + 0.05, 0.09, 0.13, C.STEEL)
        # Raised 8-sided tubular steel inner guide rail + 6 stanchion brackets
        rx = -1.51 if sx < 0 else 1.51
        cyl_axis(mb, "Y", [(0.06, -3.20, C.STEEL), (0.06, 3.20, None)], 8, C.OFFWHITE, C.OFFWHITE, rx, 0.08, 0.0)
        for sy_i in range(6):
            by = -2.90 + sy_i * 1.16
            mb.box(rx - 0.07, rx + 0.07, by - 0.08, by + 0.08, -0.14, 0.01, C.STEEL_D)
        # Sloped wedge wheel chocks + red tie-down anchor blocks at front & rear
        px0, px1 = (-1.40, -1.16) if sx < 0 else (1.16, 1.40)
        for sy in (-1, 1):
            yc = sy * 2.85
            prism(mb, [-0.14, 0.08], [yc - 0.30, yc - 0.16], [yc + 0.30, yc + 0.16],
                  [C.RED], [C.RED], [C.YEL], C.YEL, C.DGRAY, "X", px0, px1)
    return mb


def b_DynoSideWall():
    mb = MB()
    # Full-height repair shop side wall with H-beams, roll-up doors, torsion springs, fire extinguishers & pegboards: 1.2 x 32.0 x 14.0
    mb.box(-0.36, 0.36, -16.0, 16.0, -7.0, 7.0, C.WALL, top=C.COPING)
    for sx in (-1, 1):
        fl_x0, fl_x1 = (0.48, 0.60) if sx > 0 else (-0.60, -0.48)
        wb_x0, wb_x1 = (0.38, 0.47) if sx > 0 else (-0.47, -0.38)
        det_x0, det_x1 = (0.38, 0.48) if sx > 0 else (-0.48, -0.38)
        pr_x0, pr_x1 = (0.50, 0.58) if sx > 0 else (-0.58, -0.50)
        # 5 flanged steel H-beam columns + yellow base plates
        for yc in (-15.75, -7.88, 0.0, 7.88, 15.75):
            mb.box(wb_x0, wb_x1, yc - 0.12, yc + 0.12, -7.0, 7.0, C.BLK)
            mb.box(fl_x0, fl_x1, yc - 0.25, yc + 0.25, -7.0, 7.0, C.STEEL_D)
            mb.box(pr_x0, pr_x1, yc - 0.24, yc + 0.24, -6.98, -6.30, C.YEL)
        # 4 workshop wall bays between the columns
        for idx, yc in enumerate((-11.82, -3.94, 3.94, 11.82)):
            # Lower dark concrete wainscot & double yellow/orange safety dado stripes
            mb.box(det_x0, det_x1, yc - 3.45, yc + 3.45, -6.95, -4.85, C.DGRAY)
            mb.box(det_x0, det_x1, yc - 3.45, yc + 3.45, -4.80, -4.52, C.YEL)
            mb.box(det_x0, det_x1, yc - 3.45, yc + 3.45, -4.48, -4.32, C.ORANGE)
            if idx in (0, 3):
                # Roll-up steel service door: vertical tracks, overhead torsion-spring cylinder, and 7 slats with window lites
                for dy in (-2.92, 2.92):
                    mb.box(pr_x0, pr_x1, yc + dy - 0.10, yc + dy + 0.10, -4.25, 1.60, C.STEEL_D)
                cyl_axis(mb, "Y", [(0.11, yc - 2.95, C.ORANGE), (0.11, yc + 2.95, None)], 10, C.STEEL_D, C.STEEL_D, sx * 0.48, 1.82)
                for i in range(7):
                    z0 = -4.22 + i * 0.80
                    scol = C.BLK if i == 0 else C.STEEL
                    mb.box(det_x0, det_x1, yc - 2.78, yc + 2.78, z0, z0 + 0.72, scol)
                    if i == 4:
                        for wy in (-1.65, 0.0, 1.65):
                            mb.box(pr_x0, pr_x1, yc + wy - 0.55, yc + wy + 0.55, z0 + 0.12, z0 + 0.60, C.LED)
            else:
                # Mechanic pegboard bay: dark framed red pegboard, 3D wrench rack, air hose reel, breaker box & fire extinguisher
                mb.box(det_x0, det_x1, yc - 2.55, yc + 1.45, -3.85, 0.75, C.RED)
                mb.box(pr_x0, pr_x1, yc - 2.65, yc + 1.55, 0.80, 1.12, C.YEL)
                # 6 graduated chrome wrenches & tool silhouettes on the pegboard
                for wi in range(6):
                    wy = yc - 2.20 + wi * 0.52
                    wh = 0.35 + wi * 0.12
                    mb.box(pr_x0, pr_x1, wy - 0.08, wy + 0.08, -1.60, -1.60 + wh, C.OFFWHITE)
                # Wall-mounted round compressed-air hose reel on the pegboard
                cyl_axis(mb, "X", [(0.42, pr_x0, C.YEL), (0.42, pr_x1, None)], 10, C.RED, C.RED, yc + 0.90, -2.50)
                # Orange electrical breaker box + fire extinguisher
                mb.box(pr_x0, pr_x1, yc + 1.80, yc + 2.55, -2.60, -1.20, C.ORANGE)
                mb.box(pr_x0, pr_x1, yc + 2.65, yc + 3.20, -3.80, -3.10, C.RED)
            # Upper clerestory multi-pane industrial windows with steel mullions & transoms
            mb.box(det_x0, det_x1, yc - 3.30, yc + 3.30, 2.35, 2.68, C.STEEL_D)
            mb.box(det_x0, det_x1, yc - 3.30, yc + 3.30, 5.55, 5.82, C.STEEL_D)
            for dy in (-2.15, 0.0, 2.15):
                for dz0, dz1 in ((2.75, 4.05), (4.18, 5.48)):
                    mb.box(det_x0, det_x1, yc + dy - 0.92, yc + dy + 0.92, dz0, dz1, C.LED)
    return mb


def b_DynoRoof():
    mb = MB()
    # Industrial garage ceiling with flanged I-beam rafters, spiral HVAC ducts, diagonal braces & twin-tube LED fixtures: 44.0 x 32.0 x 1.2
    mb.box(-22.0, 22.0, -16.0, 16.0, 0.22, 0.60, C.WALL_B)
    # 5 heavy flanged transverse steel rafters
    for yc in (-15.70, -7.85, 0.0, 7.85, 15.70):
        mb.box(-22.0, 22.0, yc - 0.16, yc + 0.16, -0.50, 0.18, C.STEEL_D)
        mb.box(-22.0, 22.0, yc - 0.30, yc + 0.30, -0.60, -0.51, C.STEEL)
    for yc in (-11.78, -3.92, 3.92, 11.78):
        # Twin 10-sided cylindrical spiral galvanized HVAC ventilation ducts + diffuser collars
        for xc in (-13.5, 13.5):
            cyl_axis(mb, "Y", [(0.34, yc - 3.55, C.STEEL), (0.34, yc + 3.55, None)], 10, C.STEEL_D, C.STEEL_D, xc, -0.18)
            for dy in (-2.0, 0.0, 2.0):
                mb.box(xc - 0.42, xc + 0.42, yc + dy - 0.18, yc + dy + 0.18, -0.58, -0.54, C.YEL)
        # Diagonal tubular roof wind-bracing struts
        for xc in (-18.0, -6.0, 6.0, 18.0):
            strut_3d(mb, (xc - 2.8, yc - 3.3, 0.02), (xc + 2.8, yc + 3.3, 0.02), 0.08, 6, C.STEEL_D)
        # 5 industrial twin-tube LED shop-light troffer hoods per bay
        for xc in (-18.5, -8.5, 0.0, 8.5, 18.5):
            mb.box(xc - 2.30, xc + 2.30, yc - 0.85, yc + 0.85, -0.18, 0.16, C.DGRAY)
            for ty in (-0.36, 0.36):
                mb.box(xc - 2.15, xc + 2.15, yc + ty - 0.22, yc + ty + 0.22, -0.34, -0.20, C.LIGHT, top=C.LIGHT)
    return mb


def b_DynoServiceBay():
    mb = MB()
    # High-detail 2-post hydraulic car lift + round 12-sided racing slick tire rack + oil drum: 2.2 x 5.6 x 3.8
    mb.box(-1.10, 1.10, -2.80, 2.80, -1.90, -1.78, C.DGRAY, top=C.WALKWAY)
    # Yellow/black safety toe-guards along platform edges
    for sx in (-1, 1):
        x0, x1 = (-1.08, -0.96) if sx < 0 else (0.96, 1.08)
        mb.box(x0, x1, -2.74, 2.74, -1.77, -1.71, C.YEL)
    # 2-Post Asymmetric Hydraulic Car Lift (yc in (-2.00, 0.50))
    for yc in (-2.00, 0.50):
        # Heavy bolted base plate + gussets
        mb.box(-0.56, 0.56, yc - 0.38, yc + 0.38, -1.77, -1.62, C.YEL)
        # Flanged H-beam lift column (outer navy channels + inner steel guide + chrome hydraulic piston cylinder)
        mb.box(-0.30, 0.30, yc - 0.26, yc - 0.14, -1.60, 1.66, C.NAVY)
        mb.box(-0.30, 0.30, yc + 0.14, yc + 0.26, -1.60, 1.66, C.NAVY)
        mb.box(-0.14, 0.14, yc - 0.12, yc + 0.12, -1.60, 1.66, C.BLK)
        cyl_axis(mb, "Z", [(0.07, -1.58, C.STEEL), (0.05, 0.20, C.OFFWHITE), (0.05, 1.62, None)], 8, C.STEEL_D, C.STEEL_D, 0.0, yc)
        # Yellow hydraulic carriage + 2 angled telescoping swing-arms with round rubber lift pads
        mb.box(-0.38, 0.38, yc - 0.32, yc + 0.32, -1.22, -0.68, C.YEL)
        for sx in (-1, 1):
            for dy_arm in (-0.50, 0.50):
                p_start = (sx * 0.42, yc + dy_arm * 0.35, -1.08)
                p_end = (sx * 0.90, yc + dy_arm, -1.08)
                strut_3d(mb, p_start, p_end, 0.065, 6, C.YEL)
                # Round rubber screw-pad adapter at the tip of each swing-arm
                cyl_axis(mb, "Z", [(0.11, -1.16, C.GOLD), (0.13, -1.00, C.BLK), (0.13, -0.94, None)], 10, C.GOLD, C.BLK, sx * 0.94, yc + dy_arm)
    # Side-mounted electric-hydraulic power unit & reservoir on the front lift column (y = -2.48)
    cyl_axis(mb, "Z", [(0.13, -0.55, C.RED), (0.13, 0.18, None)], 10, C.DGRAY, C.BLK, 0.0, -2.48)
    mb.box(-0.14, 0.14, -2.58, -2.38, 0.20, 0.82, C.OFFWHITE, top=C.BLK)
    # Overhead equalizer cable bridge + end pulley housings (reaches exact top Z = 1.90)
    mb.box(-0.34, 0.34, -2.42, 0.86, 1.68, 1.90, C.YEL, top=C.ORANGE)
    for yc in (-2.00, 0.50):
        strut_3d(mb, (0.0, yc - (0.35 if yc > 0 else -0.35), 1.20), (0.0, yc - (0.85 if yc > 0 else -0.85), 1.64), 0.055, 6, C.STEEL_D)
    # 2-Tier Tubular Steel Racing Slick Tire Rack (y in [1.08, 2.72]) with 6 Round 12-Sided Racing Tires!
    for yc in (1.12, 2.68):
        for sx in (-1, 1):
            ux = sx * 0.44
            mb.box(ux - 0.06, ux + 0.06, yc - 0.06, yc + 0.06, -1.76, 1.05, C.RED)
        strut_3d(mb, (-0.36, yc, -1.55), (0.36, yc, 0.85), 0.04, 6, C.STEEL_D)
    for zc in (-1.18, -0.02):
        for sx in (-1, 1):
            mb.box(sx * 0.38 - 0.05, sx * 0.38 + 0.05, 1.20, 2.60, zc - 0.05, zc + 0.05, C.YEL)
    # 6 actual round 12-sided wide racing slick tires with deep-dish alloy rims & center-lock hubs
    for tier_idx, zc_tire in enumerate((-0.66, 0.50)):
        hub_col = C.GOLD if tier_idx == 0 else C.LED
        for yc_tire in (1.42, 1.90, 2.38):
            tire_prof = [
                (0.16, -0.34, hub_col),
                (0.24, -0.30, C.STEEL),
                (0.36, -0.26, C.DGRAY),
                (0.38, -0.20, C.BLK),
                (0.38, 0.20, C.BLK),
                (0.36, 0.26, C.DGRAY),
                (0.24, 0.30, C.STEEL),
                (0.16, 0.34, None),
            ]
            cyl_axis(mb, "X", tire_prof, 12, hub_col, hub_col, yc_tire, zc_tire)
    # Mechanic Red Rolling Creeper on the floor between the lift columns
    mb.box(-0.28, 0.28, -1.35, -0.35, -1.75, -1.66, C.RED, top=C.BLK)
    mb.box(-0.22, 0.22, -1.32, -1.12, -1.65, -1.59, C.YEL)
    return mb


def b_StuntFinishPost():
    mb = MB()
    zb = [-2.72 + 0.5 * i for i in range(11)]
    rings = [ring4(0.40, -3.0), ring4(0.40, -2.8), ring4(0.33, zb[0])]
    seg = [C.DGRAY, C.DGRAY]
    for b in range(10):   # checker bands: colour alternates per band and per side
        rings.append(ring4(0.33, zb[b + 1]))
        seg.append((lambda bb: (lambda i: C.BLK if (bb + i) % 2 else C.WHITE))(b))
    for h, z, c in [(0.38, 2.34, C.DGRAY), (0.38, 2.94, C.LIGHT), (0.30, 3.0, C.DGRAY)]:   # light box
        rings.append(ring4(h, z))
        seg.append(c)
    loft(mb, rings, seg, C.DGRAY, C.LIGHT)
    return mb


def b_StuntFinishBanner():
    mb = MB()
    xs = [-7.6 + 0.6 * i for i in range(8)] + [3.4 + 0.6 * i for i in range(8)]
    zs = [-0.6, 0.0, 0.6]

    def f(i, j, x, y):
        if abs(x) < 3.4:
            return (C.BLK, "l")
        return (C.BLK if (i + j) % 2 else C.WHITE, "c")
    slab(mb, grid(xs, zs, f), [-0.15, 0.15], FRONT(0.0), lambda t, k: C.BLK)
    blank5, blank3 = "00000", "000"
    glyph = lambda key, top=None, bottom=None: (
        [top or (blank3 if key == "I" else blank5), blank3 if key == "I" else blank5] + FONT[key] + [bottom or (blank3 if key == "I" else blank5)])
    word = [glyph("F"), glyph("I", top="010"), glyph("N"), glyph("I", top="010"), glyph("S", bottom="00100")]
    cells = text_cells(word, 0.16, 0.10, 0.5)
    for mp in (FRONT(-0.13), BACK(0.13)):
        slab(mb, [(c, C.WHITE, "t") for c in cells], [0.0, 0.07], mp, lambda t, k: C.OFFWHITE, bot=C.OFFWHITE)
    return mb


def b_StuntSweeper():
    mb = MB()
    B = [-4.85, -3.48, -2.12, -0.75]
    pads = [C.RED, C.WHITE, C.RED]
    Ls = [(-5.10, 0.60, pads[0]), (-5.02, 0.88, pads[0]), (-4.90, 1.0, pads[0])]
    for p in range(3):
        x1 = B[p + 1]
        Ls.append((x1 - 0.10, 1.0, pads[p]))
        if p < 2:
            Ls.append((x1, 0.90, pads[p + 1]))
            Ls.append((x1 + 0.10, 1.0, pads[p + 1]))
    Ls[-1] = (Ls[-1][0], 1.0, C.HUB)
    Ls += [(-0.75, 0.88, C.HUB), (-0.68, 0.94, C.HUB)]
    R = []
    for m in range(len(Ls) - 1, -1, -1):
        x, s, _ = Ls[m]
        R.append((-x, s, Ls[m - 1][2] if m > 0 else None))
    sec = Ls + R
    hy, hz, ch = 0.45, 0.60, 0.15
    rings = [[(x, a * 1.0, b) for a, b, _ in ring8(hy * s, hz * s, ch * s, 0)] for x, s, _ in sec]
    loft(mb, rings, [c for _, _, c in sec[:-1]], C.RED, C.RED)
    return mb


def b_StuntHub():
    mb = MB()
    prof = [(0.60, -1.0, C.DGRAY), (0.60, -0.86, C.DGRAY), (0.52, -0.80, C.DGRAY), (0.52, 0.50, C.YEL),
            (0.56, 0.56, C.YEL), (0.56, 0.80, C.YEL), (0.52, 0.86, C.DGRAY), (0.52, 0.94, C.DGRAY),
            (0.46, 1.0, C.YEL), (0.30, 1.0, None)]
    lathe(mb, prof, 16, C.DGRAY, C.HUB)
    return mb


PARTS = [
    ("SpleefCell", b_SpleefCell, (7.92, 7.92, 1.0)),
    ("NumberCell", b_NumberCell, (4.92, 4.92, 1.0)),
    ("MazeWall", b_MazeWall, (1.0, 7.0, 14.0)),
    ("MazeBlock", b_MazeBlock, (7.0, 7.0, 14.0)),
    ("MazeFloor", b_MazeFloor, (224.0, 224.0, 1.0)),
    ("MazeExit", b_MazeExit, (6.3, 6.3, 0.06)),
    ("CtfFloor", b_CtfFloor, (140.0, 76.0, 1.0)),
    ("CtfWall", b_CtfWall, (1.0, 10.0, 3.0)),
    ("CtfBlock", b_CtfBlock, (8.0, 14.0, 3.0)),
    ("CtfRamp", b_CtfRamp, (10.0, 8.0, 0.5)),
    ("CtfBase_Red", lambda: b_CtfBase("Red"), (16.0, 16.0, 0.06)),
    ("CtfBase_Blue", lambda: b_CtfBase("Blue"), (16.0, 16.0, 0.06)),
    ("Flag_Red", lambda: b_Flag("Red"), None),
    ("Flag_Blue", lambda: b_Flag("Blue"), None),
    ("DynoFloor", b_DynoFloor, (62.0, 30.0, 1.0)),
    ("DynoWall", b_DynoWall, (62.0, 1.0, 10.0)),
    ("DynoScreen", b_DynoScreen, (49.6, 0.2, 4.0)),
    ("DynoBay", b_DynoBay, (5.8, 7.0, 0.02)),
    ("DynoRoller", b_DynoRoller, (0.5, 0.5, 2.4)),
    ("DynoPost", b_DynoPost, (0.3, 6.0, 2.0)),
    ("DynoFanStand", b_DynoFanStand, (1.8, 1.0, 1.6)),
    ("DynoFanRotor", b_DynoFanRotor, (1.1, 0.24, 1.1)),
    ("DynoTruss", b_DynoTruss, (4.6, 1.2, 1.1)),
    ("DynoCabinet", b_DynoCabinet, (1.4, 4.8, 2.6)),
    ("DynoRamp", b_DynoRamp, (4.0, 6.6, 0.28)),
    ("DynoSideWall", b_DynoSideWall, (1.2, 32.0, 14.0)),
    ("DynoRoof", b_DynoRoof, (44.0, 32.0, 1.2)),
    ("DynoServiceBay", b_DynoServiceBay, (2.2, 5.6, 3.8)),
    ("StuntFinishPost", b_StuntFinishPost, (0.8, 0.8, 6.0)),
    ("StuntFinishBanner", b_StuntFinishBanner, (15.2, 0.4, 1.2)),
    ("StuntSweeper", b_StuntSweeper, (10.2, 0.9, 1.2)),
    ("StuntHub", b_StuntHub, (1.2, 1.2, 2.0)),
]

# ------------------------------------------------------------------ checks

def check(ob, target):
    me = ob.data
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.normal_update()
    vs = [v.co for v in bm.verts]
    mn = Vector((min(v.x for v in vs), min(v.y for v in vs), min(v.z for v in vs)))
    mx = Vector((max(v.x for v in vs), max(v.y for v in vs), max(v.z for v in vs)))
    dims = mx - mn
    ctr = (mx + mn) / 2
    tris = sum(len(f.verts) - 2 for f in bm.faces)
    nonman = sum(1 for e in bm.edges if len(e.link_faces) != 2)
    open_e = sum(1 for e in bm.edges if len(e.link_faces) == 1)
    seen, dup = set(), 0
    for f in bm.faces:
        k = tuple(sorted(v.index for v in f.verts))
        dup += k in seen
        seen.add(k)
    uvl = bm.loops.layers.uv.active
    uv_bad = 0
    for f in bm.faces:
        cells = {(int(l[uvl].uv.x * 16), int(l[uvl].uv.y * 16)) for l in f.loops}
        uv_bad += len(cells) != 1
    vol = 0.0
    for f in bm.faces:
        p = [l.vert.co for l in f.loops]
        for i in range(1, len(p) - 1):
            vol += p[0].dot(p[i].cross(p[i + 1])) / 6.0
    bm.free()
    r = {"dims": [round(d, 4) for d in dims], "center": [round(c, 4) for c in ctr], "min": [round(c, 4) for c in mn],
         "tris": tris, "nonmanifold_edges": nonman, "open_edges": open_e, "dup_faces": dup, "uv_bad_faces": uv_bad,
         "materials": len(me.materials), "signed_volume": round(vol, 4)}
    if target:
        r["target"] = list(target)
        r["dims_ok"] = all(abs(d - t) <= 0.01 * t + 1e-6 for d, t in zip(dims, target))
        r["pivot_ok"] = all(abs(c) < 1e-4 for c in ctr)
    else:
        r["target"] = "real size"
        r["dims_ok"] = abs(mn.z) < 1e-6
        r["pivot_ok"] = abs(mn.z) < 1e-6 and abs(ctr.x) < 1e-4
    return r


def bbox_world(objs):
    pts = [o.matrix_world @ Vector(c) for o in objs for c in o.bound_box]
    mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return mn, mx


# ------------------------------------------------------------------ main

def main():
    # PARTY_KEYS=DynoScreen,DynoTruss : every part is still built (Party.blend stays complete), but only these
    # keys are exported / rendered / read back; their entries are merged into the existing party_report.json
    keys = {k.strip() for k in os.environ.get("PARTY_KEYS", "").split(",") if k.strip()}
    unknown = keys - {k for k, _, _ in PARTS}
    if unknown:
        raise SystemExit("PARTY_KEYS: unknown keys %s" % sorted(unknown))
    L.new_scene()
    try:
        bpy.ops.preferences.addon_enable(module="io_scene_fbx")
    except Exception:
        pass
    objs, report = [], {}
    for key, fn, target in PARTS:
        ob = fn().build(key)
        objs.append(ob)
        report[key] = check(ob, target)
    # lay the parts out in a row inside the .blend (FBX export puts each one back at the origin)
    x = 0.0
    for ob in objs:
        w = ob.dimensions.x
        ob.location = (x + w / 2, 0, 0)
        x += w + 4.0
    new_cells = L.finish(BLEND)
    all_objs = objs
    if keys:
        objs = [o for o in objs if o.name in keys]
    # export
    for ob in objs:
        loc = ob.location.copy()
        ob.location = (0, 0, 0)
        bpy.ops.object.select_all(action="DESELECT")
        ob.select_set(True)
        bpy.context.view_layer.objects.active = ob
        bpy.context.view_layer.update()
        bpy.ops.export_scene.fbx(filepath=os.path.join(FBX_DIR, ob.name + ".fbx"), use_selection=True,
                                 object_types={"MESH"}, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
                                 axis_forward="-Z", axis_up="Y", bake_space_transform=True, use_mesh_modifiers=True,
                                 mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False, path_mode="AUTO")
        ob.location = loc
    # preview renders
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_WORKBENCH"
    sc.render.resolution_x, sc.render.resolution_y = 960, 720
    sc.render.image_settings.file_format = "PNG"
    sh = sc.display.shading
    sh.light = "STUDIO"
    sh.color_type = "TEXTURE"
    sh.show_cavity = True
    sh.show_shadows = False
    w = bpy.data.worlds.new("W")
    w.color = (0.62, 0.78, 0.95)
    sc.world = w
    cd = bpy.data.cameras.new("_cam")
    cam = bpy.data.objects.new("_cam", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam
    cd.lens = 50
    cd.clip_start = 0.01
    cd.clip_end = 5000
    for ob in objs:
        for o in all_objs:
            o.hide_render = o is not ob
        mn, mx = bbox_world([ob])
        ctr = (mn + mx) / 2
        diag = (mx - mn).length
        d = Vector((0.9, -1.3, 0.85)).normalized()
        cam.location = ctr + d * (diag * 0.5 / math.sin(math.radians(15.0)) * 1.08)   # whole bbox sphere in the 50 mm vertical fov
        cam.rotation_euler = (ctr - cam.location).to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = os.path.join(RENDER_DIR, "party_" + ob.name + ".png")
        bpy.ops.render.render(write_still=True)
    for o in all_objs:
        o.hide_render = False
    bpy.data.objects.remove(cam)
    # FBX readback
    for ob in objs:
        before = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=os.path.join(FBX_DIR, ob.name + ".fbx"))
        new = [o for o in bpy.data.objects if o not in before]
        meshes = [o for o in new if o.type == "MESH"]
        bpy.context.view_layer.update()
        mn, mx = bbox_world(meshes)
        report[ob.name]["fbx"] = {"objects": len(new), "meshes": len(meshes), "types": sorted({o.type for o in new}),
                                  "dims": [round(v, 4) for v in (mx - mn)], "min": [round(v, 4) for v in mn],
                                  "materials": sorted({m.name for o in meshes for m in o.data.materials})}
        for o in new:
            bpy.data.objects.remove(o, do_unlink=True)
    rp = os.path.join(BUILD, "party_report.json")
    if keys and os.path.exists(rp):
        with open(rp, encoding="utf-8") as f:
            old = json.load(f).get("parts", {})
        old.update({k: v for k, v in report.items() if k in keys})
        report = old
    out = {"new_palette_cells": {k: list(v) for k, v in new_cells.items()}, "parts": report}
    with open(rp, "w", encoding="utf-8") as f:
        json.dump(out, f, indent=1)
    print("PARTY_DONE")


if __name__ == "__main__":
    main()

