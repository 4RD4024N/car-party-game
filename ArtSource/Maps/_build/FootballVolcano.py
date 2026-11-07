# -*- coding: utf-8 -*-
# FootballVolcano.py - FUTBOL "Volkan Kalderasi" (docs/MapPlan.md 3.1 #4): a black basalt pitch in an active caldera at dusk.
# Run:  blender -b --factory-startup --python ArtSource/Maps/_build/FootballVolcano.py
#       env FV_RENDERS=1 also renders previews (small, low samples) to ArtSource/Renders/FootballVolcano_*.png
# Out:  Assets/_Game/Art/Arenas/FootballVolcano<Part>.fbx  (Pitch, Goal, Post, Vent, Rim, LavaFall)
#       ArtSource/Maps/FootballVolcano.blend, ArtSource/Maps/_build/football_volcano_report.json
#
# Whole-scene parts with the prefix rules (PrototypeBuilder.SetupPrefixedObjects): ROAD_/SOLID_ visible + mesh collider,
# COL_ invisible collider, DECO_/BLD_/WATER_ visual only, MK_ markers. Names that the map builder
# (PrototypeBuilder.FootballVolcano.cs) dresses specially:
#   "*_glow*"     -> the palette lit by itself (emissive): pitch lines, cracks, magma seams, team crystals
#   "*lavaflow*"  -> the scrolling lava material; these meshes carry their own 0..1 UVs (not palette cells)
#   "DECO_glass"  -> clear glass
#   "*team_red*" / "*team_blue*" -> the builder keeps the one of the goal's / post's side
#
# Blender axes: X along the pitch (Mavi's goal at +X), Y across, Z up; the flat floor is z = 0, the centre plateau's top
# z = 0.6 (MK_FIELD_CENTER sits there, so the ball's spawn clears it). Colours snap to the nearest existing palette cell
# (build_bomb_factory's snap; the palette is never added to).
import bpy, bmesh, math, os, sys, json, random
from mathutils import Vector
from mathutils.geometry import delaunay_2d_cdt, tessellate_polygon

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402  (patches arena_lib's cell_of to snap to existing cells)

A = F.A
OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas")
OUT_REN = os.path.join(BASE, "ArtSource", "Renders")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "FootballVolcano.blend")
OUT_REPORT = os.path.join(HERE, "football_volcano_report.json")

# ------------------------------------------------------------------ colours (palette cells by surface)
C = {
    "pitch_a": "#2B2B30", "pitch_b": "#1F1D1C",            # Asphalt: the basalt pitch's two stripes
    "plateau": "#3D3D45", "plateau_s": "#33333B",           # Asphalt: the raised centre
    "line": "#FFA81F", "crack": "#FF591A", "hot": "#FFE27A", # glow
    "ramp_a": "#45454A", "ramp_b": "#3A3A40", "ramp_t": "#4A4D55",  # Stone / Concrete: basalt slabs of the bowl
    "obs": "#1F1F24", "obs2": "#26262E", "obs3": "#2A2A2E", "obs4": "#121214",  # PaintedMetal: obsidian
    "rock_d": "#1F1A17", "rock_d2": "#2B261F", "rock_m": "#403326",          # Dirt
    "cliff_a": "#5B5146", "cliff_b": "#665C52", "cliff_c": "#7D746A", "cliff_d": "#8D8478", "ash": "#9E9C94",
    "stone": "#45454A", "stone2": "#585C54",
    "red": "#F23333", "blue": "#4D99FF",
    "glass": "#3B4F60",
}

R_PIPE = 6.0                       # half-pipe radius
TH_MAX = math.acos(1.0 / 3.0)      # angle where the pipe reaches 4 m
NSEG = 7
PROFILE = [(R_PIPE * math.sin(TH_MAX * k / NSEG), R_PIPE * (1 - math.cos(TH_MAX * k / NSEG))) for k in range(NSEG + 1)]
LIP_D = PROFILE[-1][0]             # 5.657: horizontal run of the pipe
LIP_Z = PROFILE[-1][1]             # 4.0
IX, IY, CH = 49.0, 29.35, 12.0     # flat floor octagon: half length, half width, corner cut
GW = 8.4                           # the pipe stops this far either side of a goal's middle (the goal fills the gap)
COPE_D = 6.9                       # coping's outer edge (from the floor's edge)
GLASS_D = 6.4                      # glass plane
COL_D = 6.3                        # collision shell's inner face
CEIL = 20.0
GLASS_TOP = 12.0
PLAT_TOP, PLAT_R0 = 0.6, 8.0
PLAT_R1 = PLAT_R0 + PLAT_TOP / math.tan(math.radians(15))   # 10.24: 15 degree slope
GOAL_D = 6.35                      # goal box depth to the back wall's outside
GOAL_ROOF = 6.65
LW = 0.3                           # pitch line width


# ------------------------------------------------------------------ small geometry helpers
def octo(ix, iy, c):
    return [(ix, -(iy - c)), (ix, iy - c), (ix - c, iy), (-(ix - c), iy), (-ix, iy - c), (-ix, -(iy - c)), (-(ix - c), -iy), (ix - c, -iy)]


def _rn(a, b):
    dx, dy = b[0] - a[0], b[1] - a[1]
    l = math.hypot(dx, dy)
    return (dy / l, -dx / l)          # right of travel: outward for a CCW loop


def offset_closed(P, d):
    n = len(P)
    out = []
    for i in range(n):
        n1, n2 = _rn(P[i - 1], P[i]), _rn(P[i], P[(i + 1) % n])
        s = 1 + n1[0] * n2[0] + n1[1] * n2[1]
        out.append((P[i][0] + (n1[0] + n2[0]) / s * d, P[i][1] + (n1[1] + n2[1]) / s * d))
    return out


def offset_open(P, d):
    n = len(P)
    out = []
    for i in range(n):
        if i == 0:
            m = _rn(P[0], P[1])
        elif i == n - 1:
            m = _rn(P[-2], P[-1])
        else:
            n1, n2 = _rn(P[i - 1], P[i]), _rn(P[i], P[i + 1])
            s = 1 + n1[0] * n2[0] + n1[1] * n2[1]
            m = ((n1[0] + n2[0]) / s, (n1[1] + n2[1]) / s)
        out.append((P[i][0] + m[0] * d, P[i][1] + m[1] * d))
    return out


def resample(P, step, closed=False):
    out = []
    n = len(P)
    segs = n if closed else n - 1
    for i in range(segs):
        a, b = P[i], P[(i + 1) % n]
        k = max(1, int(math.ceil(math.hypot(b[0] - a[0], b[1] - a[1]) / step)))
        for j in range(k):
            t = j / k
            out.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t))
    if not closed:
        out.append(P[-1])
    return out


def pip(px, py, poly):
    inside = False
    n = len(poly)
    for i in range(n):
        x0, y0 = poly[i]
        x1, y1 = poly[(i + 1) % n]
        if (y0 > py) != (y1 > py) and px < (x1 - x0) * (py - y0) / (y1 - y0) + x0:
            inside = not inside
    return inside


def circle(r, n, cx=0.0, cy=0.0, rot=0.0):
    return [(cx + r * math.cos(rot + 2 * math.pi * i / n), cy + r * math.sin(rot + 2 * math.pi * i / n)) for i in range(n)]


def ray_octo(theta, d):
    """Where a ray from the centre at angle theta meets the flat-floor octagon offset outward by d."""
    P = offset_closed(octo(IX, IY, CH), d)
    dx, dy = math.cos(theta), math.sin(theta)
    best = None
    for i in range(len(P)):
        a, b = P[i], P[(i + 1) % len(P)]
        ex, ey = b[0] - a[0], b[1] - a[1]
        den = dx * ey - dy * ex
        if abs(den) < 1e-12:
            continue
        t = (a[0] * ey - a[1] * ex) / den
        u = (a[0] * dy - a[1] * dx) / den
        if t > 0 and -1e-9 <= u <= 1 + 1e-9:
            if best is None or t < best:
                best = t
    return (dx * best, dy * best)


def rock(mb, cx, cy, z0, h, r, n, rnd, col, top=None, taper=0.7, apex=False, skip_bottom=True, lean=(0.0, 0.0)):
    """An irregular rock: a jittered polygon extruded up, its top shrunk (and leaning), or drawn to a point."""
    base = [(cx + r * (0.75 + 0.5 * rnd.random()) * math.cos(2 * math.pi * (i + 0.3 * rnd.random()) / n),
             cy + r * (0.75 + 0.5 * rnd.random()) * math.sin(2 * math.pi * (i + 0.3 * rnd.random()) / n)) for i in range(n)]
    base = F.ccw(base)
    tx, ty = cx + lean[0], cy + lean[1]
    topp = [(tx + (p[0] - cx) * taper, ty + (p[1] - cy) * taper) for p in base]
    zc = z0 + h / 2
    if apex:
        ap = (tx, ty, z0 + h)
        for i in range(n):
            a, b = base[i], base[(i + 1) % n]
            mb.face([(a[0], a[1], z0), (b[0], b[1], z0), ap], col, away=(cx, cy, zc))
    else:
        for i in range(n):
            a, b = base[i], base[(i + 1) % n]
            c, d = topp[(i + 1) % n], topp[i]
            mb.face([(a[0], a[1], z0), (b[0], b[1], z0), (c[0], c[1], z0 + h), (d[0], d[1], z0 + h)], col, away=(cx, cy, zc))
        mb.face([(p[0], p[1], z0 + h) for p in topp], top or col, hint=(0, 0, 1))
    if not skip_bottom:
        mb.face([(p[0], p[1], z0) for p in base], col, hint=(0, 0, -1))
    return base


def crystal(mb, base, axis, length, radius, col, sides=6, rot=0.0):
    """A long crystal: a ring a quarter of the way up, drawn to a point at the tip and below the base (embedded)."""
    u = Vector(axis).normalized()
    ref = Vector((0, 0, 1)) if abs(u.z) < 0.9 else Vector((1, 0, 0))
    a = u.cross(ref).normalized()
    b = u.cross(a).normalized()
    p = Vector(base)
    ringc = p + u * length * 0.25
    ring = [ringc + (a * math.cos(rot + 2 * math.pi * i / sides) + b * math.sin(rot + 2 * math.pi * i / sides)) * radius for i in range(sides)]
    tip = p + u * length
    bot = p - u * length * 0.12
    for i in range(sides):
        j = (i + 1) % sides
        mb.face([tuple(ring[i]), tuple(ring[j]), tuple(tip)], col, away=tuple(ringc))
        mb.face([tuple(ring[j]), tuple(ring[i]), tuple(bot)], col, away=tuple(ringc))


def ribbon(mb, P, d0, d1, z0, z1, col, closed=False, faces=("top", "bottom", "in", "out"), caps=False, top=None):
    """A rectangular rail following the run P (outward offsets d0 < d1), z0..z1."""
    Pin = offset_closed(P, d0) if closed else offset_open(P, d0)
    Pout = offset_closed(P, d1) if closed else offset_open(P, d1)
    n = len(P)
    segs = n if closed else n - 1
    for i in range(segs):
        j = (i + 1) % n
        a0, b0, a1, b1 = Pin[i], Pin[j], Pout[i], Pout[j]
        if "top" in faces:
            mb.face([(a0[0], a0[1], z1), (b0[0], b0[1], z1), (b1[0], b1[1], z1), (a1[0], a1[1], z1)], top or col, hint=(0, 0, 1))
        if "bottom" in faces:
            mb.face([(a0[0], a0[1], z0), (b0[0], b0[1], z0), (b1[0], b1[1], z0), (a1[0], a1[1], z0)], col, hint=(0, 0, -1))
        nr = _rn(P[i], P[j])
        if "in" in faces:
            mb.face([(a0[0], a0[1], z0), (b0[0], b0[1], z0), (b0[0], b0[1], z1), (a0[0], a0[1], z1)], col, hint=(-nr[0], -nr[1], 0))
        if "out" in faces:
            mb.face([(a1[0], a1[1], z0), (b1[0], b1[1], z0), (b1[0], b1[1], z1), (a1[0], a1[1], z1)], col, hint=(nr[0], nr[1], 0))
    if caps and not closed:
        for idx, sg in ((0, -1), (n - 1, 1)):
            d = (P[1][0] - P[0][0], P[1][1] - P[0][1]) if idx == 0 else (P[-1][0] - P[-2][0], P[-1][1] - P[-2][1])
            a, b = Pin[idx], Pout[idx]
            mb.face([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z1), (a[0], a[1], z1)], col, hint=(sg * d[0], sg * d[1], 0))


def set_uv(ob, fn):
    """Own 0..1+ UVs (the lava's scrolling texture), per loop from the vertex position."""
    me = ob.data
    uvl = me.uv_layers.active.data
    for poly in me.polygons:
        for li in poly.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            uvl[li].uv = fn(co)


# ------------------------------------------------------------------ the runs of the bowl (the pipe, coping, glass)
RUN_A = [(IX, GW), (IX, IY - CH), (IX - CH, IY), (-(IX - CH), IY), (-IX, IY - CH), (-IX, GW)]
RUN_B = [(-IX, -GW), (-IX, -(IY - CH)), (-(IX - CH), -IY), (IX - CH, -IY), (IX, -(IY - CH)), (IX, -GW)]
RUNS = [resample(RUN_A, 4.0), resample(RUN_B, 4.0)]


def team_col(x):
    return C["red"] if x < 0 else C["blue"]


# ================================================================== PITCH (floor, plateau, bowl, coping, glass, shell)
def build_pitch():
    objs = []
    rnd = random.Random(41)
    # ---- the floor: one constrained triangulation of the flat octagon; lines and cracks are faces of it (never laid on
    # top), the plateau's rims are constraint circles and each vertex gets its height from its radius.
    outline = octo(IX, IY, CH)
    inner = offset_closed(outline, -0.35)
    lines = []      # glowing shapes (lava-yellow)
    cracks = []     # glowing shapes (lava-orange)

    def rect(x0, x1, y0, y1):
        lines.append([(x0, y0), (x1, y0), (x1, y1), (x0, y1)])

    rect(-LW / 2, LW / 2, -(IY - 0.2), IY - 0.2)
    for s in (-1, 1):
        for (depth, half) in ((15.0, 15.0), (5.5, 10.0)):
            xa, xb = sorted((s * IX, s * (IX - depth)))
            rect(xa, xb, -half - LW / 2, -half + LW / 2)
            rect(xa, xb, half - LW / 2, half + LW / 2)
            xi = s * (IX - depth)
            rect(min(xi, xi + s * LW), max(xi, xi + s * LW), -half - LW / 2, half + LW / 2)
        # the penalty spot
        lines.append(circle(0.4, 12, s * (IX - 11.0), 0.0))
    ring_in, ring_out = circle(6.0 - LW / 2, 72), circle(6.0 + LW / 2, 72)
    NR = 72
    for i in range(NR):
        j = (i + 1) % NR
        lines.append([ring_in[i], ring_out[i], ring_out[j], ring_in[j]])
    lines.append(circle(0.5, 16))

    # cracks: from the vents' feet, from the plateau's toe, from the goal boxes' corners
    def crack(x, y, ang, length, w0):
        pts = [(x, y)]
        a = ang
        L = 0.0
        while L < length:
            st = rnd.uniform(1.1, 1.8)
            a += rnd.uniform(-0.45, 0.45)
            a = ang + max(-0.6, min(0.6, a - ang))
            x, y = x + math.cos(a) * st, y + math.sin(a) * st
            pts.append((x, y))
            L += st
        n = len(pts)
        left, right = [], []
        for i in range(n):
            t = i / (n - 1)
            w = w0 * (1 - t) + 0.05
            if i == 0:
                dx, dy = pts[1][0] - pts[0][0], pts[1][1] - pts[0][1]
            elif i == n - 1:
                dx, dy = pts[-1][0] - pts[-2][0], pts[-1][1] - pts[-2][1]
            else:
                dx, dy = pts[i + 1][0] - pts[i - 1][0], pts[i + 1][1] - pts[i - 1][1]
            l = math.hypot(dx, dy)
            nx, ny = -dy / l, dx / l
            left.append((pts[i][0] + nx * w / 2, pts[i][1] + ny * w / 2))
            right.append((pts[i][0] - nx * w / 2, pts[i][1] - ny * w / 2))
        poly = left + list(reversed(right))
        # keep it on the floor and off the plateau
        if all(pip(p[0], p[1], inner) and math.hypot(p[0], p[1]) > PLAT_R1 + 0.4 for p in poly):
            cracks.append(poly)

    for vy in (24.0, -24.0):
        s = 1 if vy > 0 else -1
        for k, ang in enumerate((-150, -110, -70, -30)):
            a = math.radians(ang) * s
            crack(0.0 + math.cos(a) * 2.65, vy + math.sin(a) * 2.65, a, rnd.uniform(6, 13), 0.42)
    for k in range(7):
        a = 2 * math.pi * (k + 0.5) / 7 + rnd.uniform(-0.2, 0.2)
        crack(math.cos(a) * (PLAT_R1 + 0.6), math.sin(a) * (PLAT_R1 + 0.6), a, rnd.uniform(4, 8), 0.3)
    for s in (-1, 1):
        for sy in (-1, 1):
            crack(s * (IX - 1.2), sy * 9.4, math.atan2(sy * 0.8, -s), rnd.uniform(5, 9), 0.32)

    loops = [inner, circle(PLAT_R0, 64), circle(PLAT_R1, 64)] + lines + cracks
    verts, edges = [], []
    faces = [list(range(len(outline)))]
    verts.extend(Vector(q) for q in outline)
    for lp in loops:
        b0 = len(verts)
        verts.extend(Vector(q) for q in lp)
        for i in range(len(lp)):
            edges.append((b0 + i, b0 + (i + 1) % len(lp)))
    STRIPE = 5.5
    for j in range(-9, 10):
        x = STRIPE * (j + 0.5)
        edges.append((len(verts), len(verts) + 1))
        verts.extend([Vector((x, -IY - 2)), Vector((x, IY + 2))])
    vc, ed, fc, ov, oe, of = delaunay_2d_cdt(verts, edges, faces, 5, 1e-5)

    def zof(p):
        r = math.hypot(p.x, p.y)
        if r <= PLAT_R0 + 1e-4:
            return PLAT_TOP
        if r >= PLAT_R1 - 1e-4:
            return 0.0
        return PLAT_TOP * (PLAT_R1 - r) / (PLAT_R1 - PLAT_R0)

    mb_floor, mb_glow = A.MB(), A.MB()
    for f, orig in zip(fc, of):
        if 0 not in orig:
            continue
        pts = [vc[i] for i in f]
        tris = tessellate_polygon([[Vector((p.x, p.y, 0.0)) for p in pts]])
        t0 = tris[0]
        rx = sum(pts[k].x for k in t0) / 3.0
        ry = sum(pts[k].y for k in t0) / 3.0
        rr = math.hypot(rx, ry)
        P3 = [(p.x, p.y, zof(p)) for p in pts]
        if not pip(rx, ry, inner) or any(pip(rx, ry, sh) for sh in lines):
            col, mb = C["line"], mb_glow
        elif any(pip(rx, ry, sh) for sh in cracks):
            col, mb = C["crack"], mb_glow
        elif rr < PLAT_R0:
            col, mb = C["plateau"], mb_floor
        elif rr < PLAT_R1:
            col, mb = C["plateau_s"], mb_floor
        else:
            col, mb = (C["pitch_a"] if int(math.floor(rx / STRIPE + 0.5)) % 2 == 0 else C["pitch_b"]), mb_floor
        zs = [p[2] for p in P3]
        if max(zs) - min(zs) < 1e-6:
            mb.face(P3, col, hint=(0, 0, 1))
        else:
            for t in tris:
                mb.face([P3[k] for k in t], col, hint=(0, 0, 1))
    objs.append(mb_floor.build("ROAD_pitch"))
    objs.append(mb_glow.build("ROAD_pitch_glow"))

    # ---- the bowl: a half-pipe (r 6 m, up 4 m) round every edge but the goal mouths; basalt slabs in a checker
    mb = A.MB()
    for run in RUNS:
        rings = [offset_open(run, d) for (d, z) in PROFILE]
        n = len(run)
        for k in range(NSEG):
            d0, z0 = PROFILE[k]
            d1, z1 = PROFILE[k + 1]
            for i in range(n - 1):
                nr = _rn(run[i], run[i + 1])
                a0, b0 = rings[k][i], rings[k][i + 1]
                a1, b1 = rings[k + 1][i], rings[k + 1][i + 1]
                col = C["ramp_t"] if k == NSEG - 1 else (C["ramp_a"] if (i + k) % 2 == 0 else C["ramp_b"])
                mb.face([(a0[0], a0[1], z0), (b0[0], b0[1], z0), (b1[0], b1[1], z1), (a1[0], a1[1], z1)], col,
                        hint=(-nr[0] * (z1 - z0), -nr[1] * (z1 - z0), d1 - d0))
    objs.append(mb.build("ROAD_bowl"))

    # ---- the coping on the lip (obsidian) and its fascia down the outside
    mb = A.MB()
    for run in RUNS:
        ribbon(mb, run, LIP_D, COPE_D, -1.0, LIP_Z, C["obs2"], faces=("top", "out"), top=C["obs3"])
    objs.append(mb.build("SOLID_lip"))

    # ---- the glass to 12 m: sill and top rail (continuous ribbons), mullions every 8 m, clear panes
    mb = A.MB()
    for run in RUNS:
        ribbon(mb, run, GLASS_D - 0.15, GLASS_D + 0.15, LIP_Z, LIP_Z + 0.25, C["obs"], faces=("top", "in", "out"))
        ribbon(mb, run, GLASS_D - 0.15, GLASS_D + 0.15, GLASS_TOP - 0.15, GLASS_TOP + 0.15, C["obs"])
        P = offset_open(run, GLASS_D)
        for i in range(0, len(run), 2):
            j = i + 1 if i + 1 < len(run) else i - 1
            u = Vector((P[j][0] - P[i][0], P[j][1] - P[i][1], 0)).normalized() * (1 if j > i else -1)
            nr = Vector((u.y, -u.x, 0))
            c = Vector((P[i][0], P[i][1], 0))
            q = [c + u * 0.14 + nr * 0.14, c - u * 0.14 + nr * 0.14, c - u * 0.14 - nr * 0.14, c + u * 0.14 - nr * 0.14]
            for a in range(4):
                b = (a + 1) % 4
                mb.face([(q[a].x, q[a].y, LIP_Z + 0.25), (q[b].x, q[b].y, LIP_Z + 0.25), (q[b].x, q[b].y, GLASS_TOP - 0.15),
                         (q[a].x, q[a].y, GLASS_TOP - 0.15)], C["obs3"], away=(c.x, c.y, 8.0))
    # over the goals: the rail across, mullions at the mouth's sides (the goal roof is the sill there)
    for s in (-1, 1):
        x = s * (IX + GLASS_D)
        F.b2(mb, x - 0.15, x + 0.15, -GW, GW, GLASS_TOP - 0.15, GLASS_TOP + 0.15, C["obs"], skip=("+y", "-y"))
    objs.append(mb.build("DECO_glass_frame"))

    mb = A.MB()
    for run in RUNS:
        P = offset_open(run, GLASS_D)
        for i in range(len(run) - 1):
            a, b = P[i], P[i + 1]
            nr = _rn(run[i], run[i + 1])
            mb.face([(a[0], a[1], LIP_Z + 0.25), (b[0], b[1], LIP_Z + 0.25), (b[0], b[1], GLASS_TOP - 0.15), (a[0], a[1], GLASS_TOP - 0.15)],
                    C["glass"], hint=(-nr[0], -nr[1], 0))
    for s in (-1, 1):
        x = s * (IX + GLASS_D)
        mb.face([(x, -GW, GOAL_ROOF + 0.05), (x, GW, GOAL_ROOF + 0.05), (x, GW, GLASS_TOP - 0.15), (x, -GW, GLASS_TOP - 0.15)], C["glass"], hint=(-s, 0, 0))
    objs.append(mb.build("DECO_glass"))

    # ---- team crystals outside the glass on the coping, at every other mullion (red half / blue half)
    mbr, mbb = A.MB(), A.MB()
    for run in RUNS:
        P = offset_open(run, (GLASS_D + COPE_D) / 2 + 0.03)
        for i in range(1, len(run) - 1, 2):
            x, y = P[i]
            mbx = mbr if x < 0 else mbb
            col = team_col(x)
            nr = _rn(run[i - 1], run[i + 1])
            crystal(mbx, (x, y, LIP_Z - 0.05), (nr[0] * 0.25, nr[1] * 0.25, 1.0), rnd.uniform(1.1, 1.7), 0.14, col, rot=rnd.random())
            crystal(mbx, (x - nr[1] * 0.3, y + nr[0] * 0.3, LIP_Z - 0.05), (-nr[1] * 0.4 + nr[0] * 0.2, nr[0] * 0.4 + nr[1] * 0.2, 1.0),
                    rnd.uniform(0.6, 0.9), 0.1, col, rot=rnd.random())
    objs.append(mbr.build("DECO_glow_lip_red"))
    objs.append(mbb.build("DECO_glow_lip_blue"))

    # ---- invisible shell: walls 1 m thick from the lip to the ceiling (over the goals from their roof), the ceiling
    mb = A.MB()
    for run in RUNS:
        ribbon(mb, run, COL_D, COL_D + 1.0, LIP_Z - 0.5, CEIL, "#808080", faces=("in", "out", "bottom"), caps=True)
    for s in (-1, 1):
        x0, x1 = sorted((s * (IX + COL_D), s * (IX + COL_D + 1.0)))
        F.b2(mb, x0, x1, -GW, GW, GOAL_ROOF - 0.3, CEIL, "#808080", skip=("+z", "+y", "-y"))
    ce = offset_closed(octo(IX, IY, CH), COL_D + 1.0)
    for z, h in ((CEIL, (0, 0, -1)), (CEIL + 1.0, (0, 0, 1))):
        mb.face([(p[0], p[1], z) for p in ce], "#808080", hint=h)
    for i in range(len(ce)):
        a, b = ce[i], ce[(i + 1) % len(ce)]
        mb.face([(a[0], a[1], CEIL), (b[0], b[1], CEIL), (b[0], b[1], CEIL + 1), (a[0], a[1], CEIL + 1)], "#808080", away=(0, 0, CEIL + 0.5))
    objs.append(mb.build("COL_shell"))

    # ---- the second ball's sealed cavity under the centre spot (ball2 waits 30 m under the field frame)
    cz = PLAT_TOP - 30.0
    mb = A.MB()
    x0, x1, y0, y1, z0, z1 = -3.5, 3.5, -3.5, 3.5, cz - 3.5, cz + 3.5
    cc = (0, 0, cz)
    for q, col in (([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], C["rock_d2"]), ([(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], C["rock_d"]),
                   ([(x0, y0, z0), (x0, y1, z0), (x0, y1, z1), (x0, y0, z1)], C["rock_m"]), ([(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)], C["rock_m"]),
                   ([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], C["rock_d2"]), ([(x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)], C["rock_d2"])):
        c = sum((Vector(p) for p in q), Vector()) / 4
        mb.face(q, col, hint=tuple(Vector(cc) - c))     # facing in
    objs.append(mb.build("DECO_cavity"))
    mb = A.MB()
    mb.box(-4.0, 4.0, -4.0, 4.0, cz - 4.0, cz + 4.0, "#808080")
    objs.append(mb.build("COL_cavity"))

    # ---- markers
    A.mk("MK_FIELD_CENTER", (0, 0, PLAT_TOP))
    A.mk("MK_GOAL_RED", (-IX, 0, 0), 90.0, (14.0, 1, 6.0))
    A.mk("MK_GOAL_BLUE", (IX, 0, 0), -90.0, (14.0, 1, 6.0))
    A.mk("MK_BALL_SPAWN", (0, 0, PLAT_TOP + 2.5))
    A.mk("MK_CAVITY", (0, 0, cz))
    spawns = [(-17, -8), (17, -8), (-17, 8), (17, 8), (-29, -4), (29, -4), (-29, 4), (29, 4)]
    for k, (x, y) in enumerate(spawns):
        A.mk("MK_SPAWN_%d" % (k + 1), (x, y, 0.3), A.face_dir_deg(-x, -y * 0.3))
    A.mk("MK_VENT_1", (0, 24.0, 0))
    A.mk("MK_VENT_2", (0, -24.0, 0))
    for k in range(10):
        th = 2 * math.pi * (k + 0.5) / 10
        p = ray_octo(th, 12.5)
        A.mk("MK_LIGHT_%d" % (k + 1), (p[0], p[1], -1.5))
    return objs


# ================================================================== GOAL (obsidian gate, rock box; local +X into the box)
def build_goal():
    objs = []
    rnd = random.Random(7)
    # floor of the box: obsidian tiles
    mb = A.MB()
    xs = [0.0, 1.25, 2.6, 3.95, 5.3, 6.0]
    ys = [-7.0 + 14.0 * k / 6 for k in range(7)]
    for i in range(len(xs) - 1):
        for j in range(len(ys) - 1):
            mb.face([(xs[i], ys[j], 0), (xs[i + 1], ys[j], 0), (xs[i + 1], ys[j + 1], 0), (xs[i], ys[j + 1], 0)],
                    C["obs"] if (i + j) % 2 == 0 else C["obs3"], hint=(0, 0, 1))
    objs.append(mb.build("ROAD_goal_floor"))

    mb = A.MB()          # the gate (collider)
    mbg = A.MB()         # magma seams of the gate and the box
    for s in (-1, 1):
        # two stacked chunks per pillar, a glowing seam between them
        fp = [(-0.45, 7.12), (0.3, 7.0), (1.25, 7.28), (1.3, 8.2), (0.7, 8.9), (-0.35, 8.75), (-0.55, 7.9)]
        fp = [(x, s * y) for (x, y) in fp]
        fp = F.ccw(fp)
        cx = sum(p[0] for p in fp) / len(fp)
        cy = sum(p[1] for p in fp) / len(fp)

        def shrink(poly, f, dx=0.0, dy=0.0):
            return [(cx + dx + (p[0] - cx) * f, cy + dy + (p[1] - cy) * f) for p in poly]
        # chunk 1: 0 .. 2.6, chunk 2: 2.75 .. 6.4 (into the lintel); seam band 2.6 .. 2.75 (inset)
        c1b, c1t = fp, shrink(fp, 0.93)
        c2b, c2t = shrink(fp, 0.9, 0.02, 0.0), shrink(fp, 0.82, -0.03, 0.0)
        band = shrink(fp, 0.8)
        # keep the mouth clear: no pillar point inside |y| < 7
        for poly in (c1t, c2b, c2t, band):
            for k, p in enumerate(poly):
                if abs(p[1]) < 7.0:
                    poly[k] = (p[0], s * 7.0)
        for (pb, pt, z0, z1, col, top) in ((c1b, c1t, 0.0, 2.6, C["obs2"], C["obs3"]), (c2b, c2t, 2.75, 6.4, C["obs2"], None)):
            n = len(pb)
            for i in range(n):
                j = (i + 1) % n
                mb.face([(pb[i][0], pb[i][1], z0), (pb[j][0], pb[j][1], z0), (pt[j][0], pt[j][1], z1), (pt[i][0], pt[i][1], z1)],
                        col, away=(cx, cy, (z0 + z1) / 2))
            if top:
                mb.face([(p[0], p[1], z1) for p in pt], top, hint=(0, 0, 1))
        n = len(band)
        for i in range(n):
            j = (i + 1) % n
            mbg.face([(band[i][0], band[i][1], 2.6), (band[j][0], band[j][1], 2.6), (band[j][0], band[j][1], 2.75), (band[i][0], band[i][1], 2.75)],
                     C["crack"], away=(cx, cy, 2.67))
    # the lintel: a jagged gable slab across the mouth
    prof = [(-8.95, 6.0), (8.95, 6.0), (8.95, 7.4), (6.2, 7.75), (4.6, 7.6), (2.4, 8.4), (0.0, 8.95), (-2.1, 8.3), (-4.4, 7.7), (-6.4, 7.85), (-8.95, 7.35)]
    x0, x1 = -0.5, 1.3
    n = len(prof)
    for i in range(n):
        (ya, za), (yb, zb) = prof[i], prof[(i + 1) % n]
        mb.face([(x0, ya, za), (x0, yb, zb), (x1, yb, zb), (x1, ya, za)], C["obs2"], away=(0.4, 0.0, 7.0))
    mb.face([(x0, y, z) for (y, z) in prof], C["obs3"], hint=(-1, 0, 0))
    mb.face([(x1, y, z) for (y, z) in prof], C["obs2"], hint=(1, 0, 0))
    # the box: side walls (to y 8.5, overlapping the bowl's cut), back wall, roof
    for s in (-1, 1):
        ya, yb = sorted((s * 7.0, s * 8.5))
        F.b2(mb, 0.7, GOAL_D, ya, yb, 0.0, 6.05, C["stone"], skip=("-x", "-z", "+z"))
    F.b2(mb, 6.0, GOAL_D, -7.0, 7.0, 0.0, 6.05, C["stone"], skip=("+y", "-y", "-z", "+z"))
    F.b2(mb, 1.0, GOAL_D, -8.5, 8.5, 6.05, GOAL_ROOF, C["obs2"], skip=("-x",), top=C["obs3"])
    # the back wall's inside: basalt columns (hex-ish ribs) standing on the floor
    for k in range(9):
        y = -6.3 + 12.6 * k / 8
        h = 5.95 if k % 2 == 0 else 5.6
        F.b2(mb, 5.55, 6.0, y - 0.38, y + 0.38, 0.0, h, C["stone2"] if k % 2 else C["stone"], skip=("+x", "-z"), top=C["obs3"])
    objs.append(mb.build("SOLID_goal_gate"))

    # magma seams: on the lintel's face, between the back wall's columns, along the side walls
    def seam(pts, x, hint):
        for i in range(len(pts) - 1):
            (ya, za), (yb, zb) = pts[i], pts[i + 1]
            w = 0.07
            mbg.face([(x, ya, za - w), (x, yb, zb - w), (x, yb, zb + w), (x, ya, za + w)], C["crack"], hint=hint)
    seam([(-7.6, 6.6), (-5.9, 7.0), (-4.2, 6.75), (-2.7, 7.3), (-1.0, 7.0), (0.3, 7.9), (1.8, 7.2), (3.6, 7.05), (5.2, 6.6), (7.3, 6.9)], x0 - 0.02, (-1, 0, 0))
    seam([(-1.6, 7.1), (-0.8, 7.9), (-0.1, 8.5)], x0 - 0.026, (-1, 0, 0))
    for k in range(8):
        y = -6.3 + 12.6 * (k + 0.5) / 8
        mbg.face([(5.98, y - 0.06, 0.02), (5.98, y + 0.06, 0.02), (5.98, y + 0.06, 5.5), (5.98, y - 0.06, 5.5)], C["crack"], hint=(-1, 0, 0))
    for s in (-1, 1):
        y = s * 6.98
        pts = [(1.4, 0.4), (2.4, 1.6), (3.1, 1.2), (4.0, 2.9), (4.9, 2.5), (5.5, 3.8)]
        for i in range(len(pts) - 1):
            (xa, za), (xb, zb) = pts[i], pts[i + 1]
            mbg.face([(xa, y, za - 0.07), (xb, y, zb - 0.07), (xb, y, zb + 0.07), (xa, y, za + 0.07)], C["crack"], hint=(0, -s, 0))
    objs.append(mbg.build("DECO_goal_glow"))

    # team crystals on the lintel's crest and at the pillars' feet (the builder keeps one colour per goal)
    for team, col in (("red", C["red"]), ("blue", C["blue"])):
        mb = A.MB()
        r2 = random.Random(3)
        for (y, z, ax, ln) in ((0.0, 8.7, (0.0, 0.0, 1.0), 2.2), (-0.7, 8.4, (0.0, -0.35, 1.0), 1.5), (0.8, 8.35, (0.0, 0.4, 1.0), 1.6),
                               (-3.3, 7.8, (0.1, -0.3, 1.0), 1.1), (3.4, 7.75, (0.1, 0.25, 1.0), 1.2), (-6.9, 7.65, (0.0, -0.4, 1.0), 0.9),
                               (6.8, 7.6, (0.0, 0.4, 1.0), 0.95)):
            crystal(mb, (0.4, y, z), ax, ln, 0.22 if ln > 1.4 else 0.16, col, rot=r2.random())
        for s in (-1, 1):
            crystal(mb, (-0.7, s * 8.3, 0.0), (-0.5, s * 0.3, 1.0), 1.3, 0.2, col, rot=r2.random())
            crystal(mb, (-0.5, s * 7.5, 0.0), (-0.6, -s * 0.2, 1.0), 0.8, 0.14, col, rot=r2.random())
        objs.append(mb.build("DECO_glow_team_" + team))
    A.mk("MK_GOAL_BACK", (GOAL_D, 0, 0))
    return objs


# ================================================================== POST (sliding goal post, 1 x 1 x 5.9)
def build_post():
    objs = []
    mb = A.MB()
    H = 5.9
    r_flat = 0.5 / math.cos(math.pi / 8)
    F.cyl(mb, 0, 0, 0.0, 0.45, r_flat, r_flat * 0.92, 8, C["obs2"], rot=math.pi / 8, bottom=False, top=C["obs3"])
    F.cyl(mb, 0, 0, 0.6, 2.4, r_flat * 0.78, r_flat * 0.74, 8, C["obs2"], rot=math.pi / 8 + 0.2, bottom=False)
    F.cyl(mb, 0, 0, 2.55, 4.3, r_flat * 0.74, r_flat * 0.7, 8, C["obs3"], rot=math.pi / 8 - 0.15, bottom=False)
    F.cyl(mb, 0, 0, 4.45, H - 0.35, r_flat * 0.72, r_flat * 0.8, 8, C["obs2"], rot=math.pi / 8 + 0.1, bottom=False, top=C["obs3"])
    F.cyl(mb, 0, 0, H - 0.35, H, r_flat * 0.8, r_flat * 0.55, 8, C["obs"], rot=math.pi / 8 + 0.1, bottom=False)
    objs.append(mb.build("DECO_post"))
    for team, col in (("red", C["red"]), ("blue", C["blue"])):
        mb = A.MB()
        # glowing bands in the gaps between the chunks (the chunk below's top is a ledge; no shared faces)
        for (z0, z1, r) in ((0.45, 0.6, 0.66), (2.4, 2.55, 0.62), (4.3, 4.45, 0.6)):
            F.cyl(mb, 0, 0, z0, z1, r_flat * r, r_flat * r, 8, col, rot=math.pi / 8, bottom=False, top=None)
        objs.append(mb.build("DECO_glow_post_team_" + team))
    # the band's top face would sit on the next chunk's (open) bottom: cyl() adds it; drop horizontal faces of bands
    for ob in objs[1:]:
        me = ob.data
        bm = bmesh.new()
        bm.from_mesh(me)
        dead = [f for f in bm.faces if abs(f.normal.z) > 0.9]
        bmesh.ops.delete(bm, geom=dead, context="FACES")
        bm.to_mesh(me)
        bm.free()
        me.update()
    return objs


# ================================================================== VENT (5 x 5 x 1.2; local +Y = out toward the sideline)
def build_vent():
    objs = []
    rnd = random.Random(19)
    mb = A.MB()
    # the crater ring: a low drivable lip, the crater falling to the glowing pool
    prof = [(2.5, 0.0), (2.05, 0.18), (1.75, 0.3), (1.5, 0.28), (1.28, 0.1)]
    cols = [C["obs2"], C["obs3"], C["obs"], C["obs4"]]
    N = 20
    for k in range(len(prof) - 1):
        (ra, za), (rb, zb) = prof[k], prof[k + 1]
        for i in range(N):
            t0, t1 = 2 * math.pi * i / N, 2 * math.pi * (i + 1) / N
            j0 = 1 + 0.05 * math.sin(i * 2.7)
            j1 = 1 + 0.05 * math.sin((i + 1) * 2.7)
            pts = [(ra * j0 * math.cos(t0), ra * j0 * math.sin(t0), za), (ra * j1 * math.cos(t1), ra * j1 * math.sin(t1), za),
                   (rb * j1 * math.cos(t1), rb * j1 * math.sin(t1), zb), (rb * j0 * math.cos(t0), rb * j0 * math.sin(t0), zb)]
            tm = (t0 + t1) / 2
            mb.face(pts, cols[k] if i % 3 else C["stone"], hint=(math.cos(tm) * (zb - za), math.sin(tm) * (zb - za), -(rb - ra)))
    # spires of rock on the outer side (+Y), leaning out
    for k, (ang, r, h) in enumerate(((60, 2.1, 1.2), (85, 2.25, 0.95), (110, 2.05, 1.1), (35, 2.2, 0.7), (140, 2.15, 0.75), (95, 1.75, 0.55))):
        a = math.radians(ang)
        rock(mb, r * math.cos(a), r * math.sin(a), -0.05, h, 0.42 if h > 0.9 else 0.32, 6, rnd, C["stone"] if k % 2 else C["stone2"],
             apex=True, lean=(0.12 * math.cos(a), 0.12 * math.sin(a)))
    objs.append(mb.build("SOLID_vent"))
    # the pool: a glowing disc (6 cm over the floor), hot core, spokes of glow on the crater's walls
    mbg = A.MB()
    pool = [(1.3 * (1 + 0.05 * math.sin(i * 2.7)) * math.cos(2 * math.pi * i / N), 1.3 * (1 + 0.05 * math.sin(i * 2.7)) * math.sin(2 * math.pi * i / N)) for i in range(N)]
    core = [(0.55 * math.cos(2 * math.pi * i / 10 + 0.2), 0.55 * math.sin(2 * math.pi * i / 10 + 0.2)) for i in range(10)]
    # ring between pool edge and core (no overlap with the core)
    vc, ed, fc, ov, oe, of = delaunay_2d_cdt([Vector(p) for p in pool + core],
                                            [(i, (i + 1) % N) for i in range(N)] + [(N + i, N + (i + 1) % 10) for i in range(10)],
                                            [list(range(N))], 5, 1e-6)
    for f, orig in zip(fc, of):
        if 0 not in orig:
            continue
        pts = [vc[i] for i in f]
        cx = sum(p.x for p in pts) / len(pts)
        cy = sum(p.y for p in pts) / len(pts)
        col = C["hot"] if pip(cx, cy, core) else C["crack"]
        mbg.face([(p.x, p.y, 0.06) for p in pts], col, hint=(0, 0, 1))
    objs.append(mbg.build("DECO_vent_glow"))
    # a grate of obsidian bars over the pool
    mb = A.MB()
    for k in range(-2, 3):
        y = k * 0.45
        half = math.sqrt(max(0.0, 1.32 ** 2 - y * y))
        F.b2(mb, -half, half, y - 0.06, y + 0.06, 0.14, 0.22, C["obs4"], skip=("-z",))
    objs.append(mb.build("DECO_vent_grate"))
    A.mk("MK_VENT_OUT", (0, 2.0, 0))
    return objs


# ================================================================== LAVA FALL (6 x ~1.5 x 20; local +Y = back into the cliff)
def build_lavafall():
    objs = []
    # the sheet: a curl over the lip at the top, then a slight belly on the way down
    path = [(1.0, 10.0), (0.55, 9.7), (0.05, 9.0), (-0.3, 7.6), (-0.45, 4.5), (-0.5, 0.5), (-0.45, -4.0), (-0.32, -7.5), (-0.2, -10.3)]
    cols = 5
    mb = A.MB()
    for k in range(len(path) - 1):
        (ya, za), (yb, zb) = path[k], path[k + 1]
        wa = 3.0 - 0.45 * (10.0 - za) / 20.0
        wb = 3.0 - 0.45 * (10.0 - zb) / 20.0
        for c in range(cols):
            ua0, ua1 = -wa + 2 * wa * c / cols, -wa + 2 * wa * (c + 1) / cols
            ub0, ub1 = -wb + 2 * wb * c / cols, -wb + 2 * wb * (c + 1) / cols
            mb.face([(ua0, ya, za), (ua1, ya, za), (ub1, yb, zb), (ub0, yb, zb)], C["crack"], hint=(0, -(zb - za) * 0 - 1, 0.3 if k < 2 else 0.0))
    ob = mb.build("DECO_lavaflow_fall")
    set_uv(ob, lambda co: (co.x / 6.0 + 0.5, (10.0 - co.z) / 6.5 + co.y * 0.1))
    objs.append(ob)
    # the spout: rocks over the curl at the top, a glowing splash crust at the foot
    rnd = random.Random(5)
    mb = A.MB()
    for k in range(6):
        x = -3.4 + 6.8 * k / 5 + rnd.uniform(-0.2, 0.2)
        rock(mb, x, 1.2 + rnd.uniform(-0.1, 0.3), 9.95, rnd.uniform(0.9, 1.6), rnd.uniform(0.7, 1.0), 6, rnd, C["rock_m"] if k % 2 else C["cliff_a"], taper=0.6)
    for s in (-1, 1):
        rock(mb, s * 3.5, 0.6, -10.6, 9.0, 0.9, 6, rnd, C["rock_d2"], taper=0.5, apex=True)
    objs.append(mb.build("DECO_fall_rocks"))
    mbg = A.MB()
    for k in range(7):
        x = -2.6 + 5.2 * k / 6
        crystal(mbg, (x, -0.8 - rnd.uniform(0, 0.8), -10.2), (rnd.uniform(-0.3, 0.3), -0.4, 1.0), rnd.uniform(0.7, 1.4), 0.3, C["hot"], sides=5, rot=rnd.random())
    objs.append(mbg.build("DECO_fall_glow"))
    A.mk("MK_FALL_BACK", (0, 2.0, 0))
    return objs


# ================================================================== RIM (skirt, lava sea, crust, caldera cliffs, cones)
FALL_ANGLES = [math.radians(a) for a in (12, 50, 88, 128, 160, 196, 232, 270, 306, 342)]
FALL_R = 120.9
FALL_Z = 6.0                       # the fall's middle: placed at FALL_SCALE it runs from the notch (+22) into the lava (-10.5)
FALL_SCALE = (1.4, 1.4, 1.6)


def build_rim():
    objs = []
    rnd = random.Random(1234)
    NA = 96
    thetas = [2 * math.pi * i / NA for i in range(NA)]
    # ---- the skirt: from under the coping down into the lava, jagged
    rings = []
    spec = [(COPE_D - 0.05, 3.6, 0.0, 0.0), (8.6, 1.4, 0.6, 0.5), (11.2, -2.6, 0.9, 0.6), (14.2, -6.6, 1.0, 0.5), (17.5, -11.0, 0.8, 0.3)]
    for (d, z, jr, jz) in spec:
        ring = []
        for th in thetas:
            p = ray_octo(th, d)
            rr = rnd.uniform(-jr, jr)
            ring.append((p[0] + math.cos(th) * rr, p[1] + math.sin(th) * rr, z + rnd.uniform(-jz, jz)))
        rings.append(ring)
    bandcols = [(C["obs3"], C["obs2"]), (C["stone"], C["ramp_b"]), (C["rock_m"], C["rock_d2"]), (C["rock_d2"], C["rock_d"])]
    mb = A.MB()
    for k in range(len(rings) - 1):
        for i in range(NA):
            j = (i + 1) % NA
            q = [rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]]
            col = bandcols[k][i % 2]
            # outward and up
            mid = sum((Vector(p) for p in q), Vector()) / 4
            mb.face(q, col, hint=(mid.x, mid.y, mid.length * 0.4))
    objs.append(mb.build("BLD_skirt"))

    # ---- the lava sea: an annulus from under the skirt's foot to behind the cliffs' base, its own UVs
    mb = A.MB()
    LZ = -10.0
    r_in = [ray_octo(th, 15.6) for th in thetas]
    rad = [0.0, 0.33, 0.66, 1.0]
    R_OUT = 124.5
    lr = []
    for t in rad:
        ring = []
        for i, th in enumerate(thetas):
            ox, oy = math.cos(th) * R_OUT, math.sin(th) * R_OUT
            ring.append((r_in[i][0] + (ox - r_in[i][0]) * t, r_in[i][1] + (oy - r_in[i][1]) * t, LZ))
        lr.append(ring)
    for k in range(len(lr) - 1):
        for i in range(NA):
            j = (i + 1) % NA
            mb.face([lr[k][i], lr[k][j], lr[k + 1][j], lr[k + 1][i]], C["crack"], hint=(0, 0, 1))
    ob = mb.build("WATER_lavaflow_sea")
    set_uv(ob, lambda co: (co.x / 22.0, co.y / 22.0))
    objs.append(ob)

    # ---- crust: floating plates of cooled rock (distinct heights, none overlapping)
    mb = A.MB()
    placed = []
    tries = 0
    while len(placed) < 56 and tries < 4000:
        tries += 1
        th = rnd.uniform(0, 2 * math.pi)
        rmin = math.hypot(*ray_octo(th, 22.0))
        r = rnd.uniform(rmin, 112.0)
        x, y = math.cos(th) * r, math.sin(th) * r
        size = rnd.uniform(1.6, 5.0)
        if any(math.hypot(x - px, y - py) < size + ps + 1.0 for (px, py, ps) in placed):
            continue
        placed.append((x, y, size))
        h = LZ + 0.18 + 0.006 * len(placed)
        rock(mb, x, y, LZ - 0.4, h - (LZ - 0.4), size, rnd.choice((5, 6, 7)), rnd, rnd.choice((C["rock_d"], C["rock_d2"], C["obs3"])),
             top=rnd.choice((C["rock_d"], C["rock_d2"], C["obs2"])), taper=0.92)
    objs.append(mb.build("DECO_crust"))

    # ---- the caldera's cliffs: a ring 240-340 m across, a sheer inner wall from the lava, a jagged crest
    def near_fall(th):
        return min(abs((th - fa + math.pi) % (2 * math.pi) - math.pi) for fa in FALL_ANGLES)
    NC = 120
    cth = [2 * math.pi * i / NC for i in range(NC)]
    crest = []
    for i, th in enumerate(cth):
        h = 34 + 14 * math.sin(th * 3 + 0.7) + 9 * math.sin(th * 7 + 2.1) + rnd.uniform(-5, 5)
        if near_fall(th) < math.radians(4):
            h = 31.0          # a notch the lava pours from
        crest.append(max(24.0, h))
    cr = []
    spec = [(118.6, -12.0, 0.6), (120.6, -3.0, 1.2), (121.6, 7.0, 1.5), (124.5, 14.0, 2.0), (130.0, None, 3.0), (137.0, None, 3.0), (152.0, None, 4.0), (172.0, None, 3.0)]
    for k, (r0, z0, jr) in enumerate(spec):
        ring = []
        for i, th in enumerate(cth):
            nf = near_fall(th) < math.radians(4)
            rr = r0 + (0.0 if (nf and k <= 3) else rnd.uniform(-jr, jr))
            if nf and k in (2, 3, 4):
                # at a fall the inner wall goes up sheer to the notch: the fall runs down it into the lava
                rr, z = {2: (121.6, 18.0), 3: (122.8, 26.5), 4: (126.0, 29.5)}[k]
            elif k == 4:
                z = max(crest[i] * 0.72, 18.0)
            elif k == 5:
                z = crest[i]
            elif k == 6:
                z = crest[i] * 0.66
            elif k == 7:
                z = crest[i] * 0.2
            else:
                z = z0 + (0.0 if nf else rnd.uniform(-1.0, 1.0))
            ring.append((math.cos(th) * rr, math.sin(th) * rr, z))
        cr.append(ring)
    bc = [(C["rock_d"], C["rock_d2"]), (C["rock_d2"], C["rock_m"]), (C["rock_m"], C["cliff_a"]), (C["cliff_a"], C["cliff_b"]),
          (C["cliff_b"], C["cliff_c"]), (C["cliff_c"], C["cliff_d"]), (C["cliff_a"], C["cliff_b"])]
    mb = A.MB()
    for k in range(len(cr) - 1):
        for i in range(NC):
            j = (i + 1) % NC
            q = [cr[k][i], cr[k][j], cr[k + 1][j], cr[k + 1][i]]
            col = bc[k][(i // 2) % 2]
            if k == 5 and crest[i] > 44:
                col = C["ash"]
            # the cliff faces the caldera (inward) and up
            mid = sum((Vector(p) for p in q), Vector()) / 4
            out = Vector((mid.x, mid.y, 0)).normalized()
            hint = (-out.x, -out.y, 0.4) if k < 5 else (out.x * 0.5, out.y * 0.5, 1.0)
            mb.face(q, col, hint=hint)
    objs.append(mb.build("BLD_cliffs"))

    # magma veins on the inner wall (15 cm proud of it), between ring 1 and ring 3
    mbg = A.MB()
    for v in range(26):
        i = rnd.randrange(NC)
        if near_fall(cth[i]) < math.radians(7):
            continue
        t = rnd.uniform(0.2, 0.8)
        pts = []
        for k in (1, 2, 3):
            a, b = Vector(cr[k][i]), Vector(cr[k][(i + 1) % NC])
            p = a.lerp(b, t + rnd.uniform(-0.1, 0.1))
            pts.append(p - Vector((p.x, p.y, 0)).normalized() * 0.18)
        for k in range(2):
            a, b = pts[k], pts[k + 1]
            tang = Vector((-a.y, a.x, 0)).normalized() * (0.35 - 0.12 * k)
            mbg.face([tuple(a - tang), tuple(a + tang), tuple(b + tang * 0.6), tuple(b - tang * 0.6)], C["crack"],
                     hint=tuple(-Vector((a.x, a.y, 0)).normalized()))
    # ---- volcanic cones behind the crest, glowing craters, rivulets of lava down their flanks
    mbc = A.MB()
    cones = [(math.radians(30), 176, 92), (math.radians(105), 184, 78), (math.radians(175), 172, 98), (math.radians(250), 180, 84), (math.radians(320), 174, 72)]
    for ci, (th, r, h) in enumerate(cones):
        cx, cy = math.cos(th) * r, math.sin(th) * r
        prof = [(30, -6), (22, h * 0.42), (14, h * 0.8), (7.5, h), (5.2, h - 3.2)]
        N = 16
        jit = [[1 + rnd.uniform(-0.12, 0.12) for _ in range(N)] for _ in prof]
        pts = [[(cx + prof[k][0] * jit[k][i] * math.cos(2 * math.pi * i / N), cy + prof[k][0] * jit[k][i] * math.sin(2 * math.pi * i / N),
                 prof[k][1] + (rnd.uniform(-1.5, 1.5) if 0 < k < 3 else 0.0)) for i in range(N)] for k in range(len(prof))]
        cc = [(C["cliff_a"], C["rock_m"]), (C["cliff_b"], C["cliff_a"]), (C["cliff_c"], C["ash"]), (C["rock_d2"], C["rock_m"])]
        for k in range(len(prof) - 1):
            for i in range(N):
                j = (i + 1) % N
                q = [pts[k][i], pts[k][j], pts[k + 1][j], pts[k + 1][i]]
                mid = sum((Vector(p) for p in q), Vector()) / 4
                o = Vector((mid.x - cx, mid.y - cy, 0)).normalized()
                hint = (o.x, o.y, 0.6) if k < 3 else (-o.x, -o.y, 0.6)
                mbc.face(q, cc[k][i % 2], hint=hint)
        # the crater's lava: a disc under the rim
        zc = h - 2.6
        rc = 5.2 + (7.5 - 5.2) * (0.6 / 3.2)
        mbg.face([(cx + rc * 0.82 * math.cos(2 * math.pi * i / N), cy + rc * 0.82 * math.sin(2 * math.pi * i / N), zc) for i in range(N)], C["hot"], hint=(0, 0, 1))
        # rivulets: thin glowing strips down two flanks facing the caldera
        to_c = math.atan2(-cy, -cx)
        for s in (-0.35, 0.3):
            a = to_c + s
            prev = None
            for k, (rr, zz) in enumerate(((7.6, h - 0.3), (14.5, h * 0.79), (22.5, h * 0.41))):
                p = Vector((cx + rr * 1.16 * math.cos(a + 0.04 * k), cy + rr * 1.06 * math.sin(a + 0.04 * k), zz + 0.4))
                if prev is not None:
                    tang = Vector((-math.sin(a), math.cos(a), 0)) * (0.9 - 0.25 * k)
                    o = Vector((math.cos(a), math.sin(a), 0.5))
                    mbg.face([tuple(prev - tang), tuple(prev + tang), tuple(p + tang * 0.7), tuple(p - tang * 0.7)], C["crack"], hint=tuple(o))
                prev = p
        A.mk("MK_SMOKE_%d" % (ci + 1), (cx, cy, h + 1.0))
    objs.append(mbc.build("BLD_cones"))
    objs.append(mbg.build("DECO_rim_glow"))
    for k, th in enumerate(FALL_ANGLES):
        A.mk("MK_FALL_%d" % (k + 1), (math.cos(th) * FALL_R, math.sin(th) * FALL_R, FALL_Z))
    return objs


# ================================================================== build, report, export, render
PARTS = [
    ("FootballVolcanoPitch", build_pitch, (111.8, 72.6, 54.0), 9000),
    ("FootballVolcanoGoal", build_goal, (7.0, 17.9, 10.9), 3000),
    ("FootballVolcanoPost", build_post, (1.0, 1.0, 5.9), 600),
    ("FootballVolcanoVent", build_vent, (5.0, 5.0, 1.2), 1500),
    ("FootballVolcanoRim", build_rim, (344.0, 344.0, 110.0), 14000),
    ("FootballVolcanoLavaFall", build_lavafall, (7.6, 2.6, 21.0), 1500),
]


def tri_count(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def bbox(obs):
    mn = [1e9] * 3
    mx = [-1e9] * 3
    for o in obs:
        if o.type != "MESH" or o.name.startswith("COL_"):
            continue
        for v in o.data.vertices:
            for i in range(3):
                mn[i] = min(mn[i], v.co[i] + o.location[i])
                mx[i] = max(mx[i], v.co[i] + o.location[i])
    return mn, mx


def export(key, obs):
    os.makedirs(OUT_FBX, exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    for o in obs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = [o for o in obs if o.type == "MESH"][0]
    path = os.path.join(OUT_FBX, key + ".fbx")
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"EMPTY", "MESH"}, apply_unit_scale=True,
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             use_mesh_modifiers=True, mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False, path_mode="AUTO")
    return path


def main():
    A.new_scene()
    report = []
    groups = {}
    for key, fn, dims, tmax in PARTS:
        before = set(bpy.data.objects)
        mesh_objs = fn()
        new = [o for o in bpy.data.objects if o not in before]
        coll = bpy.data.collections.new(key)
        bpy.context.scene.collection.children.link(coll)
        for o in new:
            for c in list(o.users_collection):
                c.objects.unlink(o)
            coll.objects.link(o)
        groups[key] = new
        uv_bad = []
        for o in new:
            if o.type == "MESH" and "lavaflow" not in o.name:
                t, ok = F.check_mesh(o)
                if not ok:
                    uv_bad.append(o.name)
        mn, mx = bbox(new)
        raw = [round(mx[i] - mn[i], 2) for i in range(3)]
        tris = sum(tri_count(o) for o in new if o.type == "MESH")
        vis = sum(tri_count(o) for o in new if o.type == "MESH" and not o.name.startswith("COL_"))
        report.append({"key": key, "dims": list(dims), "raw": raw, "min": [round(v, 2) for v in mn], "max": [round(v, 2) for v in mx],
                       "tris": tris, "visible_tris": vis, "tri_budget": tmax, "tris_ok": vis <= tmax,
                       "objects": {o.name: (tri_count(o) if o.type == "MESH" else "empty") for o in new}, "uv_not_in_cell": uv_bad})
        print("BUILT", key, raw, vis)
    for key, obs in groups.items():
        export(key, obs)
    A.finish(OUT_BLEND)
    with open(OUT_REPORT, "w", encoding="utf-8") as fh:
        json.dump({"parts": report, "snapped": {k: v for k, v in F._SNAP.items() if k != v}}, fh, indent=1)
    print("REPORT_WRITTEN", OUT_REPORT)
    if os.environ.get("FV_RENDERS") == "1":
        render(groups)


# ------------------------------------------------------------------ previews (small, Cycles CPU, few samples)
def preview_materials(groups):
    pal = A.get_material()
    img = None
    for n in pal.node_tree.nodes:
        if n.type == "TEX_IMAGE":
            img = n.image
    glow = bpy.data.materials.new("PrevGlow")
    glow.use_nodes = True
    nt = glow.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = img
    tex.interpolation = "Closest"
    nt.links.new(tex.outputs["Color"], em.inputs["Color"])
    em.inputs["Strength"].default_value = 3.0
    nt.links.new(em.outputs["Emission"], out.inputs["Surface"])
    lava = bpy.data.materials.new("PrevLava")
    lava.use_nodes = True
    nt = lava.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    wave = nt.nodes.new("ShaderNodeTexWave")
    wave.inputs["Scale"].default_value = 3.0
    wave.inputs["Distortion"].default_value = 6.0
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].color = (0.25, 0.02, 0.0, 1)
    ramp.color_ramp.elements[1].color = (1.0, 0.45, 0.08, 1)
    uv = nt.nodes.new("ShaderNodeTexCoord")
    nt.links.new(uv.outputs["UV"], wave.inputs["Vector"])
    nt.links.new(wave.outputs["Fac"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], em.inputs["Color"])
    em.inputs["Strength"].default_value = 1.6
    nt.links.new(em.outputs["Emission"], out.inputs["Surface"])
    glass = bpy.data.materials.new("PrevGlass")
    glass.use_nodes = True
    b = glass.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (0.6, 0.7, 0.8, 1)
    b.inputs["Alpha"].default_value = 0.12
    for obs in groups.values():
        for o in obs:
            if o.type != "MESH":
                continue
            if o.name.startswith("COL_"):
                o.hide_render = True
            elif "lavaflow" in o.name:
                o.data.materials[0] = lava
            elif "_glow" in o.name:
                o.data.materials[0] = glow
            elif o.name == "DECO_glass":
                o.data.materials[0] = glass


def place_instance(src_objs, name, loc, rotz, scale=(1, 1, 1)):
    """A linked copy of a part's meshes placed in the preview scene."""
    out = []
    for o in src_objs:
        if o.type != "MESH" or o.name.startswith("COL_"):
            continue
        c = bpy.data.objects.new(name + "_" + o.name, o.data)
        bpy.context.scene.collection.objects.link(c)
        c.location = loc
        c.rotation_euler = (0, 0, rotz)
        c.scale = scale
        out.append(c)
    return out


def render(groups):
    preview_materials(groups)
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = 12
    try:
        sc.cycles.use_denoising = True
    except Exception:
        pass
    sc.render.resolution_x = 512
    sc.render.resolution_y = 300
    sc.render.image_settings.file_format = "PNG"
    sc.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("Dusk")
    w.use_nodes = True
    bg = w.node_tree.nodes["Background"]
    bg.inputs[0].default_value = (0.3, 0.1, 0.06, 1.0)
    bg.inputs[1].default_value = 0.6
    sc.world = w
    ld = bpy.data.lights.new("Sun", "SUN")
    ld.energy = 2.2
    ld.color = (1.0, 0.55, 0.3)
    sun = bpy.data.objects.new("Sun", ld)
    sc.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(70), 0, math.radians(-40))
    # the scene as the builder assembles it: goals, posts, vents and falls on the markers
    tmp = []
    tmp += place_instance(groups["FootballVolcanoGoal"], "GB", (IX, 0, 0), 0.0)
    tmp += place_instance(groups["FootballVolcanoGoal"], "GR", (-IX, 0, 0), math.pi)
    for s in (-1, 1):
        for y in (-7.0, 7.0):
            tmp += place_instance(groups["FootballVolcanoPost"], "P", (s * IX, y, 0.0), 0.0)
    tmp += place_instance(groups["FootballVolcanoVent"], "V1", (0, 24, 0), 0.0)
    tmp += place_instance(groups["FootballVolcanoVent"], "V2", (0, -24, 0), math.pi)
    for k, th in enumerate(FALL_ANGLES):
        tmp += place_instance(groups["FootballVolcanoLavaFall"], "F%d" % k, (math.cos(th) * FALL_R, math.sin(th) * FALL_R, FALL_Z), th - math.pi / 2, FALL_SCALE)
    # hide team parts that do not belong (blue goal at +X keeps blue)
    for o in tmp:
        if (o.name.startswith("GB_") and "team_red" in o.name) or (o.name.startswith("GR_") and "team_blue" in o.name):
            o.hide_render = True
    for key in ("FootballVolcanoGoal", "FootballVolcanoPost", "FootballVolcanoVent", "FootballVolcanoLavaFall"):
        for o in groups[key]:
            o.hide_render = True
    for o in groups["FootballVolcanoPost"]:
        pass
    cd = bpy.data.cameras.new("Cam")
    cd.clip_end = 3000
    cam = bpy.data.objects.new("Cam", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam

    def shot(name, loc, target, lens=24):
        cam.location = loc
        cam.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
        cd.lens = lens
        sc.render.filepath = os.path.join(OUT_REN, "FootballVolcano_%s.png" % name)
        bpy.ops.render.render(write_still=True)
        print("RENDERED", name)

    os.makedirs(OUT_REN, exist_ok=True)
    shot("overview", (-95, -80, 55), (0, 0, 0), 22)
    shot("pitch_level", (-34, -14, 2.2), (20, 4, 2.0), 22)
    shot("goal", (30, -10, 4.0), (IX, 0, 3.5), 26)
    shot("vent", (-9, 15, 4.0), (0, 24, 0.3), 26)
    shot("rim", (0, 0, 9), (100, 60, 20), 18)
    shot("top", (0, 0, 190), (0, 0.01, 0), 20)
    # the parts on their own
    for o in sc.objects:
        o.hide_render = True
    for key, loc, target, lens in (("FootballVolcanoGoal", (-16, -20, 10), (2.8, 0, 4.5), 30), ("FootballVolcanoVent", (6, -8, 5), (0, 0, 0.3), 35),
                                   ("FootballVolcanoPost", (5, -7, 4.5), (0, 0, 2.9), 35), ("FootballVolcanoLavaFall", (20, -48, 4), (0, 0, 0.5), 35)):
        for o in groups[key]:
            if o.type == "MESH" and not o.name.startswith("COL_"):
                o.hide_render = ("team_red" in o.name)
        shot("part_" + key, loc, target, lens)
        for o in groups[key]:
            o.hide_render = True


if __name__ == "__main__":
    main()
