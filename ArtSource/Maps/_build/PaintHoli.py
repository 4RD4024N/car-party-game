# -*- coding: utf-8 -*-
# PaintHoli.py - BOYA SAVASI: Holi Festivali (kod arenasi parcalari, FBX)
# Calistir: blender -b --factory-startup --python ArtSource/Maps/_build/PaintHoli.py
# Cikti:
#   Assets/_Game/Art/Resources/Party/PaintHoli*.fbx
#   ArtSource/Maps/PaintHoli.blend
#   ArtSource/Maps/_build/paint_holi_report.json
# Yardimcilar ve palet ArtSource/Party/_build/build_bomb_factory.py'den: renkler sehir paletinin en yakin hucresine oturur.
# Olculer (X, Y, Z) = Unity'de kutunun (x, z, y) boyutu; parca kutusuna birebir oturtulur (F.fit).
# On yuz Blender +Y = Unity +Z (ArenaKit.Dress yarim tur cevirir).
# Kurallar: ayni duzlemde ust uste binen yuz yok (yuzeye konan seyler en az 1 cm onde, alttaki yuz yok, duvar uclari kapaksiz).
import bpy, math, os, sys, json

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.abspath(os.path.join(HERE, "..", "..", "Party", "_build")))
import build_bomb_factory as F  # noqa: E402

A = F.A
b2, cyl, pprism, revolve, beam = F.b2, F.cyl, F.pprism, F.revolve, F.beam

OUT_BLEND = os.path.join(F.BASE, "ArtSource", "Maps", "PaintHoli.blend")
OUT_REPORT = os.path.join(HERE, "paint_holi_report.json")

C = {
    # stone and plaster
    "stone": "#D8D1BE", "stone2": "#BDB5A2", "stone3": "#A89F8C", "stone_d": "#8A8270", "sand": "#E6D3A8", "cream": "#F0E6D0",
    "cream2": "#F4ECD8", "terra": "#C46A45", "terra_d": "#9C4F32", "blue": "#4F7FB0", "blue_d": "#2F4468", "indigo": "#3D5485",
    # festival colours
    "red": "#C8403A", "red_d": "#963028", "pink": "#D64C6B", "magenta": "#F2268C", "orange": "#F28C26", "marigold": "#FF731A",
    "yellow": "#FAD940", "gold": "#F5CC1A", "gold_d": "#B58A20", "teal": "#4AA58E", "sky": "#3380BF", "violet": "#7A4FC9",
    "lilac": "#9A7FD6", "green": "#3E8A48", "leaf": "#4F8F45",
    # wood, cloth, leather, dark
    "wood": "#6E4330", "wood_d": "#45331F", "wood_l": "#B07A45", "hide": "#E2CFA3", "hide_d": "#C8B88C", "rope": "#D8C68A",
    "dark": "#2A2A2E", "pane": "#26262E", "white": "#F2F2ED", "iron": "#3A3C41",
}


def rf_y(mb, y, s, x0, x1, z0, z1, col):
    mb.face([(x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1)], col, hint=(0, s, 0))


def ellip(mb, c, r, nlat, nlon, col, rot=0.0):
    pts = []
    for i in range(nlat + 1):
        th = math.pi * i / nlat
        row = []
        for k in range(nlon):
            ph = rot + 2 * math.pi * k / nlon
            row.append((c[0] + r[0] * math.sin(th) * math.cos(ph), c[1] + r[1] * math.sin(th) * math.sin(ph), c[2] + r[2] * math.cos(th)))
        pts.append(row)
    for i in range(nlat):
        for k in range(nlon):
            k2 = (k + 1) % nlon
            q = [pts[i][k], pts[i][k2], pts[i + 1][k2], pts[i + 1][k]]
            if i == 0:
                mb.face([q[0], q[3], q[2]], col, away=c)
            elif i == nlat - 1:
                mb.face([q[0], q[1], q[2]], col, away=c)
            else:
                mb.face(q, col, away=c)


def flower(mb, x, y, z, r, col, rot=0.0):
    """A marigold head: a small squat ball."""
    ellip(mb, (x, y, z), (r, r, r * 0.85), 3, 5, col, rot)


def loft_x(mb, rings, cy, cz, n, cols, cap0=None, cap1=None):
    """A body of revolution round the X axis: rings (x, r); cols[i] colours the segment from ring i to i + 1."""
    def ring(x, r):
        return [(x, cy + r * math.cos(2 * math.pi * i / n), cz + r * math.sin(2 * math.pi * i / n)) for i in range(n)]
    for s in range(len(rings) - 1):
        a, b = ring(*rings[s]), ring(*rings[s + 1])
        xm = (rings[s][0] + rings[s + 1][0]) / 2
        for i in range(n):
            j = (i + 1) % n
            mb.face([a[i], a[j], b[j], b[i]], cols[s], away=(xm, cy, cz))
    if cap0:
        mb.face(ring(*rings[0]), cap0, hint=(-1, 0, 0))
    if cap1:
        mb.face(ring(*rings[-1]), cap1, hint=(1, 0, 0))


def arch_panel(mb, y, s, xc, w, z0, zs, zt, col):
    """A pointed-arch panel in the plane y, facing sign s (convex)."""
    h = w / 2
    mb.face([(xc - h, y, z0), (xc + h, y, z0), (xc + h, y, zs), (xc + h * 0.55, y, zs + (zt - zs) * 0.62), (xc, y, zt),
             (xc - h * 0.55, y, zs + (zt - zs) * 0.62), (xc - h, y, zs)], col, hint=(0, s, 0))


# ------------------------------------------------------------------ the temple gate
def gate(mb):
    """A gopuram: 32 wide, 9 deep, 30 high. Two great piers and closed doors under a stepped, painted tower, its front +Y."""
    bands = [C["red"], C["yellow"], C["sky"], C["pink"], C["teal"], C["violet"]]
    statues = [C["sky"], C["pink"], C["gold"], C["red"], C["teal"], C["marigold"]]
    # plinth, steps to the doors
    b2(mb, -16, 16, -4.5, 4.5, 0, 0.6, C["stone_d"], top=C["stone3"], skip=("-z",))
    # the piers
    for s in (-1, 1):
        x0, x1 = sorted((s * 4.8, s * 15.4))
        b2(mb, x0, x1, -4, 4, 0.6, 12, C["stone"], skip=("-z", "+z"))
        # pilasters and a painted niche in each bay, both faces
        for f in (1, -1):
            yf = f * 4
            for k in range(5):
                x = s * (5.2 + k * 2.42)
                b2(mb, x - 0.2, x + 0.2, min(yf, yf + f * 0.25), max(yf, yf + f * 0.25), 0.6, 11.6, C["stone2"], skip=("-z", "+z", "-y" if f > 0 else "+y"))
            for k in range(4):
                xc = s * (6.41 + k * 2.42)
                arch_panel(mb, yf + f * 0.02, f, xc, 1.5, 2.2, 6.2, 8.2, bands[k % len(bands)])
                # a guardian in the niche
                cyl(mb, xc, yf + f * 0.34, 2.2, 5.2, 0.42, 0.3, 6, statues[(k + 2) % len(statues)], bottom=False)
                ellip(mb, (xc, yf + f * 0.34, 5.6), (0.34, 0.34, 0.4), 3, 5, C["gold"])
        # the band over the bays
        b2(mb, x0 - (0.06 if s < 0 else 0), x1 + (0.06 if s > 0 else 0), -4.3, 4.3, 11.0, 11.4, C["gold_d"], skip=("-x", ) if s > 0 else ("+x", ))
    # the doors, set back, studded
    b2(mb, -4.8, 4.8, -0.25, 0.25, 0.6, 9.5, C["wood"], skip=("-z", "+z", "+x", "-x"))
    for f in (1, -1):
        yf = f * 0.25
        b2(mb, -0.08, 0.08, min(yf, yf + f * 0.06), max(yf, yf + f * 0.06), 0.6, 9.5, C["wood_d"], skip=("-z", "+z", "-y" if f > 0 else "+y"))
        for sx in (-1, 1):
            for row in range(5):
                for col in range(4):
                    x = sx * (0.8 + col * 1.0)
                    z = 1.6 + row * 1.6
                    b2(mb, x - 0.1, x + 0.1, min(yf, yf + f * 0.08), max(yf, yf + f * 0.08), z - 0.1, z + 0.1, C["gold_d"], skip=("-y" if f > 0 else "+y", ))
    # the stepped arch over them, the lintel
    for sx in (-1, 1):
        for k in range(3):
            xa, xb = sorted((sx * 4.8, sx * (4.8 - (3 - k) * 0.85)))
            b2(mb, xa, xb, -3.9, 3.9, 9.0 + k * 0.5, 9.5 + k * 0.5, C["stone2"], skip=("+x", ) if sx < 0 else ("-x", ))
    b2(mb, -4.8, 4.8, -3.9, 3.9, 10.5, 12, C["stone2"], skip=("-x", "+x", "+z"))
    # the marigold swag across the doorway
    for k in range(17):
        t = k / 16
        x = -4.6 + 9.2 * t
        z = 9.0 - 1.5 * (1 - (2 * t - 1) ** 2)
        flower(mb, x, 4.12, z, 0.26, C["marigold"] if k % 2 else C["yellow"], k * 0.4)
    # oil lamps either side of the doors
    for s in (-1, 1):
        x = s * 4.45
        revolve(mb, [(0.0, 0.6), (0.18, 0.6), (0.1, 1.4), (0.3, 1.8), (0.0, 1.85)], 6, [C["gold_d"]] * 4, cx=x, cy=2.2)
        cyl(mb, x, 2.2, 1.85, 2.5, 0.16, 0.0, 5, C["marigold"], bottom=False)

    # the tower: six tiers, each a colour, its cornice, its row of figures
    z = 12.0
    for i in range(6):
        w = 15.6 - 1.5 * i
        d = 4.0 - 0.3 * i
        h = 1.97
        b2(mb, -w, w, -d, d, z, z + h, bands[i], skip=("-z", "+z"))
        b2(mb, -w - 0.35, w + 0.35, -d - 0.35, d + 0.35, z + h, z + h + 0.28, C["cream"] if i % 2 else C["gold"], skip=("-z",) if i == 0 else ())
        n = int(round(w * 2 / 2.6))
        for k in range(n + 1):
            x = -w + 0.2 + (2 * w - 0.4) * k / n
            for f in (1, -1):
                yf = f * d
                b2(mb, x - 0.16, x + 0.16, min(yf, yf + f * 0.2), max(yf, yf + f * 0.2), z, z + h, C["cream2"], skip=("-z", "+z", "-y" if f > 0 else "+y"))
            if k < n:
                xc = x + (2 * w - 0.4) / n / 2
                cyl(mb, xc, d + 0.26, z + 0.1, z + 1.1, 0.34, 0.22, 6, statues[(k + i) % len(statues)], bottom=False)
                ellip(mb, (xc, d + 0.26, z + 1.36), (0.24, 0.24, 0.28), 3, 5, C["gold"])
        for s in (-1, 1):
            b2(mb, s * w - 0.0 if s > 0 else s * w - 0.2, s * w + 0.2 if s > 0 else s * w, -0.7, 0.7, z + 0.2, z + h - 0.2, C["cream2"], skip=("-x",) if s > 0 else ("+x",))
        z += h + 0.28
    # the barrel-vaulted crown
    z0 = z  # 25.5
    hw = 2.2
    arc = [(hw * math.cos(math.pi * k / 6), z0 + 2.5 * math.sin(math.pi * k / 6)) for k in range(7)]
    xe = 7.2
    for k in range(6):
        y0, zz0 = arc[k]
        y1, zz1 = arc[k + 1]
        mb.face([(-xe, y0, zz0), (xe, y0, zz0), (xe, y1, zz1), (-xe, y1, zz1)], C["teal"] if k % 2 else C["sky"], away=(0, 0, z0))
    for s in (-1, 1):
        mb.face([(s * xe, y_, z_) for y_, z_ in arc], C["gold"], hint=(s, 0, 0))
    # five gilded finials along the ridge
    ztop = z0 + 2.5
    for k in range(5):
        x = -6 + k * 3
        revolve(mb, [(0.0, ztop - 0.06), (0.4, ztop - 0.06), (0.52, ztop + 0.35), (0.22, ztop + 0.8), (0.3, ztop + 1.05), (0.1, ztop + 1.5), (0.0, 30.0)], 8,
                [C["gold"]] * 6, cx=x)


# ------------------------------------------------------------------ the stalls
def stall(mb, wall, stripe_a, stripe_b, cloth, heaps):
    """A powder seller's stall, 12 x 8, 6.5 high; the front (+Y) open over its counter, a striped awning over it all."""
    b2(mb, -6, 6, -4, 4, 0, 0.25, C["stone3"], top=C["sand"], skip=("-z",))
    # back and side walls, painted
    b2(mb, -5.8, 5.8, -3.8, -3.45, 0.25, 4.9, wall, skip=("-z",))
    for s in (-1, 1):
        x0, x1 = sorted((s * 5.8, s * 5.45))
        b2(mb, x0, x1, -3.45, 1.0, 0.25, 4.5, wall, skip=("-z", "-y"))
    # the posts
    for s in (-1, 1):
        for y in (1.6, 3.55):
            b2(mb, s * 5.6 - 0.14, s * 5.6 + 0.14, y - 0.14, y + 0.14, 0.25, 4.15 if y > 2 else 4.5, C["wood"], skip=("-z", "+z"))
    # the counter, a cloth across its front
    b2(mb, -5.2, 5.2, 2.05, 3.3, 0.25, 1.2, C["wood_d"], skip=("-z",))
    b2(mb, -5.3, 5.3, 2.0, 3.38, 1.2, 1.3, C["wood_l"])
    rf_y(mb, 3.34, 1, -5.1, 5.1, 0.3, 1.14, cloth)
    for k in range(5):
        x = -4.0 + k * 2
        mb.face([(x - 0.5, 3.36, 0.72), (x, 3.36, 0.34), (x + 0.5, 3.36, 0.72), (x, 3.36, 1.1)], C["yellow"], hint=(0, 1, 0))
    # the heaps of powder in brass trays on it
    for k, col in enumerate(heaps):
        x = -4.2 + k * 2.1
        cyl(mb, x, 2.68, 1.3, 1.42, 0.82, 0.92, 8, C["gold_d"], top=C["gold_d"], bottom=False)
        cyl(mb, x, 2.68, 1.42, 2.25, 0.8, 0.0, 8, col, bottom=False)
    # shelves at the back with jars and sacks
    b2(mb, -5.2, 5.2, -3.45, -2.75, 2.2, 2.34, C["wood_l"], skip=("-y",))
    for k in range(6):
        x = -4.5 + k * 1.8
        col = heaps[k % len(heaps)]
        revolve(mb, [(0.0, 2.34), (0.28, 2.34), (0.36, 2.75), (0.2, 3.1), (0.0, 3.14)], 6, [col, col, C["cream"], C["cream"]], cx=x, cy=-3.08)
    for k in range(4):
        x = -3.9 + k * 2.6
        col = heaps[(k + 2) % len(heaps)]
        ellip(mb, (x, -2.9, 0.75), (0.75, 0.55, 0.5), 3, 6, C["hide"])
        cyl(mb, x, -2.9, 1.1, 1.3, 0.5, 0.0, 6, col, bottom=False)
    # the striped awning: back low wall top to the front valance, a sheet both sides
    n = 8
    ya, za, yb, zb = -3.9, 5.5, 4.0, 4.15
    for k in range(n):
        x0 = -6 + 12 * k / n
        x1 = -6 + 12 * (k + 1) / n
        col = stripe_a if k % 2 else stripe_b
        mb.face([(x0, ya, za), (x1, ya, za), (x1, yb, zb), (x0, yb, zb)], col, hint=(0, 0.17, 1))
        mb.face([(x0, ya, za - 0.04), (x1, ya, za - 0.04), (x1, yb, zb - 0.04), (x0, yb, zb - 0.04)], F.shade(col, 0.8), hint=(0, -0.17, -1))
        # its scalloped valance, point down
        xm = (x0 + x1) / 2
        for f, off in ((1, 0.0), (-1, -0.01)):
            mb.face([(x0, yb + off, zb - 0.04), (x1, yb + off, zb - 0.04), (xm, yb + off, zb - 0.62)], col, hint=(0, f, 0))
    # the roof ridge beam, and a flag on a mast
    b2(mb, -5.9, 5.9, -3.8, -3.45, 4.9, 5.46, wall, skip=("-z",))
    b2(mb, -0.07, 0.07, -3.7, -3.56, 5.46, 6.5, C["wood_d"], skip=("-z",))
    for f, off in ((1, 0.0), (-1, -0.01)):
        mb.face([(0.07, -3.63 + off, 5.75), (1.25, -3.63 + off, 6.05), (0.07, -3.63 + off, 6.42)], stripe_a, hint=(0, f, 0))
    # marigolds along the valance
    for k in range(13):
        x = -5.75 + k * 11.5 / 12
        flower(mb, x, 3.86, 4.0 - 0.1 * (k % 2), 0.17, C["marigold"] if k % 2 else C["yellow"], k * 0.5)


def stall_a(mb):
    stall(mb, C["sky"], C["pink"], C["cream2"], C["red"], [C["magenta"], C["yellow"], C["sky"], C["green"], C["marigold"]])


def stall_b(mb):
    stall(mb, C["pink"], C["teal"], C["yellow"], C["violet"], [C["marigold"], C["violet"], C["magenta"], C["teal"], C["yellow"]])


# ------------------------------------------------------------------ garland across the street
def garland(mb):
    """A marigold rope with mango leaves and tassels, along Y (34 long), sagging; its ends at the top."""
    L = 17.0
    H = 3.2
    n = 31
    for k in range(n):
        t = k / (n - 1)
        y = -L + 2 * L * t
        z = H - 2.2 * (1 - (2 * t - 1) ** 2) if 0 < k < n - 1 else H
        col = C["marigold"] if k % 3 == 0 else C["orange"] if k % 3 == 1 else C["yellow"]
        flower(mb, 0.0, y, z, 0.27, col, k * 0.7)
        if k % 2 == 1:
            # a leaf pair, thin blades both ways
            for s in (-1, 1):
                mb.face([(0.0, y, z - 0.08), (s * 0.5, y - 0.12, z - 0.22), (s * 0.5, y + 0.12, z - 0.22)], C["leaf"], hint=(0, 0, 1))
                mb.face([(0.0, y, z - 0.1), (s * 0.5, y + 0.12, z - 0.24), (s * 0.5, y - 0.12, z - 0.24)], C["green"], hint=(0, 0, -1))
        if k % 5 == 2:
            # a tassel of three heads and a bell
            for j in range(3):
                flower(mb, 0.0, y, z - 0.45 - j * 0.36, 0.17, C["yellow"] if j % 2 else C["marigold"], j * 0.9)
            cyl(mb, 0.0, y, z - 1.5, z - 1.28, 0.13, 0.05, 5, C["gold"], bottom=True)


# ------------------------------------------------------------------ the great drum
def drum(mb):
    """A dhol on its stage: the barrel along X, its hides at both ends, rope lacing round it, on a painted stand."""
    b2(mb, -2.5, 2.5, -2.5, 2.5, 0, 0.3, C["red_d"], top=C["red"], skip=("-z",))
    b2(mb, -1.9, 1.9, -1.9, 1.9, 0.3, 0.42, C["gold_d"], top=C["gold"], skip=("-z",))
    cz = 2.95
    R = 1.85
    rings = [(-2.15, R * 0.86), (-2.0, R * 0.88), (-1.25, R * 0.97), (-0.5, R), (0.5, R), (1.25, R * 0.97), (2.0, R * 0.88), (2.15, R * 0.86)]
    cols = [C["iron"], C["pink"], C["gold"], C["sky"], C["gold"], C["pink"], C["iron"]]
    loft_x(mb, rings, 0.0, cz, 12, cols)
    # the hides: a skin set back in a raised rim
    for s in (-1, 1):
        ring = [(s * 2.15, R * 0.86), (s * 2.3, R * 0.9), (s * 2.3, R * 0.78), (s * 2.2, R * 0.76)]
        if s < 0:
            ring = list(reversed(ring))
        loft_x(mb, ring, 0.0, cz, 12, [C["wood_d"]] * 3)
        pts = [(s * 2.2, R * 0.76 * math.cos(2 * math.pi * i / 12), cz + R * 0.76 * math.sin(2 * math.pi * i / 12)) for i in range(12)]
        mb.face(pts, C["hide"], hint=(s, 0, 0))
        pts = [(s * 2.215, 0.72 * math.cos(2 * math.pi * i / 10), cz + 0.72 * math.sin(2 * math.pi * i / 10)) for i in range(10)]
        mb.face(pts, C["hide_d"], hint=(s, 0, 0))
    # the rope lacing, zigzag between the rims
    m = 12
    for i in range(m):
        a0 = 2 * math.pi * i / m
        a1 = 2 * math.pi * (i + 0.5) / m
        r0, r1 = R * 0.9, R * 1.01
        p0 = (-2.05, r0 * math.cos(a0), cz + r0 * math.sin(a0))
        p1 = (0.0, r1 * math.cos(a1), cz + r1 * math.sin(a1))
        p2 = (2.05, r0 * math.cos(a0), cz + r0 * math.sin(a0))
        beam(mb, p0, p1, 0.07, C["rope"])
        beam(mb, p1, p2, 0.07, C["rope"])
    # the cradle
    for s in (-1, 1):
        for x in (-1.1, 1.1):
            beam(mb, (x, s * 1.9, 0.42), (x, s * 1.1, 2.0), 0.28, C["wood_l"])
        b2(mb, -1.3, 1.3, s * 1.75 - 0.15, s * 1.75 + 0.15, 0.42, 0.72, C["wood"], skip=("-z",))
    # a beater resting across the stage, and a tuft on top so it reads from above
    beam(mb, (-1.5, 2.25, 0.5), (1.5, 2.25, 0.5), 0.16, C["wood_d"])
    ellip(mb, (1.6, 2.25, 0.5), (0.26, 0.26, 0.26), 3, 6, C["hide"])
    for k in range(9):
        a = k * 2 * math.pi / 9
        flower(mb, 0.55 * math.cos(a), 0.55 * math.sin(a), cz + R * 0.99, 0.2, C["marigold"] if k % 2 else C["yellow"], k)


# ------------------------------------------------------------------ the street's houses (backdrop)
def house(mb, wall, wall_d, trim, shutter, accent):
    """A haveli, 24 wide: its front +Y, a jharokha balcony in the middle, chhatri on the roof. No back, no floor."""
    yf = 1.5
    # the walls and roof
    b2(mb, -12, 12, -3.5, yf, 0, 15, wall, skip=("-z", "-y", "+z"))
    # plinth, belts, parapet
    b2(mb, -12, 12, yf - 0.4, yf + 0.3, 0, 0.8, wall_d, skip=("-z", "+x", "-x"))
    for z in (5.2, 10.4):
        b2(mb, -12, 12, yf - 0.4, yf + 0.22, z, z + 0.35, trim, skip=("+x", "-x"))
    b2(mb, -12, 12, -3.5, yf + 0.3, 14.6, 15.2, trim, skip=("-y", "+x", "-x"))
    for k in range(13):
        x = -11.6 + k * 23.2 / 12
        b2(mb, x - 0.32, x + 0.32, yf - 0.1, yf + 0.2, 15.2, 16.0, trim, skip=("-z",))
    # ground floor: three pointed arches, the shop shutters in them
    for x in (-8, 0, 8):
        b2(mb, x - 2.1, x + 2.1, yf, yf + 0.14, 0.8, 4.7, trim, skip=("-z", "-y"))
        arch_panel(mb, yf + 0.16, 1, x, 3.2, 0.8, 3.1, 4.5, shutter)
        for k in range(3):
            rf_y(mb, yf + 0.18, 1, x - 1.5, x + 1.5, 1.05 + k * 0.72, 1.17 + k * 0.72, F.shade(shutter, 0.75))
    # upper floors: arched windows with frames and shutters; the middle bays on the first floor go to the balcony
    for fl, zb in enumerate((6.1, 11.2)):
        for k in range(5):
            x = -9.6 + k * 4.8
            if fl == 0 and k == 2:
                continue
            arch_panel(mb, yf + 0.02, 1, x, 1.5, zb, zb + 1.6, zb + 2.6, C["pane"])
            b2(mb, x - 0.95, x + 0.95, yf, yf + 0.12, zb - 0.22, zb, trim, skip=("-y",))
            for s in (-1, 1):
                x0, x1 = sorted((x + s * 0.8, x + s * 1.35))
                rf_y(mb, yf + 0.05, 1, x0, x1, zb, zb + 2.1, shutter)
                b2(mb, x + s * 0.8 - 0.05, x + s * 0.8 + 0.05, yf, yf + 0.1, zb, zb + 2.3, trim, skip=("-y", "-z"))
            # a flower box
            b2(mb, x - 0.85, x + 0.85, yf + 0.12, yf + 0.5, zb - 0.22, zb + 0.08, accent, skip=("-y",))
            for j in range(4):
                flower(mb, x - 0.6 + j * 0.4, yf + 0.32, zb + 0.2, 0.17, C["marigold"] if j % 2 else C["yellow"], j)
    # the jharokha: a bay on brackets, three arches, a railing, a little dome (out to the front of the bounds)
    x0, x1 = -3.4, 3.4
    yb = 3.3
    b2(mb, x0, x1, yf, yb, 6.2, 6.5, trim, skip=("-y",))
    for s in (-1, 1):
        for x in (s * 1.2, s * 2.9):
            beam(mb, (x, yf + 0.05, 5.6), (x, yb - 0.5, 6.18), 0.26, wall_d)
    # corner posts and arch heads of the bay
    xs = [x0 + 0.12, -1.13, 1.13, x1 - 0.12]
    for x in xs:
        b2(mb, x - 0.12, x + 0.12, yb - 0.3, yb - 0.06, 6.5, 8.9, trim, skip=("-z", "+z"))
    for s in (-1, 1):
        b2(mb, (x1 - 0.12) * s - 0.12, (x1 - 0.12) * s + 0.12, yf, yf + 0.24, 6.5, 8.9, trim, skip=("-z", "+z", "-y"))
    rf_y(mb, yf + 0.03, 1, x0, x1, 6.5, 8.9, C["pane"])
    b2(mb, x0 + 0.03, x1 - 0.03, yb - 0.32, yb - 0.1, 7.1, 7.28, trim, skip=("-x", "+x"))
    for k in range(7):
        x = x0 + 0.5 + k * (x1 - x0 - 1.0) / 6
        if abs(abs(x) - 1.13) < 0.2:
            continue
        b2(mb, x - 0.05, x + 0.05, yb - 0.25, yb - 0.15, 6.5, 7.1, accent, skip=("-z", "+z"))
    b2(mb, x0 - 0.1, x1 + 0.1, yf, yb + 0.2, 8.9, 9.2, accent, skip=("-y",))
    # three small domes over the bay's roof
    for x, r in ((-2.2, 0.8), (0.0, 1.05), (2.2, 0.8)):
        revolve(mb, [(r, 9.2), (r * 1.0, 9.5), (r * 0.72, 10.0), (r * 0.3, 10.3), (0.0, 10.38)], 8, [C["cream2"]] * 4, cx=x, cy=(yf + yb) / 2)
    # the roof: a flat top under the parapet and a chhatri on it
    mb.face([(-11.9, -3.5, 15.21), (11.9, -3.5, 15.21), (11.9, 1.3, 15.21), (-11.9, 1.3, 15.21)], wall_d, hint=(0, 0, 1))
    for sx in (-1, 1):
        for sy in (-1, 1):
            b2(mb, sx * 2.2 - 0.14, sx * 2.2 + 0.14, -1.3 + sy * 1.5 - 0.14, -1.3 + sy * 1.5 + 0.14, 15.2, 16.5, trim, skip=("-z", "+z"))
    b2(mb, -2.7, 2.7, -3.4, 0.8, 16.5, 16.7, accent)
    revolve(mb, [(2.2, 16.7), (2.0, 17.1), (1.3, 17.55), (0.45, 17.82), (0.0, 18.0)], 8, [C["cream"]] * 4, cx=0.0, cy=-1.3)


def house_a(mb):
    house(mb, C["terra"], C["terra_d"], C["cream"], C["teal"], C["pink"])


def house_b(mb):
    house(mb, C["blue"], C["blue_d"], C["cream2"], C["orange"], C["gold"])


# ------------------------------------------------------------------ the low wall of the street
def rim(mb):
    """A low painted wall along Y, 12 long, no end caps (the pieces lie end to end): diamonds on both faces, pots of flowers."""
    b2(mb, -0.6, 0.6, -6, 6, 1.18, 1.4, C["cream"], skip=("+y", "-y"))
    b2(mb, -0.5, 0.5, -6, 6, 0.22, 1.18, C["terra"], skip=("+y", "-y", "+z", "-z"))
    b2(mb, -0.56, 0.56, -6, 6, 0, 0.22, C["stone3"], skip=("+y", "-y", "-z"))
    cols = [C["yellow"], C["sky"], C["pink"], C["teal"]]
    for s in (-1, 1):
        for k in range(4):
            y = -4.5 + k * 3
            x = s * 0.515
            mb.face([(x, y - 0.8, 0.7), (x, y, 0.3), (x, y + 0.8, 0.7), (x, y, 1.1)], cols[k], hint=(s, 0, 0))
    for y in (-3.0, 3.0):
        cyl(mb, 0.0, y, 1.4, 1.72, 0.2, 0.32, 8, C["terra_d"], top=C["wood_d"], bottom=False)
        for k in range(5):
            a = k * 2 * math.pi / 5
            flower(mb, 0.15 * math.cos(a), y + 0.15 * math.sin(a), 1.8, 0.15, C["marigold"] if k % 2 else C["yellow"], k)
        flower(mb, 0.0, y, 1.86, 0.14, C["orange"])


PARTS = [
    ("PaintHoliGate", gate, (32.0, 9.4, 30.0)),
    ("PaintHoliStall", stall_a, (12.0, 8.0, 6.5)),
    ("PaintHoliStallB", stall_b, (12.0, 8.0, 6.5)),
    ("PaintHoliGarland", garland, (1.0, 34.4, 3.9)),
    ("PaintHoliDrum", drum, (5.0, 5.0, 4.95)),
    ("PaintHoliHouse", house_a, (24.0, 7.0, 18.0)),
    ("PaintHoliHouseB", house_b, (24.0, 7.0, 18.0)),
    ("PaintHoliRim", rim, (1.2, 12.0, 1.98)),
]
TRI_MAX = {"PaintHoliGate": 7500, "PaintHoliStall": 1500, "PaintHoliStallB": 1500, "PaintHoliGarland": 1500, "PaintHoliDrum": 1500,
           "PaintHoliHouse": 2500, "PaintHoliHouseB": 2500, "PaintHoliRim": 500}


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
        rep.append({"key": key, "target": list(dims), "raw": [round(v, 3) for v in raw], "centre": [round(v, 3) for v in rc],
                    "raw_dev_pct": [round((raw[i] / dims[i] - 1) * 100, 2) for i in range(3)],
                    "tris": tris, "tris_ok": tris <= TRI_MAX.get(key, 3000), "uv_in_cells": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)
    for e in rep:
        print("PART", e["key"], e["raw"], e["raw_dev_pct"], e["tris"], e["tris_ok"], e["uv_in_cells"])


if __name__ == "__main__":
    main()
