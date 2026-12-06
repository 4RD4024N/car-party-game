# Football: the cage on a rooftop at night. Chain link and LED boards round the court, scaffold bleachers, string lights,
# billboards and neon, roof clutter and a water tower, the wet city around and below.
import math, random, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import arena_lib as L
from arena_lib import MB, mk
import football_shell as S
import football_kit as K
import crowd_lib as CL

rnd = random.Random(21)
S.snap_palette()
L.new_scene()
INFO = S.build(dict(pitch_a="333339", pitch_b="2d2b29", line="f5cc1a", wall_top="2b2d33", wall_out="3a3c41", ramp_red="d91f1f", ramp_blue="1f66d9",
                    goal_red="7a2024", goal_blue="1e2e52", net="c9cdd2", wall_low=None, goal_out="2b2d33"))
K.skin_pitch()
HX, HY = S.HX, S.HY
STEEL, DARK, RUST = "7c828a", "2b2d33", "8a4a24"
PINK, CYAN, YEL, GRN, VIO = "b859ff", "33f2ff", "f5cc1a", "59ff73", "7a3cff"
RX, RY, DEEP = HX + 27.0, HY + 20.0, 42.0   # the roof's half sizes, how far down the street is

fence, frames, ads, glow = K.UM(), MB(), K.UM(), MB()
K.boards(fence, frames, 8.0, STEEL, tile=0.5)
K.ad_ring(ads, start=9)
for P in (S.A, S.B):   # a middle rail
    Q = L.offset_path(P, -0.5)
    for a, b in zip(Q, Q[1:]):
        S.beam(frames, (a[0], a[1], 5.6), (b[0], b[1], 5.6), 0.08, STEEL)
for s in (-1, 1):
    x1 = s * (HX + S.GD + S.GT + 0.1)
    for y in (-7.7, 0.0, 7.7):
        S.beam(frames, (x1, y, S.G), (x1, y, S.GH + S.GT + 0.1), 0.2, STEEL)
        S.beam(frames, (s * HX, y, S.GH + S.GT + 0.1), (x1, y, S.GH + S.GT + 0.1), 0.2, STEEL)
fence.build("DECO_boards_fence")

# bleachers and the crowd
stands = MB()
seats = []
for sy in (-1, 1):
    for x0, x1 in ((-(HX - 5.0), -3.0), (3.0, HX - 5.0)):
        seats += K.bleacher(stands, x0, x1, sy * (HY + 3.4), 5, lambda i, r: None if i % 8 == 7 else ("8f979f" if r % 2 else "7c828a"), up=0.38, back=0.12)


def look(r, s):
    return CL.look(r, shirts=("18181a", "2a2a2e", "24204f", "40335a", "d62828", "f5cc1a", "16223a", "f2f2ed"), hat=(None, None, "18181a", "d62828", "2a5fa8"))


INFO["crowd"] = K.crowd(seats, rnd, look, fill=0.6, groups=6, lod=2, sit=False, poses=("stand", "cheer", "wave", "clap", "cheer"),
                        glow=glow, glow_cols=(PINK, CYAN, GRN, YEL))

# lamp poles at the corners (the four light the court in game), string lights between poles
lights, beams = [], K.UM()
poles = [(sx * (HX + 5.0), sy * (HY + 9.0)) for sx in (-1, 1) for sy in (-1, 1)]
for (x, y) in poles:
    K.truss(frames, (x, y, S.G), (x, y, 15.0), 0.6, STEEL, chord=0.08)
    c = (x * 0.97, y * 0.93, 15.4)
    aim = (x * 0.35, y * 0.2, 0.0)
    K.lamp_head(frames, glow, c, aim, nx=4, ny=2, size=0.8)
    lights.append(c)
    K.beam_cone(beams, c, aim, 10.0)
beams.build("DECO_beams")


def string(a, b, sag, cols, n=18):
    prev = None
    for k in range(n + 1):
        t = k / n
        p = (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t - sag * 4 * t * (1 - t))
        if prev:
            S.beam(frames, prev, p, 0.03, DARK)
        if 0 < k < n:
            glow.box(p[0] - 0.11, p[0] + 0.11, p[1] - 0.11, p[1] + 0.11, p[2] - 0.3, p[2] - 0.08, cols[k % len(cols)], bevel=0)
        prev = p


for sy in (-1, 1):
    string((-(HX + 5.0), sy * (HY + 9.0), 12.5), (HX + 5.0, sy * (HY + 9.0), 12.5), 3.0, (YEL, "f2f2ed"), 34)
    for x in (-HX - 5.0, -16.0, 16.0, HX + 5.0):
        string((x, sy * (HY + 9.0), 12.5 if abs(x) > 20 else 10.3), (x * 0.9, sy * (RY - 1.0), 5.0), 1.0, (PINK, CYAN, YEL, GRN), 10)

# billboards on trusses behind each goal and along the back, neon shapes beside them
bill = K.UM()


def tube(pts, col, w=0.38):
    for a, b in zip(pts, pts[1:]):
        S.beam(glow, a, b, w, col)


def neon(kind, o, ux, size, col):
    """A neon shape on an upright plane at o, running along ux (x, y)."""
    P = lambda u, z: (o[0] + ux[0] * u * size, o[1] + ux[1] * u * size, o[2] + z * size)
    if kind == "arrow":
        tube([P(-1, 0), P(0.6, 0), P(0.2, 0.4)], col)
        tube([P(0.6, 0), P(0.2, -0.4)], col)
    elif kind == "star":
        tube([P(math.sin(k * 4 * math.pi / 5), math.cos(k * 4 * math.pi / 5)) for k in range(6)], col)
    elif kind == "bolt":
        tube([P(0.3, 1), P(-0.3, 0.1), P(0.2, 0.1), P(-0.3, -1)], col)
    elif kind == "ring":
        tube([P(math.cos(k * math.tau / 14), math.sin(k * math.tau / 14)) for k in range(15)], col)
        tube([P(0.5 * math.cos(k * math.tau / 10), 0.5 * math.sin(k * math.tau / 10)) for k in range(11)], col)
    elif kind == "ball":
        tube([P(math.cos(k * math.tau / 12), math.sin(k * math.tau / 12)) for k in range(13)], col)
        tube([P(0.45 * math.cos(k * math.tau / 5 + 0.3), 0.45 * math.sin(k * math.tau / 5 + 0.3)) for k in range(6)], col)


for s in (-1, 1):
    x = s * (RX - 4.0)
    for y in (-13.0, 13.0):
        K.truss(frames, (x, y, S.G), (x, y, 16.5), 0.8, STEEL)
    frames.box(x, x + s * 0.4, -14.5, 14.5, 8.3, 16.5, DARK, bevel=0)
    for k in (0, 3):
        K.ad_board(bill, (x - s * 0.04, -14.0), (x - s * 0.04, 14.0), 8.6 + k * 1.9, 8.6 + k * 1.9 + 1.9, 3 + k * 5 + (0 if s < 0 else 11), (-s, 0, 0))
    K.ad_board(bill, (x - s * 0.04, -14.0), (x - s * 0.04, 14.0), 10.5, 14.3, 14 if s < 0 else 21, (-s, 0, 0))
    neon("bolt", (x - s * 0.2, -19.5, 11.5), (0, 1), 3.6, YEL)
    neon("ball", (x - s * 0.2, 19.5, 11.5), (0, 1), 3.4, CYAN if s < 0 else PINK)
for k, (x, kind, col) in enumerate(((-50.0, "star", PINK), (-24.0, "arrow", CYAN), (0.0, "ring", YEL), (24.0, "arrow", GRN), (50.0, "star", VIO))):
    y = RY - 2.5
    S.beam(frames, (x - 2.6, y, S.G), (x - 2.6, y, 13.0), 0.2, STEEL)
    S.beam(frames, (x + 2.6, y, S.G), (x + 2.6, y, 13.0), 0.2, STEEL)
    frames.box(x - 3.2, x + 3.2, y, y + 0.25, 7.2, 13.2, "1c1c1e", bevel=0)
    neon(kind, (x, y - 0.25, 10.2), (1, 0), 2.6, col)
bill.build("DECO_ads_billboards")
ads.build("DECO_ads_boards")

# roof: slab, parapet, clutter, the water tower, a stair hut, speakers and a food stand
roof = MB()
ring_in, ring_out = K.rr_ring(HX + 1.0, HY + 1.0, 11.0, 96), K.rr_ring(RX, RY, 2.0, 96)
K.terrain_um("DECO_ground_Paving_roof", ring_in, ring_out, 3, lambda x, y, t: S.G, 4.0)
edge = K.resample(K.rrect(RX, RY, 2.0, 3), 3.0)
K.sweep(roof, edge, [(-0.6, S.G), (-0.6, 1.1), (0.0, 1.1), (0.0, 0.6), (0.3, 0.6), (0.3, -1.2)], ["8f4230", "8b8f93", "8b8f93", "4d4d52", "4d4d52"])
K.sweep(glow, edge, [(-0.63, 0.72), (-0.63, 0.98)], lambda i, k: (PINK, CYAN)[(i // 9) % 2])   # LED strip round the parapet, inside and out
K.sweep(glow, edge, [(0.33, 0.45), (0.33, 0.1)], lambda i, k: (CYAN, PINK)[(i // 9) % 2])
for (x, y, w, d, h) in ((-58, -38, 5, 4, 2.2), (-50, -40, 3, 3, 1.6), (56, -39, 6, 4, 2.4), (59, 34, 4, 5, 2.0), (-60, 16, 3, 6, 1.8), (61, -12, 3, 5, 1.7)):
    roof.box(x - w / 2, x + w / 2, y - d / 2, y + d / 2, S.G, h, rnd.choice(("8a8d92", "62666c", "7c828a")), bevel=0.08)
    S.cylz(roof, x, y, h, h + 0.25, min(w, d) * 0.32, min(w, d) * 0.32, 10, DARK, top="1c1c1e")
    for k in range(3):
        S.beam(roof, (x - w / 2 - 0.02, y - d / 2 + d * (k + 1) / 4, 0.4), (x - w / 2 - 0.02, y - d / 2 + d * (k + 1) / 4, h - 0.3), 0.07, DARK)
steam = []
for k, (x, y) in enumerate(((-54.0, 34.0), (52.0, 40.0), (-62.0, -24.0))):
    S.cylz(roof, x, y, S.G, 2.6, 0.45, 0.45, 8, "8a8d92")
    S.cylz(roof, x, y, 2.6, 3.0, 0.7, 0.3, 8, "62666c", top="1c1c1e")
    mk("MK_STEAM_%d" % (k + 1), (x, y, 3.0))
tx, ty = -56.0, 40.0   # water tower
for a in range(4):
    lx, ly = tx + 2.0 * math.cos(a * math.pi / 2 + 0.78), ty + 2.0 * math.sin(a * math.pi / 2 + 0.78)
    S.beam(roof, (lx, ly, S.G), (lx, ly, 6.0), 0.22, RUST)
    nx, ny = tx + 2.0 * math.cos((a + 1) * math.pi / 2 + 0.78), ty + 2.0 * math.sin((a + 1) * math.pi / 2 + 0.78)
    S.beam(roof, (lx, ly, 1.0), (nx, ny, 5.0), 0.1, RUST)
S.cylz(roof, tx, ty, 6.0, 6.3, 3.2, 3.2, 14, "5e4a36", top="5e4a36")
S.cylz(roof, tx, ty, 6.3, 11.3, 2.9, 2.9, 14, "6b4a2e")
for z in (7.2, 8.9, 10.5):
    S.cylz(roof, tx, ty, z, z + 0.15, 2.97, 2.97, 14, "3a3c41")
S.cylz(roof, tx, ty, 11.3, 13.2, 3.2, 0.05, 14, "4a4034")
hx, hy = 57.0, -26.0   # stair hut
roof.box(hx - 3, hx + 3, hy - 2.5, hy + 2.5, S.G, 3.2, "8f4230", top="4d4d52", bevel=0.05)
roof.box(hx - 3.06, hx - 3.0, hy - 0.7, hy + 0.7, S.G, 2.3, "2a3a47", bevel=0)
glow.box(hx - 3.3, hx - 3.05, hy - 0.4, hy + 0.4, 2.6, 2.85, YEL, bevel=0)
for sx in (-1, 1):   # speaker stacks by the centre line
    for k in range(3):
        roof.box(sx * 1.9 - 0.8, sx * 1.9 + 0.8, HY + 9.4, HY + 10.6, S.G + k * 1.25, S.G + k * 1.25 + 1.2, "18181a", bevel=0.05)
        glow.box(sx * 1.9 - 0.42, sx * 1.9 + 0.42, HY + 9.34, HY + 9.4, S.G + k * 1.25 + 0.2, S.G + k * 1.25 + 1.0, VIO if k % 2 else PINK, bevel=0)
fx, fy = -8.0, -(HY + 11.0)   # food stand with an awning
roof.box(fx - 3.5, fx + 3.5, fy - 1.6, fy + 1.6, S.G, 2.6, "f2f2ed", bevel=0.1)
roof.box(fx - 3.0, fx + 3.0, fy + 1.6, fy + 1.66, 1.0, 2.1, "1c1c1e", bevel=0)
for k in range(7):
    roof.face([(fx - 3.5 + k, fy + 1.6, 2.6), (fx - 2.5 + k, fy + 1.6, 2.6), (fx - 2.5 + k, fy + 3.0, 2.1), (fx - 3.5 + k, fy + 3.0, 2.1)], ("d62828", "f2f2ed")[k % 2], hint=(0, 0, 1))
glow.box(fx - 3.0, fx + 3.0, fy + 1.62, fy + 1.7, 2.15, 2.5, YEL, bevel=0)
for k in range(4):
    CL.spectator(roof, fx - 2.4 + k * 1.6, fy + 3.6, S.G, 180.0, rnd, pose="stand", lod=1, look=look(rnd, None))
stands.build("DECO_stands")
frames.build("DECO_frames")
roof.build("DECO_roof")
glow.build("DECO_neon")

# the block below and the city around: towers with neon signs, streets with traffic, a skyline strip
city, roofs, cityglow, citybill = K.UM(), MB(), MB(), K.UM()
K.tower(city, roofs, 0.0, 0.0, 2 * RX + 0.56, 2 * RY + 0.56, DEEP - 1.25, rnd, z0=-DEEP, cap=False)
spots = []
for k in range(70):
    for _ in range(30):
        near = k < 26
        a = rnd.uniform(0, math.tau)
        r = rnd.uniform(114.0, 196.0) if near else rnd.uniform(204.0, 430.0)
        x, y = r * math.cos(a), r * math.sin(a) * 0.85
        w, d = rnd.uniform(22, 40), rnd.uniform(22, 40)
        if all(abs(x - q[0]) > (w + q[2]) / 2 + 6 or abs(y - q[1]) > (d + q[3]) / 2 + 6 for q in spots):
            break
    spots.append((x, y, w, d))
    h = DEEP + (rnd.uniform(-14.0, 46.0) if near else rnd.uniform(10.0, 150.0))
    zt = K.tower(city, roofs, x, y, w, d, h, rnd, z0=-DEEP, glow=cityglow)
    if near and rnd.random() < 0.75:   # a sign down the corner facing the court
        sx, sy = (-1 if x > 0 else 1), (-1 if y > 0 else 1)
        cx, cy = x + sx * (w / 2 + 0.5), y + sy * (d / 2 + 0.5)
        col = rnd.choice((PINK, CYAN, YEL, GRN, VIO, "e61a1a"))
        cityglow.box(cx - 1.1, cx + 1.1, cy - 1.1, cy + 1.1, zt - rnd.uniform(16, 30), zt - 2.0, col, bevel=0)
    if near and zt > 6.0:   # a lit hoarding on the wall facing the court
        if abs(x) > abs(y):
            fx_ = x - math.copysign(w / 2 + 0.4, x)
            K.ad_board(citybill, (fx_, y - min(d, 26.0) / 2 + 1), (fx_, y + min(d, 26.0) / 2 - 1), zt - 9.0, zt - 9.0 + (min(d, 26.0) - 2) / 8.0, k * 3 + 1, (-math.copysign(1, x), 0, 0))
        else:
            fy_ = y - math.copysign(d / 2 + 0.4, y)
            K.ad_board(citybill, (x - min(w, 26.0) / 2 + 1, fy_), (x + min(w, 26.0) / 2 - 1, fy_), zt - 9.0, zt - 9.0 + (min(w, 26.0) - 2) / 8.0, k * 3 + 2, (0, -math.copysign(1, y), 0))
    if near and rnd.random() < 0.5:
        S.cylz(roofs, x + w * 0.2, y - d * 0.2, zt + 0.8, zt + 5.0, 2.2, 2.2, 10, "5e4a36")
        S.cylz(roofs, x + w * 0.2, y - d * 0.2, zt + 5.0, zt + 6.4, 2.4, 0.05, 10, "4a4034")
city.build("BLD_facade")
roofs.build("BLD_roofs")
K.terrain_um("DECO_ground_Paving_street", K.circle(4.0, 24), K.circle(700.0, 24), 3, lambda x, y, t: -DEEP, 8.0, fill=True)
for k in range(46):   # traffic: red and white streaks on the avenues round the block
    lane = rnd.choice((-1, 1))
    along = rnd.uniform(-260, 260)
    ln = rnd.uniform(4, 9)
    if k % 2:
        y = lane * (RY + 14.0 + rnd.choice((0, 3.5)))
        cityglow.box(along, along + ln, y - 0.5, y + 0.5, -DEEP + 0.3, -DEEP + 0.8, "e61a1a" if lane > 0 else "f2f2ed", bevel=0)
    else:
        x = lane * (RX + 16.0 + rnd.choice((0, 3.5)))
        cityglow.box(x - 0.5, x + 0.5, along, along + ln, -DEEP + 0.3, -DEEP + 0.8, "e61a1a" if lane > 0 else "f2f2ed", bevel=0)
cityglow.build("DECO_neon_city")
citybill.build("DECO_ads_city")
sky = K.UM()
K.skyline(sky, 620.0, -DEEP, 150.0, repeat=4.0)
K.skyline(sky, 500.0, -DEEP, 95.0, repeat=5.0, a0=0.4, a1=math.tau + 0.4)
sky.build("DECO_skyline")

S.finish("Street", INFO, lights)
