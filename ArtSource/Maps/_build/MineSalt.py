# -*- coding: utf-8 -*-
# MineSalt.py - MAYIN TARLASI: Tuz Golu (kod arenasi parcalari, FBX)
# Calistir: blender -b --factory-startup --python ArtSource/Maps/_build/MineSalt.py
# Cikti:
#   Assets/_Game/Art/Resources/Party/MineSalt*.fbx
#   ArtSource/Maps/MineSalt.blend
#   ArtSource/Maps/_build/MineSalt_report.json
# Yardimcilar ve palet ArtSource/Party/_build/build_bomb_factory.py'den: renkler sehir paletinin en yakin hucresine oturur.
# Olculer (X, Y, Z) = Unity'de kutunun (x, z, y) boyutu. Ucus parcalari kodda kanat mentesesinden sallanir (MineSaltRig).
# Kural: ayni duzlemde ust uste binen yuz yok; on yuzler kod tarafinda da zeminin birkac cm ustunde.
import bpy, math, os, sys, json, random

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.abspath(os.path.join(HERE, "..", "..", "Party", "_build")))
import build_bomb_factory as F  # noqa: E402

A = F.A
b2, cyl, pprism, beam = F.b2, F.cyl, F.pprism, F.beam

C = {
    "salt": "#F0ECE0", "salt2": "#EDEDEB", "salt3": "#EAE6DC", "salt4": "#F4ECD8", "peach": "#FADBBD", "salt_d": "#D8D1BE",
    "salt_dd": "#BDB5A2", "crack": "#8D8770", "crack2": "#A89F8C", "mud": "#8C8578",
    "pink": "#F0B8C0", "rose": "#D64C6B", "ink": "#121214", "bone": "#E8E4D4", "beak": "#2A2A2A", "leg": "#C46A45",
    "shimmer": "#BFEAFA", "hill": "#8A8270", "hill2": "#6F7F95", "hill3": "#9E9C94", "white": "#F2F2F7",
}


def clip_half(poly, px, py, nx, ny):
    """Keeps the part of poly on the side of (px,py) the normal (nx,ny) points away from."""
    out = []
    n = len(poly)
    for i in range(n):
        a, b = poly[i], poly[(i + 1) % n]
        da = (a[0] - px) * nx + (a[1] - py) * ny
        db = (b[0] - px) * nx + (b[1] - py) * ny
        if da <= 0:
            out.append(a)
        if (da <= 0) != (db <= 0):
            t = da / (da - db)
            out.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t))
    return out


def voronoi(seeds, x0, x1, y0, y1, gap):
    """A polygon per seed in the box, each pulled gap/2 back from its neighbours and the box's edge."""
    h = gap / 2
    cells = []
    for i, s in enumerate(seeds):
        p = [(x0 + h, y0 + h), (x1 - h, y0 + h), (x1 - h, y1 - h), (x0 + h, y1 - h)]
        for j, o in enumerate(seeds):
            if i == j or not p:
                continue
            dx, dy = o[0] - s[0], o[1] - s[1]
            d = math.hypot(dx, dy)
            nx, ny = dx / d, dy / d
            p = clip_half(p, (s[0] + o[0]) / 2 - nx * h, (s[1] + o[1]) / 2 - ny * h, nx, ny)
        if len(p) >= 3:
            cells.append(p)
    return cells


def crust(mb, seed):
    """A 5 x 5 m square of salt crust: pale polygon plates over a dark crack floor. The plates stay inside the square by
    half a crack, so laid side by side the squares' edges are cracks too, and any quarter turn fits. No sides to the
    plates (3 cm up, never seen); no bottom: the floor quad is the part's lowest face."""
    rng = random.Random(seed)
    seeds = []
    for i in range(4):
        for j in range(4):
            seeds.append((-2.5 + (i + 0.5 + rng.uniform(-0.32, 0.32)) * 1.25, -2.5 + (j + 0.5 + rng.uniform(-0.32, 0.32)) * 1.25))
    tones = ["salt", "salt", "salt2", "salt3", "salt4", "salt4", "peach"]
    for k, p in enumerate(voronoi(seeds, -2.5, 2.5, -2.5, 2.5, 0.12)):
        mb.face([(q[0], q[1], 0.03) for q in F.ccw(p)], C[rng.choice(tones)], hint=(0, 0, 1))
    mb.face([(-2.5, -2.5, 0), (2.5, -2.5, 0), (2.5, 2.5, 0), (-2.5, 2.5, 0)], C["crack"], hint=(0, 0, 1))


def cell_a(mb):
    crust(mb, 11)


def cell_b(mb):
    crust(mb, 47)


def rough_block(mb, x0, x1, y0, y1, z0, z1, col, rng, top=None, j=0.05):
    """A hand-cut salt block: its eight corners a little off square, no bottom (it sits on the course below)."""
    def jit():
        return rng.uniform(-j, j)
    lo = [(x0 + jit(), y0 + jit(), z0), (x1 + jit(), y0 + jit(), z0), (x1 + jit(), y1 + jit(), z0), (x0 + jit(), y1 + jit(), z0)]
    hi = [(x0 + j + jit(), y0 + j + jit(), z1), (x1 - j + jit(), y0 + j + jit(), z1), (x1 - j + jit(), y1 - j + jit(), z1), (x0 + j + jit(), y1 - j + jit(), z1)]
    c = ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)
    for i in range(4):
        k = (i + 1) % 4
        mb.face([lo[i], lo[k], hi[k], hi[i]], col, away=c)
    mb.face(hi, top or col, hint=(0, 0, 1))


def crystal(mb, x, y, z0, h, r, col, rng):
    n = 4
    a0 = rng.uniform(0, 6.28)
    tip = (x + rng.uniform(-0.1, 0.1), y + rng.uniform(-0.1, 0.1), z0 + h)
    ring = [(x + r * math.cos(a0 + 6.283 * i / n), y + r * math.sin(a0 + 6.283 * i / n), z0) for i in range(n)]
    c = (x, y, z0 + h * 0.3)
    for i in range(n):
        mb.face([ring[i], ring[(i + 1) % n], tip], col, away=c)


def wall(mb):
    """10 m of salt blocks, 2 m thick, along Y. It stands 2.6 m above the floor and 2.5 m below it (a mud footing, so a
    crater beside it shows no gap under it). Three courses over a dark core."""
    rng = random.Random(5)
    # The footing: the sides only, below the crust.
    mud = C["mud"]
    mb.face([(-1, -5, -2.5), (-1, 5, -2.5), (-1, 5, -0.02), (-1, -5, -0.02)], mud, hint=(-1, 0, 0))
    mb.face([(1, -5, -2.5), (1, 5, -2.5), (1, 5, -0.02), (1, -5, -0.02)], mud, hint=(1, 0, 0))
    # A dark core in the grooves, set well back, so no light shows between the blocks.
    b2(mb, -0.8, 0.8, -4.9, 4.9, -0.02, 2.0, C["salt_dd"], skip=("-z", "+z"))
    courses = [(-0.02, 0.92, [0.0, 3.1, 6.6, 10.0], 1.0), (0.92, 1.72, [0.0, 1.9, 5.3, 8.4, 10.0], 0.96), (1.72, 2.3, [0.0, 3.6, 7.0, 10.0], 0.91)]
    tones = ["salt", "salt3", "salt4", "salt_d", "salt2"]
    for ci, (z0, z1, cuts, half) in enumerate(courses):
        for i in range(len(cuts) - 1):
            y0, y1 = -5 + cuts[i] + 0.04, -5 + cuts[i + 1] - 0.04
            if i == 0:
                y0 = -5.0
            if i == len(cuts) - 2:
                y1 = 5.0
            rough_block(mb, -half, half, y0, y1, z0, z1, C[tones[(ci * 2 + i) % len(tones)]], rng, j=0.04)
    # Salt crystals along the top.
    for k in range(22):
        crystal(mb, rng.uniform(-0.6, 0.6), -4.6 + k * 0.44, 2.24, rng.uniform(0.14, 0.34) if k else 0.36, rng.uniform(0.1, 0.2), C[["salt4", "salt", "salt2"][k % 3]], rng)


def ell(mb, cx, cy, cz, rx, ry, rz, col, nu=8, nv=4):
    """A low-poly ellipsoid (long axis any)."""
    rings = []
    for j in range(1, nv):
        t = math.pi * j / nv
        rings.append([(cx + rx * math.sin(t) * math.cos(6.2832 * i / nu), cy + ry * math.sin(t) * math.sin(6.2832 * i / nu), cz + rz * math.cos(t)) for i in range(nu)])
    top, bot = (cx, cy, cz + rz), (cx, cy, cz - rz)
    c = (cx, cy, cz)
    for i in range(nu):
        k = (i + 1) % nu
        mb.face([top, rings[0][i], rings[0][k]], col, away=c)
        mb.face([bot, rings[-1][k], rings[-1][i]], col, away=c)
    for j in range(len(rings) - 1):
        for i in range(nu):
            k = (i + 1) % nu
            mb.face([rings[j][i], rings[j + 1][i], rings[j + 1][k], rings[j][k]], col, away=c)


def tube(mb, pts, w, col):
    """A square tube along a bent line, one skin: the rings mitred at the bends, so its pieces never lie over each other."""
    from mathutils import Vector
    P = [Vector(p) for p in pts]
    rings = []
    for i, p in enumerate(P):
        t = (P[min(i + 1, len(P) - 1)] - P[max(i - 1, 0)]).normalized()
        ref = Vector((1, 0, 0)) if abs(t.x) < 0.9 else Vector((0, 0, 1))
        u = t.cross(ref).normalized() * (w / 2)
        v = t.cross(u).normalized() * (w / 2)
        rings.append([p + u + v, p - u + v, p - u - v, p + u - v])
    for i in range(len(P) - 1):
        c = tuple((P[i] + P[i + 1]) / 2)
        for k in range(4):
            n = (k + 1) % 4
            mb.face([tuple(rings[i][k]), tuple(rings[i][n]), tuple(rings[i + 1][n]), tuple(rings[i + 1][k])], col, away=c)
    mb.face([tuple(q) for q in rings[0]], col, away=tuple(P[1]))
    mb.face([tuple(q) for q in rings[-1]], col, away=tuple(P[-2]))


def flamingo(mb):
    """Standing, on one leg, head to +Y: 3 m tall, half as big again as life, to read from behind a wall 20 m off."""
    # Legs: the standing one, the other folded up.
    tube(mb, [(0.06, 0.0, 0.0), (0.06, 0.02, 0.72), (0.05, -0.02, 1.42)], 0.07, C["leg"])
    tube(mb, [(-0.1, -0.02, 1.42), (-0.14, -0.3, 1.02), (-0.1, 0.02, 0.86)], 0.07, C["leg"])
    b2(mb, -0.09, 0.2, -0.12, 0.28, 0.0, 0.04, C["leg"], skip=("-z",))
    # Body and folded wings, the tail's dark feathers.
    ell(mb, 0, -0.1, 1.74, 0.36, 0.62, 0.36, C["pink"])
    ell(mb, -0.3, -0.16, 1.8, 0.14, 0.52, 0.24, C["rose"], nu=6, nv=3)
    ell(mb, 0.3, -0.16, 1.8, 0.14, 0.52, 0.24, C["rose"], nu=6, nv=3)
    ell(mb, 0, -0.68, 1.78, 0.14, 0.2, 0.09, C["ink"], nu=6, nv=3)
    # The neck, an S; the head, the bent black-tipped bill.
    tube(mb, [(0, 0.38, 1.9), (0, 0.6, 2.14), (0, 0.48, 2.42), (0, 0.42, 2.66), (0, 0.52, 2.86)], 0.13, C["pink"])
    ell(mb, 0, 0.56, 2.88, 0.1, 0.13, 0.1, C["pink"], nu=6, nv=3)
    tube(mb, [(0, 0.66, 2.9), (0, 0.76, 2.86)], 0.07, C["bone"])
    tube(mb, [(0, 0.76, 2.86), (0, 0.8, 2.76)], 0.05, C["beak"])
    ell(mb, 0.09, 0.6, 2.93, 0.012, 0.02, 0.02, C["ink"], nu=4, nv=2)
    ell(mb, -0.09, 0.6, 2.93, 0.012, 0.02, 0.02, C["ink"], nu=4, nv=2)
    # One feather lifted at the top of the head, so the part reaches its 3 m.
    tube(mb, [(0, 0.54, 2.95), (0, 0.5, 3.0)], 0.04, C["pink"])


def flamingo_fly(mb):
    """In flight, the body alone: neck straight out to +Y, legs straight back. The wings are separate parts."""
    ell(mb, 0, 0, 0, 0.34, 0.62, 0.3, C["pink"])
    tube(mb, [(0, 0.5, 0.05), (0, 1.15, 0.08), (0, 1.75, 0.06)], 0.13, C["pink"])
    ell(mb, 0, 1.82, 0.06, 0.1, 0.13, 0.1, C["pink"], nu=6, nv=3)
    tube(mb, [(0, 1.92, 0.07), (0, 2.02, 0.03)], 0.07, C["bone"])
    tube(mb, [(0, 2.02, 0.03), (0, 2.1, -0.06)], 0.05, C["beak"])
    ell(mb, 0, -0.68, 0.02, 0.13, 0.2, 0.08, C["ink"], nu=6, nv=3)
    for s in (-0.09, 0.09):
        tube(mb, [(s, -0.5, -0.1), (s, -1.3, -0.14), (s, -2.05, -0.12)], 0.06, C["leg"])
    b2(mb, -0.14, 0.14, -2.1, -2.0, -0.17, -0.07, C["leg"])


def wing(mb):
    """One wing, the shoulder at -X, the tip at +X: the pink, then the rose, then the black flight feathers."""
    def panel(pts, z0, z1, col):
        pprism(mb, pts, z0, z1, col)
    panel([(-1.1, -0.34), (-0.25, -0.5), (-0.25, 0.32), (-1.1, 0.34)], 0.0, 0.05, C["pink"])
    panel([(-0.23, -0.5), (0.45, -0.46), (0.45, 0.2), (-0.23, 0.32)], 0.04, 0.09, C["rose"])
    panel([(0.47, -0.46), (0.82, -0.42), (0.86, 0.04), (0.47, 0.2)], 0.07, 0.12, C["ink"])
    panel([(0.84, -0.3), (1.1, -0.2), (1.02, -0.02), (0.84, 0.0)], 0.11, 0.16, C["ink"])


def shimmer(mb):
    """Heat over the crust: five wavy ribbons one above the other, an unmoving shape the code breathes and fades. Thin
    sheets; the material is set in code (see-through, both sides), the colour here only keeps the UV on a real cell."""
    rng = random.Random(9)
    n = 16
    for k in range(5):
        z = -2.0 + k * 0.92
        h = 0.1 + 0.06 * rng.random()
        phase, amp, freq = rng.uniform(0, 6.28), 0.2, 1.8 + k * 0.35
        pts = []
        for i in range(n + 1):
            x = -15 + 30.0 * i / n
            w = phase + freq * i / n * 6.283
            pts.append((x, 0.2 * math.sin(w * 1.3), z + amp * math.sin(w)))
        for i in range(n):
            a, b = pts[i], pts[i + 1]
            mb.face([(a[0], a[1], a[2] - h), (b[0], b[1], b[2] - h), (b[0], b[1], b[2] + h), (a[0], a[1], a[2] + h)], C["shimmer"], hint=(0, -1, 0))
    # The shape's full box: one thin tick at each extreme, so the part fits its dims whatever the waves did.
    mb.face([(-15, -0.2, -2.0), (-14.8, -0.2, -2.0), (-14.8, -0.2, -1.9), (-15, -0.2, -1.9)], C["shimmer"], hint=(0, -1, 0))
    mb.face([(14.8, 0.2, 1.9), (15, 0.2, 1.9), (15, 0.2, 2.0), (14.8, 0.2, 2.0)], C["shimmer"], hint=(0, -1, 0))


def mound(mb):
    """A harvested heap of salt: a raked, rough cone with a smaller one against it. No bottom."""
    rng = random.Random(3)

    def heap(cx, cy, rx, ry, h, tones):
        n = 12
        rings = []
        lv = [(1.0, 0.0), (0.72, 0.42), (0.4, 0.78), (0.14, 0.97)]
        for li, (fr, fz) in enumerate(lv):
            ring = []
            for i in range(n):
                t = 6.2832 * i / n
                rr = fr * (1.0 + (rng.uniform(-0.07, 0.07) if li else rng.uniform(-0.03, 0.03)))
                ring.append((cx + rx * rr * math.cos(t), cy + ry * rr * math.sin(t), h * fz))
            rings.append(ring)
        c = (cx, cy, h * 0.3)
        for li in range(len(rings) - 1):
            for i in range(n):
                k = (i + 1) % n
                mb.face([rings[li][i], rings[li][k], rings[li + 1][k], rings[li + 1][i]], C[tones[(li + i) % len(tones)]], away=c)
        top = (cx, cy, h)
        for i in range(n):
            mb.face([rings[-1][i], rings[-1][(i + 1) % n], top], C["salt"], away=c)
    heap(-1.6, 0.3, 6.3, 5.6, 6.0, ["salt", "salt3", "salt4", "salt"])
    heap(5.0, -2.2, 3.0, 3.6, 2.9, ["salt4", "salt", "salt3"])


def gate(mb, cols, pattern):
    """A gate over the track, the track running along Y: two pylons of salt blocks over the walls, a banner between."""
    rng = random.Random(21)
    for s in (-1, 1):
        x0, x1 = (20.0, 23.0) if s > 0 else (-23.0, -20.0)
        z = 0.0
        hs = [2.3, 2.2, 2.1, 1.7]
        for i, dz in enumerate(hs):
            ins = 0.1 * i
            rough_block(mb, x0 + ins, x1 - ins, -1.2 + ins, 1.2 - ins, z, z + dz, C[["salt", "salt3", "salt4", "salt"][i]], rng, j=0.04)
            z += dz
        crystal(mb, (x0 + x1) / 2, -0.3, z - 0.02, 0.7, 0.34, C["salt4"], rng)
        crystal(mb, (x0 + x1) / 2 + 0.4, 0.3, z - 0.02, 0.45, 0.28, C["salt_d"], rng)
        # A low buttress outwards, so the part's width is the whole 48 m.
        rough_block(mb, 23.0 if s > 0 else -24.0, 24.0 if s > 0 else -23.0, -0.8, 0.8, 0.0, 1.6, C["salt_d"], rng, j=0.03)
    # The banner: a box in cells, front and back; rails along its top and bottom.
    z0, z1, ya, yb = 5.9, 7.7, -0.22, 0.22
    n = 16
    w = 40.0 / n
    h = (z1 - z0) / 2
    for i in range(n):
        for j in range(2):
            col = cols[pattern(i, j)]
            xa, xb = -20 + i * w, -20 + (i + 1) * w
            za, zb = z0 + j * h, z0 + (j + 1) * h
            mb.face([(xa, ya, za), (xb, ya, za), (xb, ya, zb), (xa, ya, zb)], col, hint=(0, -1, 0))
            mb.face([(xa, yb, za), (xb, yb, za), (xb, yb, zb), (xa, yb, zb)], col, hint=(0, 1, 0))
    b2(mb, -20, 20, ya - 0.08, yb + 0.08, z1, z1 + 0.2, C["salt_d"])
    b2(mb, -20, 20, ya - 0.08, yb + 0.08, z0 - 0.2, z0, C["salt_d"])


def gate_start(mb):
    gate(mb, [C["rose"], C["white"]], lambda i, j: (i // 2) % 2)


def gate_finish(mb):
    gate(mb, [C["ink"], C["white"]], lambda i, j: (i + j) % 2)


def far_hills(mb):
    """The lake's far shore, a low ring of bare hills 850 to 1000 m out, seen through the haze: faces inwards and over."""
    rng = random.Random(77)
    n = 48
    ro, ri = 1000.0, 850.0
    hs = [rng.uniform(26, 62) for _ in range(n)]
    hs[0] = 70.0
    mids = [(ri + ro) / 2 + rng.uniform(-30, 30) for _ in range(n)]
    tones = ["hill", "hill2", "hill3", "hill", "hill2"]
    for i in range(n):
        k = (i + 1) % n
        t0, t1 = 6.28318530718 * i / n, 6.28318530718 * k / n
        c0, s0, c1, s1 = math.cos(t0), math.sin(t0), math.cos(t1), math.sin(t1)
        col = C[tones[i % len(tones)]]
        col2 = F.shade(col, 0.86)
        # The inner slope, then the slope behind the ridge.
        mb.face([(ri * c0, ri * s0, 0), (ri * c1, ri * s1, 0), (mids[k] * c1, mids[k] * s1, hs[k]), (mids[i] * c0, mids[i] * s0, hs[i])], col, away=(0, 0, 1500))
        mb.face([(mids[i] * c0, mids[i] * s0, hs[i]), (mids[k] * c1, mids[k] * s1, hs[k]), (ro * c1, ro * s1, 0), (ro * c0, ro * s0, 0)], col2, hint=(c0 + c1, s0 + s1, 1.5))


PARTS = [
    ("MineSaltCell", cell_a, (5, 5, 0.03)),
    ("MineSaltCellB", cell_b, (5, 5, 0.03)),
    ("MineSaltWall", wall, (2, 10, 5.1)),
    ("MineSaltFlamingo", flamingo, (0.84, 1.65, 3.0)),
    ("MineSaltFlamingoFly", flamingo_fly, (0.68, 4.2, 0.6)),
    ("MineSaltFlamingoWing", wing, (2.2, 0.84, 0.16)),
    ("MineSaltShimmer", shimmer, (30, 0.4, 4.33)),
    ("MineSaltMound", mound, (16, 12, 6)),
    ("MineSaltGateStart", gate_start, (48, 2.4, 9)),
    ("MineSaltGateFinish", gate_finish, (48, 2.4, 9)),
    ("MineSaltFarHills", far_hills, (2000, 2000, 70)),
]
TRI_MAX = {"MineSaltCell": 120, "MineSaltCellB": 120, "MineSaltWall": 900, "MineSaltFlamingo": 900, "MineSaltFlamingoFly": 700,
           "MineSaltFlamingoWing": 80, "MineSaltShimmer": 400, "MineSaltMound": 400, "MineSaltGateStart": 900,
           "MineSaltGateFinish": 900, "MineSaltFarHills": 400}
OUT_BLEND = os.path.join(F.BASE, "ArtSource", "Maps", "MineSalt.blend")
OUT_REPORT = os.path.join(HERE, "MineSalt_report.json")


def main():
    A.new_scene()
    objs = []
    for key, fn, dims in PARTS:
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
        raw, rc = F.fit(ob, dims)
        objs.append((key, ob, dims, raw, rc))
    x = 0.0
    for key, ob, dims, raw, rc in objs:
        x += dims[0] / 2
        ob.location = (x, 0, dims[2] / 2)
        x += dims[0] / 2 + 8
    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    A.finish(OUT_BLEND)
    F.export_all(objs)
    rep = []
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        rep.append({"key": key, "target": list(dims), "raw": [round(v, 3) for v in raw],
                    "raw_dev_pct": [round((raw[i] / dims[i] - 1) * 100, 2) for i in range(3)],
                    "tris": tris, "tris_ok": tris <= TRI_MAX.get(key, 3000), "uv_in_cells": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)
    for e in rep:
        print("PART", e["key"], e["raw"], e["raw_dev_pct"], e["tris"], e["tris_ok"], e["uv_in_cells"])


if __name__ == "__main__":
    main()
