# -*- coding: utf-8 -*-
# PartyMapLife.py - far and moving things for the party arenas: honey running down the hive's walls, a freighter and a satellite passing the station.
# Run: blender -b --factory-startup --python ArtSource/Maps/_build/PartyMapLife.py
# Writes Assets/_Game/Art/Resources/Party/{NumberHiveFall,SpleefStationFreighter,SpleefStationSatellite}.fbx and PartyMapLife_report.json
# Blender (x, y, z) is Unity (x, z, height); fronts build towards +Y (Unity local +Z).
import bpy, bmesh, math, os, sys, json

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402
A = F.A

HONEY = "#FFA81F"
HULL, HULL_D, STEEL, DARK, AMBER, BLUE = "#D8DCE0", "#8E969E", "#6B7580", "#2B2E33", "#E8B030", "#24406B"


def smooth(a, b, t):
    t = max(0.0, min(1.0, (t - a) / (b - a)))
    return t * t * (3 - 2 * t)


def fall(mb):
    """Honey down a wall, 46 high: wide where it wells out, narrow and roped on the way, a mound where it lands. Open at the back."""
    H, nx, nz = 46.0, 20, 24

    def at(i, k):
        u = 2.0 * i / nx - 1.0
        t = k / nz                      # 0 at the foot
        z = H * t ** 1.25               # rows closer together in the mound
        h = z / H
        half = 2.1 + 2.4 * smooth(0.72, 1.0, h) + 3.6 * (1 - smooth(0.0, 0.12, h)) + 0.35 * math.sin(h * 11.0)
        ropes = 0.72 + 0.28 * abs(math.cos(u * math.pi * 1.5 + 0.5 * math.sin(h * 6.0)))
        deep = 1.5 + 3.4 * (1 - smooth(0.0, 0.1, h)) + 0.9 * smooth(0.85, 0.96, h)
        y = deep * ropes * math.sqrt(max(0.0, 1.0 - u * u))
        if k == nz:
            y *= 0.25
        return (u * half + 0.5 * math.sin(h * 5.0), y, z)

    for i in range(nx):
        for k in range(nz):
            a, b, c, d = at(i, k), at(i + 1, k), at(i + 1, k + 1), at(i, k + 1)
            mb.face([a, b, c, d], HONEY, hint=((a[0] + b[0]) * 0.05, 1.0, 0.1))


def ring(mb, y0, y1, r0, r1, n, col, cx=0.0, cz=0.0):
    for i in range(n):
        a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        mb.face([(cx + r0 * math.cos(a0), y0, cz + r0 * math.sin(a0)), (cx + r0 * math.cos(a1), y0, cz + r0 * math.sin(a1)),
                 (cx + r1 * math.cos(a1), y1, cz + r1 * math.sin(a1)), (cx + r1 * math.cos(a0), y1, cz + r1 * math.sin(a0))], col,
                away=(cx, (y0 + y1) / 2 - (r0 - r1) * 0.01, cz))


def lid(mb, y, r, n, col, way, cx=0.0, cz=0.0):
    mb.face([(cx + r * math.cos(2 * math.pi * i / n), y, cz + r * math.sin(2 * math.pi * i / n)) for i in range(n)], col, hint=(0, way, 0))


def freighter(mb):
    """60 long, nose to +Y: a spine with cargo boxes either side, a blunt cab, four engine bells."""
    mb.box(-1.6, 1.6, -22, 18, -1.6, 1.6, STEEL)
    for k in range(4):
        y = -18 + k * 9.0
        for sx in (-1, 1):
            col = (AMBER, HULL, BLUE, HULL)[(k + (sx > 0) * 2) % 4]
            mb.box(sx * 1.9, sx * 7.4, y, y + 8.0, -3.4, 3.4, col)
        mb.box(-7.8, 7.8, y + 8.15, y + 8.85, -3.8, 3.8, HULL_D)
    prof = [(18, 5.4), (24, 5.6), (28, 4.0), (30.5, 1.8)]
    for (y0, r0), (y1, r1) in zip(prof, prof[1:]):
        ring(mb, y0, y1, r0, r1, 8, HULL if y0 != 24 else DARK)
    lid(mb, 30.5, 1.8, 8, HULL, 1)
    lid(mb, 18, 5.4, 8, HULL_D, -1)
    mb.box(-6.4, 6.4, -27, -22, -4.6, 4.6, HULL_D)
    for sx in (-3.2, 3.2):
        for sz in (-2.3, 2.3):
            ring(mb, -27, -30, 1.1, 1.9, 8, DARK, sx, sz)
            lid(mb, -29.4, 1.7, 8, "#BFF3FF", -1, sx, sz)
    mb.box(-0.5, 0.5, 2, 6, 3.9, 9.5, STEEL)
    mb.box(-3.0, 3.0, 3, 5, 9.5, 10.1, HULL)


def satellite(mb):
    """24 across its two wings: a boxy body, a dish to +Y."""
    mb.box(-1.6, 1.6, -2.2, 2.2, -1.6, 1.6, AMBER)
    mb.box(-1.75, 1.75, -0.4, 0.4, -1.75, 1.75, HULL)
    for sx in (-1, 1):
        mb.box(sx * 1.75, sx * 3.4, -0.15, 0.15, -0.15, 0.15, STEEL)
        for k in range(3):
            x = 3.4 + k * 2.9
            mb.box(sx * x, sx * (x + 2.7), -0.1, 0.1, -2.1, 2.1, BLUE)
    ring(mb, 2.2, 3.4, 0.5, 2.3, 10, HULL)
    lid(mb, 2.9, 1.4, 10, HULL_D, 1)
    mb.box(-0.12, 0.12, 2.9, 5.0, -0.12, 0.12, STEEL)


PARTS = [("NumberHiveFall", fall, True), ("SpleefStationFreighter", freighter, False), ("SpleefStationSatellite", satellite, False)]


def main():
    A.new_scene()
    objs, rep = [], []
    for key, fn, soft in PARTS:
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
        bm = bmesh.new()
        bm.from_mesh(ob.data)
        bmesh.ops.triangulate(bm, faces=bm.faces[:])
        bm.to_mesh(ob.data)
        bm.free()
        me = ob.data
        if soft:
            for p in me.polygons:
                p.use_smooth = True
        dims = tuple(max(v.co[i] for v in me.vertices) - min(v.co[i] for v in me.vertices) for i in range(3))
        raw, rc = F.fit(ob, dims)
        objs.append((key, ob, dims, raw, rc))
        rep.append({"key": key, "dims": [round(v, 3) for v in dims], "tris": len(me.polygons)})
    F.export_all(objs)
    with open(os.path.join(HERE, "PartyMapLife_report.json"), "w", encoding="utf-8") as f:
        json.dump({"parts": rep}, f, indent=1)
    print("REPORT", rep)


if __name__ == "__main__":
    main()
