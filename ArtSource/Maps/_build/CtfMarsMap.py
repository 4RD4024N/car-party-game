# Mars Üssü (CAPTURE THE FLAG): a research base in a red canyon basin, the modelled scene of CaptureTheFlagMode's Map_Ctf_Mars
# whole-scene model CtfMarsMap.fbx, root ARENA_CtfMarsMap at the field's centre; Blender (x, y, z) is Unity (-x, z, -y): red's half (Unity -X) is Blender +x
# play floor: an organic 140 x 76 m basin walled by its own cliffs; the two bases stand on 4 m mesas at the ends (pads at |x| = 57), each reached by two ramps
#   along the canyon walls (the north one plated, the south one dirt) and left by its open front edge; a crater with the lander at the middle;
#   the habitat tube along the north wall, a rock arch at the south wall; a dome, tanks, cargo and solar panels as cover on each half
# everything a car can touch is mirrored in x (red and blue get the same field); the scenery beyond the rim is free
# prefixes (PrototypeBuilder.SetupPrefixedObjects + PrototypeBuilder.CtfMars.cs): SOLID_ seen and solid (the ground), COL_ collider only, DECO_ look only, MK_ markers;
#   name parts: _glow_ emissive, _gloss_ glass and foil, _terrain no shadow, _ground / _terrain / _cliff / _rocks the regolith and the bare rock (CarParty/Map Ground),
#   _dish_ turning radar dishes (own pivots), _blink_ blinking lamps
# usage: blender -b --factory-startup -t 4 --python ArtSource/Maps/_build/CtfMarsMap.py
import sys, os, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from CtfMarsPirateKit import *

N_ = "CtfMarsMap"
OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas", N_ + ".fbx")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", N_ + ".blend")
OUT_REPORT = os.path.join(BASE, "ArtSource", "Maps", "_build", N_ + "_report.json")

HX, HY = 70.0, 38.0        # half the field
MESA_Z = 4.0
BASE_A = 57.0              # the pads' |x|
PAD_R = 7.5
RAMP_A0, RAMP_A1, RAMP_Y = 27.0, 45.5, 26.5
TUBE_X, TUBE_Y0, TUBE_Y1 = 15.5, 28.6, 35.4     # the tube's inside
CR = [(9.0, -2.4), (13.5, -1.45), (19.5, 0.3), (24.5, 0.0)]     # the crater: radius, height
SUN_EL, SUN_AZ = math.radians(31.0), math.radians(-24.0)        # the light travels toward +y, a little -x (PrototypeBuilder.CtfMars.cs: 31, 156)

DUST = ["C66A3D", "C46A45", "B5553C", "AD5233"]
DUST_DK = ["9C4F32", "9E402E", "A6402F"]
CAP = ["C48D55", "B07A45", "C46A45"]
STRATA = ["8F4230", "9C4F32", "B5553C", "7A3E30", "C46A45", "AD5233", "C48D55", "9E402E"]
ROCK, ROCK_DK = ["8F4230", "9C4F32", "9A5A3C", "A6402F"], ["6E4330", "7A3E30", "5A4332"]
SCORCH = ["4A4034", "3B322C", "5A4332", "6E4330"]
PAD = ["B9B8B0", "D0CFC8", "9E9E98"]
PAD_DK = "8E8D86"
METAL, METAL_DK, METAL_XDK, METAL_LT = ["8F979F", "9AA1A9", "7C828A"], "5A5F66", "3A3C41", "B6BDC4"
HAB, HAB2, HAB3 = "E6E6EA", "C9CDD2", "D9D9D3"
GLASS, GLASS_DK = "3B4F60", "2A3A47"
SOLAR, SOLAR2, SOLAR_LN = "16223A", "1A2E4D", "2F5E9E"
FOIL = ["D9A441", "E8C547", "C99A12"]
ORANGE, ORANGE_DK = "FF8A1F", "C9661A"
HZ_Y, HZ_K = "F5CC1A", "1F1F24"
RED, RED_LT, BLUE, BLUE_LT = "D62828", "E63C32", "2878F0", "4D99FF"
WARM, WARM2, CYAN = "FFE9A8", "FFE27A", "22E6FF"
TEAL, TYRE = "4AA58E", "232428"

def team(x):
    """Red's half is +x."""
    return (RED, RED_LT) if x > 0 else (BLUE, BLUE_LT)

# ---------------------------------------------------------------- the field's outline and the mesas (all for x >= 0, mirrored)

def outline_half():
    raw, m, e = [], 480, 4.5
    for i in range(m + 1):
        t = -PI / 2 + PI * i / m
        c, s = math.cos(t), math.sin(t)
        w = 1.0 - 0.009 * (1 + math.cos(5 * t + 0.7)) - 0.006 * (1 + math.cos(11 * t + 2.1))
        raw.append((HX * abs(c) ** (2 / e) * w, HY * math.copysign(abs(s) ** (2 / e), s) * w))
    raw[0], raw[-1] = (0.0, raw[0][1]), (0.0, raw[-1][1])
    return resample(raw, 2.0)

def insert_x(half, xq, north):
    """The outline's point at x = xq on its north or south run, made one of its vertices."""
    for i in range(len(half) - 1):
        (x0, y0), (x1, y1) = half[i], half[i + 1]
        if (y0 + y1 > 0) != north or (x0 - xq) * (x1 - xq) > 0 or abs(x1 - x0) < 1e-9:
            continue
        t = (xq - x0) / (x1 - x0)
        p = (xq, y0 + t * (y1 - y0))
        for j in (i, i + 1):
            if 0 < j < len(half) - 1 and math.hypot(half[j][0] - p[0], half[j][1] - p[1]) < 0.6 and half[j] not in PINNED:
                half[j] = p
                PINNED.add(p)
                return p
        half.insert(i + 1, p)
        PINNED.add(p)
        return p
    raise RuntimeError("no outline at x = %s" % xq)

PINNED = set()
HALF = outline_half()

def front_a(y):
    """The mesa's front edge: a prow toward the middle of the field."""
    return 46.0 - 2.2 * math.cos(PI * y / 53.0) + 0.7 * math.sin(0.5 * y + 1.0) + 0.35 * math.sin(1.3 * y)

def ramp_t(a):
    u = max(0.0, min(1.0, (a - RAMP_A0) / (RAMP_A1 - RAMP_A0)))
    return MESA_Z * (u + 0.5 * (sstep(0.0, 1.0, u) - u))

AC_S, AC_N = front_a(-RAMP_Y), front_a(RAMP_Y)
PLATES = 8

def ramp_side(ac, sgn, n):
    """A ramp's open side from its foot up to the mesa's corner, bowed a little toward the field."""
    return [(RAMP_A0 + (ac - RAMP_A0) * k / n, sgn * (RAMP_Y - 1.2 * math.sin(PI * k / n))) for k in range(n + 1)]

def crater_w(x, y):
    t = math.atan2(y, abs(x))
    return 1.0 + 0.06 * math.cos(3 * t) + 0.04 * math.cos(5 * t + 1.0)

def crater(x, y):
    r = math.hypot(x, y) / crater_w(x, y)
    if r <= CR[0][0]:
        return CR[0][1]
    for (r0, z0), (r1, z1) in zip(CR, CR[1:]):
        if r <= r1:
            return z0 + (z1 - z0) * (r - r0) / (r1 - r0)
    return 0.0

def ground(x, y):
    """The low ground: the crater and a little roll, flat under the tube and the plated ramps."""
    a = abs(x)
    r = math.hypot(x, y) / crater_w(x, y)
    fade = sstep(CR[-1][0], CR[-1][0] + 6.0, r)
    fade *= sstep(0.0, 3.0, math.hypot(max(a - TUBE_X, 0.0), max(TUBE_Y0 - 0.5 - y, 0.0)))
    fade *= 1.0 - sstep(19.0, 23.0, y) * sstep(20.0, 24.0, a)
    return crater(x, y) + 0.22 * fbm(a / 8.0, y / 8.0, 5) * fade

def top_at(a, y):
    """A mesa's own height: its ramps by x, the plateau flat."""
    return ramp_t(a) if abs(y) > 24.0 else MESA_Z

def mesa_h(x, y):
    t = top_at(abs(x), y)
    return t + ground(x, y) * (1.0 - sstep(0.0, 1.5, t))

# the plated north ramp's seams reach the outline at vertices of their own; so do the ramps' foot lines
SIDE_S, SIDE_N = ramp_side(AC_S, -1, 16), ramp_side(AC_N, 1, 2 * PLATES)
FOOT_S, FOOT_N = insert_x(HALF, RAMP_A0, False), insert_x(HALF, RAMP_A0, True)
SEAMS = [(SIDE_N[2 * j], insert_x(HALF, SIDE_N[2 * j][0], True)) for j in range(1, PLATES + 1)]
OUTLINE = HALF + [(-x, y) for x, y in reversed(HALF[1:-1])]     # counter-clockwise from the south point
assert area2(OUTLINE) > 0

def mesa_line():
    """The mesa's edge inside the field, south wall to north wall: foot of the south ramp, its side, the front, the north ramp's side, its foot."""
    P = resample([FOOT_S, SIDE_S[0]], 2.0)[:-1] + SIDE_S[:-1]
    P += [(front_a(y), y) for y in [-RAMP_Y + 2 * RAMP_Y * k / 30 for k in range(31)]]
    P += list(reversed(SIDE_N))[1:] + resample([SIDE_N[0], FOOT_N], 2.0)[1:]
    return P

MESA_LINE = mesa_line()
_iS, _iN = HALF.index(FOOT_S), HALF.index(FOOT_N)
MESA_POLY = MESA_LINE + list(reversed(HALF[_iS + 1:_iN]))

def in_mesa(x, y):
    return abs(x) >= RAMP_A0 - 1e-6 and in_poly(abs(x), y, MESA_POLY)

def height(x, y):
    """The ground a car stands on (the mesa's cliffs excepted: those are drawn between their own lines)."""
    return mesa_h(x, y) if in_mesa(x, y) else ground(x, y)

OUT_Z = [mesa_h(x, y) if abs(x) >= RAMP_A0 - 1e-6 else ground(x, y) for x, y in OUTLINE]
OUT_N = normals_closed(OUTLINE)

def outline_sd(x, y):
    return poly_sd(x, y, OUTLINE)

def strata(z, x, y):
    band = int(math.floor((z + 0.7 * vnoise(x / 7.0, y / 7.0, 4) + 40.0) / 0.85))
    return STRATA[(band * 3 + 1) % len(STRATA)]

# ---------------------------------------------------------------- obstacles: a collider prism each, and a footprint the checks read

FOOT = []
COLB = None

def obstacle(poly, z0, z1, mirror=False):
    for sx in ((1, -1) if mirror else (1,)):
        q = ccw([(sx * p[0], p[1]) for p in poly])
        prism(COLB, q, z0, z1, METAL_DK, top=METAL_DK, bottom=METAL_DK)
        FOOT.append(q)

def foot_dist(x, y):
    best = 99.0
    for q in FOOT:
        if in_poly(x, y, q):
            return 0.0
        best = min(best, poly_dist(x, y, q))
    return best

def world_poly(M, poly):
    return [tuple((M @ Vector((p[0], p[1], 0.0)))[:2]) for p in poly]

# ---------------------------------------------------------------- the ground inside the outline: one triangulation between the lines that matter

def build_ground(root):
    P, E, bins = Pts(), [], Bins(6.0)
    out_idx = [P.add(x, y, OUT_Z[i]) for i, (x, y) in enumerate(OUTLINE)]
    bins.add(OUTLINE, closed=True)

    def line(pts, closed=False, tag=None):
        idx, e = P.line(pts, closed)
        E.extend(e)
        bins.add([p[:2] for p in pts], closed, tag)
        return idx

    rnd = random.Random(41)
    line3 = [(x, y, mesa_h(x, y)) for x, y in MESA_LINE]
    tops = [top_at(x, y) for x, y in MESA_LINE]
    keep = [i for i, t in enumerate(tops) if t > 0.15]
    lo, hi = keep[0], keep[-1]
    skirts = []
    for k, (d, f) in enumerate(((0.25, 0.83), (0.8, 0.76), (1.0, 0.45), (1.5, 0.38), (1.75, 0.0))):
        off = L.offset_path(MESA_LINE, d)
        run = []
        for i in range(lo, hi + 1):
            j = 0.85 + 0.3 * vnoise(i * 0.31, 0.0, 9)
            x, y = MESA_LINE[i][0] + (off[i][0] - MESA_LINE[i][0]) * j, MESA_LINE[i][1] + (off[i][1] - MESA_LINE[i][1]) * j
            g = ground(x, y)
            run.append((x, y, g + (line3[i][2] - g) * (f + 0.04 * (vnoise(i * 0.23, k, 11) - 0.5) if f else 0.0)))
        skirts.append(run)
    for sx in (1, -1):
        line([(sx * x, y, z) for x, y, z in line3], tag="mesa")
        for run in skirts:
            line([(sx * x, y, z) for x, y, z in run])
        for (ix, iy), (ox, oy) in SEAMS:
            line([(sx * ix, iy, mesa_h(ix, iy)), (sx * ox, oy, mesa_h(ox, oy))])
        # the pad: rings in the team's colour round a field of concrete wedges
        rings = [[(sx * BASE_A + r * math.cos(2 * PI * i / 32), r * math.sin(2 * PI * i / 32), MESA_Z) for i in range(32)] for r in (PAD_R, 6.6, 3.0, 2.2)]
        for ring in rings:
            line(ring, closed=True)
        for i in range(0, 32, 2):
            line([rings[1][i], rings[2][i]])
    # the crater's rings
    n = 44
    for r, z in CR:
        ring = []
        for i in range(n):
            t = 2 * PI * (i + 0.5) / n
            w = crater_w(math.cos(t), math.sin(t))
            ring.append((r * w * math.cos(t), r * w * math.sin(t), z))
        line(ring, closed=True)
    # the tube's floor plates and its middle line
    xs = [-TUBE_X + 2 * TUBE_X * k / 12 for k in range(13)]
    ys = [TUBE_Y0 - 0.5, 31.75, 32.25, TUBE_Y1]
    for y in ys:
        line([(x, y, 0.0) for x in xs])
    for x in xs:
        line([(x, y, 0.0) for y in ys])

    # the open ground between: jittered points, mirrored
    step = 2.3
    for j in range(int(2 * HY / step) + 1):
        for i in range(int(HX / step) + 1):
            x, y = step * (i + 0.5 + rnd.uniform(-0.3, 0.3)), -HY + step * (j + 0.5 + rnd.uniform(-0.3, 0.3))
            if outline_sd(x, y) > -1.2 or bins.dist(x, y) < 0.9:
                continue
            if math.hypot(x - BASE_A, y) < PAD_R + 0.3 or (x < TUBE_X + 0.4 and y > TUBE_Y0 - 0.9):
                continue
            mesa = in_mesa(x, y)
            if (not mesa and bins.dist(x, y, "mesa") < 2.3) or (mesa and y > 24.0 and x < AC_N + 0.3):
                continue
            for sx in (1, -1):
                P.add(sx * x, y, height(x, y))

    verts, orig, tris, regs = cdt(P.p, E, [out_idx])
    zs = [P.p[o][2] if o is not None else height(v[0], v[1]) for v, o in zip(verts, orig)]
    mb = MB()
    n_tri = 0
    seam_x = [s[0][0] for s in SEAMS]
    for f, reg in zip(tris, regs):
        if 0 not in reg:
            continue
        tri = [Vector((verts[i][0], verts[i][1], zs[i])) for i in f]
        nrm = (tri[1] - tri[0]).cross(tri[2] - tri[0])
        if nrm.length < 1e-9:
            continue
        nrm.normalize()
        c = (tri[0] + tri[1] + tri[2]) / 3
        if mb.face(tri, ground_colour(c.x, c.y, c.z, abs(nrm.z), seam_x), hint=UP):
            n_tri += 1
    return mb.build("SOLID_%s_ground" % N_, parent=root), n_tri

def ground_colour(x, y, z, nz, seam_x):
    a = abs(x)
    ki, kj = int(a * 7.3), int(y * 7.3) + 900
    r = h2(ki, kj, 3)
    pr = math.hypot(a - BASE_A, y)
    if pr < PAD_R:
        if pr > 6.6 or 2.2 < pr < 3.0:
            return team(x)[0]
        if pr <= 2.2:
            return PAD_DK
        wedge = int(math.floor(math.atan2(y, a - BASE_A) / (2 * PI / 16) + 16.0))
        return PAD[0] if wedge % 2 else PAD[1]
    if a < TUBE_X and y > TUBE_Y0 - 0.5:
        k = int((x + TUBE_X) / (2 * TUBE_X / 12))
        if y > TUBE_Y1:
            return METAL_XDK
        if 31.75 < y < 32.25:
            return HZ_Y if k % 2 == 0 else METAL_XDK
        return METAL[2] if (k + (y > 32.0)) % 2 else METAL_DK
    if nz < 0.8:
        return strata(z, a, y)
    if in_mesa(x, y):
        if y > 24.0 and a < AC_N:
            j = sum(1 for s in seam_x if s < a)
            return METAL[0] if j % 2 else METAL[2]
        if y < -24.0 and a < RAMP_A1:
            return ("9A5A3C", "B07A45", "AD5233")[int(r * 2.999)]
        v = fbm(a / 9.0, y / 9.0, 17) + 0.5 * (r - 0.5)
        return CAP[0] if v > 0.22 else CAP[1] if v > -0.12 else "C66A3D" if v > -0.42 else CAP[2]
    rn = math.hypot(x, y) / crater_w(x, y)
    if rn < CR[0][0] + 0.4:
        streak = h2(int(math.atan2(y, a) * 9.0) + 50, int(rn / 3.0), 6)
        return SCORCH[int(streak * 2.999)] if rn < 7.0 or streak > 0.45 else SCORCH[3]
    if rn < CR[2][0]:
        return (DUST_DK + ["8F4230"])[int(r * 3.999)]
    if rn < CR[3][0]:
        return ("C48D55", "C46A45", "C66A3D")[int(r * 2.999)]
    v = fbm(a / 11.0, y / 11.0, 23)
    if v > 0.34:
        return CAP[int(r * 1.999)]
    if v < -0.38:
        return DUST_DK[int(r * 2.999)]
    return DUST[int(r * 3.999)]

# ---------------------------------------------------------------- the canyon wall off the outline, and the land beyond

def rim(x, y):
    return 12.5 + 3.4 * fbm(x / 38.0, y / 38.0, 21) + 2.5 * sstep(52.0, 66.0, abs(x))

# the wall's layers: how far out, how far up (0 the field's edge, 1 the rim); True where a layer's top is a ledge
CLIFF_LV = [(0.0, 0.0, False), (0.35, 0.15, False), (0.55, 0.3, False), (1.5, 0.335, True), (1.75, 0.5, False), (2.0, 0.66, False), (3.0, 0.695, True), (3.25, 0.84, False),
            (3.55, 0.955, False), (5.0, 1.0, True)]
CLIFF_COL = [("8F4230", "7A3E30"), ("9C4F32", "8F4230"), ("C46A45", "C66A3D"), ("B5553C", "AD5233"), ("7A3E30", "8F4230"), ("C48D55", "C46A45"), ("9E402E", "9C4F32"),
             ("AD5233", "B5553C"), ("C66A3D", "C48D55")]
RIM_RING = []
CLIFF_RINGS = []

def build_cliff(root):
    mb = MB()
    n = len(OUTLINE)
    rings = []
    last = len(CLIFF_LV) - 1
    for k, (off, f, _) in enumerate(CLIFF_LV):
        ring = []
        for i, (x, y) in enumerate(OUTLINE):
            lean = 0.7 + 0.85 * vnoise(x / 9.0, y / 9.0, 3)
            o = off * lean * (0.85 + 0.3 * vnoise(x / 5.0, y / 5.0, 10 + k))
            top = rim(x, y)
            ff = f if k in (0, last) else f + 0.035 * (vnoise(x / 6.0, y / 6.0, 30 + k) - 0.5)
            ring.append((x + OUT_N[i][0] * o, y + OUT_N[i][1] * o, OUT_Z[i] + (top - OUT_Z[i]) * ff))
        rings.append(ring)
    RIM_RING[:] = rings[-1]
    CLIFF_RINGS[:] = rings
    for k in range(last):
        for i in range(n):
            j = (i + 1) % n
            q = [rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]]
            cx, cy = sum(p[0] for p in q) / 4, sum(p[1] for p in q) / 4
            # a layer keeps its colour along the wall, changing tone in long stretches; a stray block here and there
            tone = vnoise(cx / 13.0, cy / 13.0, 40 + k)
            col = CLIFF_COL[k][0 if tone < 0.55 else 1]
            if h2(i, k, 5) < 0.07:
                col = CLIFF_COL[(k + 1) % len(CLIFF_COL)][0]
            tris = ((q[0], q[1], q[2]), (q[0], q[2], q[3])) if (i + k) % 2 else ((q[0], q[1], q[3]), (q[1], q[2], q[3]))
            for t in tris:
                mb.face(t, col, hint=(OUT_N[i][0] * -1.0, OUT_N[i][1] * -1.0, 0.6))
    return mb.build("DECO_%s_cliff" % N_, parent=root)

MOUNTS = [
    # x, y, sigma, height: the shield far to the north, ridges round the horizon
    (-160.0, 590.0, 210.0, 130.0), (470.0, 330.0, 150.0, 70.0), (-560.0, 120.0, 170.0, 85.0), (380.0, -470.0, 190.0, 95.0), (-330.0, -520.0, 160.0, 75.0), (640.0, -80.0, 150.0, 60.0),
]

def far(x, y):
    """The land beyond the rim: the plateau the basin is cut into, falling away to dunes and far mountains."""
    d = max(0.0, outline_sd(x, y))
    z = rim(x, y) - 6.5 * sstep(22.0, 130.0, d) + 1.3 * fbm(x / 28.0, y / 28.0, 8) * sstep(8.0, 40.0, d)
    z += 16.0 * fbm(x / 170.0, y / 170.0, 14) * sstep(140.0, 420.0, d)
    for mx, my, s, h in MOUNTS:
        z += h * math.exp(-((x - mx) ** 2 + (y - my) ** 2) / (2 * s * s))
    return z

def build_far_land(root):
    rnd = random.Random(77)
    pts = [(-760.0, -760.0), (760.0, -760.0), (760.0, 760.0), (-760.0, 760.0)]
    zs = [far(x, y) for x, y in pts]
    ring0 = len(pts)
    pts += [(p[0], p[1]) for p in RIM_RING]
    zs += [p[2] for p in RIM_RING]
    rim_poly = [(p[0], p[1]) for p in RIM_RING]
    for s, lo, hi in ((4.5, 0.0, 112.0), (10.0, 112.0, 200.0), (22.0, 200.0, 360.0), (50.0, 360.0, 750.0)):
        m = int(hi / s)
        for j in range(-m, m + 1):
            for i in range(-m, m + 1):
                x, y = s * (i + rnd.uniform(-0.32, 0.32)), s * (j + rnd.uniform(-0.32, 0.32))
                metric = max(abs(x), abs(y) + 32.0)
                if not (lo <= metric < hi) or max(abs(x), abs(y)) > 740.0:
                    continue
                if metric < 100.0 and (in_poly(x, y, rim_poly) or poly_dist(x, y, rim_poly) < 2.6):
                    continue
                pts.append((x, y))
                zs.append(far(x, y))
    verts, orig, tris, regs = cdt(pts, [], [[0, 1, 2, 3], list(range(ring0, ring0 + len(RIM_RING)))])
    mb = MB()
    n_tri = 0
    for f, reg in zip(tris, regs):
        if 0 not in reg or 1 in reg:
            continue
        tri = [Vector((verts[i][0], verts[i][1], zs[orig[i]] if orig[i] is not None else far(verts[i][0], verts[i][1]))) for i in f]
        nrm = (tri[1] - tri[0]).cross(tri[2] - tri[0])
        if nrm.length < 1e-9:
            continue
        nrm.normalize()
        c = (tri[0] + tri[1] + tri[2]) / 3
        ki, kj = int(c.x * 3.1) + 5000, int(c.y * 3.1) + 5000
        r = h2(ki, kj, 2)
        if abs(nrm.z) < 0.86:
            col = strata(c.z, c.x, c.y)
        else:
            v = fbm(c.x / 34.0, c.y / 34.0, 19) + 0.16 * (r - 0.5)
            col = CAP[0] if v > 0.42 else DUST[0] if v > 0.12 else DUST[1] if v > -0.14 else DUST[2] if v > -0.4 else DUST_DK[0]
        if mb.face(tri, col, hint=UP):
            n_tri += 1
    return mb.build("DECO_%s_terrain" % N_, parent=root), n_tri

def build_walls(root):
    """What keeps the cars in: a wall standing on the outline, a lid over the land outside."""
    mb = MB()
    lo, top, ex, ey = -6.0, 22.0, HX + 8.0, HY + 8.0
    n = len(OUTLINE)
    for i in range(n):
        a, b = OUTLINE[i], OUTLINE[(i + 1) % n]
        mb.face([(a[0], a[1], lo), (b[0], b[1], lo), (b[0], b[1], top), (a[0], a[1], top)], METAL_DK, away=((a[0] + b[0]) * 0.6, (a[1] + b[1]) * 0.6, 5.0))
    pts = [(-ex, -ey), (ex, -ey), (ex, ey), (-ex, ey)] + OUTLINE
    verts, _, tris, regs = cdt(pts, [], [[0, 1, 2, 3], list(range(4, 4 + n))])
    for f, reg in zip(tris, regs):
        if 0 in reg and 1 not in reg:
            mb.face([(verts[i][0], verts[i][1], top) for i in f], METAL_DK, hint=DOWN)
    return mb.build("COL_%s_wall" % N_, parent=root)

# ---------------------------------------------------------------- the base's buildings and machines

def dome(mb, glow, x, y, z, r, rot, stripe=None, airlock=True, n=12, lit=WARM, solid=False):
    """A habitat dome on its footing, the airlock along its own +x; a band in `stripe` round its foot."""
    M = place(x, y, z, rot)
    m, g = X(mb, M), X(glow, M)
    cylinder(m, 0, 0, r + 0.2, -1.2, 0.55, n, METAL_DK, top=METAL[0])
    lat = (0, 9, 24, 42, 60, 77)
    prof = [(r * math.cos(math.radians(p)), 0.55 + r * 0.84 * math.sin(math.radians(p))) for p in lat]
    lathe(m, prof, n, [stripe or HAB2, HAB, HAB2, HAB, HAB2], cap1=HAB3)
    zt = prof[-1][1]
    cylinder(m, 0, 0, r * 0.13, zt, zt + 0.35 + r * 0.05, 6, METAL[0], top=METAL_DK)
    a0, da = PI / n, 2 * PI / n
    for i in range(n):
        if i % 3 != 1 and not (r > 7 and i % 3 == 2):
            continue
        q = [(prof[k][0] * math.cos(a0 + da * (i + e)), prof[k][0] * math.sin(a0 + da * (i + e)), prof[k][1]) for k, e in ((2, 0), (2, 1), (3, 1), (3, 0))]
        am = a0 + da * (i + 0.5)
        w, nrm = patch(q, 0.2, 0.8, 0.2, 0.8, (math.cos(am), math.sin(am), 0.5), 0.04)
        g.face(w, lit, hint=nrm)
        f, _ = patch(q, 0.14, 0.86, 0.12, 0.88, (math.cos(am), math.sin(am), 0.5), 0.02)
        m.face(f, METAL_DK, hint=nrm)
    if airlock:
        box(m, r - 0.9, r + 2.1, -1.35, 1.35, -0.6, 2.6, HAB2, top=METAL[0])
        box(m, r + 2.1, r + 2.22, -1.0, 1.0, 0.0, 2.2, METAL_DK)
        box(m, r + 2.22, r + 2.26, -0.8, 0.8, 0.1, 2.0, stripe or ORANGE_DK)
        box(g, r + 2.2, r + 2.3, -0.5, 0.5, 2.3, 2.45, lit)
    if solid:
        obstacle(world_poly(M, circle(n, r + 0.25, a0=a0)), -1.0, r + 1.5)
        if airlock:
            obstacle(world_poly(M, [(r - 1.0, -1.4), (r + 2.3, -1.4), (r + 2.3, 1.4), (r - 1.0, 1.4)]), -1.0, 2.7)

def container(mb, M, col, col_dk, l=6.0, w=2.4, h=2.6):
    m = X(mb, M)
    box(m, -l / 2, l / 2, -w / 2, w / 2, 0.0, h, col, top=col_dk)
    for k in range(9):
        xr = -l / 2 + l * (k + 0.5) / 9
        for side in (-1, 1):
            box(m, xr - 0.1, xr + 0.1, side * (w / 2 - 0.02), side * (w / 2 + 0.05), 0.15, h - 0.15, col_dk)
    for sx in (-1, 1):
        for sy in (-1, 1):
            box(m, sx * (l / 2 + 0.03), sx * (l / 2 - 0.12), sy * (w / 2 + 0.03), sy * (w / 2 - 0.12), 0.0, h + 0.03, col_dk)
    for sy in (-1, 1):
        box(m, l / 2, l / 2 + 0.05, sy * 0.05, sy * (w / 2 - 0.15), 0.15, h - 0.15, col_dk)
        box(m, l / 2 + 0.05, l / 2 + 0.1, sy * 0.35, sy * 0.43, 0.25, h - 0.25, METAL[0])

def tank(mb, M, length, r, col, band, lift=0.55):
    """A tank lying along its own x on two cradles."""
    m = X(mb, M)
    t = X(mb, hframe(M, 0, 0, r + lift))
    h = length / 2
    prof = [(r * 0.45, -h), (r * 0.86, -h + r * 0.25), (r, -h + r * 0.6), (r, -0.45), (r, 0.45), (r, h - r * 0.6), (r * 0.86, h - r * 0.25), (r * 0.45, h)]
    lathe(t, prof, 10, [col, col, col, band, col, col, col], cap0=col, cap1=col)
    for sx in (-1, 1):
        box(m, sx * length * 0.28 - 0.3, sx * length * 0.28 + 0.3, -r * 0.85, r * 0.85, -0.6, lift + r * 0.55, METAL_DK)
    cylinder(m, 0, 0, 0.3, 2 * r + lift - 0.05, 2 * r + lift + 0.3, 6, METAL[0], top=METAL_DK)

def solar_row(mb, gl, M, panels, w=2.3, d=3.6, tilt=28.0, post=1.5):
    """A row of panels along its own x, tilted to face its own -y."""
    m, g = X(mb, M), X(gl, M)
    ca, sa = math.cos(math.radians(tilt)), math.sin(math.radians(tilt))
    zc = post + d / 2 * sa
    def at(u, v, lift=0.0):
        return (u, v * ca - lift * sa, zc + v * sa + lift * ca)
    x0 = -panels * w / 2
    for k in range(panels):
        xa, xb = x0 + k * w + 0.06, x0 + (k + 1) * w - 0.06
        for i in range(2):
            for j in range(3):
                ua, ub = xa + (xb - xa) * i / 2, xa + (xb - xa) * (i + 1) / 2
                va, vb = -d / 2 + d * j / 3, -d / 2 + d * (j + 1) / 3
                g.face([at(ua + 0.03, va + 0.03, 0.06), at(ub - 0.03, va + 0.03, 0.06), at(ub - 0.03, vb - 0.03, 0.06), at(ua + 0.03, vb - 0.03, 0.06)],
                       SOLAR if (i + j + k) % 2 else SOLAR2, hint=(0, -sa, ca))
        m.face([at(xa, -d / 2, 0.05), at(xb, -d / 2, 0.05), at(xb, d / 2, 0.05), at(xa, d / 2, 0.05)], SOLAR_LN, hint=(0, -sa, ca))
        m.face([at(xa, -d / 2, -0.03), at(xb, -d / 2, -0.03), at(xb, d / 2, -0.03), at(xa, d / 2, -0.03)], METAL_DK, hint=(0, sa, -ca))
    for k in range(panels + 1):
        if k % 2 == 0 or k == panels:
            xk = x0 + k * w
            beam(m, (xk, 0.0, -1.0), (xk, 0.0, zc - 0.05), 0.16, METAL[0])
            beam(m, (xk, -d / 2 * ca * 0.8, zc - d / 2 * sa * 0.8), (xk, d / 2 * ca * 0.8, zc + d / 2 * sa * 0.8), 0.1, METAL_DK)
    beam(m, (x0, 0.0, zc - 0.08), (-x0, 0.0, zc - 0.08), 0.12, METAL_DK)

def rover(mb, gl, glow, M, body=HAB, stripe=ORANGE):
    """A six-wheeled rover heading along its own +x."""
    m, g, e = X(mb, M), X(gl, M), X(glow, M)
    for wx in (-1.6, 0.0, 1.6):
        for wy in (-1.2, 1.2):
            w = X(mb, hframe(M, wx, wy, 0.58, "X"))
            cylinder(w, 0, 0, 0.58, -0.24, 0.24, 8, TYRE, top=METAL_DK, bottom=METAL_DK)
            beam(m, (wx, wy * 0.82, 0.6), (wx * 0.55, wy * 0.45, 1.05), 0.14, METAL_DK)
    box(m, -2.1, 2.1, -0.9, 0.9, 0.9, 1.6, body, top=HAB2)
    box(m, -2.12, 2.12, -0.92, 0.92, 1.12, 1.3, stripe)
    lo = [(0.1, -0.85, 1.6), (2.05, -0.85, 1.6), (2.05, 0.85, 1.6), (0.1, 0.85, 1.6)]
    hi = [(0.45, -0.7, 2.45), (1.5, -0.7, 2.45), (1.5, 0.7, 2.45), (0.45, 0.7, 2.45)]
    loft(m, [lo, hi], [body], cap1=HAB2)
    w, nrm = patch([lo[1], lo[2], hi[2], hi[1]], 0.1, 0.9, 0.15, 0.9, (1, 0, 0.5), 0.03)
    g.face(w, GLASS, hint=nrm)
    for sy, (a, b) in ((-1, (0, 1)), (1, (3, 2))):
        w, nrm = patch([lo[a], lo[b], hi[b], hi[a]], 0.3, 0.92, 0.2, 0.88, (0, sy, 0.3), 0.03)
        g.face(w, GLASS_DK, hint=nrm)
    box(g, -1.95, -0.05, -0.8, 0.8, 1.6, 1.68, SOLAR, top=SOLAR2)
    beam(m, (-0.5, 0.55, 1.6), (-0.5, 0.55, 3.1), 0.1, METAL[0])
    box(m, -0.72, -0.28, 0.4, 0.7, 3.05, 3.3, METAL_DK)
    lathe(X(mb, M @ Matrix.Translation((-1.5, -0.45, 1.95)) @ Matrix.Rotation(math.radians(35), 4, "Y")), [(0.08, 0.0), (0.4, 0.1), (0.62, 0.3)], 8, [HAB, HAB2], cap0=METAL_DK)
    for sy in (-1, 1):
        box(e, 2.1, 2.16, sy * 0.45 - 0.16, sy * 0.45 + 0.16, 1.25, 1.5, WARM)

def radar(mb, root, name, x, y, z, h, rot, spin_r=2.3):
    """A lattice mast with a dish that turns: the dish is its own object, its origin on the mast's top."""
    M = place(x, y, z, rot)
    lattice(mb, M, h, 0.9, 0.45, 4, METAL[0])
    m = X(mb, M)
    box(m, -0.75, 0.75, -0.75, 0.75, h, h + 0.22, METAL_DK)
    box(m, -1.3, 1.3, -1.3, 1.3, -0.5, 0.25, PAD_DK)
    dish = MB()
    T = Matrix.Rotation(math.radians(rot), 4, "Z") @ Matrix.Translation((0, 0, 0.9)) @ Matrix.Rotation(math.radians(62), 4, "Y")
    d = X(dish, T)
    prof = [(0.18, 0.0), (spin_r * 0.45, 0.14), (spin_r * 0.78, 0.5), (spin_r, 0.95)]
    lathe(d, prof, 12, [HAB2, HAB, HAB2], cap0=METAL_DK)
    lathe(d, [(r, zz + 0.07) for r, zz in prof], 12, [HAB, HAB3, HAB], inward=True, cap0=HAB3)
    for k in range(3):
        a = 2 * PI * k / 3
        beam(d, (spin_r * 0.8 * math.cos(a), spin_r * 0.8 * math.sin(a), 0.6), (0, 0, 1.75), 0.06, METAL_DK)
    box(d, -0.14, 0.14, -0.14, 0.14, 1.65, 1.95, ORANGE_DK)
    y0 = X(dish, Matrix.Rotation(math.radians(rot), 4, "Z"))
    cylinder(y0, 0, 0, 0.3, 0.2, 0.95, 8, METAL_DK, top=METAL_DK)
    return dish.build("DECO_%s_dish_%s" % (N_, name), loc=(x, y, z + h), parent=root)

def light_tower(mb, glow, M, h, col, col_lt):
    """A team's beacon: a lattice mast with a tall lit bar in the team's colour and work lamps on top."""
    lattice(mb, M, h, 0.7, 0.35, 5, METAL[0])
    m, g = X(mb, M), X(glow, M)
    box(m, -1.0, 1.0, -1.0, 1.0, -0.6, 0.3, PAD_DK)
    box(g, -0.42, 0.42, -0.42, 0.42, h * 0.52, h * 0.92, col)
    box(m, -0.5, 0.5, -0.5, 0.5, h * 0.92, h * 0.96, METAL_DK)
    box(m, -0.5, 0.5, -0.5, 0.5, h * 0.48, h * 0.52, METAL_DK)
    box(m, -1.1, 1.1, -0.25, 0.25, h, h + 0.3, METAL_DK)
    for sx in (-0.75, 0.0, 0.75):
        box(g, sx - 0.25, sx + 0.25, -0.34, -0.25, h + 0.02, h + 0.28, WARM)
    obstacle(world_poly(M, [(-0.9, -0.9), (0.9, -0.9), (0.9, 0.9), (-0.9, 0.9)]), -0.5, h)

def crate_pile(mb, M, rnd, cols):
    m = X(mb, M)
    for (cx, cy, s, zz) in ((0.0, 0.0, 1.3, 0.0), (1.5, 0.3, 1.1, 0.0), (0.5, 1.4, 1.0, 0.0), (0.3, 0.2, 0.9, 1.3)):
        c = rnd.choice(cols)
        box(X(mb, M @ place(cx, cy, zz, rnd.uniform(-20, 20))), -s / 2, s / 2, -s / 2, s / 2, 0.0, s, c[0], top=c[1])

# ---------------------------------------------------------------- the lander in the crater

def build_lander(mb, gl, glow, root):
    fz = CR[0][1]
    m, g, e = X(mb, place(0, 0, 0, 45.0)), X(gl, place(0, 0, 0, 45.0)), X(glow, place(0, 0, 0, 45.0))
    oct_ = lambda r, a0=PI / 8: circle(8, r, a0=a0)
    # the descent stage in its foil
    lo, hi = 0.55, 2.9
    for i in range(8):
        a, b = oct_(3.5)[i], oct_(3.5)[(i + 1) % 8]
        col = FOIL[i % 2]
        q = [(a[0], a[1], lo), (b[0], b[1], lo), (b[0], b[1], hi), (a[0], a[1], hi)]
        m.face(q, col, hint=(a[0] + b[0], a[1] + b[1], 0))
        if i % 2 == 0:
            w, nrm = patch(q, 0.2, 0.8, 0.25, 0.75, (a[0] + b[0], a[1] + b[1], 0), 0.3)
            m.face(w, HAB2, hint=nrm)
            mid = sum((Vector(p) for p in w), Vector()) / 4 - Vector(nrm) * 0.15
            for k in range(4):
                m.face([w[k], w[(k + 1) % 4], Vector(w[(k + 1) % 4]) - Vector(nrm) * 0.3, Vector(w[k]) - Vector(nrm) * 0.3], HAB3, away=tuple(mid))
    m.face([(x, y, hi) for x, y in oct_(3.5)], METAL_DK, hint=UP)
    m.face([(x, y, lo) for x, y in oct_(3.5)], METAL_XDK, hint=DOWN)
    lathe(m, [(1.3, -1.25), (0.95, -0.5), (0.55, 0.55)], 10, [METAL_XDK, METAL_DK], cap0=None)
    lathe(m, [(1.22, -1.2), (0.9, -0.5), (0.5, 0.5)], 10, [ORANGE_DK, METAL_XDK], inward=True)
    for k in range(4):
        a = PI / 4 + k * PI / 2
        ca, sa = math.cos(a), math.sin(a)
        ball(m, (3.0 * ca, 3.0 * sa, 3.55), 0.85, [HAB, HAB2, ORANGE if k % 2 else HAB3, HAB2, HAB], n=8, m=5)
    # the legs: a main strut to a footpad, two braces
    for k in range(4):
        a = k * PI / 2
        ca, sa = math.cos(a), math.sin(a)
        foot = (6.3 * ca, 6.3 * sa, fz + 0.3)
        beam(m, (3.3 * ca, 3.3 * sa, 2.5), (foot[0], foot[1], fz + 0.45), 0.34, METAL[0])
        for s in (-1, 1):
            beam(m, (3.2 * ca - s * 1.3 * sa, 3.2 * sa + s * 1.3 * ca, 0.8), (5.1 * ca, 5.1 * sa, fz + 1.55), 0.18, METAL_DK)
        cylinder(m, foot[0], foot[1], 0.95, fz - 0.15, fz + 0.3, 10, FOIL[2], top=METAL_DK)
        cylinder(m, foot[0], foot[1], 0.35, fz + 0.3, fz + 0.6, 6, METAL_DK, top=METAL_DK)
    # the cabin
    lathe(m, [(2.5, hi), (2.75, hi + 0.5), (2.75, hi + 2.3), (2.1, hi + 3.3), (1.05, hi + 4.2), (1.05, hi + 4.6)], 12, [HAB2, HAB, HAB3, HAB, METAL[0]], cap1=METAL_DK)
    lathe(m, [(2.78, hi + 1.5), (2.78, hi + 1.85)], 12, [ORANGE])
    cylinder(m, 0, 0, 0.75, hi + 4.6, hi + 4.9, 8, METAL_DK, top=METAL_XDK)
    for s in (-1, 1):
        q = [(2.78 * math.cos(s * 0.55 - 0.26), 2.78 * math.sin(s * 0.55 - 0.26), hi + 0.85), (2.78 * math.cos(s * 0.55 + 0.26), 2.78 * math.sin(s * 0.55 + 0.26), hi + 0.85),
             (2.78 * math.cos(s * 0.55 + 0.26), 2.78 * math.sin(s * 0.55 + 0.26), hi + 1.4), (2.78 * math.cos(s * 0.55 - 0.26), 2.78 * math.sin(s * 0.55 - 0.26), hi + 1.4)]
        w, nrm = patch(q, 0.05, 0.95, 0.05, 0.95, (1, s * 0.6, 0), 0.06)
        e.face(w, CYAN, hint=nrm)
    # the hatch, its porch and the ladder down the front leg
    box(m, 2.6, 3.6, -0.7, 0.7, hi + 0.05, hi + 0.2, METAL[0])
    box(m, 2.74, 2.86, -0.55, 0.55, hi + 0.2, hi + 1.75, METAL_DK)
    box(g, 2.86, 2.9, -0.4, 0.4, hi + 0.3, hi + 1.6, GLASS_DK)
    for s in (-1, 1):
        beam(m, (3.55, s * 0.4, hi + 0.1), (6.0, s * 0.4, fz + 0.9), 0.08, METAL[0])
    for k in range(9):
        t = (k + 0.5) / 9
        beam(m, (3.55 + 2.45 * t, -0.4, hi + 0.1 + (fz + 0.9 - hi - 0.1) * t), (3.55 + 2.45 * t, 0.4, hi + 0.1 + (fz + 0.9 - hi - 0.1) * t), 0.06, METAL_DK)
    # thrusters, an aerial dish on its boom, the whip with the lamp
    for k in range(4):
        a = PI / 4 + k * PI / 2
        box(X(mb, place(0, 0, 0, 45.0) @ place(2.9 * math.cos(a), 2.9 * math.sin(a), hi + 2.5, math.degrees(a))), -0.1, 0.5, -0.3, 0.3, -0.3, 0.3, METAL_DK)
    beam(m, (-1.2, 1.6, hi + 3.6), (-2.6, 3.4, hi + 5.4), 0.1, METAL[0])
    d = X(mb, place(0, 0, 0, 45.0) @ Matrix.Translation((-2.6, 3.4, hi + 5.4)) @ Matrix.Rotation(math.radians(-40), 4, "X"))
    lathe(d, [(0.1, 0.0), (0.7, 0.12), (1.15, 0.42)], 10, [HAB2, HAB], cap0=METAL_DK)
    lathe(d, [(0.1, 0.05), (0.7, 0.17), (1.15, 0.47)], 10, [HAB, HAB3], inward=True, cap0=HAB3)
    beam(m, (0.4, -0.3, hi + 4.9), (0.4, -0.3, hi + 8.6), 0.07, METAL[0])
    mk("MK_BLINK_lander", tuple(place(0, 0, 0, 45.0) @ Vector((0.4, -0.3, hi + 8.75))), parent=root)
    mk("MK_VENT_lander", (0.0, 0.0, fz + 0.5), parent=root)
    # solid: the hull (cars pass under it), the footpads, the engine
    obstacle(world_poly(place(0, 0, 0, 45.0), oct_(3.6)), 0.5, 8.0)
    for k in range(4):
        a = PI / 4 + k * PI / 2
        obstacle(circle(6, 1.05, 6.3 * math.cos(a), 6.3 * math.sin(a)), fz - 0.5, fz + 0.75)
    obstacle(circle(8, 1.35), fz - 0.5, 0.6)

# ---------------------------------------------------------------- the habitat tube along the north wall

def build_tube(mb, gl, glow, root):
    yc = (TUBE_Y0 + TUBE_Y1) / 2
    half = (TUBE_Y1 - TUBE_Y0) / 2
    segs = 8
    def arch(scale=1.0, lift=0.0):
        pts = [(-half * scale, 0.0)]
        for k in range(segs + 1):
            t = PI * k / segs
            pts.append((-half * scale * math.cos(t), 1.3 + (4.3 + lift) * math.sin(t)))
        pts.append((half * scale, 0.0))
        return pts      # (y off the middle line, z), south foot over the top to the north foot
    xs = [-TUBE_X + 2 * TUBE_X * k / 12 for k in range(13)]
    inner, outer = arch(), arch(1.0 + 0.5 / half, 0.45)
    for k, x in enumerate(xs):
        end = k in (0, 12)
        t = 0.7 if end else 0.34
        for i in range(len(inner) - 1):
            a, b, c, d = inner[i], inner[i + 1], outer[i + 1], outer[i]
            col = HZ_Y if end and i in (0, len(inner) - 2) else (HAB3 if end else HAB)
            for sx, hint in ((x - t / 2, (-1, 0, 0)), (x + t / 2, (1, 0, 0))):
                mb.face([(sx, yc + a[0], a[1]), (sx, yc + b[0], b[1]), (sx, yc + c[0], c[1]), (sx, yc + d[0], d[1])], col, hint=hint)
            mid = (yc + (a[0] + b[0]) / 2, (a[1] + b[1]) / 2)
            mb.face([(x - t / 2, yc + a[0], a[1]), (x + t / 2, yc + a[0], a[1]), (x + t / 2, yc + b[0], b[1]), (x - t / 2, yc + b[0], b[1])], HAB2, hint=(0, yc - mid[0], 2.0 - mid[1]))
            mb.face([(x - t / 2, yc + d[0], d[1]), (x + t / 2, yc + d[0], d[1]), (x + t / 2, yc + c[0], c[1]), (x - t / 2, yc + c[0], c[1])], col, hint=(0, mid[0] - yc, mid[1] - 2.0))
    for k in range(12):
        xa, xb = xs[k] + 0.17, xs[k + 1] - 0.17
        glazed = k % 2 == 1
        for i in range(len(inner) - 1):
            a, b = inner[i], inner[i + 1]
            s = i - 1       # -1 and segs: the straight walls; 0..segs-1 the arch, south to north
            if s in (-1, segs):
                col, where = METAL[2], mb
            elif glazed and s in (1, 2):
                col, where = GLASS, gl
            elif glazed and s in (3, 4):
                continue        # the skylight
            else:
                col, where = (HAB, mb) if s % 2 else (HAB2, mb)
            n_out = (0, (a[0] + b[0]) / 2, (a[1] + b[1]) / 2 - 2.0)
            lift = 0.25
            l2 = math.hypot(n_out[1], n_out[2]) or 1.0
            oy, oz = n_out[1] / l2 * lift, n_out[2] / l2 * lift
            if s in (-1, segs):
                oy, oz = math.copysign(0.25, a[0]), 0.0
            where.face([(xa, yc + a[0] + oy, a[1] + oz), (xb, yc + a[0] + oy, a[1] + oz), (xb, yc + b[0] + oy, b[1] + oz), (xa, yc + b[0] + oy, b[1] + oz)], col, hint=(0, n_out[1], n_out[2] if s not in (-1, segs) else 0))
            where.face([(xa, yc + a[0] + oy * 0.5, a[1] + oz * 0.5), (xb, yc + a[0] + oy * 0.5, a[1] + oz * 0.5), (xb, yc + b[0] + oy * 0.5, b[1] + oz * 0.5), (xa, yc + b[0] + oy * 0.5, b[1] + oz * 0.5)],
                       GLASS_DK if where is gl else HAB3, hint=(0, -n_out[1], -(n_out[2] if s not in (-1, segs) else 0)))
        if not glazed:
            box(glow, xa + 0.5, xb - 0.5, yc - 0.18, yc + 0.18, 5.42, 5.5, WARM)
    # the stringers, a pipe along the foot, vents on the ridge
    for i in (2, 4, 6, 8):
        y, z = yc + outer[i][0], outer[i][1]
        beam(mb, (-TUBE_X, y, z - 0.1), (TUBE_X, y, z - 0.1), 0.14, METAL_LT, caps=(False, False))
    tube(mb, [(-TUBE_X + 1.0, TUBE_Y0 - 0.95, 0.5), (TUBE_X - 1.0, TUBE_Y0 - 0.95, 0.5)], 0.2, 6, ORANGE_DK)
    for x in xs[1:-1:2]:
        box(mb, x - 0.15, x + 0.15, TUBE_Y0 - 1.1, TUBE_Y0 - 0.5, 0.0, 0.45, METAL_DK)
    for x in (-9.0, 0.0, 9.0):
        box(mb, x - 0.6, x + 0.6, yc + 0.9, yc + 2.0, 5.6, 6.3, METAL[0], top=METAL_DK)
    # each mouth wears its side's colour
    for sx in (1, -1):
        col = team(sx)[0]
        for sy in (-1, 1):
            box(glow, sx * (TUBE_X + 0.36), sx * (TUBE_X + 0.42), yc + sy * (half + 0.12) - 0.07, yc + sy * (half + 0.12) + 0.07, 1.5, 3.3, col)
        box(glow, sx * (TUBE_X + 0.36), sx * (TUBE_X + 0.42), yc - 1.1, yc + 1.1, 5.72, 5.84, col)
    # solid: the south wall; the north side is shut to the cliff
    obstacle([(-TUBE_X, TUBE_Y0 - 0.5), (TUBE_X, TUBE_Y0 - 0.5), (TUBE_X, TUBE_Y0), (-TUBE_X, TUBE_Y0)], -1.0, 6.2)
    obstacle([(-TUBE_X, TUBE_Y1), (TUBE_X, TUBE_Y1), (TUBE_X, HY + 2.0), (-TUBE_X, HY + 2.0)], -1.0, 6.2)

# ---------------------------------------------------------------- the rock arch at the south wall

def build_arch(mb, rnd):
    y0, y1, top = -25.9, -38.6, 7.4
    n, m = 9, 14
    f = blob_fn(rnd, rough=0.3)
    rings = []
    for k in range(m + 1):
        s = k / m
        t = PI * s
        y = (y0 + y1) / 2 + (y0 - y1) / 2 * math.cos(t) * (1.0 + 0.18 * math.sin(t))
        z = -1.2 + (top + 1.2) * math.sin(t) ** 0.62
        ty, tz = (y1 - y0) / 2 * math.sin(t) + 1e-3, (top + 1.2) * 0.62 * math.cos(t) * max(math.sin(t), 0.05) ** -0.38
        l = math.hypot(ty, tz)
        ty, tz = ty / l, tz / l
        r = 2.35 - 0.8 * math.sin(t) + 0.35 * math.sin(5.0 * s + 1.0)
        ring = []
        for i in range(n):
            a = 2 * PI * i / n
            rr = r * f(a + 0.8 * s) * rnd.uniform(0.9, 1.12)
            u, v = rr * math.cos(a) * (1.1 + 0.5 * math.sin(t) ** 2), rr * math.sin(a) * (1.0 + 0.25 * math.sin(t) ** 2)
            ring.append((u + 0.5 * math.sin(3.0 * s), y - v * tz, z + v * ty))
        rings.append(ring)
    cols = [STRATA[(k * 3 + 1) % len(STRATA)] for k in range(m)]
    loft(mb, rings, cols, cap0=STRATA[0], cap1=STRATA[0])
    obstacle(circle(8, 2.3, 0.0, y0 + 0.2), -1.0, 5.0)
    obstacle([(-2.6, y1 - 1.0), (2.6, y1 - 1.0), (2.6, -36.6), (-2.6, -36.6)], -1.0, 5.0)

# ---------------------------------------------------------------- what stands on the field: cover on the low ground, the mesas' gear, the lights

SPAWNS = [(51.5, 10.0), (51.5, -10.0), (51.5, 19.0), (51.5, -19.0), (60.5, 15.5), (60.5, -15.5)]     # for x > 0; mirrored for blue

def build_hangar(mb, glow, sx):
    """The base's door into the cliff behind its pad, lit in the team's colour."""
    x0 = next(x for x, y in HALF if abs(y) < 1.2) - 0.75
    M = place(sx * x0, 0.0, MESA_Z, 0.0 if sx > 0 else 180.0)
    m, g = X(mb, M), X(glow, M)
    col = team(sx)[0]
    w, h, d = 7.6, 6.6, 5.0
    box(m, 0.0, d, -w - 1.3, -w, -0.5, h + 1.4, PAD_DK, top=PAD[2])
    box(m, 0.0, d, w, w + 1.3, -0.5, h + 1.4, PAD_DK, top=PAD[2])
    box(m, 0.0, d, -w, w, h, h + 1.4, PAD_DK, top=PAD[2])
    for k in range(8):
        z0, z1 = h * k / 8, h * (k + 1) / 8
        box(m, 0.55 + 0.04 * (k % 2), 0.75, -w, w, z0, z1, col if k in (3, 4) else HAB2 if k % 2 else METAL[1])
    for k in range(10):
        ya = -w - 1.3 + (2 * w + 2.6) * k / 10
        box(m, -0.04, 0.0, ya, ya + (2 * w + 2.6) / 10, h + 1.0, h + 1.4, HZ_Y if k % 2 else HZ_K)
    for sy in (-1, 1):
        box(g, -0.06, 0.0, sy * (w + 0.65) - 0.22, sy * (w + 0.65) + 0.22, 0.6, h - 0.2, col)
        box(m, -0.3, 0.0, sy * (w + 0.65) - 0.4, sy * (w + 0.65) + 0.4, 0.0, 0.5, METAL_DK)
    for k in range(5):
        yk = -w + 2 * w * (k + 0.5) / 5
        box(g, -0.08, 0.0, yk - 0.45, yk + 0.45, h + 0.35, h + 0.6, WARM)
    obstacle(world_poly(M, [(-0.35, -w - 1.4), (d, -w - 1.4), (d, w + 1.4), (-0.35, w + 1.4)]), MESA_Z - 1.0, MESA_Z + h + 1.5)

def build_base(root):
    mb, glow, gl = MB(), MB(), MB()
    rk = MB()      # the field's bare rock, its own object: PrototypeBuilder.CtfMars.cs draws what is named _rocks as rock
    rnd = random.Random(12)
    objs = []
    build_lander(mb, gl, glow, root)
    build_tube(mb, gl, glow, root)
    for sx in (1, -1):
        col, col_lt = team(sx)
        dk = "A82A22" if sx > 0 else "1C56AA"
        S = Matrix.Identity(4) if sx > 0 else Matrix.Scale(-1.0, 4, (1.0, 0.0, 0.0))     # blue's half is red's in the mirror
        # the low ground's cover: a habitat dome, two tanks, a stack of cargo, a rover left where it stopped
        dome(mb, glow, sx * 33.5, -3.0, 0.0, 4.2, 90.0, stripe=col, solid=True)
        for tx in (34.4, 37.5):
            tank(mb, place(sx * tx, 15.5, 0.0, 90.0), 6.0, 1.15, HAB, col)
        tube(mb, [(sx * 34.4, 18.2, 2.2), (sx * 34.4, 19.4, 2.2), (sx * 34.4, 19.4, 0.0)], 0.14, 6, ORANGE_DK)
        obstacle([(sx * 33.0, 12.2), (sx * 38.9, 12.2), (sx * 38.9, 18.8), (sx * 33.0, 18.8)], -1.0, 3.2)
        C = S @ place(29.5, -16.0, 0.0, 15.0)
        container(mb, C @ place(0, -1.32, 0, 0), ORANGE, ORANGE_DK)
        container(mb, C @ place(0, 1.32, 0, 0), HAB, HAB2)
        container(mb, C @ place(0.5, 0.2, 2.63, 8.0), col, dk)
        obstacle(world_poly(C, [(-3.2, -2.7), (3.2, -2.7), (3.2, 2.7), (-3.2, 2.7)]), -1.0, 5.4)
        R = place(sx * 26.0, -22.0, height(26.0, -22.0), 30.0 if sx > 0 else 150.0)
        rover(mb, gl, glow, R, stripe=col)
        obstacle(world_poly(R, [(-2.3, -1.5), (2.3, -1.5), (2.3, 1.5), (-2.3, 1.5)]), -1.0, 3.2)
        # boulders by the walls
        for bx, by, bs in ((15.5, -34.3, 1.7), (24.3, 34.3, 1.5)):
            rock(rk, sx * bx, by, 0.4, bs, random.Random(int(bx * 10)), ROCK, ROCK_DK, n=7)
            obstacle(circle(7, bs * 1.02, sx * bx, by), -1.0, bs * 1.2)
        # the mesa: the door, beacons either side, a rover and stores at the back, low lights round the pad and along the front
        build_hangar(mb, glow, sx)
        for sy in (-1, 1):
            light_tower(mb, glow, place(sx * 65.0, sy * 23.0, MESA_Z, 0.0), 9.5, col, col_lt)
        R = place(sx * 66.0, 12.5, MESA_Z, 85.0 if sx > 0 else 95.0)
        rover(mb, gl, glow, R, stripe=col)
        obstacle(world_poly(R, [(-2.3, -1.5), (2.3, -1.5), (2.3, 1.5), (-2.3, 1.5)]), MESA_Z - 1.0, MESA_Z + 3.2)
        K_ = S @ place(65.3, -12.5, MESA_Z, 20.0)
        crate_pile(mb, K_, random.Random(5), [(ORANGE, ORANGE_DK), (HAB, HAB2), (TEAL, "5F7A6B"), (col, dk)])
        obstacle(world_poly(K_, [(-0.9, -0.9), (2.3, -0.9), (2.3, 2.2), (-0.9, 2.2)]), MESA_Z - 1.0, MESA_Z + 2.4)
        for k in range(16):
            a = 2 * PI * (k + 0.5) / 16
            px, py = sx * BASE_A + 8.15 * math.cos(a), 8.15 * math.sin(a)
            box(glow, px - 0.14, px + 0.14, py - 0.14, py + 0.14, MESA_Z - 0.1, MESA_Z + 0.07, col_lt)
        for k in range(1, 30, 2):
            y = -RAMP_Y + 2 * RAMP_Y * k / 30
            px = sx * (front_a(y) + 0.55)
            box(glow, px - 0.12, px + 0.12, y - 0.12, y + 0.12, MESA_Z - 0.1, MESA_Z + 0.07, col_lt)
        # posts down the ramps' open sides, lit at the tip
        for side, every in ((SIDE_N, 2), (SIDE_S, 2)):
            for k in range(1, len(side) - 1, every):
                px, py = sx * side[k][0], side[k][1] + (0.3 if side is SIDE_N else -0.3)
                pz = top_at(side[k][0], side[k][1])
                beam(mb, (px, py, pz - 0.3), (px, py, pz + 0.85), 0.11, METAL[0] if side is SIDE_N else "8A4A24")
                box(glow, px - 0.09, px + 0.09, py - 0.09, py + 0.09, pz + 0.85, pz + 1.02, col_lt)
    rnd_a = random.Random(3)
    build_arch(rk, rnd_a)
    objs.append(mb.build("DECO_%s_base" % N_, parent=root))
    objs.append(rk.build("DECO_%s_rocks_field" % N_, parent=root))
    return objs, glow, gl

# ---------------------------------------------------------------- loose things a car knocks about (BRK_: a body and a network id each in the scene)

PROPS = [
    # kind, x, y, turn: for x > 0; mirrored for blue
    ("cone", 17.2, 28.9, 0.0), ("cone", 17.2, 35.0, 0.0), ("cone", 48.2, 24.3, 0.0),
    ("barrel", 18.6, 36.2, 10.0), ("barrel", 19.8, 35.9, 40.0), ("barrel", 6.6, -30.4, 0.0), ("barrel", 7.6, -31.5, 25.0),
    ("crate", 26.2, -10.6, 12.0), ("crate", 27.6, -11.3, -8.0), ("crate", 26.9, -9.3, 30.0), ("crate", 12.4, -27.8, 20.0),
    ("canister", 31.6, 13.4, 0.0), ("canister", 31.9, 14.6, 0.0),
    ("panel", 27.5, 6.5, 100.0), ("panel", 28.4, 9.2, 80.0),
    ("antenna", 24.6, 14.2, 0.0),
    ("case", 7.6, 2.8, 30.0),
    ("barrel", 56.0, 27.6, 0.0), ("barrel", 57.3, 28.4, 0.0),
]

def prop_mesh(kind, k, col, dk):
    """A loose prop about its own foot (origin on the ground, middle of its base)."""
    mb = MB()
    if kind == "crate":
        s = 1.05
        body, lid = ((HAB, HAB2), (ORANGE, ORANGE_DK), (TEAL, "5F7A6B"))[k % 3]
        box(mb, -s / 2, s / 2, -s / 2, s / 2, 0.0, s, body, top=lid)
        box(mb, -s / 2 - 0.03, s / 2 + 0.03, -s / 2 - 0.03, s / 2 + 0.03, 0.42, 0.6, col)
        for sx in (-1, 1):
            for sy in (-1, 1):
                box(mb, sx * (s / 2 + 0.02), sx * (s / 2 - 0.1), sy * (s / 2 + 0.02), sy * (s / 2 - 0.1), 0.0, s + 0.02, METAL_DK)
    elif kind == "barrel":
        body = (TEAL, ORANGE, HAB2)[k % 3]
        lathe(mb, [(0.38, 0.0), (0.42, 0.05), (0.42, 0.32), (0.45, 0.36), (0.42, 0.4), (0.42, 0.68), (0.45, 0.72), (0.42, 0.76), (0.42, 1.0), (0.38, 1.05)], 10,
              [METAL_DK, body, METAL_DK, METAL_DK, body, METAL_DK, METAL_DK, body, METAL_DK], cap0=METAL_DK, cap1=METAL[0])
    elif kind == "canister":
        lathe(mb, [(0.25, 0.0), (0.29, 0.06), (0.29, 0.5), (0.29, 0.62), (0.29, 0.9), (0.18, 1.05), (0.09, 1.08), (0.09, 1.22)], 8,
              [METAL_DK, HAB, col, HAB, HAB2, METAL[0], METAL_DK], cap0=METAL_DK, cap1=HZ_Y)
    elif kind == "cone":
        box(mb, -0.27, 0.27, -0.27, 0.27, 0.0, 0.06, ORANGE_DK)
        lathe(mb, [(0.2, 0.06), (0.14, 0.3), (0.105, 0.44), (0.045, 0.74)], 8, [ORANGE, HAB, ORANGE], cap1=ORANGE_DK)
    elif kind == "panel":
        ca, sa = math.cos(math.radians(40.0)), math.sin(math.radians(40.0))
        def at(u, v, lift=0.0):
            return (u, v * ca - lift * sa, 0.72 + v * sa + lift * ca)
        mb.face([at(-0.75, -0.5, 0.03), at(0.75, -0.5, 0.03), at(0.75, 0.5, 0.03), at(-0.75, 0.5, 0.03)], SOLAR2, hint=(0, -sa, ca))
        mb.face([at(-0.68, -0.43, 0.04), at(-0.02, -0.43, 0.04), at(-0.02, 0.43, 0.04), at(-0.68, 0.43, 0.04)], SOLAR, hint=(0, -sa, ca))
        mb.face([at(0.02, -0.43, 0.04), at(0.68, -0.43, 0.04), at(0.68, 0.43, 0.04), at(0.02, 0.43, 0.04)], SOLAR, hint=(0, -sa, ca))
        mb.face([at(-0.75, -0.5, -0.03), at(0.75, -0.5, -0.03), at(0.75, 0.5, -0.03), at(-0.75, 0.5, -0.03)], METAL_DK, hint=(0, sa, -ca))
        for sx in (-0.6, 0.6):
            beam(mb, (sx, -0.42, 0.0), at(sx, 0.3), 0.07, METAL[0])
            beam(mb, (sx, 0.45, 0.0), at(sx, 0.3), 0.07, METAL[0])
            beam(mb, (sx, -0.42, 0.04), (sx, 0.45, 0.04), 0.07, METAL_DK)
        box(mb, -0.6, 0.6, -0.46, -0.38, 0.0, 0.08, col)
    elif kind == "antenna":
        for i in range(3):
            a = 2 * PI * i / 3 + 0.3
            beam(mb, (0.5 * math.cos(a), 0.5 * math.sin(a), 0.0), (0.0, 0.0, 1.05), 0.07, METAL[0])
        beam(mb, (0, 0, 1.0), (0, 0, 1.45), 0.08, METAL_DK)
        d = X(mb, Matrix.Translation((0, 0, 1.45)) @ Matrix.Rotation(math.radians(50), 4, "Y"))
        lathe(d, [(0.06, 0.0), (0.3, 0.06), (0.48, 0.2)], 8, [HAB2, HAB], cap0=METAL_DK)
        lathe(d, [(0.06, 0.04), (0.3, 0.1), (0.48, 0.24)], 8, [HAB, HAB3], inward=True, cap0=HAB3)
        box(mb, -0.12, 0.12, -0.12, 0.12, 0.0, 0.1, col)
    elif kind == "case":
        box(mb, -0.45, 0.45, -0.28, 0.28, 0.0, 0.4, "F2C230", top="D9AD33")
        box(mb, -0.47, 0.47, -0.3, 0.3, 0.24, 0.3, METAL_XDK)
        box(mb, -0.14, 0.14, -0.04, 0.04, 0.4, 0.48, METAL_XDK)
    return mb

def build_props(root):
    objs, spots = [], []
    count = {}
    for sx in (1, -1):
        col, _ = team(sx)
        dk = "A82A22" if sx > 0 else "1C56AA"
        for k, (kind, x, y, turn) in enumerate(PROPS):
            count[kind] = count.get(kind, 0) + 1
            ob = prop_mesh(kind, k, col, dk).build("BRK_%s_%02d" % (kind, count[kind]), loc=(sx * x, y, height(x, y) + 0.03), parent=root)
            ob.rotation_euler = (0.0, 0.0, math.radians(turn if sx > 0 else 180.0 - turn))
            objs.append(ob)
            spots.append((sx * x, y))
    return objs, spots

# ---------------------------------------------------------------- beyond the rim: the main base, the launch pad, the solar field, the far buttes

BUTTES = [
    # x, y, radius, height
    (-150.0, 150.0, 34.0, 44.0), (190.0, 70.0, 26.0, 36.0), (130.0, -180.0, 40.0, 50.0), (-235.0, -95.0, 30.0, 40.0), (30.0, 250.0, 48.0, 58.0), (-70.0, -245.0, 36.0, 46.0),
    (310.0, 215.0, 60.0, 78.0), (-330.0, 170.0, 55.0, 72.0), (270.0, -270.0, 50.0, 66.0), (-190.0, -310.0, 58.0, 80.0), (420.0, -20.0, 64.0, 70.0), (-430.0, -60.0, 60.0, 64.0),
    (98.0, 60.0, 5.5, 13.0), (-103.0, -56.0, 6.5, 15.0), (-90.0, 64.0, 4.5, 11.0), (106.0, -62.0, 5.0, 12.0), (-126.0, 10.0, 7.0, 17.0), (128.0, -8.0, 6.0, 14.0),
]

def build_rocket(mb, glow, root, x, y):
    z = far(x, y)
    M = place(x, y, z, 0.0)
    m, g = X(mb, M), X(glow, M)
    box(m, -11.0, 11.0, -11.0, 11.0, -6.0, 1.2, PAD[2], top=PAD[0])
    box(m, -4.5, 4.5, -4.5, 4.5, 1.2, 2.6, PAD_DK, top=METAL_DK)
    lathe(m, [(2.2, 2.6), (2.9, 4.2), (2.9, 15.0), (2.9, 15.8), (2.9, 29.0), (2.9, 29.8), (2.6, 33.0), (1.5, 38.5), (0.35, 42.5)], 12,
          [METAL_DK, HAB, ORANGE, HAB2, ORANGE, HAB, HAB2, HAB], cap1=METAL_DK)
    for k in range(4):
        a = PI / 4 + k * PI / 2
        bx, by = 3.9 * math.cos(a), 3.9 * math.sin(a)
        lathe(m, [(1.0, 2.6), (1.3, 3.6), (1.3, 17.0), (1.3, 17.6), (0.2, 21.0)], 8, [METAL_DK, HAB2, ORANGE, HAB], cx=bx, cy=by)
    T = place(x - 8.5, y, z + 1.2, 0.0)
    lattice(mb, T, 40.0, 2.2, 1.6, 10, ORANGE_DK, t=0.3)
    t = X(mb, T)
    for hz in (12.0, 24.0, 34.0):
        box(t, 0.0, 6.2, -0.5, 0.5, hz, hz + 0.6, METAL[0])
    box(t, -2.0, 2.0, -2.0, 2.0, 40.0, 40.6, METAL_DK)
    beam(t, (0, 0, 40.6), (0, 0, 46.0), 0.2, METAL[0])
    mk("MK_BLINK_rocket", (x - 8.5, y, z + 47.4), parent=root)
    for k in range(4):
        a = k * PI / 2 + 0.4
        px, py = 13.5 * math.cos(a), 13.5 * math.sin(a)
        beam(m, (px, py, -2.0), (px, py, 9.0), 0.3, METAL[0])
        box(g, px - 0.6, px + 0.6, py - 0.6, py + 0.6, 9.0, 9.5, WARM)

def build_scenery(root, glow, gl):
    mb, rocks = MB(), MB()
    rnd = random.Random(8)
    objs = []
    # the main base on the north rim: three domes joined by tubes, a tank on legs, the pipe down to the tube in the basin
    homes = [(-30.0, 62.0, 10.0, -60.0), (-8.0, 70.0, 6.5, -90.0), (15.0, 61.0, 8.5, -120.0)]
    for x, y, r, rot in homes:
        dome(mb, glow, x, y, far(x, y) - 0.3, r, rot, stripe=TEAL, n=16, lit=WARM2 if r > 7 else CYAN)
    for (ax, ay, ar, _), (bx, by, br, _) in zip(homes, homes[1:]):
        l = math.hypot(bx - ax, by - ay)
        mx, my = (ax + bx) / 2, (ay + by) / 2
        tank(mb, place(mx, my, far(mx, my) - 0.8, math.degrees(math.atan2(by - ay, bx - ax))), l - ar - br + 2.5, 1.7, HAB, HAB2, lift=-0.3)
    tz = far(-52.0, 58.0)
    lattice(mb, place(-52.0, 58.0, tz - 1.0, 0.0), 8.0, 2.4, 1.8, 3, METAL[0], t=0.25)
    ball(mb, (-52.0, 58.0, tz + 9.6), 3.6, [HAB2, HAB, HAB, ORANGE, HAB, HAB2], n=10, m=6)
    i = min((i for i in range(len(OUTLINE)) if OUTLINE[i][1] > 0), key=lambda i: abs(OUTLINE[i][0] - 5.0))
    pipe = [(OUTLINE[i][0], TUBE_Y1 + 0.8, 5.3)]
    for ring in CLIFF_RINGS[2:]:
        pipe.append((ring[i][0], ring[i][1] - 0.35, ring[i][2] + 0.45))
    for d in (46.0, 52.0, 58.0):
        pipe.append((OUTLINE[i][0] + (d - 44.0) * 0.3, d, far(OUTLINE[i][0], d) + 0.6))
    tube(mb, pipe, 0.3, 6, ORANGE_DK)
    for px, py, pz in pipe[-3:]:
        box(mb, px - 0.18, px + 0.18, py - 0.18, py + 0.18, pz - 2.0, pz - 0.25, METAL_DK)
    # the comm tower, radar masts on the rim behind each mesa
    cz = far(42.0, 58.0)
    lattice(mb, place(42.0, 58.0, cz - 1.0, 0.0), 28.0, 2.0, 0.5, 9, METAL[0], t=0.2)
    for hz, rot in ((19.0, 200.0), (22.5, 300.0)):
        d = X(mb, place(42.0, 58.0, cz + hz, rot) @ Matrix.Translation((1.0, 0, 0)) @ Matrix.Rotation(math.radians(80), 4, "Y"))
        lathe(d, [(0.1, 0.0), (0.8, 0.15), (1.3, 0.5)], 10, [HAB2, HAB], cap0=METAL_DK)
        lathe(d, [(0.1, 0.05), (0.8, 0.2), (1.3, 0.55)], 10, [HAB, HAB3], inward=True, cap0=HAB3)
    mk("MK_BLINK_comm", (42.0, 58.0, cz + 27.3), parent=root)
    k = 0
    for sx in (1, -1):
        for sy in (-1, 1):
            k += 1
            x, y = sx * 77.5, sy * 18.0
            objs.append(radar(mb, root, "%02d" % k, x, y, far(x, y), 7.5, 0.0 if sx > 0 else 180.0))
        # a field post and a small dome beyond each end
        x, y = sx * 90.0, -4.0
        dome(mb, glow, x, y, far(x, y) - 0.3, 6.0, 180.0 if sx > 0 else 0.0, stripe=team(sx)[0], n=14)
    build_rocket(mb, glow, root, 96.0, 112.0)
    # the solar field on the south rim, facing the sun
    for row in range(3):
        for col in range(4):
            x, y = -27.0 + 18.0 * col + (5.0 if row % 2 else 0.0), -53.0 - 7.5 * row
            if far(x, y) - far(x, y + 5.0) > 2.5:
                continue
            solar_row(mb, gl, place(x, y, far(x, y) - 0.4, 0.0), 6, post=1.9)
    # the drill rig beyond the blue end, its spoil heap
    dz = far(-96.0, 34.0)
    lattice(mb, place(-96.0, 34.0, dz - 1.0, 45.0), 24.0, 3.6, 0.7, 8, ORANGE_DK, t=0.26)
    box(mb, -103.0, -99.0, 30.0, 36.0, dz - 1.0, dz + 3.2, HAB2, top=METAL[0])
    tube(mb, [(-96.0, 34.0, dz + 23.0), (-96.0, 34.0, dz - 1.0)], 0.3, 6, METAL_DK)
    strata_rock(rocks, -88.0, 42.0, dz - 1.5, 6.0, 4.0, rnd, DUST_DK, DUST[0], n=9, levels=3, taper=0.3)
    # buttes on the horizon, stacks on the rim
    for x, y, r, h in BUTTES:
        strata_rock(rocks, x, y, far(x, y) - 3.0, r, h + 3.0, rnd, STRATA, CAP[rnd.randrange(2)], n=12 if r > 20 else 8, levels=max(4, int(h / (4.5 if r > 20 else 2.0))),
                    taper=rnd.uniform(0.45, 0.7) if r > 20 else rnd.uniform(0.3, 0.5), rough=0.28, squash=rnd.uniform(0.8, 1.3), rot=rnd.uniform(0, PI))
    # boulders on the rim and at the cliff's foot (behind the wall), pebbles on the field
    n = len(OUTLINE)
    for i in range(n):
        x, y = OUTLINE[i]
        if rnd.random() < 0.5 and not (abs(x) < TUBE_X + 2 and y > 0) and not (abs(y) < 10.5 and abs(x) > 60):
            o = rnd.uniform(0.5, 1.4)
            rock(rocks, x + OUT_N[i][0] * o, y + OUT_N[i][1] * o, OUT_Z[i] + 0.3, rnd.uniform(0.45, 1.25), rnd, ROCK, ROCK_DK)
        if rnd.random() < 0.45:
            o = rnd.uniform(9.0, 30.0)
            px, py = x + OUT_N[i][0] * o, y + OUT_N[i][1] * o
            rock(rocks, px, py, far(px, py) + 0.1, rnd.uniform(0.5, 1.5), rnd, ROCK, ROCK_DK, n=7)
    pebbles = 0
    for _ in range(900):
        x, y = rnd.uniform(-HX, HX), rnd.uniform(-HY, HY)
        a = abs(x)
        if outline_sd(x, y) > -1.6 or foot_dist(x, y) < 1.2 or math.hypot(a - BASE_A, y) < PAD_R + 1.0 or (a < TUBE_X + 1 and y > TUBE_Y0 - 1.5):
            continue
        if in_mesa(x, y) and y > 23.0 and a < AC_N + 0.5:
            continue
        z = height(x, y)
        if max(abs(height(x + 0.9, y) - z), abs(height(x - 0.9, y) - z), abs(height(x, y + 0.9) - z), abs(height(x, y - 0.9) - z)) > 0.4:
            continue
        rock(rocks, x, y, z + 0.02, rnd.uniform(0.09, 0.22), rnd, ROCK, ROCK_DK, n=5)
        pebbles += 1
    objs.append(mb.build("DECO_%s_far" % N_, parent=root))
    objs.append(rocks.build("DECO_%s_rocks" % N_, parent=root))
    return objs, pebbles

# ---------------------------------------------------------------- the checks and the export

def drive_check():
    """A coarse copy of the bots' grid over the height function: every start and both pads in one piece."""
    c = 2.5
    nx, ny = int(2 * HX / c), int(2 * HY / c)
    def centre(i, j):
        return -HX + c * (i + 0.5), -HY + c * (j + 0.5)
    hs, open_ = {}, set()
    for j in range(ny):
        for i in range(nx):
            x, y = centre(i, j)
            if outline_sd(x, y) > -1.3 or foot_dist(x, y) < 1.3:
                continue
            open_.add((i, j))
            hs[(i, j)] = height(x, y)
    def cell(x, y):
        return int((x + HX) / c), int((y + HY) / c)
    start = cell(SPAWNS[0][0], SPAWNS[0][1])
    seen, todo = {start}, [start]
    while todo:
        i, j = todo.pop()
        for di in (-1, 0, 1):
            for dj in (-1, 0, 1):
                q = (i + di, j + dj)
                if q in open_ and q not in seen and abs(hs[q] - hs[(i, j)]) <= 1.1:
                    seen.add(q)
                    todo.append(q)
    goals = [(sx * x, y) for sx in (1, -1) for x, y in SPAWNS + [(BASE_A, 0.0)]]
    lost = [g for g in goals if cell(*g) not in seen]
    return len(open_), len(open_ - seen), lost

def main():
    global COLB
    L.new_scene()
    root = mk("ARENA_%s" % N_, (0, 0, 0), display="PLAIN_AXES", size=3.0)
    mk("MK_ARENA_CENTER", (0, 0, 0), parent=root)
    COLB = MB()
    objs = []
    ground_ob, n_ground = build_ground(root)
    objs.append(ground_ob)
    objs.append(build_cliff(root))
    land, n_land = build_far_land(root)
    objs.append(land)
    objs.append(build_walls(root))
    o, glow, gl = build_base(root)
    objs += o
    o, pebbles = build_scenery(root, glow, gl)
    objs += o
    o, prop_spots = build_props(root)
    objs += o
    objs.append(glow.build("DECO_%s_glow_lights" % N_, parent=root))
    objs.append(gl.build("DECO_%s_gloss_glass" % N_, parent=root))
    objs.append(COLB.build("COL_%s_obstacles" % N_, parent=root))
    assert not L._P["new"], "palette untouched"

    # the markers: the pads' middles, the starts facing the field
    for name, sx in (("RED", 1), ("BLUE", -1)):
        mk("MK_%s_BASE" % name, (sx * BASE_A, 0.0, MESA_Z), parent=root)
        for k, (x, y) in enumerate(SPAWNS):
            spawn_marker("MK_%s_SPAWN_%02d" % (name, k + 1), sx * x, y, MESA_Z, (-sx, 0.0), root)
    for k, (x, y) in enumerate(((20.0, -8.0), (-20.0, 8.0), (-34.0, -24.0), (38.0, 24.0), (0.0, -30.0))):
        mk("MK_DUST_%02d" % (k + 1), (x, y, height(x, y) + 0.3), parent=root)

    room = min(foot_dist(sx * x, y) for sx in (1, -1) for x, y in SPAWNS)
    apart = min(math.hypot(a[0] - b[0], a[1] - b[1]) for i, a in enumerate(SPAWNS) for b in SPAWNS[i + 1:])
    edge = min(-outline_sd(x, y) for x, y in SPAWNS)
    assert room > 3.0 and apart >= 6.0 and edge > 3.0, "starts: %.1f m to an obstacle, %.1f m apart, %.1f m to the wall" % (room, apart, edge)
    assert all(in_mesa(x, y) and abs(mesa_h(x, y) - MESA_Z) < 0.01 for x, y in SPAWNS + [(BASE_A, 0.0)]), "a start or a pad is off the mesa's top"
    starts = [(sx * x, y) for sx in (1, -1) for x, y in SPAWNS]
    prop_room = min(min(math.hypot(px - x, py - y) for x, y in starts) for px, py in prop_spots)
    assert prop_room > 3.0 and all(math.hypot(abs(px) - BASE_A, py) > PAD_R + 1.0 and foot_dist(px, py) > 0.7 for px, py in prop_spots), "a loose prop on a start, a pad or in something solid"
    n_open, cut_off, lost = drive_check()
    assert not lost, "no way to %s" % lost
    red, blue = sorted(foot_mirror(1)), sorted(foot_mirror(-1))
    assert len(red) == len(blue) and all(abs(a[0] - b[0]) + abs(a[1] - b[1]) < 0.01 for a, b in zip(red, blue)), "the obstacles are not mirrored"

    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND, compress=False)
    per, total = L.stats()
    export_fbx(OUT_FBX)
    print("EXPORTED", OUT_FBX, os.path.getsize(OUT_FBX))
    rep = dict(fbx=OUT_FBX, tris_total=total, per_object=per, ground_tris=n_ground, land_tris=n_land, pebbles=pebbles, obstacles=len(FOOT), loose_props=len(prop_spots),
               field=dict(half=[HX, HY], mesa_top=MESA_Z, pads=[[BASE_A, 0.0], [-BASE_A, 0.0]], crater=CR, ramps=dict(foot=RAMP_A0, top=RAMP_A1, side=RAMP_Y),
                          tube=[TUBE_X, TUBE_Y0, TUBE_Y1]),
               starts=dict(each_side=len(SPAWNS), clearance=round(room, 2), apart=round(apart, 2), to_wall=round(edge, 2)),
               drive=dict(open_cells=n_open, cut_off=cut_off, unreachable_goals=len(lost)),
               objects=[x.name for x in objs], markers=[o.name for o in bpy.data.objects if o.name.startswith("MK_")])
    json.dump(rep, open(OUT_REPORT, "w"), indent=1)
    print("TRIS", total, "GROUND", n_ground, "LAND", n_land, "PEBBLES", pebbles, "OBSTACLES", len(FOOT), "PROPS", len(prop_spots), "START ROOM %.1f" % room, "OPEN", n_open, "CUT OFF", cut_off)
    print("REPORT", OUT_REPORT)

def foot_mirror(sx):
    """The middles of one half's obstacles, x counted away from the middle of the field."""
    out = []
    for q in FOOT:
        cx, cy = sum(p[0] for p in q) / len(q), sum(p[1] for p in q) / len(q)
        if abs(cx) > 1e-6 and (cx > 0) == (sx > 0):
            out.append((round(abs(cx), 2), round(cy, 2)))
    return out

main()
