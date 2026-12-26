# -*- coding: utf-8 -*-
# the ring ship that turns near the crumble space station (SpleefMode.Map.SpaceStation.cs): an own design, a wheel of ten cabins on a braced rim,
# three spokes to a hub with a long nose, two shuttles docked on it, dishes and tanks
# run: blender -b --factory-startup --python ArtSource/Maps/_build/SpleefRingShip.py
# out: Assets/_Game/Art/Resources/Party/SpleefStationRingShip.fbx, ArtSource/Maps/SpleefRingShip.blend. The wheel lies in Blender's xy plane (Unity: turns about y)
import math, os, sys, random

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402
from mathutils import Vector  # noqa: E402

A = F.A
WHITE, HULL, HULL_D = "#E6E6EA", "#C9CDD2", "#9AA1A9"
GREY, GREY_D, DARK = "#8F979F", "#5A5F66", "#33373D"
GOLD, WARM, CYAN, GLASS = "#D9A441", "#FFE9A8", "#33F2FF", "#1E2E52"
R = 30.0
CABINS = 10


def pol(r, a, z=0.0):
    return Vector((r * math.cos(a), r * math.sin(a), z))


def block(mb, a, r0, r1, half, z0, z1, col, cap=None, bev=0.35):
    """a box on the wheel at angle a, its long edges cut: r0..r1 out from the middle, half its length along the rim"""
    u, t = Vector((math.cos(a), math.sin(a), 0)), Vector((-math.sin(a), math.cos(a), 0))
    prof = [(r0 + bev, z0), (r1 - bev, z0), (r1, z0 + bev), (r1, z1 - bev), (r1 - bev, z1), (r0 + bev, z1), (r0, z1 - bev), (r0, z0 + bev)]
    e0 = [u * r + t * -half + Vector((0, 0, z)) for r, z in prof]
    e1 = [u * r + t * half + Vector((0, 0, z)) for r, z in prof]
    mid = u * ((r0 + r1) / 2) + Vector((0, 0, (z0 + z1) / 2))
    for i in range(8):
        j = (i + 1) % 8
        mb.face([e0[i], e0[j], e1[j], e1[i]], col if i % 2 else HULL_D, away=mid)
    mb.face(e0, cap or GREY_D, hint=-t)
    mb.face(e1, cap or GREY_D, hint=t)


def tube(mb, p0, p1, w, col, n=4):
    p0, p1 = Vector(p0), Vector(p1)
    d = (p1 - p0).normalized()
    ref = Vector((0, 0, 1)) if abs(d.z) < 0.9 else Vector((1, 0, 0))
    a = d.cross(ref).normalized() * (w / 2)
    b = d.cross(a).normalized() * (w / 2)
    ring = lambda p: [p + a * math.cos(2 * math.pi * (i + 0.5) / n) * 1.2 + b * math.sin(2 * math.pi * (i + 0.5) / n) * 1.2 for i in range(n)]
    q0, q1, c = ring(p0), ring(p1), (p0 + p1) / 2
    for i in range(n):
        j = (i + 1) % n
        mb.face([q0[i], q0[j], q1[j], q1[i]], col, away=c)
    mb.face(q0, col, hint=-d)
    mb.face(q1, col, hint=d)


def shuttle(mb, base, turn, col):
    """a blunt lifting body, 9 long, nose along +x after the turn about z; base: its belly's middle"""
    c, s = math.cos(turn), math.sin(turn)
    at = lambda x, y, z: Vector((base.x + c * x - s * y, base.y + s * x + c * y, base.z + z))
    st = [(-4.5, 2.4, 0.3, 1.7), (-1.0, 2.7, 0.0, 2.2), (2.2, 1.9, 0.1, 1.9), (4.4, 0.7, 0.5, 1.0)]
    rings = [[at(x, -w, z0 + 0.5), at(x, -w * 0.7, z0), at(x, w * 0.7, z0), at(x, w, z0 + 0.5), at(x, w * 0.55, z1), at(x, -w * 0.55, z1)] for x, w, z0, z1 in st]
    for k in range(3):
        mid = sum(rings[k] + rings[k + 1], Vector()) / 12
        for i in range(6):
            j = (i + 1) % 6
            mb.face([rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]], DARK if i in (0, 1, 2) else (GLASS if k == 2 and i == 4 else col), away=mid)
    mb.face(rings[0], GREY_D, hint=(-c, -s, 0))
    mb.face(rings[-1], DARK, hint=(c, s, 0))
    for y in (-1.2, 1.2):
        tube(mb, at(-4.5, y, 1.0), at(-5.4, y, 1.0), 1.0, GREY_D, 8)
    for y in (-1, 1):
        mb.face([at(-4.4, y * 2.3, 0.7), at(-1.6, y * 2.5, 0.7), at(-3.6, y * 4.2, 1.5), at(-4.6, y * 4.2, 1.5)], col, hint=(0, 0, 1))
        mb.face([at(-4.4, y * 2.3, 0.66), at(-1.6, y * 2.5, 0.66), at(-3.6, y * 4.2, 1.46), at(-4.6, y * 4.2, 1.46)], DARK, hint=(0, 0, -1))


def ring_ship(mb):
    rnd = random.Random(8)
    for k in range(CABINS):
        a = 2 * math.pi * k / CABINS
        big = k % 5 != 2
        half = 5.6 if big else 4.2
        z0, z1 = (-2.6, 2.6) if big else (-2.0, 2.0)
        block(mb, a, R - 2.6, R + 2.8, half, z0, z1, WHITE if k % 2 else HULL, bev=0.8)
        u, t = Vector((math.cos(a), math.sin(a), 0)), Vector((-math.sin(a), math.cos(a), 0))
        # a raised pack on the outside, windows on the inside, vents on top
        block(mb, a, R + 2.7, R + 3.5, half * 0.62, z0 * 0.6, z1 * 0.6, GREY if k % 3 else GOLD, bev=0.25)
        for j in range(4):
            q = u * (R - 2.62) + t * (-half + 1.6 + j * (2 * half - 3.2) / 3)
            w, lit = 0.55, (k * 3 + j) % 4 != 1
            mb.face([q - t * w + Vector((0, 0, -0.45)), q + t * w + Vector((0, 0, -0.45)), q + t * w + Vector((0, 0, 0.55)), q - t * w + Vector((0, 0, 0.55))], WARM if lit else GLASS, hint=-u)
        for zz, h in ((z1 + 0.02, 1), (z0 - 0.02, -1)):
            for j in range(3):
                q = u * (R + 0.1) + t * (-half * 0.6 + j * half * 0.6)
                mb.face([q - t * 0.5 - u * 1.2 + Vector((0, 0, zz)), q + t * 0.5 - u * 1.2 + Vector((0, 0, zz)), q + t * 0.5 + u * 1.2 + Vector((0, 0, zz)), q - t * 0.5 + u * 1.2 + Vector((0, 0, zz))],
                        GREY_D if j != 1 else DARK, hint=(0, 0, h))
        # the neck to the next cabin: a tube in a cage
        b = 2 * math.pi * (k + 1) / CABINS
        p0, p1 = pol(R, a) + t * half, pol(R, b) - Vector((-math.sin(b), math.cos(b), 0)) * (5.6 if (k + 1) % CABINS % 5 != 2 else 4.2)
        tube(mb, p0, p1, 2.6, GREY, 8)
        for dz in (-1.7, 1.7):
            for dr in (-1.6, 1.6):
                off0, off1 = u * dr + Vector((0, 0, dz)), Vector((math.cos(b), math.sin(b), 0)) * dr + Vector((0, 0, dz))
                tube(mb, p0 + off0, p1 + off1, 0.35, GREY_D)
    for k in range(3):
        a = 2 * math.pi * k / 3 + math.pi / 2
        t = Vector((-math.sin(a), math.cos(a), 0))
        tube(mb, pol(5.0, a), pol(R - 2.4, a), 2.2, HULL, 8)
        for s in (-1, 1):
            tube(mb, pol(5.5, a) + t * s * 2.0, pol(R - 2.8, a) + t * s * 2.0, 0.32, GREY_D)
            for j in range(4):
                r0 = 8 + j * 5
                tube(mb, pol(r0, a) + t * s * 2.0, pol(r0 + 2.5, a) + t * s * 0.8, 0.25, GREY_D)
        for r0 in (10, 16, 22):
            block(mb, a, r0 - 0.5, r0 + 0.5, 1.7, -1.6, 1.6, GOLD if r0 == 16 else GREY, bev=0.4)
    # the hub, its nose and its tail
    prof = [(0.0, -9.0), (2.2, -9.0), (2.8, -8.0), (2.8, -5.0), (5.4, -3.6), (5.8, -2.6), (5.8, 2.6), (5.2, 3.8), (3.4, 4.6), (3.4, 10.0), (2.6, 11.0), (1.5, 11.4), (1.5, 13.0), (0.0, 13.0)]
    F.revolve(mb, prof, 16, [GREY_D, GREY_D, GREY, HULL_D, WHITE, HULL, HULL_D, WHITE, HULL, GREY_D, DARK, GOLD, DARK])
    for i in range(8):
        a = 2 * math.pi * i / 8 + 0.2
        q, t = pol(5.86, a), Vector((-math.sin(a), math.cos(a), 0))
        mb.face([q - t * 0.8 + Vector((0, 0, -0.5)), q + t * 0.8 + Vector((0, 0, -0.5)), q + t * 0.8 + Vector((0, 0, 0.7)), q - t * 0.8 + Vector((0, 0, 0.7))], WARM if i % 3 else CYAN, hint=(math.cos(a), math.sin(a), 0))
    for k in range(4):
        a = 2 * math.pi * k / 4 + 0.4
        F.cyl(mb, 4.0 * math.cos(a), 4.0 * math.sin(a), -8.4, -4.4, 1.25, 1.25, 8, GOLD if k % 2 else HULL, top=GREY_D)
        F.cyl(mb, 1.5 * math.cos(a), 1.5 * math.sin(a), -11.0, -8.8, 1.15, 0.5, 10, DARK, bcol=CYAN)
    # shuttles on the wheel's top, opposite each other, a dish on the third spoke
    for k, col in ((0, WHITE), (5, HULL)):
        a = 2 * math.pi * k / CABINS
        base = pol(R + 0.2, a, 3.6)
        F.cyl(mb, base.x, base.y, 2.4, 3.9, 1.1, 1.1, 10, GREY_D)
        shuttle(mb, base, a + math.pi / 2, col)
    m = pol(13, math.pi / 2)
    tube(mb, m + Vector((0, 0, 1)), m + Vector((0, 0, 4.2)), 0.4, GREY_D)
    F.revolve(mb, [(0.2, 4.0), (1.6, 4.4), (3.0, 5.6), (2.8, 5.65), (1.5, 4.65), (0.2, 4.3)], 14, [HULL_D, WHITE, GREY, HULL, HULL], cx=m.x, cy=m.y)


def main():
    A.new_scene()
    mb = A.MB()
    ring_ship(mb)
    ob = mb.build("SpleefStationRingShip")
    me = ob.data
    size = [max(v.co[i] for v in me.vertices) - min(v.co[i] for v in me.vertices) for i in range(3)]
    raw, c = F.fit(ob, tuple(size))
    tris, uv = F.check_mesh(ob)
    F.export_all([("SpleefStationRingShip", ob, tuple(size), raw, c)])
    A.finish(os.path.join(BASE, "ArtSource", "Maps", "SpleefRingShip.blend"))
    print("PART SpleefStationRingShip size", [round(v, 2) for v in size], "tris", tris, "uv", uv, flush=True)


if __name__ == "__main__":
    main()
