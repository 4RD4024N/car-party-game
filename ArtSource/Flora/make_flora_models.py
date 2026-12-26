"""The generated maps' trees, bushes, palms, ferns, hedges and grass, built from the leaf cards of T_Flora_Mask.

  /Applications/Blender.app/Contents/MacOS/Blender -b -P make_flora_models.py [-- Name Name ...]
      -> Assets/_Game/Art/Flora/Models/<Name>.fbx, objects Near and (own light copy) Far

One material (CarParty/Flora) draws a whole plant. Vertex colour: R light reaching this deep into the crown, G the card's
own tone, B what it is: 0 leaf, 0.5 flower, 1 wood. Normals are the crown's, not the cards', so a crown is lit as one round mass.
Metres; the foot stands at the origin. The conifers of the race maps are 1 m tall, scaled by the map.
"""
import json, math, os, random, sys
import bpy
from mathutils import Vector as V, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "..", "Assets", "_Game", "Art", "Flora", "Models")
ATLAS = json.load(open(os.path.join(HERE, "flora_cells.json")))
S = ATLAS["size"]
UP = V((0, 0, 1))
LEAF, FLOWER, WOOD = 0.0, 0.5, 1.0


def uv(cell, u, v, inset=6):
    x, y, w, h = ATLAS["cells"][cell]
    return ((x + inset + (w - 2 * inset) * u) / S, 1 - (y + h - inset * (cell != "x") - (h - 2 * inset) * v) / S)


class Plant:
    def __init__(self, seed):
        self.v, self.n, self.c, self.uv, self.f = [], [], [], [], []
        self.r = random.Random(seed)

    def vert(self, p, n, col, t):
        self.v.append(V(p)); self.n.append(V(n).normalized() if V(n).length > 1e-6 else V(UP)); self.c.append((*col, 1)); self.uv.append(t)
        return len(self.v) - 1

    def card(self, root, along, face, length, width, cell, rows=1, fold=0.0, droop=0.0, light=lambda p: 1.0, normal=None, kind=LEAF, taper=1.0, tone=None):
        """A strip from root along `along`, facing `face`; droop bends it down, fold drops both edges off the middle."""
        along = along.normalized()
        side = along.cross(face)
        side = side.normalized() if side.length > 1e-4 else V((1, 0, 0))
        tone = self.r.random() if tone is None else tone
        cols = (-1, 0, 1) if fold else (-1, 1)
        rowsv = []
        for i in range(rows + 1):
            t = i / rows
            mid = root + along * (length * t) - UP * (droop * length * t * t)
            tan = (along - UP * (2 * droop * t)).normalized()
            up = side.cross(tan).normalized()
            line = []
            for c in cols:
                p = mid + side * (c * width * .5) - up * (abs(c) * fold * width * .5)
                n = normal(p) if normal else up + side * (c * fold)
                line.append(self.vert(p, n, (light(p), tone, kind), uv(cell, c * .5 + .5, t)))
            rowsv.append(line)
        for a, b in zip(rowsv, rowsv[1:]):
            for k in range(len(cols) - 1): self.f.append((a[k], a[k + 1], b[k + 1], b[k]))

    def tube(self, pts, r0, r1, sides=7, flare=0.0, light=1.0):
        rings = []
        n = len(pts) - 1
        for i, p in enumerate(pts):
            t = i / n
            d = (pts[min(i + 1, n)] - pts[max(i - 1, 0)]).normalized()
            x = d.cross(V((0, 1, 0))).normalized(); y = d.cross(x).normalized()
            r = r0 + (r1 - r0) * t + (flare * r0 if i == 0 else 0)
            ring = []
            for k in range(sides + 1):
                a = 2 * math.pi * k / sides
                o = x * math.cos(a) + y * math.sin(a)
                ring.append(self.vert(p + o * r, o, (light, .5, WOOD), uv("bark", k / sides, i % 2 if n > 1 else i, 3)))
            rings.append(ring)
        for a, b in zip(rings, rings[1:]):
            for k in range(sides): self.f.append((a[k + 1], a[k], b[k], b[k + 1]))

    def lump(self, centre, size, light, cell="pile", kind=LEAF, jitter=.1, normal=None):
        """The dark heart of a crown, so nobody sees through it."""
        t = (1 + 5 ** .5) / 2
        ico = [(-1, t, 0), (1, t, 0), (-1, -t, 0), (1, -t, 0), (0, -1, t), (0, 1, t), (0, -1, -t), (0, 1, -t), (t, 0, -1), (t, 0, 1), (-t, 0, -1), (-t, 0, 1)]
        faces = [(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8),
                 (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)]
        q = [V(p).normalized() * (1 + self.r.uniform(-jitter, jitter)) for p in ico]
        for f in faces:
            m = (q[f[0]] + q[f[1]] + q[f[2]]).normalized()
            a = m.cross(UP).normalized() if abs(m.z) < .95 else V((1, 0, 0)); b = m.cross(a)
            ou, ov = self.r.uniform(.3, .7), self.r.uniform(.3, .7)
            ids = []
            for i in f:
                p = centre + V((q[i].x * size.x, q[i].y * size.y, q[i].z * size.z))
                ids.append(self.vert(p, normal(p) if normal else q[i], (light(p) if callable(light) else light, .5, kind),
                                     uv(cell, min(max(ou + q[i].dot(a) * .42, 0), 1), min(max(ov + q[i].dot(b) * .42, 0), 1))))
            self.f.append(tuple(ids))

    def extent(self):
        return max(p.z for p in self.v), max(math.hypot(p.x, p.y) for p in self.v)

    def fit(self, height, radius):
        """Exactly this tall and wide: the maps space and stand plants by their size."""
        h, r = self.extent()
        k = V((radius / r, radius / r, height / h))
        self.v = [V((p.x * k.x, p.y * k.y, p.z * k.z)) for p in self.v]
        self.n = [V((n.x / k.x, n.y / k.y, n.z / k.z)).normalized() for n in self.n]
        return self

    def object(self, name):
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.v, [], self.f)
        me.uv_layers.new(name="UVMap")
        for l in me.loops: me.uv_layers[0].data[l.index].uv = self.uv[l.vertex_index]
        col = me.color_attributes.new("Col", "BYTE_COLOR", "CORNER")
        for l in me.loops: col.data[l.index].color = self.c[l.vertex_index]
        me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
        me.normals_split_custom_set([self.n[l.vertex_index] for l in me.loops])
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        return ob


# ---------- conifers ----------

def conifer(seed, h, rad, tiers, foot=.13, droop=.22, lean=.75, near=True):
    """Whorls of drooping boughs round a dark cone; every whorl a little out of step, the top a single leader."""
    p = Plant(seed); r = p.r
    p.tube([V((0, 0, 0)), V((0, 0, h * .30))] if not near else [V((0, 0, 0)), V((0, 0, h * .12)), V((0, 0, h * .34))], h * .021, h * .014, 7 if near else 4, .5)
    reach = lambda t: rad * ((1 - t) ** .85 * .94 + .06)
    normal = lambda q: V((q.x, q.y, rad * .55))
    light = lambda q: max(.35, min(1.0, .42 + .62 * math.hypot(q.x, q.y) / max(reach(min(max((q.z / h - foot) / (1 - foot), 0), 1)), rad * .12)))
    # heart
    sides = 7 if near else 5
    rings = []
    for z, k in ((foot + .06, .34), (foot + .30, .30), (.86, .06)) if near else ((foot + .03, .62), (foot + .30, .62), (.95, .3)):
        t = (z - foot) / (1 - foot)
        rings.append([p.vert(V((math.cos(2 * math.pi * i / sides) * reach(t) * k, math.sin(2 * math.pi * i / sides) * reach(t) * k, z * h)),
                             V((math.cos(2 * math.pi * i / sides), math.sin(2 * math.pi * i / sides), .5)), (.68 if near else .85, .4, LEAF), uv("needlepile", i % 2, t)) for i in range(sides + 1)])
    for a, b in zip(rings, rings[1:]):
        for i in range(sides): p.f.append((a[i], a[i + 1], b[i + 1], b[i]))
    turn = 0
    for k in range(tiers):
        t = (k + .15) / tiers
        z = (foot + (1 - foot) * (t ** .94)) * h
        L = reach(t)
        n = max(4, round((7 if near else 6) * (1 - t * .3)))
        turn += 2.4
        for i in range(n):
            a = turn + 2 * math.pi * i / n + r.uniform(-.14, .14)
            out = V((math.cos(a), math.sin(a), 0))
            l = L * r.uniform(.9, 1.1)
            tilt = lean * (1 - .75 * t) + r.uniform(-.1, .1)     # roofs over the whorl below, the upper ones flatter
            along = (out - UP * tilt)
            w = l * (1.05 if near else 1.35) + rad * .06
            rows = 1 if not near or t > .45 else 2
            p.card(V((0, 0, z + l * tilt * .8)) + out * l * .03, along, UP + out * .25, l * math.hypot(1, tilt) * 1.05, w, "bough", rows, .34 if near and t < .5 else 0, droop * (1 - t), light, normal)
    # leader
    for a in ((0, 1.57) if near else (0.4,)):
        p.card(V((0, 0, h * .84)), UP, V((math.cos(a), math.sin(a), 0)), h * .17, h * .085, "bough", light=lambda q: 1, normal=normal)
    return p.fit(h, rad)


# ---------- broad leaves ----------

def crown_light(centre, size, lo=.45):
    def f(q):
        d = V(((q.x - centre.x) / size.x, (q.y - centre.y) / size.y, (q.z - centre.z) / size.z))
        return max(lo, min(1.0, .40 + .42 * d.length + .22 * d.z))
    return f


def clump(p, c, size, cards, card, normal, light, under=-.55, flowers=0, fold=.18, inner=.80, tilt=.38):
    p.lump(c, size * inner, lambda q: light(q) * .74, normal=normal)
    r = p.r
    off = r.uniform(0, 6)
    for i in range(cards):
        y = 1 - 2 * (i + .5) / cards
        if y < under: y = under + (y - under) * .3
        ring = math.sqrt(max(0, 1 - y * y)); a = off + i * 2.39996
        n = V((math.cos(a) * ring, math.sin(a) * ring, y))
        at = c + V((n.x * size.x, n.y * size.y, n.z * size.z)) * r.uniform(.84, .98)
        tan = n.cross(UP)
        tan = tan.normalized() if tan.length > .05 else V((1, 0, 0))
        lift = tan.cross(n).normalized() * (1 if tan.cross(n).z > 0 else -1)
        spin = r.uniform(-1.9, 1.9)
        d = (lift * math.cos(spin) + tan * math.sin(spin) + n * r.uniform(tilt * .5, tilt * 1.5)).normalized()
        face = (n - d * n.dot(d)).normalized()
        s = card * r.uniform(.85, 1.15)
        p.card(at - d * s * .5, d, face, s, s, "broad", 1, fold, 0, light, normal)
        if flowers and i < flowers:
            s *= .5
            p.card(at + n * size.length * .07 - d * s * .5, d, face, s, s, "flower", 1, 0, 0, lambda q: 1, normal, FLOWER)


def broadleaf(seed, h, rad, clumps, trunk_h, trunk_r, cards, card, near=True, flowers=0):
    """clumps: (x, y, z, radius x, radius z) as shares of the crown's radius and height; the trunk forks to each."""
    p = Plant(seed); r = p.r
    base = trunk_h * h
    ch = h - base
    crown_c, crown_s = V((0, 0, base + ch * .45)), V((rad, rad, ch * .6))
    light = crown_light(crown_c, crown_s)
    bend = V((r.uniform(-.06, .06) * rad, r.uniform(-.06, .06) * rad, 0))
    fork = bend * 1.5 + V((0, 0, base * .95))
    p.tube([V((0, 0, -.02 * h)), bend * .6 + V((0, 0, base * .3)), fork] if near else [V((0, 0, 0)), fork], trunk_r, trunk_r * .68, 8 if near else 5, .55, .9)
    for i, (x, y, z, rx, rz) in enumerate(clumps):
        c = V((x * rad, y * rad, base + z * ch)); s = V((rx * rad, rx * rad, rz * ch))
        if near: p.tube([fork - UP * base * .06, (fork + c) * .5 + V((x, y, -.4)) * rad * .08, c], trunk_r * .5, trunk_r * .2, 5, 0, .75)
        def normal(q, c=c, s=s):
            a = V(((q.x - c.x) / s.x, (q.y - c.y) / s.y, (q.z - c.z) / s.z))
            b = V(((q.x - crown_c.x) / crown_s.x, (q.y - crown_c.y) / crown_s.y, (q.z - crown_c.z) / crown_s.z))
            return a.normalized() * .6 + b * .5 + UP * .15
        n = max(4, round(cards * (rx / .5) ** 1.4)) if near else 6
        clump(p, c, s, n, card if near else rx * rad * 1.35, normal, light, flowers=flowers, fold=.18 if near else 0, inner=.80 if near else .95)
    return p.fit(h, rad)


ROUND = [(0, 0, .70, .52, .30), (.50, .05, .42, .46, .27), (-.30, .46, .45, .47, .28), (-.26, -.48, .40, .48, .27), (.22, -.30, .62, .42, .25), (.12, .5, .60, .38, .22)]
ROUND_FAR = [(0, 0, .66, .62, .34), (.42, .1, .40, .55, .30), (-.36, .2, .42, .58, .31)]
TALL = [(0, 0, .82, .44, .19), (.22, .14, .64, .58, .22), (-.24, -.12, .52, .64, .23), (.16, -.22, .36, .70, .22), (-.14, .2, .24, .64, .19)]
TALL_FAR = [(0, 0, .78, .56, .23), (.1, 0, .48, .78, .24), (-.05, .05, .24, .74, .20)]
FLAT = [(0, 0, .72, .46, .30), (.56, .1, .52, .42, .27), (-.52, .28, .56, .44, .28), (-.22, -.58, .50, .42, .26), (.36, -.44, .64, .38, .24), (.12, .58, .62, .38, .24)]
FLAT_FAR = [(.35, .1, .56, .58, .34), (-.38, .3, .56, .56, .34), (-.05, -.36, .56, .58, .34)]


def bush(seed, h, rad, lumps, cards, card, near=True, flowers=0):
    p = Plant(seed)
    crown_c, crown_s = V((0, 0, h * .35)), V((rad, rad, h * .7))
    light = crown_light(crown_c, crown_s, .5)
    for x, y, z, rx, rz in lumps:
        c = V((x * rad, y * rad, z * h)); s = V((rx * rad, rx * rad, rz * h))
        normal = lambda q, c=c, s=s: V(((q.x - c.x) / s.x, (q.y - c.y) / s.y, (q.z - c.z) / s.z)).normalized() + UP * .35
        clump(p, c, s, cards if near else 4, card if near else rx * rad * 1.5, normal, light, -.15, flowers if near else 0, .18 if near else 0, .78 if near else .95)
    low = min(q.z for q in p.v) + .06 * h
    for q in p.v: q.z -= low
    return p.fit(h, rad)


MOUND = [(0, 0, .55, .62, .42), (.45, .1, .36, .50, .34), (-.36, .34, .38, .50, .35), (-.2, -.44, .34, .50, .32)]
MOUND_FAR = [(0, 0, .5, .8, .46)]
LOW = [(0, 0, .52, .52, .44), (.52, .08, .42, .44, .38), (-.5, -.06, .44, .46, .40)]


# ---------- palms, ferns, grasses ----------

def palm(seed, h, rad, curve, fronds, trunk_r):
    p = Plant(seed); r = p.r
    top = h * .80
    a = r.uniform(0, 6.28)
    at = lambda t: V((math.cos(a), math.sin(a), 0)) * curve * (t * t) + UP * top * t
    p.tube([at(i / 5) - (UP * .02 * h if i == 0 else V()) for i in range(6)], trunk_r, trunk_r * .62, 7, .6)
    head = at(1)
    normal = lambda q: (q - head) * (1 / rad) + UP * .9
    light = lambda q: max(.5, min(1, .55 + .6 * (q - head).length / rad))
    for i in range(fronds):
        k = i / fronds
        b = i * 2.39996 + r.uniform(-.15, .15)
        rise = 1.15 - 1.45 * k                        # the young ones stand, the old ones hang
        d = V((math.cos(b), math.sin(b), rise))
        L = rad * r.uniform(.92, 1.04)
        p.card(head + UP * .01 * h, d, UP - V((math.cos(b), math.sin(b), 0)) * .3, L, L * .46, "frond", 4, .42, .42 + .25 * (1 - k), light, normal, tone=.25 + .5 * r.random())
    for i in range(3):
        b = i * 2.1
        p.lump(head + V((math.cos(b), math.sin(b), -.5)) * trunk_r * 1.2, V((1, 1, 1.15)) * trunk_r * .72, .8, "bark", WOOD, .02)
    # moved so the foot stays at the origin and the height is the crown's top
    hh, rr = p.extent()
    k = h / hh
    p.v = [q * k for q in p.v]
    return p


def fern(seed, h, rad, fronds=11):
    p = Plant(seed); r = p.r
    normal = lambda q: V((q.x, q.y, rad * .9))
    light = lambda q: min(1, .42 + .7 * math.hypot(q.x, q.y) / rad)
    for i in range(fronds):
        a = i * 2.39996; k = i / fronds
        d = V((math.cos(a), math.sin(a), 1.5 - .9 * k))
        L = rad * r.uniform(1.15, 1.35)
        p.card(V((0, 0, 0)), d, UP - V((math.cos(a), math.sin(a), 0)), L, L * .5, "fern", 3, .3, .62, light, normal)
    return p.fit(h, rad)


def tuft(seed, h, rad, cards, cell="blades", heads=0, spread=.55, lean=.25):
    """Crossed cards of blades (or twigs) scattered round a root; heads: reed-mace on stalks."""
    p = Plant(seed); r = p.r
    normal = lambda q: V((q.x * .5, q.y * .5, rad))
    light = lambda q: min(1, .5 + .6 * q.z / h)
    for i in range(cards):
        a = i * 2.39996; k = math.sqrt(i / max(cards, 1)) * spread * rad
        at = V((math.cos(a) * k, math.sin(a) * k, 0))
        f = a * 1.7 + r.uniform(0, 1)
        s = h * r.uniform(.78, 1.05)
        p.card(at, UP + V((math.cos(a), math.sin(a), 0)) * lean * k / rad, V((math.cos(f), math.sin(f), 0)), s, s * (1.05 if cell == "blades" else 1.0), cell, 1, .12, 0, light, normal)
    for i in range(heads):
        a, k = r.uniform(0, 6.28), r.uniform(.05, .5) * rad
        foot = V((math.cos(a) * k, math.sin(a) * k, 0)); l = h * r.uniform(.85, 1.05)
        d = UP + V((math.cos(a), math.sin(a), 0)) * .08
        p.tube([foot, foot + d * l], h * .006, h * .004, 3)
        p.tube([foot + d * l * .82, foot + d * l * .96], h * .018, h * .016, 5)
    return p.fit(h, rad)


# ---------- clipped rows ----------

def hedge(seed, length, h, w, per_m, card, lift=0.0, round_top=.0, near=True, step=1.0):
    """A clipped hedge along Y with loose leaves breaking its edges; the tea rows are the same, wider and domed."""
    p = Plant(seed); r = p.r
    n = max(1, round(length / step))
    prof = [(-.5, 0), (-.5, .72 if round_top else .94), (-.30 if round_top else -.42, 1), (.30 if round_top else .42, 1), (.5, .72 if round_top else .94), (.5, 0)]
    def normal(q): return V((q.x / w * 1.4, 0, max(0, (q.z + lift) / h - .25) * 1.2))
    light = lambda q: .55 + .45 * min(1, max(0, (q.z + lift) / h))
    for i in range(n):
        y0, y1 = -length / 2 + length * i / n, -length / 2 + length * (i + 1) / n
        for (xa, za), (xb, zb) in zip(prof, prof[1:]):
            q = [V((xa * w * .94, y0, za * h - lift)), V((xa * w * .94, y1, za * h - lift)), V((xb * w * .94, y1, zb * h - lift)), V((xb * w * .94, y0, zb * h - lift))]
            high = min(1, math.hypot((xb - xa) * w, (zb - za) * h) / step)
            flip = i % 2
            t = [(flip, 0), (1 - flip, 0), (1 - flip, high), (flip, high)]
            p.f.append(tuple(p.vert(a, normal(a), (light(a) * .8, .5, LEAF), uv("pile", *b)) for a, b in zip(q, t))[::-1])
    for y, s in ((-length / 2, -1), (length / 2, 1)):
        ids = [p.vert(V((x * w * .94, y, z * h - lift)), V((0, s, .3)), (.6, .5, LEAF), uv("pile", x + .5, z)) for x, z in prof]
        p.f.append(tuple(ids if s < 0 else ids[::-1]))
    if near:
        for i in range(round(per_m * length)):
            y = -length / 2 + length * (i + r.random()) / (per_m * length)
            k = r.random()
            if k < .5: x, z, nn = r.uniform(-.44, .44), .99, V((0, 0, 1))
            else:
                sg = 1 if k < .75 else -1
                x, z, nn = .49 * sg, r.uniform(.25, .92), V((sg, 0, .15)).normalized()
            t = nn.cross(V((0, 1, 0))).normalized(); a = r.uniform(0, 6.28)
            d = (t * math.cos(a) + V((0, 1, 0)) * math.sin(a) + nn * .35).normalized()
            s = card * r.uniform(.8, 1.2)
            p.card(V((x * w, y, z * h - lift)) - d * s * .5, d, (nn - d * nn.dot(d)).normalized(), s, s, "broad", 1, 0, 0, light, normal)
    return p


# ---------- the list: name -> near, far (None: the map's own picture card, TreeLook) ----------

def con(seed, h, rad, tiers, **k): return lambda: (conifer(seed, h, rad, tiers, **k), conifer(seed, h, rad, max(5, tiers // 2), near=False, **k))
def tree(seed, h, rad, near, far, trunk_h, trunk_r, cards, card): return lambda: (broadleaf(seed, h, rad, near, trunk_h, trunk_r, cards, card), broadleaf(seed, h, rad, far, trunk_h, trunk_r, cards, card, False))
def shrub(seed, h, rad, shape, cards, card, flowers=0): return lambda: (bush(seed, h, rad, shape, cards, card, True, flowers), bush(seed, h, rad, MOUND_FAR, cards, card, False))
def one(f, *a, **k): return lambda: (f(*a, **k), None)

PLANTS = {
    "Fir_A": con(11, 1, .29, 12), "Fir_B": con(12, 1, .26, 13, droop=.28), "Fir_C": con(13, 1, .25, 11, foot=.17, lean=.6),
    "Spruce_A": con(21, 1, .20, 14, lean=.95), "Spruce_B": con(22, 1, .185, 15, lean=1.05),
    "SpruceTall": con(31, 18, 3.0, 16, lean=1.0), "SpruceMid": con(32, 11, 2.2, 13, lean=.85), "SpruceYoung": con(33, 5.5, 1.4, 10, foot=.07),
    "Alder_A": tree(41, 13, 3.0, TALL, TALL_FAR, .22, .24, 15, 2.1), "Alder_B": tree(42, 9.5, 2.8, TALL, TALL_FAR, .24, .20, 13, 1.9),
    "Chestnut": tree(43, 12, 5.5, ROUND, ROUND_FAR, .30, .42, 19, 2.7), "Hazel": shrub(44, 3.6, 2.1, MOUND, 12, 1.3),
    "Street_Round": tree(51, 7.3, 2.7, ROUND, ROUND_FAR, .34, .17, 15, 1.45), "Street_Tall": tree(52, 8.8, 1.65, TALL, TALL_FAR, .24, .15, 11, 1.25),
    "Street_Umbrella": tree(53, 8.4, 3.6, FLAT, FLAT_FAR, .46, .20, 15, 1.7),
    "Bush_Round": shrub(61, 1.3, .95, MOUND, 9, .62), "Bush_Wide": shrub(62, 1.0, 1.25, LOW, 10, .62), "Bush_Flowering": shrub(63, 1.5, .95, MOUND, 9, .60, 5),
    "Palm_A": one(palm, 71, 9.1, 4.6, 1.1, 14, .24), "Palm_B": one(palm, 72, 11.0, 5.2, 1.7, 15, .27), "Palm_C": one(palm, 73, 7.8, 3.9, .5, 13, .23),
    "Kapok": one(broadleaf, 74, 14, 5.2, FLAT, .52, .46, 17, 2.7),
    "Fern": one(fern, 81, 1.2, 1.4), "Reeds": one(tuft, 82, 2.4, 1.3, 9, heads=7), "TallGrass": one(tuft, 83, 1.3, 1.6, 11, spread=.75),
    "DryScrub": one(tuft, 84, 1.0, .75, 5, "twig", spread=.25), "DeadScrub": one(tuft, 85, .8, .62, 4, "twig", spread=.2), "StrawTuft": one(tuft, 86, .8, .75, 6, spread=.5),
    "Hedge_4m": one(hedge, 91, 4, 1.0, .8, 14, .42), "Hedge_3m": one(hedge, 92, 3, 1.0, .8, 14, .42), "Hedge_2m": one(hedge, 93, 2, 1.0, .8, 14, .42),
    "TeaRow": lambda: (hedge(94, 10, 1.2, 3.0, 11, .85, .3, .3, True, 1.25), hedge(94, 10, 1.2, 3.0, 0, 1, .3, .3, False, 5)),
    "GrassClump": one(tuft, 95, .34, .30, 3, spread=.3),
}


def main():
    wanted = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else list(PLANTS)
    os.makedirs(OUT, exist_ok=True)
    for name in wanted:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        near, far = PLANTS[name]()
        near.object("Near")
        if far: far.object("Far")
        tris = lambda p: sum(len(f) - 2 for f in p.f) if p else 0
        h, r = near.extent()
        print("PLANT %-16s %4d / %3d tris  %.2f m tall, %.2f m across" % (name, tris(near), tris(far), h, r * 2))
        bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + ".fbx"), object_types={"MESH"}, bake_space_transform=True, axis_forward="-Z", axis_up="Y",
                                 apply_scale_options="FBX_SCALE_ALL", mesh_smooth_type="OFF", colors_type="LINEAR", bake_anim=False, use_custom_props=False)


main()
