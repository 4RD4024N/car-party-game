# -*- coding: utf-8 -*-
# build_bomb_arenas.py - BOMBA modu: iki yeni arena, Hurdalik ve Tas Ocagi (parcalar FBX)
# Calistir: blender -b --factory-startup --python ArtSource/Party/_build/build_bomb_arenas.py
# Cikti:
#   Assets/_Game/Art/Resources/Party/<Anahtar>.fbx
#   ArtSource/Party/BombArenas.blend
#   ArtSource/Renders/bomb_<Anahtar>.png
#   ArtSource/Party/_build/bomb_arenas_report.json
# Fabrikanin betigindeki (build_bomb_factory.py) yardimcilar ve paletle ayni: renkler sehir paletinin en yakin
# hucresine oturur, palet degismez. Olculer (X, Y, Z) = Unity'de kutunun (x, z, y) boyutu; parca kutusuna birebir oturtulur.
import bpy, bmesh, math, os, sys, json, random, zlib
from mathutils import Vector, noise

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import build_bomb_factory as F  # noqa: E402  (helpers, palette snapping, export)

A = F.A
b2, bs, cyl, cylY, pprism, revolve, beam, lattice, sector, octagon = F.b2, F.bs, F.cyl, F.cylY, F.pprism, F.revolve, F.beam, F.lattice, F.sector, F.octagon
K = dict(F.K)
K.update({
    # Ground colours picked from the palette cells whose surface fits (Art/Surfaces/surfaces.json): Dirt, Gravel, Stone,
    # RockCliff - a near colour would land on another cell's surface (wood planks, rippled sand...).
    # (the dirt as a detail over its colour: the Dirt texture's own colour bands into stripes over a wide floor)
    "dirt": "#8C7F6B", "dirt_l": "#5C452E", "dirt_d": "#66543D", "mud": "#403326", "gravel": "#8C806B", "gravel_l": "#8C8578",
    "gravel_d": "#7C7F76", "puddle": "#3E4A52", "rust2": "#8A4A2A", "rust3": "#6E3A22", "sheet": "#8F979F", "sheet_d": "#6A7078",
    "paint_r": "#B03A2E", "paint_b": "#2F5E9E", "paint_g": "#3E7A4A", "paint_w": "#D8D8D2", "paint_y": "#D9B230",
    "lime": "#8A8270", "lime_d": "#8D8478", "lime_dd": "#7D746A", "strata": "#B5AD98", "ochre": "#B88A4E",
    "cat": "#E8B020", "cat_d": "#B88A18", "tnt": "#B82A22", "tnt_d": "#7E1A16",
})
PAINTS = {"Red": "paint_r", "Blue": "paint_b", "Green": "paint_g", "White": "paint_w", "Yellow": "paint_y"}


def lattice(mb, cx, cy, h, z0, z1, npan, chord, brace, col, ctop=None):
    """F.lattice without coplanar overlaps: in each X the two diagonals sit 5 mm either side of the face plane
    (their faces no longer coincide where they cross), the ties stay on the plane and stop inside the chords
    (the ties of two faces no longer share a square in the corner). ctop: where the chords end (default z1)."""
    for sx in (-1, 1):
        for sy in (-1, 1):
            b2(mb, cx + sx * h - chord / 2, cx + sx * h + chord / 2, cy + sy * h - chord / 2, cy + sy * h + chord / 2, z0,
               z1 if ctop is None else ctop, col)
    zs = [z0 + (z1 - z0) * k / npan for k in range(npan + 1)]
    cs = [(cx + h, cy - h), (cx + h, cy + h), (cx - h, cy + h), (cx - h, cy - h)]
    for f in range(4):
        a, b = cs[f], cs[(f + 1) % 4]
        # outward normal of this face
        mx, my = (a[0] + b[0]) / 2 - cx, (a[1] + b[1]) / 2 - cy
        ln = math.hypot(mx, my)
        nx, ny = mx / ln * 0.005, my / ln * 0.005
        for k in range(npan):
            za, zb = zs[k], zs[k + 1]
            beam(mb, (a[0] + nx, a[1] + ny, za), (b[0] + nx, b[1] + ny, zb), brace, col)
            beam(mb, (b[0] - nx, b[1] - ny, za), (a[0] - nx, a[1] - ny, zb), brace, col)
        dx, dy = b[0] - a[0], b[1] - a[1]
        L = math.hypot(dx, dy)
        t = (chord / 2 - 0.01) / L
        for z in zs[1:-1]:
            beam(mb, (a[0] + dx * t, a[1] + dy * t, z), (b[0] - dx * t, b[1] - dy * t, z), brace, col)


def clear(v, used, tol=0.004, step=0.005):
    """v nudged up until it is more than tol away from every value in used (then added to it): random boxes never share a plane."""
    while any(abs(v - u) < tol for u in used):
        v += step
    used.append(v)
    return v


def levels(polys, tops):
    """Each flat patch gets the next top above every earlier patch it overlaps (bounding boxes), from the list tops:
    overlapping patches never share a plane (no z-fighting) and a later patch still covers an earlier one, as when they
    were drawn on one plane in build order."""
    out, boxes = [], []
    for pts in polys:
        bb = (min(p[0] for p in pts), max(p[0] for p in pts), min(p[1] for p in pts), max(p[1] for p in pts))
        lv = 1 + max([l for (b, l) in boxes if b[0] < bb[1] and b[1] > bb[0] and b[2] < bb[3] and b[3] > bb[2]], default=-1)
        if lv >= len(tops):
            raise RuntimeError("levels: not enough patch heights")
        boxes.append((bb, lv))
        out.append(tops[lv])
    return out


def jitter(seed):
    r = random.Random(seed)
    return lambda a, b: r.uniform(a, b)


# ================================================================ HURDALIK
def scrap_floor(mb):
    # 144 x 144 x 1.0: sikismis toprak; mucir yamalari, yag lekeleri, su birikintileri, tekerlek izleri
    # Patches, ruts and puddles each lie on their own plane, 3.5 mm apart (overlapping ones never share one); the
    # highest stays at 1.005 so the part's raw height and F.fit scale do not change.
    b2(mb, -72, 72, -72, 72, 0, 0.98, K["dirt_d"], top=K["dirt"])
    J = jitter(5)
    pat = []
    for _ in range(26):
        x, y, s = J(-66, 66), J(-66, 66), J(3, 9)
        pts = [(x + s * math.cos(a) * J(0.6, 1.0), y + s * math.sin(a) * J(0.6, 1.0)) for a in [i * math.pi / 4 for i in range(8)]]
        pat.append((pts, K["dirt_l"] if J(0, 1) > 0.5 else K["gravel_d"]))
    for (pts, col), zt in zip(pat, levels([p for p, c in pat], [0.9835, 0.987, 0.9905, 0.994])):
        pprism(mb, pts, 0.98, zt, col, bottom=False)
    pud = []
    for _ in range(12):
        x, y, s = J(-64, 64), J(-64, 64), J(1.2, 3.2)
        pud.append((octagon(x, y, s, 7, J(0, 1)), K["oil"] if J(0, 1) > 0.4 else K["puddle"]))
    for (pts, col), zt in zip(pud, levels([p for p, c in pud], [1.001, 1.005])):
        pprism(mb, pts, 0.98, zt, col, bottom=False)
    # Tyre ruts: two dark bands round the outside lane.
    for r in (64.0, 66.0):
        for side in range(4):
            a = side * math.pi / 2
            c, s = math.cos(a), math.sin(a)
            pts = [(c * r - s * -60, s * r + c * -60), (c * r - s * 60, s * r + c * 60), (c * (r + 0.6) - s * 60, s * (r + 0.6) + c * 60),
                   (c * (r + 0.6) - s * -60, s * (r + 0.6) + c * -60)]
            pprism(mb, pts, 0.98, 0.9975, K["mud"], bottom=False)


def scrap_fence(mb):
    # 1.5 x 10 x 3.2: oluklu sac cit; arena yuzu +X, ondan dikmeler; ust kenarda dikenli tel cubugu; boyuna dizilir
    L = 5.0
    b2(mb, -0.6, 0.6, -L, L, 0, 0.25, K["conc_dk"], top=K["conc_d"])
    J = jitter(9)
    n = 40
    for i in range(n):
        y0 = -L + 2 * L * i / n
        y1 = y0 + 2 * L / n
        col = K["sheet"] if (i // 6) % 3 != 1 else (K["rust2"] if J(0, 1) > 0.5 else K["rust3"])
        if J(0, 1) > 0.85:
            col = K["sheet_d"]
        x = 0.08 if i % 2 == 0 else -0.02
        b2(mb, x - 0.04, x + 0.04, y0, y1, 0.25, 2.85 + (0.06 if i % 2 == 0 else 0), col)
    for y in (-4.6, -1.6, 1.4, 4.4):
        # the posts stand in the footing: no bottom face on the footing's underside
        b2(mb, 0.12, 0.3, y - 0.09, y + 0.09, 0.25, 3.05, K["steel_d"], skip=("-z",))
        b2(mb, -0.3, -0.12, y - 0.09, y + 0.09, 0.25, 3.05, K["steel_d"], skip=("-z",))
    for z in (0.6, 2.4):
        b2(mb, 0.124, 0.2, -L, L, z, z + 0.12, K["steel_dd"])  # back face inside the posts, off their faces
    b2(mb, -0.05, 0.05, -L, L, 3.1, 3.17, K["steel_dd"])  # under the barbs' tops
    for y in [-L + 0.5 * k for k in range(21)]:
        b2(mb, -0.12, 0.12, y - 0.02, y + 0.02, 3.08, 3.2, K["steel_d"])


def crushed_cube(paint):
    def build(mb):
        # 2.2 x 4.0 x 1.4: preslenmis araba bloku; katmanli sac, koyu ara cizgiler, cam kirigi, bir jant, pas
        J = jitter(zlib.crc32(paint.encode()) % 1000)  # str hash() is salted per run: same cube every build
        body = K[paint]
        layers = [(0.0, 0.32), (0.32, 0.62), (0.62, 0.95), (0.95, 1.22), (1.22, 1.4)]
        for k, (z0, z1) in enumerate(layers):
            inset = J(0.0, 0.06)
            col = body if k % 2 == 0 else F.shade(body, 0.8)
            if k == 2:
                col = K["rust2"]
            last = k == len(layers) - 1
            b2(mb, -1.1 + inset, 1.1 - inset, -2.0 + inset, 2.0 - inset, z0, z1 - (0 if last else 0.03), col, top=F.shade(col, 1.05))
            if not last:
                b2(mb, -1.08, 1.08, -1.98, 1.98, z1 - 0.03, z1, K["steel_dd"])
        # the roof's crumpled panels and a bent pillar on top (random panels overlap: no two share a side or top plane)
        pu = {"x": [], "y": [], "t": []}
        for _ in range(5):
            x, y = J(-0.8, 0.8), J(-1.6, 1.6)
            x0, x1, y0, y1, t = x - J(0.2, 0.4), x + J(0.2, 0.4), y - J(0.3, 0.6), y + J(0.3, 0.6), 1.4 + J(0.02, 0.06)
            x0, x1, y0, y1 = max(x0, -1.05), min(x1, 1.05), max(y0, -1.93), min(y1, 1.93)  # on the roof: every colour fits the same
            x0, x1, y0, y1, t = clear(x0, pu["x"]), clear(x1, pu["x"]), clear(y0, pu["y"]), clear(y1, pu["y"]), clear(t, pu["t"])
            b2(mb, x0, x1, y0, y1, 1.4, t, F.shade(body, J(0.75, 1.0)), skip=("-z",))
        # bits stuck in the sides: glass, rims, lamps. Their inner face is in the block; their top/bottom stay off the
        # layers' and each other's planes, and one that overlaps an earlier one on its side stands 4 mm further in.
        planes = [z for (z0, z1) in layers for z in (z0, z1, z1 - 0.03)]
        side = {1: ([], []), -1: ([], [])}
        for _ in range(10):
            s = J(0, 1)
            sg = 1 if s < 0.5 else -1
            y, z, w, h = J(-1.7, 1.7), J(0.1, 1.2), J(0.2, 0.6), J(0.06, 0.18)
            col = [K["glass"], K["rim"], K["rust3"], K["steel_l"], K["tail"]][int(J(0, 4.99))]
            zs, placed = side[sg]
            z0 = clear(z, zs + planes)
            zs.append(z0)
            z1 = clear(z0 + h, zs + planes)
            zs.append(z1)
            busy = {lv for (ya, yb, za, zb, lv) in placed if ya < y + w / 2 and yb > y - w / 2 and za < z1 and zb > z0}
            lv = min(set(range(8)) - busy)
            placed.append((y - w / 2, y + w / 2, z0, z1, lv))
            out = 1.12 - 0.004 * lv
            if sg > 0:
                b2(mb, 1.08, out, y - w / 2, y + w / 2, z0, z1, col, skip=("-x",))
            else:
                b2(mb, -out, -1.08, y - w / 2, y + w / 2, z0, z1, col, skip=("+x",))
        F.cylY(mb, 0.0, 0.7, -2.04, -2.0, 0.32, 10, K["steel_l"], cap=K["rim"])
    return build


def scrap_hulk(mb):
    # 2.0 x 4.4 x 1.4: tekerleksiz pasli araba enkazi; kirik camlar, sokuk kapi, ezik kaput; yerde oturur
    J = jitter(31)
    # body sides a hair inside the wheel arches; its underside lies on the oil slab
    b2(mb, -0.996, 0.996, -2.2, 2.2, 0.12, 0.72, K["rust2"], top=K["paint_b"], skip=("-z",))
    b2(mb, -0.98, 0.98, -2.2, -1.2, 0.72, 0.86, K["paint_b"], top=F.shade(K["paint_b"], 0.85))
    b2(mb, -0.98, 0.98, 1.4, 2.2, 0.72, 0.82, K["rust3"], top=K["rust2"])
    for x0, x1 in ((-0.9, 0.9),):
        F.ext_y(mb, [(x0, 0.72), (x1, 0.72), (x1 - 0.12, 1.3), (x0 + 0.12, 1.3)], [-1.2, 1.4],
                lambda e, s: K["glass"] if e in (1, 3) else K["paint_b"], cap0=K["glass"], cap1=K["glass"])
    b2(mb, -0.86, 0.86, -1.1, 1.3, 1.3, 1.36, K["rust2"])
    for x in (-1.0, 1.0):
        for y in (-1.4, 1.5):
            b2(mb, x - 0.05 if x > 0 else x - 0.0, x + 0.0 if x > 0 else x + 0.05, y - 0.35, y + 0.35, 0.12, 0.5, K["oil"], skip=("-z",))
    b2(mb, 0.996, 1.04, -0.6, 0.6, 0.2, 0.68, K["rust3"])
    b2(mb, -1.0, 1.0, -2.24, -2.2, 0.3, 0.55, K["steel_d"])
    b2(mb, -1.0, 1.0, 2.2, 2.24, 0.3, 0.55, K["steel_d"])
    b2(mb, -1.0, 1.0, -2.2, 2.2, 0.0, 0.12, K["oil"])


def tyre_pile(mb):
    # 8 x 8 x 3.2: lastik dagi; yatik lastik katmanlari koni gibi daralir, ustte birkac dik lastik
    J = jitter(77)
    prof = [(0.32, 0.0), (0.6, 0.0), (0.62, 0.16), (0.6, 0.32), (0.32, 0.32)]
    cols = [K["tyre"], K["tyre_t"], K["tyre_t"], K["tyre"]]
    z = 0.0
    radius = 3.4
    level = 0
    while radius > 0.4 and z < 3.0:
        count = max(1, int(2 * math.pi * radius / 1.3))
        for i in range(count):
            a = 2 * math.pi * i / count + J(0, 0.3) + level * 0.4
            cx, cy = math.cos(a) * radius, math.sin(a) * radius
            # neighbours in a ring overlap: their flat sides step 5 mm apart (the ring's last differs from its first too)
            st = i % 3
            if i == count - 1 and i > 0 and st == 0:
                st = 1
            zt = z + 0.005 * st
            for k in range(len(prof) - 1):
                pa, pb = prof[k], prof[k + 1]
                for s in range(7):
                    t0, t1 = 2 * math.pi * s / 7, 2 * math.pi * (s + 1) / 7
                    tm = (t0 + t1) / 2
                    q = [(cx + pa[0] * math.cos(t0), cy + pa[0] * math.sin(t0), zt + pa[1]), (cx + pa[0] * math.cos(t1), cy + pa[0] * math.sin(t1), zt + pa[1]),
                         (cx + pb[0] * math.cos(t1), cy + pb[0] * math.sin(t1), zt + pb[1]), (cx + pb[0] * math.cos(t0), cy + pb[0] * math.sin(t0), zt + pb[1])]
                    mb.face(q, cols[k], hint=(math.cos(tm) * (pb[1] - pa[1]), math.sin(tm) * (pb[1] - pa[1]), -(pb[0] - pa[0])))
        # the core under each layer (hidden fill, dark); its top 2 cm under the tyres' tops, no bottom on the ground
        cyl(mb, 0, 0, z, z + 0.3, radius - 0.3, radius - 0.3, 12, K["tyre"], bottom=False)
        z += 0.3
        radius -= 0.5
        level += 1
    # a few standing tyres on top
    for a in (0.3, 2.4, 4.4):
        cx, cy = math.cos(a) * 0.5, math.sin(a) * 0.5
        F.cylY(mb, cx, z + 0.3, cy - 0.15, cy + 0.15, 0.32, 10, K["tyre"], cap=K["rim"])


def crusher(mb):
    # 12 x 6 x 5: araba presi; celik sasi, dort hidrolik kolon, yukarida pres plakasi, icinde ezik bir araba,
    # kontrol kabini, sari-siyah ikaz bantlari
    b2(mb, -6, 6, -3, 3, 0, 0.6, K["steel_dd"], top=K["steel_d"])
    # everything standing on the base slab has no bottom face; columns and rams end inside the frame/plate above
    b2(mb, -4.2, 4.2, -2.4, 2.4, 0.6, 1.4, K["steel_d"], top=K["steel"], skip=("-z",))
    for sx in (-1, 1):
        for sy in (-1, 1):
            b2(mb, sx * 4.2 - 0.35, sx * 4.2 + 0.35, sy * 2.4 - 0.35, sy * 2.4 + 0.35, 0.6, 4.4, K["steel_dd"], skip=("-z",))
            cyl(mb, sx * 3.7, sy * 1.9, 1.4, 4.0, 0.18, 0.18, 10, K["silver_l"], bottom=False)
    b2(mb, -4.4, 4.4, -2.6, 2.6, 3.6, 4.2, K["cat"], top=K["cat_d"], skip=("+y", "-y"))  # the hazard stripes are its long sides
    F.stripes(mb, (0, -2.6, 0), (1, 0, 0), (0, 0, 1), -4.4, 4.4, 3.6, 4.2, 0.6, (K["hz_y"], K["hz_k"]), (0, -1, 0))
    F.stripes(mb, (0, 2.6, 0), (1, 0, 0), (0, 0, 1), -4.4, 4.4, 3.6, 4.2, 0.6, (K["hz_y"], K["hz_k"]), (0, 1, 0))
    b2(mb, -4.6, 4.6, -2.8, 2.8, 4.2, 4.6, K["steel_dd"], top=K["steel_d"])
    # the flattened car inside
    b2(mb, -2.2, 2.2, -1.1, 1.1, 1.4, 1.9, K["paint_r"], top=F.shade(K["paint_r"], 0.85))
    b2(mb, -2.1, 2.1, -1.05, 1.05, 1.9, 2.05, K["rust2"])
    # control cabin at one end
    b2(mb, 4.4, 6.0, -1.4, 1.4, 0.6, 3.2, K["cat"], top=K["steel_d"], skip=("-z",))
    b2(mb, 5.98, 6.02, -1.1, 1.1, 1.8, 2.9, K["glass"])
    b2(mb, 4.6, 5.8, 1.38, 1.42, 1.8, 2.9, K["glass"])
    b2(mb, 4.6, 5.8, -1.42, -1.38, 1.8, 2.9, K["glass"])
    b2(mb, 4.3, 6.1, -1.5, 1.5, 3.2, 3.35, K["steel_dd"])
    # hydraulic tank and pipes
    cyl(mb, -5.2, 0.0, 0.6, 2.4, 0.6, 0.6, 12, K["steel_l"], top=K["steel"], bottom=False)
    beam(mb, (-4.8, 0.4, 2.2), (-3.7, 1.9, 4.0), 0.12, K["hz_k"])
    beam(mb, (-4.8, -0.4, 2.2), (-3.7, -1.9, 4.0), 0.12, K["hz_k"])


def handler(mb):
    # 10 x 4 x 12: hurda tasima makinesi; paletli alt sasi, doner govde, yukseltilmis kabin, havada bom ve kol;
    # miknatis (ayri parca) kolun ucunda +X'te asili
    for sy in (-1, 1):
        b2(mb, -2.6, 2.6, sy * 1.5 - 0.5, sy * 1.5 + 0.5, 0, 1.0, K["tyre_t"], top=K["tyre"])
        for k in range(9):
            x = -2.4 + k * 0.6
            b2(mb, x - 0.05, x + 0.05, sy * 1.5 - 0.52, sy * 1.5 + 0.52, 0.95, 1.02, K["rim"])
    b2(mb, -1.6, 1.6, -1.0, 1.0, 1.0, 1.4, K["steel_dd"])
    b2(mb, -2.4, 1.6, -1.6, 1.6, 1.4, 2.8, K["cat"], top=K["cat_d"])
    b2(mb, -3.2, -2.4, -1.5, 1.5, 1.4, 3.0, K["steel_d"], top=K["steel"])  # counterweight
    # raised cab on a riser
    b2(mb, 0.4, 1.4, -1.6, -0.6, 2.8, 5.6, K["steel_d"])
    b2(mb, 0.0, 1.8, -1.9, -0.3, 5.6, 7.4, K["cat"], top=K["steel_d"])
    b2(mb, 1.78, 1.82, -1.7, -0.5, 6.0, 7.2, K["glass"])
    b2(mb, 0.2, 1.6, -1.92, -1.88, 6.0, 7.2, K["glass"])
    b2(mb, 0.2, 1.6, -0.32, -0.28, 6.0, 7.2, K["glass"])
    # boom up and out, stick reaching down
    beam(mb, (0.8, 0.6, 2.8), (3.6, 0.6, 10.8), 0.7, K["cat"], h=0.9)
    beam(mb, (3.6, 0.6, 10.8), (5.0, 0.6, 6.4), 0.55, K["cat"], h=0.7)
    beam(mb, (1.4, 0.6, 2.9), (3.0, 0.6, 8.0), 0.22, K["silver_l"])
    b2(mb, 4.7, 5.3, 0.3, 0.9, 6.0, 6.4, K["steel_dd"])
    # hanging stub (the magnet's chain starts here)
    b2(mb, 4.95, 5.05, 0.55, 0.65, 5.2, 6.0, K["steel_dd"])


def magnet(mb):
    # 2.6 x 2.6 x 1.2: miknatis; yuvarlak govde, koyu alt yuz, ustte zincir halkasi ve kablolar
    cyl(mb, 0, 0, 0.0, 0.7, 1.3, 1.3, 20, K["steel_d"], top=K["steel"], bcol=K["rim"])
    cyl(mb, 0, 0, 0.7, 0.85, 1.1, 0.9, 20, K["cat"], top=K["cat_d"])
    for a in (0.0, 2.1, 4.2):
        beam(mb, (math.cos(a) * 0.8, math.sin(a) * 0.8, 0.85), (0, 0, 1.2), 0.07, K["steel_dd"])
    cyl(mb, 0, 0, 1.05, 1.2, 0.12, 0.12, 8, K["steel_dd"])


# ================================================================ TAS OCAGI
def quarry_floor(mb):
    # 144 x 144 x 1.0: kirec tasi tozu ve mucir; tekerlek izleri, birikintiler, kaya kirintilari
    # Patches, ruts and puddles each on their own plane 3.5 mm apart (see scrap_floor); the rocks stand on the
    # ground without a bottom face.
    b2(mb, -72, 72, -72, 72, 0, 0.98, K["lime_d"], top=K["lime"])
    J = jitter(13)
    pat = []
    for _ in range(30):
        x, y, s = J(-66, 66), J(-66, 66), J(3, 10)
        pts = [(x + s * math.cos(a) * J(0.55, 1.0), y + s * math.sin(a) * J(0.55, 1.0)) for a in [i * math.pi / 4 for i in range(8)]]
        pat.append((pts, [K["gravel"], K["gravel_l"], K["lime_d"]][int(J(0, 2.99))]))
    for (pts, col), zt in zip(pat, levels([p for p, c in pat], [0.9835, 0.987, 0.9905, 0.994])):
        pprism(mb, pts, 0.98, zt, col, bottom=False)
    pud = []
    for _ in range(8):
        x, y, s = J(-60, 60), J(-60, 60), J(1.5, 4)
        pud.append(octagon(x, y, s, 9, J(0, 1)))
    for pts, zt in zip(pud, levels(pud, [1.004, 1.0075])):
        pprism(mb, pts, 0.98, zt, K["puddle"], bottom=False)
    for _ in range(90):
        x, y, s = J(-68, 68), J(-68, 68), J(0.15, 0.45)
        pprism(mb, octagon(x, y, s, 5, J(0, 6)), 0.98, 1.0 + s * 0.5, K["rock2"] if J(0, 1) > 0.5 else K["rock3"], bottom=False)
    # haul-truck ruts in an arc round the pit
    for k in range(48):
        a0, a1 = 2 * math.pi * k / 48, 2 * math.pi * (k + 1) / 48
        for r in (46.0, 49.5):
            p = [(r * math.cos(a0), r * math.sin(a0)), (r * math.cos(a1), r * math.sin(a1)), ((r + 0.9) * math.cos(a1), (r + 0.9) * math.sin(a1)),
                 ((r + 0.9) * math.cos(a0), (r + 0.9) * math.sin(a0))]
            pprism(mb, p, 0.98, 0.9995, K["lime_dd"], bottom=False)


def quarry_cliff(mb):
    # 2 x 10 x 8: kaya duvari; arena yuzu +X, yatay tabakalar, cikintili, ustu kirik; boyuna dizilir
    L = 5.0
    J = jitter(21)
    bands = [(0.0, 1.2, K["lime_dd"]), (1.2, 2.6, K["strata"]), (2.6, 3.4, K["ochre"]), (3.4, 5.2, K["lime"]), (5.2, 6.1, K["strata"]),
             (6.1, 7.4, K["lime_d"]), (7.4, 8.0, K["moss"])]
    steps = 10
    for (z0, z1, col) in bands:
        for s in range(steps):
            y0, y1 = -L + 2 * L * s / steps, -L + 2 * L * (s + 1) / steps
            out = 0.6 + 0.35 * math.sin(z0 * 1.7 + s * 0.9) + J(-0.15, 0.15)
            b2(mb, -1.0, out, y0, y1, z0, z1, col, top=F.shade(col, 1.08))
    # broken top: a few blocks standing up
    for s in range(6):
        y = -4.2 + s * 1.7
        h = J(0.2, 0.9)
        # bottom just above the moss band's underside, ends off the band steps' faces (y = whole metres)
        b2(mb, -0.8, 0.4, y - 0.58, y + 0.58, 8.0 - 0.6 + 0.005, 8.0 - 0.6 + h, K["rock1"], top=K["moss2"])


def quarry_ledge(mb):
    # 2 x 10 x 3.2: teras kenari; ayni tabakali kaya, daha alcak; ust kenarda emniyet seddi (tas sirasi)
    L = 5.0
    J = jitter(23)
    bands = [(0.0, 1.0, K["lime_dd"]), (1.0, 2.0, K["strata"]), (2.0, 2.8, K["lime_d"])]
    for (z0, z1, col) in bands:
        for s in range(8):
            y0, y1 = -L + 2 * L * s / 8, -L + 2 * L * (s + 1) / 8
            out = 0.5 + 0.3 * math.sin(z0 * 2.1 + s * 1.3) + J(-0.1, 0.1)
            b2(mb, -1.0, out, y0, y1, z0, z1, col, top=F.shade(col, 1.06))
    for s in range(7):
        y = -4.3 + s * 1.43
        pprism(mb, octagon(-0.2, y, 0.55 + J(0, 0.2), 6, J(0, 3)), 2.8, 3.2, K["rock1"] if s % 2 else K["rock3"])


def bench_top(mb):
    # 16 x 10 x 0.5: teras yolu; mucir yuzey, tekerlek izleri
    b2(mb, -8, 8, -5, 5, 0, 0.5, K["lime_dd"], top=K["gravel"])
    for x in (-3.2, -1.6, 1.6, 3.2):
        b2(mb, x - 0.35, x + 0.35, -5, 5, 0.5, 0.505, K["lime_d"], skip=("-z",))


def quarry_ramp(mb):
    # 8 x 10 x 0.5: mucir rampa; iki yanda tas seddi
    b2(mb, -3.6, 3.6, -5, 5, 0, 0.5, K["lime_dd"], top=K["gravel"])
    for s in (-1, 1):
        for k in range(6):
            y = -4.2 + k * 1.7
            pprism(mb, octagon(s * 3.75, y, 0.35, 6, k), 0.2, 0.494, K["rock3"] if k % 2 else K["rock1"])  # tops just under the deck


def crusher_plant(mb):
    # 10 x 10 x 10: birincil kirici; dort ayak ustunde huni, iskele ve korkuluk, motor gövdesi, olugu
    for sx in (-1, 1):
        for sy in (-1, 1):
            lattice(mb, sx * 3.6, sy * 3.6, 0.35, 0, 5.2, 4, 0.14, 0.06, K["steel_d"])
    b2(mb, -4.4, 4.4, -4.4, 4.4, 5.2, 5.5, K["steel_dd"], top=K["steel_d"])
    # the hopper: an upside-down pyramid
    top, bot = 4.0, 1.4
    for (ax, ay), (bx, by) in (((1, -1), (1, 1)), ((1, 1), (-1, 1)), ((-1, 1), (-1, -1)), ((-1, -1), (1, -1))):
        mb.face([(ax * bot, ay * bot, 5.5), (bx * bot, by * bot, 5.5), (bx * top, by * top, 9.2), (ax * top, ay * top, 9.2)], K["cat"], away=(0, 0, 7.5))
    for (x0, x1, y0, y1) in ((-4.1, 4.1, -4.1, -3.7), (-4.1, 4.1, 3.7, 4.1), (-4.1, -3.7, -3.7, 3.7), (3.7, 4.1, -3.7, 3.7)):
        b2(mb, x0, x1, y0, y1, 9.2, 9.6, K["cat_d"], top=K["rust"])
    b2(mb, -3.7, 3.7, -3.7, 3.7, 9.0, 9.4, K["gravel_d"], top=K["gravel"])
    J = jitter(12)
    for _ in range(12):
        pprism(mb, octagon(J(-3, 3), J(-3, 3), J(0.3, 0.6), 6, J(0, 5)), 9.4, 9.4 + J(0.15, 0.4), K["rock3"] if J(0, 1) > 0.5 else K["rock1"],
               bottom=False)
    # crusher body under the hopper
    b2(mb, -1.6, 1.6, -1.6, 1.6, 2.4, 5.2, K["steel"], top=K["steel_d"])
    cylY(mb, 1.6, 4.0, -1.606, 1.606, 0.9, 14, K["steel_dd"], cap=K["silver"])  # flywheel ends 6 mm proud of the body
    # chute out to +Y (the conveyor's end)
    mb.face([(-1.0, 1.6, 2.6), (1.0, 1.6, 2.6), (1.0, 4.8, 1.2), (-1.0, 4.8, 1.2)], K["steel_d"], hint=(0, 0.4, 1))
    # walkway and rails round the hopper
    b2(mb, -5.0, 5.0, -5.0, -4.4, 5.2, 5.35, K["steel_dd"])
    # the X rails stop inside the Y rails at the corners; the posts' tops sit just under the rail tops
    for (x0, x1, y0, y1) in ((-4.95, 4.95, -5.0, -4.95), (-4.95, 4.95, 4.95, 5.0), (-5.0, -4.95, -5.0, 5.0), (4.95, 5.0, -5.0, 5.0)):
        b2(mb, x0, x1, y0, y1, 6.3, 6.38, K["hz_y"])
    for k in range(9):
        t = -5.0 + k * 1.25
        for (x, y) in ((t, -5.0), (t, 5.0), (-5.0, t), (5.0, t)):
            b2(mb, x - 0.03, x + 0.03, y - 0.03, y + 0.03, 5.35, 6.376, K["hz_y"])
    # stairs up one leg
    for k in range(12):
        z = 0.4 + k * 0.4
        b2(mb, 4.4, 5.2, -3.0 + k * 0.4, -2.6 + k * 0.4, z - 0.06, z, K["steel_d"])


def conveyor_truss(mb):
    # 2.2 x 10 x 1.2: bant konveyor kafesi; ustunde mucir tasiyan bant, yaninda servis yolu; boyuna dizilir
    L = 5.0
    for sx in (-1, 1):
        b2(mb, sx * 1.0 - 0.06, sx * 1.0 + 0.06, -L, L, 0.0, 0.12, K["steel_d"])
        b2(mb, sx * 1.0 - 0.06, sx * 1.0 + 0.06, -L, L, 0.9, 1.0, K["steel_d"])
        for k in range(6):
            y0 = -L + k * 2 * L / 5 if k < 5 else L
            ya = -L + k * 2 * L / 5
            if k < 5:
                beam(mb, (sx * 1.0, ya, 0.06), (sx * 1.0, ya + 2 * L / 5, 0.95), 0.06, K["steel_d"])
            b2(mb, sx * 1.0 - 0.05, sx * 1.0 + 0.05, ya - 0.05, ya + 0.05, 0.06, 0.95, K["steel_d"])
    b2(mb, -0.75, 0.75, -L, L, 0.88, 0.94, K["belt"])
    J = jitter(4)
    for k in range(18):
        y = -4.7 + k * 0.55 + J(-0.1, 0.1)
        # neighbours overlap: alternate their tops, no bottom on the belt
        pprism(mb, octagon(J(-0.3, 0.3), y, J(0.15, 0.3), 5, J(0, 5)), 0.94, 1.04 - 0.005 * (k % 2), K["gravel"] if k % 2 else K["gravel_l"],
               bottom=False)
    b2(mb, 1.06, 1.5, -L, L, 0.48, 0.54, K["steel_dd"])
    b2(mb, 1.46, 1.5, -L, L, 0.54, 1.2, K["hz_y"])


def trestle(mb):
    # 2.4 x 1.2 x 6: konveyor ayagi; iki kafes bacak, capraz bag, beton ayak
    for sx in (-1, 1):
        b2(mb, sx * 1.0 - 0.35, sx * 1.0 + 0.35, -0.5, 0.5, 0, 0.4, K["conc_d"], top=K["conc"])
        # chords end inside the cap, the bracing just under it (its faces stay off the cap's ends)
        lattice(mb, sx * 1.0, 0, 0.18, 0.4, 5.75, 4, 0.1, 0.05, K["steel_d"], ctop=5.9)
    for z in (2.0, 4.2):
        beam(mb, (-1.0, 0, z), (1.0, 0, z + 1.6), 0.08, K["steel_d"])
    b2(mb, -1.2, 1.2, -0.3, 0.3, 5.8, 6.0, K["steel_dd"])


def gravel_pile(mb):
    # 10 x 10 x 5: mucir stok yigini; konik, tabakali renk, eteklerde dokulmus taslar
    J = jitter(8)
    prof = [(5.0, 0.0), (4.2, 0.9), (3.2, 2.0), (2.1, 3.2), (1.0, 4.3), (0.0, 5.0)]
    cols = [K["gravel_d"], K["gravel"], K["gravel_l"], K["gravel"], K["gravel_l"]]
    n = 22
    for k in range(len(prof) - 1):
        a, b = prof[k], prof[k + 1]
        for i in range(n):
            t0, t1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            ra0 = a[0] * (1 + 0.06 * noise.noise(Vector((math.cos(t0) * 2, math.sin(t0) * 2, k))))
            ra1 = a[0] * (1 + 0.06 * noise.noise(Vector((math.cos(t1) * 2, math.sin(t1) * 2, k))))
            rb0 = b[0] * (1 + 0.06 * noise.noise(Vector((math.cos(t0) * 2, math.sin(t0) * 2, k + 1))))
            rb1 = b[0] * (1 + 0.06 * noise.noise(Vector((math.cos(t1) * 2, math.sin(t1) * 2, k + 1))))
            q = [(ra0 * math.cos(t0), ra0 * math.sin(t0), a[1]), (ra1 * math.cos(t1), ra1 * math.sin(t1), a[1]),
                 (rb1 * math.cos(t1), rb1 * math.sin(t1), b[1]), (rb0 * math.cos(t0), rb0 * math.sin(t0), b[1])]
            mb.face(q, cols[(k + i // 4) % len(cols)], away=(0, 0, a[1] * 0.3))
    mb.face([(5.0 * math.cos(2 * math.pi * i / n), 5.0 * math.sin(2 * math.pi * i / n), 0) for i in range(n)], K["gravel_d"], hint=(0, 0, -1))
    for _ in range(14):
        a = J(0, 6.28)
        r = J(4.6, 5.0)
        pprism(mb, octagon(math.cos(a) * r, math.sin(a) * r, J(0.15, 0.3), 5, J(0, 5)), 0, J(0.15, 0.3), K["rock3"], bottom=False)


def haul_truck(mb):
    # 5 x 10 x 5.2: dev damperli maden kamyonu; alti dev lastik, sari govde, kabin sol onde, dolu damper
    T = K["cat"]
    for sy, n in ((3.4, 1), (-2.4, 2)):
        for sx in (-1, 1):
            for k in range(n):
                x = sx * (1.9 if n == 1 else (1.5 + k * 0.85))
                # a big tyre on its side axle (along X)
                F.loftX(mb, [(x - 0.42, 1.0), (x - 0.42, 1.25), (x + 0.42, 1.25), (x + 0.42, 1.0)], sy, 1.25, 14,
                        lambda i, kk: K["tyre"] if kk == 1 else K["tyre_t"], cap0=K["rim"], cap1=K["rim"])
    b2(mb, -1.4, 1.4, -4.6, 4.6, 1.0, 2.0, K["steel_dd"])
    b2(mb, -2.4, 2.4, 2.4, 4.9, 2.0, 3.0, T, top=F.shade(T, 0.9))  # front deck
    b2(mb, -2.2, 2.2, 4.8, 5.0, 1.6, 2.8, K["steel_dd"])  # grille
    for sx in (-1.6, 1.6):
        b2(mb, sx - 0.3, sx + 0.3, 4.98, 5.02, 2.3, 2.6, K["lamp"])
    b2(mb, -2.4, -0.6, 3.0, 4.4, 3.0, 4.4, T, top=K["steel_d"])  # cab
    b2(mb, -2.42, -0.58, 3.4, 4.3, 3.4, 4.2, K["glass"])
    b2(mb, -2.2, -0.8, 4.38, 4.42, 3.4, 4.2, K["glass"])
    # the dump body: sloping floor, sides, canopy over the cab
    b2(mb, -2.5, 2.5, -5.0, 2.3, 2.2, 2.5, T)
    for sx in (-1, 1):
        mb.face([(sx * 2.5, -5.0, 2.5), (sx * 2.5, 2.3, 2.5), (sx * 2.5, 2.3, 4.6), (sx * 2.5, -4.4, 4.0)], T, hint=(sx, 0, 0))
        b2(mb, sx * 2.5 - 0.06, sx * 2.5 + 0.06, -4.6, 2.2, 3.0, 3.1, K["cat_d"])
    mb.face([(-2.5, 2.3, 2.5), (2.5, 2.3, 2.5), (2.5, 2.3, 4.6), (-2.5, 2.3, 4.6)], T, hint=(0, 1, 0))
    b2(mb, -2.5, 2.5, 2.3, 4.6, 4.6, 4.75, T, top=K["cat_d"])  # canopy
    # the load of rock, heaped
    J = jitter(3)
    for k in range(16):
        x, y = J(-2.0, 2.0), J(-4.2, 1.8)
        pprism(mb, octagon(x, y, J(0.4, 0.8), 6, J(0, 5)), 3.6, 4.1 + J(0, 0.6), K["rock1"] if k % 2 else K["rock3"], bottom=False)
    b2(mb, -2.4, 2.4, -4.8, 2.2, 2.5, 3.8, K["rock2"], skip=("-z",))


def excavator(mb):
    # 4.5 x 9 x 5: paletli ekskavator; doner govde, kabin, bom yere uzanmis, kepce
    T = K["cat"]
    for sx in (-1, 1):
        b2(mb, sx * 1.6 - 0.5, sx * 1.6 + 0.5, -2.2, 2.2, 0, 0.9, K["tyre_t"], top=K["tyre"])
    b2(mb, -1.2, 1.2, -1.2, 1.2, 0.9, 1.2, K["steel_dd"])
    # the cab's left face stands 4 mm proud of the body's, its floor 4 mm over the body's underside;
    # the counterweight is only the part behind the body
    b2(mb, -1.996, 2.0, -2.6, 1.0, 1.2, 2.6, T, top=K["cat_d"])
    b2(mb, -2.0, 2.0, -2.9, -2.6, 1.2, 2.4, K["steel_d"], skip=("+y",))  # counterweight
    b2(mb, -2.0, -0.6, 0.0, 1.6, 1.204, 3.4, T, top=K["steel_d"])  # cab
    b2(mb, -2.02, -0.58, 0.4, 1.5, 2.2, 3.2, K["glass"])
    b2(mb, -1.8, -0.8, 1.58, 1.62, 2.0, 3.2, K["glass"])
    beam(mb, (0.6, 0.6, 2.2), (0.6, 4.4, 4.6), 0.55, T, h=0.7)
    beam(mb, (0.6, 4.4, 4.6), (0.6, 6.8, 1.0), 0.45, T, h=0.55)
    beam(mb, (0.6, 1.2, 2.0), (0.6, 3.6, 4.0), 0.18, K["silver_l"])
    # bucket on the ground, teeth forward
    b2(mb, -0.3, 1.5, 6.6, 8.2, 0.0, 1.2, K["steel_d"], top=K["steel_dd"])
    for k in range(5):
        x = -0.15 + k * 0.36
        b2(mb, x - 0.08, x + 0.08, 8.2, 8.5, 0.0, 0.15, K["steel_dd"])


def tnt_crates(mb):
    # 1.2 x 1.2 x 1.0: patlayici sandigi; kirmizi tahta, koyu cita, turuncu ikaz rozeti
    b2(mb, -0.6, 0.6, -0.6, 0.6, 0, 1.0, K["tnt"], top=K["tnt_d"])
    for z in (0.08, 0.92):
        b2(mb, -0.62, 0.62, -0.62, 0.62, z - 0.05, z + 0.05, K["wood_d"])
    for sx in (-1, 1):
        for sy in (-1, 1):
            b2(mb, sx * 0.6 - 0.05, sx * 0.6 + 0.05, sy * 0.6 - 0.05, sy * 0.6 + 0.05, 0.004, 0.996, K["wood_d"])  # off the crate's top/bottom
    for (n, t) in (((1, 0, 0), (0, 1, 0)), ((-1, 0, 0), (0, -1, 0)), ((0, 1, 0), (-1, 0, 0)), ((0, -1, 0), (1, 0, 0))):
        c = Vector(n) * 0.61 + Vector((0, 0, 0.5))
        tt = Vector(t)
        up = Vector((0, 0, 1))
        mb.face([tuple(c + tt * 0.22), tuple(c + up * 0.22), tuple(c - tt * 0.22), tuple(c - up * 0.22)], K["orange"], hint=n)


def rock_pile(mb):
    # 6 x 6 x 2.5: kaya yigini; buyuklu kucuklu koseli bloklar
    J = jitter(55)
    for k in range(14):
        a = J(0, 6.28)
        r = J(0, 2.2) if k > 3 else J(0, 0.8)
        x, y = math.cos(a) * r, math.sin(a) * r
        s = J(0.6, 1.3) if k > 3 else J(1.2, 1.7)
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=1, radius=s)
        for v in bm.verts:
            n = v.co.normalized()
            v.co = n * s * (1 + 0.25 * noise.noise(n * 1.9 + Vector((k, 2.0, 1.0))))
            v.co.z *= 0.75
            v.co += Vector((x, y, s * 0.55))
        for f in bm.faces:
            cn = f.calc_center_median()
            col = [K["rock1"], K["rock2"], K["rock3"], K["lime_d"]][int((noise.noise(cn * 0.9) + 1) * 2) % 4]
            mb.face([tuple(v.co) for v in f.verts], col, away=(x, y, s * 0.55))
        bm.free()


PARTS = [
    ("ScrapFloor", scrap_floor, (144, 144, 1.0)),
    ("ScrapFence", scrap_fence, (1.5, 10, 3.2)),
]
for _name, _key in PAINTS.items():
    PARTS.append(("ScrapCube" + _name, crushed_cube(_key), (2.2, 4.0, 1.4)))
PARTS += [
    ("ScrapHulk", scrap_hulk, (2.0, 4.4, 1.4)),
    ("ScrapTyrePile", tyre_pile, (8, 8, 3.2)),
    ("ScrapCrusher", crusher, (12, 6, 5)),
    ("ScrapHandler", handler, (10, 4, 12)),
    ("ScrapMagnet", magnet, (2.6, 2.6, 1.2)),
    ("QuarryFloor", quarry_floor, (144, 144, 1.0)),
    ("QuarryCliff", quarry_cliff, (2, 10, 8)),
    ("QuarryLedge", quarry_ledge, (2, 10, 3.2)),
    ("QuarryBenchTop", bench_top, (16, 10, 0.5)),
    ("QuarryRamp", quarry_ramp, (8, 10, 0.5)),
    ("QuarryCrusher", crusher_plant, (10, 10, 10)),
    ("QuarryConveyor", conveyor_truss, (2.2, 10, 1.2)),
    ("QuarryTrestle", trestle, (2.4, 1.2, 6)),
    ("QuarryGravelPile", gravel_pile, (10, 10, 5)),
    ("QuarryTruck", haul_truck, (5, 10, 5.2)),
    ("QuarryExcavator", excavator, (4.5, 9, 5)),
    ("QuarryTNT", tnt_crates, (1.2, 1.2, 1.0)),
    ("QuarryRocks", rock_pile, (6, 6, 2.5)),
]
TRI_MAX = {"ScrapFloor": 2000, "QuarryFloor": 4000, "ScrapTyrePile": 9000, "QuarryCrusher": 6000, "ScrapHandler": 4000}
OUT_BLEND = os.path.join(F.BASE, "ArtSource", "Party", "BombArenas.blend")
OUT_REPORT = os.path.join(HERE, "bomb_arenas_report.json")


def main():
    # BOMB_ARENA_ONLY=ScrapFloor,QuarryTNT : export only these keys (all parts are still built: the .blend and report stay whole)
    # BOMB_ARENA_OUT=<dir>                 : export the FBX there instead of Assets (scratch builds); skips .blend, report, renders
    only = [k.strip() for k in os.environ.get("BOMB_ARENA_ONLY", "").split(",") if k.strip()]
    scratch = os.environ.get("BOMB_ARENA_OUT", "")
    A.new_scene()
    objs = []
    for key, fn, dims in PARTS:
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
        raw, rc = F.fit(ob, dims)
        objs.append((key, ob, dims, raw, rc))
        print("BUILT", key)
    x = 0.0
    for key, ob, dims, raw, rc in objs:
        x += dims[0] / 2
        ob.location = (x, 0, dims[2] / 2)
        x += dims[0] / 2 + 8
    sel = [o for o in objs if not only or o[0] in only]
    if scratch:
        F.OUT_FBX = scratch
        F.export_all(sel)
        print("EXPORTED", len(sel), "->", scratch)
        return
    A.finish(OUT_BLEND)
    F.export_all(sel)
    print("EXPORTED", len(sel))
    rep = []
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        rep.append({"key": key, "target": list(dims), "measured": [round(ob.dimensions[i], 3) for i in range(3)], "tris": tris,
                    "tris_ok": tris <= TRI_MAX.get(key, 3000), "uv_in_cells": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)
    print("REPORT_WRITTEN", OUT_REPORT)
    if os.environ.get("BOMB_ARENA_RENDERS") == "1":
        try:
            F.render_all(sel)
            print("RENDERS_DONE")
        except Exception as e:
            print("RENDER_FAILED", repr(e))


if __name__ == "__main__":
    main()
