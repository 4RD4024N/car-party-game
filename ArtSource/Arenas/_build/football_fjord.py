# Football: an ice rink on a snowy floe in a fjord at the blue hour. Hockey glass and LED boards, plank stands under
# snowy roofs, a village with lit windows, pines, drifts and icebergs, an icebreaker, mountains either side, aurora.
# names the builder dresses: DECO_glow_* glow, DECO_aurora_n (own UVs: u along, v up), DECO_searchlight (+ _lens) and DECO_radar turn,
# DECO_penguin_n walk round the boards, MK_LIGHT_n floodlights, MK_HUT_SMOKE_n / MK_SHIP_SMOKE smoke,
# MK_IGLOO_n / MK_SNOWMAN_n / MK_PINE_n / MK_BERG_n take the party props
import sys, os, math, random
from mathutils import Vector, noise as N

BUILD = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, BUILD)
import arena_lib as L
import crowd_lib as CL
import football_shell as S
import football_kit as K
from arena_lib import MB, mk
from football_shell import HX, HY, M, GT, GD, G, RED, BLUE, bx, cylz, beam, oval, sheets, rock

S.snap_palette()
L.new_scene()

SNOW, ICE, ICE2, NAVY, ROCK, ROCK2, WOOD, WARM = "f2f2ed", "bfeafa", "a9c9e8", "1e2e52", "4d4d52", "8b8f93", "6b4a2e", "f5cc1a"
STEEL = "c9cdd2"
T = dict(pitch_a=ICE, pitch_b=ICE2, line=NAVY, wall_low=SNOW, wall_top="f5cc1a", wall_out=ROCK2,
         ramp_red="d91f1f", ramp_blue="1f66d9", goal_red="f0b8c0", goal_blue="a9c9e8", net=SNOW, goal_out=NAVY)
INFO = S.build(T)
K.skin_pitch()
rnd = random.Random(13)
FX_, FY_ = HX + 34.0, HY + 30.0     # the floe
SEA_Z = -1.2
PATH = (HX + GD + GT + 3.9, HY + 3.6, 12.0)   # the penguins' round: half length, half width, corner radius (FootballIceAmbience)
NB = 144
RIN = [math.hypot(*p) for p in K.rr_ring(HX + 1.0, HY + 1.0, 11.0, NB)]


def shore_r(a):
    c, s = math.cos(a), math.sin(a)
    return ((abs(c) / (FX_ + 8.0)) ** 3 + (abs(s) / (FY_ + 8.0)) ** 3) ** (-1.0 / 3.0) * (1.0 + 0.07 * N.noise(Vector((c * 2.5, s * 2.5, 2.0))) + 0.03 * N.noise(Vector((c * 8.0, s * 8.0, 6.0))))


def ground(x, y, t=0.0):
    r, a = math.hypot(x, y), math.atan2(y, x)
    rin = RIN[int(round(a / math.tau * NB)) % NB]
    rs = shore_r(a)
    u = (r - rin) / (rs - rin)
    drift = max(0.0, K.fbm(x, y, 16.0, 3, 4.0) * 1.3 + 0.35) * S.smooth((u - 0.42) / 0.3)
    z = G + drift + 0.05 * K.fbm(x, y, 4.0, 2, 1.0) * S.smooth(u / 0.08)
    if u > 0.93:
        z = z + (SEA_Z - 1.6 - z) * S.smooth((u - 0.93) / 0.09)
    return z


inner = K.rr_ring(HX + 1.0, HY + 1.0, 11.0, NB)
outer = [(1.08 * shore_r(math.tau * i / NB) * math.cos(math.tau * i / NB), 1.08 * shore_r(math.tau * i / NB) * math.sin(math.tau * i / NB)) for i in range(NB)]
K.terrain_um("DECO_ground_Snow", inner, outer, 26, ground, 5.0)
sea_in = [(0.9 * shore_r(math.tau * i / NB) * math.cos(math.tau * i / NB), 0.9 * shore_r(math.tau * i / NB) * math.sin(math.tau * i / NB)) for i in range(NB)]
K.water("WATER_fjord", sea_in, K.circle(1000.0, NB), 14, SEA_Z, lambda x, y: max(0.0, math.hypot(x, y) - shore_r(math.atan2(y, x))), power=2.4, fill=False, waves=0.5)


# mountains down both sides of the fjord, far ones closing its mouths
def mount_in(a):
    c, s = math.cos(a), math.sin(a)
    return (1.0 / math.sqrt((c / 520.0) ** 2 + (s / 165.0) ** 2)) * (1.0 + 0.1 * N.noise(Vector((c * 3.0, s * 3.0, 9.0))))


def mountain(x, y, t):
    a = math.atan2(y, x)
    side = abs(math.sin(a)) ** 0.7
    crest = (120.0 + 150.0 * K.ridge(math.cos(a) * 1.8, math.sin(a) * 1.8, 1.0, 3, 5.0)) * (0.5 + 0.5 * side)
    z = SEA_Z - 3.0 + crest * S.smooth(t / 0.4) ** 0.85 * (1.0 - 0.4 * S.smooth((t - 0.5) / 0.5))
    return z + (46.0 * K.ridge(x, y, 150.0, 4, 2.0) - 12.0 + 12.0 * K.fbm(x, y, 40.0, 3, 3.0)) * S.smooth(t * 4.0)


m_in = [(mount_in(math.tau * i / 168) * math.cos(math.tau * i / 168), mount_in(math.tau * i / 168) * math.sin(math.tau * i / 168)) for i in range(168)]
m_out = [(2.1 * p[0] + 60.0 * math.copysign(1, p[0]), 3.2 * p[1]) for p in m_in]
K.terrain_um("DECO_cliffs", m_in, m_out, 30, mountain, 1.0, power=1.25)

# hockey glass on the boards, LED boards behind, ribs on the goal houses
glass, frames, ads = K.UM(), MB(), K.UM()
K.boards(glass, frames, 5.4, STEEL)
K.ad_ring(ads, start=4)
for s in (-1, 1):
    x1 = s * (HX + GD + GT + 0.1)
    for y in (-7.7, -3.8, 0.0, 3.8, 7.7):
        beam(frames, (x1, y, G), (x1, y, S.GH + GT + 0.1), 0.2, STEEL)
        beam(frames, (s * (HX + 0.3), y, S.GH + GT + 0.1), (x1, y, S.GH + GT + 0.1), 0.2, STEEL)
    frames.box(min(s * (HX + 0.4), x1), max(s * (HX + 0.4), x1), -7.9, 7.9, S.GH + GT + 0.05, S.GH + GT + 0.4, SNOW, bevel=0.1)
glass.build("DECO_boards_glass")
ads.build("DECO_ads_boards")

# plank stands under snowy roofs, the crowd in bobble hats
SY0 = HY + 6.5
stands, glow = MB(), MB()
seats = []
for sy in (1, -1):
    for x0, x1 in ((-(HX - 7.0), -2.5), (2.5, HX - 7.0)):
        y0 = sy * SY0
        seats += K.bleacher(stands, x0, x1, y0, 6, lambda i, r: None if i % 9 == 8 else ("b07a45" if r % 2 else "9a5a3c"), frame_col=WOOD, concrete="7a5a3c", nosing=SNOW)
        yb = y0 + sy * 5.6
        for x in (x0 + 0.3, (x0 + x1) / 2, x1 - 0.3):
            cylz(stands, x, y0 + sy * 0.3, G, 6.2, 0.16, 0.14, 6, WOOD)
            cylz(stands, x, yb, G, 8.4, 0.16, 0.14, 6, WOOD)
            beam(stands, (x, y0 - sy * 0.4, 6.05), (x, yb + sy * 0.5, 8.45), 0.18, WOOD)
        ya, yc = y0 - sy * 0.9, yb + sy * 0.8
        stands.face([(x0 - 0.8, ya, 6.25), (x1 + 0.8, ya, 6.25), (x1 + 0.8, yc, 8.85), (x0 - 0.8, yc, 8.85)], SNOW, hint=(0, 0, 1))
        stands.face([(x0 - 0.8, ya, 5.95), (x1 + 0.8, ya, 5.95), (x1 + 0.8, yc, 8.55), (x0 - 0.8, yc, 8.55)], "5e4a36", hint=(0, 0, -1))
        stands.face([(x0 - 0.8, ya, 5.95), (x1 + 0.8, ya, 5.95), (x1 + 0.8, ya, 6.25), (x0 - 0.8, ya, 6.25)], SNOW, hint=(0, -sy, 0))
        for k in range(int((x1 - x0) / 0.9)):   # icicles and a string of lamps along the eave
            x = x0 + 0.4 + k * 0.9
            if k % 3:
                stands.face([(x - 0.07, ya, 5.95), (x + 0.07, ya, 5.95), (x, ya, 5.95 - rnd.uniform(0.25, 0.7))], ICE, hint=(0, -sy, 0))
            else:
                glow.box(x - 0.1, x + 0.1, ya - 0.1, ya + 0.1, 5.7, 5.9, WARM, bevel=0)
        for x in (x0 - 2.2, x1 + 2.2):   # braziers at the ends
            if abs(x) > 6:
                cylz(stands, x, y0 + sy * 2.0, G, 1.0, 0.35, 0.5, 8, "2b2d33")
                glow.loft([[(x + 0.4 * math.cos(math.tau * j / 6), y0 + sy * 2.0 + 0.4 * math.sin(math.tau * j / 6), 1.0) for j in range(6)],
                           [(x + 0.03 * math.cos(math.tau * j / 6), y0 + sy * 2.0 + 0.03 * math.sin(math.tau * j / 6), 2.1) for j in range(6)]], ["f2801a", WARM])
PARKA = ("d62828", "2a5fa8", "f5cc1a", "f2f2ed", "1a8c40", "16223a", "9e402e", "40335a", "f2801a")


def look(r, s):
    return CL.look(r, shirts=PARKA, hat=["d91f1f", "1f47b8", "f5cc1a", SNOW], scarf=(None, SNOW, "d62828", "2a5fa8"))


INFO["crowd"] = K.crowd(seats, rnd, look, fill=0.62, groups=6, lod=2, poses=("stand", "stand", "cheer", "wave", "clap"))
flags = 0
for sx in (-1, 1):
    for sy in (-1, 1):
        flags += 1
        K.flag("DECO_flag_%02d" % flags, sx * (HX + 13.0), sy * (M + 6.0), G, 9.0, (("d62828", SNOW) if sx < 0 else ("2a5fa8", SNOW)), rnd, pole_mb=stands, w=2.8, hh=1.7)
stands.build("DECO_stands")

# the village on the far shore of the floe: cabins with lit windows, a chapel, lamp posts
cab, pools = MB(), K.UM()


def cabin(x, y, w, d, h, col, smoke=0):
    z = ground(x, y) - 0.3
    cab.box(x - w / 2, x + w / 2, y - d / 2, y + d / 2, z, z + h, col, bevel=0)
    for k in range(int(h / 0.5)):
        beam(cab, (x - w / 2 - 0.15, y - d / 2 - 0.02, z + 0.3 + k * 0.5), (x + w / 2 + 0.15, y - d / 2 - 0.02, z + 0.3 + k * 0.5), 0.08, "5e3419")
    rh = w * 0.42
    for sx in (-1, 1):
        cab.face([(x, y - d / 2 - 0.6, z + h + rh), (x, y + d / 2 + 0.6, z + h + rh), (x + sx * (w / 2 + 0.7), y + d / 2 + 0.6, z + h - 0.25), (x + sx * (w / 2 + 0.7), y - d / 2 - 0.6, z + h - 0.25)], SNOW, hint=(sx, 0, 1))
        cab.face([(x, y - d / 2 - 0.6, z + h + rh - 0.3), (x, y + d / 2 + 0.6, z + h + rh - 0.3), (x + sx * (w / 2 + 0.7), y + d / 2 + 0.6, z + h - 0.5), (x + sx * (w / 2 + 0.7), y - d / 2 - 0.6, z + h - 0.5)], "5e4a36", hint=(-sx, 0, -1))
    for sy in (-1, 1):
        cab.face([(x - w / 2, y + sy * d / 2, z + h), (x + w / 2, y + sy * d / 2, z + h), (x, y + sy * d / 2, z + h + rh - 0.1)], col, hint=(0, sy, 0))
        cab.face([(x - w / 2 - 0.7, y + sy * (d / 2 + 0.6), z + h - 0.5), (x, y + sy * (d / 2 + 0.6), z + h + rh - 0.3), (x, y + sy * (d / 2 + 0.6), z + h + rh), (x - w / 2 - 0.7, y + sy * (d / 2 + 0.6), z + h - 0.25)], SNOW, hint=(0, sy, 0))
        cab.face([(x + w / 2 + 0.7, y + sy * (d / 2 + 0.6), z + h - 0.5), (x, y + sy * (d / 2 + 0.6), z + h + rh - 0.3), (x, y + sy * (d / 2 + 0.6), z + h + rh), (x + w / 2 + 0.7, y + sy * (d / 2 + 0.6), z + h - 0.25)], SNOW, hint=(0, sy, 0))
    for wx in (-w * 0.3, w * 0.16):
        glow.face([(x + wx, y - d / 2 - 0.04, z + 1.2), (x + wx + 1.0, y - d / 2 - 0.04, z + 1.2), (x + wx + 1.0, y - d / 2 - 0.04, z + 2.2), (x + wx, y - d / 2 - 0.04, z + 2.2)], WARM, hint=(0, -1, 0))
        cab.box(x + wx - 0.1, x + wx + 1.1, y - d / 2 - 0.1, y - d / 2 - 0.03, z + 1.05, z + 1.2, SNOW, bevel=0)
    for sx in (-1, 1):
        glow.face([(x + sx * (w / 2 + 0.04), y - 0.5, z + 1.2), (x + sx * (w / 2 + 0.04), y + 0.5, z + 1.2), (x + sx * (w / 2 + 0.04), y + 0.5, z + 2.2), (x + sx * (w / 2 + 0.04), y - 0.5, z + 2.2)], WARM, hint=(sx, 0, 0))
    cab.box(x - 0.45, x + 0.45, y - d / 2 - 0.09, y - d / 2, z, z + 2.0, "45331f", bevel=0)
    cx, cy = x + w * 0.25, y + d * 0.15
    cab.box(cx - 0.35, cx + 0.35, cy - 0.35, cy + 0.35, z + h, z + h + rh + 0.9, ROCK, top=SNOW, bevel=0)
    if smoke:
        mk("MK_HUT_SMOKE_%d" % smoke, (cx, cy, z + h + rh + 1.0))


smoke = 0
for k, (x, y, w, d, h, col) in enumerate(((-58, 44, 7, 5.5, 3.2, "a82a22"), (-46, 49, 6, 5, 3.0, "8a4a24"), (-32, 51.5, 7, 5, 3.2, "c9661a"), (-14, 52.5, 6, 5, 3.0, "a82a22"),
                                          (16, 52.5, 7, 5.5, 3.2, "2a5fa8"), (32, 51.5, 6, 5, 3.0, "a82a22"), (47, 49, 7, 5, 3.2, "8a4a24"), (59, 43, 6, 5, 3.0, "c9661a"))):
    smoke += 1 if k % 2 == 0 else 0
    cabin(x, y, w, d, h, col, smoke if k % 2 == 0 else 0)
chx, chy = 1.0, 53.5   # chapel
cz = ground(chx, chy) - 0.3
cabin(chx, chy + 3.0, 6.0, 9.0, 4.2, SNOW)
cab.box(chx - 1.6, chx + 1.6, chy - 3.2, chy - 0.2, cz, cz + 9.0, SNOW, bevel=0)
cab.loft([[(chx + sx * 1.9, chy - 1.7 + sy * 1.9, cz + 9.0) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))], [(chx, chy - 1.7, cz + 15.5)] * 4], ["2f4468", "1e2e52"])
glow.face([(chx - 0.4, chy - 3.24, cz + 5.6), (chx + 0.4, chy - 3.24, cz + 5.6), (chx + 0.4, chy - 3.24, cz + 7.6), (chx - 0.4, chy - 3.24, cz + 7.6)], WARM, hint=(0, -1, 0))
for k in range(16):
    a = math.tau * k / 16
    x, y = (FX_ - 9.0) * math.cos(a), (FY_ - 6.5) * math.sin(a)
    if abs(y) < 16 or (abs(x) < HX - 5 and abs(y) < HY + 13):
        continue
    z = ground(x, y) - 0.2
    cylz(cab, x, y, z, z + 4.6, 0.09, 0.07, 5, "2b2d33")
    glow.box(x - 0.22, x + 0.22, y - 0.22, y + 0.22, z + 4.6, z + 5.0, WARM, bevel=0)
    cab.face([(x - 0.35, y - 0.35, z + 5.0), (x + 0.35, y - 0.35, z + 5.0), (x, y, z + 5.35)], "2b2d33", hint=(0, -1, 1))
    cab.face([(x + 0.35, y - 0.35, z + 5.0), (x + 0.35, y + 0.35, z + 5.0), (x, y, z + 5.35)], "2b2d33", hint=(1, 0, 1))
    cab.face([(x + 0.35, y + 0.35, z + 5.0), (x - 0.35, y + 0.35, z + 5.0), (x, y, z + 5.35)], "2b2d33", hint=(0, 1, 1))
    cab.face([(x - 0.35, y + 0.35, z + 5.0), (x - 0.35, y - 0.35, z + 5.0), (x, y, z + 5.35)], "2b2d33", hint=(-1, 0, 1))
    K.pool(pools, x, y, z + 0.35, 8.0)
cab.build("DECO_cabins")
pools.build("DECO_beams_pools")

# drifts and ice blocks on the floe, bergs in the water, pine cards along the shore
drifts = MB()
for k in range(40):
    a = rnd.uniform(0, math.tau)
    r = shore_r(a) * rnd.uniform(0.7, 0.97)
    x, y = r * math.cos(a), r * math.sin(a)
    if abs(x) < HX - 1 and abs(y) < HY + 14:
        continue
    K.boulder(drifts, (x, y, ground(x, y) - 0.2), rnd.uniform(1.6, 3.6), (SNOW,), seed=k, squash=(1.3, 1.0, 0.4), rough=0.3, sub=2)
for k in range(26):
    a = rnd.uniform(0, math.tau)
    r = shore_r(a) + rnd.uniform(4.0, 70.0)
    x, y = r * math.cos(a), r * math.sin(a) * 0.8
    sz = rnd.uniform(1.5, 6.0)
    K.boulder(drifts, (x, y, SEA_Z + sz * 0.15), sz, (ICE, ICE2, "8cbfe6"), seed=50 + k, squash=(1.2, 1.0, rnd.uniform(0.35, 0.9)), rough=0.45, sub=2, top=SNOW, top_at=0.75)
K.shade(drifts.build("DECO_drifts"), 180.0)
cards = K.UM()
for k in range(70):
    a = rnd.uniform(0, math.tau)
    r = shore_r(a) * rnd.uniform(0.72, 0.95)
    x, y = r * math.cos(a), r * math.sin(a)
    if (abs(x) < HX + 1 and abs(y) < HY + 15) or (abs(y) < 14):
        continue
    K.pine_cards(cards, x, y, ground(x, y) - 0.4, rnd.uniform(6.0, 12.0), rnd)
for k in range(150):   # woods at the mountains' feet
    i, t = rnd.randrange(168), rnd.uniform(0.05, 0.2)
    x, y = m_in[i][0] + (m_out[i][0] - m_in[i][0]) * t ** 1.25, m_in[i][1] + (m_out[i][1] - m_in[i][1]) * t ** 1.25
    K.pine_cards(cards, x, y, mountain(x, y, t) - 1.5, rnd.uniform(14.0, 24.0), rnd)
cards.build("DECO_pinecards")

# floodlight masts at the four corners
masts = MB()
lights, beams = [], K.UM()
for sx in (-1, 1):
    for sy in (-1, 1):
        px, py = sx * (HX + 13.0), sy * (HY + 13.5)
        K.truss(masts, (px, py, G), (px, py, 17.0), 0.7, ROCK2, chord=0.09)
        c = (px * 0.985, py * 0.97, 17.6)
        aim = (px * 0.3, py * 0.2, 0.0)
        K.lamp_head(masts, glow, c, aim, nx=5, ny=2, size=0.8)
        lights.append(c)
        K.beam_cone(beams, c, aim, 11.0)
masts.build("DECO_masts")
frames.build("DECO_frames")
beams.build("DECO_beams")
glow.build("DECO_glow_lamps")

# icebreaker moored off the near side
SHX, SHY = 8.0, -(FY_ + 40.0)
mb, glow = MB(), MB()


def deck(z, w, bow, stern):
    return [(SHX + stern, SHY - w, z), (SHX + bow - 9, SHY - w, z), (SHX + bow, SHY, z), (SHX + bow - 9, SHY + w, z), (SHX + stern, SHY + w, z)]


mb.loft([deck(4.5, 6.0, 30, -26), deck(SEA_Z - 1, 4.6, 26, -24)], ["a82a22"])
mb.face(deck(4.5, 6.0, 30, -26), ROCK2, hint=(0, 0, 1))
bx(mb, SHX - 18, SHX + 2, SHY - 4.4, SHY + 4.4, 4.5, 9.5, SNOW, skip=("bottom",))
bx(mb, SHX - 14, SHX - 1, SHY - 3.6, SHY + 3.6, 9.5, 13.0, SNOW, top=ROCK2, skip=("bottom",))
for k in range(6):
    x = SHX - 13.2 + 2.0 * k
    glow.face([(x, SHY + 3.63, 10.6), (x + 1.3, SHY + 3.63, 10.6), (x + 1.3, SHY + 3.63, 11.9), (x, SHY + 3.63, 11.9)], WARM, hint=(0, 1, 0))
for k in range(8):
    x = SHX - 17.0 + 2.3 * k
    glow.face([(x, SHY + 4.43, 6.3), (x + 0.9, SHY + 4.43, 6.3), (x + 0.9, SHY + 4.43, 7.2), (x, SHY + 4.43, 7.2)], WARM, hint=(0, 1, 0))
cylz(mb, SHX - 15, SHY, 9.5, 17.5, 1.9, 1.6, 10, "f2801a", top=NAVY)
mk("MK_SHIP_SMOKE", (SHX - 15, SHY, 17.8))
cylz(mb, SHX - 4, SHY, 13.0, 19.0, 0.16, 0.12, 6, ROCK2)
bx(mb, SHX + 6, SHX + 7, SHY - 0.5, SHY + 0.5, 4.5, 9.0, "f2801a", skip=("bottom",))
beam(mb, (SHX + 6.5, SHY, 9.0), (SHX + 18, SHY, 12.0), 0.4, "f2801a")
mb.build("DECO_ship")
glow.build("DECO_glow_ship")

mb = MB()
bx(mb, -1.6, 1.6, -0.12, 0.12, 0.0, 0.5, SNOW)
cylz(mb, 0, 0, -0.5, 0.0, 0.12, 0.12, 6, ROCK2)
mb.build("DECO_radar", loc=(SHX - 4, SHY, 19.5))

mb = MB()
cylz(mb, 0, 0, 0.0, 0.5, 0.18, 0.18, 6, ROCK2)
bx(mb, -0.55, 0.55, -0.6, 0.6, 0.5, 1.6, NAVY)
lamp = mb.build("DECO_searchlight", loc=(SHX - 8, SHY + 1.5, 13.0))
mb = MB()
# toward the pitch (+Y from the ship)
mb.face([(-0.45, 0.62, 0.6), (0.45, 0.62, 0.6), (0.45, 0.62, 1.5), (-0.45, 0.62, 1.5)], SNOW, hint=(0, 1, 0))
mb.build("DECO_glow_searchlight_lens", parent=lamp)

# penguins: nose toward -Y, feet on the origin
for k in range(6):
    mb = MB()
    cylz(mb, 0, 0, 0.06, 0.95, 0.34, 0.3, 8, "29292e")
    cylz(mb, 0, 0, 0.95, 1.3, 0.3, 0.14, 8, "29292e")
    mb.face([(-0.2, -0.345, 0.12), (0.2, -0.345, 0.12), (0.24, -0.33, 0.9), (-0.24, -0.33, 0.9)], SNOW, hint=(0, -1, 0))
    mb.face([(-0.07, -0.26, 1.08), (0.07, -0.26, 1.08), (0, -0.5, 1.02)], "f2801a", hint=(0, 0, 1))
    mb.face([(-0.07, -0.26, 1.06), (0, -0.5, 1.0), (0.07, -0.26, 1.06)], "f2801a", hint=(0, 0, -1))
    for sx in (-1, 1):
        bx(mb, sx * 0.2 - 0.1, sx * 0.2 + 0.1, -0.42, -0.05, 0.0, 0.06, "f2801a")
        mb.face([(sx * 0.35, -0.05, 0.85), (sx * 0.35, 0.1, 0.85), (sx * 0.47, 0.03, 0.3)], "29292e", hint=(sx, 0, 0))
        mb.face([(sx * 0.345, -0.05, 0.85), (sx * 0.465, 0.03, 0.3), (sx * 0.345, 0.1, 0.85)], "29292e", hint=(-sx, 0, 0))
    mb.build("DECO_penguin_%d" % (k + 1), loc=(PATH[0], -6 + 2.0 * k, G))

# aurora: three curtains high over the far wall and the mouths
for k, (a0, a1, r, z0, z1) in enumerate(((35, 150, 330, 95, 210), (150, 215, 380, 120, 240), (-20, 40, 400, 110, 220))):
    quads = []
    N = 18
    pts = []
    for i in range(N + 1):
        a = math.radians(a0 + (a1 - a0) * i / N)
        rr = r + 22 * math.sin(i * 0.9 + k)
        pts.append((rr * math.cos(a), rr * math.sin(a) * 0.8))
    for i in range(N):
        (xa, ya), (xb, yb) = pts[i], pts[i + 1]
        quads.append(([(xa, ya, z0), (xb, yb, z0), (xb, yb, z1), (xa, ya, z1)], [(3.0 * i / N, 0), (3.0 * (i + 1) / N, 0), (3.0 * (i + 1) / N, 1), (3.0 * i / N, 1)],
                      (-xa, -ya, 0)))
    S.uv_mesh("DECO_aurora_%d" % (k + 1), quads)

# places for the party props
for k, (x, y, yaw) in enumerate(((-HX - 20, -10, 80), (HX + 21, 12, 250), (-HX - 16, 20, 130), (HX + 17, -19, 300))):
    mk("MK_IGLOO_%d" % (k + 1), (x, y, G), yaw)
for k, (x, y, yaw) in enumerate(((-(HX - 2), HY + 9, 180), (HX - 2, -HY - 9, 0), (-HX - 15, -19, 60), (HX + 15, 18, 240))):
    mk("MK_SNOWMAN_%d" % (k + 1), (x, y, G), yaw)
pr = random.Random(41)
for k in range(16):
    a = 2 * math.pi * k / 16 + pr.uniform(-0.12, 0.12)
    c, s = math.copysign(abs(math.cos(a)) ** 0.6, math.cos(a)), math.copysign(abs(math.sin(a)) ** 0.6, math.sin(a))
    x, y = (FX_ - 4.0) * c, (FY_ - 3.0) * s
    if (abs(x - SHX) < 30 and y < 0 and abs(y) > FY_ - 8) or (y > HY + 6 and abs(x) < HX + 23):
        continue
    mk("MK_PINE_%d" % (k + 1), (x, y, G), pr.uniform(0, 360))
for k, (x, y, yaw, sc) in enumerate(((-150, 70, 15, 1.3), (160, -80, 70, 1.0), (-260, -40, 130, 1.6), (240, 60, 200, 1.2), (-90, -120, 40, 1.0), (330, -20, 100, 1.8))):
    mk("MK_BERG_%d" % (k + 1), (x, y, SEA_Z - 0.3), yaw, (sc, sc, sc))

INFO["penguin_path"] = PATH
S.finish("Fjord", INFO, lights)
