# -*- coding: utf-8 -*-
# NumberHive.py - SAYI KAPMACA: "Ari Kovani". Inside a giant beehive: wax walls, hanging combs, a honey pool, bees.
# Run: blender -b --factory-startup --python ArtSource/Maps/_build/NumberHive.py
# Writes Assets/_Game/Art/Resources/Party/NumberHive*.fbx, ArtSource/Maps/NumberHive.blend, ArtSource/Maps/_build/NumberHive_report.json
#
# Blender (x, y, z) arrives in Unity as (x, z, height) through ArenaKit's half turn. The hexagons of the cell, pool and
# dome have their points on Blender Y (Unity Z), their flats on X: the same way round as the floor's brick rows and the
# chamber in NumberFloorMode.NumberHive.cs. A wall panel's face looks to -X, its length runs along Y.
# Nothing has a bottom face where it is not seen from below; relief is real geometry, so no two faces share a plane.
import bpy, bmesh, math, os, sys, json, random

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402

A = F.A
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "NumberHive.blend")
OUT_REPORT = os.path.join(HERE, "NumberHive_report.json")

# Palette cells only. Smooth painted surfaces for wax and honey, so nothing wears planks.
WAX, WAX_D, WAX_DD = "#E0B030", "#B58A20", "#8A4A24"
WAX_PALE, WAX_CAP = "#F3E3A0", "#E8C547"
HONEY, HONEY_L, HONEY_D = "#FFA81F", "#FFCC33", "#C9661A"
HONEY_M, HONEY_Y = "#D9731A", "#F5CC1A"
PLATE, DARK, DARKEST = "#69391C", "#4C2B1A", "#4A4034"
BLACK, WING = "#18181A", "#BFF3FF"
SQ3 = math.sqrt(3.0)


def hex_pts(cx, cy, flat):
    """A hexagon flat across X (flat to flat), its points on Y, counter-clockwise from the top point."""
    r = flat / SQ3
    return [(cx + r * math.cos(math.pi / 2 + i * math.pi / 3), cy + r * math.sin(math.pi / 2 + i * math.pi / 3)) for i in range(6)]


def lathe_z(mb, prof, n, cols, rot=0.0):
    """Round the Z axis: prof (r, z) from bottom to top, cols one per segment; normals point away from the axis."""
    for k in range(len(prof) - 1):
        (r0, z0), (r1, z1) = prof[k], prof[k + 1]
        col = cols[min(k, len(cols) - 1)]
        for i in range(n):
            a0, a1 = rot + 2 * math.pi * i / n, rot + 2 * math.pi * (i + 1) / n
            mid = (a0 + a1) / 2
            # Outward and, where the profile closes off, up or down: the side the solid's outside is on.
            dz = z1 - z0
            dr = r1 - r0
            hint = (math.cos(mid) * dz, math.sin(mid) * dz, -dr)
            mb.face([(r0 * math.cos(a0), r0 * math.sin(a0), z0), (r0 * math.cos(a1), r0 * math.sin(a1), z0),
                     (r1 * math.cos(a1), r1 * math.sin(a1), z1), (r1 * math.cos(a0), r1 * math.sin(a0), z1)], col, hint=hint)


def lathe_y(mb, rings, n=8, z=0.0):
    """Along Y: rings (y, rx, rz, colour) from the front; each segment takes its front ring's colour."""
    for k in range(len(rings) - 1):
        y0, rx0, rz0, col = rings[k]
        y1, rx1, rz1, _ = rings[k + 1]
        for i in range(n):
            a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            quad = [(rx0 * math.cos(a0), y0, z + rz0 * math.sin(a0)), (rx0 * math.cos(a1), y0, z + rz0 * math.sin(a1)),
                    (rx1 * math.cos(a1), y1, z + rz1 * math.sin(a1)), (rx1 * math.cos(a0), y1, z + rz1 * math.sin(a0))]
            mb.face(quad, col, away=(0, (y0 + y1) / 2, z))


def ellipsoid(mb, c, r, col, nlat=4, nlon=6):
    rings = []
    for i in range(1, nlat):
        a = math.pi * i / nlat - math.pi / 2
        rings.append([(c[0] + r[0] * math.cos(a) * math.cos(2 * math.pi * j / nlon),
                       c[1] + r[1] * math.cos(a) * math.sin(2 * math.pi * j / nlon),
                       c[2] + r[2] * math.sin(a)) for j in range(nlon)])
    bot, top = (c[0], c[1], c[2] - r[2]), (c[0], c[1], c[2] + r[2])
    for j in range(nlon):
        k = (j + 1) % nlon
        mb.face([bot, rings[0][k], rings[0][j]], col, away=c)
        mb.face([top, rings[-1][j], rings[-1][k]], col, away=c)
        for i in range(len(rings) - 1):
            mb.face([rings[i][j], rings[i][k], rings[i + 1][k], rings[i + 1][j]], col, away=c)


def clip_axis(poly, axis, value, keep_above):
    """Sutherland-Hodgman against one axis plane, on 3D points."""
    out = []
    for i, p in enumerate(poly):
        q = poly[(i + 1) % len(poly)]
        sp = p[axis] - value if keep_above else value - p[axis]
        sq = q[axis] - value if keep_above else value - q[axis]
        if sp >= 0:
            out.append(p)
        if (sp >= 0) != (sq >= 0):
            t = sp / (sp - sq)
            out.append(tuple(p[c] + (q[c] - p[c]) * t for c in range(3)))
    return out


# ---------------- The cell: a wax cap, hexagonal, its dark plate carrying the number ----------------
CELL_FLAT, CELL_LONG = 5.32, 5.32 * 2.0 / SQ3


def cell(mb):
    # From the middle out: the sunken plate, up its wall to the wax rim (the model's top, the collider's top), down the
    # outer bevel, the side, and in to a closed bottom (seen falling away and through the holes next to it).
    prof = [(4.20, -0.05, PLATE), (4.50, 0.0, WAX_D), (5.08, 0.0, WAX), (5.32, -0.07, WAX_D), (5.32, -0.70, HONEY_D), (4.50, -1.0, WAX_DD)]
    rings = [([(x, y, z) for x, y in hex_pts(0, 0, flat)], col) for flat, z, col in prof]
    mb.face(rings[0][0], PLATE, hint=(0, 0, 1))
    # Which way each ring faces: (share of outward, share of up).
    facing = [(-1.0, 1.0), (0.0, 1.0), (1.0, 1.0), (1.0, 0.0), (1.0, -1.0)]
    for k in range(len(rings) - 1):
        a, b = rings[k][0], rings[k + 1][0]
        col = rings[k + 1][1]
        out, up = facing[k]
        for i in range(6):
            j = (i + 1) % 6
            mid = ((a[i][0] + a[j][0]) / 2, (a[i][1] + a[j][1]) / 2)
            mb.face([a[i], a[j], b[j], b[i]], col, hint=(mid[0] * out, mid[1] * out, up * 3.0))
    mb.face(rings[-1][0], WAX_DD, hint=(0, 0, -1))


# ---------------- The wall: a panel of comb, looking to -X, its row ends made to meet the next panel's ----------------
WALL_LEN, WALL_H, WALL_DEEP, WALL_BACK = 35.8, 60.0, 1.6, 1.7
WALL_CW = WALL_LEN / 5.0
WALL_R = WALL_CW / SQ3


def wall(seed):
    def build(mb):
        rnd = random.Random(seed)
        trickles = 0
        row = 0
        z = -WALL_R
        while z < WALL_H + WALL_R:
            odd = row % 2 == 1
            count = 6 if odd else 5
            for c in range(count):
                y = -WALL_LEN / 2 + (c * WALL_CW if odd else (c + 0.5) * WALL_CW)
                outer = [(0.0, y + px, z + pz) for px, pz in hex_pts(0, 0, WALL_CW)]
                if odd and c in (0, count - 1):
                    # Half a cell at the end of the panel: flat wax that meets the next panel's half (no open recess at
                    # the seam, no end wall inside a cell).
                    poly = clip_axis(outer, 1, -WALL_LEN / 2, True)
                    poly = clip_axis(poly, 1, WALL_LEN / 2, False)
                    poly = clip_axis(poly, 2, 0.0, True)
                    poly = clip_axis(poly, 2, WALL_H, False)
                    if len(poly) >= 3:
                        mb.face(poly, WAX_CAP, hint=(-1, 0, 0))
                    continue
                pick = rnd.random()
                if pick < 0.42:
                    deep, back, rim = WALL_DEEP, rnd.choice((DARK, PLATE, DARKEST)), WAX
                elif pick < 0.70:
                    deep, back, rim = 1.0, rnd.choice((HONEY, HONEY_M, HONEY_L)), WAX_D
                else:
                    deep, back, rim = 0.28, rnd.choice((WAX_CAP, WAX_PALE, WAX)), WAX
                inner = [(deep, y + px, z + pz) for px, pz in hex_pts(0, 0, WALL_CW * 0.8)]
                for i in range(6):
                    j = (i + 1) % 6
                    quad = [outer[i], outer[j], inner[j], inner[i]]
                    quad = clip_axis(clip_axis(quad, 2, 0.0, True), 2, WALL_H, False)
                    if len(quad) >= 3:
                        mb.face(quad, rim, hint=(-1, 0, 0))
                back_poly = clip_axis(clip_axis(inner, 2, 0.0, True), 2, WALL_H, False)
                if len(back_poly) >= 3:
                    mb.face(back_poly, back, hint=(-1, 0, 0))
                # Honey over the lip of a full cell, running down the wax.
                if deep == 1.0 and rnd.random() < 0.7 and z > 8:
                    k = trickles % 5
                    trickles += 1
                    x = -0.04 - 0.004 * k
                    w = 0.45 + rnd.random() * 0.35
                    top = z - WALL_R * 0.72
                    low = top - (3.0 + rnd.random() * 5.0)
                    yy = y + rnd.uniform(-1.2, 1.2)
                    run = [(x, yy - w, top + 0.8), (x, yy + w, top + 0.8), (x, yy + w * 0.8, low + 0.5), (x, yy, low), (x, yy - w * 0.8, low + 0.5)]
                    run = clip_axis(clip_axis(run, 2, 0.0, True), 2, WALL_H, False)
                    if len(run) >= 3:
                        mb.face(run, HONEY, hint=(-1, 0, 0))
            row += 1
            z += WALL_R * 1.5
        # A back sheet behind the deepest cells: the panel's size whatever the seed gave, and nothing to see through.
        mb.face([(WALL_BACK, -WALL_LEN / 2, 0.0), (WALL_BACK, WALL_LEN / 2, 0.0), (WALL_BACK, WALL_LEN / 2, WALL_H), (WALL_BACK, -WALL_LEN / 2, WALL_H)],
                DARKEST, hint=(-1, 0, 0))
        # A last trickle at the deepest rung, so the X size is the same in both panels.
        mb.face([(-0.056, 0.0, 30.0), (-0.056, 0.6, 30.0), (-0.056, 0.3, 28.0)], HONEY, hint=(-1, 0, 0))
    return build


# ---------------- The dome over the chamber, seen from inside ----------------
def dome(mb):
    rnd = random.Random(7)
    levels = [(63.2, 0.0), (51.0, 12.0), (34.0, 23.0), (15.0, 29.5), (0.0, 31.0)]
    cols = (WAX_D, HONEY_D, WAX_DD, HONEY_M, PLATE, WAX_D)
    subdiv = 3

    def point(level, side, t):
        flat, z = levels[level]
        pts = hex_pts(0, 0, flat * 2.0)
        a, b = pts[side], pts[(side + 1) % 6]
        return (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, z)

    for lv in range(len(levels) - 1):
        for side in range(6):
            for s in range(subdiv):
                t0, t1 = s / subdiv, (s + 1) / subdiv
                face = [point(lv, side, t0), point(lv, side, t1), point(lv + 1, side, t1), point(lv + 1, side, t0)]
                cx = sum(p[0] for p in face) / 4
                cy = sum(p[1] for p in face) / 4
                cz = sum(p[2] for p in face) / 4
                mb.face(face, rnd.choice(cols), hint=(-cx, -cy, -cz - 20.0))


# ---------------- The comb that hangs in the chamber: the map's set piece ----------------
COMB_W, COMB_H = 30.0, 54.0
COMB_T, COMB_RAISE, COMB_CW = 1.2, 0.26, 5.0


def comb_half(z):
    return COMB_W / 2 * min(1.0, (max(z, 0.0) / (COMB_H * 0.42)) ** 0.5)


def comb(mb):
    rnd = random.Random(11)
    levels = [0.0, 1.2, 3.0, 6.0, 10.0, 15.0, 22.7, COMB_H]
    right = [(comb_half(z), z) for z in levels]
    outline = right + [(-x, z) for x, z in reversed(right[1:])]
    n = len(outline)
    for side, t in ((1, COMB_T), (-1, -COMB_T)):
        mb.face([(x, t, z) for x, z in outline], WAX_D, hint=(0, side, 0))
    for i in range(n):
        a, b = outline[i], outline[(i + 1) % n]
        mid = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2)
        mb.face([(a[0], COMB_T, a[1]), (b[0], COMB_T, b[1]), (b[0], -COMB_T, b[1]), (a[0], -COMB_T, a[1])], WAX_DD,
                hint=(mid[0], 0, mid[1] - COMB_H * 0.5))
    r = COMB_CW / SQ3
    row = 0
    z = r + 0.4
    while z < COMB_H:
        off = COMB_CW / 2 if row % 2 else 0.0
        for c in range(-4, 5):
            x = c * COMB_CW + off
            pts = [(x + px, z + pz) for px, pz in hex_pts(0, 0, COMB_CW * 0.9)]
            if any(abs(px) > comb_half(pz) - 0.12 or pz > COMB_H - 0.1 or pz < 0.1 for px, pz in pts):
                continue
            for side in (1, -1):
                pick = rnd.random()
                top = rnd.choice((HONEY, HONEY_L, HONEY_Y)) if pick < 0.4 else rnd.choice((WAX_CAP, WAX_PALE)) if pick < 0.75 else rnd.choice((HONEY_D, HONEY_M))
                raised = [(x + (px - x) * 0.82, side * (COMB_T + COMB_RAISE), z + (pz - z) * 0.82) for px, pz in pts]
                base = [(px, side * COMB_T, pz) for px, pz in pts]
                for i in range(6):
                    j = (i + 1) % 6
                    midx = (pts[i][0] + pts[j][0]) / 2 - x
                    midz = (pts[i][1] + pts[j][1]) / 2 - z
                    mb.face([base[i], base[j], raised[j], raised[i]], WAX, hint=(midx, side * 0.5, midz))
                mb.face(raised, top, hint=(0, side, 0))
        row += 1
        z += r * 1.5


# ---------------- The rest ----------------
def pool(mb):
    # Hexagon flat 66 m from the middle on X, points 76.2 m on Y: a triangular lattice of flat facets in honey colours,
    # all one plane and none overlapping. A short skirt below gives it a height.
    n = 7
    s = 66.0 * 2.0 / SQ3 / n
    cols = (HONEY, HONEY, HONEY_L, HONEY_Y, HONEY_M, WAX)

    def at(i, j):
        return (s * SQ3 / 2 * j, s * (i + j / 2.0), 0.0)

    def tone(a, b):
        v = math.sin(a * 0.9 + b * 0.5) + math.cos(a * 0.4 - b * 1.1) + 0.6 * math.sin((a + b) * 2.3)
        return cols[int((v + 2.6) / 5.2 * len(cols)) % len(cols)]

    for i in range(-n, n + 1):
        for j in range(-n, n + 1):
            k = -i - j
            for tri, c in (([(i, j), (i + 1, j), (i, j + 1)], (i + 0.3, j + 0.3)), ([(i + 1, j), (i + 1, j + 1), (i, j + 1)], (i + 0.7, j + 0.7))):
                if all(abs(p[0]) <= n and abs(p[1]) <= n and abs(p[0] + p[1]) <= n for p in tri):
                    mb.face([at(*p) for p in tri], tone(*c), hint=(0, 0, 1))
    corners = hex_pts(0, 0, 132.0)
    for i in range(6):
        a, b = corners[i], corners[(i + 1) % 6]
        mx, my = (a[0] + b[0]) / 2, (a[1] + b[1]) / 2
        mb.face([(a[0], a[1], 0.0), (b[0], b[1], 0.0), (b[0], b[1], -0.5), (a[0], a[1], -0.5)], HONEY_D, hint=(mx, my, 0))


def bee_body(mb):
    fur, yel, blk = WAX, HONEY_Y, BLACK
    lathe_y(mb, [(1.30, 0.0, 0.0, blk), (1.18, 0.22, 0.22, blk), (0.95, 0.36, 0.34, blk), (0.72, 0.30, 0.28, blk),
                 (0.62, 0.38, 0.38, fur), (0.35, 0.52, 0.50, fur), (0.05, 0.52, 0.50, fur), (-0.10, 0.36, 0.34, yel),
                 (-0.20, 0.50, 0.48, yel), (-0.42, 0.60, 0.58, blk), (-0.50, 0.60, 0.58, blk), (-0.72, 0.58, 0.56, yel),
                 (-0.80, 0.54, 0.52, yel), (-0.98, 0.46, 0.44, blk), (-1.05, 0.40, 0.38, blk), (-1.20, 0.22, 0.20, blk), (-1.28, 0.0, 0.0, blk)])
    for sx in (-1, 1):
        ellipsoid(mb, (sx * 0.27, 1.02, 0.14), (0.13, 0.17, 0.15), "#9E2E24")
        F.beam(mb, (sx * 0.12, 1.15, 0.22), (sx * 0.34, 1.48, 0.62), 0.05, blk)
        for y, reach in ((0.42, 0.95), (0.2, 1.0), (-0.02, 0.95)):
            F.beam(mb, (sx * 0.34, y, -0.26), (sx * reach, y - 0.14, -0.62), 0.07, blk)
    F.beam(mb, (0.0, -1.22, 0.0), (0.0, -1.52, -0.06), 0.08, blk)


def bee_wing(mb):
    # From its hinge (x = 0) out along +X: a thin leaf with a top and a bottom.
    outline = [(0.0, 0.0), (0.45, 0.28), (1.05, 0.34), (1.5, 0.12), (1.55, -0.1), (1.05, -0.3), (0.45, -0.22)]
    for side, z in ((1, 0.02), (-1, -0.02)):
        mb.face([(x, y, z) for x, y in outline], WING, hint=(0, 0, side))
    for i in range(len(outline)):
        a, b = outline[i], outline[(i + 1) % len(outline)]
        mb.face([(a[0], a[1], 0.02), (b[0], b[1], 0.02), (b[0], b[1], -0.02), (a[0], a[1], -0.02)], WAX_PALE,
                hint=((a[0] + b[0]) / 2 - 0.75, (a[1] + b[1]) / 2, 0))


def drip(mb):
    # A teardrop, heavy end down: stretched long in code it is a hanging strand, at its own size a falling drop.
    prof = [(0.0, 0.0), (0.26, 0.08), (0.42, 0.34), (0.44, 0.62), (0.30, 1.12), (0.13, 1.72), (0.03, 2.2)]
    lathe_z(mb, prof, 8, [HONEY, HONEY, HONEY_L, HONEY_L, HONEY, HONEY_M])
    mb.face([(0.03 * math.cos(2 * math.pi * i / 8), 0.03 * math.sin(2 * math.pi * i / 8), 2.2) for i in range(8)], HONEY_M, hint=(0, 0, 1))


def ripple(mb):
    # A ring with a low crest, no bottom: laid on the honey by the code at its own rung.
    lathe_z(mb, [(1.0, 0.0), (0.88, 0.03), (0.72, 0.0)], 16, [HONEY_L, HONEY_L])


def pillar(mb):
    # A column of old wax rising out of the honey under the floor's edge; open at the foot (it stands below the surface).
    prof = [(5.0, 0.0), (4.3, 2.0), (3.2, 5.0), (3.0, 7.4), (3.7, 8.6), (4.5, 9.3), (3.7, 10.0), (0.0, 10.4)]
    lathe_z(mb, prof, 6, [WAX_DD, HONEY_D, WAX_D, WAX_D, WAX, WAX, WAX_CAP], rot=math.pi / 6)


# (key, builder, dims in metres; None: as modelled)
PARTS = [
    ("NumberHiveCell", cell, (CELL_FLAT, CELL_LONG, 1.0)),
    ("NumberHiveWall", wall(3), None),
    ("NumberHiveWallB", wall(29), None),
    ("NumberHiveDome", dome, None),
    ("NumberHiveComb", comb, None),
    ("NumberHiveHoneyPool", pool, None),
    ("NumberHiveBee", bee_body, None),
    ("NumberHiveBeeWing", bee_wing, None),
    ("NumberHiveDrip", drip, None),
    ("NumberHiveRipple", ripple, None),
    ("NumberHivePillar", pillar, None),
]


def triangulate(ob):
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bmesh.ops.triangulate(bm, faces=bm.faces[:], quad_method="BEAUTY", ngon_method="EAR_CLIP")
    bm.to_mesh(ob.data)
    bm.free()


def main():
    A.new_scene()
    objs = []
    for key, fn, dims in PARTS:
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
        triangulate(ob)
        if dims is None:
            me = ob.data
            dims = tuple(max(v.co[i] for v in me.vertices) - min(v.co[i] for v in me.vertices) for i in range(3))
        raw, rc = F.fit(ob, dims)
        objs.append((key, ob, dims, raw, rc))
    x = 0.0
    for key, ob, dims, raw, rc in objs:
        x += dims[0] / 2
        ob.location = (x, 0, dims[2] / 2)
        x += dims[0] / 2 + 8
    A.finish(OUT_BLEND)
    F.export_all(objs)
    rep = []
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        rep.append({"key": key, "dims": [round(v, 3) for v in dims], "raw": [round(v, 3) for v in raw], "centre": [round(v, 3) for v in rc],
                    "tris": tris, "uv_in_cells": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)
    print("REPORT_WRITTEN", OUT_REPORT)


if __name__ == "__main__":
    main()
