# -*- coding: utf-8 -*-
# TracksideKit.py: what stands beside the race and combat tracks (placed by the biome's dressing rules, TrackGen DressingPlanner).
# Run: blender -b --factory-startup --python ArtSource/Maps/_build/TracksideKit.py
# Some parts alone (the .blend is left as it is): ... --python TracksideKit.py -- TK_Crowd TK_Barn
# Writes Assets/_Game/Art/Trackside/TK_*.fbx and ArtSource/Maps/TracksideKit.blend.
# Metres, foot at z 0, middle of the footprint at the origin, +Y (Unity +Z) looks at the road. One mesh each, palette colours only.
import bpy, bmesh, math, os, sys, random, tempfile
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402

A = F.A
F.OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Trackside")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "TracksideKit.blend")

WHITE, OFF, GREY, DGREY, DARK, BLACK = "#E6E6EA", "#F0ECE0", "#9AA0A8", "#5A5F66", "#3A3C41", "#1F1F24"
RED, DRED, YEL, ORG, BLUE, DBLUE, LBLUE, GRN = "#D9453A", "#A82A22", "#F2C230", "#F2801A", "#1F66D9", "#1C56AA", "#8FB4D9", "#2E9E45"
WOOD, WOODD, WOODL, STRAW, STRAWD = "#6B4A2E", "#4B3524", "#B07A45", "#D9A441", "#C99A12"
GLASS, TYRE = "#2A3A47", "#2E2C2A"
OLIVE, OLIVED, OLIVEL, SAND, SANDD, SANDB = "#6A6640", "#56603A", "#8A8A4A", "#D8C68A", "#C8B88C", "#E6D3A8"
CONC, CONCD, RUST, RUSTD = "#B8B8B2", "#8E8D86", "#9C4F32", "#8A4A24"
RED_R, RED_D, RED_L = "#C46A45", "#9C4F32", "#C66A3D"
STONE, STONED, MOSS, MOSSD = "#8D8478", "#7D746A", "#6B9E5C", "#4F8F45"
SKIN = ["#F6C9A8", "#C48D55", "#7A5A3C"]
SHIRT = [RED, BLUE, YEL, WHITE, ORG, GRN, "#7A4FC9", "#4AA58E"]


class K:
    def __init__(self, seed=1):
        self.mb = A.MB()
        self.m = [Matrix.Identity(4)]
        self.rng = random.Random(seed)

    def push(self, x=0, y=0, z=0, yaw=0, pitch=0, roll=0, s=1):
        r = Matrix.Rotation(math.radians(yaw), 4, "Z") @ Matrix.Rotation(math.radians(pitch), 4, "X") @ Matrix.Rotation(math.radians(roll), 4, "Y")
        self.m.append(self.m[-1] @ Matrix.Translation((x, y, z)) @ r @ Matrix.Scale(s, 4))
        return self

    def __enter__(self):
        return self

    def __exit__(self, *a):
        self.m.pop()

    def face(self, pts, col, away):
        m = self.m[-1]
        self.mb.face([m @ Vector(p) for p in pts], col, away=m @ Vector(away))

    def solid(self, rings, cols, top=None, bottom=False, cap_bottom=None):
        """rings of the same count joined up; cols one per band (or a function of the side)."""
        for k in range(len(rings) - 1):
            a, b = rings[k], rings[k + 1]
            c = sum((Vector(p) for p in a + b), Vector()) / (len(a) * 2)
            col = cols[k % len(cols)] if isinstance(cols, (list, tuple)) else cols
            n = len(a)
            for i in range(n):
                j = (i + 1) % n
                self.face([a[i], a[j], b[j], b[i]], col(i) if callable(col) else col, c)
        lo = sum((Vector(p) for p in rings[0]), Vector()) / len(rings[0])
        hi = sum((Vector(p) for p in rings[-1]), Vector()) / len(rings[-1])
        d = hi - lo
        self.face(rings[-1], top or (cols[-1] if isinstance(cols, (list, tuple)) and not callable(cols[-1]) else cols if isinstance(cols, str) else WHITE), hi - d)
        if bottom:
            self.face(rings[0], cap_bottom or (cols[0] if isinstance(cols, (list, tuple)) else cols), lo + d)

    def box(self, x, y, z, w, d, h, col, top=None, bottom=False, taper=0.0):
        """centre x, y; foot z; size."""
        def ring(zz, t):
            a, b = w / 2 - t, d / 2 - t
            return [(x - a, y - b, zz), (x + a, y - b, zz), (x + a, y + b, zz), (x - a, y + b, zz)]
        self.solid([ring(z, 0), ring(z + h, taper)], [col], top=top or col, bottom=bottom)

    def cyl(self, x, y, z, r0, r1, h, col, n=8, top=None, bottom=False):
        def ring(zz, r):
            return [(x + r * math.cos(2 * math.pi * i / n), y + r * math.sin(2 * math.pi * i / n), zz) for i in range(n)]
        self.solid([ring(z, r0), ring(z + h, max(r1, 0.01))], [col], top=top or (col if isinstance(col, str) else WHITE), bottom=bottom)

    def lathe(self, prof, cols, n=8, x=0, y=0, jitter=0.0, squash=1.0):
        rings = []
        j = [1 + self.rng.uniform(-jitter, jitter) for _ in range(n)]
        for r, z in prof:
            rings.append([(x + max(r, 0.01) * j[i] * math.cos(2 * math.pi * i / n), y + max(r, 0.01) * j[i] * squash * math.sin(2 * math.pi * i / n), z) for i in range(n)])
        self.solid(rings, cols)

    def beam(self, a, b, w, col, h=None):
        a, b = Vector(a), Vector(b)
        d = (b - a).normalized()
        s = d.cross(Vector((0, 0, 1)))
        s = (s if s.length > 0.05 else Vector((1, 0, 0))).normalized() * (w / 2)
        u = s.cross(d).normalized() * ((h or w) / 2)
        self.solid([[a - s - u, a + s - u, a + s + u, a - s + u], [b - s - u, b + s - u, b + s + u, b - s + u]], [col], bottom=True)

    def wheel(self, x, y, r=0.5, w=0.35, hub=GREY):
        """axle along X, foot on the ground."""
        n = 10
        def ring(xx, rr):
            return [(xx, y + rr * math.cos(2 * math.pi * i / n), r + rr * math.sin(2 * math.pi * i / n)) for i in range(n)]
        self.solid([ring(x - w / 2, r), ring(x + w / 2, r)], [TYRE], top=TYRE, bottom=True)
        for sx in (-1, 1):
            e = x + sx * (w / 2 + 0.01)
            self.face(ring(e, r * 0.55), hub, (x, y, r))

    def gable(self, x, y, z, w, d, h, col, over=0.4, end=None):
        """ridge along Y."""
        a, b = w / 2 + over, d / 2 + over
        t = 0.18
        c = (x, y, z)
        for s in (-1, 1):
            self.solid([[(x + s * a, y - b, z - over * h / (w / 2)), (x, y - b, z + h), (x, y - b, z + h + t), (x + s * a, y - b, z - over * h / (w / 2) + t)],
                        [(x + s * a, y + b, z - over * h / (w / 2)), (x, y + b, z + h), (x, y + b, z + h + t), (x + s * a, y + b, z - over * h / (w / 2) + t)]], [col], bottom=True)
        if end:
            for s in (-1, 1):
                self.face([(x - w / 2, y + s * d / 2, z), (x + w / 2, y + s * d / 2, z), (x, y + s * d / 2, z + h)], end, c)

    def pyramid(self, x, y, z, w, h, col, col2=None, d=None):
        a, b = w / 2, (d or w) / 2
        q = [(x - a, y - b, z), (x + a, y - b, z), (x + a, y + b, z), (x - a, y + b, z)]
        for i in range(4):
            self.face([q[i], q[(i + 1) % 4], (x, y, z + h)], col if i % 2 == 0 or not col2 else col2, (x, y, z))
        self.face(q, col, (x, y, z + h))

    def person(self, x, y, z=0, yaw=0, arms=False, sit=False):
        r = self.rng
        shirt, skin, legs = r.choice(SHIRT), r.choice(SKIN), r.choice([DARK, DBLUE, DGREY, WOOD])
        with self.push(x, y, z, yaw, s=r.uniform(0.94, 1.08)):
            if sit:
                self.box(0, 0.15, 0.42, 0.42, 0.6, 0.2, legs)
                self.box(0, 0.4, 0, 0.36, 0.18, 0.45, legs)
                b = 0.5
            else:
                self.box(0, 0, 0, 0.36, 0.24, 0.82, legs)
                b = 0.8
            self.box(0, 0, b, 0.5, 0.3, 0.62, shirt, taper=0.03)
            self.box(0, 0, b + 0.66, 0.26, 0.26, 0.3, skin, top=r.choice([WOODD, BLACK, STRAW, shirt]), taper=0.02)
            if arms:
                for s in (-1, 1):
                    self.beam((s * 0.3, 0, b + 0.5), (s * 0.44, 0.08, b + 1.15), 0.12, skin)
            else:
                for s in (-1, 1):
                    self.beam((s * 0.3, 0, b + 0.55), (s * 0.34, 0.12, b + 0.05), 0.12, shirt)

    def flag(self, x, y, h, col, w=2.0, d=1.2, pole=GREY):
        self.beam((x, y, 0), (x, y, h), 0.14, pole)
        p = [(x + w * t, y + 0.16 * math.sin(t * 6.0), h - 0.15 - 0.08 * t) for t in (0, 0.34, 0.67, 1)]
        for i in range(3):
            a, b = Vector(p[i]), Vector(p[i + 1])
            dn = Vector((0, 0, -d))
            for s in (-1, 1):
                o = Vector((0, 0.02 * s, 0))
                self.face([a + o, b + o, b + dn + o, a + dn + o], col, tuple((a + b) / 2 + dn / 2 - Vector((0, s, 0))))

    def feather(self, x, y, col, col2=WHITE, h=4.6):
        self.cyl(x, y, 0, 0.32, 0.26, 0.14, DGREY, 6)
        self.beam((x, y, 0), (x, y, h), 0.12, WHITE)
        pr = [(0.08, 1.0), (0.95, 1.25), (1.1, 2.6), (1.0, h - 0.7), (0.55, h - 0.1), (0.08, h)]
        mid = 2
        for s in (-1, 1):
            o = 0.025 * s
            self.face([(x + a, y + o, z) for a, z in pr[:mid + 1]] + [(x + 0.08, y + o, 2.6)], col2, (x + 0.5, y - s, 2))
            self.face([(x + 0.08, y + o, 2.6)] + [(x + a, y + o, z) for a, z in pr[mid:]], col, (x + 0.5, y - s, 3))

    def rock(self, x, y, z, r, h, col, top=None, n=7, sq=1.0):
        jit = self.rng.uniform
        rings = []
        for f, zz in ((1.0, 0), (1.05, 0.35), (0.72, 0.8), (0.3, 1.0)):
            rings.append([(x + r * f * jit(0.85, 1.12) * math.cos(2 * math.pi * i / n + f), y + r * sq * f * jit(0.85, 1.12) * math.sin(2 * math.pi * i / n + f),
                           z + h * zz * jit(0.92, 1.08)) for i in range(n)])
        self.solid(rings, [col, col, top or col], top=top or col)


# ---- race ----
def marshal_tower(k):
    for x in (-1.4, 1.4):
        for y in (-1.2, 1.2):
            k.beam((x, y, -0.6), (x, y, 5.9), 0.2, DGREY)
    for y in (-1.2, 1.2):
        k.beam((-1.4, y, 0.4), (1.4, y, 3.0), 0.12, DGREY)
    k.box(0, 0, 3.1, 3.7, 3.3, 0.2, GREY, bottom=True)
    k.box(0, -0.25, 3.3, 3.0, 2.5, 1.05, ORG)
    k.box(0, -0.25, 4.35, 2.9, 2.4, 1.0, GLASS)
    k.box(0, -0.25, 5.35, 3.0, 2.5, 0.25, ORG)
    k.box(0, 0, 5.6, 4.1, 3.7, 0.22, WHITE, bottom=True)
    for x in (-1.8, 1.8):
        k.beam((x, 1.55, 3.3), (x, 1.55, 4.3), 0.12, GREY)
    k.beam((-1.8, 1.55, 4.3), (1.8, 1.55, 4.3), 0.12, GREY)
    k.person(1.0, 1.32, 3.3)
    for i in range(9):
        k.box(-2.05, -1.4 + i * 0.3, 0.1 + i * 0.36, 0.8, 0.3, 0.1, GREY, bottom=True)
    with k.push(1.7, -1.4, 5.8):
        k.flag(0, 0, 2.4, YEL, 1.5, 0.95)


def tents(k):
    for i, (x, c) in enumerate(((-7, RED), (0, WHITE), (7, BLUE))):
        for sx in (-1, 1):
            for sy in (-1, 1):
                k.box(x + sx * 2.9, sy * 2.9, 0, 0.2, 0.2, 2.6, WHITE)
        k.box(x, 0, 2.55, 6.3, 6.3, 0.55, c, bottom=True)
        k.solid([[(x - 3.15, -3.15, 3.1), (x + 3.15, -3.15, 3.1), (x + 3.15, 3.15, 3.1), (x - 3.15, 3.15, 3.1)],
                 [(x - 1.1, -1.1, 3.9), (x + 1.1, -1.1, 3.9), (x + 1.1, 1.1, 3.9), (x - 1.1, 1.1, 3.9)],
                 [(x - .1, -.1, 5.6), (x + .1, -.1, 5.6), (x + .1, .1, 5.6), (x - .1, .1, 5.6)]], [WHITE, c])
        k.box(x, -2.9, 0, 5.6, 0.12, 2.55, OFF)
        k.box(x, 1.6, 0, 3.4, 0.8, 1.05, c, top=WOODL)
        for p in range(3):
            k.person(x - 1.6 + p * 1.6, 2.9 + 0.4 * (p % 2), yaw=180 + 30 * (p - 1))
    k.box(0, 0, 0, 21, 7.2, 0.08, CONC)


def truck(k, cab, body, stripe):
    k.box(0, -1.4, 1.1, 2.55, 11.0, 2.9, body)
    k.box(0, -1.4, 1.75, 2.59, 11.04, 0.55, stripe)
    k.box(0, -1.4, 0.75, 2.2, 10.6, 0.35, DARK, bottom=True)
    k.solid([[(-1.25, 4.4, .6), (1.25, 4.4, .6), (1.25, 6.7, .6), (-1.25, 6.7, .6)], [(-1.25, 4.4, 2.0), (1.25, 4.4, 2.0), (1.25, 6.75, 2.0), (-1.25, 6.75, 2.0)],
             [(-1.2, 4.4, 3.1), (1.2, 4.4, 3.1), (1.2, 6.35, 3.1), (-1.2, 6.35, 3.1)], [(-1.1, 4.5, 3.6), (1.1, 4.5, 3.6), (1.1, 6.0, 3.6), (-1.1, 6.0, 3.6)]],
            [cab, lambda i: GLASS if i != 0 else cab, cab], top=cab, bottom=True)
    k.box(0, 6.72, .55, 2.5, .2, .55, DARK)
    for x in (-.85, .85):
        k.box(x, 6.8, 1.2, .5, .1, .28, OFF)
    for y in (5.6, 2.9, -4.6, -5.8):
        for x in (-1.08, 1.08):
            k.wheel(x, y)


def transporters(k):
    for i, (x, c, b, s) in enumerate(((-5.2, RED, WHITE, RED), (0, DBLUE, WHITE, DBLUE), (5.2, YEL, DARK, YEL))):
        with k.push(x, 0, 0, 0):
            truck(k, c, b, s)
    k.box(2.6, -3, 3.5, 2.7, 7, 0.12, WHITE, bottom=True)
    k.box(-2.6, -3, 3.5, 2.7, 7, 0.12, RED, bottom=True)
    for x in (-2.6, 2.6):
        k.box(x, -2, 0, 1.4, 0.8, 0.9, DGREY, top=GREY)
        k.person(x, -0.6, yaw=180)
        for t in range(3):
            k.cyl(x + 0.4, -4.4, 0.32 * t, 0.42, 0.42, 0.3, TYRE, 10, top=DARK)


def van(k, col, col2):
    k.solid([[(-1, -2.4, .4), (1, -2.4, .4), (1, 2.4, .4), (-1, 2.4, .4)], [(-1.02, -2.45, 1.15), (1.02, -2.45, 1.15), (1.02, 2.45, 1.15), (-1.02, 2.45, 1.15)],
             [(-.98, -2.4, 1.3), (.98, -2.4, 1.3), (.98, 2.35, 1.3), (-.98, 2.35, 1.3)], [(-.9, -2.35, 1.95), (.9, -2.35, 1.95), (.9, 1.75, 1.95), (-.9, 1.75, 1.95)],
             [(-.75, -2.2, 2.2), (.75, -2.2, 2.2), (.75, 1.5, 2.2), (-.75, 1.5, 2.2)]], [col, col2, GLASS, col2], top=col2, bottom=True)
    for y in (-1.5, 1.5):
        for x in (-.85, .85):
            k.wheel(x, y, .38, .28)
    for x in (-.68, .68):
        k.box(x, 2.46, .8, .3, .06, .24, OFF)
    k.box(0, 2.5, .42, 1.9, .16, .22, GREY)


def ridge_tent(k, col, col2):
    q0, q1 = [(-1.3, -1.6, 0), (1.3, -1.6, 0), (0, -1.45, 1.5)], [(-1.3, 1.6, 0), (1.3, 1.6, 0), (0, 1.45, 1.5)]
    k.face([q0[0], q1[0], q1[2], q0[2]], col, (0, 0, .2))
    k.face([q0[1], q1[1], q1[2], q0[2]], col, (0, 0, .2))
    k.face(q0, col2, (0, 0, .2))
    k.face(q1, col2, (0, 0, .2))
    k.face([(-.5, 1.62, 0), (.5, 1.62, 0), (0, 1.5, 1.05)], DARK, (0, 0, .2))


def campsite(k):
    with k.push(-6.2, -1.5, 0, 75):
        van(k, ORG, OFF)
    k.box(-5.6, 1.0, 2.05, 3.8, 2.2, .1, ORG, bottom=True)
    for x in (-7.3, -3.9):
        k.box(x, 2.0, 0, .14, .14, 2.05, WHITE)
    with k.push(1.2, -1.6, 0, 20):
        ridge_tent(k, BLUE, LBLUE)
    with k.push(5.4, -1.0, 0, -25):
        ridge_tent(k, YEL, ORG)
    with k.push(-1.0, 1.7, 0):
        k.box(0, 0, .62, 1.7, .8, .1, WOODL, bottom=True)
        for x in (-.65, .65):
            k.box(x, 0, 0, .12, .6, .62, WOOD)
        k.box(.45, 0, .72, .5, .4, .32, RED, top=WHITE)
    for x, y, w in ((-2.8, 2.6, 0), (.9, 2.5, 10), (2.5, 2.7, -8), (4.0, 2.4, 0)):
        with k.push(x, y, 0, w):
            k.box(0, -.05, .34, .6, .6, .1, BLUE if x > 0 else RED, bottom=True)
            k.box(0, -.34, .4, .6, .1, .7, BLUE if x > 0 else RED)
            for sx in (-.25, .25):
                k.box(sx, 0, 0, .1, .5, .34, GREY)
        if x < 3.5:
            k.person(x, y, 0, w, sit=True)
    for x, y in ((-4.6, 3.1), (5.4, 2.6), (6.2, 2.9), (1.8, 3.6)):
        k.person(x, y, 0, k.rng.uniform(-25, 25), arms=x > 1)
    k.flag(7.4, 0.5, 6.0, RED, 2.2, 1.3)
    k.flag(-8.6, .8, 5.2, YEL, 1.9, 1.1)


def crowd(k):
    # a grass bank's front row: a low fence and flags; the people are cards that turn to the player (TracksideKit.Fans in Unity)
    k.box(0, 1.25, .95, 14, .12, .14, WHITE, bottom=True)
    k.box(0, 1.25, .35, 14, .08, .5, BLUE, bottom=True)
    for i in range(8):
        k.box(-7 + i * 2, 1.25, 0, .16, .16, 1.05, WHITE)
    k.flag(-5.0, -1.6, 4.4, RED, 1.8, 1.1)
    k.flag(4.6, -1.5, 4.8, BLUE, 1.8, 1.1)


def big_screen(k):
    for x in (-3.6, 3.6):
        k.box(x, -.5, 0, 1.3, 2.6, .6, CONC)
        k.box(x, -.3, .6, .4, .4, 7.4, DGREY)
        k.beam((x, -1.6, .6), (x, -.4, 5.2), .2, DGREY)
    k.box(0, 0, 3.0, 9.4, .7, 5.2, DARK, bottom=True)
    k.box(0, .37, 3.25, 8.9, .04, 4.7, "#1A2E4D")
    # a picture of the race: sky, hill, road, a red car
    def q(p, c, e):
        k.face([(x, .40 + e, z) for x, z in p], c, (0, 0, 5))
    q([(-4.4, 5.6), (4.4, 5.6), (4.4, 7.9), (-4.4, 7.9)], "#8CBFE6", 0)
    q([(-4.4, 3.3), (4.4, 3.3), (4.4, 5.6), (-4.4, 5.6)], "#5C9E4D", 0)
    q([(-4.4, 5.6), (-2.2, 6.7), (.4, 5.6)], "#4A8442", .01)
    q([(-3.4, 3.3), (3.4, 3.3), (.5, 5.6), (-.1, 5.6)], DGREY, .01)
    q([(-1.5, 3.55), (1.1, 3.55), (.9, 4.3), (-1.3, 4.3)], RED, .02)
    q([(-.95, 4.3), (.6, 4.3), (.35, 4.75), (-.7, 4.75)], GLASS, .02)


def camera_tower(k):
    for z in (0, 2, 4):
        for a, b in (((-1, -1), (1, -1)), ((1, -1), (1, 1)), ((1, 1), (-1, 1)), ((-1, 1), (-1, -1))):
            k.beam((a[0], a[1], z + 1.95), (b[0], b[1], z + 1.95), .12, GREY)
        k.beam((-1, 1, z), (1, 1, z + 1.9), .1, GREY)
        k.beam((1, -1, z), (1, 1, z + 1.9), .1, GREY)
    for x in (-1, 1):
        for y in (-1, 1):
            k.beam((x, y, -.5), (x, y, 7.1), .16, DGREY)
    k.box(0, 0, 6.0, 2.5, 2.5, .15, WOOD, bottom=True)
    k.box(0, 1.2, 6.15, 2.4, .1, .9, BLUE)
    for x in (-1.2, 1.2):
        k.box(x, 0, 6.15, .1, 2.4, .9, BLUE)
    k.person(-.2, -.4, 6.15)
    k.beam((.3, .3, 6.15), (.3, .3, 7.3), .14, DARK)
    k.box(.3, .5, 7.3, .4, 1.0, .42, DARK)
    k.box(.3, 1.05, 7.38, .3, .14, .26, GLASS)
    k.pyramid(0, 0, 8.6, 2.7, .8, WHITE, BLUE)
    for x in (-1.2, 1.2):
        for y in (-1.2, 1.2):
            k.box(x, y, 7.0, .1, .1, 1.6, GREY)


def stalls(k):
    for x, c, top in ((-4.8, RED, WHITE), (0, YEL, ORG), (4.8, GRN, WHITE)):
        k.box(x, 0, 0, 3.8, 2.2, 1.1, c, top=WOODL)
        k.box(x, -1.05, 1.1, 3.8, .12, 1.5, OFF)
        for sx in (-1.85, 1.85):
            k.box(x + sx, 1.0, 1.1, .12, .12, 1.5, WHITE)
        # striped awning
        for i in range(6):
            x0, x1 = x - 2.1 + i * .7, x - 1.4 + i * .7
            col = c if i % 2 == 0 else top
            c0 = (x, 0, 1)
            k.face([(x0, -1.2, 3.0), (x1, -1.2, 3.0), (x1, 1.9, 2.45), (x0, 1.9, 2.45)], col, c0)
            k.face([(x0, 1.9, 2.45), (x1, 1.9, 2.45), (x1, 1.9, 2.1), (x0, 1.9, 2.1)], col, c0)
            k.face([(x0, -1.2, 2.98), (x1, -1.2, 2.98), (x1, 1.9, 2.43), (x0, 1.9, 2.43)], WHITE, (x, 0, 5))
        k.person(x, -.5, 0, 0)
        for i in range(2):
            k.person(x - .8 + 1.5 * i, 2.7 + .3 * i, 0, 180 + 20 * i)
    k.box(2.4, 2.4, 0, .6, .6, .9, DGREY, top=BLACK)


def hay(k):
    def bale(x, y, z, yaw=0):
        with k.push(x, y, z, yaw):
            k.box(0, 0, 0, 1.6, .85, .8, STRAW, top=STRAWD, taper=.05)
            for s in (-.42, .42):
                k.box(s, 0, .01, .07, .88, .81, WOOD)
    for i in range(5):
        bale(-3.4 + i * 1.7, k.rng.uniform(-.1, .1), 0, k.rng.uniform(-4, 4))
    for i in range(3):
        bale(-1.7 + i * 1.7, .02, .8, k.rng.uniform(-6, 6))
    bale(0.2, 0, 1.6, 8)
    bale(4.9, 1.3, 0, 40)


def feathers(k):
    for i, (c, d) in enumerate(((RED, WHITE), (YEL, DARK), (BLUE, WHITE), (ORG, DARK), (GRN, WHITE))):
        k.feather(-6.4 + i * 3.2, 0, c, d, 4.4 + .3 * (i % 2))


def balloon(k, a, b):
    # stands as if about to leave: basket on the ground, held by ropes
    n = 12
    prof = [(.7, 4.2), (1.7, 5.4), (3.4, 7.6), (4.5, 10.2), (4.6, 12.2), (3.9, 14.2), (2.3, 15.7), (.6, 16.3)]
    rings = [[(r * math.cos(2 * math.pi * i / n), r * math.sin(2 * math.pi * i / n), z) for i in range(n)] for r, z in prof]
    k.solid(rings, [WHITE, lambda i: a if i % 2 else b, lambda i: a if i % 2 else b, YEL, lambda i: b if i % 2 else a, lambda i: b if i % 2 else a, a], top=a)
    k.box(0, 0, .1, 1.5, 1.5, 1.15, WOODL, top=WOODD, taper=-.06, bottom=True)
    for x in (-.65, .65):
        for y in (-.65, .65):
            k.beam((x, y, 1.2), (x * .9, y * .9, 4.3), .06, DGREY)
    k.person(.2, .1, .9)
    k.person(-.35, -.2, .9)
    for x, y in ((4, 2), (-4, 2), (0, -4.4)):
        k.beam((x * .12, y * .12, 1.1), (x, y, 0), .06, WOODD)
        k.box(x, y, 0, .5, .5, .35, SAND)


def barn(k):
    k.box(0, 0, 0, 9, 13, .4, CONCD)
    k.box(0, 0, .4, 8.6, 12.6, 4.0, DRED)
    prof = [(4.3, 4.4), (3.0, 6.9), (0, 8.4)]
    for s in (-1, 1):
        for (x0, z0), (x1, z1) in zip(prof, prof[1:]):
            e = .5 if x0 > 4 else 0
            k.solid([[(s * (x0 + e), -6.9, z0 - e * 1.6), (s * x1, -6.9, z1), (s * x1, -6.9, z1 + .25), (s * (x0 + e), -6.9, z0 - e * 1.6 + .25)],
                     [(s * (x0 + e), 6.9, z0 - e * 1.6), (s * x1, 6.9, z1), (s * x1, 6.9, z1 + .25), (s * (x0 + e), 6.9, z0 - e * 1.6 + .25)]], [DGREY], bottom=True)
        k.face([(-4.3, s * 6.3, 4.4), (4.3, s * 6.3, 4.4), (3, s * 6.3, 6.9), (0, s * 6.3, 8.4), (-3, s * 6.3, 6.9)], DRED, (0, 0, 5))
    y = 6.36
    k.box(0, y, .4, 3.6, .1, 3.4, WHITE)
    k.box(0, y + .04, .55, 3.2, .1, 3.1, WOOD)
    for a, b in (((-1.5, .7), (1.5, 3.5)), ((-1.5, 3.5), (1.5, .7))):
        k.beam((a[0], y + .12, a[1]), (b[0], y + .12, b[1]), .18, WHITE)
    k.box(0, y, 5.2, 1.5, .1, 1.4, WHITE)
    k.box(0, y + .04, 5.35, 1.2, .1, 1.1, BLACK)
    for i in range(3):
        for s in (-1, 1):
            k.box(s * 4.31, -4 + i * 4, 1.8, .1, 1.3, 1.3, WHITE)
            k.box(s * 4.34, -4 + i * 4, 1.95, .1, 1.0, 1.0, GLASS)
    # silo
    k.cyl(7.4, -3, 0, 1.9, 1.9, 9.2, lambda i: GREY if i % 2 else WHITE, 12)
    k.lathe([(1.95, 9.2), (1.5, 10.2), (.7, 10.9), (.05, 11.1)], [GREY], 12, x=7.4, y=-3)
    for z in (2.5, 5, 7.5):
        k.cyl(7.4, -3, z, 1.97, 1.97, .18, DGREY, 12)


def windmill(k):
    k.lathe([(1.5, -1), (1.1, 8), (.75, 21)], [WHITE], 10)
    k.box(0, .3, 21, 1.6, 3.6, 1.7, WHITE, taper=.12, bottom=True)
    k.lathe([(.01, 0)] and [(.8, 20.95), (.8, 21)], [WHITE], 8)
    with k.push(0, 2.3, 21.9, 0, 0):
        k.box(0, .15, -.55, 1.1, .7, 1.1, GREY, taper=.15, bottom=True)
        for i in range(3):
            with k.push(0, .2, 0, 0, 0, 120 * i + 18):
                k.solid([[(-.3, -.12, .4), (.3, -.12, .4), (.3, .12, .4), (-.3, .12, .4)], [(-.35, -.1, 3), (.75, -.1, 3), (.75, .1, 3), (-.35, .1, 3)],
                         [(-.1, -.05, 11), (.22, -.05, 11), (.22, .05, 11), (-.1, .05, 11)]], [WHITE, WHITE], top=RED, bottom=True)


def chalet(k):
    k.box(0, 0, -1.2, 9.4, 8.4, 3.8, STONE)
    k.box(0, 0, 2.6, 9.0, 8.0, 2.9, WOOD)
    k.gable(0, 0, 5.5, 9.0, 8.0, 3.0, WOODD, 1.1, end=WOOD)
    k.gable(0, 0, 5.75, 9.0, 7.6, 3.0, WHITE, .95)
    y = 4.02
    k.box(0, 4.7, 2.55, 9.4, 1.5, .18, WOODL, bottom=True)
    k.box(0, 5.4, 3.5, 9.4, .14, .16, WOODL, bottom=True)
    for i in range(13):
        k.box(-4.6 + i * .766, 5.4, 2.7, .14, .1, .85, WOODL)
    for x in (-2.8, 0, 2.8):
        k.box(x, y, 3.3, 1.4, .1, 1.5, WHITE)
        k.box(x, y + .04, 3.45, 1.1, .1, 1.2, "#F3E3A0")
        for s in (-1, 1):
            k.box(x + s * 1.0, y, 3.3, .5, .12, 1.5, RED)
    k.box(0, y, 6.4, 1.2, .1, 1.1, "#F3E3A0")
    k.box(-2.6, 4.22, 0, 1.5, .1, 2.2, WOODD)
    for x in (.6, 2.8):
        k.box(x, 4.22, .7, 1.2, .1, 1.2, GLASS)
    k.box(3.0, -2, 6.2, 1.0, 1.0, 3.2, STONED, top=BLACK)


def service(k):
    # safety post: ambulance and a tow truck on a pad
    k.box(0, 0, 0, 11, 7, .07, CONCD)
    with k.push(-2.8, 0, .07, 8):
        van(k, WHITE, WHITE)
        k.box(0, 0, 1.0, 2.08, 4.7, .16, RED)
        k.box(0, .9, 2.2, 1.2, .3, .16, BLUE)
    with k.push(2.8, -.3, .07, -6):
        k.box(0, -.9, .85, 2.1, 3.8, .2, YEL, bottom=True)
        k.solid([[(-1.05, 1, .5), (1.05, 1, .5), (1.05, 3, .5), (-1.05, 3, .5)], [(-1.05, 1, 1.35), (1.05, 1, 1.35), (1.05, 3.05, 1.35), (-1.05, 3.05, 1.35)],
                 [(-.95, 1.05, 2.1), (.95, 1.05, 2.1), (.95, 2.4, 2.1), (-.95, 2.4, 2.1)]], [YEL, GLASS], top=YEL, bottom=True)
        k.box(0, 1.6, 2.1, 1.2, .3, .16, ORG)
        k.beam((0, .5, 1.0), (0, -2.6, 2.7), .24, DGREY)
        k.beam((0, -2.6, 2.7), (0, -2.6, 1.7), .08, DARK)
        for y in (2.1, -1.9):
            for x in (-.95, .95):
                k.wheel(x, y, .45, .32)
    k.person(0, 1.2, .07, 10)
    k.person(.2, -1.4, .07, 60)
    for x in (-4.8, 4.8):
        k.lathe([(.24, .07), (.24, .13), (.18, .14), (.04, .75)], [ORG, ORG, ORG], 8, x=x, y=2.9)


# ---- combat: range ----
def sandbags(k, x0, x1, y, rows=4, col=(SAND, SANDD)):
    n = int(round((x1 - x0) / .72))
    for r in range(rows):
        for i in range(n - r % 2):
            x = x0 + .36 + i * .72 + (r % 2) * .36
            with k.push(x, y, r * .3, k.rng.uniform(-5, 5)):
                k.solid([[(-.33, -.2, 0), (.33, -.2, 0), (.33, .2, 0), (-.33, .2, 0)], [(-.38, -.27, .15), (.38, -.27, .15), (.38, .27, .15), (-.38, .27, .15)],
                         [(-.3, -.17, .32), (.3, -.17, .32), (.3, .17, .32), (-.3, .17, .32)]], [col[(i + r) % 2]] * 2)


def sandbag_post(k):
    sandbags(k, -3.2, 3.2, 1.6)
    with k.push(-3.1, 0, 0, 90):
        sandbags(k, -1.5, 1.5, 0, 3)
    with k.push(3.1, 0, 0, 90):
        sandbags(k, -1.5, 1.5, 0, 3)
    for x in (-2.7, 2.7):
        for y in (-1.4, 1.2):
            k.beam((x, y, 0), (x, y, 2.8 - .15 * (y > 0)), .16, WOOD)
    # camouflage net: a sagging quilt
    nx, ny = 6, 4
    P = [[(-3.5 + 7 * i / nx, -2.2 + 4.2 * j / ny, 2.75 - .1 * j - .35 * math.sin(math.pi * i / nx) * math.sin(math.pi * j / ny) + k.rng.uniform(-.08, .08)) for j in range(ny + 1)] for i in range(nx + 1)]
    for i in range(nx):
        for j in range(ny):
            q = [P[i][j], P[i + 1][j], P[i + 1][j + 1], P[i][j + 1]]
            c = k.rng.choice([OLIVE, OLIVED, OLIVEL, SANDD])
            k.face(q, c, (0, 0, 0))
            k.face([(a, b, z - .03) for a, b, z in q], OLIVED, (0, 0, 9))
    k.box(-1.2, -.6, 0, 1.3, .8, .6, OLIVED, top=OLIVE)
    k.box(.7, -.7, 0, 1.0, .8, .9, WOOD, top=WOODL)


def watchtower(k):
    for x in (-1.7, 1.7):
        for y in (-1.7, 1.7):
            k.beam((x * 1.25, y * 1.25, -.6), (x, y, 6.2), .28, WOOD)
    for z0, z1 in ((.6, 3.0), (3.2, 5.8)):
        for s in (-1, 1):
            k.beam((-1.95, s * 1.95, z0), (1.8, s * 1.8, z1), .16, WOODL)
            k.beam((s * 1.95, 1.95, z0), (s * 1.8, -1.8, z1), .16, WOODL)
    k.box(0, 0, 6.0, 4.6, 4.6, .25, WOODD, bottom=True)
    for s in (-1, 1):
        k.box(0, s * 2.15, 6.25, 4.5, .16, 1.05, OLIVED)
        k.box(s * 2.15, 0, 6.25, .16, 4.5, 1.05, OLIVED)
        for t in (-1, 1):
            k.box(s * 2.1, t * 2.1, 6.25, .2, .2, 2.6, WOOD)
    k.pyramid(0, 0, 8.8, 5.6, 1.3, OLIVE, OLIVED)
    k.beam((0, 2.3, 7.3), (0, 2.3, 7.8), .1, DARK)
    k.cyl(0, 2.35, 7.6, .35, .35, .4, DARK, 8, top=OFF)
    for i in range(10):
        k.box(2.45 - .02 * i, -1.0, .3 + i * .58, .1, .9, .12, WOODL, bottom=True)


def wreck_truck(k):
    # a burnt out lorry sunk in the sand
    with k.push(0, 0, -.25, 0, 3, 4):
        k.box(0, -1.2, .8, 2.5, 5.2, .25, RUSTD, bottom=True)
        for s in (-1, 1):
            k.box(s * 1.2, -1.2, 1.05, .1, 5.2, .75, OLIVE)
        k.box(0, -3.8, 1.05, 2.5, .1, .75, RUST)
        for i in range(4):
            y = -3.4 + i * 1.45
            for s in (-1, 1):
                k.beam((s * 1.15, y, 1.7), (s * 1.0, y, 3.0), .1, RUSTD)
            k.beam((-1.0, y, 3.0), (1.0, y, 3.0), .1, RUSTD)
        k.solid([[(-1.2, 1.7, .6), (1.2, 1.7, .6), (1.2, 3.1, .6), (-1.2, 3.1, .6)], [(-1.2, 1.7, 1.8), (1.2, 1.7, 1.8), (1.2, 3.1, 1.8), (-1.2, 3.1, 1.8)],
                 [(-1.05, 1.75, 2.7), (1.05, 1.75, 2.7), (1.05, 2.7, 2.7), (-1.05, 2.7, 2.7)]], [OLIVED, lambda i: BLACK if i != 0 else OLIVED], top=RUST)
        k.box(0, 3.9, .6, 1.7, 1.6, 1.0, OLIVED, top=RUST, taper=.08)
        k.box(0, 4.75, .5, 2.4, .2, .3, RUSTD)
        for x in (-1.0, 1.0):
            for y in (3.8, -2.4):
                if (x, y) != (1.0, 3.8):
                    k.wheel(x, y, .55, .35, RUSTD)
    k.cyl(2.6, 4.4, -.05, .55, .55, .33, TYRE, 10, top=DARK)
    for x, y, r in ((-1.9, 2.5, .9), (1.8, -3.4, 1.1), (0, 5.6, .8)):
        k.lathe([(r * 1.6, -.1), (r, .22), (.1, .36)], [SANDB], 8, x=x, y=y, jitter=.2)


def dump(k):
    for x, y, z, w, c in ((-2.4, 0, 0, 5, WOODL), (-1.1, .1, 0, -4, WOOD), (-1.8, 0, 1.05, 14, WOODL)):
        with k.push(x, y, z, w):
            k.box(0, 0, 0, 1.15, 1.15, 1.05, c)
            for s in (-1, 1):
                k.box(0, s * .56, .08, 1.2, .1, .14, WOODD, bottom=True)
                k.box(0, s * .56, .84, 1.2, .1, .14, WOODD, bottom=True)
    for i, (x, y, c) in enumerate(((.6, .3, OLIVED), (1.35, .1, RUST), (.95, -.55, OLIVED), (1.75, -.6, DBLUE), (2.5, .2, OLIVE))):
        k.lathe([(.32, 0), (.32, .3), (.35, .33), (.32, .37), (.32, .62), (.35, .65), (.32, .69), (.32, .95)], [c] * 7, 10, x=x, y=y)
    with k.push(3.3, .5, .32, 25, 0, 90):
        k.cyl(0, 0, -.45, .32, .32, .95, RUST, 10, bottom=True)
    # tarpaulin thrown over a pile behind
    k.lathe([(1.7, 0), (1.55, .7), (1.0, 1.35), (.3, 1.5)], [OLIVE, OLIVED, OLIVE], 9, x=-.3, y=-1.9, jitter=.12, squash=.75)
    sandbags(k, -3.4, -.8, 1.35, 2)


def tent_camp(k):
    for x in (-5, 1.6):
        with k.push(x, 0, 0, 0):
            c = (0, 0, .5)
            pr = [(-2.5, 0), (-2.2, 1.7), (0, 3.1), (2.2, 1.7), (2.5, 0)]
            for (x0, z0), (x1, z1), col in zip(pr, pr[1:], (OLIVED, OLIVE, OLIVE, OLIVED)):
                k.face([(x0, -3.4, z0), (x1, -3.4, z1), (x1, 3.4, z1), (x0, 3.4, z0)], col, c)
            for s in (-1, 1):
                k.face([(a, s * 3.4, z) for a, z in pr], OLIVED, c)
            k.face([(-.8, 3.43, 0), (.8, 3.43, 0), (.35, 3.43, 2.2), (-.35, 3.43, 2.2)], BLACK, c)
            k.box(0, 0, 3.08, .2, 6.9, .12, WOODD)
            for s in (-1, 1):
                for y in (-2.6, 0, 2.6):
                    k.beam((s * 2.2, y, 1.7), (s * 3.3, y, 0), .05, SANDD)
    k.beam((5.6, 1.6, 0), (5.6, 1.6, 8), .18, GREY)
    with k.push(5.6, 1.6, 0):
        k.flag(0, 0, 8, RED, 2.6, 1.5)
    k.box(5.8, -1.2, 0, 1.7, 1.1, 1.1, OLIVED, top=OLIVE)
    k.box(5.8, -1.2, 1.1, .8, .6, .35, DARK)


def hedgehogs(k):
    for x in (-3.4, 0, 3.4):
        with k.push(x, k.rng.uniform(-.3, .3), .75, k.rng.uniform(0, 90)):
            for a, b in (((-.95, -.6, -.75), (.95, .6, .75)), ((.95, -.6, -.75), (-.95, .6, .75)), ((0, 1.1, -.75), (0, -1.1, .75))):
                k.beam(a, b, .24, RUSTD, .24)
    for x in (-1.7, 1.7):
        k.box(x, -1.5, -.2, 1.5, 1.5, 1.4, CONCD, taper=.45)


def mesa(k):
    n = 11
    rng = k.rng
    j = [rng.uniform(.8, 1.2) for _ in range(n)]
    def ring(r, z, w=0):
        return [(r * j[i] * math.cos(2 * math.pi * i / n), r * j[i] * .72 * math.sin(2 * math.pi * i / n), z + rng.uniform(-w, w)) for i in range(n)]
    k.solid([ring(30, -6), ring(22, 6, 1), ring(19, 7.5, .6), ring(18, 15, .8), ring(18.8, 15.8, .4), ring(16.5, 17, .4), ring(15.8, 24, .8), ring(16.4, 24.8, .3), ring(13, 27, .8)],
            [SANDD, RED_L, RED_R, RED_D, RED_L, RED_R, RED_D, SANDD], top=RED_L)
    k.rock(24, 9, -2, 4, 7, RED_R, RED_L)
    k.rock(-23, 10, -2, 3, 5, RED_D, RED_R)


def arch(k):
    # a natural bridge of red rock beside the track
    pts = [(-7, 0, 2.6), (-6.2, 4, 2.2), (-4, 7.4, 1.9), (0, 8.8, 1.7), (4, 7.6, 1.8), (6.4, 4.2, 2.1), (7.4, 0, 2.8)]
    rings = []
    for i, (x, z, r) in enumerate(pts):
        a = pts[max(0, i - 1)]
        b = pts[min(len(pts) - 1, i + 1)]
        d = Vector((b[0] - a[0], 0, b[1] - a[1])).normalized()
        o = Vector((-d.z, 0, d.x))
        n = 7
        rings.append([tuple(Vector((x, 0, z - (1.5 if z == 0 else 0))) + (o * math.cos(2 * math.pi * t / n) + Vector((0, 1.15, 0)) * math.sin(2 * math.pi * t / n)) * r * k.rng.uniform(.85, 1.12)) for t in range(n)])
    k.solid(rings, [RED_R, RED_L, RED_R, RED_R, RED_L, RED_D])
    k.rock(-9.5, 1.5, -.4, 1.8, 2.2, RED_D, RED_R)
    k.rock(9.6, 2.2, -.4, 1.4, 1.6, RED_R, RED_L)


def sand_rocks(k):
    k.rock(0, 0, -.4, 1.9, 2.9, RED_R, RED_L, 8)
    k.rock(2.1, .7, -.3, 1.1, 1.5, RED_D, RED_R)
    k.rock(-1.9, .9, -.2, .8, 1.0, RED_R, RED_L)


# ---- combat: jungle ----
def ruin(k):
    k.box(0, 0, -.5, 9, 5.6, 1.0, STONED, top=MOSS)
    k.box(0, -.2, .5, 7.6, 4.2, .5, STONE)
    for x, h in ((-3, 4.6), (-1, 4.6), (1.2, 2.0), (3.1, 3.1)):
        k.box(x, .8, 1.0, 1.15, 1.15, .35, STONED)
        k.cyl(x, .8, 1.35, .46, .4, h, STONE, 8, top=MOSS if h < 4 else STONE)
        if h > 4:
            k.box(x, .8, 1.35 + h, 1.15, 1.15, .4, STONED)
    k.box(-2, .8, 6.35, 3.6, 1.2, .8, STONE, top=MOSS)
    k.box(0, -1.9, 1.0, 7.2, .7, 2.6, STONED, top=MOSSD)
    with k.push(2.6, 3.0, -.05, 28):
        k.push(0, 0, .4, 0, 90)
        k.cyl(0, 0, -1.2, .42, .4, 2.5, STONE, 8, bottom=True)
        k.m.pop()
    # stone face in the middle of the back wall
    k.box(0, -1.45, 1.2, 1.9, .5, 2.2, STONE, taper=.1)
    for s in (-1, 1):
        k.box(s * .42, -1.17, 2.3, .4, .1, .3, BLACK)
    k.box(0, -1.17, 1.55, 1.0, .1, .3, BLACK)
    k.box(0, -1.12, 1.9, .3, .25, .55, STONED)
    for s in (-1, 1):
        for i in range(3):
            k.beam((s * (3.3 - i * .5), -1.5, 3.6), (s * (3.35 - i * .5), -1.45, 1.6 + i * .5), .12, MOSSD)


def nest(k):
    for i in range(16):
        a = 2 * math.pi * i / 16
        r = 1.9 + .25 * (i % 2)
        k.beam((r * math.cos(a), r * math.sin(a), .15), (r * math.cos(a + .9), r * math.sin(a + .9), .75 + .15 * (i % 3)), .24, (WOOD, WOODL, WOODD)[i % 3])
    k.lathe([(2.0, 0), (1.7, .45), (.1, .3)], [WOODD, WOOD], 10)
    for x, y, h in ((-.6, .2, 1.5), (.65, .35, 1.3), (.05, -.7, 1.4)):
        k.lathe([(.3, .3), (.52, .3 + h * .3), (.45, .3 + h * .65), (.2, .3 + h * .92), (.03, .3 + h)], [OFF, OFF, SANDD, OFF], 8, x=x, y=y)


def park_fence(k):
    # a big animal pen's fence, one bay broken through
    for x in (-6, -2, 2, 6):
        k.box(x, 0, -.4, .45, .45, 5.2, DGREY)
        k.box(x, 0, 4.8, .55, .55, .2, YEL)
    for z in (.8, 1.7, 2.6, 3.5, 4.3):
        k.beam((-6, 0, z), (-2, 0, z), .1, GREY)
        k.beam((2, 0, z), (6, 0, z), .1, GREY)
        k.beam((-2, 0, z), (-.9 - .1 * z, .5, z - .35), .1, GREY)
        k.beam((2, 0, z), (.8 + .1 * z, .7, z - .4), .1, GREY)
    k.box(-4, .12, 1.8, 1.5, .1, 1.1, YEL)
    k.face([(-4.35, .19, 2.0), (-3.65, .19, 2.0), (-4, .19, 2.7)], BLACK, (-4, -1, 2.3))


def fallen_trunk(k):
    with k.push(0, 0, .75, 6, 0, 90):
        k.lathe([(1.0, -4.5), (.82, -3.9), (.72, 0), (.66, 4.4)], [WOODD, WOOD, WOOD], 9, jitter=.08)
        k.cyl(0, 0, 4.4, .55, .5, .06, WOODL, 9)
    for x in (-2.4, -.4, 1.6):
        k.lathe([(.7, 1.3), (.6, 1.52), (.05, 1.6)], [MOSS, MOSSD], 7, x=x, y=0, jitter=.2, squash=.7)
    for i in range(5):
        a = i * 1.25
        k.beam((-4.4, .3 * math.cos(a), .75 + .3 * math.sin(a)), (-5.6, 1.5 * math.cos(a), max(.1, .75 + 1.4 * math.sin(a))), .2, WOODD)


PARTS = [("TK_MarshalTower", marshal_tower), ("TK_Tents", tents), ("TK_Transporters", transporters), ("TK_Campsite", campsite), ("TK_Crowd", crowd),
         ("TK_BigScreen", big_screen), ("TK_CameraTower", camera_tower), ("TK_Stalls", stalls), ("TK_HayBales", hay), ("TK_Feathers", feathers),
         ("TK_BalloonA", lambda k: balloon(k, RED, WHITE)), ("TK_BalloonB", lambda k: balloon(k, BLUE, YEL)), ("TK_Barn", barn), ("TK_WindTurbine", windmill),
         ("TK_Chalet", chalet), ("TK_Service", service), ("TK_SandbagPost", sandbag_post), ("TK_Watchtower", watchtower), ("TK_WreckTruck", wreck_truck),
         ("TK_Dump", dump), ("TK_TentCamp", tent_camp), ("TK_Hedgehogs", hedgehogs), ("TK_Mesa", mesa), ("TK_Arch", arch), ("TK_SandRocks", sand_rocks),
         ("TK_Ruin", ruin), ("TK_Nest", nest), ("TK_ParkFence", park_fence), ("TK_FallenTrunk", fallen_trunk)]


def main():
    A.new_scene()
    objs = []
    only = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for i, (key, fn) in enumerate(PARTS):
        if only and key not in only:
            continue
        k = K(i + 11)
        fn(k)
        ob = k.mb.build(key)
        bm = bmesh.new()
        bm.from_mesh(ob.data)
        bmesh.ops.triangulate(bm, faces=bm.faces[:])
        bm.to_mesh(ob.data)
        bm.free()
        objs.append((key, ob, None, None, None))
        d = ob.dimensions
        print("PART %-18s %5d tris  %.1f x %.1f x %.1f" % (key, len(ob.data.polygons), d.x, d.y, d.z))
    new = A.finish(os.path.join(tempfile.gettempdir(), "TracksideKit_part.blend") if only else OUT_BLEND)
    if new:
        raise RuntimeError("palette changed: %s" % new)
    F.export_all(objs)


if __name__ == "__main__":
    main()
