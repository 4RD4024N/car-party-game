# -*- coding: utf-8 -*-
# tron map "Neon Şehir" (parts for the code-built arena, TronMode.Map.NeonCity.cs): a rooftop plaza in a rainy city at night
# run: blender -b --factory-startup --python ArtSource/Maps/_build/TronCity.py
# out: Assets/_Game/Art/Resources/Party/TronCity<Part>.fbx, ArtSource/Maps/TronCity.blend, TronCity_report.json
# Blender (x, y, z) is Unity (x, z, height) once ArenaKit has turned the model. Floor and skyline have the arena's middle as
# origin, the deck's top is z = 0. An obstacle stands on z = 0 round its own middle, its long side along y.
# A "...Glow" part holds what shines (windows, signs, the kill line round an obstacle): the map draws it unlit.
# The map's shaders (Assets/_Game/Resources/Shaders/TronCity*.shader) are told what each face is, see Tagged and dress().
import bpy, math, os, sys, json, random
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402
A = F.A

OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "TronCity.blend")
OUT_REPORT = os.path.join(HERE, "TronCity_report.json")

# measures shared with TronMode.Map.NeonCity.cs
HALF = 90.0      # the deadly edge at the start
DECK = 104.0     # the deck's own half size
KILL = 0.8       # the kill line round an obstacle (KillPad)
# half footprint (x, y) and height of each obstacle
SIZE = {"Vent": (1.5, 1.5, 3.2), "Kiosk": (2.5, 4.5, 4.3), "Block": (5.0, 5.0, 9.0), "Unit": (2.0, 6.0, 3.0)}

ASPHALT = ["#1C1C1E", "#1C1C1E", "#1C1C1E", "#1C1C1E", "#18181A", "#18181A", "#1F1F24"]
SKIRT = "#232428"
LANE = "#4A4D55"
LANE_D = "#3A3D44"
ZEBRA = "#47494F"
BORDER = "#7D6A2C"
LAST = "#40335A"
RING = "#2A3A47"
PUDDLE = ["#14123A", "#16223A", "#14123A", "#24204F"]
KERB = "#2B2D33"
KERB_T = "#34363C"

STEEL = "#2C2E33"
STEEL_L = "#34363C"
STEEL_LL = "#3A3C41"
STEEL_D = "#232428"
SLOT = "#18181A"
PLINTH = "#2B2D33"
DEADLY = "#FF2BD6"
PAD_DARK = "#14123A"
AMBER = "#D9A441"
AMBER_D = "#C99A12"
TEAL = "#58A6B8"

BODY = ["#16223A", "#14123A", "#1F1F24", "#232428", "#1E2E52", "#24204F", "#2B2D33", "#16223A", "#14123A"]
ROOF = "#1F1F24"
FRAME = "#18181A"
VOID = "#050508"
WARM = ["#FFE27A", "#FFE9A8", "#F3E3A0", "#F6C9A8", "#FFE9A8"]
COOL = ["#9FF3FF", "#BFEAFA", "#A8D0FF", "#D2FCFF", "#BFF3FF"]
ODD = ["#FF73B3", "#B859FF", "#E0C2FF", "#59FF73"]
NEON = ["#FF2BD6", "#22E6FF", "#7A3CFF", "#F2268C", "#33F2FF", "#B859FF", "#2E7DFF", "#FF2BD6", "#22E6FF", "#FFD933", "#FF8A1F",
        "#59FF73", "#FF73B3"]
BEACON = "#E61A1A"
TAIL = "#D62828"
HEAD = "#FFE9A8"

GROUND = -140.0   # the streets under the roofs
LIGHTS_FROM = 11.0  # nothing shines lower: the band behind the edge stays dark

# what a shining face is, for TronCityGlow.shader
K_PLAIN, K_WINDOW, K_STRIP, K_SIGN, K_LINE, K_BEACON, K_TRAFFIC, K_KILL, K_PAD = range(9)
K_POOL = 9   # floor only: a puddle, for TronCityFloor.shader


class Tagged(A.MB):
    """A mesh whose faces carry a kind and two random numbers; dress() writes them where a shader can read them."""

    def __init__(self):
        super().__init__()
        self.kl = self.bm.faces.layers.int.new("kind")
        self.ra = self.bm.faces.layers.float.new("rnd_a")
        self.rb = self.bm.faces.layers.float.new("rnd_b")
        self.cl = self.bm.faces.layers.int["cellcode"]
        self.uvl = self.bm.loops.layers.uv["UVMap"]
        self.kind = K_PLAIN
        self.same = None            # set to share one pair of numbers between faces (a box that blinks as one)
        self.dice = random.Random(4711)
        self.middles = []           # (x, y) of the pools' middles

    def face(self, pts, color, hint=None, away=None):
        f = super().face(pts, color, hint, away)
        if f is not None:
            f[self.kl] = self.kind
            f[self.ra], f[self.rb] = self.same or (self.dice.random(), self.dice.random())
        return f


def dress(ob, mb):
    """UV1: a shining face's own 0..1 (u along it, v up a wall or outward on the ground); UV2: its size in metres;
    UV3: (kind + half a random number, another random number). No vertex colours: the plain glow material would tint by them.
    The floor has only UV1: (1 at a pool's middle to 0 at its rim, 1 on a pool's faces)."""
    me = ob.data
    kinds = [d.value for d in me.attributes["kind"].data]
    ra = [d.value for d in me.attributes["rnd_a"].data]
    rb = [d.value for d in me.attributes["rnd_b"].data]
    is_floor = any(k == K_POOL for k in kinds)
    me.uv_layers.new(name="Local", do_init=False)
    if not is_floor:
        me.uv_layers.new(name="Size", do_init=False)
        me.uv_layers.new(name="Kind", do_init=False)
    me.uv_layers.active = me.uv_layers["UVMap"]
    me.uv_layers["UVMap"].active_render = True
    local = me.uv_layers["Local"].data
    size = None if is_floor else me.uv_layers["Size"].data
    tag = None if is_floor else me.uv_layers["Kind"].data
    for p in me.polygons:
        co = [me.vertices[me.loops[li].vertex_index].co for li in p.loop_indices]
        if is_floor:
            pool = kinds[p.index] == K_POOL
            for li, c in zip(p.loop_indices, co):
                middle = pool and any(abs(c.x - x) + abs(c.y - y) < 1e-3 for (x, y) in mb.middles)
                local[li].uv = (1.0 if middle else 0.0, 1.0 if pool else 0.0)
            continue
        n = p.normal
        if abs(n.z) < 0.7:
            u, v = Vector((-n.y, n.x, 0.0)).normalized(), Vector((0.0, 0.0, 1.0))
        else:
            ex = max(c.x for c in co) - min(c.x for c in co)
            ey = max(c.y for c in co) - min(c.y for c in co)
            u, v = (Vector((1.0, 0.0, 0.0)), Vector((0.0, 1.0, 0.0))) if ex >= ey else (Vector((0.0, 1.0, 0.0)), Vector((1.0, 0.0, 0.0)))
            if p.center.dot(v) < 0.0:
                v = -v
        su, sv = [c.dot(u) for c in co], [c.dot(v) for c in co]
        w, h = max(su) - min(su), max(sv) - min(sv)
        for li, a, b in zip(p.loop_indices, su, sv):
            local[li].uv = ((a - min(su)) / w if w > 1e-6 else 0.5, (b - min(sv)) / h if h > 1e-6 else 0.5)
            size[li].uv = (w, h)
            tag[li].uv = (kinds[p.index] + 0.5 * min(rb[p.index], 0.998), ra[p.index])


def flat(mb, pts, col, z):
    mb.face([(p[0], p[1], z) for p in pts], col, hint=(0, 0, 1))


def rect(mb, x0, x1, y0, y1, col, z):
    flat(mb, [(x0, y0), (x1, y0), (x1, y1), (x0, y1)], col, z)


def dashes(mb, along_y, c, a, b, w, dash, gap, col, z, skip=None):
    """A dashed line at x = c running along y, or at y = c along x."""
    t = a
    while t < b - 1e-6:
        e = min(t + dash, b)
        if skip is None or not skip(t, e):
            if along_y:
                rect(mb, c - w / 2, c + w / 2, t, e, col, z)
            else:
                rect(mb, t, e, c - w / 2, c + w / 2, col, z)
        t += dash + gap


def square_line(mb, r, w, col, z):
    """The outline of a square of half size r, w wide, no overlap at the corners."""
    rect(mb, -r - w / 2, r + w / 2, r - w / 2, r + w / 2, col, z)
    rect(mb, -r - w / 2, r + w / 2, -r - w / 2, -r + w / 2, col, z)
    rect(mb, r - w / 2, r + w / 2, -r + w / 2, r - w / 2, col, z)
    rect(mb, -r - w / 2, -r + w / 2, -r + w / 2, r - w / 2, col, z)


# FLOOR 208 x 208: wet asphalt in big slabs, lane lines of a street grid, the last arena's outline, puddles; a kerb round the deck
def floor(mb):
    rnd = random.Random(7301)
    tile = 8.0
    n = int(DECK * 2 / tile)
    for i in range(n):
        for k in range(n):
            x0, y0 = -DECK + i * tile, -DECK + k * tile
            rect(mb, x0, x0 + tile, y0, y0 + tile, rnd.choice(ASPHALT), 0.0)
    for s in (-1, 1):
        mb.face([(s * DECK, -DECK, -1.6), (s * DECK, DECK, -1.6), (s * DECK, DECK, 0.0), (s * DECK, -DECK, 0.0)], SKIRT, hint=(s, 0, 0))
        mb.face([(-DECK, s * DECK, -1.6), (DECK, s * DECK, -1.6), (DECK, s * DECK, 0.0), (-DECK, s * DECK, 0.0)], SKIRT, hint=(0, s, 0))

    # puddles: fans, so the shader can let the water thin out towards the rim (it shows the signs in the wet by itself)
    z = 0.008
    mb.kind = K_POOL
    for k in range(46):
        cx, cy = rnd.uniform(-84.0, 84.0), rnd.uniform(-84.0, 84.0)
        r = rnd.uniform(1.4, 4.6)
        sx = rnd.uniform(0.6, 1.5)
        turn = rnd.uniform(0.0, math.pi)
        pts = []
        for i in range(9):
            a = 2 * math.pi * i / 9
            q = r * rnd.uniform(0.85, 1.1)
            px, py = q * sx * math.cos(a), q * math.sin(a)
            pts.append((cx + px * math.cos(turn) - py * math.sin(turn), cy + px * math.sin(turn) + py * math.cos(turn)))
        col = rnd.choice(PUDDLE)
        mb.middles.append((cx, cy))
        for i in range(9):
            flat(mb, [(cx, cy), pts[i], pts[(i + 1) % 9]], col, z)
    mb.kind = K_PLAIN

    # the street grid: a boulevard each way through the middle (open where they cross), a street at 30 and at 60
    z = 0.012
    for s in (-1, 1):
        for along in (True, False):
            dashes(mb, along, s * 9.0, -84.0, 84.0, 0.25, 4.0, 5.0, LANE, z, skip=lambda a, b: a < 13.0 and b > -13.0)
            dashes(mb, along, s * 30.0, -84.0, 84.0, 0.22, 4.0, 5.0, LANE_D, z)
            dashes(mb, along, s * 60.0, -84.0, 84.0, 0.22, 4.0, 5.0, LANE_D, z)
    # crossings on the four arms
    for s in (-1, 1):
        for i in range(12):
            c = -7.7 + i * 1.4
            a, b = min(s * 26.6, s * 29.4), max(s * 26.6, s * 29.4)
            rect(mb, c - 0.3, c + 0.3, a, b, ZEBRA, z)
            rect(mb, a, b, c - 0.3, c + 0.3, ZEBRA, z)
    # bays along the border
    for i in range(-24, 25):
        t = i * 3.2
        for s in (-1, 1):
            a, b = min(s * 80.0, s * 85.8), max(s * 80.0, s * 85.8)
            rect(mb, t - 0.1, t + 0.1, a, b, LANE_D, z)
            rect(mb, a, b, t - 0.1, t + 0.1, LANE_D, z)
    z = 0.016
    square_line(mb, 86.0, 0.4, BORDER, z)
    square_line(mb, 25.0, 0.28, LAST, z)   # where the edge stops closing in (TronMode.minHalf)
    seg = 72
    for i in range(seg):
        a0, a1 = 2 * math.pi * i / seg, 2 * math.pi * (i + 1) / seg
        flat(mb, [(11.8 * math.cos(a0), 11.8 * math.sin(a0)), (12.2 * math.cos(a0), 12.2 * math.sin(a0)),
                  (12.2 * math.cos(a1), 12.2 * math.sin(a1)), (11.8 * math.cos(a1), 11.8 * math.sin(a1))], RING, z)

    # kerb round the deck, behind the edge
    for s in (-1, 1):
        F.bs(mb, s * 100.0, s * DECK, -DECK, DECK, 0.0, 1.4, KERB, top=KERB_T, skip=("-z",))
        F.bs(mb, -100.0, 100.0, s * 100.0, s * DECK, 0.0, 1.4, KERB, top=KERB_T, skip=("-z",))


# what an obstacle shines with: the kill line on the ground round it, a band at its foot and one round the top
def kill_line(gl, hx, hy):
    o, i, z = KILL, KILL - 0.14, 0.03
    gl.kind = K_KILL
    rect(gl, -hx - o, hx + o, hy + i, hy + o, DEADLY, z)
    rect(gl, -hx - o, hx + o, -hy - o, -hy - i, DEADLY, z)
    rect(gl, hx + i, hx + o, -hy - i, hy + i, DEADLY, z)
    rect(gl, -hx - o, -hx - i, -hy - i, hy + i, DEADLY, z)
    # the deadly ground between the wall and the line: mitred, so each piece runs from the wall (v 0) out to the line (v 1)
    gl.kind = K_PAD
    z = 0.026
    for s in (-1, 1):
        flat(gl, [(-hx, s * hy), (hx, s * hy), (hx + i, s * (hy + i)), (-hx - i, s * (hy + i))], PAD_DARK, z)
        flat(gl, [(s * hx, -hy), (s * hx, hy), (s * (hx + i), hy + i), (s * (hx + i), -hy - i)], PAD_DARK, z)
    gl.kind = K_PLAIN


def band(gl, hx, hy, z0, z1, col, out=0.03):
    """A strip round a box of half size (hx, hy), standing a little proud of it."""
    x, y = hx + out, hy + out
    gl.kind = K_LINE
    gl.face([(x, -y, z0), (x, y, z0), (x, y, z1), (x, -y, z1)], col, hint=(1, 0, 0))
    gl.face([(-x, -y, z0), (-x, y, z0), (-x, y, z1), (-x, -y, z1)], col, hint=(-1, 0, 0))
    gl.face([(-x, y, z0), (x, y, z0), (x, y, z1), (-x, y, z1)], col, hint=(0, 1, 0))
    gl.face([(-x, -y, z0), (x, -y, z0), (x, -y, z1), (-x, -y, z1)], col, hint=(0, -1, 0))
    gl.kind = K_PLAIN


def slots(mb, hx, hy, z0, z1, n, col, margin=0.35, out=0.012):
    """n dark louvre slots on each side of a box."""
    step = (z1 - z0) / n
    for k in range(n):
        a, b = z0 + k * step + step * 0.25, z0 + (k + 1) * step - step * 0.25
        for s in (-1, 1):
            x, y = s * (hx + out), s * (hy + out)
            mb.face([(x, -hy + margin, a), (x, hy - margin, a), (x, hy - margin, b), (x, -hy + margin, b)], col, hint=(s, 0, 0))
            mb.face([(-hx + margin, y, a), (hx - margin, y, a), (hx - margin, y, b), (-hx + margin, y, b)], col, hint=(0, s, 0))


def fan(mb, x, y, z, r, h):
    F.cyl(mb, x, y, z, z + h, r, r, 12, STEEL_LL, top=SLOT, bottom=False)
    F.cyl(mb, x, y, z + h, z + h + 0.05, r * 0.28, r * 0.28, 8, STEEL_L, bottom=False)


# VENT 3 x 3 x 3.2: a roof ventilation block, louvres all round, a fan on top
def vent(mb, gl):
    hx, hy, h = SIZE["Vent"]
    F.b2(mb, -hx, hx, -hy, hy, 0.0, 2.6, STEEL, top=STEEL_D, skip=("-z",))
    slots(mb, hx, hy, 0.5, 2.3, 5, SLOT)
    F.b2(mb, -hx + 0.2, hx - 0.2, -hy + 0.2, hy - 0.2, 2.6, 2.78, STEEL_D, top=STEEL_L, skip=("-z",))
    fan(mb, 0.0, 0.0, 2.78, 1.0, h - 2.78 - 0.05)
    kill_line(gl, hx, hy)
    band(gl, hx, hy, 0.0, 0.2, DEADLY)
    band(gl, hx, hy, 2.42, 2.56, DEADLY)


# KIOSK 5 x 9 x 4.3: a shuttered street kiosk, lit panes down both long sides, a sign box of plain colours on the roof
def kiosk(mb, gl):
    hx, hy, h = SIZE["Kiosk"]
    F.b2(mb, -hx, hx, -hy, hy, 0.0, 0.3, PLINTH, skip=("-z",))
    bx, by = hx - 0.3, hy - 0.3
    F.b2(mb, -bx, bx, -by, by, 0.3, 3.0, STEEL_D, skip=("-z", "+z"))
    F.b2(mb, -hx, hx, -hy, hy, 3.0, 3.3, STEEL_L, top=PLINTH)
    gl.kind = K_WINDOW
    for s in (-1, 1):
        # shutter frame round the panes, a door on each end
        x = s * (bx + 0.012)
        mb.face([(x, -by + 0.5, 0.9), (x, by - 0.5, 0.9), (x, by - 0.5, 2.6), (x, -by + 0.5, 2.6)], SLOT, hint=(s, 0, 0))
        y = s * (by + 0.012)
        mb.face([(-0.7, y, 0.3), (0.7, y, 0.3), (0.7, y, 2.5), (-0.7, y, 2.5)], SLOT, hint=(0, s, 0))
        for k in range(3):
            y0 = -3.4 + k * 2.4
            xg = s * (bx + 0.03)
            gl.face([(xg, y0, 1.2), (xg, y0 + 2.0, 1.2), (xg, y0 + 2.0, 2.3), (xg, y0, 2.3)], AMBER if (k + (s > 0)) % 2 else AMBER_D,
                    hint=(s, 0, 0))
    F.b2(mb, -0.45, 0.45, -3.1, 3.1, 3.3, h, FRAME, skip=("-z",))
    blocks = [(-2.9, -1.1, "#22E6FF"), (-0.9, 0.9, "#7A3CFF"), (1.1, 2.9, "#F2268C")]
    gl.kind = K_SIGN
    for s in (-1, 1):
        x = s * 0.48
        for (y0, y1, col) in blocks:
            gl.face([(x, s * y0, 3.5), (x, s * y1, 3.5), (x, s * y1, h - 0.2), (x, s * y0, h - 0.2)], col, hint=(s, 0, 0))
    kill_line(gl, hx, hy)
    band(gl, hx, hy, 0.0, 0.2, DEADLY)
    band(gl, hx, hy, 3.08, 3.22, DEADLY)


# BLOCK 10 x 10 x 9: a two-storey service building, lit windows, plant and a sign frame on the roof
def block(mb, gl):
    hx, hy, h = SIZE["Block"]
    F.b2(mb, -hx, hx, -hy, hy, 0.0, 5.2, STEEL_D, top=PLINTH, skip=("-z",))
    ux, uy = hx - 0.7, hy - 0.7
    F.b2(mb, -ux, ux, -uy, uy, 5.2, 7.6, PLINTH, top=STEEL_D, skip=("-z",))
    F.b2(mb, -ux, ux, -uy, uy, 7.6, 7.9, STEEL_L, top=STEEL, skip=("-z",))
    F.b2(mb, -3.2, -0.8, -3.0, -0.6, 7.9, 8.7, STEEL, top=STEEL_D, skip=("-z",))
    fan(mb, -2.0, -1.8, 8.7, 0.9, 0.25)
    F.b2(mb, 0.9, 3.3, 1.0, 3.2, 7.9, 8.5, STEEL_L, top=STEEL, skip=("-z",))
    F.b2(mb, 2.0, 2.3, -3.2, -2.9, 7.9, h, STEEL_LL, skip=("-z",))
    gl.kind = K_WINDOW
    for s in (-1, 1):
        for k in range(3):
            c = -3.0 + k * 3.0
            col = AMBER if (k + (s > 0)) % 3 else AMBER_D
            x = s * (hx + 0.03)
            gl.face([(x, c - 1.0, 1.3), (x, c + 1.0, 1.3), (x, c + 1.0, 2.7), (x, c - 1.0, 2.7)], col, hint=(s, 0, 0))
            y = s * (hy + 0.03)
            if k != 1:
                gl.face([(c - 1.0, y, 1.3), (c + 1.0, y, 1.3), (c + 1.0, y, 2.7), (c - 1.0, y, 2.7)], col, hint=(0, s, 0))
        # doorway
        y = s * (hy + 0.012)
        mb.face([(-0.9, y, 0.0), (0.9, y, 0.0), (0.9, y, 2.6), (-0.9, y, 2.6)], SLOT, hint=(0, s, 0))
        # upper floor: one long cool pane a side
        x = s * (ux + 0.03)
        gl.face([(x, -uy + 0.8, 5.9), (x, uy - 0.8, 5.9), (x, uy - 0.8, 6.9), (x, -uy + 0.8, 6.9)], TEAL, hint=(s, 0, 0))
        y = s * (uy + 0.03)
        gl.face([(-ux + 0.8, y, 5.9), (ux - 0.8, y, 5.9), (ux - 0.8, y, 6.9), (-ux + 0.8, y, 6.9)], TEAL, hint=(0, s, 0))
    kill_line(gl, hx, hy)
    band(gl, hx, hy, 0.0, 0.2, DEADLY)
    band(gl, hx, hy, 4.95, 5.12, DEADLY)


# UNIT 4 x 12 x 3: a long cooling unit, four fans on top, a duct along one side
def unit(mb, gl):
    hx, hy, h = SIZE["Unit"]
    F.b2(mb, -hx, hx, -hy, hy, 0.0, 2.4, STEEL, top=STEEL_D, skip=("-z",))
    slots(mb, hx, hy, 0.45, 2.1, 4, SLOT)
    for k in range(4):
        fan(mb, 0.35, -4.5 + k * 3.0, 2.4, 1.2, 0.35)
    F.b2(mb, -hx + 0.1, -hx + 0.75, -hy + 0.3, hy - 0.3, 2.4, h, STEEL_L, top=STEEL_LL, skip=("-z",))
    kill_line(gl, hx, hy)
    band(gl, hx, hy, 0.0, 0.2, DEADLY)
    band(gl, hx, hy, 2.22, 2.36, DEADLY)


# a tower's side seen from outside: o is its left foot corner, u runs along it, n points out of it
class Face:
    def __init__(self, o, u, n, length):
        self.o, self.u, self.n, self.length = o, u, n, length

    def pt(self, s, z, off):
        return (self.o[0] + self.u[0] * s + self.n[0] * off, self.o[1] + self.u[1] * s + self.n[1] * off, z)

    def quad(self, mb, s0, s1, z0, z1, col, off=0.15):
        mb.face([self.pt(s0, z0, off), self.pt(s1, z0, off), self.pt(s1, z1, off), self.pt(s0, z1, off)], col,
                hint=(self.n[0], self.n[1], 0))

    def middle(self):
        return (self.o[0] + self.u[0] * self.length / 2, self.o[1] + self.u[1] * self.length / 2)

    def seen(self):
        """Some part of the deck is in front of it."""
        m = self.middle()
        return any(self.n[0] * (px - m[0]) + self.n[1] * (py - m[1]) > 1.0 for px in (-96.0, 96.0) for py in (-96.0, 96.0))

    def facing(self):
        m = self.middle()
        d = math.hypot(m[0], m[1])
        return -(self.n[0] * m[0] + self.n[1] * m[1]) / d if d > 1e-6 else 0.0


def faces_of(cx, cy, w, d):
    x0, x1, y0, y1 = cx - w / 2, cx + w / 2, cy - d / 2, cy + d / 2
    return [Face((x1, y0), (0, 1), (1, 0), d), Face((x0, y1), (0, -1), (-1, 0), d),
            Face((x1, y1), (-1, 0), (0, 1), w), Face((x0, y0), (1, 0), (0, -1), w)]


def clear_of(s0, s1, z0, z1, taken):
    return all(s1 <= a or s0 >= b or z1 <= c or z0 >= d for (a, b, c, d) in taken)


def windows(gl, f, rnd, z0, z1, share, cols, taken):
    """Lit windows on a grid; a run of neighbours is one wide pane."""
    gl.kind = K_WINDOW
    pitch_s, pitch_z = 3.6, 4.5
    n = int((f.length - 3.0) / pitch_s)
    if n < 1:
        return
    start = (f.length - n * pitch_s) / 2
    z = z0
    while z + 2.2 < z1:
        i = 0
        while i < n:
            if rnd.random() < share:
                run = 1 + (rnd.random() < 0.35) + (rnd.random() < 0.12)
                run = min(run, n - i)
                s0, s1 = start + i * pitch_s + 0.7, start + (i + run) * pitch_s - 0.7
                if clear_of(s0, s1, z, z + 2.0, taken):
                    col = rnd.choice(ODD) if rnd.random() < 0.05 else rnd.choice(cols)
                    f.quad(gl, s0, s1, z, z + 2.0, col)
                i += run
            else:
                i += 1
        z += pitch_z


def strips(gl, f, rnd, z0, z1, share, cols, taken):
    """Floors lit end to end in pieces."""
    gl.kind = K_STRIP
    z = z0
    while z + 1.4 < z1:
        if rnd.random() < share:
            s = 1.5
            while s < f.length - 3.0:
                e = min(f.length - 1.5, s + rnd.uniform(5.0, 18.0))
                if rnd.random() < 0.6 and clear_of(s, e, z, z + 1.3, taken):
                    f.quad(gl, s, e, z, z + 1.3, rnd.choice(cols))
                s = e + rnd.uniform(1.0, 6.0)
        z += 6.5


def lines(gl, f, rnd, z0, z1, col, taken):
    """Neon up the corners, sometimes one up the middle."""
    gl.kind = K_LINE
    marks = [1.2, f.length - 1.2] + ([f.length / 2] if rnd.random() < 0.4 and f.length > 20 else [])
    for s in marks:
        if clear_of(s - 0.35, s + 0.35, z0, z1, taken):
            f.quad(gl, s - 0.35, s + 0.35, z0, z1, col)
            taken.append((s - 0.6, s + 0.6, z0, z1))


def sign(mb, gl, f, rnd, z0, z1, taken, big):
    """A panel of plain colour blocks in a dark frame, proud of the wall."""
    gl.kind = K_SIGN
    tall = rnd.random() < 0.6
    if tall:
        w = rnd.uniform(6.0, 11.0) * (1.5 if big else 1.0)
        h = rnd.uniform(14.0, 30.0) * (1.6 if big else 1.0)
    else:
        w = rnd.uniform(14.0, 24.0) * (1.4 if big else 1.0)
        h = rnd.uniform(6.0, 10.0) * (1.6 if big else 1.0)
    w = min(w, f.length - 5.0)
    h = min(h, z1 - z0 - 6.0)
    if w < 4.0 or h < 4.0:
        return
    s0 = rnd.uniform(2.5, f.length - 2.5 - w)
    a = rnd.uniform(z0 + 2.0, z1 - h - 3.0)
    if not clear_of(s0 - 1.5, s0 + w + 1.5, a - 1.5, a + h + 1.5, taken):
        return
    taken.append((s0 - 1.5, s0 + w + 1.5, a - 1.5, a + h + 1.5))
    sa, sb, za, zb = s0 - 0.6, s0 + w + 0.6, a - 0.6, a + h + 0.6
    f.quad(mb, sa, sb, za, zb, FRAME, off=0.7)
    for (z, up) in ((za, -1), (zb, 1)):
        mb.face([f.pt(sa, z, 0.0), f.pt(sb, z, 0.0), f.pt(sb, z, 0.7), f.pt(sa, z, 0.7)], FRAME, hint=(0, 0, up))
    for (e, out) in ((sa, -1), (sb, 1)):
        mb.face([f.pt(e, za, 0.0), f.pt(e, za, 0.7), f.pt(e, zb, 0.7), f.pt(e, zb, 0.0)], FRAME, hint=(f.u[0] * out, f.u[1] * out, 0))
    parts = rnd.choice([1, 1, 2, 2, 3])
    cols = rnd.sample(NEON, parts)
    gap = 0.5
    if tall:
        step = (h - gap * (parts - 1)) / parts
        for k in range(parts):
            f.quad(gl, s0, s0 + w, a + k * (step + gap), a + k * (step + gap) + step, cols[k], off=0.85)
    else:
        step = (w - gap * (parts - 1)) / parts
        for k in range(parts):
            f.quad(gl, s0 + k * (step + gap), s0 + k * (step + gap) + step, a, a + h, cols[k], off=0.85)


def blade(mb, gl, f, rnd, z0, z1, taken, big):
    """A sign standing out from the wall, lit on both sides."""
    gl.kind = K_SIGN
    h = min(rnd.uniform(14.0, 30.0) * (1.5 if big else 1.0), z1 - z0 - 4.0)
    if h < 6.0:
        return
    out = 4.5 if big else 3.2
    s = rnd.choice([2.0, f.length - 2.0])
    a = rnd.uniform(z0, z1 - h - 2.0)
    t = 0.45
    if not clear_of(s - 1.2, s + 1.2, a - 0.5, a + h + 0.5, taken):
        return
    taken.append((s - 1.2, s + 1.2, a - 0.5, a + h + 0.5))
    p = lambda ds, off, z: f.pt(s + ds, z, off)
    for ds in (-t, t):
        mb.face([p(ds, 0.0, a), p(ds, out, a), p(ds, out, a + h), p(ds, 0.0, a + h)], FRAME,
                hint=(f.u[0] * ds, f.u[1] * ds, 0))
    mb.face([p(-t, out, a), p(t, out, a), p(t, out, a + h), p(-t, out, a + h)], FRAME, hint=(f.n[0], f.n[1], 0))
    mb.face([p(-t, 0.0, a + h), p(t, 0.0, a + h), p(t, out, a + h), p(-t, out, a + h)], FRAME, hint=(0, 0, 1))
    mb.face([p(-t, 0.0, a), p(t, 0.0, a), p(t, out, a), p(-t, out, a)], FRAME, hint=(0, 0, -1))
    parts = rnd.choice([1, 2, 3])
    cols = rnd.sample(NEON, parts)
    step = (h - 1.0 - 0.5 * (parts - 1)) / parts
    for k in range(parts):
        za = a + 0.5 + k * (step + 0.5)
        for ds in (-t - 0.12, t + 0.12):
            gl.face([p(ds, 0.5, za), p(ds, out - 0.4, za), p(ds, out - 0.4, za + step), p(ds, 0.5, za + step)], cols[k],
                    hint=(f.u[0] * ds, f.u[1] * ds, 0))


def beacon(gl, x, y, r, z0, z1):
    """A red lamp on a mast: its faces blink as one."""
    gl.kind = K_BEACON
    gl.same = (gl.dice.random(), gl.dice.random())
    F.b2(gl, x - r, x + r, y - r, y + r, z0, z1, BEACON)
    gl.same = None
    gl.kind = K_PLAIN


def tower(mb, gl, rnd, cx, cy, w, d, top, ring):
    body = rnd.choice(BODY)
    F.b2(mb, cx - w / 2, cx + w / 2, cy - d / 2, cy + d / 2, GROUND, top, body, top=ROOF, skip=("-z",))
    crown = top
    if rnd.random() < 0.7:
        k = rnd.uniform(0.5, 0.75)
        crown = top + rnd.uniform(6.0, 22.0) * (1.0 if ring == 1 else 1.6)
        F.b2(mb, cx - w * k / 2, cx + w * k / 2, cy - d * k / 2, cy + d * k / 2, top, crown, body, top=ROOF, skip=("-z",))
    if rnd.random() < 0.6:
        mast = crown + rnd.uniform(10.0, 28.0)
        ax, ay = cx + rnd.uniform(-0.15, 0.15) * w, cy + rnd.uniform(-0.15, 0.15) * d
        F.b2(mb, ax - 0.5, ax + 0.5, ay - 0.5, ay + 0.5, crown, mast, FRAME, skip=("-z",))
        beacon(gl, ax, ay, 0.9, mast, mast + 1.8)

    style = rnd.choice(["grid", "grid", "strips", "lines"] if ring < 3 else ["strips", "lines", "lines"])
    cols = rnd.choice([WARM, WARM, COOL, COOL, WARM + COOL])
    neon = rnd.choice(NEON)
    edge = rnd.random() < (0.35 if ring < 3 else 0.5)
    share = rnd.uniform(0.14, 0.27) if ring == 1 else rnd.uniform(0.12, 0.22)
    z0 = LIGHTS_FROM if ring == 1 else 24.0 if ring == 2 else 60.0
    seen = sorted([f for f in faces_of(cx, cy, w, d) if f.seen()], key=lambda f: -f.facing())
    for i, f in enumerate(seen):
        taken = []
        if ring < 3 and i == 0:
            if rnd.random() < (0.75 if ring == 1 else 0.6):
                sign(mb, gl, f, rnd, z0 + 3.0, top - 2.0, taken, ring == 2)
            if rnd.random() < 0.3:
                sign(mb, gl, f, rnd, z0 + 3.0, top - 2.0, taken, ring == 2)
        if ring < 3 and rnd.random() < 0.28:
            blade(mb, gl, f, rnd, z0 + 4.0, top - 2.0, taken, ring == 2)
        if style == "grid":
            windows(gl, f, rnd, z0, top - 2.5, share, cols, taken)
        elif style == "strips":
            strips(gl, f, rnd, z0, top - 2.5, 0.5 if ring < 3 else 0.3, cols, taken)
        else:
            lines(gl, f, rnd, z0, top - 1.0, neon, taken)
            windows(gl, f, rnd, z0, top - 2.5, share * 0.4, cols, taken)
        if edge:
            gl.kind = K_LINE
            f.quad(gl, 0.0, f.length, top - 1.1, top - 0.2, neon)


def row(mb, gl, rnd, ring, near, reach, widths, depths, tops, gaps):
    """Towers along the four sides at this distance, then the four corners."""
    far = 0.0
    for side in range(4):
        t = -reach + rnd.uniform(0.0, 6.0)
        while True:
            w = rnd.uniform(*widths)
            if t + w > reach:
                break
            d = rnd.uniform(*depths)
            r0 = near + rnd.uniform(0.0, 12.0)
            c, r = t + w / 2, r0 + d / 2
            far = max(far, r0 + d)
            top = rnd.uniform(*tops)
            if side == 0:
                tower(mb, gl, rnd, c, r, w, d, top, ring)
            elif side == 1:
                tower(mb, gl, rnd, r, -c, d, w, top, ring)
            elif side == 2:
                tower(mb, gl, rnd, -c, -r, w, d, top, ring)
            else:
                tower(mb, gl, rnd, -r, c, d, w, top, ring)
            t += w + rnd.uniform(*gaps)
    size = (far - near) * 0.9
    for sx in (-1, 1):
        for sy in (-1, 1):
            c = near + 4.0 + size / 2
            tower(mb, gl, rnd, sx * c, sy * c, size, size, rnd.uniform(tops[0] * 1.2, tops[1] * 1.15), ring)
    return far


def traffic(gl, rnd, r):
    """Streams of head and tail lights down in a street that runs round at this distance."""
    z = GROUND + 0.6
    gl.kind = K_TRAFFIC
    for side in range(4):
        for (off, col) in ((-1.8, HEAD), (1.8, TAIL)):
            t = -r
            while t < r:
                e = min(r, t + rnd.uniform(5.0, 22.0))
                pts = [(t, r + off - 0.6), (e, r + off - 0.6), (e, r + off + 0.6), (t, r + off + 0.6)]
                if side == 1:
                    pts = [(p[1], -p[0]) for p in pts]
                elif side == 2:
                    pts = [(-p[0], -p[1]) for p in pts]
                elif side == 3:
                    pts = [(-p[1], p[0]) for p in pts]
                flat(gl, pts, col, z)
                t = e + rnd.uniform(6.0, 30.0)


# SKYLINE: the tower the deck stands on, three rows of towers round it, the streets far below
def skyline(mb, gl):
    rnd = random.Random(90210)
    F.b2(mb, -100.0, 100.0, -100.0, 100.0, GROUND, -1.7, "#1F1F24", skip=("-z", "+z"))
    flat(mb, [(-620.0, -620.0), (620.0, -620.0), (620.0, 620.0), (-620.0, 620.0)], VOID, GROUND)
    far1 = row(mb, gl, rnd, 1, 118.0, 114.0, (22.0, 38.0), (24.0, 38.0), (34.0, 105.0), (5.0, 10.0))
    far2 = row(mb, gl, rnd, 2, far1 + 10.0, far1 + 6.0, (36.0, 58.0), (38.0, 56.0), (120.0, 245.0), (8.0, 16.0))
    row(mb, gl, rnd, 3, far2 + 40.0, far2 + 36.0, (60.0, 90.0), (50.0, 70.0), (190.0, 340.0), (22.0, 44.0))
    traffic(gl, rnd, 110.0)
    traffic(gl, rnd, far1 + 5.0)
    # masts with a beacon at the deck's corners, behind the edge
    for sx in (-1, 1):
        for sy in (-1, 1):
            x, y = sx * 97.5, sy * 97.5
            F.b2(mb, x - 0.3, x + 0.3, y - 0.3, y + 0.3, 0.0, 15.0, FRAME, skip=("-z",))
            beacon(gl, x, y, 0.5, 15.0, 16.0)
    return {"row1_far": round(far1, 1), "row2_far": round(far2, 1)}


def single(fn):
    def make():
        mb = Tagged()
        fn(mb)
        return [mb], None
    return make


def pair(fn):
    def make():
        mb, gl = A.MB(), Tagged()
        note = fn(mb, gl)
        return [mb, gl], note
    return make


PARTS = [
    (["TronCityFloor"], single(floor)),
    (["TronCitySkyline", "TronCitySkylineGlow"], pair(skyline)),
    (["TronCityVent", "TronCityVentGlow"], pair(vent)),
    (["TronCityKiosk", "TronCityKioskGlow"], pair(kiosk)),
    (["TronCityBlock", "TronCityBlockGlow"], pair(block)),
    (["TronCityUnit", "TronCityUnitGlow"], pair(unit)),
]
TRI_MAX = {"TronCityFloor": 4500, "TronCitySkyline": 3500, "TronCitySkylineGlow": 26000}


def main():
    A.new_scene()
    objs = []
    notes = {}
    for keys, make in PARTS:
        mbs, note = make()
        if note:
            notes[keys[0]] = note
        for key, mb in zip(keys, mbs):
            ob = mb.build(key)
            if isinstance(mb, Tagged):
                dress(ob, mb)
            me = ob.data
            lo = [min(v.co[i] for v in me.vertices) for i in range(3)]
            hi = [max(v.co[i] for v in me.vertices) for i in range(3)]
            objs.append((key, ob, lo, hi, None))
    x = 0.0
    for key, ob, lo, hi, _ in objs:
        if "Skyline" in key or key == "TronCityFloor":
            continue   # these share the arena's origin
        ob.location = (700.0 + x - lo[0], 0, 0)
        x += hi[0] - lo[0] + 6
    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    new_cells = A.finish(OUT_BLEND)
    F.export_all(objs)
    rep = []
    for key, ob, lo, hi, _ in objs:
        tris, uv_ok = F.check_mesh(ob)
        rep.append({"key": key, "min": [round(v, 3) for v in lo], "max": [round(v, 3) for v in hi],
                    "tris": tris, "tris_ok": tris <= TRI_MAX.get(key, 600), "uv_in_cells": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as fh:
        json.dump({"parts": rep, "half": HALF, "deck": DECK, "kill_line": KILL,
                   "obstacle_half_x_y_height": {k: list(v) for k, v in SIZE.items()}, "skyline": notes.get("TronCitySkyline"),
                   "palette_cells_added": {k: list(v) for k, v in (new_cells or {}).items()}}, fh, indent=1)
    for r in rep:
        print("CITY_PART", r["key"], r["min"], r["max"], r["tris"], r["tris_ok"], r["uv_in_cells"])


if __name__ == "__main__":
    main()
