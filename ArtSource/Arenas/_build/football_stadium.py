# Football: the stadium at dusk. Two tiers all the way round under a cable-stayed roof, glass boards and LED ribbons,
# lamp banks on the roof edge, a plaza with trees and the city behind.
import math, random, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import arena_lib as L
from arena_lib import MB, mk
import football_shell as S
import football_kit as K
import crowd_lib as CL

rnd = random.Random(7)
S.snap_palette()
L.new_scene()
INFO = S.build(dict(pitch_a="6ead4d", pitch_b="579940", line="f2f2ed", wall_top="e6e6ea", wall_out="4d4d52", ramp_red="d91f1f", ramp_blue="1f66d9",
                    goal_red="a82a22", goal_blue="2a5fa8", net="f2f2ed", wall_low=None, goal_out="2b2d33"))
K.skin_pitch()
HX, HY = S.HX, S.HY
STEEL, DARK, CONC, WHITE = "c9cdd2", "2b2d33", "8b8f93", "f2f2ed"
REDS, BLUES = ("d62828", "a82a22", "d91f1f"), ("2a5fa8", "1f47b8", "2f5e9e")

# boards on the wall: glass, posts, LED boards behind
glass, frames, ads = K.UM(), MB(), K.UM()
K.boards(glass, frames, 5.2, STEEL)
K.ad_ring(ads)
for s in (-1, 1):   # the goal's housing: ribs and a light bar
    x0, x1 = s * (HX + 0.2), s * (HX + S.GD + S.GT + 0.12)
    for y in (-7.72, -3.8, 0.0, 3.8, 7.72):
        S.beam(frames, (x0, y, S.GH + S.GT + 0.1), (x1, y, S.GH + S.GT + 0.1), 0.22, STEEL)
        S.beam(frames, (x1, y, S.G), (x1, y, S.GH + S.GT + 0.1), 0.22, STEEL)
    for z in (2.2, 4.4):
        S.beam(frames, (x1, -7.72, z), (x1, 7.72, z), 0.16, STEEL)
glass.build("DECO_boards_glass")
frames.build("DECO_board_frames")

# the bowl
path = K.resample(K.rrect(HX + 9.5, HY + 4.0, 15.0, 8), 2.0)
nrm = K.frame(path)
NP = len(path)
bowl, glow, steel = MB(), MB(), MB()
aisle = lambda i: i % 9 == 0
side = lambda i: REDS if path[i][0] < 0 else BLUES
banner = (WHITE, "d62828", WHITE, "2a5fa8", "f5cc1a", "2b2d33")
K.sweep(bowl, path, [(0.0, S.G), (0.0, 1.75), (0.25, 1.75), (0.25, 1.5)], lambda i, k: banner[(i // 4) % len(banner)] if k == 0 else STEEL, nrm=nrm)
for i in range(NP):
    j = (i + 1) % NP
    S.beam(steel, (path[i][0], path[i][1], 2.15), (path[j][0], path[j][1], 2.15), 0.06, STEEL)
    if i % 2 == 0:
        S.beam(steel, (path[i][0], path[i][1], 1.75), (path[i][0], path[i][1], 2.15), 0.05, STEEL)


def lower_seat(i, r):
    if aisle(i):
        return None
    return side(i)[1] if r % 4 != 3 else side(i)[0]


def upper_seat(i, r):
    if aisle(i):
        return None
    return "1e2e52" if (i // 3 + r) % 5 else "f2f2ed"


(v1, z1), seats_lo = K.tiers(bowl, path, 9, 0.25, 1.5, lower_seat, nrm=nrm)
WALK = 2.4
K.sweep(bowl, path, [(v1, z1), (v1 + WALK, z1), (v1 + WALK, z1 + 3.0), (v1 + 1.2, z1 + 3.0), (v1 + 1.2, z1 + 4.0), (v1 + 1.45, z1 + 4.0), (v1 + 1.45, z1 + 3.75)],
        [CONC, "2c2e33", "3a3c41", DARK, STEEL, STEEL], nrm=nrm)
for i in range(NP):   # lit boxes behind the walkway
    if i % 9 in (2, 3, 5, 6):
        j = (i + 1) % NP
        v = v1 + WALK - 0.04
        q = [(path[i][0] + nrm[i][0] * v, path[i][1] + nrm[i][1] * v), (path[j][0] + nrm[j][0] * v, path[j][1] + nrm[j][1] * v)]
        glow.face([(q[0][0], q[0][1], z1 + 0.9), (q[1][0], q[1][1], z1 + 0.9), (q[1][0], q[1][1], z1 + 2.5), (q[0][0], q[0][1], z1 + 2.5)],
                  rnd.choice(("f5cc1a", "f2f2ed", "e8c547")), hint=(-nrm[i][0], -nrm[i][1], 0))
(v2, z2), seats_up = K.tiers(bowl, path, 6, v1 + 1.45, z1 + 3.75, upper_seat, nrm=nrm)
VB, ZT = v2 + 1.2, z2 + 2.6
facade = lambda i, k: ("2c2e33" if i % 6 < 2 else "5a5f66") if k == 5 else (CONC, DARK, "6f8496", "b6bdc4", "7a8fa0", None)[k]
K.sweep(bowl, path, [(v2, z2), (VB, z2), (VB, ZT), (VB + 0.5, ZT), (VB + 0.5, ZT - 4.0), (VB + 0.5, 4.2), (VB + 0.5, S.G)], facade, nrm=nrm)
ribbon = K.UM()
ln = K.lengths(path)
for i in range(NP):   # LED ribbon on the upper tier's front
    j = (i + 1) % NP
    slot = int(ln[i] / 8.0) % 32
    f = (ln[i] % 8.0) / 8.0
    v = v1 + 1.17
    a, b = (path[i][0] + nrm[i][0] * v, path[i][1] + nrm[i][1] * v), (path[j][0] + nrm[j][0] * v, path[j][1] + nrm[j][1] * v)
    K.ad_quad(ribbon, a, b, z1 + 3.08, z1 + 3.92, slot, f, min(1.0, f + 0.25), (-nrm[i][0], -nrm[i][1], 0))

# roof: a ring cantilevered over both tiers, hung from masts behind
VI, VO, ZR0, ZR1 = v1 - 2.2, VB + 1.6, z2 + 6.6, z2 + 9.8
roof = MB()
vm = VI + (VO - VI) * 0.34
zm = ZR1 + (ZR0 - ZR1) * 0.34
roofcol = lambda i, k: (("b7c2cf", "9aa0a8")[i % 2], ("5a5f66", "4a4f57")[i % 2], DARK, "3a3c41", "3a3c41", STEEL)[k]
K.sweep(roof, path, [(VI, ZR1), (vm, zm), (VO, ZR0), (VO, ZR0 - 0.7), (vm, zm - 0.6), (VI, ZR1 - 0.5), (VI, ZR1)], roofcol, nrm=nrm)
flags = 0
at = lambda i, v, z: (path[i][0] + nrm[i][0] * v, path[i][1] + nrm[i][1] * v, z)
for i in range(0, NP, 3):
    top = at(i, VB + 1.0, ZR0 + 8.5)
    S.beam(steel, at(i, VB + 1.0, S.G), top, 0.55, STEEL)
    S.beam(steel, at(i, VO, ZR0 + 0.25), at(i, VI + 0.3, ZR1 + 0.25), 0.3, STEEL)
    for f in (0.45, 0.95):
        S.beam(steel, top, at(i, VO + (VI - VO) * f, ZR0 + (ZR1 - ZR0) * f + 0.3), 0.09, STEEL)
    S.beam(steel, top, at(i, VB + 5.5, S.G), 0.09, STEEL)
    if i % 12 == 0:
        flags += 1
        K.flag("DECO_flag_%02d" % flags, top[0], top[1], top[2], 4.0, (side(i)[0], WHITE, side(i)[0]) if flags % 2 else (WHITE, side(i)[2]), rnd, pole_mb=steel)
K.sweep(steel, path, [(VI + 1.2, ZR1 - 0.75), (VI + 1.2, ZR1 - 1.3), (VI + 2.0, ZR1 - 1.3), (VI + 2.0, ZR1 - 0.75)], DARK, nrm=nrm)   # lighting gantry

# lamp banks along the roof edge; the four by the corners light the pitch in game
lights, beams = [], K.UM()
corner = [min(range(NP), key=lambda i, sx=sx, sy=sy: (path[i][0] - sx * (HX - 2.0)) ** 2 + (path[i][1] - sy * (HY + 2.0)) ** 2) for sx in (-1, 1) for sy in (-1, 1)]
for i in range(0, NP, 6):
    c = at(i, VI + 1.6, ZR1 - 2.0)
    K.lamp_head(steel, glow, c, (path[i][0] * 0.25, path[i][1] * 0.25, 0.0), nx=4, ny=2, size=0.8)
for i in corner:
    c = at(i, VI + 1.0, ZR1 - 2.6)
    aim = (path[i][0] * 0.3, path[i][1] * 0.2, 0.0)
    K.lamp_head(steel, glow, c, aim, nx=7, ny=3, size=0.9)
    lights.append(c)
    K.beam_cone(beams, c, aim, 13.0)
beams.build("DECO_beams")

# screens hung under the roof behind each goal
screens = K.UM()
for s in (-1, 1):
    x = s * (HX + 9.5 + VI + 1.4)
    z0 = ZR1 - 8.2
    steel.box(x, x + s * 0.8, -9.4, 9.4, z0 - 0.3, z0 + 6.9, DARK, bevel=0.1)
    for k in range(3):
        K.ad_board(screens, (x - s * 0.03, -9.0), (x - s * 0.03, 9.0), z0 + k * 2.2, z0 + k * 2.2 + 2.2, 5 + k * 7 + (0 if s < 0 else 3), (-s, 0, 0))
    for y in (-7.0, 7.0):
        S.beam(steel, (x + s * 0.4, y, z0 + 6.9), (x + s * 0.4, y, ZR1 - 0.6), 0.2, STEEL)
ribbon.build("DECO_ads_ribbon")
screens.build("DECO_ads_screens")
ads.build("DECO_ads_boards")

# dugouts and the tunnel on the south apron, camera stands on the walkway
props = MB()
for x0 in (-17.0, 7.0):
    props.box(x0, x0 + 10.0, -(HY + 3.7), -(HY + 3.5), S.G, 2.3, "3b4f60", bevel=0)
    props.box(x0, x0 + 10.0, -(HY + 3.7), -(HY + 2.0), 2.3, 2.42, "3b4f60", bevel=0)
    for x in (x0, x0 + 5.0, x0 + 9.85):
        props.box(x, x + 0.15, -(HY + 3.7), -(HY + 2.0), S.G, 2.3, STEEL, bevel=0)
    props.box(x0 + 0.3, x0 + 9.7, -(HY + 3.3), -(HY + 2.8), 0.4, 0.5, side(0)[0] if x0 > 0 else REDS[0], bevel=0)
    for k in range(7):
        CL.spectator(props, x0 + 1.0 + k * 1.3, -(HY + 3.05), 0.5, 0.0, rnd, pose="stand", lod=1, sit=True,
                     look=CL.look(rnd, shirts=(BLUES if x0 > 0 else REDS)))
props.box(-3.0, 3.0, -(HY + 4.3), -(HY + 3.6), S.G, 2.6, "1c1c1e", bevel=0)
for sy in (-1, 1):
    c = at(min(range(NP), key=lambda i: path[i][0] ** 2 + (path[i][1] - sy * 99) ** 2), v1 + 1.0, z1)
    props.box(c[0] - 1.5, c[0] + 1.5, c[1] - 0.9, c[1] + 0.9, c[2], c[2] + 0.25, DARK, bevel=0)
    for k in (-1, 1):
        S.cylz(props, c[0] + k * 0.8, c[1], c[2] + 0.25, c[2] + 1.5, 0.05, 0.05, 5, DARK)
        props.box(c[0] + k * 0.8 - 0.2, c[0] + k * 0.8 + 0.2, c[1] - sy * 0.5 - 0.45, c[1] - sy * 0.5 + 0.45, c[2] + 1.5, c[2] + 1.9, "3a3c41", bevel=0.04)
        CL.spectator(props, c[0] + k * 0.8, c[1] + sy * 0.5, c[2] + 0.25, 180.0 if sy > 0 else 0.0, rnd, pose="stand", lod=1, look=CL.look(rnd, shirts=("18181a",)))

# crowd: people near the pitch in full, the rows behind in boxes
SKINS, HAIRS = CL.SKINS, CL.HAIRS


def team_look(r, s):
    team = REDS if s[0] < 0 else BLUES
    fan = r.random() < 0.62
    return CL.look(r, shirts=team if fan else CL.SHIRTS, scarf=(WHITE if fan and r.random() < 0.35 else None))


def far_look(r, s):
    team = REDS if s[0] < 0 else BLUES
    return (r.choice(team) if r.random() < 0.6 else r.choice(CL.SHIRTS), r.choice(SKINS), r.choice(HAIRS))


near = [s for s in seats_lo if s[5] < 4]
far = [s for s in seats_lo if s[5] >= 4] + seats_up
INFO["crowd"] = K.crowd(near, rnd, team_look, fill=0.62, groups=8, lod=2, poses=("stand", "stand", "clap", "cheer", "wave"))
INFO["crowd_far"] = K.far_crowd(far, rnd, far_look, fill=0.72, groups=6)

bowl.build("DECO_bowl")
K.shade(roof.build("DECO_roof"), 35.0)
steel.build("DECO_steel")
glow.build("DECO_glow_lamps")
props.build("DECO_props")

# ground: apron, plaza, parkland out to the horizon
N = 120
K.terrain_um("DECO_ground_Paving_apron", K.rr_ring(HX + 1.0, HY + 1.0, 11.0, N), K.rr_ring(HX + 9.8, HY + 4.3, 15.3, N), 1, lambda x, y, t: S.G, 4.0)
plaza_in = K.rr_ring(HX + 9.5 + VB, HY + 4.0 + VB, 15.0 + VB, N)
K.terrain_um("DECO_ground_Paving_plaza", plaza_in, K.circle(116.0, N), 3, lambda x, y, t: S.G, 4.0)
hill = lambda x, y, t: S.G + (K.fbm(x, y, 190.0, 3, 2.0) * 9.0 + 4.0) * K.S.smooth((math.hypot(x, y) - 130.0) / 200.0)
K.terrain_um("DECO_ground_Lawn", K.circle(116.0, N), K.circle(640.0, N), 9, hill, 6.0, power=1.5)

park, lampglow, pools = MB(), MB(), K.UM()
for k in range(120):
    a = rnd.uniform(0, math.tau)
    r = rnd.uniform(134.0, 240.0) if k > 44 else rnd.uniform(100.0, 114.0)
    x, y = r * math.cos(a), r * math.sin(a) * (0.92 if k > 44 else 1.0)
    if abs(y) < 36 and abs(x) > 66 and r < 116:
        continue
    K.tree(park, x, y, hill(x, y, 0) - 0.1, rnd.uniform(6.0, 12.0), rnd)
ring = K.circle(124.0, 96)
K.sweep(park, ring, [(-5.0, S.G + 0.06), (5.0, S.G + 0.06)], "333339")
K.sweep(park, ring, [(-5.3, S.G + 0.16), (-5.0, S.G + 0.16)], "b8b8b2")
K.sweep(park, ring, [(5.0, S.G + 0.16), (5.3, S.G + 0.16)], "b8b8b2")
K.sweep(park, ring, [(-0.12, S.G + 0.08), (0.12, S.G + 0.08)], lambda i, k: "f2f2ed" if i % 2 else None)


def lamp(x, y, h=8.0, r=11.0):
    S.cylz(park, x, y, S.G, h, 0.13, 0.08, 5, DARK)
    S.beam(park, (x, y, h), (x * 0.985, y * 0.985, h + 0.2), 0.16, DARK)
    lampglow.box(x * 0.985 - 0.35, x * 0.985 + 0.35, y * 0.985 - 0.35, y * 0.985 + 0.35, h - 0.08, h + 0.1, "f5cc1a", bevel=0)
    K.pool(pools, x * 0.98, y * 0.98, S.G + 0.2, r)


for k in range(32):
    a = math.tau * (k + 0.5) / 32
    lamp(130.0 * math.cos(a), 130.0 * math.sin(a))
for k in range(26):
    a = math.tau * k / 26
    p = K.rr_ring(HX + 9.5 + VB + 9.0, HY + 4.0 + VB + 9.0, 15.0 + VB + 9.0, 26)[k]
    lamp(p[0], p[1], 6.5, 13.0)
CARS = ("d62828", "2a5fa8", "f2f2ed", "18181a", "9aa0a8", "c9cdd2", "f5cc1a", "1a8c40", "3a3c41", "8a4a24")
for sx in (-1, 1):   # car parks at both ends
    for row in range(4):
        x = sx * (HX + 39.0 + row * 8.2 + (2.6 if row % 2 else 0.0))
        for k in range(22):
            if rnd.random() < 0.78:
                K.parked_car(park, x, -30.5 + k * 2.9, S.G, 0.0 if row % 2 else math.pi, rnd.choice(CARS))
K.shade(park.build("DECO_park"), 60.0)
lampglow.build("DECO_glow_street")
pools.build("DECO_beams_pools")

# the city: blocks around the park, towers behind, a skyline strip on the horizon
city, roofs, cityglow = K.UM(), MB(), MB()
for k in range(54):
    a = math.tau * k / 54 + rnd.uniform(-0.04, 0.04)
    far_ring = k % 3 == 0
    r = rnd.uniform(300.0, 420.0) if far_ring else rnd.uniform(165.0, 270.0)
    x, y = r * math.cos(a), r * math.sin(a)
    h = rnd.uniform(60.0, 150.0) if far_ring else rnd.uniform(15.0, 54.0)
    K.tower(city, roofs, x, y, rnd.uniform(18, 34), rnd.uniform(18, 34), h, rnd, z0=hill(x, y, 0) - 3.0, glow=cityglow)
city.build("BLD_facade")
roofs.build("BLD_roofs")
cityglow.build("DECO_glow_beacons")
sky = K.UM()
K.skyline(sky, 600.0, -4.0, 110.0, repeat=4.0)
sky.build("DECO_skyline")

S.finish("Stadium", INFO, lights)
