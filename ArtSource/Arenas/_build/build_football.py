
import sys, math, random
import bpy
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Arenas\_build")
import arena_lib as L
from arena_lib import MB, offset_path, arc, clip_poly, dedupe, wall_strip, mk, face_dir_deg

L.new_scene()
RED, BLUE = "d91f1f", "1f47b8"
HX, HY, R, NS, M = 26.0, 18.0, 8.0, 8, 5.0
WHITE, GR_L, GR_D, CONC, GRAY1, GRAY2 = "f2f2ed", "6ead4d", "579940", "9e9c94", "4d4d52", "8b8f93"

A = [(HX, M), (HX, HY - R)] + arc(HX - R, HY - R, R, 0, 90, NS)[1:] + [(0.0, HY)] + arc(-(HX - R), HY - R, R, 90, 180, NS) + [(-HX, M)]
B = [(-x, -y) for (x, y) in A]
outline = A + [(-HX, 4.5), (-HX, -4.5)] + B + [(HX, -4.5), (HX, 4.5)]

def team(x):
    return RED if x < 0 else BLUE

# ---- ROAD_pitch (13 stripes of 4 m)
mb = MB()
for k in range(13):
    xa = -HX + 4 * k
    p = clip_poly(clip_poly(outline, 0, xa, True), 0, xa + 4, False)
    if len(p) >= 3:
        mb.face([(x, y, 0.0) for x, y in p], GR_L if k % 2 == 0 else GR_D, hint=(0, 0, 1))
mb.build("ROAD_pitch")

# ---- goal floors
for nm, s, col in (("ROAD_goal_red", -1, "f0b8c0"), ("ROAD_goal_blue", 1, "a9c9e8")):
    mb = MB()
    x0, x1 = sorted((s * 26.0, s * 31.0))
    mb.face([(x0, -4.5, 0), (x1, -4.5, 0), (x1, 4.5, 0), (x0, 4.5, 0)], col, hint=(0, 0, 1))
    mb.build(nm)

# ---- base curve ramps (1 m, 45 deg)
mb = MB()
for P in (A, B):
    foot = offset_path(P, 1.0)
    for i in range(len(P) - 1):
        mx = (P[i][0] + P[i + 1][0]) / 2
        col = "a6402f" if mx < 0 else "4f7fb0"
        mb.face([(foot[i][0], foot[i][1], 0), (foot[i + 1][0], foot[i + 1][1], 0), (P[i + 1][0], P[i + 1][1], 1), (P[i][0], P[i][1], 1)], col, hint=(0, 0, 1))
mb.build("ROAD_wall_ramp")

# ---- lines
mb = MB()
def line_rect(x0, y0, x1, y1, w, z=0.01):
    dx, dy = x1 - x0, y1 - y0
    l = math.hypot(dx, dy)
    nx, ny = -dy / l * w / 2, dx / l * w / 2
    mb.face([(x0 + nx, y0 + ny, z), (x1 + nx, y1 + ny, z), (x1 - nx, y1 - ny, z), (x0 - nx, y0 - ny, z)], WHITE, hint=(0, 0, 1))
W = 0.15
line_rect(0, -17, 0, 17, W)
for i in range(48):
    a0, a1 = 2 * math.pi * i / 48, 2 * math.pi * (i + 1) / 48
    ri, ro = 4.5 - W / 2, 4.5 + W / 2
    mb.face([(ri * math.cos(a0), ri * math.sin(a0), 0.01), (ro * math.cos(a0), ro * math.sin(a0), 0.01),
             (ro * math.cos(a1), ro * math.sin(a1), 0.01), (ri * math.cos(a1), ri * math.sin(a1), 0.01)], WHITE, hint=(0, 0, 1))
mb.face([(0.35 * math.cos(2 * math.pi * i / 16), 0.35 * math.sin(2 * math.pi * i / 16), 0.01) for i in range(16)], WHITE, hint=(0, 0, 1))
for s in (-1, 1):
    line_rect(s * 10, -10 - W / 2, s * 10, 10 + W / 2, W)
    line_rect(s * 10, 10, s * 25, 10, W)
    line_rect(s * 10, -10, s * 25, -10, W)
    line_rect(s * 25.925, -4.5, s * 25.925, 4.5, W)
mb.build("DECO_lines")

# ---- walls
mb = MB()
ib = [(0, 1, lambda x, y: CONC), (1, 2, lambda x, y: team(x)), (2, 3, lambda x, y: WHITE)]
ob_ = [(0, 3, lambda x, y: GRAY2)]
for P in (A, B):
    wall_strip(mb, P, 1.0, ib, ob_, lambda x, y: WHITE, lambda x, y: GRAY2)
mb.build("SOLID_walls")

# ---- invisible collision
mb = MB()
cb = [(3, 15, lambda x, y: GRAY2)]
for P in (A, B):
    wall_strip(mb, P, 1.0, cb, cb, lambda x, y: GRAY2, lambda x, y: GRAY2)
wall_strip(mb, [(HX, -M), (HX, M)], 1.0, [(4.5, 15, lambda x, y: GRAY2)], [(4.5, 15, lambda x, y: GRAY2)], lambda x, y: GRAY2, lambda x, y: GRAY2)
wall_strip(mb, [(-HX, M), (-HX, -M)], 1.0, [(4.5, 15, lambda x, y: GRAY2)], [(4.5, 15, lambda x, y: GRAY2)], lambda x, y: GRAY2, lambda x, y: GRAY2)
mb.build("COL_high_walls")
mb = MB()
mb.box(-32, 32, -19.5, 19.5, 15, 16, GRAY2)
mb.build("COL_ceiling")

# ---- goals
def lattice(mb, O, U, lu, V, lv, nu, nv, w, N):
    O = tuple(O)
    def pt(u, v, off=0.0):
        return tuple(O[i] + U[i] * u + V[i] * v + N[i] * off for i in range(3))
    for j in range(nv + 1):
        v = min(max(lv * j / nv, w / 2), lv - w / 2)
        mb.face([pt(0, v - w / 2), pt(lu, v - w / 2), pt(lu, v + w / 2), pt(0, v + w / 2)], WHITE, hint=N)
    for i in range(nu + 1):
        u = min(max(lu * i / nu, w / 2), lu - w / 2)
        mb.face([pt(u - w / 2, 0, 0.01), pt(u + w / 2, 0, 0.01), pt(u + w / 2, lv, 0.01), pt(u - w / 2, lv, 0.01)], WHITE, hint=N)

for nm, s, col in (("red", -1, RED), ("blue", 1, BLUE)):
    # frame (posts + crossbar), sticking 0.5 m into the field
    mb = MB()
    fx0, fx1 = sorted((s * 25.5, s * 26.0))
    mb.box(fx0, fx1, 4.5, 5.0, 0, 5.0, col)
    mb.box(fx0, fx1, -5.0, -4.5, 0, 5.0, col)
    mb.box(fx0, fx1, -4.5, 4.5, 4.5, 5.0, col)
    mb.build("SOLID_goal_%s_frame" % nm)
    # box: back, two sides, roof
    mb = MB()
    bx0, bx1 = sorted((s * 31.0, s * 31.5))
    mb.box(bx0, bx1, -5.0, 5.0, 0, 5.0, col)
    sx0, sx1 = sorted((s * 26.0, s * 31.5))
    mb.box(sx0, sx1, 4.5, 5.0, 0, 5.0, col)
    mb.box(sx0, sx1, -5.0, -4.5, 0, 5.0, col)
    mb.box(sx0, sx1, -4.5, 4.5, 4.5, 5.0, col)
    mb.build("SOLID_goal_%s_box" % nm)
    # net
    mb = MB()
    lattice(mb, (s * 30.95, -4.5, 0), (0, 1, 0), 9.0, (0, 0, 1), 4.5, 12, 6, 0.08, (-s, 0, 0))
    lattice(mb, (s * 26.0, 4.45, 0), (s, 0, 0), 4.95, (0, 0, 1), 4.5, 8, 6, 0.08, (0, -1, 0))
    lattice(mb, (s * 26.0, -4.45, 0), (s, 0, 0), 4.95, (0, 0, 1), 4.5, 8, 6, 0.08, (0, 1, 0))
    lattice(mb, (s * 26.0, -4.5, 4.45), (s, 0, 0), 4.95, (0, 1, 0), 9.0, 8, 12, 0.08, (0, 0, -1))
    mb.build("DECO_net_%s" % nm)

# ---- stands + crowd
rnd = random.Random(7)
SHIRTS = ["d91f1f", "1f47b8", "f5cc1a", "1a8c40", "f2801a", "f2f2ed", "1f66d9", "d9ad33", "5a4a7a", "f0b8c0", "58a6b8"]
SKIN = ["f6c9a8", "c66a3d", "9a5a3c", "734d29"]
mbs, mbc = MB(), MB()
def person(x, y, z):
    sc, sk = rnd.choice(SHIRTS), rnd.choice(SKIN)
    mbc.box(x - 0.28, x + 0.28, y - 0.22, y + 0.22, z, z + 0.7, sc, bottom=False)
    mbc.box(x - 0.17, x + 0.17, y - 0.17, y + 0.17, z + 0.7, z + 1.05, sk, bottom=False)
for sy in (1, -1):
    for k in range(3):
        h = 1.4 * (k + 1)
        y0, y1 = sorted((sy * (21 + 2 * k), sy * (23 + 2 * k)))
        mbs.box(-34, 34, y0, y1, -0.02, h, GRAY1, top=CONC, bottom=False)
        x = -33.6
        while x <= 33.61:
            person(x, sy * (22 + 2 * k), h)
            x += 0.8
for sx in (1, -1):
    for k in range(3):
        h = 1.4 * (k + 1)
        x0, x1 = sorted((sx * (34 + 2 * k), sx * (36 + 2 * k)))
        mbs.box(x0, x1, -18, 18, -0.02, h, GRAY1, top=CONC, bottom=False)
        y = -17.6
        while y <= 17.61:
            person(sx * (35 + 2 * k), y, h)
            y += 0.8
mbs.build("DECO_stands")
mbc.build("DECO_crowd")

# ---- flags
mb = MB()
for sx, col in ((-1, RED), (1, BLUE)):
    for sy in (-1, 1):
        px = sx * 32.8
        mb.box(px - 0.08, px + 0.08, sy * 9 - 0.08, sy * 9 + 0.08, 0, 8, GRAY2)
        ya, yb = sorted((sy * 9, sy * 9 - sy * 2.2))
        mb.box(px - 0.03, px + 0.03, ya, yb, 6.2, 7.8, col)
mb.build("DECO_flags")

# ---- floodlights
mb = MB()
for sx in (-1, 1):
    for sy in (-1, 1):
        px, py = sx * 38.0, sy * 25.0
        mb.box(px - 0.3, px + 0.3, py - 0.3, py + 0.3, 0, 20, GRAY2)
        mb.box(px - 2.5, px + 2.5, py - 0.5, py + 0.5, 20, 21.6, "f3e3a0")
mb.build("DECO_floodlights")

# ---- scoreboard (+X end)
mb = MB()
mb.box(41, 42, -9, 9, 7, 13, "29292e")
mb.box(40.94, 41.0, -8.2, 8.2, 7.8, 12.2, "050508")
mb.box(41.2, 41.8, -6.0, -5.4, 0, 7, GRAY1)
mb.box(41.2, 41.8, 5.4, 6.0, 0, 7, GRAY1)
mb.build("DECO_scoreboard")

# ---- ad boards
mb = MB()
ADS = ["f5cc1a", "1f66d9", "f2801a", "f2f2ed", "1a8c40", "d91f1f"]
for sy in (1, -1):
    for i in range(9):
        xa = -18 + 4 * i
        ya, yb = sorted((sy * 18.5, sy * 18.7))
        mb.box(xa, xa + 4, ya, yb, 3.0, 3.8, ADS[(i + (0 if sy > 0 else 3)) % 6])
mb.build("DECO_ad_boards")

# ---- stadium base (slab + tapering island)
mb = MB()
def rect(sx, sy, z):
    return [(sx, -sy, z), (sx, sy, z), (-sx, sy, z), (-sx, -sy, z)]
mb.loft([rect(43, 28.5, -0.02), rect(43, 28.5, -1.5), rect(27, 17, -6.5), rect(9, 6, -10)],
        [GRAY1, "6f7f95", "4f7fb0"], cap_top=CONC, cap_bottom="29292e")
mb.build("DECO_stadium_base")

# ---- markers
mk("MK_FIELD_CENTER", (0, 0, 0))
mk("MK_GOAL_RED", (-26, 0, 0), 90.0, (9, 1, 4.5))
mk("MK_GOAL_BLUE", (26, 0, 0), -90.0, (9, 1, 4.5))
mk("MK_BALL_SPAWN", (0, 0, 2))
for name, (x, y) in (("MK_SPAWN_1", (-14, -6)), ("MK_SPAWN_2", (14, -6)), ("MK_SPAWN_3", (-14, 6)), ("MK_SPAWN_4", (14, 6))):
    mk(name, (x, y, 0.3), face_dir_deg(-x, -y))

new = L.finish(r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Arenas\FootballField.blend")
per, total = L.stats()
print("NEWCELLS", new)
print("TRIS", total)
print("PER", per)
print("OBJECTS", len(bpy.data.objects))
