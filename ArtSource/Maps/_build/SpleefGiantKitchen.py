# -*- coding: utf-8 -*-
# spleef map "Dev Mutfak": a giant chocolate bar over a baking tray on a kitchen counter, an oven beside it
# run: blender -b --factory-startup --python ArtSource/Maps/_build/SpleefGiantKitchen.py
# out: Assets/_Game/Art/Resources/Party/SpleefKitchen*.fbx, ArtSource/Maps/SpleefGiantKitchen.blend, SpleefGiantKitchen_report.json
# dims (X, Y, Z) = Unity (x, z, height); a thing with a front shows it toward -Y (Unity -z), the code turns it
# a square's top is the collider's top (z = +0.5): body 0.47, embossing on rungs 0.485 and 0.5
# the sizes in SpleefMode.Map.GiantKitchen.cs are the "dims" of the report
import bpy, bmesh, math, os, sys, json, random

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402

A = F.A
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "SpleefGiantKitchen.blend")
OUT_REPORT = os.path.join(HERE, "SpleefGiantKitchen_report.json")

UP = (0, 0, 1)
DOWN = (0, 0, -1)

CH_SIDE, CH_TOP, CH_LIGHT, CH_PANEL = "#5E3419", "#69391C", "#8A4A24", "#734D29"
STEEL, STEEL_L, STEEL_M, STEEL_D = "#B6BDC4", "#C9CDD2", "#8F979F", "#5A5F66"
DARK, BLACK = "#2B2B30", "#1F1F24"

H = 3.96       # half a square (a cell is 8 m, 7.92 m of it body: the game's own cell gap)


def inset(pts, by):
    """Every vertex moved inward (left of a CCW outline) along its bisector, the miter limited."""
    n = len(pts)
    out = []
    for i in range(n):
        ax, ay = pts[i - 1]
        bx, by_ = pts[i]
        cx, cy = pts[(i + 1) % n]
        e0 = (bx - ax, by_ - ay)
        e1 = (cx - bx, cy - by_)
        l0 = math.hypot(*e0)
        l1 = math.hypot(*e1)
        n0 = (-e0[1] / l0, e0[0] / l0)
        n1 = (-e1[1] / l1, e1[0] / l1)
        mx, my = n0[0] + n1[0], n0[1] + n1[1]
        m = math.hypot(mx, my)
        mx, my = mx / m, my / m
        k = by / max(0.5, mx * n0[0] + my * n0[1])
        out.append((bx + mx * k, by_ + my * k))
    return out


def disc(cx, cy, r, n=10, rot=0.0):
    return [(cx + r * math.cos(rot + 2 * math.pi * i / n), cy + r * math.sin(rot + 2 * math.pi * i / n)) for i in range(n)]


def lens(cx, cy, length, width, turn=0.0):
    pts = [(-length, 0), (-length * 0.4, -width), (length * 0.4, -width), (length, 0), (length * 0.4, width), (-length * 0.4, width)]
    c, s = math.cos(turn), math.sin(turn)
    return [(cx + x * c - y * s, cy + x * s + y * c) for x, y in pts]


def flat(mb, pts, z, col, hint=UP):
    mb.face([(p[0], p[1], z) for p in pts], col, hint=hint)


def ball(mb, cx, cy, cz, r, col, n=8, rows=4):
    prof = [(r * math.sin(math.pi * k / rows), cz - r * math.cos(math.pi * k / rows)) for k in range(rows + 1)]
    F.revolve(mb, prof, n, [col] * rows, cx=cx, cy=cy)


def square_outline(c=0.14):
    return [(-H + c, -H), (H - c, -H), (H, -H + c), (H, H - c), (H - c, H), (-H + c, H), (-H, H - c), (-H, -H + c)]


BITE_R, BITE_OUT, BITE_X = 0.95, 0.25, 0.8


def bite_outline(c=0.14):
    """The square with two tooth marks in its +Y edge, 0.7 m deep: shallower than the embossed panel's margin."""
    reach = math.sqrt(BITE_R ** 2 - BITE_OUT ** 2)
    dip = math.sqrt(BITE_R ** 2 - BITE_X ** 2)

    def arc(cx, a0, a1, n=6):
        return [(cx + BITE_R * math.cos(a0 + (a1 - a0) * k / n), H + BITE_OUT + BITE_R * math.sin(a0 + (a1 - a0) * k / n)) for k in range(n + 1)]
    first = arc(BITE_X, math.atan2(-BITE_OUT, reach), math.atan2(-dip, -BITE_X))
    second = arc(-BITE_X, math.atan2(-dip, BITE_X), math.atan2(-BITE_OUT, -reach))
    p = [(-H + c, -H), (H - c, -H), (H, -H + c), (H, H - c), (H - c, H)]
    p += first + second[1:]
    p += [(-H + c, H), (-H, H - c), (-H, -H + c)]
    return p


def cell(bite):
    def build(mb):
        out = bite_outline() if bite else square_outline()
        top = inset(out, 0.42)
        n = len(out)
        zs, zr, zt = -0.5, 0.33, 0.47
        for i in range(n):
            a, b = out[i], out[(i + 1) % n]
            hint = (b[1] - a[1], a[0] - b[0], 0)
            bitten = bite and abs(a[0]) < 1.8 and abs(b[0]) < 1.8 and min(a[1], b[1]) < H - 1e-4 and a[1] > 0
            mb.face([(a[0], a[1], zs), (b[0], b[1], zs), (b[0], b[1], zr), (a[0], a[1], zr)], CH_LIGHT if bitten else CH_SIDE, hint=hint)
            c, d = top[i], top[(i + 1) % n]
            mb.face([(a[0], a[1], zr), (b[0], b[1], zr), (d[0], d[1], zt), (c[0], c[1], zt)], CH_LIGHT, hint=UP)
        flat(mb, top, zt, CH_TOP)
        flat(mb, out, zs, CH_SIDE, DOWN)
        # embossing: a panel, a frame on it and a diamond in the middle
        p = H - 1.25
        flat(mb, [(-p, -p), (p, -p), (p, p), (-p, p)], 0.485, CH_PANEL)
        f0, f1 = H - 1.75, H - 2.0
        flat(mb, [(-f0, -f0), (f0, -f0), (f0, -f1), (-f0, -f1)], 0.5, CH_LIGHT)
        flat(mb, [(-f0, f1), (f0, f1), (f0, f0), (-f0, f0)], 0.5, CH_LIGHT)
        flat(mb, [(-f0, -f1), (-f1, -f1), (-f1, f1), (-f0, f1)], 0.5, CH_LIGHT)
        flat(mb, [(f1, -f1), (f0, -f1), (f0, f1), (f1, f1)], 0.5, CH_LIGHT)
        flat(mb, [(0.95, 0), (0, 0.95), (-0.95, 0), (0, -0.95)], 0.5, CH_TOP)
    return build


def nuts(mb):
    for x, y, r in ((-1.5, -1.1, 0.72), (1.45, -1.5, 0.62), (0.25, 0.45, 0.8), (-1.25, 1.6, 0.58), (1.7, 1.35, 0.68)):
        F.revolve(mb, [(r, 0), (r * 0.92, 0.07), (r * 0.6, 0.135), (0, 0.16)], 8, ["#B07A45", "#C48D55", "#D9C79E"], rot=x, cx=x, cy=y)


def sprinkles(mb):
    rng = random.Random(11)
    cols = ["#D62828", "#F2C230", "#5CC8F2", "#8FC35A", "#F2F2ED", "#FF73B3"]
    placed = []
    for i in range(14):
        for _ in range(60):
            x, y = rng.uniform(-2.5, 2.5), rng.uniform(-2.5, 2.5)
            if all((x - px) ** 2 + (y - py) ** 2 > 1.3 ** 2 for px, py in placed):
                break
        placed.append((x, y))
        a = rng.uniform(0, math.pi)
        dx, dy = 0.55 * math.cos(a), 0.55 * math.sin(a)
        F.beam(mb, (x - dx, y - dy, 0.08), (x + dx, y + dy, 0.08), 0.26, cols[i % len(cols)], 0.16)


def rrect(hw, hh, r, ins, seg=4):
    hw -= ins
    hh -= ins
    r = max(0.5, r - ins)
    pts = []
    for cx, cy, a0 in ((hw - r, hh - r, 0), (-hw + r, hh - r, 90), (-hw + r, -hh + r, 180), (hw - r, -hh + r, 270)):
        for k in range(seg + 1):
            a = math.radians(a0 + 90 * k / seg)
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return pts


def ring_loft(mb, rings, bands):
    """rings: [(outline, z)], bands: [(colour, 'out' | 'in' | 'up')] between them."""
    for k in range(len(rings) - 1):
        (p0, z0), (p1, z1) = rings[k], rings[k + 1]
        col, way = bands[k]
        n = len(p0)
        for i in range(n):
            j = (i + 1) % n
            q = [(p0[i][0], p0[i][1], z0), (p0[j][0], p0[j][1], z0), (p1[j][0], p1[j][1], z1), (p1[i][0], p1[i][1], z1)]
            cx = sum(v[0] for v in q) / 4
            cy = sum(v[1] for v in q) / 4
            hint = UP if way == "up" else (cx, cy, 0) if way == "out" else (-cx, -cy, 0)
            mb.face(q, col, hint=hint)


def tray(mb):
    # 220 x 220 x 6: the code stretches it to the floor's width
    hw, r = 110.0, 16.0
    steps = [(5.0, 0.0), (1.0, 5.0), (0.0, 5.4), (0.0, 6.0), (1.6, 6.0), (2.6, 5.2), (6.6, 1.0)]
    rings = [(rrect(hw, hw, r, ins), z) for ins, z in steps]
    ring_loft(mb, rings, [(STEEL_M, "out"), (STEEL, "out"), (STEEL_L, "out"), (STEEL_L, "up"), (STEEL, "in"), ("#9AA1A9", "in")])
    flat(mb, rings[-1][0], 1.0, STEEL_M)
    flat(mb, rings[0][0], 0.0, STEEL_D, DOWN)
    # baking paper, crumbs and grease on it
    c, s = math.cos(math.radians(1.5)), math.sin(math.radians(1.5))
    flat(mb, [(x * c - y * s, x * s + y * c) for x, y in ((-95, -98), (95, -98), (95, 98), (-95, 98))], 1.25, "#EBDDBE")
    rng = random.Random(3)
    for i in range(16):
        x, y = rng.uniform(-84, 84), rng.uniform(-86, 86)
        if i % 3 == 0:
            flat(mb, lens(x, y, rng.uniform(5, 9), rng.uniform(2, 3.5), rng.uniform(0, 3)), 1.5, "#D9C79E")
        else:
            flat(mb, disc(x, y, rng.uniform(1.2, 3.0), 7, rng.uniform(0, 1)), 1.5, CH_SIDE if i % 2 else CH_LIGHT)


def board(mb):
    # 264 x 264 x 18 butcher block under the tray
    hw, n = 132.0, 12
    w = 2 * hw / n
    tones = ["#B07A45", "#C48D55", "#9A5A3C"]
    rng = random.Random(8)
    F.b2(mb, -hw, hw, -hw, hw, 0, 17.6, "#8A6A2E", top="#6B4A2E")
    last = None
    for i in range(n):
        tone = rng.choice([t for t in tones if t != last])
        last = tone
        x0 = -hw + i * w
        F.b2(mb, x0 + 0.2, x0 + w - 0.2, -hw + 0.2, hw - 0.2, 17.6, 18.0, tone, skip=("-z",))
    for s in (-1, 1):
        F.bs(mb, s * hw, s * (hw + 0.3), -40, 40, 5, 12, "#5E4A36")


def counter(mb):
    # 700 x 560 x 300: stone top on cabinets, fronts on the south and the two ends; the code stretches it a little to the room
    W, D = 350.0, 280.0
    stone, stone_d, vein = "#D0CFC8", "#B9B8B0", "#9E9C94"
    cab, front, kick = "#46657D", "#5F8FAE", "#2A3A47"
    F.b2(mb, -W, W, -D, D, 270, 299.7, stone_d, top=stone)
    rng = random.Random(21)
    for i in range(18):
        x, y = rng.uniform(-W + 80, W - 80), rng.uniform(-D + 30, D - 30)
        flat(mb, lens(x, y, rng.uniform(30, 75), rng.uniform(1.2, 2.6), rng.uniform(-0.5, 0.5)), 300.0, vein if i % 3 else stone_d)
    F.b2(mb, -W + 14, W - 14, -D + 14, D, 24, 270, cab, skip=("+z",))
    F.b2(mb, -W + 22, W - 22, -D + 26, D, 0, 24, kick, skip=("+z",))
    y = -D + 14
    m = (2 * W - 28) / 6
    for i in range(6):
        x0 = -W + 14 + i * m
        F.b2(mb, x0 + 4, x0 + m - 4, y - 3, y, 218, 262, front, skip=("+y",))
        F.beam(mb, (x0 + m / 2 - 18, y - 6, 240), (x0 + m / 2 + 18, y - 6, 240), 3, STEEL_L)
        F.b2(mb, x0 + 4, x0 + m - 4, y - 3, y, 32, 210, front, skip=("+y",))
        hx = x0 + (m - 16 if i % 2 == 0 else 16)
        F.beam(mb, (hx, y - 6, 150), (hx, y - 6, 196), 3, STEEL_L)
    m = (2 * D - 14) / 4
    for s in (-1, 1):
        for j in range(4):
            y0 = -D + 14 + j * m
            F.bs(mb, s * (W - 14), s * (W - 11), y0 + 4, y0 + m - 4, 32, 262, front)
            F.beam(mb, (s * (W - 8), y0 + 16, 150), (s * (W - 8), y0 + 16, 196), 3, STEEL_L)


def tiles(mb):
    # 256 x 6 x 128 of wall: 8 x 4 tiles of 32 m in their grout, front -Y
    rng = random.Random(4)
    F.b2(mb, -128, 128, 0, 4, 0, 128, "#B9B8B0")
    for i in range(8):
        for j in range(4):
            r = rng.random()
            col = "#A9C9E8" if r < 0.12 else "#8FB4D9" if r < 0.18 else "#EFEFEA" if r < 0.5 else "#F2F2ED"
            F.b2(mb, -128 + i * 32 + 0.6, -128 + (i + 1) * 32 - 0.6, -2, 0, j * 32 + 0.6, (j + 1) * 32 - 0.6, col, skip=("+y",))


OVEN_WINDOW = (-74.0, 74.0, 20.0, 80.0)   # x0, x1, z0, z1 on the door, at y = -61.3


def oven(mb):
    # counter-top oven, 190 wide: door and its window toward -Y, knobs in a strip over it
    for sx in (-78, 78):
        for sy in (-40, 44):
            F.cyl(mb, sx, sy, 0, 6, 7, 7, 8, BLACK)
    F.b2(mb, -95, 95, -56, 60, 6, 115, STEEL, top=STEEL_L)
    F.b2(mb, -88, 88, -61, -56, 12, 88, DARK, skip=("+y",))
    x0, x1, z0, z1 = OVEN_WINDOW
    front = (0, -1, 0)
    mb.face([(x0, -61.3, z0), (x1, -61.3, z0), (x1, -61.3, z1), (x0, -61.3, z1)], CH_SIDE, hint=front)
    for z in (40.0, 58.0):
        mb.face([(x0, -61.5, z), (x1, -61.5, z), (x1, -61.5, z + 1.6), (x0, -61.5, z + 1.6)], "#2B2B2B", hint=front)
    for z in (z0 + 4, z1 - 7):
        mb.face([(x0 + 6, -61.5, z), (x1 - 6, -61.5, z), (x1 - 6, -61.5, z + 3), (x0 + 6, -61.5, z + 3)], "#FF8A1F", hint=front)
    # a tray of buns on the lower rack
    for k in range(5):
        cx = -48 + k * 24
        mb.face([(cx - 9, -61.5, 41.6), (cx + 9, -61.5, 41.6), (cx + 7, -61.5, 49), (cx - 7, -61.5, 49)], "#C48D55", hint=front)
    F.loftX(mb, [(-72, 2.8), (72, 2.8)], -70, 84, 8, lambda i, k: STEEL_L, cap0=STEEL_L, cap1=STEEL_L)
    for sx in (-62, 62):
        F.b2(mb, sx - 2.5, sx + 2.5, -70, -61, 82, 86, STEEL_M, skip=("+y",))
    F.b2(mb, -88, 88, -58, -56, 92, 111, "#3A3C41", skip=("+y",))
    for k, cx in enumerate((-60, -20, 20, 60)):
        F.cylY(mb, cx, 101.5, -65, -58, 7.5, 10, "#E6E6EA")
        a = math.radians((70, 150, 30, 100)[k])
        F.beam(mb, (cx, -65.4, 101.5), (cx + 6 * math.cos(a), -65.4, 101.5 + 6 * math.sin(a)), 1.6, DARK, 0.8)
    F.cylY(mb, 0, 101.5, -59.5, -58, 3, 8, "#D91F1F")
    for i in range(7):
        x = -60 + i * 20
        flat(mb, [(x - 6, 20), (x + 6, 20), (x + 6, 48), (x - 6, 48)], 115.15, "#3A3C41")


def pot(mb):
    red, red_d, cream = "#D9453A", "#A82A22", "#EFEFEA"
    F.revolve(mb, [(38, 0), (44, 4), (44, 56), (46, 57.5), (46, 60), (44, 60)], 20, [red_d, red, red, cream, cream])
    F.revolve(mb, [(44.5, 60), (43, 63), (22, 68), (8, 70), (0, 70)], 20, [STEEL, STEEL_L, STEEL_L, STEEL])
    F.cyl(mb, 0, 0, 70, 75, 3, 3, 8, BLACK)
    F.cyl(mb, 0, 0, 75, 78, 6.5, 6.5, 10, BLACK)
    for s in (-1, 1):
        F.beam(mb, (s * 45, -9, 48), (s * 56, -9, 48), 4, BLACK, 3)
        F.beam(mb, (s * 56, -11, 48), (s * 56, 11, 48), 4, BLACK, 3)
        F.beam(mb, (s * 56, 9, 48), (s * 45, 9, 48), 4, BLACK, 3)


def bowl(mb):
    F.revolve(mb, [(22, 0), (26, 3), (50, 38), (55, 46), (56, 49), (53, 49), (47, 39)], 20,
              ["#4F7FB0", "#5F8FAE", "#5F8FAE", "#8CBFE6", "#F4ECD8", "#F4ECD8"])
    flat(mb, disc(0, 0, 47.4, 20), 39.0, CH_TOP)
    for k in range(5):
        a = k * 1.9
        flat(mb, lens(18 * math.cos(a) * (0.5 + k * 0.2), 18 * math.sin(a) * (0.5 + k * 0.2), 9 + k * 2.2, 1.6, a + 1.4), 39.3, CH_LIGHT)


def whisk(mb):
    # stands on its head: wires z 0..58, handle above
    for k in range(5):
        a = math.pi * k / 5
        ca, sa = math.cos(a), math.sin(a)
        half = []
        for i in range(9):
            w = 1 - i / 8
            z = 58 * w ** (1 / 0.65)
            half.append((1.5 * z / 58 + 16 * math.sin(math.pi * w), z))
        loop = half + [(-r, z) for r, z in reversed(half[:-1])]
        for i in range(len(loop) - 1):
            (r0, z0), (r1, z1) = loop[i], loop[i + 1]
            F.beam(mb, (r0 * ca, r0 * sa, z0), (r1 * ca, r1 * sa, z1), 1.2, STEEL_L)
    F.cyl(mb, 0, 0, 55, 62, 3.6, 5, 10, STEEL_M)
    F.cyl(mb, 0, 0, 62, 116, 4.4, 5.4, 10, STEEL)
    F.cyl(mb, 0, 0, 116, 120, 5.4, 3.6, 10, STEEL_M)


def pin(mb):
    # along X, lying on z = 0
    st = [(-85, 2.5), (-83, 4.6), (-66, 5.2), (-60, 3.4), (-56, 3.4), (-55.8, 11), (55.8, 11), (56, 3.4), (60, 3.4), (66, 5.2), (83, 4.6), (85, 2.5)]

    def col(i, k):
        if k in (4, 6):
            return "#B07A45"
        if k == 5:
            return "#C48D55"
        return STEEL_M if k in (3, 7) else "#A82A22"
    F.loftX(mb, st, 0, 11, 14, col, cap0="#A82A22", cap1="#A82A22")


def jar(content, lid, fill=36.0):
    def build(mb):
        F.revolve(mb, [(17, 0), (20, 2.5), (20, fill)], 14, [content, content])
        F.revolve(mb, [(20, fill), (20, 42), (18.5, 46), (15, 49), (15, 52)], 14, ["#BFEAFA", "#BFEAFA", "#BFEAFA", "#D2FCFF"])
        F.revolve(mb, [(16.5, 52), (16.5, 58), (15, 59.5), (0, 59.5)], 14, [lid, lid, lid])
    return build


def egg(mb):
    st = []
    for i in range(11):
        t = 2 * i / 10 - 1
        st.append((9.5 * t, 7 * math.sqrt(max(0.0, 1 - t * t)) * (1 - 0.14 * t)))
    F.loftX(mb, st, 0, 7.6, 10, lambda i, k: "#F6C9A8")


def chip(mb):
    F.revolve(mb, [(9, 0), (9.5, 2), (7, 6), (2.5, 10), (0, 12.5)], 10, [CH_SIDE, CH_TOP, CH_TOP, CH_LIGHT])


def fridge(mb):
    body, door = "#8FB4D9", "#A9C9E8"
    for sx in (-130, 130):
        for sy in (-95, 105):
            F.b2(mb, sx - 10, sx + 10, sy - 10, sy + 10, 0, 12, BLACK, skip=("+z",))
    F.b2(mb, -150, 150, -115, 125, 12, 700, body)
    F.b2(mb, -146, 146, -127, -115, 20, 478, door, skip=("+y",))
    F.b2(mb, -146, 146, -127, -115, 490, 694, door, skip=("+y",))
    for z0, z1 in ((360, 460), (505, 585)):
        F.beam(mb, (-122, -137, z0), (-122, -137, z1), 6, STEEL_L)
        for z in (z0 + 8, z1 - 8):
            F.b2(mb, -124, -120, -137, -127, z - 3, z + 3, STEEL_M, skip=("+y",))
    # magnets, one holding a blank note
    F.b2(mb, 20, 62, -128, -127, 372, 418, "#F4ECD8", skip=("+y",))
    for x, z, c in ((41, 416, "#D62828"), (92, 372, "#F2C230"), (-10, 330, "#3FAF5B"), (70, 590, "#2E7DFF")):
        F.b2(mb, x - 8, x + 8, -130.5, -128.2, z - 8, z + 8, c, skip=("+y",))


def window(mb):
    # 440 x 380 frame, open panes (the code puts the daylight behind), a sill with two herb pots; the room is toward -Y
    fr, W, T, top = "#F2F2ED", 220.0, 14.0, 380.0
    F.b2(mb, -W, W, -8, 8, 0, T, fr)
    F.b2(mb, -W, W, -8, 8, top - T, top, fr)
    for s in (-1, 1):
        F.bs(mb, s * (W - T), s * W, -8, 8, T, top - T, fr)
    F.b2(mb, -5, 5, -6, 6, T, top - T, fr)
    F.b2(mb, -W + T, -5, -6, 6, 225, 235, fr)
    F.b2(mb, 5, W - T, -6, 6, 225, 235, fr)
    F.b2(mb, -W - 12, W + 12, -42, 8, -12, 0, "#EFEFEA")
    for x, leaf, leaf2 in ((-120, "#579940", "#6EAD4D"), (95, "#4F8F45", "#78B35E")):
        F.cyl(mb, x, -22, 0, 24, 13, 17, 10, "#B5553C", bottom=False, top="#5E4A36")
        F.cyl(mb, x, -22, 21, 25, 18.5, 18.5, 10, "#C46A45", top="#5E4A36")
        for dx, dy, dz, r, c in ((0, 0, 40, 13, leaf), (-9, 3, 34, 9, leaf2), (9, -3, 36, 10, leaf2), (2, 5, 51, 8, leaf)):
            ball(mb, x + dx, -22 + dy, dz, r, c)


CELL = (2 * H, 2 * H, 1.0)
PARTS = [
    ("SpleefKitchenCell", cell(False), CELL),
    ("SpleefKitchenCellBite", cell(True), CELL),
    ("SpleefKitchenNuts", nuts, None),
    ("SpleefKitchenSprinkles", sprinkles, None),
    ("SpleefKitchenTray", tray, (220, 220, 6)),
    ("SpleefKitchenBoard", board, None),
    ("SpleefKitchenCounter", counter, (700, 560, 300)),
    ("SpleefKitchenTiles", tiles, (256, 6, 128)),
    ("SpleefKitchenOven", oven, None),
    ("SpleefKitchenPot", pot, None),
    ("SpleefKitchenBowl", bowl, None),
    ("SpleefKitchenWhisk", whisk, None),
    ("SpleefKitchenPin", pin, None),
    ("SpleefKitchenJar", jar("#D9C79E", "#D9453A"), None),
    ("SpleefKitchenJarCocoa", jar("#5E3419", "#F2C230", 30.0), None),
    ("SpleefKitchenEgg", egg, None),
    ("SpleefKitchenChip", chip, None),
    ("SpleefKitchenFridge", fridge, None),
    ("SpleefKitchenWindow", window, None),
]


def triangulate(ob):
    """Concave n-gons (the bitten square) cut here, with the palette UVs kept, not by whatever imports them."""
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
    new_cells = A.finish(OUT_BLEND)
    F.export_all(objs)
    rep = []
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        rep.append({"key": key, "dims": [round(v, 3) for v in dims], "raw": [round(v, 3) for v in raw], "centre": [round(v, 3) for v in rc], "tris": tris, "uv_in_cells": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "new_palette_cells": len(new_cells), "parts": rep}, f, indent=1)
    print("REPORT_WRITTEN", OUT_REPORT)


if __name__ == "__main__":
    main()
