
import sys, json
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Lobby\_build")
from track_lib2 import *
import track_lib2 as TL2
from sumo_lib import obox, person, cloud, circle, ringz, loft_out, palm, cbox
import kart as K

OUT = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Lobby\Lobby.blend"
HALF = 155.0
UP = (0, 0, 1)
POOL = (-115.0, -65.0, 72.5, 97.5)
PARK = (-125.0, -40.0, -125.0, -55.0)
BOWL_C = (-100.0, -110.0); BOWL_R = 12.0; BOWL_H = 14.0; BOWL_D = 3.0
FIELD = (70.0, 120.0, -140.0, -110.0)
SUMO_C = (0.0, -75.0); SUMO_R = 13.0; SUMO_H = 1.2

OBJS = {"ROAD": [], "SOLID": [], "COL": [], "DECO": [], "WATER": [], "BRK": []}
def add(mb, name, loc=(0, 0, 0)):
    o = mb.build(name, loc=loc)
    OBJS[name.split("_")[0]].append(o.name)
    return o

# ---------------------------------------------------------------- brk
def _bollard(mb):
    mb.box(-0.15, 0.15, -0.15, 0.15, 0, 0.9, "f5cc1a", top="1f1f24")
def _planter(mb):
    mb.box(-0.6, 0.6, -0.6, 0.6, 0, 0.6, "c66a3d", top="6e4330"); mb.box(-0.5, 0.5, -0.5, 0.5, 0.6, 1.2, "3f7a3a")
def _tree_small(mb):
    mb.box(-0.12, 0.12, -0.12, 0.12, 0, 1.2, "734d29")
    for k in range(3):
        r = 0.9 - 0.2 * k; z = 1.0 + 0.7 * k
        ring = [(r * math.cos(a), r * math.sin(a), z) for a in [2 * math.pi * q / 6 for q in range(6)]]
        for i in range(6): mb.face([ring[i], ring[(i + 1) % 6], (0, 0, z + 0.9)], "38853d" if k % 2 == 0 else "266b33", away=(0, 0, z))
        mb.face(ring, "1a5c28", hint=(0, 0, -1))
def _piece(mb):
    mb.box(-0.4, 0.4, -0.4, 0.4, 0, 0.8, "1f66d9"); mb.box(-0.2, 0.2, -0.2, 0.2, 0.8, 1.2, "f5cc1a")
BRK_BUILD.update(dict(bollard=_bollard, planter=_planter, tree_small=_tree_small, piece=_piece))
BRK_ALLOWED = ("lamp", "sign", "bench", "trash", "bollard", "fence", "barrier", "cone", "crate", "planter", "tree_small", "piece")
BRKS = []; BRKC = {}
def brk(kind, x, y, z=0.0, rot=0.0):
    assert kind in BRK_ALLOWED
    BRKC[kind] = BRKC.get(kind, 0) + 1
    mb = MB(); BRK_BUILD[kind](mb)
    o = mb.build("BRK_%s_%02d" % (kind, BRKC[kind]), loc=(x, y, z)); o.rotation_euler = (0, 0, rot)
    BRKS.append((o.name, x, y)); OBJS["BRK"].append(o.name)

# ---------------------------------------------------------------- helpers
def ramp(road, solid, axis, a_s, z_s, a_e, z_e, l0, l1, zbase, col, scol="9e9c94", front_base=None, front_dir=1, nseg=1, cols=None):
    m = (lambda a, l, z: (a, l, z)) if axis == "x" else (lambda a, l, z: (l, a, z))
    n_up = lambda a, l: (0, 0, 1)
    for k in range(nseg):
        t0, t1 = k / nseg, (k + 1) / nseg
        a0, a1 = a_s + (a_e - a_s) * t0, a_s + (a_e - a_s) * t1
        z0, z1 = z_s + (z_e - z_s) * t0, z_s + (z_e - z_s) * t1
        road.face([m(a0, l0, z0), m(a1, l0, z1), m(a1, l1, z1), m(a0, l1, z0)], (cols[k % len(cols)] if cols else col), hint=UP)
    for l, sgn in ((l0, -1), (l1, 1)):
        poly = [m(a_s, l, zbase), m(a_e, l, zbase), m(a_e, l, z_e), m(a_s, l, z_s)]
        h = (0, sgn, 0) if axis == "x" else (sgn, 0, 0)
        solid.face(poly, scol, hint=h)
    if front_base is not None:
        h = (front_dir, 0, 0) if axis == "x" else (0, front_dir, 0)
        solid.face([m(a_e, l0, front_base), m(a_e, l1, front_base), m(a_e, l1, z_e), m(a_e, l0, z_e)], scol, hint=h)

def sbox(mb, x0, x1, y0, y1, z0, z1, col, top=None, skip=()):
    """MB.box with selected faces left out ('+x','-x','+y','-y','+z','-z'): faces hidden against a neighbour."""
    c = ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)
    F = {"+z": ([(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], top or col),
         "-z": ([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], col),
         "+x": ([(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)], col),
         "-x": ([(x0, y0, z0), (x0, y1, z0), (x0, y1, z1), (x0, y0, z1)], col),
         "+y": ([(x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)], col),
         "-y": ([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], col)}
    for k, (pts, cc) in F.items():
        if k not in skip: mb.face(pts, cc, away=c)

def drop_faces(mb, pred):
    """Delete the faces of an MB whose (centre, normal) match pred: faces hidden behind / coplanar with another part."""
    import bmesh
    mb.bm.normal_update()
    bmesh.ops.delete(mb.bm, geom=[f for f in mb.bm.faces if pred(f.calc_center_median(), f.normal)], context="FACES_ONLY")

def union_slab(mb, rects, y0, y1, col, top=None, back=True):
    """Extrude the union of XZ rectangles (x0, z0, x1, z1) between y0..y1 as one shell (back=False: no +y face)."""
    xs = sorted(set(v for r in rects for v in (r[0], r[2]))); zs = sorted(set(v for r in rects for v in (r[1], r[3])))
    cov = set()
    for i in range(len(xs) - 1):
        for j in range(len(zs) - 1):
            cx, cz = (xs[i] + xs[i + 1]) / 2, (zs[j] + zs[j + 1]) / 2
            if any(r[0] < cx < r[2] and r[1] < cz < r[3] for r in rects): cov.add((i, j))
    for (i, j) in cov:
        xa, xb, za, zb = xs[i], xs[i + 1], zs[j], zs[j + 1]
        mb.face([(xa, y0, za), (xb, y0, za), (xb, y0, zb), (xa, y0, zb)], col, hint=(0, -1, 0))
        if back: mb.face([(xa, y1, za), (xb, y1, za), (xb, y1, zb), (xa, y1, zb)], col, hint=(0, 1, 0))
        if (i, j + 1) not in cov: mb.face([(xa, y0, zb), (xb, y0, zb), (xb, y1, zb), (xa, y1, zb)], top or col, hint=(0, 0, 1))
        if (i, j - 1) not in cov: mb.face([(xa, y0, za), (xb, y0, za), (xb, y1, za), (xa, y1, za)], col, hint=(0, 0, -1))
        if (i + 1, j) not in cov: mb.face([(xb, y0, za), (xb, y1, za), (xb, y1, zb), (xb, y0, zb)], col, hint=(1, 0, 0))
        if (i - 1, j) not in cov: mb.face([(xa, y0, za), (xa, y1, za), (xa, y1, zb), (xa, y0, zb)], col, hint=(-1, 0, 0))

def wallbox(mb, x0, x1, y0, y1, z0, z1, col, top=None):
    mb.box(x0, x1, y0, y1, z0, z1, col, top=top)

LETTERS = {
    "C": [(0, 0, 1.2, 7), (0, 5.8, 4.4, 7), (0, 0, 4.4, 1.2)],
    "A": [(0, 0, 1.2, 7), (3.2, 0, 4.4, 7), (0, 5.8, 4.4, 7), (0, 2.9, 4.4, 4.1)],
    "R": [(0, 0, 1.2, 7), (0, 5.8, 4.4, 7), (0, 2.9, 4.4, 4.1), (3.2, 4.1, 4.4, 5.8), (2.0, 1.5, 3.2, 2.9), (3.2, 0, 4.4, 1.5)],  # stepped leg: not an A
    "P": [(0, 0, 1.2, 7), (0, 5.8, 4.4, 7), (0, 2.9, 4.4, 4.1), (3.2, 4.1, 4.4, 5.8)],
    "T": [(0, 5.8, 4.4, 7), (1.6, 0, 2.8, 5.8)],
    "Y": [(0, 4.1, 1.2, 7), (3.2, 4.1, 4.4, 7), (0, 2.9, 4.4, 4.1), (1.6, 0, 2.8, 2.9)],
}

def build():
    L.new_scene()
    rnd = random.Random(7)
    # ================================================================ ground grid (ROAD_ chunks)
    X = sorted(set([-155, -125, -115, -114, -86, -65, -40, -30, -7, 7, 30, 67, 70, 120, 123, 155]))
    Y = sorted(set([-155, -140, -125, -124, -110, -96, -55, -30, -7, 7, 30, 72.5, 97.5, 155]))
    def cell_col(cx, cy, ix, iy):
        if abs(cx) < 30 and abs(cy) < 30: return "d9c79e" if (ix + iy) % 2 else "eae6dc"
        if abs(cx) < 7 or abs(cy) < 7: return "4d4d52"
        if PARK[0] <= cx <= PARK[1] and PARK[2] <= cy <= PARK[3]: return "8b8f93"
        if 67 <= cx <= 123 and FIELD[2] <= cy <= FIELD[3]: return "579940" if (ix + iy) % 2 else "6ead4d"
        return "8fc35a" if (ix + iy) % 2 else "6ead4d"
    chunks = {}
    for ix in range(len(X) - 1):
        for iy in range(len(Y) - 1):
            x0, x1, y0, y1 = X[ix], X[ix + 1], Y[iy], Y[iy + 1]
            cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
            if POOL[0] <= cx <= POOL[1] and POOL[2] <= cy <= POOL[3]: continue
            if abs(cx - BOWL_C[0]) < BOWL_H and abs(cy - BOWL_C[1]) < BOWL_H: continue
            key = (int((cx + 155) // 120), int((cy + 155) // 120))
            chunks.setdefault(key, MB()).face([(x0, y0, 0), (x1, y0, 0), (x1, y1, 0), (x0, y1, 0)], cell_col(cx, cy, ix, iy), hint=UP)
    for n, key in enumerate(sorted(chunks), 1): add(chunks[key], "ROAD_%03d" % n)

    # ================================================================ pool
    px0, px1, py0, py1 = POOL
    mb = MB(); mb.face([(px0, py0, -1.6), (px1, py0, -1.6), (px1, py1, -1.6), (px0, py1, -1.6)], "58a6b8", hint=UP); add(mb, "ROAD_pool_floor")
    mr, ms = MB(), MB()
    ramp(mr, ms, "x", -74.6, -1.6, -65.0, 0.0, 79.0, 93.0, -1.6, "f3e3a0", nseg=4, cols=["f3e3a0", "e6d3a8"])       # beach entrance 1:6
    ramp(mr, ms, "y", 82.1, -1.6, 72.5, 0.0, -101.0, -89.0, -1.6, "f3e3a0", nseg=4, cols=["f3e3a0", "e6d3a8"])      # south exit
    ramp(mr, ms, "y", 87.9, -1.6, 97.5, 0.0, -101.0, -89.0, -1.6, "f3e3a0", nseg=4, cols=["f3e3a0", "e6d3a8"])      # north exit
    ramp(mr, ms, "x", -124.4, 0.0, -115.0, 2.0, 79.0, 91.0, 0.0, "d91f1f", front_base=-1.6, front_dir=1, nseg=3, cols=["d91f1f", "f2f2ed"])  # jump
    add(mr, "ROAD_pool_ramps"); add(ms, "SOLID_pool_ramp_sides")
    mb = MB()   # pool walls (inner faces), skipping ramp spans
    def pw(a0, a1, axis, fixed, inward):
        if a1 - a0 < 0.01: return
        if axis == "x": mb.face([(a0, fixed, -1.6), (a1, fixed, -1.6), (a1, fixed, 0), (a0, fixed, 0)], "58a6b8", hint=(0, inward, 0))
        else: mb.face([(fixed, a0, -1.6), (fixed, a1, -1.6), (fixed, a1, 0), (fixed, a0, 0)], "58a6b8", hint=(inward, 0, 0))
    pw(px0, -101, "x", py0, 1); pw(-89, px1, "x", py0, 1); pw(px0, -101, "x", py1, -1); pw(-89, px1, "x", py1, -1)
    pw(py0, 79, "y", px0, 1); pw(91, py1, "y", px0, 1); pw(py0, 79, "y", px1, -1); pw(93, py1, "y", px1, -1)
    add(mb, "SOLID_pool_walls")
    mb = MB()   # 0.3 m stone kerb around the deck
    def ck(x0, x1, y0, y1): cbox(mb, x0, x1, y0, y1, 0, 0.3, "9e9c94", top_color="d9d9d3", ch=0.08)
    ck(px0, -101, py0 - 0.8, py0); ck(-89, px1, py0 - 0.8, py0); ck(px0, -101, py1, py1 + 0.8); ck(-89, px1, py1, py1 + 0.8)
    ck(px0 - 0.8, px0, py0 - 0.8, 79); ck(px0 - 0.8, px0, 91, py1 + 0.8); ck(px1, px1 + 0.8, py0 - 0.8, 79); ck(px1, px1 + 0.8, 93, py1 + 0.8)
    add(mb, "SOLID_pool_kerb")
    mb = MB(); mb.face([(px0, py0, -0.5), (px1, py0, -0.5), (px1, py1, -0.5), (px0, py1, -0.5)], "58a6b8", hint=UP); add(mb, "WATER_pool")
    mb = MB()   # pool decor (not on the ramps / exits)
    for x in list(range(-112, -104, 4)) + list(range(-86, -68, 4)):
        for y in (102.5, 107.0):
            obox(mb, x, y, 0.0, 0.5, 1.0, 0.0, 0.4, "f2f2ed", top="1f66d9")
        obox(mb, x + 2, 104.5, 0, 0.05, 0.05, 0, 2.4, "7a7f86"); obox(mb, x + 2, 104.5, 0, 1.6, 1.6, 2.4, 2.7, ["d91f1f", "f5cc1a", "1f66d9", "f2801a"][int(x) % 4])
    for x in range(-112, -68, 7):
        palm(mb, rnd, x, 112.0, 0.0, rnd.uniform(5, 7)); palm(mb, rnd, x + 3, 64.0, 0.0, rnd.uniform(5, 7))
    obox(mb, -80, 120, 0, 1.0, 4.0, 0, 7.0, "f5cc1a"); obox(mb, -80, 126, 0, 1.0, 3.0, 6.0, 7.0, "1f66d9"); obox(mb, -80, 131, 0, 1.0, 3.0, 4.5, 5.5, "d91f1f")
    add(mb, "DECO_pool_decor")

    # ================================================================ plaza: podium, sign
    mb = MB()
    for (y, h) in ((16.0, 1.6), (9.5, 1.0), (22.5, 0.6)):
        cbox(mb, -25, -19, y - 3, y + 3, 0, h, "f5cc1a" if h > 1.5 else ("c0c0c0" if h > 0.8 else "c66a3d"), top_color="f2f2ed", ch=0.1)
    add(mb, "SOLID_podium")
    mb = MB()
    mb.box(-26, 26, 23.0, 24.0, 5.2, 13.2, "1f47b8", top="f2f2ed")
    for sx in (-24.0, 0.0, 24.0): mb.box(sx - 1.0, sx + 1.0, 22.6, 24.4, 0, 5.2, "9e9c94")
    mb.box(-28, 28, 21.0, 26.0, 0, 1.0, "d9c79e", top="eae6dc")
    add(mb, "SOLID_sign_base")
    mb = MB(); x = -25.2
    for ch in "CAR PARTY":
        if ch != " ":
            col = {"C": "d91f1f", "A": "f5cc1a", "R": "1a8c40", "P": "f2801a", "T": "d91f1f", "Y": "f5cc1a"}[ch]
            # strokes overlap at the joints -> build the union on a cell grid (no coplanar duplicates, no hidden faces)
            union_slab(mb, [(x + a, 5.9 + b, x + c_, 5.9 + d_) for (a, b, c_, d_) in LETTERS[ch]], 22.0, 23.0, col, top="f2f2ed", back=False)   # back face lies on the sign board
        x += 5.6
    add(mb, "DECO_sign_letters")
    mb = MB()
    for (fx, fy) in ((-28, -28), (28, -28), (-28, 28), (28, 28), (-28, 0), (28, 0)):
        obox(mb, fx, fy, 0, 0.08, 0.08, 0, 10.0, "f2f2ed"); obox(mb, fx + 1.1, fy, 0, 1.1, 0.03, 7.5, 9.5, ["d91f1f", "1f47b8", "f5cc1a", "1a8c40", "f2801a", "5a4a7a"][int(fx + fy) % 6])
    add(mb, "DECO_plaza_flags")

    # ================================================================ stunt park
    mr, ms = MB(), MB()
    ramp(mr, ms, "x", -105.7, 0.0, -100.0, 0.8, -71.0, -59.0, 0.0, "f2801a", nseg=3, cols=["f2801a", "f5cc1a"])
    ramp(mr, ms, "x", -107.5, 0.0, -100.0, 1.6, -83.0, -71.0 + 0.0, 0.0, "d91f1f", nseg=3, cols=["d91f1f", "f2f2ed"], front_base=0.0, front_dir=1)
    # ramp A front face as well
    ms.face([(-100, -71, 0), (-100, -59, 0), (-100, -59, 0.8), (-100, -71, 0.8)], "9e9c94", hint=(1, 0, 0))
    # quarter pipe (curved) at the south edge, deck behind it
    qx0, qx1, qy0 = -80.0, -56.0, -112.0
    Rq = 5.5; phi = math.acos(1 - 4.0 / Rq); NQ = 8
    prof = [(qy0 - Rq * math.sin(phi * k / NQ), Rq * (1 - math.cos(phi * k / NQ))) for k in range(NQ + 1)]
    for k in range(NQ):
        (ya, za), (yb, zb) = prof[k], prof[k + 1]
        mr.face([(qx0, ya, za), (qx0, yb, zb), (qx1, yb, zb), (qx1, ya, za)], "8b8f93" if k % 2 else "a6adb8", hint=UP)
    ytop = prof[-1][0]
    mr.face([(qx0, ytop, 4.0), (qx0, -123.0, 4.0), (qx1, -123.0, 4.0), (qx1, ytop, 4.0)], "f2801a", hint=UP)
    for x, sgn in ((qx0, -1), (qx1, 1)):
        poly = [(x, qy0, 0)] + [(x, y, z) for (y, z) in prof[1:]] + [(x, -123.0, 4.0), (x, -123.0, 0)]
        ms.face(poly, "9e9c94", hint=(sgn, 0, 0))
    ms.face([(qx0, -123.0, 0), (qx1, -123.0, 0), (qx1, -123.0, 4.0), (qx0, -123.0, 4.0)], "9e9c94", hint=(0, 1, 0))
    ms.face([(qx0, -123.0, 0), (qx1, -123.0, 0), (qx1, -123.0, 4.0), (qx0, -123.0, 4.0)], "9e9c94", hint=(0, -1, 0)) if False else None
    add(mr, "ROAD_park_ramps"); add(ms, "SOLID_park_ramp_sides")
    # bowl (depth 3, smooth edge) + flat apron up to the square hole of the ground grid
    mb = MB(); NB = 48; cx, cy = BOWL_C
    rs = [0.0, 2.0, 4.0, 6.0, 8.0, 10.0, BOWL_R]
    zb = lambda r: -BOWL_D * math.cos(math.pi * r / (2 * BOWL_R)) ** 2
    for k in range(len(rs) - 1):
        for i in range(NB):
            a0, a1 = 2 * math.pi * i / NB, 2 * math.pi * (i + 1) / NB
            def P(r, a): return (cx + r * math.cos(a), cy + r * math.sin(a), zb(r))
            col = "6f7f95" if (i // 3) % 2 == 0 else "8b8f93"
            if rs[k] == 0: mb.face([P(0, a0), P(rs[k + 1], a0), P(rs[k + 1], a1)], col, hint=UP)
            else: mb.face([P(rs[k], a0), P(rs[k + 1], a0), P(rs[k + 1], a1), P(rs[k], a1)], col, hint=UP)
    for i in range(NB):
        a0, a1 = 2 * math.pi * i / NB, 2 * math.pi * (i + 1) / NB
        sq = lambda a: (cx + BOWL_H * math.cos(a) / max(abs(math.cos(a)), abs(math.sin(a))), cy + BOWL_H * math.sin(a) / max(abs(math.cos(a)), abs(math.sin(a))), 0.0)
        mb.face([(cx + BOWL_R * math.cos(a0), cy + BOWL_R * math.sin(a0), 0.0), sq(a0), sq(a1), (cx + BOWL_R * math.cos(a1), cy + BOWL_R * math.sin(a1), 0.0)], "8b8f93", hint=UP)
    add(mb, "ROAD_park_bowl")
    mb = MB()   # containers + bus blocks (jumpable)
    for (x, y, c, lvl) in ((-48, -92, "d91f1f", 1), (-48, -104, "1f47b8", 2), (-48, -116, "f5cc1a", 1)):
        mb.box(x - 1.3, x + 1.3, y - 6.0, y + 6.0, 0, 2.6, c); 
        if lvl == 2: mb.box(x - 1.3, x + 1.3, y - 6.0, y + 6.0, 2.6, 5.2, "1a8c40")
    mb.box(-60, -49.5, -91.2, -88.8, 0.0, 3.2, "f5cc1a", top="f2f2ed")
    add(mb, "SOLID_park_blocks")

    # ================================================================ ball field (walls, goals)
    fx0, fx1, fy0, fy1 = FIELD
    mb = MB()
    segs = [[(75, -140), (98, -140)], [(110, -140), (115, -140), (120, -135), (120, -124)], [(120, -116), (120, -115), (115, -110), (92, -110)],
            [(80, -110), (75, -110), (70, -115), (70, -116)], [(70, -124), (70, -135), (75, -140)]]
    segs[2] = [(120, -116), (120, -115), (115, -110), (92, -110)]
    segs[3] = [(80, -110), (75, -110), (70, -115), (70, -116)]
    # the goal posts (y -124.6..-124.2 / -115.8..-115.4) sit in the wall ends with their field-side face in the wall's
    # inner plane: split the wall there and leave out the wall face behind each post (the post face shows instead)
    POSTS = ((-124.6, -124.2), (-115.8, -115.4))
    segs[1] = segs[1][:-1] + [(120, -124.6), (120, -124.2), (120, -124)]
    segs[2] = [(120, -116), (120, -115.8), (120, -115.4)] + segs[2][1:]
    segs[3] = segs[3][:-1] + [(70, -115.4), (70, -115.8), (70, -116)]
    segs[4] = [(70, -124), (70, -124.2), (70, -124.6)] + segs[4][1:]
    for P in segs: L.wall_strip(mb, P, 0.6, [(0, 1.5, lambda x, y: "6ead4d")], [(0, 1.5, lambda x, y: "1a8c40")], lambda x, y: "f2f2ed", lambda x, y: "f2f2ed")
    drop_faces(mb, lambda c, n: abs(n.z) < 0.1 and min(abs(c.x - 120.0), abs(c.x - 70.0)) < 1e-3 and any(a < c.y < b for a, b in POSTS))
    add(mb, "SOLID_field_walls")
    mb = MB()
    for (a, b_, y) in ((98, 110, -140.8), (80, 92, -110.8)):
        cbox(mb, a, b_, y - 0.6, y + 0.6, 0, 0.4, "f5cc1a", top_color="1f1f24", ch=0.1)
    add(mb, "SOLID_field_thresholds")
    for nm, xm, sgn, col in (("red", 70.0, -1, "d91f1f"), ("blue", 120.0, 1, "1f47b8")):
        mb = MB(); xb = xm + sgn * 3.0
        a, b_ = sorted((xm, xb + sgn * 0.4))
        X0, X1 = min(xm, xb) - (0.4 if sgn < 0 else 0), max(xm, xb) + (0.4 if sgn > 0 else 0)
        for yy in (-124.4, -115.6): mb.box(X0, X1, yy - 0.2, yy + 0.2, 0, 3.4, col)
        # crossbar + back panel span only the gap between the posts (they used to run into the posts -> coplanar tops/ends)
        yi0, yi1 = -124.4 + 0.2, -115.6 - 0.2
        bx0, bx1 = sorted((xb, xb + sgn * 0.4)); ci0, ci1 = sorted((xm, xb))
        sbox(mb, ci0, ci1, yi0, yi1, 3.0, 3.4, col, skip=("+y", "-y", "+x" if sgn > 0 else "-x"))
        sbox(mb, bx0, bx1, yi0, yi1, 0, 3.4, col, skip=("+y", "-y"))
        add(mb, "SOLID_goal_%s" % nm)
    # ================================================================ sumo ring
    sx, sy = SUMO_C
    pts = []
    chord = math.sqrt(SUMO_R ** 2 - 25.0)
    a_lim = math.degrees(math.asin(5.0 / SUMO_R))
    arcN = 18
    def arcpts(a0, a1):
        return [(sx + SUMO_R * math.cos(math.radians(a0 + (a1 - a0) * k / arcN)), sy + SUMO_R * math.sin(math.radians(a0 + (a1 - a0) * k / arcN))) for k in range(arcN + 1)]
    top = [(sx + chord, sy + 5.0)] + arcpts(a_lim, 180 - a_lim) + [(sx - chord, sy + 5.0), (sx - chord, sy - 5.0)] + arcpts(180 + a_lim, 360 - a_lim) + [(sx + chord, sy - 5.0)]
    mr, ms = MB(), MB()
    mr.face([(x, y, SUMO_H) for x, y in top], "f2f2ed", hint=UP)
    for arc_ in (arcpts(a_lim, 180 - a_lim), arcpts(180 + a_lim, 360 - a_lim)):
        for k in range(len(arc_) - 1):
            ms.face([(arc_[k][0], arc_[k][1], 0), (arc_[k + 1][0], arc_[k + 1][1], 0), (arc_[k + 1][0], arc_[k + 1][1], SUMO_H), (arc_[k][0], arc_[k][1], SUMO_H)], "d91f1f" if k % 2 else "f2f2ed", away=(sx, sy, 0.6))
    for side in (1, -1):
        # ramp (plateau from chord to R+0.0, slope 7 m)
        xa, xb = sx + side * chord, sx + side * (SUMO_R + 0.0)
        xc = sx + side * (SUMO_R + 7.0)
        for (xs_, xe_, zs_, ze_, cc) in ((xa, xb, SUMO_H, SUMO_H, "f2f2ed"), (xb, xc, SUMO_H, 0.0, "f5cc1a")):
            mr.face([(xs_, sy - 5, zs_), (xe_, sy - 5, ze_), (xe_, sy + 5, ze_), (xs_, sy + 5, zs_)], cc, hint=UP)
        for yy, sg in ((sy - 5, -1), (sy + 5, 1)):
            ms.face([(xa, yy, 0), (xc, yy, 0), (xb, yy, SUMO_H), (xa, yy, SUMO_H)] if False else [(xa, yy, 0), (xc, yy, 0), (xb, yy, SUMO_H), (xa, yy, SUMO_H)], "9e9c94", hint=(0, sg, 0))
    add(mr, "ROAD_sumo"); add(ms, "SOLID_sumo_sides")
    mb = MB()
    for i in range(48):
        a0, a1 = 2 * math.pi * i / 48, 2 * math.pi * (i + 1) / 48
        ok = lambda a: not (abs(math.sin(a)) * SUMO_R < 5.2 and abs(math.cos(a)) * SUMO_R > 5)
        if not (ok(a0) and ok(a1)): continue
        r0, r1 = SUMO_R - 0.9, SUMO_R - 0.1
        mb.face([(sx + r0 * math.cos(a0), sy + r0 * math.sin(a0), SUMO_H + 0.012), (sx + r1 * math.cos(a0), sy + r1 * math.sin(a0), SUMO_H + 0.012),
                 (sx + r1 * math.cos(a1), sy + r1 * math.sin(a1), SUMO_H + 0.012), (sx + r0 * math.cos(a1), sy + r0 * math.sin(a1), SUMO_H + 0.012)], "d91f1f" if i % 2 else "f2f2ed", hint=UP)
    add(mb, "DECO_sumo_edge")
    return rnd

if __name__ == "__main__":
    build_part1 = build
