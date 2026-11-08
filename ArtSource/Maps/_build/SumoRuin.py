# Kıyamet Stadyumu (Sumo 05, retheme of "tiers"): a post-apocalyptic ruined stadium under a smoky orange afternoon.
# Whole-scene model in the sumo prefix convention (ROAD_/SOLID_/DECO_/BRK_/MK_), one root ARENA_05_tiers at the origin,
# exported to Assets/_Game/Art/Arenas/SumoRuin.fbx. The Unity side (PrototypeBuilder.SumoRuin.cs) swaps it in for the
# ARENA_05_tiers node of SumoArenas.fbx, so the arena keeps its name, scene, spawns and rmax.
#
# Gameplay geometry is the tiers layout unchanged: 46 x 46 floor at z 0, 16 x 16 deck at z 2.5, four ramps (same
# profile), the same rims and corner blocks, the same 8 spawns (r 19). New: the floor's four corner squares
# [10,23]^2 are separate SECT_ruin_k objects (floor + rim + corner block + burning barrel), one of which collapses in
# sudden death (SumoRuinArena.cs). They are not static (no ROAD_/SOLID_ prefix); Unity gives them mesh colliders.
#
# Parts (keys): SumoRuinTerrace (SECT_ruin_k + ROAD floor), SumoRuinWreck (BRK_wreck_k, 4.4 x 2 x 1.5),
# SumoRuinFloodlight (DECO_ruin_flood_1, 3 x 3 x 30, no collider), SumoRuinScoreboard (DECO_ruin_scoreboard, 14 x 2 x 7),
# SumoRuinBarrel (1 dia x 1.2). FX_ objects get emissive materials in Unity (flames, flood lenses, scoreboard digits).
#
# usage: blender -b --factory-startup --python SumoRuin.py [-- render]
import sys, os, math, json, random
HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import bpy
from mathutils import Vector, Matrix
import arena_lib as L
from arena_lib import MB, mk, face_dir_deg

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas", "SumoRuin.fbx")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "SumoRuin.blend")
OUT_REP = os.path.join(BASE, "ArtSource", "Maps", "_build", "SumoRuin_report.json")
OUT_REN = os.path.join(BASE, "ArtSource", "Renders", "Maps")

# ---------------------------------------------------------------- palette: existing cells only (never add a cell)
def _strict_cell_of(h):
    h2 = h.lower().lstrip("#")
    c = L._P["cache"].get(h2)
    if c:
        return c
    rgb = tuple(int(h2[i:i + 2], 16) for i in (0, 2, 4)) + (255,)
    for cy in range(16):
        for cx in range(16):
            if L._cellpx(cx, cy) == rgb:
                L._P["cache"][h2] = (cx, cy)
                return (cx, cy)
    raise RuntimeError("colour not in the palette: " + h2)
L.cell_of = _strict_cell_of

# palette cells by role
CONC = ["8e8d86", "9a9a94", "7a7c74", "8d8770", "b9b8b0"]
CONC_D = ["6b6e66", "62626a", "55555b", "7a7c74"]
STONE = ["8d8770", "7c7f76", "b5ad98"]
GRASS = ["557a48", "579940", "3f7a3a", "4a8442"]
MOSS = ["4d5c2b", "3f4d33", "35402f", "4a4034"]
DIRT = ["5e4a36", "6e5640", "4d3b2c", "6b5f48"]
RUST = ["8a4a24", "69391c", "a65c2a", "9c4f32", "5e3419", "7a5a3c"]
SOOT = ["2a2a2e", "1f1f24", "2d2b29"]
CRACK = ["2d2b29", "382b20", "2b2b30"]
FOLI = ["2f4a2b", "3b5a35", "4e7343", "3b5a35", "4f7a44"]
BARK = ["6b4a2e", "5a4332", "4b3524"]
SEAT = ["9e402e", "2f5e9e", "c8b88c", "8a8a4a"]
PAINT_LINE = "d0cfc8"
HAZ = ("a38d3e", "3a3c41")
FIRE = ("ff591a", "ff8a1f", "f5cc1a")
GLASS = "3b4f60"
BLACK = "1c1c1e"

UP = (0, 0, 1)
H = 23.0           # floor half size (tiers TIERS_H)
DECK = 8.0
TOP = 2.5
RW = 4.0           # ramp half width
SEC0 = 10.0        # corner sections start here (main floor ends at SEC0, sections begin SEC0 + GAP)
GAP = 0.02
HILL_R = 6.0
NN = 5
SUF = ".%03d" % (NN - 1)
ENV_LIM = 72.0
MASTS = [(40.0, 52.0), (200.0, 50.0)]     # (deg, r) of the floodlight masts on the stands
MAST_XY = [(r * math.cos(math.radians(a)), r * math.sin(math.radians(a))) for a, r in MASTS]
PITCH_Z = -22.0

# ---------------------------------------------------------------- transforms
class XMB:
    """Writes faces into mb through a linear map + offset (placing, rotating, tilting parts)."""
    def __init__(self, mb, M=None, t=(0, 0, 0)):
        self.mb, self.M, self.t = mb, (M if M is not None else Matrix.Identity(3)), Vector(t)

    def face(self, pts, color, hint=None, away=None):
        P = [self.M @ Vector(p) + self.t for p in pts]
        h = tuple(self.M @ Vector(hint)) if hint is not None else None
        a = tuple(self.M @ Vector(away) + self.t) if away is not None else None
        return self.mb.face([tuple(p) for p in P], color, hint=h, away=a)

def xf(mb, t=(0, 0, 0), rz=0.0, rx=0.0, ry=0.0, s=1.0):
    M = Matrix.Rotation(rz, 3, "Z") @ Matrix.Rotation(ry, 3, "Y") @ Matrix.Rotation(rx, 3, "X")
    return XMB(mb, M * s, t)

# ---------------------------------------------------------------- primitives (all through mb.face)
def lnorm(a, b):
    dx, dy = b[0] - a[0], b[1] - a[1]
    l = math.hypot(dx, dy)
    return (-dy / l, dx / l)

def circle(n, r, cx=0.0, cy=0.0, a0=0.0):
    return [(cx + r * math.cos(a0 + 2 * math.pi * i / n), cy + r * math.sin(a0 + 2 * math.pi * i / n)) for i in range(n)]

def ringz(P2, z):
    return [(x, y, z) for x, y in P2]

def rot2(p, k):
    x, y = p
    for _ in range(k % 4):
        x, y = -y, x
    return (x, y)

def loft_out(mb, rings, colors, cap_top=None, cap_bottom=None, inward=False):
    for k in range(len(rings) - 1):
        r0, r1 = rings[k], rings[k + 1]
        n = len(r0)
        col = colors[k % len(colors)]
        for i in range(n):
            j = (i + 1) % n
            dx, dy = r0[j][0] - r0[i][0], r0[j][1] - r0[i][1]
            if math.hypot(dx, dy) < 1e-9:
                dx, dy = r1[j][0] - r1[i][0], r1[j][1] - r1[i][1]
            if math.hypot(dx, dy) < 1e-9:
                continue
            hint = (-dy, dx, 0) if inward else (dy, -dx, 0)
            mb.face([r0[i], r0[j], r1[j], r1[i]], col, hint=hint)
    if cap_top:
        mb.face(rings[0], cap_top, hint=(0, 0, 1))
    if cap_bottom:
        mb.face(rings[-1], cap_bottom, hint=(0, 0, -1))

def box(mb, x0, x1, y0, y1, z0, z1, col, top=None, skip=(), side=None):
    c = ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)
    sc = side or col
    if "+z" not in skip:
        mb.face([(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], top or col, away=c)
    if "-z" not in skip:
        mb.face([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], col, away=c)
    if "+x" not in skip:
        mb.face([(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)], sc, away=c)
    if "-x" not in skip:
        mb.face([(x0, y0, z0), (x0, y1, z0), (x0, y1, z1), (x0, y0, z1)], sc, away=c)
    if "+y" not in skip:
        mb.face([(x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)], sc, away=c)
    if "-y" not in skip:
        mb.face([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], sc, away=c)

def cbox(mb, x0, x1, y0, y1, z0, z1, color, top_color=None, ch=0.15):
    r0 = [(x1, y0), (x1, y1), (x0, y1), (x0, y0)]
    r1 = [(x1 - ch, y0 + ch), (x1 - ch, y1 - ch), (x0 + ch, y1 - ch), (x0 + ch, y0 + ch)]
    rings = [ringz(r0, z0), ringz(r0, z1 - ch), ringz(r1, z1)]
    loft_out(mb, rings, [color, top_color or color])
    mb.face(rings[-1], top_color or color, hint=UP)

def frame(p0, p1):
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    ln = d.length
    d = d / ln
    up = Vector((0, 0, 1))
    if abs(d.dot(up)) > 0.95:
        up = Vector((1, 0, 0))
    s = d.cross(up).normalized()
    u = s.cross(d).normalized()
    return p0, p1, d, s, u, ln

def beam(mb, p0, p1, w, col, h=None, caps=True, roll=0.0):
    p0, p1, d, s, u, ln = frame(p0, p1)
    if roll:
        cr, sr = math.cos(roll), math.sin(roll)
        s, u = s * cr + u * sr, u * cr - s * sr
    h = h or w
    cs = [(-1, -1), (1, -1), (1, 1), (-1, 1)]
    A = [p0 + s * cx * w / 2 + u * cy * h / 2 for cx, cy in cs]
    B = [p1 + s * cx * w / 2 + u * cy * h / 2 for cx, cy in cs]
    c = (p0 + p1) / 2
    for i in range(4):
        j = (i + 1) % 4
        mb.face([A[i], A[j], B[j], B[i]], col, away=c)
    if caps:
        mb.face(A, col, away=c)
        mb.face(B, col, away=c)

def beam_t(mb, p0, p1, w, col, trim, caps=False, h=None):
    """A beam shortened by trim at both ends (so beams meeting in a joint never share a face plane there)."""
    a, b = Vector(p0), Vector(p1)
    d = (b - a).normalized()
    beam(mb, tuple(a + d * trim), tuple(b - d * trim), w, col, h=h, caps=caps)

def tube(mb, p0, p1, r, n, col, caps=True, capcol=None, r1=None, a0=0.0):
    p0, p1, d, s, u, ln = frame(p0, p1)
    r1 = r if r1 is None else r1
    A = [p0 + s * r * math.cos(a0 + 2 * math.pi * i / n) + u * r * math.sin(a0 + 2 * math.pi * i / n) for i in range(n)]
    B = [p1 + s * r1 * math.cos(a0 + 2 * math.pi * i / n) + u * r1 * math.sin(a0 + 2 * math.pi * i / n) for i in range(n)]
    c = (p0 + p1) / 2
    for i in range(n):
        j = (i + 1) % n
        mb.face([A[i], A[j], B[j], B[i]], col, away=c)
    if caps:
        mb.face(A, capcol or col, away=c)
        if r1 > 1e-6:
            mb.face(B, capcol or col, away=c)

def blob(mb, c, rx, ry, rz, col, rnd, col2=None):
    """Low-poly foliage lump: an octahedron with a jittered waist (8 faces)."""
    cx, cy, cz = c
    a0 = rnd.uniform(0, math.pi)
    w = [(cx + rx * math.cos(a0 + k * math.pi / 2) * rnd.uniform(0.85, 1.15), cy + ry * math.sin(a0 + k * math.pi / 2) * rnd.uniform(0.85, 1.15),
          cz + rnd.uniform(-0.12, 0.12) * rz) for k in range(4)]
    top, bot = (cx, cy, cz + rz), (cx, cy, cz - rz * 0.7)
    for k in range(4):
        j = (k + 1) % 4
        mb.face([w[k], w[j], top], col, away=c)
        mb.face([w[j], w[k], bot], col2 or col, away=c)

def chunk(mb, c, sx, sy, sz, rz, col, rnd, top=None, tilt=0.25):
    """A broken concrete lump: a box turned and tipped at random (no bottom face)."""
    x = xf(mb, t=c, rz=rz, rx=rnd.uniform(-tilt, tilt), ry=rnd.uniform(-tilt, tilt))
    box(x, -sx / 2, sx / 2, -sy / 2, sy / 2, 0, sz, col, top=top, skip=("-z",))

def tuft(mb, x, y, z, rnd, h=None, cols=None):
    """Grass tuft: 4 thin closed blades (no bottom face)."""
    cols = cols or ["579940", "557a48", "6ead4d", "4a8442"]
    h = h or rnd.uniform(0.22, 0.45)
    for k in range(4):
        a = rnd.uniform(0, 2 * math.pi)
        lean = rnd.uniform(0.05, 0.22)
        bx, by = x + math.cos(a) * 0.07, y + math.sin(a) * 0.07
        apex = (bx + math.cos(a) * lean * h * 2, by + math.sin(a) * lean * h * 2, z + h * rnd.uniform(0.7, 1.1))
        b = [(bx + 0.035 * math.cos(a + q * 2.1), by + 0.035 * math.sin(a + q * 2.1), z) for q in range(3)]
        col = cols[rnd.randrange(len(cols))]
        cc = (bx, by, z + h * 0.3)
        for q in range(3):
            mb.face([b[q], b[(q + 1) % 3], apex], col, away=cc)

def flat_poly(mb, pts2, z, col):
    mb.face([(x, y, z) for x, y in pts2], col, hint=UP)

def blobpoly(cx, cy, r, rnd, n=8, sx=1.0, sy=1.0):
    a0 = rnd.uniform(0, 2 * math.pi)
    return [(cx + sx * r * rnd.uniform(0.7, 1.0) * math.cos(a0 + 2 * math.pi * i / n),
             cy + sy * r * rnd.uniform(0.7, 1.0) * math.sin(a0 + 2 * math.pi * i / n)) for i in range(n)]

def crack_line(mb, x0, y0, x1, y1, z, rnd, w=0.09, col=None, steps=5, wobble=0.35):
    """A crack: a jagged strip with mitred joints (one strip, no overlaps)."""
    col = col or CRACK[rnd.randrange(len(CRACK))]
    pts = []
    for i in range(steps + 1):
        t = i / steps
        px, py = x0 + (x1 - x0) * t, y0 + (y1 - y0) * t
        if 0 < i < steps:
            nx, ny = lnorm((x0, y0), (x1, y1))
            o = rnd.uniform(-wobble, wobble)
            px, py = px + nx * o, py + ny * o
        pts.append((px, py))
    ws = [w * (0.35 if i in (0, steps) else rnd.uniform(0.7, 1.2)) for i in range(steps + 1)]
    left, right = [], []
    for i, p in enumerate(pts):
        if i == 0:
            n = lnorm(pts[0], pts[1])
        elif i == steps:
            n = lnorm(pts[-2], pts[-1])
        else:
            n1, n2 = lnorm(pts[i - 1], p), lnorm(p, pts[i + 1])
            n = (n1[0] + n2[0], n1[1] + n2[1])
            l = math.hypot(*n)
            n = (n[0] / l, n[1] / l)
        left.append((p[0] + n[0] * ws[i] / 2, p[1] + n[1] * ws[i] / 2, z))
        right.append((p[0] - n[0] * ws[i] / 2, p[1] - n[1] * ws[i] / 2, z))
    for i in range(steps):
        mb.face([left[i], left[i + 1], right[i + 1], right[i]], col, hint=UP)

def rim_from(mb, P, Q, h=0.08, z0=0.0, cols=HAZ, stripe=1.0):
    """The tiers rim (unchanged shape): a wedge rising from P to Q (h tall), its face at Q upright."""
    cnt = 0
    for i in range(len(P) - 1):
        a, b, qa, qb = P[i], P[i + 1], Q[i], Q[i + 1]
        ln = math.hypot(b[0] - a[0], b[1] - a[1])
        m = max(1, int(round(ln / stripe)))
        nx, ny = lnorm(a, b)
        for s in range(m):
            t0, t1 = s / m, (s + 1) / m
            p0 = (a[0] + (b[0] - a[0]) * t0, a[1] + (b[1] - a[1]) * t0)
            p1 = (a[0] + (b[0] - a[0]) * t1, a[1] + (b[1] - a[1]) * t1)
            q0 = (qa[0] + (qb[0] - qa[0]) * t0, qa[1] + (qb[1] - qa[1]) * t0)
            q1 = (qa[0] + (qb[0] - qa[0]) * t1, qa[1] + (qb[1] - qa[1]) * t1)
            col = cols[cnt % 2]
            cnt += 1
            mb.face([(p0[0], p0[1], z0), (p1[0], p1[1], z0), (q1[0], q1[1], z0 + h), (q0[0], q0[1], z0 + h)], col, hint=UP)
            mb.face([(q0[0], q0[1], z0), (q1[0], q1[1], z0), (q1[0], q1[1], z0 + h), (q0[0], q0[1], z0 + h)], col, hint=(nx, ny, 0))

def offset_path(P, d):
    return L.offset_path(P, d)

def inset(mb, quad, frac, off, col):
    """A panel on a planar quad: shrunk toward its centre by frac and lifted off it by off along its normal."""
    Q = [Vector(p) for p in quad]
    c = sum(Q, Vector()) / len(Q)
    n = (Q[1] - Q[0]).cross(Q[2] - Q[0]).normalized()
    pts = [c + (q - c) * (1 - frac) + n * off for q in Q]
    mb.face([tuple(p) for p in pts], col, hint=tuple(n))

# ================================================================ parts
def wreck(mb, rnd, body="9c4f32", variant=0):
    """SumoRuinWreck: a rusted car carcass, 4.4 long (X) x 2.0 wide x 1.5 tall, base centre at the origin."""
    W = 0.94
    rusts = [c for c in RUST if c != body]
    side = [(-2.1, 0.3), (2.1, 0.3), (2.1, 0.78), (1.9, 0.9), (-2.1, 0.9)]
    n = len(side)
    for sgn in (-1, 1):
        mb.face([(x, sgn * W, z) for x, z in side], body, hint=(0, sgn, 0))
    for i in range(n):
        j = (i + 1) % n
        (xa, za), (xb, zb) = side[i], side[j]
        col = "5e3419" if i == 0 else body
        nx, nz = (zb - za), -(xb - xa)
        mb.face([(xa, -W, za), (xb, -W, zb), (xb, W, zb), (xa, W, za)], col, hint=(nx, 0, nz))
    # cabin (no bottom: it stands on the body's top)
    zb_, zt = 0.9, 1.38
    lo = [(0.75, -0.86), (0.75, 0.86), (-1.65, 0.86), (-1.65, -0.86)]
    hi = [(0.2, -0.7), (0.2, 0.7), (-0.95, 0.7), (-0.95, -0.7)]
    c = (-0.4, 0, 1.1)
    quads = []
    for i in range(4):
        j = (i + 1) % 4
        q = [(lo[i][0], lo[i][1], zb_), (lo[j][0], lo[j][1], zb_), (hi[j][0], hi[j][1], zt), (hi[i][0], hi[i][1], zt)]
        mb.face(q, body, away=c)
        quads.append(q)
    mb.face([(x, y, zt) for x, y in hi], rusts[0] if variant % 2 else body, hint=UP)
    # windows: glass or dark holes (smashed), lifted 1 cm off the cabin
    for i, q in enumerate(quads):
        col = GLASS if (i + variant) % 3 == 0 else "1f1f24"
        # quads: 0 front windshield, 1 right side, 2 rear, 3 left side (orientation of lo/hi)
        P = [Vector(p) for p in q]
        cq = sum(P, Vector()) / 4
        nrm = (P[1] - P[0]).cross(P[2] - P[0]).normalized()
        if nrm.dot(cq - Vector(c)) < 0:
            nrm = -nrm
        pts = [cq + (p - cq) * 0.78 + Vector((0, 0, 0.02)) + nrm * 0.01 for p in P]
        mb.face([tuple(p) for p in pts], col, hint=tuple(nrm))
    # wheel arches (dark) and rust patches on the sides
    for sgn in (-1, 1):
        y = sgn * (W + 0.01)
        for wx in (-1.35, 1.35):
            arch = [(wx + 0.5 * math.cos(a), y, 0.3 + 0.5 * math.sin(a)) for a in [math.pi * k / 6 for k in range(7)]]
            mb.face(arch, "1c1c1e", hint=(0, sgn, 0))
        y2 = sgn * (W + 0.02)
        for k in range(3):
            px = rnd.uniform(-0.6, 0.6) + (-0.2 if k == 1 else 0.0)
            px = [-0.55, 0.15, 0.85][k] + rnd.uniform(-0.1, 0.1)
            pz = rnd.uniform(0.5, 0.7)
            r = rnd.uniform(0.12, 0.2)
            poly = [(px + r * rnd.uniform(0.7, 1.2) * math.cos(a), y2, pz + r * rnd.uniform(0.6, 1.0) * math.sin(a)) for a in [2 * math.pi * q / 6 for q in range(6)]]
            mb.face(poly, rusts[(k + variant) % len(rusts)], hint=(0, sgn, 0))
    # tyres (flat, one gone on some), bumpers, lamps, mirrors, a bent roof rack
    for i, (wx, sgn) in enumerate(((-1.35, -1), (-1.35, 1), (1.35, -1), (1.35, 1))):
        if (i + variant) % 4 == 3 and variant % 2 == 1:
            tube(mb, (wx, sgn * 0.62, 0.3), (wx, sgn * 0.9, 0.3), 0.24, 8, "4a4f57", capcol="2b2d33")
        else:
            tube(mb, (wx, sgn * 0.66, 0.34), (wx, sgn * 0.97, 0.34), 0.34, 10, "1c1c1e", capcol="2e2c2a")
    box(mb, 2.1, 2.2, -0.9, 0.9, 0.34, 0.58, "5a5f66", skip=("-x",))
    box(mb, -2.2, -2.1, -0.9, 0.9, 0.34, 0.58, "4a4f57", skip=("+x",))
    for sgn in (-1, 1):
        mb.face([(2.11, sgn * 0.75, 0.62), (2.11, sgn * 0.45, 0.62), (2.11, sgn * 0.45, 0.74), (2.11, sgn * 0.75, 0.74)], "1f1f24" if sgn < 0 else "9aa0a8", hint=(1, 0, 0))
        mb.face([(-2.11, sgn * 0.75, 0.62), (-2.11, sgn * 0.5, 0.62), (-2.11, sgn * 0.5, 0.74), (-2.11, sgn * 0.75, 0.74)], "a82a22", hint=(-1, 0, 0))
        box(mb, 0.55, 0.75, sgn * 0.86 if sgn > 0 else -1.0, 1.0 if sgn > 0 else -0.86, 0.92, 1.04, "4a4f57")
    beam(mb, (-0.1, -0.68, 1.4), (-0.1, 0.68, 1.47), 0.06, "4a4f57")
    beam(mb, (-0.75, -0.68, 1.44), (-0.75, 0.68, 1.4), 0.06, "4a4f57")
    for y in (-0.6, 0.6):
        beam(mb, (-0.85, y, 1.43), (0.0, y, 1.45), 0.05, "69391c")

def barrel(mb, rnd, variant=0):
    """SumoRuinBarrel: a rusty oil drum, open top, punched air holes, 1.0 across x 1.2, base at the origin (no bottom)."""
    n = 12
    body = RUST[variant % 3]
    prof = [(0.46, 0.0), (0.46, 0.34), (0.5, 0.36), (0.5, 0.42), (0.46, 0.44), (0.46, 0.76), (0.5, 0.78), (0.5, 0.84),
            (0.46, 0.86), (0.46, 1.1), (0.49, 1.13), (0.49, 1.2)]
    cols = [body, "5e3419", "5e3419", "5e3419", body, "5e3419", "5e3419", "5e3419", "2a2a2e", "1f1f24", "1f1f24"]
    rings = [ringz(circle(n, r), z) for r, z in prof]
    loft_out(mb, rings, cols)
    # lip top and the inside down to the coals
    inner_top = ringz(circle(n, 0.42), 1.2)
    for i in range(n):
        j = (i + 1) % n
        mb.face([rings[-1][i], rings[-1][j], inner_top[j], inner_top[i]], "2a2a2e", hint=UP)
    inner_bot = ringz(circle(n, 0.42), 0.95)
    loft_out(mb, [inner_top, inner_bot], ["1c1c1e"], inward=True)
    # air holes and rust streaks on the facets of the middle band
    for i in range(n):
        a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        am = (a0 + a1) / 2
        nx, ny = math.cos(am), math.sin(am)
        P0 = (0.46 * math.cos(a0), 0.46 * math.sin(a0))
        P1 = (0.46 * math.cos(a1), 0.46 * math.sin(a1))
        def at(t, z, off):
            return (P0[0] + (P1[0] - P0[0]) * t + nx * off, P0[1] + (P1[1] - P0[1]) * t + ny * off, z)
        if i % 2 == 0:
            mb.face([at(0.3, 0.52, 0.008), at(0.7, 0.52, 0.008), at(0.7, 0.68, 0.008), at(0.3, 0.68, 0.008)], "1c1c1e", hint=(nx, ny, 0))
            mb.face([at(0.35, 0.04, 0.008), at(0.65, 0.04, 0.008), at(0.65, 0.16, 0.008), at(0.35, 0.16, 0.008)], "ff591a" if i % 4 == 0 else "1c1c1e", hint=(nx, ny, 0))
        elif rnd.random() < 0.6:
            t0 = rnd.uniform(0.15, 0.45)
            mb.face([at(t0, 0.48, 0.008), at(t0 + 0.3, 0.48, 0.008), at(t0 + 0.22, 0.74, 0.008), at(t0 + 0.08, 0.74, 0.008)], "8a4a24", hint=(nx, ny, 0))

def flame(mb, rnd, s=1.0):
    """FX: the fire in a barrel, origin at the barrel's top centre: glowing coals and crooked tongues."""
    flat_poly(mb, circle(10, 0.41), -0.24, "ff591a")
    specs = [(0.2, 1.0, FIRE[0]), (0.17, 0.85, FIRE[0]), (0.16, 0.75, FIRE[1]), (0.14, 0.6, FIRE[1]), (0.11, 0.5, FIRE[2]), (0.15, 0.7, FIRE[0])]
    for k, (r, h, col) in enumerate(specs):
        a = 2 * math.pi * k / len(specs) + rnd.uniform(-0.3, 0.3)
        d = 0.0 if k == 4 else rnd.uniform(0.08, 0.22)
        cx, cy = math.cos(a) * d, math.sin(a) * d
        z0 = -0.22
        apex = (cx + rnd.uniform(-0.12, 0.12) * s, cy + rnd.uniform(-0.12, 0.12) * s, z0 + h * s)
        mid = z0 + h * s * 0.45
        base = [(cx + r * s * math.cos(a + q * math.pi / 2.0), cy + r * s * math.sin(a + q * math.pi / 2.0), z0) for q in range(4)]
        midr = [(cx + (apex[0] - cx) * 0.3 + r * s * 0.8 * math.cos(a + 0.4 + q * math.pi / 2.0), cy + (apex[1] - cy) * 0.3 + r * s * 0.8 * math.sin(a + 0.4 + q * math.pi / 2.0), mid) for q in range(4)]
        cc = (cx, cy, mid)
        for q in range(4):
            j = (q + 1) % 4
            mb.face([base[q], base[j], midr[j], midr[q]], col, away=cc)
            mb.face([midr[q], midr[j], apex], col, away=cc)

def flood_mast(mb, lens, rnd, broken=False):
    """SumoRuinFloodlight: a lattice floodlight mast 3 x 3 x 30 (base centre at the origin). lens: the lamp glass (FX)."""
    steel, steel2 = "5a5f66", "4a4f57"
    box(mb, -1.5, 1.5, -1.5, 1.5, -2.6, 0.5, "8d8770", top="7a7c74", skip=("-z",))
    topz = 14.0 if broken else 26.0
    legs = [(-1.2, -1.2), (1.2, -1.2), (1.2, 1.2), (-1.2, 1.2)]
    def leg_at(i, z):
        t = z / 26.0
        x, y = legs[i]
        return (x * (1 - 0.6 * t), y * (1 - 0.6 * t), z)
    for i in range(4):
        zt = topz if not broken else topz - [0.0, 1.6, 0.7, 2.4][i]
        beam(mb, leg_at(i, 0.5), leg_at(i, zt), 0.22, steel)
    z = 0.5
    bay = 2.6
    k = 0
    while z + bay <= topz - 0.5:
        z1 = z + bay
        for i in range(4):
            j = (i + 1) % 4
            if broken and z1 > topz - 3.0 and i == 2:
                continue
            beam_t(mb, leg_at(i, z1), leg_at(j, z1), 0.13, steel2, 0.09)
            a, b = (leg_at(i, z), leg_at(j, z1)) if (k + i) % 2 == 0 else (leg_at(j, z), leg_at(i, z1))
            beam_t(mb, a, b, 0.09, steel2, 0.13)
        z = z1
        k += 1
    if broken:
        return
    # platform, railing and the lamp head
    box(mb, -1.5, 1.5, -0.8, 0.8, 26.0, 26.15, "3a3c41")
    for x in (-1.45, 1.45):
        beam(mb, (x, -0.75, 26.15), (x, -0.75, 27.0), 0.06, steel2)
        beam(mb, (x, 0.75, 26.15), (x, 0.75, 27.0), 0.06, steel2)
    beam(mb, (-1.45, -0.75, 27.0), (1.45, -0.75, 27.0), 0.05, steel2, caps=False)
    for x in (-1.3, 1.3):
        beam(mb, (x, -0.2, 26.15), (x, -0.2, 29.92), 0.14, steel)
    for zz in (27.4, 28.7, 29.8):
        beam(mb, (-1.5, -0.2, zz), (1.5, -0.2, zz), 0.1, steel2)
    for row, zc in enumerate((27.95, 29.25)):
        for col, xc in enumerate((-0.95, 0.0, 0.95)):
            idx = row * 3 + col
            if idx == 4:
                continue      # one lamp gone
            hang = idx == 2
            m = xf(mb, t=(xc, -0.1, zc), rx=(-0.9 if hang else 0.0), rz=(0.25 if hang else 0.0)) if True else mb
            box(m, -0.4, 0.4, 0.0, 0.42, -0.3, 0.3, "2a2a2e", side="3a3c41")
            # visor over the glass
            box(m, -0.42, 0.42, 0.42, 0.62, 0.3, 0.36, "2a2a2e")
            if idx == 5:
                mb_l = xf(mb, t=(xc, -0.1, zc))
                mb_l.face([(-0.32, 0.43, -0.22), (0.32, 0.43, -0.22), (0.32, 0.43, 0.22), (-0.32, 0.43, 0.22)], "1f1f24", hint=(0, 1, 0))
            else:
                ml = xf(lens, t=(xc, -0.1, zc), rx=(-0.9 if hang else 0.0), rz=(0.25 if hang else 0.0))
                ml.face([(-0.32, 0.43, -0.22), (0.32, 0.43, -0.22), (0.32, 0.43, 0.22), (-0.32, 0.43, 0.22)], "ffe9a8", hint=(0, 1, 0))
    # cable hanging from the gone lamp
    beam(mb, (0.95, -0.05, 28.7), (0.8, 0.1, 27.2), 0.04, "1c1c1e")

def seg_digit(mb, x0, z0, w, h, t, segs, y, col):
    """A 7-segment digit on the plane y (faces +y); segs: subset of 'abcdefg'."""
    zm = z0 + h / 2
    R = {
        "a": (x0 + t, x0 + w - t, z0 + h - t, z0 + h),
        "g": (x0 + t, x0 + w - t, zm - t / 2, zm + t / 2),
        "d": (x0 + t, x0 + w - t, z0, z0 + t),
        "f": (x0, x0 + t, zm + t / 2, z0 + h),
        "e": (x0, x0 + t, z0, zm - t / 2),
        "b": (x0 + w - t, x0 + w, zm + t / 2, z0 + h),
        "c": (x0 + w - t, x0 + w, z0, zm - t / 2),
    }
    for s in segs:
        xa, xb, za, zb = R[s]
        mb.face([(xa, y, za), (xb, y, za), (xb, y, zb), (xa, y, zb)], col, hint=(0, 1, 0))

def scoreboard(mb, glow, rnd):
    """SumoRuinScoreboard: 14 wide x 2 deep x 7 tall, base centre at the origin, face toward +y."""
    frame_c, back = "2a2a2e", "1f1f24"
    # legs and struts (the lattice columns it stood on continue below as separate legs)
    for x in (-4.5, 4.5):
        box(mb, x - 0.4, x + 0.4, -0.4, 0.4, 0.0, 2.2, "4a4f57", skip=("-z", "+z"))
        beam(mb, (x, -0.35, 0.2), (x, -0.95, 2.0), 0.18, "3a3c41")
    # catwalk in front, railing
    box(mb, -6.8, 6.8, 0.4, 1.0, 2.05, 2.2, "3a3c41", skip=("-y",))
    for x in [-6.6 + 1.65 * k for k in range(9)]:
        if abs(x - 1.65) < 0.1:
            continue
        beam(mb, (x, 0.95, 2.2), (x, 0.95, 3.0), 0.05, "4a4f57")
    beam(mb, (-6.66, 0.95, 3.0), (0.9, 0.95, 3.0), 0.065, "4a4f57", caps=True)
    beam(mb, (2.4, 0.95, 3.0), (6.66, 0.95, 2.6), 0.065, "4a4f57", caps=True)   # bent
    # the board
    box(mb, -7.0, 7.0, -0.4, 0.4, 2.2, 7.0, frame_c, top="3a3c41", side=frame_c, skip=("+y",))
    mb.face([(-7.0, 0.4, 2.2), (7.0, 0.4, 2.2), (7.0, 0.4, 7.0), (-7.0, 0.4, 7.0)], back, hint=(0, 1, 0))
    # header band, faded club colours and rust streaks (on the front, 3 cm out)
    y = 0.43
    for i, (xa, xb) in enumerate(((-6.8, -2.4), (-2.4, 2.4), (2.4, 6.8))):
        mb.face([(xa, y, 6.25), (xb, y, 6.25), (xb, y, 6.85), (xa, y, 6.85)], ("9e402e", "c8b88c", "2f5e9e")[i], hint=(0, 1, 0))
    # screen panels 8 x 3 with gaps; some missing
    missing = {(1, 0), (6, 2), (7, 2), (3, 1)}
    pw, ph = 1.6, 1.25
    for cx in range(8):
        for cz in range(3):
            if (cx, cz) in missing:
                continue
            xa = -6.6 + cx * 1.65
            za = 2.45 + cz * 1.27
            mb.face([(xa, y, za), (xa + pw, y, za), (xa + pw, y, za + ph), (xa, y, za + ph)], "2a2a2e" if (cx + cz) % 3 else "29292e", hint=(0, 1, 0))
    # one panel hanging off its corner
    hp = xf(mb, t=(-6.6 + 6 * 1.65, 0.55, 2.45 + 3 * 1.27 - 0.05), ry=0.7)
    hp.face([(0, 0, -ph), (pw, 0, -ph), (pw, 0, 0), (0, 0, 0)], "2a2a2e", hint=(0, 1, 0))
    hp.face([(0, -0.02, -ph), (pw, -0.02, -ph), (pw, -0.02, 0), (0, -0.02, 0)], "1f1f24", hint=(0, -1, 0))
    # rust streaks down the frame
    for x in (-6.95, 6.6):
        mb.face([(x, 0.42, 2.25), (x + 0.32, 0.42, 2.25), (x + 0.3, 0.42, 4.0), (x + 0.05, 0.42, 4.6)], "8a4a24", hint=(0, 1, 0))
    # the digits that still light: "0 0 : 4 ?" with dead segments (FX glow, 2 cm in front of the panels)
    yd = 0.46
    glow = XMB(glow, Matrix.Diagonal((-1.0, 1.0, 1.0)))     # read from the front (the viewer's right is -x)
    seg_digit(glow, -6.2, 2.75, 2.2, 3.1, 0.3, "abcdef", yd, "ff591a")
    seg_digit(glow, -3.4, 2.75, 2.2, 3.1, 0.3, "abdef", yd, "ff591a")
    glow.face([(-0.25, yd, 3.5), (0.25, yd, 3.5), (0.25, yd, 4.0), (-0.25, yd, 4.0)], "ff591a", hint=(0, 1, 0))
    glow.face([(-0.25, yd, 4.6), (0.25, yd, 4.6), (0.25, yd, 5.1), (-0.25, yd, 5.1)], "ff591a", hint=(0, 1, 0))
    seg_digit(glow, 1.2, 2.75, 2.2, 3.1, 0.3, "bcfg", yd, "ff591a")
    seg_digit(glow, 4.0, 2.75, 2.2, 3.1, 0.3, "ag", yd, "ff591a")

def scoreboard_legs(mb, h):
    """Two lattice columns from the pitch up to the board (h tall), top at z 0."""
    for x in (-4.5, 4.5):
        for (dx, dy) in ((-0.4, -0.4), (0.4, -0.4), (0.4, 0.4), (-0.4, 0.4)):
            beam(mb, (x + dx * 1.6, dy * 1.6, -h), (x + dx, dy, 0.0), 0.16, "4a4f57")
        z = -h + 2.5
        k = 0
        while z < -0.5:
            P = [(x - 0.4 * (1.6 - 0.6 * (z + h) / h), -0.4 * (1.6 - 0.6 * (z + h) / h)), (x + 0.4 * (1.6 - 0.6 * (z + h) / h), 0.0)]
            s = 0.4 * (1.6 - 0.6 * (z + h) / h)
            corners = [(x - s, -s), (x + s, -s), (x + s, s), (x - s, s)]
            for i in range(4):
                j = (i + 1) % 4
                beam(mb, (corners[i][0], corners[i][1], z), (corners[j][0], corners[j][1], z + (2.4 if (i + k) % 2 else 0.0)), 0.08, "3a3c41", caps=False)
            z += 2.4
            k += 1

def crow_parts(rnd):
    """Template crow (FX_ruin_crow_*): body and two wings, pivots at the shoulders, looking +Y in Blender."""
    out = {}
    b = MB()
    box(b, -0.09, 0.09, -0.28, 0.22, -0.07, 0.08, "1c1c1e", top="1f1f24")
    box(b, -0.06, 0.06, 0.22, 0.36, -0.03, 0.09, "1c1c1e")
    b.face([(-0.02, 0.36, 0.0), (0.02, 0.36, 0.0), (0.0, 0.45, 0.02)], "4a4f57", away=(0, 0.3, 0.05))
    b.face([(-0.02, 0.36, 0.05), (0.02, 0.36, 0.05), (0.0, 0.45, 0.02)], "4a4f57", away=(0, 0.3, -0.05))
    b.face([(-0.12, -0.28, 0.0), (0.12, -0.28, 0.0), (0.0, -0.48, 0.01)], "1c1c1e", away=(0, 0, -1))
    b.face([(-0.12, -0.28, 0.0), (0.12, -0.28, 0.0), (0.0, -0.48, 0.01)], "1c1c1e", away=(0, 0, 1))
    out["body"] = b
    for name, s in (("wingL", -1), ("wingR", 1)):
        w = MB()
        pts_top = [(0.0, -0.12, 0.012), (s * 0.55, -0.1, 0.012), (s * 0.62, 0.0, 0.012), (s * 0.3, 0.12, 0.012), (0.0, 0.1, 0.012)]
        pts_bot = [(x, y, -0.012) for x, y, z in pts_top]
        w.face(pts_top, "1c1c1e", hint=UP)
        w.face(pts_bot, "1f1f24", hint=(0, 0, -1))
        for i in range(len(pts_top)):
            j = (i + 1) % len(pts_top)
            w.face([pts_bot[i], pts_bot[j], pts_top[j], pts_top[i]], "1c1c1e", away=(s * 0.3, 0, 0))
        out[name] = w
    return out

# ================================================================ arena
def ramp_profile():
    prof = [(DECK, TOP)]
    for rise, ang in ((0.17, 8), (1.08, 13), (1.08, 13), (0.17, 8)):
        prof.append((prof[-1][0] + rise / math.tan(math.radians(ang)), prof[-1][1] - rise))
    prof[-1] = (prof[-1][0], 0.0)
    return prof

def in_section(x, y):
    return abs(x) > SEC0 and abs(y) > SEC0

def section_of(x, y):
    sx, sy = (1 if x > 0 else -1), (1 if y > 0 else -1)
    return {(1, 1): 1, (-1, 1): 2, (-1, -1): 3, (1, -1): 4}[(sx, sy)]

SECT_SIGNS = {1: (1, 1), 2: (-1, 1), 3: (-1, -1), 4: (1, -1)}

def under_ramp(x, y, uend, pad=0.3):
    for k in range(4):
        # rotate (x, y) back by k quarter turns
        u, v = rot2((x, y), -k % 4 if False else (4 - k) % 4)
        if DECK - pad < u < uend + pad and abs(v) < RW + pad:
            return True
    return abs(x) < DECK + pad and abs(y) < DECK + pad

GRID = [-23.0, -18.5, -14.25, -10.0, -5.0, 0.0, 5.0, 10.0, 14.25, 18.5, 23.0]

def build_arena(root, rnd):
    names = {"road": [], "solid": [], "deco": [], "env": [], "brk": [], "sect": [], "fx": []}
    prof = ramp_profile()
    uend = prof[-1][0]

    # ---------------------------------------------- lower floor (main cross), section floors
    floor = MB()
    sect_mb = {k: MB() for k in SECT_SIGNS}
    sect_x = {}
    for k, (sx, sy) in SECT_SIGNS.items():
        piv = (sx * (SEC0 + H) / 2, sy * (SEC0 + H) / 2, 0.0)
        sect_x[k] = (piv, XMB(sect_mb[k], None, (-piv[0], -piv[1], 0.0)))
    def band_col(cx, cy):
        m = max(abs(cx), abs(cy))
        if m > 18.5:
            return rnd.choice(["7a7c74", "6b6e66", "8d8770", "7a7c74"])
        if m > 14.25:
            return rnd.choice(["8e8d86", "8d8770", "9a9a94"])
        return rnd.choice(["9a9a94", "b9b8b0", "8e8d86"])
    tiles = []
    for ix in range(len(GRID) - 1):
        for iy in range(len(GRID) - 1):
            x0, x1, y0, y1 = GRID[ix], GRID[ix + 1], GRID[iy], GRID[iy + 1]
            cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
            col = band_col(cx, cy)
            if rnd.random() < 0.08:
                col = rnd.choice(["6e5640", "4d5c2b"])
            if in_section(cx, cy):
                k = section_of(cx, cy)
                sx, sy = SECT_SIGNS[k]
                xa, xb = (x0, x1)
                ya, yb = (y0, y1)
                # the section starts GAP beyond SEC0
                if abs(xa) == SEC0: xa = sx * (SEC0 + GAP)
                if abs(xb) == SEC0: xb = sx * (SEC0 + GAP)
                if abs(ya) == SEC0: ya = sy * (SEC0 + GAP)
                if abs(yb) == SEC0: yb = sy * (SEC0 + GAP)
                sect_x[k][1].face([(xa, ya, 0), (xb, ya, 0), (xb, yb, 0), (xa, yb, 0)], col, hint=UP)
                tiles.append((k, xa, xb, ya, yb))
            else:
                floor.face([(x0, y0, 0), (x1, y0, 0), (x1, y1, 0), (x0, y1, 0)], col, hint=UP)
                tiles.append((0, x0, x1, y0, y1))
    names["road"].append(floor.build("ROAD_tiers_floor", parent=root).name)

    # ---------------------------------------------- deck: the old pitch, raised
    deck = MB()
    for ix in range(8):
        for iy in range(4):
            x0, y0 = -8 + 2 * ix, -8 + 4 * iy
            col = ("557a48", "579940")[ix % 2]
            r = rnd.random()
            if r < 0.12:
                col = "6e5640"
            elif r < 0.2:
                col = "4d5c2b"
            deck.face([(x0, y0, TOP), (x0 + 2, y0, TOP), (x0 + 2, y0 + 4, TOP), (x0, y0 + 4, TOP)], col, hint=UP)
    names["road"].append(deck.build("ROAD_tiers_deck", parent=root).name)

    # ---------------------------------------------- ramps: fallen stand sections (seat rows across)
    ramps = MB()
    seat_cols = ["9e402e", "6f7f95", "c8b88c", "8d8770"]
    for k in range(4):
        sc = seat_cols[k]
        for i in range(4):
            (ua, za), (ub, zb) = prof[i], prof[i + 1]
            m = max(1, int(round((ub - ua) / 0.9)))
            for s in range(m):
                t0, t1 = s / m, (s + 1) / m
                u0, u1 = ua + (ub - ua) * t0, ua + (ub - ua) * t1
                z0, z1 = za + (zb - za) * t0, za + (zb - za) * t1
                q = [rot2((u0, -RW), k), rot2((u1, -RW), k), rot2((u1, RW), k), rot2((u0, RW), k)]
                col = sc if (s + i) % 3 == 0 and rnd.random() < 0.8 else rnd.choice(["8e8d86", "7a7c74", "8d8770", "6b6e66"])
                ramps.face([(q[0][0], q[0][1], z0), (q[1][0], q[1][1], z1), (q[2][0], q[2][1], z1), (q[3][0], q[3][1], z0)], col, hint=UP)
    names["road"].append(ramps.build("ROAD_tiers_ramps", parent=root).name)

    mb = MB()
    for k in range(4):
        for side in (-1, 1):
            v = RW * side
            h = rot2((0, side), k)
            for i in range(4):
                (ua, za), (ub, zb) = prof[i], prof[i + 1]
                pts = []
                for (u, z) in ((ua, 0.0), (ub, 0.0), (ub, zb), (ua, za)):
                    x, y = rot2((u, v), k)
                    pts.append((x, y, z))
                mb.face(pts, ("7c7f76", "6b6e66", "7c7f76", "6b6e66")[i], hint=(h[0], h[1], 0))
    names["solid"].append(mb.build("SOLID_tiers_ramp_sides", parent=root).name)

    mb = MB()
    for k in range(4):
        hn = rot2((1, 0), k)
        for (v0, v1) in ((-8.0, -4.0), (4.0, 8.0)):
            a, b = rot2((8.0, v0), k), rot2((8.0, v1), k)
            for (z0, z1, col) in ((0.0, 1.0, "6b6e66"), (1.0, 2.1, "8e8d86"), (2.1, TOP, "5e4a36")):
                mb.face([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z1), (a[0], a[1], z1)], col, hint=(hn[0], hn[1], 0))
    names["solid"].append(mb.build("SOLID_tiers_deck_sides", parent=root).name)

    # ---------------------------------------------- rims (shape unchanged); the parts on sections go with them
    rim = MB()
    for k in range(4):
        for (v0, v1) in ((-8.0, -4.0), (4.0, 8.0)):
            P = [rot2((8.0, v0), k), rot2((8.0, v1), k)]
            rim_from(rim, P, offset_path(P, 0.6), z0=TOP, cols=("8d8770", "6b6e66"))
        for (v0, v1) in ((-H, -4.5), (4.5, H)):
            # split at the section boundary: |v| <= SEC0 main, beyond on the section
            if v0 < 0:
                parts = [(-H, -(SEC0 + GAP), True), (-SEC0, -4.5, False)]
            else:
                parts = [(4.5, SEC0, False), (SEC0 + GAP, H, True)]
            for (a, b, on_sect) in parts:
                P = [rot2((H, a), k), rot2((H, b), k)]
                Q = offset_path(P, 0.6)
                if on_sect:
                    mid = rot2((H, (a + b) / 2), k)
                    kk = section_of(mid[0], mid[1])
                    rim_from(sect_x[kk][1], P, Q)
                else:
                    rim_from(rim, P, Q)
    names["solid"].append(rim.build("SOLID_tiers_rim", parent=root).name)

    # ---------------------------------------------- the main slab under the floor and the stadium core under it
    slab = MB()
    regions = [(-SEC0, SEC0, -H, H), (-H, -SEC0, -SEC0, SEC0), (SEC0, H, -SEC0, SEC0)]
    outline = [(H, -SEC0), (H, SEC0), (SEC0, SEC0), (SEC0, H), (-SEC0, H), (-SEC0, SEC0), (-H, SEC0), (-H, -SEC0),
               (-SEC0, -SEC0), (-SEC0, -H), (SEC0, -H), (SEC0, -SEC0)]
    n = len(outline)
    for i in range(n):
        a, b = outline[i], outline[(i + 1) % n]
        nx, ny = lnorm(a, b)
        hint = (-nx, -ny, 0)       # outline runs counter-clockwise: outward is the right-hand normal
        slab.face([(a[0], a[1], 0.0), (b[0], b[1], 0.0), (b[0], b[1], -0.5), (a[0], a[1], -0.5)], "7a7c74", hint=hint)
        slab.face([(a[0], a[1], -0.5), (b[0], b[1], -0.5), (b[0], b[1], -1.6), (a[0], a[1], -1.6)], "6b6e66", hint=hint)
    for (x0, x1, y0, y1) in regions:
        slab.face([(x0, y0, -1.6), (x1, y0, -1.6), (x1, y1, -1.6), (x0, y1, -1.6)], "55555b", hint=(0, 0, -1))
    # rebar sticking out of the broken edges toward the sections, and out of the outer faces
    for k, (sx, sy) in SECT_SIGNS.items():
        for t in (11.5, 14.0, 16.8, 19.5, 21.6):
            for (px, py, dx, dy) in ((sx * SEC0, sy * t, sx, 0), (sx * t, sy * SEC0, 0, sy)):
                z = rnd.uniform(-1.2, -0.4)
                beam(slab, (px - dx * 0.3, py - dy * 0.3, z), (px + dx * rnd.uniform(0.5, 1.1), py + dy * rnd.uniform(0.5, 1.1), z + rnd.uniform(-0.25, 0.1)), 0.05, "8a4a24")
    # core: four columns, the lift shaft, cross beams
    for (cx, cy) in ((-6, -6), (6, -6), (6, 6), (-6, 6)):
        box(slab, cx - 1.3, cx + 1.3, cy - 1.3, cy + 1.3, PITCH_Z, -1.6, "8d8770", side="7c7f76", skip=("+z", "-z"))
    box(slab, -3.0, 3.0, -3.0, 3.0, PITCH_Z, -1.6, "7a7c74", side="6b6e66", skip=("+z", "-z"))
    for zz in (-8.0, -15.0):
        for (a, b) in (((-6, -6), (6, -6)), ((6, -6), (6, 6)), ((6, 6), (-6, 6)), ((-6, 6), (-6, -6))):
            beam_t(slab, (a[0], a[1], zz), (b[0], b[1], zz), 0.9, "7c7f76", 1.2, h=1.1)
    # struts out to the arms
    for k in range(4):
        a = rot2((6.0, 0.0), k)
        b = rot2((17.0, 0.0), k)
        beam(slab, (a[0], a[1], -12.0), (b[0], b[1], -1.7), 1.1, "7a7c74", caps=True)
    names["deco"].append(slab.build("DECO_ruin_slab", parent=root).name)

    # ---------------------------------------------- decals on the main floor, deck and ramps
    dec = MB()
    dec_sect = {k: XMB(MB(), None, (-sect_x[k][0][0], -sect_x[k][0][1], 0.0)) for k in SECT_SIGNS}
    def target(x, y):
        return dec_sect[section_of(x, y)] if in_section(x, y) else dec
    # cracks (+0.015), patches (+0.03), stains (+0.07): one of each kind per tile at most, inside the tile
    for (k, x0, x1, y0, y1) in tiles:
        cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
        if under_ramp(cx, cy, uend, pad=0.0) and max(abs(cx), abs(cy)) < uend + 0.5:
            # skip the floor hidden under ramps and deck
            pass
        tgt = dec_sect[k] if k else dec
        xa, xb, ya, yb = min(x0, x1), max(x0, x1), min(y0, y1), max(y0, y1)
        m = 0.65
        def free(px, py):
            return not under_ramp(px, py, uend, pad=0.6)
        if rnd.random() < 0.6:
            p0 = (rnd.uniform(xa + m, xb - m), rnd.uniform(ya + m, ya + (yb - ya) * 0.4))
            p1 = (rnd.uniform(xa + m, xb - m), rnd.uniform(ya + (yb - ya) * 0.6, yb - m))
            if free(*p0) and free(*p1) and free((p0[0] + p1[0]) / 2, (p0[1] + p1[1]) / 2):
                crack_line(tgt, p0[0], p0[1], p1[0], p1[1], 0.015, rnd, w=rnd.uniform(0.07, 0.13), steps=rnd.randint(4, 6), wobble=0.3)
        if rnd.random() < 0.45:
            r = min(xb - xa, yb - ya) * 0.28
            pc = (rnd.uniform(xa + r + 0.4, xb - r - 0.4), rnd.uniform(ya + r + 0.4, yb - r - 0.4))
            if free(*pc):
                flat_poly(tgt, blobpoly(pc[0], pc[1], r, rnd, n=9), 0.03, rnd.choice(MOSS + ["5e4a36", "6e5640"]))
        if rnd.random() < 0.15:
            pc = (rnd.uniform(xa + 1.2, xb - 1.2), rnd.uniform(ya + 1.2, yb - 1.2))
            if free(*pc):
                flat_poly(tgt, blobpoly(pc[0], pc[1], rnd.uniform(0.4, 0.8), rnd, n=7, sx=1.4), 0.07, "1f1d1c")
    # worn yellow step nosings round the terraces (+0.02), dashed; none under the ramps or across the section gap
    for m in (14.25, 18.5):
        for k in range(4):
            v = -m + 0.2
            while v < m - 0.21:
                v1 = min(v + 1.3, m - 0.2)
                a, b = rot2((m, v), k), rot2((m, v1), k)
                cxm, cym = (a[0] + b[0]) / 2, (a[1] + b[1]) / 2
                ok = abs(v) > RW + 0.5 and abs(v1) > RW + 0.5 and rnd.random() > 0.18
                ok = ok and not (SEC0 - 0.25 < abs(v) < SEC0 + 0.3 or SEC0 - 0.25 < abs(v1) < SEC0 + 0.3 or min(abs(v), abs(v1)) < SEC0 < max(abs(v), abs(v1)))
                if ok:
                    hn = rot2((1, 0), k)
                    w = 0.09
                    q = [(a[0] - hn[0] * w, a[1] - hn[1] * w), (b[0] - hn[0] * w, b[1] - hn[1] * w), (b[0] + hn[0] * w, b[1] + hn[1] * w), (a[0] + hn[0] * w, a[1] + hn[1] * w)]
                    flat_poly(target(cxm, cym), q, 0.02, "a38d3e")
                v = v1 + 0.55
    # the fault lines round each corner section (main side and section side, +0.015)
    for k, (sx, sy) in SECT_SIGNS.items():
        for side_main in (True, False):
            tgt = dec if side_main else dec_sect[k]
            off0, off1 = ((SEC0 - 0.35, SEC0 - 0.05) if side_main else (SEC0 + GAP + 0.05, SEC0 + GAP + 0.35))
            # along x = sx*SEC0 for |y| in [SEC0, H]  (main side: the main floor runs to SEC0 only, so its strip is on the arm)
            ys = [SEC0 + 0.4 + i * (H - SEC0 - 0.8) / 6 for i in range(7)]
            if side_main:
                ys = [SEC0 + 0.05 + i * (H - SEC0 - 0.5) / 6 for i in range(7)]
            pts_a = [(sx * rnd.uniform(off0, off0 + 0.06), sy * y) for y in ys]
            pts_b = [(sx * rnd.uniform(off1 - 0.06, off1), sy * y) for y in ys]
            for i in range(6):
                tgt.face([(pts_a[i][0], pts_a[i][1], 0.015), (pts_a[i + 1][0], pts_a[i + 1][1], 0.015),
                          (pts_b[i + 1][0], pts_b[i + 1][1], 0.015), (pts_b[i][0], pts_b[i][1], 0.015)], "2d2b29", hint=UP)
            xs = [SEC0 + 0.45 + i * (H - SEC0 - 0.9) / 6 for i in range(7)]
            pts_a = [(sx * x, sy * rnd.uniform(off0, off0 + 0.06)) for x in xs]
            pts_b = [(sx * x, sy * rnd.uniform(off1 - 0.06, off1)) for x in xs]
            for i in range(6):
                tgt.face([(pts_a[i][0], pts_a[i][1], 0.015), (pts_a[i + 1][0], pts_a[i + 1][1], 0.015),
                          (pts_b[i + 1][0], pts_b[i + 1][1], 0.015), (pts_b[i][0], pts_b[i][1], 0.015)], "2d2b29", hint=UP)
    # deck: faded pitch lines (+0.015), bald patches (+0.03)
    z = TOP + 0.015
    w = 0.07
    # touchline frame 0.5 m inside the deck edge, four non-overlapping strips with gaps (worn)
    e = 7.4
    for (xa, xb, ya, yb) in ((-e, e, e - w, e + w), (-e, e, -e - w, -e + w)):
        x = xa
        while x < xb:
            x1 = min(xb, x + rnd.uniform(1.5, 3.5))
            dec.face([(x, ya, z), (x1, ya, z), (x1, yb, z), (x, yb, z)], PAINT_LINE, hint=UP)
            x = x1 + rnd.uniform(0.3, 0.9)
    for (xa, xb) in ((-e - w, -e + w), (e - w, e + w)):
        y = -e + w + 0.02
        while y < e - w - 0.02:
            y1 = min(e - w - 0.02, y + rnd.uniform(1.5, 3.5))
            dec.face([(xa, y, z), (xb, y, z), (xb, y1, z), (xa, y1, z)], PAINT_LINE, hint=UP)
            y = y1 + rnd.uniform(0.3, 0.9)
    # halfway line (stops short of the circle and the frame)
    for (ya, yb) in ((-e + w + 0.02, -HILL_R - 0.12), (HILL_R + 0.12, e - w - 0.02)):
        dec.face([(-w, ya, z), (w, ya, z), (w, yb, z), (-w, yb, z)], PAINT_LINE, hint=UP)
    # centre circle, broken arcs
    N = 48
    for i in range(N):
        if i % 9 in (4, 5) or i in (11, 12, 35, 36):
            continue
        a0, a1 = 2 * math.pi * i / N, 2 * math.pi * (i + 1) / N
        r0, r1 = HILL_R - w, HILL_R + w
        dec.face([(r0 * math.cos(a0), r0 * math.sin(a0), z), (r1 * math.cos(a0), r1 * math.sin(a0), z),
                  (r1 * math.cos(a1), r1 * math.sin(a1), z), (r0 * math.cos(a1), r0 * math.sin(a1), z)], PAINT_LINE, hint=UP)
    flat_poly(dec, circle(8, 0.22), z, PAINT_LINE)
    for (px, py, r) in ((-3.5, 4.2, 1.3), (4.6, -2.8, 1.0), (2.2, 3.5, 0.8), (-4.8, -4.5, 1.1)):
        flat_poly(dec, blobpoly(px, py, r, rnd, n=8), TOP + 0.03, rnd.choice(["6e5640", "5e4a36", "6b5f48"]))
    # ramps: moss and soot on the slabs (+0.03 along the slab normal, inside one profile segment)
    for k in range(4):
        for i in (1, 2):
            (ua, za), (ub, zb) = prof[i], prof[i + 1]
            ang = math.atan2(za - zb, ub - ua)
            nu, nz = math.sin(ang), math.cos(ang)
            for sg in (-1, 1):
                t = rnd.uniform(0.25, 0.75)
                uc, zc = ua + (ub - ua) * t, za + (zb - za) * t
                vc = sg * rnd.uniform(1.0, 2.6)
                poly = blobpoly(uc, vc, rnd.uniform(0.5, 0.9), rnd, n=7)
                pts = []
                for (u, v) in poly:
                    u = min(max(u, ua + 0.2), ub - 0.2)
                    zz = za + (zb - za) * (u - ua) / (ub - ua)
                    x, y = rot2((u + nu * 0.03, v), k)
                    pts.append((x, y, zz + nz * 0.03))
                d = rot2((nu, 0), k)
                dec.face(pts, rnd.choice(MOSS + ["2a2a2e"]), hint=(d[0], d[1], nz))
    # hanging vines on the deck walls (3 cm out), tufts all over
    for k in range(4):
        hn = rot2((1, 0), k)
        for (v0, v1) in ((-7.7, -4.3), (4.3, 7.7)):
            v = v0
            while v < v1 - 0.3:
                wv = rnd.uniform(0.25, 0.55)
                if v + wv > v1:
                    break
                bot = rnd.uniform(0.6, 1.9)
                a, b = rot2((8.03, v), k), rot2((8.03, v + wv), k)
                dec.face([(a[0], a[1], bot + 0.2), (b[0], b[1], bot), (b[0], b[1], TOP), (a[0], a[1], TOP)], rnd.choice(FOLI), hint=(hn[0], hn[1], 0))
                v += wv + rnd.uniform(0.2, 0.8)
    tufts_main = MB()
    tufts_sect = {k: XMB(MB(), None, (-sect_x[k][0][0], -sect_x[k][0][1], 0.0)) for k in SECT_SIGNS}
    for _ in range(170):
        # along the tile seams and the edges
        if rnd.random() < 0.5:
            gx = rnd.choice(GRID[1:-1])
            x, y = gx + rnd.uniform(-0.25, 0.25), rnd.uniform(-H + 0.8, H - 0.8)
        else:
            gy = rnd.choice(GRID[1:-1])
            x, y = rnd.uniform(-H + 0.8, H - 0.8), gy + rnd.uniform(-0.25, 0.25)
        if rnd.random() < 0.5:
            x, y = y, x
        if under_ramp(x, y, uend, pad=0.4) or max(abs(x), abs(y)) > H - 0.7:
            continue
        if abs(abs(x) - SEC0) < 0.5 or abs(abs(y) - SEC0) < 0.5:
            continue
        tgt = tufts_sect[section_of(x, y)] if in_section(x, y) else tufts_main
        for q in range(rnd.randint(1, 3)):
            tuft(tgt, x + rnd.uniform(-0.3, 0.3), y + rnd.uniform(-0.3, 0.3), 0.0, rnd)
    for _ in range(40):
        x, y = rnd.uniform(-7.6, 7.6), rnd.uniform(-7.6, 7.6)
        if abs(math.hypot(x, y) - HILL_R) < 0.5:
            continue
        tuft(tufts_main, x, y, TOP, rnd, h=rnd.uniform(0.3, 0.55), cols=["579940", "6ead4d", "8fc35a", "557a48"])
    names["deco"].append(dec.build("DECO_ruin_decals", parent=root).name)
    names["deco"].append(tufts_main.build("DECO_ruin_tufts", parent=root).name)

    # ---------------------------------------------- the four corner sections: slab, block, burning barrel
    for k, (sx, sy) in SECT_SIGNS.items():
        piv, X = sect_x[k]
        x0, x1 = sorted((sx * (SEC0 + GAP), sx * H))
        y0, y1 = sorted((sy * (SEC0 + GAP), sy * H))
        # slab sides and broken underside
        c = ((x0 + x1) / 2, (y0 + y1) / 2, -0.6)
        for (a, b) in (((x0, y0), (x1, y0)), ((x1, y0), (x1, y1)), ((x1, y1), (x0, y1)), ((x0, y1), (x0, y0))):
            X.face([(a[0], a[1], 0.0), (b[0], b[1], 0.0), (b[0], b[1], -0.5), (a[0], a[1], -0.5)], "7a7c74", away=c)
            X.face([(a[0], a[1], -0.5), (b[0], b[1], -0.5), (b[0], b[1], -1.2), (a[0], a[1], -1.2)], "6b6e66", away=c)
        X.face([(x0, y0, -1.2), (x1, y0, -1.2), (x1, y1, -1.2), (x0, y1, -1.2)], "55555b", hint=(0, 0, -1))
        # hanging lumps under it (they go down with it)
        for _ in range(5):
            px, py = rnd.uniform(x0 + 2, x1 - 2), rnd.uniform(y0 + 2, y1 - 2)
            chunk(X, (px, py, -2.2), rnd.uniform(1.0, 2.0), rnd.uniform(1.0, 2.0), 1.05, rnd.uniform(0, 3), "6b6e66", rnd, tilt=0.15)
        # flat hierarchy (meshes straight under the arena root, as in SumoArenas.fbx); every SECT_ruin_k_* mesh has
        # its origin at the section's centre, and Unity groups them under a pivot of its own
        sect = root
        sect_mb[k].build("SECT_ruin_%d_floor" % k, loc=piv, parent=root)
        names["sect"].append("SECT_ruin_%d" % k)
        # the corner block (SOLID_tiers_block footprint and height) - now part of the section
        bmb = MB()
        BX = XMB(bmb, None, (-piv[0], -piv[1], 0.0))
        xa, xb = sorted((sx * (H - 3.0), sx * H))
        ya, yb = sorted((sy * (H - 3.0), sy * H))
        cbox(BX, xa, xb, ya, yb, 0, 1.2, "8d8770", top_color="7c7f76", ch=0.2)
        bmb.build("SECT_ruin_%d_block" % k, loc=piv, parent=root)
        # soot and graffiti-ish paint on the block's inner faces (1 cm off), rubble round it, the barrel on top
        dmb = MB()
        D = XMB(dmb, None, (-piv[0], -piv[1], 0.0))
        fx_ = xa if sx > 0 else xb
        fy_ = ya if sy > 0 else yb
        D.face([(fx_ - sx * 0.01, ya + 0.4, 0.15), (fx_ - sx * 0.01, yb - 0.4, 0.15), (fx_ - sx * 0.01, yb - 0.6, 0.85), (fx_ - sx * 0.01, ya + 0.7, 0.75)],
               rnd.choice(["9e402e", "2f5e9e"]), hint=(-sx, 0, 0))
        D.face([(xa + 0.5, fy_ - sy * 0.01, 0.1), (xb - 0.5, fy_ - sy * 0.01, 0.1), (xb - 0.7, fy_ - sy * 0.01, 0.9), (xa + 0.8, fy_ - sy * 0.01, 0.6)],
               "1f1f24", hint=(0, -sy, 0))
        for _ in range(6):
            px = sx * rnd.uniform(H - 4.6, H - 3.2)
            py = sy * rnd.uniform(H - 4.6, H - 0.8)
            if rnd.random() < 0.5:
                px, py = sx * rnd.uniform(H - 4.6, H - 0.8), sy * rnd.uniform(H - 4.6, H - 3.2)
            chunk(D, (px, py, -0.02), rnd.uniform(0.25, 0.5), rnd.uniform(0.25, 0.5), rnd.uniform(0.12, 0.22), rnd.uniform(0, 3), rnd.choice(CONC), rnd)
        for (kk2, xa2, xb2, ya2, yb2) in []:
            pass
        dmb2 = dec_sect[k].mb
        # decals and tufts of this section go in its deco child as well
        dmb_obj = dmb.build("SECT_ruin_%d_deco" % k, loc=piv, parent=root)
        dmb2.build("SECT_ruin_%d_decals" % k, loc=piv, parent=root)
        tufts_sect[k].mb.build("SECT_ruin_%d_tufts" % k, loc=piv, parent=root)
        brl = MB()
        bc = (sx * (H - 1.5), sy * (H - 1.5), 1.2)
        barrel(XMB(brl, None, (bc[0] - piv[0], bc[1] - piv[1], bc[2])), rnd, variant=k)
        brl.build("SECT_ruin_%d_barrel" % k, loc=piv, parent=root)
        fl = MB()
        flame(fl, rnd)
        ob = fl.build("FX_ruin_flame_s%d" % k, loc=(bc[0], bc[1], bc[2] + 1.2), parent=root)
        names["fx"].append(ob.name)
    return names, prof, uend

# ================================================================ environment: the ruined bowl round it
def bowl_env(root, rnd):
    names = []
    NS = 48
    R0, DR, NSTEP = 40.0, 2.25, 12
    rs = [R0 + DR * k for k in range(NSTEP + 1)]          # 40 .. 67
    zt = [-20.0 + 2.0 * k for k in range(NSTEP)]          # tread tops -20 .. +2
    RB, ZB = rs[-1], 9.0                                   # back wall
    collapsed = {9, 10, 20, 41, 42}
    # Fewer, larger blocks of weathered paint make the bowl read as one ruined stadium.
    sector_seat = ["9e402e", "9e402e", "8d8770", "6f7f95"]
    bowl = MB()
    seats = MB()
    def P(r, a, z):
        return (r * math.cos(a), r * math.sin(a), z)
    for s in range(NS):
        a0, a1 = 2 * math.pi * s / NS, 2 * math.pi * (s + 1) / NS
        am = (a0 + a1) / 2
        inward = (-math.cos(am), -math.sin(am), 0)
        scol = sector_seat[(s // 8) % len(sector_seat)]
        if s in collapsed:
            # a landslide of the stand: slope + lumps; the wall above is broken low
            zr = -2.0 + rnd.uniform(-2, 2)
            bowl.face([P(R0, a0, PITCH_Z), P(R0, a1, PITCH_Z), P(RB - 3, a1, zr), P(RB - 3, a0, zr)], rnd.choice(["6e5640", "8d8770", "5e4a36"]), hint=(-math.cos(am), -math.sin(am), 1))
            bowl.face([P(RB - 3, a0, zr), P(RB - 3, a1, zr), P(RB, a1, zr + 1.0), P(RB, a0, zr + 1.0)], "7c7f76", hint=(-math.cos(am), -math.sin(am), 1))
            for _ in range(4):
                rr = rnd.uniform(R0 + 3, RB - 6)
                aa = rnd.uniform(a0 + 0.02, a1 - 0.02)
                zz = PITCH_Z + (zr - PITCH_Z) * (rr - R0) / (RB - 3 - R0)
                chunk(bowl, (rr * math.cos(aa), rr * math.sin(aa), zz - 0.3), rnd.uniform(1.5, 3.0), rnd.uniform(1.2, 2.4), rnd.uniform(0.8, 1.6), rnd.uniform(0, 3), rnd.choice(CONC_D), rnd, tilt=0.4)
            continue
        for k in range(NSTEP):
            r0, r1 = rs[k], rs[k + 1]
            zb = PITCH_Z if k == 0 else zt[k - 1]
            ztop = zt[k]
            # riser
            rc = "6b6e66" if k % 2 else "7a7c74"
            bowl.face([P(r0, a0, zb), P(r0, a1, zb), P(r0, a1, ztop), P(r0, a0, ztop)], rc, hint=inward)
            # tread: front seat strip + walkway, or overgrown
            roll = rnd.random()
            near_mast = any(math.hypot(0.5 * (r0 + r1) * math.cos(am) - mx, 0.5 * (r0 + r1) * math.sin(am) - my) < 4.0 for (mx, my) in MAST_XY)
            if roll < 0.3:
                bowl.face([P(r0, a0, ztop), P(r0, a1, ztop), P(r1, a1, ztop), P(r1, a0, ztop)], rnd.choice(GRASS + MOSS), hint=UP)
                if rnd.random() < 0.5 and not near_mast:
                    for _ in range(2):
                        aa = rnd.uniform(a0 + 0.02, a1 - 0.02)
                        rr = rnd.uniform(r0 + 0.4, r1 - 0.4)
                        tuft(seats, rr * math.cos(aa), rr * math.sin(aa), ztop, rnd, h=rnd.uniform(0.4, 0.8))
            else:
                rm = r0 + 0.95
                bowl.face([P(r0, a0, ztop), P(r0, a1, ztop), P(rm, a1, ztop), P(rm, a0, ztop)], scol if roll > 0.6 else rnd.choice(CONC + CONC_D), hint=UP)
                bowl.face([P(rm, a0, ztop), P(rm, a1, ztop), P(r1, a1, ztop), P(r1, a0, ztop)], rnd.choice(CONC), hint=UP)
                if roll > 0.86 and not near_mast:
                    # seat backs: a bar along the row (some knocked out)
                    ra = r0 + 0.75
                    bb = 0.02 if rnd.random() < 0.5 else 0.25
                    pa, pb = P(ra, a0 + 0.012, ztop), P(ra, a1 - bb * (a1 - a0), ztop)
                    beam(seats, (pa[0], pa[1], ztop + 0.26), (pb[0], pb[1], ztop + 0.26), 0.08, scol, h=0.5)
        # vomitory mouth on step 6 of every 4th sector (2 cm off the riser)
        if s % 4 == 2:
            r = rs[6] - 0.02
            aa0, aa1 = am - 0.03, am + 0.03
            bowl.face([P(r, aa0, zt[5]), P(r, aa1, zt[5]), P(r, aa1, zt[6] - 0.15), P(r, aa0, zt[6] - 0.15)], "1c1c1e", hint=inward)
        # back wall with a jagged top, cap
        zw = ZB - (rnd.uniform(0, 3.5) if rnd.random() < 0.35 else 0.0)
        bowl.face([P(RB, a0, zt[-1]), P(RB, a1, zt[-1]), P(RB, a1, zw), P(RB, a0, zw)], "8d8770", hint=inward)
        bowl.face([P(RB, a0, zw), P(RB, a1, zw), P(RB + 2.5, a1, zw), P(RB + 2.5, a0, zw)], "7c7f76", hint=UP)
    # the cut ends next to each landslide: the stepped profile of the intact neighbour, facing into the gap
    for s_ in collapsed:
        for (edge, nb, sgn) in ((2 * math.pi * s_ / NS, s_ - 1, 1), (2 * math.pi * (s_ + 1) / NS, s_ + 1, -1)):
            if nb % NS in collapsed:
                continue
            tang = (-math.sin(edge) * sgn, math.cos(edge) * sgn, 0)
            for k in range(NSTEP):
                r0, r1 = rs[k], rs[k + 1]
                bowl.face([P(r0, edge, PITCH_Z), P(r1, edge, PITCH_Z), P(r1, edge, zt[k]), P(r0, edge, zt[k])], "6b6e66", hint=tang)
            bowl.face([P(RB, edge, PITCH_Z), P(RB + 2.5, edge, PITCH_Z), P(RB + 2.5, edge, ZB), P(RB, edge, ZB)], "7a7c74", hint=tang)
    names.append(bowl.build("DECO_ruin_env_bowl", parent=root).name)
    names.append(seats.build("DECO_ruin_env_seats", parent=root).name)

    # ---------------------------------------------- the old pitch at the bottom
    pitch = MB()
    rings_r = [0.0, 8.0, 16.0, 24.0, 32.0, R0]
    NP = 32
    for j in range(len(rings_r) - 1):
        for i in range(NP):
            a0, a1 = 2 * math.pi * i / NP, 2 * math.pi * (i + 1) / NP
            col = rnd.choice(["4d5c2b", "3f4d33", "4a4034", "557a48", "35402f", "5e4a36", "4c5a3a", "4d5c2b"])
            ra, rb = rings_r[j], rings_r[j + 1]
            if ra == 0:
                pitch.face([(0, 0, PITCH_Z), P(rb, a0, PITCH_Z), P(rb, a1, PITCH_Z)], col, hint=UP)
            else:
                pitch.face([P(ra, a0, PITCH_Z), P(rb, a0, PITCH_Z), P(rb, a1, PITCH_Z), P(ra, a1, PITCH_Z)], col, hint=UP)
    z = PITCH_Z + 0.02
    w = 0.12
    LX, LY = 28.0, 17.0
    for (xa, xb, ya, yb) in ((-LX, LX, LY - w, LY + w), (-LX, LX, -LY - w, -LY + w)):
        x = xa
        while x < xb:
            x1 = min(xb, x + rnd.uniform(3, 7))
            pitch.face([(x, ya, z), (x1, ya, z), (x1, yb, z), (x, yb, z)], PAINT_LINE, hint=UP)
            x = x1 + rnd.uniform(1, 3)
    for xs in (-LX, LX):
        pitch.face([(xs - w, -LY + w + 0.02, z), (xs + w, -LY + w + 0.02, z), (xs + w, LY - w - 0.02, z), (xs - w, LY - w - 0.02, z)], PAINT_LINE, hint=UP)
        sg = 1 if xs > 0 else -1
        bx = xs - sg * 9.0
        for yy in (-11.0, 11.0):
            xa_, xb_ = sorted((xs - sg * (w + 0.02), bx))
            pitch.face([(xa_, yy - w, z), (xb_, yy - w, z), (xb_, yy + w, z), (xa_, yy + w, z)], PAINT_LINE, hint=UP)
        pitch.face([(bx - w, -11.0 + w + 0.02, z), (bx + w, -11.0 + w + 0.02, z), (bx + w, 11.0 - w - 0.02, z), (bx - w, 11.0 - w - 0.02, z)], PAINT_LINE, hint=UP)
    placed = []
    for _ in range(40):
        if len(placed) >= 9:
            break
        a = rnd.uniform(0, 2 * math.pi)
        r = rnd.uniform(12, 34)
        c_ = (r * math.cos(a), r * math.sin(a))
        if any(math.hypot(c_[0] - q[0], c_[1] - q[1]) < 7.5 for q in placed):
            continue
        placed.append(c_)
        flat_poly(pitch, blobpoly(r * math.cos(a), r * math.sin(a), rnd.uniform(1.0, 2.6), rnd, n=9, sx=1.3), PITCH_Z + 0.07, rnd.choice([GLASS, "2b2b30"]))
    names.append(pitch.build("DECO_ruin_env_pitch", parent=root).name)

    # ---------------------------------------------- props down there: wrecks, barrels, debris piles, trees
    props = MB()
    fxs = []
    smokes = []
    wreck_spots = [(18, 31, 0.4, False), (24, 27, 2.1, True), (-30, 14, 1.2, False), (-26, -22, 2.8, False), (31, -12, 0.2, True), (6, -33, 1.6, False), (-12, 30, 0.9, False)]
    for i, (x, y, rz, roof) in enumerate(wreck_spots):
        body = ["9c4f32", "4a5866", "7a5a3c", "5a5f66", "69391c", "4a5560", "8a4a24"][i]
        if roof:
            wreck(xf(props, t=(x, y, PITCH_Z + 1.52), rz=rz, rx=math.pi), rnd, body=body, variant=i)
        else:
            wreck(xf(props, t=(x, y, PITCH_Z), rz=rz), rnd, body=body, variant=i)
    piles = [(-22, 24), (26, -24), (33, 8)]
    for (px, py) in piles:
        for _ in range(9):
            chunk(props, (px + rnd.uniform(-3, 3), py + rnd.uniform(-3, 3), PITCH_Z - 0.1), rnd.uniform(0.8, 2.2), rnd.uniform(0.8, 2.0), rnd.uniform(0.5, 1.4), rnd.uniform(0, 3), rnd.choice(CONC + CONC_D), rnd, tilt=0.35)
        smokes.append((px, py, PITCH_Z + 1.0))
    barrel_spots = [(14, 34), (-34, 6), (-8, -36), (34, -4), (-20, -30), (20, 24)]
    for i, (bx, by) in enumerate(barrel_spots):
        barrel(xf(props, t=(bx, by, PITCH_Z)), rnd, variant=i)
        fl = MB()
        flame(fl, rnd)
        fxs.append(fl.build("FX_ruin_flame_p%d" % (i + 1), loc=(bx, by, PITCH_Z + 1.2), parent=root).name)
    names.append(props.build("DECO_ruin_env_props", parent=root).name)

    trees = MB()
    tree_spots = [(-36, -14, PITCH_Z), (12, -37, PITCH_Z), (37, 16, PITCH_Z), (-15, 36, PITCH_Z)]
    # and a few on the stands (tread heights)
    for (r_, a_deg) in ((47.0, 100.0), (55.0, 175.0), (60.0, 300.0), (51.0, 270.0), (58.0, 20.0)):
        k = int((r_ - R0) / DR)
        tree_spots.append((r_ * math.cos(math.radians(a_deg)), r_ * math.sin(math.radians(a_deg)), zt[k]))
    for (tx, ty, tz) in tree_spots:
        h = rnd.uniform(4.5, 7.5)
        tube(trees, (tx, ty, tz), (tx + rnd.uniform(-0.4, 0.4), ty + rnd.uniform(-0.4, 0.4), tz + h * 0.75), 0.22, 6, rnd.choice(BARK), caps=False, r1=0.12)
        for q in range(3):
            blob(trees, (tx + rnd.uniform(-1.0, 1.0), ty + rnd.uniform(-1.0, 1.0), tz + h * rnd.uniform(0.65, 0.95)), rnd.uniform(1.2, 2.0), rnd.uniform(1.2, 2.0), rnd.uniform(1.0, 1.5), rnd.choice(FOLI), rnd, col2=rnd.choice(FOLI))
    names.append(trees.build("DECO_ruin_env_trees", parent=root).name)

    # ---------------------------------------------- what is left of the roof over the south stand
    roof = MB()
    tops = []
    for i, a_deg in enumerate(range(236, 306, 10)):
        a = math.radians(a_deg)
        base = P(RB + 1.2, a, ZB - 4.0)
        col_top = P(RB + 1.2, a, ZB + 7.0)
        beam(roof, base, col_top, 0.6, "5a5f66", caps=True)
        reach = [52.0, 50.0, 58.0, 49.0, 62.0, 51.0, 50.0][i]
        tip = P(reach, a, ZB + 8.5 - (2.5 if reach > 57 else 0.0))
        beam(roof, col_top, tip, 0.5, "69391c", h=0.7)
        mid = P(RB + 1.2 - 0.5 * (RB + 1.2 - reach), a, ZB + 7.6)
        beam(roof, P(RB + 1.2, a, ZB + 3.0), mid, 0.25, "8a4a24")
        tops.append((col_top, tip, reach))
    for i in range(len(tops) - 1):
        (c0, t0, r0), (c1, t1, r1) = tops[i], tops[i + 1]
        beam_t(roof, c0, c1, 0.25, "69391c", 0.35)
        if r0 < 57 and r1 < 57 and i != 2:
            m0 = Vector(c0) + (Vector(t0) - Vector(c0)) * 0.6
            m1 = Vector(c1) + (Vector(t1) - Vector(c1)) * 0.6
            beam(roof, tuple(m0), tuple(m1), 0.2, "8a4a24", caps=False)
    # a few roof sheets still hanging on (corrugated, tilted)
    for i in (0, 3, 5):
        (c0, t0, r0), (c1, t1, r1) = tops[i], tops[i + 1]
        A = Vector(c0) + (Vector(t0) - Vector(c0)) * 0.1 + Vector((0, 0, 0.45))
        B = Vector(c1) + (Vector(t1) - Vector(c1)) * 0.1 + Vector((0, 0, 0.45))
        C = Vector(c1) + (Vector(t1) - Vector(c1)) * 0.45 + Vector((0, 0, 0.45))
        D = Vector(c0) + (Vector(t0) - Vector(c0)) * 0.45 + Vector((0, 0, 0.45))
        roof.face([tuple(A), tuple(B), tuple(C), tuple(D)], "62666c", hint=UP)
        roof.face([tuple(A - Vector((0, 0, 0.04))), tuple(B - Vector((0, 0, 0.04))), tuple(C - Vector((0, 0, 0.04))), tuple(D - Vector((0, 0, 0.04)))], "3a444f", hint=(0, 0, -1))
    names.append(roof.build("DECO_ruin_env_roof", parent=root).name)
    return names, fxs, smokes

# ================================================================ main
def main():
    L.new_scene()
    rnd = random.Random(505)
    root = mk("ARENA_05_tiers", (0, 0, 0), display="PLAIN_AXES", size=3.0)
    names, prof, uend = build_arena(root, rnd)

    # breakables: rusted wrecks beside each ramp foot, along the edge
    brk = []
    for k in range(4):
        x, y = rot2((21.0, 6.9), k)
        mb = MB()
        wreck(xf(mb, rz=math.pi / 2 * (k % 2) + math.pi / 2), rnd, body=["9c4f32", "4a5866", "7a5a3c", "5a5f66"][k], variant=k)
        brk.append(mb.build("BRK_wreck_%d" % (k + 1), loc=(x, y, 0.0), parent=root).name)

    env, fx_env, smokes = bowl_env(root, rnd)

    # floodlight masts: one leaning toward the arena (it flickers), one snapped
    fx = list(names["fx"]) + fx_env
    mast = MB()
    lens = MB()
    a = math.radians(40.0)
    r = 52.0
    k = int((r - 40.0) / 2.25)
    base = (r * math.cos(a), r * math.sin(a), -20.0 + 2.0 * k)
    lean = math.radians(9.0)
    face = a + math.pi / 2          # local +Y toward the centre
    M = Matrix.Rotation(face, 3, "Z") @ Matrix.Rotation(-lean, 3, "X")
    flood_mast(XMB(mast, M, (0, 0, 0)), XMB(lens, M, (0, 0, 0)), rnd)
    ob = mast.build("DECO_ruin_flood_1", loc=base, parent=root)
    ob2 = lens.build("FX_ruin_floodlens_1", loc=base, parent=root)
    fx.append(ob2.name)
    env.append(ob.name)
    mast2 = MB()
    a2 = math.radians(200.0)
    k2 = int((50.0 - 40.0) / 2.25)
    base2 = (50.0 * math.cos(a2), 50.0 * math.sin(a2), -20.0 + 2.0 * k2)
    M2 = Matrix.Rotation(a2 + math.pi / 2, 3, "Z")
    flood_mast(XMB(mast2, M2, (0, 0, 0)), None, rnd, broken=True)
    # its top half lying down the stand
    top_half = MB()
    th = XMB(top_half, Matrix.Rotation(a2 + math.pi / 2, 3, "Z") @ Matrix.Rotation(math.radians(-150), 3, "X"), (0, 0, 0))
    for i in range(4):
        x0, y0 = [(-0.7, -0.7), (0.7, -0.7), (0.7, 0.7), (-0.7, 0.7)][i]
        beam(th, (x0, y0, 0.0), (x0 * 0.7, y0 * 0.7, 11.0), 0.2, "5a5f66")
    for zz in (2.5, 5.0, 7.5, 10.0):
        s = 0.7 * (1 - 0.3 * zz / 11.0)
        for (p, q) in (((-s, -s), (s, -s)), ((s, -s), (s, s)), ((s, s), (-s, s)), ((-s, s), (-s, -s))):
            beam_t(th, (p[0], p[1], zz), (q[0], q[1], zz), 0.1, "4a4f57", 0.1)
    box(th, -1.4, 1.4, -0.4, 0.3, 11.0, 13.6, "2a2a2e")
    ob = mast2.build("DECO_ruin_flood_2", loc=base2, parent=root)
    env.append(ob.name)
    tb = (base2[0] - 14.0 * math.cos(a2) * 0.05, base2[1] - 14.0 * math.sin(a2) * 0.05, base2[2] + 13.0)
    ob = top_half.build("DECO_ruin_flood_2_top", loc=(base2[0] + 0.8 * math.cos(a2), base2[1] + 0.8 * math.sin(a2), base2[2] + 12.2), parent=root)
    env.append(ob.name)

    # the scoreboard over the north edge, on tall legs from the pitch, tipped a little
    sb = MB()
    glow = MB()
    sbz = 3.0
    Ms = Matrix.Rotation(math.pi, 3, "Z") @ Matrix.Rotation(math.radians(-5), 3, "X") @ Matrix.Rotation(math.radians(3), 3, "Y")
    scoreboard(XMB(sb, Ms, (0, 0, 0)), XMB(glow, Ms, (0, 0, 0)), rnd)
    ob = sb.build("DECO_ruin_scoreboard", loc=(0.0, 39.0, sbz), parent=root)
    env.append(ob.name)
    fx.append(glow.build("FX_ruin_screen", loc=(0.0, 39.0, sbz), parent=root).name)
    legs = MB()
    scoreboard_legs(XMB(legs, Matrix.Rotation(math.pi, 3, "Z"), (0, 0, 0)), sbz - PITCH_Z)
    ob = legs.build("DECO_ruin_scoreboard_legs", loc=(0.0, 39.0, sbz), parent=root)
    env.append(ob.name)

    # crow templates (cloned into flocks by the Unity builder, then removed) - parked under the pitch
    cp = crow_parts(rnd)
    cp["body"].build("FX_ruin_crow_body", loc=(0.0, 0.0, -40.0), parent=root)
    cp["wingL"].build("FX_ruin_crow_wingL", loc=(-0.09, 0.0, -39.96), parent=root)
    cp["wingR"].build("FX_ruin_crow_wingR", loc=(0.09, 0.0, -39.96), parent=root)

    # markers: centre, spawns (tiers: ring 19, theta 22.5, shifted 10 deg toward the diagonals), hill, smoke, crows
    SPAWN_TAB = [0, 180, 90, 270, 45, 225, 135, 315]
    TH, RS, SH = 22.5, 19.0, [10, 10, 10, 10, -10, -10, -10, -10]
    spawns = []
    for i, ad in enumerate(SPAWN_TAB):
        d = math.radians(TH + ad + SH[i])
        spawns.append((RS * math.cos(d), RS * math.sin(d), 0.3))
    mk("MK_ARENA_CENTER" + SUF, (0, 0, 0), parent=root)
    for i, (x, y, z) in enumerate(spawns, 1):
        mk("MK_SPAWN_%d%s" % (i, SUF), (x, y, z), face_dir_deg(-x, -y), parent=root)
    mk("MK_HILL" + SUF, (0, 0, TOP), 0.0, (HILL_R, 1, 1), parent=root)
    for i, s in enumerate(smokes, 1):
        mk("MK_RUIN_SMOKE_%d" % i, s, parent=root)
    mk("MK_RUIN_CROWS_1", (base[0] * 0.8, base[1] * 0.8, 24.0), parent=root)
    mk("MK_RUIN_CROWS_2", (0.0, 44.0, 16.0), parent=root)
    mk("MK_RUIN_CROWS_3", (-30.0, -38.0, 14.0), parent=root)

    # ------------------------------------------------ checks: everything inside +-72 m of the root
    worst = 0.0
    for o in bpy.data.objects:
        if o.type != "MESH":
            continue
        for v in o.data.vertices:
            w = o.matrix_world @ v.co
            worst = max(worst, abs(w.x), abs(w.y))
    if worst > ENV_LIM + 3.0:
        raise RuntimeError("geometry beyond the arena's 75 m: %.1f" % worst)
    if L._P["new"]:
        raise RuntimeError("new palette cells: %s" % L._P["new"])

    # save blend (palette untouched), export FBX the way export_fbx.py does
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND, compress=False)
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    bpy.ops.object.select_all(action="DESELECT")
    for o in bpy.data.objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.export_scene.fbx(filepath=OUT_FBX, use_selection=True, object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
        use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='AUTO')

    per, total = L.stats()
    def dims(name):
        o = bpy.data.objects[name]
        ws = [o.matrix_world @ v.co for v in o.data.vertices]
        return [round(max(p[i] for p in ws) - min(p[i] for p in ws), 3) for i in range(3)]
    parts = {
        "SumoRuinTerrace": {"objects": ["ROAD_tiers_floor"] + names["sect"], "dims_section_1": dims("SECT_ruin_1_floor")},
        "SumoRuinWreck": {"object": "BRK_wreck_1", "raw": dims("BRK_wreck_1"), "dims": [4.4, 2.0, 1.5], "tris": per.get("BRK_wreck_1")},
        "SumoRuinFloodlight": {"object": "DECO_ruin_flood_1", "raw": dims("DECO_ruin_flood_1"), "dims": [3, 3, 30], "tris": per.get("DECO_ruin_flood_1")},
        "SumoRuinScoreboard": {"object": "DECO_ruin_scoreboard", "raw": dims("DECO_ruin_scoreboard"), "dims": [14, 2, 7], "tris": per.get("DECO_ruin_scoreboard")},
        "SumoRuinBarrel": {"object": "SECT_ruin_1_barrel", "raw": dims("SECT_ruin_1_barrel"), "dims": [1, 1, 1.2], "tris": per.get("SECT_ruin_1_barrel")},
    }
    rep = {"fbx": OUT_FBX, "tris_total": total, "per_object": per, "parts": parts, "spawns": spawns, "rmax": H * math.sqrt(2),
           "top": TOP, "ramp_end": uend, "sections": names["sect"], "fx": fx, "brk": brk, "extent_m": round(worst, 2)}
    json.dump(rep, open(OUT_REP, "w"), indent=1)
    print("SUMORUIN_TRIS", total)
    print("SUMORUIN_PARTS", json.dumps(parts))

    if "render" in ARGS:
        render()

# ================================================================ previews (small, few samples)
def render():
    os.makedirs(OUT_REN, exist_ok=True)
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = 10
    try:
        sc.cycles.use_denoising = True
    except Exception:
        pass
    sc.render.resolution_x = 480
    sc.render.resolution_y = 360
    sc.render.image_settings.file_format = "PNG"
    sc.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("RuinWorld")
    w.use_nodes = True
    bg = w.node_tree.nodes["Background"]
    bg.inputs[0].default_value = (0.85, 0.5, 0.3, 1.0)
    bg.inputs[1].default_value = 0.7
    sc.world = w
    ld = bpy.data.lights.new("Sun", "SUN")
    ld.energy = 3.2
    ld.color = (1.0, 0.7, 0.45)
    ld.angle = 0.05
    sun = bpy.data.objects.new("Sun", ld)
    sc.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(62), 0, math.radians(-35))
    # emissive look for the FX meshes in the preview
    em = bpy.data.materials.new("Glow")
    em.use_nodes = True
    nt = em.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    e = nt.nodes.new("ShaderNodeEmission")
    e.inputs["Color"].default_value = (1.0, 0.55, 0.2, 1)
    e.inputs["Strength"].default_value = 4.0
    nt.links.new(e.outputs[0], out.inputs[0])
    for o in bpy.data.objects:
        if o.type == "MESH" and o.name.startswith("FX_") and "crow" not in o.name:
            o.data.materials.clear()
            o.data.materials.append(em)
    cd = bpy.data.cameras.new("Cam")
    cd.lens = 24
    cd.clip_end = 2000
    cam = bpy.data.objects.new("Cam", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam
    def shoot(name, loc, look, lens=24, only=None):
        for o in bpy.data.objects:
            if o.type == "MESH":
                o.hide_render = bool(only) and not any(o.name.startswith(p) for p in only)
        cd.lens = lens
        cam.location = loc
        cam.rotation_euler = (Vector(look) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = os.path.join(OUT_REN, "sumoruin_" + name + ".png")
        bpy.ops.render.render(write_still=True)
    shoot("overview", (52, -60, 42), (0, 0, -4), 22)
    shoot("arena", (30, -34, 18), (0, 0, 0), 24)
    shoot("player", (0, -27, 4.0), (0, 10, 2), 22)
    shoot("north", (-18, -12, 9), (0, 40, 6), 26)
    shoot("below", (0, -36, -14), (0, 0, -6), 22)
    shoot("ground", (16, 4, 1.2), (22, 22, 0.8), 28)
    sw = bpy.data.objects["BRK_wreck_1"].matrix_world.translation
    shoot("wreck", (sw.x - 5, sw.y - 6, 3.0), (sw.x, sw.y, 0.6), 35, only=["BRK_wreck_1"])
    shoot("barrel", (H - 4.0, H - 5.0, 2.6), (H - 1.5, H - 1.5, 1.7), 40, only=["SECT_ruin_1_barrel", "FX_ruin_flame_s1", "SECT_ruin_1_block"])
    fb = bpy.data.objects["DECO_ruin_flood_1"].matrix_world.translation
    shoot("flood", (fb.x - 22, fb.y - 26, fb.z + 16), (fb.x, fb.y, fb.z + 15), 30, only=["DECO_ruin_flood_1", "FX_ruin_floodlens_1"])
    shoot("scoreboard", (8, 22, 6), (0, 39, 6.5), 30, only=["DECO_ruin_scoreboard", "FX_ruin_screen", "DECO_ruin_scoreboard_legs"])
    shoot("section", (32, 6, 6), (16.5, 16.5, -0.5), 30, only=["SECT_ruin_1_"])

if __name__ == "__main__":
    main()
