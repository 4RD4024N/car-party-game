# YARIŞ map 4: "İskoç Yaylaları" (MapPlan 3.4.4) - a whole-scene model, exported to Assets/_Game/Art/Arenas/RaceHighland.fbx
# and assembled into Map_Race_Highland by PrototypeBuilder.RaceHighland.cs. Its centre line goes to RaceHighland.path.json.
#
# Misty Scottish highlands in the early morning: purple heather, a loch, a ruined castle, stone bridges, sheep.
# A figure-8 with one crossing, at the model's origin, and one lap of it passes that spot twice:
#   lochside straight east -> north UNDER the viaduct's main arch (x = 0, road z 5) -> climbs to the castle, a narrow chicane
#   through the gatehouse and the courtyard, out by the east breach -> round the east side and down -> west OVER the viaduct
#   (y = 0, deck z 16, 11 m over the lower road) -> down the moor's long left-hander back to the loch.
#
# The crossing and RaceMode: the mode looks the car up on the path by flat distance, but only on the leg between its last
# gate and its next one (RaceMode.ClosestOnLeg), and a reset goes back to the last gate. So no gate stands within 90 m of the
# crossing, and the legs are cut so each holds one pass of it (lowS -> lowN, g_far -> g_west): the other road is never a candidate.
#
# Edges: stone walls 1.2 m (SOLID_) with invisible rails to 3 m (COL_) along every metre of road, parapets 1.4 m with rails to
# 4 m on the viaduct. The ground is a look (DECO_, as on the other tracks): whoever still gets out falls through it to MK_FALL_Y,
# 10 m under the lowest road, and RaceMode puts them back at their last gate.
#
# Prefixes (PrototypeBuilder.SetupPrefixedObjects): ROAD_/SOLID_ mesh colliders, COL_ invisible colliders, DECO_ and WATER_ static
# looks, MOV_/GLOW_ no collider (RaceHighlandRig moves them), MK_ empties. Blender X = Unity x, Y = Unity z, marker -Y = forward.
#
# Run: blender -b --factory-startup --python ArtSource/Maps/_build/RaceHighland.py
import sys, os, math, random, json
import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import arena_lib as L
import sumo_lib as S
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Tracks", "_build"))
from track_lib2 import TrackXY, Builder, build_trees, cast, np

MB, mk, face_dir_deg = L.MB, L.mk, L.face_dir_deg
OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas", "RaceHighland.fbx")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "RaceHighland.blend")
REPORT = os.path.join(HERE, "RaceHighland_report.json")
OUT_PATH = os.path.join(HERE, "RaceHighland.path.json")

# ---- palette: the nearest cell there is, never a new one
_orig = L.cell_of
_snap, _pal = {}, []


def near(h):
    h = h.lower().lstrip("#")
    if h in _snap:
        return _snap[h]
    if not _pal:
        for cy in range(16):
            for cx in range(16):
                r, g, b, a = L._cellpx(cx, cy)
                _pal.append(("%02x%02x%02x" % (r, g, b), (r, g, b)))
    rgb = tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))
    best = min(_pal, key=lambda e: sum((e[1][k] - rgb[k]) ** 2 for k in range(3)))
    _snap[h] = best[0]
    return best[0]


L.cell_of = lambda h: _orig(near(h))
L.new_scene()
UP, DOWN = (0, 0, 1), (0, 0, -1)
rnd = random.Random(1746)

# ---- colours (palette cells by surface, see the brief)
STONE = ["7c7f76", "8a8a85", "8c8578", "8a8270"]
STONE_DARK, STONE_PALE, STONE_TOP = "585c54", "b5ad98", "9e9e98"
ROCK = ["5b5146", "665c52", "7d746a", "8d8478"]
GRASS = ["4c7a38", "4d5c2b", "3f4d33", "4a7838", "5b9040"]
HEATHER = ["5a4a7a", "40335a", "7a4fc9", "5a4a7a", "9a7fd6"]
PEAT, GRAVEL = "4c4729", "8c806b"
ASPH, ASPH2, LINE, DASH = "3b3b40", "33373d", "d9d9d3", "cfc8b6"
COBBLE, COBBLE2 = "8c8578", "8a8270"
WOOD, WOOD_DARK, WOOD_PALE = "6b4a2e", "38261a", "7a5a3c"
THATCH, THATCH2 = "b8a56a", "8e7f4c"
CREAM, WOOL, SOOT = "cfc8b6", "f0ece0", "2c2e33"
LOCH_A, LOCH_B = "4f7fb0", "3d5485"
TARTAN_R, TARTAN_G, TARTAN_B, TARTAN_Y = "a82a22", "3e8a48", "1e2e52", "fad940"
PINE_BARK, PINE_A, PINE_B = "6a4a28", "2f4a2b", "335c29"
LAMP = "ffe27a"
SKIN = "fadbbd"

WATER_Z = -2.2
SH = 1.0            # the road's shoulder either side
MARGIN = 1.1        # the ground under the road (past what its banking takes off the low edge)
VIADUCT_X = 30.0    # abutments at x = +-30
FALL_DEPTH = 10.0

# name, x, y, height, width (None: no control here)
CTRL = [
    ("start", -360, -330, 1.0, 16),
    ("", -260, -330, 1.0, None),
    ("", -160, -330, 1.0, None),
    ("", -60, -330, 1.0, 16),
    ("", 20, -328, 1.0, None),
    ("bend1", 72, -300, 1.4, 14),
    ("", 88, -248, 2.4, None),
    ("", 62, -192, 3.6, None),
    ("", 18, -150, 4.4, 14),
    ("lowS", 0, -105, 5.0, 12),
    ("", 0, -60, 5.0, 12),
    ("cl0", 0, -20, 5.0, 12),
    ("cl1", 0, 20, 5.0, 12),
    ("", 0, 60, 5.0, 12),
    ("lowN", 0, 105, 7.5, 13),
    ("", 8, 160, 12.0, 14),
    ("", 30, 225, 18.0, None),
    ("g_climb", 70, 275, 23.0, 14),
    ("", 115, 303, 27.5, 12),
    ("chi1", 150, 300, 30.5, 9),
    ("chi2", 178, 318, 32.5, 8),
    ("", 200, 340, 33.5, 8),
    ("gate0", 215, 342, 34.0, 8),
    ("gate1", 245, 342, 34.5, 8),
    ("", 260, 342, 34.8, 8),
    ("court", 288, 356, 35.2, 8),
    ("", 318, 344, 35.6, 9),
    ("breach", 345, 330, 36.0, 10),
    ("g_post", 390, 303, 36.0, 13),
    ("", 435, 250, 35.0, 14),
    ("east", 455, 190, 33.0, None),
    ("", 440, 120, 30.0, None),
    ("", 385, 70, 27.5, None),
    ("", 320, 35, 25.0, 14),
    ("g_far", 250, 10, 22.5, 12),
    ("", 190, 2, 20.5, 9),
    ("", 120, 0, 18.4, 9),
    ("vE", 75, 0, 17.4, 9),
    ("ch0", 30, 0, 16.6, 9),
    ("ch1", -30, 0, 15.5, 9),
    ("vW", -75, 0, 14.6, 9),
    ("", -120, 0, 13.6, 9),
    ("g_west", -190, -5, 11.8, 12),
    ("", -265, -25, 9.6, 14),
    ("", -340, -60, 7.2, None),
    ("", -415, -110, 5.0, None),
    ("g_turn", -475, -180, 3.2, None),
    ("", -510, -255, 1.9, None),
    ("", -495, -310, 1.2, 15),
    ("", -440, -330, 1.0, 16),
]
GATES = ["start", "bend1", "lowS", "lowN", "g_climb", "g_post", "east", "g_far", "g_west", "g_turn"]

# The burn: from the moor down under the high road, across the lobe and under the lochside straight into the loch.
BURN = [(-305, 160, 16.0), (-285, 70, 9.5), (-268, -26, 5.4), (-262, -110, 3.6), (-235, -190, 1.8), (-222, -270, 0.2),
        (-215, -330, -2.0), (-212, -385, -2.4)]
# Fenced paddocks (centre, fence radius) with their sheep, and the crofts beside them.
PADDOCKS = [("A", -120.0, -285.0, 14.0, 5), ("B", 52.0, 135.0, 14.0, 4), ("C", -205.0, -52.0, 14.0, 5), ("D", 392.0, 128.0, 14.0, 4)]
CROFTS = [(-160.0, -262.0, 0.5), (70.0, 165.0, 2.3), (-168.0, -60.0, -1.1), (402.0, 165.0, 1.6)]
STONES = (-425.0, -235.0, 15.0)   # the ring of standing stones in the west turn
INFO = {}


def smooth(e0, e1, v):
    t = np.clip((v - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def make_track():
    pts = [(c[1], c[2]) for c in CTRL]
    t0 = TrackXY(pts, [(0, 0)], [(0, 16)])
    # Each control point's arc length in driving order, never by nearest over the whole lap: two roads share the crossing.
    Sc, at = [], 0
    for c in CTRL:
        window = [(at + q) % t0.N for q in range(0, 500)]
        best = min(window, key=lambda i: (t0.x[i] - c[1]) ** 2 + (t0.y[i] - c[2]) ** 2)
        Sc.append(best * t0.ds)
        at = best
    z_ctrl = [(Sc[i] / t0.L, c[3]) for i, c in enumerate(CTRL) if c[3] is not None]
    w_ctrl = [(Sc[i] / t0.L, c[4]) for i, c in enumerate(CTRL) if c[4] is not None]
    tr = TrackXY(pts, z_ctrl, w_ctrl, bank_max=5.0, bank_gain=420.0, zsig=14.0, wsig=9.0)
    n = {c[0]: Sc[i] for i, c in enumerate(CTRL) if c[0]}
    n["cross_low"] = 0.5 * (n["cl0"] + n["cl1"])
    n["cross_high"] = 0.5 * (n["ch0"] + n["ch1"])
    # No banking at the crossing and through the castle: the stonework is level across.
    keep = np.ones(tr.N)
    for a, b in ((n["lowS"], n["lowN"]), (n["vE"] + 20, n["vW"] - 20), (n["chi1"] - 15, n["breach"] + 15)):
        d = np.maximum(a - tr.s, tr.s - b)
        keep = np.minimum(keep, smooth(0.0, 25.0, d))
    tr.bank = tr.bank * keep
    return tr, n


tr, NM = make_track()
b = Builder(tr, "RaceHighland", sh=SH, colors=dict(asphalt=ASPH, asphalt2=ASPH2, line=LINE, center=DASH, shoulder=GRAVEL, kerb1="9e2e24", kerb2="f0e6d0"))
L_ = tr.L
hw = lambda i: tr.w[i % tr.N] / 2
c0 = lambda i: hw(i) + SH - 0.05   # the walls' inner face: the road runs just under it
S_HIGH, S_LOW = NM["cross_high"], NM["cross_low"]
S_GATE = 0.5 * (NM["gate0"] + NM["gate1"])
GATE_X, GATE_Y = 230.0, 342.0
ZGATE = float(tr.z[tr.idx(S_GATE)])
ZLOW = float(tr.z[tr.idx(S_LOW)])


def zdeck(x):
    # the deck runs west (x falling as s grows), dead straight between the control points
    return float(tr.z[tr.idx(S_HIGH - x)])


def s_near(x, y, s0, s1):
    idx = [tr.idx(s0 + q) for q in range(int(s1 - s0))]
    return min(idx, key=lambda i: (tr.x[i] - x) ** 2 + (tr.y[i] - y) ** 2) * tr.ds


# =====================================================================================================================
# The ground
# =====================================================================================================================
def wave(x, y):
    return (np.sin(x / 113.0 + 0.7) * np.cos(y / 151.0 + 0.2) * 5.0 + np.sin((x - y) / 67.0) * 3.0 + np.sin(x / 23.0 + y / 31.0) * 1.3
            + np.cos(x / 41.0 - y / 19.0) * 0.8)


def base_height(x, y):
    h = 7.0 + wave(x, y)
    h = h + 12.0 * np.exp(-((x - 200.0) ** 2 + (y - 150.0) ** 2) / 150.0 ** 2)     # the rise inside the east lobe
    h = h + 30.0 * np.exp(-((x - 285.0) ** 2 + (y - 375.0) ** 2) / 110.0 ** 2)     # the castle's knoll
    h = h + 80.0 * smooth(400.0, 840.0, y) + 70.0 * smooth(500.0, 920.0, x) + 80.0 * smooth(-560.0, -960.0, x)
    shore = -345.0 + 12.0 * np.sin(x / 83.0) + 5.0 * np.sin(x / 29.0)
    h = h + (-7.0 - h) * smooth(shore, shore - 50.0, y)                            # the loch's bed
    far = -690.0 + 30.0 * np.sin(x / 140.0)
    h = h + (42.0 + 12.0 * np.sin(x / 97.0) - h) * smooth(far, far - 110.0, y)     # the far shore's hills
    isl = np.exp(-((x + 100.0) ** 2 + (y + 530.0) ** 2) / 34.0 ** 2)
    h = h + (5.0 - h) * smooth(0.28, 0.5, isl)                                     # the island
    return h


def road_arrays(step=3):
    idx = np.arange(0, tr.N, step)
    re = tr.w[idx] / 2 + SH + 0.7
    rx, ry, rz = tr.x[idx], tr.y[idx], tr.z[idx] - np.abs(np.tan(tr.bank[idx])) * re
    on_span = (np.abs((idx * tr.ds) - S_HIGH) < VIADUCT_X + 1.0)     # no embankment under the viaduct: the lower road goes through
    return rx, ry, rz, re, on_span


def clamp_to_roads(X, Y, H):
    """Terrain stays under every road (hard) and near the road's height beside it (soft); the lower limit is lifted under
    the viaduct's span, so the ground opens round the lower road."""
    rx, ry, rz, re, on_span = road_arrays()
    K_UP, K_DN, REACH = 0.5, 0.6, 110.0
    up = np.full(H.shape, 1e9)
    lo = np.full(H.shape, -1e9)
    for k in range(len(rx)):
        dx, dy = X - rx[k], Y - ry[k]
        near_ = (np.abs(dx) < REACH) & (np.abs(dy) < REACH)
        if not near_.any():
            continue
        d = np.hypot(dx[near_], dy[near_])
        e = np.maximum(0.0, d - re[k])
        zr = rz[k] - MARGIN
        up[near_] = np.minimum(up[near_], zr + K_UP * e)
        if not on_span[k]:
            lo[near_] = np.maximum(lo[near_], zr - K_DN * e)
    return up, lo


def build_ground():
    xs = np.concatenate([np.arange(-1060.0, -660.0, 40.0), np.arange(-660.0, 600.0, 10.0), np.arange(600.0, 1041.0, 40.0)])
    ys = np.concatenate([np.arange(-1000.0, -640.0, 40.0), np.arange(-640.0, -480.0, 20.0), np.arange(-480.0, 500.0, 10.0), np.arange(500.0, 901.0, 40.0)])
    X, Y = np.meshgrid(xs, ys)
    H0 = base_height(X, Y)
    up, lo = clamp_to_roads(X, Y, H0)
    H = np.minimum(up, np.maximum(lo, H0))
    # level beds for the paddocks, crofts and the stones (the sheep walk at one height)
    flats = [(p[1], p[2], p[3] + 3.0) for p in PADDOCKS] + [(c[0], c[1], 7.0) for c in CROFTS] + [(STONES[0], STONES[1], STONES[2] + 4.0)]
    levels = []
    for fx, fy, fr in flats:
        d = np.hypot(X - fx, Y - fy)
        i = np.unravel_index(np.argmin(d), d.shape)
        lvl = float(H[i])
        t = smooth(fr, fr + 12.0, d)
        H = lvl + (H - lvl) * t
        levels.append(lvl)
    H = np.minimum(H, up)
    # the burn's channel
    px, py, pz = [p[0] for p in BURN], [p[1] for p in BURN], [p[2] for p in BURN]
    for k in range(len(BURN) - 1):
        ax, ay, az, bx, by, bz = px[k], py[k], pz[k], px[k + 1], py[k + 1], pz[k + 1]
        vx, vy = bx - ax, by - ay
        t = np.clip(((X - ax) * vx + (Y - ay) * vy) / (vx * vx + vy * vy), 0.0, 1.0)
        d = np.hypot(X - (ax + vx * t), Y - (ay + vy * t))
        wz = az + (bz - az) * t
        H = np.minimum(H, wz - 0.5 + 0.45 * np.maximum(0.0, d - 7.0))

    # the look, in tiles: grass with drifts of heather, peat in the hollows, rock high up, shingle at the water's edge
    cols = {}
    for iy in range(len(ys) - 1):
        for ix in range(len(xs) - 1):
            x, y = 0.5 * (xs[ix] + xs[ix + 1]), 0.5 * (ys[iy] + ys[iy + 1])
            z = 0.25 * (H[iy, ix] + H[iy, ix + 1] + H[iy + 1, ix] + H[iy + 1, ix + 1])
            n = math.sin(x / 37.0 + 1.3) * math.cos(y / 29.0 - 0.4) + 0.6 * math.sin(x / 13.0 + y / 17.0) + 0.3 * math.sin(x * 0.31 + y * 0.23)
            j = int(abs(x * 7.13 + y * 3.77)) % 5
            if z < WATER_Z + 2.4:
                c = GRAVEL if j % 2 else ROCK[3]
            elif z > 92.0:
                c = ROCK[j % 4]
            elif n > 0.35:
                c = HEATHER[j]
            elif n < -0.95:
                c = PEAT
            else:
                c = GRASS[j]
            cols[(iy, ix)] = c
    CH = 14
    tiles = 0
    for ty in range(0, len(ys) - 1, CH):
        for tx in range(0, len(xs) - 1, CH):
            mb = MB()
            for iy in range(ty, min(ty + CH, len(ys) - 1)):
                for ix in range(tx, min(tx + CH, len(xs) - 1)):
                    q = [(xs[ix], ys[iy], H[iy, ix]), (xs[ix + 1], ys[iy], H[iy, ix + 1]), (xs[ix + 1], ys[iy + 1], H[iy + 1, ix + 1]), (xs[ix], ys[iy + 1], H[iy + 1, ix])]
                    mb.face([tuple(float(c) for c in p) for p in q], cols[(iy, ix)], hint=UP)
            tiles += 1
            mb.build("DECO_RaceHighlandTerrain_%02d_%02d" % (ty // CH, tx // CH))
    INFO["terrain"] = dict(tiles=tiles, cells=(len(xs) - 1) * (len(ys) - 1))

    def ground(x, y):
        ix = int(np.clip(np.searchsorted(xs, x) - 1, 0, len(xs) - 2))
        iy = int(np.clip(np.searchsorted(ys, y) - 1, 0, len(ys) - 2))
        u, v = (x - xs[ix]) / (xs[ix + 1] - xs[ix]), (y - ys[iy]) / (ys[iy + 1] - ys[iy])
        return float((1 - v) * ((1 - u) * H[iy, ix] + u * H[iy, ix + 1]) + v * ((1 - u) * H[iy + 1, ix] + u * H[iy + 1, ix + 1]))

    return ground, levels


def build_water():
    # the loch: one sheet, its shores under it; a slow two-tone chop of big cells, all in one plane without overlap
    mb = MB()
    xs = list(range(-1100, 1101, 200))
    ys = list(range(-1000, -299, 100))
    for j in range(len(ys) - 1):
        for i in range(len(xs) - 1):
            mb.face([(xs[i], ys[j], WATER_Z), (xs[i + 1], ys[j], WATER_Z), (xs[i + 1], ys[j + 1], WATER_Z), (xs[i], ys[j + 1], WATER_Z)], LOCH_A if (i + j) % 2 else LOCH_B, hint=UP)
    mb.build("WATER_RaceHighlandLoch")
    # the burn: a ribbon falling with its channel
    mb = MB()
    prev = None
    for k in range(len(BURN) - 1):
        ax, ay, az = BURN[k]
        bx, by, bz = BURN[k + 1]
        ln = math.hypot(bx - ax, by - ay)
        nx, ny = -(by - ay) / ln, (bx - ax) / ln
        steps = max(1, int(ln / 12.0))
        for q in range(steps + 1):
            t = q / steps
            x, y, z = ax + (bx - ax) * t, ay + (by - ay) * t, az + (bz - az) * t
            cur = ((x + nx * 4.5, y + ny * 4.5, z), (x - nx * 4.5, y - ny * 4.5, z))
            if prev is not None and q > 0:
                mb.face([prev[0], prev[1], cur[1], cur[0]], "58a6b8" if q % 2 else "4f7fb0", hint=UP)
            prev = cur
    mb.build("WATER_RaceHighlandBurn")


# =====================================================================================================================
# The road's edges
# =====================================================================================================================
def stone_wall(prefix, side, ranges, drop=2.6, thick=0.6, step=3, chunk=120.0):
    n = 0
    for (sa, sb) in ranges:
        s0 = sa
        while s0 < sb - 1e-6:
            s1 = min(sb, s0 + chunk)
            i0, i1 = int(round(s0 / tr.ds)), int(round(s1 / tr.ds))
            idx = list(range(i0, i1 + 1, step))
            if idx[-1] != i1:
                idx.append(i1)
            mb = MB()
            for a in range(len(idx) - 1):
                i, j = idx[a], idx[a + 1]
                hi = 1.2 + 0.1 * math.sin(i * 0.37) + 0.06 * math.sin(i * 1.13)
                hj = 1.2 + 0.1 * math.sin(j * 0.37) + 0.06 * math.sin(j * 1.13)
                Ai, Bi = b.P(i, side * c0(i)), b.P(j, side * c0(j))
                Ao, Bo = b.P(i, side * (c0(i) + thick)), b.P(j, side * (c0(j) + thick))
                ti, tj = Ai[2] + hi, Bi[2] + hj
                nin = (-side * tr.nx[i % tr.N], -side * tr.ny[i % tr.N], 0)
                kk = (i * 7 + (side + 1) * 3) % 11
                col = STONE[kk % 4] if kk < 9 else STONE_DARK
                mb.face([(Ai[0], Ai[1], Ai[2] - drop), (Bi[0], Bi[1], Bi[2] - drop), (Bi[0], Bi[1], tj), (Ai[0], Ai[1], ti)], col, hint=nin)
                mb.face([(Ai[0], Ai[1], ti), (Bi[0], Bi[1], tj), (Bo[0], Bo[1], tj), (Ao[0], Ao[1], ti)], STONE_TOP if kk % 3 else STONE_PALE, hint=UP)
                mb.face([(Ao[0], Ao[1], Ai[2] - drop), (Bo[0], Bo[1], Bi[2] - drop), (Bo[0], Bo[1], tj), (Ao[0], Ao[1], ti)], col, hint=(-nin[0], -nin[1], 0))
            n += 1
            b.add(mb, "%s_%03d" % (prefix, n))
            s0 = s1


def build_edges():
    v0, v1 = S_HIGH - (VIADUCT_X + 4.0), S_HIGH + (VIADUCT_X + 4.0)
    g0, g1 = S_GATE - 5.0, S_GATE + 5.0
    free = [(0.0, g0), (g1, v0), (v1, L_)]
    for side, nm in ((1, "L"), (-1, "R")):
        stone_wall("SOLID_RaceHighlandStoneWall_" + nm, side, free)
        # the invisible rail, inside the stone (0.37 thick: its back stays 3 cm inside the wall's and parapet's): to 3 m, to 4 m over the viaduct
        def hfn(i):
            return 4.0 if abs(i * tr.ds - S_HIGH) < VIADUCT_X + 8.0 else 3.0
        b.walls("COL_RaceHighlandRail_" + nm, side, lambda i: c0(i) + 0.1, 0.37, 3.0, base_drop=2.2, colors=(STONE[0],) * 3, step=2, hfn=hfn)
        # the viaduct's parapets
        b.walls("SOLID_RaceHighlandParapet_" + nm, side, c0, 0.5, 1.4, base_drop=0.45, colors=(STONE[2], STONE_PALE, STONE[1]), ranges=[(v0, v1)], step=2)
        # end posts of the parapets, a little wider and proud of the wall
        mb = MB()
        for s, sg in ((v0, 1), (v1, -1)):
            i = tr.idx(s)
            p = b.P(i, side * (c0(i) + 0.25))
            S.obox(mb, p[0], p[1], 0.0, 0.5, 0.45, p[2] - 0.6, p[2] + 1.75, STONE_DARK, top=STONE_PALE, skip=("bottom",))
        b.add(mb, "DECO_RaceHighlandParapetPost_" + nm)


# =====================================================================================================================
# The viaduct: the crossing. Runs along X at y = 0, the lower road along Y through its main arch.
# =====================================================================================================================
SPAN_MAIN = 10.0          # the main arch's half span (the lower road's walls stand at x = +-7.55)
PIER = (10.0, 12.5)       # the piers
SIDE = (20.5, 8.0)        # the side arches' centre and half span
ABUT = 28.5
SPR_M, RISE_M = ZLOW + 3.5, 5.0
SPR_S, RISE_S = ZLOW + 5.0, 4.0
Y_FACE = 5.6
FOOT = ZLOW - 3.0


def arch_z(x):
    a = abs(x)
    if a <= SPAN_MAIN:
        return SPR_M + RISE_M * math.sqrt(max(0.0, 1.0 - (a / SPAN_MAIN) ** 2))
    if PIER[1] <= a <= ABUT:
        return SPR_S + RISE_S * math.sqrt(max(0.0, 1.0 - ((a - SIDE[0]) / SIDE[1]) ** 2))
    return FOOT


def build_viaduct():
    # sample x: dense over the arches, with the pier faces as exact breaks
    xs = []
    for a, sp in ((0.0, 10.0),):
        xs += [SPAN_MAIN * math.sin(math.pi / 2 * k / 7) for k in range(0, 8)]
    xs += [PIER[1] + 8.0 * (1.0 - math.cos(math.pi / 2 * k / 5)) for k in range(0, 6)]
    xs += [SIDE[0] + 8.0 * math.sin(math.pi / 2 * k / 5) for k in range(1, 6)]
    xs += [VIADUCT_X]
    xs = sorted(set(round(x, 4) for x in xs))
    all_x = sorted(set([-x for x in xs] + xs))
    mb = MB()
    TOP_GAP = 0.45
    for k in range(len(all_x) - 1):
        x0, x1 = all_x[k], all_x[k + 1]
        xm = 0.5 * (x0 + x1)
        in_pier = PIER[0] <= abs(xm) <= PIER[1] or abs(xm) >= ABUT
        z0a, z1a = (FOOT, FOOT) if in_pier else (arch_z(x0), arch_z(x1))
        t0, t1 = zdeck(x0) - TOP_GAP, zdeck(x1) - TOP_GAP
        col = STONE[(k * 5) % 4]
        for sgn in (1, -1):
            n = (0, sgn, 0)
            mb.face([(x0, sgn * Y_FACE, z0a), (x1, sgn * Y_FACE, z1a), (x1, sgn * Y_FACE, t1), (x0, sgn * Y_FACE, t0)], col, hint=n)
            # the lip closing the parapet's foot
            mb.face([(x0, sgn * Y_FACE, t0), (x1, sgn * Y_FACE, t1), (x1, sgn * 5.95, t1), (x0, sgn * 5.95, t0)], STONE_DARK, hint=DOWN)
            # a string course
            mb.face([(x0, sgn * 5.72, t0 - 0.62), (x1, sgn * 5.72, t1 - 0.62), (x1, sgn * 5.72, t1 - 0.22), (x0, sgn * 5.72, t0 - 0.22)], STONE_PALE, hint=n)
            mb.face([(x0, sgn * Y_FACE, t0 - 0.22), (x1, sgn * Y_FACE, t1 - 0.22), (x1, sgn * 5.72, t1 - 0.22), (x0, sgn * 5.72, t0 - 0.22)], STONE_TOP, hint=UP)
            mb.face([(x0, sgn * Y_FACE, t0 - 0.62), (x1, sgn * Y_FACE, t1 - 0.62), (x1, sgn * 5.72, t1 - 0.62), (x0, sgn * 5.72, t0 - 0.62)], STONE_DARK, hint=DOWN)
            if not in_pier:
                # the ring of arch stones, a hand proud of the wall
                c = STONE_PALE if k % 2 else STONE[1]
                mb.face([(x0, sgn * 5.68, z0a), (x1, sgn * 5.68, z1a), (x1, sgn * 5.68, z1a + 0.75), (x0, sgn * 5.68, z0a + 0.75)], c, hint=n)
                mb.face([(x0, sgn * Y_FACE, z0a), (x1, sgn * Y_FACE, z1a), (x1, sgn * 5.68, z1a), (x0, sgn * 5.68, z0a)], STONE_DARK, hint=DOWN)
        if not in_pier:
            # the barrel under the arch
            mb.face([(x0, -Y_FACE, z0a), (x1, -Y_FACE, z1a), (x1, Y_FACE, z1a), (x0, Y_FACE, z0a)], STONE_DARK if k % 2 else STONE[3], hint=DOWN)
    # pier faces, into the arches (bedded below the ground), and the buried end walls
    for sg in (1, -1):
        for x, zt, face in ((sg * PIER[0], SPR_M, -sg), (sg * PIER[1], SPR_S, sg), (sg * ABUT, SPR_S, -sg)):
            mb.face([(x, -Y_FACE, FOOT), (x, Y_FACE, FOOT), (x, Y_FACE, zt), (x, -Y_FACE, zt)], STONE[0], hint=(face, 0, 0))
        x = sg * VIADUCT_X
        mb.face([(x, -Y_FACE, FOOT), (x, Y_FACE, FOOT), (x, Y_FACE, zdeck(x) - TOP_GAP), (x, -Y_FACE, zdeck(x) - TOP_GAP)], STONE_DARK, hint=(sg, 0, 0))
    # pilasters up the piers
    for sg in (1, -1):
        for sy in (1, -1):
            cx = sg * 0.5 * (PIER[0] + PIER[1])
            zt = zdeck(cx) - TOP_GAP - 0.85
            mb_x0, mb_x1 = cx - 0.9, cx + 0.9
            y0, y1 = sy * Y_FACE, sy * 5.9
            c = (cx, 0.5 * (y0 + y1), 0.5 * (FOOT + zt))
            mb.face([(mb_x0, y1, FOOT), (mb_x1, y1, FOOT), (mb_x1, y1, zt - 0.5), (mb_x0, y1, zt - 0.5)], STONE[1], hint=(0, sy, 0))
            mb.face([(mb_x0, y0, zt), (mb_x1, y0, zt), (mb_x1, y1, zt - 0.5), (mb_x0, y1, zt - 0.5)], STONE_PALE, away=c)
            for x_, s_ in ((mb_x0, -1), (mb_x1, 1)):
                mb.face([(x_, y0, FOOT), (x_, y1, FOOT), (x_, y1, zt - 0.5), (x_, y0, zt)], STONE_DARK, hint=(s_, 0, 0))
    b.add(mb, "SOLID_RaceHighlandViaduct")
    INFO["viaduct_clearance_crown"] = round(SPR_M + RISE_M - ZLOW, 2)
    INFO["deck_over_low_road"] = round(zdeck(0.0) - ZLOW, 2)


# =====================================================================================================================
# Stone bridges over the burn (the road is on the ribbon; these are the sides you see from the moor)
# =====================================================================================================================
def stone_bridge(tag, s):
    i = tr.idx(s)
    wz = None
    px, py = float(tr.x[i]), float(tr.y[i])
    best = 1e9
    for k in range(len(BURN) - 1):
        ax, ay, az = BURN[k]
        bx, by, bz = BURN[k + 1]
        vx, vy = bx - ax, by - ay
        t = max(0.0, min(1.0, ((px - ax) * vx + (py - ay) * vy) / (vx * vx + vy * vy)))
        d = math.hypot(px - ax - vx * t, py - ay - vy * t)
        if d < best:
            best, wz = d, az + (bz - az) * t
    mb = MB()
    half, span = 13.0, 7.0
    us = [-half] + [span * math.sin(-math.pi / 2 + math.pi * q / 8) for q in range(9)] + [half]
    us = sorted(set(round(u, 3) for u in us))
    for side in (1, -1):
        for a in range(len(us) - 1):
            u0, u1 = us[a], us[a + 1]
            i0, i1 = tr.idx(s + u0), tr.idx(s + u1)
            lat = lambda ii: side * (c0(ii) + 0.6 + 0.03)
            P0, P1 = b.P(i0, lat(i0)), b.P(i1, lat(i1))
            top0, top1 = P0[2] - 1.65, P1[2] - 1.65
            crown = float(tr.z[i]) - 1.75
            spring = wz + 0.1
            rise = max(0.3, crown - spring)
            def under(u):
                return spring + rise * math.sqrt(max(0.0, 1.0 - (u / span) ** 2)) if abs(u) <= span else wz - 1.8
            mid = 0.5 * (u0 + u1)
            z0, z1 = (under(u0), under(u1)) if abs(mid) <= span else (wz - 1.8, wz - 1.8)
            n = (side * tr.nx[i], side * tr.ny[i], 0)
            mb.face([(P0[0], P0[1], z0), (P1[0], P1[1], z1), (P1[0], P1[1], top1), (P0[0], P0[1], top0)], STONE[a % 4], hint=n)
            if abs(mid) <= span and side == 1:
                Q0, Q1 = b.P(i0, -lat(i0)), b.P(i1, -lat(i1))
                mb.face([(P0[0], P0[1], z0), (P1[0], P1[1], z1), (Q1[0], Q1[1], z1), (Q0[0], Q0[1], z0)], STONE_DARK, hint=DOWN)
    b.add(mb, "DECO_RaceHighlandBridge_" + tag)


# =====================================================================================================================
# The castle
# =====================================================================================================================
def ruin_wall(mb, p0, p1, thick, zb, ztop, seg=5.0, seed=0, cols=None):
    """A wall from p0 to p1, broken along the top: one height per stretch, steps only where the heights differ."""
    cols = cols or STONE
    r = random.Random(seed)
    ln = math.hypot(p1[0] - p0[0], p1[1] - p0[1])
    n = max(1, int(ln / seg))
    dx, dy = (p1[0] - p0[0]) / ln, (p1[1] - p0[1]) / ln
    nx, ny = -dy * thick / 2, dx * thick / 2
    last = None
    for k in range(n):
        a, c = ln * k / n, ln * (k + 1) / n
        ax, ay, cx, cy = p0[0] + dx * a, p0[1] + dy * a, p0[0] + dx * c, p0[1] + dy * c
        zt = ztop + r.choice((0.0, 0.0, -0.9, -2.2, -3.6, 0.9))
        col = cols[r.randrange(len(cols))]
        for sg in (1, -1):
            mb.face([(ax + sg * nx, ay + sg * ny, zb), (cx + sg * nx, cy + sg * ny, zb), (cx + sg * nx, cy + sg * ny, zt), (ax + sg * nx, ay + sg * ny, zt)], col, hint=(sg * nx, sg * ny, 0))
        mb.face([(ax + nx, ay + ny, zt), (cx + nx, cy + ny, zt), (cx - nx, cy - ny, zt), (ax - nx, ay - ny, zt)], STONE_TOP, hint=UP)
        if last is not None and abs(last - zt) > 1e-3:
            z0, z1 = min(last, zt), max(last, zt)
            face = (dx, dy, 0) if last > zt else (-dx, -dy, 0)
            mb.face([(ax + nx, ay + ny, z0), (ax - nx, ay - ny, z0), (ax - nx, ay - ny, z1), (ax + nx, ay + ny, z1)], STONE_DARK, hint=face)
        if k == 0 or k == n - 1:
            ex, ey = (ax, ay) if k == 0 else (cx, cy)
            face = (-dx, -dy, 0) if k == 0 else (dx, dy, 0)
            mb.face([(ex + nx, ey + ny, zb), (ex - nx, ey - ny, zb), (ex - nx, ey - ny, zt), (ex + nx, ey + ny, zt)], col, hint=face)
        last = zt


def round_tower(mb, cx, cy, r, zb, zt, seed):
    rr = random.Random(seed)
    rings = [S.ringz(S.circle(8, r, cx, cy, 0.2), zb), S.ringz(S.circle(8, r * 0.94, cx, cy, 0.2), zt - 3.0), S.ringz(S.circle(8, r * 1.06, cx, cy, 0.2), zt - 2.4)]
    S.loft_out(mb, rings, [STONE[1], STONE_DARK])
    # the crown: broken merlons round a dark drum
    top = S.circle(8, r * 1.06, cx, cy, 0.2)
    inner = S.circle(8, r * 0.7, cx, cy, 0.2)
    z = zt - 2.4
    for i in range(8):
        j = (i + 1) % 8
        mb.face([(top[i][0], top[i][1], z), (top[j][0], top[j][1], z), (inner[j][0], inner[j][1], z), (inner[i][0], inner[i][1], z)], STONE_TOP, hint=UP)
        if rr.random() < 0.72:
            h = rr.uniform(0.7, 2.2)
            ax, ay = 0.5 * (top[i][0] + top[j][0]), 0.5 * (top[i][1] + top[j][1])
            mx, my = 0.5 * (inner[i][0] + inner[j][0]), 0.5 * (inner[i][1] + inner[j][1])
            a = math.atan2(ay - cy, ax - cx)
            S.obox(mb, 0.5 * (ax + mx), 0.5 * (ay + my), a, 0.5, r * 0.22, z + 0.0, z + h, STONE[i % 4], top=STONE_TOP, skip=("bottom",))
    S.loft_out(mb, [S.ringz(inner, z), S.ringz(S.circle(8, r * 0.7, cx, cy, 0.2), z - 3.0)], [SOOT])
    mb.face(S.ringz(S.circle(8, r * 0.7, cx, cy, 0.2), z - 3.0), SOOT, hint=UP)


def build_castle():
    zc = ZGATE
    zb = zc - 7.0
    x0, x1 = GATE_X - 5.0, GATE_X + 5.0       # 10 deep along the road
    yc = GATE_Y
    HALF, OPEN = 10.0, 5.2                     # 20 wide; the opening 10.4
    SPR, TOWER, MID = zc + 4.8, zc + 12.0, zc + 10.6
    mb = MB()
    us = [OPEN * math.sin(-math.pi / 2 + math.pi * q / 10) for q in range(11)]
    arch = lambda u: SPR + OPEN * 0.82 * math.sqrt(max(0.0, 1.0 - (u / OPEN) ** 2))
    for x, face in ((x0, -1), (x1, 1)):
        n = (face, 0, 0)
        for k in range(len(us) - 1):
            u0, u1 = us[k], us[k + 1]
            mb.face([(x, yc + u0, arch(u0)), (x, yc + u1, arch(u1)), (x, yc + u1, MID), (x, yc + u0, MID)], STONE[k % 4], hint=n)
        for sg in (1, -1):
            a, c = yc + sg * OPEN, yc + sg * HALF
            mb.face([(x, a, zb), (x, c, zb), (x, c, TOWER), (x, a, TOWER)], STONE[2 if sg > 0 else 1], hint=n)
    for k in range(len(us) - 1):
        u0, u1 = us[k], us[k + 1]
        mb.face([(x0, yc + u0, arch(u0)), (x1, yc + u0, arch(u0)), (x1, yc + u1, arch(u1)), (x0, yc + u1, arch(u1))], STONE_DARK, hint=DOWN)
    for sg in (1, -1):
        # passage sides, outer sides, towers' faces over the walk
        mb.face([(x0, yc + sg * OPEN, zb), (x1, yc + sg * OPEN, zb), (x1, yc + sg * OPEN, SPR), (x0, yc + sg * OPEN, SPR)], STONE[3], hint=(0, -sg, 0))
        mb.face([(x0, yc + sg * HALF, zb), (x1, yc + sg * HALF, zb), (x1, yc + sg * HALF, TOWER), (x0, yc + sg * HALF, TOWER)], STONE[0], hint=(0, sg, 0))
        mb.face([(x0, yc + sg * OPEN, MID), (x1, yc + sg * OPEN, MID), (x1, yc + sg * OPEN, TOWER), (x0, yc + sg * OPEN, TOWER)], STONE[0], hint=(0, -sg, 0))
        mb.face([(x0, yc + sg * OPEN, TOWER), (x1, yc + sg * OPEN, TOWER), (x1, yc + sg * HALF, TOWER), (x0, yc + sg * HALF, TOWER)], STONE_TOP, hint=UP)
    mb.face([(x0, yc - OPEN, MID), (x1, yc - OPEN, MID), (x1, yc + OPEN, MID), (x0, yc + OPEN, MID)], STONE_TOP, hint=UP)
    b.add(mb, "SOLID_RaceHighlandCastleGate")

    # merlons, slits, the portcullis' teeth over the opening, tartan hangings: no colliders
    mb = MB()
    for sg in (1, -1):
        for k in range(3):
            y = yc + sg * (OPEN + 0.7 + k * 1.75)
            for x, off in ((x0 + 0.5, 0.42), (x1 - 0.5, 0.42)):
                mb.box(x - off, x + off, y - 0.5, y + 0.5, TOWER, TOWER + 1.1, STONE[k], top=STONE_PALE, bottom=False)
        for x, f in ((x0 - 0.02, -1), (x1 + 0.02, 1)):
            y = yc + sg * 7.6
            mb.face([(x, y - 0.3, zc + 6.0), (x, y + 0.3, zc + 6.0), (x, y + 0.3, zc + 8.4), (x, y - 0.3, zc + 8.4)], SOOT, hint=(f, 0, 0))
            mb.face([(x, y - 0.3, zc + 2.2), (x, y + 0.3, zc + 2.2), (x, y + 0.3, zc + 3.9), (x, y - 0.3, zc + 3.9)], SOOT, hint=(f, 0, 0))
    for k in range(5):
        y = yc - 4.0 + 2.0 * k
        for x in (x0 + 0.5, x1 - 0.5):
            mb.box(x - 0.42, x + 0.42, y - 0.5, y + 0.5, MID, MID + 0.9, STONE[k % 4], top=STONE_PALE, bottom=False)
    for k in range(9):
        u = -4.0 + k
        z = arch(u)
        mb.box(GATE_X - 3.2, GATE_X - 2.9, yc + u - 0.09, yc + u + 0.09, z - 0.75, z + 0.25, WOOD_DARK, bottom=True)
    mb.box(GATE_X - 3.25, GATE_X - 2.85, yc - 4.6, yc + 4.6, arch(0) - 0.05, arch(0) + 0.12, WOOD_DARK) if False else None
    for sg in (1, -1):
        y = yc + sg * 7.6
        x = x0 - 0.03
        for k, col in enumerate((TARTAN_R, TARTAN_B, TARTAN_R, TARTAN_G)):
            z_top = zc + 11.4 - k * 0.9
            mb.face([(x, y - 1.4, z_top - 0.88), (x, y + 1.4, z_top - 0.88), (x, y + 1.4, z_top), (x, y - 1.4, z_top)], col, hint=(-1, 0, 0))
    b.add(mb, "DECO_RaceHighlandCastleGateTrim")

    # the curtain walls and towers, in ruin; the road leaves by the breach in the east wall
    mb = MB()
    ty0, ty1, tx1 = 298.0, 405.0, 345.0
    H = zc + 9.0
    ruin_wall(mb, (GATE_X, yc + HALF + 0.3), (GATE_X, ty1), 2.6, zb, H, seed=1)
    ruin_wall(mb, (GATE_X, yc - HALF - 0.3), (GATE_X, ty0), 2.6, zb, H, seed=2)
    ruin_wall(mb, (GATE_X + 3.0, ty0), (tx1 - 3.0, ty0), 2.6, zb, H, seed=3)
    ruin_wall(mb, (GATE_X + 3.0, ty1), (tx1 - 3.0, ty1), 2.6, zb, H, seed=4)
    ruin_wall(mb, (tx1, ty1 - 3.0), (tx1, 349.0), 2.6, zb, H, seed=5)
    ruin_wall(mb, (tx1, ty0 + 3.0), (tx1, 311.0), 2.6, zb, H - 2.0, seed=6)
    for k, (x, y) in enumerate(((GATE_X, ty0), (GATE_X, ty1), (tx1, ty0), (tx1, ty1))):
        round_tower(mb, x, y, 5.0, zb, zc + (15.0 if k != 2 else 11.0), 40 + k)
    b.add(mb, "DECO_RaceHighlandCurtain")

    # the keep on its knoll, roofless, window holes dark, one wall fallen
    mb = MB()
    kx0, kx1, ky0, ky1 = 274.0, 300.0, 378.0, 400.0
    KZ = zc + 24.0
    ruin_wall(mb, (kx0, ky0), (kx1, ky0), 3.0, zb, KZ, seg=4.0, seed=11, cols=[STONE[1], STONE[2]])
    ruin_wall(mb, (kx0 + 1.7, ky1), (kx1 - 1.7, ky1), 3.0, zb, KZ + 3.0, seg=4.0, seed=12, cols=[STONE[1], STONE[3]])
    ruin_wall(mb, (kx0, ky0 + 1.7), (kx0, ky1), 3.0, zb, KZ + 1.0, seg=4.0, seed=13, cols=[STONE[0], STONE[2]])
    ruin_wall(mb, (kx1, ky0 + 1.7), (kx1, ky1), 3.0, zb, KZ - 12.0, seg=3.0, seed=14, cols=[STONE[0], STONE[3]])
    for k in range(6):
        x = kx0 + 4.0 + k * 3.6
        for z in (zc + 8.0, zc + 15.0):
            mb.face([(x - 0.5, ky0 - 1.52, z), (x + 0.5, ky0 - 1.52, z), (x + 0.5, ky0 - 1.52, z + 2.3), (x - 0.5, ky0 - 1.52, z + 2.3)], SOOT, hint=(0, -1, 0))
    b.add(mb, "DECO_RaceHighlandKeep")

    # rubble round the breach, the fallen keep wall, inside the court
    mb = MB()
    for k in range(26):
        y = rnd.choice((rnd.uniform(349, 362), rnd.uniform(300, 311))) if k < 16 else rnd.uniform(380, 400)
        x = (tx1 + rnd.uniform(-7, 7)) if k < 16 else (kx1 + rnd.uniform(3, 14))
        # never on the road: the breach's opening is y 311 .. 349 and the road's walls keep to it
        rock(mb, x, y, zc - 1.0 + rnd.uniform(0, 2.0), rnd.uniform(0.9, 2.2), rnd.uniform(0.9, 2.2), rnd.uniform(0.8, 1.8), [STONE[0], STONE[1], STONE_DARK, STONE[3]])
    b.add(mb, "DECO_RaceHighlandRubble")


def rock(mb, x, y, z, rx, ry, h, cols, n=6):
    a0 = rnd.uniform(0, 3)
    low, mid = [], []
    for i in range(n):
        a = a0 + 2 * math.pi * i / n
        k = rnd.uniform(0.82, 1.15)
        low.append((x + rx * k * math.cos(a), y + ry * k * math.sin(a), z))
        mid.append((x + rx * k * 0.72 * math.cos(a + 0.2), y + ry * k * 0.72 * math.sin(a + 0.2), z + h * rnd.uniform(0.62, 0.8)))
    top = (x + rnd.uniform(-0.2, 0.2) * rx, y + rnd.uniform(-0.2, 0.2) * ry, z + h)
    for i in range(n):
        j = (i + 1) % n
        mb.face([low[i], low[j], mid[j], mid[i]], cols[i % len(cols)], away=(x, y, z + h * 0.3))
        mb.face([mid[i], mid[j], top], cols[(i + 1) % len(cols)], away=(x, y, z + h * 0.3))


# =====================================================================================================================
# The moor's life
# =====================================================================================================================
def sheep_mesh(mb):
    # nose along +X, feet on 0, no bottom faces: 1.7 m long so it reads from the road
    rings = []
    for x, ry, rz_, cz in ((-0.85, 0.2, 0.2, 0.74), (-0.6, 0.46, 0.34, 0.76), (-0.1, 0.56, 0.42, 0.78), (0.4, 0.5, 0.38, 0.8), (0.72, 0.28, 0.26, 0.86)):
        rings.append([(x, ry * math.cos(a), cz + rz_ * math.sin(a)) for a in (2 * math.pi * q / 6 + 0.26 for q in range(6))])
    for k in range(len(rings) - 1):
        for i in range(6):
            j = (i + 1) % 6
            q = [rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]]
            mb.face(q, WOOL if (k + i) % 3 else "e8e4d4", away=(0.5 * (rings[k][0][0] + rings[k + 1][0][0]), 0, 0.78))
    mb.face(rings[0], "e8e4d4", hint=(-1, 0, 0))
    mb.face(rings[-1], WOOL, hint=(1, 0, 0))
    # head and ears
    S.obox(mb, 0.92, 0.0, 0.0, 0.2, 0.13, 0.82, 1.14, SOOT, top="3a3836", skip=())
    S.obox(mb, 0.82, 0.2, 0.0, 0.05, 0.1, 1.06, 1.12, SOOT, skip=("bottom",))
    S.obox(mb, 0.82, -0.2, 0.0, 0.05, 0.1, 1.06, 1.12, SOOT, skip=("bottom",))
    for x, y in ((-0.48, 0.24), (-0.48, -0.24), (0.34, 0.22), (0.34, -0.22)):
        S.obox(mb, x, y, 0.0, 0.055, 0.055, 0.0, 0.52, SOOT, skip=("bottom", "top"))


def build_paddocks(levels):
    rs = random.Random(77)
    sheep_n = 0
    mb_fence = MB()
    for pi, (tag, cx, cy, R, count) in enumerate(PADDOCKS):
        z = levels[pi]
        mk("MK_PADDOCK_" + tag, (cx, cy, z + 0.03))
        n = 22
        for k in range(n):
            a0, a1 = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n
            ax, ay, cx1, cy1 = cx + R * math.cos(a0), cy + R * math.sin(a0), cx + R * math.cos(a1), cy + R * math.sin(a1)
            S.obox(mb_fence, ax, ay, a0, 0.08, 0.08, z - 0.3, z + 1.2 + 0.03 * (k % 3), WOOD_DARK, skip=("bottom",))
            ang = math.atan2(cy1 - ay, cx1 - ax)
            mx, my = 0.5 * (ax + cx1), 0.5 * (ay + cy1)
            half = 0.5 * math.hypot(cx1 - ax, cy1 - ay)
            for hgt in (0.55, 0.98):
                S.obox(mb_fence, mx, my, ang, half, 0.035, z + hgt + 0.012 * (k % 2), z + hgt + 0.11 + 0.012 * (k % 2), WOOD_PALE)
        for q in range(count):
            a, rr = rs.uniform(0, 6.28), rs.uniform(1.0, R - 4.0)
            sheep_n += 1
            mb = MB()
            sheep_mesh(mb)
            mb.build("MOV_RaceHighlandSheep_%s_%02d" % (tag, sheep_n), loc=(cx + rr * math.cos(a), cy + rr * math.sin(a), z + 0.03))
    mb_fence.build("DECO_RaceHighlandFences")
    # nose direction at rest (every sheep is built the same way round)
    mk("MK_SHEEP_TAIL", (0, 0, 0))
    mk("MK_SHEEP_NOSE", (1, 0, 0))
    INFO["sheep"] = sheep_n


def croft(mb, glow, x, y, z, ang):
    ca, sa = math.cos(ang), math.sin(ang)
    W = lambda lx, ly, lz: (x + ca * lx - sa * ly, y + sa * lx + ca * ly, z + lz)
    def wall(a, c, top_a, top_c, col, n_hint):
        mb.face([W(a[0], a[1], -1.0), W(c[0], c[1], -1.0), W(c[0], c[1], top_c), W(a[0], a[1], top_a)], col, away=W(0, 0, 1.5))
    LX, LY, H, R = 6.0, 3.2, 2.5, 5.0
    wall((-LX, -LY), (LX, -LY), H, H, CREAM, None)
    wall((LX, LY), (-LX, LY), H, H, CREAM, None)
    for sg in (1, -1):
        p0, p1, p2, p3, p4 = W(sg * LX, -LY, -1.0), W(sg * LX, LY, -1.0), W(sg * LX, LY, H), W(sg * LX, 0, R), W(sg * LX, -LY, H)
        mb.face([p0, p1, p2, p3, p4], STONE_PALE, away=W(0, 0, 1.5))
    # the thatch: overhanging, two slopes, a darker ridge
    OV, OX = 0.55, 0.5
    for sg in (1, -1):
        c = W(0, 0, 0.0)
        mb.face([W(-LX - OX, sg * (LY + OV), H - 0.35), W(LX + OX, sg * (LY + OV), H - 0.35), W(LX + OX, sg * 0.0, R + 0.25), W(-LX - OX, sg * 0.0, R + 0.25)], THATCH, away=c)
        mb.face([W(-LX - OX, sg * (LY + OV), H - 0.35), W(LX + OX, sg * (LY + OV), H - 0.35), W(LX + OX, sg * (LY + OV), H - 0.62), W(-LX - OX, sg * (LY + OV), H - 0.62)], THATCH2, hint=(-sa * sg, ca * sg, 0))
    mbx = (x + ca * (LX - 0.4), y + sa * (LX - 0.4))
    S.obox(mb, mbx[0], mbx[1], ang, 0.55, 0.55, R - 1.5, R + 1.2, STONE_DARK, top=SOOT, skip=("bottom",))
    # door, windows
    door = [W(-0.6, -LY - 0.02, 0.0), W(0.6, -LY - 0.02, 0.0), W(0.6, -LY - 0.02, 1.95), W(-0.6, -LY - 0.02, 1.95)]
    mb.face(door, "2f4468", away=W(0, 0, 1.0))
    for ox in (-3.3, 3.3):
        win = [W(ox - 0.5, -LY - 0.02, 0.9), W(ox + 0.5, -LY - 0.02, 0.9), W(ox + 0.5, -LY - 0.02, 1.8), W(ox - 0.5, -LY - 0.02, 1.8)]
        glow.face(win, LAMP, away=W(0, 0, 1.0))


def build_crofts(levels):
    mb, glow = MB(), MB()
    first = len(PADDOCKS)
    for k, (x, y, ang) in enumerate(CROFTS):
        croft(mb, glow, x, y, levels[first + k] + 0.0, ang)
    mb.build("DECO_RaceHighlandCroft")
    glow.build("GLOW_RaceHighlandWindows")


def build_stones(ground, levels):
    mb = MB()
    cx, cy, R = STONES
    z = levels[len(PADDOCKS) + len(CROFTS)]
    r = random.Random(9)
    for k in range(11):
        a = 2 * math.pi * k / 11 + r.uniform(-0.08, 0.08)
        x, y = cx + R * math.cos(a), cy + R * math.sin(a)
        h = r.uniform(3.2, 6.0)
        w, t = r.uniform(0.7, 1.2), r.uniform(0.35, 0.55)
        ca, sa = math.cos(a + 1.57), math.sin(a + 1.57)
        low = [(x + ca * w * p - sa * t * q, y + sa * w * p + ca * t * q, z - 0.8) for p, q in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        top = [(x + ca * w * p * 0.55 - sa * t * q * 0.7 + 0.1, y + sa * w * p * 0.55 + ca * t * q * 0.7, z + h - 0.3 * ((p + 1) // 2)) for p, q in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        for i in range(4):
            j = (i + 1) % 4
            mb.face([low[i], low[j], top[j], top[i]], ROCK[(k + i) % 4], away=(x, y, z + h * 0.4))
        mb.face(top, ROCK[3], hint=UP)
    b.add(mb, "DECO_RaceHighlandStones")


def clear_of_road(x, y, m):
    d2 = (tr.x - x) ** 2 + (tr.y - y) ** 2
    i = int(np.argmin(d2))
    return math.sqrt(float(d2[i])) > tr.w[i] / 2 + SH + m


def in_castle(x, y):
    return 215.0 < x < 360.0 and 288.0 < y < 415.0


def in_flat(x, y):
    for p in PADDOCKS:
        if math.hypot(x - p[1], y - p[2]) < p[3] + 2.0:
            return True
    for c in CROFTS:
        if math.hypot(x - c[0], y - c[1]) < 9.0:
            return True
    return math.hypot(x - STONES[0], y - STONES[1]) < STONES[2] + 3.0


def build_scatter(ground):
    # heather tufts by the road and in drifts, boulders, Scots pines in clumps; all outside the walls
    r = random.Random(4)
    mb = MB()
    tufts, part = 0, 0
    tries = 0
    while tufts < 1500 and tries < 60000:
        tries += 1
        x, y = r.uniform(-640, 590), r.uniform(-340, 470)
        if not clear_of_road(x, y, 1.6) or in_castle(x, y) or in_flat(x, y):
            continue
        n = math.sin(x / 37.0 + 1.3) * math.cos(y / 29.0 - 0.4) + 0.6 * math.sin(x / 13.0 + y / 17.0) + 0.3 * math.sin(x * 0.31 + y * 0.23)
        d2 = (tr.x - x) ** 2 + (tr.y - y) ** 2
        verge = math.sqrt(float(d2.min())) < 26.0
        if n < 0.15 and not (verge and r.random() < 0.4):
            continue
        z = ground(x, y)
        if z < WATER_Z + 1.5:
            continue
        s = r.uniform(0.55, 1.15)
        col = r.choice(("7a4fc9", "5a4a7a", "9a7fd6", "7a4fc9", "40335a"))
        ring = [(x + s * math.cos(q * 1.257 + x), y + s * math.sin(q * 1.257 + x), z - 0.15) for q in range(5)]
        apex = (x + 0.05, y - 0.05, z + s * r.uniform(0.8, 1.2))
        for i in range(5):
            mb.face([ring[i], ring[(i + 1) % 5], apex], col, away=(x, y, z))
        tufts += 1
        if tufts % 500 == 0:
            part += 1
            mb.build("DECO_RaceHighlandHeather_%02d" % part)
            mb = MB()
    part += 1
    mb.build("DECO_RaceHighlandHeather_%02d" % part)
    mb = MB()
    boulders = 0
    while boulders < 130:
        x, y = r.uniform(-640, 590), r.uniform(-340, 470)
        if not clear_of_road(x, y, 3.0) or in_castle(x, y) or in_flat(x, y):
            continue
        z = ground(x, y)
        if z < WATER_Z + 1.0:
            continue
        rock(mb, x, y, z - 0.3, r.uniform(0.8, 3.2), r.uniform(0.8, 2.6), r.uniform(0.8, 2.6), ROCK)
        boulders += 1
    mb.build("DECO_RaceHighlandBoulders")
    mb = MB()
    clumps = [(-340, -180), (-300, 70), (-120, -150), (150, -240), (120, 120), (300, 220), (520, 260), (-560, -60), (130, 390), (420, 390), (-30, 260)]
    pines = 0
    for cx, cy in clumps:
        for k in range(9):
            x, y = cx + r.uniform(-34, 34), cy + r.uniform(-34, 34)
            if not clear_of_road(x, y, 6.0) or in_castle(x, y) or in_flat(x, y):
                continue
            z = ground(x, y) + 0.013 * k
            h = r.uniform(8.0, 14.0)
            S.loft_out(mb, [S.ringz(S.circle(5, 0.34, x, y), z - 0.5), S.ringz(S.circle(5, 0.2, x, y), z + h * 0.62)], [PINE_BARK])
            for t in range(2):
                zb = z + h * (0.5 + 0.22 * t) + 0.01 * k
                rr = h * (0.27 - 0.07 * t)
                ring = [(x + rr * math.cos(q * 1.047 + t * 0.4 + k), y + rr * math.sin(q * 1.047 + t * 0.4 + k) * 0.9, zb) for q in range(6)]
                apex = (x, y, zb + h * 0.3)
                for i in range(6):
                    mb.face([ring[i], ring[(i + 1) % 6], apex], PINE_A if t else PINE_B, away=(x, y, zb))
                mb.face(ring, "2e5c29", hint=DOWN)
            pines += 1
    mb.build("DECO_RaceHighlandPines")
    INFO["scatter"] = dict(heather=tufts, boulders=boulders, pines=pines)


def build_backdrop(ground):
    # far ben after ben round the map, into the fog
    mb = MB()
    r = random.Random(12)
    for k in range(22):
        a = 2 * math.pi * k / 22 + r.uniform(-0.09, 0.09)
        rr = r.uniform(1050, 1300)
        px, py = rr * math.cos(a), rr * math.sin(a)
        Hh, Rr = r.uniform(170, 300), r.uniform(190, 300)
        rings = [S.ringz(S.circle(9, Rr, px, py, a), -20.0), S.ringz(S.circle(9, Rr * 0.5, px + 18, py, a + 0.2), Hh * 0.6),
                 S.ringz(S.circle(9, Rr * 0.18, px + 30, py + 12, a + 0.5), Hh * 0.9), S.ringz(S.circle(9, 2.0, px + 36, py + 14, a), Hh)]
        S.loft_out(mb, rings, ["5f7a6b", "6f7f95", "8d8770"])
    mb.build("DECO_RaceHighlandBens")
    # the island's old tower across the water
    mb = MB()
    z = 4.0
    round_tower(mb, -100.0, -530.0, 4.2, z - 3.0, z + 13.0, 71)
    ruin_wall(mb, (-92.0, -536.0), (-78.0, -526.0), 1.4, z - 2.0, z + 3.5, seed=72)
    b.add(mb, "DECO_RaceHighlandIslandTower")
    # a jetty and a moored boat at the head of the straight
    mb = MB()
    jx = -60.0
    yb, ye = -342.0, -392.0
    for k in range(10):
        y0, y1 = yb + (ye - yb) * k / 10.0 + 0.0, yb + (ye - yb) * (k + 1) / 10.0 + 0.1
        mb.box(jx - 1.5, jx + 1.5, min(y0, y1), max(y0, y1), -1.05 - 0.002 * k, -0.9 - 0.002 * k, WOOD_PALE if k % 2 else WOOD, bottom=False)
        for sg in (1, -1):
            yp = y0 - 0.4
            mb.box(jx + sg * 1.72 - 0.11, jx + sg * 1.72 + 0.11, yp - 0.11, yp + 0.11, -4.0, -0.3, WOOD_DARK, bottom=False)
    b.add(mb, "DECO_RaceHighlandJetty")
    # the boat, bobbing (RaceHighlandRig)
    mb = MB()
    rings = []
    for x, wy, zb_, zt in ((-3.0, 0.3, 0.3, 1.0), (-1.5, 1.0, 0.0, 0.95), (0.8, 1.15, -0.05, 0.9), (2.4, 0.75, 0.1, 1.05), (3.5, 0.06, 0.45, 1.25)):
        rings.append([(x, wy, zt), (x, -wy, zt), (x, -wy * 0.55, zb_), (x, wy * 0.55, zb_)])
    for k in range(len(rings) - 1):
        for i in range(4):
            j = (i + 1) % 4
            mb.face([rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]], "7a2024" if i != 0 and i != 2 else ("8a4a24" if i == 0 else "4a4034"), away=(0.5 * (rings[k][0][0] + rings[k + 1][0][0]), 0, 0.5))
    mb.face([(-2.9, 0.34, 0.68), (3.0, 0.34, 0.68), (3.0, -0.34, 0.68), (-2.9, -0.34, 0.68)], WOOD_PALE, hint=UP) if False else None
    mb.box(-1.2, -0.75, -0.95, 0.95, 0.7, 0.8, WOOD_PALE, bottom=False)
    mb.box(0.8, 1.25, -1.05, 1.05, 0.65, 0.75, WOOD_PALE, bottom=False)
    mb.build("MOV_RaceHighlandBoat", loc=(jx + 7.0, -384.0, WATER_Z + 0.25))
    # crows wheeling round the keep's top
    mb = MB()
    r2 = random.Random(55)
    for k in range(7):
        a = 2 * math.pi * k / 7 + r2.uniform(-0.3, 0.3)
        Rr = r2.uniform(14.0, 30.0)
        x, y, z_ = Rr * math.cos(a), Rr * math.sin(a), r2.uniform(-3.0, 4.0)
        ta = a + 1.57
        cx, sx = math.cos(ta), math.sin(ta)
        mb.face([(x + cx * 0.9, y + sx * 0.9, z_), (x - sx * 1.1 - cx * 0.2, y + cx * 1.1 - sx * 0.2, z_ + 0.22), (x - cx * 0.7, y - sx * 0.7, z_ + 0.03), (x + sx * 1.1 - cx * 0.2, y - cx * 1.1 - sx * 0.2, z_ + 0.22)], SOOT, hint=UP)
        mb.face([(x + cx * 0.9, y + sx * 0.9, z_ - 0.03), (x - sx * 1.1 - cx * 0.2, y + cx * 1.1 - sx * 0.2, z_ + 0.19), (x - cx * 0.7, y - sx * 0.7, z_), (x + sx * 1.1 - cx * 0.2, y - cx * 1.1 - sx * 0.2, z_ + 0.19)], SOOT, hint=DOWN)
    mb.build("MOV_RaceHighlandCrows", loc=(287.0, 389.0, ZGATE + 36.0))


def build_start():
    i0 = tr.idx(0.0)
    # the start line, a decal 1.5 cm over the road
    mb = MB()
    hw0 = hw(i0)
    n = int(hw0 * 2)
    for lane in range(n):
        for row in range(2):
            col = "f2f2ed" if (lane + row) % 2 == 0 else "1f1f24"
            i, j = tr.idx(1.0 + row), tr.idx(2.0 + row)
            la, lc = -hw0 + 2 * hw0 * lane / n, -hw0 + 2 * hw0 * (lane + 1) / n
            mb.face([b.P(i, la, 0.015), b.P(i, lc, 0.015), b.P(j, lc, 0.015), b.P(j, la, 0.015)], col, hint=UP)
    b.add(mb, "DECO_RaceHighlandStartLine")
    # a small timber stand north of the grid, and clan banners
    mb = MB()
    r = random.Random(31)
    for k in range(3):
        y = -330.0 + 13.5 + k * 2.2
        S.obox(mb, -345.0, y, 0.0, 26.0, 1.1, 0.5, 1.6 + 0.9 * k, WOOD, top=WOOD_PALE, skip=("bottom",))
        for q in range(-12, 13):
            x = -345.0 + q * 2.0
            S.person(mb, r, x, y + 0.1, 1.6 + 0.9 * k + 0.002 * q, [TARTAN_R, TARTAN_G, TARTAN_B, "f0ece0", "c8403a"], [SKIN, "c66a3d"], dh=0.004 * ((q + 13) % 7))
    b.add(mb, "DECO_RaceHighlandStand")
    flags = 0
    for fx, fy, cols in ((-395.0, -330.0 + 12.0, (TARTAN_R, TARTAN_B)), (-322.0, -330.0 + 12.0, (TARTAN_G, TARTAN_Y)), (-300.0, -330.0 - 12.0, (TARTAN_B, "f0ece0")), (-395.0, -330.0 - 12.0, (TARTAN_G, TARTAN_R)), (-260.0, -330.0 + 12.0, (TARTAN_R, TARTAN_Y)), (-260.0, -330.0 - 12.0, (TARTAN_B, TARTAN_G))):
        mb = MB()
        S.obox(mb, fx, fy, 0.0, 0.08, 0.08, -1.0, 9.0, "2b2d33", skip=("bottom",))
        b.add(mb, "DECO_RaceHighlandFlagPole_%d" % flags)
        mb = MB()
        for k, c in enumerate(cols * 2):
            mb.face([(0.0 + k * 0.72, 0.0, 6.3), (0.72 + k * 0.72, 0.0, 6.3), (0.72 + k * 0.72, 0.0, 8.5), (0.0 + k * 0.72, 0.0, 8.5)], c, hint=(0, 1, 0))
            mb.face([(0.0 + k * 0.72, -0.004, 6.3), (0.72 + k * 0.72, -0.004, 6.3), (0.72 + k * 0.72, -0.004, 8.5), (0.0 + k * 0.72, -0.004, 8.5)], c, hint=(0, -1, 0))  # the back, 4 mm behind
        mb.build("MOV_RaceHighlandFlag_%02d" % flags, loc=(fx + 0.08, fy, 0.0))
        flags += 1


def build_piper():
    # on the gatehouse's north tower, looking down the climb. Origin at his feet; he sways in code.
    px, py, pz = GATE_X - 0.9, GATE_Y + 7.6, ZGATE + 12.0
    mb = MB()
    # legs, hose, kilt, jacket, head, bonnet: 1.4 x true size so he reads against the sky
    k = 1.4
    for sy in (1, -1):
        S.obox(mb, 0.0, sy * 0.13 * k, 0.0, 0.08 * k, 0.08 * k, 0.0, 0.52 * k, "e8e4d4", skip=("bottom", "top"))
    S.obox(mb, 0.0, 0.0, 0.0, 0.2 * k, 0.28 * k, 0.5 * k, 0.92 * k, TARTAN_R, top=TARTAN_B)
    S.obox(mb, 0.01, 0.0, 0.0, 0.16 * k, 0.24 * k, 0.92 * k, 1.42 * k, "1e2e52", top="2a5fa8", skip=("bottom",))
    S.obox(mb, 0.0, 0.0, 0.0, 0.1 * k, 0.1 * k, 1.42 * k, 1.68 * k, SKIN, skip=("bottom",))
    S.obox(mb, 0.01, 0.0, 0.0, 0.13 * k, 0.13 * k, 1.68 * k, 1.76 * k, TARTAN_B, top=TARTAN_R, skip=("bottom",))
    # the bag under the arm, three drones over the shoulder, the chanter
    S.obox(mb, -0.28 * k, 0.1 * k, 0.0, 0.2 * k, 0.13 * k, 1.05 * k, 1.34 * k, "6e2330", top="963028")
    for j, l in enumerate((0.75, 0.6, 0.6)):
        S.obox(mb, -0.3 * k - 0.11 * j * k, 0.24 * k, 0.4, 0.022 * k, 0.022 * k, 1.28 * k, (1.3 + l) * k, "2a2a2a", top="c9cdd2", skip=("bottom",))
    S.obox(mb, -0.28 * k, -0.01 * k, 0.0, 0.17 * k, 0.03 * k, 1.17 * k, 1.22 * k, "2a2a2a")
    mb.build("MOV_RaceHighlandPiper", loc=(px, py, pz + 0.01))
    mk("MK_RaceHighlandPipes", (px, py, pz + 2.0))


def markers():
    for k, name in enumerate(GATES):
        s = NM[name]
        i = tr.idx(s)
        x, y, z = b.P(i, 0.0)
        mk("MK_GATE_%02d" % k, (x, y, z), face_dir_deg(tr.tx[i], tr.ty[i]))
    # the grid on the straight, behind the start gate
    row = 0
    for back in (11.0, 21.0, 31.0, 41.0):
        for lat in (-3.6, 3.6):
            row += 1
            i = tr.idx(L_ - back - (3.0 if lat > 0 else 0.0))
            x, y, z = b.P(i, lat, 0.3)
            mk("MK_SPAWN_%02d" % row, (x, y, z), face_dir_deg(tr.tx[i], tr.ty[i]))
    mk("MK_FALL_Y", (0, 0, float(tr.z.min()) - FALL_DEPTH))
    mk("MK_TRACK_CENTER", (0, 0, 0))
    r = random.Random(101)
    spots = [(-400, -375, 4), (-250, -380, 3), (-100, -372, 5), (60, -372, 4), (220, -360, 3), (-40, -6, 9), (10, 60, 6), (55, -70, 6), (-60, 40, 9),
             (160, 90, 7), (-330, -160, 5), (-180, -200, 5), (-470, -260, 4), (140, 260, 10), (300, 300, 8), (420, 90, 9), (260, 80, 9), (-120, -60, 7)]
    for k, (x, y, h) in enumerate(spots):
        mk("MK_MIST_%02d" % k, (float(x), float(y), max(float(tr.z[int(np.argmin((tr.x - x) ** 2 + (tr.y - y) ** 2))]), WATER_Z) + h))


# =====================================================================================================================
# What the numbers must say
# =====================================================================================================================
def verify():
    R = {}
    road = build_trees(("ROAD_",))
    col = build_trees(("COL_",))
    terrain = build_trees(("DECO_RaceHighlandTerrain",))
    solid = build_trees(("SOLID_",))
    cs = build_trees(("COL_", "SOLID_"))
    N = tr.N
    # the road's surface everywhere, and no ground poking through it
    miss, poke = 0, []
    for i in range(0, N, 3):
        for lat in (0.0, -(hw(i) - 0.1), hw(i) - 0.1, -(hw(i) + SH - 0.1), hw(i) + SH - 0.1):
            p = b.P(i, lat)
            h = cast(road, (p[0], p[1], p[2] + 0.5), DOWN, 1.5)
            if h is None or abs(h[2].z - p[2]) > 0.08:
                miss += 1
            g = cast(terrain, (p[0], p[1], p[2] + 0.0), UP, 8.0)
            if g is not None:
                poke.append((round(i * tr.ds), lat, round(g[0], 2)))
    R["road_missing"] = miss
    R["ground_over_road_n"] = len(poke)
    R["ground_over_road"] = poke[:8]
    # a rail both sides at every step, at car height and at the top of its height
    gaps = []
    for i in range(1, N, 4):
        for side in (1, -1):
            for dz in (0.6, 2.7):
                p = b.P(i, side * (c0(i) - 1.0), dz)
                h = cast(col, p, (side * tr.nx[i], side * tr.ny[i], 0), 3.5)
                if h is None:
                    gaps.append((round(i * tr.ds), side, dz))
    R["rail_gaps_n"] = len(gaps)
    R["rail_gaps"] = gaps[:8]
    # 4 m rails on the viaduct
    i = tr.idx(S_HIGH)
    R["rail_top_viaduct_ok"] = all(cast(col, b.P(i, sd * (c0(i) - 1.0), 3.8), (sd * tr.nx[i], sd * tr.ny[i], 0), 3.5) is not None for sd in (1, -1))
    # headroom on every road: what is the least clear height, and over which stretch
    head, least = 1e9, None
    for i in range(0, N, 2):
        for lat in (-(hw(i) - 0.5), 0.0, hw(i) - 0.5):
            p = b.P(i, lat, 0.2)
            h = cast(solid, p, UP, 30.0)
            if h is not None and h[0] + 0.2 < head:
                head, least = h[0] + 0.2, (round(i * tr.ds), round(lat, 1), h[1])
    R["headroom_min"] = round(head, 2)
    R["headroom_where"] = least
    # the crossing's clearance
    p = b.P(tr.idx(S_LOW), 0.0)
    h = cast(road, (p[0], p[1], p[2] + 1.0), UP, 20.0)
    R["deck_over_low_road_ray"] = round(h[0] + 1.0, 2) if h else None
    # gates: on the road, clear, and how far from the other road at the crossing
    gates = []
    for k, name in enumerate(GATES):
        i = tr.idx(NM[name])
        gates.append(dict(n=name, s=round(i * tr.ds), to_cross=round(float(math.hypot(tr.x[i], tr.y[i])), 1), w=round(float(tr.w[i]), 1), z=round(float(tr.z[i]), 1)))
    R["gates"] = gates
    ss = [g["s"] for g in gates]
    R["gate_order_ok"] = all(ss[k] < ss[k + 1] for k in range(len(ss) - 1))
    # one crossing pass per leg
    legs = [(ss[k], ss[(k + 1) % len(ss)] if k + 1 < len(ss) else L_) for k in range(len(ss))]
    R["legs_with_a_pass"] = [sum(1 for c in (S_LOW, S_HIGH) if a < c < e) for a, e in legs]
    # the bots' line: nothing in the way (rays along each step at car height)
    step = max(1, int(round(8.0 / tr.ds)))
    blocked = []
    for i in range(0, N, step):
        j = (i + step) % N
        a = (tr.x[i], tr.y[i], tr.z[i] + 0.7)
        c = (tr.x[j], tr.y[j], tr.z[j] + 0.7)
        d = (c[0] - a[0], c[1] - a[1], c[2] - a[2])
        ln = math.sqrt(d[0] ** 2 + d[1] ** 2 + d[2] ** 2)
        h = cast(cs, a, d, ln)
        if h is not None:
            blocked.append((round(i * tr.ds), h[1]))
    R["path_blocked"] = blocked[:8]
    # the spawns on road, on the straight, apart
    spawns = []
    for o in sorted((o for o in bpy.data.objects if o.name.startswith("MK_SPAWN_")), key=lambda o: o.name):
        p = o.matrix_world.translation
        h = cast(road, (p.x, p.y, p.z + 1.0), DOWN, 3.0)
        spawns.append(dict(n=o.name, above=round(p.z - h[2].z, 3) if h else None, x=round(p.x, 1), y=round(p.y, 1)))
    R["spawns"] = spawns
    # shortcuts: no open line between stretches of road (other than through the crossing's two levels)
    kd = np.stack([tr.x[::8], tr.y[::8]], 1)
    open_ = []
    for ia in range(len(kd)):
        i = ia * 8
        for ja in range(len(kd)):
            j = ja * 8
            sd = abs(i - j) * tr.ds
            sd = min(sd, L_ - sd)
            dd = float(np.hypot(*(kd[ia] - kd[ja])))
            if sd < 120 or dd < 8 or dd > 70 or abs(tr.z[i] - tr.z[j]) > 6.0:
                continue
            a = (tr.x[i], tr.y[i], tr.z[i] + 1.2)
            d = (tr.x[j] - tr.x[i], tr.y[j] - tr.y[i], 0)
            if cast(cs, a, d, dd) is None:
                open_.append((round(i * tr.ds), round(j * tr.ds), round(dd)))
    R["shortcut_open"] = open_[:8]
    R["shortcut_open_n"] = len(open_)
    R["fall_y"] = round(float(tr.z.min()) - FALL_DEPTH, 2)
    R["grade_max_pct"] = round(float(np.abs(np.gradient(tr.z, tr.ds)).max()) * 100, 1)
    R["min_radius"] = round(float(1.0 / np.abs(tr.kappa).max()), 1)
    R["L"] = round(L_)
    R["road_widths"] = [round(float(tr.w.min()), 1), round(float(tr.w.max()), 1)]
    R["bank_max_deg"] = round(float(np.degrees(np.abs(tr.bank)).max()), 2)
    R["bank_crossing"] = [round(float(np.degrees(tr.bank[tr.idx(S_LOW)])), 3), round(float(np.degrees(tr.bank[tr.idx(S_HIGH)])), 3)]
    # dims of the named parts
    dims = {}
    for nm in ("SOLID_RaceHighlandViaduct", "SOLID_RaceHighlandCastleGate"):
        o = bpy.data.objects[nm]
        vs = [v.co for v in o.data.vertices]
        dims[nm] = [round(max(v[a] for v in vs) - min(v[a] for v in vs), 2) for a in range(3)]
    R["dims"] = dims
    return R


def main():
    KZ = [(NM["chi1"] - 25, NM["chi1"] + 18, 1), (NM["chi1"] - 25, NM["chi1"] + 18, -1), (NM["court"] - 24, NM["court"] + 24, 1), (NM["court"] - 24, NM["court"] + 24, -1)]
    def road_colour(s, c, a):
        if abs(s - S_HIGH) < VIADUCT_X + 4.0:      # setts on the viaduct
            return STONE_DARK if c in (0, 6) else (STONE_TOP if c in (1, 5) else (STONE[0] if (a % 4 < 2) else STONE[1]))
        if NM["chi2"] - 8 < s < NM["breach"] + 6:  # cobbles through the castle
            return STONE_DARK if c in (0, 6) else (COBBLE if (a % 3) else COBBLE2)
        return None
    b.color_override = road_colour
    b.road(kerb_zones=KZ)
    build_edges()
    build_viaduct()
    s_b1 = s_near(-268, -26, NM["g_west"], NM["g_west"] + 300)
    s_b2 = s_near(-215, -330, 0, 260)
    ground, levels = build_ground()
    build_water()
    stone_bridge("Moor", s_b1)
    stone_bridge("Loch", s_b2)
    build_castle()
    build_paddocks(levels)
    build_crofts(levels)
    build_stones(ground, levels)
    build_scatter(ground)
    build_backdrop(ground)
    build_start()
    build_piper()
    markers()

    INFO["checks"] = verify()
    new = L.finish(OUT_BLEND)
    per, total = L.stats()
    INFO["new_palette_cells"] = new
    INFO["tris"] = total
    INFO["top_objects"] = sorted(per.items(), key=lambda e: -e[1])[:6]
    INFO["objects"] = len(bpy.data.objects)
    INFO["degenerate"] = [o.name for o in bpy.data.objects if o.type == "MESH" and any(p.area < 1e-7 for p in o.data.polygons)]
    # the centre line (every ~8 m) and the gates, in Blender coordinates, for the bots (as Tracks/export_path.py)
    gates = sorted((o for o in bpy.data.objects if o.name.startswith("MK_GATE_")), key=lambda o: o.name)
    gate_points = [round(float(c), 3) for o in gates for c in o.location]
    step = max(1, int(round(8.0 / tr.ds)))
    path = [round(float(c), 3) for i in range(0, tr.N, step) for c in (tr.x[i], tr.y[i], tr.z[i])]
    with open(OUT_PATH, "w", encoding="utf-8") as f:
        json.dump({"gates": gate_points, "path": path}, f)
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in bpy.data.objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.export_scene.fbx(filepath=OUT_FBX, use_selection=True, object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                             use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='AUTO')
    with open(REPORT, "w", encoding="utf-8") as f:
        json.dump(INFO, f, indent=1, default=float)
    print("CHECKS", json.dumps({k: v for k, v in INFO["checks"].items() if k not in ("gates", "spawns")}, default=float))
    print("TRIS", total, "OBJECTS", INFO["objects"], "NEW", new, "DEGEN", len(INFO["degenerate"]), "PATHPTS", len(path) // 3)
    print("EXPORTED", OUT_FBX, os.path.getsize(OUT_FBX))


main()
