# Football: the beach at golden hour. Packed sand inside a rope-net cage on an island of dunes: wooden bleachers under
# thatch, palms, huts, a pier and boats, rocks at the shore, far islands across a sparkling lagoon.
import math, random, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from mathutils import Vector, noise as N
import arena_lib as L
from arena_lib import MB, mk
import football_shell as S
import football_kit as K
import crowd_lib as CL

rnd = random.Random(11)
S.snap_palette()
L.new_scene()
WOOD, WOOD2, PLANK, WHITE, THATCH, HAY = "6b4a2e", "5e3419", "b07a45", "f2f2ed", "b8a56a", "c99a12"
INFO = S.build(dict(pitch_a="e6d3a8", pitch_b="e2cfa3", line="1f66d9", wall_top=PLANK, wall_out=WOOD, ramp_red="d91f1f", ramp_blue="1f66d9",
                    goal_red="9a5a3c", goal_blue="9a5a3c", net=WHITE, wall_low=None, goal_out=PLANK, frame_red="d62828", frame_blue="2a5fa8"))
K.skin_pitch()
HX, HY, G = S.HX, S.HY, S.G
SEA_Z = -1.25
NB = 144
RIN = [math.hypot(*p) for p in K.rr_ring(HX + 1.0, HY + 1.0, 11.0, NB)]


def shore_r(a):
    c, s = math.cos(a), math.sin(a)
    return (1.0 / math.sqrt((c / (HX + 69.0)) ** 2 + (s / (HY + 60.0)) ** 2)) * (1.0 + 0.14 * N.noise(Vector((c * 1.4, s * 1.4, 5.0))) + 0.05 * N.noise(Vector((c * 4.0, s * 4.0, 1.0))))


def ground(x, y, t=0.0):
    r, a = math.hypot(x, y), math.atan2(y, x)
    rin = RIN[int(round(a / math.tau * NB)) % NB]
    rs = shore_r(a)
    u = (r - rin) / (rs - rin)
    dune = max(0.0, K.fbm(x, y, 34.0, 4, 1.0) * 2.6 + 1.3) + 4.5 * S.smooth((y - (HY + 14.0)) / 26.0) * (0.6 + 0.4 * K.fbm(x, y, 22.0, 3, 4.0))
    z = G - 0.45 * max(0.0, u) + dune * S.smooth((u - 0.36) / 0.2) * S.smooth((0.88 - u) / 0.26) + 0.06 * K.fbm(x, y, 5.0, 2, 9.0) * S.smooth(u / 0.1)
    if u > 0.8:
        z = z + (SEA_Z - 0.3 - z) * S.smooth((u - 0.8) / 0.2)
    if u > 1.0:
        z = SEA_Z - 0.3 - 4.5 * S.smooth((u - 1.0) / 0.5)
    return z


inner = K.rr_ring(HX + 1.0, HY + 1.0, 11.0, NB)
outer = [(1.5 * shore_r(math.tau * i / NB) * math.cos(math.tau * i / NB), 1.5 * shore_r(math.tau * i / NB) * math.sin(math.tau * i / NB)) for i in range(NB)]
K.terrain_um("DECO_ground_Sand", inner, outer, 34, ground, 4.0)
sea_in = [(0.8 * shore_r(math.tau * i / NB) * math.cos(math.tau * i / NB), 0.8 * shore_r(math.tau * i / NB) * math.sin(math.tau * i / NB)) for i in range(NB)]
K.water("WATER_sea", sea_in, K.circle(1100.0, NB), 16, SEA_Z, lambda x, y: max(0.0, math.hypot(x, y) - shore_r(math.atan2(y, x))), power=2.4, fill=False)

# rope net round the pitch on wooden posts, painted boards, plank ribs on the goal houses
net, frames, ads = K.UM(), MB(), K.UM()
K.boards(net, frames, 6.0, WOOD, tile=0.5, post=0.2, rail=0.12)
K.ad_ring(ads, start=17)
for s in (-1, 1):
    x1 = s * (HX + S.GD + S.GT + 0.1)
    for y in (-7.7, -3.8, 0.0, 3.8, 7.7):
        S.beam(frames, (x1, y, G), (x1, y, S.GH + S.GT + 0.1), 0.2, WOOD)
        S.beam(frames, (s * (HX + 0.3), y, S.GH + S.GT + 0.1), (x1, y, S.GH + S.GT + 0.1), 0.2, WOOD)
net.build("DECO_boards_net")
ads.build("DECO_ads_boards")
frames.build("DECO_frames")

# bleachers under thatch, the crowd in beach colours
stands = MB()
seats = []
for sy in (-1, 1):
    for x0, x1 in ((-(HX - 6.0), -2.5), (2.5, HX - 6.0)):
        y0 = sy * (HY + 3.4)
        seats += K.bleacher(stands, x0, x1, y0, 6, lambda i, r: None if i % 9 == 8 else (PLANK if r % 2 else "9a5a3c"), frame_col=WOOD, concrete="7a5a3c", nosing="f5cc1a")
        yb = y0 + sy * 5.6
        for x in (x0 + 0.3, (x0 + x1) / 2, x1 - 0.3):
            S.cylz(stands, x, y0 + sy * 0.3, G, 6.4, 0.16, 0.14, 6, WOOD2)
            S.cylz(stands, x, yb, G, 8.2, 0.16, 0.14, 6, WOOD2)
            S.beam(stands, (x, y0 + sy * 0.1, 6.3), (x, yb + sy * 0.4, 8.25), 0.16, WOOD2)
        for k in range(6):   # thatch in overlapping courses
            ya, yc = y0 - sy * 0.6 + sy * k * 1.15, y0 - sy * 0.6 + sy * (k + 1) * 1.15 + sy * 0.25
            za, zc = 6.2 + k * 0.4, 6.2 + (k + 1) * 0.4 + 0.1
            stands.face([(x0 - 0.8, ya, za), (x1 + 0.8, ya, za), (x1 + 0.8, yc, zc), (x0 - 0.8, yc, zc)], (THATCH, HAY)[k % 2], hint=(0, 0, 1))
            stands.face([(x0 - 0.8, ya, za - 0.12), (x1 + 0.8, ya, za - 0.12), (x1 + 0.8, yc, zc - 0.12), (x0 - 0.8, yc, zc - 0.12)], "8e7f4c", hint=(0, 0, -1))
            stands.face([(x0 - 0.8, ya, za - 0.12), (x1 + 0.8, ya, za - 0.12), (x1 + 0.8, ya, za), (x0 - 0.8, ya, za)], "8e7f4c", hint=(0, -sy, 0))
SHIRTS = ("f2f2ed", "d62828", "f5cc1a", "2a5fa8", "f0b8c0", "1a8c40", "c9661a", "8cbfe6", "f2801a")


def look(r, s):
    return CL.look(r, shirts=SHIRTS, pants=("16223a", "f2f2ed", "c8b88c", "d62828", "2a5fa8"), hat=(None, None, "c8b88c", "f2f2ed", "d62828"))


INFO["crowd"] = K.crowd(seats, rnd, look, fill=0.6, groups=6, lod=2, poses=("stand", "stand", "cheer", "wave", "clap"))
flags = 0
for sx in (-1, 1):
    for sy in (-1, 1):
        flags += 1
        x, y = sx * (HX + 8.5), sy * (S.M + 5.0)
        K.flag("DECO_flag_%02d" % flags, x, y, G, 9.0, (("d62828", WHITE) if sx < 0 else ("2a5fa8", WHITE)), rnd, pole_mb=stands, w=2.8, hh=1.7, pole=WHITE)
stands.build("DECO_stands")

# beach life: parasols and loungers, surfboards, a volleyball net, the lifeguard tower, a tiki bar, huts on the dunes
props = MB()
STR = (("d62828", WHITE), ("1f66d9", WHITE), ("f5cc1a", WHITE), ("1a8c40", WHITE), ("f2801a", "f5cc1a"))
for k in range(14):
    a = rnd.uniform(0, math.tau)
    r = shore_r(a) * rnd.uniform(0.72, 0.9)
    ux, uy = r * math.cos(a), r * math.sin(a)
    if abs(ux) < HX - 1 and abs(uy) < HY + 14:
        continue
    z = ground(ux, uy)
    ca, cb = STR[k % len(STR)]
    S.cylz(props, ux, uy, z - 0.2, z + 2.6, 0.05, 0.05, 6, WHITE)
    for i in range(10):
        t0, t1 = math.tau * i / 10, math.tau * (i + 1) / 10
        p0, p1 = (ux + 2.1 * math.cos(t0), uy + 2.1 * math.sin(t0), z + 2.15), (ux + 2.1 * math.cos(t1), uy + 2.1 * math.sin(t1), z + 2.15)
        props.face([(ux, uy, z + 2.85), p0, p1], ca if i % 2 else cb, hint=(0, 0, 1))
        props.face([(ux, uy, z + 2.83), p1, p0], ca if i % 2 else cb, hint=(0, 0, -1))
    for sx in (-1, 1):
        lx = ux + sx * 1.3
        props.box(lx - 0.35, lx + 0.35, uy - 1.0, uy + 0.8, z + 0.25, z + 0.33, cb, bevel=0)
        props.face([(lx - 0.35, uy + 0.8, z + 0.33), (lx + 0.35, uy + 0.8, z + 0.33), (lx + 0.35, uy + 1.3, z + 0.8), (lx - 0.35, uy + 1.3, z + 0.8)], ca, hint=(0, -1, 1))
        for (ox, oy) in ((-0.3, -0.9), (0.3, -0.9), (-0.3, 0.7), (0.3, 0.7)):
            S.beam(props, (lx + ox, uy + oy, z), (lx + ox, uy + oy, z + 0.27), 0.05, WOOD)
for k in range(7):   # surfboards stuck in the sand
    x, y = -HX - 17.0 + k * 0.9, -HY - 13.0 + (k % 2) * 0.5
    z = ground(x, y)
    col = ("f2801a", "1f66d9", "f5cc1a", "d62828", "1a8c40", "58a6b8", WHITE)[k]
    ring = [(x + 0.28 * math.cos(math.tau * j / 8), y + 0.05 * math.sin(math.tau * j / 8)) for j in range(8)]
    props.loft([[(px, py, z - 0.2) for px, py in ring], [(x + (px - x) * 1.0, py, z + 1.5) for px, py in ring], [(x + (px - x) * 0.15, py, z + 2.4) for px, py in ring]], [col, WHITE])
vx, vy = HX + 18.0, HY + 12.0   # volleyball
vz = ground(vx, vy)
for sx in (-1, 1):
    S.cylz(props, vx + sx * 4.5, vy, vz - 0.2, vz + 2.6, 0.07, 0.07, 6, WHITE)
S.net_panel(props, (vx - 4.5, vy, vz + 1.5), (1, 0, 0), 9.0, (0, 0, 1), 1.0, 14, 3, 0.04, (0, 1, 0), WHITE)
lx, ly = -HX - 13.0, HY + 14.0   # lifeguard tower
lz = ground(lx, ly)
for sx in (-1, 1):
    for sy in (-1, 1):
        S.beam(props, (lx + sx * 1.5, ly + sy * 1.5, lz - 0.3), (lx + sx * 1.0, ly + sy * 1.0, lz + 4.0), 0.2, WHITE)
        S.beam(props, (lx + sx * 1.5, ly + sy * 1.5, lz + 0.3), (lx - sx * 1.0 if sy > 0 else lx + sx * 1.0, ly + sy * 1.0 if sy > 0 else ly - sy * 1.0, lz + 3.7), 0.09, WHITE)
props.box(lx - 1.6, lx + 1.6, ly - 1.6, ly + 1.6, lz + 4.0, lz + 4.18, WOOD, bevel=0)
props.box(lx - 1.2, lx + 1.2, ly - 1.2, ly + 1.2, lz + 4.18, lz + 6.1, "d62828", top=WHITE, bevel=0.06)
props.box(lx - 1.24, lx + 1.24, ly - 0.75, ly + 0.75, lz + 4.95, lz + 5.75, "3b4f60", bevel=0)
for k in range(5):
    S.beam(props, (lx - 1.6 + k * 0.8, ly - 1.6, lz + 4.2), (lx - 1.6 + k * 0.8, ly - 1.6, lz + 5.1), 0.06, WHITE)
S.beam(props, (lx - 1.6, ly - 1.6, lz + 5.1), (lx + 1.6, ly - 1.6, lz + 5.1), 0.07, WHITE)
props.face([(lx - 1.7, ly - 1.7, lz + 6.1), (lx + 1.7, ly - 1.7, lz + 6.1), (lx + 1.7, ly + 1.7, lz + 6.6), (lx - 1.7, ly + 1.7, lz + 6.6)], "a82a22", hint=(0, 0, 1))
S.beam(props, (lx, ly - 1.6, lz + 4.0), (lx, ly - 5.0, lz - 0.2), 0.55, WOOD)
hx, hy = HX + 14.0, -HY - 14.0   # tiki bar
hz = ground(hx, hy)
for a in range(6):
    S.cylz(props, hx + 3.0 * math.cos(a * math.pi / 3), hy + 3.0 * math.sin(a * math.pi / 3), hz - 0.2, hz + 3.0, 0.15, 0.13, 6, WOOD2)
S.cylz(props, hx, hy, hz - 0.2, hz + 1.1, 2.2, 2.2, 14, PLANK, top="8a4a24")
S.cylz(props, hx, hy, hz + 2.6, hz + 2.95, 4.5, 4.2, 14, THATCH)
S.cylz(props, hx, hy, hz + 2.95, hz + 4.0, 4.2, 2.2, 14, HAY)
S.cylz(props, hx, hy, hz + 4.0, hz + 5.4, 2.4, 0.05, 14, THATCH)
for a in range(8):
    sx_, sy_ = hx + 3.2 * math.cos(a * math.pi / 4 + 0.3), hy + 3.2 * math.sin(a * math.pi / 4 + 0.3)
    S.cylz(props, sx_, sy_, hz, hz + 0.75, 0.06, 0.06, 5, WOOD2)
    S.cylz(props, sx_, sy_, hz + 0.75, hz + 0.85, 0.3, 0.3, 8, STR[a % 4][0])
    if a % 2:
        CL.spectator(props, sx_, sy_, hz + 0.85, math.degrees(math.atan2(-(hx - sx_), hy - sy_)), rnd, pose="stand", lod=1, sit=True, look=look(rnd, None))
for k in range(8):   # huts along the northern dunes
    x, y = -42.0 + k * 12.0 + rnd.uniform(-1, 1), HY + 34.0 + rnd.uniform(-3, 3) - abs(k - 3.5) * 1.5
    if shore_r(math.atan2(y, x)) * 0.82 < math.hypot(x, y):
        continue
    z = ground(x, y) - 0.3
    col = ("d62828", "58a6b8", "f5cc1a", "f2f2ed", "f0b8c0", "2a5fa8", "1a8c40", "f2801a")[k]
    for sx in (-1, 1):
        for sy in (-1, 1):
            S.beam(props, (x + sx * 1.5, y + sy * 1.7, z - 0.5), (x + sx * 1.5, y + sy * 1.7, z + 1.0), 0.18, WOOD2)
    props.box(x - 1.9, x + 1.9, y - 2.1, y + 2.1, z + 1.0, z + 1.15, WOOD, bevel=0)
    props.box(x - 1.6, x + 1.6, y - 1.8, y + 1.8, z + 1.15, z + 3.5, col, bevel=0.05)
    props.box(x - 0.45, x + 0.45, y - 1.86, y - 1.8, z + 1.15, z + 3.0, WHITE, bevel=0)
    for sx in (-1, 1):
        props.face([(x, y - 2.2, z + 4.9), (x, y + 2.2, z + 4.9), (x + sx * 2.1, y + 2.2, z + 3.4), (x + sx * 2.1, y - 2.2, z + 3.4)], WHITE if k % 2 else "8a4a24", hint=(sx, 0, 1))
    for sy in (-1, 1):
        props.face([(x - 1.6, y + sy * 1.8, z + 3.5), (x + 1.6, y + sy * 1.8, z + 3.5), (x, y + sy * 1.8, z + 4.65)], col, hint=(0, sy, 0))
    S.beam(props, (x, y - 1.9, z + 1.0), (x, y - 4.2, z - 0.3), 0.7, WOOD)
px, py0, py1 = 22.0, -(HY + 42.0), -(HY + 104.0)   # pier into the lagoon
props.box(px - 1.6, px + 1.6, py1, py0, 0.35, 0.55, PLANK, bevel=0)
props.box(px - 5.0, px + 5.0, py1 - 7.0, py1, 0.35, 0.55, PLANK, bevel=0)
k = 0
y = py0
while y > py1 - 7.0:
    for sx in (-1, 1):
        S.cylz(props, px + sx * 1.5, y, SEA_Z - 3.5, 1.5 if k % 3 == 0 else 0.5, 0.16, 0.14, 6, WOOD2)
        if k % 3 == 0 and y < py0 - 8:
            S.beam(props, (px + sx * 1.5, y, 1.35), (px + sx * 1.5, y + 9.0, 1.35), 0.06, "c8b88c")
    y -= 3.0
    k += 1
props.build("DECO_props")

boats = MB()


def hull(mb, x, y, yaw, col, ln=1.0):
    P = lambda lx, ly, lz: (x + (lx * math.cos(yaw) - ly * math.sin(yaw)) * ln, y + (lx * math.sin(yaw) + ly * math.cos(yaw)) * ln, SEA_Z + lz * ln)
    top = [P(*p) for p in ((0.0, -3.4, 0.75), (1.1, -1.4, 0.7), (1.2, 1.9, 0.7), (0.7, 2.9, 0.75), (-0.7, 2.9, 0.75), (-1.2, 1.9, 0.7), (-1.1, -1.4, 0.7))]
    bot = [P(*p) for p in ((0.0, -2.7, -0.4), (0.6, -1.2, -0.4), (0.65, 1.7, -0.4), (0.4, 2.5, -0.4), (-0.4, 2.5, -0.4), (-0.65, 1.7, -0.4), (-0.6, -1.2, -0.4))]
    mb.loft([top, bot], [col])
    mb.face([(p[0], p[1], p[2] - 0.25 * ln) for p in top], PLANK, hint=(0, 0, 1))
    for ly in (-0.6, 1.0):
        a, b = P(-1.1, ly, 0.6), P(1.1, ly, 0.6)
        S.beam(mb, a, b, 0.25 * ln, WOOD)


for (x, y, yaw, col) in ((px + 6.5, py1 - 3.0, 0.2, "d62828"), (px - 6.5, py1 - 4.5, -0.3, "2a5fa8"), (px + 3.4, -(HY + 76.0), 0.05, WHITE), (-(HX + 25.0), -(HY + 58.0), 1.2, "f5cc1a")):
    hull(boats, x, y, yaw, col)
boats.build("DECO_boats")

# palms, bushes, rocks along the shore, stacks out in the water
count = 0
for k in range(400):
    if count >= 28:
        break
    a = rnd.uniform(0, math.tau)
    r = shore_r(a) * rnd.uniform(0.5, 0.86)
    x, y = r * math.cos(a), r * math.sin(a)
    if (abs(x) < HX - 2 and abs(y) < HY + 13) or (abs(y) < 13 and abs(x) < HX + 13) or (abs(x - px) < 4 and y < py0 + 6):
        continue
    count += 1
    K.palm("DECO_palm_%02d" % count, x, y, ground(x, y) - 0.3, rnd.uniform(7.5, 12.5), rnd)
green = MB()
for k in range(34):   # bushes in clumps
    a = rnd.uniform(0, math.tau)
    r = shore_r(a) * rnd.uniform(0.5, 0.82)
    x, y = r * math.cos(a), r * math.sin(a)
    if abs(x) < HX + 3 and abs(y) < HY + 16:
        continue
    for q in range(rnd.randint(2, 4)):
        bx_, by_ = x + rnd.uniform(-2.5, 2.5), y + rnd.uniform(-2.5, 2.5)
        K.boulder(green, (bx_, by_, ground(bx_, by_) + 0.25), rnd.uniform(1.0, 2.3), ("4e7343", "4f7a44", "5c9e4d", "3b5a35")[q % 4:q % 4 + 1], seed=k * 3 + q, squash=(1.2, 1.2, 0.6), rough=0.4, sub=2)
K.shade(green.build("DECO_bushes"), 180.0)
rocks = MB()
ROCK = ("7d746a", "8d8478", "7c7f76")
for k in range(34):
    a = rnd.uniform(0, math.tau)
    r = shore_r(a) * rnd.uniform(0.93, 1.1)
    x, y = r * math.cos(a), r * math.sin(a)
    if abs(x - px) < 6 and y < 0:
        continue
    K.boulder(rocks, (x, y, SEA_Z - 0.1), rnd.uniform(1.2, 3.6), ROCK[k % 3:k % 3 + 1], seed=k * 1.7, squash=(1, 1, 0.65), rough=0.5, sub=2)
for k, (a, d, sz) in enumerate(((0.5, 165.0, 15.0), (2.5, 190.0, 12.0), (3.6, 150.0, 10.0), (5.2, 205.0, 18.0))):
    x, y = d * math.cos(a), d * math.sin(a)
    K.boulder(rocks, (x, y, SEA_Z + sz * 0.5), sz, ROCK[:1], seed=40 + k, squash=(0.8, 0.7, 1.3), rough=0.55, sub=3, top="4e7343", top_at=0.8)
K.shade(rocks.build("DECO_rocks"), 180.0)

# far islands with their palms
far, cards, isles = MB(), K.UM(), K.UM()
for k, (a, d, w, h) in enumerate(((0.9, 420.0, 130.0, 46.0), (1.9, 560.0, 180.0, 70.0), (2.9, 380.0, 90.0, 24.0), (4.1, 480.0, 150.0, 40.0), (5.4, 400.0, 110.0, 58.0), (0.1, 620.0, 200.0, 85.0))):
    cx, cy = d * math.cos(a), d * math.sin(a)
    hf = lambda x, y, t, cx=cx, cy=cy, w=w, h=h, k=k: SEA_Z - 2.0 + (h + 2.0) * max(0.0, 1.0 - (math.hypot(x - cx, y - cy) / w) ** 1.6) * (0.75 + 0.5 * K.fbm(x, y, w * 0.4, 3, k))
    ring0 = [(cx + 1.0 * math.cos(math.tau * i / 32), cy + 1.0 * math.sin(math.tau * i / 32)) for i in range(32)]
    ring1 = [(cx + w * 1.05 * math.cos(math.tau * i / 32), cy + w * 1.05 * math.sin(math.tau * i / 32)) for i in range(32)]
    rings = K.grid_rings(ring0, ring1, 11)
    P = [[(x, y, hf(x, y, t)) for (x, y, t) in ring] for ring in rings]
    for q in range(11):
        for i in range(32):
            j = (i + 1) % 32
            isles.face([P[q][i], P[q][j], P[q + 1][j], P[q + 1][i]], [(0, 0)] * 4, (0, 0, 1))
    isles.face(P[0], [(0, 0)] * 32, (0, 0, 1))
    for q in range(int(w / 9)):
        b, rr = rnd.uniform(0, math.tau), rnd.uniform(0.2, 0.75) * w
        x, y = cx + rr * math.cos(b), cy + rr * math.sin(b)
        z = hf(x, y, 0)
        if z > SEA_Z + 1.0:
            hh = rnd.uniform(9, 15)
            S.beam(far, (x, y, z - 0.5), (x + rnd.uniform(-1.5, 1.5), y, z + hh), 0.5, "6b5f48")
            for c in range(3):
                ang = c * math.pi / 3 + rnd.uniform(0, 1)
                dx, dy = 5.0 * math.cos(ang), 5.0 * math.sin(ang)
                cards.face([(x - dx, y - dy, z + hh - 1.6), (x + dx, y + dy, z + hh - 1.6), (x + dx, y + dy, z + hh + 1.2), (x - dx, y - dy, z + hh + 1.2)],
                           [(0.0, 0.0), (1.0, 0.0), (1.0, 1.0), (0.0, 1.0)])
far.build("DECO_island_trunks")
isles.build("DECO_islands", smooth=True)
cards.build("DECO_fronds_far")


def gores(mb, r, nseg, nring, cols):
    for i in range(nseg):
        a0, a1 = math.tau * i / nseg, math.tau * (i + 1) / nseg
        for j in range(nring):
            p0, p1 = math.pi * j / nring, math.pi * (j + 1) / nring
            q = [(r * math.sin(p) * math.cos(a), r * math.sin(p) * math.sin(a), r * math.cos(p)) for (p, a) in ((p0, a0), (p0, a1), (p1, a1), (p1, a0))]
            mb.face(q, cols[i % len(cols)], away=(0, 0, 0))


# afloat: beach balls, buoys, a sailing boat; gulls overhead (nose toward -Y, wings hinged on the body)
for k, (x, y) in enumerate(((-30, -100), (48, -108), (-124, 10), (130, -14), (10, 102))):
    mb = MB()
    gores(mb, 1.1, 10, 6, (("d62828", WHITE), ("1f66d9", "f5cc1a"), ("1a8c40", WHITE), ("f2801a", WHITE), ("d62828", "f5cc1a"))[k])
    K.shade(mb.build("DECO_beachball_%d" % (k + 1), loc=(x, y, SEA_Z + 0.75)), 180.0)
mb = MB()
for k in range(16):
    a = math.tau * k / 16
    r = shore_r(a) + 24.0
    S.cylz(mb, r * math.cos(a), r * math.sin(a), SEA_Z - 0.3, SEA_Z + 0.5, 0.55, 0.55, 8, "f2801a" if k % 2 else "d62828")
    S.cylz(mb, r * math.cos(a), r * math.sin(a), SEA_Z + 0.5, SEA_Z + 1.3, 0.5, 0.08, 8, WHITE)
mb.build("DECO_buoys")
mb = MB()
top = [(0.0, -5.2, 1.0), (1.5, -2.0, 1.0), (1.7, 2.6, 1.0), (0.9, 4.4, 1.0), (-0.9, 4.4, 1.0), (-1.7, 2.6, 1.0), (-1.5, -2.0, 1.0)]
bot = [(0.0, -4.2, -0.5), (0.8, -1.8, -0.5), (0.9, 2.4, -0.5), (0.5, 3.8, -0.5), (-0.5, 3.8, -0.5), (-0.9, 2.4, -0.5), (-0.8, -1.8, -0.5)]
mb.loft([top, bot], [WHITE])
mb.face(top, PLANK, hint=(0, 0, 1))
S.cylz(mb, 0, -0.6, 1.0, 10.5, 0.1, 0.07, 6, WOOD2)
for (pts, col) in (([(0, -0.5, 2.0), (0, 4.0, 2.2), (0, -0.5, 10.0)], WHITE), ([(0, -0.8, 2.4), (0, -4.8, 1.6), (0, -0.8, 8.6)], "d62828")):
    mb.face(pts, col, hint=(1, 0, 0))
    mb.face([(-0.03, y, z) for (_, y, z) in pts], col, hint=(-1, 0, 0))
mb.build("DECO_sailboat", loc=(-80, -150, SEA_Z))
for k in range(6):
    mb = MB()
    mb.loft([[(0, -0.75, 0)] * 3, [(0.16, -0.25, 0.0), (0, -0.25, 0.14), (-0.16, -0.25, 0.0)], [(0.14, 0.35, 0.0), (0, 0.35, 0.1), (-0.14, 0.35, 0.0)]], [WHITE])
    mb.face([(0.16, -0.25, 0.0), (-0.16, -0.25, 0.0), (0, -0.75, 0)], WHITE, hint=(0, 0, -1))
    mb.face([(0.16, -0.25, 0.0), (0.14, 0.35, 0.0), (-0.14, 0.35, 0.0), (-0.16, -0.25, 0.0)], WHITE, hint=(0, 0, -1))
    mb.face([(0.14, 0.35, 0.02), (0, 0.8, 0.02), (-0.14, 0.35, 0.02)], "8b8f93", hint=(0, 0, 1))
    mb.face([(0.14, 0.35, 0.0), (0, 0.8, 0.0), (-0.14, 0.35, 0.0)], "8b8f93", hint=(0, 0, -1))
    mb.face([(0.04, -0.75, 0), (0, -0.98, -0.02), (-0.04, -0.75, 0)], "f2801a", hint=(0, 0, 1))
    body = mb.build("DECO_gull_%d" % (k + 1), loc=(6.0 * k - 15, 0, 22.5 + 0.7 * k))
    for nm, s in (("L", -1), ("R", 1)):
        mb = MB()
        wing = [(0, -0.28, 0), (s * 0.8, -0.34, 0.03), (s * 1.6, -0.1, 0), (s * 0.8, 0.12, 0.02), (0, 0.22, 0)]
        mb.face(wing, WHITE, hint=(0, 0, 1))
        mb.face([(x, y, z - 0.012) for (x, y, z) in wing], "c9cdd2", hint=(0, 0, -1))
        mb.build("DECO_wing_%s_%d" % (nm, k + 1), loc=(s * 0.12, 0, 0.05), parent=body)

S.finish("Beach", INFO)
