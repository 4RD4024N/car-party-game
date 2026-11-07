# HIRSIZ POLİS map 3: "Altına Hücum Kasabası" (MapPlan 3.20.3) - a whole-scene model, exported to
# Assets/_Game/Art/Arenas/CopsWest.fbx and assembled into Map_Cops_West by PrototypeBuilder.CopsWest.cs.
#
# A Wild West gold-rush town on a dusty afternoon. Blender X = east-west, Y = north-south, z up; ground at z = 0.
#
#   y=+88  ----------------------------- canyon wall ------------------------------------------
#          hideout barn NW        panning camp, shack, windmill        steam train + depot (escape 2)
#   y=+26  ~ north bank ~~~~~~~~~~~~~~~~+======= MESA (rock, 21 m), cross gallery inside =======
#          ~~ deep pool ~~ FORD ~~ deep ~| waterfall      tunnel A            tunnel B
#   y=-14  ~ south bank, river road ~~~~+======================================================
#   y=-27  north row of the main street          water tower        mine yard, headframe, stamp mill
#   y=-40/-58  MAIN STREET (escape 1 at the west end; sheriff's office on the south side)
#   y=-78  south row, then the back alley, then the canyon wall at y=-90
#
# Two ways over the line between the halves: the ford (24 m wide, 0.2 m of water, deep pools each side: Soaked) and the
# two mine-cart tunnels through the mesa, with moving carts on rails along one wall and a gold gallery linking them.
#
# Prefixes (PrototypeBuilder.SetupPrefixedObjects): ROAD_/SOLID_ mesh colliders, COL_ invisible colliders, BLD_/DECO_/
# WATER_ looks only, BRK_ networked knock-over props, MOV_ set up by the builder (CopsWestRig moves them), MK_ empties.
#
# Run: blender -b --factory-startup --python ArtSource/Maps/_build/CopsWest.py
import sys, os, math, json
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import arena_lib as L
from arena_lib import MB, mk, face_dir_deg

OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas", "CopsWest.fbx")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "CopsWest.blend")
REPORT = os.path.join(HERE, "CopsWest_report.json")

# ---- palette: the nearest cell there is (never a new one)
_orig = L.cell_of
_snap, _pal = {}, []


def near(h):
    h = h.lower().lstrip("#")
    if h in _snap:
        return _snap[h]
    if not _pal:
        for cy in range(16):
            for cx in range(16):
                r, g, b, a = L._cellpx(cx, cy)
                _pal.append(("%02x%02x%02x" % (r, g, b), (r, g, b)))
    rgb = tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))
    best = min(_pal, key=lambda e: sum((e[1][k] - rgb[k]) ** 2 for k in range(3)))
    _snap[h] = best[0]
    return best[0]


L.cell_of = lambda h: _orig(near(h))
L.new_scene()
INFO = {}

# ---- colours (palette cells, by the surface they carry)
STREET, STREET2, RUT = "b89868", "be9c70", "a8845a"
ROADD, ROADD2 = "a8845a", "b08a5a"
BAD = ["be9c70", "b89868", "b08a5a", "e6d3a8", "be9c70", "b08a5a"]
GRAVEL, GRAVEL2 = "8c806b", "8c7f6b"
BANK, MUD, MUD2 = "8a6a44", "5c452e", "403326"
FORDBED, FORDBED2, POOLBED = "a89f8c", "8c8578", "2b261f"
TUNFLOOR, TUNFLOOR2 = "5c452e", "66543d"
STRATA = ["a8845a", "8a6a44", "b08a5a", "66543d", "8a6e48"]
TUNROCK = ["5b5146", "665c52", "45454a", "5b5146"]
W_DARK, W_MID, W_LIGHT, W_PALE, W_OLD = "4b3524", "6e4a2a", "7a5a3c", "9e7a4c", "5e4a36"
W_TAN, W_BROWN = "c48d55", "8a4a22"
BARN, BARN2 = "9e402e", "a6402f"
P_CREAM, P_SAND, P_WHITE, P_TEAL, P_BLUE, P_WINE, P_RUST, P_OCHRE = "f0e6d0", "d9c79e", "f4ecd8", "5f7a6b", "3d5485", "7a2024", "c66a3d", "a38d3e"
STONE, STONE2, BRICK, BRICK2 = "a89f8c", "8c8578", "8f4230", "7a3e30"
IRON, IRON2, RUST, RUST2 = "2a2a2e", "3a3c41", "8c3d24", "69391c"
GLASS, LAMP = "3b4f60", "ffe27a"
GOLD, GOLD2 = "ffcc33", "d9b226"
BLACK = "18181a"
ROOF1, ROOF2 = "5e4a36", "4b3524"
CANVAS, CANVAS2 = "e2cfa3", "d8c68a"
HAY, HAY2 = "dbb85c", "b89966"
CACT, CACT2 = "3f7a3a", "4a7838"
WATER_POOL, WATER_FORD, FOAM = "4aa58e", "58a6b8", "f0ece0"
RED, FIRE = "c8403a", "ff591a"

# ---- layout numbers shared with PrototypeBuilder.CopsWest.cs (it reads markers, these only explain them)
FORD_X0, FORD_X1 = -70.0, -46.0
WATER_Z = -0.25
TUN_A = (30.0, 42.0)
TUN_B = (70.0, 82.0)
GAL_Y = (-1.0, 8.0)
MESA_S, MESA_N = -20.0, 26.0
MESA_W = -6.0
TUN_TOP = 7.0
GAL_TOP = 6.0


def hsh(x, y, k=0):
    v = math.sin(x * 12.9898 + y * 78.233 + k * 37.719) * 43758.5453
    return v - math.floor(v)


def river_y(x):
    return 4.0 + river_off(x)


def river_off(x):
    # hold the last value under the mesa, then back to none well inside it
    xc = min(x, -4.0)
    o = 3.0 * math.sin(xc / 23.0 + 0.5)
    if x > -4.0:
        o *= max(0.0, 1.0 - (x + 4.0) / 8.0)
    return o


def ford_weight(x):
    if x < -72.0 or x > -44.0:
        return 0.0
    if x < -70.0:
        return (x + 72.0) / 2.0
    if x > -46.0:
        return (-44.0 - x) / 2.0
    return 1.0


def _pool(d):
    if d >= 12.0:
        return 0.0
    if d >= 10.5:
        return -0.2 * (12.0 - d) / 1.5
    if d >= 9.0:
        return -0.2 - 0.5 * (10.5 - d) / 1.5
    if d >= 7.5:
        return -0.7 - 0.8 * (9.0 - d) / 1.5
    if d >= 6.0:
        return -1.5 - 0.7 * (7.5 - d) / 1.5
    return -2.2


def _ford(d):
    if d >= 12.0:
        return 0.0
    if d >= 9.0:
        return -0.45 * (12.0 - d) / 3.0
    return -0.45


FLATS = [(-88.0, 58.0, 24.0), (96.0, 62.0, 18.0), (-42.0, 38.0, 8.0), (-22.0, 48.0, 8.0), (-6.0, 71.0, 12.0), (20.0, 66.0, 7.0),
         (-94.0, 76.0, 18.0), (97.0, 80.0, 18.0), (50.0, 80.0, 34.0)]


def rolling(x, y):
    if y < 46.0:
        return 0.0
    w = min(1.0, (y - 46.0) / 10.0)
    for fx, fy, fr in FLATS:
        w = min(w, max(0.0, (math.hypot(x - fx, y - fy) - fr) / 10.0))
    n = math.sin(x * 0.11 + 1.3) * math.cos(y * 0.13 - 0.7) * 0.6 + math.sin(x * 0.05 - y * 0.07) * 0.4
    return 0.2 * n * w


def height(x, y):
    h = rolling(x, y)
    if x < 2.0 and -24.0 < y < 34.0:
        d = abs(y - river_y(x))
        wf = ford_weight(x)
        r = _pool(d) * (1.0 - wf) + _ford(d) * wf
        if x > -2.0:
            r *= (2.0 - x) / 4.0
        h += r
    return h


# =====================================================================================================================
# Mesh helpers
# =====================================================================================================================
def boxf(mb, x0, x1, y0, y1, z0, z1, col, top=None, skip=("-z",)):
    if x0 > x1:
        x0, x1 = x1, x0
    if y0 > y1:
        y0, y1 = y1, y0
    if "+z" not in skip:
        mb.face([(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], top or col, hint=(0, 0, 1))
    if "-z" not in skip:
        mb.face([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], col, hint=(0, 0, -1))
    if "+x" not in skip:
        mb.face([(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)], col, hint=(1, 0, 0))
    if "-x" not in skip:
        mb.face([(x0, y0, z0), (x0, y1, z0), (x0, y1, z1), (x0, y0, z1)], col, hint=(-1, 0, 0))
    if "+y" not in skip:
        mb.face([(x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)], col, hint=(0, 1, 0))
    if "-y" not in skip:
        mb.face([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], col, hint=(0, -1, 0))


def beam(mb, a, b, t, col, caps=True):
    """A square bar from a to b, t thick."""
    a, b = Vector(a), Vector(b)
    d = b - a
    if d.length < 1e-6:
        return
    d.normalize()
    u = d.cross(Vector((0, 0, 1)))
    if u.length < 0.05:
        u = d.cross(Vector((1, 0, 0)))
    u.normalize()
    v = d.cross(u)
    v.normalize()
    h = t / 2.0
    corners = [u * h + v * h, u * -h + v * h, u * -h + v * -h, u * h + v * -h]
    for i in range(4):
        c0, c1 = corners[i], corners[(i + 1) % 4]
        mid = (c0 + c1) / 2.0
        mb.face([a + c0, b + c0, b + c1, a + c1], col, hint=tuple(mid))
    if caps:
        mb.face([a + c for c in corners], col, hint=tuple(-d))
        mb.face([b + c for c in corners], col, hint=tuple(d))


def tube(mb, a, b, r, n, col, caps=True, col2=None):
    """A round bar from a to b (radius r, n sides)."""
    a, b = Vector(a), Vector(b)
    d = b - a
    d.normalize()
    u = d.cross(Vector((0, 0, 1)))
    if u.length < 0.05:
        u = d.cross(Vector((1, 0, 0)))
    u.normalize()
    v = d.cross(u)
    ring = [u * (math.cos(2 * math.pi * i / n) * r) + v * (math.sin(2 * math.pi * i / n) * r) for i in range(n)]
    for i in range(n):
        c0, c1 = ring[i], ring[(i + 1) % n]
        mb.face([a + c0, b + c0, b + c1, a + c1], col, hint=tuple((c0 + c1) / 2.0))
    if caps:
        mb.face([a + c for c in ring], col2 or col, hint=tuple(-d))
        mb.face([b + c for c in ring], col2 or col, hint=tuple(d))


def rim(mb, R, th, y0, y1, n, col):
    """A wheel's flat ring about the local Y axis: one closed band (a ring of bars would overlap at every joint)."""
    ro, ri = R + th / 2.0, R - th / 2.0
    for i in range(n):
        a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        c0, s0, c1, s1 = math.cos(a0), math.sin(a0), math.cos(a1), math.sin(a1)
        cm, sm = math.cos((a0 + a1) / 2), math.sin((a0 + a1) / 2)
        mb.face([(c0 * ro, y0, s0 * ro), (c1 * ro, y0, s1 * ro), (c1 * ro, y1, s1 * ro), (c0 * ro, y1, s0 * ro)], col, hint=(cm, 0, sm))
        mb.face([(c0 * ri, y0, s0 * ri), (c1 * ri, y0, s1 * ri), (c1 * ri, y1, s1 * ri), (c0 * ri, y1, s0 * ri)], col, hint=(-cm, 0, -sm))
        mb.face([(c0 * ri, y1, s0 * ri), (c1 * ri, y1, s1 * ri), (c1 * ro, y1, s1 * ro), (c0 * ro, y1, s0 * ro)], col, hint=(0, 1, 0))
        mb.face([(c0 * ri, y0, s0 * ri), (c1 * ri, y0, s1 * ri), (c1 * ro, y0, s1 * ro), (c0 * ro, y0, s0 * ro)], col, hint=(0, -1, 0))


def cone(mb, cx, cy, z0, z1, r0, r1, n, col, top=True, bottom=False):
    pts0 = [(cx + math.cos(2 * math.pi * i / n) * r0, cy + math.sin(2 * math.pi * i / n) * r0, z0) for i in range(n)]
    pts1 = [(cx + math.cos(2 * math.pi * i / n) * r1, cy + math.sin(2 * math.pi * i / n) * r1, z1) for i in range(n)]
    for i in range(n):
        j = (i + 1) % n
        ang = 2 * math.pi * (i + 0.5) / n
        mb.face([pts0[i], pts0[j], pts1[j], pts1[i]], col, hint=(math.cos(ang), math.sin(ang), 0.0))
    if top and r1 > 1e-4:
        mb.face(pts1, col, hint=(0, 0, 1))
    if bottom and r0 > 1e-4:
        mb.face(pts0, col, hint=(0, 0, -1))


def blob(mb, cx, cy, r, h, seed, cols, sink=0.6):
    """A rock pillar: rings narrowing upward, jittered."""
    n = 9
    levels = [(-sink, 1.08), (h * 0.22, 1.0), (h * 0.5, 0.82), (h * 0.78, 0.68), (h, 0.46)]
    rings = []
    for k, (z, s) in enumerate(levels):
        ring = []
        for i in range(n):
            a = 2 * math.pi * i / n + 0.2 * hsh(seed, k)
            rr = r * s * (0.8 + 0.36 * hsh(i, k, seed))
            ring.append((cx + math.cos(a) * rr, cy + math.sin(a) * rr, z + (0.0 if k == 0 else 0.3 * hsh(k, i, seed + 3))))
        rings.append(ring)
    for k in range(len(rings) - 1):
        col = cols[(k + seed) % len(cols)]
        for i in range(n):
            j = (i + 1) % n
            q = [rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]]
            mx = sum(p[0] for p in q) / 4 - cx
            my = sum(p[1] for p in q) / 4 - cy
            mb.face(q[:3], col, hint=(mx, my, 0.3))
            mb.face([q[0], q[2], q[3]], col, hint=(mx, my, 0.3))
    top = rings[-1]
    c = (cx, cy, h + 0.45)
    for i in range(n):
        mb.face([top[i], top[(i + 1) % n], c], cols[(i + seed) % len(cols)], hint=(0, 0, 1))


_glyph = {}


def glyphs(s):
    """Triangles (x, y) of a text line, centred on x, with its width and height (Blender's built-in font)."""
    if s in _glyph:
        return _glyph[s]
    cu = bpy.data.curves.new("txt", "FONT")
    cu.body = s
    cu.size = 1.0
    cu.align_x = "CENTER"
    ob = bpy.data.objects.new("txt", cu)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.update()
    deps = bpy.context.evaluated_depsgraph_get()
    ev = ob.evaluated_get(deps)
    me = ev.to_mesh()
    me.calc_loop_triangles()
    tris = [[tuple(me.vertices[i].co[:2]) for i in t.vertices] for t in me.loop_triangles]
    ev.to_mesh_clear()
    bpy.data.objects.remove(ob)
    bpy.data.curves.remove(cu)
    if not tris:
        raise RuntimeError("no glyphs for " + s)
    xs = [p[0] for t in tris for p in t]
    ys = [p[1] for t in tris for p in t]
    res = (tris, max(xs) - min(xs), max(ys) - min(ys), (min(ys) + max(ys)) / 2.0, (min(xs) + max(xs)) / 2.0)
    _glyph[s] = res
    return res


class Front:
    """Boxes given along a building's front: v > 0 goes in, v < 0 out to the street; sgn +1: its front faces +y."""

    def __init__(self, mb, yf, sgn):
        self.mb, self.yf, self.sgn = mb, yf, sgn

    def Y(self, v):
        return self.yf - self.sgn * v

    def box(self, x0, x1, v0, v1, z0, z1, col, top=None, skip=("b",)):
        fr = "+y" if self.sgn > 0 else "-y"
        bk = "-y" if self.sgn > 0 else "+y"
        name = {"f": fr, "k": bk, "l": "-x", "r": "+x", "t": "+z", "b": "-z"}
        boxf(self.mb, x0, x1, self.Y(v0), self.Y(v1), z0, z1, col, top, tuple(name[k] for k in skip))

    def quad(self, x0, x1, v, z0, z1, col):
        y = self.Y(v)
        self.mb.face([(x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1)], col, hint=(0, self.sgn, 0))

    def slope(self, x0, x1, v0, z0, v1, z1, col, under=None, th=0.06):
        """A slanted sheet from (v0, z0) to (v1, z1), its top coloured col, with an underside."""
        y0, y1 = self.Y(v0), self.Y(v1)
        self.mb.face([(x0, y0, z0), (x1, y0, z0), (x1, y1, z1), (x0, y1, z1)], col, hint=(0, 0, 1))
        if under:
            self.mb.face([(x0, y0, z0 - th), (x1, y0, z0 - th), (x1, y1, z1 - th), (x0, y1, z1 - th)], under, hint=(0, 0, -1))
            self.mb.face([(x0, y1, z1 - th), (x1, y1, z1 - th), (x1, y1, z1), (x0, y1, z1)], under, hint=(0, self.sgn if v1 < v0 else -self.sgn, 0))

    def text(self, s, xc, zc, size, v, col, maxw=None):
        tris, w, h, my, mx = glyphs(s)
        k = size / h
        if maxw and w * k > maxw:
            k = maxw / w
        y = self.Y(v)
        for t in tris:
            pts = []
            for (tx, ty) in t:
                dx = (tx - mx) * k
                pts.append((xc - self.sgn * dx, y, zc + (ty - my) * k))
            self.mb.face(pts, col, hint=(0, self.sgn, 0))

    def window(self, xc, zc, w, h, frame=P_CREAM, shut=None):
        hw, hh = w / 2.0, h / 2.0
        t = 0.09
        self.box(xc - hw - t, xc + hw + t, -0.07, 0.0, zc + hh, zc + hh + t, frame, skip=("k",))
        self.box(xc - hw - t, xc + hw + t, -0.07, 0.0, zc - hh - t, zc - hh, frame, skip=("k",))
        self.box(xc - hw - t, xc - hw, -0.07, 0.0, zc - hh, zc + hh, frame, skip=("k", "t", "b"))
        self.box(xc + hw, xc + hw + t, -0.07, 0.0, zc - hh, zc + hh, frame, skip=("k", "t", "b"))
        self.quad(xc - hw, xc + hw, -0.03, zc - hh, zc + hh, GLASS)
        self.box(xc - 0.03, xc + 0.03, -0.05, -0.03, zc - hh, zc + hh, frame, skip=("k", "t", "b"))
        self.box(xc - hw, xc + hw, -0.06, -0.03, zc - 0.03, zc + 0.03, frame, skip=("k", "l", "r"))
        if shut:
            self.box(xc - hw - t - 0.42, xc - hw - t - 0.03, -0.05, 0.0, zc - hh, zc + hh, shut, skip=("k",))
            self.box(xc + hw + t + 0.03, xc + hw + t + 0.42, -0.05, 0.0, zc - hh, zc + hh, shut, skip=("k",))

    def door(self, xc, z0, w, h, col=W_DARK, frame=P_CREAM):
        hw = w / 2.0
        t = 0.12
        self.box(xc - hw - t, xc + hw + t, -0.08, 0.0, z0 + h, z0 + h + t, frame, skip=("k",))
        self.box(xc - hw - t, xc - hw, -0.08, 0.0, z0, z0 + h, frame, skip=("k", "t"))
        self.box(xc + hw, xc + hw + t, -0.08, 0.0, z0, z0 + h, frame, skip=("k", "t"))
        self.quad(xc - hw, xc + hw, -0.03, z0, z0 + h, col)
        self.box(xc - 0.03, xc + 0.03, -0.05, -0.03, z0, z0 + h, BLACK, skip=("k", "t"))


COL_BOXES = []   # footprints of the town's solid blocks: one invisible collider mesh


def col(x0, x1, y0, y1, z1=8.0, z0=-1.0):
    # every block its own bottom and top height: blocks that overlap never share a plane
    k = len(COL_BOXES) * 0.004
    COL_BOXES.append((min(x0, x1), max(x0, x1), min(y0, y1), max(y0, y1), z0 - k, z1 + k))


def building(name, x0, x1, yf, sgn, depth, eave, top, wall, wall2, trim, roof=ROOF1, roof2=ROOF2, sign=None, signcol=W_DARK, textcol=P_CREAM,
             floors=1, porch=True, door_w=1.8, balcony=False, stepped=True, windows=True, doorx=None, mb=None, build=True):
    """A false-front town building: a clapboard body, a tall parapet with a cornice and signboard, gabled roof behind, a
    boardwalk with an awning on posts. Its collider (invisible) takes in the boardwalk: no kerbs for a car to catch."""
    mb = mb or MB()
    F = Front(mb, yf, sgn)
    w = x1 - x0
    xm = (x0 + x1) / 2.0
    # body
    F.box(x0, x1, 0.0, depth, -0.4, eave, wall, skip=("b", "t"))
    # clapboard on the front and the sides, every other band
    z = 0.3
    i = 0
    while z < eave - 0.5:
        if i % 2 == 0:
            F.quad(x0 + 0.02, x1 - 0.02, -0.012, z, min(z + 0.55, eave - 0.45), wall2)
            for s, xx in ((-1, x0 - 0.012), (1, x1 + 0.012)):
                ya, yb = F.Y(0.04), F.Y(depth - 0.04)
                mb.face([(xx, ya, z), (xx, yb, z), (xx, yb, min(z + 0.55, eave - 0.05)), (xx, ya, min(z + 0.55, eave - 0.05))], wall2, hint=(s, 0, 0))
        z += 0.55
        i += 1
    # corner boards
    F.box(x0 - 0.04, x0 + 0.16, -0.04, 0.0, 0.0, eave - 0.45, trim, skip=("k", "t"))
    F.box(x1 - 0.16, x1 + 0.04, -0.04, 0.0, 0.0, eave - 0.45, trim, skip=("k", "t"))
    # roof
    rz = min(eave + 0.22 * w, top - 0.25)
    va, vb = 0.28, depth + 0.3
    nrow = 4
    for k in range(nrow):
        v0 = va + (vb - va) * k / nrow
        v1 = va + (vb - va) * (k + 1) / nrow
        c = roof if k % 2 == 0 else roof2
        ya, yb = F.Y(v0), F.Y(v1)
        for (xe, sx) in ((x0 - 0.25, -1.0), (x1 + 0.25, 1.0)):
            mb.face([(xe, ya, eave - 0.06), (xm, ya, rz), (xm, yb, rz), (xe, yb, eave - 0.06)], c, hint=(sx, 0, 1))
            mb.face([(xe, ya, eave - 0.12), (xm, ya, rz - 0.06), (xm, yb, rz - 0.06), (xe, yb, eave - 0.12)], W_DARK, hint=(-sx, 0, -1))
    yb = F.Y(depth)
    mb.face([(x0, yb, eave), (x1, yb, eave), (xm, yb, rz - 0.07)], wall, hint=(0, -sgn, 0))
    # parapet (the false front)
    pz = eave - 0.45
    F.box(x0 - 0.05, x1 + 0.05, -0.2, 0.26, pz, top - (1.0 if stepped else 0.0), wall, skip=("t",) if not stepped else ())
    if stepped:
        F.box(xm - w * 0.3, xm + w * 0.3, -0.2, 0.26, top - 1.0, top, wall, skip=("b",))
        F.box(xm - w * 0.3 - 0.1, xm + w * 0.3 + 0.1, -0.3, 0.32, top, top + 0.18, trim, skip=())
        F.box(x0 - 0.15, xm - w * 0.3, -0.3, 0.32, top - 1.0, top - 0.86, trim, skip=())
        F.box(xm + w * 0.3, x1 + 0.15, -0.3, 0.32, top - 1.0, top - 0.86, trim, skip=())
    else:
        F.box(x0 - 0.15, x1 + 0.15, -0.3, 0.32, top, top + 0.18, trim, skip=())
    F.box(x0 - 0.1, x1 + 0.1, -0.27, -0.2, pz, pz + 0.16, trim, skip=("k",))
    # sign
    sz = (pz + top) / 2.0 + 0.1
    if sign:
        sw = w * 0.62
        F.box(xm - sw / 2, xm + sw / 2, -0.33, -0.2, sz - 0.62, sz + 0.62, signcol, skip=("k",))
        F.box(xm - sw / 2 - 0.08, xm + sw / 2 + 0.08, -0.36, -0.2, sz + 0.62, sz + 0.7, trim, skip=("k",))
        F.box(xm - sw / 2 - 0.08, xm + sw / 2 + 0.08, -0.36, -0.2, sz - 0.7, sz - 0.62, trim, skip=("k",))
        F.text(sign, xm, sz, 0.8, -0.35, textcol, maxw=sw * 0.88)
    # door and windows
    dx = doorx if doorx is not None else xm
    F.door(dx, 0.24 if porch else 0.02, door_w, 2.5)
    if windows:
        n = max(2, int(w / 4.5))
        for k in range(n):
            xc = x0 + (k + 0.5) * w / n
            if abs(xc - dx) > door_w / 2.0 + 1.0:
                F.window(xc, 1.75, 1.3, 1.5, trim)
            if floors > 1:
                F.window(xc, 5.4, 1.1, 1.5, trim, W_MID)
        for s, xx in ((-1, x0), (1, x1)):
            for vv in (depth * 0.3, depth * 0.7):
                yc = F.Y(vv)
                xo = xx + s * 0.05
                mb.face([(xo, yc - 0.6, 1.1), (xo, yc + 0.6, 1.1), (xo, yc + 0.6, 2.4), (xo, yc - 0.6, 2.4)], GLASS, hint=(s, 0, 0))
                boxf(mb, xx + (s * 0.1 if s < 0 else 0), xx + (s * 0.1 if s > 0 else 0), yc - 0.7, yc + 0.7, 2.4, 2.5, trim, skip=())
                boxf(mb, xx + (s * 0.1 if s < 0 else 0), xx + (s * 0.1 if s > 0 else 0), yc - 0.7, yc + 0.7, 1.0, 1.1, trim, skip=())
    # boardwalk and awning
    if porch:
        F.box(x0 - 0.03, x1 + 0.03, -2.8, 0.0, 0.0, 0.24, W_OLD, top=W_LIGHT, skip=("b", "k"))
        p = x0 + 0.4
        k = 0
        while p < x1 - 0.2:
            pe = min(p + 0.8, x1 - 0.1)
            if k % 2 == 0:
                F.mb.face([(p, F.Y(-2.75), 0.252), (pe, F.Y(-2.75), 0.252), (pe, F.Y(-0.1), 0.252), (p, F.Y(-0.1), 0.252)], W_PALE, hint=(0, 0, 1))
            p += 0.8
            k += 1
        # posts, awning
        np_ = max(2, int(w / 4.0))
        top_post = 3.9 if balcony else 3.3
        for k in range(np_ + 1):
            xp = x0 + 0.2 + (w - 0.4) * k / np_
            F.box(xp - 0.1, xp + 0.1, -2.62, -2.42, 0.24, top_post, W_LIGHT, skip=("b", "t") if not balcony else ("b", "t"))
        if balcony:
            F.box(x0 - 0.02, x1 + 0.02, -2.76, 0.0, 3.9, 4.06, W_OLD, top=W_LIGHT, skip=("k",))
            for k in range(int(w / 0.9)):
                xp = x0 + 0.3 + k * 0.9
                F.box(xp - 0.03, xp + 0.03, -2.66, -2.6, 4.06, 4.95, W_MID, skip=("b", "t"))
            F.box(x0 + 0.1, x1 - 0.1, -2.7, -2.56, 4.95, 5.05, W_PALE, skip=())
            for side in (x0 + 0.1, x1 - 0.1):
                F.box(side - 0.05, side + 0.05, -2.54, -0.02, 4.96, 5.06, W_PALE, skip=())
        else:
            na = max(2, int(w / 1.6))
            for k in range(na):
                xa, xb = x0 + w * k / na, x0 + w * (k + 1) / na
                F.slope(xa, xb, 0.0, 3.82, -2.85, 3.3, W_LIGHT if k % 2 == 0 else W_OLD, under=W_DARK)
            F.box(x0 + 0.05, x1 - 0.05, -0.05, -0.0, 3.76, 3.84, W_DARK, skip=("k",))
            F.box(x0 + 0.05, x1 - 0.05, -2.67, -2.37, 3.1, 3.27, W_MID, skip=("t",))
    # the solid block: the whole footprint with the boardwalk
    vf = -2.92 if porch else -0.34
    col(x0 - 0.2, x1 + 0.2, F.Y(vf), F.Y(depth + 0.32), top + 0.5)
    if build:
        return F, mb
    return F, mb


def star(mb, F, xc, zc, r, v, col_):
    """A six-pointed badge on a front."""
    n = 12
    pts = []
    for i in range(n):
        a = math.pi / 2 + 2 * math.pi * i / n
        rr = r if i % 2 == 0 else r * 0.58
        pts.append((xc + math.cos(a) * rr, zc + math.sin(a) * rr))
    y0, y1 = F.Y(v), F.Y(v - 0.06)
    for i in range(n):
        a, b = pts[i], pts[(i + 1) % n]
        mb.face([(xc, y1, zc), (a[0], y1, a[1]), (b[0], y1, b[1])], col_, hint=(0, F.sgn, 0))
        mb.face([(a[0], y0, a[1]), (b[0], y0, b[1]), (b[0], y1, b[1]), (a[0], y1, a[1])], GOLD2, hint=((a[0] + b[0]) / 2 - xc, 0, (a[1] + b[1]) / 2 - zc))


# =====================================================================================================================
# Ground and water
# =====================================================================================================================
def warp_f(y):
    if y < -16.0 or y > 24.0:
        return 0.0
    if y < -8.0:
        return (y + 16.0) / 8.0
    if y > 16.0:
        return (24.0 - y) / 8.0
    return 1.0


def ground_col(x, y):
    h = hsh(int(x / 4.0), int(y / 4.0))
    in_tun = any(t[0] <= x <= t[1] for t in (TUN_A, TUN_B)) and MESA_S <= y <= MESA_N
    in_gal = TUN_A[1] <= x <= TUN_B[0] and GAL_Y[0] <= y <= GAL_Y[1]
    if in_tun or in_gal:
        return TUNFLOOR if h < 0.6 else TUNFLOOR2
    if x > 28.0 and -60.0 < y < -20.0:
        return GRAVEL if h < 0.6 else GRAVEL2
    if x > 28.0 and 26.0 < y < 40.0:
        return GRAVEL if h < 0.6 else GRAVEL2
    if -58.0 < y < -40.0:
        if -53.0 < y < -51.0 or -47.0 < y < -45.0:
            return RUT
        return STREET if h < 0.55 else STREET2
    if -66.0 < x < -50.0 and -40.0 <= y < -10.0:
        return ROADD if h < 0.55 else ROADD2
    if -27.0 < y < -12.0 and x < 30.0:
        return ROADD if h < 0.55 else ROADD2
    if -88.0 < y < -78.0:
        return ROADD2 if h < 0.5 else STREET
    if y >= 12.0 and -66.0 < x < -50.0 and y < 30.0:
        return ROADD if h < 0.55 else ROADD2
    if y > 40.0 and (abs(y - (58.0 + 8.0 * math.sin(x / 26.0))) < 5.0):
        return ROADD2
    return BAD[int(h * 5.999)]


def build_ground():
    xs = set(float(v) for v in range(-136, 137, 4))
    xs |= {FORD_X0, FORD_X1, -42.0, -74.0, TUN_A[0], TUN_A[1], TUN_B[0], TUN_B[1], -6.0, -2.0, 2.0}
    xs = sorted(xs)
    band = [-16.0, -12.0, -8.0, -6.5, -5.0, -3.5, -2.0, 1.0, 4.0, 7.0, 10.0, 11.5, 13.0, 14.5, 16.0, 20.0, 24.0]
    ys = set(float(v) for v in range(-136, -15, 4)) | set(float(v) for v in range(26, 137, 4)) | set(band)
    ys |= {-58.0, -53.0, -51.0, -47.0, -45.0, -40.0, -27.0, -20.0, -14.0, -88.0, -78.0, 26.0, -1.0, 8.0}
    ys = sorted(ys)
    # band lines 7/8 and -1/1 close together are fine: the river's d-lines stay exact where warp_f = 1
    mb = MB()
    P = {}
    for i, x in enumerate(xs):
        for j, y in enumerate(ys):
            yw = y + river_off(x) * warp_f(y)
            P[(i, j)] = (x, yw, height(x, yw))
    for i in range(len(xs) - 1):
        for j in range(len(ys) - 1):
            a, b, c, d = P[(i, j)], P[(i + 1, j)], P[(i + 1, j + 1)], P[(i, j + 1)]
            cx = (xs[i] + xs[i + 1]) / 2.0
            cy = (ys[j] + ys[j + 1]) / 2.0
            dd = abs(cy - 4.0)
            if cx < -2.0 and dd < 12.0 and warp_f(cy) >= 1.0:
                f = ford_weight(cx)
                if f > 0.5:
                    colr = FORDBED if hsh(i, j) < 0.6 else FORDBED2
                    if dd > 9.0:
                        colr = GRAVEL2
                elif dd < 7.5:
                    colr = POOLBED if dd < 6.0 else MUD2
                else:
                    colr = MUD
                if dd > 10.5:
                    colr = BANK
            else:
                colr = ground_col(cx, cy)
            mb.face([a, b, c], colr, hint=(0, 0, 1))
            mb.face([a, c, d], colr, hint=(0, 0, 1))
    mb.build("ROAD_CopsWestGround")
    # the far desert floor, well under everything: what shows beyond the walls
    sk = MB()
    sk.face([(-900, -900, -7), (900, -900, -7), (900, 900, -7), (-900, 900, -7)], "b08a5a", hint=(0, 0, 1))
    sk.build("DECO_CopsWestFarDesert")


def build_water():
    def band(name, x0, x1, colr):
        mb = MB()
        xs = [x0]
        x = x0 + 4.0
        while x < x1 - 0.5:
            xs.append(x)
            x += 4.0
        xs.append(x1)
        for a, b in zip(xs, xs[1:]):
            mb.face([(a, river_y(a) - 11.0, WATER_Z), (b, river_y(b) - 11.0, WATER_Z), (b, river_y(b) + 11.0, WATER_Z), (a, river_y(a) + 11.0, WATER_Z)],
                    colr, hint=(0, 0, 1))
        mb.build(name)

    # Only the deep pools are WATER_ (the mode's Soaked looks them up by that): the ford is a look.
    band("WATER_CopsWestPool_W", -128.0, FORD_X0, WATER_POOL)
    band("WATER_CopsWestPool_E", FORD_X1, -3.0, WATER_POOL)
    band("DECO_CopsWestFordWater", FORD_X0, FORD_X1, WATER_FORD)

    # ripples over the ford
    mb = MB()
    for i in range(16):
        x = FORD_X0 + 3.0 + (i % 4) * 6.0 + 1.2 * hsh(i, 2)
        y = river_y(x) - 7.5 + (i // 4) * 4.0 + 1.4 * hsh(i, 5)
        l = 1.0 + 1.3 * hsh(i, 7)
        mb.face([(x - l, y, -0.232), (x + l, y, -0.232), (x + l * 0.8, y + 0.22, -0.232), (x - l * 0.8, y + 0.22, -0.232)], FOAM, hint=(0, 0, 1))
    mb.build("DECO_CopsWestFordRipples")

    # foam drifting down the river from the falls (the rig runs them from the east end to the west wall)
    for i in range(6):
        fm = MB()
        n = 6
        r = 0.9 + 0.5 * hsh(i, 1)
        pts = [(math.cos(2 * math.pi * k / n) * r * 1.5, math.sin(2 * math.pi * k / n) * r * 0.6, 0.0) for k in range(n)]
        fm.face(pts, FOAM, hint=(0, 0, 1))
        y = 4.0 - 2.5 + i * 1.0
        z = WATER_Z + 0.06 + i * 0.004   # over the ripples and the fall's foam, each at its own height
        fm.build("MOV_CopsWestFoam_%d" % (i + 1), loc=(-10.0, y, z))
        mk("MK_FOAM_%d_A" % (i + 1), (-10.0, y, z))
        mk("MK_FOAM_%d_B" % (i + 1), (-116.0, y, z))


def fence_run(pts, mbv, mbc):
    """A rail fence along pts: looks in mbv, a solid low strip in mbc (closed, 0.34 thick, 1.7 tall)."""
    for k in range(len(pts) - 1):
        a, b = pts[k], pts[k + 1]
        za, zb = 0.0, 0.0
        boxf(mbv, a[0] - 0.09, a[0] + 0.09, a[1] - 0.09, a[1] + 0.09, -0.2, 1.25, W_OLD, skip=("-z",))
        beam(mbv, (a[0], a[1], 0.62), (b[0], b[1], 0.62), 0.09, W_LIGHT, caps=False)
        beam(mbv, (a[0], a[1], 1.06), (b[0], b[1], 1.06), 0.09, W_MID, caps=False)
    last = pts[-1]
    boxf(mbv, last[0] - 0.09, last[0] + 0.09, last[1] - 0.09, last[1] + 0.09, -0.2, 1.25, W_OLD, skip=("-z",))
    # the strip
    def off(i, s):
        i0, i1 = max(i - 1, 0), min(i + 1, len(pts) - 1)
        dx, dy = pts[i1][0] - pts[i0][0], pts[i1][1] - pts[i0][1]
        l = math.hypot(dx, dy)
        return (pts[i][0] - dy / l * 0.17 * s, pts[i][1] + dx / l * 0.17 * s)
    for k in range(len(pts) - 1):
        a0, a1, b0, b1 = off(k, 1), off(k, -1), off(k + 1, 1), off(k + 1, -1)
        for (p, q) in ((a0, b0), (b1, a1)):
            mbc.face([(p[0], p[1], -0.4), (q[0], q[1], -0.4), (q[0], q[1], 1.7), (p[0], p[1], 1.7)], IRON, away=((a0[0] + b1[0]) / 2, (a0[1] + b1[1]) / 2, 0.6))
        mbc.face([(a0[0], a0[1], 1.7), (b0[0], b0[1], 1.7), (b1[0], b1[1], 1.7), (a1[0], a1[1], 1.7)], IRON, hint=(0, 0, 1))
    for i in (0, len(pts) - 1):
        a, b = off(i, 1), off(i, -1)
        c = pts[1] if i == 0 else pts[-2]
        mbc.face([(a[0], a[1], -0.4), (b[0], b[1], -0.4), (b[0], b[1], 1.7), (a[0], a[1], 1.7)], IRON, away=(c[0], c[1], 0.6))


BANK_D = 12.7
MILL_X = (-30.5, -19.5)   # the fence stops inside the mill's walls
GAP_S = (-100.0, -91.0)   # broken fence on the south bank of the west pool
GAP_N = (-30.0, -21.0)    # and on the north bank of the east pool


def bank_runs(x0, x1, sgn, holes=()):
    """Points along a bank every 3 m from x0 to x1, split round holes."""
    runs, cur = [], []
    x = x0
    while x <= x1 + 1e-6:
        inside = any(h[0] < x < h[1] for h in holes)
        if inside:
            if len(cur) > 1:
                runs.append(cur)
            cur = []
        else:
            cur.append((x, river_y(x) + sgn * BANK_D))
        x += 3.0
    if len(cur) > 1:
        runs.append(cur)
    return runs


def build_fences():
    mbv, mbc = MB(), MB()
    # from the ford's edge outward on each bank; the west wall and the mesa close the ends
    all_runs = []
    all_runs += bank_runs(-121.0, FORD_X0, -1, (GAP_S,))
    all_runs += bank_runs(-121.0, FORD_X0, 1)
    all_runs += bank_runs(FORD_X1, -4.0, -1, (MILL_X,))
    all_runs += bank_runs(FORD_X1, -4.0, 1, (GAP_N,))
    for r in all_runs:
        fence_run(r, mbv, mbc)
    mbv.build("DECO_CopsWestRiverFence")
    mbc.build("COL_CopsWestRiverFence")

    # knock-over sections in the two gaps
    n = 1
    for (x0, x1, sgn) in ((GAP_S[0], GAP_S[1], -1), (GAP_N[0], GAP_N[1], 1)):
        x = x0 + 0.3
        while x + 2.6 < x1:
            xa, xb = x, x + 2.6
            ya, yb = river_y(xa) + sgn * BANK_D, river_y(xb) + sgn * BANK_D
            cx, cy = (xa + xb) / 2.0, (ya + yb) / 2.0
            mb = MB()
            hl = (xb - xa) / 2.0
            dz = (yb - ya) / 2.0
            boxf(mb, -hl - 0.08, -hl + 0.08, -dz - 0.08, -dz + 0.08, 0.0, 1.25, W_OLD, skip=())
            boxf(mb, hl - 0.08, hl + 0.08, dz - 0.08, dz + 0.08, 0.0, 1.25, W_OLD, skip=())
            beam(mb, (-hl, -dz, 0.62), (hl, dz, 0.62), 0.09, W_LIGHT, caps=False)
            beam(mb, (-hl, -dz, 1.06), (hl, dz, 1.06), 0.09, W_MID, caps=False)
            mb.build("BRK_fence_%02d" % n, loc=(cx, cy, height(cx, cy) + 0.02))
            n += 1
            x += 3.0

    # the ford's edge: stout posts with a rope, standing in the water just outside its lane
    mbp, mbr = MB(), MB()
    for xe in (FORD_X0 - 0.9, FORD_X1 + 0.9):
        prev = None
        for k in range(-2, 3):
            y = river_y(xe) + k * 5.0
            cone(mbp, xe, y, -1.2, 1.15, 0.17, 0.13, 6, W_DARK)
            if prev:
                beam(mbr, (xe, prev, 0.9), (xe, y, 0.72), 0.05, CANVAS2, caps=False)
            prev = y
    mbp.build("SOLID_CopsWestFordPosts")
    mbr.build("DECO_CopsWestFordRope")

    # rocks in the ford: something to weave round
    mbk = MB()
    for (x, y, r, h, s) in ((-66.5, river_y(-66.5) - 4.0, 1.5, 0.9, 2), (-49.5, river_y(-49.5) + 5.0, 1.7, 1.1, 5), (-61.0, river_y(-61.0) + 7.2, 1.0, 0.7, 7)):
        blob(mbk, x, y, r, h, s, ["8d8478", "7d746a", "665c52"], sink=1.0)
    mbk.build("SOLID_CopsWestFordRocks")


# =====================================================================================================================
# Canyon walls and the mesa
# =====================================================================================================================
def perim():
    hx, hy, c = 120.0, 92.0, 18.0
    corners = [(-hx + c, -hy), (hx - c, -hy), (hx, -hy + c), (hx, hy - c), (hx - c, hy), (-hx + c, hy), (-hx, hy - c), (-hx, -hy + c)]
    pts = []
    for i in range(len(corners)):
        a, b = corners[i], corners[(i + 1) % len(corners)]
        l = math.hypot(b[0] - a[0], b[1] - a[1])
        n = max(1, int(l / 9.0))
        for k in range(n):
            pts.append((a[0] + (b[0] - a[0]) * k / n, a[1] + (b[1] - a[1]) * k / n))
    return pts


def build_canyon():
    P = perim()
    mb = MB()
    n = len(P)
    # outward = away from the map's middle
    def out(p):
        l = max(abs(p[0]) / 120.0, abs(p[1]) / 92.0)
        v = Vector((p[0] / 120.0 ** 2 * 1.0, p[1] / 92.0 ** 2 * 1.0, 0.0))
        if abs(p[0]) / 120.0 > abs(p[1]) / 92.0 + 0.04:
            v = Vector((1.0 if p[0] > 0 else -1.0, 0.0, 0.0))
        elif abs(p[1]) / 92.0 > abs(p[0]) / 120.0 + 0.04:
            v = Vector((0.0, 1.0 if p[1] > 0 else -1.0, 0.0))
        else:
            v = Vector((1.0 if p[0] > 0 else -1.0, 1.0 if p[1] > 0 else -1.0, 0.0)).normalized()
        return v

    levels = []
    for k, (z, o, jit) in enumerate(((-3.2, 0.0, 0.0), (1.4, 0.0, 1.0), (5.0, 2.2, 1.2), (9.5, 4.2, 1.5), (13.5, 7.0, 1.5), (17.0, 10.0, 2.0), (17.0, 60.0, 0.0))):
        levels.append((z, o, jit, k))
    rings = []
    for (z, o, jit, k) in levels:
        ring = []
        for i, p in enumerate(P):
            v = out(p)
            d = o + jit * (hsh(i, k, 3) - 0.5) * 2.0
            zz = z
            if k >= 5:
                zz = z + 3.5 * hsh(i, 1, 9)
            ring.append((p[0] + v.x * d, p[1] + v.y * d, zz))
        rings.append(ring)
    for k in range(len(rings) - 1):
        for i in range(n):
            j = (i + 1) % n
            q = [rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]]
            v = out(P[i])
            colr = STRATA[(k + (i // 3)) % len(STRATA)]
            hint = (-v.x, -v.y, 0.15) if k < 5 else (0, 0, 1)
            mb.face(q[:3], colr, hint=hint)
            mb.face([q[0], q[2], q[3]], colr, hint=hint)
    mb.build("SOLID_CopsWestCanyon")

    # far buttes: the skyline over the walls
    far = MB()
    for i, (x, y, r, h) in enumerate(((-260, 140, 46, 62), (-170, 250, 60, 88), (40, 280, 74, 70), (240, 210, 58, 96), (300, 20, 66, 66), (250, -190, 54, 80),
                                       (60, -280, 70, 74), (-150, -260, 52, 62), (-300, -60, 70, 90))):
        blob(far, x, y, r, h, i + 11, STRATA, sink=8.0)
    far.build("DECO_CopsWestFarButtes")


def mesa_edges():
    def steps(a, b, keep, step=8.0):
        out = [a]
        x = a
        while True:
            x += step
            if x >= b - 2.0:
                break
            if not any(k[0] < x < k[1] for k in keep):
                out.append(x)
        out.append(b)
        return out

    ports = [TUN_A, TUN_B]
    xs = sorted(set(steps(MESA_W, 26.0, []) + [26.0, 30.0] + steps(TUN_A[1], TUN_B[0], []) + steps(TUN_B[1], 126.0, []) + [TUN_A[1], TUN_B[0], TUN_B[1]]))
    south = [(x, -14.0 if x <= 26.0 else MESA_S) for x in xs]
    xs = sorted(set(steps(MESA_W, 30.0, []) + steps(TUN_A[1], TUN_B[0], []) + steps(TUN_B[1], 126.0, []) + [30.0, TUN_A[1], TUN_B[0], TUN_B[1]]))
    north = [(x, MESA_N) for x in reversed(xs)]
    west = [(MESA_W, y) for y in (26.0, 21.0, 16.0, 12.0, 8.0, 4.0, 0.0, -4.0, -9.0, -14.0)]
    return south, north, west


def in_port(x):
    return any(abs(x - v) < 1e-6 for t in (TUN_A, TUN_B) for v in t)


def build_mesa():
    south, north, west = mesa_edges()
    mb = MB()
    tops = []

    def face_run(pts, nrm):
        levels = [-3.2, 3.0, TUN_TOP, 12.0, 17.0, 21.0]
        retreat = [0.0, 0.0, 0.0, 3.0, 6.0, 9.0]
        rings = []
        for k, z in enumerate(levels):
            ring = []
            for i, p in enumerate(pts):
                bulge = 0.0
                if 1 <= k <= 2 and not in_port(p[0]) and not (nrm[0] < 0 and -6.0 < p[1] < 16.0):
                    # corners where the south edge bends stay clean; the rest of the face juts out irregularly
                    bulge = 1.0 * hsh(i, k, 21 + int(nrm[1] * 3))
                d = bulge - retreat[k]
                zz = z
                if k == len(levels) - 1:
                    zz = z + 2.0 * hsh(i, 4, 7)
                ring.append((p[0] + nrm[0] * d, p[1] + nrm[1] * d, zz))
            rings.append(ring)
        for k in range(len(rings) - 1):
            for i in range(len(pts) - 1):
                a, b = pts[i], pts[i + 1]
                mx = (a[0] + b[0]) / 2.0
                # the portals: nothing below the lintel over a tunnel's span
                if k < 2 and nrm[1] != 0 and any(t[0] - 1e-6 <= mx <= t[1] + 1e-6 for t in (TUN_A, TUN_B)):
                    continue
                colr = STRATA[(k * 2 + i) % len(STRATA)]
                q = [rings[k][i], rings[k][i + 1], rings[k + 1][i + 1], rings[k + 1][i]]
                hint = (nrm[0], nrm[1], 0.15)
                mb.face(q[:3], colr, hint=hint)
                mb.face([q[0], q[2], q[3]], colr, hint=hint)
        tops.extend(rings[-1])

    face_run(south, (0.0, -1.0))
    face_run(north, (0.0, 1.0))
    face_run(west, (-1.0, 0.0))
    # the top: a fan over the ring (south run W->E, north run E->W, west run N->S)
    c = (59.0, 3.0, 24.0)
    m = len(tops)
    for i in range(m):
        a, b = tops[i], tops[(i + 1) % m]
        if math.hypot(a[0] - b[0], a[1] - b[1]) < 1e-3:
            continue
        mb.face([a, b, c], STRATA[i % len(STRATA)], hint=(0, 0, 1))
    mb.build("SOLID_CopsWestMesa")

    # hoodoos on top, for the skyline
    hd = MB()
    for i, (x, y, r, h) in enumerate(((6, 8, 4.0, 11.0), (20, 16, 3.0, 8.0), (58, 12, 4.5, 13.0), (96, -6, 5.0, 12.0), (110, 14, 3.0, 9.0))):
        q0 = len(hd.bm.verts)
        blob(hd, x, y, r, h, i + 31, STRATA, sink=0.0)
    for v in hd.bm.verts:
        v.co.z += 21.0
    hd.build("DECO_CopsWestMesaHoodoos")


def wall_panels(mb, axis, fixed, a, b, z0, z1, into, step, cols, seed, holes=(), hdr_z=None):
    """A rough rock wall of a tunnel: axis 'y': runs along y at x = fixed, 'x': along x at y = fixed. into: which way the
    corridor is from it (+1 / -1 on the other axis). Vertices move only away from the corridor (never into it)."""
    pts = [a]
    v = a
    while True:
        v += step
        if v >= b - 0.5:
            break
        if not any(h[0] - 0.5 < v < h[1] + 0.5 for h in holes):
            pts.append(v)
    pts.append(b)
    for h in holes:
        pts += [h[0], h[1]]
    pts = sorted(set(pts))
    zs = [z0, (z0 + z1) * 0.45, z1]

    def P(u, z, i, k):
        clean = abs(u - a) < 1e-6 or abs(u - b) < 1e-6 or any(abs(u - v2) < 1e-6 for h in holes for v2 in h) or k == 0
        jit = 0.0 if clean else 0.28 * hsh(u, k, seed)
        d = fixed - into * jit
        return (d, u, z) if axis == "y" else (u, d, z)

    nrm = (into, 0, 0) if axis == "y" else (0, into, 0)
    for i in range(len(pts) - 1):
        u0, u1 = pts[i], pts[i + 1]
        um = (u0 + u1) / 2.0
        hole = any(h[0] <= um <= h[1] for h in holes)
        for k in range(len(zs) - 1):
            if hole:
                continue
            c = cols[(i + k + seed) % len(cols)]
            mb.face([P(u0, zs[k], i, k), P(u1, zs[k], i + 1, k), P(u1, zs[k + 1], i + 1, k + 1), P(u0, zs[k + 1], i, k + 1)], c, hint=nrm)
        if hole and hdr_z is not None:
            q = [(fixed, u0, hdr_z), (fixed, u1, hdr_z), (fixed, u1, z1), (fixed, u0, z1)] if axis == "y" else [(u0, fixed, hdr_z), (u1, fixed, hdr_z), (u1, fixed, z1), (u0, fixed, z1)]
            mb.face(q, cols[0], hint=nrm)


def build_tunnels():
    mb = MB()
    wall_panels(mb, "y", TUN_A[0], MESA_S, MESA_N, -0.3, TUN_TOP, 1, 4.0, TUNROCK, 41)
    wall_panels(mb, "y", TUN_A[1], MESA_S, MESA_N, -0.3, TUN_TOP, -1, 4.0, TUNROCK, 42, holes=[GAL_Y], hdr_z=GAL_TOP)
    wall_panels(mb, "y", TUN_B[0], MESA_S, MESA_N, -0.3, TUN_TOP, 1, 4.0, TUNROCK, 43, holes=[GAL_Y], hdr_z=GAL_TOP)
    wall_panels(mb, "y", TUN_B[1], MESA_S, MESA_N, -0.3, TUN_TOP, -1, 4.0, TUNROCK, 44)
    wall_panels(mb, "x", GAL_Y[0], TUN_A[1], TUN_B[0], -0.3, GAL_TOP, 1, 4.0, TUNROCK, 45)
    wall_panels(mb, "x", GAL_Y[1], TUN_A[1], TUN_B[0], -0.3, GAL_TOP, -1, 4.0, TUNROCK, 46)
    # ceilings
    for t in (TUN_A, TUN_B):
        y = MESA_S
        i = 0
        while y < MESA_N - 1e-6:
            y1 = min(y + 4.0, MESA_N)
            mb.face([(t[0], y, TUN_TOP), (t[1], y, TUN_TOP), (t[1], y1, TUN_TOP), (t[0], y1, TUN_TOP)], TUNROCK[i % 2], hint=(0, 0, -1))
            y = y1
            i += 1
    x = TUN_A[1]
    i = 0
    while x < TUN_B[0] - 1e-6:
        x1 = min(x + 4.0, TUN_B[0])
        mb.face([(x, GAL_Y[0], GAL_TOP), (x1, GAL_Y[0], GAL_TOP), (x1, GAL_Y[1], GAL_TOP), (x, GAL_Y[1], GAL_TOP)], TUNROCK[(i + 1) % 2], hint=(0, 0, -1))
        x = x1
        i += 1
    mb.build("SOLID_CopsWestTunnels")

    # invisible thick blocks behind the rock skins (a fast car meets something thicker than a sheet)
    c = MB()
    for (x0, x1, y0, y1) in ((-5.0, 25.5, -13.0, 25.0), (25.5, 27.2, -13.5, 25.0), (27.2, 29.6, -15.7, 25.0),
                             (42.4, 69.6, -19.0, -1.4), (42.4, 69.6, 8.4, 25.0), (82.4, 118.0, -19.0, 25.0)):
        c.box(x0, x1, y0, y1, -1.0, 12.0, IRON)
    c.build("COL_CopsWestMesaCore")

    # timber sets every 6 m, lanterns on every other one (a real light is put near each by the builder)
    d = MB()
    li = 1
    for t in (TUN_A, TUN_B):
        y = MESA_S + 4.0
        k = 0
        while y < MESA_N - 2.0:
            if GAL_Y[0] - 0.5 < y < GAL_Y[1] + 0.5:
                y += 6.0
                k += 1
                continue
            boxf(d, t[0] + 0.02, t[0] + 0.34, y - 0.16, y + 0.16, -0.05, TUN_TOP - 0.34, W_DARK, skip=("-z", "+z", "-x"))
            boxf(d, t[1] - 0.34, t[1] - 0.02, y - 0.16, y + 0.16, -0.05, TUN_TOP - 0.34, W_DARK, skip=("-z", "+z", "+x"))
            boxf(d, t[0] + 0.02, t[1] - 0.02, y - 0.18, y + 0.18, TUN_TOP - 0.34, TUN_TOP - 0.02, W_MID, skip=("+z", "-x", "+x"))
            if k % 2 == 0:
                lx = t[0] + 0.5 if t is TUN_A else t[1] - 0.5
                boxf(d, lx - 0.13, lx + 0.13, y - 0.13, y + 0.13, 4.5, 4.86, LAMP, skip=())
                cone(d, lx, y, 4.86, 5.05, 0.17, 0.02, 4, IRON, top=False)
                mk("MK_LAMP_%d" % li, (t[0] + 2.2 if t is TUN_A else t[1] - 2.2, y, 4.6))
                li += 1
            y += 6.0
            k += 1
    # the gallery's gold seam and its sets
    for x in (47.0, 54.0, 61.0, 67.0):
        boxf(d, x - 0.15, x + 0.15, GAL_Y[0] + 0.02, GAL_Y[0] + 0.32, -0.05, GAL_TOP - 0.3, W_DARK, skip=("-z", "+z", "-y"))
        boxf(d, x - 0.15, x + 0.15, GAL_Y[1] - 0.32, GAL_Y[1] - 0.02, -0.05, GAL_TOP - 0.3, W_DARK, skip=("-z", "+z", "+y"))
        boxf(d, x - 0.17, x + 0.17, GAL_Y[0] + 0.02, GAL_Y[1] - 0.02, GAL_TOP - 0.3, GAL_TOP - 0.02, W_MID, skip=("+z", "-y", "+y"))
    for sy, inner in ((GAL_Y[0] + 0.05, 1), (GAL_Y[1] - 0.05, -1)):
        for i in range(14):
            x = 44.0 + 24.0 * (i + 0.5) / 14
            if any(abs(x - v) < 0.55 for v in (47.0, 54.0, 61.0, 67.0)):
                continue
            z = 1.2 + 3.2 * hsh(i, inner + 3)
            r = 0.35 + 0.35 * hsh(i, 8)
            d.face([(x - r, sy, z - r * 0.5), (x + r * 0.3, sy, z - r), (x + r, sy, z + r * 0.4), (x - r * 0.2, sy, z + r)], GOLD, hint=(0, inner, 0))
    for (x, y, r, h) in ((51.0, 0.0, 0.5, 1.1), (51.6, 0.1, 0.35, 0.7), (60.0, 7.0, 0.55, 1.2), (59.4, 7.1, 0.35, 0.8), (64.5, 0.0, 0.4, 0.9), (45.5, 7.0, 0.45, 1.0)):
        cone(d, x, y, -0.05, h, r, 0.03, 5, GOLD, top=False)
    boxf(d, 55.87, 56.13, GAL_Y[1] - 0.7, GAL_Y[1] - 0.44, 4.2, 4.5, LAMP, skip=())
    boxf(d, 48.87, 49.13, GAL_Y[0] + 0.44, GAL_Y[0] + 0.7, 4.2, 4.5, LAMP, skip=())
    mk("MK_LAMP_%d" % li, (56.0, 5.5, 4.2))
    li += 1
    mk("MK_LAMP_%d" % li, (49.0, 1.5, 4.2))
    d.build("DECO_CopsWestTunnelSets")


def rail_run(mb, x, y0, y1):
    """Rails along y at x: flat sleepers lifted off the floor, two low steel bars."""
    n = int(abs(y1 - y0) / 1.3)
    a, b = min(y0, y1), max(y0, y1)
    for i in range(n):
        y = a + (b - a) * (i + 0.5) / n
        mb.face([(x - 0.88, y - 0.17, 0.028), (x + 0.88, y - 0.17, 0.028), (x + 0.88, y + 0.17, 0.028), (x - 0.88, y + 0.17, 0.028)], W_DARK, hint=(0, 0, 1))
    for xr in (x - 0.56, x + 0.56):
        boxf(mb, xr - 0.04, xr + 0.04, a, b, 0.0, 0.08, IRON2, skip=("-z", "-y", "+y"))


RAIL_A, RAIL_B = TUN_A[0] + 3.2, TUN_B[1] - 3.2
RAIL_S, RAIL_N = -38.0, 44.0   # buffer stops
CART_S, CART_N = -31.0, 37.0   # how far the carts run (5 m of room for a car shoved ahead of them)


def build_mine():
    d = MB()
    rail_run(d, RAIL_A, RAIL_S, RAIL_N)
    rail_run(d, RAIL_B, RAIL_S, RAIL_N)
    d.build("DECO_CopsWestRails")

    # portals, buffers, headframe: all solid
    mb = MB()
    sign = MB()
    for t in (TUN_A, TUN_B):
        for (yy, sgn) in ((MESA_S, -1), (MESA_N, 1)):
            F = Front(mb, yy, sgn)
            for x0 in (t[0] + 0.02, t[1] - 0.82):
                F.box(x0, x0 + 0.8, -0.5, 0.24, -0.05, TUN_TOP + 0.02, W_DARK, skip=("b", "t", "k"))
                # raking props
                beam(mb, (x0 + 0.4, F.Y(-2.1), 0.0), (x0 + 0.4, F.Y(-0.5), 3.4), 0.28, W_MID)
            F.box(t[0] - 0.5, t[1] + 0.5, -0.6, 0.22, TUN_TOP - 0.9, TUN_TOP + 0.3, W_MID, top=W_LIGHT, skip=("k", ))
            xm = (t[0] + t[1]) / 2.0
            S = Front(sign, yy, sgn)
            S.box(xm - 2.8, xm + 2.8, -0.72, -0.6, TUN_TOP - 0.82, TUN_TOP + 0.22, W_TAN, skip=("k",))
            S.text("MADEN", xm, TUN_TOP - 0.3, 0.7, -0.74, BLACK, maxw=4.8)
        for ry, s in ((RAIL_S, 1), (RAIL_N, -1)):
            rx = RAIL_A if t is TUN_A else RAIL_B
            boxf(mb, rx - 1.1, rx + 1.1, ry - 0.25, ry + 0.25, -0.1, 1.2, BARN, top=W_DARK)
            beam(mb, (rx - 0.7, ry + s * 0.25, 0.9), (rx - 0.7, ry + s * 1.5, 0.0), 0.2, W_DARK)
            beam(mb, (rx + 0.7, ry + s * 0.25, 0.9), (rx + 0.7, ry + s * 1.5, 0.0), 0.2, W_DARK)

    # headframe over the shaft between the two south portals
    hx, hy = 56.0, -30.0
    feet = [(-3.6, -3.6), (3.6, -3.6), (3.6, 3.6), (-3.6, 3.6)]
    tops_ = [(-1.5, -1.5), (1.5, -1.5), (1.5, 1.5), (-1.5, 1.5)]
    H = 15.0
    for i in range(4):
        a, b = feet[i], tops_[i]
        beam(mb, (hx + a[0], hy + a[1], -0.1), (hx + b[0], hy + b[1], H), 0.42, W_MID)
        for lv in (0.33, 0.66):
            j = (i + 1) % 4
            p = lambda s: (hx + feet[s][0] + (tops_[s][0] - feet[s][0]) * lv, hy + feet[s][1] + (tops_[s][1] - feet[s][1]) * lv, H * lv + 0.03 * (i % 2) + 0.012 * i)
            beam(mb, p(i), p(j), 0.24 + 0.012 * i, W_DARK)
            q = lambda s, lvv: (hx + feet[s][0] + (tops_[s][0] - feet[s][0]) * lvv, hy + feet[s][1] + (tops_[s][1] - feet[s][1]) * lvv, H * lvv)
            beam(mb, q(i, lv - 0.33), q(j, lv), 0.15 + 0.012 * i, W_OLD)
    boxf(mb, hx - 2.3, hx + 2.3, hy - 2.3, hy + 2.3, H, H + 0.3, W_LIGHT, skip=())
    for sx in (-1, 1):
        boxf(mb, hx + sx * 0.9 - 0.12, hx + sx * 0.9 + 0.12, hy - 0.5, hy + 0.5, H + 0.3, H + 2.1, W_DARK, skip=("-z",))
    # the shaft's collar (a timber box the headframe stands over; cars go round)
    boxf(mb, hx - 2.2, hx + 2.2, hy - 2.2, hy + 2.2, -0.1, 1.1, W_DARK, top=BLACK)
    # a cable from the sheave to the winch shed
    mb.build("SOLID_CopsWestMine")
    sign.build("BLD_CopsWestMineSigns")

    wheel = MB()
    R = 1.5
    n = 10
    rim(wheel, R, 0.14, -0.08, 0.08, n, RUST)
    for i in range(0, n, 2):
        a0 = 2 * math.pi * i / n
        beam(wheel, (math.cos(a0) * 0.25, 0, math.sin(a0) * 0.25), (math.cos(a0) * (R - 0.1), 0, math.sin(a0) * (R - 0.1)), 0.09, RUST2, caps=False)
    tube(wheel, (0, -0.3, 0), (0, 0.3, 0), 0.2, 6, IRON)
    wheel.build("MOV_CopsWestSheave", loc=(hx, hy, H + 2.1))
    mk("MK_AXIS_Sheave_A", (hx, hy - 1, H + 2.1))
    mk("MK_AXIS_Sheave_B", (hx, hy + 1, H + 2.1))
    cab = MB()
    beam(cab, (hx, hy + 0.0, H + 3.55), (hx + 8.5, hy - 5.0, 3.2), 0.05, IRON)
    beam(cab, (hx, hy + 0.0, H + 0.65), (hx, hy, 1.1), 0.05, IRON)
    # ore heap with gold in it, an ore chute and a tool rack beside the shaft
    blob(cab, 64.0, -26.0, 3.6, 2.2, 3, ["5b5146", "665c52", "45454a"], sink=0.3)
    for i in range(10):
        a = i * 0.9
        x, y, z = 64.0 + math.cos(a) * (0.6 + i * 0.22), -26.0 + math.sin(a) * (0.6 + i * 0.22), 2.1 - i * 0.16
        cone(cab, x, y, z - 0.1, z + 0.35, 0.28, 0.03, 4, GOLD, top=False, bottom=False)
    cab.build("DECO_CopsWestMineDressing")
    col(60.6, 67.4, -29.2, -22.8, 3.0)
    # a winch hut the cable runs to
    wh = MB()
    F, wh = building("CopsWestWinch", 61.0, 68.0, -37.0, -1, 4.2, 3.1, 4.0, W_OLD, W_MID, W_DARK, roof=RUST, roof2=RUST2, porch=False, door_w=1.4, stepped=False, mb=wh)
    wh.build("BLD_CopsWestWinch")

    # cars: the plan's carts (three: one in tunnel A, a coupled pair in tunnel B)
    for i, (rx, yo) in enumerate(((RAIL_A, 0.0), (RAIL_B, 0.0), (RAIL_B, -3.3)), 1):
        build_cart("MOV_CopsWestCart_%d" % i, (rx, CART_S + yo + 3.3 if i > 1 else CART_S, 0.08))
        ya, yb = (CART_S + yo + 3.3, CART_N + yo) if i > 1 else (CART_S, CART_N)
        mk("MK_CART_%d_A" % i, (rx, ya, 0.08))
        mk("MK_CART_%d_B" % i, (rx, yb, 0.08))


def build_cart(name, loc):
    mb = MB()
    wheels = ((-0.56, -0.8), (0.56, -0.8), (-0.56, 0.8), (0.56, 0.8))
    for wx, wy in wheels:
        tube(mb, (wx - 0.06, wy, 0.28), (wx + 0.06, wy, 0.28), 0.27, 8, IRON, col2=RUST2)
    tube(mb, (-0.56, -0.8, 0.28), (0.56, -0.8, 0.28), 0.05, 5, IRON2, caps=False)
    tube(mb, (-0.56, 0.8, 0.28), (0.56, 0.8, 0.28), 0.05, 5, IRON2, caps=False)
    boxf(mb, -0.72, 0.72, -1.2, 1.2, 0.42, 0.56, W_DARK, skip=())
    # the hopper, wider at the top
    lo = [(-0.8, -1.25), (0.8, -1.25), (0.8, 1.25), (-0.8, 1.25)]
    hi = [(-1.02, -1.42), (1.02, -1.42), (1.02, 1.42), (-1.02, 1.42)]
    for i in range(4):
        j = (i + 1) % 4
        a, b, c, d = lo[i], lo[j], hi[j], hi[i]
        q = [(a[0], a[1], 0.56), (b[0], b[1], 0.56), (c[0], c[1], 1.4), (d[0], d[1], 1.4)]
        mid = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2)
        mb.face(q, RUST if i % 2 == 0 else RUST2, hint=(mid[0], mid[1], 0))
    mb.face([(-0.8, -1.25, 0.56), (0.8, -1.25, 0.56), (0.8, 1.25, 0.56), (-0.8, 1.25, 0.56)], RUST2, hint=(0, 0, -1))
    # bands
    for z in (0.75, 1.2):
        t = (z - 0.56) / 0.84
        hx, hy = 0.8 + 0.22 * t + 0.015, 1.25 + 0.17 * t + 0.015
        for (sx, sy) in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            if sx:
                mb.face([(sx * hx, -hy, z), (sx * hx, hy, z), (sx * (hx + 0.015), hy, z + 0.07), (sx * (hx + 0.015), -hy, z + 0.07)], IRON, hint=(sx, 0, 0))
            else:
                mb.face([(-hx, sy * hy, z), (hx, sy * hy, z), (hx + 0.015, sy * (hy + 0.015), z + 0.07), (-hx - 0.015, sy * (hy + 0.015), z + 0.07)], IRON, hint=(0, sy, 0))
    # rim
    mb.face([(-1.02, -1.42, 1.4), (1.02, -1.42, 1.4), (0.9, -1.3, 1.34), (-0.9, -1.3, 1.34)], IRON, hint=(0, 0, 1))
    mb.face([(1.02, -1.42, 1.4), (1.02, 1.42, 1.4), (0.9, 1.3, 1.34), (0.9, -1.3, 1.34)], IRON, hint=(0, 0, 1))
    mb.face([(1.02, 1.42, 1.4), (-1.02, 1.42, 1.4), (-0.9, 1.3, 1.34), (0.9, 1.3, 1.34)], IRON, hint=(0, 0, 1))
    mb.face([(-1.02, 1.42, 1.4), (-1.02, -1.42, 1.4), (-0.9, -1.3, 1.34), (-0.9, 1.3, 1.34)], IRON, hint=(0, 0, 1))
    # the load: a heap of ore with gold on it
    for (x, y, r, h, c) in ((0, 0, 0.9, 0.7, "5b5146"), (-0.35, 0.5, 0.45, 0.42, GOLD), (0.3, -0.45, 0.42, 0.4, GOLD2), (0.2, 0.55, 0.28, 0.3, GOLD)):
        cone(mb, x, y, 1.32, 1.34 + h, r, 0.05, 6, c, top=False)
    mb.face([(-0.9, -1.3, 1.335), (0.9, -1.3, 1.335), (0.9, 1.3, 1.335), (-0.9, 1.3, 1.335)], "45454a", hint=(0, 0, 1))
    mb.build(name, loc=loc)


# =====================================================================================================================
# The town
# =====================================================================================================================
SY, NY = -60.0, -38.0   # the two rows' front lines


def build_town():
    # ---- south row (fronts face +y, onto the street)
    F, mb = building("x", -104.0, -89.0, SY, 1, 14.0, 4.6, 7.0, P_OCHRE, "8d8770", W_DARK, sign="POSTA", signcol=P_WINE)
    mb.build("BLD_CopsWestPost")

    F, mb = building("x", -78.0, -60.3, SY, 1, 16.0, 7.8, 10.2, P_TEAL, "5e6b3c", P_CREAM, floors=2, sign="OTEL", signcol=W_DARK)
    F.box(-77.5, -60.8, -0.06, 0.0, 3.9, 4.05, P_CREAM, skip=("k",))
    mb.build("BLD_CopsWestHotel")

    F, mb = building("x", -59.8, -46.0, SY, 1, 15.0, 4.8, 7.4, P_RUST, "9c4f32", P_CREAM, sign="BAKKAL", signcol=P_CREAM, textcol=BLACK)
    mb.build("BLD_CopsWestStore")

    # the saloon: the biggest front on the street, two floors with a balcony, swing doors, a hanging sign
    F, mb = building("x", -36.0, -14.0, SY, 1, 18.0, 8.2, 12.0, P_WINE, "6e2330", GOLD2, floors=2, sign="SALOON", signcol=BLACK, textcol=GOLD,
                     balcony=True, door_w=2.6, windows=True)
    for x in (-34.5, -15.5):
        F.box(x - 0.45, x + 0.45, -0.28, -0.2, 7.0, 10.6, GOLD2, skip=("k",))
    mb.build("BLD_CopsWestSaloon")
    for side, name in ((-1, "L"), (1, "R")):
        dm = MB()
        dx = 1.25
        boxf(dm, min(0, -side * dx), max(0, -side * dx), -0.04, 0.04, -0.75, 0.75, W_PALE, skip=())
        for k in range(4):
            xa = -side * (0.15 + k * 0.28)
            boxf(dm, xa - 0.04, xa + 0.04, -0.06, -0.04, -0.6, 0.6, W_DARK, skip=("+y", "+z", "-z"))
        dm.build("MOV_CopsWestDoor_%s" % name, loc=(-25.0 + side * 1.3, SY + 0.14, 1.75))
    mk("MK_AXIS_Door_A", (-25.0, SY, 0.0))
    mk("MK_AXIS_Door_B", (-25.0, SY, 1.0))
    # the hanging sign on its bracket over the boardwalk
    br = MB()
    beam(br, (-20.0, SY - 0.0 + 0.05, 7.2), (-20.0, SY + 2.3, 7.2), 0.09, IRON)
    br.build("DECO_CopsWestSaloonBracket")
    sg = MB()
    boxf(sg, -1.1, 1.1, -0.05, 0.05, -1.5, -0.3, W_TAN, skip=())
    SF = Front(sg, 0.05, 1)
    SF.text("VİSKİ", 0.0, -0.9, 0.5, -0.012, BLACK, maxw=1.8)
    SK = Front(sg, -0.05, -1)
    SK.text("VİSKİ", 0.0, -0.9, 0.5, -0.012, BLACK, maxw=1.8)
    beam(sg, (-0.8, 0, -0.3), (-0.8, 0, 0.0), 0.03, IRON, caps=False)
    beam(sg, (0.8, 0, -0.3), (0.8, 0, 0.0), 0.03, IRON, caps=False)
    sg.build("MOV_CopsWestSaloonSign", loc=(-20.0, SY + 1.5, 7.2))
    mk("MK_AXIS_SaloonSign_A", (-21.0, SY + 1.5, 7.2))
    mk("MK_AXIS_SaloonSign_B", (-19.0, SY + 1.5, 7.2))

    # the sheriff's office: the police station. Stone, barred jail windows, the star, a flag
    F, mb = building("x", -4.0, 14.0, SY, 1, 16.0, 5.2, 8.2, STONE, STONE2, W_DARK, roof=RUST2, roof2=W_DARK, sign="ŞERİF", signcol=P_BLUE, windows=False, door_w=2.0, doorx=5.0)
    star(mb, F, 5.0, 3.9, 0.85, -0.14, GOLD)
    for xc in (-0.8, 10.8):
        F.window(xc, 1.8, 1.7, 1.5, IRON)
        for k in range(5):
            xb = xc - 0.68 + k * 0.34
            F.box(xb - 0.025, xb + 0.025, -0.12, -0.08, 1.05, 2.55, IRON, skip=("k",))
    tube(mb, (2.0, SY + 0.3, 8.5), (2.0, SY + 0.3, 13.8), 0.07, 6, IRON2)
    mb.build("BLD_CopsWestSheriff")
    fl = MB()
    nx = 6
    for k in range(nx):
        x0, x1 = k * 0.42, (k + 1) * 0.42
        y0, y1 = math.sin(k * 1.4) * 0.12, math.sin((k + 1) * 1.4) * 0.12
        c = P_BLUE if k % 2 == 0 else RED
        fl.face([(x0, y0, -0.7), (x1, y1, -0.7), (x1, y1, 0.0), (x0, y0, 0.0)], c, hint=(0, 1, 0))
        fl.face([(x0, y0 - 0.006, -0.7), (x1, y1 - 0.006, -0.7), (x1, y1 - 0.006, 0.0), (x0, y0 - 0.006, 0.0)], c, hint=(0, -1, 0))
    fl.build("MOV_CopsWestFlag", loc=(2.0, SY + 0.3, 13.7))
    mk("MK_AXIS_Flag_A", (2.0, SY + 0.3, 13.0))
    mk("MK_AXIS_Flag_B", (2.0, SY + 0.3, 14.0))

    # the bank: brick with columns and a vault door
    F, mb = building("x", 24.0, 40.0, SY, 1, 15.0, 5.4, 8.6, BRICK, BRICK2, P_CREAM, roof=ROOF2, roof2=W_DARK, sign="BANKA", signcol=W_DARK, textcol=GOLD, porch=False, door_w=2.4)
    for x in (25.6, 29.2, 34.8, 38.4):
        cone(mb, x, SY + 0.8, -0.05, 4.8, 0.34, 0.27, 8, P_CREAM)
    F.box(24.4, 39.6, -1.3, 0.0, 4.8, 5.3, P_CREAM, skip=("k",))
    F.box(24.2, 39.8, -1.6, 0.0, 0.0, 0.18, STONE, top=STONE2, skip=("b", "k"))
    mb.build("BLD_CopsWestBank")
    COL_BOXES[-1] = (24.0 - 0.2, 40.0 + 0.2, SY - 15.32, SY + 1.72, -1.0, 9.1)

    # the church at the street's east end
    F, mb = building("x", 50.0, 66.0, SY - 4.0, 1, 14.0, 5.0, 7.2, P_WHITE, P_CREAM, W_LIGHT, roof=W_OLD, roof2=W_DARK, porch=False, door_w=2.0, stepped=False)
    t = (56.0, 60.0)
    cz0, cz1 = 7.0, 13.0
    F.box(t[0], t[1], -0.32, 3.6, cz0, cz1, P_WHITE, skip=("b", "t"))
    F.box(t[0] - 0.12, t[1] + 0.12, -0.44, 3.72, cz1, cz1 + 0.16, W_LIGHT, skip=())
    F.window(58.0, 11.0, 1.4, 2.2, W_LIGHT)
    yf = F.Y(-0.44)
    yb = F.Y(3.72)
    ym = (yf + yb) / 2.0
    apex = (58.0, ym, cz1 + 3.6)
    corners = [(t[0] - 0.12, yf), (t[1] + 0.12, yf), (t[1] + 0.12, yb), (t[0] - 0.12, yb)]
    for i in range(4):
        a, b = corners[i], corners[(i + 1) % 4]
        mx = (a[0] + b[0]) / 2 - 58.0
        my = (a[1] + b[1]) / 2 - ym
        mb.face([(a[0], a[1], cz1 + 0.16), (b[0], b[1], cz1 + 0.16), apex], ROOF2, hint=(mx, my, 0.6))
    boxf(mb, 57.94, 58.06, ym - 0.06, ym + 0.06, cz1 + 3.55, cz1 + 5.0, W_DARK, skip=("-z",))
    boxf(mb, 57.55, 58.45, ym - 0.05, ym + 0.05, cz1 + 4.3, cz1 + 4.45, W_DARK, skip=())
    mb.build("BLD_CopsWestChurch")

    # ---- north row (fronts face -y, onto the street)
    F, mb = building("x", -104.0, -92.0, NY, -1, 10.6, 4.4, 6.6, P_SAND, "cfc8b6", W_DARK, sign="BERBER", signcol=W_DARK)
    tube(mb, (-101.5, NY - 2.5, 0.24), (-101.5, NY - 2.5, 2.6), 0.11, 6, RED)
    mb.build("BLD_CopsWestBarber")
    F, mb = building("x", -84.0, -67.0, NY, -1, 10.6, 5.0, 7.4, BARN, "9c4f32", P_CREAM, sign="YEM", signcol=P_CREAM, textcol=BLACK)
    F.box(-77.6, -73.4, -0.08, -0.0, 5.3, 6.3, BLACK, skip=("k",))
    mb.build("BLD_CopsWestFeed")
    F, mb = building("x", -49.0, -36.0, NY, -1, 10.6, 4.6, 6.8, "4a4034", "3a3836", W_LIGHT, sign="TABUTÇU", signcol=BLACK, textcol=P_CREAM)
    mb.build("BLD_CopsWestUndertaker")
    F, mb = building("x", -30.0, -13.0, NY, -1, 10.6, 4.8, 6.6, W_OLD, W_DARK, W_LIGHT, roof=RUST, roof2=RUST2, sign="DEMİRCİ", signcol=IRON, textcol=FIRE, windows=False, door_w=3.4, doorx=-21.5)
    # the forge: a bright glow inside its open door, a chimney, an anvil out front
    F.quad(-23.0, -20.0, -0.065, 0.3, 2.2, FIRE)
    boxf(mb, -16.8, -15.2, F.Y(8.0), F.Y(6.4), 4.8, 9.4, BRICK, skip=("-z",), top=BLACK)
    mb.build("BLD_CopsWestSmith")
    mk("MK_SMOKE_Smith", (-16.0, F.Y(7.2), 9.6))
    # stable at the east end of the row
    F, mb = building("x", 18.0, 30.0, NY, -1, 10.6, 4.6, 6.0, W_LIGHT, W_MID, W_DARK, sign="AHIR", signcol=W_DARK, windows=False, door_w=3.0, stepped=False)
    mb.build("BLD_CopsWestStable")

    build_water_tower(6.0, -32.0)
    build_mill()
    build_street_dressing()


def build_water_tower(cx, cy):
    mb = MB()
    H = 9.4
    feet = [(-3.4, -3.4), (3.4, -3.4), (3.4, 3.4), (-3.4, 3.4)]
    tops_ = [(-2.3, -2.3), (2.3, -2.3), (2.3, 2.3), (-2.3, 2.3)]
    for i in range(4):
        a, b = feet[i], tops_[i]
        beam(mb, (cx + a[0], cy + a[1], -0.1), (cx + b[0], cy + b[1], H), 0.34, W_MID)
        j = (i + 1) % 4
        for lv in (0.0, 0.5):
            pa = (cx + a[0] + (b[0] - a[0]) * lv, cy + a[1] + (b[1] - a[1]) * lv, H * lv + 0.6)
            c = feet[j]
            d = tops_[j]
            pb = (cx + c[0] + (d[0] - c[0]) * (lv + 0.5), cy + c[1] + (d[1] - c[1]) * (lv + 0.5), H * (lv + 0.5) - 0.2)
            beam(mb, pa, pb, 0.11 + 0.01 * i + (0.005 if lv > 0 else 0.0), W_DARK)
            if lv > 0:
                pc = (cx + c[0] + (d[0] - c[0]) * lv, cy + c[1] + (d[1] - c[1]) * lv, H * lv)
                pd = (cx + a[0] + (b[0] - a[0]) * lv, cy + a[1] + (b[1] - a[1]) * lv, H * lv)
                beam(mb, (pc[0], pc[1], pc[2] + 0.04 * i), (pd[0], pd[1], pd[2] + 0.04 * i), 0.2 + 0.012 * i, W_OLD)
        col(cx + a[0] - 0.3, cx + a[0] + 0.3, cy + a[1] - 0.3, cy + a[1] + 0.3, 6.0)
    # deck
    n = 12
    deck_r = 3.7
    pts = [(cx + math.cos(2 * math.pi * i / n) * deck_r, cy + math.sin(2 * math.pi * i / n) * deck_r, H) for i in range(n)]
    mb.face(pts, W_LIGHT, hint=(0, 0, 1))
    mb.face([(p[0], p[1], H - 0.2) for p in pts], W_DARK, hint=(0, 0, -1))
    cone(mb, cx, cy, H - 0.2, H, deck_r, deck_r, n, W_MID, top=False)
    # tank: staves in two tones, hoops, cone roof
    R = 3.1
    for i in range(n):
        a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        c = W_LIGHT if i % 2 == 0 else W_PALE
        ma = (a0 + a1) / 2.0
        mb.face([(cx + math.cos(a0) * R, cy + math.sin(a0) * R, H + 0.02), (cx + math.cos(a1) * R, cy + math.sin(a1) * R, H + 0.02),
                 (cx + math.cos(a1) * R, cy + math.sin(a1) * R, H + 4.5), (cx + math.cos(a0) * R, cy + math.sin(a0) * R, H + 4.5)], c, hint=(math.cos(ma), math.sin(ma), 0))
    for z in (H + 0.9, H + 2.3, H + 3.7):
        cone(mb, cx, cy, z, z + 0.12, R + 0.04, R + 0.04, n, IRON, top=False)
    cone(mb, cx, cy, H + 4.5, H + 7.0, R + 0.35, 0.02, n, RUST, top=False)
    mb.face([(cx + math.cos(2 * math.pi * i / n) * (R + 0.35), cy + math.sin(2 * math.pi * i / n) * (R + 0.35), H + 4.46) for i in range(n)], W_DARK, hint=(0, 0, -1))
    # spout
    beam(mb, (cx, cy - 3.1, H + 0.5), (cx, cy - 4.3, H - 0.8), 0.22, RUST2)
    tube(mb, (cx - 0.5, cy, H - 0.2), (cx - 0.5, cy, 0.0), 0.12, 6, IRON2, caps=False)
    # a name plate on the tank, facing the street
    S = Front(mb, cy - R - 0.08, -1)
    S.box(cx - 1.5, cx + 1.5, 0.0, 0.5, H + 2.5, H + 3.5, P_CREAM, skip=("k",))
    S.text("ALTIN", cx, H + 3.0, 0.62, -0.012, P_WINE, maxw=2.6)
    mb.build("BLD_CopsWestWaterTower")


def build_mill():
    # a water mill on the bank of the east pool; its wheel turns in the pool
    x0, x1 = -31.0, -19.0
    yy = river_y(-25.0) - BANK_D + 0.6
    F, mb = building("x", x0, x1, yy - 7.0, -1, 7.0, 4.6, 6.2, W_LIGHT, W_OLD, W_DARK, roof=ROOF2, roof2=W_DARK, sign="DEĞİRMEN", signcol=W_DARK, porch=False, stepped=False, door_w=2.0)
    mb.build("BLD_CopsWestMill")
    wy = river_y(-25.0) - 9.3
    wheel = MB()
    R, n = 3.1, 12
    for sy in (-0.75, 0.75):
        rim(wheel, R, 0.16, sy - 0.07, sy + 0.07, n, W_DARK)
    for i in range(n):
        a = 2 * math.pi * i / n
        c, s = math.cos(a), math.sin(a)
        pts = [(c * (R - 0.5), -0.72, s * (R - 0.5)), (c * (R + 0.22), -0.72, s * (R + 0.22)), (c * (R + 0.22), 0.72, s * (R + 0.22)), (c * (R - 0.5), 0.72, s * (R - 0.5))]
        wheel.face(pts, W_LIGHT, hint=(-s, 0, c))
        wheel.face([(p[0] - s * 0.03, p[1], p[2] + c * 0.03) for p in pts], W_MID, hint=(s, 0, -c))
        if i % 2 == 0:
            beam(wheel, (c * 0.3, 0.75, s * 0.3), (c * (R - 0.1), 0.75, s * (R - 0.1)), 0.1, W_OLD, caps=False)
            beam(wheel, (c * 0.3, -0.75, s * 0.3), (c * (R - 0.1), -0.75, s * (R - 0.1)), 0.1, W_OLD, caps=False)
    tube(wheel, (0, -1.1, 0), (0, 1.1, 0), 0.22, 6, IRON2)
    tube(wheel, (0, -3.2, 0), (0, -1.1, 0), 0.14, 6, IRON)
    wheel.build("MOV_CopsWestWaterWheel", loc=(-25.0, wy, 1.2))
    mk("MK_AXIS_WaterWheel_A", (-25.0, wy - 1.0, 1.2))
    mk("MK_AXIS_WaterWheel_B", (-25.0, wy + 1.0, 1.2))


def build_wagon(mb, x, y, canvas=True, along_x=True):
    """A covered wagon along x (or y), its bed 4.6 x 1.8, on the ground at z = 0."""
    def P(u, v, z):
        return (x + u, y + v, z) if along_x else (x + v, y + u, z)

    def B(u0, u1, v0, v1, z0, z1, c, skip=("-z",)):
        if along_x:
            boxf(mb, x + u0, x + u1, y + v0, y + v1, z0, z1, c, skip=skip)
        else:
            boxf(mb, x + v0, x + v1, y + u0, y + u1, z0, z1, c, skip=skip)

    B(-2.3, 2.3, -0.9, 0.9, 0.95, 1.65, W_LIGHT, skip=())
    B(-2.3, 2.3, -0.92, -0.9, 1.25, 1.35, W_DARK, skip=("+y",) if not along_x else ("+y",))
    for u in (-1.5, 1.5):
        r = 0.72 if u > 0 else 0.62
        for v in (-1.05, 1.05):
            a, b = P(u, v - 0.06, r + 0.02), P(u, v + 0.06, r + 0.02)
            tube(mb, a, b, r, 10, W_DARK, col2=W_OLD)
    beam(mb, P(-3.9, 0, 0.75), P(-2.3, 0, 1.0), 0.14, W_DARK)
    if canvas:
        n = 5
        rings = []
        for k in range(n):
            a = math.pi * k / (n - 1)
            rings.append((math.cos(a) * 0.95, 1.65 + math.sin(a) * 1.25))
        ua, ub = -2.0, 2.0
        for k in range(n - 1):
            (v0, z0), (v1, z1) = rings[k], rings[k + 1]
            q = [P(ua, v0, z0), P(ub, v0, z0), P(ub, v1, z1), P(ua, v1, z1)]
            nv = ((v0 + v1) / 2, (z0 + z1) / 2 - 1.65)
            hint = (0, nv[0], nv[1]) if along_x else (nv[0], 0, nv[1])
            mb.face(q, CANVAS if k % 2 == 0 else CANVAS2, hint=hint)
        for ue, s in ((ua, -1.0), (ub, 1.0)):
            pts = [P(ue, v, z) for (v, z) in rings]
            hint = (s, 0, 0) if along_x else (0, s, 0)
            mb.face(pts, CANVAS2, hint=hint)
    if along_x:
        col(x - 2.4, x + 2.4, y - 1.2, y + 1.2, 3.2)
    else:
        col(x - 1.2, x + 1.2, y - 2.4, y + 2.4, 3.2)


def brk_crate(n, x, y, s=1.1, c=W_PALE):
    mb = MB()
    boxf(mb, -s / 2, s / 2, -s / 2, s / 2, 0, s, c, skip=())
    t = 0.09
    for sy in (-1, 1):
        yy = sy * (s / 2 + 0.012)
        for (a, b) in (((-s / 2, 0.02), (s / 2, 0.02 + t)), ((-s / 2, s - 0.02 - t), (s / 2, s - 0.02))):
            mb.face([(a[0], yy, a[1]), (b[0], yy, a[1]), (b[0], yy, b[1]), (a[0], yy, b[1])], W_DARK, hint=(0, sy, 0))
    for sx in (-1, 1):
        xx = sx * (s / 2 + 0.012)
        for (a, b) in (((-s / 2, 0.02), (s / 2, 0.02 + t)), ((-s / 2, s - 0.02 - t), (s / 2, s - 0.02))):
            mb.face([(xx, a[0], a[1]), (xx, b[0], a[1]), (xx, b[0], b[1]), (xx, a[0], b[1])], W_DARK, hint=(sx, 0, 0))
    mb.build("BRK_crate_%02d" % n, loc=(x, y, height(x, y) + 0.02))


def brk_barrel(n, x, y):
    mb = MB()
    k = 10
    prof = [(0.0, 0.34), (0.45, 0.42), (0.9, 0.34)]
    for j in range(2):
        z0, r0 = prof[j]
        z1, r1 = prof[j + 1]
        cone(mb, 0, 0, z0, z1, r0, r1, k, W_LIGHT if j == 0 else W_MID, top=False, bottom=False)
    mb.face([(math.cos(2 * math.pi * i / k) * 0.34, math.sin(2 * math.pi * i / k) * 0.34, 0.9) for i in range(k)], W_DARK, hint=(0, 0, 1))
    mb.face([(math.cos(2 * math.pi * i / k) * 0.34, math.sin(2 * math.pi * i / k) * 0.34, 0.0) for i in range(k)], W_DARK, hint=(0, 0, -1))
    for z, r in ((0.18, 0.395), (0.68, 0.385)):
        cone(mb, 0, 0, z, z + 0.05, r, r, k, IRON, top=False)
    mb.build("BRK_crate_%02d" % n, loc=(x, y, height(x, y) + 0.02))


def brk_bench(n, x, y):
    mb = MB()
    boxf(mb, -1.0, 1.0, -0.2, 0.2, 0.42, 0.5, W_PALE, skip=())
    for sx in (-0.85, 0.85):
        boxf(mb, sx - 0.05, sx + 0.05, -0.17, 0.17, 0.0, 0.42, W_DARK, skip=("+z",))
    mb.build("BRK_bench_%02d" % n, loc=(x, y, height(x, y) + 0.02))


def brk_hay(n, x, y):
    mb = MB()
    boxf(mb, -0.7, 0.7, -0.45, 0.45, 0.0, 0.8, HAY, top=HAY2, skip=())
    for sx in (-0.3, 0.3):
        for sy in (-1, 1):
            mb.face([(sx - 0.03, sy * 0.462, 0.0), (sx + 0.03, sy * 0.462, 0.0), (sx + 0.03, sy * 0.462, 0.8), (sx - 0.03, sy * 0.462, 0.8)], W_DARK, hint=(0, sy, 0))
    mb.build("BRK_crate_%02d" % n, loc=(x, y, height(x, y) + 0.02))


def brk_cactus(n, x, y, s=1.0):
    mb = MB()
    h = 3.4 * s
    cone(mb, 0, 0, 0.0, h, 0.3 * s, 0.22 * s, 7, CACT, top=True, bottom=True)
    for (side, z0, l) in ((1, 1.2, 1.0), (-1, 1.7, 0.8)):
        a = (side * 0.2 * s, 0, z0 * s)
        b = (side * 0.2 * s + side * 0.6 * s, 0, z0 * s + 0.15 * s)
        tube(mb, a, b, 0.14 * s, 5, CACT2, caps=False)
        tube(mb, (b[0], 0.012, b[2] - 0.06 * s), (b[0], 0.012, b[2] + l * s), 0.125 * s, 6, CACT2)
    mb.build("BRK_tree_small_%02d" % n, loc=(x, y, height(x, y) + 0.02))


def build_street_dressing():
    # props on the street's edges and on the corners of the alleys: knock-over crates, barrels, benches, hay
    n = 1
    for (x, y) in ((-86.5, -57.0), (-43.5, -57.2), (-12.0, -57.2), (21.0, -57.2), (44.0, -57.2), (-64.0, -41.0)):
        brk_crate(n, x, y)
        n += 1
    for (x, y) in ((-85.5, -56.0), (-42.0, -56.5), (-11.0, -56.4), (20.0, -55.9), (-34.0, -41.0), (-5.0, -41.5), (16.0, -41.2), (-90.0, -41.0), (-37.0, -80.0), (22.0, -80.0)):
        brk_barrel(n, x, y)
        n += 1
    for (x, y) in ((-66.8, -42.2), (47.0, -42.0), (47.0, -55.0), (-110.0, -60.0), (-114.0, -62.0), (72.0, -56.0), (74.0, -56.5), (100.0, -22.0 - 22.0)):
        brk_hay(n, x, y)
        n += 1
    # a crate stack in the yard and on the depot's platform
    for (x, y) in ((88.0, -44.0), (89.6, -44.6), (66.0, -46.0), (104.0, 72.0), (78.0, 74.0), (80.0, 73.4), (-100.0, 68.0), (-102.0, 66.8)):
        brk_crate(n, x, y, 1.0)
        n += 1
    b = 1
    for (x, y) in ((-112.0, -33.0), (-16.0, -24.0), (5.0, -22.5), (-92.0, 24.0)):
        brk_bench(b, x, y)
        b += 1

    # wagons parked on the street's north kerb and in the yard
    mb = MB()
    build_wagon(mb, -76.0, -42.6)
    build_wagon(mb, 34.0, -43.0, canvas=False)
    build_wagon(mb, 84.0, -60.0, along_x=False)
    mb.build("BLD_CopsWestWagons")

    # telegraph poles down the river road's town side
    tp = MB()
    px = -110.0
    prev = None
    while px < 32.0:
        y = -26.4
        if any(a <= px <= b for a, b in ((-66.0, -50.0),)):
            px += 8.0
            continue
        tube(tp, (px, y, -0.1), (px, y, 8.0), 0.13, 6, W_DARK)
        beam(tp, (px - 0.9, y, 7.4), (px + 0.9, y, 7.4), 0.12, W_MID)
        col(px - 0.25, px + 0.25, y - 0.25, y + 0.25, 5.0)
        if prev is not None:
            beam(tp, (prev - 0.0, y, 7.45), (px, y, 7.45), 0.03, BLACK, caps=False)
        prev = px
        px += 19.0
    tp.build("BLD_CopsWestPoles")

    # the stage stop at the street's west end (escape 1): a signpost and a stagecoach by the wall
    st = MB()
    build_wagon(st, -112.0, -68.0)
    tube(st, (-97.0, -42.0, -0.1), (-97.0, -42.0, 4.0), 0.1, 6, W_DARK)
    boxf(st, -97.13, -96.87, -42.8, -41.2, 3.1, 3.7, W_TAN, skip=())
    col(-97.25, -96.75, -42.25, -41.75, 4.2)
    st.build("BLD_CopsWestStageStop")


# =====================================================================================================================
# North of the line: the far side
# =====================================================================================================================
def build_north():
    # the hideout: an old red barn with a hay loft, wagons round the yard
    F, mb = building("x", -104.0, -84.0, 70.0, -1, 12.0, 5.6, 9.2, BARN, BARN2, P_CREAM, roof=RUST2, roof2=W_DARK, sign="HAYDUT", signcol=W_DARK, porch=False, door_w=4.2, stepped=False)
    for x in (-97.5, -90.5):
        F.box(x - 0.08, x + 0.08, -0.06, 0.0, 0.2, 5.0, P_CREAM, skip=("k",))
    mb.build("BLD_CopsWestHideout")

    wg = MB()
    build_wagon(wg, -70.0, 66.0, along_x=False)
    build_wagon(wg, -66.0, 49.0, along_x=False)
    build_wagon(wg, -108.0, 44.0)
    wg.build("BLD_CopsWestHideoutWagons")

    # the camp fire (its flame flickers)
    cf = MB()
    n = 7
    for i in range(n):
        a = 2 * math.pi * i / n
        blob(cf, -103.0 + math.cos(a) * 1.0, 54.0 + math.sin(a) * 1.0, 0.28, 0.3, i, ["5b5146", "665c52"], sink=0.1)
    cf.build("DECO_CopsWestFireRing")
    col(-104.5, -101.5, 52.5, 55.5, 1.0)
    fl = MB()
    cone(fl, 0, 0, 0.0, 1.2, 0.5, 0.02, 6, FIRE, top=False)
    cone(fl, 0, 0, 0.0, 0.7, 0.26, 0.02, 5, LAMP, top=False)
    fl.build("MOV_CopsWestFlame", loc=(-103.0, 54.0, 0.08))
    mk("MK_LIGHT_Fire", (-103.0, 54.0, 1.5))

    # the panning camp by the river's north bank
    tents = MB()
    for (x, y, along) in ((-42.0, 38.0, True), (-22.0, 48.0, False)):
        hw, hl, h = 2.4, 3.0, 2.6
        ux, uy = (1, 0) if along else (0, 1)
        vx, vy = -uy, ux

        def P(u, v, z):
            return (x + ux * u + vx * v, y + uy * u + vy * v, z)

        tents.face([P(-hl, -hw, 0), P(hl, -hw, 0), P(hl, 0, h), P(-hl, 0, h)], CANVAS, hint=(-vx, -vy, 0.6))
        tents.face([P(-hl, hw, 0), P(hl, hw, 0), P(hl, 0, h), P(-hl, 0, h)], CANVAS2, hint=(vx, vy, 0.6))
        tents.face([P(hl, -hw, 0), P(hl, hw, 0), P(hl, 0, h)], W_DARK, hint=(ux, uy, 0))
        tents.face([P(-hl, -hw, 0), P(-hl, hw, 0), P(-hl, 0, h)], CANVAS, hint=(-ux, -uy, 0))
        col(x - (hl if along else hw) - 0.15, x + (hl if along else hw) + 0.15, y - (hw if along else hl) - 0.15, y + (hw if along else hl) + 0.15, 2.8)
    # the long sluice on trestles
    a, b = Vector((-13.0, 44.0, 2.2)), Vector((-3.0, 31.0, 0.9))
    for i in range(5):
        t = i / 4.0
        p = a.lerp(b, t)
        beam(tents, (p.x - 0.6, p.y - 0.4, -0.05), (p.x, p.y, p.z), 0.14, W_DARK)
        beam(tents, (p.x + 0.6, p.y + 0.4, -0.05), (p.x, p.y, p.z - 0.2), 0.1, W_OLD)
        col(p.x - 0.8, p.x + 0.8, p.y - 0.8, p.y + 0.8, p.z)
    d = (b - a).normalized()
    sv = Vector((-d.y, d.x, 0)).normalized()
    for s in (-0.4, 0.4):
        pa, pb = a + sv * s + Vector((0, 0, 0.2)), b + sv * s + Vector((0, 0, 0.2))
        beam(tents, pa, pb, 0.1, W_LIGHT)
    tents.face([a - sv * 0.35 + Vector((0, 0, 0.14)), b - sv * 0.35 + Vector((0, 0, 0.14)), b + sv * 0.35 + Vector((0, 0, 0.14)), a + sv * 0.35 + Vector((0, 0, 0.14))], WATER_FORD, hint=(0, 0, 1))
    tents.build("BLD_CopsWestPanningCamp")

    # the prospector's shack
    F, mb = building("x", -12.0, 0.0, 66.0, -1, 9.0, 3.3, 4.4, W_OLD, W_DARK, W_MID, roof=RUST, roof2=RUST2, porch=False, stepped=False, door_w=1.3, doorx=-8.0)
    mb.build("BLD_CopsWestShack")

    # the windmill: a lattice tower, a wheel turning in the wind
    wm = MB()
    wx, wy, H = 20.0, 66.0, 11.0
    feet = [(-2.2, -2.2), (2.2, -2.2), (2.2, 2.2), (-2.2, 2.2)]
    for i in range(4):
        a = feet[i]
        beam(wm, (wx + a[0], wy + a[1], -0.1), (wx + a[0] * 0.25, wy + a[1] * 0.25, H), 0.2, W_LIGHT)
        c = feet[(i + 1) % 4]
        dz = 0.03 * i
        beam(wm, (wx + a[0] * 0.62, wy + a[1] * 0.62, H * 0.5 + dz), (wx + c[0] * 0.62, wy + c[1] * 0.62, H * 0.5 + dz), 0.1 + 0.012 * i, W_OLD)
        beam(wm, (wx + a[0] * 0.3, wy + a[1] * 0.3, H * 0.95 + dz), (wx + c[0] * 0.3, wy + c[1] * 0.3, H * 0.95 + dz), 0.1 + 0.012 * i, W_OLD)
        beam(wm, (wx + a[0], wy + a[1], 0.5), (wx + c[0] * 0.62, wy + c[1] * 0.62, H * 0.5 - 0.1), 0.07 + 0.01 * i, W_DARK)
        col(wx + a[0] - 0.25, wx + a[0] + 0.25, wy + a[1] - 0.25, wy + a[1] + 0.25, 4.0)
    tube(wm, (wx, wy - 0.4, H + 0.4), (wx, wy + 0.8, H + 0.4), 0.14, 6, IRON)
    beam(wm, (wx, wy + 0.8, H + 0.4), (wx, wy + 3.0, H + 0.4), 0.07, IRON)
    wm.face([(wx, wy + 2.3, H - 0.3), (wx, wy + 3.2, H - 0.1), (wx, wy + 3.2, H + 1.0), (wx, wy + 2.3, H + 1.1)], RED, hint=(1, 0, 0))
    wm.face([(wx - 0.01, wy + 2.3, H - 0.3), (wx - 0.01, wy + 3.2, H - 0.1), (wx - 0.01, wy + 3.2, H + 1.0), (wx - 0.01, wy + 2.3, H + 1.1)], RED, hint=(-1, 0, 0))
    wm.build("BLD_CopsWestWindmill")
    wh = MB()
    nb = 12
    for i in range(nb):
        a0 = 2 * math.pi * i / nb
        a1 = a0 + 2 * math.pi / nb * 0.68
        ri, ro = 0.6, 2.5
        wh.face([(math.cos(a0) * ri, 0.0, math.sin(a0) * ri), (math.cos(a0) * ro, 0.0, math.sin(a0) * ro),
                 (math.cos(a1) * ro, -0.2, math.sin(a1) * ro), (math.cos(a1) * ri, -0.2, math.sin(a1) * ri)], W_PALE if i % 2 == 0 else P_CREAM, hint=(0, -1, 0))
        wh.face([(math.cos(a0) * ri, 0.012, math.sin(a0) * ri), (math.cos(a0) * ro, 0.012, math.sin(a0) * ro),
                 (math.cos(a1) * ro, -0.188, math.sin(a1) * ro), (math.cos(a1) * ri, -0.188, math.sin(a1) * ri)], W_MID, hint=(0, 1, 0))
    wh.build("MOV_CopsWestWindWheel", loc=(wx, wy - 0.55, H + 0.4))
    mk("MK_AXIS_Wind_A", (wx, wy - 1.0, H + 0.4))
    mk("MK_AXIS_Wind_B", (wx, wy + 1.0, H + 0.4))

    # the steam train at the depot: engine, tender, flat car with gold crates, on the far side's rails
    rl = MB()
    ry = 81.0
    x = 2.0
    n = int((84.0 - x) / 1.3)
    for i in range(n):
        xx = x + (84.0 - x) * (i + 0.5) / n
        rl.face([(xx - 0.17, ry - 0.88, 0.028), (xx + 0.17, ry - 0.88, 0.028), (xx + 0.17, ry + 0.88, 0.028), (xx - 0.17, ry + 0.88, 0.028)], W_DARK, hint=(0, 0, 1))
    for yr in (ry - 0.72, ry + 0.72):
        boxf(rl, x, 84.0, yr - 0.04, yr + 0.04, 0.0, 0.08, IRON2, skip=("-z", "-x", "+x"))
    rl.build("DECO_CopsWestTrainRails")

    tr = MB()
    ex = 70.0   # engine's middle
    boxf(tr, ex - 7.0, ex + 6.0, ry - 1.3, ry + 1.3, 0.9, 1.2, IRON, skip=())
    # boiler, firebox, funnel, dome, cab
    tube(tr, (ex - 3.0, ry, 2.6), (ex + 5.4, ry, 2.6), 1.15, 10, BLACK, col2=IRON2)
    for bx in (-1.5, 0.8, 3.0):
        tube(tr, (ex + bx, ry, 2.6), (ex + bx + 0.16, ry, 2.6), 1.19, 10, GOLD2, caps=False)
    tube(tr, (ex + 5.4, ry, 2.6), (ex + 5.5, ry, 2.6), 0.95, 10, IRON2)
    cone(tr, ex + 4.2, ry, 3.6, 5.3, 0.36, 0.72, 8, IRON)
    cone(tr, ex + 4.2, ry, 5.3, 5.6, 0.72, 0.8, 8, BLACK)
    cone(tr, ex + 0.8, ry, 3.6, 4.5, 0.46, 0.28, 8, GOLD2)
    boxf(tr, ex - 6.6, ex - 3.0, ry - 1.4, ry + 1.4, 1.2, 4.2, RED, skip=("-z", "+z"))
    boxf(tr, ex - 6.9, ex - 2.7, ry - 1.65, ry + 1.65, 4.2, 4.4, BLACK, skip=())
    for sy in (-1, 1):
        yy = ry + sy * 1.412
        tr.face([(ex - 6.0, yy, 2.5), (ex - 3.8, yy, 2.5), (ex - 3.8, yy, 3.8), (ex - 6.0, yy, 3.8)], GLASS, hint=(0, sy, 0))
        for wx_, wr in ((ex + 3.4, 0.62), (ex + 1.0, 0.98), (ex - 1.3, 0.98), (ex - 4.6, 0.62)):
            tube(tr, (wx_, ry + sy * 0.72, wr + 0.08), (wx_, ry + sy * 1.0, wr + 0.08), wr, 10, RED, col2=IRON)
        beam(tr, (ex + 1.0, ry + sy * 1.06, 1.05), (ex - 1.3, ry + sy * 1.06, 1.05), 0.1, IRON2)
    # cowcatcher
    p0, p1 = (ex + 6.0, ry - 1.3), (ex + 6.0, ry + 1.3)
    tip = (ex + 7.8, ry)
    tr.face([(p0[0], p0[1], 1.2), (tip[0], tip[1], 0.25), (p0[0], p0[1], 0.25)], RED, hint=(0.4, -1, 0))
    tr.face([(p1[0], p1[1], 1.2), (p1[0], p1[1], 0.25), (tip[0], tip[1], 0.25)], RED, hint=(0.4, 1, 0))
    tr.face([(p0[0], p0[1], 1.2), (p1[0], p1[1], 1.2), (tip[0], tip[1], 0.25)], RED, hint=(1, 0, 1))
    boxf(tr, ex + 5.45, ex + 5.8, ry - 0.2, ry + 0.2, 3.0, 3.5, LAMP, skip=())
    # tender
    tx = ex - 11.2
    boxf(tr, tx - 3.2, tx + 3.2, ry - 1.3, ry + 1.3, 0.8, 1.0, IRON, skip=())
    boxf(tr, tx - 3.0, tx + 3.0, ry - 1.3, ry + 1.3, 1.0, 3.0, W_DARK, top="1f1d1c", skip=("-z",))
    for wxx in (tx - 2.0, tx + 2.0):
        for sy in (-1, 1):
            tube(tr, (wxx, ry + sy * 0.72, 0.48), (wxx, ry + sy * 0.98, 0.48), 0.42, 8, IRON, col2=RUST2)
    # flat cars with crates of gold
    for cx in (ex - 20.5, ex - 30.5):
        boxf(tr, cx - 4.4, cx + 4.4, ry - 1.3, ry + 1.3, 0.8, 1.05, W_LIGHT, skip=())
        for wxx in (cx - 3.0, cx + 3.0):
            for sy in (-1, 1):
                tube(tr, (wxx, ry + sy * 0.72, 0.48), (wxx, ry + sy * 0.98, 0.48), 0.42, 8, IRON, col2=RUST2)
        for ox, s, c, top in ((-2.2, 1.5, W_TAN, GOLD), (0.1, 1.3, W_PALE, GOLD2), (2.3, 1.6, W_TAN, GOLD)):
            boxf(tr, cx + ox - s / 2, cx + ox + s / 2, ry - s / 2, ry + s / 2, 1.07, 1.07 + s, c, top=top)
    tr.build("BLD_CopsWestTrain")
    col(ex - 35.2, ex + 8.0, ry - 1.8, ry + 1.8, 5.8)
    mk("MK_SMOKE_Train", (ex + 4.2, ry, 5.9))

    # the depot (escape 2): a platform, a water crane
    F, mb = building("x", 84.0, 110.0, 74.0, -1, 10.5, 4.8, 7.6, P_SAND, "cfc8b6", P_WINE, roof=W_DARK, roof2=ROOF2, sign="İSTASYON", signcol=P_WINE, door_w=2.4)
    mb.build("BLD_CopsWestDepot")
    wc = MB()
    cone(wc, 87.0, 71.0, -0.05, 4.8, 0.3, 0.22, 7, IRON)
    tube(wc, (87.0, 71.0, 4.5), (84.5, 71.0, 4.5), 0.18, 6, IRON2)
    wc.build("BLD_CopsWestWaterCrane")
    col(86.6, 87.4, 70.6, 71.4, 5.0)

    # the far yard's parked carts and timber by the north portals
    pk = MB()
    boxf(pk, 45.0, 49.0, 27.5, 31.0, -0.1, 1.5, W_DARK, top=W_MID)
    boxf(pk, 45.5, 48.5, 28.0, 30.5, 1.5, 2.4, W_MID, top=W_LIGHT)
    boxf(pk, 63.5, 67.0, 27.5, 30.0, -0.1, 1.2, W_OLD, top=W_LIGHT)
    pk.build("BLD_CopsWestTimber")
    col(44.9, 49.1, 27.4, 31.1, 3.0)
    col(63.4, 67.1, 27.4, 30.1, 3.0)

    # the stamp mill and the powder shed in the mine yard
    F, mb = building("x", 90.0, 112.0, -40.0, -1, 19.4, 7.0, 11.0, MILL_C, W_OLD, W_DARK, roof=RUST, roof2=RUST2, sign="CEVHER", signcol=W_DARK, porch=False, door_w=4.0)
    boxf(mb, 104.0, 106.5, -30.0, -27.5, 7.0, 16.0, BRICK, top=BLACK, skip=("-z",))
    mb.build("BLD_CopsWestStampMill")
    F, mb = building("x", 98.0, 112.0, -72.0, 1, 11.0, 3.2, 4.8, BRICK2, BRICK, W_DARK, sign="BARUT", signcol=BLACK, textcol=RED, porch=False, door_w=1.6, stepped=False)
    mb.build("BLD_CopsWestPowder")

    # rocks: cover on the far side and the yard's corners
    rk = MB()
    for i, (x, y, r, h) in enumerate(ROCKS):
        blob(rk, x, y, r, h, i + 51, STRATA)
    rk.build("SOLID_CopsWestRocks")

    # cacti, knock-over
    for i, (x, y, s) in enumerate(CACTI, 1):
        brk_cactus(i, x, y, s)

    # tumbleweeds: rolled by the rig along the street and the far side
    for i in range(1, 5):
        tw = MB()
        k = 7
        R = 0.55 + 0.1 * (i % 2)
        for a in range(k * 2):
            # chords of a ball, each its own thickness
            th0, ph0 = 2 * math.pi * hsh(a, i, 1), math.pi * (hsh(a, i, 2) - 0.5)
            th1, ph1 = th0 + 2.1 + hsh(a, i, 3), math.pi * (hsh(a, i, 4) - 0.5)
            pa = (math.cos(th0) * math.cos(ph0) * R, math.sin(th0) * math.cos(ph0) * R, math.sin(ph0) * R)
            pb = (math.cos(th1) * math.cos(ph1) * R, math.sin(th1) * math.cos(ph1) * R, math.sin(ph1) * R)
            beam(tw, pa, pb, 0.035 + 0.005 * a, "8a6a38" if a % 2 == 0 else "6b5c33", caps=False)
        tw.build("MOV_CopsWestTumble_%d" % i, loc=TUMBLE[i - 1][0] + (R, ))
        mk("MK_TUMBLE_%d_A" % i, TUMBLE[i - 1][0] + (R, ))
        mk("MK_TUMBLE_%d_B" % i, TUMBLE[i - 1][1] + (R, ))


MILL_C = "78736b"
ROCKS = [(-72.0, 38.0, 4.0, 9.0), (-45.0, 68.0, 5.0, 12.0), (-62.0, 76.0, 5.0, 10.0), (40.0, 48.0, 4.0, 8.0), (70.0, 53.0, 4.5, 11.0), (110.0, 42.0, 4.0, 9.0),
         (45.0, 64.0, 3.5, 7.0), (-112.0, 76.0, 4.0, 10.0), (-15.0, 28.0, 2.6, 5.5), (112.0, -62.0, 3.0, 6.0), (78.0, -70.0, 3.5, 7.0), (-114.0, -74.0, 3.0, 6.0),
         (2.0, 42.0, 3.0, 6.0)]
CACTI = [(-112.0, 28.0, 1.0), (-100.0, 34.0, 0.8), (-80.0, 32.0, 1.1), (-52.0, 30.0, 0.9), (-35.0, 28.0, 1.1), (-20.0, 70.0, 1.0), (-35.0, 78.0, 0.9), (-75.0, 84.0, 1.0),
         (12.0, 46.0, 1.1), (30.0, 40.0, 0.9), (62.0, 62.0, 1.0), (84.0, 58.0, 0.9), (108.0, 54.0, 1.1), (50.0, 36.0, 0.8), (-108.0, -30.0, 0.9), (94.0, -66.0, 1.0)]
TUMBLE = [((-112.0, -48.0), (64.0, -43.0)), ((70.0, -52.0), (-108.0, -55.0)), ((-90.0, 40.0), (70.0, 56.0)), ((100.0, 44.0), (-30.0, 72.0))]

# ---- markers
COPS = [(x, y) for x in (-6.0, 1.0, 8.0, 15.0) for y in (-52.0, -46.0)]
ROBBERS = [(x, y) for x in (-98.0, -91.0, -84.0, -77.0) for y in (54.0, 60.0)]
HIDEOUT = (-88.0, 58.0, 12.0)
ESCAPES = [(-107.0, -49.0, 8.0), (96.0, 62.0, 10.0)]
LOOT = [(32.0, -51.0), (-25.0, -46.0), (-83.0, -68.0), (-58.0, river_y(-58.0) - 1.0), (56.0, 3.5), (38.0, -10.0), (54.0, -48.0), (102.0, -52.0), (88.0, -76.0),
        (-30.0, 42.0), (28.0, 58.0), (56.0, 42.0), (64.0, 68.0), (-110.0, 36.0), (10.0, -83.0), (-12.0, -20.0)]
# Where cars are put back, and with the others the bots' road network: (x, y, heading x, heading y)
RESPAWN = [
    # main street
    (-92.0, -49.0, 1, 0), (-70.0, -49.0, 1, 0), (-58.0, -49.0, 1, 0), (-40.0, -49.0, 1, 0), (-10.0, -49.0, 1, 0), (20.0, -49.0, 1, 0), (46.0, -49.0, 1, 0),
    # back alley and the alleys to it
    (-100.0, -83.0, 1, 0), (-83.0, -83.0, 1, 0), (-41.0, -83.0, 1, 0), (-9.0, -83.0, 1, 0), (19.0, -83.0, 1, 0), (45.0, -83.0, 1, 0), (70.0, -84.0, 1, 0),
    (-41.0, -68.0, 0, 1), (-9.0, -68.0, 0, 1), (19.0, -68.0, 0, 1), (45.0, -68.0, 0, 1), (-111.0, -66.0 + 14.0, 0, 1),
    # river road, ford road, alleys through the north row
    (-58.0, -30.0, 0, 1), (-58.0, -18.0, 0, 1), (-88.0, -20.0, 1, 0), (-110.0, -20.0, 1, 0), (-32.0, -20.0, 1, 0), (-5.0, -20.0, 1, 0), (12.0, -20.0, 1, 0),
    (-88.0, -32.0, 0, 1), (-33.0, -32.0, 0, 1), (-5.0, -32.0, 0, 1), (16.0, -36.0, 0, -1),
    # mine yard
    (24.0, -24.0, 1, 0), (38.0, -30.0, 0, 1), (50.0, -40.0, 1, 0), (75.0, -30.0, 0, 1), (72.0, -46.0, 1, 0), (86.0, -50.0, 1, 0), (100.0, -62.0, 0, 1), (92.0, -80.0, 0, 1),
    # tunnels and the gallery
    (38.0, -24.0, 0, 1), (38.0, -6.0, 0, 1), (38.0, 3.5, 0, 1), (38.0, 16.0, 0, 1), (38.0, 31.0, 0, 1),
    (75.0, -24.0, 0, 1), (75.0, -6.0, 0, 1), (75.0, 3.5, 0, 1), (75.0, 16.0, 0, 1), (75.0, 31.0, 0, 1), (46.0, 3.5, 1, 0), (66.0, 3.5, 1, 0),
    # the ford
    (-58.0, -13.0, 0, 1), (-58.0, river_y(-58.0), 0, 1), (-58.0, 17.0, 0, 1),
    # the far side
    (-58.0, 26.0, 0, 1), (-88.0, 28.0, 1, 0), (-100.0, 38.0, 1, 0), (-28.0, 26.0, 1, 0), (6.0, 30.0, 1, 0), (20.0, 36.0, 1, 0), (56.0, 34.0, 1, 0), (95.0, 36.0, 1, 0),
    (-56.0, 48.0, 1, 0), (-32.0, 56.0, 1, 0), (2.0, 56.0, 1, 0), (32.0, 52.0, 1, 0), (60.0, 56.0, 1, 0), (90.0, 46.0, 1, 0), (-58.0, 62.0, 1, 0), (-22.0, 78.0, 1, 0), (10.0, 76.0, 1, 0), (52.0, 72.0, 1, 0),
    (108.0, 30.0, -1, 0), (116.0 - 8.0, 62.0, -1, 0),
]


def markers():
    mk("MK_DUST_Street", (0.0, -49.0, 1.2))
    mk("MK_DUST_North", (0.0, 55.0, 1.2))
    for i, (x, y) in enumerate(COPS, 1):
        mk("MK_SPAWN_COP_%02d" % i, (x, y, height(x, y) + 0.02), face_dir_deg(-1, 0))
    for i, (x, y) in enumerate(ROBBERS, 1):
        mk("MK_SPAWN_ROBBER_%02d" % i, (x, y, height(x, y) + 0.02), face_dir_deg(1, 0))
    for i, (x, y) in enumerate(LOOT, 1):
        mk("MK_LOOT_%02d" % i, (x, y, height(x, y) + 0.02))
    for i, (x, y, dx, dy) in enumerate(RESPAWN, 1):
        mk("MK_RESPAWN_%02d" % i, (x, y, height(x, y) + 0.02), face_dir_deg(dx, dy))
    mk("MK_HIDEOUT", (HIDEOUT[0], HIDEOUT[1], height(HIDEOUT[0], HIDEOUT[1]) + 0.02))
    mk("MK_RADIUS_HIDEOUT", (HIDEOUT[0] + HIDEOUT[2], HIDEOUT[1], 0.0))
    for i, (x, y, r) in enumerate(ESCAPES, 1):
        mk("MK_ESCAPE_%d" % i, (x, y, height(x, y) + 0.02))
        mk("MK_RADIUS_ESCAPE_%d" % i, (x + r, y, 0.0))

    # the falls' streaks (the rig slides them down the face)
    for i, y in enumerate((0.8, 3.1, 5.5, 7.8), 1):
        mb = MB()
        l = 1.1
        w = 0.42
        mb.face([(-0.02, -w, -l), (-0.02, w, -l), (-0.02, w, l), (-0.02, -w, l)], FOAM, hint=(-1, 0, 0))
        mb.build("MOV_CopsWestFall_%d" % i, loc=(-7.0, y, 6.0))
        mk("MK_FALL_%d_A" % i, (-6.75, y, 7.0))
        mk("MK_FALL_%d_B" % i, (-7.0, y, 0.4))


def build_falls():
    mb = MB()
    # the sheet of water down the mesa's west face
    ya, yb = -0.5, 9.0
    prof = [(-3.2, 13.5), (-5.0, 7.0), (-6.5, 3.0), (-6.5, -0.4)]
    for k in range(len(prof) - 1):
        (xa, za), (xb, zb) = prof[k], prof[k + 1]
        mb.face([(xa, ya, za), (xa, yb, za), (xb, yb, zb), (xb, ya, zb)], WATER_FORD if k % 2 == 0 else "79c3e8", hint=(-1, 0, 0.2))
    # the lip it comes over and the rocks at its foot
    blob(mb, -3.6, -1.4, 1.5, 12.0, 3, STRATA, sink=0.0)
    blob(mb, -3.6, 10.0, 1.5, 12.0, 8, STRATA, sink=0.0)
    mb.build("DECO_CopsWestFalls")
    # white water where it lands (the flicker of the rig's foam is enough; this stays)
    fm = MB()
    n = 10
    for k, (cx, cy, r) in enumerate(((-8.0, 2.0, 2.6), (-8.2, 6.4, 2.4), (-10.5, 4.3, 2.2))):
        z = WATER_Z + 0.02 + 0.012 * k
        fm.face([(cx + math.cos(2 * math.pi * i / n) * r, cy + math.sin(2 * math.pi * i / n) * r * 0.8, z) for i in range(n)], FOAM, hint=(0, 0, 1))
    fm.build("DECO_CopsWestFallFoam")


def build_cols():
    c = MB()
    for (x0, x1, y0, y1, z0, z1) in COL_BOXES:
        c.box(x0, x1, y0, y1, z0, z1, IRON)
    c.build("COL_CopsWestTown")


# =====================================================================================================================
# Checks by numbers: where cars go (the same sweeps the bots' road graph uses, as rays)
# =====================================================================================================================
def validate():
    meshes = [o for o in bpy.data.objects if o.type == "MESH" and o.name.split("_")[0] in ("ROAD", "SOLID", "COL")]
    verts, tris = [], []
    for o in meshes:
        off = len(verts)
        verts.extend([o.matrix_world @ v.co for v in o.data.vertices])
        o.data.calc_loop_triangles()
        tris.extend([tuple(i + off for i in t.vertices) for t in o.data.loop_triangles])
    bvh = BVHTree.FromPolygons(verts, tris)

    pts = []
    for (x, y) in COPS + ROBBERS + LOOT:
        pts.append((x, y))
    for (x, y, *_r) in RESPAWN:
        pts.append((x, y))
    pts += [(HIDEOUT[0], HIDEOUT[1])] + [(e[0], e[1]) for e in ESCAPES]
    named = ["COP"] * len(COPS) + ["ROB"] * len(ROBBERS) + ["LOOT"] * len(LOOT) + ["RESP"] * len(RESPAWN) + ["HIDE"] + ["ESC"] * len(ESCAPES)
    bad_ground, bad_free = [], []
    P = []
    for k, (x, y) in enumerate(pts):
        z = height(x, y) + 0.02
        P.append(Vector((x, y, z)))
        hit = bvh.ray_cast(Vector((x, y, z + 3.0)), Vector((0, 0, -1)), 8.0)
        if hit[0] is None or abs(hit[0].z - height(x, y)) > 0.3:
            bad_ground.append((named[k], x, y, None if hit[0] is None else round(hit[0].z, 2)))
        # room for a car at car height: 12 directions out to 1.6 m (the graph's sweep radius 1.1 + margin)
        for i in range(12):
            a = 2 * math.pi * i / 12
            d = Vector((math.cos(a), math.sin(a), 0))
            h = bvh.ray_cast(Vector((x, y, z + 1.0)), d, 1.6)
            if h[0] is not None:
                bad_free.append((named[k], x, y))
                break
        if any(abs(x) > 113 and False for _ in ()):
            pass

    def clear(a, b):
        a2, b2 = a + Vector((0, 0, 1.5)), b + Vector((0, 0, 1.5))
        d = b2 - a2
        l = d.length
        if l < 0.5:
            return True
        n = d / l
        u = n.cross(Vector((0, 0, 1)))
        u.normalize()
        for off in (Vector((0, 0, 0)), u * 1.1, u * -1.1, Vector((0, 0, 1.0)), Vector((0, 0, -1.0))):
            if bvh.ray_cast(a2 + off, n, l)[0] is not None:
                return False
        return True

    def over_pool(a, b):
        steps = max(2, int((b - a).length / 1.0))
        for i in range(steps + 1):
            p = a.lerp(b, i / steps)
            if p.x < -2.0 and abs(p.y - river_y(p.x)) < 10.0 and ford_weight(p.x) < 1.0:
                return True
        return False

    n = len(P)
    adj = [[] for _ in range(n)]
    over = []
    for i in range(n):
        for j in range(i + 1, n):
            if (P[i] - P[j]).length > 75.0:
                continue
            if clear(P[i], P[j]):
                adj[i].append(j)
                adj[j].append(i)
                if over_pool(P[i], P[j]):
                    over.append((pts[i], pts[j]))
    seen = {0}
    st = [0]
    while st:
        c = st.pop()
        for m in adj[c]:
            if m not in seen:
                seen.add(m)
                st.append(m)
    unreached = [(named[k], pts[k]) for k in range(n) if k not in seen]
    isolated = [(named[k], pts[k]) for k in range(n) if not adj[k]]

    # the two halves join only through the ford and the tunnels: count the links that cross the line, by where
    crossing = {"ford": 0, "tunnelA": 0, "tunnelB": 0, "other": 0}
    for i in range(n):
        for j in adj[i]:
            if j <= i:
                continue
            a, b = P[i], P[j]
            if (a.y - 6.0) * (b.y - 6.0) < 0 and (a.y < -8.0 or b.y < -8.0 or a.y > 20.0 or b.y > 20.0):
                t = (6.0 - a.y) / (b.y - a.y)
                x = a.x + (b.x - a.x) * t
                k = "ford" if FORD_X0 <= x <= FORD_X1 else "tunnelA" if TUN_A[0] <= x <= TUN_A[1] else "tunnelB" if TUN_B[0] <= x <= TUN_B[1] else "other"
                crossing[k] += 1
    res = {"points": n, "links": sum(len(a) for a in adj) // 2, "bad_ground": bad_ground, "not_free": bad_free, "unreached": unreached, "isolated": isolated,
           "links_over_pool": over, "crossings": crossing}
    return res


def main():
    build_ground()
    build_water()
    build_fences()
    build_canyon()
    build_mesa()
    build_tunnels()
    build_mine()
    build_town()
    build_north()
    build_falls()
    build_cols()
    markers()

    new = L.finish(OUT_BLEND)
    per, total = L.stats()
    INFO["new_palette_cells"] = new
    INFO["tris"] = total
    INFO["per_object"] = {k: v for k, v in per.items() if not k.startswith("BRK_")}
    INFO["brk"] = sum(1 for k in per if k.startswith("BRK_"))
    INFO["snapped"] = {k: v for k, v in _snap.items() if k != v}
    bad = []
    for o in bpy.data.objects:
        if o.type == "MESH" and any(p.area < 1e-7 for p in o.data.polygons):
            bad.append(o.name)
    INFO["degenerate"] = bad
    INFO["validate"] = validate()
    INFO["glyph_tris"] = {k: len(v[0]) for k, v in _glyph.items()}
    for ch in "SŞIİCÇGĞ":
        INFO["glyph_tris"]["char " + ch] = len(glyphs(ch)[0])
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in bpy.data.objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.export_scene.fbx(filepath=OUT_FBX, use_selection=True, object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                             use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='AUTO')
    with open(REPORT, "w", encoding="utf-8") as f:
        json.dump(INFO, f, indent=1)
    v = INFO["validate"]
    print("BUILD_INFO tris=%d new=%s degenerate=%d" % (total, new, len(bad)))
    print("VALIDATE points=%d links=%d bad_ground=%d not_free=%d unreached=%d isolated=%d over_pool=%d crossings=%s" % (
        v["points"], v["links"], len(v["bad_ground"]), len(v["not_free"]), len(v["unreached"]), len(v["isolated"]), len(v["links_over_pool"]), v["crossings"]))
    print("EXPORTED", OUT_FBX, os.path.getsize(OUT_FBX))


main()
