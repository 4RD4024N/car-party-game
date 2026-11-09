# -*- coding: utf-8 -*-
# LABIRENT map "Antik Tapinak" (docs/MapPlan.md 3.14): the chamber profile's new parts. The walls, blocks, floor, urns
# and statues stay the MazeTemple* parts of build_maze_number_themes.py.
# Code: Assets/_Game/Scripts/Runtime/Modes/Party/LabyrinthMode.MazeTempleDoor.cs, MazeTempleDoorRig.cs
# Usage: blender -b --factory-startup --python ArtSource/Maps/_build/MazeTempleDoor.py
# Out: Assets/_Game/Art/Resources/Party/MazeTempleDoor*.fbx, ArtSource/Maps/MazeTempleDoor.blend, ArtSource/Maps/_build/MazeTempleDoor_report.json
# dims (X, Y, Z) = Unity (x, z, y). Blender +X = Unity +X and Blender +Y = Unity +Z once ArenaKit has turned the model.
# The slab must stay within +-0.2 in X: when open it hides inside MazeTempleWall, whose masonry core is +-0.24 thick.
# The dial's arcs are the door clock of MazeTempleDoorRig (20 degrees a second, clockwise from +Y): change them together.
import bpy, math, os, sys, json
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402

A = F.A
b2, cyl = F.b2, F.cyl

# ---- palette cells
SS, SS2, SS3, SS4, JOINT = "d8d1be", "bdb5a2", "b5ad98", "a89f8c", "8c8578"
BASALT, BASALT_D, BASALT_L = "45454a", "2c2e33", "585c54"
GOLD, GOLD_L, BRONZE, BRONZE_D = "d9b226", "e8c547", "8a6a2e", "6e4a2a"
LAMP, EMBER, FLAME, FLAME_Y = "ffe27a", "ff591a", "ff731a", "fad940"
SUN, SUN_D, RED = "c9661a", "8c3d24", "cc1f1a"
LAPIS, LAPIS_D, TURQ, TURQ_L = "264cb2", "172438", "58a6b8", "22e6ff"
WATER, WATER_D, LILY, LOTUS = "4aa58e", "3380bf", "3e8a48", "f0b8c0"
WOOD, WOOD_D = "6a3a1c", "38261a"
WARN = "f5cc1a"


# ---- helpers
def relief(mb, s, y0, y1, z0, z1, d0, d1, col, top=None):
    # A raised piece on the slab's +X (s = 1) or -X (s = -1) face, from depth d0 to d1, without its hidden back.
    if s > 0:
        b2(mb, d0, d1, y0, y1, z0, z1, col, top=top, skip=("-x",))
    else:
        b2(mb, -d1, -d0, y0, y1, z0, z1, col, top=top, skip=("+x",))


def xdisc(mb, s, cy, cz, r, n, d0, d1, col, rot=0.0, side=None):
    # A disc on the slab's face (its axis along X), without its hidden back.
    pts = [(cy + r * math.cos(rot + 2 * math.pi * i / n), cz + r * math.sin(rot + 2 * math.pi * i / n)) for i in range(n)]
    x0, x1 = s * d0, s * d1
    c = Vector((s * (d0 + d1) / 2, cy, cz))
    mb.face([Vector((x1, y, z)) for y, z in pts], col, away=c)
    for i in range(n):
        a, b = pts[i], pts[(i + 1) % n]
        mb.face([Vector((x0, a[0], a[1])), Vector((x0, b[0], b[1])), Vector((x1, b[0], b[1])), Vector((x1, a[0], a[1]))], side or col, away=c)


def xray(mb, s, cy, cz, ang, r0, r1, w0, d0, d1, col):
    # A tapering ray on the slab's face, pointing out from (cy, cz).
    ux, uz = math.cos(ang), math.sin(ang)
    px, pz = -uz, ux
    pts = [(cy + ux * r0 + px * w0, cz + uz * r0 + pz * w0), (cy + ux * r1, cz + uz * r1), (cy + ux * r0 - px * w0, cz + uz * r0 - pz * w0)]
    x0, x1 = s * d0, s * d1
    c = Vector((s * (d0 + d1) / 2, cy + ux * (r0 + r1) / 2, cz + uz * (r0 + r1) / 2))
    mb.face([Vector((x1, y, z)) for y, z in pts], col, away=c)
    for i in range(3):
        a, b = pts[i], pts[(i + 1) % 3]
        mb.face([Vector((x0, a[0], a[1])), Vector((x0, b[0], b[1])), Vector((x1, b[0], b[1])), Vector((x1, a[0], a[1]))], col, away=c)


def arc(mb, a0, a1, r0, r1, z0, z1, col, seg_deg=10.0):
    # A ring segment lying flat; angles in degrees, clockwise from +Y as on a clock seen from above (+Z).
    n = max(1, int(round((a1 - a0) / seg_deg)))
    ang = [math.radians(a0 + (a1 - a0) * i / n) for i in range(n + 1)]
    pt = lambda r, t: (r * math.sin(t), r * math.cos(t))
    mid = math.radians((a0 + a1) / 2)
    for i in range(n):
        t0, t1 = ang[i], ang[i + 1]
        p = [pt(r0, t0), pt(r1, t0), pt(r1, t1), pt(r0, t1)]
        tm = (t0 + t1) / 2
        cx, cy = pt((r0 + r1) / 2, tm)
        c = Vector((cx, cy, z0))
        mb.face([Vector((x, y, z1)) for x, y in p], col, away=c)
        mb.face([Vector((p[1][0], p[1][1], z0)), Vector((p[2][0], p[2][1], z0)), Vector((p[2][0], p[2][1], z1)), Vector((p[1][0], p[1][1], z1))], col, away=c)
        mb.face([Vector((p[0][0], p[0][1], z0)), Vector((p[3][0], p[3][1], z0)), Vector((p[3][0], p[3][1], z1)), Vector((p[0][0], p[0][1], z1))], col, away=c)
    cx, cy = pt((r0 + r1) / 2, mid)
    c = Vector((cx, cy, (z0 + z1) / 2))
    for t in (ang[0], ang[-1]):
        a, b = pt(r0, t), pt(r1, t)
        mb.face([Vector((a[0], a[1], z0)), Vector((b[0], b[1], z0)), Vector((b[0], b[1], z1)), Vector((a[0], a[1], z1))], col, away=c)


# ---- the sliding stone door: dark basalt among the sandstone, its emblem says which of the two door sets it is
def slab(mb, accent, accent_d, light, emblem):
    b2(mb, -0.14, 0.14, -3.6, 3.6, 0, 13.1, BASALT, skip=("-z", "+z"))
    for s in (1, -1):
        # foot, and the coloured warning course above it
        relief(mb, s, -3.5, 3.5, 0, 0.8, 0.14, 0.2, BASALT_D, top=JOINT)
        relief(mb, s, -3.5, 3.5, 1.2, 1.7, 0.14, 0.18, accent, top=GOLD)
        for i in range(7):
            y = -2.4 + i * 0.8
            relief(mb, s, y - 0.17, y + 0.17, 1.28, 1.62, 0.18, 0.195, accent_d)
        # stiles and rails round the panel
        for y0, y1 in ((-2.8, -2.45), (2.45, 2.8)):
            relief(mb, s, y0, y1, 1.7, 9.6, 0.14, 0.17, BASALT_L)
        relief(mb, s, -3.5, 3.5, 9.6, 10.1, 0.14, 0.18, accent, top=GOLD)
        # vertical grooves down the panel, the emblem's field between them
        for y in (-2.1, -1.75, 1.75, 2.1):
            relief(mb, s, y - 0.05, y + 0.05, 1.7, 9.6, 0.14, 0.155, BASALT_D)
        # the emblem
        cy, cz = 0.0, 5.7
        if emblem == "sun":
            for i in range(12):
                ang = 2 * math.pi * i / 12
                xray(mb, s, cy, cz, ang, 1.02, 1.72 if i % 2 == 0 else 1.42, 0.2, 0.14, 0.158, GOLD if i % 2 == 0 else accent)
            xdisc(mb, s, cy, cz, 1.05, 12, 0.14, 0.17, accent)
            xdisc(mb, s, cy, cz, 0.72, 12, 0.17, 0.2, LAMP, side=GOLD)
        else:
            # the eye: a lapis almond, a turquoise ring, a bright pupil, a tear line below
            xray(mb, s, cy - 0.5, cz, 0.0, 0.0, 2.1, 0.92, 0.14, 0.16, accent)
            xray(mb, s, cy + 0.5, cz, math.pi, 0.0, 2.1, 0.92, 0.14, 0.152, accent)
            xdisc(mb, s, cy, cz, 0.8, 10, 0.16, 0.18, light, side=GOLD)
            xdisc(mb, s, cy, cz, 0.42, 10, 0.18, 0.2, accent_d)
            relief(mb, s, -0.12, 0.12, 3.05, 4.5, 0.14, 0.158, light)
            relief(mb, s, -0.3, 0.3, 2.75, 3.05, 0.14, 0.158, GOLD)
            relief(mb, s, -1.25, 1.25, 7.0, 7.12, 0.14, 0.158, GOLD)
        # two bright studs low on the panel
        for y in (-1.3, 1.3):
            xdisc(mb, s, y, 2.4, 0.2, 6, 0.14, 0.185, light, side=GOLD)
        # glyph squares in the band above the emblem
        for i in range(6):
            y = -1.25 + i * 0.5
            relief(mb, s, y - 0.14, y + 0.14, 8.2, 8.75, 0.14, 0.16, GOLD if i % 2 == 0 else accent)
    # the heavy cap, out of the car's sight but not of the far walls
    b2(mb, -0.2, 0.2, -3.6, 3.6, 13.1, 13.5, BASALT_L, top=BASALT, skip=("-z", "+y", "-y"))


def slab_a(mb):
    slab(mb, SUN, SUN_D, EMBER, "sun")


def slab_b(mb):
    slab(mb, LAPIS, LAPIS_D, TURQ_L, "eye")


# ---- the door post: the jamb the slab runs through
def post(mb):
    b2(mb, -0.65, 0.65, -0.65, 0.65, 0, 0.5, BASALT, top=SS3, skip=("-z",))
    b2(mb, -0.6, 0.6, -0.6, 0.6, 0.5, 0.95, SS3, top=SS2, skip=("-z",))
    b2(mb, -0.52, 0.52, -0.52, 0.52, 0.95, 12.5, SS2, skip=("-z", "+z"))
    for (nx, ny) in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        def band(u0, u1, z0, z1, d, col, top=None):
            # On the side (nx, ny): u runs along the face, d stands out of the shaft.
            if nx:
                x0, x1 = sorted((nx * 0.52, nx * (0.52 + d)))
                skip = ("-x",) if nx > 0 else ("+x",)
                b2(mb, x0, x1, u0, u1, z0, z1, col, top=top, skip=skip)
            else:
                y0, y1 = sorted((ny * 0.52, ny * (0.52 + d)))
                skip = ("-y",) if ny > 0 else ("+y",)
                b2(mb, u0, u1, y0, y1, z0, z1, col, top=top, skip=skip)
        band(-0.52, 0.52, 2.6, 2.95, 0.05, BASALT_D, top=GOLD)
        band(-0.52, 0.52, 7.9, 8.25, 0.05, BASALT_D, top=GOLD)
        # the lit niche between them
        band(-0.26, 0.26, 4.3, 6.1, 0.03, BASALT_D)
        band(-0.13, 0.13, 4.5, 5.5, 0.06, FLAME)
        band(-0.06, 0.06, 4.7, 5.25, 0.08, LAMP)
        band(-0.3, 0.3, 4.05, 4.3, 0.09, GOLD_L, top=GOLD)
    b2(mb, -0.6, 0.6, -0.6, 0.6, 12.5, 13.1, SS3, top=SS2, skip=("-z",))
    b2(mb, -0.65, 0.65, -0.65, 0.65, 13.1, 13.5, SS, top=SS2, skip=("-z",))
    b2(mb, -0.45, 0.45, -0.45, 0.45, 13.5, 14.4, SS3, top=GOLD, skip=("-z",))


# ---- the threshold under a door, its groove and two bronze strips (the warning glows lie over the strips in code)
def sill(mb):
    b2(mb, -0.9, 0.9, -2.85, 2.85, 0, 0.03, SS4, top=SS3, skip=("-z",))
    b2(mb, -0.3, 0.3, -2.85, 2.85, 0.03, 0.05, BASALT_D, top=BASALT_D, skip=("-z",))
    for s in (1, -1):
        x0, x1 = sorted((s * 0.6, s * 0.75))
        b2(mb, x0, x1, -2.7, 2.7, 0.03, 0.05, BRONZE, top=GOLD, skip=("-z",))


# ---- the door clock, inlaid in a chamber's floor: one turn of the needle is one door cycle
def dial(mb):
    cyl(mb, 0, 0, 0, 0.02, 3.2, 3.2, 24, BASALT_D, top=BASALT, bottom=False)
    arc(mb, 0, 360, 2.98, 3.2, 0.02, 0.045, GOLD)
    # door set A shut (the sun), door set B shut (the eye), and the warning before each
    arc(mb, 200, 320, 2.1, 2.9, 0.02, 0.035, SUN)
    arc(mb, 20, 140, 2.1, 2.9, 0.02, 0.035, LAPIS)
    arc(mb, 160, 200, 2.1, 2.9, 0.02, 0.035, WARN)
    arc(mb, 340, 380, 2.1, 2.9, 0.02, 0.035, WARN)
    # the open stretches stay plain stone, a tick for every two seconds
    for i in range(9):
        t = 40.0 * i
        arc(mb, t - 2.5, t + 2.5, 1.72, 2.02, 0.02, 0.035, GOLD_L, seg_deg=5.0)
    arc(mb, 0, 360, 1.05, 1.22, 0.02, 0.04, SS2)
    for i in range(12):
        t = 30.0 * i
        arc(mb, t - 6, t + 6, 0.72, 1.0, 0.02, 0.032, GOLD, seg_deg=12.0)
    cyl(mb, 0, 0, 0.02, 0.06, 0.6, 0.5, 10, GOLD, top=LAMP, bottom=False)


def needle(mb):
    # Pointing +Y; the counterweight behind makes the box's middle the pivot.
    b2(mb, -0.12, 0.12, -2.1, 1.6, 0, 0.03, GOLD_L, top=LAMP, skip=("-z",))
    c = Vector((0, 2.0, 0.0))
    pts = [(-0.3, 1.6), (0.3, 1.6), (0.0, 2.8)]
    mb.face([Vector((x, y, 0.03)) for x, y in pts], RED, away=c)
    for i in range(3):
        a, b = pts[i], pts[(i + 1) % 3]
        mb.face([Vector((a[0], a[1], 0)), Vector((b[0], b[1], 0)), Vector((b[0], b[1], 0.03)), Vector((a[0], a[1], 0.03))], RED, away=c)
    cyl(mb, 0, -2.45, 0, 0.03, 0.35, 0.35, 8, BRONZE, top=GOLD, bottom=False)


# ---- the brazier in the middle of a chamber, its flame a separate part (it flickers)
def brazier(mb):
    cyl(mb, 0, 0, 0, 0.22, 0.95, 0.72, 8, BASALT_D, top=BASALT, bottom=False)
    cyl(mb, 0, 0, 0.22, 1.3, 0.34, 0.26, 8, BRONZE_D, bottom=False, top=BRONZE)
    cyl(mb, 0, 0, 1.3, 1.55, 0.3, 0.55, 8, BRONZE, bottom=False, top=BRONZE)
    cyl(mb, 0, 0, 1.55, 2.08, 0.55, 1.0, 8, BRONZE, top=BRONZE_D, bottom=False)
    cyl(mb, 0, 0, 2.08, 2.24, 1.0, 1.0, 8, GOLD, top=BRONZE_D, bottom=False)
    cyl(mb, 0, 0, 2.24, 2.4, 0.8, 0.64, 8, EMBER, top=FLAME, bottom=False)
    for i in range(8):
        t = math.pi / 4 * i + math.pi / 8
        x, y = 0.97 * math.cos(t), 0.97 * math.sin(t)
        b2(mb, x - 0.05, x + 0.05, y - 0.05, y + 0.05, 2.24, 2.34, GOLD_L, skip=("-z",))


def flame(mb):
    cyl(mb, 0, 0, 0, 0.1, 0.5, 0.42, 8, EMBER, top=FLAME, bottom=False)
    cyl(mb, 0, 0, 0.1, 1.4, 0.34, 0.02, 6, FLAME_Y, top=LAMP, bottom=False, rot=0.3)
    for i in range(3):
        t = 2 * math.pi * i / 3 + 0.4
        x, y = 0.17 * math.cos(t), 0.17 * math.sin(t)
        cyl(mb, x, y, 0.1, 1.0 - 0.14 * i, 0.3, 0.02, 5, FLAME if i != 1 else EMBER, top=FLAME_Y, bottom=False, rot=t)


# ---- the sacred pool: flat, driven through (no collider)
def pool(mb):
    b2(mb, -3.5, 3.5, -3.5, 3.5, 0, 0.03, WATER, top=WATER, skip=("-z", "+x", "-x", "+y", "-y"))
    b2(mb, -2.3, 2.3, -2.3, 2.3, 0.03, 0.036, WATER_D, top=WATER_D, skip=("-z",))
    b2(mb, -4, 4, 3.5, 4, 0, 0.08, SS3, top=SS, skip=("-z",))
    b2(mb, -4, 4, -4, -3.5, 0, 0.08, SS3, top=SS, skip=("-z",))
    b2(mb, 3.5, 4, -3.5, 3.5, 0, 0.08, SS3, top=SS, skip=("-z", "+y", "-y"))
    b2(mb, -4, -3.5, -3.5, 3.5, 0, 0.08, SS3, top=SS, skip=("-z", "+y", "-y"))
    for x, y in ((-3.3, -3.3), (3.3, -3.3), (-3.3, 3.3), (3.3, 3.3)):
        cyl(mb, x, y, 0.03, 0.05, 0.16, 0.16, 6, GOLD, top=LAMP, bottom=False)
    for i, (x, y, r) in enumerate(((-1.5, 0.6, 0.62), (0.9, -1.2, 0.72), (1.3, 1.4, 0.5), (-0.5, -0.4, 0.45), (-2.8, -2.7, 0.42), (2.8, 2.6, 0.42))):
        z0 = 0.04 + 0.002 * i
        cyl(mb, x, y, z0, z0 + 0.008, r, r, 8, LILY, top=LILY, bottom=False, rot=i * 0.7)
        cyl(mb, x, y, z0 + 0.008, z0 + 0.026, 0.2, 0.08, 6, LOTUS, top=LAMP, bottom=False)


# ---- the treasure left in a blind alcove
def treasure(mb):
    cyl(mb, 0, 0, 0, 0.5, 1.3, 0.6, 8, GOLD, top=GOLD_L, bottom=False)
    cyl(mb, -0.2, 0.1, 0.5, 0.86, 0.72, 0.25, 7, GOLD_L, top=LAMP, bottom=False)
    # the chest, its lid open behind it
    b2(mb, 0.1, 1.05, -0.95, 0.1, 0.22, 0.86, WOOD, top=WOOD_D, skip=("-z",))
    b2(mb, 0.06, 1.09, -0.62, -0.5, 0.22, 0.9, GOLD, top=GOLD_L, skip=("-z",))
    b2(mb, 0.1, 1.05, 0.1, 0.24, 0.86, 1.2, WOOD_D, top=GOLD, skip=("-z",))
    for x, y, c in ((-0.9, 0.5, TURQ_L), (-0.5, -0.8, RED), (0.5, 0.75, LAPIS), (-0.1, 0.95, RED), (0.7, -1.05, TURQ_L)):
        cyl(mb, x, y, 0.1, 0.5, 0.17, 0.05, 5, c, top=LAMP, bottom=False)


PARTS = [
    ("MazeTempleDoorSlabA", slab_a, (0.4, 7.2, 13.5), 1500),
    ("MazeTempleDoorSlabB", slab_b, (0.4, 7.2, 13.5), 1500),
    ("MazeTempleDoorPost", post, (1.3, 1.3, 14.4), 700),
    ("MazeTempleDoorSill", sill, (1.8, 5.7, 0.05), 120),
    ("MazeTempleDoorDial", dial, (6.4, 6.4, 0.06), 1500),
    ("MazeTempleDoorNeedle", needle, (0.7, 5.6, 0.03), 80),
    ("MazeTempleDoorBrazier", brazier, (2.0, 2.0, 2.4), 500),
    ("MazeTempleDoorFlame", flame, (1.0, 1.0, 1.4), 150),
    ("MazeTempleDoorPool", pool, (8.0, 8.0, 0.08), 400),
    ("MazeTempleDoorTreasure", treasure, (2.6, 2.6, 1.2), 400),
]

OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "MazeTempleDoor.blend")
OUT_REPORT = os.path.join(HERE, "MazeTempleDoor_report.json")


def main():
    A.new_scene()
    objs = []
    for key, fn, dims, _ in PARTS:
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
        raw, rc = F.fit(ob, dims)
        objs.append((key, ob, dims, raw, rc))
    x = 0.0
    for key, ob, dims, raw, rc in objs:
        x += dims[0] / 2
        ob.location = (x, 0, dims[2] / 2)
        x += dims[0] / 2 + 4
    A.finish(OUT_BLEND)
    F.export_all(objs)
    rep, bad = [], 0
    limits = {p[0]: p[3] for p in PARTS}
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        off = max(abs(raw[i] - dims[i]) / max(dims[i], 1e-6) for i in range(3))
        flag_ = "" if off <= 0.03 and tris <= limits[key] and uv_ok else " <<<"
        bad += 1 if flag_ else 0
        rep.append({"key": key, "target": [round(v, 3) for v in dims], "raw": [round(v, 3) for v in raw], "center": [round(v, 3) for v in rc],
                    "tris": tris, "uv_in_cells": uv_ok})
        print("PART", key, "raw", [round(v, 3) for v in raw], "dims", [round(v, 3) for v in dims], "tris", tris, flag_, flush=True)
    print("PARTS_FLAGGED", bad, flush=True)
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)


if __name__ == "__main__":
    main()
