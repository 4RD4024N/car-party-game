# PARK USTASI map 3: "Oto Galeri Fuari" (Map_Park_03, MapPlan 3.21.3) - a bright motor show hall: glossy white floor,
# five brand islands (carpet, a show car on a podium, four rotating turntable bays, a truss ring turning overhead),
# banners from the roof, two rows of plain bays by the long walls, stages with more show cars.
#
# Blender (x, y, z) = hall-local Unity (x, z, y); the builder (PrototypeBuilder.ParkExpo.cs) turns each model half round
# to undo the export's flip, and checks that against the hall's MK_EXPO_X marker. The numbers below are shared with it:
#   interior x +-58, y +-44, roof 18; floor top z = 0
#   islands (0,0) (+-34,+-22), tables at +-10,+-10 from the island's middle, r 3.5, top 3 cm above the floor
#   static bays: y = +-40.6, x = -8 .. 8 step 3.2 (3.2 x 6), heads towards the wall
#   wall columns: x = +-12, +-27, +-42 (long walls), y = +-12, +-26, +-40 (end walls): 1.2 wide, 0.7 deep
#   free pillars: r 0.9 at (+-17,0), (+-50,0)
#   long-wall stages: x 30..38 at y 41.2..44, both ends of both walls, 0.6 high; end-wall stages: y +-6, 2.8 deep, 0.8 high
#
# Run: blender -b --factory-startup --python ArtSource/Maps/_build/ParkExpo.py
# Out: Assets/_Game/Art/Arenas/ParkExpo*.fbx, ArtSource/Maps/ParkExpo.blend, ArtSource/Maps/_build/ParkExpo_report.json
import bpy, math, os, sys, json

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402
A = F.A

OUT_ART = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "ParkExpo.blend")
OUT_REPORT = os.path.join(HERE, "ParkExpo_report.json")

HX, HY, ROOF = 58.0, 44.0, 18.0
ISLANDS = [(0.0, 0.0), (-34.0, -22.0), (34.0, -22.0), (-34.0, 22.0), (34.0, 22.0)]
TABLE_OFF = 10.0
TABLE_R = 3.5

# Palette cells (models brief): smooth white steel floor, cloth carpets, painted steel trim, flat lamps.
WHITE, WHITE2, SILVER, SILVER2, STEEL, DARK, DARK2 = "#F2F2F7", "#E6E6EA", "#C9CDD2", "#B6BDC4", "#5A5F66", "#2A2A2E", "#2B2D33"
NAVY, LAMP, CYAN, AMBER, YELLOW, GLASS = "#172438", "#FFF2BF", "#22E6FF", "#FFA81F", "#F5CC1A", "#3B4F60"
PLANT, PLANT2, POT = "#3A7A3A", "#4F8F45", "#5A1618"
# The five brands, in the islands' order: (carpet, carpet edge, deep tone)
BRANDS = [
    ("#A82A22", "#D62828", "#7A2024"),
    ("#2A5FA8", "#3A66C8", "#1E2E52"),
    ("#F28C26", "#FAD940", "#C9661A"),
    ("#3E8A48", "#4AA58E", "#337342"),
    ("#5A4A7A", "#7A4FC9", "#40335A"),
]


def top_quad(mb, x0, x1, y0, y1, z, col):
    mb.face([(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)], col, hint=(0, 0, 1))


def polar(cx, cy, r, a):
    return (cx + r * math.cos(a), cy + r * math.sin(a))


def sector_top(mb, cx, cy, r0, r1, a0, a1, z, col):
    p0, p1 = polar(cx, cy, r1, a0), polar(cx, cy, r1, a1)
    if r0 <= 1e-6:
        mb.face([(cx, cy, z), (p0[0], p0[1], z), (p1[0], p1[1], z)], col, hint=(0, 0, 1))
        return
    q0, q1 = polar(cx, cy, r0, a0), polar(cx, cy, r0, a1)
    mb.face([(q0[0], q0[1], z), (p0[0], p0[1], z), (p1[0], p1[1], z), (q1[0], q1[1], z)], col, hint=(0, 0, 1))


def revolve_prof(mb, cx, cy, prof, cols, n, rot=0.0):
    """Outward-facing bands of a surface of revolution; prof = [(r, z), ...] bottom up, one colour for each band."""
    for k in range(len(prof) - 1):
        (r0, z0), (r1, z1) = prof[k], prof[k + 1]
        zm = (z0 + z1) / 2
        for i in range(n):
            a0, a1 = rot + 2 * math.pi * i / n, rot + 2 * math.pi * (i + 1) / n
            p0, p1 = polar(cx, cy, r0, a0), polar(cx, cy, r0, a1)
            q0, q1 = polar(cx, cy, r1, a0), polar(cx, cy, r1, a1)
            mb.face([(p0[0], p0[1], z0), (p1[0], p1[1], z0), (q1[0], q1[1], z1), (q0[0], q0[1], z1)], cols[k % len(cols)], away=(cx, cy, zm - (r0 + r1)))


def annulus_slope(mb, cx, cy, r0, z0, r1, z1, n, colfn):
    """A ring facing up from radius r0 at height z0 to radius r1 at z1."""
    for i in range(n):
        a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        p0, p1 = polar(cx, cy, r0, a0), polar(cx, cy, r0, a1)
        q0, q1 = polar(cx, cy, r1, a0), polar(cx, cy, r1, a1)
        mb.face([(p0[0], p0[1], z0), (p1[0], p1[1], z0), (q1[0], q1[1], z1), (q0[0], q0[1], z1)], colfn(i), hint=(0, 0, 1))


# ---- the brands' emblems: polygons in a (u, v) box about -1..1
def emblem_polys(index):
    if index == 0:  # three chevrons
        out = []
        for k in range(3):
            v = 0.75 - k * 0.72
            out.append([(-0.9, v - 0.45), (0.0, v + 0.1), (0.9, v - 0.45), (0.9, v - 0.05), (0.0, v + 0.5), (-0.9, v - 0.05)])
        return out
    if index == 1:  # a four-point star
        r, s = 1.0, 0.27
        return [[(0, r), (s, s), (r, 0), (s, -s), (0, -r), (-s, -s), (-r, 0), (-s, s)]]
    if index == 2:  # a bolt
        return [[(0.25, 1.0), (-0.6, -0.1), (-0.08, -0.1), (-0.3, -1.0), (0.6, 0.2), (0.08, 0.2), (0.55, 1.0)]]
    if index == 3:  # a diamond over a bar
        return [[(0, 1.0), (0.7, 0.2), (0, -0.6), (-0.7, 0.2)], [(-0.8, -1.0), (0.8, -1.0), (0.8, -0.75), (-0.8, -0.75)]]
    # a ring of segments round a dot
    out = [[(0.3 * math.cos(2 * math.pi * i / 8), 0.3 * math.sin(2 * math.pi * i / 8)) for i in range(8)]]
    for i in range(8):
        a0, a1 = 2 * math.pi * (i + 0.12) / 8, 2 * math.pi * (i + 0.88) / 8
        out.append([(0.62 * math.cos(a0), 0.62 * math.sin(a0)), (1.0 * math.cos(a0), 1.0 * math.sin(a0)),
                    (1.0 * math.cos(a1), 1.0 * math.sin(a1)), (0.62 * math.cos(a1), 0.62 * math.sin(a1))])
    return out


# ---- the parts ----
def turntable(mb):
    # z -0.15 (below the floor, hidden) .. +0.15 (the painted bay's top). Disc top at 0.143.
    n, top = 40, 0.143
    revolve_prof(mb, 0, 0, [(TABLE_R, -0.15), (TABLE_R, top)], [DARK2], n)
    for i in range(n):
        a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        sector_top(mb, 0, 0, 3.05, TABLE_R, a0, a1, top, YELLOW if i % 2 == 0 else DARK2)
        sector_top(mb, 0, 0, 2.95, 3.05, a0, a1, top, DARK)
        sector_top(mb, 0, 0, 0.0, 2.95, a0, a1, top, SILVER if (i // 5) % 2 == 0 else SILVER2)
    # The bay: side lines, head bar with a chevron, a tail bar, a centre mark. All raised over the disc.
    for s in (-1, 1):
        F.b2(mb, s * 1.6 - 0.06, s * 1.6 + 0.06, -3.03, 3.03, top, 0.15, WHITE, skip=("-z",))
    F.b2(mb, -1.54, 1.54, 2.72, 2.98, top, 0.15, WHITE, skip=("-z", "+x", "-x"))
    F.b2(mb, -1.54, 1.54, -2.98, -2.86, top, 0.15, WHITE, skip=("-z", "+x", "-x"))
    z = 0.147
    mb.face([(-0.7, 1.7, z), (0.0, 2.35, z), (0.7, 1.7, z), (0.7, 1.35, z), (0.0, 2.0, z), (-0.7, 1.35, z)], DARK, hint=(0, 0, 1))
    for i in range(16):
        a0, a1 = 2 * math.pi * i / 16, 2 * math.pi * (i + 1) / 16
        sector_top(mb, 0, 0, 0.42, 0.56, a0, a1, z, DARK)


def bay_lamp(mb):
    F.b2(mb, -1.3, 1.3, -0.12, 0.12, 0.0, 0.03, WHITE, skip=("-z",))


def stand(mb):
    n = 36
    revolve_prof(mb, 0, 0, [(3.6, 0.0), (3.6, 0.2), (3.46, 0.26), (3.46, 0.34), (3.3, 0.38), (3.3, 0.72), (3.16, 0.8)],
                 [WHITE, SILVER, CYAN, SILVER, DARK, SILVER], n)
    for i in range(n):
        a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        sector_top(mb, 0, 0, 2.7, 3.16, a0, a1, 0.8, WHITE2)
        sector_top(mb, 0, 0, 0.0, 2.7, a0, a1, 0.8, DARK if i % 2 == 0 else DARK2)


def banner(index):
    def build(mb):
        cloth, accent, deep = BRANDS[index]
        # Bottom bar, cloth, top bar, two cables with their hooks: 5 wide, 0.3 thick, 9 tall.
        F.b2(mb, -2.5, 2.5, -0.15, 0.15, 0.0, 0.14, DARK)
        F.b2(mb, -2.35, 2.35, -0.03, 0.03, 0.14, 7.86, cloth, skip=("+z", "-z"))
        F.b2(mb, -2.5, 2.5, -0.15, 0.15, 7.86, 8.0, DARK)
        for s in (-1, 1):
            F.b2(mb, s * 2.0 - 0.02, s * 2.0 + 0.02, -0.02, 0.02, 8.0, 8.92, STEEL, skip=("+z", "-z"))
            F.b2(mb, s * 2.0 - 0.1, s * 2.0 + 0.1, -0.07, 0.07, 8.92, 9.0, DARK)
        # The same on both faces: two accent bands and the emblem, standing off the cloth.
        for side in (-1, 1):
            y0 = side * 0.045
            hint = (0, side, 0)
            for z0, z1, c in ((0.7, 1.15, accent), (1.3, 1.5, deep), (6.5, 6.7, deep), (6.85, 7.3, accent)):
                mb.face([(-2.35, y0, z0), (2.35, y0, z0), (2.35, y0, z1), (-2.35, y0, z1)], c, hint=hint)
            y1 = side * 0.06
            for poly in emblem_polys(index):
                mb.face([(u * 1.7, y1, 4.0 + v * 1.7) for u, v in poly], WHITE, hint=hint)
    return build


def ring(mb):
    # A truss ring, 14 across, 7 tall with its hanger: three chords, webs, spot cans under it, the rod in the middle.
    n, R = 24, 6.88
    z0, z1, w = 0.3, 2.3, 0.24
    def P(r, i, z):
        a = 2 * math.pi * i / n
        return (r * math.cos(a), r * math.sin(a), z)
    for i in range(n):
        j = i + 1
        # Neighbouring segments differ a little in height and width, so their corners do not overlap in one plane.
        lift, wid = (0.0, w) if i % 2 == 0 else (0.016, w - 0.06)
        F.beam(mb, P(R, i, z0 + lift), P(R, j, z0 + lift), wid, SILVER)
        F.beam(mb, P(R, i, z1 + lift), P(R, j, z1 + lift), wid, SILVER)
        F.beam(mb, P(R - 1.1, i, z1 + lift), P(R - 1.1, j, z1 + lift), wid, SILVER2)
        F.beam(mb, P(R, i, z0), P(R, j, z1), 0.1, STEEL)
        F.beam(mb, P(R, i, z0), P(R - 1.1, i, z1), 0.085, STEEL)
    # Spot cans round the bottom chord, in amber and white.
    for i in range(0, n, 3):
        x, y, _ = P(R - 0.25, i + 0.5, 0)
        F.cyl(mb, x, y, 0.0, 0.4, 0.2, 0.15, 8, DARK, bottom=False)
        mb.face([(x + 0.2 * math.cos(2 * math.pi * k / 8), y + 0.2 * math.sin(2 * math.pi * k / 8), 0.0) for k in range(8)],
                LAMP if i % 2 == 0 else AMBER, hint=(0, 0, -1))
    # Spokes to the hub and the rod up to the roof.
    for i in range(0, n, 6):
        F.beam(mb, P(R - 1.1, i, z1), P(0.4, i, z1 + 0.5), 0.16, STEEL)
    F.cyl(mb, 0, 0, z1 + 0.1, z1 + 0.9, 0.5, 0.42, 10, DARK)
    F.cyl(mb, 0, 0, z1 + 0.9, 7.0, 0.14, 0.14, 8, STEEL, bottom=False)


# ---- the hall ----
# Walls: side + along the wall u, distance d in from the face, height z.
def WP(side, u, d, z):
    if side == "E":
        return (HX - d, u, z)
    if side == "W":
        return (-HX + d, u, z)
    if side == "N":
        return (u, HY - d, z)
    return (u, -HY + d, z)


INWARD = {"E": (-1, 0, 0), "W": (1, 0, 0), "N": (0, -1, 0), "S": (0, 1, 0)}
LEN = {"E": HY, "W": HY, "N": HX, "S": HX}


def panel(mb, side, u0, u1, z0, z1, d, col):
    mb.face([WP(side, u0, d, z0), WP(side, u1, d, z0), WP(side, u1, d, z1), WP(side, u0, d, z1)], col, hint=INWARD[side])


def wall_block(mb, side, u0, u1, z0, z1, d, col, top=None, cap=True, under=True):
    """A box standing out from the wall by d: front, two ends, top (and underside when it does not reach the floor)."""
    panel(mb, side, u0, u1, z0, z1, d, col)
    for u, h in ((u0, -1), (u1, 1)):
        hint = (0, h, 0) if side in "EW" else (h, 0, 0)
        mb.face([WP(side, u, 0, z0), WP(side, u, d, z0), WP(side, u, d, z1), WP(side, u, 0, z1)], col, hint=hint)
    if cap:
        mb.face([WP(side, u0, 0, z1), WP(side, u1, 0, z1), WP(side, u1, d, z1), WP(side, u0, d, z1)], top or col, hint=(0, 0, 1))
    if under and z0 > 1e-4:
        mb.face([WP(side, u0, 0, z0), WP(side, u1, 0, z0), WP(side, u1, d, z0), WP(side, u0, d, z0)], col, hint=(0, 0, -1))


COLS = {"N": [-42, -27, -12, 12, 27, 42], "S": [-42, -27, -12, 12, 27, 42], "E": [-40, -26, -12, 12, 26, 40], "W": [-40, -26, -12, 12, 26, 40]}

# A blocky 5 x 7 font for the show's name on the end walls.
FONT = {
    "O": ["01110", "10001", "10001", "10001", "10001", "10001", "01110"],
    "T": ["11111", "00100", "00100", "00100", "00100", "00100", "00100"],
    "G": ["01110", "10001", "10000", "10111", "10001", "10001", "01110"],
    "A": ["01110", "10001", "10001", "11111", "10001", "10001", "10001"],
    "L": ["10000", "10000", "10000", "10000", "10000", "10000", "11111"],
    "E": ["11111", "10000", "10000", "11110", "10000", "10000", "11111"],
    "R": ["11110", "10001", "10001", "11110", "10100", "10010", "10001"],
    "F": ["11111", "10000", "10000", "11110", "10000", "10000", "10000"],
    "U": ["10001", "10001", "10001", "10001", "10001", "10001", "01110"],
    "I": ["01110", "00100", "00100", "00100", "00100", "00100", "01110"],
}


def wall_text(mb, side, text, centre_u, z0, px, d, col):
    # Read from inside: the text runs towards the viewer's right. Looking at +x the right hand is -y;
    # at -x it is +y; at +y it is +x; at -y it is -x.
    sign = {"E": -1, "W": 1, "N": 1, "S": -1}[side]
    width = 0
    for ch in text:
        width += 6 * px if ch != " " else 4 * px
    u = -width / 2
    for ch in text:
        if ch == " ":
            u += 4 * px
            continue
        rows = FONT[ch]
        for r, row in enumerate(rows):
            for c, bit in enumerate(row):
                if bit == "1":
                    a = centre_u + sign * (u + c * px)
                    b = centre_u + sign * (u + (c + 0.92) * px)
                    z1 = z0 + (7 - r) * px
                    panel(mb, side, min(a, b), max(a, b), z1 - 0.92 * px, z1, d, col)
        u += 6 * px


def floor_mesh(mb):
    s = 4.0
    nx, ny = int(2 * HX / s + 0.5), int(2 * HY / s + 0.5)
    for i in range(nx):
        for j in range(ny):
            x0, y0 = -HX + i * s, -HY + j * s
            top_quad(mb, x0, x0 + s, y0, y0 + s, 0.0, WHITE if (i + j) % 2 == 0 else WHITE2)


def shell_mesh(mb):
    for side in "EWNS":
        L = LEN[side]
        cols = sorted(COLS[side])
        cuts = [-L] + cols + [L]
        panel(mb, side, -L, L, 0.0, 1.2, 0.0, DARK2)     # skirt
        panel(mb, side, -L, L, 1.2, 1.4, 0.0, SILVER)
        panel(mb, side, -L, L, 1.4, 6.0, 0.0, WHITE2)    # show wall
        panel(mb, side, -L, L, 6.0, 14.0, 0.0, WHITE)    # upper wall
        panel(mb, side, -L, L, 14.0, ROOF, 0.0, NAVY)    # clerestory
        for u in cols:                                   # the columns
            wall_block(mb, side, u - 0.6, u + 0.6, 0.0, ROOF, 0.7, SILVER, cap=False)
        _ = cuts
    mb.face([(-HX, -HY, ROOF), (HX, -HY, ROOF), (HX, HY, ROOF), (-HX, HY, ROOF)], "#EAE6DC", hint=(0, 0, -1))
    # Roof trusses across the hall, every 14.5 m.
    x = -50.75
    while x < 51:
        z0, z1, w = 15.2, 17.6, 0.34
        F.beam(mb, (x, -HY, z0), (x, HY, z0), w, SILVER2)
        F.beam(mb, (x, -HY, z1), (x, HY, z1), w, SILVER2)
        y = -HY
        step = 8.0
        up = True
        while y < HY - 1e-3:
            F.beam(mb, (x, y, z0 if up else z1), (x, y + step, z1 if up else z0), 0.14 if up else 0.11, STEEL)
            y += step
            up = not up
        x += 14.5
    # Purlins along the hall, tying them together.
    for y in (-30.0, -10.0, 10.0, 30.0):
        F.beam(mb, (-HX, y, 17.1), (HX, y, 17.1), 0.2, STEEL)
    # The free pillars.
    for x, y in ((-17, 0), (17, 0), (-50, 0), (50, 0)):
        revolve_prof(mb, x, y, [(1.3, 0.0), (1.2, 0.6), (0.9, 0.9), (0.9, 5.2), (0.98, 5.3), (0.98, 6.2), (0.9, 6.3), (0.9, ROOF)],
                     [DARK, SILVER, WHITE, CYAN, CYAN, SILVER, WHITE], 16)


def trim_mesh(mb):
    # Carpets under each island, a brighter edge round them.
    for idx, (cx, cy) in enumerate(ISLANDS):
        cloth, accent, deep = BRANDS[idx]
        n = 8
        rot = 0.0
        z = 0.012
        outer, edge = 18.5, 17.9
        pts = [polar(cx, cy, edge, rot + 2 * math.pi * i / n) for i in range(n)]
        mb.face([(p[0], p[1], z) for p in pts], cloth, hint=(0, 0, 1))
        for i in range(n):
            a0, a1 = rot + 2 * math.pi * i / n, rot + 2 * math.pi * (i + 1) / n
            sector_top(mb, cx, cy, edge, outer, a0, a1, z, accent)
        # Collars round the four tables: a low bevelled ring.
        for sx in (-1, 1):
            for sy in (-1, 1):
                tx, ty = cx + sx * TABLE_OFF, cy + sy * TABLE_OFF
                annulus_slope(mb, tx, ty, 3.95, 0.016, 3.54, 0.03, 40, lambda i: DARK if i % 2 == 0 else STEEL)
                annulus_slope(mb, tx, ty, 4.3, 0.016, 3.95, 0.022, 40, lambda i: accent)

    # The plain bays by the long walls: lines at z 0.008, head bars at z 0.01. Each row: 6 bays, 7 lines.
    for s in (-1, 1):
        ym = s * 40.6
        for i in range(7):
            x = -9.6 + i * 3.2
            top_quad(mb, x - 0.06, x + 0.06, ym - 3.0, ym + 3.0, 0.008, DARK2)
        for i in range(6):
            x0 = -9.6 + i * 3.2 + 0.06
            x1 = x0 + 3.2 - 0.12
            h0, h1 = ym + s * 2.72, ym + s * 2.98
            top_quad(mb, x0, x1, min(h0, h1), max(h0, h1), 0.008, YELLOW)
            t0, t1 = ym - s * 2.98, ym - s * 2.86
            top_quad(mb, x0, x1, min(t0, t1), max(t0, t1), 0.008, DARK2)
    # Guide stripes down the hall's main aisle (under the carpets).
    for y in (-6.8, 6.8):
        top_quad(mb, -HX, HX, y - 0.12, y + 0.12, 0.005, CYAN)

    # Show wall: glass dealership panes between the columns, posters over them, a gallery, plants.
    for side in "EWNS":
        L = LEN[side]
        bounds = [-L] + sorted(COLS[side]) + [L]
        for k in range(len(bounds) - 1):
            a = bounds[k] + (0.0 if k == 0 else 0.6)
            b = bounds[k + 1] - (0.0 if k == len(bounds) - 2 else 0.6)
            if b - a < 3:
                continue
            brand = BRANDS[(k + ("EWNS".index(side))) % 5]
            # Panes in the show wall: glass with mullions (behind the bays and stages too, they are all low).
            panes = max(1, int((b - a) / 3.2))
            w = (b - a) / panes
            for p in range(panes):
                panel(mb, side, a + p * w + 0.08, a + (p + 1) * w - 0.08, 1.6, 5.7, 0.03, GLASS)
            # Poster over the gallery, with a brand's emblem.
            mid = (a + b) / 2
            hw = min(5.2, (b - a) / 2 - 0.5)
            panel(mb, side, mid - hw, mid + hw, 8.4, 13.4, 0.08, brand[0])
            panel(mb, side, mid - hw, mid + hw, 8.4, 8.9, 0.11, brand[1])
            for poly in emblem_polys((k + ("EWNS".index(side))) % 5):
                sign = -1 if side in "ES" else 1
                pts = [WP(side, mid + sign * u * 1.8, 0.13, 11.2 + v * 1.8) for u, v in poly]
                mb.face(pts, WHITE, hint=INWARD[side])
        # The gallery round the hall at 6 m: slab, fascia with a lamp line, rail. Stays clear of the columns' fronts (0.7).
        wall_block(mb, side, -L + 1.2, L - 1.2, 6.0, 6.5, 1.1, SILVER, top=WHITE2)
        for u in range(-int(L) + 3, int(L) - 2, 4):
            if any(abs(u - c) < 1.0 for c in COLS[side]):
                continue
            # A planter on the gallery rail, every few metres.
            if (u // 4) % 3 == 0:
                x = WP(side, u, 0.55, 0)
                F.b2(mb, x[0] - 0.3, x[0] + 0.3, x[1] - 0.3, x[1] + 0.3, 6.5, 7.0, POT, skip=("-z",))
                F.cyl(mb, x[0], x[1], 7.0, 7.45, 0.38, 0.5, 6, PLANT, top=PLANT2, bottom=False)
                F.cyl(mb, x[0], x[1], 7.45, 7.95, 0.5, 0.1, 6, PLANT2, bottom=False)
            else:
                a, b = WP(side, u - 0.03, 1.05, 6.5), WP(side, u - 0.03, 1.05, 7.4)
                F.beam(mb, a, b, 0.06, STEEL)
        a, b = WP(side, -L + 1.3, 1.05, 7.42), WP(side, L - 1.3, 1.05, 7.42)
        F.beam(mb, a, b, 0.08, SILVER)

    # Long-wall stages: 8 x 2.8 x 0.6 with a lit plinth and a poster on the wall behind (the show car stands on it).
    for s in (-1, 1):
        side = "N" if s > 0 else "S"
        for ux in (-34.0, 34.0):
            wall_block(mb, side, ux - 4.0, ux + 4.0, 0.0, 0.48, 2.8, DARK, cap=False)
            wall_block(mb, side, ux - 3.9, ux + 3.9, 0.48, 0.6, 2.7, CYAN, top=WHITE2, under=False)
    # End-wall stages: 12 x 2.8 x 0.8, a big backdrop with the show's name.
    for side in "EW":
        wall_block(mb, side, -6.0, 6.0, 0.0, 0.66, 2.8, DARK, cap=False)
        wall_block(mb, side, -5.9, 5.9, 0.66, 0.8, 2.7, AMBER, top=WHITE2, under=False)
        wall_block(mb, side, -11.2, 11.2, 6.6, 14.0, 0.3, NAVY)  # backdrop over the gallery (columns at +-12 stand clear)
        panel(mb, side, -11.0, 11.0, 7.0, 7.3, 0.33, AMBER)
        panel(mb, side, -11.0, 11.0, 13.3, 13.6, 0.33, AMBER)
        wall_text(mb, side, "OTO GALERI", 0.0, 10.55, 0.34, 0.36, WHITE)
        wall_text(mb, side, "FUARI", 0.0, 7.75, 0.34, 0.36, YELLOW)

    # Roller doors in the hall's far corners of the long walls (where the cars came in).
    for side in "NS":
        for u0 in (-56.0, 48.0):
            panel(mb, side, u0, u0 + 8.0, 1.5, 5.8, 0.05, STEEL)
            for k in range(8):
                panel(mb, side, u0 + 0.1, u0 + 7.9, 1.7 + k * 0.5, 1.8 + k * 0.5, 0.07, SILVER)

    # Hanging signs on the free pillars (over car height).
    for x, y in ((-17, 0), (17, 0)):
        F.b2(mb, x - 1.8, x + 1.8, y - 0.3, y + 0.3, 8.0, 10.6, NAVY)
        F.b2(mb, x - 1.84, x + 1.84, y - 0.34, y + 0.34, 8.15, 8.35, AMBER, top=AMBER)
        F.b2(mb, x - 1.84, x + 1.84, y - 0.34, y + 0.34, 10.25, 10.45, AMBER, top=AMBER)


def lights_mesh(mb):
    # Glowing roof panels (faces down), between the trusses; clerestory windows.
    tx = -50.75
    while tx < 37:
        x0, x1 = tx + 3.2, tx + 11.3
        for y in (-37.0, -23.0, -9.0, 5.0, 19.0, 33.0):
            mb.face([(x0, y, 17.8), (x1, y, 17.8), (x1, y + 4.0, 17.8), (x0, y + 4.0, 17.8)], LAMP, hint=(0, 0, -1))
        tx += 14.5
    for side in "EWNS":
        L = LEN[side]
        u = -L + 2
        while u + 3 < L - 1:
            panel(mb, side, u, u + 3.0, 14.8, 17.2, 0.06, LAMP)
            u += 4.5


PARTS = [
    ("ParkExpoTurntable", turntable, (7.0, 7.0, 0.3)),
    ("ParkExpoBayLamp", bay_lamp, (2.6, 0.24, 0.03)),
    ("ParkExpoStand", stand, (7.2, 7.2, 0.8)),
    ("ParkExpoBanner", banner(0), (5.0, 0.3, 9.0)),
    ("ParkExpoBannerBlue", banner(1), (5.0, 0.3, 9.0)),
    ("ParkExpoBannerAmber", banner(2), (5.0, 0.3, 9.0)),
    ("ParkExpoBannerGreen", banner(3), (5.0, 0.3, 9.0)),
    ("ParkExpoBannerViolet", banner(4), (5.0, 0.3, 9.0)),
    ("ParkExpoRing", ring, (14.0, 14.0, 7.0)),
]
TRI_MAX = {"ParkExpoTurntable": 800, "ParkExpoBayLamp": 40, "ParkExpoStand": 1500, "ParkExpoRing": 3000}


def export(path, obs):
    bpy.ops.object.select_all(action="DESELECT")
    for o in obs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = [o for o in obs if o.type == "MESH"][0]
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH", "EMPTY"}, apply_unit_scale=True,
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             use_mesh_modifiers=True, mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False, path_mode="AUTO")


def main():
    A.new_scene()
    os.makedirs(OUT_ART, exist_ok=True)
    rep = []
    # The hall: at its true place, one mesh per material, markers for the builder's check.
    hall = []
    for name, fn in (("DECO_ExpoFloor", floor_mesh), ("BLD_ExpoShell", shell_mesh), ("DECO_ExpoTrim", trim_mesh), ("DECO_ExpoLights", lights_mesh)):
        mb = A.MB()
        fn(mb)
        ob = mb.build(name)
        hall.append(ob)
        tris, uv_ok = F.check_mesh(ob)
        rep.append({"key": "ParkExpoHall/" + name, "tris": tris, "uv_in_cells": uv_ok})
    hall.append(A.mk("MK_EXPO_ORIGIN", (0, 0, 0)))
    hall.append(A.mk("MK_EXPO_X", (10, 0, 0)))
    export(os.path.join(OUT_ART, "ParkExpoHall.fbx"), hall)

    objs = []
    for key, fn, dims in PARTS:
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
        raw, rc = F.fit(ob, dims)
        objs.append((key, ob, dims, raw, rc))
    x = 80.0
    for key, ob, dims, raw, rc in objs:
        ob.location = (0, 0, 0)
        export(os.path.join(OUT_ART, key + ".fbx"), [ob])
        x += dims[0] / 2
        ob.location = (x, -80, dims[2] / 2)
        x += dims[0] / 2 + 8
        tris, uv_ok = F.check_mesh(ob)
        rep.append({"key": key, "target": list(dims), "raw": [round(v, 2) for v in raw], "tris": tris,
                    "tris_ok": tris <= TRI_MAX.get(key, 1500), "uv_in_cells": uv_ok})
    A.finish(OUT_BLEND)
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(rep), "parts": rep}, f, indent=1)
    print("REPORT_WRITTEN", OUT_REPORT)


if __name__ == "__main__":
    main()
