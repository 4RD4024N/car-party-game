# -*- coding: utf-8 -*-
# City generator art kit (16 FBX): Cops & Robbers and Hide in Traffic maps
# Run: blender -b --factory-startup --python ArtSource/Party/_build/build_citygen.py
# CITYGEN_KEYS=CityGenBank,CityGenKiosk: only these parts, CityGen.blend is not written, report is updated
# Conventions are the Traffic ones: dims are X width, Y depth, Z height; street front is +Y; pivot at bbox centre
import bpy, math, os, sys, json
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.dont_write_bytecode = True
sys.path.insert(0, HERE)
import build_traffic as T
from build_traffic import TMB, b2, ccw, pprism, cyl, revolve, blob, Side, lb, lq, win, lextrude, octa, inset_poly, ring_wall, parapet

A = T.A
BASE = T.BASE
OUT_FBX = T.OUT_FBX
OUT_BLEND = os.path.join(BASE, "ArtSource", "Party", "CityGen.blend")
OUT_REPORT = os.path.join(HERE, "citygen_report.json")

# the city palette has no free cell left: every colour here is one that is already in it
K = dict(T.K)
K.update({
    "black": "#050508", "dark": "#18181A", "dark2": "#1F1F24", "tyre": "#232428",
    "neon_m": "#FF2BD6", "drum_b": "#1F66D9", "drum_r": "#D91F1F", "drum_y": "#F5CC1A",
    "hyd": "#D62828", "bin": "#1A8C40", "bin_d": "#266B33",
    "cont": "#C9661A", "cont_l": "#F2801A", "rust": "#A65C2A", "oxide": "#A6402F",
    "corr": "#7A8FA0", "corr_d": "#6F8496", "steel": "#7C828A", "steel_l": "#9AA0A8",
    "bronze": "#6E4A10", "bronze_l": "#8A6A2E", "gold": "#C99A12",
    "copper": "#4AA58E", "copper_d": "#5F7A6B", "marble": "#EAE6DC", "marble_l": "#F0ECE0",
    "pink": "#F2268C", "sun": "#FFD933", "sky": "#4D99FF", "violet": "#7A4FC9", "orange": "#F2801A",
    "soil": "#5A4332", "door_g": "#3B5A35", "kiosk_g": "#2F4A2B", "panel_g": "#4E7343",
    "wine": "#6E2330", "tank": "#B7C2CF", "navy": "#1A2E4D",
})

_PAL = set()


def load_palette():
    A._px()
    _PAL.clear()
    for cy in range(16):
        for cx in range(16):
            r, g, b, _ = A._cellpx(cx, cy)
            _PAL.add("%02X%02X%02X" % (r, g, b))


class CMB(TMB):
    # refuses a colour the palette does not have, so the shared palette texture is never rewritten
    def face(self, pts, color, hint=None, away=None):
        if color.lstrip("#").upper() not in _PAL:
            raise RuntimeError("colour %s is not in the city palette" % color)
        return super().face(pts, color, hint, away)


def band(mb, cx, cy, hx, hy, p, z0, z1, col, top=None, bot=None, notop=False, nobot=False):
    # mitred band around a rectangular body, p metres proud of it
    o = [(cx - hx - p, cy - hy - p), (cx + hx + p, cy - hy - p), (cx + hx + p, cy + hy + p), (cx - hx - p, cy + hy + p)]
    q = [(cx - hx, cy - hy), (cx + hx, cy - hy), (cx + hx, cy + hy), (cx - hx, cy + hy)]
    for k in range(4):
        a, b, c, d = o[k], o[(k + 1) % 4], q[k], q[(k + 1) % 4]
        mb.face([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z1), (a[0], a[1], z1)], col, hint=(b[1] - a[1], a[0] - b[0], 0))
        if not notop:
            mb.face([(a[0], a[1], z1), (b[0], b[1], z1), (d[0], d[1], z1), (c[0], c[1], z1)], top or col, hint=(0, 0, 1))
        if not nobot:
            mb.face([(a[0], a[1], z0), (b[0], b[1], z0), (d[0], d[1], z0), (c[0], c[1], z0)], bot or col, hint=(0, 0, -1))


def ribs(mb, S, u0, u1, w, d, z0, z1, pitch, rw, col):
    # corrugation: upright ribs along a wall, ends buried in the trims above and below
    n = max(1, int(round((u1 - u0) / pitch)))
    step = (u1 - u0) / n
    for i in range(n):
        uc = u0 + (i + 0.5) * step
        lb(mb, S, uc - rw / 2, uc + rw / 2, w, w + d, z0, z1, col, skip=("+z", "-z"))


def win2(mb, S, uc, z0, z1, ww, w, kglass, ksill=None):
    # cheap window: glass sheet just off the wall and a sill
    lq(mb, S, uc - ww / 2, uc + ww / 2, w + 0.03, z0, z1, kglass)
    if ksill:
        lb(mb, S, uc - ww / 2 - 0.1, uc + ww / 2 + 0.1, w, w + 0.14, z0 - 0.14, z0, ksill)


def prism(mb, axis, prof, a0, a1, col, cols=None, cap0=True, cap1=True, capcol=None):
    # convex profile pulled along x (prof is (y, z)) or along y (prof is (x, z)); cols: one per edge, None leaves it open
    n = len(prof)
    pc = (sum(p[0] for p in prof) / n, sum(p[1] for p in prof) / n)

    def P(a, p):
        return (a, p[0], p[1]) if axis == "x" else (p[0], a, p[1])

    ctr = P((a0 + a1) / 2, pc)
    for i in range(n):
        p, q = prof[i], prof[(i + 1) % n]
        c = cols[i] if cols else col
        if c is None:
            continue
        mb.face([P(a0, p), P(a1, p), P(a1, q), P(a0, q)], c, away=ctr)
    if cap0:
        mb.face([P(a0, p) for p in prof], capcol or col, away=ctr)
    if cap1:
        mb.face([P(a1, p) for p in prof], capcol or col, away=ctr)


def cylH(mb, axis, c1, cz, a0, a1, r, n, col, cap=None, caps=(True, True)):
    # lying cylinder along x (c1 is y) or along y (c1 is x)
    ring = [(c1 + r * math.cos(2 * math.pi * i / n), cz + r * math.sin(2 * math.pi * i / n)) for i in range(n)]

    def P(a, p):
        return (a, p[0], p[1]) if axis == "x" else (p[0], a, p[1])

    ctr = P((a0 + a1) / 2, (c1, cz))
    for i in range(n):
        j = (i + 1) % n
        mb.face([P(a0, ring[i]), P(a0, ring[j]), P(a1, ring[j]), P(a1, ring[i])], col, away=ctr)
    if caps[0]:
        mb.face([P(a0, p) for p in ring], cap or col, away=ctr)
    if caps[1]:
        mb.face([P(a1, p) for p in ring], cap or col, away=ctr)


def beam(mb, p0, p1, w, col):
    # square bar between two points, open ends
    a, b = Vector(p0), Vector(p1)
    d = (b - a).normalized()
    up = Vector((0, 0, 1)) if abs(d.z) < 0.9 else Vector((1, 0, 0))
    s = d.cross(up).normalized() * (w / 2)
    t = d.cross(s).normalized() * (w / 2)
    ctr = (a + b) / 2
    cs = [s + t, s - t, -s - t, -s + t]
    for i in range(4):
        c0, c1 = cs[i], cs[(i + 1) % 4]
        mb.face([a + c0, b + c0, b + c1, a + c1], col, away=ctr)


def leg(mb, p0, p1, w, col):
    # leaning post with level ends, open ends
    h = w / 2
    cn = ((-1, -1), (1, -1), (1, 1), (-1, 1))
    a = [(p0[0] + dx * h, p0[1] + dy * h, p0[2]) for dx, dy in cn]
    b = [(p1[0] + dx * h, p1[1] + dy * h, p1[2]) for dx, dy in cn]
    c = ((p0[0] + p1[0]) / 2, (p0[1] + p1[1]) / 2, (p0[2] + p1[2]) / 2)
    for i in range(4):
        j = (i + 1) % 4
        mb.face([a[i], a[j], b[j], b[i]], col, away=c)


def frustum(mb, cx, cy, hx0, hy0, z0, hx1, hy1, z1, col, top=None):
    a = [(cx - hx0, cy - hy0, z0), (cx + hx0, cy - hy0, z0), (cx + hx0, cy + hy0, z0), (cx - hx0, cy + hy0, z0)]
    b = [(cx - hx1, cy - hy1, z1), (cx + hx1, cy - hy1, z1), (cx + hx1, cy + hy1, z1), (cx - hx1, cy + hy1, z1)]
    c = (cx, cy, (z0 + z1) / 2)
    for i in range(4):
        j = (i + 1) % 4
        mb.face([a[i], a[j], b[j], b[i]], col, away=c)
    if top is not False:
        mb.face(b, top or col, hint=(0, 0, 1))


def hoop(mb, cx, cy, z0, z1, r0, r1, n, col, top=None, bot=None, inner=False):
    for i in range(n):
        t0 = 2 * math.pi * i / n
        t1 = 2 * math.pi * (i + 1) / n
        tm = (t0 + t1) / 2
        a0 = (cx + r0 * math.cos(t0), cy + r0 * math.sin(t0))
        a1 = (cx + r0 * math.cos(t1), cy + r0 * math.sin(t1))
        b0 = (cx + r1 * math.cos(t0), cy + r1 * math.sin(t0))
        b1 = (cx + r1 * math.cos(t1), cy + r1 * math.sin(t1))
        mb.face([(b0[0], b0[1], z0), (b1[0], b1[1], z0), (b1[0], b1[1], z1), (b0[0], b0[1], z1)], col, hint=(math.cos(tm), math.sin(tm), 0))
        mb.face([(a0[0], a0[1], z1), (a1[0], a1[1], z1), (b1[0], b1[1], z1), (b0[0], b0[1], z1)], top or col, hint=(0, 0, 1))
        mb.face([(a0[0], a0[1], z0), (a1[0], a1[1], z0), (b1[0], b1[1], z0), (b0[0], b0[1], z0)], bot or col, hint=(0, 0, -1))
        if inner:
            mb.face([(a0[0], a0[1], z0), (a1[0], a1[1], z0), (a1[0], a1[1], z1), (a0[0], a0[1], z1)], col, hint=(-math.cos(tm), -math.sin(tm), 0))


def tyres(mb, x, y, z, n):
    for i in range(n):
        r = 0.42 if i % 2 == 0 else 0.4
        cyl(mb, x, y, z + i * 0.26, z + (i + 1) * 0.26, r, r, 8, K["gray_dd"] if i % 2 == 0 else K["tyre"], rot=0.3 * i, bottom=False)
    cyl(mb, x, y, z + n * 0.26, z + n * 0.26 + 0.02, 0.22, 0.22, 8, K["black"], bottom=False)


def warehouse(mb):
    # 24 x 20 x 10: gable to the street, two roller doors
    hx, hy, zt = 11.7, 9.7, 7.5
    b2(mb, -hx, hx, -hy, hy, 0, zt, K["corr_d"], skip=("+z",))
    s0, s1, s2, s3 = [Side(k, 0, 0, hx, hy) for k in range(4)]
    band(mb, 0, 0, hx, hy, 0.2, 6.9, 7.3, K["steel_l"])
    for s in (s1, s3):
        lb(mb, s, -s.ht, s.ht, s.hn, s.hn + 0.3, 0, 0.8, K["conc_d"], top=K["conc"])
        ribs(mb, s, -s.ht + 0.2, s.ht - 0.2, s.hn, 0.12, 0.8, 6.9, 1.0, 0.5, K["corr"])
        for uc in (-6.6, -2.2, 2.2, 6.6):
            lb(mb, s, uc - 1.2, uc + 1.2, s.hn, s.hn + 0.2, 4.6, 5.8, K["glass"], skip=("+z", "-z"))
            lb(mb, s, uc - 1.35, uc + 1.35, s.hn, s.hn + 0.27, 4.42, 4.6, K["steel_l"])
            lb(mb, s, uc - 1.35, uc + 1.35, s.hn, s.hn + 0.27, 5.8, 5.98, K["steel_l"])
    for u0, u1 in ((-hx - 0.3, 6.24), (7.76, hx + 0.3)):
        lb(mb, s2, u0, u1, hy, hy + 0.3, 0, 0.8, K["conc_d"], top=K["conc"])
    ribs(mb, s2, -hx + 0.2, hx - 0.2, hy, 0.12, 0.8, 6.9, 1.0, 0.5, K["corr"])
    lb(mb, s2, 6.4, 7.6, hy, hy + 0.16, 0, 2.3, K["blue"], skip=("+z", "+x", "-x"))
    for u0 in (6.24, 7.6):
        lb(mb, s2, u0, u0 + 0.16, hy, hy + 0.22, 0, 2.46, K["steel_l"])
    lb(mb, s2, 6.4, 7.6, hy, hy + 0.22, 2.3, 2.46, K["steel_l"], skip=("+x", "-x"))

    lb(mb, s0, -hx, hx, hy, hy + 0.25, 5.3, 5.8, K["steel_l"])
    ribs(mb, s0, -hx + 0.2, hx - 0.2, hy, 0.12, 5.8, 6.9, 1.0, 0.5, K["corr"])
    for u0, u1 in ((-hx - 0.3, -8.1), (-2.5, -0.75), (0.75, 2.5), (8.1, hx + 0.3)):
        lb(mb, s0, u0, u1, hy, hy + 0.3, 0, 0.8, K["conc_d"], top=K["conc"])
    for uc in (-5.3, 5.3):
        lb(mb, s0, uc - 2.5, uc + 2.5, hy, hy + 0.1, 0, 4.9, K["gray_l"], skip=("+z", "+x", "-x"))
        for i in range(9):
            z = 0.35 + i * 0.5
            lb(mb, s0, uc - 2.5, uc + 2.5, hy + 0.1, hy + 0.16, z, z + 0.12, K["gray_m"], skip=("+x", "-x"))
        lb(mb, s0, uc - 2.5, uc + 2.5, hy, hy + 0.2, 4.9, 5.3, K["gray_d"], skip=("+x", "-x", "+z"))
        for ja in (uc - 2.75, uc + 2.5):
            lb(mb, s0, ja, ja + 0.25, hy, hy + 0.22, 0, 5.3, K["steel"], skip=("+z",))
            for i in range(3):
                sk = ("-z",) if i == 2 else ("+z", "-z")
                lb(mb, s0, ja - 0.05, ja + 0.3, hy, hy + 0.3, i * 0.4, (i + 1) * 0.4, K["hz_y"] if i % 2 == 0 else K["hz_k"], skip=sk)
    lb(mb, s0, -0.6, 0.6, hy, hy + 0.12, 0, 2.3, K["blue"], skip=("+z", "+x", "-x"))
    for u0 in (-0.75, 0.6):
        lb(mb, s0, u0, u0 + 0.15, hy, hy + 0.18, 0, 2.45, K["steel_l"])
    lb(mb, s0, -0.6, 0.6, hy, hy + 0.18, 2.3, 2.45, K["steel_l"], skip=("+x", "-x"))
    lb(mb, s0, -0.3, 0.3, hy, hy + 0.3, 2.75, 2.9, K["gray_dd"], bot=K["lamp"])
    ribs(mb, s0, -2.4, -0.9, hy, 0.12, 0.8, 5.3, 0.75, 0.4, K["corr"])
    ribs(mb, s0, 0.9, 2.4, hy, 0.12, 0.8, 5.3, 0.75, 0.4, K["corr"])
    ribs(mb, s0, -hx + 0.1, -8.2, hy, 0.12, 0.8, 5.3, 1.1, 0.5, K["corr"])
    ribs(mb, s0, 8.2, hx - 0.1, hy, 0.12, 0.8, 5.3, 1.1, 0.5, K["corr"])

    for sg in (1, -1):
        mb.face([(-hx, sg * hy, zt), (hx, sg * hy, zt), (0, sg * hy, 9.3)], K["corr_d"], hint=(0, sg, 0))
    b2(mb, -0.9, 0.9, hy, hy + 0.15, 7.75, 8.65, K["gray_d"], skip=("-y",))
    for i in range(3):
        z = 7.85 + i * 0.27
        b2(mb, -0.8, 0.8, hy + 0.15, hy + 0.22, z, z + 0.13, K["gray_l"], skip=("-y",))
    for sg in (-1, 1):
        prof = [(sg * 12.0, 7.35), (0.0, 9.15), (0.0, 9.4), (sg * 12.0, 7.6)]
        prism(mb, "y", prof, -10.0, 10.0, K["roof"], cols=[K["roof_d"], None, K["roof"], K["steel_l"]], capcol=K["steel_l"])
    b2(mb, -0.35, 0.35, -9.9, 9.9, 9.3, 9.5, K["steel_l"], skip=("-z",))
    for yc in (-6.0, 0.0, 6.0):
        b2(mb, -0.7, 0.7, yc - 0.9, yc + 0.9, 9.25, 9.75, K["gray_l"], skip=("-z", "+z"))
        b2(mb, -0.95, 0.95, yc - 1.15, yc + 1.15, 9.75, 10.0, K["gray_d"], top=K["gray_m"])


def hideout(mb):
    # 26 x 22 x 9: backstreet chop shop, bay with a half-raised roller door
    cy, hx, hy = -0.65, 12.7, 10.05
    yf = cy + hy
    b2(mb, -hx, hx, cy - hy, yf, 0, 7.4, K["brick_d"], top=K["roof_d"])
    s0, s1, s2, s3 = [Side(k, 0, cy, hx, hy) for k in range(4)]
    band(mb, 0, cy, hx, hy, 0.2, 6.9, 7.4, K["conc"], notop=True)
    parapet(mb, 0, cy, hx + 0.2, hy + 0.2, 0, 7.4, 0.6, 0.4, K["conc"], K["conc_l"])
    for s in (s1, s3):
        lb(mb, s, -s.ht, s.ht, s.hn, s.hn + 0.3, 0, 0.9, K["conc_d"], top=K["conc"])
        for uc in (-8.4, -2.8, 2.8, 8.4):
            lb(mb, s, uc - 0.5, uc + 0.5, s.hn, s.hn + 0.2, 0.9, 6.9, K["brick"], skip=("+z", "-z"))
        for uc in (-5.6, 0.0, 5.6):
            win(mb, s, uc, 4.3, 5.5, 2.0, s.hn, 0.16, 0.14, K["conc"], K["glass"], mull=0.1)
    for u0, u1 in ((-hx - 0.3, -0.98), (0.98, hx + 0.3)):
        lb(mb, s2, u0, u1, hy, hy + 0.3, 0, 0.9, K["conc_d"], top=K["conc"])
    for uc in (-9.5, -3.2, 3.2, 9.5):
        lb(mb, s2, uc - 0.5, uc + 0.5, hy, hy + 0.2, 0.9, 6.9, K["brick"], skip=("+z", "-z"))
    for uc in (-6.35, 6.35):
        win(mb, s2, uc, 4.3, 5.5, 2.0, hy, 0.16, 0.14, K["conc"], K["glass"], mull=0.1)
    lb(mb, s2, -0.8, 0.8, hy, hy + 0.14, 0, 2.4, K["steel"], skip=("+z", "+x", "-x"))
    for u0 in (-0.98, 0.8):
        lb(mb, s2, u0, u0 + 0.18, hy, hy + 0.22, 0, 2.58, K["conc"])
    lb(mb, s2, -0.8, 0.8, hy, hy + 0.22, 2.4, 2.58, K["conc"], skip=("+x", "-x"))

    # open bay: dark inside, a stripped car on stands, tool chest, door stopped halfway
    lq(mb, s0, -10.5, -0.5, hy + 0.05, 0, 5.0, K["black"])
    lb(mb, s0, -10.2, -8.5, hy + 0.05, hy + 0.3, 0, 1.05, K["drum_r"], top=K["gray_d"])
    for u0 in (-6.9, -3.4):
        lb(mb, s0, u0, u0 + 0.5, hy + 0.05, hy + 0.26, 0, 0.6, K["gray_d"], skip=("+z",))
    lb(mb, s0, -7.3, -2.5, hy + 0.05, hy + 0.32, 0.6, 1.3, K["wine"])
    lb(mb, s0, -6.3, -3.7, hy + 0.05, hy + 0.28, 1.3, 1.9, K["glass"], skip=("-z",))
    lb(mb, s0, -10.5, -0.5, hy, hy + 0.22, 2.6, 5.0, K["steel"], skip=("+x", "-x", "+z"))
    lb(mb, s0, -10.5, -0.5, hy, hy + 0.3, 2.42, 2.6, K["hz_y"], skip=("+x", "-x"))
    for i in range(4):
        z = 2.95 + i * 0.5
        lb(mb, s0, -10.5, -0.5, hy + 0.22, hy + 0.28, z, z + 0.12, K["gray_m"], skip=("+x", "-x"))
    for u0 in (-10.9, -0.5):
        lb(mb, s0, u0, u0 + 0.4, hy, hy + 0.4, 0, 5.0, K["conc"], skip=("+z",))
    lb(mb, s0, -10.9, -0.1, hy, hy + 0.5, 5.0, 5.6, K["gray_d"], top=K["gray_m"])
    lb(mb, s0, -10.9, 0.2, hy, hy + 0.12, 5.78, 5.93, K["neon_m"])
    lb(mb, s0, 0.05, 0.2, hy, hy + 0.12, 2.0, 5.78, K["neon_m"], skip=("+z",))

    lb(mb, s0, 3.0, 7.4, hy, hy + 0.12, 0, 3.6, K["rust"], skip=("+x", "-x", "+z"))
    for i in range(6):
        z = 0.4 + i * 0.55
        lb(mb, s0, 3.0, 7.4, hy + 0.12, hy + 0.17, z, z + 0.12, K["oxide"], skip=("+x", "-x"))
    for u0 in (2.75, 7.4):
        lb(mb, s0, u0, u0 + 0.25, hy, hy + 0.25, 0, 3.6, K["conc"], skip=("+z",))
    lb(mb, s0, 2.75, 7.65, hy, hy + 0.3, 3.6, 4.0, K["conc"])
    lb(mb, s0, 4.9, 5.5, hy, hy + 0.35, 4.3, 4.45, K["gray_dd"], bot=K["lamp"])
    win(mb, s0, 10.2, 2.4, 3.6, 2.2, hy, 0.16, 0.14, K["conc"], K["glass"], mull=0.1)
    for u0 in (-hx, hx - 0.8):
        lb(mb, s0, u0, u0 + 0.8, hy, hy + 0.2, 0, 6.9, K["brick"], skip=("+z",))
    cyl(mb, 11.5, yf + 0.32, 0, 6.9, 0.11, 0.11, 6, K["gray_d"], bottom=False)

    # forecourt: tyre stacks and oil drums
    b2(mb, -13, 13, yf, 11.0, 0, 0.12, K["conc_d"], top=K["conc"], skip=("-y",))
    tyres(mb, 1.0, 10.3, 0.12, 4)
    tyres(mb, 1.95, 10.4, 0.12, 2)
    tyres(mb, 11.6, 10.35, 0.12, 3)
    for x, y, c in ((8.6, 10.3, "drum_b"), (9.3, 10.5, "drum_r"), (9.5, 9.85, "drum_y")):
        cyl(mb, x, y, 0.12, 1.0, 0.3, 0.3, 10, K[c], top=K["gray_d"], bottom=False)

    b2(mb, -9.5, -6.5, -6.0, -3.5, 7.4, 8.3, K["gray_l"], top=K["roof"], skip=("-z",))
    b2(mb, 6.0, 7.0, -8.0, -7.0, 7.4, 8.75, K["brick"], skip=("-z", "+z"))
    b2(mb, 5.85, 7.15, -8.15, -6.85, 8.75, 9.0, K["conc_d"], top=K["gray_dd"])
    for y0 in (-3.0, 1.5):
        prism(mb, "x", [(y0, 7.4), (y0 + 3.0, 7.4), (y0 + 3.0, 8.6)], -4.0, 5.0, K["gray_l"], cols=[None, K["glassb"], K["roof"]])


def row_house(mb):
    # 10 x 14 x 12: three storeys over a raised ground floor, stoop and bay window
    cy, hx, hy = -0.9, 4.8, 5.9
    yf = cy + hy
    b2(mb, -hx, hx, cy - hy, yf, 0, 10.5, K["brick"], top=K["roof_d"])
    s0, s1, s2, s3 = [Side(k, 0, cy, hx, hy) for k in range(4)]
    band(mb, 0, cy, hx, hy, 0.12, 0, 1.1, K["stone_d"], top=K["stone"])
    for z in (4.3, 7.4):
        band(mb, 0, cy, hx, hy, 0.08, z, z + 0.2, K["cream"])
    band(mb, 0, cy, hx, hy, 0.2, 10.0, 10.5, K["cream_l"], notop=True)
    parapet(mb, 0, cy, hx + 0.2, hy + 0.2, 0, 10.5, 0.5, 0.3, K["cream_l"], K["stone_d"])
    for i in range(8):
        u = -4.2 + i * 1.2
        lb(mb, s0, u - 0.14, u + 0.14, hy, hy + 0.16, 9.72, 10.0, K["cream"], skip=("+z",))

    b2(mb, 1.5, 3.5, yf, 5.9, 0, 1.2, K["stone"], top=K["conc_l"], skip=("-y", "+x", "-x"))
    for i in (1, 2, 3):
        b2(mb, 1.5, 3.5, 5.9 + (i - 1) * 1.1 / 3, 5.9 + i * 1.1 / 3, 0, 1.2 - 0.3 * i, K["stone"], top=K["conc_l"],
           skip=("-y", "+x", "-x"))
    for x0 in (1.25, 3.5):
        prism(mb, "x", [(4.95, 0), (7.0, 0), (7.0, 0.55), (5.9, 1.65), (4.95, 1.65)], x0, x0 + 0.25, K["stone_d"])
    lb(mb, s0, 1.9, 3.1, hy, hy + 0.1, 1.2, 3.5, K["door_g"], skip=("-z", "+x", "-x", "+z"))
    for z0, z1 in ((1.45, 2.1), (2.5, 3.3)):
        lb(mb, s0, 2.1, 2.75, hy + 0.1, hy + 0.13, z0, z1, K["panel_g"])
    lb(mb, s0, 2.84, 2.96, hy + 0.1, hy + 0.16, 2.25, 2.37, K["gold"])
    lb(mb, s0, 1.9, 3.1, hy, hy + 0.14, 3.5, 3.62, K["cream_l"], skip=("+x", "-x"))
    lq(mb, s0, 1.9, 3.1, hy + 0.03, 3.62, 4.0, K["glass"])
    for u0 in (1.65, 3.1):
        lb(mb, s0, u0, u0 + 0.25, hy, hy + 0.2, 1.2, 4.0, K["cream_l"], skip=("-z", "+z"))
    lb(mb, s0, 1.5, 3.5, hy, hy + 0.45, 4.0, 4.3, K["cream_l"], top=K["stone_d"])

    bay = ccw([(-3.9, 4.9), (0.1, 4.9), (-0.5, 6.0), (-3.3, 6.0)])
    glass = inset_poly(bay, 0.08)
    pprism(mb, bay, 0, 1.9, K["stone"], top=K["stone_d"])
    pprism(mb, glass, 1.9, 3.7, K["glass"], bottom=False)
    pprism(mb, bay, 3.7, 5.0, K["cream_l"])
    pprism(mb, glass, 5.0, 6.8, K["glass"], bottom=False)
    pprism(mb, bay, 6.8, 7.3, K["cream_l"], top=K["stone_d"])
    pprism(mb, inset_poly(bay, 0.2), 7.3, 7.55, K["roof_d"], bottom=False)
    for x in (-3.3, -0.5):
        b2(mb, x - 0.09, x + 0.09, 5.9, 6.07, 1.9, 6.8, K["cream_l"], skip=("+z", "-z"))
    b2(mb, -1.97, -1.83, 5.9, 6.05, 1.9, 6.8, K["cream_l"], skip=("+z", "-z", "-y"))

    win(mb, s0, 2.5, 5.2, 6.8, 1.3, hy, 0.15, 0.14, K["cream_l"], K["glass"], mull=0.08)
    win(mb, s0, -1.9, 8.2, 9.5, 2.4, hy, 0.15, 0.14, K["cream_l"], K["glass"], mull=0.08)
    win(mb, s0, 2.5, 8.2, 9.5, 1.3, hy, 0.15, 0.14, K["cream_l"], K["glass"], mull=0.08)
    for s in (s1, s3):
        for z in (2.0, 5.2, 8.2):
            for uc in (-2.6, 2.6):
                win2(mb, s, uc, z, z + 1.4, 1.1, s.hn, K["glass"], K["cream"])
    lb(mb, s3, 3.5, 4.7, hx, hx + 0.2, 1.1, 10.0, K["brick_d"], skip=("+z", "-z"))
    for z in (5.2, 8.2):
        for uc in (-2.4, 2.4):
            win2(mb, s2, uc, z, z + 1.4, 1.4, hy, K["glass"], K["cream"])
    win2(mb, s2, -2.4, 2.0, 3.4, 1.4, hy, K["glass"], K["cream"])
    lb(mb, s2, 1.8, 3.0, hy, hy + 0.18, 0, 2.3, K["door"], skip=("+z",))
    lb(mb, s2, 1.6, 3.2, hy, hy + 0.2, 2.3, 2.45, K["cream"])

    b2(mb, 3.3, 4.3, -5.6, -4.6, 10.5, 11.6, K["brick_d"], skip=("-z", "+z"))
    b2(mb, 3.2, 4.4, -5.7, -4.5, 11.6, 11.78, K["stone_d"])
    for dx in (-0.25, 0.25):
        cyl(mb, 3.8 + dx, -5.1, 11.78, 12.0, 0.17, 0.15, 6, K["terra"], top=K["dark"], bottom=False)
    b2(mb, -2.5, -1.0, -3.5, -2.0, 10.5, 10.95, K["gray_l"], top=K["roof"], skip=("-z",))


def corner_shop(mb):
    # 12 x 12 x 8: shop under a striped awning, flat above
    cy, hx, hy = -0.6, 5.7, 5.1
    yf = cy + hy
    b2(mb, -hx, hx, cy - hy, yf, 0, 7.0, K["cream"], top=K["roof_d"])
    s0, s1, s2, s3 = [Side(k, 0, cy, hx, hy) for k in range(4)]
    band(mb, 0, cy, hx, hy, 0.25, 3.9, 4.08, K["cream_l"])
    band(mb, 0, cy, hx, hy, 0.3, 6.55, 7.0, K["cream_l"], notop=True)
    parapet(mb, 0, cy, hx + 0.3, hy + 0.3, 0, 7.0, 0.5, 0.35, K["cream_l"], K["stone_d"])
    lb(mb, s0, -hx - 0.15, hx + 0.15, hy, hy + 0.15, 3.3, 3.9, K["navy"], skip=("+z",))
    for s in (s1, s3):
        lb(mb, s, -s.ht, s.ht, s.hn, s.hn + 0.15, 3.3, 3.9, K["navy"], skip=("+z",))

    for sg in (-1, 1):
        uc = sg * 3.05
        win(mb, s0, uc, 0.7, 3.0, 4.3, hy, 0.18, 0.15, K["door_g"], K["glassb"], mull=0.1)
        lb(mb, s0, uc - 2.3, uc + 2.3, hy, hy + 0.14, 0, 0.55, K["stone_d"], skip=("+z",))
        a, b = sorted((sg * 0.6, sg * 0.75))
        lb(mb, s0, a, b, hy, hy + 0.18, 0, 3.15, K["door_g"])
    lb(mb, s0, -0.6, 0.6, hy, hy + 0.08, 0, 2.5, K["door_g"], skip=("+x", "-x", "+z"))
    lq(mb, s0, -0.42, 0.42, hy + 0.11, 0.9, 2.25, K["glassb"])
    lb(mb, s0, 0.44, 0.5, hy + 0.08, hy + 0.16, 1.1, 1.5, K["gold"])
    lb(mb, s0, -0.6, 0.6, hy, hy + 0.18, 2.5, 2.62, K["door_g"], skip=("+x", "-x"))
    lq(mb, s0, -0.6, 0.6, hy + 0.03, 2.62, 3.0, K["glassb"])
    lb(mb, s0, -0.6, 0.6, hy, hy + 0.18, 3.0, 3.15, K["door_g"], skip=("+x", "-x"))
    prof = [(hy, 3.3), (hy + 1.5, 2.72), (hy + 1.5, 2.45), (hy, 3.03)]
    for i in range(10):
        lextrude(mb, s0, prof, -5.5 + i * 1.1, -5.5 + (i + 1) * 1.1, K["red"] if i % 2 == 0 else K["cream_l"],
                 capl=(i == 0), capr=(i == 9))
    crates = ((K["orange"], K["green"], K["red"]), (K["yellow"], K["red"], K["leaf2"]))
    for sg in (-1, 1):
        x0, x1 = sorted((sg * 1.3, sg * 4.7))
        b2(mb, x0, x1, yf + 0.2, yf + 0.62, 0, 0.85, K["wood"], top=K["wood_l"])
        b2(mb, x0, x1, yf + 0.62, yf + 1.05, 0, 0.5, K["wood"], top=K["wood_l"], skip=("-y",))
        for i in range(3):
            xa = x0 + 0.1 + i * 1.1
            b2(mb, xa, xa + 1.0, yf + 0.26, yf + 0.58, 0.85, 0.99, crates[0][(i + (sg > 0)) % 3], skip=("-z",))
            b2(mb, xa, xa + 1.0, yf + 0.68, yf + 1.0, 0.5, 0.64, crates[1][(i + (sg > 0)) % 3], skip=("-z",))

    for uc in (-3.5, 0.0, 3.5):
        win(mb, s0, uc, 4.85, 6.2, 1.5, hy, 0.16, 0.13, K["white"], K["glass"], mull=0.08)
    lb(mb, s0, -1.0, 1.0, hy, hy + 0.4, 4.42, 4.68, K["terra"], top=K["hedge_t"])
    for s, sg in ((s1, 1), (s3, -1)):
        uc = sg * 2.6
        win(mb, s, uc, 0.7, 3.0, 3.4, s.hn, 0.18, 0.15, K["door_g"], K["glassb"], mull=0.1)
        lb(mb, s, uc - 1.85, uc + 1.85, s.hn, s.hn + 0.14, 0, 0.55, K["stone_d"], skip=("+z",))
        for u2 in (-2.5, 2.5):
            win(mb, s, u2, 4.85, 6.2, 1.3, s.hn, 0.16, 0.13, K["white"], K["glass"])
    lb(mb, s2, 1.9, 3.1, hy, hy + 0.1, 0, 2.3, K["door"], skip=("+z",))
    lb(mb, s2, 1.75, 3.25, hy, hy + 0.14, 2.3, 2.45, K["white"])
    for uc in (-2.5, 2.5):
        win2(mb, s2, uc, 4.85, 6.2, 1.3, hy, K["glass"], K["white"])
    win2(mb, s2, -2.5, 1.4, 2.6, 1.3, hy, K["glass"], K["white"])

    b2(mb, -4.0, -2.0, -4.5, -2.3, 7.0, 7.85, K["cream_l"], skip=("-z", "+z"))
    b2(mb, -4.15, -1.85, -4.65, -2.15, 7.85, 8.0, K["stone_d"], top=K["roof"])
    b2(mb, 1.5, 3.2, -1.5, -0.2, 7.0, 7.6, K["gray_l"], top=K["roof"], skip=("-z",))


def bank(mb):
    # 24 x 18 x 14: podium, steps, six-column portico with pediment, copper dome
    cy, hx, hy, zp = -2.0, 11.2, 6.4, 1.2
    b2(mb, -12, 12, -9, 6.4, 0, zp, K["stone_d"], top=K["stone"])
    b2(mb, -hx, hx, cy - hy, cy + hy, zp, 10.6, K["stone"], top=K["roof_d"], skip=("-z",))
    s0, s1, s2, s3 = [Side(k, 0, cy, hx, hy) for k in range(4)]
    band(mb, 0, cy, hx, hy, 0.25, 9.2, 10.2, K["marble"], notop=True)
    band(mb, 0, cy, hx, hy, 0.5, 10.2, 10.6, K["marble_l"], notop=True)
    parapet(mb, 0, cy, hx + 0.5, hy + 0.5, 0, 10.6, 0.6, 0.5, K["marble"], K["marble_l"])

    for i in (1, 2, 3):
        b2(mb, -7.5, 7.5, 6.4 + (i - 1) * 2.6 / 3, 6.4 + i * 2.6 / 3, 0, zp - 0.3 * i, K["stone"], top=K["marble"],
           skip=("-y", "+x", "-x"))
    for sg in (-1, 1):
        x0, x1 = sorted((sg * 7.5, sg * 9.6))
        b2(mb, x0, x1, 6.4, 9.0, 0, 1.7, K["stone_d"], top=K["stone"])
        cyl(mb, sg * 8.55, 7.7, 1.7, 2.7, 0.14, 0.1, 6, K["gray_dd"], bottom=False)
        blob(mb, sg * 8.55, 7.7, 2.95, 0.32, 0.32, 0.3, 6, [-60, 0, 60], [K["lamp"]])
    for x in (-9.5, -5.7, -1.9, 1.9, 5.7, 9.5):
        b2(mb, x - 0.7, x + 0.7, 4.9, 6.3, zp, zp + 0.25, K["stone"])
        cyl(mb, x, 5.6, zp + 0.25, 8.7, 0.52, 0.44, 10, K["marble_l"], bottom=False)
        b2(mb, x - 0.65, x + 0.65, 4.95, 6.25, 8.7, 9.0, K["marble"], skip=("+z",))
    b2(mb, -10.5, 10.5, 4.5, 6.45, 9.0, 10.15, K["marble"], skip=("+z", "-y"))
    b2(mb, -11.0, 11.0, 4.5, 6.9, 10.15, 10.6, K["marble_l"], skip=("+z", "-y"))
    prism(mb, "y", [(-11.0, 10.6), (11.0, 10.6), (0.0, 12.7)], 4.5, 6.9, K["marble_l"], cols=[None, K["roof_d"], K["roof_d"]])
    mb.face([(-8.2, 6.94, 10.95), (8.2, 6.94, 10.95), (0, 6.94, 12.3)], K["stone_d"], hint=(0, 1, 0))
    mb.face([(0.5 * math.cos(2 * math.pi * i / 10), 6.98, 11.5 + 0.5 * math.sin(2 * math.pi * i / 10)) for i in range(10)],
            K["gold"], hint=(0, 1, 0))

    # heavy bronze door, plain panels
    lb(mb, s0, -1.5, 1.5, hy, hy + 0.12, zp, 6.0, K["bronze"], skip=("+x", "-x", "+z"))
    for sg in (-1, 1):
        a, b = sorted((sg * 0.2, sg * 1.3))
        for z0, z1 in ((1.6, 2.9), (3.1, 4.4), (4.6, 5.7)):
            lb(mb, s0, a, b, hy + 0.12, hy + 0.17, z0, z1, K["bronze_l"])
        a, b = sorted((sg * 0.05, sg * 0.13))
        lb(mb, s0, a, b, hy + 0.12, hy + 0.24, 3.45, 4.05, K["gold"])
        a, b = sorted((sg * 1.5, sg * 2.05))
        lb(mb, s0, a, b, hy, hy + 0.3, zp, 6.6, K["marble"], skip=("+z",))
        a, b = sorted((sg * 2.05, sg * (hx + 0.2)))
        lb(mb, s0, a, b, hy, hy + 0.2, zp, 1.9, K["stone_d"], top=K["stone"])
    lb(mb, s0, -1.5, 1.5, hy, hy + 0.15, 6.0, 6.6, K["door"], skip=("+x", "-x", "+z"))
    lb(mb, s0, -2.3, 2.3, hy, hy + 0.42, 6.6, 7.1, K["marble_l"])
    for uc in (-7.6, -3.8, 3.8, 7.6):
        win(mb, s0, uc, 3.0, 7.2, 1.6, hy, 0.2, 0.2, K["marble"], K["glass"], mull=0.12)
    for s in (s1, s3):
        lb(mb, s, -s.ht, s.ht, s.hn, s.hn + 0.2, zp, 1.9, K["stone_d"], top=K["stone"])
        for uc in (-5.9, -1.97, 1.97, 5.9):
            lb(mb, s, uc - 0.45, uc + 0.45, s.hn, s.hn + 0.2, 1.9, 9.2, K["marble"], skip=("+z", "-z"))
        for uc in (-3.93, 0.0, 3.93):
            win(mb, s, uc, 3.2, 7.4, 1.5, s.hn, 0.2, 0.18, K["marble"], K["glass"], mull=0.1)
    lb(mb, s2, -hx - 0.2, hx + 0.2, hy, hy + 0.2, zp, 1.9, K["stone_d"], top=K["stone"])
    for uc in (-10.5, -6.3, -2.1, 2.1, 6.3, 10.5):
        lb(mb, s2, uc - 0.45, uc + 0.45, hy, hy + 0.2, 1.9, 9.2, K["marble"], skip=("+z", "-z"))
    for uc in (-8.4, -4.2, 4.2, 8.4):
        win2(mb, s2, uc, 3.2, 7.4, 1.5, hy, K["glass"], K["marble"])
    lb(mb, s2, -0.8, 0.8, hy, hy + 0.26, zp, 3.6, K["gray_dd"], skip=("+z",))
    lb(mb, s2, -1.0, 1.0, hy, hy + 0.3, 3.6, 3.8, K["marble"])

    b2(mb, -5.5, 5.5, -7.0, 1.0, 10.6, 11.5, K["stone"], top=K["roof_d"], skip=("-z",))
    cyl(mb, 0, -3.0, 11.5, 12.2, 3.6, 3.6, 12, K["marble"], top=K["marble_l"], bottom=False)
    blob(mb, 0, -3.0, 12.2, 3.3, 3.3, 1.55, 12, [0, 32, 58, 78], [K["copper"], K["copper"], K["copper_d"]])
    zd = 12.2 + 1.55 * math.sin(math.radians(78))
    cyl(mb, 0, -3.0, zd - 0.02, 13.85, 0.4, 0.4, 8, K["gold"], bottom=False)
    cyl(mb, 0, -3.0, 13.85, 14.0, 0.22, 0.0, 8, K["gold"], bottom=False)


def gas_station(mb):
    # 18 x 12 x 6: canopy on two pump islands, kiosk behind
    b2(mb, -8.94, 8.94, -1.14, 5.94, 5.2, 6.0, K["white"], top=K["roof_d"])
    band(mb, 0, 2.4, 8.94, 3.54, 0.06, 5.48, 5.8, K["red"])
    for x in (-4.3, 4.3):
        for y in (0.6, 4.4):
            b2(mb, x - 0.9, x + 0.9, y - 0.35, y + 0.35, 5.13, 5.2, K["gray_l"], bot=K["lamp"], skip=("+z",))
    for cx in (-4.3, 4.3):
        pprism(mb, octa(cx, 2.6, 2.7, 0.7, 0.35), 0, 0.2, K["conc_l"], top=K["conc"])
        b2(mb, cx - 0.2, cx + 0.2, 2.4, 2.8, 0.2, 5.2, K["white"], skip=("+z", "-z"))
        b2(mb, cx - 0.3, cx + 0.3, 2.3, 2.9, 0.2, 1.0, K["red"], skip=("-z",))
        for px in (cx - 1.35, cx + 1.35):
            b2(mb, px - 0.4, px + 0.4, 2.32, 2.88, 0.2, 1.7, K["white"], skip=("-z", "+z"))
            b2(mb, px - 0.45, px + 0.45, 2.27, 2.93, 1.7, 1.92, K["red"])
            b2(mb, px - 0.28, px + 0.28, 2.88, 2.91, 1.1, 1.58, K["door"], skip=("-y",))
            b2(mb, px - 0.28, px + 0.28, 2.29, 2.32, 1.1, 1.58, K["door"], skip=("+y",))
            b2(mb, px - 0.1, px + 0.1, 2.88, 2.96, 0.55, 0.95, K["gray_dd"], skip=("-y",))
        for bx in (cx - 2.35, cx + 2.35):
            cyl(mb, bx, 2.6, 0.2, 1.0, 0.09, 0.09, 6, K["yellow"], bottom=False)

    kx, ky0, ky1 = 5.5, -5.75, -2.0
    hk = (ky1 - ky0) / 2
    b2(mb, -kx, kx, ky0, ky1, 0, 3.3, K["white"], skip=("+z",))
    b2(mb, -5.9, 5.9, -6.0, -1.5, 3.3, 3.6, K["red"], top=K["roof_d"], bot=K["white"])
    k0, k1, k2, k3 = [Side(k, 0, (ky0 + ky1) / 2, kx, hk) for k in range(4)]
    win(mb, k0, -2.0, 0.7, 2.6, 5.6, hk, 0.15, 0.14, K["gray_d"], K["glassb"], mull=0.1)
    lb(mb, k0, -4.94, 0.94, hk, hk + 0.1, 0, 0.56, K["gray_m"], skip=("+z",))
    lb(mb, k0, 1.6, 2.8, hk, hk + 0.06, 0, 2.4, K["glassb"], skip=("+z", "+x", "-x"))
    for u0 in (1.46, 2.8):
        lb(mb, k0, u0, u0 + 0.14, hk, hk + 0.15, 0, 2.54, K["gray_d"])
    lb(mb, k0, 1.6, 2.8, hk, hk + 0.15, 2.4, 2.54, K["gray_d"], skip=("+x", "-x"))
    b2(mb, 3.6, 5.0, ky1, ky1 + 0.6, 0, 1.0, K["white"], top=K["sky"], skip=("-y",))
    for s in (k1, k3):
        win2(mb, s, 0.0, 1.3, 2.4, 1.6, s.hn, K["glass"], K["gray_m"])
    lb(mb, k2, 3.0, 4.2, hk, hk + 0.08, 0, 2.2, K["gray_d"], skip=("+z",))
    b2(mb, -3.5, -1.5, -5.2, -3.6, 3.6, 4.2, K["gray_l"], top=K["roof_d"], skip=("-z",))
    b2(mb, 7.0, 7.6, -3.8, -3.3, 0, 1.4, K["sky"], top=K["gray_d"])
    b2(mb, 7.1, 7.5, -3.3, -3.27, 0.8, 1.2, K["door"], skip=("-y",))
    cyl(mb, -6.7, -2.6, 0, 0.9, 0.3, 0.3, 8, K["gray_d"], top=K["dark"], bottom=False)


def midrise(mb):
    # 22 x 22 x 24: seven-storey apartment block, balconies to the street, stair house on the roof
    cy, hx, hy = -0.6, 10.6, 10.0
    yf = cy + hy
    zg, fh, nf = 3.6, 2.9, 6
    zt = zg + fh * nf
    b2(mb, -hx, hx, cy - hy, yf, 0, zt, K["cream"], skip=("+z",))
    s0, s1, s2, s3 = [Side(k, 0, cy, hx, hy) for k in range(4)]
    band(mb, 0, cy, hx, hy, 0.15, 0, zg, K["brick"], top=K["brick_d"])
    b2(mb, -11, 11, cy - hy - 0.4, yf + 0.4, zt, zt + 0.4, K["sand"], top=K["roof"])
    parapet(mb, 0, cy, 11.0, hy + 0.4, 0, zt + 0.4, 0.6, 0.35, K["cream_l"], K["stone_d"])

    lb(mb, s0, -1.3, 1.3, hy, hy + 0.25, zg, zt, K["terra"], skip=("+z",))
    for f in range(nf):
        z = zg + f * fh
        lq(mb, s0, -0.55, 0.55, hy + 0.28, z + 1.0, z + 2.3, K["glass"])
        zs = z + 0.05
        for sg in (-1, 1):
            u0, u1 = sorted((sg * 2.4, sg * 9.2))
            um = (u0 + u1) / 2
            lb(mb, s0, u0, u1, hy, hy + 1.6, z - 0.17, zs, K["conc"], top=K["conc_l"])
            lb(mb, s0, u0, u1, hy + 1.48, hy + 1.6, zs, zs + 1.0, K["sand"], top=K["stone_d"], skip=("-z",), full=True)
            lb(mb, s0, u0, u0 + 0.12, hy, hy + 1.48, zs, zs + 1.0, K["sand"], top=K["stone_d"], skip=("-z",))
            lb(mb, s0, u1 - 0.12, u1, hy, hy + 1.48, zs, zs + 1.0, K["sand"], top=K["stone_d"], skip=("-z",))
            lq(mb, s0, um - sg * 2.3 - 0.8, um - sg * 2.3 + 0.8, hy + 0.03, zs, zs + 2.2, K["glass"])
            lq(mb, s0, um + sg * 1.4 - 0.9, um + sg * 1.4 + 0.9, hy + 0.03, zs + 0.9, zs + 2.2, K["glass"])
    lb(mb, s0, -1.0, 1.0, hy, hy + 0.22, 0, 2.6, K["door"], skip=("+z", "+x", "-x"))
    for u0 in (-0.85, 0.1):
        lq(mb, s0, u0, u0 + 0.75, hy + 0.25, 0.3, 2.4, K["lobby"])
    for u0 in (-1.2, 1.0):
        lb(mb, s0, u0, u0 + 0.2, hy, hy + 0.3, 0, 2.8, K["white"])
    lb(mb, s0, -1.0, 1.0, hy, hy + 0.3, 2.6, 2.8, K["white"], skip=("+x", "-x"))
    lb(mb, s0, -2.0, 2.0, hy, hy + 1.4, 2.9, 3.1, K["terra"], top=K["terra_d"])
    for uc in (-5.8, 5.8):
        win2(mb, s0, uc, 1.2, 2.7, 3.0, hy + 0.15, K["glass"], K["stone"])

    for s in (s1, s3, s2):
        ucs = (-8.0, -4.0, 0.0, 4.0, 8.0) if s is s2 else (-7.2, -2.6, 2.6, 7.2)
        for f in range(nf):
            z = zg + f * fh
            if f:
                lb(mb, s, -s.ht, s.ht, s.hn, s.hn + 0.08, z - 0.1, z + 0.1, K["sand"])
            for uc in ucs:
                win2(mb, s, uc, z + 0.95, z + 2.25, 1.7, s.hn, K["glass"], K["cream_l"])
        if s is not s2:
            lb(mb, s, -0.6, 0.6, s.hn, s.hn + 0.12, zg, zt, K["terra"], skip=("+z",))
            for uc in (-6.0, 6.0):
                win2(mb, s, uc, 1.3, 2.7, 2.2, s.hn + 0.15, K["glass"], K["stone"])
    lb(mb, s2, -0.9, 0.9, hy, hy + 0.22, 0, 2.4, K["door"], skip=("+z",))
    lb(mb, s2, -8.0, -4.0, hy, hy + 0.22, 0, 2.8, K["gray_m"], skip=("+z",))
    for i in range(4):
        z = 0.4 + i * 0.6
        lb(mb, s2, -8.0, -4.0, hy + 0.22, hy + 0.27, z, z + 0.12, K["gray_d"], skip=("+x", "-x"))
    for uc in (4.0, 8.0):
        win2(mb, s2, uc, 1.3, 2.7, 2.2, hy + 0.15, K["glass"], K["stone"])

    zr = zt + 0.4
    b2(mb, -4.5, 0.5, -5.0, -0.5, zr, 23.6, K["cream_l"], skip=("-z", "+z"))
    b2(mb, -4.8, 0.8, -5.3, -0.2, 23.6, 24.0, K["terra"], top=K["roof_d"])
    b2(mb, -2.6, -1.4, -0.5, -0.42, zr, zr + 2.0, K["door"], skip=("-y", "-z"))
    b2(mb, 4.4, 6.6, -6.6, -4.4, zr, zr + 0.5, K["gray_d"], skip=("-z",))
    cyl(mb, 5.5, -5.5, zr + 0.5, zr + 2.0, 1.2, 1.2, 10, K["gray_l"], bottom=False)
    cyl(mb, 5.5, -5.5, zr + 2.0, zr + 2.4, 1.25, 0.15, 10, K["gray_d"], bcol=K["gray_m"])
    b2(mb, 3.5, 6.0, 2.0, 4.0, zr, zr + 0.8, K["gray_l"], top=K["roof_d"], skip=("-z",))
    b2(mb, -7.5, -5.5, 3.0, 5.5, zr, zr + 0.7, K["gray_m"], top=K["roof_d"], skip=("-z",))


def kiosk(mb):
    # 3 x 3 x 3: news and snack kiosk, hatch to the street; coloured blocks only
    yf = 0.85
    b2(mb, -1.32, 1.32, -1.42, 0.92, 0, 0.12, K["gray_d"])
    b2(mb, -1.25, 1.25, -1.35, yf, 0.12, 2.45, K["door_g"], skip=("+z", "-z"))
    b2(mb, -1.5, 1.5, -1.5, 1.5, 2.45, 2.62, K["cream_l"], top=K["kiosk_g"])
    frustum(mb, 0, 0, 1.3, 1.3, 2.62, 0.45, 0.45, 2.9, K["kiosk_g"])
    b2(mb, -0.3, 0.3, -0.3, 0.3, 2.9, 3.0, K["cream_l"], skip=("-z",))
    mb.face([(-1.0, yf + 0.02, 1.05), (1.0, yf + 0.02, 1.05), (1.0, yf + 0.02, 2.15), (-1.0, yf + 0.02, 2.15)], K["dark"], hint=(0, 1, 0))
    b2(mb, -1.15, 1.15, yf, yf + 0.4, 0.95, 1.05, K["wood_l"], bot=K["wood"], skip=("-y",))
    for x0 in (-1.12, 1.0):
        b2(mb, x0, x0 + 0.12, yf, yf + 0.07, 1.05, 2.27, K["cream_l"], skip=("-y", "-z"))
    b2(mb, -1.0, 1.0, yf, yf + 0.07, 2.15, 2.27, K["cream_l"], skip=("-y", "+x", "-x"))
    snack = (K["red"], K["sun"], K["sky"], K["pink"], K["orange"])
    for r, z in enumerate((1.12, 1.62)):
        for i in range(4):
            x = -0.86 + i * 0.46
            b2(mb, x, x + 0.34, yf + 0.02, yf + 0.055, z, z + 0.3, snack[(i + 2 * r) % 5], skip=("-y",))
    mags = (K["sky"], K["cream_l"], K["pink"], K["sun"])
    for i in range(4):
        x = -1.0 + i * 0.52
        b2(mb, x, x + 0.42, yf, yf + 0.05, 0.3, 0.86, mags[i], skip=("-y",))
    for i in range(6):
        x0 = -1.5 + i * 0.5
        sk = ["+z"] + ([] if i == 0 else ["-x"]) + ([] if i == 5 else ["+x"])
        b2(mb, x0, x0 + 0.5, 1.43, 1.5, 2.22, 2.45, K["red"] if i % 2 == 0 else K["cream_l"], skip=sk)
    b2(mb, 1.25, 1.3, -0.95, 0.45, 0.7, 2.0, K["cream_l"], skip=("-x",))
    b2(mb, 1.3, 1.33, -0.85, -0.2, 0.8, 1.9, K["sky"], skip=("-x",))
    b2(mb, 1.3, 1.33, -0.1, 0.35, 0.8, 1.9, K["pink"], skip=("-x",))
    b2(mb, -1.3, -1.25, -0.95, 0.45, 1.2, 2.0, K["kiosk_g"], skip=("+x",))
    b2(mb, -0.45, 0.45, -1.4, -1.35, 0.12, 2.1, K["kiosk_g"], skip=("+y", "-z"))
    b2(mb, 0.25, 0.33, -1.44, -1.4, 1.0, 1.2, K["gold"], skip=("+y",))


def bus_stop(mb):
    # 4 x 1.6 x 3: open side +Y
    for x in (-1.9, 1.9):
        b2(mb, x - 0.06, x + 0.06, -0.76, -0.64, 0, 2.76, K["gray_d"], skip=("+z",))
        b2(mb, x - 0.06, x + 0.06, 0.5, 0.62, 0, 2.9, K["gray_d"], skip=("+z",))
    b2(mb, -1.84, 1.84, -0.72, -0.68, 0.3, 2.4, K["glassb"], skip=("+x", "-x", "+z", "-z"))
    for z0 in (0.18, 2.4):
        b2(mb, -1.84, 1.84, -0.74, -0.66, z0, z0 + 0.12, K["gray_d"], skip=("+x", "-x"))
    b2(mb, -1.92, -1.88, -0.64, 0.2, 0.3, 2.4, K["glassb"], skip=("-y", "+z", "-z"))
    for z0 in (0.18, 2.4):
        b2(mb, -1.94, -1.86, -0.64, 0.2, z0, z0 + 0.12, K["gray_d"], skip=("-y",))
    b2(mb, 1.84, 1.96, -0.64, 0.5, 0.25, 2.55, K["gray_dd"], skip=("-y", "+y"))
    for x0, x1, sk in ((1.96, 1.985, "-x"), (1.815, 1.84, "+x")):
        b2(mb, x0, x1, -0.52, 0.38, 0.4, 1.5, K["copper"], skip=(sk, "+z"))
        b2(mb, x0, x1, -0.52, 0.38, 1.5, 2.4, K["sun"], skip=(sk, "-z"))
    prism(mb, "x", [(-0.8, 2.7), (0.8, 2.85), (0.8, 3.0), (-0.8, 2.85)], -2.0, 2.0, K["blue"],
          cols=[K["gray_l"], K["blue"], K["gray_m"], K["blue"]])
    b2(mb, -1.3, 1.3, -0.6, -0.16, 0.44, 0.5, K["wood"], top=K["wood_l"])
    for x in (-1.0, 1.0):
        b2(mb, x - 0.05, x + 0.05, -0.56, -0.2, 0, 0.44, K["gray_dd"], skip=("+z",))
    b2(mb, -1.3, 1.3, -0.65, -0.61, 0.72, 0.92, K["wood"], top=K["wood_l"])


def hydrant(mb):
    # 0.5 x 0.5 x 0.9: outlets to +Y and both sides
    prof = [(0, 0), (0.25, 0), (0.25, 0.06), (0.14, 0.1), (0.13, 0.58), (0.18, 0.6), (0.18, 0.67), (0.11, 0.8), (0.05, 0.84),
            (0.05, 0.9), (0, 0.9)]
    cols = [K["gray_d"], K["gray_d"], K["gray_d"], K["hyd"], K["hyd"], K["red"], K["hyd"], K["hyd"], K["gray_l"], K["gray_l"]]
    revolve(mb, prof, 8, cols)
    cylH(mb, "y", 0, 0.4, 0.08, 0.25, 0.075, 6, K["hyd"], cap=K["gray_l"], caps=(False, True))
    cylH(mb, "x", 0, 0.4, 0.08, 0.24, 0.055, 6, K["hyd"], cap=K["gray_l"], caps=(False, True))
    cylH(mb, "x", 0, 0.4, -0.24, -0.08, 0.055, 6, K["hyd"], cap=K["gray_l"], caps=(True, False))


def dumpster(mb):
    # 2 x 1.2 x 1.4: lid hinged at the back
    prism(mb, "x", [(-0.46, 0.2), (0.46, 0.2), (0.57, 1.02), (-0.57, 1.02)], -0.92, 0.92, K["bin"],
          cols=[K["bin_d"], K["bin"], None, K["bin"]])
    b2(mb, -0.96, 0.96, -0.6, 0.6, 1.0, 1.08, K["bin_d"], skip=("+z",))
    prism(mb, "x", [(-0.6, 1.08), (0.6, 1.08), (0.6, 1.16), (-0.2, 1.4), (-0.6, 1.34)], -1.0, 1.0, K["gray_dd"],
          cols=[K["gray_dd"], K["gray_dd"], K["gray_d"], K["gray_d"], K["gray_dd"]])
    for sg in (-1, 1):
        x0, x1 = sorted((sg * 0.92, sg * 1.0))
        b2(mb, x0, x1, -0.3, 0.3, 0.6, 0.82, K["bin_d"], skip=("-x" if sg > 0 else "+x",))
    yt = 0.46 + 0.11 * 0.8 / 0.82
    for xc in (-0.45, 0.45):
        prism(mb, "x", [(0.46, 0.2), (0.49, 0.2), (yt + 0.03, 1.0), (yt, 1.0)], xc - 0.05, xc + 0.05, K["bin_d"],
              cols=[K["bin_d"], K["bin_d"], None, None])
    for sx in (-1, 1):
        for sy in (-1, 1):
            xa, xb = sorted((sx * 0.7, sx * 0.78))
            cylH(mb, "x", sy * 0.36, 0.1, xa, xb, 0.1, 8, K["tyre"], cap=K["gray_m"])
            b2(mb, xa - 0.02, xb + 0.02, sy * 0.36 - 0.03, sy * 0.36 + 0.03, 0.1, 0.2, K["gray_d"], skip=("+z", "-z"))


def billboard(mb):
    # 8 x 1 x 9: picture to +Y, abstract colour fields only
    for i, x in enumerate((-2.4, 2.4)):
        b2(mb, x - 0.22, x + 0.22, -0.5, -0.06, 0, 8.6, K["gray_d"], top=K["gray_m"])
        b2(mb, x - 0.45, x + 0.45, -0.48, 0.3, 0, 0.3, K["conc"], top=K["conc_l"])
        yb = -0.24 if i == 0 else -0.36
        beam(mb, (x, yb, 0.5), (-x, yb, 4.0), 0.12, K["gray_d"])
    b2(mb, -4, 4, -0.06, 0.1, 4.3, 8.8, K["gray_dd"])

    def pic(pts, y, col):
        mb.face([(p[0], y, p[1]) for p in pts], col, hint=(0, 1, 0))

    pic([(-3.85, 4.45), (3.85, 4.45), (3.85, 8.65), (-3.85, 8.65)], 0.13, K["sky"])
    pic([(-1.4 + 1.5 * math.cos(2 * math.pi * i / 16), 6.9 + 1.5 * math.sin(2 * math.pi * i / 16)) for i in range(16)], 0.16, K["sun"])
    pic([(-3.85, 4.45), (3.85, 4.45), (3.85, 5.9), (1.5, 6.4), (-3.85, 5.2)], 0.19, K["pink"])
    pic([(0.6, 4.45), (3.85, 4.45), (3.85, 7.3)], 0.22, K["violet"])
    for x, z, c in ((2.3, 7.75, "white"), (3.0, 7.75, "sun"), (3.0, 8.05, "white")):
        pic([(x, z), (x + 0.5, z), (x + 0.5, z + 0.22), (x, z + 0.22)], 0.16, K[c])
    b2(mb, -4, 4, 0.1, 0.27, 8.65, 8.8, K["gray_l"], skip=("-y",))
    b2(mb, -4, 4, 0.1, 0.27, 4.3, 4.45, K["gray_l"], skip=("-y",))
    for x0 in (-4.0, 3.85):
        b2(mb, x0, x0 + 0.15, 0.1, 0.27, 4.45, 8.65, K["gray_l"], skip=("-y", "+z", "-z"))
    b2(mb, -4, 4, -0.06, 0.5, 4.18, 4.3, K["gray_m"], top=K["gray_d"])
    for x in (-3.9, -1.95, 0.0, 1.95, 3.9):
        b2(mb, x - 0.03, x + 0.03, 0.44, 0.5, 4.3, 5.1, K["gray_d"], skip=("+z", "-z"))
    b2(mb, -4, 4, 0.43, 0.5, 5.1, 5.16, K["gray_d"])
    for x in (-2.6, 0.0, 2.6):
        b2(mb, x - 0.04, x + 0.04, 0.0, 0.08, 8.8, 8.98, K["gray_d"], skip=("-z",))
        b2(mb, x - 0.04, x + 0.04, 0.08, 0.3, 8.9, 8.98, K["gray_d"], skip=("-y", "+y"))
        b2(mb, x - 0.3, x + 0.3, 0.3, 0.5, 8.86, 9.0, K["gray_dd"], bot=K["lamp"])
    for z in (5.3, 7.7):
        b2(mb, -3.8, 3.8, -0.2, -0.06, z, z + 0.2, K["gray_d"], skip=("+y",))


def container(mb):
    # 6 x 2.5 x 2.6: long side to the street, doors on +X
    fr, body, rib = K["rust"], K["cont"], K["cont_l"]
    b2(mb, -3, 3, -1.25, 1.25, 0, 0.16, fr)
    b2(mb, -3, 3, -1.25, 1.25, 2.46, 2.6, fr, top=body)
    for sx in (-1, 1):
        for sy in (-1, 1):
            x0, x1 = sorted((sx * 2.86, sx * 3.0))
            y0, y1 = sorted((sy * 1.11, sy * 1.25))
            b2(mb, x0, x1, y0, y1, 0.16, 2.46, fr, skip=("+z", "-z"))
    b2(mb, -2.93, 2.93, -1.18, 1.18, 0.16, 2.46, body, skip=("+z", "-z"))
    s0, s1, s2, s3 = [Side(k, 0, 0, 2.93, 1.18) for k in range(4)]
    for s in (s0, s2):
        ribs(mb, s, -2.8, 2.8, s.hn, 0.05, 0.16, 2.46, 0.4, 0.2, rib)
    ribs(mb, s1, -1.05, 1.05, s1.hn, 0.05, 0.16, 2.46, 0.42, 0.21, rib)
    for u0, u1 in ((-1.08, -0.02), (0.02, 1.08)):
        lb(mb, s3, u0, u1, s3.hn, s3.hn + 0.02, 0.2, 2.42, rib)
    for u in (-0.8, -0.3, 0.3, 0.8):
        lb(mb, s3, u - 0.025, u + 0.025, s3.hn + 0.02, s3.hn + 0.045, 0.2, 2.42, K["metal_l"])
    for u in (-0.3, 0.3):
        lb(mb, s3, u - 0.12, u + 0.12, s3.hn + 0.02, s3.hn + 0.07, 1.1, 1.18, K["gray_d"])


def tunnel_portal(mb):
    # 18 x 6 x 10: escape exit, arched mouth in a concrete wall, hazard blocks round the opening
    a, zs, rise, fw = 5.0, 4.0, 2.2, 0.8
    yb, yw, yf, yi = -3.0, 2.2, 3.0, -2.6
    n = 11
    arc = [(a * math.cos(math.pi * i / n), zs + rise * math.sin(math.pi * i / n)) for i in range(n + 1)]
    out = [((a + fw) * math.cos(math.pi * i / n), zs + (rise + fw) * math.sin(math.pi * i / n)) for i in range(n + 1)]
    b2(mb, -9, 9, yb, yw, 0, 8.6, K["conc"], top=K["conc_l"], skip=("+y",))
    for sg in (-1, 1):
        x0, x1 = sorted((sg * a, sg * 9.0))
        mb.face([(x0, yw, 0), (x1, yw, 0), (x1, yw, 8.6), (x0, yw, 8.6)], K["conc"], hint=(0, 1, 0))
        mb.face([(sg * a, yw, 0), (sg * a, yi, 0), (sg * a, yi, zs), (sg * a, yw, zs)], K["dark2"], hint=(-sg, 0, 0))
        x0, x1 = sorted((sg * a, sg * (a + fw)))
        for k in range(5):
            b2(mb, x0, x1, yw, yf, k * 0.8, (k + 1) * 0.8, K["hz_k"] if k % 2 == 0 else K["hz_y"], skip=("-y", "+z", "-z"))
    for i in range(n):
        p, q = arc[i], arc[i + 1]
        mb.face([(p[0], yw, p[1]), (q[0], yw, q[1]), (q[0], yw, 8.6), (p[0], yw, 8.6)], K["conc"], hint=(0, 1, 0))
        xm, zm = (p[0] + q[0]) / 2, (p[1] + q[1]) / 2
        mb.face([(p[0], yw, p[1]), (q[0], yw, q[1]), (q[0], yi, q[1]), (p[0], yi, p[1])], K["dark2"], hint=(-xm, 0, 2.0 - zm))
        col = K["hz_y"] if i % 2 == 0 else K["hz_k"]
        prism(mb, "y", [p, q, out[i + 1], out[i]], yw, yf, col, cols=[col, None, col, None], cap0=False)
    mb.face([(a, yi, 0)] + [(p[0], yi, p[1]) for p in arc] + [(-a, yi, 0)], K["black"], hint=(0, 1, 0))
    zc = arc[n // 2][1]
    for y in (1.2, -0.2, -1.6):
        b2(mb, -0.3, 0.3, y - 0.1, y + 0.1, zc - 0.1, zc + 0.02, K["lamp"], skip=("+z",))

    b2(mb, -9, 9, yw, yw + 0.25, 8.2, 8.6, K["conc_l"], skip=("-y",))
    for x in (-7.6, 7.6):
        b2(mb, x - 0.5, x + 0.5, yw, yw + 0.35, 0, 8.2, K["conc_d"], skip=("-y",))
    b2(mb, -6.2, 6.2, yb, yw, 8.6, 9.5, K["conc"], skip=("-z", "+z"))
    b2(mb, -6.6, 6.6, yb, yw + 0.3, 9.5, 10.0, K["conc_l"])
    for x in (-2.4, 2.4):
        b2(mb, x - 0.5, x + 0.5, yw, yw + 0.3, 7.35, 7.6, K["gray_dd"], bot=K["lamp"], skip=("-y",))


def water_tower(mb):
    # 6 x 6 x 14: steel tank on four braced legs
    def lp(z):
        return 2.6 - 0.75 * z / 8.2

    g = K["gray_d"]
    for sx in (-1, 1):
        for sy in (-1, 1):
            leg(mb, (sx * 2.6, sy * 2.6, 0), (sx * lp(8.2), sy * lp(8.2), 8.2), 0.3, g)
            b2(mb, sx * 2.6 - 0.35, sx * 2.6 + 0.35, sy * 2.6 - 0.35, sy * 2.6 + 0.35, 0, 0.3, K["conc"], top=K["conc_l"])
    for z in (2.8, 5.5):
        p = lp(z)
        for sg in (-1, 1):
            b2(mb, -p, p, sg * p - 0.08, sg * p + 0.08, z - 0.08, z + 0.08, g, skip=("+x", "-x"))
            b2(mb, sg * p - 0.08, sg * p + 0.08, -p + 0.08, p - 0.08, z - 0.08, z + 0.08, g, skip=("+y", "-y"))
    lv = (0.3, 2.8, 5.5)
    for k in range(2):
        z0, z1 = lv[k], lv[k + 1]
        p0, p1 = lp(z0), lp(z1)
        d = 1 if k == 0 else -1
        beam(mb, (-d * p0, p0, z0), (d * p1, p1, z1), 0.1, g)
        beam(mb, (d * p0, -p0, z0), (-d * p1, -p1, z1), 0.1, g)
        beam(mb, (p0, d * p0, z0), (p1, -d * p1, z1), 0.1, g)
        beam(mb, (-p0, -d * p0, z0), (-p1, d * p1, z1), 0.1, g)
    cyl(mb, 0, 0, 0, 7.5, 0.3, 0.3, 8, K["gray_m"], bottom=False)
    cyl(mb, 0, 0, 7.4, 8.2, 1.3, 2.75, 12, K["steel"])
    cyl(mb, 0, 0, 8.2, 12.0, 2.75, 2.75, 12, K["tank"], bottom=False)
    cyl(mb, 0, 0, 12.0, 13.5, 2.95, 0.3, 12, K["oxide"], bcol=K["steel"])
    cyl(mb, 0, 0, 13.5, 13.75, 0.4, 0.4, 8, K["gray_d"])
    cyl(mb, 0, 0, 13.75, 14.0, 0.07, 0.07, 6, K["gray_dd"], bottom=False)
    for z in (9.3, 10.9):
        hoop(mb, 0, 0, z, z + 0.2, 2.75, 2.83, 12, K["steel"])
    hoop(mb, 0, 0, 8.05, 8.2, 2.75, 3.0, 12, K["gray_dd"], top=g)
    hoop(mb, 0, 0, 9.05, 9.12, 2.93, 3.0, 12, g, inner=True)
    for i in range(6):
        t = math.radians(60 * i)
        x, y = 2.96 * math.cos(t), 2.96 * math.sin(t)
        b2(mb, x - 0.03, x + 0.03, y - 0.03, y + 0.03, 8.2, 9.05, g, skip=("+z", "-z"))
    for x0 in (-0.24, 0.19):
        b2(mb, x0, x0 + 0.05, 2.86, 2.92, 0, 9.1, K["gray_dd"])
    for i in range(11):
        z = 0.5 + i * 0.8
        b2(mb, -0.19, 0.19, 2.87, 2.91, z, z + 0.05, K["gray_dd"], skip=("+x", "-x"))
    for z in (2.8, 5.5):
        b2(mb, -0.03, 0.03, lp(z), 2.86, z - 0.03, z + 0.03, K["gray_dd"], skip=("+y", "-y"))


def planter(mb):
    # 3 x 1.2 x 0.8
    a = [(-1.36, -0.47, 0), (1.36, -0.47, 0), (1.36, 0.47, 0), (-1.36, 0.47, 0)]
    b = [(-1.5, -0.6, 0.36), (1.5, -0.6, 0.36), (1.5, 0.6, 0.36), (-1.5, 0.6, 0.36)]
    for i in range(4):
        j = (i + 1) % 4
        mb.face([a[i], a[j], b[j], b[i]], K["conc"], away=(0, 0, 0.18))
    outer = [(p[0], p[1]) for p in b]
    inner = inset_poly(outer, 0.1)
    ring_wall(mb, outer, inner, 0.36, 0.48, K["conc_l"], K["white"], K["conc_d"])
    mb.face([(p[0], p[1], 0.43) for p in inner], K["soil"], hint=(0, 0, 1))
    g = [K["hedge"], K["hedge_m"], K["hedge_t"]]
    s75 = math.sin(math.radians(75))
    for cx, cz, top, rot in ((-0.85, 0.47, 0.73, 0.4), (0.0, 0.5, 0.8, 0.0), (0.85, 0.47, 0.75, 0.2)):
        blob(mb, cx, 0, cz, 0.5, 0.4, (top - cz) / s75, 8, [-30, 15, 50, 75], g, rot=rot)


# key, builder, (X width, Y depth, Z height), z planes where downward faces are left out
PARTS = [
    ("CityGenWarehouse", warehouse, (24, 20, 10), (0.0,)),
    ("CityGenHideout", hideout, (26, 22, 9), (0.0,)),
    ("CityGenRowHouse", row_house, (10, 14, 12), (0.0,)),
    ("CityGenCornerShop", corner_shop, (12, 12, 8), (0.0,)),
    ("CityGenBank", bank, (24, 18, 14), (0.0, 1.2)),
    ("CityGenGasStation", gas_station, (18, 12, 6), (0.0,)),
    ("CityGenMidrise", midrise, (22, 22, 24), (0.0,)),
    ("CityGenKiosk", kiosk, (3, 3, 3), (0.0,)),
    ("CityGenBusStop", bus_stop, (4, 1.6, 3), (0.0,)),
    ("CityGenHydrant", hydrant, (0.5, 0.5, 0.9), (0.0,)),
    ("CityGenDumpster", dumpster, (2, 1.2, 1.4), (0.0,)),
    ("CityGenBillboard", billboard, (8, 1, 9), (0.0,)),
    ("CityGenContainer", container, (6, 2.5, 2.6), (0.0,)),
    ("CityGenTunnelPortal", tunnel_portal, (18, 6, 10), (0.0,)),
    ("CityGenWaterTower", water_tower, (6, 6, 14), (0.0,)),
    ("CityGenPlanter", planter, (3, 1.2, 0.8), (0.0,)),
]


def _clip(subj, clip):
    out = subj
    n = len(clip)
    for i in range(n):
        a, b = clip[i], clip[(i + 1) % n]
        ex, ey = b[0] - a[0], b[1] - a[1]
        inp, out = out, []
        if not inp:
            break
        for j in range(len(inp)):
            p, q = inp[j], inp[(j + 1) % len(inp)]
            sp = ex * (p[1] - a[1]) - ey * (p[0] - a[0])
            sq = ex * (q[1] - a[1]) - ey * (q[0] - a[0])
            if sp >= 0:
                out.append(p)
            if (sp >= 0) != (sq >= 0):
                t = sp / (sp - sq)
                out.append((p[0] + t * (q[0] - p[0]), p[1] + t * (q[1] - p[1])))
    return out


def _area(P):
    return 0.5 * sum(P[i][0] * P[(i + 1) % len(P)][1] - P[(i + 1) % len(P)][0] * P[i][1] for i in range(len(P)))


def coplanar_check(ob, tol=1e-4, near=0.015, min_area=2e-4):
    # faces that look the same way and lie on (or within `near` of) the same plane, with overlapping area: z-fighting
    me = ob.data
    groups = {}
    for p in me.polygons:
        c = (p.normal.x, p.normal.y, p.normal.z)
        if p.normal.length < 0.5:
            continue
        sgn = 1
        for v in c:
            if abs(v) > 1e-3:
                sgn = -1 if v < 0 else 1
                break
        groups.setdefault(tuple(round(sgn * v, 3) + 0.0 for v in c), []).append((p, sgn))
    same, close, concave = [], [], 0
    for key, items in groups.items():
        nrm = Vector(key).normalized()
        ax = nrm.cross(Vector((0, 0, 1)))
        if ax.length < 1e-6:
            ax = Vector((1, 0, 0))
        ax.normalize()
        ay = nrm.cross(ax)
        polys = []
        for p, sgn in items:
            pts3 = [me.vertices[i].co for i in p.vertices]
            d = sum(nrm.dot(q) for q in pts3) / len(pts3)
            pts = [(q.dot(ax), q.dot(ay)) for q in pts3]
            if _area(pts) < 0:
                pts.reverse()
            m = len(pts)
            for i in range(m):
                a, b, c = pts[i], pts[(i + 1) % m], pts[(i + 2) % m]
                if (b[0] - a[0]) * (c[1] - b[1]) - (b[1] - a[1]) * (c[0] - b[0]) < -1e-6:
                    concave += 1
                    break
            xs = [q[0] for q in pts]
            ys = [q[1] for q in pts]
            polys.append((d, sgn, pts, (min(xs), max(xs), min(ys), max(ys))))
        polys.sort(key=lambda t: t[0])
        for i in range(len(polys)):
            di, si, pi, bi = polys[i]
            for j in range(i + 1, len(polys)):
                dj, sj, pj, bj = polys[j]
                if dj - di >= near:
                    break
                if si != sj or bi[1] <= bj[0] or bj[1] <= bi[0] or bi[3] <= bj[2] or bj[3] <= bi[2]:
                    continue
                inter = _clip(pi, pj)
                if len(inter) < 3:
                    continue
                ar = abs(_area(inter))
                if ar <= min_area:
                    continue
                cx = sum(q[0] for q in inter) / len(inter)
                cy = sum(q[1] for q in inter) / len(inter)
                at = ax * cx + ay * cy + nrm * di
                rec = {"area": round(ar, 4), "at": [round(v, 3) for v in at], "normal": [v * si for v in key], "gap": round(dj - di, 4)}
                (same if dj - di < tol else close).append(rec)
    same.sort(key=lambda r: -r["area"])
    close.sort(key=lambda r: -r["area"])
    return {"coplanar_overlaps": len(same), "near_coplanar_overlaps": len(close), "concave_faces": concave,
            "examples": same[:6] + close[:4]}


def main():
    A.new_scene()
    load_palette()
    only = [k.strip() for k in os.environ.get("CITYGEN_KEYS", "").split(",") if k.strip()]
    bad = [k for k in only if k not in [p[0] for p in PARTS]]
    if bad:
        raise RuntimeError("unknown keys: " + ", ".join(bad))
    objs = []
    extra = {}
    for key, fn, dims, hide in PARTS:
        if only and key not in only:
            continue
        mb = CMB(hide)
        fn(mb)
        ob = mb.build(key)
        vs = ob.data.vertices
        extra[key] = coplanar_check(ob)
        extra[key]["raw_min"] = [round(min(v.co[i] for v in vs), 4) for i in range(3)]
        extra[key]["raw_max"] = [round(max(v.co[i] for v in vs), 4) for i in range(3)]
        raw = T.fit(ob, dims)
        objs.append((key, ob, dims, raw))
    x = 0.0
    for key, ob, dims, raw in objs:
        x += dims[0] / 2
        ob.location = (x, 0, dims[2] / 2)
        x += dims[0] / 2 + 8
    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    new_cells = A.save_palette() if only else A.finish(OUT_BLEND)
    T.export_all(objs)
    rep = []
    for key, ob, dims, raw in objs:
        tris, uv_ok, outp = T.check_mesh(ob)
        d = [round(ob.dimensions[i], 4) for i in range(3)]
        fbx = os.path.join(OUT_FBX, key + ".fbx")
        r = {"key": key, "target": list(dims), "unity_size_whd": [dims[0], dims[2], dims[1]], "measured": d,
             "raw_before_fit": [round(v, 3) for v in raw],
             "raw_dev_pct": [round((raw[i] / dims[i] - 1) * 100, 2) for i in range(3)],
             "tris": tris, "uv_in_cells": uv_ok, "normals_outward_pct": outp,
             "materials": [m.name for m in ob.data.materials],
             "fbx_bytes": os.path.getsize(fbx) if os.path.exists(fbx) else 0}
        r.update(extra[key])
        rep.append(r)
        print("PART %-22s tris %5d  raw %s  dev%% %s  coplanar %d  near %d  concave %d  fbx %d" % (
            key, tris, r["raw_before_fit"], r["raw_dev_pct"], r["coplanar_overlaps"], r["near_coplanar_overlaps"],
            r["concave_faces"], r["fbx_bytes"]))
    if only and os.path.exists(OUT_REPORT):
        with open(OUT_REPORT, encoding="utf-8") as f:
            old = json.load(f)
        got = {r["key"]: r for r in rep}
        merged = [got.pop(r["key"], r) for r in old.get("parts", [])]
        rep = merged + list(got.values())
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"new_palette_cells": {k: list(v) for k, v in (new_cells or {}).items()}, "parts": rep}, f, indent=1)
    print("REPORT_WRITTEN", OUT_REPORT)


if __name__ == "__main__":
    main()
