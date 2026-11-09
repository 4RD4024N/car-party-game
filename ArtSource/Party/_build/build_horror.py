# GECE AVI (horror mode) map pieces -> ArtSource/Party/Horror.blend + Assets/_Game/Art/Resources/Party/<Key>.fbx
# Run (from Blender's Python):  exec(open(r"...\build_horror.py", encoding="utf-8").read())
# or:  blender --background --python build_horror.py
# HORROR_ONLY=HauntCrate,HauntLamp  -> rebuild/export only those keys (swapped into the existing Horror.blend)
import sys, os, math, random, json, importlib
import bpy
from mathutils import Vector

BASE = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game"
HERE = BASE + r"\ArtSource\Party\_build"
for p in (BASE + r"\ArtSource\Arenas\_build", HERE):
    if p not in sys.path:
        sys.path.insert(0, p)
import arena_lib as L
import horror_geo as G
importlib.reload(G)
from arena_lib import MB
from horror_geo import (Xf, Jit, pivot_rot, euler_m, hexa, obox, beam, prof_prism, ring_pts, cyl, frame_loft, sheet)

OUT_FBX = BASE + r"\Assets\_Game\Art\Resources\Party"
BLEND = BASE + r"\ArtSource\Party\Horror.blend"

# ---- palette (dark, desaturated, nothing below #18 per channel)
MUD, MUD_D, MUD_L = '2b2620', '221e19', '3a332a'
STONE, STONE_D, STONE_L = '55584f', '3d403a', '6c6e63'
MOSS, MOSS_D, MOLD = '3f4d33', '2f3a27', '4d5c2b'
WOOD, WOOD_D, WOOD_L = '4d3b2c', '382b20', '5e4a38'
RUST, RUST_D, RUST_L = '8a4a22', '5e3419', 'a65c2a'
BLOOD, BLOOD_L = '5a1618', '7a2024'
CHAR, CHAR_D, ASH = '2d2b29', '1f1d1c', '45423d'
PLASTER, PLASTER_D = '6f6a5c', '575246'
BONE, STRAW, STRAW_D = '8d8770', 'a38d3e', '7d6a2c'
CANDLE, IRON, IRON_L = 'b5a784', '3c3c44', '55555e'
CLOTH, BELL, LIGHT = '6b5f48', '8a6a2e', 'c8d88a'
DARK, DARK2 = '1c1c1e', '18181a'


def sx_box(mb, sx, t0, t1, y0, y1, z0, z1, color, skip_inner=False):
    a, b = sorted((sx * t0, sx * t1))
    if skip_inner:
        box_s(mb, a, b, y0, y1, z0, z1, color, skip=('-x' if sx > 0 else '+x',))
    else:
        mb.box(a, b, y0, y1, z0, z1, color)


def box_s(mb, x0, x1, y0, y1, z0, z1, color, skip=()):
    """Axis box without the faces listed in skip ('+x', '-y', ...): those sit flush against other geometry and
    would z-fight with it."""
    c = ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)
    F = {'+z': [(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)],
         '-z': [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)],
         '+x': [(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)],
         '-x': [(x0, y0, z0), (x0, y1, z0), (x0, y1, z1), (x0, y0, z1)],
         '+y': [(x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)],
         '-y': [(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)]}
    for k, pts in F.items():
        if k not in skip:
            mb.face(pts, color, away=c)


def crack_poly(y, z0, z1, w, seed, segs=5, amp=0.25):
    r = random.Random(seed)
    left, right = [], []
    for k in range(segs + 1):
        z = z0 + (z1 - z0) * k / segs
        o = (r.random() - 0.5) * 2 * amp
        left.append((y + o, z))
        right.append((y + o + w, z))
    return left + right[::-1]


# =========================================================== ground / border
def f_floor(mb):
    W = 102.0
    mb.box(-W, W, -W, W, -0.5, 0.48, MUD)
    rnd = random.Random(7)
    for (cx, cy, r) in ((-60, 40, 9), (35, -55, 12), (70, 60, 8), (-20, -80, 10), (10, 15, 7)):
        poly = []
        for i in range(6):
            a = 2 * math.pi * i / 6 + rnd.random() * 0.4
            rr = r * (0.65 + 0.5 * rnd.random())
            poly.append((cx + math.cos(a) * rr, cy + math.sin(a) * rr))
        prof_prism(mb, poly, 'z', 0.48, 0.5, MUD_D, caps=(False, True))
    for dy in (0.0, 1.9):
        P = [(-85, -34 + dy), (-45, -26 + dy), (-5, -34 + dy), (38, -20 + dy), (85, -28 + dy)]
        left = L.offset_path(P, 0.3)
        right = L.offset_path(P, -0.3)
        prof_prism(mb, left + right[::-1], 'z', 0.48, 0.5, MUD_D, caps=(False, True))


def f_wall(mb):
    mb.box(-0.6, 0.6, -5, 5, 0, 0.7, STONE)
    prof = [(0.45, 0.7), (0.45, 4.1), (0.38, 4.5), (0.2, 4.3), (0.05, 5.0), (-0.12, 4.4), (-0.3, 4.7),
            (-0.45, 4.2), (-0.45, 0.7)]
    prof_prism(mb, prof, 'y', -5, 5, STONE_D, cap_color=STONE_D)
    # bands sit flush on the profile face without their hidden inner face (their end caps used to z-fight
    # with the wall's end caps)
    box_s(mb, 0.45, 0.5, -5, 5, 1.3, 1.9, MOSS, skip=('-x',))
    box_s(mb, -0.5, -0.45, -5, 5, 2.3, 3.0, MOSS_D, skip=('+x',))
    box_s(mb, 0.45, 0.49, -4.4, 0.6, 2.6, 3.7, STONE_L, skip=('-x',))
    box_s(mb, -0.49, -0.45, -0.8, 4.3, 3.4, 4.1, STONE, skip=('+x',))
    # hanging barbed wire (single drooping strand, no repeating pattern)
    pts = [(-4.95, 4.35), (-2.6, 4.0), (0.2, 3.55), (2.4, 3.9), (4.95, 3.1)]
    for q, (a, b) in enumerate(zip(pts[:-1], pts[1:])):
        wu = 0.04 if q % 2 == 0 else 0.034   # alternate width: side faces of neighbours not coplanar at joints
        beam(mb, (0.5, a[0], a[1]), (0.5, b[0], b[1]), (wu, 0.04), (wu, 0.04), IRON_L)
    for (y, z) in ((-1.2, 3.75), (1.4, 3.7)):
        beam(mb, (0.5, y, z), (0.58, y, z + 0.12), 0.04, 0.0, IRON_L)
        beam(mb, (0.5, y, z), (0.58, y, z - 0.12), 0.04, 0.0, IRON_L)


# =========================================================== chapel
def f_chapel_wall(mb):
    mb.box(-0.5, 0.5, -5, 5, 0, 1.0, STONE_D)
    mb.box(-0.4, 0.4, -5, 5, 1.0, 8.0, PLASTER)
    for sx in (1, -1):
        # flush on the plaster without the inner face (end caps used to overlap the wall's end caps)
        sx_box(mb, sx, 0.4, 0.45, -5, 5, 2.4, 2.7, STONE, skip_inner=True)
        sx_box(mb, sx, 0.4, 0.44, -5, 5, 4.7, 4.95, PLASTER_D, skip_inner=True)
        sx_box(mb, sx, 0.4, 0.47, -5, 5, 7.35, 7.7, STONE, skip_inner=True)
    patches_p = [[(-4.3, 1.15), (-1.8, 1.1), (-1.2, 2.2), (-2.9, 2.3), (-3.6, 2.0), (-4.4, 2.2)],
                 [(0.5, 3.0), (3.2, 2.9), (3.9, 4.2), (2.2, 4.5), (1.0, 4.0)],
                 [(-3.0, 5.2), (-0.2, 5.1), (0.4, 6.6), (-1.6, 7.0), (-3.3, 6.3)]]
    patches_n = [[(1.0, 1.2), (4.4, 1.1), (4.5, 2.2), (2.5, 2.1), (1.3, 2.2)],
                 [(-4.5, 3.0), (-2.0, 3.3), (-1.4, 4.4), (-3.3, 4.5), (-4.6, 4.0)],
                 [(0.2, 5.2), (2.8, 5.3), (3.2, 7.0), (1.2, 6.6)]]
    for sx, pl in ((1, patches_p), (-1, patches_n)):
        for poly in pl:
            a0, a1 = (0.4, 0.425) if sx > 0 else (-0.425, -0.4)
            prof_prism(mb, poly, 'x', a0, a1, STONE_D, caps=(sx < 0, sx > 0))
    for sx, items in ((1, ((-4.9 + 0.2, 0.7, 4.9, 0.1, 1), (-0.8, 2.8, 7.2, 0.12, 2), (3.6, 1.0, 3.3, 0.1, 3))),
                      (-1, ((-3.2, 0.9, 5.0, 0.1, 4), (2.2, 3.0, 7.0, 0.12, 5), (4.0, 0.9, 2.2, 0.1, 6)))):
        for (y, z0, z1, w, sd) in items:
            a0, a1 = (0.4, 0.42) if sx > 0 else (-0.42, -0.4)
            prof_prism(mb, crack_poly(y, z0, z1, w, sd), 'x', a0, a1, DARK, caps=(sx < 0, sx > 0))


def f_chapel_roof(mb):
    xs = [-12 + 3 * i for i in range(9)]
    ys = [-16 + 4 * j for j in range(9)]

    def h(x, y):
        k = 1 - abs(x) / 12.0
        z = 0.25 + 2.75 * k
        z -= 0.55 * math.sin(math.pi * (y + 16) / 32.0) * k
        z -= 0.12 * math.sin(y * 0.7 + x * 0.4)
        if x > 5 and y > 8:
            z -= 0.9 * min(1.0, (x - 5) / 4.0) * min(1.0, (y - 8) / 4.0)
        return max(z, 0.25)
    holes = {(1, 2), (2, 5), (6, 3), (5, 6), (7, 1), (0, 6), (3, 3)}
    ROOF = ['3d3a37', '4a4540', '35402f', '2f2c2a']
    T = 0.22
    sheet(mb, xs, ys, h, T, holes, ctop=lambda i, j: ROOF[(i * 3 + j * 5) % 4], cbot=WOOD_D, cwall=WOOD)
    for j in (0, 2, 4, 6, 8):
        for sx in (-1, 1):
            xl = [12, 9, 6, 3, 0]
            if sx == 1 and j == 4:
                xl = [12, 9, 6]
            # a flat rafter stops 1 cm inside the roof edge (its end cap lay on the sheet's edge wall); the
            # horizontal width alternates per segment (and across the ridge) so the side faces of neighbouring
            # segments are not coplanar at the joints
            pts = [(sx * x, ys[j], max(h(sx * x, ys[j]) - T - 0.1, 0.1)) for x in xl]
            if pts[0][2] == pts[1][2]:
                pts[0] = (sx * 11.99, pts[0][1], pts[0][2])
            for q, (a, b) in enumerate(zip(pts[:-1], pts[1:])):
                w = 0.22 if (q + (sx < 0)) % 2 == 0 else 0.214
                beam(mb, a, b, (w, 0.22), (w, 0.22), WOOD_L)
    rp = [(0, ys[j], h(0, ys[j]) - T - 0.15) for j in range(0, 9, 2)]
    for q, (a, b) in enumerate(zip(rp[:-1], rp[1:])):
        w = 0.3 if q % 2 == 0 else 0.294
        beam(mb, a, b, (w, 0.3), (w, 0.3), WOOD_L)
    for y, x0, x1 in ((-8, -8, 8), (8, -8, 8), (0, -8, 1.5)):
        obox(mb, ((x0 + x1) / 2, y, 0.3), (x1 - x0, 0.25, 0.25), WOOD)


def f_steeple(mb):
    def sq(z, w, sx=0.0):
        hh = w / 2.0
        return [(-hh + sx, -hh, z), (hh + sx, -hh, z), (hh + sx, hh, z), (-hh + sx, hh, z)]

    def wd(z):
        return 5.2 - 0.8 * (z - 1.2) / 9.8

    def shx(z):
        return 0.2 * (z - 1.2) / 9.8
    obox(mb, (0, 0, 0.6), (6, 6, 1.2), STONE_D)
    hexa(mb, sq(1.2, 5.2, 0.0), sq(11.0, 4.4, 0.2), STONE, bottom=False)
    for z in (4.35, 8.0):
        w = wd(z) + 0.35
        obox(mb, (shx(z), 0, z), (w, w, 0.3), STONE_L)
    for z in (6.2, 9.4):
        w = wd(z)
        s = shx(z)
        for sg in (1, -1):
            obox(mb, (s, sg * (w / 2 + 0.03), z), (0.5, 0.1, 1.4), DARK2)
            obox(mb, (s + sg * (w / 2 + 0.03), 0, z), (0.1, 0.5, 1.4), DARK2)
    obox(mb, (0.2, 0, 11.3), (4.9, 4.9, 0.6), STONE_D)
    for (px, py, top) in ((2.0, 2.0, 14.9), (-2.0, 2.0, 14.9), (2.0, -2.0, 14.9), (-2.0, -2.0, 13.7)):
        obox(mb, (0.2 + px, py, (11.6 + top) / 2), (0.8, 0.8, top - 11.6), STONE, top=STONE_L)
    obox(mb, (-1.4, -1.6, 11.85), (0.5, 0.4, 0.3), STONE_D, rz=25)
    obox(mb, (0.2, 0, 15.2), (5.2, 5.2, 0.6), STONE_D)
    obox(mb, (0.2, 0, 14.55), (4.0, 0.28, 0.28), WOOD_D)
    bell = pivot_rot(mb, (0.2, 0, 14.4), ry=14)
    rings = [ring_pts(0.2, 0, z, r, 8) for z, r in ((12.0, 0.95), (12.4, 0.85), (13.2, 0.55), (13.8, 0.3), (14.15, 0.18))]
    frame_loft(bell, rings, lambda k, i: BELL if (i + k) % 2 else RUST_D, cap_first=DARK, cap_last=BELL)
    obox(bell, (0.2, 0, 12.3), (0.16, 0.16, 0.5), IRON)
    hexa(mb, sq(15.5, 5.4, 0.2), sq(17.3, 0.3, 0.2), RUST_D, bottom=False)
    cr = pivot_rot(mb, (0.2, 0, 17.2), ry=-14)
    beam(cr, (0.2, 0, 17.2), (0.2, 0, 18.0), 0.16, 0.16, IRON)
    obox(cr, (0.2, 0, 17.7), (0.8, 0.12, 0.14), IRON)


def f_altar(mb):
    obox(mb, (0, 0, 0.35), (4.4, 1.7, 0.7), STONE)
    prof_prism(mb, [(-2.5, -1.0), (2.5, -1.0), (2.5, 0.35), (2.2, 1.0), (-2.5, 1.0)], 'z', 0.7, 0.95, STONE_L, cap_color=STONE_L)
    # decal, candle bases and candles sit on the slab: no (coplanar, hidden) bottom faces
    obox(mb, (0.3, -0.5, 0.965), (3.0, 0.9, 0.03), BLOOD, bottom=False)
    prof = [(-1.8, 0.7), (1.8, 0.7), (1.9, 0.4), (1.5, 0.15), (1.2, 0.38), (0.7, 0.05), (0.2, 0.32), (-0.3, 0.1),
            (-0.9, 0.35), (-1.4, 0.12), (-1.9, 0.45)]
    prof_prism(mb, prof, 'y', -0.99, -0.93, BLOOD_L, cap_color=BLOOD_L)
    rnd = random.Random(11)
    for (cx, cy) in ((-1.8, 0.3), (-1.2, -0.4), (0.6, 0.5), (1.6, -0.2), (2.0, 0.4)):
        obox(mb, (cx, cy, 0.97), (0.5, 0.4, 0.04), CANDLE, bottom=False)
        for k in range(3):
            hh = 0.12 + rnd.random() * 0.13
            w = 0.1 + rnd.random() * 0.08
            obox(mb, (cx + (k - 1) * 0.13, cy + (rnd.random() - 0.5) * 0.12, 0.95 + hh / 2), (w, w, hh), CANDLE, top=BONE,
                 rz=rnd.random() * 40, bottom=False)


def f_pew(mb):
    panel = [(-0.5, 0), (-0.3, 0), (-0.28, 0.42), (0.28, 0.42), (0.3, 0), (0.5, 0), (0.58, 0.98), (0.42, 0.98), (0.34, 0.5), (-0.5, 0.5)]
    for sx in (-1, 1):
        a, b = sorted((sx * 2.88, sx * 3.0))
        prof_prism(mb, panel, 'x', a, b, WOOD_D, cap_color=WOOD)
    obox(mb, (0, 0.02, 0.465), (5.76, 0.5, 0.07), WOOD)
    obox(mb, (-1.0, 0.6 - 0.1, 0.9), (3.6, 0.05, 0.16), WOOD_L, rx=-8)
    obox(mb, (2.1, 0.5, 0.9), (1.4, 0.05, 0.16), WOOD_L, rx=-8, rz=3)
    obox(mb, (-1.6, 0.46, 0.68), (2.3, 0.05, 0.16), WOOD, rx=-8)
    obox(mb, (1.5, 0.35, 0.58), (2.4, 0.05, 0.16), WOOD, rx=-8, ry=14)
    obox(mb, (0, -0.5, 0.1), (5.76, 0.2, 0.06), WOOD_D)
    for sx in (-1, 1):
        obox(mb, (sx * 2.6, -0.5, 0.05), (0.1, 0.1, 0.1), WOOD_D)


def f_grave(mb):
    outer = [(-0.5, 0), (0.5, 0), (0.5, 0.9), (0.46, 1.1), (0.2, 1.02), (0.1, 1.4), (-0.12, 1.36), (-0.3, 1.26), (-0.44, 1.08), (-0.5, 0.85)]
    area = sum(outer[i][0] * outer[(i + 1) % len(outer)][1] - outer[(i + 1) % len(outer)][0] * outer[i][1] for i in range(len(outer)))
    if area < 0:
        outer.reverse()
    y0, y1, d = -0.175, 0.175, 0.06
    cx, cz, k = 0.0, 0.58, 0.6
    inner = [(cx + (x - cx) * k, cz + (z - cz) * k) for (x, z) in outer]
    prof_prism(mb, outer, 'y', y0, y1, STONE, caps=(False, True), cap_color=STONE_D)
    n = len(outer)
    for i in range(n):
        j = (i + 1) % n
        mb.face([(outer[i][0], y0, outer[i][1]), (outer[j][0], y0, outer[j][1]),
                 (inner[j][0], y0, inner[j][1]), (inner[i][0], y0, inner[i][1])], STONE_L, hint=(0, -1, 0))
        du = inner[j][0] - inner[i][0]
        dv = inner[j][1] - inner[i][1]
        mb.face([(inner[i][0], y0, inner[i][1]), (inner[j][0], y0, inner[j][1]),
                 (inner[j][0], y0 + d, inner[j][1]), (inner[i][0], y0 + d, inner[i][1])], STONE_D, hint=(-dv, 0, du))
    mb.face([(x, y0 + d, z) for (x, z) in inner], MOSS_D, hint=(0, -1, 0))


def f_cross(mb):
    obox(mb, (0, 0, 0.15), (0.5, 0.25, 0.3), STONE_D)
    obox(mb, (0, 0, 1.2), (0.24, 0.2, 2.0), RUST, taper=0.8, top=RUST_D)
    obox(mb, (-0.36, 0, 1.62), (0.48, 0.16, 0.3), RUST_D, taper=0.95)
    obox(mb, (0.16, 0, 1.62), (0.08, 0.16, 0.3), RUST_D, rz=0)
    hinge = Vector((0.12, 0, 1.62))
    M = euler_m(ry=28)
    c = hinge + M @ Vector((0.27, 0, 0))
    obox(mb, (c.x, c.y, c.z), (0.54, 0.16, 0.3), RUST, ry=28, taper=0.9)


def f_crypt(mb):
    mb.box(-5, 5, -4, 4, 0, 0.4, STONE_D)
    mb.box(-3.7, 3.7, -3.3, 3.3, 0.4, 3.4, STONE)
    prof_prism(mb, [(-3.7, 3.3), (3.7, 3.3), (0.15, 5.0), (-0.15, 5.0)], 'x', -4.0, 4.0, '3a3836', cap_color=STONE_L)
    for sx in (1, -1):
        e = Xf(mb, sc=(sx, 1, 1))
        # door recess + frame
        e.face([(3.705, -0.9, 0.4), (3.705, 0.9, 0.4), (3.705, 0.9, 2.5), (3.705, -0.9, 2.5)], DARK2, hint=(1, 0, 0))
        obox(e, (3.8, -1.0, 1.425), (0.2, 0.2, 2.05), STONE_L)   # jambs stop under the lintel
        obox(e, (3.8, 1.0, 1.425), (0.2, 0.2, 2.05), STONE_L)
        obox(e, (3.8, 0, 2.6), (0.2, 2.4, 0.3), STONE_L)
        # ajar door leaf
        hinge = Vector((3.76, -0.9, 0))
        M = euler_m(rz=-55)
        c = hinge + M @ Vector((0, 0.43, 1.2))
        obox(e, (c.x, c.y, c.z), (0.1, 0.86, 2.1), WOOD_D, rz=-55)
        obox(e, (c.x, c.y, c.z), (0.12, 0.7, 0.1), IRON, rz=-55)
        # porch: entablature, pediment, columns
        obox(e, (4.5, 0, 3.55), (1.2, 5.6, 0.3), STONE_L)
        prof_prism(e, [(-2.8, 3.7), (2.8, 3.7), (0, 4.6)], 'x', 4.0, 4.9, PLASTER, cap_color=PLASTER)
        for (cy, ztop) in ((-2.3, 3.4), (-1.5, 3.4), (1.5, 3.4), (2.3, 3.4)):
            zt = 2.2 if (sx == 1 and cy == 2.3) else ztop
            # column and plinth stand on the platform: no coplanar bottom faces
            cyl(e, 4.5, cy, 0.3, 0.4, zt, 6, STONE, r1=0.26, top=STONE_L, jit=0.04, k=int(cy * 3), cap_bottom=False)
            obox(e, (4.5, cy, 0.5), (0.8, 0.8, 0.2), STONE_D, bottom=False)
            if zt == ztop:
                obox(e, (4.5, cy, 3.35), (0.8, 0.8, 0.2), STONE_D)
        obox(e, (4.3, 2.3, 0.7), (0.4, 0.3, 0.3), STONE_D, rz=20)


def f_fence(mb):
    obox(mb, (0, 0, 0.2), (0.1, 10, 0.07), RUST_D)
    obox(mb, (0, 0, 1.08), (0.1, 10, 0.07), RUST_D)
    shapes = [
        ([(-4.8, 0.2), (-3.0, 0.2), (-3.1, 0.8), (-3.4, 1.15), (-3.8, 0.7), (-4.2, 1.2), (-4.5, 0.9), (-4.8, 1.05)], RUST),
        ([(-2.4, 0.2), (-1.8, 0.2), (-1.9, 0.7), (-2.1, 1.2)], RUST_D),
        ([(-0.9, 0.2), (1.9, 0.2), (1.95, 0.6), (1.5, 0.95), (1.1, 0.55), (0.6, 1.1), (0.2, 0.7), (-0.3, 1.0), (-0.8, 0.65)], RUST_L),
        ([(2.6, 0.2), (3.2, 0.2), (3.1, 0.55), (2.8, 0.45)], RUST),
    ]
    for poly, col in shapes:
        prof_prism(mb, poly, 'x', -0.025, 0.025, col, cap_color=col)
    lean = pivot_rot(mb, (0, 4.4, 0.2), ry=8)
    prof_prism(lean, [(3.9, 0.2), (4.9, 0.2), (4.8, 0.8), (4.55, 1.15), (4.3, 0.75), (4.05, 1.1)], 'x', -0.025, 0.025, RUST_D)
    beam(mb, (0, -3.0, 0.2), (0.13, -2.9, 1.1), 0.06, 0.06, RUST_L)
    beam(mb, (0, 2.2, 0.2), (-0.12, 2.3, 1.1), 0.06, 0.06, RUST_L)
    beam(mb, (0, -4.9, 0.2), (0, -4.9, 1.2), 0.07, 0.0, RUST)


# =========================================================== dead forest
TREE_A, TREE_B = '2a231f', '3b322c'


def f_tree(mb):
    zs = [0, 0.6, 1.8, 3.2, 4.8, 6.4, 8.0, 9.3]
    cs = [(0, 0), (0.04, 0.0), (0.12, -0.08), (0.05, -0.14), (-0.08, -0.08), (-0.12, 0.04), (-0.04, 0.14), (0.06, 0.18)]
    rs = [0.5, 0.4, 0.36, 0.31, 0.25, 0.18, 0.11, 0.05]
    rings = [ring_pts(cx, cy, z, r, 7, rot=k * 13, jit=0.12, k=k) for k, ((cx, cy), z, r) in enumerate(zip(cs, zs, rs))]
    frame_loft(mb, rings, lambda k, i: TREE_A if (i + k) % 2 else TREE_B, cap_first=TREE_B, cap_last=TREE_A)
    beam(mb, (0.06, 0.18, 9.3), (0.1, 0.25, 10.0), 0.1, 0.0, TREE_A)
    for a in (20, 110, 200, 290):
        r = math.radians(a)
        beam(mb, (0.3 * math.cos(r), 0.3 * math.sin(r), 0.45), (0.75 * math.cos(r), 0.75 * math.sin(r), 0.02), 0.22, 0.08, TREE_B)

    def cen(z):
        k = max(0, min(len(zs) - 2, sum(1 for q in zs if q <= z) - 1))
        t = (z - zs[k]) / (zs[k + 1] - zs[k])
        return (cs[k][0] + (cs[k + 1][0] - cs[k][0]) * t, cs[k][1] + (cs[k + 1][1] - cs[k][1]) * t)
    rnd = random.Random(5)
    specs = [(4.0, 0, 2.33, 1.0, 1.0, 10, .32), (5.0, 90, 2.33, 1.2, 1.1, -12, .3), (6.0, 180, 2.33, .9, 1.0, 14, .28),
             (5.4, 270, 2.33, 1.3, 1.0, -10, .28), (6.9, 45, 2.0, 1.4, 1.2, 12, .22), (7.6, 135, 1.7, 1.2, 1.0, -15, .2),
             (7.2, 225, 1.9, 1.3, 1.1, 14, .2), (8.2, 315, 1.5, 0.9, 0.7, -10, .16)]
    for (z0, ang, R, r1, r2, bend, w) in specs:
        a = math.radians(ang)
        cx, cy = cen(z0)
        a2 = a + math.radians(bend)
        P0 = (cx, cy, z0)
        P1 = (cx + math.cos(a) * R * 0.55, cy + math.sin(a) * R * 0.55, z0 + r1)
        P2 = (P1[0] + math.cos(a2) * R * 0.45, P1[1] + math.sin(a2) * R * 0.45, P1[2] + r2)
        beam(mb, P0, P1, w, w * 0.55, TREE_A)
        beam(mb, P1, P2, w * 0.55, 0.0, TREE_B)
        for t in (0.5, 0.85):
            q = (P1[0] + (P2[0] - P1[0]) * t, P1[1] + (P2[1] - P1[1]) * t, P1[2] + (P2[2] - P1[2]) * t)
            ta = a + math.radians(rnd.choice((-50, 50)))
            beam(mb, q, (q[0] + math.cos(ta) * 0.55, q[1] + math.sin(ta) * 0.55, q[2] + 0.55), w * 0.3, 0.0, TREE_B)
    # broken, drooping limb with a jagged stump
    cx, cy = cen(3.2)
    a = math.radians(130)
    P0 = (cx, cy, 3.2)
    P1 = (cx + math.cos(a) * 0.9, cy + math.sin(a) * 0.9, 3.1)
    P2 = (P1[0] + math.cos(a + 0.15) * 0.7, P1[1] + math.sin(a + 0.15) * 0.7, 2.2)
    beam(mb, P0, P1, 0.26, 0.2, TREE_A)
    beam(mb, P1, P2, 0.2, 0.1, TREE_B)
    beam(mb, (cx + 0.2, cy, 3.4), (cx + 0.5, cy + 0.1, 3.9), 0.12, 0.0, TREE_B)


def f_scarecrow(mb):
    beam(mb, (0, 0, 0), (0, 0, 2.55), 0.12, 0.12, WOOD_D)
    beam(mb, (0, 0, 1.95), (-0.72, 0, 1.78), 0.1, 0.09, WOOD)
    beam(mb, (0, 0, 1.95), (0.72, 0.02, 1.7), 0.1, 0.09, WOOD)
    for sg, zz in ((-1, 1.78), (1, 1.7)):
        for k, (dx, dz) in enumerate(((0.08, 0.05), (0.07, -0.05), (0.05, -0.12), (0.04, 0.1))):
            beam(mb, (sg * 0.7, 0, zz), (sg * (0.7 + dx), 0.02 * k, zz + dz), 0.035, 0.0, STRAW)
        beam(mb, (sg * 0.68, 0, zz), (sg * 0.8, 0, zz - 0.02), 0.04, 0.0, STRAW_D)
    bot = [(-0.2, -0.14, 0.95), (0.2, -0.14, 0.95), (0.2, 0.14, 0.95), (-0.2, 0.14, 0.95)]
    top = [(-0.27, -0.16, 1.95), (0.27, -0.16, 1.95), (0.27, 0.16, 1.95), (-0.27, 0.16, 1.95)]
    hexa(mb, bot, top, CLOTH)
    for x in (-0.15, 0.0, 0.14):
        prof_prism(mb, [(x - 0.07, 0.95), (x + 0.07, 0.95), (x + 0.01, 0.6)], 'y', -0.17, -0.14, CLOTH, cap_color=CLOTH)
        prof_prism(mb, [(x - 0.06, 0.95), (x + 0.06, 0.95), (x - 0.01, 0.68)], 'y', 0.14, 0.17, BLOOD, cap_color=BLOOD)
    obox(mb, (0, 0, 1.35), (0.5, 0.34, 0.05), WOOD)
    head = pivot_rot(mb, (0.0, 0.0, 2.1), rx=-12, ry=10)
    cyl(head, 0.03, -0.02, 0.21, 2.1, 2.5, 6, CLOTH, r1=0.13, top=CLOTH, rot=15, jit=0.08, k=3)
    obox(head, (0.03, -0.02, 2.08), (0.16, 0.16, 0.06), WOOD)
    for ex in (-0.08, 0.08):
        prof_prism(head, [(ex - 0.045, 2.32), (ex + 0.045, 2.32), (ex, 2.4)], 'y', -0.235, -0.205, DARK, cap_color=DARK)
    prof_prism(head, [(-0.1, 2.2), (-0.05, 2.15), (0.0, 2.2), (0.05, 2.14), (0.1, 2.2), (0.0, 2.24)], 'y', -0.225, -0.2, DARK, cap_color=DARK)
    hat = pivot_rot(mb, (0.0, 0.0, 2.55), rx=-10, rz=8)
    cyl(hat, 0.0, 0.0, 0.25, 2.5, 2.54, 8, WOOD_D, top=WOOD, jit=0.1, k=9)
    cyl(hat, 0.0, 0.0, 0.14, 2.54, 2.8, 6, WOOD_D, r1=0.1, top=WOOD, jit=0.1, k=4)


# =========================================================== abandoned village
def f_shedwall(mb):
    zs = [0.01 + k * 0.4475 for k in range(8)]
    for k, z0 in enumerate(zs):
        ya, yb = -3.99, 3.99   # plank ends 1 cm inside the corner posts (were coplanar with the posts' faces)
        if k == 0:
            yb = 3.0
        if k == 1:
            ya = -3.6
        if k == 3:
            yb = 3.7
        off = 0.05 * math.sin(k * 1.7)
        t = 0.24 + 0.05 * (k % 2)
        col = (WOOD, WOOD_D, WOOD_L)[k % 3]
        obox(mb, (off, (ya + yb) / 2, z0 + 0.215), (t, yb - ya, 0.43), col, rz=0, shear=(0.0, 0.0))
    for y in (-3.85, 3.85):
        obox(mb, (0, y, 1.8), (0.4, 0.3, 3.6), WOOD_D)
    beam(mb, (0.15, -3.3, 0.5), (0.15, 3.3, 3.0), 0.12, 0.12, WOOD_L)


def f_shedroof(mb):
    xs = [-3.9 + 0.39 * i for i in range(21)]
    ys = [-4.4 + 2.2 * j for j in range(5)]

    def z(x, y):
        i = int(round((x + 3.9) / 0.39))
        zz = 0.075 * (1 if i % 2 == 0 else -1)
        zz -= 0.14 * (1 - (x / 3.9) ** 2) * (1 - (y / 4.4) ** 2)
        if x > 3.3 and y > 3.5:
            zz += 0.06
        return zz
    holes = {(19, 3), (6, 1), (11, 2), (12, 2), (3, 3)}
    cols = [RUST, RUST_D, RUST_L, '6a3a1c']
    sheet(mb, xs, ys, z, 0.05, holes, ctop=lambda i, j: cols[(i * 7 + j * 3) % 4], cbot=RUST_D, cwall=RUST_D)


def f_well(mb):
    n = 16
    hz = [0.78, 0.74, 0.8, 0.5, 0.56, 0.76, 0.78, 0.72, 0.8, 0.62, 0.78, 0.77, 0.8, 0.74, 0.78, 0.8]
    R, r = 1.5, 0.95
    ob = [(math.cos(2 * math.pi * i / n) * R, math.sin(2 * math.pi * i / n) * R) for i in range(n)]
    ib = [(math.cos(2 * math.pi * i / n) * r, math.sin(2 * math.pi * i / n) * r) for i in range(n)]
    cols = [STONE, STONE_D, MOSS]
    for i in range(n):
        j = (i + 1) % n
        c = cols[(i * 2 + i // 5) % 3]
        mb.face([(ob[i][0], ob[i][1], 0), (ob[j][0], ob[j][1], 0), (ob[j][0], ob[j][1], hz[j]), (ob[i][0], ob[i][1], hz[i])], c, away=(0, 0, 0.4))
        mb.face([(ob[i][0], ob[i][1], hz[i]), (ob[j][0], ob[j][1], hz[j]), (ib[j][0], ib[j][1], hz[j]), (ib[i][0], ib[i][1], hz[i])], STONE_L, hint=(0, 0, 1))
        mb.face([(ib[i][0], ib[i][1], hz[i]), (ib[j][0], ib[j][1], hz[j]), (ib[j][0], ib[j][1], 0.12), (ib[i][0], ib[i][1], 0.12)], DARK, hint=(-(ib[i][0] + ib[j][0]), -(ib[i][1] + ib[j][1]), 0))
    mb.face([(x, y, 0) for (x, y) in ob], STONE_D, hint=(0, 0, -1))
    mb.face([(x, y, 0.12) for (x, y) in ib], DARK2, hint=(0, 0, 1))
    obox(mb, (0.15, 0.25, 0.9), (1.9, 0.3, 0.06), WOOD, rz=10)
    obox(mb, (-0.3, -0.45, 0.91), (1.8, 0.28, 0.06), WOOD_D, rz=-20)
    obox(mb, (0.2, -0.1, 0.78), (1.6, 0.3, 0.06), WOOD_L, rz=65, rx=22)
    beam(mb, (1.2, 0.3, 0.7), (1.12, 0.3, 1.2), 0.16, 0.09, WOOD_D)
    beam(mb, (-1.2, 0.3, 0.7), (-0.85, 0.35, 0.95), 0.16, 0.08, WOOD_D)
    beam(mb, (1.12, 0.3, 1.18), (1.35, 0.3, 1.0), 0.07, 0.0, WOOD_L)


def f_wreck(mb):
    obox(mb, (0, 0, 0.33), (1.8, 4.3, 0.3), RUST_D, taper=0.97)
    obox(mb, (0, -1.45, 0.72), (1.9, 1.5, 0.5), RUST, top=RUST_L, shear=(0.02, -0.03))
    obox(mb, (0, -0.5, 1.22), (1.7, 1.8, 0.56), RUST_D, taper=0.86, top=CHAR)
    for sg in (1, -1):
        obox(mb, (sg * 0.82, -0.5, 1.24), (0.06, 1.3, 0.28), DARK2)
        obox(mb, (sg * 0.78, 1.35, 0.72), (0.44, 1.7, 0.42), RUST, top=RUST_L)
    obox(mb, (0, 0.35, 1.22), (1.2, 0.05, 0.35), DARK2, rx=12.7)
    obox(mb, (0, -1.36, 1.22), (1.2, 0.05, 0.3), DARK2, rx=-12.7)
    obox(mb, (0, 1.35, 0.68), (0.8, 0.9, 0.5), CHAR)
    obox(mb, (0, 2.12, 0.7), (1.3, 0.1, 0.5), IRON)
    obox(mb, (0.45, 2.17, 0.72), (0.3, 0.04, 0.18), DARK2)
    obox(mb, (-0.45, 2.17, 0.72), (0.3, 0.04, 0.18), DARK2)
    hinge = Vector((0, 0.42, 0.97))
    M = euler_m(rx=50)
    c = hinge + M @ Vector((0, 0.4, 0))
    obox(mb, (c.x, c.y, c.z), (1.6, 0.8, 0.06), RUST_L, rx=50, top=RUST)
    beam(mb, (-0.85, 2.15, 0.5), (0.2, 2.2, 0.28), 0.12, 0.12, IRON_L)
    beam(mb, (-0.9, -2.15, 0.45), (0.7, -2.2, 0.3), 0.12, 0.12, IRON_L)
    st = Xf(mb, euler_m(ry=90))
    for (zx, cy) in ((0.88, 1.5), (-0.88, 1.5), (0.88, -1.5), (-0.88, -1.5)):
        a, b = (zx - 0.1, zx + 0.1) if zx > 0 else (zx - 0.1, zx + 0.1)
        cyl(st, -0.33, cy, 0.14, min(a, b) if zx > 0 else min(a, b), max(a, b), 6, IRON, top=IRON_L)
    cyl(mb, 0.62, -1.5, 0.36, 0.0, 0.14, 8, CHAR_D, top=CHAR)
    cyl(mb, 0.62, -1.5, 0.18, 0.14, 0.18, 6, RUST_L)


def f_crate(mb):
    # slats 5 mm thinner than the corner posts (posts stand proud) and ending inside the posts, so x/y slats
    # no longer overlap at the corners and no slat face is coplanar with a post face
    ST, SC, SL = 0.045, 0.4725, 0.88
    obox(mb, (0, 0, 0), (0.9, 0.9, 0.9), WOOD_D)
    cols = (WOOD, WOOD_L, WOOD_D)
    k = 0
    for sg in (1, -1):
        for zc in (-0.33, 0.0, 0.33):
            c1, c2 = cols[k % 3], cols[(k + 1) % 3]
            k += 1
            if sg == 1 and zc == 0.0:
                obox(mb, (SC, -0.25, zc), (ST, 0.4, 0.28), c1)
                obox(mb, (SC, 0.3, zc - 0.03), (ST, 0.3, 0.26), c2, rx=8)
            else:
                obox(mb, (sg * SC, 0, zc), (ST, SL, 0.28), c1)
            if sg == -1 and zc == 0.33:
                obox(mb, (0, -SC, zc), (SL, ST, 0.28), c2)
            elif sg == 1 and zc == -0.33:
                obox(mb, (0, SC, zc), (SL, ST, 0.28), c2)
            else:
                obox(mb, (0, sg * SC, zc), (SL, ST, 0.28), c2)
    for sx in (-1, 1):
        for sy in (-1, 1):
            obox(mb, (sx * 0.46, sy * 0.46, 0), (0.08, 0.08, 1.0), WOOD_L)
    obox(mb, (-0.33, 0, 0.45), (0.3, 0.96, 0.05), WOOD, bottom=False)   # bottoms hidden in the box, coplanar
    obox(mb, (0.33, 0, 0.45), (0.3, 0.96, 0.05), WOOD_L, bottom=False)  # with the diagonal batten's underside
    obox(mb, (0.0, -0.25, 0.46), (0.3, 0.42, 0.05), WOOD_D, ry=-6)
    obox(mb, (0.02, 0.33, 0.52), (0.28, 0.3, 0.05), WOOD_D, rx=22)
    beam(mb, (-0.45, -0.45, 0.46), (0.45, 0.45, 0.46), (0.1, 0.07), (0.1, 0.07), WOOD_D)
    box_s(mb, -0.43, 0.43, -0.49, -0.44, -0.495, -0.455, WOOD_D)   # bottom brace, ends inside the posts


# =========================================================== burnt farm
def f_ruinwall(mb):
    prof = [(-5, 0), (5, 0), (5, 3.1), (4.3, 3.25), (3.7, 2.7), (3.0, 3.0), (2.2, 1.9), (1.4, 2.3), (0.5, 1.5), (-0.4, 2.6),
            (-1.2, 3.9), (-2.0, 3.3), (-2.6, 4.0), (-3.4, 3.5), (-4.1, 3.8), (-5, 3.0)]
    prof_prism(mb, prof, 'x', -0.37, 0.37, CHAR_D, cap_color=CHAR_D)
    for sx in (1, -1):
        a0, a1 = (0.37, 0.4) if sx > 0 else (-0.4, -0.37)
        cl = (sx > 0, sx < 0)
        lst = ([[(-4.6, 0.3), (-2.4, 0.3), (-2.2, 2.2), (-3.9, 2.6)], [(0.6, 0.3), (3.4, 0.3), (3.2, 1.3), (1.0, 1.1)]] if sx > 0
               else [[(-3.2, 0.3), (-0.5, 0.3), (-0.8, 1.8), (-2.9, 2.0)], [(2.5, 0.3), (4.7, 0.3), (4.4, 2.4), (2.8, 2.0)]])
        for poly in lst:
            prof_prism(mb, poly, 'x', a0, a1, ASH, caps=(sx < 0, sx > 0))
        flames = ([[(-4.0, 0.3), (-2.8, 0.3), (-3.3, 3.1), (-3.8, 1.8)], [(1.0, 1.0), (2.8, 1.0), (2.0, 2.15)]] if sx > 0
                  else [[(-1.0, 1.5), (0.4, 1.5), (-0.1, 2.5)], [(3.5, 0.9), (4.7, 0.9), (4.2, 2.9), (3.8, 2.0)]])
        for poly in flames:
            b0, b1 = (0.4, 0.415) if sx > 0 else (-0.415, -0.4)
            prof_prism(mb, poly, 'x', b0, b1, CHAR, caps=(sx < 0, sx > 0))
    for (y, z, l) in ((-4.4, 3.0, 0.5), (-1.5, 3.7, 0.4), (1.0, 1.7, 0.4)):
        obox(mb, (0, y, z), (0.7, 0.18, l), CHAR, rz=15)


def f_hay(mb):
    n = 8
    xsx = [-1.5, -1.38, -0.4, 0.4, 1.38, 1.5]
    rad = [0.8, 0.97, 0.97, 0.95, 0.96, 0.82]
    rings = []
    for k, (x, r) in enumerate(zip(xsx, rad)):
        ring = []
        for i in range(n):
            a = 2 * math.pi * i / n + 0.2
            yy = math.cos(a) * r
            zz = 1.0 + math.sin(a) * r
            if x > 0 and zz > 1.0:
                zz = 1.0 + (zz - 1.0) * (1.0 - 0.45 * (x / 1.5))
            ring.append((x, yy * (1 + 0.04 * G._h(i, k, 1)), zz))
        rings.append(ring)
    cols = [STRAW, STRAW_D, MOLD, STRAW]
    frame_loft(mb, rings, lambda k, i: cols[(i + k) % 4], cap_first=STRAW_D, cap_last=STRAW_D)
    for x in (-0.95, 0.15):
        for i in range(n):
            pass
        x_rot = Xf(mb, euler_m(ry=90))
        cyl(x_rot, -1.0, 0.0, 0.99, x - 0.05, x + 0.05, 8, WOOD_D, top=WOOD_D, rot=11)
    cyl(mb, 0.6, 0.65, 0.85, 0.0, 0.5, 7, STRAW_D, r1=0.35, top=STRAW, jit=0.1, k=2)
    cyl(mb, -0.2, -0.75, 0.75, 0.0, 0.4, 7, MOLD, r1=0.3, top=STRAW_D, jit=0.1, k=6)
    rnd = random.Random(9)
    for q in range(12):
        x = -1.2 + rnd.random() * 1.6
        a = rnd.random() * 2 * math.pi
        beam(mb, (x, math.cos(a) * 0.9, 1.0 + math.sin(a) * 0.9), (x + rnd.random() * 0.2, math.cos(a) * 1.02, 1.0 + math.sin(a) * 1.02 + 0.01), 0.05, 0.0, STRAW)


# =========================================================== lamps
def f_lamp(mb):
    zs = [0.0, 0.5, 2.5, 4.9]
    cs = [(0, 0), (0, 0), (0.04, 0), (0.1, 0)]
    rs = [0.3, 0.15, 0.12, 0.1]
    rings = [ring_pts(cx, cy, z, r, 6, rot=10) for ((cx, cy), z, r) in zip(cs, zs, rs)]
    frame_loft(mb, rings, lambda k, i: IRON if (i + k) % 2 else IRON_L, cap_first=IRON, cap_last=IRON_L)
    beam(mb, (0.1, 0, 4.75), (0.5, 0, 4.82), 0.1, 0.09, IRON)
    beam(mb, (0.1, 0, 4.45), (0.4, 0, 4.7), 0.07, 0.06, RUST)
    for (px, py) in ((0.34, -0.17), (0.34, 0.17), (0.66, -0.17), (0.66, 0.17)):
        beam(mb, (px, py, 4.62), (px, py, 5.0), 0.045, 0.045, IRON)
    # glowing floor 5 mm below the post caps (was coplanar with them)
    mb.face([(0.34, -0.17, 4.615), (0.66, -0.17, 4.615), (0.66, 0.17, 4.615), (0.34, 0.17, 4.615)], LIGHT, hint=(0, 0, -1))
    mb.face([(0.66, -0.17, 4.64), (0.66, 0.17, 4.64), (0.66, 0.17, 4.98), (0.66, -0.17, 4.98)], LIGHT, hint=(-1, 0, 0))
    mb.face([(0.34, 0.17, 4.64), (0.34, 0.17, 4.98), (0.34, -0.1, 4.98)], LIGHT, hint=(1, 0, 0))
    mb.face([(0.34, 0.17, 4.64), (0.66, 0.17, 4.64), (0.66, 0.17, 4.98), (0.34, 0.17, 4.98)], LIGHT, hint=(0, -1, 0))
    hexa(mb, [(0.28, -0.23, 5.0), (0.72, -0.23, 5.0), (0.72, 0.23, 5.0), (0.28, 0.23, 5.0)],
         [(0.5, 0.0, 5.2), (0.5, 0.0, 5.2), (0.5, 0.0, 5.2), (0.5, 0.0, 5.2)], RUST_D, bottom=True)
    beam(mb, (0.1, 0, 4.3), (-0.7, 0, 4.0), 0.08, 0.06, IRON)
    beam(mb, (-0.7, 0, 4.0), (-0.7, 0, 3.6), 0.04, 0.04, IRON_L)
    obox(mb, (-0.7, 0, 3.55), (0.12, 0.12, 0.1), IRON_L, rx=45)
    beam(mb, (0.05, -0.7, 3.2), (0.05, 0.7, 3.1), 0.08, 0.08, RUST)


# key, builder, (X, Y, Z)
PARTS = [
    ('HauntFloor', f_floor, (204, 204, 1.0)),
    ('HauntWall', f_wall, (1.2, 10, 5.0)),
    ('HauntChapelWall', f_chapel_wall, (1.0, 10, 8.0)),
    ('HauntChapelRoof', f_chapel_roof, (24, 32, 3.0)),
    ('HauntSteeple', f_steeple, (6, 6, 18)),
    ('HauntAltar', f_altar, (5, 2, 1.2)),
    ('HauntPew', f_pew, (6, 1.2, 1.0)),
    ('HauntGrave', f_grave, (1.0, 0.35, 1.4)),
    ('HauntCross', f_cross, (1.2, 0.25, 2.2)),
    ('HauntCrypt', f_crypt, (10, 8, 5)),
    ('HauntFence', f_fence, (0.3, 10, 1.2)),
    ('HauntTree', f_tree, (5, 5, 10)),
    ('HauntScarecrow', f_scarecrow, (1.6, 0.5, 2.8)),
    ('HauntShedWall', f_shedwall, (0.4, 8, 3.6)),
    ('HauntShedRoof', f_shedroof, (7.8, 8.8, 0.4)),
    ('HauntWell', f_well, (3, 3, 1.2)),
    ('HauntWreck', f_wreck, (2, 4.4, 1.6)),
    ('HauntCrate', f_crate, (1, 1, 1)),
    ('HauntRuinWall', f_ruinwall, (0.8, 10, 4)),
    ('HauntHay', f_hay, (3, 3, 2)),
    ('HauntLamp', f_lamp, (1.4, 1.4, 5.2)),
]
BIG = {'HauntFloor': (0, -260), 'HauntWall': (-60, -150), 'HauntChapelRoof': (60, -150)}


def fit(ob, tgt):
    me = ob.data
    mn = [min(v.co[i] for v in me.vertices) for i in range(3)]
    mx = [max(v.co[i] for v in me.vertices) for i in range(3)]
    raw = [mx[i] - mn[i] for i in range(3)]
    for v in me.vertices:
        co = v.co.copy()
        for i in range(3):
            co[i] = (co[i] - (mn[i] + mx[i]) / 2.0) * (tgt[i] / raw[i])
        v.co = co
    me.update()
    return raw


def new_scene():
    # arena_lib.new_scene() uses read_factory_settings, which the Blender MCP sandbox blocks: clear the data by hand
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for coll in (bpy.data.meshes, bpy.data.materials, bpy.data.images, bpy.data.cameras, bpy.data.lights):
        for d in list(coll):
            coll.remove(d)
    sc = bpy.context.scene
    sc.unit_settings.system = "METRIC"
    sc.unit_settings.scale_length = 1.0
    L._P.update({"img": None, "px": None, "new": {}, "cache": {}})


def main(only=None):
    keep_loc = {}
    if only and os.path.exists(BLEND):
        # keep every other part (and whatever else lives in Horror.blend): replace just the listed objects
        bpy.ops.wm.open_mainfile(filepath=BLEND)
        L._P.update({"img": None, "px": None, "new": {}, "cache": {}})
        for key in only:
            old = bpy.data.objects.get(key)
            if old is not None:
                keep_loc[key] = old.location.copy()
                me = old.data
                bpy.data.objects.remove(old, do_unlink=True)
                if me is not None and me.users == 0:
                    bpy.data.meshes.remove(me)
    else:
        new_scene()
    report = {}
    cursor = 0.0
    obs = {}
    for key, fn, tgt in PARTS:
        if only and key not in only:
            continue
        mb = MB()
        fn(mb)
        ob = mb.build(key)
        raw = fit(ob, tgt)
        if key in BIG:
            ob.location = (BIG[key][0], BIG[key][1], tgt[2] / 2.0)
        else:
            ob.location = (cursor + tgt[0] / 2.0, 0, tgt[2] / 2.0)
            cursor += tgt[0] + 4.0
        if key in keep_loc:
            ob.location = keep_loc[key]
        obs[key] = ob
        report[key] = {"raw": [round(r, 3) for r in raw], "stretch": [round(tgt[i] / raw[i], 3) for i in range(3)]}
    bpy.context.view_layer.update()
    tri, total = L.stats()
    for k in report:
        report[k]["tris"] = tri.get(k)
    new = L.finish(BLEND)
    return report, new, obs


def export_all(obs):
    os.makedirs(OUT_FBX, exist_ok=True)
    res = {}
    for key, ob in obs.items():
        loc = ob.location.copy()
        ob.location = (0, 0, 0)
        bpy.ops.object.select_all(action='DESELECT')
        ob.select_set(True)
        bpy.context.view_layer.objects.active = ob
        path = OUT_FBX + "\\" + key + ".fbx"
        bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH'}, apply_unit_scale=True,
                                 apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
                                 bake_space_transform=True, use_mesh_modifiers=True, mesh_smooth_type='FACE',
                                 add_leaf_bones=False, bake_anim=False, path_mode='AUTO')
        ob.location = loc
        res[key] = os.path.getsize(path)
    return res


if globals().get("RUN_MAIN", True):
    _only = [k.strip() for k in os.environ.get("HORROR_ONLY", "").split(",") if k.strip()] or None
    _report, _new, _obs = main(_only)
    _exp = export_all(_obs)
    result = {"report": _report, "new_palette_cells": {k: list(v) for k, v in (_new or {}).items()}, "fbx_bytes": _exp}
