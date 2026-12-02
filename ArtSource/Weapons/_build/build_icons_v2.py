# Combat race power-up ICONS, second generation: all 19 (Rocket ... Mirror, plus the "?" of the mystery box).
#   build + export : blender -b --factory-startup --python build_icons_v2.py
#   dry run        : blender -b --factory-startup --python build_icons_v2.py -- --dry      (stats only, writes nothing)
#   read-back      : blender -b --factory-startup --python build_icons_v2.py -- --check    (re-imports every FBX)
#   contact sheet  : blender -b --factory-startup --python build_icons_v2.py -- --sheet <png>
# Same rules as build_weapons.py / build_icons_new.py: one DECO_<Key> mesh, metres, Z up, scale 1, palette cells only,
# longest side <= 0.8 m, bbox centred on the origin, flat icons in the XZ plane with the same drawing on both faces.
# The family's language:
#   - every hard edge that is seen carries a BEV wide chamfer in the colour's light tint; walls and recesses take its
#     dark shade, so an icon reads lit even under flat light
#   - marks ("!", chevrons, glints, eyes) are plates raised PL_H with a PL_B chamfer, white unless they are a pupil
#   - hardware (collars, straps, grooves, spikes' collars) is METAL / GRAY, rivets are low hex studs
# The palette is full and is NOT touched: every colour below is an existing cell (cell_of raises on an unknown one).
import sys, os, math, json
import bpy, bmesh
from mathutils import Vector, Matrix
BASE = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game"
sys.path.insert(0, BASE + r"\ArtSource\Weapons\_build")
sys.path.insert(0, BASE + r"\ArtSource\Arenas\_build")
import build_weapons as W                      # guarded by __main__: importing builds nothing
import build_icons_new as N                    # the same
from build_weapons import Ax, lathe, _stroke, export_one, METAL, GRAY, WHITE, BLACK, LIGHT, GLASS
import arena_lib as L
from arena_lib import MB

OUT_BLEND = BASE + r"\ArtSource\Weapons\Icons_v2.blend"
OUT_DIR = W.OUT_DIR
INFO_PATH = BASE + r"\ArtSource\Weapons\_build\icons_v2_info.json"

BEV = 0.012                 # the family's chamfer
PL_H, PL_B = 0.012, 0.008   # raised marks: height, edge chamfer

# main colours (Weapons.Color, or its stand-in cell chosen for the first nine new icons)
C_ROCKET, C_HOMING, C_GUN, C_MINE = W.C_ROCKET, W.C_HOMING, W.C_GUN, W.C_MINE
C_OIL, C_SHOCK, C_NITRO, C_SHIELD, C_EMP = W.C_OIL, W.C_SHOCK, W.C_NITRO, W.C_SHIELD, W.C_EMP
C_TELE, C_LEADER, C_HOOK, C_GHOST, C_SMOKE = N.C_TELE, N.C_LEADER, N.C_HOOK, N.C_GHOST, N.C_SMOKE
C_FAKE, C_JUMP, C_THIEF, C_MIRROR = N.C_FAKE, N.C_JUMP, N.C_THIEF, N.C_MIRROR
# light tint (chamfers) and dark shade (walls, recesses): existing cells
ROCKET_L, ROCKET_D = "ff8a1f", "c9661a"
HOMING_L, HOMING_D = "ff73b3", "6e2330"
GUN_L, GUN_D = "ffe27a", "d9ad33"
MINE_L, MINE_D = "e63c32", "a82a22"
OIL_L, OIL_M, OIL_D = "9a7fd6", "7a4fc9", "24204f"
SHOCK_L, SHOCK_D = "a8d0ff", "2e7dff"
NITRO_L, NITRO_M, NITRO_D = "d2fcff", "9ff3ff", "58a6b8"
SHIELD_L, SHIELD_M, SHIELD_D = "a8ffb8", "4cf26a", "2e9e45"
EMP_L, EMP_D = "e0c2ff", "7a4fc9"
TELE_L, TELE_D = "a8ffb8", "5f7a6b"
LEAD_L, LEAD_D, LEAD_DD = "ffe27a", "d9ad33", "a38d3e"
HOOK_L, HOOK_D = "e6e6ea", "9aa1a9"
GHOST_D = "a9c9e8"
SMOKE_L, SMOKE_D = "b6bdc4", "62666c"
FAKE_L, FAKE_D = "f0b8c0", "f2268c"
JUMP_L, JUMP_D = "c8d88a", "5e9b4f"
THIEF_L, THIEF_D = "ff73b3", "f2268c"
GOLD, GOLD_L, GOLD_D, GOLD_DD = "a38d3e", "d9ad33", "8a6a2e", "7d6a2c"
STEEL, RUBY, RUBY_L, SAPPHIRE, VELVET, VELVET_L = "4a4f57", "e61a1a", "e63c32", "4d99ff", "a82a22", "d62828"
CUR = [""]

# ---------------------------------------------------------------- 2D helpers (polygons are (x, z))
def area2(p):
    return sum(p[i][0] * p[(i + 1) % len(p)][1] - p[(i + 1) % len(p)][0] * p[i][1] for i in range(len(p)))

def ccw(p):
    p = L.dedupe(list(p))
    return p if area2(p) > 0 else p[::-1]

def circ(cx, cz, r, n, a0=0.0):
    return [(cx + r * math.cos(a0 + 2 * math.pi * k / n), cz + r * math.sin(a0 + 2 * math.pi * k / n)) for k in range(n)]

def ell(cx, cz, rx, rz, n, a0=0.0):
    return [(cx + rx * math.cos(a0 + 2 * math.pi * k / n), cz + rz * math.sin(a0 + 2 * math.pi * k / n)) for k in range(n)]

def arc(cx, cz, r, a0, a1, n):
    return [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * k / n)), cz + r * math.sin(math.radians(a0 + (a1 - a0) * k / n))) for k in range(n + 1)]

def rectp(x0, x1, z0, z1):
    return [(x0, z0), (x1, z0), (x1, z1), (x0, z1)]

def inset(poly, d, limit=2.2):
    """CCW polygon moved inwards by d (outwards for d < 0), miter joins; a sharp corner's miter is cut at limit * d"""
    if abs(d) < 1e-9:
        return list(poly)
    n, out = len(poly), []
    for i in range(n):
        a, b, c = poly[i - 1], poly[i], poly[(i + 1) % n]
        l1 = math.hypot(b[0] - a[0], b[1] - a[1]); l2 = math.hypot(c[0] - b[0], c[1] - b[1])
        n1 = (-(b[1] - a[1]) / l1, (b[0] - a[0]) / l1); n2 = (-(c[1] - b[1]) / l2, (c[0] - b[0]) / l2)
        s = 1 + n1[0] * n2[0] + n1[1] * n2[1]
        m = n1 if s < 1e-6 else ((n1[0] + n2[0]) / s, (n1[1] + n2[1]) / s)
        l = math.hypot(m[0], m[1])
        if l > limit:
            m = (m[0] * limit / l, m[1] * limit / l)
        out.append((b[0] + m[0] * d, b[1] + m[1] * d))
    return out

def _cross(o, a, b):
    return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])

def is_simple(p):
    n = len(p)
    for i in range(n):
        a, b = p[i], p[(i + 1) % n]
        for j in range(i + 2, n):
            if i == 0 and j == n - 1:
                continue
            c, d = p[j], p[(j + 1) % n]
            if _cross(a, b, c) * _cross(a, b, d) < -1e-14 and _cross(c, d, a) * _cross(c, d, b) < -1e-14:
                return False
    return True

def vstroke(cen, hw):
    """outline of a centre line drawn with a half width per point (flat ends)"""
    n = len(cen)
    if not isinstance(hw, (list, tuple)):
        hw = [hw] * n
    T = []
    for i in range(n - 1):
        dx, dz = cen[i + 1][0] - cen[i][0], cen[i + 1][1] - cen[i][1]
        l = math.hypot(dx, dz)
        T.append((dx / l, dz / l))
    Lf, Rt = [], []
    for i in range(n):
        if i == 0 or i == n - 1:
            t = T[0] if i == 0 else T[-1]
            nx, nz, sc = -t[1], t[0], 1.0
        else:
            a, b = T[i - 1], T[i]
            nx, nz = -a[1] - b[1], a[0] + b[0]
            l = math.hypot(nx, nz)
            nx, nz = nx / l, nz / l
            sc = 1.0 / (nx * -b[1] + nz * b[0])
        Lf.append((cen[i][0] + nx * hw[i] * sc, cen[i][1] + nz * hw[i] * sc))
        Rt.append((cen[i][0] - nx * hw[i] * sc, cen[i][1] - nz * hw[i] * sc))
    return ccw(Lf + Rt[::-1])

# ---------------------------------------------------------------- 3D helpers
class XF:
    """an MB seen through a frame: local (x, y, z) -> o + ex x + ey y + ez z. Every helper below only calls face()."""
    def __init__(s, mb, o=(0, 0, 0), ex=(1, 0, 0), ey=(0, 1, 0), ez=(0, 0, 1)):
        s.mb, s.o, s.ex, s.ey, s.ez = mb, Vector(o), Vector(ex), Vector(ey), Vector(ez)
    def P(s, p):
        return tuple(s.o + s.ex * p[0] + s.ey * p[1] + s.ez * p[2])
    def V(s, v):
        return tuple(s.ex * v[0] + s.ey * v[1] + s.ez * v[2])
    def face(s, pts, color, hint=None, away=None):
        return s.mb.face([s.P(p) for p in pts], color, hint=None if hint is None else s.V(hint), away=None if away is None else s.P(away))
    box = MB.box
    _chamfered_box = MB._chamfered_box

def spin_y(mb, deg):
    """frame turned about Y: the XZ drawing rotated by deg"""
    a = math.radians(deg)
    return XF(mb, (0, 0, 0), (math.cos(a), 0, math.sin(a)), (0, 1, 0), (-math.sin(a), 0, math.cos(a)))

def relief(mb, poly, steps, cap, wall=None, sides=(-1, 1), tag=""):
    """The (x, z) outline as a stepped relief on the front (-Y) and back (+Y). steps = [(inset, y, band colour), ...]:
    ring k is the outline moved in by inset_k at depth y_k from the mid plane; the band between ring k-1 and ring k takes
    step k's colour (step 0's is unused). cap closes the innermost ring; wall joins the two faces at ring 0."""
    poly = ccw(poly)
    m = len(poly)
    rings = []
    for (d, y, _) in steps:
        r = inset(poly, d)
        if abs(d) > 1e-9 and not is_simple(r):
            raise RuntimeError("relief: inset %.3f self-intersects (%s %s)" % (d, CUR[0], tag))
        rings.append(r)
    E = []
    for i in range(m):
        j = (i + 1) % m
        dx, dz = poly[j][0] - poly[i][0], poly[j][1] - poly[i][1]
        l = math.hypot(dx, dz)
        E.append((dz / l, -dx / l))
    for sy in sides:
        for k in range(1, len(steps)):
            (d0, y0, _), (d1, y1, col) = steps[k - 1], steps[k]
            a, b = rings[k - 1], rings[k]
            for i in range(m):
                j = (i + 1) % m
                ox, oz = E[i]
                mb.face([(a[i][0], sy * y0, a[i][1]), (a[j][0], sy * y0, a[j][1]), (b[j][0], sy * y1, b[j][1]), (b[i][0], sy * y1, b[i][1])],
                        col, hint=(ox * (y1 - y0), sy * (d1 - d0), oz * (y1 - y0)))
        if cap:
            mb.face([(x, sy * steps[-1][1], z) for x, z in rings[-1]], cap, hint=(0, sy, 0))
    if wall and len(sides) == 2:
        y0, a = steps[0][1], rings[0]
        for i in range(m):
            j = (i + 1) % m
            mb.face([(a[i][0], -y0, a[i][1]), (a[j][0], -y0, a[j][1]), (a[j][0], y0, a[j][1]), (a[i][0], y0, a[i][1])], wall, hint=(E[i][0], 0, E[i][1]))

def slab(mb, poly, T, col, light, wall, bev=BEV, tag=""):
    """a plate of half thickness T with chamfered rims on both faces"""
    relief(mb, poly, [(0, T - bev, None), (bev, T, light)], col, wall, tag=tag)

def plate(mb, poly, y, col, edge=None, h=PL_H, b=PL_B, sides=(-1, 1), tag=""):
    """a mark raised h from the faces at depth y (both faces), chamfered edge"""
    relief(mb, poly, [(0, y, None), (b, y + h, edge or col)], col, None, sides=sides, tag=tag)

def sweep(mb, path, cross, cols):
    """a closed (x, z) path carrying a cross-section: cross = CCW polygon of (d outwards from the path, y); cols per cross edge"""
    path = ccw(path)
    assert area2(cross) > 0
    n, m = len(path), len(cross)
    rings = [inset(path, -d) for (d, y) in cross]
    for k in range(m):
        k2 = (k + 1) % m
        (d0, y0), (d1, y1) = cross[k], cross[k2]
        for i in range(n):
            j = (i + 1) % n
            dx, dz = path[j][0] - path[i][0], path[j][1] - path[i][1]
            l = math.hypot(dx, dz)
            ox, oz = dz / l, -dx / l
            a, b = rings[k], rings[k2]
            c = cols[k]
            mb.face([(a[i][0], y0, a[i][1]), (a[j][0], y0, a[j][1]), (b[j][0], y1, b[j][1]), (b[i][0], y1, b[i][1])],
                    c(i) if callable(c) else c, hint=(ox * (y1 - y0), -(d1 - d0), oz * (y1 - y0)))

def ring8(a, b, c=BEV):
    """ring cross-section: radial half width a, half thickness b, four chamfers c. Edge order: inner-front chamfer, front,
    outer-front chamfer, outer wall, outer-back chamfer, back, inner-back chamfer, inner wall"""
    return [(-a, -(b - c)), (-(a - c), -b), (a - c, -b), (a, -(b - c)), (a, b - c), (a - c, b), (-(a - c), b), (-a, b - c)]

def lat(mb, ax, prc, n, rot=0.0, cap_start=None, cap_end=None):
    """lathe with the colour written next to the profile: prc = [(t, r, colour of the segment ENDING here), ...]"""
    cols = [c for _, _, c in prc[1:]]
    def cf(k, i):
        c = cols[k]
        return c(i) if callable(c) else c
    lathe(mb, ax, [(t, r) for t, r, _ in prc], n, cf, rot=rot, cap_start=cap_start, cap_end=cap_end)

def perp(w):
    w = Vector(w).normalized()
    u = Vector((0, 0, 1)) if abs(w.z) < 0.9 else Vector((1, 0, 0))
    return (u - w * u.dot(w)).normalized()

def stud(mb, c, w, r=0.015, h=0.008, col=GRAY, top=None, n=6, sink=0.004):
    """rivet: a low hex frustum standing on a surface point c with normal w"""
    w = Vector(w).normalized()
    ax = Ax(Vector(c) - w * sink, w, perp(w))
    lathe(mb, ax, [(0, r), (h + sink, r * 0.62)], n, col, cap_end=top or col)

def rivets(mb, pts, T, r=0.015, h=0.008, col=GRAY, top=None):
    """studs on both faces of a flat icon"""
    for x, z in pts:
        for sy in (-1, 1):
            stud(mb, (x, sy * T, z), (0, sy, 0), r, h, col, top)

def spike(mb, c, w, r, ln, col=GRAY, collar=METAL, n=6, ch=0.03):
    ax = Ax(c, w, perp(w))
    lat(mb, ax, [(-0.03, r * 1.3, None), (ch * 0.45, r * 1.3, collar), (ch, r, collar), (ln, 0.0, col)], n)

def ball(mb, c, r, col, n=6, lats=4, low=None, w=(0, 0, 1)):
    ax = Ax(c, w, perp(w))
    es = [-math.pi / 2 + math.pi * q / lats for q in range(lats + 1)]
    prc = [(r * math.sin(e), max(0.0, r * math.cos(e)), (low or col) if q == 1 else col) for q, e in enumerate(es)]
    prc[0] = (-r, 0.0, None); prc[-1] = (r, 0.0, col)
    lat(mb, ax, prc, n)

def fin_b(mb, ax, ang, poly, th, col, edge, bev=0.014):
    """fin in the plane holding the axis; poly = (radial, t). Full thickness th in the middle, knife edges"""
    ur = ax.u * math.cos(ang) + ax.v * math.sin(ang)
    f = XF(mb, ax.o, ur, ax.w.cross(ur), ax.w)
    relief(f, poly, [(0, 0.003, None), (bev, th / 2, edge)], col, edge, tag="fin")

def facet_plate(mb, quad, so, si, h, col, edge=None):
    """a small plate standing on a flat quad: its foot is the quad shrunk to so, its top shrunk to si and raised h"""
    P = [Vector(p) for p in quad]
    c = sum(P, Vector()) / 4
    nrm = (P[1] - P[0]).cross(P[3] - P[0])
    if nrm.dot(c) < 0:
        nrm = -nrm
    nrm.normalize()
    A = [c + (p - c) * so - nrm * 0.003 for p in P]
    B = [c + (p - c) * si + nrm * h for p in P]
    for i in range(4):
        j = (i + 1) % 4
        mb.face([tuple(A[i]), tuple(A[j]), tuple(B[j]), tuple(B[i])], edge or col, away=tuple(c - nrm * 0.05))
    mb.face([tuple(p) for p in B], col, hint=tuple(nrm))

def box6(mb, x0, x1, y0, y1, z0, z1, col, skip=()):
    N.box6(mb, x0, x1, y0, y1, z0, z1, col, skip)

# ---------------------------------------------------------------- the first ten
def icon_rocket():
    """upright rocket: bell nozzle, grooved body with a white band, collar, white nose with a coloured tip, 4 knife fins,
    a porthole on two sides, rivets under the collar"""
    mb = MB()
    ax = Ax((0, 0, 0), (0, 0, 1), (1, 0, 0))
    R, n, rot = 0.142, 12, math.pi / 12
    prc = [(-0.400, 0.066, None), (-0.400, 0.094, METAL), (-0.334, 0.060, METAL), (-0.334, 0.112, GRAY), (-0.306, R, GRAY),
           (-0.196, R, C_ROCKET), (-0.190, R - 0.010, METAL), (-0.176, R - 0.010, METAL), (-0.170, R, METAL),
           (-0.040, R, WHITE), (-0.034, R - 0.010, METAL), (-0.020, R - 0.010, METAL), (-0.014, R, METAL),
           (0.128, R, C_ROCKET), (0.136, R + 0.012, LIGHT), (0.162, R + 0.012, GRAY), (0.172, R - 0.004, LIGHT),
           (0.250, 0.118, WHITE), (0.312, 0.086, WHITE), (0.352, 0.054, LIGHT), (0.385, 0.022, C_ROCKET), (0.400, 0.0, ROCKET_L)]
    lat(mb, ax, prc, n, rot=rot, cap_start=BLACK)
    fp = [(0.105, -0.135), (0.255, -0.305), (0.26, -0.40), (0.20, -0.372), (0.105, -0.335)]
    for k in range(4):
        fin_b(mb, ax, math.pi / 2 * k, fp, 0.04, C_ROCKET, ROCKET_L)
    ri = R * math.cos(math.pi / 12)
    for deg in (30, 60, 120, 150, 210, 240, 300, 330):
        a = math.radians(deg)
        stud(mb, (ri * math.cos(a), ri * math.sin(a), 0.085), (math.cos(a), math.sin(a), 0), 0.014, 0.008, GRAY, LIGHT)
    for s in (-1, 1):
        pax = Ax((0, s * (ri - 0.014), 0.05), (0, s, 0), (1, 0, 0))
        lat(mb, pax, [(0, 0.056, None), (0.026, 0.048, GRAY), (0.026, 0.036, LIGHT), (0.017, 0.033, METAL)], 8, rot=math.pi / 8, cap_end=GLASS)
    return mb

def icon_homing():
    """lock-on reticle (chamfered ring, four wedge ticks) with a seeker rocket flying through it on the diagonal"""
    mb = MB()
    sweep(mb, circ(0, 0, 0.355, 24), ring8(0.04, 0.05), [HOMING_L, C_HOMING, HOMING_L, C_HOMING, HOMING_L, C_HOMING, HOMING_L, WHITE])
    tick = [(-0.03, 0.335), (-0.011, 0.20), (0.011, 0.20), (0.03, 0.335)]
    for k in range(4):
        relief(spin_y(mb, 90 * k), tick, [(0, 0.026, None), (0.008, 0.034, GRAY)], METAL, METAL, tag="tick")
    ax = Ax((0, 0, 0), (1, 0, 1), (0, 1, 0))
    R = 0.072
    prc = [(-0.290, 0.040, None), (-0.290, 0.052, METAL), (-0.255, 0.040, METAL), (-0.255, 0.060, GRAY), (-0.235, R, GRAY),
           (-0.020, R, C_HOMING), (-0.014, R + 0.007, LIGHT), (0.030, R + 0.007, WHITE), (0.036, R, LIGHT), (0.110, R, C_HOMING),
           (0.110, R + 0.010, METAL), (0.140, R + 0.010, METAL), (0.140, R - 0.004, METAL),
           (0.185, 0.062, GLASS), (0.235, 0.042, GLASS), (0.270, 0.020, NITRO_L), (0.290, 0.0, WHITE)]
    lat(mb, ax, prc, 8, rot=math.pi / 8, cap_start=BLACK)
    for k in range(4):
        fin_b(mb, ax, math.pi / 2 * k, [(0.05, 0.085), (0.135, 0.045), (0.135, 0.0), (0.05, -0.035)], 0.03, WHITE, LIGHT, bev=0.01)
        fin_b(mb, ax, math.pi / 4 + math.pi / 2 * k, [(0.05, -0.13), (0.14, -0.225), (0.14, -0.285), (0.05, -0.26)], 0.03, C_HOMING, HOMING_L, bev=0.01)
    return mb

def icon_gun():
    """rotary gun, muzzle towards -Y: banded housing, six bored barrels through a clamp, ammo box, grip on a foot"""
    mb = MB()
    ax = Ax((0, 0, 0), (0, -1, 0), (1, 0, 0))     # t grows towards the muzzle, v = +Z
    n, rot, Rh = 12, math.pi / 12, 0.2
    prc = [(-0.385, 0.10, None), (-0.372, 0.165, GUN_D), (-0.335, Rh, GUN_L), (-0.215, Rh, C_GUN), (-0.209, Rh - 0.012, METAL),
           (-0.181, Rh - 0.012, METAL), (-0.175, Rh, METAL), (-0.03, Rh, C_GUN), (-0.03, Rh + 0.016, GUN_D), (-0.018, Rh + 0.028, GUN_L),
           (0.03, Rh + 0.028, C_GUN), (0.042, Rh + 0.016, GUN_L)]
    lat(mb, ax, prc, n, rot=rot, cap_start=GUN_D, cap_end=METAL)
    lat(mb, ax, [(-0.40, 0.045, None), (-0.38, 0.062, METAL)], 6, cap_start=GRAY)
    for k in range(6):
        a = math.radians(30 + 60 * k)
        b = Ax(ax.p(0.0, 0.118 * math.cos(a), 0.118 * math.sin(a)), ax.w, ax.u)
        lat(mb, b, [(0.03, 0.042, None), (0.384, 0.042, GRAY), (0.40, 0.034, LIGHT), (0.40, 0.02, METAL), (0.36, 0.02, BLACK)], 6, cap_end=BLACK)
    lat(mb, ax, [(0.03, 0.03, None), (0.375, 0.03, METAL)], 6, cap_end=GRAY)
    lat(mb, ax, [(0.285, 0.158, None), (0.293, 0.172, GUN_L), (0.322, 0.172, C_GUN), (0.33, 0.158, GUN_L)], n, rot=rot, cap_start=GUN_D, cap_end=C_GUN)
    mb.box(-0.10, 0.10, 0.12, 0.34, 0.13, 0.30, METAL, bevel=BEV)
    box6(mb, -0.07, 0.07, 0.15, 0.31, 0.30, 0.31, C_GUN, skip=("z0",))
    mb.box(-0.05, 0.05, 0.10, 0.22, -0.345, -0.15, METAL, bevel=BEV)
    mb.box(-0.11, 0.11, 0.04, 0.28, -0.37, -0.335, GRAY, bevel=0.01)
    ri = Rh * math.cos(math.pi / 12)
    for s in (-1, 1):
        for t in (-0.285, -0.10):
            stud(mb, ax.p(t, s * ri, 0.0), (s, 0, 0), 0.016, 0.008, GRAY, LIGHT)
    return mb

def icon_mine():
    """contact mine: banded disc on a dark foot, grooved top, plunger with a white button, eight collared prongs, rivets"""
    mb = MB()
    ax = Ax((0, 0, 0), (0, 0, 1), (1, 0, 0))
    n, rot = 16, math.pi / 16
    band = lambda i: C_MINE if (i // 2) % 2 == 0 else MINE_D
    prc = [(-0.10, 0.255, None), (-0.088, 0.292, METAL), (-0.062, 0.292, METAL), (-0.062, 0.332, MINE_D), (-0.046, 0.348, MINE_D),
           (0.0, 0.348, band), (0.014, 0.334, MINE_L), (0.040, 0.215, C_MINE), (0.032, 0.209, METAL), (0.032, 0.189, METAL),
           (0.040, 0.183, METAL), (0.052, 0.13, C_MINE), (0.052, 0.105, METAL), (0.080, 0.105, METAL), (0.088, 0.095, GRAY),
           (0.088, 0.07, METAL), (0.110, 0.06, WHITE), (0.122, 0.035, WHITE), (0.126, 0.0, LIGHT)]
    lat(mb, ax, prc, n, rot=rot, cap_start=METAL)
    tl = math.radians(25)
    for k in range(8):
        a = math.radians(45 * k)
        spike(mb, (0.285 * math.cos(a), 0.285 * math.sin(a), 0.012), (math.sin(tl) * math.cos(a), math.sin(tl) * math.sin(a), math.cos(tl)), 0.042, 0.27)
        a = math.radians(22.5 + 45 * k)
        stud(mb, (0.30 * math.cos(a), 0.30 * math.sin(a), 0.021), (0, 0, 1), 0.015, 0.008, GRAY, LIGHT)
    return mb

def icon_oil():
    """a fat drop with a two-tone shine and a glint on two sides, falling into a rippled puddle with three splashes"""
    mb = MB()
    ax = Ax((0, 0, 0), (0, 0, 1), (1, 0, 0))
    n = 14
    raw = [(-0.33, 0.0), (-0.316, 0.085), (-0.282, 0.165), (-0.225, 0.228), (-0.145, 0.262), (-0.06, 0.258), (0.02, 0.222), (0.10, 0.168),
           (0.18, 0.114), (0.265, 0.062), (0.345, 0.022), (0.40, 0.0)]
    def col(k, i):
        if k <= 1:
            return OIL_D
        if i in (3, 10) and 4 <= k <= 6:
            return OIL_L
        if i in (2, 9) and 3 <= k <= 7:
            return OIL_M
        return C_OIL
    lathe(mb, ax, raw, n, col)
    for i in (3, 10):
        a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        (t0, r0), (t1, r1) = raw[7], raw[8]
        facet_plate(mb, [ax.rp(t0, r0, a0), ax.rp(t0, r0, a1), ax.rp(t1, r1, a1), ax.rp(t1, r1, a0)], 0.7, 0.45, 0.008, WHITE, LIGHT)
    prc = [(-0.40, 0.335, None), (-0.388, 0.36, BLACK), (-0.374, 0.352, OIL_D), (-0.366, 0.30, C_OIL), (-0.376, 0.275, OIL_M),
           (-0.376, 0.17, C_OIL), (-0.368, 0.15, OIL_M), (-0.376, 0.13, C_OIL), (-0.376, 0.0, C_OIL)]
    lat(mb, ax, prc, n, rot=0.2, cap_start=BLACK)
    for (x, y, z) in ((0.27, 0.10, -0.27), (-0.25, -0.15, -0.30), (-0.05, 0.29, -0.285)):
        lat(mb, Ax((x, y, z), (0, 0, 1), (1, 0, 0)), [(-0.035, 0.0, None), (-0.012, 0.024, OIL_D), (0.042, 0.0, C_OIL)], 5, rot=x * 9)
    return mb

def icon_shock():
    """three chamfered rings swelling towards a faceted core: a lens seen from the side, a target from the front"""
    mb = MB()
    for (R, a, b, n) in ((0.17, 0.035, 0.07, 18), (0.268, 0.032, 0.05, 22), (0.364, 0.03, 0.032, 26)):
        sweep(mb, circ(0, 0, R, n), ring8(a, b), [SHOCK_L, C_SHOCK, SHOCK_L, C_SHOCK, SHOCK_L, C_SHOCK, SHOCK_L, SHOCK_D])
    ax = Ax((0, 0, 0), (0, 1, 0), (1, 0, 0))
    lat(mb, ax, [(-0.10, 0.0, None), (-0.055, 0.055, WHITE), (-0.02, 0.082, SHOCK_L), (0.02, 0.082, C_SHOCK), (0.055, 0.055, SHOCK_L), (0.10, 0.0, WHITE)], 8)
    return mb

def icon_nitro():
    """gas bottle: two straps, a white label with boost chevrons on two sides, valve with a T handle, a twisting flame"""
    mb = MB()
    ax = Ax((0, 0, 0), (0, 0, 1), (1, 0, 0))
    n, rot = 12, math.pi / 12
    prc = [(-0.400, 0.095, None), (-0.386, 0.135, NITRO_D), (-0.360, 0.158, NITRO_D), (-0.336, 0.166, C_NITRO), (-0.250, 0.166, C_NITRO),
           (-0.250, 0.176, METAL), (-0.218, 0.176, METAL), (-0.218, 0.166, METAL), (-0.196, 0.166, C_NITRO), (-0.190, 0.174, LIGHT),
           (-0.040, 0.174, WHITE), (-0.034, 0.166, LIGHT), (-0.012, 0.166, C_NITRO), (-0.012, 0.176, METAL), (0.020, 0.176, METAL),
           (0.020, 0.166, METAL), (0.040, 0.166, C_NITRO), (0.072, 0.150, NITRO_M), (0.104, 0.118, C_NITRO), (0.126, 0.072, C_NITRO),
           (0.126, 0.052, METAL), (0.160, 0.052, METAL), (0.160, 0.076, GRAY), (0.168, 0.084, LIGHT), (0.196, 0.084, GRAY), (0.204, 0.076, LIGHT)]
    lat(mb, ax, prc, n, rot=rot, cap_start=NITRO_D, cap_end=METAL)
    # flame: an eight-point star section that twists as it rises
    lv = [(0.198, 0.045), (0.235, 0.10), (0.275, 0.112), (0.318, 0.082), (0.36, 0.045)]
    fc = [WHITE, NITRO_L, NITRO_M, C_NITRO]
    rings = []
    for q, (z, r) in enumerate(lv):
        rings.append([(r * (1.0 if i % 2 == 0 else 0.68) * math.cos(0.19 * q + math.pi * i / 4), r * (1.0 if i % 2 == 0 else 0.68) * math.sin(0.19 * q + math.pi * i / 4), z) for i in range(8)])
    for q in range(len(rings) - 1):
        for i in range(8):
            j = (i + 1) % 8
            mb.face([rings[q][i], rings[q][j], rings[q + 1][j], rings[q + 1][i]], fc[q], away=(0, 0, (lv[q][0] + lv[q + 1][0]) / 2))
    for i in range(8):
        mb.face([rings[-1][i], rings[-1][(i + 1) % 8], (0, 0, 0.40)], C_NITRO, away=(0, 0, 0.36))
    mb.box(-0.13, 0.13, -0.016, 0.016, 0.170, 0.194, METAL, bevel=0.006)
    for s in (-1, 1):
        ball(mb, (s * 0.132, 0, 0.182), 0.027, GRAY, n=6, lats=3, w=(1, 0, 0))
    ri = 0.174 * math.cos(math.pi / 12)
    chev = [(-0.044, -0.031), (0.0, 0.005), (0.044, -0.031), (0.044, -0.005), (0.0, 0.031), (-0.044, -0.005)]
    for zc in (-0.150, -0.080):
        plate(mb, [(x, z + zc) for x, z in chev], ri - 0.003, C_NITRO, NITRO_D, h=0.013, b=0.006, tag="chev")
    ri = 0.176 * math.cos(math.pi / 12)
    for s in (-1, 1):
        for z in (-0.234, 0.004):
            stud(mb, (s * ri, 0, z), (s, 0, 0), 0.013, 0.007, GRAY, LIGHT)
    return mb

def icon_shield():
    """heater shield: chamfered rim with rivets, sunk field, white inner shield carrying a faceted boss"""
    mb = MB()
    T = 0.07
    poly = [(0, -0.40), (0.13, -0.315), (0.24, -0.195), (0.315, -0.055), (0.352, 0.10), (0.36, 0.25), (0.355, 0.39), (0.18, 0.345), (0, 0.335),
            (-0.18, 0.345), (-0.355, 0.39), (-0.36, 0.25), (-0.352, 0.10), (-0.315, -0.055), (-0.24, -0.195), (-0.13, -0.315)]
    relief(mb, poly, [(0, T - BEV, None), (BEV, T, SHIELD_L), (0.058, T, C_SHIELD), (0.064, T - 0.014, SHIELD_D)], SHIELD_M, C_SHIELD)
    emb = [(x * 0.5, z * 0.5 - 0.005) for x, z in poly]
    relief(mb, emb, [(0, T - 0.014, None), (0.012, T + 0.010, LIGHT)], WHITE, None, tag="emblem")
    relief(mb, [(0, -0.10), (0.065, -0.005), (0, 0.09), (-0.065, -0.005)], [(0, T + 0.010, None), (0.022, T + 0.030, SHIELD_D)], C_SHIELD, None, tag="boss")
    rivets(mb, [(0.317, 0.345), (-0.317, 0.345), (0.318, 0.10), (-0.318, 0.10), (0.158, -0.231), (-0.158, -0.231), (0, -0.345)], T, col=SHIELD_D, top=SHIELD_L)
    return mb

def icon_emp():
    """microchip (rimmed, sunk field, corner studs, sixteen chamfered pins) struck through by a white bolt"""
    mb = MB()
    T = 0.06
    chip = [(-0.19, -0.25), (0.19, -0.25), (0.25, -0.19), (0.25, 0.19), (0.19, 0.25), (-0.19, 0.25), (-0.25, 0.19), (-0.25, -0.19)]
    relief(mb, chip, [(0, T - BEV, None), (BEV, T, EMP_L), (0.045, T, C_EMP), (0.051, T - 0.010, OIL_D)], EMP_D, C_EMP)
    pin = rectp(0.235, 0.34, -0.024, 0.024)
    for p in (-0.165, -0.055, 0.055, 0.165):
        for k in range(4):
            relief(spin_y(mb, 90 * k), [(x, z + p) for x, z in pin], [(0, 0.016, None), (0.006, 0.022, LIGHT)], GRAY, GRAY, tag="pin")
    bolt = [(0.05, 0.38), (-0.17, -0.04), (-0.03, -0.04), (-0.12, -0.38), (0.20, 0.07), (0.07, 0.07), (0.17, 0.38)]
    relief(mb, bolt, [(0, 0.075, None), (0.010, 0.085, EMP_L)], WHITE, EMP_L, tag="bolt")
    rivets(mb, [(0.2, 0.2), (-0.2, 0.2), (0.2, -0.2), (-0.2, -0.2)], T, r=0.012, h=0.007, col=GRAY, top=LIGHT)
    return mb

def icon_mystery():
    """the '?': chamfered stroke with an embossed inner stroke, the dot a stepped round stud"""
    mb = MB()
    s = 0.843
    cen = [(0.20 * s * math.cos(math.radians(a)), (0.17 + 0.20 * math.sin(math.radians(a))) * s) for a in range(195, -46, -12)]
    cen += [(0.0, -0.045 * s), (0.0, -0.14 * s)]
    HW, T, C = 0.076, 0.085, 0.016
    relief(mb, _stroke(cen, HW), [(0, T - C, None), (C, T, LIGHT)], WHITE, WHITE, tag="stroke")
    relief(mb, _stroke(cen[1:-1] + [(0.0, -0.13 * s)], HW - 0.042), [(0, T, None), (0.008, T + 0.012, LIGHT)], WHITE, None, tag="inlay")
    r, zd = 0.076, -0.375 * s
    ax = Ax((0, 0, zd), (0, 1, 0), (1, 0, 0))
    lat(mb, ax, [(-T - 0.012, 0.030, None), (-T, 0.042, LIGHT), (-T, r - C, WHITE), (-T + C, r, LIGHT), (T - C, r, WHITE), (T, r - C, LIGHT),
                 (T, 0.042, WHITE), (T + 0.012, 0.030, LIGHT)], 12, cap_start=WHITE, cap_end=WHITE)
    return mb

# ---------------------------------------------------------------- the later nine
def icon_teleport():
    """two arrows passing each other, each trailing three fading dashes: here and there trade places"""
    mb = MB()
    T = 0.07
    arrow = [(-0.12, -0.062), (0.15, -0.062), (0.12, -0.165), (0.39, 0.0), (0.12, 0.165), (0.15, 0.062), (-0.12, 0.062)]
    for zc, d in ((0.19, 1), (-0.19, -1)):
        f = lambda q: [(x * d, zc + z * d) for x, z in q]      # the second arrow is the first turned half a turn
        slab(mb, f(arrow), T, C_TELE, TELE_L, TELE_D, tag="arrow")
        plate(mb, f([(0.175, -0.08), (0.315, 0.0), (0.175, 0.08)]), T, WHITE, LIGHT, tag="head")
        plate(mb, f(rectp(-0.09, 0.13, -0.018, 0.018)), T, TELE_L, TELE_L, h=0.008, b=0.005, tag="stripe")
        for (x0, x1) in ((-0.225, -0.155), (-0.315, -0.26), (-0.39, -0.35)):
            slab(mb, f(rectp(x0, x1, -0.062, 0.062)), T, C_TELE, TELE_L, TELE_D, tag="dash")
    return mb

def icon_leader():
    """crown: stepped base ring with a bead, five flaring points with pearls, rubies in bezels under the points,
    sapphire studs between them, a velvet cap inside"""
    mb = MB()
    ax = Ax((0, 0, 0), (0, 0, 1), (1, 0, 0))
    n, R, th, zb, rot = 20, 0.285, 0.04, -0.09, math.pi / 2
    prc = [(-0.31, R - th, None), (-0.31, R + 0.008, LEAD_DD), (-0.296, R + 0.022, LEAD_D), (-0.262, R + 0.022, C_LEADER), (-0.248, R, LEAD_L),
           (-0.125, R, C_LEADER), (-0.117, R + 0.012, LEAD_D), (-0.098, R + 0.012, C_LEADER), (zb, R, LEAD_L)]
    lat(mb, ax, prc, n, rot=rot)
    lathe(mb, ax, [(zb, R - th), (-0.31, R - th)], n, LEAD_DD, rot=rot)
    top = [0.27, 0.105, 0.03, 0.105]
    ro = [R + 0.055 * (z - zb) / (0.27 - zb) for z in top]
    def P(i, r, z):
        a = rot + 2 * math.pi * i / n
        return (r * math.cos(a), r * math.sin(a), z)
    for i in range(n):
        j = (i + 1) % n
        am = rot + 2 * math.pi * (i + 0.5) / n
        out = (math.cos(am), math.sin(am), 0)
        zi, zj, ri, rj = top[i % 4], top[j % 4], ro[i % 4], ro[j % 4]
        mb.face([P(i, R, zb), P(j, R, zb), P(j, rj, zj), P(i, ri, zi)], C_LEADER, hint=out)
        mb.face([P(i, R - th, zb), P(j, R - th, zb), P(j, rj - th, zj), P(i, ri - th, zi)], LEAD_DD, hint=(-out[0], -out[1], 0))
        mb.face([P(i, ri, zi), P(j, rj, zj), P(j, rj - th, zj), P(i, ri - th, zi)], LEAD_L, hint=(0, 0, 1))
    for k in range(5):
        a = rot + 2 * math.pi * k / 5
        rad = (math.cos(a), math.sin(a), 0)
        ball(mb, ((ro[0] - th / 2) * rad[0], (ro[0] - th / 2) * rad[1], top[0] + 0.03), 0.042, WHITE, n=6, lats=4, low=LIGHT)
        g = Ax(((R - 0.008) * rad[0], (R - 0.008) * rad[1], -0.186), rad, (0, 0, 1))
        lat(mb, g, [(0, 0.052, None), (0.018, 0.046, LEAD_DD), (0.018, 0.036, LEAD_D), (0.032, 0.022, RUBY), (0.038, 0.0, RUBY_L)], 6)
        a = rot + 2 * math.pi * (k + 0.5) / 5
        stud(mb, ((R - 0.002) * math.cos(a), (R - 0.002) * math.sin(a), -0.186), (math.cos(a), math.sin(a), 0), 0.024, 0.014, LEAD_DD, SAPPHIRE)
    lat(mb, ax, [(-0.14, R - th + 0.012, None), (-0.03, 0.20, VELVET), (0.02, 0.10, VELVET_L), (0.035, 0.0, VELVET_L)], 10, rot=rot)
    return mb

def icon_hook():
    """grappling hook: eye ring with a chain link through it, collar, taped shank, a bend that swells and tapers, barbed head"""
    mb = MB()
    T, sx = 0.055, -0.10
    cx, cz, r = 0.05, -0.14, 0.15
    cen, hw = [(sx, 0.16), (sx, 0.0)], [0.042, 0.042]
    for a in range(180, 361, 18):
        f = (a - 180) / 180.0
        cen.append((cx + r * math.cos(math.radians(a)), cz + r * math.sin(math.radians(a))))
        hw.append(0.046 + 0.008 * math.sin(f * math.pi) - 0.002 * f)
    cen += [(0.20, -0.085), (0.20, -0.035)]; hw += [0.036, 0.03]
    slab(mb, vstroke(cen, hw), T, C_HOOK, WHITE, HOOK_D, tag="hook")
    head = [(0.20, 0.075), (0.112, -0.06), (0.170, -0.03), (0.230, -0.03), (0.288, -0.06)]
    slab(mb, head, T + 0.004, C_HOOK, WHITE, HOOK_D, tag="head")
    sweep(mb, circ(sx, 0.245, 0.058, 14), ring8(0.026, 0.034, 0.010), [WHITE, C_HOOK, WHITE, C_HOOK, WHITE, C_HOOK, WHITE, HOOK_D])
    mb.box(sx - 0.058, sx + 0.058, -0.062, 0.062, 0.14, 0.185, METAL, bevel=0.008)
    for z in (0.085, 0.045, 0.005):
        box6(mb, sx - 0.05, sx + 0.05, -T - 0.007, T + 0.007, z, z + 0.023, STEEL)
    lk = Ax((sx, 0, 0.335), (1, 0, 0), (0, 1, 0))
    lathe(mb, lk, [(0, 0.036), (-0.02, 0.056), (0, 0.076), (0.02, 0.056), (0, 0.036)], 10, [METAL, GRAY, LIGHT, GRAY])
    return mb

def icon_ghost():
    """sheet ghost: round head, stubby arms, four scallops, cloth folds, eyes with a glint and a small mouth on both faces"""
    mb = MB()
    T = 0.085
    poly = arc(0, 0.10, 0.28, 0, 180, 15)
    larm = [(-0.28, 0.02), (-0.345, 0.0), (-0.39, -0.045), (-0.375, -0.10), (-0.33, -0.125), (-0.28, -0.12), (-0.28, -0.29)]
    poly += larm
    for k in range(4):
        x0 = -0.28 + 0.14 * k
        poly += [(x0 + 0.022, -0.345), (x0 + 0.07, -0.372), (x0 + 0.118, -0.345)]
        if k < 3:
            poly.append((x0 + 0.14, -0.285))
    poly += [(-x, z) for x, z in reversed(larm)]
    slab(mb, poly, T, C_GHOST, WHITE, GHOST_D, tag="ghost")
    for ex in (-0.105, 0.105):
        plate(mb, ell(ex, 0.13, 0.05, 0.075, 10), T, BLACK, METAL, tag="eye")
        plate(mb, circ(ex + 0.016, 0.165, 0.017, 6), T + PL_H, WHITE, WHITE, h=0.006, b=0.005, tag="glint")
    plate(mb, ell(0.0, -0.03, 0.045, 0.036, 8, math.pi / 8), T, BLACK, METAL, tag="mouth")
    for xc in (-0.14, 0.0, 0.14):
        plate(mb, [(xc - 0.02, -0.262), (xc + 0.02, -0.262), (xc, -0.12)], T, GHOST_D, GHOST_D, h=0.007, b=0.005, tag="fold")
    return mb

def _puff(mb, c, r, sub, zb, seed, others):
    bm = bmesh.new()
    m = Matrix.Translation(c) @ Matrix.Rotation(seed * 1.3, 4, 'Z') @ Matrix.Rotation(seed * 0.7, 4, 'X')
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=r, matrix=m)
    cap = None
    if zb is not None and c[2] - r < zb:
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, zb), plane_no=(0, 0, 1), clear_inner=True)
        cut = [v for v in bm.verts if abs(v.co.z - zb) < 1e-5]
        cut.sort(key=lambda v: math.atan2(v.co.y - c[1], v.co.x - c[0]))
        cap = [tuple(v.co) for v in cut]
    bm.normal_update()
    for f in bm.faces:
        P = [tuple(v.co) for v in f.verts]
        if any(all((Vector(p) - Vector(oc)).length < orr - 0.004 for p in P) for oc, orr in others):
            continue
        nz = (sum((Vector(p) for p in P), Vector()) / len(P) - Vector(c)).normalized().z
        mb.face(P, SMOKE_L if nz > 0.45 else (SMOKE_D if nz < -0.35 else C_SMOKE), away=c)
    if cap and len(cap) >= 3:
        mb.face(cap, SMOKE_D, hint=(0, 0, -1))
    bm.free()

def icon_smoke():
    """billowing cloud of faceted puffs on a flat underside, lit from above, two wisps drifting off"""
    mb = MB()
    puffs = [((0.0, 0.0, 0.04), 0.245, 2), ((-0.21, 0.03, -0.045), 0.175, 2), ((0.20, -0.03, -0.035), 0.185, 2), ((-0.07, -0.03, 0.19), 0.155, 2),
             ((0.02, 0.165, -0.05), 0.155, 2), ((0.03, -0.17, -0.06), 0.145, 2), ((0.325, 0.05, 0.17), 0.058, 1), ((-0.30, -0.08, 0.215), 0.046, 1)]
    for k, (c, r, sub) in enumerate(puffs):
        others = [(oc, orr) for q, (oc, orr, _) in enumerate(puffs) if q != k]
        _puff(mb, c, r, sub, -0.20 - 0.004 * k if sub == 2 else None, 1.0 + k, others)
    return mb

def icon_fakebox():
    """a small '?' box gone wrong: pillowed panels in a dark cage, a white '!' on five faces, a prong out of every corner"""
    mb = MB()
    S, e, h = 0.21, 0.02, 0.04
    panel = rectp(-(S - e), S - e, -(S - e), S - e)
    bar = [(-0.024, -0.035), (0.024, -0.035), (0.042, 0.125), (-0.042, 0.125)]
    dot = circ(0.0, -0.098, 0.034, 6)
    for d in ((0, -1, 0), (0, 1, 0), (1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1)):
        if d[2] == 0:
            f = XF(mb, (d[0] * S, d[1] * S, 0), (-d[1], d[0], 0), (-d[0], -d[1], 0), (0, 0, 1))
        else:
            f = XF(mb, (0, 0, d[2] * S), (1, 0, 0), (0, 0, -d[2]), (0, d[2], 0))
        relief(f, panel, [(0, 0.0, None), (0.03, 0.012, FAKE_L)], C_FAKE, None, sides=(-1,), tag="panel")
        if d[2] >= 0:
            plate(f, bar, 0.012, WHITE, LIGHT, h=0.014, sides=(-1,), tag="bang")
            plate(f, dot, 0.012, WHITE, LIGHT, h=0.014, sides=(-1,), tag="dot")
    for sx in (-1, 1):
        for sy in (-1, 1):
            # the cage bars stop 5 mm short of each other inside the corner blocks: no coplanar faces where three meet
            be = S - e - 0.005
            box6(mb, sx * S - e, sx * S + e, sy * S - e, sy * S + e, -be, be, STEEL, skip=("z0", "z1"))
            box6(mb, -be, be, sy * S - e, sy * S + e, sx * S - e, sx * S + e, STEEL, skip=("x0", "x1"))
            box6(mb, sx * S - e, sx * S + e, -be, be, sy * S - e, sy * S + e, STEEL, skip=("y0", "y1"))
            for sz in (-1, 1):
                c = (sx * S, sy * S, sz * S)
                mb.box(c[0] - h, c[0] + h, c[1] - h, c[1] + h, c[2] - h, c[2] + h, METAL, bevel=0.010)
                q = S + 0.035
                spike(mb, (sx * q, sy * q, sz * q), (sx, sy, sz), 0.034, 0.14)
    return mb

def icon_jump():
    """a launch pad: bolted base, coil spring on a guide rod, top plate, and a fat arrow leaping off it"""
    mb = MB()
    T = 0.07
    arrow = [(-0.085, -0.085), (0.085, -0.085), (0.085, 0.135), (0.25, 0.115), (0.0, 0.40), (-0.25, 0.115), (-0.085, 0.135)]
    slab(mb, arrow, T, C_JUMP, JUMP_L, JUMP_D, tag="arrow")
    plate(mb, [(-0.12, 0.165), (0.12, 0.165), (0.0, 0.305)], T, WHITE, LIGHT, tag="head")
    plate(mb, rectp(-0.018, 0.018, -0.05, 0.115), T, JUMP_L, JUMP_L, h=0.008, b=0.005, tag="stripe")
    mb.box(-0.16, 0.16, -0.12, 0.12, -0.105, -0.07, GRAY, bevel=0.010)
    mb.box(-0.20, 0.20, -0.14, 0.14, -0.40, -0.36, METAL, bevel=BEV)
    for sx in (-1, 1):
        for sy in (-1, 1):
            stud(mb, (sx * 0.165, sy * 0.105, -0.36), (0, 0, 1), 0.016, 0.008, GRAY, LIGHT)
    lathe(mb, Ax((0, 0, 0), (0, 0, 1), (1, 0, 0)), [(-0.365, 0.022), (-0.10, 0.022)], 6, METAL)
    # coil: a diamond wire on a helix
    Rc, w, seg, turns, z0, z1 = 0.10, 0.022, 10, 3, -0.35, -0.115
    cols = [LIGHT, GRAY, METAL, GRAY]
    pts = []
    for k in range(seg * turns + 1):
        a = 2 * math.pi * k / seg
        rad = Vector((math.cos(a), math.sin(a), 0)); up = Vector((0, 0, 1))
        c = rad * Rc + up * (z0 + (z1 - z0) * k / (seg * turns))
        pts.append((c, [c + rad * w, c + up * w, c - rad * w, c - up * w]))
    for k in range(len(pts) - 1):
        (c0, r0), (c1, r1) = pts[k], pts[k + 1]
        for q in range(4):
            q2 = (q + 1) % 4
            mb.face([tuple(r0[q]), tuple(r0[q2]), tuple(r1[q2]), tuple(r1[q])], cols[q], away=tuple((c0 + c1) / 2))
    return mb

def icon_thief():
    """horseshoe magnet with an embossed channel and banded white poles, drawing a spark and two boost shards in"""
    mb = MB()
    T, HW, X, zc = 0.07, 0.085, 0.19, -0.115
    bend = [(X * math.cos(math.radians(a)), zc + X * math.sin(math.radians(a))) for a in range(200, 341, 20)]
    cen = [(-X, 0.20), (-X, zc)] + bend + [(X, zc), (X, 0.20)]
    slab(mb, vstroke(cen, HW), T, C_THIEF, THIEF_L, THIEF_D, tag="magnet")
    plate(mb, vstroke([(-X, 0.165), (-X, zc)] + bend + [(X, zc), (X, 0.165)], 0.022), T, THIEF_L, THIEF_L, h=0.008, b=0.005, tag="channel")
    for s in (-1, 1):
        x0, x1 = sorted((s * (X - HW - 0.004), s * (X + HW + 0.004)))
        relief(mb, rectp(x0, x1, 0.215, 0.40), [(0, T + 0.004 - BEV, None), (BEV, T + 0.004, LIGHT)], WHITE, WHITE, tag="pole")
        relief(mb, rectp(x0 - 0.008, x1 + 0.008, 0.18, 0.225), [(0, T + 0.006, None), (0.006, T + 0.012, GRAY)], METAL, METAL, tag="band")
    star = [((0.088 if k % 2 == 0 else 0.03) * math.cos(math.pi / 2 + math.pi * k / 4), 0.30 + (0.088 if k % 2 == 0 else 0.03) * math.sin(math.pi / 2 + math.pi * k / 4)) for k in range(8)]
    relief(mb, star, [(0, 0.018, None), (0.008, 0.030, NITRO_L)], WHITE, NITRO_L, tag="star")
    for (z, hx, hz) in ((0.125, 0.04, 0.055), (0.005, 0.028, 0.04)):
        relief(mb, [(0, z - hz), (hx, z), (0, z + hz), (-hx, z)], [(0, 0.014, None), (0.008, 0.024, NITRO_L)], C_NITRO, NITRO_D, tag="shard")
    return mb

def icon_mirror():
    """hand mirror: chamfered oval frame with a crest and two leaves, cut glass with two glints on both faces, turned handle"""
    mb = MB()
    cz, RX, RZ, a, b = 0.115, 0.196, 0.228, 0.028, 0.06
    sweep(mb, ell(0, cz, RX, RZ, 24), ring8(a, b), [GOLD_L, GOLD, GOLD_L, GOLD_D, GOLD_L, GOLD, GOLD_L, GOLD_DD])
    relief(mb, ell(0, cz, RX - a + 0.004, RZ - a + 0.004, 24), [(0, 0.028, None), (0.03, 0.040, GLASS)], C_MIRROR, None, tag="glass")
    for (x, z, l, w) in ((-0.035, cz + 0.045, 0.20, 0.04), (0.05, cz - 0.055, 0.11, 0.024)):
        plate(mb, N.rect(x, z, l, w, math.radians(40)), 0.040, WHITE, WHITE, h=0.006, b=0.004, tag="glint")
    ax = Ax((0, 0, 0), (0, 0, 1), (1, 0, 0))
    prc = [(-0.400, 0.0, None), (-0.388, 0.036, GOLD_DD), (-0.362, 0.05, GOLD_D), (-0.338, 0.036, GOLD_L), (-0.330, 0.026, GOLD_D), (-0.30, 0.036, GOLD_D),
           (-0.20, 0.03, GOLD), (-0.17, 0.026, GOLD), (-0.17, 0.044, GOLD_DD), (-0.162, 0.052, GOLD_D), (-0.146, 0.052, GOLD), (-0.138, 0.044, GOLD_L),
           (-0.138, 0.03, GOLD_D), (-0.10, 0.038, GOLD)]
    lat(mb, ax, prc, 8, rot=math.pi / 8)
    relief(mb, [(0, 0.40), (-0.042, 0.362), (0, 0.33), (0.042, 0.362)], [(0, 0.028, None), (0.010, 0.040, GOLD_L)], GOLD, GOLD_D, tag="crest")
    rivets(mb, [(0, 0.364)], 0.040, r=0.013, h=0.008, col=RUBY, top=RUBY_L)
    for s in (-1, 1):
        relief(mb, [(s * 0.03, -0.16), (s * 0.105, -0.105), (s * 0.04, -0.10)], [(0, 0.022, None), (0.006, 0.030, GOLD_L)], GOLD, GOLD_D, tag="leaf")
    return mb

MODELS = [("Icon_Rocket", icon_rocket), ("Icon_Homing", icon_homing), ("Icon_Gun", icon_gun), ("Icon_Mine", icon_mine), ("Icon_Oil", icon_oil),
          ("Icon_Shockwave", icon_shock), ("Icon_Nitro", icon_nitro), ("Icon_Shield", icon_shield), ("Icon_Emp", icon_emp), ("Icon_Mystery", icon_mystery),
          ("Icon_Teleport", icon_teleport), ("Icon_Leader", icon_leader), ("Icon_Hook", icon_hook), ("Icon_Ghost", icon_ghost), ("Icon_Smoke", icon_smoke),
          ("Icon_FakeBox", icon_fakebox), ("Icon_Jump", icon_jump), ("Icon_BoostThief", icon_thief), ("Icon_Mirror", icon_mirror)]
TRIS_BEFORE = {"Icon_Rocket": 226, "Icon_Homing": 430, "Icon_Gun": 220, "Icon_Mine": 148, "Icon_Oil": 240, "Icon_Shockwave": 608, "Icon_Nitro": 354,
               "Icon_Shield": 72, "Icon_Emp": 244, "Icon_Mystery": 472, "Icon_Teleport": 100, "Icon_Leader": 330, "Icon_Hook": 268, "Icon_Ghost": 224,
               "Icon_Smoke": 372, "Icon_FakeBox": 276, "Icon_Jump": 98, "Icon_BoostThief": 192, "Icon_Mirror": 272}

def triangulate(ob):
    """concave caps are cut here (Blender's polyfill), not left to the importer; flat shading keeps coplanar triangles one facet"""
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bmesh.ops.triangulate(bm, faces=bm.faces[:], quad_method='BEAUTY', ngon_method='BEAUTY')
    bm.to_mesh(ob.data)
    bm.free()
    ob.data.update()

def flipped(ob):
    """faces whose side a consistent-normals pass would turn (0 expected for the closed shells; marks may differ)"""
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bm.normal_update()
    before = [f.normal.copy() for f in bm.faces]
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.normal_update()
    k = sum(1 for f, b in zip(bm.faces, before) if f.normal.dot(b) < 0)
    bm.free()
    return k

def build(dry=False):
    keys = [k.strip() for k in os.environ.get("ICON_KEYS", "").split(",") if k.strip()]
    L.new_scene()
    objs, INFO = [], {}
    for idx, (name, fn) in enumerate(MODELS):
        CUR[0] = name
        x = 2.0 * idx
        ob = fn().build("DECO_" + name, loc=(x, 0, 0))
        triangulate(ob)
        k = N.recentre(ob)
        info = N.mesh_info(ob, x)
        info.update(fit_scale=round(k, 4), tris_before=TRIS_BEFORE[name], turned_by_recalc=flipped(ob))
        INFO[name] = info
        objs.append(ob)
        print("[v2] %-16s tris %4d (was %3d)  size %s  fit %.3f  recalc-turned %d" % (name, info["tris"], TRIS_BEFORE[name], info["size_xyz"], k, info["turned_by_recalc"]), flush=True)
    bpy.context.view_layer.update()
    if L._P["new"]:
        raise RuntimeError("the build asked for palette colours that do not exist: %r (nothing written)" % L._P["new"])
    if dry:
        return
    new = L.finish(OUT_BLEND)        # no new cells -> save_palette() returns before it writes: the palette file is not touched
    assert not new
    for ob in objs:
        if not keys or ob.name[5:] in keys:
            export_one(ob)
    json.dump({"palette_new_cells": new, "built": INFO}, open(INFO_PATH + ".build", "w"), indent=1)
    print("[v2] built, palette new cells:", json.dumps(new), flush=True)

# ---------------------------------------------------------------- read-back
def check():
    px = None
    build_info = json.load(open(INFO_PATH + ".build")) if os.path.exists(INFO_PATH + ".build") else {}
    INFO, bad_any = {}, []
    for name, _ in MODELS:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        path = os.path.join(OUT_DIR, name + ".fbx")
        before = set(bpy.data.objects)
        ob = N.import_icon(path)
        meshes = [o for o in bpy.data.objects if o.type == "MESH"]
        info = N.mesh_info(ob)
        bad, ncell = N.uv_check(ob)
        # the colours the UVs land on, read from the palette file as it is now
        if px is None:
            img = bpy.data.images.load(L.PAL_PATH, check_existing=False)
            px = [int(round(v * 255)) for v in img.pixels[:]]
        uv = ob.data.uv_layers.active.data
        cols = set()
        for p in ob.data.polygons:
            u, v = uv[p.loop_indices[0]].uv
            cx, cy = int(u * 16), int(v * 16)
            i = ((cy * 16 + 8) * 256 + cx * 16 + 8) * 4
            cols.add("%02x%02x%02x" % tuple(px[i:i + 3]))
        longest = max(info["size_xyz"])
        ok = (len(meshes) == 1 and ob.name == "DECO_" + name and longest <= 0.8005 and max(abs(c) for c in info["bbox_centre"]) <= 0.0006
              and bad == 0 and 300 <= info["tris"] <= 1500 and len(ob.data.materials) == 1)
        info.update(mesh_objects=len(meshes), object_name=ob.name, uv_faces_outside_one_cell=bad, palette_cells_used=ncell, colours=sorted(cols),
                    fbx_bytes=os.path.getsize(path), longest_edge=longest, tris_before=TRIS_BEFORE[name], ok=ok)
        INFO[name] = info
        if not ok:
            bad_any.append(name)
        print("[v2-check] %-16s %s tris %4d size %s centre %s uv-bad %d cells %d" % (name, "OK " if ok else "BAD", info["tris"], info["size_xyz"], info["bbox_centre"], bad, ncell), flush=True)
    INFO["_palette_new_cells"] = build_info.get("palette_new_cells", {})
    INFO["_failed"] = bad_any
    json.dump(INFO, open(INFO_PATH, "w"), indent=1)
    print("[v2-check] done, failed:", bad_any, flush=True)

def sheet(out):
    """one contact sheet: every icon as the box shows it at two turns (25 and 115 degrees), back faces culled"""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    step, cols = 0.95, 10
    for blk, yaw in enumerate((25, 115)):
        for idx, (name, _) in enumerate(MODELS):
            ob = N.import_icon(os.path.join(OUT_DIR, name + ".fbx"))
            ob.name = "S_%d_%s" % (blk, name)
            ob.rotation_euler = (0, 0, math.radians(yaw))
            ob.location = ((idx % cols) * step, 0, -(blk * 2 + idx // cols) * step)
    sc.render.engine = "BLENDER_WORKBENCH"
    sh = sc.display.shading
    sh.light = "STUDIO"; sh.color_type = "TEXTURE"; sh.show_backface_culling = True; sh.show_shadows = False
    try:
        sh.show_cavity = True; sh.cavity_type = "WORLD"; sh.cavity_ridge_factor = 1.2; sh.cavity_valley_factor = 1.0
    except Exception:
        pass
    w = bpy.data.worlds.new("W"); w.color = (0.78, 0.80, 0.84); sc.world = w
    sc.view_settings.view_transform = "Standard"
    W_, H_ = cols * step, 4 * step
    sc.render.resolution_x, sc.render.resolution_y = 2400, int(2400 * H_ / W_)
    sc.render.image_settings.file_format = "PNG"
    cd = bpy.data.cameras.new("cam"); cd.type = "ORTHO"; cd.ortho_scale = W_
    cam = bpy.data.objects.new("cam", cd); sc.collection.objects.link(cam); sc.camera = cam
    tgt = Vector(((cols - 1) * step / 2, 0, -1.5 * step))
    el = math.radians(14)
    cam.location = tgt + Vector((0, -20 * math.cos(el), 20 * math.sin(el)))
    cam.rotation_euler = (tgt - cam.location).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = out
    bpy.ops.render.render(write_still=True)
    print("[v2-sheet]", out, flush=True)

if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if "--check" in argv:
        check()
    elif "--sheet" in argv:
        sheet(argv[argv.index("--sheet") + 1])
    else:
        build(dry="--dry" in argv)
