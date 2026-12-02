# Combat race projectiles and props, second pass: PickupBox, Rocket, HomingRocket, Mine, OilSlick, ShieldBubble, ShockRing.
#
#   build + export : blender -b --factory-startup --python build_props_v2.py
#   read-back      : blender -b --factory-startup --python build_props_v2.py -- readback <out.json>
#   contact sheet  : blender -b --factory-startup --python build_props_v2.py -- render <out.png>
#
# One DECO_<Key> mesh per model, scale 1, metres, Z up, one material (city_palette.png), one palette cell per face.
# Conventions kept from build_weapons.py (the game's code relies on them):
#   Rocket / HomingRocket : 1.4 m long, nose towards Blender -Y, pivot in the middle of the length, on the axis
#   Mine / OilSlick       : pivot on the ground (z = 0) in the middle; the slick's larger side is 9 m (OilRadius 4.5)
#   ShockRing             : outer diameter exactly 1 m, 0.03 m thick, lying in XY, pivot in the centre (code scales it)
#   ShieldBubble          : 4.6 x 6.0 x 3.0 m, bbox centred on the pivot
#   PickupBox             : 1.4 m cube centred on the pivot; an OPEN cage (the icon inside is seen through it), only
#                           light neutral colours (the code multiplies the whole shell by the power-up's colour)
# The palette is never written: a colour that is not already a cell is replaced by the nearest existing one.
# Output: ArtSource/Weapons/Props_v2.blend and Assets/_Game/Art/Resources/Weapons/<Key>.fbx (export_one's settings).
import sys, os, math, json, random, hashlib
sys.dont_write_bytecode = True
import bpy, bmesh
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import build_weapons as BW
from build_weapons import Ax, lathe, export_one, L, MB, BASE, OUT_DIR
from build_weapons import C_ROCKET, C_HOMING, C_GUN, C_MINE, C_OIL, C_SHOCK, C_SHIELD, METAL, GRAY, WHITE, BLACK, GLASS, LIGHT, SPOT, SHOCK_L, OIL_HL, SHIELD_L

OUT_BLEND = os.path.join(BASE, "ArtSource", "Weapons", "Props_v2.blend")
KEYS = ["PickupBox", "Rocket", "HomingRocket", "Mine", "OilSlick", "ShieldBubble", "ShockRing"]

# colours that are already palette cells (checked by the guard below)
SOOT, BELL, STEEL, DARK = "18181a", "3a3a40", "62626a", "47494f"
HOT, ROCKET_L, HOMING_L = "f2801a", "ff8a1f", "ff73b3"
IRIS, GLINT, CYAN = "22e6ff", "d2fcff", "33f2ff"
MINE_D, MINE_W = "d62828", "a82a22"
LAMP, LAMP_L, LAMP_HOT = "ffd933", "ffe27a", "ffe9a8"
OIL_DEEP, OIL_DARK, OIL_MID = "14123a", "24204f", "5a4a7a"
SHOCK_D = "2e7dff"
PANEL = "a6adb8"

# ---------------------------------------------------------------- palette guard
GUARD = {"have": {}, "subst": {}}

def install_palette_guard():
    """MB.face asks arena_lib.cell_of for a colour's cell, and cell_of paints a free cell for an unknown colour.
    Here an unknown colour is mapped to the nearest existing cell instead, so the palette can never change."""
    L._px()
    have = {}
    for cy in range(16):
        for cx in range(16):
            p = L._cellpx(cx, cy)
            if p[3] == 255:
                have.setdefault("%02x%02x%02x" % p[:3], (cx, cy))
    orig = L.cell_of
    def safe(hexstr):
        h = hexstr.lower().lstrip("#")
        if h not in have:
            rgb = [int(h[i:i + 2], 16) for i in (0, 2, 4)]
            near = min(have, key=lambda k: sum((int(k[i:i + 2], 16) - c) ** 2 for i, c in zip((0, 2, 4), rgb)))
            GUARD["subst"][h] = near
            h = near
        return orig(h)
    L.cell_of = safe
    GUARD["have"] = have
    return have

def palette_md5():
    return hashlib.md5(open(L.PAL_PATH, "rb").read()).hexdigest()

# ---------------------------------------------------------------- helpers
def spec_lathe(mb, ax, spec, n, rot=0.0, cap_start=None, cap_end=None):
    """spec = [(t, r, colour of the segment that starts here), ...]; a colour may be a function of the side index"""
    prof = [(t, r) for t, r, _ in spec]
    cols = [c for _, _, c in spec[:-1]]
    lathe(mb, ax, prof, n, lambda k, i: cols[k](i) if callable(cols[k]) else cols[k], rot=rot, cap_start=cap_start, cap_end=cap_end)

def inset_convex(poly, d):
    """a convex CCW polygon moved inwards by d on every edge"""
    n = len(poly)
    lines = []
    for i in range(n):
        a, b = poly[i], poly[(i + 1) % n]
        dx, dy = b[0] - a[0], b[1] - a[1]
        l = math.hypot(dx, dy)
        lines.append(((a[0] - dy / l * d, a[1] + dx / l * d), (dx, dy)))
    out = []
    for i in range(n):
        (p, r), (q, s) = lines[i - 1], lines[i]
        cr = r[0] * s[1] - r[1] * s[0]
        t = ((q[0] - p[0]) * s[1] - (q[1] - p[1]) * s[0]) / cr
        out.append((p[0] + t * r[0], p[1] + t * r[1]))
    return out

def plate(mb, O, U, W, N, poly, th, ci, cz, col, col_ch=None, col_edge=None):
    """a flat plate with chamfered edges: convex outline poly in (U, W) coordinates, th thick along N; the chamfer takes
    ci off the outline and cz off the thickness on both sides"""
    O, U, W, N = Vector(O), Vector(U), Vector(W), Vector(N)
    n = len(poly)
    if sum(poly[i][0] * poly[(i + 1) % n][1] - poly[(i + 1) % n][0] * poly[i][1] for i in range(n)) < 0:
        poly = poly[::-1]
    inner = inset_convex(poly, ci)
    P = lambda q, h: tuple(O + U * q[0] + W * q[1] + N * h)
    h0, h1 = th / 2, th / 2 - cz
    for i in range(n):
        j = (i + 1) % n
        ex, ey = poly[j][0] - poly[i][0], poly[j][1] - poly[i][1]
        l = math.hypot(ex, ey)
        out = U * (ey / l) + W * (-ex / l)
        for s in (1, -1):
            mb.face([P(poly[i], s * h1), P(poly[j], s * h1), P(inner[j], s * h0), P(inner[i], s * h0)], col_ch or col, hint=tuple(out * cz + N * (s * ci)))
        if h1 > 1e-4:
            mb.face([P(poly[i], h1), P(poly[j], h1), P(poly[j], -h1), P(poly[i], -h1)], col_edge or col_ch or col, hint=tuple(out))
    for s in (1, -1):
        mb.face([P(q, s * h0) for q in inner], col, hint=tuple(N * s))

def radial(ax, ang):
    ur = ax.u * math.cos(ang) + ax.v * math.sin(ang)
    return ur, ax.w.cross(ur)

def fin(mb, ax, ang, poly, th, ci, cz, col, col_ch):
    """poly = [(radial, t)]; the plate contains the axis"""
    ur, ut = radial(ax, ang)
    plate(mb, ax.o, ur, ax.w, ut, poly, th, ci, cz, col, col_ch)

def raised(mb, ax, ang, t0, t1, r0, r1, w0, w1, slope, col_top, col_side):
    """a small raised block on the body (cable duct, window): its foot (r0, half width w0) is inside the body, its top
    (r1, half width w1) is shorter by slope at both ends. w1 = 0 gives a ridge: no face parallel to the body side under
    it, so nothing can z-fight with the side it sits on"""
    ur, ut = radial(ax, ang)
    P = lambda t, r, s: tuple(ax.o + ax.w * t + ur * r + ut * s)
    b = [P(t0, r0, -w0), P(t1, r0, -w0), P(t1, r0, w0), P(t0, r0, w0)]
    tp = [P(t0 + slope, r1, -w1), P(t1 - slope, r1, -w1), P(t1 - slope, r1, w1), P(t0 + slope, r1, w1)]
    cen = P((t0 + t1) / 2, r0, 0)
    mb.face(tp, col_top, hint=tuple(ur))
    for i in range(4):
        j = (i + 1) % 4
        mb.face([b[i], b[j], tp[j], tp[i]], col_side, away=cen)

# ---------------------------------------------------------------- rockets
ROCKET_AX = lambda: Ax((0, 0, 0), (0, -1, 0), (1, 0, 0))     # t grows towards the nose (-Y); angle 90 deg = +Z
SIDES, ROT = 12, math.pi / 12                                  # 12 sides, a flat side under every fin

def nozzle():
    """the tail end shared by both rockets: a bell with a lip and a dark recess, a neck, the body's end plate"""
    return [(-0.615, 0.045, SOOT), (-0.700, 0.098, GRAY), (-0.700, 0.115, BELL), (-0.630, 0.078, METAL), (-0.600, 0.078, METAL),
            (-0.600, 0.128, GRAY)]

def rocket():
    mb = MB()
    ax = ROCKET_AX()
    spec = nozzle() + [
        (-0.572, 0.150, C_ROCKET),                                                        # aft body, under the fins
        (-0.300, 0.150, GRAY), (-0.300, 0.160, GRAY), (-0.255, 0.160, GRAY),              # raised band
        (-0.255, 0.150, WHITE),                                                           # main body
        (0.080, 0.150, METAL), (0.080, 0.138, METAL), (0.100, 0.138, METAL),              # groove
        (0.100, 0.150, C_ROCKET),                                                         # colour band
        (0.220, 0.150, GRAY), (0.220, 0.160, GRAY), (0.262, 0.160, GRAY),                 # raised band, chamfered forwards
        (0.280, 0.150, WHITE),                                                            # shoulder
        (0.400, 0.138, C_ROCKET), (0.500, 0.112, C_ROCKET), (0.585, 0.075, C_ROCKET),     # nose cone
        (0.650, 0.036, METAL), (0.700, 0.0, None)]                                        # tip
    spec_lathe(mb, ax, spec, SIDES, rot=ROT, cap_start=HOT)
    fp = [(0.11, -0.20), (0.24, -0.44), (0.26, -0.52), (0.26, -0.67), (0.11, -0.57)]
    for k in range(4):
        fin(mb, ax, math.pi / 2 * k, fp, 0.034, 0.022, 0.011, C_ROCKET, ROCKET_L)
    for a in (math.radians(30), math.radians(210)):                                       # cable ducts along the white body
        raised(mb, ax, a, -0.27, 0.075, 0.135, 0.168, 0.022, 0.0, 0.03, GRAY, STEEL)
    return mb

def homing_rocket():
    mb = MB()
    ax = ROCKET_AX()
    glass = lambda i: GLINT if i == 1 else GLASS                                          # one lit side on the dome
    spec = nozzle() + [
        (-0.572, 0.150, C_HOMING),                                                        # aft body
        (-0.340, 0.150, GRAY), (-0.340, 0.160, WHITE), (-0.295, 0.160, GRAY),             # raised white band
        (-0.295, 0.150, C_HOMING),                                                        # mid body
        (-0.030, 0.150, METAL), (-0.030, 0.138, METAL), (-0.010, 0.138, METAL),           # groove
        (-0.010, 0.150, WHITE),                                                           # guidance section
        (0.170, 0.150, METAL), (0.170, 0.168, METAL), (0.235, 0.168, BELL),               # seeker collar
        (0.255, 0.150, C_HOMING),                                                         # neck
        (0.330, 0.146, GRAY), (0.330, 0.156, GRAY), (0.352, 0.156, GRAY),                 # the dome's retaining ring
        (0.365, 0.142, glass), (0.470, 0.130, glass), (0.560, 0.104, GLASS),              # seeker window (glass dome)
        (0.625, 0.070, IRIS),                                                             # the eye behind it: iris,
        (0.668, 0.042, BLACK), (0.700, 0.020, None)]                                      # pupil
    spec_lathe(mb, ax, spec, SIDES, rot=ROT, cap_start=HOT, cap_end=BLACK)
    tail = [(0.11, -0.24), (0.25, -0.46), (0.27, -0.53), (0.27, -0.67), (0.11, -0.58)]
    for k in range(4):
        fin(mb, ax, math.pi / 2 * k, tail, 0.034, 0.022, 0.011, C_HOMING, HOMING_L)
    canard = [(0.11, 0.15), (0.225, 0.045), (0.225, -0.01), (0.11, -0.05)]
    for k in range(4):
        fin(mb, ax, math.pi / 4 + math.pi / 2 * k, canard, 0.026, 0.016, 0.008, WHITE, LIGHT)
    fin(mb, ax, math.pi / 2, [(0.12, -0.04), (0.34, -0.13), (0.34, -0.17), (0.12, -0.215)], 0.02, 0.012, 0.006, METAL, GRAY)   # blade antenna (+Z)
    for k in range(4):                                                                    # sensor windows on the guidance section
        raised(mb, ax, math.pi / 2 * k, 0.035, 0.125, 0.135, 0.158, 0.030, 0.0, 0.012, CYAN, CYAN)
    return mb

# ---------------------------------------------------------------- mine
def mine():
    mb = MB()
    ax = Ax((0, 0, 0), (0, 0, 1), (1, 0, 0))
    hazard = lambda i: C_GUN if i % 2 == 0 else BLACK
    spec_lathe(mb, ax, [(0.000, 0.435, METAL), (0.018, 0.450, BELL), (0.046, 0.450, GRAY), (0.058, 0.436, hazard),       # foot, rim, warning band
                        (0.082, 0.365, BLACK), (0.060, 0.360, BLACK), (0.096, 0.270, BLACK), (0.116, 0.170, None)], 24)   # the shell under the plates
    def zd(r):                                                      # the plates' own surface, 3.6 cm above that shell (deep seams)
        return 0.082 + (0.365 - r) / 0.095 * 0.036 if r >= 0.27 else 0.118 + (0.27 - r) / 0.10 * 0.020
    RR = (0.357, 0.27, 0.180)
    for k in range(8):                                             # eight armour plates, dark seams between them
        AA = [math.radians(45 * k + d) for d in (4.5, 22.5, 40.5)]
        col = C_MINE if k % 2 == 0 else MINE_D
        top = lambda r, a: (r * math.cos(a), r * math.sin(a), zd(r) + 0.014)
        bot = lambda r, a: (r * math.cos(a), r * math.sin(a), zd(r) - 0.036)
        for ri in range(2):
            for ai in range(2):
                mb.face([top(RR[ri], AA[ai]), top(RR[ri], AA[ai + 1]), top(RR[ri + 1], AA[ai + 1]), top(RR[ri + 1], AA[ai])], col, hint=(0, 0, 1))
        loop = [(RR[0], AA[0]), (RR[0], AA[1]), (RR[0], AA[2]), (RR[1], AA[2]), (RR[2], AA[2]), (RR[2], AA[1]), (RR[2], AA[0]), (RR[1], AA[0])]
        cen = (RR[1] * math.cos(AA[1]), RR[1] * math.sin(AA[1]), zd(RR[1]))
        for i in range(8):
            p, q = loop[i], loop[(i + 1) % 8]
            mb.face([top(*p), top(*q), bot(*q), bot(*p)], MINE_W, away=cen)
        sx, sy = 0.315 * math.cos(AA[1]), 0.315 * math.sin(AA[1])    # a pointed rivet on every plate
        lathe(mb, Ax((sx, sy, zd(0.315) + 0.008), (0, 0, 1), (1, 0, 0)), [(0, 0.028), (0.018, 0.021), (0.030, 0.0)], 6, [GRAY, LIGHT])
    for k in range(8):                                             # sensor spikes out of the seams, leaning outwards
        a = math.radians(45 * k)
        th = math.radians(28)
        w = (math.sin(th) * math.cos(a), math.sin(th) * math.sin(a), math.cos(th))
        sp = Ax((0.305 * math.cos(a), 0.305 * math.sin(a), zd(0.305) - 0.035), w, (-math.sin(a), math.cos(a), 0))
        spec_lathe(mb, sp, [(0, 0.036, DARK), (0.058, 0.036, GRAY), (0.068, 0.026, LIGHT), (0.135, 0.0, None)], 6)
    spec_lathe(mb, ax, [(0.100, 0.170, GRAY), (0.152, 0.170, LIGHT), (0.162, 0.158, METAL), (0.162, 0.120, LAMP),       # hub collar and the arming lamp
                        (0.186, 0.100, LAMP_L), (0.200, 0.050, None)], 12, cap_end=LAMP_HOT)
    return mb

# ---------------------------------------------------------------- oil slick
OIL_STATS = {}

def oil_slick():
    rng = random.Random(23)
    N = 56
    ph = [rng.uniform(0, 2 * math.pi) for _ in range(12)]
    AMP = [(2, 0.085), (3, 0.07), (4, 0.045), (5, 0.03), (7, 0.018)]
    raw = lambda a: 1 + sum(A * math.cos(m * a + ph[i]) for i, (m, A) in enumerate(AMP))
    smp = [raw(2 * math.pi * i / 720) for i in range(720)]
    mn, mx = min(smp), max(smp)
    LO = 0.78                                                       # the outline stays between 78 % and 100 % of the radius
    R = lambda a: 4.5 * (LO + (1 - LO) * (raw(a) - mn) / (mx - mn))
    faces = []                                                      # (points, colour, hint), scaled in XY at the end
    def field(x, y):
        r = math.hypot(x, y) / 4.5
        a = math.atan2(y, x)
        return math.sin(2 * a + 5.5 * r + ph[5]) + 0.6 * math.sin(3 * a - 4.0 * r + ph[6]) + 0.35 * math.sin(1.3 * x + ph[7]) * math.sin(1.1 * y + ph[8])
    hist = {}
    sheen, glinted = set(), set()
    def body_col(pts):
        for p in pts:                                               # a triangle of a sheen blob (the fan around a raised point)
            if p in sheen:
                if p not in glinted:
                    glinted.add(p)
                    return OIL_HL
                return SPOT
        x = sum(p[0] for p in pts) / len(pts); y = sum(p[1] for p in pts) / len(pts)
        s = field(x, y)
        c = OIL_HL if s > 1.42 else SPOT if s > 1.12 else OIL_MID if s > 0.62 else OIL_DARK if s < -1.05 else C_OIL
        hist[c] = hist.get(c, 0) + 1
        return c
    RINGS = [(1.0, N), (0.972, N), (0.905, N), (0.74, N), (0.55, N // 2), (0.36, N // 2), (0.18, N // 4)]
    rings = []
    for k, (f, n) in enumerate(RINGS):
        ring = []
        for i in range(n):
            a = 2 * math.pi * i / n
            ff = f
            if k >= 3:
                a += rng.uniform(-0.3, 0.3) * 2 * math.pi / n
                ff = f + rng.uniform(-0.03, 0.03)
            x, y = R(a) * ff * math.cos(a), R(a) * ff * math.sin(a)
            if k == 0:
                z = 0.0
            elif k == 1:
                z = 0.034
            elif k == 2:
                z = 0.020
            else:
                z = 0.027 + 0.009 * math.sin(1.9 * x + ph[9]) * math.cos(1.6 * y + ph[10]) + rng.uniform(-0.003, 0.003)
            ring.append((x, y, z))
        rings.append(ring)
    for k, i in ((3, 9), (3, 37), (4, 3), (4, 17), (5, 11), (5, 24)):   # sheen blobs: a point lifted to the top, its fan lit
        x, y, z = rings[k][i]
        rings[k][i] = (x, y, 0.040)
        sheen.add(rings[k][i])
    UP = (0, 0, 1)
    for k in range(len(rings) - 1):
        o, inn = rings[k], rings[k + 1]
        n, m = len(o), len(inn)
        if n == m:
            for i in range(n):
                j = (i + 1) % n
                if k == 0:
                    am = 2 * math.pi * (i + 0.5) / n
                    hint, c1, c2 = (math.cos(am), math.sin(am), 0.4), BLACK, BLACK      # the rim's rise
                elif k == 1:
                    hint, c1, c2 = UP, OIL_DEEP, OIL_DEEP                                # the dip behind the lip
                else:
                    hint, c1, c2 = UP, None, None
                if i % 2 == 0:
                    t1, t2 = [o[i], o[j], inn[j]], [o[i], inn[j], inn[i]]
                else:
                    t1, t2 = [o[i], o[j], inn[i]], [o[j], inn[j], inn[i]]
                faces.append((t1, c1 or body_col(t1), hint)); faces.append((t2, c2 or body_col(t2), hint))
        else:                                                       # twice as many points outside as inside
            for q in range(m):
                a, b, c = o[2 * q], o[(2 * q + 1) % n], o[(2 * q + 2) % n]
                d, e = inn[q], inn[(q + 1) % m]
                for t in ([a, b, d], [b, c, e], [b, e, d]):
                    faces.append((t, body_col(t), UP))
    last = rings[-1]
    cz = (0.0, 0.0, 0.034)
    for i in range(len(last)):
        t = [last[i], last[(i + 1) % len(last)], cz]
        faces.append((t, body_col(t), UP))
    def dome(cx, cy, r, z0, z1, z2, n, rot, side, top):
        r0 = [(cx + r * math.cos(rot + 2 * math.pi * i / n), cy + r * math.sin(rot + 2 * math.pi * i / n), z0) for i in range(n)]
        r1 = [(cx + 0.64 * r * math.cos(rot + 2 * math.pi * i / n), cy + 0.64 * r * math.sin(rot + 2 * math.pi * i / n), z1) for i in range(n)]
        for i in range(n):
            j = (i + 1) % n
            am = rot + 2 * math.pi * (i + 0.5) / n
            faces.append(([r0[i], r0[j], r1[j], r1[i]], side, (math.cos(am), math.sin(am), 1.0)))
            faces.append(([r1[i], r1[j], (cx, cy, z2)], top, UP))
    a0 = rng.uniform(0, 2 * math.pi)
    for q in range(5):                                              # droplets thrown off the edge
        a = a0 + 2 * math.pi * q / 5 + rng.uniform(-0.35, 0.35)
        r = rng.uniform(0.16, 0.30)
        d = R(a) + r + 0.14
        dome(d * math.cos(a), d * math.sin(a), r, 0.0, 0.026, 0.032, 7, rng.uniform(0, 1), BLACK, C_OIL if q % 2 else OIL_MID)
    xs = [p[0] for t, _, _ in faces for p in t]; ys = [p[1] for t, _, _ in faces for p in t]
    kk = 9.0 / max(max(xs) - min(xs), max(ys) - min(ys))            # the larger bbox side is exactly 9 m
    mb = MB()
    for t, c, h in faces:
        mb.face([(p[0] * kk, p[1] * kk, p[2]) for p in t], c, hint=h)
    OIL_STATS.update({"xy_scale": round(kk, 4), "outline_radius_min": round(4.5 * LO * kk, 3), "outline_radius_max": round(4.5 * kk, 3), "body_colours": hist})
    return mb

# ---------------------------------------------------------------- shock ring
def shock_ring():
    mb = MB()
    ax = Ax((0, 0, 0), (0, 0, 1), (1, 0, 0))
    # a flattened hexagon in section: bright flats above and below, a sharp outer edge, a darker inner bevel
    spec_lathe(mb, ax, [(0.0, 0.440, SHOCK_D), (-0.015, 0.456, SHOCK_L), (-0.015, 0.484, C_SHOCK), (0.0, 0.500, C_SHOCK), (0.015, 0.484, SHOCK_L),
                        (0.015, 0.456, SHOCK_D), (0.0, 0.440, None)], 48)
    return mb

# ---------------------------------------------------------------- shield bubble (light fallback: a coarser lattice)
SHIELD_STATS = {}

def shield_bubble():
    """build_weapons.shield_bubble with a frequency 2 sphere: 42 cells instead of 92, 100 rods instead of 240"""
    mb = MB()
    phi = (1 + 5 ** 0.5) / 2
    V = [Vector(v).normalized() for v in [(-1, phi, 0), (1, phi, 0), (-1, -phi, 0), (1, -phi, 0), (0, -1, phi), (0, 1, phi), (0, -1, -phi), (0, 1, -phi),
                                           (phi, 0, -1), (phi, 0, 1), (-phi, 0, -1), (-phi, 0, 1)]]
    F0 = [(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8), (3, 9, 4), (3, 4, 2),
          (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)]
    f = 2
    verts, vidx, faces = [], {}, []
    def vid(p):
        p = p.normalized()
        k = (round(p.x, 5), round(p.y, 5), round(p.z, 5))
        if k not in vidx:
            vidx[k] = len(verts); verts.append(p)
        return vidx[k]
    for (a, b, c) in F0:
        A, B, C = V[a], V[b], V[c]
        P = lambda i, j: vid(A + (B - A) * (i / f) + (C - A) * (j / f))
        for i in range(f):
            for j in range(f - i):
                faces.append((P(i, j), P(i + 1, j), P(i, j + 1)))
                if i + j < f - 1:
                    faces.append((P(i + 1, j), P(i + 1, j + 1), P(i, j + 1)))
    assert len(verts) == 42 and len(faces) == 80, (len(verts), len(faces))
    SC = Vector((2.3, 3.0, 1.5))
    cen = [((verts[a] + verts[b] + verts[c]) / 3).normalized() for (a, b, c) in faces]
    cen = [Vector((c.x * SC.x, c.y * SC.y, c.z * SC.z)) for c in cen]
    em = {}
    for fi, (a, b, c) in enumerate(faces):
        for e in ((a, b), (b, c), (c, a)):
            em.setdefault((min(e), max(e)), []).append(fi)
    rods = []
    for e, fl in em.items():
        assert len(fl) == 2
        rods.append(((cen[fl[0]] + cen[fl[1]]) / 2, cen[fl[0]], cen[fl[1]], fl[0], fl[1]))
    rods.sort(key=lambda r: r[0].z)
    MAXR = 100                       # 6 tris per rod -> 600 tris; the lowest rods (under the car) are dropped
    dropped = len(rods) - MAXR
    rods = rods[dropped:]
    RAD, EXT = 0.095, 0.11
    # rods that meet in a node get different radial offsets so their inner faces are never coplanar
    nodes = {}
    for ri, r in enumerate(rods):
        nodes.setdefault(r[3], []).append(ri); nodes.setdefault(r[4], []).append(ri)
    nbr = [set() for _ in rods]
    for lst in nodes.values():
        for a_ in lst:
            for b_ in lst:
                if a_ != b_:
                    nbr[a_].add(b_)
    order, seen = [], set()
    for st in range(len(rods)):
        if st in seen:
            continue
        q_ = [st]; seen.add(st)
        while q_:
            c_ = q_.pop(0); order.append(c_)
            for nb in sorted(nbr[c_]):
                if nb not in seen:
                    seen.add(nb); q_.append(nb)
    def colour(kmax):
        col = {}
        steps = [0]
        sys.setrecursionlimit(10000)
        def go(idx):
            if idx == len(order):
                return True
            steps[0] += 1
            if steps[0] > 400000:
                return False
            e = order[idx]
            used = {col[n] for n in nbr[e] if n in col}
            for c_ in range(kmax):
                if c_ not in used:
                    col[e] = c_
                    if go(idx + 1):
                        return True
                    del col[e]
            return False
        return col if go(0) else None
    col = colour(3) or colour(4) or colour(5)
    SHIELD_STATS.update({"rods": len(rods), "rods_dropped": dropped, "offset_levels": max(col.values()) + 1})
    for ri, (mid, P_, Q_, fa_, fb_) in enumerate(rods):
        o = Vector((mid.x / SC.x, mid.y / SC.y, mid.z / SC.z)).normalized()
        off = o * (0.055 * col[ri])
        P_ = P_ + off; Q_ = Q_ + off
        d = Q_ - P_
        ln = d.length
        dn = d / ln
        u = o - dn * o.dot(dn)
        if u.length < 1e-6:
            u = Vector((0, 0, 1)) - dn * dn.z
        lathe(mb, Ax(P_ - dn * EXT, dn, u), [(0, RAD), (ln + 2 * EXT, RAD)], 3, lambda k, i: SHIELD_L if i == 0 else C_SHIELD)
    return mb

def fit_bbox(ob, tgt):
    """non-uniform scale of the vertices so the bbox is exactly tgt and centred on the origin"""
    vs = [v.co.copy() for v in ob.data.vertices]
    lo = [min(c[i] for c in vs) for i in range(3)]; hi = [max(c[i] for c in vs) for i in range(3)]
    for v in ob.data.vertices:
        for i in range(3):
            v.co[i] = (v.co[i] - (lo[i] + hi[i]) / 2) * (tgt[i] / (hi[i] - lo[i]))
    ob.data.update()

# ---------------------------------------------------------------- pickup box (open cage)
def corner_block(mb, c, h, e, pockets, pk=0.062, pd=0.02):
    """a chamfered cube (half size h, chamfer e) with a square pocket sunk into the faces listed in pockets = {(axis, sign)}"""
    c = Vector(c)
    f = h - e
    pt = lambda v: tuple(c + Vector(v))
    for i in range(3):
        j, k = (i + 1) % 3, (i + 2) % 3
        for s in (-1, 1):
            def q(a, b, d=h):
                v = [0.0, 0.0, 0.0]; v[i] = s * d; v[j] = a; v[k] = b
                return pt(v)
            nrm = [0, 0, 0]; nrm[i] = s
            outer = [q(-f, -f), q(f, -f), q(f, f), q(-f, f)]
            if (i, s) not in pockets:
                mb.face(outer, WHITE, hint=nrm)
                continue
            inn = [q(-pk, -pk), q(pk, -pk), q(pk, pk), q(-pk, pk)]
            flo = [q(-pk, -pk, h - pd), q(pk, -pk, h - pd), q(pk, pk, h - pd), q(-pk, pk, h - pd)]
            pc = Vector(q(0, 0, h - pd / 2))
            for m in range(4):
                n2 = (m + 1) % 4
                mb.face([outer[m], outer[n2], inn[n2], inn[m]], WHITE, hint=nrm)
                wc = (Vector(inn[m]) + Vector(inn[n2]) + Vector(flo[m]) + Vector(flo[n2])) / 4
                mb.face([inn[m], inn[n2], flo[n2], flo[m]], LIGHT, hint=tuple(pc - wc))
            mb.face(flo, GRAY, hint=nrm)
    for i in range(3):                                              # the twelve chamfered edges
        j, k = (i + 1) % 3, (i + 2) % 3
        for sj in (-1, 1):
            for sk in (-1, 1):
                def p(a, dj, dk):
                    v = [0.0, 0.0, 0.0]; v[i] = a; v[j] = sj * dj; v[k] = sk * dk
                    return pt(v)
                mb.face([p(-f, h, f), p(f, h, f), p(f, f, h), p(-f, f, h)], LIGHT, away=tuple(c))
    for sx in (-1, 1):
        for sy in (-1, 1):
            for sz in (-1, 1):
                mb.face([pt((sx * h, sy * f, sz * f)), pt((sx * f, sy * h, sz * f)), pt((sx * f, sy * f, sz * h))], LIGHT, away=tuple(c))

def pickup_box():
    mb = MB()
    cc, h = 0.58, 0.12                                              # frame centre line, corner half size (0.58 + 0.12 = 0.70)
    for sx in (-1, 1):
        for sy in (-1, 1):
            for sz in (-1, 1):
                corner_block(mb, (sx * cc, sy * cc, sz * cc), h, 0.035, {(0, sx), (1, sy), (2, sz)})
    hw, ch, be = 0.055, 0.018, 0.50                                 # bevelled bars: a square section with its corners cut
    sec = [(hw, -(hw - ch)), (hw, hw - ch), (hw - ch, hw), (-(hw - ch), hw), (-hw, hw - ch), (-hw, -(hw - ch)), (-(hw - ch), -hw), (hw - ch, -hw)]
    for i in range(3):
        j, k = (i + 1) % 3, (i + 2) % 3
        for sj in (-1, 1):
            for sk in (-1, 1):
                def P(t, a, b):
                    v = [0.0, 0.0, 0.0]; v[i] = t; v[j] = sj * cc + a; v[k] = sk * cc + b
                    return tuple(v)
                for m in range(8):
                    (a0, b0), (a1, b1) = sec[m], sec[(m + 1) % 8]
                    nrm = [0.0, 0.0, 0.0]; nrm[j] = a0 + a1; nrm[k] = b0 + b1
                    mb.face([P(-be, a0, b0), P(be, a0, b0), P(be, a1, b1), P(-be, a1, b1)], WHITE if m % 2 == 0 else LIGHT, hint=nrm)
    # corner panels: on every face four sunk triangular plates, each closed by a diagonal beam -> an octagonal window.
    # The beams' inner edges lie on |a| + |b| = 0.8145: the icon's 0.8 m box is clear of them seen face on.
    # Panels and beams end 1.5 cm inside the bars' inner flats (never under a bar's outer flat), and a panel stops on its
    # beam's side wall (never under the beam): no two faces lie over each other.
    M, S0, wb, d0, d1, bo, bi = 0.54, 0.84, 0.018 * math.sqrt(2), 0.578, 0.606, 0.622, 0.566
    for i in range(3):
        j, k = (i + 1) % 3, (i + 2) % 3
        for s in (-1, 1):
            for sj in (-1, 1):
                for sk in (-1, 1):
                    def P(d, a, b):
                        v = [0.0, 0.0, 0.0]; v[i] = s * d; v[j] = sj * a; v[k] = sk * b
                        return tuple(v)
                    nrm = [0.0, 0.0, 0.0]; nrm[i] = s
                    back = [-x for x in nrm]
                    Bw, Cw = (S0 - wb - M, M), (M, S0 - wb - M)                      # the beam's window side: a + b = S0 - wb
                    Bc, Cc = (S0 + wb - M, M), (M, S0 + wb - M)                      # its corner side:        a + b = S0 + wb
                    A = (M, M)
                    mb.face([P(d1, *A), P(d1, *Bc), P(d1, *Cc)], PANEL, hint=nrm)
                    mb.face([P(d0, *A), P(d0, *Bc), P(d0, *Cc)], PANEL, hint=back)
                    mb.face([P(bo, *Bw), P(bo, *Cw), P(bo, *Cc), P(bo, *Bc)], WHITE, hint=nrm)
                    mb.face([P(bi, *Bw), P(bi, *Cw), P(bi, *Cc), P(bi, *Bc)], LIGHT, hint=back)
                    wd = [0.0, 0.0, 0.0]; wd[j] = -sj; wd[k] = -sk
                    mb.face([P(bo, *Bw), P(bo, *Cw), P(bi, *Cw), P(bi, *Bw)], LIGHT, hint=wd)
                    mb.face([P(bo, *Bc), P(bo, *Cc), P(bi, *Cc), P(bi, *Bc)], LIGHT, hint=[-x for x in wd])
    return mb

MODELS = [("PickupBox", pickup_box), ("Rocket", rocket), ("HomingRocket", homing_rocket), ("Mine", mine), ("OilSlick", oil_slick),
          ("ShieldBubble", shield_bubble), ("ShockRing", shock_ring)]
SLOT_X = {"PickupBox": 0.0, "Rocket": 4.0, "HomingRocket": 8.0, "Mine": 12.0, "OilSlick": 24.0, "ShieldBubble": 40.0, "ShockRing": 16.0}

# ---------------------------------------------------------------- build + export
def build_all():
    md5_before = palette_md5()
    L.new_scene()
    bpy.context.preferences.filepaths.save_version = 0             # no Props_v2.blend1
    install_palette_guard()
    INFO, objs = {}, []
    for name, fn in MODELS:
        ob = fn().build("DECO_" + name, loc=(SLOT_X[name], 0, 0))
        if name == "ShieldBubble":
            fit_bbox(ob, (4.6, 6.0, 3.0))                          # X width, Y length, Z height
        objs.append(ob)
    bpy.context.view_layer.update()
    for ob in objs:
        vs = [v.co for v in ob.data.vertices]
        bb = [(min(c[i] for c in vs), max(c[i] for c in vs)) for i in range(3)]
        INFO[ob.name[5:]] = {"size_xyz": [round(b - a, 4) for a, b in bb], "bbox": [[round(a, 4), round(b, 4)] for a, b in bb],
                             "tris": sum(len(p.vertices) - 2 for p in ob.data.polygons), "faces": len(ob.data.polygons)}
    assert not L._P["new"], "a palette cell would be added: " + str(L._P["new"])
    new = L.finish(OUT_BLEND)                                       # writes the palette only when cells were added: none were
    assert not new
    for ob in objs:
        export_one(ob)
    md5_after = palette_md5()
    INFO["_palette"] = {"new_cells": new, "substituted": GUARD["subst"], "md5_before": md5_before, "md5_after": md5_after, "unchanged": md5_before == md5_after}
    INFO["_oil"] = OIL_STATS
    INFO["_shield"] = SHIELD_STATS
    print("PROPS_V2_INFO " + json.dumps(INFO))
    assert md5_before == md5_after

# ---------------------------------------------------------------- read-back of the exported FBX files
def readback(out):
    from io_scene_fbx import parse_fbx
    def raw_pts(path):
        root, ver = parse_fbx.parse(path)
        gs, verts = {}, None
        for e in root.elems:
            if e.id == b"GlobalSettings":
                for sub in e.elems:
                    if sub.id == b"Properties70":
                        for p in sub.elems:
                            if p.props and p.props[0] in (b"UpAxis", b"UpAxisSign", b"FrontAxis", b"FrontAxisSign", b"CoordAxis", b"CoordAxisSign"):
                                gs[p.props[0].decode()] = p.props[4]
            if e.id == b"Objects":
                for g in e.elems:
                    if g.id == b"Geometry":
                        for s in g.elems:
                            if s.id == b"Vertices":
                                verts = list(s.props[0])
        return [(verts[i], verts[i + 1], verts[i + 2]) for i in range(0, len(verts), 3)], gs
    def nose(pts, tol=0.05):
        ext = [max(p[i] for p in pts) - min(p[i] for p in pts) for i in range(3)]
        ax = ext.index(max(ext))
        lo = min(p[ax] for p in pts); hi = max(p[ax] for p in pts)
        o = [i for i in range(3) if i != ax]
        rad = lambda sel: max(math.hypot(p[o[0]], p[o[1]]) for p in sel)
        rl, rh = rad([p for p in pts if p[ax] < lo + tol]), rad([p for p in pts if p[ax] > hi - tol])
        return {"long_axis": "XYZ"[ax], "nose_axis": ("+" if rh < rl else "-") + "XYZ"[ax], "min": round(lo, 4), "max": round(hi, 4),
                "radius_at_min_end": round(rl, 4), "radius_at_max_end": round(rh, 4)}
    sys.path.insert(0, os.path.join(BASE, "ArtSource", "ZFix2", "_build"))
    import edgecount
    res = {}
    for key in KEYS:
        path = os.path.join(OUT_DIR, key + ".fbx")
        pts, gs = raw_pts(path)
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=path)
        ms = [o for o in bpy.data.objects if o.type == "MESH"]
        vs = [o.matrix_world @ v.co for o in ms for v in o.data.vertices]
        bb = [[round(min(v[i] for v in vs), 4), round(max(v[i] for v in vs), 4)] for i in range(3)]
        cells, bad_split, bad_margin, no_uv = {}, 0, 0, 0
        for o in ms:
            uvl = o.data.uv_layers.active
            if uvl is None:
                no_uv += len(o.data.polygons)
                continue
            for p in o.data.polygons:
                uv = [uvl.data[li].uv for li in p.loop_indices]
                cx = int(math.floor(sum(u.x for u in uv) / len(uv) * 16)); cy = int(math.floor(sum(u.y for u in uv) / len(uv) * 16))
                if any(int(math.floor(u.x * 16)) != cx or int(math.floor(u.y * 16)) != cy for u in uv):
                    bad_split += 1
                    continue
                cells[(cx, cy)] = cells.get((cx, cy), 0) + 1
                e = 1e-4
                if any(u.x < (cx * 16 + 1) / 256 - e or u.x > (cx * 16 + 15) / 256 + e or u.y < (cy * 16 + 1) / 256 - e or u.y > (cy * 16 + 15) / 256 + e for u in uv):
                    bad_margin += 1
        img = bpy.data.images.load(L.PAL_PATH)
        px = img.pixels[:]
        hexof = lambda c: "%02x%02x%02x" % tuple(int(round(px[((c[1] * 16 + 8) * 256 + c[0] * 16 + 8) * 4 + q] * 255)) for q in range(3))
        r = {"file_axes": gs, "meshes": len(ms), "names": [o.name for o in ms], "materials": sorted({m.name for o in ms for m in o.data.materials if m}),
             "object_scale": [round(c, 4) for c in ms[0].scale], "object_rot_deg": [round(math.degrees(a), 2) for a in ms[0].rotation_euler],
             "tris": sum(len(p.vertices) - 2 for o in ms for p in o.data.polygons), "bbox": bb,
             "size": [round(b - a, 4) for a, b in bb], "centre": [round((a + b) / 2, 4) for a, b in bb],
             "uv": {"faces_over_two_cells": bad_split, "faces_outside_cell_margin": bad_margin, "faces_without_uv": no_uv},
             "colours": {hexof(c): n for c, n in sorted(cells.items(), key=lambda kv: -kv[1])},
             "open_edges": {o.name: edgecount.count_obj(o) for o in ms}, "fbx_bytes": os.path.getsize(path)}
        if key in ("Rocket", "HomingRocket"):
            r["raw_file"] = nose(pts)
            r["reimport"] = nose([tuple(v) for v in vs])
        res[key] = r
    res["_palette_md5"] = palette_md5()
    json.dump(res, open(out, "w", encoding="utf-8"), indent=1)
    print("READBACK_DONE")

# ---------------------------------------------------------------- one contact sheet
def render(out):
    bpy.ops.wm.open_mainfile(filepath=OUT_BLEND)
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_WORKBENCH"
    sc.render.resolution_x, sc.render.resolution_y = 2400, 2400
    sc.render.image_settings.file_format = "PNG"
    sh = sc.display.shading
    sh.light = "STUDIO"; sh.color_type = "TEXTURE"; sh.show_cavity = True; sh.show_shadows = False; sh.show_object_outline = False
    w = bpy.data.worlds.new("W"); w.color = (0.62, 0.66, 0.72); sc.world = w
    src = {o.name[5:]: o for o in bpy.data.objects if o.type == "MESH" and o.name.startswith("DECO_")}
    cells = []
    for key in KEYS:
        flat = key in ("OilSlick", "ShockRing")
        cells.append((key, (math.radians(62 if flat else 0), 0, math.radians(35))))
        cells.append((key, (math.radians(0 if flat else 0), 0, math.radians(-150)) if not flat else (math.radians(20), 0, math.radians(120))))
    cells.append(("PickupBox", (0, 0, 0)))
    cells.append(("Mine", (math.radians(60), 0, math.radians(20))))
    for o in src.values():
        o.hide_render = True
    S = 1.6
    for n, (key, rot) in enumerate(cells):
        o = src[key]
        d = bpy.data.objects.new("view_%d" % n, o.data)
        sc.collection.objects.link(d)
        vs = [v.co for v in o.data.vertices]
        lo = Vector([min(v[i] for v in vs) for i in range(3)]); hi = Vector([max(v[i] for v in vs) for i in range(3)])
        k = 1.25 / max(hi - lo)
        d.rotation_mode = "ZYX"                                    # spin about Z first, then tilt towards the camera
        d.rotation_euler = rot
        d.scale = (k, k, k)
        bpy.context.view_layer.update()
        cen = d.matrix_world.to_3x3() @ ((lo + hi) / 2)
        d.location = Vector(((n % 4) * S, 0, -(n // 4) * S)) - cen
    cd = bpy.data.cameras.new("cam"); cam = bpy.data.objects.new("_cam", cd); sc.collection.objects.link(cam)
    cd.type = "ORTHO"; cd.ortho_scale = 4 * S; cd.clip_start = 0.1; cd.clip_end = 200
    el = math.radians(22)
    c = Vector((1.5 * S, 0, -1.5 * S))
    cam.location = c + Vector((0, -30 * math.cos(el), 30 * math.sin(el)))
    cam.rotation_euler = (c - cam.location).to_track_quat("-Z", "Y").to_euler()
    sc.camera = cam
    sc.render.filepath = out
    bpy.ops.render.render(write_still=True)
    print("RENDERED", out)

if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if argv and argv[0] == "readback":
        readback(argv[1])
    elif argv and argv[0] == "render":
        render(argv[1])
    else:
        build_all()
