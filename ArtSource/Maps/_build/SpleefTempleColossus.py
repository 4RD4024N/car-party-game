# -*- coding: utf-8 -*-
# the seated stone giant beside the crumble temple's court (SpleefMode.Map.Temple.cs); now and then it wakes: head and right arm are parts of their own
# run: blender -b --factory-startup --python ArtSource/Maps/_build/SpleefTempleColossus.py
# out: Assets/_Game/Art/Resources/Party/SpleefTempleColossus{Body,Head,Eyes,Arm}.fbx, ArtSource/Maps/SpleefTempleColossus.blend
# metres; Blender +Y is its front (Unity +Z); origins: body on the ground, head at the neck, arm at the right shoulder (C# has the same numbers)
import math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402
from mathutils import Vector  # noqa: E402

A = F.A
STONE, STONE_L, STONE_D, STONE_DD = "#8D8478", "#9E9C94", "#7D746A", "#5B5146"
MOSS, JADE, GOLD, HOLE = "#4F7A44", "#4AA58E", "#B88A4E", "#2B261F"


def cut(mb, rows, col, top=None, bev=0.5):
    """a block through (z, x0, x1, y0, y1) rows from the bottom up, its upright edges cut"""
    rings = []
    for z, x0, x1, y0, y1 in rows:
        b = min(bev, (x1 - x0) * 0.3, (y1 - y0) * 0.3)
        rings.append([Vector(p) for p in ((x0 + b, y0, z), (x1 - b, y0, z), (x1, y0 + b, z), (x1, y1 - b, z), (x1 - b, y1, z), (x0 + b, y1, z), (x0, y1 - b, z), (x0, y0 + b, z))])
    for k in range(len(rings) - 1):
        mid = sum(rings[k] + rings[k + 1], Vector()) / 16
        c = col[k % len(col)] if isinstance(col, (list, tuple)) else col
        for i in range(8):
            j = (i + 1) % 8
            mb.face([rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]], c, away=mid)
    last = col[-1] if isinstance(col, (list, tuple)) else col
    mb.face(rings[-1], top or last, hint=(0, 0, 1))
    mb.face(rings[0], last, hint=(0, 0, -1))


def bar(mb, p0, p1, w, h, col):
    """a squared limb from p0 to p1"""
    p0, p1 = Vector(p0), Vector(p1)
    d = (p1 - p0).normalized()
    side = Vector((1, 0, 0)) if abs(d.x) < 0.8 else Vector((0, 1, 0))
    up = side.cross(d).normalized()
    side = d.cross(up).normalized()
    oct_ = [(-1, -0.6), (-0.6, -1), (0.6, -1), (1, -0.6), (1, 0.6), (0.6, 1), (-0.6, 1), (-1, 0.6)]
    q0, q1 = ([p + side * (x * w / 2) + up * (y * h / 2) for x, y in oct_] for p in (p0, p1))
    mid = (p0 + p1) / 2
    for i in range(8):
        j = (i + 1) % 8
        mb.face([q0[i], q0[j], q1[j], q1[i]], col if i % 2 else STONE_L, away=mid)
    mb.face(q0, col, hint=-d)
    mb.face(q1, col, hint=d)


def hand(mb, x, y, z, s):
    cut(mb, [(z - 0.9, x - 1.5, x + 1.5, y - 1.2, y + 1.4), (z + 0.9, x - 1.4, x + 1.4, y - 1.2, y + 1.2)], STONE)
    for k in range(4):
        fx = x - 1.12 + k * 0.75
        cut(mb, [(z - 1.5, fx - 0.33, fx + 0.33, y + 1.6, y + 2.5), (z + 0.55, fx - 0.33, fx + 0.33, y + 1.1, y + 2.3)], STONE_L if k % 2 else STONE, bev=0.15)
    cut(mb, [(z - 1.0, x - s * 1.5 - 0.45, x - s * 1.5 + 0.45, y + 0.2, y + 1.5), (z + 0.4, x - s * 1.5 - 0.4, x - s * 1.5 + 0.4, y, y + 1.4)], STONE_D, bev=0.15)


def body(mb):
    # throne and its tall back, stepped
    cut(mb, [(-6, -11, 11, -10, 5), (1.6, -11, 11, -10, 5)], STONE_D, top=MOSS)
    cut(mb, [(1.5, -9.6, 9.6, -9, 3.4), (10.4, -9.2, 9.2, -9, 3.0)], [STONE])
    cut(mb, [(1.4, -9.0, 9.0, -11, -7.2), (20, -8.6, 8.6, -10.8, -7.4), (26, -7.4, 7.4, -10.5, -7.6), (29.5, -4.6, 4.6, -10.2, -7.8)], [STONE_D, STONE, STONE_D], top=MOSS)
    for s in (-1, 1):
        # arm rests with carved ends
        cut(mb, [(10.3, s * 8.3 - 1.7, s * 8.3 + 1.7, -7, 4.2), (13.0, s * 8.3 - 1.6, s * 8.3 + 1.6, -7, 4.0)], STONE_D, top=STONE)
        cut(mb, [(5.2, s * 8.3 - 1.25, s * 8.3 + 1.25, 3.2, 4.3), (9.6, s * 8.3 - 1.25, s * 8.3 + 1.25, 3.2, 4.3)], JADE, bev=0.3)
        # thigh, shin, knee guard, foot
        bar(mb, (s * 3.9, -3.5, 12.4), (s * 3.9, 7.0, 12.2), 5.0, 4.4, STONE)
        cut(mb, [(0.4, s * 3.9 - 2.1, s * 3.9 + 2.1, 4.8, 8.8), (6, s * 3.9 - 2.3, s * 3.9 + 2.3, 4.6, 9.1), (11.0, s * 3.9 - 2.5, s * 3.9 + 2.5, 4.4, 9.4), (14.7, s * 3.9 - 2.3, s * 3.9 + 2.3, 4.2, 9.0)], [STONE_L, STONE, STONE])
        cut(mb, [(10.6, s * 3.9 - 1.6, s * 3.9 + 1.6, 9.0, 9.9), (14.0, s * 3.9 - 1.3, s * 3.9 + 1.3, 9.0, 9.8)], GOLD, bev=0.4)
        for z in (2.6, 4.2):
            cut(mb, [(z, s * 3.9 - 2.45, s * 3.9 + 2.45, 4.5, 9.4), (z + 0.8, s * 3.9 - 2.45, s * 3.9 + 2.45, 4.5, 9.4)], GOLD if z < 3 else STONE_D, bev=0.6)
        cut(mb, [(-3, s * 3.9 - 2.4, s * 3.9 + 2.4, 4.2, 12.8), (1.2, s * 3.9 - 2.3, s * 3.9 + 2.3, 4.4, 12.6), (2.4, s * 3.9 - 2.1, s * 3.9 + 2.1, 4.8, 10.6)], [STONE_D, STONE])
    # apron between the knees, belt, trunk, collar
    cut(mb, [(3.0, -1.7, 1.7, 4.2, 5.4), (13.6, -1.9, 1.9, 2.6, 5.2)], [STONE_D])
    cut(mb, [(5.0, -1.0, 1.0, 5.2, 5.75), (12.0, -1.1, 1.1, 5.0, 5.7)], JADE, bev=0.3)
    cut(mb, [(12.0, -5.6, 5.6, -7.4, 1.6), (14.6, -5.3, 5.3, -7.4, 1.4), (20.0, -6.4, 6.4, -7.6, 1.9), (24.6, -7.4, 7.4, -7.6, 1.7), (26.4, -5.2, 5.2, -7.0, 0.6)], [STONE_D, STONE, STONE, STONE_L], bev=1.2)
    cut(mb, [(13.4, -5.9, 5.9, -7.6, 2.0), (15.0, -5.9, 5.9, -7.6, 2.0)], GOLD, bev=1.2)
    cut(mb, [(23.0, -5.6, 5.6, 1.0, 2.5), (25.6, -4.6, 4.6, -0.4, 1.9)], [GOLD], bev=0.9)
    cut(mb, [(20.4, -1.7, 1.7, 1.7, 2.9), (23.6, -2.0, 2.0, 1.7, 2.7)], JADE, bev=0.8)
    # the left arm lies on its knee
    s = -1
    cut(mb, [(20.8, s * 8.6 - 2.3, s * 8.6 + 2.3, -5.2, 0.6), (24.6, s * 8.4 - 2.4, s * 8.4 + 2.4, -5.4, 0.8), (26.2, s * 8.0 - 1.7, s * 8.0 + 1.7, -4.4, 0.0)], [STONE, STONE_L], bev=0.9)
    bar(mb, (s * 8.7, -2.4, 21.6), (s * 8.4, -1.4, 15.6), 3.4, 3.4, STONE)
    bar(mb, (s * 8.4, -2.4, 15.6), (s * 5.4, 6.2, 15.7), 3.0, 2.8, STONE)
    hand(mb, s * 4.8, 7.0, 15.7, s)
    # moss where rain stands
    for x, y, z, w, d in ((3.9, 1.5, 14.62, 2.0, 4.0), (-3.9, 0.5, 14.62, 2.1, 3.0), (-8.0, -2.2, 26.22, 1.4, 1.8)):
        mb.face([(x - w, y - d, z), (x + w, y - d * 0.8, z), (x + w * 0.8, y + d, z), (x - w * 0.9, y + d * 0.7, z)], MOSS, hint=(0, 0, 1))


def head(mb):
    # origin at the neck
    cut(mb, [(-1.2, -2.6, 2.6, -2.8, 2.2), (1.4, -2.4, 2.4, -2.6, 2.2)], STONE_D)
    cut(mb, [(1.0, -3.0, 3.0, -3.4, 3.4), (2.6, -4.0, 4.0, -3.9, 4.2), (6.4, -4.4, 4.4, -4.1, 4.0), (9.2, -4.2, 4.2, -4.0, 3.7)], [STONE, STONE, STONE_L], bev=1.1)
    # brow over deep sockets, nose, lips with a dark mouth, chin
    cut(mb, [(6.9, -3.9, 3.9, 3.4, 5.1), (8.0, -4.0, 4.0, 3.0, 4.9)], STONE_D, bev=0.5)
    for s in (-1, 1):
        mb.face([(s * 2.1 - 1.35, 4.12, 5.35), (s * 2.1 + 1.35, 4.12, 5.35), (s * 2.1 + 1.35, 4.1, 6.9), (s * 2.1 - 1.35, 4.1, 6.9)], HOLE, hint=(0, 1, 0))
        cut(mb, [(4.7, s * 2.2 - 1.45, s * 2.2 + 1.45, 3.7, 4.75), (5.3, s * 2.2 - 1.3, s * 2.2 + 1.3, 3.7, 4.5)], STONE, bev=0.25)
        # ear drums
        cut(mb, [(3.4, s * 4.7 - 0.7, s * 4.7 + 0.7, -1.6, 1.6), (6.8, s * 4.7 - 0.7, s * 4.7 + 0.7, -1.6, 1.6)], GOLD, bev=0.4)
        cut(mb, [(4.2, s * 5.4 - 0.25, s * 5.4 + 0.25, -0.8, 0.8), (6.0, s * 5.4 - 0.25, s * 5.4 + 0.25, -0.8, 0.8)], JADE, bev=0.15)
        cut(mb, [(0.2, s * 4.7 - 0.45, s * 4.7 + 0.45, -0.5, 0.5), (3.5, s * 4.7 - 0.45, s * 4.7 + 0.45, -0.5, 0.5)], JADE, bev=0.2)
    cut(mb, [(3.9, -1.05, 1.05, 3.8, 5.6), (5.4, -0.8, 0.8, 3.8, 5.3), (7.2, -0.6, 0.6, 3.8, 4.95)], [STONE_L, STONE], bev=0.25)
    cut(mb, [(3.0, -2.2, 2.2, 3.8, 4.75), (3.55, -1.9, 1.9, 3.8, 4.85)], STONE_L, bev=0.25)
    cut(mb, [(1.9, -1.9, 1.9, 3.5, 4.7), (2.5, -2.2, 2.2, 3.7, 4.75)], STONE_L, bev=0.25)
    mb.face([(-2.0, 4.42, 2.45), (2.0, 4.42, 2.45), (2.0, 4.42, 3.05), (-2.0, 4.42, 3.05)], HOLE, hint=(0, 1, 0))
    # headdress: a band, a stepped crown, plumes of stone fanned behind it
    cut(mb, [(8.4, -4.9, 4.9, -4.6, 4.7), (9.9, -4.9, 4.9, -4.6, 4.7)], GOLD, bev=1.0)
    cut(mb, [(8.7, -0.9, 0.9, 4.6, 5.3), (11.2, -0.7, 0.7, 4.4, 5.0)], JADE, bev=0.3)
    cut(mb, [(9.8, -4.2, 4.2, -4.0, 3.9), (12.0, -4.0, 4.0, -3.8, 3.5)], STONE, bev=0.8)
    cut(mb, [(11.9, -2.9, 2.9, -2.9, 2.5), (13.8, -2.7, 2.7, -2.7, 2.3)], STONE_L, top=MOSS, bev=0.7)
    for k in range(7):
        a = math.radians(-66 + k * 22)
        long_ = 7.6 if k % 2 else 9.2
        u, r = Vector((math.sin(a), 0, math.cos(a))), Vector((math.cos(a), 0, -math.sin(a)))
        root = Vector((0, -3.6, 8.6))
        pts = [root + u * 3 - r * 1.1, root + u * 3 + r * 1.1, root + u * (long_ - 1.4) + r * 1.45, root + u * long_ + r * 0.6, root + u * long_ - r * 0.6, root + u * (long_ - 1.4) - r * 1.45]
        back = [p + Vector((0, -0.9, 0)) for p in pts]
        mid = sum(pts + back, Vector()) / 12
        mb.face(pts, JADE if k % 2 else STONE, hint=(0, 1, 0))
        mb.face(back, STONE_D, hint=(0, -1, 0))
        for i in range(6):
            j = (i + 1) % 6
            mb.face([pts[i], pts[j], back[j], back[i]], STONE_D, away=mid)


def eyes(mb):
    # in the head's own space
    for s in (-1, 1):
        n, x, z = 10, s * 2.1, 6.1
        ring = [(x + 0.95 * math.cos(2 * math.pi * i / n), 4.22, z + 0.55 * math.sin(2 * math.pi * i / n)) for i in range(n)]
        mb.face(ring, "#FFE9A8", hint=(0, 1, 0))


def arm(mb):
    # the right one, origin in the shoulder; at rest its hand lies on the knee, 0.2 above the leg
    cut(mb, [(-3.4, -2.3, 2.3, -2.9, 2.9), (0.4, -2.4, 2.4, -3.1, 3.1), (2.0, -1.8, 1.6, -2.2, 2.2)], [STONE, STONE_L], bev=0.9)
    bar(mb, (0.1, -0.1, -2.6), (-0.2, 0.9, -8.6), 3.4, 3.4, STONE)
    cut(mb, [(-6.2, -2.0, 2.0, -1.5, 2.6), (-4.9, -2.0, 2.0, -1.7, 2.4)], GOLD, bev=0.7)
    bar(mb, (-0.2, -0.1, -8.6), (-3.2, 8.5, -8.5), 3.0, 2.8, STONE)
    hand(mb, -3.8, 9.3, -8.5, 1)


PARTS = [("SpleefTempleColossusBody", body), ("SpleefTempleColossusHead", head), ("SpleefTempleColossusEyes", eyes), ("SpleefTempleColossusArm", arm)]


def main():
    A.new_scene()
    out = []
    for key, fn in PARTS:
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
        tris, uv = F.check_mesh(ob)
        print("PART", key, "tris", tris, "uv", uv, flush=True)
        out.append((key, ob, None, None, None))
    F.export_all(out)
    A.finish(os.path.join(BASE, "ArtSource", "Maps", "SpleefTempleColossus.blend"))


if __name__ == "__main__":
    main()
