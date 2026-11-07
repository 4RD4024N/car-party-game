# -*- coding: utf-8 -*-
# KingDesertWadiLayout.py - KRAL ARABASI: Cöl Kalesi (wadi). The one source of the layout's numbers.
#   Pure Python (no bpy): KingDesertWadi.py builds the models from it, and run on its own it
#     1) checks the bots' road graph exactly as BotNavGraph builds it (a sphere of 1.1 m at 1.5 m over each point):
#        every link it would make must be really drivable (not across a bank), the graph must be one piece;
#     2) checks every spawn, prop and node is on the ground it should be on;
#     3) writes Assets/_Game/Scripts/Runtime/Modes/Party/KingCarMode.KingDesertWadi.Data.cs.
# Coordinates: (x, z) = Unity from the arena's centre = Blender (X, Y). y up, the field at 0, the wadi's bed at -2.
import bisect, math, os

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
OUT_CS = os.path.join(BASE, "Assets", "_Game", "Scripts", "Runtime", "Modes", "Party", "KingCarMode.KingDesertWadi.Data.cs")

HALF_X, HALF_Z = 60.0, 85.0
FLOOR_X, FLOOR_Z = 62.0, 87.0  # the floor runs under the outer walls
DEPTH = 2.0
BED_HALF = 6.5     # m across the flow
BANK = 1.0         # m across the flow: 63 degrees, a wall to a car and to the bots' look-ahead (normal.y .447: under .5, over .4)
AMP, WAVE = 18.0, 40.0
BEND_END, HEAD_END = 32.0, 44.0  # the curve eases straight for the last metres to the head of the wadi
HEAD_FOOT = 31.0   # where the head ramp starts up
RAMP_TOP = 36.5    # the side ramps' top edge (x)
RAMP_Z = (14.0, 26.0)
ROW_STEP = 2.0

BRIDGE_TOP, BRIDGE_UNDER = 1.5, 1.1
BRIDGE_SPAN, BRIDGE_FOOT = 8.5, 15.5  # along its axis from the middle
BRIDGE_WIDE, PARAPET, PARAPET_TOP = 4.0, 0.35, 2.1


def centre(z):
    a = abs(z)
    s = 1.0 if z >= 0 else -1.0
    if a <= BEND_END:
        return s * AMP * math.sin(math.pi * a / WAVE)
    if a >= HEAD_END:
        return 0.0
    # Hermite from the sine's end to straight at the head.
    h = HEAD_END - BEND_END
    t = (a - BEND_END) / h
    p0 = AMP * math.sin(math.pi * BEND_END / WAVE)
    m0 = AMP * math.pi / WAVE * math.cos(math.pi * BEND_END / WAVE) * h
    return s * ((2 * t**3 - 3 * t**2 + 1) * p0 + (t**3 - 2 * t**2 + t) * m0)


def slope(z):
    e = 0.01
    return (centre(z + e) - centre(z - e)) / (2 * e)


def bed_y(z):
    a = abs(z)
    if a <= HEAD_FOOT:
        return -DEPTH
    if a >= HEAD_END:
        return 0.0
    return -DEPTH * (HEAD_END - a) / (HEAD_END - HEAD_FOOT)


def _half_row(z):
    """For z >= 0: (x rim left, x bed left, x bed right, x rim right, bed y)."""
    k = math.sqrt(1 + slope(z) ** 2)
    y = bed_y(z)
    c = centre(z)
    hw = BED_HALF * k
    bk = max(0.1, BANK * k * (-y / DEPTH))
    x1, x2, x3, x4 = c - hw - bk, c - hw, c + hw, c + hw + bk
    if RAMP_Z[0] - 1e-6 <= z <= RAMP_Z[1] + 1e-6:
        x4 = RAMP_TOP
    return x1, x2, x3, x4, y


def row(z):
    if z >= 0:
        return _half_row(z)
    x1, x2, x3, x4, y = _half_row(-z)
    return -x4, -x3, -x2, -x1, y


def _row_zs():
    zs = [-FLOOR_Z, -HEAD_END - 2.0]
    n = int(round(HEAD_END * 2 / ROW_STEP))
    zs += [-HEAD_END + i * ROW_STEP for i in range(n + 1)]
    zs += [HEAD_END + 2.0, FLOOR_Z]
    return zs


ROW_Z = _row_zs()
ROWS = [(z,) + row(0.0 if abs(z) < 1e-9 else (max(-HEAD_END, min(HEAD_END, z)))) for z in ROW_Z]


def terrain(x, z):
    """The surface's height (the two rows' sections blended)."""
    if abs(x) > FLOOR_X or abs(z) >= FLOOR_Z:
        return 0.0
    i = max(0, min(len(ROW_Z) - 2, bisect.bisect_right(ROW_Z, z) - 1))
    r0, r1 = ROWS[i], ROWS[i + 1]
    t = (z - r0[0]) / (r1[0] - r0[0])
    x1, x2, x3, x4 = (r0[j] + (r1[j] - r0[j]) * t for j in range(1, 5))
    y = r0[5] + (r1[5] - r0[5]) * t
    if x <= x1 or x >= x4:
        return 0.0
    if x < x2:
        return y * (x - x1) / max(x2 - x1, 1e-6)
    if x > x3:
        return y * (x4 - x) / max(x4 - x3, 1e-6)
    return y


def land_clear(x, z, r):
    """No wadi (nothing under -5 cm) within r of this point: on the flat field."""
    if terrain(x, z) < -0.05:
        return False
    for q in range(1, 5):
        rr = r * q / 4
        for k in range(16):
            a = k * math.pi / 8
            if terrain(x + rr * math.cos(a), z + rr * math.sin(a)) < -0.05:
                return False
    return True


# ---------------------------------------------------------------- the bridge
_s0 = slope(0.0)
_n0 = math.sqrt(1 + _s0 * _s0)
U = (1 / _n0, -_s0 / _n0)        # across the wadi at the middle (x, z): the bridge's axis, +u to the south-east bank
V = (-U[1], U[0])
BRIDGE_YAW = math.degrees(math.atan2(U[0], U[1]))


def bridge_uv(x, z):
    return x * U[0] + z * U[1], x * V[0] + z * V[1]


def deck(x, z):
    """The top of the bridge here, or None off it."""
    u, v = bridge_uv(x, z)
    if abs(v) > BRIDGE_WIDE or abs(u) > BRIDGE_FOOT:
        return None
    if abs(u) <= BRIDGE_SPAN:
        return BRIDGE_TOP
    return BRIDGE_TOP * (BRIDGE_FOOT - abs(u)) / (BRIDGE_FOOT - BRIDGE_SPAN)


def bridge_solid(x, y, z):
    u, v = bridge_uv(x, z)
    au, av = abs(u), abs(v)
    if au > BRIDGE_FOOT or av > BRIDGE_WIDE + PARAPET:
        return False
    if av > BRIDGE_WIDE:
        return au <= BRIDGE_SPAN and BRIDGE_UNDER <= y <= PARAPET_TOP
    if au <= BRIDGE_SPAN:
        return BRIDGE_UNDER <= y <= BRIDGE_TOP
    return y <= BRIDGE_TOP * (BRIDGE_FOOT - au) / (BRIDGE_FOOT - BRIDGE_SPAN)


# ---------------------------------------------------------------- what stands on the field
class Solid:
    __slots__ = ("name", "x", "z", "hx", "hz", "yaw", "y0", "y1", "cos", "sin", "reach")

    def __init__(self, name, x, z, sx, sz, y0, y1, yaw=0.0):
        self.name, self.x, self.z, self.hx, self.hz, self.yaw, self.y0, self.y1 = name, x, z, sx / 2, sz / 2, yaw, y0, y1
        self.cos, self.sin = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
        self.reach = math.hypot(self.hx, self.hz)

    def local(self, x, z):
        dx, dz = x - self.x, z - self.z
        # Unity's yaw: local (lx, lz) -> world (lx cos + lz sin, -lx sin + lz cos).
        return dx * self.cos - dz * self.sin, dx * self.sin + dz * self.cos

    def has(self, x, y, z, pad=0.0):
        if y < self.y0 - pad or y > self.y1 + pad:
            return False
        lx, lz = self.local(x, z)
        return abs(lx) <= self.hx + pad and abs(lz) <= self.hz + pad


SOLIDS = []


def _castle_solids():
    S = SOLIDS.append
    S(Solid("outer", -HALF_X - 0.75, 0, 1.5, 173, 0, 6))
    S(Solid("outer", HALF_X + 0.75, 0, 1.5, 173, 0, 6))
    S(Solid("outer", 0, -HALF_Z - 0.75, 120, 1.5, 0, 6))
    S(Solid("outer", 0, HALF_Z + 0.75, 120, 1.5, 0, 6))
    for s in (-1, 1):
        front = s * (HALF_Z - 23)
        mid = (front + s * HALF_Z) / 2
        for x in (-20, 20):
            S(Solid("castle", x, mid, 1.5, 23, 0, 6))
            S(Solid("tower", x, front, 6, 6, 0, 12))
        for x in (-13.5, 13.5):
            S(Solid("castle", x, front, 13, 1.5, 0, 6))
        S(Solid("throne", 0, s * (HALF_Z - 4), 3, 2, 0, 2.5))


# (x, z) of each prop, on the half that gets mirrored through the middle (x, z) -> (-x, -z); the field stays fair.
WELLS = [(-27.0, 27.0)]
PALMS = [(-33.0, 27.0), (-24.0, 21.5), (-21.5, 30.5), (-29.0, 34.0),  # round the well, back on the west bank
         (-25.0, 50.0), (25.0, 50.0), (-36.0, 47.0), (36.0, 47.0), (52.0, 34.0), (-52.0, 16.0), (-34.0, 2.0), (48.0, 14.0)]
HOUSES = [(44.0, 0.0)]
MARKERS = [(37.2, 12.6), (37.2, 27.4), (-8.5, 45.5), (8.5, 45.5)]  # the ramps' posts
ROCK_SIZE = (2.8, 2.6, 2.2)  # x, y, z of its box
ROCKS = [(6.0, 1), (20.0, -1), (29.0, 1)]  # (z, the side of the bed) on the northern half


def rock_at(z, side):
    k = math.sqrt(1 + slope(z) ** 2)
    return centre(z) + side * 3.7 * k, z


def _mirror(items):
    return items + [(-x, -z) for x, z in items]


def _along(z0, z1, spacing):
    """Points (z) spaced by arc length along the middle line."""
    out = []
    z, run = z0, 0.0
    step = 0.1
    while z <= z1:
        if run <= 0.0:
            out.append(z)
            run = spacing
        n = math.sqrt(1 + slope(z) ** 2)
        run -= step * n
        z += step
    return out


def _stalls():
    """Stalls on the rims: a lane of about 2 m between each and the bank, gaps to drop in by, none by a ramp or the bridge."""
    out = []
    near_props = WELLS + PALMS + [(-x, -z) for x, z in WELLS + PALMS]
    for side in (1, -1):
        for z in _along(0.5, 41.0, 1.0):
            n = math.sqrt(1 + slope(z) ** 2)
            nx, nz = side / n, -side * slope(z) / n  # away from the bed
            for offset in (11.1, 12.5, 14.0, 15.5):  # on an inner bend the rim comes round: further back
                x, sz = centre(z) + nx * offset, z + nz * offset
                u, v = bridge_uv(x, sz)
                if abs(u) < BRIDGE_FOOT + 3 and abs(v) < BRIDGE_WIDE + 5:
                    continue
                if x > 0 and sz > 0 and RAMP_Z[0] - 6 < sz < RAMP_Z[1] + 6 and x > 20:
                    continue
                if abs(sz) > 43 or abs(x) > 52:
                    continue
                yaw = math.degrees(math.atan2(-nz, nx))  # the model's back (+X) away from the wadi, its counter to the wadi
                s = Solid("stall", x, sz, 3.5, 8, 0, 4, yaw)
                if not all(land_clear(x + a * s.cos + b * s.sin, sz - a * s.sin + b * s.cos, 1.2) for a in (-1.75, 1.75) for b in (-4, 0, 4)):
                    continue
                if any(math.hypot(x - q[0], sz - q[1]) < 7.0 for q in near_props):
                    continue
                if any(math.hypot(x - q[0], sz - q[1]) < 11.5 for q in out):
                    continue
                out.append((round(x, 2), round(sz, 2), round(yaw, 1)))
                break
    return out


STALLS = _stalls()
STALLS_ALL = STALLS + [(-x, -z, round(yaw + 180.0, 1)) for x, z, yaw in STALLS]


def _banks():
    """The bank's rock pieces along the steep runs (not on a ramp, not at the head), local +X (the proud face) to the bed."""
    out = []
    offset = BED_HALF + BANK / 2
    for side in (1, -1):
        for z in _along(0.0, HEAD_FOOT - 1.0, 6.2):
            if side > 0 and RAMP_Z[0] - 2.5 < z < RAMP_Z[1] + 2.5:
                continue
            n = math.sqrt(1 + slope(z) ** 2)
            nx, nz = side / n, -side * slope(z) / n
            x, sz = centre(z) + nx * offset, z + nz * offset
            if abs(sz) < 0.5:
                pass
            u, v = bridge_uv(x, sz)
            if abs(v) < BRIDGE_WIDE + 0.2:
                continue  # under the bridge's abutment
            # local +X toward the bed: (cos yaw, -sin yaw) = (-nx, -nz)
            yaw = math.degrees(math.atan2(nz, -nx))
            out.append((round(x, 2), round(sz, 2), round(yaw, 1)))
    return out


BANKS = _banks()
BANKS_ALL = BANKS + [(-x, -z, round(yaw + 180.0, 1)) for x, z, yaw in BANKS]
ROCKS_ALL = _mirror([rock_at(z, side) for z, side in ROCKS])
WELLS_ALL = _mirror(WELLS)
PALMS_ALL = _mirror(PALMS)
HOUSES_ALL = _mirror(HOUSES)
MARKERS_ALL = _mirror(MARKERS)
# The dust devils' beat along the bed, each one's half of the wadi, away from the bridge.
DEVIL_Z = [z for z in _along(7.0, 30.0, 3.0)]
DEVIL_PATH = [(round(centre(z), 2), round(z, 2)) for z in DEVIL_Z]


def _prop_solids():
    S = SOLIDS.append
    for x, z in WELLS_ALL:
        S(Solid("well", x, z, 4, 4, 0, 3))
    for x, z in PALMS_ALL:
        S(Solid("palm", x, z, 0.8, 0.8, 0, 7))
    for x, z in HOUSES_ALL:
        S(Solid("house", x, z, 10, 14, 0, 6.2))
    for x, z in MARKERS_ALL:
        S(Solid("marker", x, z, 1, 1, 0, 3))
    for x, z, yaw in STALLS_ALL:
        S(Solid("stall", x, z, 3.5, 8, 0, 4, yaw))
    for x, z in ROCKS_ALL:
        S(Solid("rock", x, z, ROCK_SIZE[0], ROCK_SIZE[2], -2, -2 + ROCK_SIZE[1]))


_castle_solids()
_prop_solids()


# ---------------------------------------------------------------- the bots' road points
SWEEP_R, SWEEP_H = 1.1, 1.5
MAX_LINK = 24.0
BED_NODE_LIFT = 0.3   # over the bed: the sweep then fits under the bridge
RIM_LIFT = 0.5
RIM_CLEAR = 6.5       # m from the bank: nearer, the sweep from the bed would clear the crest


def _inside_castle(x, z):
    return abs(x) < 21.5 and abs(z) > 60.5


def solid_near(x, z, r, y=0.6):
    return any(s.has(x, y, z, r) for s in SOLIDS)


def _bed_nodes():
    out = []
    zs = [0.0, 7.0, 14.0, 20.0, 26.0, 31.0]
    for z in zs:
        out.append((round(centre(z), 2), round(bed_y(z) + BED_NODE_LIFT, 2), z))
        if z > 0:
            out.append((round(-centre(z), 2), round(bed_y(z) + BED_NODE_LIFT, 2), -z))
    return out


def _hand_nodes():
    out = []
    for s in (-1, 1):
        for x, z in ((0, 74), (-12, 70), (12, 70), (-12, 79), (12, 79), (0, 66), (0, 56), (0, 47.5)):
            out.append((float(x), RIM_LIFT, float(s * z)))
    # The side ramps' tops, and the bridge: its crown and both feet.
    out.append((39.0, RIM_LIFT, 20.0))
    out.append((-39.0, RIM_LIFT, -20.0))
    out.append((0.0, BRIDGE_TOP + RIM_LIFT, 0.0))
    for s in (-1, 1):
        out.append((round(s * U[0] * 19.5, 2), RIM_LIFT, round(s * U[1] * 19.5, 2)))
    return out


def _grid_nodes(taken):
    out = []
    step = 12.0
    zi = 0
    z = -84.0
    while z <= 84.0:
        x = -56.0 + (6.0 if zi % 2 else 0.0)
        while x <= 56.0:
            ok = not _inside_castle(x, z) and not solid_near(x, z, 2.7) and land_clear(x, z, RIM_CLEAR)
            u, v = bridge_uv(x, z)
            if abs(u) < BRIDGE_FOOT + 11.0 and abs(v) < BRIDGE_WIDE + 8.0:
                ok = False  # the bridge is reached by its feet, not over its side
            if min(math.hypot(x - 26.5, z - 29.0), math.hypot(x + 26.5, z + 29.0), math.hypot(x - 26.5, z - 11.0), math.hypot(x + 26.5, z + 11.0)) < 9.0:
                ok = False  # by a side ramp's flare: from here the sweep would reach down over it
            if min(math.hypot(x - 2.0, abs(z) - 24.0), math.hypot(x + 2.0, abs(z) - 24.0)) < 8.0:
                ok = False  # the head ramp's top would see it across the bank's corner
            if ok and all(math.hypot(x - t[0], z - t[2]) > 5.0 for t in taken):
                out.append((x, RIM_LIFT, z))
            x += step
        z += step
        zi += 1
    return out


BED_NODES = _bed_nodes()
_hand = _hand_nodes()
NODES = BED_NODES + _hand + _grid_nodes(BED_NODES + _hand)

_SPHERE = []
for _a in range(8):
    _SPHERE.append((math.cos(_a * math.pi / 4), 0.0, math.sin(_a * math.pi / 4)))
    _SPHERE.append((0.7 * math.cos(_a * math.pi / 4), -0.7, 0.7 * math.sin(_a * math.pi / 4)))
    _SPHERE.append((0.7 * math.cos(_a * math.pi / 4), 0.7, 0.7 * math.sin(_a * math.pi / 4)))
_SPHERE.append((0.0, -1.0, 0.0))
_SPHERE.append((0.0, 1.0, 0.0))
_SPHERE.append((0.0, 0.0, 0.0))


def sweep_clear(a, b):
    """As BotNavGraph.Sweep: a sphere of 1.1 m at 1.5 m over both points hits nothing fixed."""
    ax, ay, az = a[0], a[1] + SWEEP_H, a[2]
    bx, by, bz = b[0], b[1] + SWEEP_H, b[2]
    d = math.dist((ax, ay, az), (bx, by, bz))
    near = []
    for s in SOLIDS:
        # Only what the sweep's footprint can reach.
        cx, cz = s.x, s.z
        t = max(0.0, min(1.0, ((cx - ax) * (bx - ax) + (cz - az) * (bz - az)) / max((bx - ax) ** 2 + (bz - az) ** 2, 1e-6)))
        if math.hypot(ax + (bx - ax) * t - cx, az + (bz - az) * t - cz) <= s.reach + SWEEP_R + 0.1:
            near.append(s)
    n = max(1, int(d / 0.45))
    for i in range(n + 1):
        t = i / n
        px, py, pz = ax + (bx - ax) * t, ay + (by - ay) * t, az + (bz - az) * t
        for ox, oy, oz in _SPHERE:
            qx, qy, qz = px + ox * SWEEP_R, py + oy * SWEEP_R, pz + oz * SWEEP_R
            if qy < terrain(qx, qz) or bridge_solid(qx, qy, qz):
                return False
            for s in near:
                if s.has(qx, qy, qz):
                    return False
    return True


def ground_for(x, z, y):
    """The surface a car at height y here would stand on: the bridge's deck if it is about that high, else the terrain."""
    d = deck(x, z)
    t = terrain(x, z)
    if d is not None and y > d - 1.0:
        return max(d, t)
    return t


def drivable(a, b):
    """A car could drive it both ways: no step or slope a car can't climb along the straight line."""
    n = max(1, int(math.hypot(b[0] - a[0], b[2] - a[2]) / 0.5))
    prev = None
    for i in range(n + 1):
        t = i / n
        x, z = a[0] + (b[0] - a[0]) * t, a[2] + (b[2] - a[2]) * t
        h = ground_for(x, z, a[1] + (b[1] - a[1]) * t)
        if prev is not None and abs(h - prev) > 0.5 * 0.5:   # 0.5 m/m, 27 degrees
            return False
        prev = h
    return True


def check():
    n = len(NODES)
    links = [[] for _ in range(n)]
    bad = []
    count = 0
    for i in range(n):
        for j in range(i + 1, n):
            if math.dist(NODES[i], NODES[j]) > MAX_LINK:
                continue
            if sweep_clear(NODES[i], NODES[j]):
                count += 1
                links[i].append(j)
                links[j].append(i)
                if not drivable(NODES[i], NODES[j]):
                    bad.append((NODES[i], NODES[j]))
    seen = {0}
    todo = [0]
    while todo:
        for j in links[todo.pop()]:
            if j not in seen:
                seen.add(j)
                todo.append(j)
    lost = [NODES[i] for i in range(n) if i not in seen]
    print("NAV nodes", n, "links", count, "bad", len(bad), "unreached", len(lost))
    for b in bad[:30]:
        print("  BAD", b)
    for l in lost[:30]:
        print("  LOST", l)

    # Bed nodes only leave the bed by a ramp.
    bed = set(range(len(BED_NODES)))
    exits = sorted({(NODES[j][0], NODES[j][2]) for i in bed for j in links[i] if j not in bed})
    print("exits from the bed to", exits)

    # What must stand on the flat, or in the bed.
    problems = []
    for s in (-1, 1):
        problems += [("king", 0, s * (HALF_Z - 12))] if not land_clear(0, s * (HALF_Z - 12), 3) else []
        for index in range(7):
            x = (index % 6 - 2.5) * 6
            z = s * (HALF_Z - 30 - (index // 6) * 7)
            if not land_clear(x, z, 3.0) or solid_near(x, z, 1.5):
                problems.append(("spawn", x, z))
    for name, items, r in (("well", WELLS_ALL, 3.5), ("palm", PALMS_ALL, 2.0), ("house", HOUSES_ALL, 9.0), ("marker", MARKERS_ALL, 0.8)):
        for x, z in items:
            if not land_clear(x, z, r):
                problems.append((name, x, z))
    for x, z in ROCKS_ALL:
        if terrain(x, z) > -1.99 or terrain(x + 1.6, z) > -1.99 or terrain(x - 1.6, z) > -1.99:
            problems.append(("rock", x, z))
    # The stalls' lane.
    print("stalls", len(STALLS_ALL), "banks", len(BANKS_ALL), "rocks", len(ROCKS_ALL), "problems", problems)

    # Clearances: the narrowest the bed gets past a rock.
    for z, side in ROCKS:
        x, _ = rock_at(z, side)
        k = math.sqrt(1 + slope(z) ** 2)
        print("  rock z", z, "lane m across the flow", round((BED_HALF * k + abs(x - centre(z)) - ROCK_SIZE[0] / 2) / k, 2))
    return not bad and not lost and not problems


# ---------------------------------------------------------------- the C# data
def _vec2s(items, pad="            "):
    return ",\n".join(pad + ", ".join(f"new Vector2({x:.2f}f, {z:.2f}f)" for x, z in items[i:i + 4]) for i in range(0, len(items), 4))


def _vec3s(items, pad="            "):
    return ",\n".join(pad + ", ".join(f"new Vector3({a:.2f}f, {b:.2f}f, {c:.2f}f)" for a, b, c in items[i:i + 3]) for i in range(0, len(items), 3))


def write_cs():
    rows = ",\n".join("            { " + ", ".join(f"{v:.3f}f" for v in r) + " }" for r in ROWS)
    text = f"""// Generated by ArtSource/Maps/_build/KingDesertWadiLayout.py: its numbers, the models' and the collider's alike. Do not edit.
using UnityEngine;

namespace CarParty.Modes
{{
    /// <summary>The wadi's layout (x, z from the courtyard's middle; y from the field's level).</summary>
    public static class KingDesertWadiData
    {{
        /// <summary>The ground's sections, south to north: z, x rim left, x bed left, x bed right, x rim right, the bed's y.</summary>
        public static readonly float[,] Rows =
        {{
{rows}
        }};

        public const float FloorHalfX = {FLOOR_X:.1f}f;
        public const float BridgeTop = {BRIDGE_TOP}f, BridgeUnder = {BRIDGE_UNDER}f, BridgeSpan = {BRIDGE_SPAN}f, BridgeFoot = {BRIDGE_FOOT}f;
        public const float BridgeWide = {BRIDGE_WIDE}f, BridgeParapet = {PARAPET}f, BridgeParapetTop = {PARAPET_TOP}f;
        public const float BridgeYaw = {BRIDGE_YAW:.3f}f;
        public const float NavReach = {MAX_LINK}f;

        /// <summary>x, z, yaw: counter to the wadi.</summary>
        public static readonly Vector3[] Stalls =
        {{
{_vec3s(STALLS_ALL)}
        }};

        /// <summary>x, z, yaw: the rock's proud face (local +X) to the bed.</summary>
        public static readonly Vector3[] Banks =
        {{
{_vec3s(BANKS_ALL)}
        }};

        public static readonly Vector2[] Wells =
        {{
{_vec2s(WELLS_ALL)}
        }};

        public static readonly Vector2[] Palms =
        {{
{_vec2s(PALMS_ALL)}
        }};

        public static readonly Vector2[] Houses =
        {{
{_vec2s(HOUSES_ALL)}
        }};

        public static readonly Vector2[] Markers =
        {{
{_vec2s(MARKERS_ALL)}
        }};

        public static readonly Vector2[] Rocks =
        {{
{_vec2s(ROCKS_ALL)}
        }};

        public const float RockWidth = {ROCK_SIZE[0]}f, RockHeight = {ROCK_SIZE[1]}f, RockDepth = {ROCK_SIZE[2]}f;

        /// <summary>A dust devil's beat along the bed (x, z); the other one's is this through the middle.</summary>
        public static readonly Vector2[] DevilPath =
        {{
{_vec2s(DEVIL_PATH)}
        }};

        /// <summary>The bots' road points, x, y, z; checked against BotNavGraph's sweep (see the script).</summary>
        public static readonly Vector3[] Nav =
        {{
{_vec3s(NODES)}
        }};
    }}
}}
"""
    with open(OUT_CS, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)


if __name__ == "__main__":
    ok = check()
    print("CHECK", "OK" if ok else "FAILED")
    write_cs()
