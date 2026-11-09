# -*- coding: utf-8 -*-
# TronRetro.py - TRON: Retrowave Gun Batimi (code arena parts, FBX). An abstract 80s vector world: striped sun, purple
# wireframe mountains, neon-banded pillars, palm silhouettes, a low neon wall for the hexagon's sides.
# Run: blender -b --factory-startup --python ArtSource/Maps/_build/TronRetro.py
# Out: Assets/_Game/Art/Resources/Party/TronRetro*.fbx, ArtSource/Maps/TronRetro.blend, ArtSource/Maps/_build/tron_retro_report.json
# dims (X, Y, Z) = the Unity box's (x, z, y). The sun and the mountains are closed both ways on purpose: they read the
# same whichever way they are turned, so their placement in code cannot show a back face.
import bpy, math, os, sys, json, random

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.abspath(os.path.join(HERE, "..", "..", "Party", "_build")))
import build_bomb_factory as F  # noqa: E402

A = F.A
b2, cyl = F.b2, F.cyl

INDIGO = "#24204F"; PURPLE = "#40335A"; LILAC = "#5A4A7A"; MIDNIGHT = "#1A2E4D"; NAVY = "#16223A"; NAVY2 = "#1E2E52"
INK = "#121214"; GRAPHITE = "#2A2A2E"
N_PINK = "#FF2BD6"; N_CYAN = "#22E6FF"; N_VIOLET = "#7A3CFF"; N_PURPLE = "#B859FF"; N_ROSE = "#F2268C"; N_ORANGE = "#FF591A"
LAMP = "#FFE27A"; AMBER = "#FFCC33"; TANGERINE = "#FFA81F"; ORANGE = "#FF731A"


def sun(mb):
    """A disc of horizontal bands, solid at the top, cut by gaps that widen to the bottom. A 3 m slab, faces both ways."""
    R = 150.0
    solid = [(150, 105, LAMP), (105, 70, AMBER), (70, 40, TANGERINE), (40, 15, ORANGE), (15, 0, N_ORANGE)]
    stripes = [(-5, -18, N_ORANGE), (-26, -38, N_ROSE), (-49, -59, N_ROSE), (-73, -81, N_PINK), (-98, -104, N_PINK),
               (-124, -128, N_PINK), (-144.5, -147, N_PINK)]

    def half_width(z):
        return math.sqrt(max(0.0, R * R - z * z))

    def outline(z1, z0):
        n = max(1, int(math.ceil((z1 - z0) / 10.0)))
        return [z1 + (z0 - z1) * i / n for i in range(n + 1)]

    def band(z1, z0, col, cap_top, cap_bottom):
        zs = outline(z1, z0)
        right = [(half_width(z), z) for z in zs]
        left = [(-half_width(z), z) for z in reversed(zs)]
        loop = right + left
        for y, sign in ((-1.5, -1), (1.5, 1)):
            mb.face([(p[0], y, p[1]) for p in loop], col, hint=(0, sign, 0))
        for i in range(len(zs) - 1):
            for s, chain in ((1, right), (-1, [(-p[0], p[1]) for p in right])):
                a, b = chain[i], chain[i + 1]
                mb.face([(a[0], -1.5, a[1]), (b[0], -1.5, b[1]), (b[0], 1.5, b[1]), (a[0], 1.5, a[1])], col, hint=(s * a[0], 0, a[1]))
        # Only the ends that show: bands of the solid top join without a face between them.
        w1, w0 = half_width(z1), half_width(z0)
        if cap_top and w1 > 1e-3:
            mb.face([(-w1, -1.5, z1), (w1, -1.5, z1), (w1, 1.5, z1), (-w1, 1.5, z1)], col, hint=(0, 0, 1))
        if cap_bottom and w0 > 1e-3:
            mb.face([(-w0, -1.5, z0), (w0, -1.5, z0), (w0, 1.5, z0), (-w0, 1.5, z0)], col, hint=(0, 0, -1))

    for i, (z1, z0, col) in enumerate(solid):
        band(z1, z0, col, False, i == len(solid) - 1)
    for z1, z0, col in stripes:
        band(z1, z0, col, True, True)


def mountains(mb):
    """A long ridge: a height field with a low valley in the middle (the sun shows there), dark purple facets and a neon
    wire along every edge. Closed from both long sides; open underneath, where it stands in the ground."""
    W, D, H = 600.0, 110.0, 95.0
    nx, ny = 30, 6
    rnd = random.Random(1986)
    jag = [rnd.uniform(0.55, 1.0) for _ in range(nx + 1)]
    off = [[rnd.uniform(-3.0, 3.0) for _ in range(ny + 1)] for _ in range(nx + 1)]

    def smooth(t):
        t = max(0.0, min(1.0, t))
        return t * t * (3 - 2 * t)

    heights = []
    for i in range(nx + 1):
        x = -W / 2 + W * i / nx
        env = 0.28 + 0.72 * smooth((abs(x) - 45.0) / 110.0)        # the valley
        env *= 1.0 - 0.55 * smooth((abs(x) - 230.0) / 70.0)        # the ends come down
        row = []
        for j in range(ny + 1):
            across = 1.0 - abs(2.0 * j / ny - 1.0)
            row.append(0.0 if j in (0, ny) else env * jag[i] * across ** 1.25 * (0.85 + 0.15 * rnd.random()))
        heights.append(row)
    top = max(max(r) for r in heights)
    P = [[(-W / 2 + W * i / nx + (0 if i in (0, nx) else off[i][j]),
           -D / 2 + D * j / ny,
           heights[i][j] / top * H) for j in range(ny + 1)] for i in range(nx + 1)]

    edges = set()

    def key(a, b):
        return (a, b) if a < b else (b, a)

    # The facets, the shading baked into palette cells (the slopes facing the same way share one colour).
    for i in range(nx):
        for j in range(ny):
            a, b, c, d = (i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)
            tris = ((a, b, c), (a, c, d)) if (i + j) % 2 == 0 else ((a, b, d), (b, c, d))
            for t in tris:
                pts = [P[v[0]][v[1]] for v in t]
                ux, uy, uz = (pts[1][k] - pts[0][k] for k in range(3))
                vx, vy, vz = (pts[2][k] - pts[0][k] for k in range(3))
                nx_, ny_ = uy * vz - uz * vy, uz * vx - ux * vz
                nz_ = ux * vy - uy * vx
                if nz_ < 0:
                    nx_, ny_ = -nx_, -ny_
                facing = (nx_ * 0.7 + ny_ * 0.3) / (abs(nx_) + abs(ny_) + abs(nz_) + 1e-6)
                col = PURPLE if facing > 0.12 else MIDNIGHT if facing < -0.12 else INDIGO
                mb.face(pts, col, hint=(0, 0, 1))
                for m in range(3):
                    edges.add(key(t[m], t[(m + 1) % 3]))

    # The wires: a little roof (two faces) along every edge above ground, proud of the facets.
    w = 1.3
    for ea, eb in sorted(edges):
        p0, p1 = P[ea[0]][ea[1]], P[eb[0]][eb[1]]
        if p0[2] < 1e-3 and p1[2] < 1e-3:
            continue
        dx, dy = p1[0] - p0[0], p1[1] - p0[1]
        ln = math.hypot(dx, dy)
        if ln < 1e-4:
            continue
        ax, ay = -dy / ln * w * 0.5, dx / ln * w * 0.5
        high = max(p0[2], p1[2]) / H
        col = N_VIOLET if high < 0.28 else N_PURPLE if high < 0.6 else N_PINK if high < 0.86 else N_CYAN
        lift = w * 0.65
        for s in (1, -1):
            mb.face([(p0[0] + s * ax, p0[1] + s * ay, p0[2]), (p1[0] + s * ax, p1[1] + s * ay, p1[2]),
                     (p1[0], p1[1], p1[2] + lift), (p0[0], p0[1], p0[2] + lift)], col, hint=(s * ax, s * ay, 0.3))


def pillar(mb):
    """A dark hexagonal column on a plinth, with neon rings proud of it and a glowing point on top. Base on the floor: no
    bottom face."""
    cyl(mb, 0, 0, 0.0, 0.9, 2.5, 2.3, 12, LILAC, top=PURPLE, bottom=False)
    cyl(mb, 0, 0, 0.9, 11.8, 2.05, 1.72, 6, INDIGO, top=GRAPHITE, bottom=False)
    # Panel ribs up the corners of the column
    for k in range(6):
        t = k * math.pi / 3
        p0 = (2.08 * math.cos(t), 2.08 * math.sin(t), 0.9)
        p1 = (1.75 * math.cos(t), 1.75 * math.sin(t), 11.8)
        F.beam(mb, p0, p1, 0.18, PURPLE)
    for z, col, h in ((2.2, N_PINK, 0.34), (4.6, N_CYAN, 0.22), (6.6, N_PINK, 0.34), (8.6, N_CYAN, 0.22), (10.6, N_PINK, 0.34)):
        r = 2.05 + (1.72 - 2.05) * (z - 0.9) / 10.9 + 0.22
        cyl(mb, 0, 0, z, z + h, r, r, 12, col)
    # The crown: a collar, then an open diamond of light
    cyl(mb, 0, 0, 11.8, 12.2, 2.05, 2.05, 12, LILAC, top=PURPLE)
    cyl(mb, 0, 0, 12.2, 13.1, 0.3, 1.05, 6, N_CYAN, top=None, bottom=False)
    cyl(mb, 0, 0, 13.1, 14.0, 1.05, 0.0, 6, N_CYAN, bottom=False)


def palm(mb):
    """A palm silhouette: a curved tapering trunk, a crown of drooping fronds. All closed thin shapes: dark from any side."""
    H = 11.6
    nseg = 8
    rings = []
    for i in range(nseg + 1):
        t = i / nseg
        cx = 1.25 * t * t
        r = 0.46 + (0.2 - 0.46) * t
        rings.append((cx, H * t, r))
    for i in range(nseg):
        c0, z0, r0 = rings[i]
        c1, z1, r1 = rings[i + 1]
        col = INDIGO if i % 2 == 0 else NAVY2
        for k in range(5):
            a0, a1 = k * 2 * math.pi / 5, (k + 1) * 2 * math.pi / 5
            q = [(c0 + r0 * math.cos(a0), r0 * math.sin(a0), z0), (c0 + r0 * math.cos(a1), r0 * math.sin(a1), z0),
                 (c1 + r1 * math.cos(a1), r1 * math.sin(a1), z1), (c1 + r1 * math.cos(a0), r1 * math.sin(a0), z1)]
            mb.face(q, col, away=((c0 + c1) / 2, 0, (z0 + z1) / 2))
    hx, hz = rings[-1][0], rings[-1][1]
    cyl(mb, hx, 0, hz - 0.1, hz + 0.28, 0.26, 0.12, 6, NAVY, top=NAVY, bottom=False)
    # The fronds: a spine dropping away from the head; a width that swells then tapers; a diamond section.
    nf = 9
    for f in range(nf):
        az = f * 2 * math.pi / nf + (0.18 if f % 2 else -0.1)
        L = 4.5 if f % 2 == 0 else 3.8
        rise = 1.2 if f % 2 == 0 else 0.7
        dx, dy = math.cos(az), math.sin(az)
        sx, sy = -dy, dx
        steps = 6
        col = NAVY if f % 2 == 0 else INDIGO
        prev = None
        for s in range(steps + 1):
            t = s / steps
            d = L * t
            z = hz + 0.2 + rise * math.sin(t * math.pi * 0.62) - 2.4 * t * t * t
            w = 0.62 * math.sin(math.pi * min(1.0, t * 0.95 + 0.06)) + 0.02
            c = (hx + dx * d, dy * d, z)
            th = 0.06 + 0.05 * (1 - t)
            sec = [(c[0] + sx * w, c[1] + sy * w, z - 0.1 * w), (c[0], c[1], z + th),
                   (c[0] - sx * w, c[1] - sy * w, z - 0.1 * w), (c[0], c[1], z - th)]
            if prev:
                cm = ((c[0] + prev[4][0]) / 2, (c[1] + prev[4][1]) / 2, (z + prev[4][2]) / 2)
                for k in range(4):
                    m = (k + 1) % 4
                    mb.face([prev[k], prev[m], sec[m], sec[k]], col, away=cm)
            prev = sec + [c]


def wall(mb):
    """One side of the hexagon's outer wall, run along Y at its true length. A dark body with ribs, a neon line low and
    high on both faces, a capped top. No floor face, no end caps: the corners run into the next side."""
    L, H, T = 107.4, 3.0, 0.5
    y0, y1 = -L / 2, L / 2
    b2(mb, -T, T, y0, y1, 0.0, H - 0.1, INDIGO, skip=("-z", "+z", "+y", "-y"))
    b2(mb, -T - 0.06, T + 0.06, y0, y1, H - 0.1, H, LILAC, skip=("+y", "-y"))
    for s in (1, -1):
        a, b = (T, T + 0.03) if s > 0 else (-T - 0.03, -T)
        c, d = (T, T + 0.05) if s > 0 else (-T - 0.05, -T)
        skip_in = "-x" if s > 0 else "+x"
        # Dark panels between the ribs (their faces 3 cm proud of the body)
        n = 12
        each = L / n
        for i in range(n):
            ya, yb = y0 + i * each + 0.32, y0 + (i + 1) * each - 0.32
            b2(mb, a, b, ya, yb, 0.9, 2.1, PURPLE, skip=(skip_in,))
        # Ribs, 5 cm proud
        for i in range(n + 1):
            ya, yb = y0 + i * each - 0.18, y0 + i * each + 0.18
            ya, yb = max(ya, y0), min(yb, y1)
            b2(mb, c, d, ya, yb, 0.0, H - 0.1, LILAC, skip=(skip_in, "-z", "+z"))
        # The neon lines, 8 cm proud, over ribs and panels alike
        e, f = (T, T + 0.08) if s > 0 else (-T - 0.08, -T)
        b2(mb, e, f, y0, y1, 0.3, 0.46, N_CYAN, skip=(skip_in, "+y", "-y"))
        b2(mb, e, f, y0, y1, 2.45, 2.7, N_PINK, skip=(skip_in, "+y", "-y"))


PARTS = [
    ("TronRetroSun", sun, (300.0, 3.0, 297.0)),
    ("TronRetroMountains", mountains, (600.0, 110.0, 96.0)),
    ("TronRetroPillar", pillar, (5.0, 5.0, 14.0)),
    ("TronRetroPalm", palm, (8.54, 8.0, 12.58)),
    ("TronRetroWall", wall, (1.16, 107.4, 3.0)),
]
TRI_MAX = {"TronRetroSun": 3000, "TronRetroMountains": 6000, "TronRetroPillar": 1500, "TronRetroPalm": 1500, "TronRetroWall": 2500}
OUT_BLEND = os.path.join(F.BASE, "ArtSource", "Maps", "TronRetro.blend")
OUT_REPORT = os.path.join(HERE, "tron_retro_report.json")


def main():
    A.new_scene()
    objs = []
    for key, fn, dims in PARTS:
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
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
        rep.append({"key": key, "target": list(dims), "raw": [round(v, 2) for v in raw], "tris": tris,
                    "tris_ok": tris <= TRI_MAX[key], "uv_in_cells": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)
    print("REPORT_WRITTEN", OUT_REPORT)


if __name__ == "__main__":
    main()
