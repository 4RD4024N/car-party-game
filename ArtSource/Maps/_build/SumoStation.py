# Sumo map 04 "Yörünge İstasyonu" (orbital station): the retheme of the donut arena (Map_Sumo_04_donut).
#
# Two ways to run it:
#   * imported by ArtSource/Arenas/_build/build_sumo.py: build(nn, root, ctx) fills the ARENA_04 root of
#     SumoArenas.blend/.fbx like sumo_arenas_b.a04 did (same meta shape, same ring size, spawns on a ring);
#   * standalone (blender -b --factory-startup --python SumoStation.py): builds only this arena at the origin into
#     ArtSource/Maps/SumoStation.blend and exports ArtSource/Maps/_build/out/SumoStation.fbx for the z-fight scan and
#     the preview renders (SumoStation_render.py). Nothing is written into Assets from here.
#
# Layout (Blender XY = Unity XZ; radii in m, floor top z = 0):
#   hole r < 8 (Earth far below) | inner sweep lane 8-14 | safe middle lane 14-19 (spawns r 16.5, two airlock
#   bulkheads 6 x 2 x 4 at 0 / 180 deg) | outer sweep lane 19-23.9 | space.
#   ROT_18_SumoStationPanelArm_inner : two solar panel arms skimming the inner lane (clockwise from above in Unity)
#   ROT_-12_SumoStationPanelArm_outer: a crane gantry 4.8 m up carrying two panels down into the outer lane
#                                      (counter-clockwise). The two never meet: different lanes and heights; neither
#                                      reaches the bulkheads (middle lane) or the other's sweep.
# Everything a car can stand on or hit is ROAD_/SOLID_/ROT_/BRK_; the rest is DECO_ (no collider).
import sys, os, math, json, random

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
ARENA_BUILD = os.path.join(BASE, "ArtSource", "Arenas", "_build")
if ARENA_BUILD not in sys.path:
    sys.path.insert(0, ARENA_BUILD)

import bpy, bmesh
from mathutils import Vector, Matrix
import arena_lib as L
from arena_lib import MB, mk
import sumo_lib as S
from sumo_lib import circle, ringz, offset_loop, loft_out, obox, ring_spawns, markers, UP

TAG = "station"
N = 64
RI, RO = 8.0, 23.9                 # ring: inner / outer edge (unchanged from the donut)
LANE_IN, LANE_OUT = 14.0, 19.0     # the middle (safe) lane between the two sweep lanes
RS = 16.5                          # spawn ring
BULK_R, BULK_HL, BULK_HW, BULK_H = 16.5, 1.0, 3.0, 4.0   # bulkhead centre radius, half radial, half tangential, height
INNER_SPEED, OUTER_SPEED = 18, -12
EARTH_Z, EARTH_R = -400.0, 150.0

# palette cells: all existing cells of Art/City/city_palette.png (it is full; no new cells may be added)
WHITE, WHITE2, PANEL, PANEL2 = "e6e6ea", "f2f2ed", "ededeb", "c9cdd2"
GREY, GREY2, DARK, DARK2, BLACK = "9aa0a8", "8f979f", "5a5f66", "2b2d33", "18181a"
YEL, RED, RED2, ORANGE = "f5cc1a", "d62828", "a82a22", "ff8a1f"
CELL1, CELL2, CELLF = "1c56aa", "16223a", "c9cdd2"
GLASS, CYAN, WARM = "3b4f60", "22e6ff", "ffe27a"
WALK1, WALK2 = "7c828a", "62666c"

# --------------------------------------------------------------------------- small geometry helpers
def V(p):
    return Vector(p)

def beam(mb, p0, p1, w, h, color, cap0=True, cap1=True, up=(0, 0, 1)):
    """A box of section w (side) x h (up) from p0 to p1."""
    p0, p1 = V(p0), V(p1)
    d = (p1 - p0)
    if d.length < 1e-6:
        return
    d.normalize()
    u = V(up)
    if abs(d.dot(u)) > 0.95:
        u = V((1, 0, 0)) if abs(d.x) < 0.9 else V((0, 1, 0))
    s = d.cross(u).normalized()
    t = s.cross(d).normalized()
    c = (p0 + p1) / 2
    def q(p, a, b):
        return tuple(p + s * (a * w / 2) + t * (b * h / 2))
    corners = [(-1, -1), (1, -1), (1, 1), (-1, 1)]
    for i in range(4):
        a, b = corners[i], corners[(i + 1) % 4]
        mb.face([q(p0, *a), q(p1, *a), q(p1, *b), q(p0, *b)], color, away=tuple(c))
    if cap0:
        mb.face([q(p0, *a) for a in corners], color, hint=tuple(-d))
    if cap1:
        mb.face([q(p1, *a) for a in corners], color, hint=tuple(d))

def tube(mb, p0, p1, r0, r1, n, colors, cap0=None, cap1=None, a0=0.0):
    """A cylinder / cone frustum from p0 (radius r0) to p1 (radius r1); colors cycle per side face."""
    p0, p1 = V(p0), V(p1)
    d = (p1 - p0).normalized()
    u = V((0, 0, 1)) if abs(d.z) < 0.95 else V((1, 0, 0))
    s = d.cross(u).normalized()
    t = s.cross(d).normalized()
    ring0, ring1 = [], []
    for i in range(n):
        a = a0 + 2 * math.pi * i / n
        e = s * math.cos(a) + t * math.sin(a)
        ring0.append(tuple(p0 + e * r0))
        ring1.append(tuple(p1 + e * r1))
    for i in range(n):
        j = (i + 1) % n
        mid = (V(ring0[i]) + V(ring0[j]) + V(ring1[i]) + V(ring1[j])) / 4
        axis_pt = p0 + d * (mid - p0).dot(d)
        mb.face([ring0[i], ring0[j], ring1[j], ring1[i]], colors[i % len(colors)], hint=tuple(mid - axis_pt))
    if cap0:
        mb.face(ring0, cap0, hint=tuple(-d))
    if cap1:
        mb.face(ring1, cap1, hint=tuple(d))

def vcyl(mb, cx, cy, r, z0, z1, n, color, top=None, bottom=None, a0=0.0):
    tube(mb, (cx, cy, z0), (cx, cy, z1), r, r, n, [color], cap0=bottom, cap1=top, a0=a0)

def polar(r, a):
    return (r * math.cos(a), r * math.sin(a))

def annulus(mb, r0, r1, z, n, colorfn, a_off=0.0, down=False):
    for i in range(n):
        a, b = a_off + 2 * math.pi * i / n, a_off + 2 * math.pi * (i + 1) / n
        pts = [(r0 * math.cos(a), r0 * math.sin(a), z), (r1 * math.cos(a), r1 * math.sin(a), z),
               (r1 * math.cos(b), r1 * math.sin(b), z), (r0 * math.cos(b), r0 * math.sin(b), z)]
        mb.face(pts, colorfn(i), hint=(0, 0, -1) if down else UP)

# --------------------------------------------------------------------------- value noise (Earth, moon)
class Noise:
    def __init__(self, seed):
        self.seed = seed
        self.cache = {}

    def h(self, i, j, k):
        key = (i, j, k)
        v = self.cache.get(key)
        if v is None:
            v = random.Random(hash((i, j, k, self.seed)) & 0xffffffff).random()
            self.cache[key] = v
        return v

    def __call__(self, x, y, z):
        i, j, k = math.floor(x), math.floor(y), math.floor(z)
        fx, fy, fz = x - i, y - j, z - k
        sx, sy, sz = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy), fz * fz * (3 - 2 * fz)
        def l(a, b, t):
            return a + (b - a) * t
        c = [[[self.h(i + a, j + b, k + cc) for cc in (0, 1)] for b in (0, 1)] for a in (0, 1)]
        x00 = l(c[0][0][0], c[1][0][0], sx); x10 = l(c[0][1][0], c[1][1][0], sx)
        x01 = l(c[0][0][1], c[1][0][1], sx); x11 = l(c[0][1][1], c[1][1][1], sx)
        return l(l(x00, x10, sy), l(x01, x11, sy), sz)

    def fbm(self, p, oct=4):
        s, a, f, tot = 0.0, 1.0, 1.0, 0.0
        for _ in range(oct):
            s += a * self(p[0] * f, p[1] * f, p[2] * f)
            tot += a
            a *= 0.5
            f *= 2.03
        return s / tot

def icosphere(sub, r):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=r)
    tris = [[tuple(v.co) for v in f.verts] for f in bm.faces]
    bm.free()
    return tris

# --------------------------------------------------------------------------- floor, marks, rim
def build_floor(root):
    mb = MB()
    radii = [RI, 11.0, LANE_IN, 16.5, LANE_OUT, 21.5, RO]
    for k in range(len(radii) - 1):
        r0, r1 = radii[k], radii[k + 1]
        if r0 >= LANE_IN and r1 <= LANE_OUT:
            cols = (WALK1, WALK2)          # the safe walkway: darker grey metal deck plates
        else:
            cols = (PANEL, WHITE)           # the sweep lanes: white hull panels
        annulus(mb, r0, r1, 0.0, N, lambda i, k=k, cols=cols: cols[(i + k) % 2])
    return mb.build("ROAD_SumoStationRing", parent=root).name

def build_marks(root):
    """Paint +0.015 (lane edge hazard bands) and decals +0.03 (direction chevrons, spawn pads): never the same rung."""
    mb = MB()
    for rr in ((LANE_IN - 0.2, LANE_IN + 0.2), (LANE_OUT - 0.2, LANE_OUT + 0.2)):
        annulus(mb, rr[0], rr[1], 0.015, 128, lambda i: YEL if i % 2 == 0 else BLACK)
    # chevrons: inner lane runs clockwise (from above), outer lane counter-clockwise -> they show the sweep's way
    def chevron(rc, a, sense, col, size=1.3):
        tx, ty = -math.sin(a) * sense, math.cos(a) * sense      # direction of travel (ccw for sense=+1)
        rx, ry = math.cos(a), math.sin(a)
        cx, cy = polar(rc, a)
        z = 0.03
        w, t = size, 0.45
        tip = (cx + tx * w * 0.6, cy + ty * w * 0.6)
        def P(du, dv):
            return (cx + tx * du + rx * dv, cy + ty * du + ry * dv, z)
        # an arrow head made of two slanted bars (one polygon, concave-free halves)
        for sg in (1, -1):
            mb.face([P(w * 0.6, 0), P(w * 0.6 - t, 0), P(-w * 0.4 - t, sg * w), P(-w * 0.4, sg * w)], col, hint=UP)
    for k in range(12):
        a = math.radians(30 * k + 15)
        chevron(11.0, a, -1, CYAN)
        chevron(21.45, a + math.radians(7.5), +1, ORANGE)
    # spawn pads: a dark docking square with a cyan corner tick at each start (on the walkway, +0.03)
    for (x, y, z) in SPAWNS:
        a = math.atan2(y, x)
        rx, ry = math.cos(a), math.sin(a)
        tx, ty = -ry, rx
        def P(u, v):
            return (x + rx * u + tx * v, y + ry * u + ty * v, 0.03)
        for (u0, u1, v0, v1) in ((-2.3, -1.9, -1.3, 1.3), (1.9, 2.3, -1.3, 1.3), (-1.9, 1.9, -1.3, -0.95), (-1.9, 1.9, 0.95, 1.3)):
            mb.face([P(u0, v0), P(u1, v0), P(u1, v1), P(u0, v1)], CYAN if u0 < -2 else BLACK, hint=UP)
    return mb.build("DECO_SumoStationDeckMarks", parent=root).name

def hazard_rim(mb, P, Q, h=0.08):
    n = len(P)
    cnt = 0
    for i in range(n):
        j = (i + 1) % n
        a, b, qa, qb = P[i], P[j], Q[i], Q[j]
        ln = math.hypot(b[0] - a[0], b[1] - a[1])
        m = max(1, int(round(ln / 1.0)))
        nx, ny = S.lnorm(a, b)
        for s in range(m):
            t0, t1 = s / m, (s + 1) / m
            p0 = (a[0] + (b[0] - a[0]) * t0, a[1] + (b[1] - a[1]) * t0)
            p1 = (a[0] + (b[0] - a[0]) * t1, a[1] + (b[1] - a[1]) * t1)
            q0 = (qa[0] + (qb[0] - qa[0]) * t0, qa[1] + (qb[1] - qa[1]) * t0)
            q1 = (qa[0] + (qb[0] - qa[0]) * t1, qa[1] + (qb[1] - qa[1]) * t1)
            col = YEL if cnt % 2 == 0 else BLACK
            cnt += 1
            mb.face([(p0[0], p0[1], 0), (p1[0], p1[1], 0), (q1[0], q1[1], h), (q0[0], q0[1], h)], col, hint=UP)
            mb.face([(q0[0], q0[1], 0), (q1[0], q1[1], 0), (q1[0], q1[1], h), (q0[0], q0[1], h)], col, hint=(nx, ny, 0))

def build_rim(root):
    mb = MB()
    Po = circle(N, RO)
    hazard_rim(mb, Po, offset_loop(Po, 0.6))
    Pi = circle(N, RI, ccw=False)
    hazard_rim(mb, Pi, offset_loop(Pi, 0.6))
    return mb.build("SOLID_SumoStationRim", parent=root).name

# --------------------------------------------------------------------------- airlock bulkheads (SOLID)
def build_bulkhead(root, k, a):
    """6 (tangential) x 2 (radial) x 4 m airlock: two pillars, a lintel, a recessed hatch with portholes and stripes."""
    mb = MB()
    cx, cy = polar(BULK_R, a)
    ca, sa = math.cos(a), math.sin(a)
    def W(u, v, z):          # u radial, v tangential (local box frame of obox: x = radial)
        return (cx + ca * u - sa * v, cy + sa * u + ca * v, z)
    def box(u0, u1, v0, v1, z0, z1, col, top=None, skip=()):
        hl, hw = (u1 - u0) / 2, (v1 - v0) / 2
        uc, vc = (u0 + u1) / 2, (v0 + v1) / 2
        px, py = cx + ca * uc - sa * vc, cy + sa * uc + ca * vc
        obox(mb, px, py, a, hl, hw, z0, z1, col, top=top, skip=skip)
    HL, HW, H = BULK_HL, BULK_HW, BULK_H
    # pillars (no bottom: they stand on the floor), white with a dark plinth band as its own ring below
    for sg in (-1, 1):
        v0, v1 = sorted((sg * 1.9, sg * HW))
        box(-HL, HL, v0, v1, 0.45, H, WHITE, top=PANEL2, skip=("bottom",))
        box(-HL - 0.05, HL + 0.05, v0 - (0.05 if sg < 0 else 0), v1 + (0.05 if sg > 0 else 0), 0.0, 0.45, DARK2, skip=("bottom",))
        # status lamp on each radial face of the pillar (red / green), 2 cm proud
        for su in (-1, 1):
            u = su * (HL + 0.02)
            vm = sg * 2.45
            col = RED if sg > 0 else "266b33"
            pts = [W(u, vm - 0.22, 2.35), W(u, vm + 0.22, 2.35), W(u, vm + 0.22, 2.75), W(u, vm - 0.22, 2.75)]
            mb.face(pts, col, hint=(ca * su, sa * su, 0))
            # yellow/black corner stripes up the pillar's outer edge
            for s in range(6):
                z0 = 0.55 + s * 0.28
                vv = sg * HW - sg * 0.18
                pts = [W(u, vv - 0.16, z0), W(u, vv + 0.16, z0), W(u, vv + 0.16, z0 + 0.22), W(u, vv - 0.16, z0 + 0.22)]
                mb.face(pts, YEL if s % 2 == 0 else BLACK, hint=(ca * su, sa * su, 0))
    # lintel between the pillars (end caps against the pillars' inner faces skipped)
    box(-HL, HL, -1.9, 1.9, 3.0, H, WHITE, top=PANEL2, skip=("+y", "-y"))
    # lintel sign band (hazard) on both radial faces, 2 cm proud
    for su in (-1, 1):
        u = su * (HL + 0.02)
        nb = 8
        for s in range(nb):
            v0 = -1.8 + 3.6 * s / nb
            v1 = -1.8 + 3.6 * (s + 1) / nb
            mb.face([W(u, v0, 3.25), W(u, v1, 3.25), W(u, v1, 3.75), W(u, v0, 3.75)], YEL if s % 2 == 0 else BLACK, hint=(ca * su, sa * su, 0))
    # hatch: recessed slab (pillar / lintel contacts skipped), split into two leaves by a dark seam
    box(-0.4, 0.4, -1.9, -0.03, 0.0, 3.0, GREY, skip=("bottom", "top", "-y"))
    box(-0.4, 0.4, 0.03, 1.9, 0.0, 3.0, GREY, skip=("bottom", "top", "+y"))
    box(-0.32, 0.32, -0.03, 0.03, 0.0, 3.0, BLACK, skip=("bottom", "top", "+y", "-y"))
    for su in (-1, 1):
        u = su * 0.42
        hint = (ca * su, sa * su, 0)
        for sv in (-1, 1):
            vc = sv * 0.95
            # porthole: octagon frame + glass (glass 1 cm further out)
            ring = [W(u, vc + 0.42 * math.cos(2 * math.pi * i / 8 + math.pi / 8), 1.95 + 0.42 * math.sin(2 * math.pi * i / 8 + math.pi / 8)) for i in range(8)]
            mb.face(ring, DARK, hint=hint)
            u2 = su * 0.43
            glass = [W(u2, vc + 0.3 * math.cos(2 * math.pi * i / 8 + math.pi / 8), 1.95 + 0.3 * math.sin(2 * math.pi * i / 8 + math.pi / 8)) for i in range(8)]
            mb.face(glass, GLASS, hint=hint)
            # chevron kick plate
            for s in range(4):
                v0 = vc - 0.8 + 0.4 * s
                mb.face([W(u, v0, 0.15), W(u, v0 + 0.4, 0.15), W(u, v0 + 0.4, 0.6), W(u, v0, 0.6)], YEL if (s + (sv > 0)) % 2 == 0 else BLACK, hint=hint)
            # handle bar
            beam(mb, W(su * 0.47, sv * 0.25, 0.95), W(su * 0.47, sv * 0.25, 1.45), 0.08, 0.08, DARK2)
    # roof: a vent box and the beacon plinth (the spinning lens is its own DECO object)
    box(-0.6, 0.6, -2.6, -1.4, H, H + 0.25, GREY2, skip=("bottom",))
    vcyl(mb, cx, cy, 0.42, H, H + 0.12, 10, DARK2, top=DARK2)
    return mb.build("SOLID_SumoStationBulkhead_%d" % k, parent=root).name

# --------------------------------------------------------------------------- the two counter-rotating panel arms
def panel(mb, a, r0, r1, hw, z0, z1):
    """A solar panel slab on the radial line at angle a: striped leading/trailing faces, cell grid on top."""
    ca, sa = math.cos(a), math.sin(a)
    def W(u, v, z):
        return (ca * u - sa * v, sa * u + ca * v, z)
    nu = max(2, int(round((r1 - r0) / 1.2)))
    us = [r0 + (r1 - r0) * i / nu for i in range(nu + 1)]
    vs = [-hw, -hw + 0.12, -0.08, 0.08, hw - 0.12, hw]
    c = W((r0 + r1) / 2, 0, (z0 + z1) / 2)
    for i in range(nu):
        for j in range(len(vs) - 1):
            frame = j in (0, 2, len(vs) - 2)
            col = CELLF if frame else (CELL1 if (i + j) % 2 == 0 else CELL2)
            mb.face([W(us[i], vs[j], z1), W(us[i + 1], vs[j], z1), W(us[i + 1], vs[j + 1], z1), W(us[i], vs[j + 1], z1)], col, hint=UP)
        for sv in (-1, 1):
            v = sv * hw
            mb.face([W(us[i], v, z0), W(us[i + 1], v, z0), W(us[i + 1], v, z1), W(us[i], v, z1)], YEL if i % 2 == 0 else BLACK, away=c)
    mb.face([W(r0, -hw, z0), W(r1, -hw, z0), W(r1, hw, z0), W(r0, hw, z0)], DARK2, hint=(0, 0, -1))
    for u, sg in ((r0, -1), (r1, 1)):
        mb.face([W(u, -hw, z0), W(u, hw, z0), W(u, hw, z1), W(u, -hw, z1)], DARK2, hint=(ca * sg, sa * sg, 0))

def build_inner_rotor(root):
    mb = MB()
    vcyl(mb, 0, 0, 1.9, 0.3, 1.3, 16, DARK, top=GREY, bottom=DARK2)
    vcyl(mb, 0, 0, 2.05, 0.6, 1.0, 16, YEL, top=YEL, bottom=YEL)
    for k in range(2):
        a = math.radians(135 + 180 * k)
        ca, sa = math.cos(a), math.sin(a)
        def W(u, v, z):
            return (ca * u - sa * v, sa * u + ca * v, z)
        # boom over the hole (into the collar, into the panel: no caps there)
        beam(mb, W(1.6, 0, 0.92), W(7.8, 0, 0.92), 0.7, 0.4, GREY2, cap0=False, cap1=False)
        beam(mb, W(1.6, 0, 0.55), W(6.4, 0, 0.55), 0.35, 0.2, DARK, cap0=False, cap1=False)
        beam(mb, W(6.2, 0, 0.55), W(7.8, 0, 0.9), 0.3, 0.2, DARK, cap0=False, cap1=False)
        panel(mb, a, 7.6, 13.4, 1.5, 0.3, 1.15)
        # tip light housing
        beam(mb, W(13.35, 0, 1.15), W(13.75, 0, 1.15), 0.5, 0.3, RED, cap0=False)
    return mb.build("ROT_%d_SumoStationPanelArm_inner" % INNER_SPEED, parent=root).name

def build_outer_rotor(root):
    mb = MB()
    vcyl(mb, 0, 0, 1.9, 4.6, 5.9, 16, DARK, top=GREY, bottom=DARK2)
    vcyl(mb, 0, 0, 2.05, 5.0, 5.5, 16, ORANGE, top=ORANGE, bottom=ORANGE)
    for k in range(2):
        a = math.radians(45 + 180 * k)
        ca, sa = math.cos(a), math.sin(a)
        def W(u, v, z):
            return (ca * u - sa * v, sa * u + ca * v, z)
        # truss: two chords and a zig-zag web
        beam(mb, W(1.6, 0, 5.5), W(29.6, 0, 5.5), 0.5, 0.32, WHITE, cap0=False)
        beam(mb, W(1.6, 0, 4.95), W(29.6, 0, 4.95), 0.5, 0.3, GREY, cap0=False)
        u = 2.4
        up = True
        while u < 29.0:
            u2 = min(u + 1.8, 29.2)
            za, zb = (5.0, 5.45) if up else (5.45, 5.0)
            # alternate widths so neighbouring diagonals never share a side plane at their joint
            beam(mb, W(u, 0, za), W(u2, 0, zb), 0.16 if up else 0.12, 0.16, GREY2, cap0=False, cap1=False)
            u, up = u2, not up
        # legs down into the panel (bottom ends inside the slab, top ends inside the chord)
        for ul in (20.2, 29.0):
            beam(mb, W(ul, 0, 1.05), W(ul, 0, 4.9), 0.45, 0.45, WHITE, cap0=False, cap1=False)
            beam(mb, W(ul, 0, 2.6), W(ul - 2.2 if ul > 25 else ul + 2.2, 0, 4.9), 0.18, 0.18, GREY2, cap0=False, cap1=False)
        panel(mb, a, 19.6, 30.0, 1.5, 0.3, 1.15)
        # amber running lights under the chord
        for ul in (8.0, 14.0):
            beam(mb, W(ul, 0, 4.75), W(ul + 0.4, 0, 4.75), 0.3, 0.2, ORANGE)
    return mb.build("ROT_%d_SumoStationPanelArm_outer" % OUTER_SPEED, parent=root).name

# --------------------------------------------------------------------------- oxygen canisters (BRK)
def build_canister(root, ctx, loc, band):
    ctx["brk"]["oxygen"] = ctx["brk"].get("oxygen", 0) + 1
    name = "BRK_oxygen_%d" % ctx["brk"]["oxygen"]
    mb = MB()
    n = 10
    prof = [(0.36, 0.0, DARK2), (0.38, 0.1, WHITE), (0.38, 0.95, band), (0.38, 1.12, WHITE), (0.3, 1.3, WHITE), (0.16, 1.38, DARK)]
    rings = [ringz(circle(n, r), z) for r, z, _ in prof]
    loft_out(mb, rings, [c for _, _, c in prof[:-1]])
    mb.face(rings[-1], DARK, hint=UP)
    # bottom cap 2 cm up inside the skirt (never coplanar with the floor it stands on)
    mb.face(ringz(circle(n, 0.36), 0.02), DARK2, hint=(0, 0, -1))
    vcyl(mb, 0, 0, 0.08, 1.38, 1.6, 6, GREY2, top=GREY2)
    beam(mb, (-0.18, 0, 1.52), (0.18, 0, 1.52), 0.06, 0.06, RED)
    # hazard label (2 cm proud) on two sides
    for sg in (1, -1):
        x = sg * 0.395
        mb.face([(x, -0.14, 0.45), (x, 0.14, 0.45), (x, 0.14, 0.75), (x, -0.14, 0.75)], YEL, hint=(sg, 0, 0))
    return mb.build(name, loc=loc, parent=root).name

# --------------------------------------------------------------------------- station structure (DECO)
def build_hull(root):
    mb = MB()
    n = N
    outer = [(RO, 0.0), (RO, -2.2), (22.8, -3.9), (20.5, -5.5), (16.5, -6.4)]
    inner = [(RI, 0.0), (RI, -2.2), (9.1, -3.9), (11.8, -5.5), (16.5, -6.4)]
    ocol = [WHITE, GREY, WHITE, PANEL2]
    for k in range(len(outer) - 1):
        (ra, za), (rb, zb) = outer[k], outer[k + 1]
        for i in range(n):
            a, b = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            pts = [(ra * math.cos(a), ra * math.sin(a), za), (ra * math.cos(b), ra * math.sin(b), za), (rb * math.cos(b), rb * math.sin(b), zb), (rb * math.cos(a), rb * math.sin(a), zb)]
            col = ocol[k] if (k != 0 or i % 8 != 0) else DARK
            mb.face(pts, col, hint=(math.cos((a + b) / 2), math.sin((a + b) / 2), -0.3 * k))
    for k in range(len(inner) - 1):
        (ra, za), (rb, zb) = inner[k], inner[k + 1]
        for i in range(n):
            a, b = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            pts = [(ra * math.cos(a), ra * math.sin(a), za), (ra * math.cos(b), ra * math.sin(b), za), (rb * math.cos(b), rb * math.sin(b), zb), (rb * math.cos(a), rb * math.sin(a), zb)]
            col = ocol[k] if (k != 0 or i % 8 != 0) else DARK
            mb.face(pts, col, hint=(-math.cos((a + b) / 2), -math.sin((a + b) / 2), -0.3 * k))
    # radiator fins hanging under the hull, every 45 deg (thin vertical plates)
    for k in range(8):
        a = math.radians(45 * k + 22.5)
        ca, sa = math.cos(a), math.sin(a)
        for dv in (-0.9, 0.9):
            p0 = (ca * 14.0 - sa * dv, sa * 14.0 + ca * dv, -5.9)
            p1 = (ca * 19.0 - sa * dv, sa * 19.0 + ca * dv, -5.9)
            beam(mb, p0, p1, 0.12, 3.0, CELLF if dv > 0 else GREY2, up=(0, 0, 1))
    # spokes from the spindle to the hull's belly, and the spindle itself
    for k in range(4):
        a = math.radians(90 * k + 22.5)
        tube(mb, (1.2 * math.cos(a), 1.2 * math.sin(a), -5.0), (14.5 * math.cos(a), 14.5 * math.sin(a), -5.6), 0.55, 0.55, 8, [GREY, WHITE], a0=0.2)
        tube(mb, (1.2 * math.cos(a), 1.2 * math.sin(a), -9.0), (16.0 * math.cos(a), 16.0 * math.sin(a), -6.2), 0.3, 0.3, 6, [DARK], a0=0.2)
    # docking port at 135 deg: a tube out of the outer hull to the shuttle's nose, collar rings
    a = math.radians(135)
    ca, sa = math.cos(a), math.sin(a)
    tube(mb, (21.5 * ca, 21.5 * sa, -4.6), (31.2 * ca, 31.2 * sa, -4.6), 1.2, 1.2, 12, [WHITE, PANEL2])
    for rr in (25.0, 28.5):
        tube(mb, (rr * ca, rr * sa, -4.6), ((rr + 0.6) * ca, (rr + 0.6) * sa, -4.6), 1.45, 1.45, 12, [DARK2], cap0=DARK2, cap1=DARK2)
    # beacon arm on the port
    beam(mb, (26.2 * ca, 26.2 * sa, -3.5), (26.2 * ca, 26.2 * sa, -2.7), 0.3, 0.3, DARK2, cap0=False)
    return mb.build("DECO_SumoStationHull", parent=root).name

def build_hull_lights(root):
    """Window bands on both hull walls and cyan running lights: 3 cm proud of each 64-gon face (glow in Unity)."""
    mb = MB()
    for i in range(N):
        a, b = 2 * math.pi * i / N, 2 * math.pi * (i + 1) / N
        if i % 8 == 0:
            continue
        for (r, sg, col, zz) in ((RO, 1, WARM, (-1.55, -0.8)), (RI, -1, WARM, (-1.55, -0.8))):
            s = (r + sg * 0.03) / r
            for t0, t1 in ((0.12, 0.42), (0.58, 0.88)):
                pa = (r * math.cos(a), r * math.sin(a))
                pb = (r * math.cos(b), r * math.sin(b))
                q0 = ((pa[0] + (pb[0] - pa[0]) * t0) * s, (pa[1] + (pb[1] - pa[1]) * t0) * s)
                q1 = ((pa[0] + (pb[0] - pa[0]) * t1) * s, (pa[1] + (pb[1] - pa[1]) * t1) * s)
                mid = (a + b) / 2
                mb.face([(q0[0], q0[1], zz[0]), (q1[0], q1[1], zz[0]), (q1[0], q1[1], zz[1]), (q0[0], q0[1], zz[1])], col, hint=(sg * math.cos(mid), sg * math.sin(mid), 0))
        # cyan running light dashes just under the deck edge on the outer wall
        if i % 2 == 0:
            r = RO
            s = (r + 0.03) / r
            pa = (r * math.cos(a) * s, r * math.sin(a) * s)
            pb = (r * math.cos(b) * s, r * math.sin(b) * s)
            mid = (a + b) / 2
            mb.face([(pa[0], pa[1], -0.4), (pb[0], pb[1], -0.4), (pb[0], pb[1], -0.25), (pa[0], pa[1], -0.25)], CYAN, hint=(math.cos(mid), math.sin(mid), 0))
    return mb.build("DECO_SumoStationHullLights", parent=root).name

def build_spindle(root):
    mb = MB()
    vcyl(mb, 0, 0, 1.5, -44.0, 8.0, 16, WHITE, a0=math.pi / 16)
    for z0, z1, col in ((-12.0, -10.5, GREY), (-30.0, -28.0, DARK), (2.4, 3.0, YEL), (6.8, 7.2, GREY)):
        vcyl(mb, 0, 0, 1.68, z0, z1, 16, col, top=col, bottom=col, a0=math.pi / 16)
    # top module, antenna mast with cross arms
    vcyl(mb, 0, 0, 2.3, 8.0, 9.6, 12, PANEL2, top=GREY2, bottom=DARK2)
    vcyl(mb, 0, 0, 0.16, 9.6, 17.5, 6, GREY2, top=GREY2)
    for z, l in ((12.5, 2.2), (14.8, 1.4)):
        beam(mb, (-l, 0, z), (l, 0, z), 0.1, 0.1, GREY2)
        beam(mb, (0, -l, z + 0.2), (0, l, z + 0.2), 0.1, 0.1, GREY2)
    # lower hub module and the array mast
    vcyl(mb, 0, 0, 3.6, -50.0, -44.0, 12, WHITE, top=GREY, bottom=DARK2)
    vcyl(mb, 0, 0, 2.6, -53.0, -50.0, 12, GREY, bottom=DARK)
    beam(mb, (-74.0, 0, -47.0), (74.0, 0, -47.0), 0.8, 0.8, GREY2)
    return mb.build("DECO_SumoStationSpindle", parent=root).name

def build_arrays(root):
    """Two big static solar wings under the station along +-X (seen through the hole and past the rim)."""
    mb = MB()
    for sg in (1, -1):
        for side in (-1, 1):
            # 4 blankets per wing side, each a cell grid with a silver frame
            for b in range(4):
                x0 = sg * (8.0 + 16.0 * b)
                x1 = sg * (8.0 + 16.0 * b + 14.5)
                xa, xb = sorted((x0, x1))
                ya, yb = sorted((side * 1.2, side * 9.0))
                z = -47.0
                nx_, ny_ = 8, 4
                for i in range(nx_):
                    for j in range(ny_):
                        px0 = xa + (xb - xa) * i / nx_
                        px1 = xa + (xb - xa) * (i + 1) / nx_
                        py0 = ya + (yb - ya) * j / ny_
                        py1 = ya + (yb - ya) * (j + 1) / ny_
                        col = CELL1 if (i + j) % 2 == 0 else CELL2
                        mb.face([(px0, py0, z + 0.12), (px1, py0, z + 0.12), (px1, py1, z + 0.12), (px0, py1, z + 0.12)], col, hint=UP)
                        mb.face([(px0, py0, z - 0.12), (px1, py0, z - 0.12), (px1, py1, z - 0.12), (px0, py1, z - 0.12)], CELLF, hint=(0, 0, -1))
                for (p, q, h) in (((xa, ya), (xb, ya), (0, -1)), ((xb, ya), (xb, yb), (1, 0)), ((xb, yb), (xa, yb), (0, 1)), ((xa, yb), (xa, ya), (-1, 0))):
                    mb.face([(p[0], p[1], z - 0.12), (q[0], q[1], z - 0.12), (q[0], q[1], z + 0.12), (p[0], p[1], z + 0.12)], CELLF, hint=(h[0], h[1], 0))
    return mb.build("DECO_SumoStationArrays", parent=root).name

def build_shuttle(root):
    """Docked orbiter (20 x 40 x 10), nose on the docking port at 135 deg, below the deck."""
    mb = MB()
    # fuselage stations along +Y (nose at +20): (y, half width, half height, z centre)
    st = [(20.0, 0.05, 0.05, -0.4), (19.3, 0.9, 0.85, -0.3), (18.0, 1.7, 1.6, -0.1), (16.0, 2.3, 2.2, 0.0), (13.5, 2.6, 2.5, 0.05),
          (-14.0, 2.6, 2.5, 0.05), (-17.0, 2.5, 2.3, 0.15), (-18.6, 2.3, 2.0, 0.3)]
    n = 16
    def sec(y, hw, hh, zc):
        out = []
        for i in range(n):
            a = 2 * math.pi * i / n + math.pi / n
            c, s_ = math.cos(a), math.sin(a)
            # superellipse-ish: squarer sides
            px = hw * math.copysign(abs(c) ** 0.7, c)
            pz = hh * math.copysign(abs(s_) ** 0.7, s_)
            out.append((px, y, zc + pz))
        return out
    rings = [sec(*s) for s in st]
    for k in range(len(rings) - 1):
        r0, r1 = rings[k], rings[k + 1]
        for i in range(n):
            j = (i + 1) % n
            pts = [r0[i], r0[j], r1[j], r1[i]]
            zc = sum(p[2] for p in pts) / 4 - (st[k][3] + st[k + 1][3]) / 2
            xc = sum(p[0] for p in pts) / 4
            col = WHITE2 if zc > -0.6 else BLACK
            if k in (1, 2) and zc > 0.6 and abs(xc) < 1.5:
                col = GLASS
            if k == 4 and zc > 2.0:
                col = PANEL2 if (i % 2 == 0) else WHITE2     # payload bay door seams
            yc = sum(p[1] for p in pts) / 4
            mb.face(pts, col, away=(0, yc, st[k][3]))
    mb.face(rings[-1], DARK2, hint=(0, -1, 0))
    # delta wings: slab with top white, belly black, dark leading edge
    def wing(sg):
        top = [(sg * 2.2, 9.0, -1.35), (sg * 10.0, -12.0, -1.65), (sg * 10.0, -16.6, -1.65), (sg * 2.2, -16.6, -1.35)]
        bot = [(x, y, z - 0.55) for x, y, z in top]
        mb.face(top, WHITE2, hint=UP)
        mb.face(bot, BLACK, hint=(0, 0, -1))
        for i in range(4):
            j = (i + 1) % 4
            if i == 3:
                continue    # root edge inside the fuselage
            col = DARK2 if i == 0 else (BLACK if i == 1 else DARK2)
            mid = ((top[i][0] + top[j][0]) / 2, (top[i][1] + top[j][1]) / 2, 0)
            mb.face([top[i], top[j], bot[j], bot[i]], col, away=(sg * 4.0, -8.0, -1.6))
        # elevon line
        mb.face([(sg * 4.0, -15.8, -1.34), (sg * 9.8, -15.8, -1.62), (sg * 9.8, -16.4, -1.62), (sg * 4.0, -16.4, -1.34)], GREY, hint=UP)
    wing(1)
    wing(-1)
    # vertical fin
    fin = [(0.0, -9.5, 2.3), (0.0, -15.8, 7.4), (0.0, -18.6, 7.4), (0.0, -18.6, 2.0)]
    for sg in (1, -1):
        mb.face([(sg * 0.22, y, z) for _, y, z in fin], WHITE2, hint=(sg, 0, 0))
    for i in range(3):
        j = i + 1
        mb.face([(0.22, fin[i][1], fin[i][2]), (0.22, fin[j][1], fin[j][2]), (-0.22, fin[j][1], fin[j][2]), (-0.22, fin[i][1], fin[i][2])], DARK2 if i == 0 else WHITE2, away=(0, -15.0, 4.0))
    mb.face([(0.23, -16.0, 6.6), (0.23, -18.3, 6.6), (0.23, -18.3, 7.1), (0.23, -16.0, 7.1)], RED, hint=(1, 0, 0))
    mb.face([(-0.23, -16.0, 6.6), (-0.23, -18.3, 6.6), (-0.23, -18.3, 7.1), (-0.23, -16.0, 7.1)], RED, hint=(-1, 0, 0))
    # OMS pods and engine bells
    for sg in (1, -1):
        tube(mb, (sg * 1.7, -12.5, 2.3), (sg * 1.7, -18.9, 2.3), 0.75, 0.85, 8, [WHITE2], cap0=WHITE2, cap1=DARK2)
    for (x, z, r) in ((0.0, 1.05, 1.15), (1.35, -0.75, 1.0), (-1.35, -0.75, 1.0)):
        tube(mb, (x, -18.4, z), (x, -20.0, z), 0.55, r, 12, [DARK, GREY2], cap1=BLACK)
    # docking adaptor on the nose
    tube(mb, (0, 19.6, -0.4), (0, 20.0, -0.4), 0.7, 0.7, 10, [DARK2], cap1=DARK2)
    a = math.radians(135)
    dist = 31.0 + 20.0
    ob = mb.build("DECO_SumoStationShuttle", loc=(dist * math.cos(a), dist * math.sin(a), -4.4), parent=root)
    ob.rotation_euler = (0, 0, a + math.pi / 2)     # local +Y (nose) points back at the station
    return ob.name

def build_earth(root):
    nz = Noise(7)
    mb = MB()
    R = EARTH_R
    for tri in icosphere(4, R):
        c = [sum(p[i] for p in tri) / 3 for i in range(3)]
        lc = math.sqrt(sum(v * v for v in c))
        d = [v / lc for v in c]
        lat = abs(d[0])                       # poles on +-X (the axis it turns about in Unity)
        h = nz.fbm((d[0] * 2.2 + 3.1, d[1] * 2.2, d[2] * 2.2), 4)
        m = nz.fbm((d[0] * 5 + 11, d[1] * 5, d[2] * 5), 2)
        if lat > 0.9 or (lat > 0.8 and h > 0.45):
            col = "f0ece0" if m > 0.5 else "bfeafa"
        elif h > 0.56:
            if h > 0.68:
                col = "8d8478" if m > 0.55 else "7d746a"
            elif lat < 0.35 and m > 0.55:
                col = "e6d3a8" if m > 0.62 else "b5a784"
            else:
                col = "4e7343" if m > 0.5 else ("6ead4d" if lat < 0.5 else "3f7a3a")
        elif h > 0.52:
            col = "58a6b8"
        elif h > 0.42:
            col = "3380bf"
        else:
            col = "1f47b8"
        mb.face(tri, col, away=(0, 0, 0))
    earth = mb.build("DECO_SumoStationEarth", loc=(0, 0, EARTH_Z), parent=root).name
    # clouds: a shell of separate patches 2.5 m above the ground (turns a little faster in Unity)
    mb = MB()
    nc = Noise(23)
    for tri in icosphere(3, R + 2.5):
        c = [sum(p[i] for p in tri) / 3 for i in range(3)]
        lc = math.sqrt(sum(v * v for v in c))
        d = [v / lc for v in c]
        if nc.fbm((d[0] * 3 + 5, d[1] * 3, d[2] * 3), 3) > 0.56:
            mb.face(tri, "f2f2ed", away=(0, 0, 0))
    clouds = mb.build("DECO_SumoStationEarthClouds", loc=(0, 0, EARTH_Z), parent=root).name
    return [earth, clouds]

def build_sky(root):
    rnd = random.Random(5)
    mb = MB()
    R = 760.0
    cols = ["ffe9a8", "f2f2ed", "a8d0ff", "ffe27a", "f2f2ed", "f2f2ed"]
    placed = 0
    # Keep the far sky quiet so the ring and moving solar arrays stay dominant.
    while placed < 420:
        z = rnd.uniform(-1, 1)
        t = rnd.uniform(0, 2 * math.pi)
        s = math.sqrt(1 - z * z)
        d = Vector((s * math.cos(t), s * math.sin(t), z))
        p = d * R
        # hidden behind the Earth anyway: skip the cone it covers
        if d.z < -0.85:
            continue
        sz = rnd.choice((1.0, 1.3, 1.8, 2.5, 3.6))
        u = d.cross(Vector((0, 0, 1)))
        if u.length < 1e-3:
            u = Vector((1, 0, 0))
        u.normalize()
        v = d.cross(u).normalized()
        pts = [tuple(p + u * sz), tuple(p + v * sz), tuple(p - u * sz), tuple(p - v * sz)]
        mb.face(pts, rnd.choice(cols), hint=tuple(-d))
        placed += 1
    stars = mb.build("DECO_SumoStationStars", parent=root).name
    # the Moon, far off to one side
    nz = Noise(31)
    mb = MB()
    for tri in icosphere(2, 34.0):
        c = [sum(p[i] for p in tri) / 3 for i in range(3)]
        lc = math.sqrt(sum(v * v for v in c))
        h = nz.fbm((c[0] / lc * 3, c[1] / lc * 3, c[2] / lc * 3), 3)
        mb.face(tri, "9e9e98" if h > 0.5 else ("7c7f76" if h > 0.4 else "585c54"), away=(0, 0, 0))
    moon = mb.build("DECO_SumoStationMoon", loc=(-430.0, 330.0, 120.0), parent=root).name
    return [stars, moon]

def build_beacon(root, k, loc, red=True):
    """A rotating warning beacon lens: a ring of bright and dark panels (turns in Unity, origin at its base)."""
    mb = MB()
    n = 8
    c1, c2 = (RED, RED2) if red else (ORANGE, "c9661a")
    prof = [(0.34, 0.0), (0.34, 0.32), (0.22, 0.46)]
    rings = [ringz(circle(n, r), z) for r, z in prof]
    for k2 in range(len(rings) - 1):
        r0, r1 = rings[k2], rings[k2 + 1]
        for i in range(n):
            j = (i + 1) % n
            col = c1 if (i // 2) % 2 == 0 else c2
            mid = (r0[i][0] + r0[j][0]) / 2, (r0[i][1] + r0[j][1]) / 2
            mb.face([r0[i], r0[j], r1[j], r1[i]], col, hint=(mid[0], mid[1], 0.2 * k2))
    mb.face(rings[-1], c1, hint=UP)
    return mb.build("DECO_SumoStationBeacon_%d" % k, loc=loc, parent=root).name

# --------------------------------------------------------------------------- the arena
TH, SH = 22.5, [8, 8, 0, 0, 0, 0, -8, -8]
SPAWNS = ring_spawns(RS, TH, 0.3, SH)

def new_meta(nn, tag):
    return dict(nn=nn, name=tag, road=[], solid=[], deco=[], rot=[], brk=[], env=[], island=[], obstacles=[], flush_ok=[])

def build(nn, root, ctx):
    """Fills the ARENA root (at the arena's origin) with the orbital station; returns the arena's meta."""
    meta = new_meta(nn, TAG)
    meta["road"].append(build_floor(root))
    meta["deco"].append(build_marks(root))
    meta["solid"].append(build_rim(root))
    for k, a_deg in enumerate((0.0, 180.0), 1):
        nm = build_bulkhead(root, k, math.radians(a_deg))
        meta["solid"].append(nm)
        meta["obstacles"].append(nm)
        meta["flush_ok"].append(nm)
    meta["rot"].append(build_inner_rotor(root))
    meta["rot"].append(build_outer_rotor(root))
    meta["island"] += [build_hull(root), build_hull_lights(root), build_spindle(root), build_arrays(root)]
    meta["env"] += [build_shuttle(root)] + build_earth(root) + build_sky(root)
    beacons = []
    for k, a_deg in enumerate((0.0, 180.0), 1):
        x, y = polar(BULK_R, math.radians(a_deg))
        beacons.append(build_beacon(root, k, (x, y, BULK_H + 0.12)))
    beacons.append(build_beacon(root, 3, (0.0, 0.0, 17.5)))
    a = math.radians(135)
    beacons.append(build_beacon(root, 4, (26.2 * math.cos(a), 26.2 * math.sin(a), -2.7), red=False))
    meta["deco"] += beacons
    # oxygen canisters: beside each bulkhead on the walkway, one in each sweep lane by them, two more in the inner lane
    for a_deg, r, band in ((15, BULK_R, "266b33"), (-15, BULK_R, "266b33"), (165, BULK_R, "266b33"), (195, BULK_R, "266b33"),
                           (0, 21.5, "2f5e9e"), (180, 21.5, "2f5e9e"), (90, 11.0, "266b33"), (270, 11.0, "266b33")):
        x, y = polar(r, math.radians(a_deg))
        meta["brk"].append(build_canister(root, ctx, (x, y, 0.0), band))
    markers(root, nn, SPAWNS)
    meta.update(spawns=SPAWNS, hill=None, hill_r=None, rmax=RO, top=BULK_H, layout="ring", theta=TH, ring_r=RS, shifts=SH,
                lanes=[RI, LANE_IN, LANE_OUT, RO], sweepers={"inner": [7.6, 13.4, INNER_SPEED], "outer": [19.6, 30.0, OUTER_SPEED]},
                earth=[0, 0, EARTH_Z, EARTH_R])
    return meta

# --------------------------------------------------------------------------- standalone: build, check, export
def _export(path):
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    bpy.ops.object.select_all(action="DESELECT")
    for o in bpy.data.objects:
        o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                             use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='AUTO')

def main():
    L.new_scene()
    ctx = {"brk": {}, "rnd": random.Random(11)}
    root = mk("ARENA_04_donut", (0, 0, 0), display="PLAIN_AXES", size=3.0)
    meta = build(4, root, ctx)
    new_cells = dict(L._P["new"])
    if new_cells:
        raise RuntimeError("colours not in the palette (would add cells): %s" % new_cells)
    blend = os.path.join(BASE, "ArtSource", "Maps", "SumoStation.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend, compress=False)
    per, total = L.stats()
    bad = []
    for o in bpy.data.objects:
        if o.type != "MESH":
            continue
        me = o.data
        if any(p.area < 1e-7 for p in me.polygons):
            bad.append(o.name)
    out = os.path.join(HERE, "out")
    os.makedirs(out, exist_ok=True)
    report = {"tris_total": total, "tris": per, "degenerate": bad, "meta": json.loads(json.dumps(meta))}
    _export(os.path.join(out, "SumoStation.fbx"))
    with open(os.path.join(out, "SumoStation_report.json"), "w") as f:
        json.dump(report, f, indent=1)
    print("STATION TRIS", total, "DEGENERATE", bad)

if __name__ == "__main__":
    main()
