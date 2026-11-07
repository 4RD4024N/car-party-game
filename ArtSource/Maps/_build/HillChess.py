# -*- coding: utf-8 -*-
# HillChess.py - TAC KAPMA: "Dev Satranc Parki" (Map_Hill_03). A giant chessboard on a stone plinth in a city park,
# bright spring morning: trees (some in blossom), benches, lamps, chess tables, a sunken hedge garden round the plinth,
# the city's houses beyond the park. Six big chess pieces slide one square at a time (code: HillChessMover).
#
# Run:  blender -b --factory-startup --python ArtSource/Maps/_build/HillChess.py
#       HILLCHESS_RENDERS=0 skips the preview renders.
# Out:
#   Assets/_Game/Art/Arenas/HillChess.fbx            whole map (ARENA_03_chess: ROAD_/SOLID_/DECO_/MK_ prefixes)
#   Assets/_Game/Art/Arenas/HillChess<Piece>[Dark].fbx  the moving pieces (Rook, Knight, Bishop, Pawn; white and Dark)
#   Assets/_Game/Art/Arenas/HillChessTarget.fbx      the glowing target frame (shown 2 s before a piece moves)
#   Assets/_Game/Art/Arenas/HillChessPigeon.fbx      a flying pigeon (the flock circles the park)
#   ArtSource/Maps/HillChess.blend, ArtSource/Maps/_build/hillchess_report.json, ArtSource/Renders/hillchess_*.png
#
# Layout (Blender X/Y = Unity x/z, Z up; board centre at the origin, board top z = 0):
#   8 x 8 squares of 6 m (48 m); a1 at (-21, -21). Border 2.5 m with a-h / 1-8 in brass; 0.3 m curb at 26.5..27.3.
#   Centre 2 x 2 squares: the dais, 13 x 13 m, top 0.8 m, ramps 8 m wide x 5 m long on all four sides; the ring r = 5.
#   Plinth walls drop 12 m into a hedge garden (the pit) out to a retaining wall at 46 m; park lawn at z = -1 beyond.
# Palette: build_bomb_factory snaps every colour to the nearest existing cell; the palette file is never written.
import bpy, math, os, sys, json, random
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402  (also patches arena_lib.cell_of to snap to existing cells)
A = F.A
import sumo_lib as S  # noqa: E402

OUT_ART = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "HillChess.blend")
OUT_REPORT = os.path.join(HERE, "hillchess_report.json")
OUT_REN = os.path.join(BASE, "ArtSource", "Renders")

SQ = 6.0            # square size
HB = 24.0           # board half size
BORDER = 26.5       # border outer edge
CURB = 27.3         # curb outer edge = plinth wall face
CURB_H = 0.3
DAIS = 6.5          # dais half size
DAIS_H = 0.8
RAMP_W = 4.0        # ramp half width
RAMP_L = 5.0
RING_R = 5.0
PIT_Z = -12.0
PIT_OUT = 46.0      # retaining wall inner face
WALL_OUT = 47.2
PARK_Z = -1.0
PARK_OUT = 147.0

C = dict(
    tile_l="#D8D1BE", tile_d="#45454A", grout="#6B6B70", border="#585C54", border_trim="#7C7F76", glyph="#D9B226",
    curb_top="#BDB5A2", curb_side="#9E9E98", wall="#A89F8C", wall_l="#B5AD98", wall_d="#8C8578", cornice="#D8D1BE",
    base="#7C7F76", dais_side="#B5AD98", dais_band="#8A8270", dais_rim="#D8D1BE", ring="#E0B030", crown="#F5CC1A",
    crown_d="#B58A20", ramp="#BDB5A2", ramp_d="#9E9E98", brass="#B58A20",
    grass_pit="#3F7A3A", grass_pit2="#4A7838", gravel="#8C806B", hedge="#2E5C29", hedge2="#3A7A3A", hedge3="#335C29",
    topiary="#4A8442", soil="#403326", bed_edge="#B5AD98",
    fl=["#D62828", "#FAD940", "#F0B8C0", "#F2F2ED", "#7A4FC9", "#F28C26"],
    lawn1="#6EAD4D", lawn2="#5B9040", lawn3="#6FA84A",
    bark="#6A4A28", leaves=["#4F8F45", "#5C9E4D", "#6FAE59", "#78B35E", "#3A7A3A"], blossom=["#F0B8C0", "#F0B8C0", "#F2F2ED"], water="#79C3E8",
    conifer=["#2F4A2B", "#2E5C29", "#335C29"],
    wood="#9E7A4C", wood_d="#6E4A2A", iron="#2A2A2E", lamp="#FFF2BF", lamp_post="#2A3A47",
    street="#2B2B30", stripe="#EFEFEA", sidewalk="#B9B8B0", lot="#9A9A94", curb="#C8C7C0",
    bld=["#F0E6D0", "#D9C79E", "#C46A45", "#F3E3A0", "#9DB08A", "#B5A784", "#EBDDBE", "#8F4230", "#B5553C", "#CFC8B6",
         "#4F7FB0", "#D64C6B"],
    glass="#3B4F60", frame="#F2F2ED", roof="#45423D", roof2="#5A1618",
    w="#F2F2ED", w_trim="#C8B88C", d="#2A2A2A", d_trim="#B58A20", target="#FF591A", target2="#FFE27A",
    pigeon="#8E949B", pigeon_d="#5C6068", pigeon_neck="#337342", beak="#4A4846", feet="#E8502A",
    awning=["#E63326", "#F2F2ED"], cart="#8FB4D9", umbrella=["#FAD940", "#F2F2ED"],
)

# ================================================================ helpers
b2 = F.b2


def ccw(pts):
    return F.ccw(pts)


def tile(mb, x0, x1, y0, y1, zt, zb, col, ch=0.04, inset=0.03):
    """A bevelled square slab: top at zt, chamfer ch, sides down to zb (no bottom)."""
    x0 += inset; x1 -= inset; y0 += inset; y1 -= inset
    a = [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]
    b = [(x0 + ch, y0 + ch), (x1 - ch, y0 + ch), (x1 - ch, y1 - ch), (x0 + ch, y1 - ch)]
    mb.face([(p[0], p[1], zt) for p in b], col, hint=(0, 0, 1))
    c = ((x0 + x1) / 2, (y0 + y1) / 2, zt - 1.0)
    for i in range(4):
        j = (i + 1) % 4
        mb.face([(a[i][0], a[i][1], zt - ch), (a[j][0], a[j][1], zt - ch), (b[j][0], b[j][1], zt), (b[i][0], b[i][1], zt)],
                col, away=c)
        mb.face([(a[i][0], a[i][1], zb), (a[j][0], a[j][1], zb), (a[j][0], a[j][1], zt - ch), (a[i][0], a[i][1], zt - ch)],
                col, away=(c[0], c[1], (zb + zt) / 2))


def square_ring(mb, r0, r1, z, col, up=True):
    """Flat square annulus |p| in [r0, r1] as four mitred trapezoids."""
    for k in range(4):
        q = [(r0, -r0), (r1, -r1), (r1, r1), (r0, r0)]
        pts = [rot(p, k) for p in q]
        mb.face([(p[0], p[1], z) for p in pts], col, hint=(0, 0, 1 if up else -1))


def rot(p, k):
    x, y = p
    for _ in range(k % 4):
        x, y = -y, x
    return (x, y)


def sector(mb, r0, r1, t0, t1, z0, z1, col, n=2):
    """Annular sector prism with no bottom."""
    ts = [t0 + (t1 - t0) * i / n for i in range(n + 1)]
    inner = [(r0 * math.cos(t), r0 * math.sin(t)) for t in ts]
    outer = [(r1 * math.cos(t), r1 * math.sin(t)) for t in ts]
    poly = outer + inner[::-1]
    for i in range(n):
        mb.face([(outer[i][0], outer[i][1], z1), (outer[i + 1][0], outer[i + 1][1], z1),
                 (inner[i + 1][0], inner[i + 1][1], z1), (inner[i][0], inner[i][1], z1)], col, hint=(0, 0, 1))
        tm = (ts[i] + ts[i + 1]) / 2
        mb.face([(outer[i][0], outer[i][1], z0), (outer[i + 1][0], outer[i + 1][1], z0),
                 (outer[i + 1][0], outer[i + 1][1], z1), (outer[i][0], outer[i][1], z1)], col, hint=(math.cos(tm), math.sin(tm), 0))
        mb.face([(inner[i][0], inner[i][1], z0), (inner[i + 1][0], inner[i + 1][1], z0),
                 (inner[i + 1][0], inner[i + 1][1], z1), (inner[i][0], inner[i][1], z1)], col, hint=(-math.cos(tm), -math.sin(tm), 0))
    for t, s in ((t0, -1), (t1, 1)):
        nx, ny = -math.sin(t) * s, math.cos(t) * s
        mb.face([(r0 * math.cos(t), r0 * math.sin(t), z0), (r1 * math.cos(t), r1 * math.sin(t), z0),
                 (r1 * math.cos(t), r1 * math.sin(t), z1), (r0 * math.cos(t), r0 * math.sin(t), z1)], col, hint=(nx, ny, 0))


def annulus(mb, r0, r1, z0, z1, col, n=48):
    """A flat ring slab (no bottom)."""
    ts = [2 * math.pi * i / n for i in range(n)]
    for i in range(n):
        t0, t1 = ts[i], ts[(i + 1) % n] if i + 1 < n else 2 * math.pi
        o0 = (r1 * math.cos(t0), r1 * math.sin(t0)); o1 = (r1 * math.cos(t1), r1 * math.sin(t1))
        i0 = (r0 * math.cos(t0), r0 * math.sin(t0)); i1 = (r0 * math.cos(t1), r0 * math.sin(t1))
        tm = (t0 + t1) / 2
        mb.face([(o0[0], o0[1], z1), (o1[0], o1[1], z1), (i1[0], i1[1], z1), (i0[0], i0[1], z1)], col, hint=(0, 0, 1))
        mb.face([(o0[0], o0[1], z0), (o1[0], o1[1], z0), (o1[0], o1[1], z1), (o0[0], o0[1], z1)], col, hint=(math.cos(tm), math.sin(tm), 0))
        mb.face([(i0[0], i0[1], z0), (i1[0], i1[1], z0), (i1[0], i1[1], z1), (i0[0], i0[1], z1)], col, hint=(-math.cos(tm), -math.sin(tm), 0))


def prism(mb, pts, z0, z1, col, top=None, bottom=False):
    F.pprism(mb, pts, z0, z1, col, top=top, bottom=bottom)


def xz_prism(mb, pts, y0, y1, col, side=None):
    """Extrude a convex (x, z) polygon along Y from y0 to y1."""
    prof = ccw(pts)
    F.ext_y(mb, prof, [y0, y1], lambda e, s: side or col, cap0=col, cap1=col)


def blob(mb, cx, cy, cz, rx, rz, col, n=7, rings=4, rnd=None, jit=0.0, rot0=0.0):
    """A low-poly ellipsoid (closed)."""
    prof = []
    for k in range(rings + 1):
        a = -math.pi / 2 + math.pi * k / rings
        prof.append((rx * math.cos(a), rz * math.sin(a)))
    prof[0] = (0.0, prof[0][1]); prof[-1] = (0.0, prof[-1][1])
    # revolve around (cx, cy), z offset cz
    for k in range(len(prof) - 1):
        a, b = prof[k], prof[k + 1]
        dr, dz = b[0] - a[0], b[1] - a[1]
        for i in range(n):
            t0 = rot0 + 2 * math.pi * i / n
            t1 = rot0 + 2 * math.pi * (i + 1) / n
            tm = (t0 + t1) / 2
            pts = [(cx + a[0] * math.cos(t0), cy + a[0] * math.sin(t0), cz + a[1]),
                   (cx + a[0] * math.cos(t1), cy + a[0] * math.sin(t1), cz + a[1]),
                   (cx + b[0] * math.cos(t1), cy + b[0] * math.sin(t1), cz + b[1]),
                   (cx + b[0] * math.cos(t0), cy + b[0] * math.sin(t0), cz + b[1])]
            mb.face(pts, col, hint=(math.cos(tm) * dz, math.sin(tm) * dz, -dr))


def cylz(mb, cx, cy, z0, z1, r0, r1, n, col, top=None):
    F.cyl(mb, cx, cy, z0, z1, r0, r1, n, col, top=top, bottom=False)


def pyramid(mb, cx, cy, z0, h, r, col, n=4, rot0=0.0):
    ring = [(cx + r * math.cos(rot0 + 2 * math.pi * i / n), cy + r * math.sin(rot0 + 2 * math.pi * i / n)) for i in range(n)]
    for i in range(n):
        a, b = ring[i], ring[(i + 1) % n]
        mb.face([(a[0], a[1], z0), (b[0], b[1], z0), (cx, cy, z0 + h)], col, away=(cx, cy, z0 + h * 0.3))


# ================================================================ glyphs (3 x 5 pixel font)
FONT = {
    "A": [".#.", "#.#", "###", "#.#", "#.#"], "B": ["##.", "#.#", "##.", "#.#", "##."],
    "C": [".##", "#..", "#..", "#..", ".##"], "D": ["##.", "#.#", "#.#", "#.#", "##."],
    "E": ["###", "#..", "##.", "#..", "###"], "F": ["###", "#..", "##.", "#..", "#.."],
    "G": [".##", "#..", "#.#", "#.#", ".##"], "H": ["#.#", "#.#", "###", "#.#", "#.#"],
    "1": [".#.", "##.", ".#.", ".#.", "###"], "2": ["##.", "..#", ".#.", "#..", "###"],
    "3": ["##.", "..#", ".#.", "..#", "##."], "4": ["#.#", "#.#", "###", "..#", "..#"],
    "5": ["###", "#..", "##.", "..#", "##."], "6": [".##", "#..", "###", "#.#", "###"],
    "7": ["###", "..#", ".#.", ".#.", ".#."], "8": ["###", "#.#", "###", "#.#", "###"],
}


def glyph(mb, ch, cx, cy, U, V, px, z0, h, col):
    rows = FONT[ch]
    on = lambda i, j: 0 <= j < 5 and 0 <= i < 3 and rows[j][i] == "#"

    def P(u, v, z):
        return (cx + u * U[0] + v * V[0], cy + u * U[1] + v * V[1], z)
    for j in range(5):
        for i in range(3):
            if not on(i, j):
                continue
            u0, u1 = (i - 1.5) * px, (i - 0.5) * px
            v1, v0 = (2.5 - j) * px, (1.5 - j) * px
            mb.face([P(u0, v0, z0 + h), P(u1, v0, z0 + h), P(u1, v1, z0 + h), P(u0, v1, z0 + h)], col, hint=(0, 0, 1))
            cen = P((u0 + u1) / 2, (v0 + v1) / 2, z0)
            for (di, dj, e) in ((1, 0, ((u1, v0), (u1, v1))), (-1, 0, ((u0, v0), (u0, v1))),
                                (0, -1, ((u0, v1), (u1, v1))), (0, 1, ((u0, v0), (u1, v0)))):
                if on(i + di, j + dj):
                    continue
                (ua, va), (ub, vb) = e
                pa, pb = P(ua, va, z0), P(ub, vb, z0)
                mid = ((pa[0] + pb[0]) / 2, (pa[1] + pb[1]) / 2)
                mb.face([pa, pb, P(ub, vb, z0 + h), P(ua, va, z0 + h)], col,
                        hint=(mid[0] - cen[0], mid[1] - cen[1], 0))


# ================================================================ the board, dais, plinth
def board(mb):
    # plinth top (the grout between the slabs), under the whole board and border
    mb.face([(-CURB, -CURB, -0.05), (CURB, -CURB, -0.05), (CURB, CURB, -0.05), (-CURB, CURB, -0.05)], C["grout"], hint=(0, 0, 1))
    for f in range(8):
        for r in range(8):
            if f in (3, 4) and r in (3, 4):
                continue  # under the dais
            x0, y0 = -HB + f * SQ, -HB + r * SQ
            tile(mb, x0, x0 + SQ, y0, y0 + SQ, 0.0, -0.12, C["tile_d"] if (f + r) % 2 == 0 else C["tile_l"])
    # border: two long pieces (x sides) and two short ones (y sides), end faces skipped where they meet
    for s in (-1, 1):
        x0, x1 = sorted((s * HB, s * BORDER))
        tile(mb, x0, x1, -BORDER, BORDER, 0.0, -0.12, C["border"], ch=0.06, inset=0.03)
        y0, y1 = sorted((s * HB, s * BORDER))
        tile(mb, -HB, HB, y0, y1, 0.0, -0.12, C["border"], ch=0.06, inset=0.03)
    # brass inlay rule along the inner edge of the border (raised 1.5 cm strips, mitred, no bottom)
    for k in range(4):
        q = [(HB + 0.25, -(HB + 0.25)), (HB + 0.45, -(HB + 0.45)), (HB + 0.45, HB + 0.45), (HB + 0.25, HB + 0.25)]
        pts = [rot(p, k) for p in q]
        prism(mb, pts, 0.0, 0.015, C["brass"])
    # coordinates: files a-h along the bottom / top, ranks 1-8 along left / right, for both players
    px = 0.34
    for i in range(8):
        c = (i - 3.5) * SQ
        L = "ABCDEFGH"[i]
        N = "12345678"[i]
        glyph(mb, L, c, -(HB + 1.35), (1, 0), (0, 1), px, 0.0, 0.02, C["glyph"])
        glyph(mb, L, c, HB + 1.35, (-1, 0), (0, -1), px, 0.0, 0.02, C["glyph"])
        glyph(mb, N, -(HB + 1.35), c, (1, 0), (0, 1), px, 0.0, 0.02, C["glyph"])
        glyph(mb, N, HB + 1.35, c, (-1, 0), (0, -1), px, 0.0, 0.02, C["glyph"])


def dais(mb):
    d = DAIS
    # body
    c = (0, 0, 0.3)
    for k in range(4):
        a, b = rot((d, -d), k), rot((d, d), k)
        mb.face([(a[0], a[1], -0.12), (b[0], b[1], -0.12), (b[0], b[1], DAIS_H - 0.05), (a[0], a[1], DAIS_H - 0.05)], C["dais_side"], away=c)
    mb.face([(-d, -d, DAIS_H - 0.05), (d, -d, DAIS_H - 0.05), (d, d, DAIS_H - 0.05), (-d, d, DAIS_H - 0.05)], C["grout"], hint=(0, 0, 1))
    # 4 top tiles (the centre 2 x 2 squares) and the carved rim round them
    for f in (0, 1):
        for r in (0, 1):
            x0, y0 = -SQ + f * SQ, -SQ + r * SQ
            tile(mb, x0, x0 + SQ, y0, y0 + SQ, DAIS_H, DAIS_H - 0.12, C["tile_d"] if (f + r) % 2 == 0 else C["tile_l"])
    for k in range(4):
        q = [(SQ, -SQ), (d, -d), (d, d), (SQ, SQ)]
        pts = [rot(p, k) for p in q]
        prism(mb, pts, DAIS_H - 0.05, DAIS_H, C["dais_rim"])
    # frieze panels on the dais sides beside the ramps (proud 4 cm, no back)
    for k in range(4):
        for s in (-1, 1):
            y0, y1 = sorted((s * (RAMP_W + 0.35), s * (d - 0.35)))
            pts = [(d, y0), (d + 0.04, y0), (d + 0.04, y1), (d, y1)]
            pts = [rot(p, k) for p in pts]
            n = rot((1, 0), k)
            box_rot(mb, pts, 0.12, 0.55, C["dais_band"], skip_dir=(-n[0], -n[1]))
    # the ring (gold, 3 cm proud) and the crown in the middle
    annulus(mb, RING_R - 0.4, RING_R, DAIS_H, DAIS_H + 0.03, C["ring"], n=48)
    crown(mb, 0, 0, DAIS_H, 1.0)
    # ramps on all four sides
    for k in range(4):
        ramp(mb, k)


def box_rot(mb, pts, z0, z1, col, skip_dir=None):
    """A box from a 4-point footprint; the side facing skip_dir is left out (it lies on a wall)."""
    pts = ccw(pts)
    cxy = (sum(p[0] for p in pts) / 4, sum(p[1] for p in pts) / 4)
    mb.face([(p[0], p[1], z1) for p in pts], col, hint=(0, 0, 1))
    for i in range(4):
        a, b = pts[i], pts[(i + 1) % 4]
        n = (b[1] - a[1], a[0] - b[0])
        ln = math.hypot(*n)
        n = (n[0] / ln, n[1] / ln)
        if skip_dir and n[0] * skip_dir[0] + n[1] * skip_dir[1] > 0.9:
            continue
        mb.face([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z1), (a[0], a[1], z1)], col, hint=(n[0], n[1], 0))
        _ = cxy


def crown(mb, cx, cy, z0, s):
    """A flat crown emblem (3 cm, no bottom), gold with a darker band."""
    w, h = 2.2 * s, 1.6 * s
    band = [(-w / 2, -h / 2), (w / 2, -h / 2), (w / 2, -h / 2 + 0.35 * s), (-w / 2, -h / 2 + 0.35 * s)]
    prism(mb, [(cx + p[0], cy + p[1]) for p in band], z0, z0 + 0.03, C["crown_d"])
    yb = -h / 2 + 0.35 * s + 0.03
    for i, (xa, xb, tip) in enumerate(((-w / 2, -w / 6, (-w / 2, h / 2)), (-w / 6, w / 6, (0, h / 2 + 0.15 * s)), (w / 6, w / 2, (w / 2, h / 2)))):
        tri = [(xa, yb), (xb, yb), tip]
        prism(mb, [(cx + p[0], cy + p[1]) for p in tri], z0, z0 + 0.03, C["crown"])


def ramp(mb, k):
    d, L, W = DAIS, RAMP_L, RAMP_W
    # in the +x direction, then rotated
    def P(x, y, z):
        q = rot((x, y), k)
        return (q[0], q[1], z)
    n = 5
    for i in range(n):
        xa = d + L * i / n
        xb = d + L * (i + 1) / n
        za = DAIS_H * (1 - i / n)
        zb = DAIS_H * (1 - (i + 1) / n)
        col = C["ramp"] if i % 2 == 0 else C["ramp_d"]
        nrm = rot((DAIS_H / L, 0), k)
        mb.face([P(xa, -W, za), P(xb, -W, zb), P(xb, W, zb), P(xa, W, za)], col, hint=(nrm[0], nrm[1], 1))
    for s in (-1, 1):
        nn = rot((0, s), k)
        mb.face([P(d, s * W, 0.0), P(d + L, s * W, 0.0), P(d, s * W, DAIS_H)], C["dais_band"], hint=(nn[0], nn[1], 0))
    # brass nosing strips along the ramp edges (raised 1.5 cm), not touching each other
    for s in (-1, 1):
        y0, y1 = sorted((s * (W - 0.05), s * (W - 0.3)))
        for i in range(n):
            xa = d + L * i / n + 0.05
            xb = d + L * (i + 1) / n - 0.05
            za = DAIS_H * (1 - (xa - d) / L)
            zb = DAIS_H * (1 - (xb - d) / L)
            e = 0.015
            pts = [P(xa, y0, za + e), P(xb, y0, zb + e), P(xb, y1, zb + e), P(xa, y1, za + e)]
            nrm = rot((DAIS_H / L, 0), k)
            mb.face(pts, C["brass"], hint=(nrm[0], nrm[1], 1))
            # little sides so the strip has thickness
            for (ya,) in ((y0,), (y1,)):
                nn = rot((0, 1 if ya == max(y0, y1) else -1), k)
                mb.face([P(xa, ya, za), P(xb, ya, zb), P(xb, ya, zb + e), P(xa, ya, za + e)], C["brass"], hint=(nn[0], nn[1], 0))


def plinth(mb, rnd):
    # curb (0.3 m, bevelled top) round the border
    for k in range(4):
        # long sides run full length; corners mitred
        q_top_in = [(BORDER, -BORDER), (CURB, -CURB), (CURB, CURB), (BORDER, BORDER)]
        ch = 0.12
        inner = [(BORDER, -BORDER), (BORDER, BORDER)]
        p = [rot(x, k) for x in q_top_in]
        nrm = rot((1, 0), k)
        # inner face (towards the board) from -0.05 up to CURB_H - ch
        a, b = rot((BORDER, -BORDER), k), rot((BORDER, BORDER), k)
        mb.face([(a[0], a[1], -0.05), (b[0], b[1], -0.05), (b[0], b[1], CURB_H - ch), (a[0], a[1], CURB_H - ch)], C["curb_side"], hint=(-nrm[0], -nrm[1], 0))
        # chamfer inner
        a2, b2_ = rot((BORDER + ch, -(BORDER + ch)), k), rot((BORDER + ch, BORDER + ch), k)
        mb.face([(a[0], a[1], CURB_H - ch), (b[0], b[1], CURB_H - ch), (b2_[0], b2_[1], CURB_H), (a2[0], a2[1], CURB_H)], C["curb_top"], hint=(-nrm[0], -nrm[1], 1))
        # top
        a3, b3 = rot((CURB - ch, -(CURB - ch)), k), rot((CURB - ch, CURB - ch), k)
        mb.face([(a2[0], a2[1], CURB_H), (b2_[0], b2_[1], CURB_H), (b3[0], b3[1], CURB_H), (a3[0], a3[1], CURB_H)], C["curb_top"], hint=(0, 0, 1))
        # chamfer outer
        a4, b4 = rot((CURB, -CURB), k), rot((CURB, CURB), k)
        mb.face([(a3[0], a3[1], CURB_H), (b3[0], b3[1], CURB_H), (b4[0], b4[1], CURB_H - ch), (a4[0], a4[1], CURB_H - ch)], C["curb_top"], hint=(nrm[0], nrm[1], 1))
        # outer face down to the cornice
        mb.face([(a4[0], a4[1], -0.25), (b4[0], b4[1], -0.25), (b4[0], b4[1], CURB_H - ch), (a4[0], a4[1], CURB_H - ch)], C["wall_l"], hint=(nrm[0], nrm[1], 0))
    # cornice: a moulding round the top of the wall (two steps, proud of the wall)
    for (z0, z1, out, col, top) in ((-0.7, -0.25, 0.45, C["cornice"], True), (-1.0, -0.7, 0.2, C["wall_d"], False)):
        R = CURB + out
        for k in range(4):
            a, b = rot((R, -R), k), rot((R, R), k)
            a0, b0 = rot((CURB, -CURB), k), rot((CURB, CURB), k)
            nrm = rot((1, 0), k)
            mb.face([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z1), (a[0], a[1], z1)], col, hint=(nrm[0], nrm[1], 0))
            if top:
                mb.face([(a0[0], a0[1], z1), (b0[0], b0[1], z1), (b[0], b[1], z1), (a[0], a[1], z1)], col, hint=(0, 0, 1))
            mb.face([(a0[0], a0[1], z0), (b0[0], b0[1], z0), (b[0], b[1], z0), (a[0], a[1], z0)], col, hint=(0, 0, -1))
    # the wall itself: base course, then the face with pilasters every 6 m and recessed-looking panels
    for k in range(4):
        nrm = rot((1, 0), k)
        a, b = rot((CURB, -CURB), k), rot((CURB, CURB), k)
        mb.face([(a[0], a[1], PIT_Z + 1.5), (b[0], b[1], PIT_Z + 1.5), (b[0], b[1], -1.0), (a[0], a[1], -1.0)], C["wall"], hint=(nrm[0], nrm[1], 0))
        # base course (proud 0.3)
        R = CURB + 0.3
        a1, b1 = rot((R, -R), k), rot((R, R), k)
        mb.face([(a1[0], a1[1], PIT_Z), (b1[0], b1[1], PIT_Z), (b1[0], b1[1], PIT_Z + 1.5), (a1[0], a1[1], PIT_Z + 1.5)], C["base"], hint=(nrm[0], nrm[1], 0))
        mb.face([(a[0], a[1], PIT_Z + 1.5), (b[0], b[1], PIT_Z + 1.5), (b1[0], b1[1], PIT_Z + 1.5), (a1[0], a1[1], PIT_Z + 1.5)], C["base"], hint=(0, 0, 1))
        # pilasters (0.35 proud, 1.0 wide) between the base course and the cornice
        for i in range(9):
            t = -HB + i * SQ
            if abs(t) > CURB - 0.8:
                continue
            p = [rot((CURB, t - 0.5), k), rot((CURB + 0.35, t - 0.5), k), rot((CURB + 0.35, t + 0.5), k), rot((CURB, t + 0.5), k)]
            box_rot(mb, p, PIT_Z + 1.5, -0.95, C["wall_l"], skip_dir=(-nrm[0], -nrm[1]))
        # panels between pilasters (proud 0.08) with a carved roundel
        for i in range(8):
            t = -HB + (i + 0.5) * SQ
            p = [rot((CURB, t - 2.0), k), rot((CURB + 0.08, t - 2.0), k), rot((CURB + 0.08, t + 2.0), k), rot((CURB, t + 2.0), k)]
            box_rot(mb, p, -7.5, -2.0, C["wall_d"], skip_dir=(-nrm[0], -nrm[1]))
            # a chess-piece silhouette disc on the panel
            c = rot((CURB + 0.08, t), k)
            ring_on_wall(mb, c, nrm, -4.75, 1.1, C["wall_l"])
    # urns on the four border corners (solid; flowers in them)
    for sx in (-1, 1):
        for sy in (-1, 1):
            cx, cy = sx * (HB + 1.25), sy * (HB + 1.25)
            urn(mb, cx, cy, 0.0, rnd)


def ring_on_wall(mb, c, nrm, zc, r, col, n=12):
    """A shallow disc (proud 0.05) on a vertical wall facing nrm."""
    t = (-nrm[1], nrm[0])
    pts_front, pts_back = [], []
    for i in range(n):
        a = 2 * math.pi * i / n
        u, v = math.cos(a) * r, math.sin(a) * r
        pts_back.append((c[0] + t[0] * u, c[1] + t[1] * u, zc + v))
        pts_front.append((c[0] + t[0] * u + nrm[0] * 0.05, c[1] + t[1] * u + nrm[1] * 0.05, zc + v))
    mb.face(pts_front, col, hint=(nrm[0], nrm[1], 0))
    for i in range(n):
        j = (i + 1) % n
        mb.face([pts_back[i], pts_back[j], pts_front[j], pts_front[i]], col, away=(c[0], c[1], zc))


def urn(mb, cx, cy, z, rnd):
    prof = [(0.55, 0.0), (0.55, 0.18), (0.32, 0.3), (0.3, 0.55), (0.55, 0.8), (0.8, 1.2), (0.85, 1.4), (0.7, 1.45), (0.7, 1.25)]
    cols = [C["wall_d"], C["wall_l"], C["wall_l"], C["cornice"], C["cornice"], C["cornice"], C["cornice"], C["cornice"]]
    F.revolve(mb, prof, 12, cols, cx=cx, cy=cy)
    # soil disc and flowers (pyramids) in the urn
    F.cyl(mb, cx, cy, z + 1.2, z + 1.3, 0.69, 0.69, 12, C["soil"], bottom=False)
    for i in range(9):
        a = 2 * math.pi * i / 9 + rnd.uniform(-0.2, 0.2)
        rr = 0.45 if i % 2 else 0.2
        pyramid(mb, cx + math.cos(a) * rr, cy + math.sin(a) * rr, 1.3, 0.35 + 0.02 * i, 0.22, C["fl"][i % 3 if i % 2 else 0], n=5, rot0=a)
    blob(mb, cx, cy, 1.55, 0.45, 0.3, C["leaves"][1], n=6, rings=3)


# ================================================================ the hedge garden (pit)
def pit(mb, rnd):
    z = PIT_Z
    square_ring(mb, CURB, 34.0, z, C["grass_pit"])
    square_ring(mb, 34.0, 38.0, z, C["gravel"])
    square_ring(mb, 38.0, PIT_OUT, z, C["grass_pit2"])
    # hedge along the plinth base (on the base course's foot), with a rounded top
    hedge_ring(mb, CURB + 0.3, CURB + 2.3, z, z + 2.2, [C["hedge"], C["hedge3"]])
    # hedge along the retaining wall
    hedge_ring(mb, PIT_OUT - 2.2, PIT_OUT, z, z + 2.6, [C["hedge2"], C["hedge"]], inner_skip=False, outer_skip=True)
    # topiary balls and cones between the inner hedge and the path
    for k in range(4):
        for i in range(-5, 6):
            t = i * 6.4
            x, y = rot((31.6, t), k)
            if i % 2 == 0:
                cylz(mb, x, y, z, z + 0.5, 0.3, 0.3, 6, C["bark"])
                blob(mb, x, y, z + 1.4, 1.0, 1.0, C["topiary"], n=8, rings=4)
            else:
                cylz(mb, x, y, z, z + 0.3, 0.25, 0.25, 6, C["bark"])
                F.cyl(mb, x, y, z + 0.3, z + 2.6, 0.9, 0.0, 8, C["hedge2"], bottom=False)
    # flower beds between the path and the outer hedge (raised stone edge, soil, flowers)
    for k in range(4):
        for i in range(-3, 4):
            t = i * 11.0
            flower_bed(mb, rnd, k, 39.0, 43.2, t - 4.2, t + 4.2, z)
    # ivy on the retaining wall's face (proud patches, no back)
    for k in range(4):
        for i in range(-6, 7):
            if rnd.random() < 0.45:
                continue
            t = i * 7.0 + rnd.uniform(-1.5, 1.5)
            w = rnd.uniform(1.5, 3.5)
            t = max(-(PIT_OUT - w - 0.6), min(PIT_OUT - w - 0.6, t))
            dd = 0.1 + 0.03 * (i % 3)
            z0, z1 = z + rnd.uniform(2.4, 4.0), z + rnd.uniform(6.5, 10.5)
            p = [rot((PIT_OUT - dd, t - w), k), rot((PIT_OUT, t - w), k), rot((PIT_OUT, t + w), k), rot((PIT_OUT - dd, t + w), k)]
            nrm = rot((-1, 0), k)
            box_rot(mb, p, z0, z1, C["hedge3"] if i % 2 else C["hedge"], skip_dir=(-nrm[0], -nrm[1]))


def hedge_ring(mb, r0, r1, z0, z1, cols, inner_skip=True, outer_skip=False):
    """A square ring of hedge, bevelled top; the face against a wall is left out."""
    ch = 0.35
    for k in range(4):
        col = cols[k % len(cols)]
        def P(r, t, z):
            q = rot((r, t), k)
            return (q[0], q[1], z)
        nrm = rot((1, 0), k)
        # top
        mb.face([P(r0 + ch, -(r0 + ch), z1), P(r1 - ch, -(r1 - ch), z1), P(r1 - ch, r1 - ch, z1), P(r0 + ch, r0 + ch, z1)], col, hint=(0, 0, 1))
        mb.face([P(r0, -r0, z1 - ch), P(r0 + ch, -(r0 + ch), z1), P(r0 + ch, r0 + ch, z1), P(r0, r0, z1 - ch)], col, hint=(-nrm[0], -nrm[1], 1))
        mb.face([P(r1 - ch, -(r1 - ch), z1), P(r1, -r1, z1 - ch), P(r1, r1, z1 - ch), P(r1 - ch, r1 - ch, z1)], col, hint=(nrm[0], nrm[1], 1))
        if not inner_skip:
            mb.face([P(r0, -r0, z0), P(r0, r0, z0), P(r0, r0, z1 - ch), P(r0, -r0, z1 - ch)], col, hint=(-nrm[0], -nrm[1], 0))
        else:
            # the plinth's base course stands 1.5 m: the hedge face above it shows
            mb.face([P(r0, -r0, z0 + 1.5), P(r0, r0, z0 + 1.5), P(r0, r0, z1 - ch), P(r0, -r0, z1 - ch)], col, hint=(-nrm[0], -nrm[1], 0))
        if not outer_skip:
            mb.face([P(r1, -r1, z0), P(r1, r1, z0), P(r1, r1, z1 - ch), P(r1, -r1, z1 - ch)], col, hint=(nrm[0], nrm[1], 0))


def flower_bed(mb, rnd, k, r0, r1, t0, t1, z):
    def P(r, t):
        return rot((r, t), k)
    pts = [P(r0, t0), P(r1, t0), P(r1, t1), P(r0, t1)]
    prism(mb, pts, z, z + 0.35, C["bed_edge"], top=C["bed_edge"])
    inner = [P(r0 + 0.25, t0 + 0.25), P(r1 - 0.25, t0 + 0.25), P(r1 - 0.25, t1 - 0.25), P(r0 + 0.25, t1 - 0.25)]
    # soil sits 5 cm above the edge's top inside the rim: a separate slab whose footprint is inside the top face,
    # so it is raised instead of coplanar
    prism(mb, inner, z + 0.35, z + 0.4, C["soil"])
    cols = C["fl"]
    rows = 3
    n = max(3, int(abs(t1 - t0) / 0.7))
    pick = rnd.randrange(len(cols))
    for a in range(rows):
        for b in range(n):
            r = r0 + 0.6 + (r1 - r0 - 1.2) * a / (rows - 1)
            t = t0 + 0.6 + (t1 - t0 - 1.2) * b / (n - 1)
            x, y = P(r, t)
            col = cols[(pick + a) % len(cols)]
            pyramid(mb, x, y, z + 0.4, 0.35 + 0.04 * ((a + b) % 3), 0.32, col, n=5, rot0=0.3 * b)


# ================================================================ the retaining wall and balustrade
def retaining_wall(mb):
    zt = PARK_Z + 0.1
    for k in range(4):
        nrm = rot((1, 0), k)
        a, b = rot((PIT_OUT, -PIT_OUT), k), rot((PIT_OUT, PIT_OUT), k)
        mb.face([(a[0], a[1], PIT_Z), (b[0], b[1], PIT_Z), (b[0], b[1], zt), (a[0], a[1], zt)], C["wall"], hint=(-nrm[0], -nrm[1], 0))
    square_ring(mb, PIT_OUT, WALL_OUT, zt, C["wall_l"])
    for k in range(4):
        nrm = rot((1, 0), k)
        a, b = rot((WALL_OUT, -WALL_OUT), k), rot((WALL_OUT, WALL_OUT), k)
        mb.face([(a[0], a[1], PARK_Z - 0.3), (b[0], b[1], PARK_Z - 0.3), (b[0], b[1], zt), (a[0], a[1], zt)], C["wall_l"], hint=(nrm[0], nrm[1], 0))


def balustrade(mb):
    z0 = PARK_Z + 0.1
    rc = (PIT_OUT + WALL_OUT) / 2
    step = 6.0
    for k in range(4):
        nrm = rot((1, 0), k)
        posts = [i * step for i in range(-7, 8)] + [-PIT_OUT + 0.3, PIT_OUT - 0.3]
        posts = sorted(set(round(p, 3) for p in posts if abs(p) <= PIT_OUT - 0.3))
        for p in posts:
            q = [rot((rc - 0.3, p - 0.3), k), rot((rc + 0.3, p - 0.3), k), rot((rc + 0.3, p + 0.3), k), rot((rc - 0.3, p + 0.3), k)]
            box_rot(mb, q, z0, z0 + 1.15, C["cornice"])
            q2 = [rot((rc - 0.22, p - 0.22), k), rot((rc + 0.22, p - 0.22), k), rot((rc + 0.22, p + 0.22), k), rot((rc - 0.22, p + 0.22), k)]
            # finial ball
            cx, cy = rot((rc, p), k)
            blob(mb, cx, cy, z0 + 1.33, 0.2, 0.2, C["cornice"], n=6, rings=3)
            _ = q2
        for i in range(len(posts) - 1):
            pa, pb = posts[i] + 0.3, posts[i + 1] - 0.3
            if pb - pa < 0.5:
                continue
            # top rail and bottom rail (end faces lie on the posts: left out)
            for (za, zb, w) in ((z0 + 0.9, z0 + 1.05, 0.22), (z0, z0 + 0.15, 0.24)):
                pts = [rot((rc - w, pa), k), rot((rc + w, pa), k), rot((rc + w, pb), k), rot((rc - w, pb), k)]
                t_dir = rot((0, 1), k)
                rail(mb, pts, za, zb, C["cornice"], ends=(t_dir, (-t_dir[0], -t_dir[1])), bottom=za > z0 + 0.01)
            m = int((pb - pa) / 0.7)
            for j in range(m):
                t = pa + (pb - pa) * (j + 0.5) / m
                cx, cy = rot((rc, t), k)
                baluster(mb, cx, cy, z0 + 0.15, z0 + 0.9)


def rail(mb, pts, z0, z1, col, ends=(), bottom=True):
    pts = ccw(pts)
    mb.face([(p[0], p[1], z1) for p in pts], col, hint=(0, 0, 1))
    if bottom:
        mb.face([(p[0], p[1], z0) for p in pts], col, hint=(0, 0, -1))
    for i in range(4):
        a, b = pts[i], pts[(i + 1) % 4]
        n = (b[1] - a[1], a[0] - b[0])
        ln = math.hypot(*n)
        n = (n[0] / ln, n[1] / ln)
        if any(n[0] * e[0] + n[1] * e[1] > 0.9 for e in ends):
            continue
        mb.face([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z1), (a[0], a[1], z1)], col, hint=(n[0], n[1], 0))


def baluster(mb, cx, cy, z0, z1):
    h = z1 - z0
    prof = [(0.09, 0.0), (0.12, h * 0.3), (0.06, h * 0.8), (0.09, h)]
    rings = [[(cx + r * math.cos(math.pi / 4 + math.pi / 2 * i), cy + r * math.sin(math.pi / 4 + math.pi / 2 * i), z0 + zz) for i in range(4)] for r, zz in prof]
    for kk in range(len(rings) - 1):
        for i in range(4):
            j = (i + 1) % 4
            q = [rings[kk][i], rings[kk][j], rings[kk + 1][j], rings[kk + 1][i]]
            mb.face(q, C["cornice"], away=(cx, cy, (q[0][2] + q[2][2]) / 2))


# ================================================================ the park
def lawn(mb):
    bp = [PARK_OUT, 120.0, 100.0, 80.0, 70.0, 62.0, 58.0, WALL_OUT, 30.0, 12.0, 3.0]
    xs = sorted(set([-b for b in bp] + bp))
    for i in range(len(xs) - 1):
        for j in range(len(xs) - 1):
            x0, x1, y0, y1 = xs[i], xs[i + 1], xs[j], xs[j + 1]
            cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
            m = max(abs(cx), abs(cy))
            if m < WALL_OUT:
                continue
            path = (58.0 < m < 62.0) or abs(cx) < 3.0 or abs(cy) < 3.0
            col = C["gravel"] if path else (C["lawn1"] if i % 2 == 0 else C["lawn3"])
            mb.face([(x0, y0, PARK_Z), (x1, y0, PARK_Z), (x1, y1, PARK_Z), (x0, y1, PARK_Z)], col, hint=(0, 0, 1))


def tree(mb, rnd, x, y, z, kind):
    if kind == "conifer":
        h = rnd.uniform(9, 13)
        cylz(mb, x, y, z, z + 1.6, 0.35, 0.3, 6, C["bark"])
        for i, (zz, r) in enumerate(((1.2, 3.0), (h * 0.38, 2.4), (h * 0.62, 1.7))):
            F.cyl(mb, x, y, z + zz, z + zz + h * 0.42, r, 0.0, 8, C["conifer"][i % 3], bottom=True, rot=0.3 * i)
        return
    h = rnd.uniform(4.5, 6.5)
    cylz(mb, x, y, z, z + h, 0.45, 0.28, 6, C["bark"])
    # two branches
    for a in (rnd.uniform(0, 6.28), rnd.uniform(0, 6.28)):
        F.beam(mb, (x, y, z + h * 0.6), (x + math.cos(a) * 1.6, y + math.sin(a) * 1.6, z + h * 0.95), 0.22, C["bark"])
    cols = C["blossom"] if kind == "blossom" else C["leaves"]
    for i in range(3):
        a = rnd.uniform(0, 6.28)
        rr = 0.0 if i == 0 else rnd.uniform(1.2, 1.9)
        r = rnd.uniform(2.3, 3.1) if i == 0 else rnd.uniform(1.7, 2.3)
        blob(mb, x + math.cos(a) * rr, y + math.sin(a) * rr, z + h + (0.8 if i == 0 else rnd.uniform(-0.3, 0.5)), r, r * 0.82,
             cols[(i + (1 if kind == "blossom" else rnd.randrange(4))) % len(cols)], n=7, rings=4, rot0=rnd.uniform(0, 1))


def bench(mb, x, y, z, ang):
    ca, sa = math.cos(ang), math.sin(ang)

    def P(u, v):
        return (x + u * ca - v * sa, y + u * sa + v * ca)

    def bx(u0, u1, v0, v1, z0, z1, col):
        pts = [P(u0, v0), P(u1, v0), P(u1, v1), P(u0, v1)]
        prism(mb, pts, z0, z1, col, bottom=z0 > z + 0.01)
    # iron ends
    for u in (-0.9, 0.9):
        bx(u - 0.04, u + 0.04, -0.25, 0.25, z, z + 0.42, C["iron"])
        bx(u - 0.035, u + 0.035, 0.2, 0.28, z + 0.40, z + 0.95, C["iron"])
    # seat slats (gaps between them) and back slats
    for i, v in enumerate((-0.24, -0.08, 0.08)):
        bx(-1.05, 1.05, v, v + 0.11, z + 0.43, z + 0.48 + 0.004 * i, C["wood"])
    for i, zz in enumerate((0.6, 0.78)):
        bx(-1.05, 1.05, 0.29, 0.33 + 0.003 * i, z + zz, z + zz + 0.12, C["wood"])


def lamp_post(mb, x, y, z):
    cylz(mb, x, y, z, z + 0.5, 0.22, 0.16, 8, C["lamp_post"])
    cylz(mb, x, y, z + 0.5, z + 4.25, 0.09, 0.07, 6, C["lamp_post"])
    # lantern
    F.cyl(mb, x, y, z + 4.2, z + 4.3, 0.18, 0.28, 6, C["lamp_post"], bottom=True)
    F.cyl(mb, x, y, z + 4.3, z + 4.85, 0.26, 0.3, 6, C["lamp"], bottom=False, top=C["lamp"])
    F.cyl(mb, x, y, z + 4.86, z + 5.1, 0.36, 0.05, 6, C["lamp_post"], bottom=True)
    blob(mb, x, y, z + 5.15, 0.07, 0.07, C["lamp_post"], n=5, rings=2)


def chess_table(mb, x, y, z):
    cylz(mb, x, y, z, z + 0.78, 0.18, 0.14, 8, C["wall_l"])
    F.b2(mb, x - 0.5, x + 0.5, y - 0.5, y + 0.5, z + 0.75, z + 0.82, C["wall_l"])
    for i in range(4):
        for j in range(4):
            x0, y0 = x - 0.4 + i * 0.2, y - 0.4 + j * 0.2
            F.b2(mb, x0 + 0.005, x0 + 0.195, y0 + 0.005, y0 + 0.195, z + 0.82, z + 0.835, C["tile_d"] if (i + j) % 2 == 0 else C["tile_l"], skip=("-z",))
    for (dx, dy) in ((0.95, 0), (-0.95, 0)):
        cylz(mb, x + dx, y + dy, z, z + 0.45, 0.2, 0.2, 8, C["wall_l"], top=C["wall_l"])
    # two pieces left on the table
    cylz(mb, x - 0.1, y + 0.1, z + 0.835, z + 0.95, 0.05, 0.03, 6, C["w"], top=C["w"])
    cylz(mb, x + 0.3, y - 0.1, z + 0.835, z + 0.98, 0.05, 0.03, 6, C["d"], top=C["d"])


def fountain(mb, x, y, z):
    """An octagonal stone basin with water, a two-tier centre column and bowls."""
    rot0 = math.pi / 8
    outer = F.octagon(x, y, 5.0, rot=rot0)
    inner = F.octagon(x, y, 4.5, rot=rot0)
    # rim: outer wall, top ring, inner wall down below the water
    for i in range(8):
        j = (i + 1) % 8
        a, b = outer[i], outer[j]
        ai, bi = inner[i], inner[j]
        mb.face([(a[0], a[1], z), (b[0], b[1], z), (b[0], b[1], z + 0.6), (a[0], a[1], z + 0.6)], C["wall_l"], away=(x, y, z + 0.3))
        mb.face([(a[0], a[1], z + 0.6), (b[0], b[1], z + 0.6), (bi[0], bi[1], z + 0.6), (ai[0], ai[1], z + 0.6)], C["cornice"], hint=(0, 0, 1))
        mb.face([(ai[0], ai[1], z + 0.1), (bi[0], bi[1], z + 0.1), (bi[0], bi[1], z + 0.6), (ai[0], ai[1], z + 0.6)], C["wall_l"],
                hint=(x - (ai[0] + bi[0]) / 2, y - (ai[1] + bi[1]) / 2, 0))
    # water 15 cm below the rim's top, its edge under the inner wall
    mb.face([(p[0], p[1], z + 0.45) for p in F.octagon(x, y, 4.52, rot=rot0)], C["water"], hint=(0, 0, 1))
    cylz(mb, x, y, z + 0.3, z + 2.25, 0.45, 0.35, 8, C["wall_l"])
    F.cyl(mb, x, y, z + 2.2, z + 2.6, 0.4, 1.6, 10, C["cornice"], bottom=True)
    F.cyl(mb, x, y, z + 2.45, z + 2.62, 1.45, 1.45, 10, C["water"], bottom=False)
    cylz(mb, x, y, z + 2.6, z + 3.65, 0.22, 0.18, 8, C["wall_l"])
    F.cyl(mb, x, y, z + 3.6, z + 3.85, 0.2, 0.8, 8, C["cornice"], bottom=True)
    # the jet: a slim water spout
    F.cyl(mb, x, y, z + 3.7, z + 4.9, 0.18, 0.05, 6, C["water"], bottom=False)


def kiosk(mb, x, y, z, ang):
    ca, sa = math.cos(ang), math.sin(ang)

    def P(u, v):
        return (x + u * ca - v * sa, y + u * sa + v * ca)
    body = [P(-1.6, -1.2), P(1.6, -1.2), P(1.6, 1.2), P(-1.6, 1.2)]
    prism(mb, body, z, z + 1.1, C["cart"], top=C["w"])
    prism(mb, [P(-1.5, -1.1), P(1.5, -1.1), P(1.5, 1.1), P(-1.5, 1.1)], z + 1.1, z + 2.45, C["w"])
    # striped awning over the front
    for i in range(8):
        u0 = -1.9 + 3.8 * i / 8
        u1 = -1.9 + 3.8 * (i + 1) / 8
        mb.face([(*P(u0, -1.2), z + 2.5), (*P(u1, -1.2), z + 2.5), (*P(u1, -2.0), z + 2.1), (*P(u0, -2.0), z + 2.1)],
                C["awning"][i % 2], hint=(sa * 0.4, -ca * 0.4, 1))
    prism(mb, [P(-1.8, -1.3), P(1.8, -1.3), P(1.8, 1.3), P(-1.8, 1.3)], z + 2.4, z + 2.6, C["awning"][0], bottom=True)
    # an ice-cream cone sign on top
    F.cyl(mb, *P(0, 0), z + 2.6, z + 3.4, 0.0, 0.35, 6, C["wood"], bottom=False)
    blob(mb, *P(0, 0), z + 3.6, 0.4, 0.35, C["fl"][2], n=6, rings=3)


def person_s(mb, rnd, x, y, z, k):
    S.person(mb, rnd, x, y, z, ["#D62828", "#1F47B8", "#FAD940", "#3E8A48", "#F28C26", "#F2F2ED", "#7A4FC9"],
             ["#FADBBD", "#C66A3D", "#9A5A3C"], dh=0.006 * (k % 40))


def perched_pigeon(mb, x, y, z, ang):
    ca, sa = math.cos(ang), math.sin(ang)
    blob(mb, x, y, z + 0.09, 0.12, 0.1, C["pigeon"], n=5, rings=3)
    blob(mb, x + ca * 0.12, y + sa * 0.12, z + 0.23, 0.06, 0.06, C["pigeon_d"], n=5, rings=2)


def park(mb, rnd, props):
    """Trees, benches, lamps, chess tables, kiosks, people and pigeons on the lawn at PARK_Z."""
    z = PARK_Z
    taken = []

    def free(x, y, r):
        m = max(abs(x), abs(y))
        if m < WALL_OUT + 2.5 or m > PARK_OUT - 3:
            return False
        if 56.0 < m < 64.0 or abs(x) < 5.0 or abs(y) < 5.0:
            return False
        return all(math.hypot(x - a, y - b) > r + c for a, b, c in taken)
    # benches along the inside of the ring path, facing the board; lamps between them; chess tables by some
    k_people = 0
    for k in range(4):
        for i in range(-4, 5):
            if i == 0:
                continue
            t = i * 11.0
            bx, by = rot((56.4, t), k)
            bench(props, bx, by, z, -math.pi / 2 + k * math.pi / 2)
            taken.append((bx, by, 1.4))
            if i % 2 == 0:
                lx, ly = rot((56.6, t + 5.5), k)
                lamp_post(props, lx, ly, z)
                taken.append((lx, ly, 0.6))
            # someone on some of the benches, a pigeon or two at their feet
            if (i + k) % 3 == 0:
                sx, sy = rot((56.18, t + 0.4), k)
                person_s(props, rnd, sx, sy, z + 0.48, k_people); k_people += 1
                px_, py_ = rot((55.0, t - 0.6), k)
                perched_pigeon(props, px_, py_, z, rnd.uniform(0, 6.28))
                px_, py_ = rot((54.6, t + 0.9), k)
                perched_pigeon(props, px_, py_, z, rnd.uniform(0, 6.28))
        # lamps along the outer side of the ring path
        for i in range(-4, 5):
            lx, ly = rot((63.6, i * 11.0 + 5.5), k)
            lamp_post(props, lx, ly, z)
            taken.append((lx, ly, 0.6))
        # chess tables with players in the lawn beyond the path
        for t in (-30.0, 30.0):
            cx, cy = rot((70.0, t), k)
            chess_table(props, cx, cy, z)
            taken.append((cx, cy, 2.0))
            p1 = rot((70.0 + 0.95, t), k)
            p2 = rot((70.0 - 0.95, t), k)
            person_s(props, rnd, p1[0], p1[1], z + 0.45, k_people); k_people += 1
            person_s(props, rnd, p2[0], p2[1], z + 0.45, k_people); k_people += 1
            # onlookers
            for j in range(2):
                q = rot((70.0 + rnd.uniform(-1.5, 1.5), t + (1.7 if j == 0 else -1.8)), k)
                person_s(props, rnd, q[0], q[1], z, k_people); k_people += 1
    # people leaning on the balustrade, watching the game
    for k in range(4):
        for i in range(-6, 7):
            if rnd.random() < 0.55:
                continue
            t = i * 6.0 + 3.0 + rnd.uniform(-1.2, 1.2)
            q = rot((WALL_OUT + 0.6, t), k)
            person_s(props, rnd, q[0], q[1], z, k_people); k_people += 1
    # pigeons perched on the balustrade posts
    for k in range(4):
        for i in (-5, -2, 1, 4):
            q = rot(((PIT_OUT + WALL_OUT) / 2, i * 6.0), k)
            perched_pigeon(props, q[0] + 0.05, q[1] + 0.05, PARK_Z + 0.1 + 1.49 + 0.001 * i, rnd.uniform(0, 6.28))
    # fountains in the four quarters of the park
    for k in range(4):
        fx, fy = rot((96.0, 96.0), k)
        fountain(props, fx, fy, z)
        taken.append((fx, fy, 7.5))
        # benches round each fountain, facing it
        for j in range(4):
            a = math.pi / 4 + j * math.pi / 2
            bench(props, fx + math.cos(a) * 8.0, fy + math.sin(a) * 8.0, z, a - math.pi / 2)
            taken.append((fx + math.cos(a) * 8.0, fy + math.sin(a) * 8.0, 1.4))
    # kiosks at two path crossings
    for (kx, ky, ang) in ((66.0, 8.0, 0.0), (-66.0, -8.0, math.pi)):
        kiosk(props, kx, ky, z, ang)
        taken.append((kx, ky, 3.0))
    # trees: blossom near the ring path, round trees further out, conifers at the back
    trees = mb
    n = 0
    tries = 0
    while n < 120 and tries < 6000:
        tries += 1
        x, y = rnd.uniform(-PARK_OUT + 4, PARK_OUT - 4), rnd.uniform(-PARK_OUT + 4, PARK_OUT - 4)
        m = max(abs(x), abs(y))
        if not free(x, y, 3.4):
            continue
        kind = "blossom" if m < 85 and rnd.random() < 0.55 else ("conifer" if m > 115 and rnd.random() < 0.5 else "round")
        tree(trees, rnd, x, y, z, kind)
        taken.append((x, y, 3.4))
        n += 1
    # an avenue of blossom trees along the axial paths
    for k in range(4):
        for i in range(5):
            for s in (-1, 1):
                x, y = rot((70.0 + i * 16.0, s * 7.0), k)
                if any(math.hypot(x - a, y - b) < 3.5 for a, b, c in taken):
                    continue
                tree(trees, rnd, x, y, z, "blossom")
                taken.append((x, y, 3.0))
    # hedge round the park, broken for the gates on the axes
    for k in range(4):
        for s in (-1, 1):
            p = [rot((PARK_OUT, s * 6.0), k), rot((PARK_OUT + 2.5, s * 6.0), k), rot((PARK_OUT + 2.5, s * (PARK_OUT + 2.5)), k), rot((PARK_OUT, s * PARK_OUT), k)]
            prism(props, p, z - 0.3, z + 1.6, C["hedge"], top=C["hedge2"])


def city(mb, rnd):
    """The road round the park and the houses beyond it."""
    z = PARK_Z
    R0, R1, R2, R3 = PARK_OUT, 164.0, 170.0, 330.0
    # the hedge strip covers PARK_OUT..+2.5: ground strip under it so nothing shows through
    square_ring(mb, R0, R1, z, C["street"])
    square_ring(mb, R1, R2, z + 0.15, C["sidewalk"])
    for k in range(4):
        nrm = rot((1, 0), k)
        a, b = rot((R1, -R1), k), rot((R1, R1), k)
        mb.face([(a[0], a[1], z), (b[0], b[1], z), (b[0], b[1], z + 0.15), (a[0], a[1], z + 0.15)], C["curb"], hint=(-nrm[0], -nrm[1], 0))
    square_ring(mb, R2, R3, z + 0.15, C["lot"])
    # lane dashes (raised 1.5 cm, no bottom)
    rr = (R0 + 2.5 + R1) / 2
    for k in range(4):
        for i in range(-16, 17):
            t = i * 9.5
            if abs(t) > rr - 4:
                continue
            p = [rot((rr - 0.12, t - 2.0), k), rot((rr + 0.12, t - 2.0), k), rot((rr + 0.12, t + 2.0), k), rot((rr - 0.12, t + 2.0), k)]
            prism(mb, p, z, z + 0.015, C["stripe"])
    # houses: a row along each side, facing the park, with window bands and piers on the front
    for k in range(4):
        t = -168.0
        while t < 168.0:
            w = rnd.uniform(14, 24)
            if t + w > 168.0:
                break
            depth = rnd.uniform(14, 20)
            h = rnd.choice([12, 15, 18, 21, 24, 27, 33])
            col = rnd.choice(C["bld"])
            house(mb, rnd, k, R2 + 3.0, t, t + w, depth, z + 0.15, h, col)
            t += w + rnd.uniform(2.5, 5.0)
    # corner towers to close the corners
    for k in range(4):
        house(mb, rnd, k, R2 + 3.0, 172.0, 192.0, 20.0, z + 0.15, 42.0, rnd.choice(C["bld"]))


def house(mb, rnd, k, r_front, t0, t1, depth, z0, h, col):
    def P(r, t):
        return rot((r, t), k)
    rf, rb = r_front, r_front + depth
    pts = [P(rf, t0), P(rb, t0), P(rb, t1), P(rf, t1)]
    prism(mb, pts, z0, z0 + h, col, top=C["roof"])
    nrm = rot((-1, 0), k)
    # ground floor shop band (darker), proud 0.15
    shop = [P(rf - 0.15, t0 + 0.6), P(rf, t0 + 0.6), P(rf, t1 - 0.6), P(rf - 0.15, t1 - 0.6)]
    box_rot(mb, shop, z0, z0 + 3.6, C["glass"], skip_dir=(-nrm[0], -nrm[1]))
    awn = rnd.choice(C["awning"] + C["fl"][:3])
    box_rot(mb, [P(rf - 1.4, t0 + 0.8), P(rf, t0 + 0.8), P(rf, t1 - 0.8), P(rf - 1.4, t1 - 0.8)], z0 + 3.6, z0 + 3.9, awn,
            skip_dir=(-nrm[0], -nrm[1]))
    # window bands per floor (glass, proud 0.06) and white piers (proud 0.12) across them
    floors = int((h - 4.5) // 3.0)
    for f in range(floors):
        zb = z0 + 4.6 + f * 3.0
        box_rot(mb, [P(rf - 0.06, t0 + 0.9), P(rf, t0 + 0.9), P(rf, t1 - 0.9), P(rf - 0.06, t1 - 0.9)], zb, zb + 1.6, C["glass"],
                skip_dir=(-nrm[0], -nrm[1]))
    if floors > 0:
        npier = max(2, int((t1 - t0) / 3.2))
        for i in range(npier + 1):
            t = t0 + 1.2 + (t1 - t0 - 2.4) * i / npier
            box_rot(mb, [P(rf - 0.12, t - 0.22), P(rf, t - 0.22), P(rf, t + 0.22), P(rf - 0.12, t + 0.22)], z0 + 4.3, z0 + 4.6 + floors * 3.0 - 1.1,
                    C["frame"], skip_dir=(-nrm[0], -nrm[1]))
    # cornice and a few rooftop boxes
    box_rot(mb, [P(rf - 0.4, t0 - 0.0), P(rf, t0), P(rf, t1), P(rf - 0.4, t1)], z0 + h - 0.6, z0 + h - 0.2, C["frame"], skip_dir=(-nrm[0], -nrm[1]))
    for i in range(rnd.randint(0, 2)):
        rr, tt = rnd.uniform(rf + 3, rb - 3), rnd.uniform(t0 + 3, t1 - 3)
        cx, cy = P(rr, tt)
        if rnd.random() < 0.5:
            F.b2(mb, cx - 1.2, cx + 1.2, cy - 1.0 - 0.01 * i, cy + 1.0, z0 + h, z0 + h + 1.8, C["roof2"], skip=("-z",))
        else:
            cylz(mb, cx, cy, z0 + h, z0 + h + 3.0, 1.1, 1.1, 8, C["wood_d"], top=C["roof"])


# ================================================================ pieces
def revolve_piece(mb, prof, cols, n=20):
    F.revolve(mb, prof, n, cols)


def piece_cols(dark):
    return (C["d"], C["d_trim"]) if dark else (C["w"], C["w_trim"])


def auto_cols(prof, body, trim, ranges):
    """Segment colours: the base's foot and collar ring, and the given z ranges, in trim; the rest body."""
    out = []
    for k in range(len(prof) - 1):
        zm = (prof[k][1] + prof[k + 1][1]) / 2
        t = zm < 0.32 or 0.47 < zm < 0.68 or any(a < zm < b for a, b in ranges)
        out.append(trim if t else body)
    return out


def base_prof(r):
    return [(r, 0.0), (r, 0.3), (r * 0.9, 0.48), (r * 0.8, 0.52), (r * 0.8, 0.66), (r * 0.72, 0.8)]


def pawn(mb, dark):
    body, trim = piece_cols(dark)
    prof = base_prof(1.5) + [(0.75, 1.2), (0.6, 2.0), (0.5, 2.4), (0.95, 2.55), (0.95, 2.7), (0.55, 2.8)]
    head = [(0.75 * math.cos(a), 3.25 + 0.75 * math.sin(a)) for a in [math.radians(d) for d in (-35, -5, 25, 55, 78)]] + [(0.0, 4.0)]
    prof = prof + head
    revolve_piece(mb, prof, auto_cols(prof, body, trim, [(2.5, 2.8)]))


def rook(mb, dark):
    body, trim = piece_cols(dark)
    prof = base_prof(2.0) + [(1.3, 1.6), (1.2, 4.3), (1.5, 4.55), (1.65, 4.75), (1.65, 5.2), (1.15, 5.2), (1.15, 4.95), (0.0, 4.95)]
    revolve_piece(mb, prof, auto_cols(prof, body, trim, [(4.3, 4.8)]), n=24)
    # six merlons on the rim (no bottom: they stand on the rim's top)
    for i in range(6):
        t0 = 2 * math.pi * i / 6 + 0.12
        t1 = 2 * math.pi * (i + 1) / 6 - 0.22
        sector(mb, 1.15, 1.65, t0, t1, 5.2, 6.0, body, n=3)
    # a band of trim round the tower (proud 3 cm, separate ring)
    annulus_vert(mb, 1.2 * 0.99, 1.26, 3.3, 3.5, trim)


def annulus_vert(mb, r_in, r_out, z0, z1, col, n=24):
    """A short tube band round a tower (outer, top and bottom faces; inner left out: it is inside the tower)."""
    for i in range(n):
        t0, t1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        tm = (t0 + t1) / 2
        o0 = (r_out * math.cos(t0), r_out * math.sin(t0)); o1 = (r_out * math.cos(t1), r_out * math.sin(t1))
        i0 = (r_in * math.cos(t0), r_in * math.sin(t0)); i1 = (r_in * math.cos(t1), r_in * math.sin(t1))
        mb.face([(o0[0], o0[1], z0), (o1[0], o1[1], z0), (o1[0], o1[1], z1), (o0[0], o0[1], z1)], col, hint=(math.cos(tm), math.sin(tm), 0))
        mb.face([(o0[0], o0[1], z1), (o1[0], o1[1], z1), (i1[0], i1[1], z1), (i0[0], i0[1], z1)], col, hint=(0, 0, 1))
        mb.face([(o0[0], o0[1], z0), (o1[0], o1[1], z0), (i1[0], i1[1], z0), (i0[0], i0[1], z0)], col, hint=(0, 0, -1))


def bishop(mb, dark):
    body, trim = piece_cols(dark)
    prof = base_prof(1.75) + [(0.85, 1.6), (0.6, 3.4), (0.55, 3.8), (1.05, 3.95), (1.05, 4.1), (0.65, 4.25), (0.75, 4.4),
                              (0.95, 4.8), (1.03, 5.3), (0.95, 5.8), (0.7, 6.2), (0.35, 6.45), (0.16, 6.55),
                              (0.24, 6.68), (0.25, 6.78), (0.18, 6.92), (0.0, 7.0)]
    revolve_piece(mb, prof, auto_cols(prof, body, trim, [(3.85, 4.2), (6.5, 7.1)]))
    # the mitre's slit: a thin dark plate through it, showing as a band


def knight(mb, dark):
    body, trim = piece_cols(dark)
    prof = base_prof(2.0) + [(1.35, 1.0), (1.25, 1.15), (0.0, 1.15)]
    revolve_piece(mb, prof, auto_cols(prof, body, trim, [(0.95, 1.2)]), n=24)
    # neck (thickest), head, muzzle, mane, ears, eyes: each its own thickness, so no two side faces share a plane
    xz_prism(mb, [(-1.2, 1.05), (0.9, 1.05), (1.0, 2.4), (0.4, 4.4), (-0.6, 4.9), (-1.25, 3.0)], -0.78, 0.78, body)
    xz_prism(mb, [(-0.5, 3.9), (0.6, 3.3), (1.85, 3.35), (2.0, 3.9), (1.6, 4.6), (0.6, 5.35), (-0.4, 5.1)], -0.68, 0.68, body)
    xz_prism(mb, [(1.62, 3.42), (1.97, 3.45), (1.99, 3.85), (1.66, 3.9)], -0.52, 0.52, trim)
    # mane: blocks along the back of the neck
    back = [(-0.55, 5.05), (-0.9, 4.45), (-1.18, 3.75), (-1.32, 3.0), (-1.32, 2.2), (-1.28, 1.5)]
    for i in range(len(back) - 1):
        a, b = back[i], back[i + 1]
        dx, dz = b[0] - a[0], b[1] - a[1]
        ln = math.hypot(dx, dz)
        nx, nz = dz / ln, -dx / ln  # outward (behind the neck)
        if nx > 0:
            nx, nz = -nx, -nz
        quad = [(a[0] - nx * 0.25, a[1] - nz * 0.25), (b[0] - nx * 0.25, b[1] - nz * 0.25), (b[0] + nx * 0.28, b[1] + nz * 0.28),
                (a[0] + nx * 0.28, a[1] + nz * 0.28)]
        xz_prism(mb, quad, -0.3 - 0.01 * i, 0.3 + 0.01 * i, trim)
    # ears
    for s in (-1, 1):
        y0, y1 = sorted((s * 0.22, s * 0.48))
        xz_prism(mb, [(-0.05, 5.0), (0.45, 5.05), (0.22, 5.98)], y0, y1, body)
    # eyes
    for s in (-1, 1):
        y0, y1 = sorted((s * 0.6, s * 0.74))
        F.b2(mb, 0.95, 1.25, y0, y1, 4.5, 4.72, trim)
    # nostril
    for s in (-1, 1):
        y0, y1 = sorted((s * 0.18, s * 0.4))
        F.b2(mb, 2.0, 2.03, y0, y1, 3.6, 3.75, trim)


def target(mb):
    """The glowing frame on the square a piece is about to move to: a mitred frame and four inward chevrons."""
    h = 2.7
    w = 0.45
    for k in range(4):
        q = [(h - w, -(h - w)), (h, -h), (h, h), (h - w, h - w)]
        prism(mb, [rot(p, k) for p in q], 0.0, 0.04, C["target"])
        # chevron
        c = [(h - 0.9, -0.55), (h - 0.6, -0.55), (h - 1.3, 0.0), (h - 0.6, 0.55), (h - 0.9, 0.55), (h - 1.6, 0.0)]
        tri1 = [c[0], c[1], c[2], c[5]]
        tri2 = [c[5], c[2], c[3], c[4]]
        prism(mb, [rot(p, k) for p in tri1], 0.0, 0.04, C["target2"])
        prism(mb, [rot(p, k) for p in tri2], 0.0, 0.04, C["target2"])


def pigeon(mb):
    """A flying pigeon, wings out, facing +Y; the head is its highest point."""
    blob(mb, 0, 0, 0, 0.11, 0.1, C["pigeon"], n=6, rings=3)
    # body elongated along Y: two blobs
    blob(mb, 0, 0.1, 0.02, 0.09, 0.085, C["pigeon_neck"], n=6, rings=3)
    blob(mb, 0, 0.2, 0.07, 0.065, 0.065, C["pigeon_d"], n=6, rings=3)
    F.beam(mb, (0, 0.25, 0.065), (0, 0.32, 0.055), 0.03, C["beak"])
    # wings: two flat-ish wedges with a dark tip
    for s in (-1, 1):
        mb.face([(s * 0.06, 0.08, 0.03), (s * 0.06, -0.08, 0.02), (s * 0.32, -0.1, 0.06), (s * 0.34, 0.06, 0.07)], C["pigeon"], hint=(0, 0, 1))
        mb.face([(s * 0.06, 0.08, 0.0), (s * 0.06, -0.08, -0.01), (s * 0.32, -0.1, 0.04), (s * 0.34, 0.06, 0.05)], C["pigeon_d"], hint=(0, 0, -1))
        mb.face([(s * 0.32, -0.1, 0.06), (s * 0.5, -0.12, 0.09), (s * 0.48, 0.0, 0.1), (s * 0.34, 0.06, 0.07)], C["pigeon_d"], hint=(0, 0, 1))
        mb.face([(s * 0.32, -0.1, 0.04), (s * 0.5, -0.12, 0.07), (s * 0.48, 0.0, 0.08), (s * 0.34, 0.06, 0.05)], C["pigeon_d"], hint=(0, 0, -1))
    # tail fan
    mb.face([(-0.04, -0.08, 0.0), (0.04, -0.08, 0.0), (0.1, -0.28, -0.02), (-0.1, -0.28, -0.02)], C["pigeon_d"], hint=(0, 0, 1))
    mb.face([(-0.04, -0.08, -0.015), (0.04, -0.08, -0.015), (0.1, -0.28, -0.035), (-0.1, -0.28, -0.035)], C["pigeon_d"], hint=(0, 0, -1))


PIECES = [
    ("HillChessRook", lambda mb: rook(mb, False), (4.0, 4.0, 6.0), 2.0),
    ("HillChessRookDark", lambda mb: rook(mb, True), (4.0, 4.0, 6.0), 2.0),
    ("HillChessKnight", lambda mb: knight(mb, False), (4.0, 4.0, 6.0), 2.0),
    ("HillChessKnightDark", lambda mb: knight(mb, True), (4.0, 4.0, 6.0), 2.0),
    ("HillChessBishop", lambda mb: bishop(mb, False), (3.5, 3.5, 7.0), 2.0),
    ("HillChessBishopDark", lambda mb: bishop(mb, True), (3.5, 3.5, 7.0), 2.0),
    ("HillChessPawn", lambda mb: pawn(mb, False), (3.0, 3.0, 4.0), 2.0),
    ("HillChessPawnDark", lambda mb: pawn(mb, True), (3.0, 3.0, 4.0), 2.0),
    ("HillChessTarget", target, (5.4, 5.4, 0.04), 0.0),
    ("HillChessPigeon", pigeon, (1.0, 0.6, 0.22), 0.0),
]
# Forward marker (MK_FWD) for parts that face a way: the knight looks along +X, the pigeon flies along +Y.
FORWARD = {"HillChessKnight": (3.0, 0, 0), "HillChessKnightDark": (3.0, 0, 0), "HillChessPigeon": (0, 1.0, 0)}


# ================================================================ scene assembly
def build_scene(rnd):
    root = A.mk("ARENA_03_chess", (0, 0, 0), display="PLAIN_AXES", size=3.0)
    objs = []

    def part(name, fn, *args):
        mb = A.MB()
        fn(mb, *args)
        ob = mb.build(name, parent=root)
        objs.append(ob)
        return ob
    part("ROAD_HillChessBoard", board)
    part("ROAD_HillChessDais", dais)
    part("SOLID_HillChessPlinth", plinth, rnd)
    part("SOLID_HillChessPit", pit, rnd)
    part("SOLID_HillChessPitWall", lambda mb: (retaining_wall(mb), balustrade(mb)))
    part("DECO_HillChessParkBackdrop_lawn", lawn)
    # trees and props in two meshes
    trees = A.MB()
    props = A.MB()
    park(trees, rnd, props)
    objs.append(trees.build("DECO_HillChessParkBackdrop_trees", parent=root))
    objs.append(props.build("DECO_HillChessParkBackdrop_props", parent=root))
    part("DECO_HillChessParkBackdrop_city", city, rnd)
    # markers: centre (board top), ring, starts, board corners for the moving pieces
    A.mk("MK_ARENA_CENTER", (0, 0, 0), parent=root)
    A.mk("MK_HILL", (0, 0, DAIS_H), 0.0, (RING_R, 1, 1), parent=root)
    spawns = [(15.0, 0.0), (-15.0, 0.0), (0.0, 15.0), (0.0, -15.0), (15.0, 15.0), (-15.0, -15.0), (-15.0, 15.0), (15.0, -15.0)]
    for i, (x, y) in enumerate(spawns, 1):
        A.mk("MK_SPAWN_%d" % i, (x, y, 0.3), A.face_dir_deg(-x, -y), parent=root)
    A.mk("MK_CHESS_A1", (-HB + SQ / 2, -HB + SQ / 2, 0.0), parent=root)
    A.mk("MK_CHESS_H1", (HB - SQ / 2, -HB + SQ / 2, 0.0), parent=root)
    A.mk("MK_CHESS_H8", (HB - SQ / 2, HB - SQ / 2, 0.0), parent=root)
    return root, objs


def export_scene(path, root):
    bpy.ops.object.select_all(action="DESELECT")
    sel = [root] + list(root.children_recursive)
    for o in sel:
        o.select_set(True)
    bpy.context.view_layer.objects.active = [o for o in sel if o.type == "MESH"][0]
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                             use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='AUTO')


def export_part(key, ob, path):
    loc = ob.location.copy()
    ob.location = (0, 0, 0)
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    for c in ob.children:
        c.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH", "EMPTY"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                             bake_space_transform=True, use_mesh_modifiers=True, mesh_smooth_type="FACE",
                             add_leaf_bones=False, bake_anim=False, path_mode="AUTO")
    ob.location = loc


# ================================================================ renders (Workbench: fast, light on the machine)
def setup_render(sc, w, h):
    sc.render.engine = "BLENDER_WORKBENCH"
    sc.display.shading.light = "STUDIO"
    sc.display.shading.color_type = "TEXTURE"
    sc.display.shading.show_shadows = True
    sc.display.shading.shadow_intensity = 0.45
    sc.display.shading.show_cavity = True
    sc.display.shading.cavity_type = "WORLD"
    sc.display.shading.show_object_outline = False
    sc.display.light_direction = (0.45, -0.35, 0.82)
    sc.render.resolution_x = w
    sc.render.resolution_y = h
    sc.render.image_settings.file_format = "PNG"
    sc.view_settings.view_transform = "Standard"
    try:
        sc.display.render_aa = "8"
    except Exception:
        pass
    sc.world = bpy.data.worlds.new("W") if not sc.world else sc.world
    sc.world.color = (0.62, 0.78, 0.95)


def cam_at(sc, loc, look, lens=24.0, ortho=None):
    cd = bpy.data.cameras.new("Cam")
    cd.clip_end = 4000
    cd.lens = lens
    if ortho:
        cd.type = "ORTHO"
        cd.ortho_scale = ortho
    cam = bpy.data.objects.new("Cam", cd)
    sc.collection.objects.link(cam)
    cam.location = loc
    cam.rotation_euler = (Vector(look) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    sc.camera = cam
    return cam


def render_views(scene_objs, part_objs):
    os.makedirs(OUT_REN, exist_ok=True)
    sc = bpy.context.scene
    setup_render(sc, 512, 320)
    for _, ob, *_ in part_objs:
        ob.hide_render = True
    shots = [
        ("hillchess_overview", (70, -95, 62), (0, 0, -4), 24),
        ("hillchess_board_low", (-30, -34, 6), (4, 6, 0), 22),
        ("hillchess_dais", (12, -16, 7), (0, 0, 0.5), 24),
        ("hillchess_edge_pit", (36, -8, 4), (20, 6, -10), 20),
        ("hillchess_park", (0, -105, 14), (0, 0, 0), 24),
        ("hillchess_top", (0, 0, 420), (0, 0.01, 0), 24),
    ]
    cams = []
    for name, loc, look, lens in shots:
        cam = cam_at(sc, loc, look, lens, ortho=330 if name == "hillchess_top" else None)
        cams.append(cam)
        sc.render.filepath = os.path.join(OUT_REN, name + ".png")
        bpy.ops.render.render(write_still=True)
    # the parts, each alone
    for o in scene_objs:
        o.hide_render = True
    setup_render(sc, 320, 320)
    for key, ob, dims, raw, rc in part_objs:
        ob.hide_render = False
        loc = ob.location.copy()
        ob.location = (0, 0, dims[2] / 2)
        diag = math.sqrt(dims[0] ** 2 + dims[1] ** 2 + dims[2] ** 2)
        ctr = Vector((0, 0, dims[2] / 2))
        d = Vector((0.9, -1.0, 0.55)).normalized() if key != "HillChessTarget" else Vector((0.3, -0.5, 1.0)).normalized()
        cam_at(sc, tuple(ctr + d * diag * 2.0), tuple(ctr), ortho=diag * 1.05)
        sc.render.filepath = os.path.join(OUT_REN, "hillchess_" + key + ".png")
        bpy.ops.render.render(write_still=True)
        ob.hide_render = True
        ob.location = loc


# ================================================================ main
def main():
    A.new_scene()
    rnd = random.Random(303)
    root, scene_objs = build_scene(rnd)
    # parts, side by side far off the map (only for the .blend; exported at the origin)
    part_objs = []
    x = 600.0
    for key, fn, dims, _ in PIECES:
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
        raw, rc = F.fit(ob, dims)
        if key in FORWARD:
            f = A.mk("MK_FWD", FORWARD[key], parent=ob)
            f.name = "MK_FWD"
        ob.location = (x, 0, dims[2] / 2)
        x += dims[0] + 6
        part_objs.append((key, ob, dims, raw, rc))
    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    os.makedirs(OUT_ART, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND, compress=False)
    # exports: the whole map, then each part at the origin
    export_scene(os.path.join(OUT_ART, "HillChess.fbx"), root)
    for key, ob, dims, raw, rc in part_objs:
        export_part(key, ob, os.path.join(OUT_ART, key + ".fbx"))
    # report
    rep = {"map": [], "parts": []}
    total = 0
    for o in scene_objs:
        tris, uv_ok = F.check_mesh(o)
        total += tris
        rep["map"].append({"object": o.name, "tris": tris, "uv_in_cells": uv_ok, "verts": len(o.data.vertices)})
    rep["map_tris"] = total
    for key, ob, dims, raw, rc in part_objs:
        tris, uv_ok = F.check_mesh(ob)
        rep["parts"].append({"key": key, "dims": list(dims), "raw": [round(r, 3) for r in raw],
                             "raw_dev_pct": [round((raw[i] / dims[i] - 1) * 100, 2) for i in range(3)], "tris": tris, "uv_in_cells": uv_ok})
    rep["snapped_colors"] = {("#" + k).upper(): ("#" + v).upper() for k, v in F._SNAP.items() if k != v}
    with open(OUT_REPORT, "w", encoding="utf-8") as fh:
        json.dump(rep, fh, indent=1)
    print("HILLCHESS_REPORT", json.dumps({"map_tris": total, "parts": [(p["key"], p["tris"], p["raw"]) for p in rep["parts"]]}))
    if os.environ.get("HILLCHESS_RENDERS") == "0":
        return
    render_views(scene_objs, part_objs)
    print("HILLCHESS_RENDERS_DONE")


if __name__ == "__main__":
    main()
