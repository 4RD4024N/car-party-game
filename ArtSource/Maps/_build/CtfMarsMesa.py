# -*- coding: utf-8 -*-
# CtfMarsMesa.py - BAYRAK KAPMA: Mars Ussu's new two-level layout (code arena parts, FBX).
# Run: blender -b --factory-startup --python ArtSource/Maps/_build/CtfMarsMesa.py
# Out: Assets/_Game/Art/Resources/Party/CtfMarsMesa*.fbx, ArtSource/Maps/CtfMarsMesa.blend, ArtSource/Maps/_build/CtfMarsMesa_report.json
# dims (X, Y, Z) = the Unity box's (x, z, y). Blender (x, y, z) arrives in Unity as local (x, z, y) (see ArenaKit.Dress).
# Layout numbers (metres from the arena's centre), the same as CaptureTheFlagMode.CtfMarsMesa.cs:
#   mesa top +4 over |x| >= 44; ramps |x| 24..44, |z| 27.4..37.4; crater flat r < 13 at -2, rim r = 22 at 0;
#   tubes |x| < 15, |z| 31.4..37.4 (mouth 5 wide, 4.4 high); base pads at |x| = 56.
import bpy, math, os, sys, json, random

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.abspath(os.path.join(HERE, "..", "..", "Party", "_build")))
import build_bomb_factory as F  # noqa: E402

A = F.A
b2, cyl, pprism, revolve, beam, octagon = F.b2, F.cyl, F.pprism, F.revolve, F.beam, F.octagon

DUST = "#C66A3D"; DUST_L = "#C46A45"; DUST_D = "#9C4F32"; DUST_DD = "#4A4034"      # Plaster
ROCK = "#8D8478"; ROCK_D = "#7D746A"; ROCK_DD = "#665C52"; ROCK_K = "#5B5146"      # RockCliff
PAD = "#B9B8B0"; PAD2 = "#B0AFA8"; PAD_L = "#D0CFC8"                                # Concrete
HZ_Y = "#F5CC1A"; HZ_K = "#1F1F24"
METAL = "#8F979F"; METAL_D = "#5A5F66"; METAL_DD = "#4A4E54"; METAL_L = "#B6BDC4"   # PaintedMetal
HAB = "#E6E6EA"; HAB2 = "#C9CDD2"; ORANGE = "#D9731A"; ORANGE_D = "#A65C2A"; INK = "#121214"; RED = "#CC1F1A"
GLASS = "#3B4F60"; LAMP = "#FFE27A"; CYAN = "#22E6FF"
SOLAR = "#172438"

MESA_EDGE, MESA_TOP = 44.0, 4.0
FLAT_R, RIM_R, BOWL = 13.0, 22.0, -2.0
LOW_X, LOW_Y = 44.2, 38.4
STONE_MAX = 0.2
TOP_MAX = 4.05


def patch(x, y):
    n = math.sin(x * 0.19 + 1.3) * math.sin(y * 0.23 - 0.7) + 0.5 * math.sin(x * 0.07 - y * 0.11 + 0.4)
    return DUST_L if n > 0.32 else DUST_D if n < -0.42 else DUST


def bowl_z(r):
    if r <= FLAT_R:
        return BOWL
    if r >= RIM_R:
        return 0.0
    return BOWL * (RIM_R - r) / (RIM_R - FLAT_R)


def rect_reach(a):
    """From the middle along angle a to the edge of the low ground's rectangle."""
    c, s = abs(math.cos(a)), abs(math.sin(a))
    return min(LOW_X / c if c > 1e-6 else 1e9, LOW_Y / s if s > 1e-6 else 1e9)


def low_ground(mb):
    """The floor between the mesas with the crater bowl in it: one surface, no underside. Facets in dust and rock tones,
    twin rover ruts and concrete aprons at the tube mouths a little above it, some stones."""
    corner = math.atan2(LOW_Y, LOW_X)
    angles = sorted([2 * math.pi * i / 48 for i in range(48)] +
                    [corner, math.pi - corner, math.pi + corner, 2 * math.pi - corner])
    n = len(angles)
    radii = [5.0, 9.0, FLAT_R, 16.0, 19.0, RIM_R]
    outer = [0.2, 0.45, 0.7, 1.0]

    def ring(k, a):
        if k < len(radii):
            r = radii[k]
        else:
            r = RIM_R + (rect_reach(a) - RIM_R) * outer[k - len(radii)]
        return (r * math.cos(a), r * math.sin(a), bowl_z(r))

    rings = len(radii) + len(outer)
    for i in range(n):
        a0, a1 = angles[i], angles[(i + 1) % n]
        mb.face([(0, 0, BOWL), ring(0, a0), ring(0, a1)], DUST_DD, hint=(0, 0, 1))
        for k in range(rings - 1):
            p = [ring(k, a0), ring(k, a1), ring(k + 1, a1), ring(k + 1, a0)]
            cx, cy = sum(q[0] for q in p) / 4, sum(q[1] for q in p) / 4
            r = math.hypot(cx, cy)
            ang = (a0 + a1) / 2
            if k == 0:
                col = DUST_DD if i % 3 == 0 else DUST_D
            elif k == 1:
                col = DUST_D
            elif k == 2:
                col = ROCK_DD if i % 5 == 0 else ROCK_K
            elif k == 3:
                col = ROCK_D if i % 2 == 0 else ROCK_DD
            elif k == 4:
                col = DUST_D if i % 3 == 0 else ROCK
            elif k == 5 and math.sin(ang * 7 + 1.0) > 0.55:
                col = DUST_L   # the bright rays of what the impact threw out
            elif k == 6 and math.sin(ang * 7 + 1.0) > 0.75:
                col = DUST_L
            else:
                col = patch(cx, cy)
            mb.face(p, col, hint=(0, 0, 1))

    # Twin dashed ruts along both long lanes and round the crater's floor.
    def rut(path, z, cols):
        for j in range(0, len(path) - 1, 2):
            (x0, y0), (x1, y1) = path[j], path[j + 1]
            dx, dy = x1 - x0, y1 - y0
            ln = math.hypot(dx, dy)
            if ln < 1e-4:
                continue
            ax, ay = -dy / ln * 0.2, dx / ln * 0.2
            mb.face([(x0 - ax, y0 - ay, z), (x1 - ax, y1 - ay, z), (x1 + ax, y1 + ay, z), (x0 + ax, y0 + ay, z)],
                    cols[j // 2 % len(cols)], hint=(0, 0, 1))

    for sy in (-1, 1):
        for off in (-0.9, 0.9):
            path = []
            x = -14.5
            while x < 14.5:
                path.append((x, sy * (25.5 + off + 1.2 * math.sin(x / 9.0))))
                x += 0.9
            rut(path, 0.015, (DUST_D, DUST_DD))
    for rr in (10.3, 11.5):
        path = [(rr * math.cos(t * 0.11), rr * math.sin(t * 0.11)) for t in range(0, 50)]
        rut(path, BOWL + 0.015, (DUST_DD,))

    # Concrete aprons from each tube's mouth to the foot of the ramp, a hazard line on them.
    for sx in (-1, 1):
        for sy in (-1, 1):
            x0, x1 = sorted((sx * 15.3, sx * 23.9))
            y0, y1 = sorted((sy * 27.6, sy * 37.3))
            nx = 4
            for i in range(nx):
                ax, bx = x0 + (x1 - x0) * i / nx, x0 + (x1 - x0) * (i + 1) / nx
                mb.face([(ax, y0, 0.015), (bx, y0, 0.015), (bx, y1, 0.015), (ax, y1, 0.015)], PAD if i % 2 == 0 else PAD2, hint=(0, 0, 1))
            ya, yb = sorted((sy * 28.1, sy * 28.5))
            m = 8
            for i in range(m):
                ax, bx = x0 + 0.2 + (x1 - x0 - 0.4) * i / m, x0 + 0.2 + (x1 - x0 - 0.4) * (i + 1) / m
                mb.face([(ax, ya, 0.03), (bx, ya, 0.03), (bx, yb, 0.03), (ax, yb, 0.03)], HZ_Y if i % 2 == 0 else HZ_K, hint=(0, 0, 1))

    # Stones (only looks: low enough to drive over), never on the aprons or in a tube.
    rnd = random.Random(1951)
    placed, tries = [], 0
    while len(placed) < 36 and tries < 600:
        tries += 1
        x, y = rnd.uniform(-43, 43), rnd.uniform(-37, 37)
        if math.hypot(x, y) < RIM_R + 1.5 or (abs(x) < 24.5 and abs(y) > 27):
            continue
        if any(math.hypot(x - a, y - b) < 2.0 for a, b in placed):
            continue
        placed.append((x, y))
        r = rnd.uniform(0.2, 0.55)
        top = rnd.uniform(0.09, STONE_MAX - 0.01)
        cyl(mb, x, y, -0.03, top, r, r * rnd.uniform(0.5, 0.7), 5, rnd.choice((ROCK, ROCK_D, ROCK_DD)), rot=rnd.uniform(0, 1), bottom=False)
    cyl(mb, 36.0, 11.0, -0.03, STONE_MAX, 0.5, 0.3, 5, ROCK_D, bottom=False)  # the tallest: it sets the model's height


def mesa_top(mb):
    """The +X mesa in arena coordinates: red rock cliffs in strata (recessed up to 25 cm from the collider's plane), a
    dusty top, concrete roads from the ramps' tops, the base's landing pad. Open underneath."""
    x0, x1, y0, y1 = MESA_EDGE, 72.0, -40.0, 40.0
    # The top in cells of dust tones.
    step = 4.0
    nx, ny = int(round((x1 - x0) / step)), int(round((y1 - y0) / step))
    for i in range(nx):
        for j in range(ny):
            ax, bx = x0 + i * step, x0 + (i + 1) * step
            ay, by = y0 + j * step, y0 + (j + 1) * step
            mb.face([(ax, ay, MESA_TOP), (bx, ay, MESA_TOP), (bx, by, MESA_TOP), (ax, by, MESA_TOP)], patch(ax * 1.7, ay * 1.3), hint=(0, 0, 1))
    # The cliff front: columns of strata, each corner set back a little by chance.
    rows = [(-0.5, ROCK_DD), (0.9, DUST_D), (1.8, ROCK_D), (2.7, ROCK_K), (3.4, DUST)]
    zs = [r[0] for r in rows] + [MESA_TOP]
    rnd = random.Random(2021)
    cols = int((y1 - y0) / 3.2)
    back = [[0.0 if k == len(zs) - 1 else rnd.uniform(0.0, 0.25) for k in range(len(zs))] for _ in range(cols + 1)]
    for c in range(cols):
        ya, yb = y0 + (y1 - y0) * c / cols, y0 + (y1 - y0) * (c + 1) / cols
        for k in range(len(zs) - 1):
            pa = (x0 + back[c][k], ya, zs[k])
            pb = (x0 + back[c + 1][k], yb, zs[k])
            pc = (x0 + back[c + 1][k + 1], yb, zs[k + 1])
            pd = (x0 + back[c][k + 1], ya, zs[k + 1])
            col = rows[k][1]
            if (c * 7 + k * 3) % 5 == 0:
                col = ROCK_K if col != ROCK_K else ROCK_DD
            mb.face([pa, pb, pc], col, hint=(-1, 0, 0))
            mb.face([pa, pc, pd], col, hint=(-1, 0, 0))
    # The three sides nobody drives along: plain rock, closed so the sky never shows through from a far camera.
    mb.face([(x1, y0, -0.5), (x1, y1, -0.5), (x1, y1, MESA_TOP), (x1, y0, MESA_TOP)], ROCK_DD, hint=(1, 0, 0))
    for sy, y in ((-1, y0), (1, y1)):
        for i, (za, zb, col) in enumerate(((-0.5, 1.8, ROCK_DD), (1.8, MESA_TOP, ROCK_D))):
            mb.face([(x0, y, za), (x1, y, za), (x1, y, zb), (x0, y, zb)], col, hint=(0, sy, 0))

    # Roads (1.2 cm proud): straight in from each ramp's top, then to the pad.
    road = MESA_TOP + 0.012
    for s in (-1, 1):
        rect = [(44.05, s * 27.6), (54.0, s * 27.6), (54.0, s * 37.2), (44.05, s * 37.2)]
        diag = [(47.0, s * 27.55), (54.0, s * 27.55), (58.5, s * 10.5), (51.0, s * 10.5)]
        pprism(mb, rect, MESA_TOP - 0.01, road, PAD2, bottom=False)
        pprism(mb, diag, MESA_TOP - 0.01, road, PAD2, bottom=False)
        # A dark centre line in dashes on the straight part
        for k in range(4):
            xa = 45.0 + k * 2.2
            mb.face([(xa, s * 32.2, road + 0.006), (xa + 1.2, s * 32.2, road + 0.006), (xa + 1.2, s * 32.6, road + 0.006), (xa, s * 32.6, road + 0.006)],
                    HZ_Y, hint=(0, 0, 1))

    # The landing pad: eight concrete sectors, a hazard ring outside the base's own ring, lights on the rim.
    cx = 56.0
    pad_r, pad_top = 11.0, MESA_TOP + 0.02
    for q in range(8):
        t0, t1 = 2 * math.pi * q / 8, 2 * math.pi * (q + 1) / 8
        pts = [(cx, 0.0)] + [(cx + pad_r * math.cos(t0 + (t1 - t0) * m / 4), pad_r * math.sin(t0 + (t1 - t0) * m / 4)) for m in range(5)]
        pprism(mb, pts, MESA_TOP - 0.012, pad_top, PAD if q % 2 == 0 else PAD2, bottom=False)
    ri, ro = 9.2, 10.2
    for q in range(28):
        t0, t1 = 2 * math.pi * q / 28, 2 * math.pi * (q + 1) / 28
        mb.face([(cx + ri * math.cos(t0), ri * math.sin(t0), pad_top + 0.004), (cx + ro * math.cos(t0), ro * math.sin(t0), pad_top + 0.004),
                 (cx + ro * math.cos(t1), ro * math.sin(t1), pad_top + 0.004), (cx + ri * math.cos(t1), ri * math.sin(t1), pad_top + 0.004)],
                HZ_Y if q % 2 == 0 else HZ_K, hint=(0, 0, 1))
    for q in range(8):
        a = 2 * math.pi * q / 8 + math.pi / 8
        cyl(mb, cx + 10.7 * math.cos(a), 10.7 * math.sin(a), pad_top - 0.01, TOP_MAX, 0.16, 0.12, 6, CYAN, top=CYAN, bottom=False)


def ramp(mb):
    """10 wide, 20 long, rising 4 toward +Y (a parapet and a 1.2 m rail on both sides, so it can go either way round).
    Concrete deck, hazard edges, chevrons; solid sides; open underneath and at the top, where the mesa is."""
    L, W, IN = 20.0, 5.0, 4.7

    def z_at(y):
        return (y + L / 2) / L * MESA_TOP

    rows = 10
    for r in range(rows):
        ya, yb = -L / 2 + L * r / rows, -L / 2 + L * (r + 1) / rows
        za, zb = z_at(ya), z_at(yb)
        cols = [(-IN, -3.9, HZ_Y if r % 2 == 0 else HZ_K), (-3.9, 0.0, PAD if r % 2 == 0 else PAD2),
                (0.0, 3.9, PAD2 if r % 2 == 0 else PAD), (3.9, IN, HZ_K if r % 2 == 0 else HZ_Y)]
        for xa, xb, col in cols:
            mb.face([(xa, ya, za), (xb, ya, za), (xb, yb, zb), (xa, yb, zb)], col, hint=(0, -0.2, 1))
    for s in (-1, 1):
        xo, xi = s * W, s * IN
        # The solid side under the parapet
        mb.face([(xo, -L / 2, 0.0), (xo, L / 2, 0.0), (xo, L / 2, MESA_TOP)], METAL_DD, hint=(s, 0, 0))
        # The parapet, on the deck's slope
        h = 0.25
        y0, y1 = -L / 2, L / 2
        z0, z1 = z_at(y0), z_at(y1)
        mb.face([(xo, y0, z0), (xo, y1, z1), (xo, y1, z1 + h), (xo, y0, z0 + h)], METAL_D, hint=(s, 0, 0))
        mb.face([(xi, y0, z0), (xi, y1, z1), (xi, y1, z1 + h), (xi, y0, z0 + h)], METAL_D, hint=(-s, 0, 0))
        mb.face([(xo, y0, z0 + h), (xo, y1, z1 + h), (xi, y1, z1 + h), (xi, y0, z0 + h)], METAL, hint=(0, -0.2, 1))
        mb.face([(xo, y0, z0), (xi, y0, z0), (xi, y0, z0 + h), (xo, y0, z0 + h)], METAL_D, hint=(0, -1, 0))
        # Posts and two bars
        xm = s * 4.85
        for k in range(6):
            y = -L / 2 + 0.2 + (L - 0.27) * k / 5
            top = z_at(y) + 1.2
            if k == 5:
                top = MESA_TOP + 1.2
            b2(mb, xm - 0.07, xm + 0.07, y - 0.07, y + 0.07, z_at(y) + h - 0.03, top, METAL_L, skip=("-z",))
        beam(mb, (xm, y0 + 0.2, z_at(y0 + 0.2) + 1.1), (xm, y1 - 0.2, z_at(y1 - 0.2) + 1.1), 0.1, ORANGE)
        beam(mb, (xm, y0 + 0.2, z_at(y0 + 0.2) + 0.68), (xm, y1 - 0.2, z_at(y1 - 0.2) + 0.68), 0.07, METAL_D)


def tube(mb):
    """The enclosed habitat tube, 6 x 30 x 5 along Y, open at both ends, no floor of its own (a thin deck inside): a white
    pressure hull with ribs and windows outside; a 5 m wide, 4.4 m high lit passage inside."""
    HALF = 15.0
    def section(W, Wt, Hv, H):
        return [(W, 0.0), (W, Hv), (Wt, H), (-Wt, H), (-W, Hv), (-W, 0.0)]
    body = section(2.85, 1.75, 3.2, 4.85)
    rib = section(3.0, 1.85, 3.2, 5.0)
    inner = section(2.5, 1.4, 3.2, 4.4)
    norm = [(1, 0, 0), (0.6, 0, 0.8), (0, 0, 1), (-0.6, 0, 0.8), (-1, 0, 0)]

    def shell(sec, ya, yb, cols, inside=False):
        for e in range(5):
            a, b = sec[e], sec[e + 1]
            n = norm[e]
            if inside:
                n = (-n[0], 0, -n[2])
            mb.face([(a[0], ya, a[1]), (a[0], yb, a[1]), (b[0], yb, b[1]), (b[0], ya, b[1])], cols[e], hint=n)

    def annulus(outer, inn, y, sign, cols):
        for e in range(5):
            mb.face([(outer[e][0], y, outer[e][1]), (outer[e + 1][0], y, outer[e + 1][1]), (inn[e + 1][0], y, inn[e + 1][1]), (inn[e][0], y, inn[e][1])],
                    cols[e], hint=(0, sign, 0))

    ribs = [(-HALF, -14.2), (-9.3, -8.7), (-3.3, -2.7), (2.7, 3.3), (8.7, 9.3), (14.2, HALF)]
    body_cols = (HAB, HAB2, HAB, HAB2, HAB)
    rib_cols = (METAL, METAL_D, METAL, METAL_D, METAL)
    for k, (ya, yb) in enumerate(ribs):
        shell(rib, ya, yb, rib_cols)
        if ya > -HALF:
            annulus(rib, body, ya, -1, (METAL_D,) * 5)
        if yb < HALF:
            annulus(rib, body, yb, 1, (METAL_D,) * 5)
        if k < len(ribs) - 1:
            shell(body, yb, ribs[k + 1][0], body_cols)
            # Windows and an orange band on both long sides
            mid = (yb + ribs[k + 1][0]) / 2
            for s in (-1, 1):
                xa, xb = sorted((s * 2.85, s * 2.88))
                skip = ("-x",) if s > 0 else ("+x",)
                for dy in (-1.5, 1.5):
                    b2(mb, xa, xb, mid + dy - 0.75, mid + dy + 0.75, 1.5, 2.6, GLASS, skip=skip)
                xa, xb = sorted((s * 2.85, s * 2.87))
                b2(mb, xa, xb, yb + 0.02, ribs[k + 1][0] - 0.02, 0.55, 0.95, ORANGE, skip=skip)
            # A vent on the roof
            b2(mb, -0.5, 0.5, mid - 0.7, mid + 0.7, 4.85, 4.98, METAL_D, top=METAL, skip=("-z",))
    # The mouths: hazard frames
    hz = (HZ_Y, HZ_K, HZ_Y, HZ_K, HZ_Y)
    annulus(rib, inner, HALF, 1, hz)
    annulus(rib, inner, -HALF, -1, hz)
    # Inside
    for i in range(5):
        ya, yb = -HALF + i * 6.0, -HALF + (i + 1) * 6.0
        shell(inner, ya, yb, (HAB2 if i % 2 else HAB, METAL_L, METAL_D, METAL_L, HAB2 if i % 2 else HAB), inside=True)
        # Ceiling lamps and wall lights, 2 cm proud
        b2(mb, -0.45, 0.45, ya + 1.2, yb - 1.2, 4.38, 4.4, LAMP, skip=("+z",))
        for s in (-1, 1):
            xa, xb = sorted((s * 2.48, s * 2.5))
            skip = ("+x",) if s > 0 else ("-x",)
            b2(mb, xa, xb, ya + 0.6, yb - 0.6, 2.35, 2.5, CYAN, skip=skip)
            xa, xb = sorted((s * 2.47, s * 2.5))
            b2(mb, xa, xb, ya + 0.2, yb - 0.2, 0.3, 0.75, METAL_D, skip=skip)
    # The deck, 2.5 cm off the base
    n = 10
    for i in range(n):
        ya, yb = -HALF + 30.0 * i / n, -HALF + 30.0 * (i + 1) / n
        mb.face([(-2.45, ya, 0.025), (2.45, ya, 0.025), (2.45, yb, 0.025), (-2.45, yb, 0.025)], METAL_DD if i % 2 else METAL_D, hint=(0, 0, 1))


def rail(mb):
    """One rail piece, 10 m along Y: plinth, posts, a top bar and a hazard-striped mid bar. No end caps, no underside."""
    L = 5.0
    b2(mb, -0.2, 0.2, -L, L, 0.0, 0.22, METAL_DD, top=METAL_D, skip=("-z", "+y", "-y"))
    for k in range(5):
        y = -4.0 + 2.0 * k
        b2(mb, -0.08, 0.08, y - 0.06, y + 0.06, 0.2, 1.1, METAL_L, skip=("-z", "+z"))
    b2(mb, -0.1, 0.1, -L, L, 1.08, 1.2, ORANGE, skip=("+y", "-y"))
    n = 10
    for i in range(n):
        ya, yb = -L + 2 * L * i / n, -L + 2 * L * (i + 1) / n
        b2(mb, -0.05, 0.05, ya, yb, 0.62, 0.76, HZ_Y if i % 2 == 0 else HZ_K, skip=("+y", "-y"))


def radar_base(mb):
    """The radar's mast: a plinth, a lattice of four legs, a head bearing for the turning dish. No bottom face."""
    b2(mb, -1.5, 1.5, -1.5, 1.5, 0.0, 0.3, METAL_DD, top=METAL_D, skip=("-z",))
    h = 0.75
    for sx in (-1, 1):
        for sy in (-1, 1):
            beam(mb, (sx * h, sy * h, 0.25), (sx * 0.28, sy * 0.28, 6.5), 0.16, METAL)
    for k in range(3):
        z = 1.6 + k * 1.6
        t = (z - 0.25) / 6.25
        r = h + (0.28 - h) * t
        for side, (a, b) in enumerate((((r, r), (-r, r)), ((-r, r), (-r, -r)), ((-r, -r), (r, -r)), ((r, -r), (r, r)))):
            zt = z + 0.02 * (side % 2)   # neighbouring ties cross at the corners: a little apart in height
            beam(mb, (a[0], a[1], zt), (b[0], b[1], zt), 0.08, METAL_D)
    cyl(mb, 0, 0, 6.4, 6.65, 0.55, 0.55, 10, METAL_D, top=METAL, bottom=False)
    cyl(mb, 0, 0, 6.65, 7.0, 0.4, 0.3, 10, HAB2, top=METAL_L, bottom=False)


def radar_dish(mb):
    """The turning dish: a shallow bowl tilted up to one side on a hub, a feed on struts, a counterweight behind so the
    model's box is centred on the turning axis."""
    cyl(mb, 0, 0, 0.0, 0.9, 0.3, 0.22, 8, METAL_D, top=METAL, bottom=False)
    R, depth, n = 2.4, 0.7, 14
    tilt = math.radians(38.0)
    c = (0.0, -0.25, 1.35)
    d = (0.0, -math.cos(tilt), math.sin(tilt))   # the way the dish looks
    u = (1.0, 0.0, 0.0)
    v = (0.0, math.sin(tilt), math.cos(tilt))

    def pt(r, t, off):
        k = depth * (r / R) ** 2 + off
        ca, sa = math.cos(t), math.sin(t)
        return tuple(c[i] + d[i] * k + (u[i] * ca + v[i] * sa) * r for i in range(3))

    radii = [0.0, 0.8, 1.6, R]
    cols = (METAL_L, HAB, HAB2)
    miny = 0.0
    for k in range(3):
        for i in range(n):
            t0, t1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            mb.face([pt(radii[k], t0, 0), pt(radii[k + 1], t0, 0), pt(radii[k + 1], t1, 0), pt(radii[k], t1, 0)][: 3 if k == 0 else 4], cols[k], hint=d)
            mb.face([pt(radii[k], t0, -0.08), pt(radii[k + 1], t0, -0.08), pt(radii[k + 1], t1, -0.08), pt(radii[k], t1, -0.08)][: 3 if k == 0 else 4], METAL_D,
                    hint=(-d[0], -d[1], -d[2]))
    for i in range(n):
        t0, t1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        mb.face([pt(R, t0, 0), pt(R, t1, 0), pt(R, t1, -0.08), pt(R, t0, -0.08)], METAL, away=c)
        for off in (0, -0.08):
            miny = min(miny, pt(R, t0, off)[1])
    feed = tuple(c[i] + d[i] * (depth + 1.1) for i in range(3))
    miny = min(miny, feed[1] - 0.22)
    for t in (0.5, 2.6, 4.7):
        beam(mb, pt(R * 0.85, t, 0.0), feed, 0.05, METAL_D)
    beam(mb, feed, tuple(feed[i] + d[i] * 0.15 for i in range(3)), 0.28, RED)
    # The arm from the hub to the dish's back, and the counterweight out the other way, to exactly -miny
    beam(mb, (0, 0, 0.8), pt(0.0, 0.0, -0.08), 0.18, METAL_D)
    b2(mb, -0.35, 0.35, -miny - 0.9, -miny, 0.75, 1.3, METAL_DD, top=METAL_D)
    beam(mb, (0, 0.1, 0.85), (0, -miny - 0.8, 1.0), 0.12, METAL_D)


def lander(mb):
    """The signature: a Mars lander standing in the crater, 12 x 12 x 15. A white hull on four legs (along the axes), an
    orange band, black roll marks, portholes, an engine bell, four fins. No bottom faces under the pads."""
    ring = 16
    revolve(mb, [(0.0, 2.6), (3.0, 2.6)], ring, [METAL_DD])
    revolve(mb, [(3.0, 2.6), (3.0, 3.4), (3.0, 5.0), (3.0, 5.5), (3.0, 8.2), (2.92, 8.8), (2.5, 10.6), (2.5, 10.9), (1.9, 12.6), (1.1, 13.9), (0.45, 14.8), (0.0, 15.0)],
            ring, [METAL_D, HAB, ORANGE, HAB, HAB2, HAB, INK, HAB, HAB2, ORANGE, RED])
    revolve(mb, [(1.95, 1.05), (1.0, 2.6)], 12, [METAL_D])
    cyl(mb, 0, 0, 1.0, 1.08, 1.92, 1.92, 12, INK, top=None, bottom=True)
    for q in range(4):
        a = q * math.pi / 2
        ca, sa = math.cos(a), math.sin(a)
        # The legs: a main strut, a brace, a pad; the pads set the box's width.
        pad = (5.5 * ca, 5.5 * sa)
        beam(mb, (2.7 * ca, 2.7 * sa, 4.4), (pad[0], pad[1], 0.35), 0.28, METAL)
        beam(mb, (2.8 * ca, 2.8 * sa, 2.8), (4.6 * ca, 4.6 * sa, 1.65), 0.16, METAL_D)
        cyl(mb, pad[0], pad[1], 0.0, 0.32, 0.5, 0.42, 10, METAL_D, top=METAL, bottom=False, rot=0.0)
        # Portholes
        for z in (6.1, 7.4):
            if abs(ca) > 0.5:
                xa, xb = sorted((ca * 2.92, ca * 3.03))
                b2(mb, xa, xb, -0.45, 0.45, z - 0.4, z + 0.4, GLASS)
            else:
                ya, yb = sorted((sa * 2.92, sa * 3.03))
                b2(mb, -0.45, 0.45, ya, yb, z - 0.4, z + 0.4, GLASS)
        # A fin at the diagonal
        t = a + math.pi / 4
        ct, st = math.cos(t), math.sin(t)
        sx, sy = -st * 0.08, ct * 0.08
        p = [(2.85, 2.9), (4.4, 2.2), (4.4, 3.2), (2.85, 6.2)]
        for side in (1, -1):
            mb.face([(pr * ct + side * sx, pr * st + side * sy, pz) for pr, pz in p], ORANGE_D, hint=(side * sx, side * sy, 0))
        for i in range(4):
            pa, pb = p[i], p[(i + 1) % 4]
            mb.face([(pa[0] * ct + sx, pa[0] * st + sy, pa[1]), (pb[0] * ct + sx, pb[0] * st + sy, pb[1]),
                     (pb[0] * ct - sx, pb[0] * st - sy, pb[1]), (pa[0] * ct - sx, pa[0] * st - sy, pa[1])], ORANGE_D, away=(3.3 * ct, 3.3 * st, 4.0))


PARTS = [
    ("CtfMarsMesaCrater", low_ground, (88.4, 76.8, 2.0 + STONE_MAX)),
    ("CtfMarsMesaTop", mesa_top, (28.0, 80.0, TOP_MAX + 0.5)),
    ("CtfMarsMesaRamp", ramp, (10.0, 20.0, 5.2)),
    ("CtfMarsMesaTube", tube, (6.0, 30.0, 5.0)),
    ("CtfMarsMesaRail", rail, (0.4, 10.0, 1.2)),
    ("CtfMarsMesaRadarBase", radar_base, (3.0, 3.0, 7.0)),
    ("CtfMarsMesaRadarDish", radar_dish, None),
    ("CtfMarsMesaLander", lander, (12.0, 12.0, 15.0)),
]
TRI_MAX = {"CtfMarsMesaCrater": 9000, "CtfMarsMesaTop": 9000, "CtfMarsMesaRamp": 1500, "CtfMarsMesaTube": 4000, "CtfMarsMesaRail": 1500,
           "CtfMarsMesaRadarBase": 1500, "CtfMarsMesaRadarDish": 1500, "CtfMarsMesaLander": 2500}
OUT_BLEND = os.path.join(F.BASE, "ArtSource", "Maps", "CtfMarsMesa.blend")
OUT_REPORT = os.path.join(HERE, "CtfMarsMesa_report.json")


def main():
    A.new_scene()
    objs = []
    for key, fn, dims in PARTS:
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
        if dims is None:
            # At its true size, whatever it came to: the dish's box is read from the report.
            me = ob.data
            dims = tuple(max(v.co[i] for v in me.vertices) - min(v.co[i] for v in me.vertices) for i in range(3))
        raw, rc = F.fit(ob, dims)
        objs.append((key, ob, dims, raw, rc))
    x = 0.0
    for key, ob, dims, raw, rc in objs:
        x += dims[0] / 2
        ob.location = (x, 0, dims[2] / 2)
        x += dims[0] / 2 + 8
    A.finish(OUT_BLEND)
    F.export_all(objs)
    rep = []
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        rep.append({"key": key, "target": [round(v, 3) for v in dims], "raw": [round(v, 3) for v in raw], "centre": [round(v, 3) for v in rc],
                    "tris": tris, "tris_ok": tris <= TRI_MAX[key], "uv_in_cells": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)
    print("REPORT_WRITTEN", OUT_REPORT)


if __name__ == "__main__":
    main()
