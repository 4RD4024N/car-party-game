# -*- coding: utf-8 -*-
# tron map "Devre Kartı" (parts for the code-built arena, TronMode.Map.Circuit.cs): a motherboard at car scale
# run: blender -b --factory-startup --python ArtSource/Maps/_build/TronCircuit.py
# out: Assets/_Game/Art/Resources/Party/TronCircuit<Part>.fbx, ArtSource/Maps/TronCircuit.blend, TronCircuit_report.json
# Traces carries a second UV layer (Flow) for its shader (CarParty/Tron Circuit Trace): x metres along the bus from the board's
# middle, y which trace it is; the data packets run along x.
# Blender (x, y, z) is Unity (x, z, height) once ArenaKit has turned the model. Board, Traces and Surround are laid in arena
# coordinates (origin the arena's middle, floor top z = 0, made for half = 90). A component stands on z = 0 round its own middle;
# the code fits it to its row's footprint, so its box here must be that footprint (KINDS).
import bpy, math, os, sys, json, random

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402
A = F.A

OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "TronCircuit.blend")
OUT_REPORT = os.path.join(HERE, "TronCircuit_report.json")

EPOXY = "#1F1F24"
EPOXY_L = "#2A2A2E"
EPOXY_T = "#333339"
SLOT = "#232428"
STEEL = "#8F979F"
STEEL_L = "#B6BDC4"
STEEL_D = "#5A5F66"
STEEL_DD = "#3A3C41"
ALU = "#9AA1A9"
ALU_L = "#C9CDD2"
TIN = "#62666C"
GOLD = "#C99A12"
GOLD_D = "#8A6A2E"
COPPER = "#C66A3D"
COPPER_D = "#A65C2A"
PCB = "#266B33"
PCB_D = "#1A5C28"
NAVY = "#16223A"
NAVY_L = "#1E2E52"
PURPLE = "#40335A"
CREAM = "#B5AD98"
CREAM_D = "#8D8770"
HOLE = "#1F1D1C"
# board: copper under the mask is a lighter green than the bare board (the code's floor box), print is a dull grey
MASK_L = "#2F4A2B"
ZONE = "#2F3A27"
SILK = "#55584F"
# glowing traces (the code draws them with its trace shader: lit copper with its own glow): copper lines, amber vias
GLOW = "#C9661A"
GLOW_VIA = "#D9A441"

HALF = 90.0
# kind: round, half x (or radius), half y, height
KINDS = {
    "Cpu": (False, 6.5, 6.5, 7.0),
    "Ram": (False, 8.0, 4.5, 5.0),
    "Chipset": (False, 5.5, 5.5, 2.6),
    "CapBig": (True, 2.3, 2.3, 6.5),
    "Cap": (True, 1.3, 1.3, 3.6),
    "Chip": (False, 3.5, 2.2, 1.6),
    "Qfp": (False, 3.5, 3.5, 1.5),
    "Coil": (False, 2.5, 2.5, 3.2),
    "Slot": (False, 10.0, 1.2, 2.4),
}
# the same rows as CircuitMap.Obstacles in TronMode.Map.Circuit.cs: kind, x, z, yaw (Unity degrees, clockwise from above)
OBSTACLES = [
    ("Cap", 17, 17, 0), ("Cap", -17, 17, 0), ("Cap", -17, -17, 0), ("Cap", 17, -17, 0),
    ("Cpu", 0, 35.5, 0), ("Ram", 0, -35.5, 0), ("Chipset", 35.5, 0, 0),
    ("CapBig", -35.5, -6.2, 0), ("CapBig", -35.5, 0, 0), ("CapBig", -35.5, 6.2, 0),
    ("Slot", 0, 74, 0), ("Slot", 74, 0, 90), ("Chip", 0, -73, 0), ("Chip", -73, 0, 90),
    ("Chip", 60, 60, 45), ("Cap", 75, 48, 0), ("Cap", 48, 75, 0),
    ("Coil", -60, 60, 0), ("Cap", -75, 48, 0), ("Cap", -48, 75, 0),
    ("Qfp", -60, -60, 45), ("Cap", -75, -48, 0), ("Cap", -48, -75, 0),
    ("Coil", 60, -60, 45), ("Cap", 75, -48, 0), ("Cap", 48, -75, 0),
]

# glowing buses, given for the north-east quarter and turned into the other three
AXIS_FROM, AXIS_TO = 8.6, 103.0
DIAG_FROM, DIAG_TO = 6.2, 56.6
BENT = [(14.0, 27.0), (14.0, 40.0), (26.0, 52.0), (40.0, 52.0), (48.0, 60.0), (48.0, 73.4)]
# along each axis (north, east, south, west): the big part's near and far face, the edge part's near and far face, traces in and out
AXIS = [(29.0, 42.0, 72.8, 75.2, 5, 5), (30.0, 41.0, 72.8, 75.2, 5, 5), (31.0, 40.0, 70.8, 75.2, 5, 3), (33.2, 37.8, 70.8, 75.2, 3, 3)]
TRACE_W, TRACE_PITCH = 0.34, 0.8

# as in CircuitMap: the ring cars start on, how far a point dies from a part, how wide bots pass
SPAWN_RADIUS, SPAWN_PHASE, SPAWN_TURN, SPAWN_RUN = 56.0, 22.5, 35.0, 30.0
PAD, BOT_ROOM = 0.75, 2.0


def J(seed):
    r = random.Random(seed)
    return lambda a, b: r.uniform(a, b)


def quarter(p, q):
    """q quarter turns clockwise seen from above: (x, y) -> (y, -x)."""
    x, y = p
    for _ in range(q % 4):
        x, y = y, -x
    return (x, y)


def axes(yaw):
    c, s = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
    return (c, -s), (s, c)


def local(o, x, y):
    kind, ox, oy, yaw = o
    ax, ay = axes(yaw)
    rx, ry = x - ox, y - oy
    return rx * ax[0] + ry * ax[1], rx * ay[0] + ry * ay[1]


def gap_to(o, x, y):
    """Metres from a point to a part's footprint (negative inside)."""
    rnd, hx, hy, _ = KINDS[o[0]]
    if rnd:
        return math.hypot(x - o[1], y - o[2]) - hx
    lx, ly = local(o, x, y)
    dx, dy = abs(lx) - hx, abs(ly) - hy
    if dx <= 0 and dy <= 0:
        return max(dx, dy)
    return math.hypot(max(dx, 0.0), max(dy, 0.0))


def seg_dist(p, a, b):
    abx, aby = b[0] - a[0], b[1] - a[1]
    l2 = abx * abx + aby * aby
    t = max(0.0, min(1.0, ((p[0] - a[0]) * abx + (p[1] - a[1]) * aby) / l2)) if l2 > 1e-9 else 0.0
    return math.hypot(p[0] - a[0] - abx * t, p[1] - a[1] - aby * t)


def buses():
    """(path, traces, via at the start, via at the end, line) of every glowing bus; pieces of one line (cut by the parts on it) share its number."""
    out = []
    for q in range(4):
        near, far, edge_near, edge_far, n_in, n_out = AXIS[q]
        out.append(([quarter((0.0, AXIS_FROM), q), quarter((0.0, near + 0.3), q)], n_in, False, False, q * 4))
        out.append(([quarter((0.0, far - 0.3), q), quarter((0.0, edge_near + 0.3), q)], n_out, False, False, q * 4))
        out.append(([quarter((0.0, edge_far - 0.3), q), quarter((0.0, AXIS_TO), q)], 3, False, True, q * 4))
        out.append(([quarter((DIAG_FROM, DIAG_FROM), q), quarter((16.2, 16.2), q)], 3, False, True, q * 4 + 1))
        out.append(([quarter((17.9, 17.9), q), quarter((DIAG_TO, DIAG_TO), q)], 3, True, True, q * 4 + 1))
        out.append(([quarter(p, q) for p in BENT], 3, True, True, q * 4 + 2))
        out.append(([quarter((p[1], p[0]), q) for p in BENT], 3, True, True, q * 4 + 3))
    return out


def stamp(f, flow, pts, along, lane):
    """Writes a face's Flow UVs: each corner takes the metres along of the point it was made from (one number: the whole face)."""
    if f is None:
        return
    for l in f.loops:
        a = along
        if pts is not None:
            co = l.vert.co
            a = along[min(range(len(pts)), key=lambda i: (pts[i][0] - co.x) ** 2 + (pts[i][1] - co.y) ** 2)]
        l[flow].uv = (a, lane)


def ribbon(mb, path, w, z, col, flow=None):
    """flow: (the Flow layer, metres along at each point of the path, which trace)."""
    left = A.offset_path(path, w / 2)
    right = A.offset_path(path, -w / 2)
    for i in range(len(path) - 1):
        pts = [(left[i][0], left[i][1], z), (left[i + 1][0], left[i + 1][1], z), (right[i + 1][0], right[i + 1][1], z),
               (right[i][0], right[i][1], z)]
        f = mb.face(pts, col, hint=(0, 0, 1))
        if flow:
            stamp(f, flow[0], pts, [flow[1][i], flow[1][i + 1], flow[1][i + 1], flow[1][i]], flow[2])


def disc(mb, x, y, r, z, col, n=8, flow=None):
    """flow: (the Flow layer, metres along, which trace)."""
    rot = math.pi / n
    f = mb.face([(x + r * math.cos(rot + 2 * math.pi * i / n), y + r * math.sin(rot + 2 * math.pi * i / n), z) for i in range(n)],
                col, hint=(0, 0, 1))
    if flow:
        stamp(f, flow[0], None, flow[1], flow[2])


def via(mb, p, r, z, col, flow=None):
    disc(mb, p[0], p[1], r, z, col, flow=flow)
    disc(mb, p[0], p[1], r * 0.42, z + 0.008, HOLE, flow=flow)


def bundle(mb, path, n, pitch, w, z, col, via0=None, via1=None, via_r=0.4):
    for k in range(n):
        d = (k - (n - 1) / 2) * pitch
        p = A.offset_path(path, d) if abs(d) > 1e-9 else list(path)
        ribbon(mb, p, w, z, col)
        if via0:
            via(mb, p[0], via_r, z + 0.01, via0)
        if via1:
            via(mb, p[-1], via_r, z + 0.01, via1)


def frame(mb, o, grow, w, z, col):
    """A printed outline round a part's footprint."""
    kind, ox, oy, yaw = o
    rnd, hx, hy, _ = KINDS[kind]
    if rnd:
        n = 16
        r0, r1 = hx + grow, hx + grow + w
        for i in range(n):
            if i % 4 == 3:
                continue
            a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            mb.face([(ox + r0 * math.cos(a0), oy + r0 * math.sin(a0), z), (ox + r1 * math.cos(a0), oy + r1 * math.sin(a0), z),
                     (ox + r1 * math.cos(a1), oy + r1 * math.sin(a1), z), (ox + r0 * math.cos(a1), oy + r0 * math.sin(a1), z)],
                    col, hint=(0, 0, 1))
        return
    ax, ay = axes(yaw)
    a, b = hx + grow, hy + grow

    def at(lx, ly):
        return (ox + ax[0] * lx + ay[0] * ly, oy + ax[1] * lx + ay[1] * ly, z)

    for (x0, x1, y0, y1) in ((-a - w, a + w, b, b + w), (-a - w, a + w, -b - w, -b), (a, a + w, -b, b), (-a - w, -a, -b, b)):
        mb.face([at(x0, y0), at(x1, y0), at(x1, y1), at(x0, y1)], col, hint=(0, 0, 1))


# the routing grid the plain traces walk on: a cell is the width of one bundle's corridor
CELL = 4.5
CELLS = 41


def cell_xy(i, j):
    return ((i - CELLS // 2) * CELL, (j - CELLS // 2) * CELL)


def keep_out():
    lines = buses()
    blocked = set()
    for i in range(CELLS):
        for j in range(CELLS):
            x, y = cell_xy(i, j)
            hit = (abs(x) < 11.5 and abs(y) < 11.5) or max(abs(x), abs(y)) > HALF + 1.0
            hit = hit or any(gap_to(o, x, y) < 3.6 for o in OBSTACLES)
            if not hit:
                for path, n, _, _, _ in lines:
                    room = (n - 1) / 2 * TRACE_PITCH + TRACE_W / 2 + 3.1
                    if any(seg_dist((x, y), path[k], path[k + 1]) < room for k in range(len(path) - 1)):
                        hit = True
                        break
            if hit:
                blocked.add((i, j))
    return blocked


DIRS = [(1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1), (0, -1), (1, -1)]


def walk(blocked):
    """Bundles of plain traces: walkers on the grid, straight runs and 45 degree turns, never over each other."""
    r = random.Random(20261)
    used = set()
    diagonals = set()
    paths = []
    free = [(i, j) for i in range(CELLS) for j in range(CELLS) if (i, j) not in blocked]
    for _ in range(900):
        start = free[int(r.uniform(0, len(free) - 0.001))]
        if start in used:
            continue
        d = int(r.uniform(0, 7.999))
        cells = [start]
        steps = []
        want = int(r.uniform(3, 13))
        while len(cells) < want:
            turns = [0, 0, 0, 1, -1] if r.random() < 0.72 else [1, -1, 0]
            r.shuffle(turns)
            moved = False
            for t in turns:
                nd = (d + t) % 8
                di, dj = DIRS[nd]
                i, j = cells[-1]
                nxt = (i + di, j + dj)
                if nxt in blocked or nxt in used or nxt in cells or not (0 <= nxt[0] < CELLS and 0 <= nxt[1] < CELLS):
                    continue
                if di and dj and frozenset(((i + di, j), (i, j + dj))) in diagonals:
                    continue
                cells.append(nxt)
                steps.append(nd)
                d = nd
                moved = True
                break
            if not moved:
                break
        if len(cells) < 3:
            continue
        for k in range(len(cells) - 1):
            if DIRS[steps[k]][0] and DIRS[steps[k]][1]:
                diagonals.add(frozenset((cells[k], cells[k + 1])))
        used.update(cells)
        pts = [cell_xy(*cells[0])]
        for k in range(1, len(cells)):
            if k == len(cells) - 1 or steps[k] != steps[k - 1]:
                pts.append(cell_xy(*cells[k]))
        paths.append((pts, r.choice([1, 2, 2, 3, 3])))
    return paths, used


def footprint(mb, x, y, turn, j):
    """An unfilled part's place: two tinned pads between printed brackets."""
    def at(lx, ly, z):
        return (x + lx, y + ly, z) if not turn else (x - ly, y + lx, z)

    for s in (-1, 1):
        x0, x1 = (0.22, 0.86) if s > 0 else (-0.86, -0.22)
        mb.face([at(x0, -0.42, 0.04), at(x1, -0.42, 0.04), at(x1, 0.42, 0.04), at(x0, 0.42, 0.04)], TIN, hint=(0, 0, 1))
        x0, x1 = (0.98, 1.08) if s > 0 else (-1.08, -0.98)
        mb.face([at(x0, -0.56, 0.03), at(x1, -0.56, 0.03), at(x1, 0.56, 0.03), at(x0, 0.56, 0.03)], SILK, hint=(0, 0, 1))


# BOARD 350 x 350, flat on the floor (z up to 0.05): copper pours, plain traces and vias, pads, print; lit as it is
def board(mb):
    j = J(5150)
    blocked = keep_out()
    paths, used = walk(blocked)
    for pts, n in paths:
        bundle(mb, pts, n, 0.95, 0.32, 0.02, MASK_L, via0=GOLD_D, via1=GOLD_D, via_r=0.4)

    # copper pours: a few plain lighter fields under the traces
    for (x0, x1, y0, y1) in ((-83, -56, 14, 40), (20, 48, 60, 86), (56, 86, -40, -14), (-44, -18, -86, -62), (14, 30, -30, -14),
                             (-30, -14, 14, 30), (-86, -62, -86, -66), (62, 86, 66, 86)):
        mb.face([(x0, y0, 0.01), (x1, y0, 0.01), (x1, y1, 0.01), (x0, y1, 0.01)], ZONE, hint=(0, 0, 1))

    # unfilled places in rows on the cells the traces left
    spare = [(i, k) for i in range(CELLS) for k in range(CELLS) if (i, k) not in blocked and (i, k) not in used]
    for (i, k) in spare:
        if j(0, 1) > 0.34:
            continue
        x, y = cell_xy(i, k)
        turn = j(0, 1) < 0.5
        for row in (-1.3, 0.0, 1.3):
            if turn:
                footprint(mb, x + row, y, True, j)
            else:
                footprint(mb, x, y + row, False, j)

    # the middle: a bare land grid, where one car alone starts
    for a in range(11):
        for b in range(11):
            if abs(a - 5) < 2 and abs(b - 5) < 2:
                continue
            disc(mb, (a - 5) * 1.3, (b - 5) * 1.3, 0.36, 0.04, GOLD_D)
    for (x0, x1, y0, y1) in ((-8.0, 8.0, 7.86, 8.0), (-8.0, 8.0, -8.0, -7.86), (7.86, 8.0, -7.86, 7.86), (-8.0, -7.86, -7.86, 7.86)):
        mb.face([(x0, y0, 0.03), (x1, y0, 0.03), (x1, y1, 0.03), (x0, y1, 0.03)], SILK, hint=(0, 0, 1))
    mb.face([(-7.86, 7.86, 0.03), (-6.4, 7.86, 0.03), (-7.86, 6.4, 0.03)], SILK, hint=(0, 0, 1))
    mb.face([(-2.2, -2.2, 0.03), (2.2, -2.2, 0.03), (2.2, 2.2, 0.03), (-2.2, 2.2, 0.03)], ZONE, hint=(0, 0, 1))

    for o in OBSTACLES:
        frame(mb, o, 0.9, 0.14, 0.03, SILK)

    # past the wall: plated mounting holes in the corners, print round the big parts
    for sx in (-1, 1):
        for sy in (-1, 1):
            disc(mb, sx * 150.0, sy * 150.0, 9.0, 0.04, GOLD_D, n=20)
            disc(mb, sx * 150.0, sy * 150.0, 5.2, 0.05, HOLE, n=20)
    for (x0, x1, y0, y1) in ((-82, 38, 102, 144), (104, 150, -68, 68), (-66, 66, -150, -106), (-146, -108, -78, 80)):
        for (a0, a1, b0, b1) in ((x0, x1, y0, y0 + 0.5), (x0, x1, y1 - 0.5, y1), (x0, x0 + 0.5, y0 + 0.5, y1 - 0.5), (x1 - 0.5, x1, y0 + 0.5, y1 - 0.5)):
            mb.face([(a0, b0, 0.03), (a1, b0, 0.03), (a1, b1, 0.03), (a0, b1, 0.03)], SILK, hint=(0, 0, 1))


# TRACES: the glowing buses from the middle out to the parts and under the wall, flat at z = 0.05; drawn by the code's trace shader
def traces(mb):
    # Flow: x metres along the line (it starts as far out as its first point is from the middle, so a line cut by a part
    # carries on past it), y the trace's own number (line * 8 + its place across the bundle, 1 to 5); a via takes its end's
    flow = mb.bm.loops.layers.uv.new("Flow")
    mb.uvl = mb.bm.loops.layers.uv["UVMap"]
    for path, n, v0, v1, line in buses():
        along = [math.hypot(path[0][0], path[0][1])]
        for a, b in zip(path, path[1:]):
            along.append(along[-1] + math.hypot(b[0] - a[0], b[1] - a[1]))
        for k in range(n):
            place = k - (n - 1) / 2
            lane = line * 8 + int(round(place)) + 3
            p = A.offset_path(path, place * TRACE_PITCH) if abs(place) > 1e-9 else list(path)
            ribbon(mb, p, TRACE_W, 0.05, GLOW, flow=(flow, along, lane))
            if v0:
                via(mb, p[0], 0.46, 0.06, GLOW_VIA, flow=(flow, along[0], lane))
            if v1:
                via(mb, p[-1], 0.46, 0.06, GLOW_VIA, flow=(flow, along[-1], lane))


def tube(mb, cx, cy, z0, z1, r0, r1, n, colfn):
    rot = math.pi / n
    for i in range(n):
        a0, a1 = rot + 2 * math.pi * i / n, rot + 2 * math.pi * (i + 1) / n
        mb.face([(cx + r0 * math.cos(a0), cy + r0 * math.sin(a0), z0), (cx + r0 * math.cos(a1), cy + r0 * math.sin(a1), z0),
                 (cx + r1 * math.cos(a1), cy + r1 * math.sin(a1), z1), (cx + r1 * math.cos(a0), cy + r1 * math.sin(a0), z1)],
                colfn(i), away=(cx, cy, (z0 + z1) / 2))


def can(mb, cx, cy, r, h, n, sleeve, stripe, top, base=EPOXY):
    """An electrolytic capacitor: sleeve with its pale stripe, a crimp near the foot, a scored lid."""
    k = r / 2.3
    F.cyl(mb, cx, cy, 0.0, 0.45 * k, r, r, n, base, top=EPOXY_L, rot=0.0)
    tube(mb, cx, cy, 0.45 * k, 0.9 * k, r * 0.9, r * 0.84, n, lambda i: sleeve)
    tube(mb, cx, cy, 0.9 * k, 1.25 * k, r * 0.84, r * 0.93, n, lambda i: sleeve)
    tube(mb, cx, cy, 1.25 * k, h - 0.5 * k, r * 0.93, r * 0.93, n, lambda i: stripe if i < max(2, n // 6) else sleeve)
    tube(mb, cx, cy, h - 0.5 * k, h - 0.02, r * 0.93, r * 0.8, n, lambda i: sleeve)
    rot = math.pi / n
    mb.face([(cx + r * 0.8 * math.cos(rot + 2 * math.pi * i / n), cy + r * 0.8 * math.sin(rot + 2 * math.pi * i / n), h - 0.02)
             for i in range(n)], top, hint=(0, 0, 1))
    w = 0.06 * k
    for (x0, x1, y0, y1) in ((-r * 0.62, r * 0.62, -w, w), (-w, w, -r * 0.62, r * 0.62)):
        mb.face([(cx + x0, cy + y0, h), (cx + x1, cy + y0, h), (cx + x1, cy + y1, h), (cx + x0, cy + y1, h)], STEEL_D, hint=(0, 0, 1))


# CAP BIG 4.6 dia x 6.5
def cap_big(mb):
    can(mb, 0.0, 0.0, 2.3, 6.5, 16, NAVY, STEEL, ALU_L)


# CAP 2.6 dia x 3.6: a polymer can, half its lid inked
def cap(mb):
    n = 12
    F.cyl(mb, 0, 0, 0.0, 0.25, 1.3, 1.3, n, EPOXY, top=EPOXY_L)
    tube(mb, 0, 0, 0.25, 3.3, 1.2, 1.2, n, lambda i: ALU)
    tube(mb, 0, 0, 3.3, 3.59, 1.2, 1.02, n, lambda i: ALU_L)
    rot = math.pi / n
    ring = [(1.02 * math.cos(rot + 2 * math.pi * i / n), 1.02 * math.sin(rot + 2 * math.pi * i / n)) for i in range(n)]
    mb.face([(p[0], p[1], 3.59) for p in ring], ALU_L, hint=(0, 0, 1))
    mb.face([(p[0] * 0.96, p[1] * 0.96, 3.6) for p in ring[:n // 2 + 1]], PURPLE, hint=(0, 0, 1))


def leg_y(mb, x, s, a, b, zt, w):
    """A gull-wing lead on a side facing +-y: out of the body at a, foot's end at b."""
    F.bs(mb, x - w / 2, x + w / 2, s * a, s * (a + 0.42), zt - 0.14, zt, STEEL, skip=("-z",))
    F.bs(mb, x - w / 2, x + w / 2, s * (a + 0.28), s * (a + 0.42), 0.14, zt - 0.14, STEEL, skip=("-z", "+z"))
    F.bs(mb, x - w / 2, x + w / 2, s * (a + 0.28), s * b, 0.0, 0.14, STEEL_L, skip=("-z",))


def leg_x(mb, y, s, a, b, zt, w):
    F.bs(mb, s * a, s * (a + 0.42), y - w / 2, y + w / 2, zt - 0.14, zt, STEEL, skip=("-z",))
    F.bs(mb, s * (a + 0.28), s * (a + 0.42), y - w / 2, y + w / 2, 0.14, zt - 0.14, STEEL, skip=("-z", "+z"))
    F.bs(mb, s * (a + 0.28), s * b, y - w / 2, y + w / 2, 0.0, 0.14, STEEL_L, skip=("-z",))


# CHIP 7 x 4.4 x 1.6: a small-outline package, eight leads a side
def chip(mb):
    mb.box(-3.5, 3.5, -1.4, 1.4, 0.3, 1.6, EPOXY, top=EPOXY_T, bevel=0.1)
    disc(mb, -2.7, -0.7, 0.3, 1.605, EPOXY, n=10)
    for i in range(8):
        x = -2.8 + i * 0.8
        for s in (-1, 1):
            leg_y(mb, x, s, 1.4, 2.2, 0.95, 0.4)


# QFP 7 x 7 x 1.5: a square package, leads on all four sides
def qfp(mb):
    mb.box(-2.7, 2.7, -2.7, 2.7, 0.25, 1.5, EPOXY, top=EPOXY_T, bevel=0.12)
    disc(mb, -1.9, -1.9, 0.3, 1.505, EPOXY, n=10)
    for i in range(7):
        c = -2.1 + i * 0.7
        for s in (-1, 1):
            leg_y(mb, c, s, 2.7, 3.5, 0.9, 0.34)
            leg_x(mb, c, s, 2.7, 3.5, 0.9, 0.34)


# COIL 5 x 5 x 3.2: a shielded choke on its tabs
def coil(mb):
    F.b2(mb, -2.3, 2.3, -2.5, 2.5, 0.0, 0.25, EPOXY, top=EPOXY_L)
    rad = 2.35 / math.cos(math.pi / 8)
    ring = F.octagon(0, 0, rad, 8, math.pi / 8)
    F.pprism(mb, ring, 0.25, 2.85, STEEL_DD, top=STEEL_DD, bottom=False)
    F.cyl(mb, 0, 0, 2.85, 3.19, rad, rad * 0.86, 8, STEEL_D, top=EPOXY_T, rot=math.pi / 8, bottom=False)
    disc(mb, 0, 0, 1.25, 3.2, STEEL_DD, n=12)
    for s in (-1, 1):
        F.bs(mb, s * 2.5, s * 2.2, -1.3, 1.3, 0.0, 1.1, COPPER_D, top=COPPER)


# CHIPSET 11 x 11 x 2.6: a ball-grid package under a low finned sink
def chipset(mb):
    F.b2(mb, -5.5, 5.5, -5.5, 5.5, 0.0, 0.3, PCB_D, top=PCB)
    F.b2(mb, -4.6, 4.6, -4.6, 4.6, 0.3, 1.0, STEEL_DD, top=STEEL_D, skip=("-z",))
    for i in range(10):
        y = -4.3 + i * 0.955
        top = 2.6 - 0.5 * (abs(i - 4.5) - 0.5) / 4.0
        F.b2(mb, -4.4, 4.4, y - 0.2, y + 0.2, 1.0, top, STEEL_D, top=STEEL, skip=("-z",))
    for sx in (-1, 1):
        for sy in (-1, 1):
            F.cyl(mb, sx * 5.0, sy * 5.0, 0.3, 1.5, 0.36, 0.36, 8, EPOXY, top=CREAM_D, bottom=False)
            for k in range(3):
                d = 1.6 + k * 1.1
                F.bs(mb, sx * 5.2, sx * 4.8, sy * (5.0 - d) - 0.3, sy * (5.0 - d) + 0.3, 0.3, 0.62, CREAM_D, skip=("-z",))


def sheet(mb, pts, col, back, n, gap=0.05):
    mb.face(pts, col, hint=n)
    mb.face([(p[0] - n[0] * gap, p[1] - n[1] * gap, p[2] - n[2] * gap) for p in pts], back, hint=(-n[0], -n[1], -n[2]))


def fan(mb, z0, z1, hub, tip, blades, col, back):
    F.cyl(mb, 0, 0, z0 + 0.25, z1 - 0.12, hub, hub, 12, STEEL_DD, top=STEEL_D, bottom=False)
    for k in range(blades):
        a0 = 2 * math.pi * k / blades
        a1 = a0 + 2 * math.pi / blades * 0.72
        za, zb = z0 + 0.45, z1 - 0.4
        sheet(mb, [(hub * 0.96 * math.cos(a0), hub * 0.96 * math.sin(a0), zb), (tip * math.cos(a0 + 0.12), tip * math.sin(a0 + 0.12), zb),
                   (tip * math.cos(a1 + 0.12), tip * math.sin(a1 + 0.12), za), (hub * 0.96 * math.cos(a1), hub * 0.96 * math.sin(a1), za)],
              col, back, (0, 0, 1))


# CPU 13 x 13 x 7: the socket's frame, a finned cooler and its fan
def cpu(mb):
    F.b2(mb, -6.5, 6.5, -6.5, 6.5, 0.0, 0.5, EPOXY, top=EPOXY_L)
    F.b2(mb, -5.9, 5.9, -5.9, 5.9, 0.5, 0.9, STEEL_D, top=STEEL, skip=("-z",))
    for sx in (-1, 1):
        for sy in (-1, 1):
            F.cyl(mb, sx * 5.35, sy * 5.35, 0.9, 1.7, 0.4, 0.4, 8, STEEL_DD, top=STEEL_L, bottom=False)
            F.cyl(mb, sx * 1.6, sy * 5.15, 1.0, 5.0, 0.3, 0.3, 6, COPPER_D, top=COPPER, bottom=False)
    F.b2(mb, -4.6, 4.6, -4.6, 4.6, 0.9, 1.5, COPPER_D, top=COPPER, skip=("-z",))
    F.b2(mb, -1.1, 1.1, -4.5, 4.5, 1.5, 4.9, STEEL_D, skip=("-z", "+z"))
    for i in range(13):
        y = -4.5 + i * 0.75
        F.b2(mb, -4.8, 4.8, y - 0.14, y + 0.14, 1.5, 5.0, ALU, top=ALU_L, skip=("-z",))
    # fan frame: four bars, the corners filled to an eight-sided mouth
    for (x0, x1, y0, y1) in ((-5.0, 5.0, 4.3, 5.0), (-5.0, 5.0, -5.0, -4.3), (4.3, 5.0, -4.3, 4.3), (-5.0, -4.3, -4.3, 4.3)):
        F.b2(mb, x0, x1, y0, y1, 5.0, 7.0, EPOXY, top=EPOXY_L, skip=("-z",))
    for sx in (-1, 1):
        for sy in (-1, 1):
            F.pprism(mb, [(sx * 4.3, sy * 4.3), (sx * 4.3, sy * 2.5), (sx * 2.5, sy * 4.3)], 5.0, 7.0, EPOXY, top=EPOXY_L, bottom=False)
    for a in (0.0, math.pi / 2):
        c, s = math.cos(a), math.sin(a)
        F.beam(mb, (-4.4 * c, -4.4 * s, 5.2), (4.4 * c, 4.4 * s, 5.2), 0.3, EPOXY_L, h=0.2)
    fan(mb, 5.0, 7.0, 1.5, 4.15, 7, STEEL_DD, EPOXY_L)


# RAM 16 x 9 x 5: four slots with their modules in
def ram(mb):
    for k in range(4):
        y = -3.75 + k * 2.5
        F.b2(mb, -8.0, 8.0, y - 0.75, y + 0.75, 0.0, 1.0, SLOT, top=EPOXY_L)
        for s in (-1, 1):
            F.bs(mb, s * 8.0, s * 7.45, y - 0.6, y + 0.6, 1.0, 2.3, CREAM_D, top=CREAM, skip=("-z",))
            F.bs(mb, -7.1, 7.1, y + s * 0.12, y + s * 0.42, 1.5, 4.6, NAVY_L, skip=("+z",))
        F.b2(mb, -7.4, 7.4, y - 0.12, y + 0.12, 1.0, 4.3, PCB, skip=("-z",))
        F.b2(mb, -7.1, 7.1, y - 0.42, y + 0.42, 4.6, 4.8, STEEL_D, skip=("-z",))
        for i in range(6):
            x0 = -6.65 + i * 2.36
            F.b2(mb, x0, x0 + 1.5, y - 0.3, y + 0.3, 4.8, 5.0, STEEL, top=STEEL_L, skip=("-z",))


# SLOT 20 x 2.4 x 2.4: an expansion slot, its contacts down the groove and a latch at one end
def slot(mb):
    F.b2(mb, -10.0, 10.0, -1.2, 1.2, 0.0, 0.2, EPOXY_L)
    for s in (-1, 1):
        F.bs(mb, -9.4, 9.3, s * 0.95, s * 0.4, 0.2, 1.9, SLOT, top=EPOXY_L, skip=("-z",))
    F.b2(mb, -9.4, 9.3, -0.4, 0.4, 0.2, 1.0, EPOXY, top=EPOXY_T, skip=("-z", "-y", "+y"))
    for i in range(30):
        x = -9.0 + i * 0.6
        if abs(x + 4.2) < 0.5:
            continue
        mb.face([(x, -0.34, 1.01), (x + 0.3, -0.34, 1.01), (x + 0.3, 0.34, 1.01), (x, 0.34, 1.01)], GOLD_D, hint=(0, 0, 1))
    F.b2(mb, -4.5, -3.9, -0.4, 0.4, 1.0, 1.9, SLOT, top=EPOXY_L, skip=("-z", "-y", "+y"))
    F.b2(mb, -10.0, -9.4, -0.95, 0.95, 0.2, 2.1, SLOT, top=EPOXY_L, skip=("-z",))
    F.b2(mb, 9.3, 10.0, -0.8, 0.8, 0.2, 2.4, CREAM_D, top=CREAM, skip=("-z",))


def disc_y(mb, x, y, z, r, col, n=16):
    """An upright disc facing +y."""
    mb.face([(x + r * math.cos(2 * math.pi * i / n), y, z + r * math.sin(2 * math.pi * i / n)) for i in range(n)], col, hint=(0, 1, 0))


# SURROUND: the rest of the board past the wall (100 to 165 m out), big and plain; it stands in the haze
def surround(mb):
    # north: the power stage, a long finned sink behind a row of chokes and capacitors
    F.b2(mb, -78.0, 34.0, 124.0, 140.0, 0.0, 4.0, STEEL_DD, top=STEEL_D)
    for i in range(23):
        x = -76.6 + i * 4.8
        F.b2(mb, x, x + 2.0, 124.5, 139.5, 4.0, 17.0, STEEL_D, top=STEEL, skip=("-z",))
    for i in range(7):
        x = -72.0 + i * 15.0
        F.b2(mb, x - 4.0, x + 4.0, 105.0, 113.0, 0.0, 7.5, STEEL_DD, top=EPOXY_T)
        F.b2(mb, x - 2.6, x + 2.6, 106.4, 111.6, 7.5, 7.7, STEEL_D, skip=("-z",))
        can(mb, x + 7.5, 109.0, 3.0, 10.0, 12, NAVY, STEEL, ALU)
    # north-east: the power socket, two rows of wells
    F.b2(mb, 52.0, 86.0, 110.0, 126.0, 0.0, 13.0, EPOXY_L, top=EPOXY_T)
    for i in range(6):
        for k in range(2):
            x, y = 55.0 + i * 5.0, 112.2 + k * 6.6
            mb.face([(x, y, 13.02), (x + 3.4, y, 13.02), (x + 3.4, y + 5.0, 13.02), (x, y + 5.0, 13.02)], HOLE, hint=(0, 0, 1))
    F.b2(mb, 64.0, 74.0, 126.0, 128.0, 6.0, 15.0, EPOXY_L, top=EPOXY_T)
    # east: memory, four tall modules in their slots
    for k in range(4):
        x = 110.0 + k * 11.0
        F.b2(mb, x - 2.0, x + 2.0, -64.0, 64.0, 0.0, 4.0, SLOT, top=EPOXY_L)
        F.b2(mb, x - 0.4, x + 0.4, -60.0, 60.0, 4.0, 24.0, PCB, skip=("-z",))
        for s in (-1, 1):
            F.bs(mb, x + s * 0.4, x + s * 1.1, -58.0, 58.0, 6.0, 26.0, NAVY_L, top=STEEL_D, skip=("-z",))
            F.bs(mb, x - 1.7, x + 1.7, s * 64.0, s * 60.5, 4.0, 9.5, CREAM_D, top=CREAM, skip=("-z",))
    # south: expansion slots, a card standing in the middle one with its fans this way
    for y in (-112.0, -128.0, -144.0):
        F.b2(mb, -62.0, 62.0, y - 2.0, y + 2.0, 0.0, 4.5, SLOT, top=EPOXY_L)
    F.b2(mb, -58.0, 58.0, -128.6, -127.6, 4.5, 40.0, PCB_D, skip=("-z",))
    F.b2(mb, -58.0, 58.0, -130.0, -128.6, 8.0, 40.0, STEEL_DD, skip=("-z",))
    F.b2(mb, -56.0, 56.0, -127.6, -118.0, 9.0, 39.0, EPOXY_L, top=EPOXY_T)
    for x in (-36.0, 0.0, 36.0):
        disc_y(mb, x, -117.9, 24.0, 14.5, STEEL_DD)
        disc_y(mb, x, -117.8, 24.0, 13.0, HOLE)
        disc_y(mb, x, -117.7, 24.0, 4.0, STEEL_D, n=10)
    F.b2(mb, -61.0, -58.0, -132.0, -116.0, 0.0, 42.0, STEEL, top=STEEL_L)
    # west: the rear ports' cans, the clock's cell beside them
    for (cx, cy, hx, hy, h) in ((-128.0, -62.0, 14.0, 11.0, 30.0), (-128.0, -34.0, 12.0, 9.0, 22.0), (-128.0, -8.0, 13.0, 12.0, 34.0),
                                (-128.0, 22.0, 11.0, 9.0, 20.0)):
        F.b2(mb, cx - hx, cx + hx, cy - hy, cy + hy, 0.0, h, STEEL, top=STEEL_L)
        for z in (h * 0.34, h * 0.67):
            F.b2(mb, cx - hx - 0.15, cx + hx + 0.15, cy - hy - 0.15, cy + hy + 0.15, z - 0.2, z + 0.2, STEEL_D, skip=("-z", "+z"))
    F.cyl(mb, -126.0, 60.0, 0.0, 2.4, 14.0, 14.0, 20, EPOXY_L, top=EPOXY_T)
    F.cyl(mb, -126.0, 60.0, 2.4, 5.2, 12.4, 12.4, 20, STEEL, top=ALU_L, bottom=False)
    F.b2(mb, -128.0, -124.0, 45.0, 75.0, 5.2, 5.8, STEEL_D, skip=("-z",))
    # corners: capacitors in threes
    for (cx, cy) in ((104.0, 104.0), (-104.0, 108.0), (-106.0, -104.0), (106.0, -108.0)):
        for (dx, dy, r, h) in ((0.0, 0.0, 4.0, 13.0), (9.5, 2.0, 3.2, 10.0), (2.5, 9.5, 3.2, 10.0)):
            can(mb, cx + dx * (1 if cx > 0 else -1), cy + dy * (1 if cy > 0 else -1), r, h, 12, NAVY, STEEL, ALU)


PARTS = [
    ("TronCircuitBoard", board),
    ("TronCircuitTraces", traces),
    ("TronCircuitSurround", surround),
    ("TronCircuitCpu", cpu),
    ("TronCircuitRam", ram),
    ("TronCircuitChipset", chipset),
    ("TronCircuitCapBig", cap_big),
    ("TronCircuitCap", cap),
    ("TronCircuitChip", chip),
    ("TronCircuitQfp", qfp),
    ("TronCircuitCoil", coil),
    ("TronCircuitSlot", slot),
]
TRI_MAX = {"TronCircuitBoard": 16000, "TronCircuitTraces": 2500, "TronCircuitSurround": 5000, "TronCircuitCpu": 1200,
           "TronCircuitRam": 1100, "TronCircuitChipset": 500, "TronCircuitCapBig": 300, "TronCircuitCap": 150,
           "TronCircuitChip": 700, "TronCircuitQfp": 1100, "TronCircuitCoil": 150, "TronCircuitSlot": 200}


def turned(v, degrees):
    """A direction turned to the right by a yaw, as Unity does."""
    c, s = math.cos(math.radians(degrees)), math.sin(math.radians(degrees))
    return (v[0] * c + v[1] * s, -v[0] * s + v[1] * c)


def ray(p, d, best):
    """CircuitMap.RayToObstacle: free metres along a ray, parts grown by the room a bot keeps."""
    for o in OBSTACLES:
        rnd, hx, hy, _ = KINDS[o[0]]
        if rnd:
            rx, ry = p[0] - o[1], p[1] - o[2]
            along = -(rx * d[0] + ry * d[1])
            if along <= 0:
                continue
            room = (hx + BOT_ROOM) ** 2 - (rx * rx + ry * ry - along * along)
            if room >= 0:
                best = min(best, max(0.0, along - math.sqrt(room)))
            continue
        ax, ay = axes(o[3])
        px, py = local(o, p[0], p[1])
        dx, dy = d[0] * ax[0] + d[1] * ax[1], d[0] * ay[0] + d[1] * ay[1]
        t0, t1, ok = 0.0, best, True
        for (q, v, h) in ((px, dx, hx + BOT_ROOM), (py, dy, hy + BOT_ROOM)):
            if abs(v) < 1e-5:
                ok = ok and abs(q) <= h
                continue
            a, b = (-h - q) / v, (h - q) / v
            if a > b:
                a, b = b, a
            t0, t1 = max(t0, a), min(t1, b)
        if ok and t0 <= t1 and not (t0 <= 0 and px * dx + py * dy >= 0):
            best = min(best, t0)
    return best


def spawn_turn(at, out):
    """The first turn aside (as the default ring's, then the other way, then wider) with a free run ahead; else the freest."""
    best = None
    for turn in (SPAWN_TURN, -SPAWN_TURN, SPAWN_TURN + 20.0, -SPAWN_TURN - 20.0):
        d = turned((-out[0], -out[1]), turn)
        free = ray(at, d, 200.0)
        if free >= SPAWN_RUN:
            return d, free
        if best is None or free > best[1]:
            best = (d, free)
    return best


def spawn(rank, count):
    if count <= 1:
        d = (math.sin(math.radians(SPAWN_PHASE)), math.cos(math.radians(SPAWN_PHASE)))
        return (0.0, 0.0), d, ray((0.0, 0.0), d, 200.0)
    a = math.radians(SPAWN_PHASE + rank * 360.0 / count)
    out = (math.sin(a), math.cos(a))
    at = (out[0] * SPAWN_RADIUS, out[1] * SPAWN_RADIUS)
    d, free = spawn_turn(at, out)
    return at, d, free


def outline(o, n=72):
    """Points round a part's footprint."""
    rnd, hx, hy, _ = KINDS[o[0]]
    ax, ay = axes(o[3])
    pts = []
    for k in range(n):
        t = 2 * math.pi * k / n
        if rnd:
            lx, ly = hx * math.cos(t), hx * math.sin(t)
        else:
            c, s = math.cos(t), math.sin(t)
            m = max(abs(c) / hx, abs(s) / hy)
            lx, ly = c / m, s / m
        pts.append((o[1] + ax[0] * lx + ay[0] * ly, o[2] + ax[1] * lx + ay[1] * ly))
    return pts


def check_layout():
    """Starts clear with a free run, lanes between the parts and to the edge, the middle and the last square."""
    runs, rooms = [], []
    for count in range(1, 13):
        for rank in range(count):
            at, d, free = spawn(rank, count)
            runs.append(free)
            rooms.append(min(gap_to(o, at[0], at[1]) for o in OBSTACLES))
    any_angle = min(spawn_turn((math.sin(math.radians(a)) * SPAWN_RADIUS, math.cos(math.radians(a)) * SPAWN_RADIUS),
                               (math.sin(math.radians(a)), math.cos(math.radians(a))))[1] for a in range(360))
    lanes = []
    for i, a in enumerate(OBSTACLES):
        for b in OBSTACLES[i + 1:]:
            if a[0] == b[0] == "CapBig":
                continue
            lanes.append(min(gap_to(a, p[0], p[1]) for p in outline(b)))
    to_edge = min(HALF - max(max(abs(p[0]), abs(p[1])) for p in outline(o)) for o in OBSTACLES)
    middle = min(gap_to(o, 0.0, 0.0) for o in OBSTACLES)
    late = [o[0] for o in OBSTACLES if max(abs(o[1]), abs(o[2])) < 25.0]
    return {"spawn_free_run_min": round(min(runs), 1), "spawn_room_min": round(min(rooms), 1), "spawn_any_angle_run_min": round(any_angle, 1),
            "lane_min": round(min(lanes), 1), "edge_lane_min": round(to_edge, 1), "middle_free_radius": round(middle, 1),
            "inside_last_square": late, "obstacles": len(OBSTACLES)}


def main():
    A.new_scene()
    objs = []
    for key, fn in PARTS:
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
        me = ob.data
        lo = [min(v.co[i] for v in me.vertices) for i in range(3)]
        hi = [max(v.co[i] for v in me.vertices) for i in range(3)]
        objs.append((key, ob, lo, hi, None))
    # the three laid in arena coordinates stay on the origin, the components stand in a row beside them
    x = 200.0
    for key, ob, lo, hi, _ in objs[3:]:
        ob.location = (x - lo[0], -220.0, 0)
        x += hi[0] - lo[0] + 4
    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    A.finish(OUT_BLEND)
    F.export_all(objs)
    rep = []
    for key, ob, lo, hi, _ in objs:
        tris, uv_ok = F.check_mesh(ob)
        e = {"key": key, "min": [round(v, 3) for v in lo], "max": [round(v, 3) for v in hi],
             "tris": tris, "tris_ok": tris <= TRI_MAX.get(key, 3000), "uv_in_cells": uv_ok}
        if key == "TronCircuitTraces":
            e["uv_layers"] = [l.name for l in ob.data.uv_layers]
            e["flow_along_max"] = round(max(d.uv[0] for d in ob.data.uv_layers["Flow"].data), 2)
        kind = key[len("TronCircuit"):]
        if kind in KINDS:
            _, hx, hy, h = KINDS[kind]
            e["fits_footprint"] = all(abs(a - b) < 0.011 for a, b in zip(lo + hi, [-hx, -hy, 0.0, hx, hy, h]))
        rep.append(e)
    layout = check_layout()
    with open(OUT_REPORT, "w", encoding="utf-8") as fh:
        json.dump({"parts": rep, "layout": layout, "kinds": {k: list(v) for k, v in KINDS.items()},
                   "obstacles": [list(o) for o in OBSTACLES]}, fh, indent=1)
    for r in rep:
        print("CIRCUIT_PART", r["key"], r["min"], r["max"], r["tris"], r["tris_ok"], r["uv_in_cells"], r.get("fits_footprint", "-"))
    print("CIRCUIT_LAYOUT", layout)


if __name__ == "__main__":
    main()
