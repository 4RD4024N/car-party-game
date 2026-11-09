# -*- coding: utf-8 -*-
# BombMetro.py - BOMBA: Metro Istasyonu (kod arenasi parcalari, FBX)
# Calistir: blender -b --factory-startup --python ArtSource/Maps/_build/BombMetro.py
# Cikti:
#   Assets/_Game/Art/Resources/Party/BombMetro*.fbx
#   ArtSource/Maps/BombMetro.blend
#   ArtSource/Maps/_build/bomb_metro_report.json
#   ArtSource/Renders/bomb_BombMetro*.png   (METRO_RENDERS=1, kucuk ve az ornekli)
# Yardimcilar ve palet ArtSource/Party/_build/build_bomb_factory.py'den: renkler sehir paletinin en yakin hucresine oturur.
# Olculer (X, Y, Z) = Unity'de kutunun (x, z, y) boyutu; parca kutusuna birebir oturtulur (F.fit).
# Kurallar: ayni duzlemde ust uste binen yuz yok (bitisik parcalarin uclari kapaksiz; yuzeye konan seyler en az 5 mm onde).
import bpy, math, os, sys, json, random

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.abspath(os.path.join(HERE, "..", "..", "Party", "_build")))
import build_bomb_factory as F  # noqa: E402

A = F.A
b2, cyl, pprism, revolve, beam, octagon, cylY = F.b2, F.cyl, F.pprism, F.revolve, F.beam, F.octagon, F.cylY
stripes = F.stripes

C = {
    # tiles and plaster
    "tile": "#F0ECE0", "tile2": "#EBDDBE", "tile3": "#F4ECD8", "navy": "#2F4468", "navy2": "#3D5485", "blue": "#3380BF",
    "red": "#A82A22", "cream": "#F0E6D0",
    # concrete / stone
    "pave": "#A6ADB8", "conc": "#7A7C74", "conc_d": "#62626A", "conc_l": "#9A9A94", "coping": "#D8D1BE", "stone": "#BDB5A2",
    "stone_d": "#45454A", "ramp": "#B0AFA8",
    # metal
    "steel": "#8E949B", "steel_l": "#B6BDC4", "steel_d": "#5A5F66", "steel_dd": "#3A3C41", "black": "#18181A", "ink": "#121214",
    "girder": "#30475C", "girder_d": "#2A3A47", "silver": "#C9CDD2", "silver_l": "#E6E6EA",
    "yellow": "#F5CC1A", "amber": "#FFA81F", "orange": "#F28C26", "sig_red": "#CC1F1A", "sig_green": "#337342",
    "tblue": "#264CB2", "tred": "#CC1F1A",
    # misc
    "glass": "#3B4F60", "lit": "#FFF2BF", "lamp": "#FFE27A", "rubber": "#2E2C2A", "rubber_d": "#1A1A1C", "gravel": "#8C806B",
    "sleeper": "#9E9E98", "rust": "#5C452E", "white": "#F2F2ED", "kiosk": "#C8403A", "kiosk_d": "#963028", "wood": "#8A4A22",
    "pigeon": "#8E949B", "pigeon_d": "#6B7380", "pigeon_n": "#4AA58E", "pink": "#F0B8C0", "beak": "#2A2A2E", "eye": "#FF731A",
    "tower": "#55555B", "tower2": "#45423D", "tower3": "#6B6B70", "roof": "#2B2D33",
    "ad_o": "#F28C26", "ad_g": "#3E8A48", "ad_p": "#7A4FC9", "ad_c": "#58A6B8",
}


def rf(mb, ax, s, c, u0, u1, v0, v1, col):
    """An axis-aligned rectangle: on plane ax=c (x: u=y v=z; y: u=x v=z; z: u=x v=y), facing sign s."""
    if u1 - u0 < 1e-6 or v1 - v0 < 1e-6:
        return
    if ax == "x":
        pts = [(c, u0, v0), (c, u1, v0), (c, u1, v1), (c, u0, v1)]
        n = (s, 0, 0)
    elif ax == "y":
        pts = [(u0, c, v0), (u1, c, v0), (u1, c, v1), (u0, c, v1)]
        n = (0, s, 0)
    else:
        pts = [(u0, v0, c), (u1, v0, c), (u1, v1, c), (u0, v1, c)]
        n = (0, 0, s)
    mb.face(pts, col, hint=n)


def grid(mb, ax, s, c, us, vs, colfn):
    """A plane split into cells by the breaks us x vs; colfn(i, j) gives a cell's colour or None (a hole)."""
    for i in range(len(us) - 1):
        for j in range(len(vs) - 1):
            col = colfn(i, j)
            if col:
                rf(mb, ax, s, c, us[i], us[i + 1], vs[j], vs[j + 1], col)


def tiles(mb, ax, s, c, u0, u1, v0, v1, du, dv, cols):
    nu = max(1, int(round((u1 - u0) / du)))
    nv = max(1, int(round((v1 - v0) / dv)))
    us = [u0 + (u1 - u0) * i / nu for i in range(nu + 1)]
    vs = [v0 + (v1 - v0) * j / nv for j in range(nv + 1)]
    grid(mb, ax, s, c, us, vs, lambda i, j: cols[(i + j) % len(cols)])


def cylX(mb, cy, cz, x0, x1, r, n, col, cap=None):
    ring = [(cy + r * math.cos(2 * math.pi * i / n + math.pi / n), cz + r * math.sin(2 * math.pi * i / n + math.pi / n)) for i in range(n)]
    xm = (x0 + x1) / 2
    for i in range(n):
        j = (i + 1) % n
        mb.face([(x0, ring[i][0], ring[i][1]), (x0, ring[j][0], ring[j][1]), (x1, ring[j][0], ring[j][1]), (x1, ring[i][0], ring[i][1])],
                col, away=(xm, cy, cz))
    mb.face([(x1, p[0], p[1]) for p in ring], cap or col, hint=(1, 0, 0))
    mb.face([(x0, p[0], p[1]) for p in ring], cap or col, hint=(-1, 0, 0))


def ellip(mb, c, r, nlat, nlon, col, colfn=None):
    pts = []
    for i in range(nlat + 1):
        th = math.pi * i / nlat
        row = []
        for k in range(nlon):
            ph = 2 * math.pi * k / nlon
            row.append((c[0] + r[0] * math.sin(th) * math.cos(ph), c[1] + r[1] * math.sin(th) * math.sin(ph), c[2] + r[2] * math.cos(th)))
        pts.append(row)
    for i in range(nlat):
        for k in range(nlon):
            k2 = (k + 1) % nlon
            q = [pts[i][k], pts[i][k2], pts[i + 1][k2], pts[i + 1][k]]
            col_ = colfn(i, k) if colfn else col
            if i == 0:
                mb.face([q[0], q[3], q[2]], col_, away=c)
            elif i == nlat - 1:
                mb.face([q[0], q[1], q[2]], col_, away=c)
            else:
                mb.face(q, col_, away=c)


def slope_quad(mb, x0, x1, ya, za, yb, zb, col, up=True):
    """A sloped strip between (ya, za) and (yb, zb) across x0..x1, facing up (or down)."""
    mb.face([(x0, ya, za), (x1, ya, za), (x1, yb, zb), (x0, yb, zb)], col, hint=(0, -(zb - za), (yb - ya)) if up else (0, (zb - za), -(yb - ya)))


def side_poly(mb, x, pts_yz, col, s):
    mb.face([(x, y, z) for (y, z) in pts_yz], col, hint=(s, 0, 0))


# ====================================================================== WALL: 10 m tiled, 4 m high
def wall(mb):
    T = 0.5
    for s in (1, -1):
        x = s * T
        rf(mb, "x", s, x, -5, 5, 0, 0.25, C["steel_dd"])
        tiles(mb, "x", s, x, -5, 5, 0.25, 1.25, 1.0, 0.5, (C["navy"], C["navy2"]))
        rf(mb, "x", s, x, -5, 5, 1.25, 1.45, C["blue"])
        tiles(mb, "x", s, x, -5, 5, 1.45, 3.55, 0.5, 0.35, (C["tile"], C["tile2"]))
        rf(mb, "x", s, x, -5, 5, 3.55, 3.7, C["red"])
        rf(mb, "x", s, x, -5, 5, 3.7, 3.85, C["tile"])
        # a light strip under the coping
        xa, xb = sorted((x, x + s * 0.07))
        b2(mb, xa, xb, -4.6, 4.6, 3.72, 3.81, C["lamp"], skip=("-x" if s > 0 else "+x",))
        # a poster frame and its poster (side +: an ad, side -: the line map)
        fa, fb = sorted((x, x + s * 0.05))
        for (y0, y1, z0, z1) in ((-1.7, 1.7, 1.75, 1.83), (-1.7, 1.7, 3.27, 3.35), (-1.7, -1.62, 1.83, 3.27), (1.62, 1.7, 1.83, 3.27)):
            b2(mb, fa, fb, y0, y1, z0, z1, C["steel_d"], skip=("-x" if s > 0 else "+x",))
        px = x + s * 0.025
        if s > 0:
            grid(mb, "x", s, px, [-1.62, 1.62], [1.83, 2.3, 3.27], lambda i, j: (C["navy"], C["ad_o"])[j])
            rf(mb, "x", s, px + s * 0.006, -1.3, 0.4, 2.6, 2.75, C["white"])
            rf(mb, "x", s, px + s * 0.006, -1.3, -0.2, 2.85, 3.05, C["white"])
            rf(mb, "x", s, px + s * 0.006, 0.6, 1.4, 2.45, 3.15, C["amber"])
            rf(mb, "x", s, px + s * 0.006, -1.4, 1.4, 1.95, 2.05, C["yellow"])
        else:
            rf(mb, "x", s, px, -1.62, 1.62, 1.83, 3.27, C["white"])
            for k, (col, z) in enumerate(((C["tred"], 2.9), (C["tblue"], 2.55), (C["ad_g"], 2.2))):
                rf(mb, "x", s, px + s * 0.006, -1.45, 1.45, z, z + 0.07, col)
            for y in (-1.1, -0.35, 0.4, 1.15):
                rf(mb, "x", s, px + s * 0.012, y - 0.06, y + 0.06, 2.15, 3.02, C["ink"])
    # the coping on top (its underside shows where it overhangs; the wall's own top is under it)
    b2(mb, -0.58, 0.58, -5, 5, 3.85, 4.0, C["steel_d"], top=C["steel"], skip=("+y", "-y"))


# ====================================================================== PLATFORM EDGE: 4 x 10, 3.1 deep (trench at +X)
def platform(mb):
    H = 3.1
    # the top: paving, tactile strip, paving, yellow line; the coping slab carries the edge
    grid(mb, "z", 1, H, [-2, 0.9, 1.3, 1.45, 1.6], [-5, 5], lambda i, j: (C["pave"], C["yellow"], C["pave"], C["white"])[i])
    b2(mb, 1.6, 2.15, -5, 5, 2.82, H, C["coping"], skip=("-x", "+y", "-y"))
    # under the coping a dark shadow recess, then the face down to the trench floor
    rf(mb, "x", 1, 1.6, -5, 5, 2.62, 2.82, C["ink"])
    rf(mb, "z", 1, 2.62, 1.6, 2.0, -5, 5, C["steel_dd"])
    grid(mb, "x", 1, 2.0, [-5, 5], [0, 0.6, 2.2, 2.62], lambda i, j: (C["conc_d"], C["conc"], C["conc_l"])[j])
    # cable trays and their brackets, and a numbered refuge panel
    for z in (1.55, 1.95):
        b2(mb, 2.0, 2.13, -5, 5, z, z + 0.09, C["steel_d"], skip=("-x", "+y", "-y"))
    for y in (-3.75, -1.25, 1.25, 3.75):
        b2(mb, 2.0, 2.17, y - 0.05, y + 0.05, 1.45, 2.1, C["steel_dd"], skip=("-x",))
    b2(mb, 2.0, 2.04, -0.6, 0.6, 0.65, 1.3, C["white"], skip=("-x",))
    rf(mb, "x", 1, 2.045, -0.4, 0.4, 0.8, 1.15, C["tred"])


# ====================================================================== TRACK: 5 x 10 x 0.6 (ballast, sleepers, rails, third rail)
def track(mb):
    rf(mb, "z", 1, 0.3, -2.5, 2.5, -5, 5, C["gravel"])
    for k in range(15):
        y = -5 + 0.333 + k * (10 / 15)
        b2(mb, -1.3, 1.3, y - 0.13, y + 0.13, 0.3, 0.42, C["sleeper"], skip=("-z",))
    for x in (-0.72, 0.72):
        b2(mb, x - 0.035, x + 0.035, -5, 5, 0.42, 0.53, C["steel_d"], skip=("-z", "+y", "-y"))
        b2(mb, x - 0.06, x + 0.06, -5, 5, 0.53, 0.6, C["steel_l"], top=C["silver_l"], skip=("+y", "-y"))
    # third rail on insulators, its yellow cover board
    for k in range(5):
        y = -4 + k * 2
        b2(mb, 1.85, 1.97, y - 0.08, y + 0.08, 0.3, 0.44, C["white"], skip=("-z",))
    b2(mb, 1.8, 2.02, -5, 5, 0.44, 0.5, C["steel_dd"], skip=("+y", "-y"))
    b2(mb, 1.76, 2.06, -5, 5, 0.5, 0.55, C["yellow"], skip=("+y", "-y", "-z"))


# ====================================================================== CROSSING: drawbridge deck 8 x 10 x 0.45 (hinge at -Y)
def crossing(mb):
    T = 0.45
    # the top: hazard ends, rubber panels with yellow edges
    O = (0, 0, T)
    stripes(mb, O, (1, 0, 0), (0, 1, 0), -4, 4, -5, -4.4, 0.55, (C["yellow"], C["black"]), (0, 0, 1))
    stripes(mb, O, (1, 0, 0), (0, 1, 0), -4, 4, 4.4, 5, 0.55, (C["yellow"], C["black"]), (0, 0, 1))
    ys = [-4.4 + 8.8 * k / 8 for k in range(9)]
    grid(mb, "z", 1, T, [-4, -3.7, -0.08, 0.08, 3.7, 4], ys,
         lambda i, j: (C["yellow"], (C["rubber"], C["rubber_d"])[j % 2], C["white"] if j % 2 == 0 else (C["rubber"], C["rubber_d"])[j % 2],
                       (C["rubber"], C["rubber_d"])[j % 2], C["yellow"])[i])
    # the slab's sides and ends, its underside
    b2(mb, -4, 4, -5, 5, 0.25, T, C["steel_d"], skip=("+z",))
    for x in (-3, -1, 1, 3):
        b2(mb, x - 0.12, x + 0.12, -4.9, 4.9, 0.0, 0.25, C["steel_dd"], skip=("+z",))
    for y in (-4.55, 4.55):
        b2(mb, -3.9, 3.9, y - 0.1, y + 0.1, 0.04, 0.25, C["steel_dd"], skip=("+z",))
    # hinge knuckles along the -Y end
    for x in (-3.4, -1.2, 1.2, 3.4):
        beam(mb, (x - 0.45, -4.84, 0.16), (x + 0.45, -4.84, 0.16), 0.3, C["steel"])


# ====================================================================== STAIR: ramp with steps each side, 6 x 14, rises 3.5
def stair(mb):
    L, H = 7.0, 3.5

    def h(y):
        return H * (y + L) / (2 * L)
    # the car lane: yellow edges, alternate bands
    nb = 7
    for k in range(nb):
        ya, yb = -L + 2 * L * k / nb, -L + 2 * L * (k + 1) / nb
        for (x0, x1, col) in ((-1.6, -1.45, C["yellow"]), (-1.45, 1.45, (C["ramp"], C["conc_l"])[k % 2]), (1.45, 1.6, C["yellow"])):
            slope_quad(mb, x0, x1, ya, h(ya), yb, h(yb), col)
    for s in (1, -1):
        # the kerb between lane and steps
        xa, xb = sorted((s * 1.6, s * 1.75))
        slope_quad(mb, xa, xb, -L, h(-L) + 0.2, L, h(L) + 0.2, C["steel"])
        for xx, ss in ((xa, -1), (xb, 1)):
            side_poly(mb, xx, [(-L, h(-L)), (L, h(L)), (L, h(L) + 0.2), (-L, h(-L) + 0.2)], C["steel_d"], ss)
        mb.face([(xa, -L, 0), (xb, -L, 0), (xb, -L, 0.2), (xa, -L, 0.2)], C["steel_d"], hint=(0, -1, 0))
        # the steps
        n = 20
        run = 2 * L / n
        prev = 0.0
        x0, x1 = sorted((s * 1.75, s * 2.6))
        for k in range(n):
            y0, y1 = -L + run * k, -L + run * (k + 1)
            top = h((y0 + y1) / 2)
            rf(mb, "z", 1, top, x0, x1, y0, y0 + 0.08, C["stone_d"])
            rf(mb, "z", 1, top, x0, x1, y0 + 0.08, y1, C["coping"])
            rf(mb, "y", -1, y0, x0, x1, prev, top, C["conc_l"])
            prev = top
        # the balustrade wall and its handrail
        w0, w1 = sorted((s * 2.6, s * 3.0))
        slope_quad(mb, w0, w1, -L, h(-L) + 0.95, L, h(L) + 0.95, C["coping"])
        side_poly(mb, s * 2.6, [(-L, h(-L) - 0.1), (L, h(L) - 0.1), (L, h(L) + 0.95), (-L, h(-L) + 0.95)], C["navy2"], -s)
        segs = 7
        for k in range(segs):
            ya, yb = -L + 2 * L * k / segs, -L + 2 * L * (k + 1) / segs
            side_poly(mb, s * 3.0, [(ya, 0), (yb, 0), (yb, h(yb) + 0.95), (ya, h(ya) + 0.95)], (C["navy"], C["navy2"])[k % 2], s)
        mb.face([(w0, -L, 0), (w1, -L, 0), (w1, -L, 0.95), (w0, -L, 0.95)], C["navy"], hint=(0, -1, 0))
        for k in range(8):
            y = -L + 0.3 + k * (2 * L - 0.6) / 7
            b2(mb, s * 2.8 - 0.03, s * 2.8 + 0.03, y - 0.03, y + 0.03, h(y) + 0.95, h(y) + 1.08, C["steel_d"], skip=("-z",))
        beam(mb, (s * 2.8, -L, h(-L) + 1.12), (s * 2.8, L, h(L) + 1.12), 0.1, C["steel_l"])


# ====================================================================== ESCALATOR: 1.8 x 14 (steps move in code)
def escalator(mb):
    L = 7.0
    br = [(-L, 0.1), (-5.6, 0.1), (5.6, 3.6), (L, 3.6)]
    for k in range(3):
        (ya, za), (yb, zb) = br[k], br[k + 1]
        slope_quad(mb, -0.55, 0.55, ya, za, yb, zb, C["steel"] if k != 1 else C["black"])
        for s in (1, -1):
            xa, xb = sorted((s * 0.55, s * 0.9))
            slope_quad(mb, xa, xb, ya, za + 0.15, yb, zb + 0.15, C["steel_l"])
            side_poly(mb, s * 0.55, [(ya, za), (yb, zb), (yb, zb + 0.15), (ya, za + 0.15)], C["steel"], -s)
            side_poly(mb, s * 0.9, [(ya, 0), (yb, 0), (yb, zb + 0.15), (ya, za + 0.15)], C["steel_d"] if k == 1 else C["steel_dd"], s)
            # glass balustrade (a thin double-faced panel) and the black handrail on it
            for xx, ss in ((s * 0.70, -s), (s * 0.74, s)):
                if k == 1:
                    side_poly(mb, xx, [(ya + 0.2, za + 0.15), (yb - 0.2, zb + 0.15), (yb - 0.2, zb + 1.0), (ya + 0.2, za + 1.0)], C["glass"], ss)
            beam(mb, (s * 0.72, ya, za + 1.04), (s * 0.72, yb, zb + 1.04), 0.11 if k != 1 else 0.12, C["rubber_d"], h=0.09)
    for s in (1, -1):
        xa, xb = sorted((s * 0.55, s * 0.9))
        mb.face([(xa, -L, 0), (xb, -L, 0), (xb, -L, 0.25), (xa, -L, 0.25)], C["steel_dd"], hint=(0, -1, 0))
        # newel posts at the ends of the glass
        for (yy, zz) in ((-5.4, 0.1), (5.4, 3.6)):
            b2(mb, s * 0.72 - 0.05, s * 0.72 + 0.05, yy - 0.05, yy + 0.05, zz + 0.15, zz + 1.0, C["steel_l"], skip=("-z",))
    # comb plates' yellow edges at both landings (just proud of the landing plates)
    for (ya, yb, z) in ((-5.75, -5.6, 0.106), (5.6, 5.75, 3.606)):
        rf(mb, "z", 1, z, -0.5, 0.5, ya, yb, C["yellow"])


# ====================================================================== KIOSK: 3 x 3 x 3 (bufe)
def kiosk(mb):
    X, Y0, Y1, H = 1.4, -1.5, 1.0, 2.3
    # body: plinth, red sides with a white band; front with the serving window
    for s in (1, -1):
        grid(mb, "x", s, s * X, [Y0, Y1], [0, 0.15, 1.6, 1.8, H], lambda i, j: (C["steel_dd"], C["kiosk"], C["white"], C["kiosk"])[j])
        # magazines on the side: a rack of covers
        for r, z in enumerate((0.45, 0.95)):
            for k in range(4):
                y = Y0 + 0.35 + k * 0.55
                col = (C["ad_o"], C["tblue"], C["yellow"], C["ad_g"], C["white"], C["ad_p"])[(r * 4 + k) % 6]
                xa, xb = sorted((s * X, s * (X + 0.04)))
                b2(mb, xa, xb, y, y + 0.42, z, z + 0.42, col, skip=("-x" if s > 0 else "+x",))
    grid(mb, "y", -1, Y0, [-X, X], [0, 0.15, 1.6, 1.8, H], lambda i, j: (C["steel_dd"], C["kiosk"], C["white"], C["kiosk"])[j])
    us = [-X, -1.1, 1.1, X]
    vs = [0, 0.15, 0.95, 2.0, H]
    grid(mb, "y", 1, Y1, us, vs, lambda i, j: None if (i == 1 and j == 2) else (C["steel_dd"], C["kiosk"], C["kiosk"], C["white"])[j])
    # the window's recess: lit inside, a counter shelf
    rf(mb, "y", 1, 0.55, -1.1, 1.1, 0.95, 2.0, C["lit"])
    rf(mb, "x", 1, -1.1, 0.55, Y1, 0.95, 2.0, C["kiosk_d"])
    rf(mb, "x", -1, 1.1, 0.55, Y1, 0.95, 2.0, C["kiosk_d"])
    rf(mb, "z", -1, 2.0, -1.1, 1.1, 0.55, Y1, C["kiosk_d"])
    rf(mb, "z", 1, 0.95, -1.1, 1.1, 0.55, Y1, C["white"])
    b2(mb, -1.2, 1.2, Y1, 1.3, 0.88, 0.96, C["white"], skip=("-y",))
    for k, x in enumerate((-0.8, -0.35, 0.1, 0.55)):  # jars and snacks on the counter inside
        b2(mb, x, x + 0.3, 0.62, 0.82, 0.951, 1.25, (C["amber"], C["ad_o"], C["yellow"], C["tred"])[k], skip=("-z",))
    # the roof slab, the awning over the window, the sign on top
    b2(mb, -1.5, 1.5, -1.5, 1.1, H, 2.42, C["white"], bot=C["steel"])
    n = 8
    for k in range(n):
        xa, xb = -1.45 + 2.9 * k / n, -1.45 + 2.9 * (k + 1) / n
        col = C["kiosk"] if k % 2 == 0 else C["white"]
        mb.face([(xa, 1.1, 2.2), (xb, 1.1, 2.2), (xb, 1.5, 1.95), (xa, 1.5, 1.95)], col, hint=(0, 0.25, 0.4))
        mb.face([(xa, 1.5, 1.95), (xb, 1.5, 1.95), (xb, 1.5, 1.8), (xa, 1.5, 1.8)], col, hint=(0, 1, 0))
        mb.face([(xa, 1.1, 2.2), (xb, 1.1, 2.2), (xb, 1.5, 1.95), (xa, 1.5, 1.95)], C["kiosk_d"], hint=(0, -0.25, -0.4))
    for s in (1, -1):
        mb.face([(s * 1.45, 1.1, 2.2), (s * 1.45, 1.5, 1.95), (s * 1.45, 1.5, 1.8)], C["kiosk"], hint=(s, 0, 0))
    b2(mb, -1.3, 1.3, -0.45, 0.25, 2.42, 3.0, C["kiosk_d"], skip=("-z", "+y", "-y"))
    for s, yy in ((1, 0.25), (-1, -0.45)):
        grid(mb, "y", s, yy, [-1.3, -1.2, 1.2, 1.3], [2.42, 2.5, 2.92, 3.0], lambda i, j: C["lamp"] if (i == 1 and j == 1) else C["kiosk"])


# ====================================================================== GIRDER: bowstring roof truss 1.2 x 144 x 5
def girder(mb):
    Lh = 72.0
    col, cold = C["girder"], C["girder_d"]
    b2(mb, -0.5, 0.5, -71.0, 71.0, 0, 0.45, col, skip=("+y", "-y"))
    b2(mb, -0.6, 0.6, 71.0, 72.0, 0, 1.3, cold)
    b2(mb, -0.6, 0.6, -72.0, -71.0, 0, 1.3, cold)
    n = 24

    def zt(y):
        return 0.45 + 4.1 * (1 - (y / Lh) ** 2)
    ys = [-71.0 + 142.0 * i / n for i in range(n + 1)]
    for i in range(n):
        ya, yb = ys[i], ys[i + 1]
        w = 1.0 if i % 2 == 0 else 0.97
        beam(mb, (0, ya, zt(ya) + 0.2), (0, yb, zt(yb) + 0.2), w, col, h=0.42)
    for i in range(1, n):
        y = ys[i]
        beam(mb, (0, y, 0.45), (0, y, zt(y)), 0.5, cold, h=0.3)
    for i in range(n):
        ya, yb = ys[i], ys[i + 1]
        if ys[i] < 0:
            beam(mb, (0, ya, zt(ya)), (0, yb, 0.45), 0.4, cold, h=0.22)
        else:
            beam(mb, (0, ya, 0.45), (0, yb, zt(yb)), 0.37, cold, h=0.2)


# ====================================================================== COLUMN: 1.2 x 1.2 x 12 (cast-iron look)
def column(mb):
    b2(mb, -0.6, 0.6, -0.6, 0.6, 0, 0.6, C["stone_d"], top=C["stone"], skip=("-z",))
    cyl(mb, 0, 0, 0.6, 1.0, 0.45, 0.4, 8, C["girder_d"], bottom=False, rot=math.pi / 8)
    cyl(mb, 0, 0, 0.6, 10.9, 0.3, 0.3, 8, C["girder"], bottom=False, rot=math.pi / 8)
    for z in (3.0, 6.5):
        cyl(mb, 0, 0, z, z + 0.2, 0.36, 0.36, 8, C["girder_d"], rot=math.pi / 8)
    cyl(mb, 0, 0, 10.85, 11.65, 0.3, 0.52, 8, C["girder_d"], bottom=False, rot=math.pi / 8)
    b2(mb, -0.6, 0.6, -0.6, 0.6, 11.6, 12.0, C["girder"])
    for s in (1, -1):
        beam(mb, (0, s * 0.25, 9.6), (0, s * 0.55, 11.6), 0.14, C["girder_d"])
    # a clock-like lamp ring at 4.2 m
    cyl(mb, 0, 0, 4.2, 4.5, 0.42, 0.42, 8, C["lamp"], rot=math.pi / 8)


# ====================================================================== BOARD: split-flap departures 6 x 0.4 x 1.5 (both faces)
def board(mb):
    b2(mb, -3, 3, -0.2, 0.2, 0, 1.5, C["black"], skip=("+y", "-y"))
    for s in (1, -1):
        y = s * 0.2
        grid(mb, "y", s, y, [-3, -2.92, 2.92, 3], [0, 0.08, 1.2, 1.42, 1.5],
             lambda i, j: C["steel_dd"] if (i != 1 or j in (0, 3)) else (C["ink"] if j == 1 else C["navy"]))
        yt = y + s * 0.006
        rf(mb, "y", s, yt, 1.9, 2.8, 1.25, 1.38, C["amber"])
        rf(mb, "y", s, yt, -2.8, -0.8, 1.25, 1.38, C["white"])
        for r in range(4):
            z0 = 0.13 + r * 0.27
            for k in range(16):
                x0 = -2.86 + k * 0.36
                grid(mb, "y", s, yt, [x0, x0 + 0.32], [z0, z0 + 0.105, z0 + 0.115, z0 + 0.22],
                     lambda i, j: C["ink"] if j == 1 else C["steel_dd"])


# ====================================================================== TRAIN: 2 cars, 3 x 40 x 4
def train(mb, stripe):
    W = 1.5
    for car, (y0, y1, cab) in enumerate(((-19.75, -0.2, -1), (0.2, 19.75, 1))):
        yc = (y0 + y1) / 2
        # underframe, bogies and wheels
        b2(mb, -1.3, 1.3, y0 + 0.8, y1 - 0.8, 0.55, 0.95, C["steel_dd"], skip=("+z",))
        for yb in (yc - 6.4, yc + 6.4):
            b2(mb, -1.2, 1.2, yb - 1.35, yb + 1.35, 0.3, 0.55, C["ink"], skip=("+z",))
            for s in (1, -1):
                for dy in (-0.85, 0.85):
                    xa, xb = sorted((s * 1.22, s * 1.36))
                    cylX(mb, yb + dy, 0.42, xa, xb, 0.42, 10, C["steel_d"], cap=C["steel_dd"])
        # the shell's sides: bands, doors, windows
        doors = [yc - 5.6, yc, yc + 5.6]
        segs = []
        a = y0
        for d in doors:
            segs.append(("win", a, d - 0.7))
            segs.append(("door", d - 0.7, d + 0.7))
            a = d + 0.7
        segs.append(("win", a, y1))
        for s in (1, -1):
            x = s * W
            for kind, ya, yb in segs:
                if kind == "door":
                    us = [ya, (ya + yb) / 2 - 0.02, (ya + yb) / 2 + 0.02, yb]
                    vs = [0.95, 1.45, 1.7, 1.9, 2.8, 3.2, 3.45]

                    def cf(i, j, stripe=stripe):
                        if j == 1:
                            return stripe
                        if i == 1 and j < 5:
                            return C["steel_dd"]
                        return (C["steel_l"], None, C["steel_l"], C["lit"], C["steel_l"], C["silver"])[j]
                    grid(mb, "x", s, x, us, vs, cf)
                else:
                    # cab: no windows over the first 2.2 m at the cab end
                    inner_a, inner_b = ya, yb
                    if cab < 0 and abs(ya - y0) < 1e-6:
                        rf(mb, "x", s, x, ya, ya + 2.2, 0.95, 1.45, C["silver"])
                        rf(mb, "x", s, x, ya, ya + 2.2, 1.45, 1.7, stripe)
                        rf(mb, "x", s, x, ya, ya + 2.2, 1.7, 3.45, C["silver"])
                        rf(mb, "x", s, x + s * 0.006, ya + 0.6, ya + 1.5, 2.05, 2.85, C["glass"])
                        inner_a = ya + 2.2
                    if cab > 0 and abs(yb - y1) < 1e-6:
                        rf(mb, "x", s, x, yb - 2.2, yb, 0.95, 1.45, C["silver"])
                        rf(mb, "x", s, x, yb - 2.2, yb, 1.45, 1.7, stripe)
                        rf(mb, "x", s, x, yb - 2.2, yb, 1.7, 3.45, C["silver"])
                        rf(mb, "x", s, x + s * 0.006, yb - 1.5, yb - 0.6, 2.05, 2.85, C["glass"])
                        inner_b = yb - 2.2
                    Ls = inner_b - inner_a
                    nw = max(1, int(round(Ls / 1.9)))
                    pw = 0.25
                    ww = (Ls - (nw + 1) * pw) / nw
                    us = [inner_a]
                    for k in range(nw):
                        us += [inner_a + pw * (k + 1) + ww * k, inner_a + pw * (k + 1) + ww * (k + 1)]
                    us.append(inner_b)
                    vs = [0.95, 1.45, 1.7, 1.95, 3.0, 3.45]

                    def cw(i, j, stripe=stripe):
                        if j == 1:
                            return stripe
                        if j == 3 and i % 2 == 1:
                            return C["lit"]
                        return C["silver"]
                    grid(mb, "x", s, x, us, vs, cw)
        # roof: chamfers and top, AC units
        for s in (1, -1):
            mb.face([(s * W, y0, 3.45), (s * W, y1, 3.45), (s * 1.2, y1, 3.75), (s * 1.2, y0, 3.75)], C["silver_l"], hint=(s * 0.3, 0, 0.3))
        rf(mb, "z", 1, 3.75, -1.2, 1.2, y0, y1, C["steel"])
        for yy in (yc - 4.0, yc + 3.0):
            b2(mb, -0.85, 0.85, yy - 1.0, yy + 1.0, 3.75, 4.0, C["steel_l"], top=C["silver_l"], skip=("-z",))
            for k in range(3):
                rf(mb, "z", 1, 4.006, -0.6, 0.6, yy - 0.75 + k * 0.55, yy - 0.5 + k * 0.55, C["steel_dd"])
        # the inner end: wall and the gangway between the cars
        ye = y1 if cab < 0 else y0
        se = 1 if cab < 0 else -1
        rf(mb, "y", se, ye, -W, W, 0.95, 3.45, C["silver"])
        mb.face([(-W, ye, 3.45), (W, ye, 3.45), (1.2, ye, 3.75), (-1.2, ye, 3.75)], C["silver"], hint=(0, se, 0))
        rf(mb, "y", se, ye, -1.3, 1.3, 0.55, 0.95, C["steel_dd"])
        # the cab end: windscreen, headlights, destination display
        yf = y0 if cab < 0 else y1
        sf = cab
        grid(mb, "y", sf, yf, [-W, -1.3, -0.95, -0.9, 0.9, 0.95, 1.3, W], [0.95, 1.25, 1.55, 1.9, 3.1, 3.45],
             lambda i, j: (C["lit"] if (i in (1, 5) and j == 1) else
                           C["glass"] if (j == 3 and 1 <= i <= 5) else
                           C["amber"] if (j == 4 and i == 3) else
                           stripe if j == 2 else C["silver"]))
        mb.face([(-W, yf, 3.45), (W, yf, 3.45), (1.2, yf, 3.75), (-1.2, yf, 3.75)], C["silver_l"], hint=(0, sf, 0))
        yo = yf + sf * 0.25
        ya_, yb_ = sorted((yf, yo))
        b2(mb, -1.3, 1.3, ya_, yb_, 0.6, 0.95, C["steel_dd"], skip=("+y" if sf < 0 else "-y",))
        yv = yf + sf * 0.12
        ya_, yb_ = sorted((yf, yv))
        b2(mb, -1.4, 1.4, ya_, yb_, 3.1, 3.18, C["ink"], skip=("+y" if sf < 0 else "-y",))
        # wipers
        for x in (-0.6, 0.6):
            yw = yf + sf * 0.01
            beam(mb, (x, yw, 1.98), (x + 0.45, yw, 2.6), 0.04, C["ink"])
    # the gangway bellows
    b2(mb, -1.1, 1.1, -0.2, 0.2, 1.0, 3.3, C["rubber_d"], skip=("+y", "-y"))
    for z in (1.4, 2.0, 2.6):
        rf(mb, "x", 1, 1.106, -0.2, 0.2, z, z + 0.12, C["rubber"])
        rf(mb, "x", -1, -1.106, -0.2, 0.2, z, z + 0.12, C["rubber"])


def train_blue(mb):
    train(mb, C["tblue"])


def train_red(mb):
    train(mb, C["tred"])


# ====================================================================== PORTAL: tunnel mouth 6.4 x 10 x 7.1 (arena face at +X)
def portal(mb):
    H = 7.1
    oy0, oy1, oz0, oz1 = 0.4, 4.6, 0.6, 5.2
    # the face: concrete below platform level (z 3.1), tiles above
    us = [-5, oy0, oy1, 5]
    vs = [0, oz0, 3.1, oz1, 6.95]

    def fc(i, j):
        if i == 1 and j in (1, 2):
            return None
        return C["conc"] if j < 2 else None
    grid(mb, "x", 1, 0, us, vs, fc)
    for (u0, u1) in ((-5, oy0), (oy1, 5)):
        tiles(mb, "x", 1, 0, u0, u1, 3.1, 6.6, 0.5 if u1 - u0 > 1 else u1 - u0, 0.35, (C["tile"], C["tile2"]))
        rf(mb, "x", 1, 0, u0, u1, 6.6, 6.75, C["red"])
        rf(mb, "x", 1, 0, u0, u1, 6.75, 6.95, C["tile"])
        rf(mb, "x", 1, 0, u0, u1, 3.1, 3.1, C["tile"])
    tiles(mb, "x", 1, 0, oy0, oy1, oz1, 6.6, 0.6, 0.35, (C["tile"], C["tile2"]))
    rf(mb, "x", 1, 0, oy0, oy1, 6.6, 6.75, C["red"])
    rf(mb, "x", 1, 0, oy0, oy1, 6.75, 6.95, C["tile"])
    b2(mb, -1.0, 0.08, -5, 5, 6.95, H, C["steel_d"], top=C["steel"], skip=("+y", "-y"))
    # the tunnel sleeve: a concrete reveal, then black
    for (x0, x1, col) in ((-1.0, 0.0, C["conc_d"]), (-6.0, -1.0, C["ink"])):
        rf(mb, "z", -1, oz1, x0, x1, oy0, oy1, col)
        rf(mb, "y", 1, oy0, x0, x1, oz0, oz1, col)
        rf(mb, "y", -1, oy1, x0, x1, oz0, oz1, col)
        rf(mb, "z", 1, oz0, x0, x1, oy0, oy1, C["gravel"] if x0 > -2 else C["ink"])
    rf(mb, "x", 1, -6.0, oy0, oy1, oz0, oz1, C["black"])
    # the frame: jambs and a striped lintel
    b2(mb, 0, 0.4, 0.1, oy0, oz0, oz1, C["steel_dd"], skip=("-x", "+z", "-z"))
    b2(mb, 0, 0.4, oy1, 4.9, oz0, oz1, C["steel_dd"], skip=("-x", "+z", "-z"))
    b2(mb, 0, 0.4, 0.1, 4.9, oz1, 5.85, C["steel_dd"], skip=("-x", "+x"))
    stripes(mb, (0.4, 0, 0), (0, 1, 0), (0, 0, 1), 0.1, 4.9, oz1, 5.85, 0.5, (C["yellow"], C["black"]), (1, 0, 0))
    # the signal: red over green
    b2(mb, 0, 0.3, -1.25, -0.45, 4.6, 6.2, C["black"], skip=("-x",))
    for z, col in ((5.75, C["sig_red"]), (5.05, C["sig_green"])):
        mb.face([(0.306, -0.85 + 0.25 * math.cos(2 * math.pi * k / 10), z + 0.25 * math.sin(2 * math.pi * k / 10)) for k in range(10)], col,
                hint=(1, 0, 0))
        b2(mb, 0.3, 0.55, -1.12, -0.58, z + 0.24, z + 0.3, C["black"], skip=("-x",))
    # the station's name plate on the car-lane side
    b2(mb, 0, 0.06, -4.4, -1.6, 4.3, 5.0, C["navy"], skip=("-x",))
    rf(mb, "x", 1, 0.066, -4.25, -1.75, 4.42, 4.88, C["white"])


# ====================================================================== SIGNAL: crossing post 1.4 x 0.5 x 3.6 (lamps both faces)
def signal(mb):
    b2(mb, -0.3, 0.3, -0.25, 0.25, 0, 0.12, C["steel_dd"], skip=("-z",))
    cyl(mb, 0, 0, 0.12, 3.25, 0.07, 0.07, 8, C["white"], bottom=False)
    for z in (0.6, 1.2, 1.8):
        cyl(mb, 0, 0, z, z + 0.25, 0.075, 0.075, 8, C["sig_red"], bottom=False)
    b2(mb, -0.62, 0.62, -0.05, 0.05, 2.15, 2.27, C["black"])
    for x in (-0.45, 0.45):
        b2(mb, x - 0.23, x + 0.23, -0.12, 0.12, 2.0, 2.46, C["black"])
        for s in (1, -1):
            pts = [(x + 0.15 * math.cos(2 * math.pi * k / 10), s * 0.126, 2.23 + 0.15 * math.sin(2 * math.pi * k / 10)) for k in range(10)]
            mb.face(pts, C["sig_red"], hint=(0, s, 0))
            ya, yb = sorted((s * 0.12, s * 0.24))
            b2(mb, x - 0.18, x + 0.18, ya, yb, 2.38, 2.43, C["black"])
    # the crossbuck
    beam(mb, (-0.66, 0.0, 2.72), (0.66, 0.0, 3.38), 0.08, C["white"], h=0.2)
    beam(mb, (-0.66, 0.05, 3.38), (0.66, 0.05, 2.72), 0.08, C["white"], h=0.2)
    # the bell on top
    cyl(mb, 0, 0, 3.25, 3.45, 0.2, 0.13, 8, C["amber"])
    cyl(mb, 0, 0, 3.45, 3.6, 0.05, 0.05, 6, C["steel_dd"])


# ====================================================================== GATE ARM: 0.3 x 7.5 x 0.4 (pivot at y=0)
def gate_arm(mb):
    n = 10
    for k in range(n):
        y0, y1 = 0.25 + 6.5 * k / n, 0.25 + 6.5 * (k + 1) / n
        b2(mb, -0.07, 0.07, y0, y1, 0.13, 0.27, C["sig_red"] if k % 2 == 0 else C["white"], skip=(("-y",) if k > 0 else ()) + (("+y",) if k < n - 1 else ()))
    b2(mb, -0.15, 0.15, -0.75, 0.25, 0.0, 0.4, C["steel_dd"])
    for k in range(3):
        y = 1.5 + k * 2
        b2(mb, -0.075, 0.075, y - 0.08, y + 0.08, 0.035, 0.13, C["sig_red"], skip=("+z",))


# ====================================================================== RAILING: mezzanine edge 0.3 x 5 x 1.2
def railing(mb):
    b2(mb, -0.15, 0.15, -2.5, 2.5, 0, 0.14, C["steel_d"], skip=("-z", "+y", "-y"))
    for y in (-1.875, -0.625, 0.625, 1.875):
        b2(mb, -0.045, 0.045, y - 0.045, y + 0.045, 0.14, 1.1, C["steel_l"], skip=("-z", "+z"))
    for s in (1, -1):
        rf(mb, "x", s, s * 0.012, -2.5, 2.5, 0.2, 1.02, C["glass"])
    b2(mb, -0.08, 0.08, -2.5, 2.5, 1.1, 1.2, C["steel_l"], top=C["silver_l"], skip=("+y", "-y"))


# ====================================================================== PIGEON: 0.22 x 0.42 x 0.3
def pigeon(mb):
    ellip(mb, (0, -0.01, 0.13), (0.085, 0.15, 0.08), 5, 8, C["pigeon"],
          colfn=lambda i, k: C["pigeon_d"] if i <= 1 else C["pigeon"])
    ellip(mb, (0, 0.1, 0.19), (0.055, 0.055, 0.065), 4, 8, C["pigeon_n"])
    ellip(mb, (0, 0.145, 0.245), (0.045, 0.05, 0.045), 4, 8, C["pigeon_d"])
    mb.face([(-0.012, 0.19, 0.245), (0.012, 0.19, 0.245), (0, 0.215, 0.235)], C["beak"], hint=(0, 0, 1))
    mb.face([(-0.012, 0.19, 0.245), (0, 0.215, 0.235), (0, 0.19, 0.228)], C["beak"], hint=(-1, 0.3, 0))
    mb.face([(0.012, 0.19, 0.245), (0, 0.19, 0.228), (0, 0.215, 0.235)], C["beak"], hint=(1, 0.3, 0))
    for s in (1, -1):
        b2(mb, s * 0.042 - 0.007, s * 0.042 + 0.007, 0.155, 0.17, 0.255, 0.27, C["eye"])
        # wing bars
        mb.face([(s * 0.085, -0.06, 0.15), (s * 0.085, 0.02, 0.15), (s * 0.084, 0.02, 0.17), (s * 0.083, -0.07, 0.17)], C["ink"], hint=(s, 0, 0))
        beam(mb, (s * 0.03, 0.0, 0.07), (s * 0.03, 0.01, 0.0), 0.018, C["pink"])
    pprism(mb, [(-0.05, -0.12), (0.05, -0.12), (0.035, -0.21), (-0.035, -0.21)], 0.1, 0.12, C["pigeon_d"])


# ====================================================================== BENCH: 0.7 x 3 x 0.9
def bench(mb):
    for y in (-1.3, 1.3):
        b2(mb, -0.3, 0.3, y - 0.04, y + 0.04, 0, 0.42, C["steel_dd"], skip=("-z",))
        b2(mb, 0.22, 0.3, y - 0.04, y + 0.04, 0.42, 0.9, C["steel_dd"])
    for k in range(4):
        x = -0.32 + k * 0.13
        b2(mb, x, x + 0.11, -1.5, 1.5, 0.42, 0.47, C["silver"] if k % 2 else C["steel_l"], skip=("-z",))
    for k in range(3):
        z = 0.55 + k * 0.12
        b2(mb, 0.3, 0.35, -1.5, 1.5, z, z + 0.09, C["steel_l"], skip=("-x",))


# ====================================================================== TICKET HALL: round booth 8 x 8 x 5.5
def ticket_hall(mb):
    n = 8
    R = 2.5
    rot = math.pi / 8

    def P(r, k, z):
        a = rot + 2 * math.pi * k / n
        return (r * math.cos(a), r * math.sin(a), z)

    def lerp(p, q, t):
        return tuple(p[i] + (q[i] - p[i]) * t for i in range(3))
    for k in range(n):
        a0, a1 = P(R, k, 0), P(R, k + 1, 0)
        nm = (math.cos(rot + 2 * math.pi * (k + 0.5) / n), math.sin(rot + 2 * math.pi * (k + 0.5) / n), 0)
        ts = [0, 0.12, 0.88, 1.0]
        zs = [0, 1.0, 1.1, 2.4, 2.55, 3.2]
        for i in range(3):
            for j in range(5):
                if j == 2 and i == 1:
                    col = C["lit"]
                elif j == 0:
                    col = (C["navy"], C["navy2"])[k % 2]
                elif j == 1:
                    col = C["steel_l"]
                elif j == 3:
                    col = C["blue"]
                elif j == 4:
                    col = C["cream"]
                else:
                    col = C["steel_l"]
                p0 = lerp(a0, a1, ts[i])
                p1 = lerp(a0, a1, ts[i + 1])
                mb.face([(p0[0], p0[1], zs[j]), (p1[0], p1[1], zs[j]), (p1[0], p1[1], zs[j + 1]), (p0[0], p0[1], zs[j + 1])], col, hint=nm)
        # a counter ledge under each window
        q0, q1 = P(R, k, 0), P(R, k + 1, 0)
        r0, r1 = P(R + 0.18, k, 0), P(R + 0.18, k + 1, 0)
        pprism(mb, [(q0[0], q0[1]), (q1[0], q1[1]), (r1[0], r1[1]), (r0[0], r0[1])], 0.96, 1.04, C["wood"])
    # the canopy, its fascia lit, its underside
    Rc = 4.0
    for k in range(n):
        a0, a1 = P(Rc, k, 0), P(Rc, k + 1, 0)
        nm = (math.cos(2 * math.pi * (k + 0.5) / n), math.sin(2 * math.pi * (k + 0.5) / n), 0)
        for (z0, z1, col) in ((3.2, 3.3, C["girder"]), (3.3, 3.45, C["lamp"]), (3.45, 3.6, C["girder"])):
            mb.face([(a0[0], a0[1], z0), (a1[0], a1[1], z0), (a1[0], a1[1], z1), (a0[0], a0[1], z1)], col, hint=nm)
    ring = [(Rc * math.cos(2 * math.pi * k / n), Rc * math.sin(2 * math.pi * k / n)) for k in range(n)]
    inner = [(R * math.cos(rot + 2 * math.pi * k / n), R * math.sin(rot + 2 * math.pi * k / n)) for k in range(n)]
    mb.face([(p[0], p[1], 3.6) for p in ring], C["girder"], hint=(0, 0, 1))
    # underside: an annulus between the booth and the canopy's edge (the booth's own top is hidden above it)
    for k in range(n):
        pts = [(ring[k][0], ring[k][1], 3.2), (ring[(k + 1) % n][0], ring[(k + 1) % n][1], 3.2)]
        # nearest booth corners for this canopy edge (booth is rotated by pi/8: two corners between)
        mb.face([pts[0], pts[1], (inner[k][0], inner[k][1], 3.2)], C["cream"], hint=(0, 0, -1))
    for k in range(n):
        mb.face([(ring[k][0], ring[k][1], 3.2), (inner[k][0], inner[k][1], 3.2), (inner[(k - 1) % n][0], inner[(k - 1) % n][1], 3.2)],
                C["cream"], hint=(0, 0, -1))
    # the clock drum and its faces, the spire
    cyl(mb, 0, 0, 3.6, 4.9, 0.8, 0.8, 8, C["girder_d"], bottom=False, rot=rot)
    for k in range(4):
        a = rot + 2 * math.pi * (2 * k + 0.5) / 8
        nx, ny = math.cos(a), math.sin(a)
        d = 0.8 * math.cos(math.pi / 8) + 0.01
        cx, cy = nx * d, ny * d
        tx, ty = -ny, nx
        pts = [(cx + tx * 0.28 * math.cos(2 * math.pi * m / 10), cy + ty * 0.28 * math.cos(2 * math.pi * m / 10), 4.25 + 0.28 * math.sin(2 * math.pi * m / 10))
               for m in range(10)]
        mb.face(pts, C["white"], hint=(nx, ny, 0))
        d2 = d + 0.008
        mb.face([(nx * d2 - tx * 0.02, ny * d2 - ty * 0.02, 4.25), (nx * d2 + tx * 0.02, ny * d2 + ty * 0.02, 4.25),
                 (nx * d2 + tx * 0.02, ny * d2 + ty * 0.02, 4.47), (nx * d2 - tx * 0.02, ny * d2 - ty * 0.02, 4.47)], C["ink"], hint=(nx, ny, 0))
        d2 += 0.006
        mb.face([(nx * d2, ny * d2, 4.23), (nx * d2 + tx * 0.17, ny * d2 + ty * 0.17, 4.23),
                 (nx * d2 + tx * 0.17, ny * d2 + ty * 0.17, 4.27), (nx * d2, ny * d2, 4.27)], C["ink"], hint=(nx, ny, 0))
    cyl(mb, 0, 0, 4.85, 5.5, 1.0, 0.0, 8, C["girder"], bottom=True, rot=rot, bcol=C["girder_d"])


# ====================================================================== AD: lit billboard 6 x 0.4 x 3 (face at +Y)
def ad(mb):
    b2(mb, -3, 3, -0.2, 0.1, 0, 3, C["steel_dd"], skip=("+y",))
    grid(mb, "y", 1, 0.1, [-3, -2.85, 2.85, 3], [0, 0.15, 2.85, 3], lambda i, j: C["steel_d"] if (i != 1 or j != 1) else None)
    grid(mb, "y", 1, 0.05, [-2.85, 2.85], [0.15, 1.1, 2.85], lambda i, j: (C["ad_c"], C["lit"])[j])
    rf(mb, "y", 1, 0.056, -2.5, -0.6, 1.4, 2.6, C["ad_o"])
    rf(mb, "y", 1, 0.056, 0.2, 2.5, 2.1, 2.45, C["tred"])
    rf(mb, "y", 1, 0.056, 0.2, 2.0, 1.55, 1.85, C["navy"])
    rf(mb, "y", 1, 0.056, -2.5, 2.5, 0.4, 0.75, C["white"])
    # the recess sides between the frame and the panel
    rf(mb, "x", 1, -2.85, 0.05, 0.1, 0.15, 2.85, C["steel_d"])
    rf(mb, "x", -1, 2.85, 0.05, 0.1, 0.15, 2.85, C["steel_d"])
    rf(mb, "z", 1, 0.15, -2.85, 2.85, 0.05, 0.1, C["steel_d"])
    rf(mb, "z", -1, 2.85, -2.85, 2.85, 0.05, 0.1, C["steel_d"])


# ====================================================================== CITY TOWERS (backdrop): lit window grids
def tower_block(mb, x0, x1, y0, y1, z0, z1, bay, floor_h, seed, wall_col, lit_p=0.45):
    r = random.Random(seed)
    for ax, s, c, u0, u1 in (("x", 1, x1, y0, y1), ("x", -1, x0, y0, y1), ("y", 1, y1, x0, x1), ("y", -1, y0, x0, x1)):
        nb = max(1, int(round((u1 - u0) / bay)))
        nf = max(1, int(round((z1 - z0) / floor_h)))
        fh = (z1 - z0) / nf
        bw = (u1 - u0) / nb
        for f in range(nf):
            za = z0 + f * fh
            rf(mb, ax, s, c, u0, u1, za, za + fh * 0.32, wall_col)
            us = [u0]
            for b in range(nb):
                us += [u0 + b * bw + bw * 0.12, u0 + (b + 1) * bw]
            for i in range(len(us) - 1):
                if i % 2 == 0:
                    col = wall_col
                else:
                    t = r.random()
                    col = C["lamp"] if t < lit_p * 0.5 else C["lit"] if t < lit_p else C["glass"]
                rf(mb, ax, s, c, us[i], us[i + 1], za + fh * 0.32, za + fh, col)
    rf(mb, "z", 1, z1, x0, x1, y0, y1, C["roof"])


def tower_a(mb):
    tower_block(mb, -12, 12, -12, 12, 0, 66, 3.0, 3.3, 11, C["tower"])
    b2(mb, -5, 5, -5, 5, 66, 69, C["tower2"], top=C["roof"], skip=("-z",))
    cyl(mb, 6, 6, 66, 68.5, 1.6, 1.6, 8, C["wood"], top=C["steel_d"], bottom=False)
    cyl(mb, -2, 1, 69, 70, 0.15, 0.08, 6, C["steel_l"], bottom=False)


def tower_b(mb):
    tower_block(mb, -9, 9, -15, 15, 0, 28, 3.0, 3.5, 23, C["tower3"], lit_p=0.55)
    tower_block(mb, -7, 7, -10, 10, 28, 44, 3.0, 3.2, 29, C["tower2"], lit_p=0.4)
    b2(mb, -3, 3, -3, 3, 44, 46, C["roof"], skip=("-z",))
    for (x, y) in ((-6, 12), (6, -12)):
        b2(mb, x - 1.2, x + 1.2, y - 1.2, y + 1.2, 28, 29.4, C["steel_d"], skip=("-z",))


PARTS = [
    ("BombMetroWall", wall, (1.16, 10, 4)),
    ("BombMetroPlatform", platform, (4.17, 10, 3.1)),
    ("BombMetroTrack", track, (5, 10, 0.3)),
    ("BombMetroCrossing", crossing, (8, 10, 0.45)),
    ("BombMetroStair", stair, (6, 14.02, 4.77)),
    ("BombMetroEscalator", escalator, (1.8, 14, 4.685)),
    ("BombMetroKiosk", kiosk, (3, 3, 3)),
    ("BombMetroGirder", girder, (1.2, 144, 4.96)),
    ("BombMetroColumn", column, (1.2, 1.24, 12)),
    ("BombMetroBoard", board, (6, 0.412, 1.5)),
    ("BombMetroTrain", train_blue, (3, 40, 4)),
    ("BombMetroTrainRed", train_red, (3, 40, 4)),
    ("BombMetroPortal", portal, (6.55, 10, 7.1)),
    ("BombMetroSignal", signal, (1.41, 0.5, 3.6)),
    ("BombMetroGateArm", gate_arm, (0.3, 7.5, 0.4)),
    ("BombMetroRailing", railing, (0.3, 5, 1.2)),
    ("BombMetroPigeon", pigeon, (0.17, 0.425, 0.291)),
    ("BombMetroBench", bench, (0.67, 3, 0.9)),
    ("BombMetroTicketHall", ticket_hall, (8, 8, 5.5)),
    ("BombMetroAd", ad, (6, 0.3, 3)),
    ("BombMetroTowerA", tower_a, (24, 24, 70)),
    ("BombMetroTowerB", tower_b, (18, 30, 46)),
]
TRI_MAX = {"BombMetroTowerA": 9000, "BombMetroTowerB": 9000, "BombMetroTrain": 6000, "BombMetroTrainRed": 6000,
           "BombMetroBoard": 3500, "BombMetroWall": 2500, "BombMetroPigeon": 600, "BombMetroGirder": 2500}
OUT_BLEND = os.path.join(F.BASE, "ArtSource", "Maps", "BombMetro.blend")
OUT_REPORT = os.path.join(HERE, "bomb_metro_report.json")
CAM = {"BombMetroGirder": (1.0, 0.25, 0.35), "BombMetroTrain": (1.0, -0.6, 0.45), "BombMetroTrainRed": (1.0, 0.6, 0.45),
       "BombMetroPortal": (1.0, 0.5, 0.35), "BombMetroBoard": (0.3, 1.0, 0.2), "BombMetroAd": (0.3, 1.0, 0.25),
       "BombMetroWall": (1.0, 0.5, 0.35), "BombMetroPlatform": (1.0, 0.6, 0.6), "BombMetroKiosk": (0.7, 1.0, 0.6),
       "BombMetroColumn": (1.0, 0.8, 0.4), "BombMetroStair": (1.0, -0.9, 0.7), "BombMetroEscalator": (1.0, -0.8, 0.6)}


def render(objs, size):
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = 10
    try:
        sc.cycles.use_denoising = False
    except Exception:
        pass
    sc.render.resolution_x = size
    sc.render.resolution_y = size
    sc.render.image_settings.file_format = "PNG"
    sc.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("MetroWorld")
    w.use_nodes = True
    bg = w.node_tree.nodes["Background"]
    bg.inputs[0].default_value = (0.66, 0.72, 0.78, 1.0)
    bg.inputs[1].default_value = 0.6
    sc.world = w
    gm = bpy.data.meshes.new("Ground")
    gm.from_pydata([(-400, -400, 0), (400, -400, 0), (400, 400, 0), (-400, 400, 0)], [], [(0, 1, 2, 3)])
    g = bpy.data.objects.new("Ground", gm)
    sc.collection.objects.link(g)
    g.location = (0, 0, -0.005)
    ld = bpy.data.lights.new("Sun", "SUN")
    ld.energy = 3.4
    sun = bpy.data.objects.new("Sun", ld)
    sc.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(-32), 0, math.radians(28))
    cd = bpy.data.cameras.new("Cam")
    cd.type = "ORTHO"
    cd.clip_end = 3000
    cam = bpy.data.objects.new("Cam", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam
    from mathutils import Vector
    for key, ob, dims, raw, rc in objs:
        ob.hide_render = True
    out = os.path.join(F.BASE, "ArtSource", "Renders")
    os.makedirs(out, exist_ok=True)
    for key, ob, dims, raw, rc in objs:
        loc = ob.location.copy()
        ob.hide_render = False
        ob.location = (0, 0, dims[2] / 2)
        diag = math.sqrt(dims[0] ** 2 + dims[1] ** 2 + dims[2] ** 2)
        ctr = Vector((0, 0, dims[2] / 2))
        d = Vector(CAM.get(key, (0.8, 1.0, 0.75))).normalized()
        cam.location = ctr + d * diag * 2.0
        cam.rotation_euler = (ctr - cam.location).to_track_quat("-Z", "Y").to_euler()
        cd.ortho_scale = diag * (0.75 if key in ("BombMetroGirder", "BombMetroTrain", "BombMetroTrainRed") else 1.05)
        sc.render.filepath = os.path.join(out, "bomb_" + key + ".png")
        bpy.ops.render.render(write_still=True)
        ob.hide_render = True
        ob.location = loc


def main():
    only = [k for k in os.environ.get("METRO_ONLY", "").split(",") if k]
    A.new_scene()
    objs = []
    for key, fn, dims in PARTS:
        if only and key not in only:
            continue
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
        raw, rc = F.fit(ob, dims)
        objs.append((key, ob, dims, raw, rc))
        print("BUILT", key, [round(v, 3) for v in raw])
    x = 0.0
    for key, ob, dims, raw, rc in objs:
        x += dims[0] / 2
        ob.location = (x, 0, dims[2] / 2)
        x += dims[0] / 2 + 8
    if not only:
        os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
        A.finish(OUT_BLEND)
    F.export_all(objs)
    rep = []
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        rep.append({"key": key, "target": list(dims), "raw": [round(v, 3) for v in raw],
                    "raw_dev_pct": [round((raw[i] / dims[i] - 1) * 100, 2) for i in range(3)],
                    "tris": tris, "tris_ok": tris <= TRI_MAX.get(key, 3000), "uv_in_cells": uv_ok})
    if not only:
        with open(OUT_REPORT, "w", encoding="utf-8") as f:
            json.dump({"count": len(objs), "parts": rep}, f, indent=1)
    for e in rep:
        print("PART", e["key"], e["raw"], e["raw_dev_pct"], e["tris"], e["tris_ok"], e["uv_in_cells"])
    if os.environ.get("METRO_RENDERS") == "1":
        render(objs, int(os.environ.get("METRO_SIZE", "384")))
        print("RENDERS_DONE")


if __name__ == "__main__":
    main()
