"""The paint war's places: an old paint works, a frozen lake among peaks, a tulip garden by a mill, a walled yard of painters between the sheds and the railway.
Each is built round its mask (Resources/PaintMaps/Paint<Name>Mask.txt, 40 x 40 cells of 3 m, '#' no paint): what stands on the floor stands
on those cells, and the rim follows them, so the score still counts what can be painted. Drawn on y = 0; the mode's paint lies at 0.035."""
import math, os
from SumoPlaces import At, box, loft, panel, smooth, fbm, sea, dashes, tyre_marks, crate_box, train, TRAIN, BOXES
from SumoTower import beam, strip
from SumoKit import walk, moved, inside
from PartyKit import *
from PartyRinks import chalet
from PartyDerby import parked, PAINTS, LEAVES, TS, lid, village

CELL, N = 3.0, 40
HERE = os.path.dirname(os.path.abspath(__file__))


class Mask:
    def __init__(self, name):
        path = os.path.join(HERE, '..', '..', '..', 'Assets', '_Game', 'Resources', 'PaintMaps', f'Paint{name}Mask.txt')
        self.rows = open(path).read().split()
        out, todo = set(), [(-1, -1)]
        while todo:
            c = todo.pop()
            if c in out or not all(-1 <= k <= N for k in c) or self.hard(*c) is False:
                continue
            out.add(c)
            todo += [(c[0] + i, c[1] + j) for i, j in ((1, 0), (-1, 0), (0, 1), (0, -1))]
        self.out = out

    def hard(self, x, z):
        return True if not (0 <= x < N and 0 <= z < N) else self.rows[z][x] == '#'

    def outside(self, x, z):
        """0 on the floor .. 1 beyond it, run smoothly between the middles of the cells."""
        u, v = (x + 60) / CELL - 0.5, (z + 60) / CELL - 0.5
        i, j = math.floor(u), math.floor(v)
        f, g = u - i, v - j
        at = lambda a, c: 1.0 if (a, c) in self.out or not (0 <= a < N and 0 <= c < N) else 0.0
        return (at(i, j) * (1 - f) + at(i + 1, j) * f) * (1 - g) + (at(i, j + 1) * (1 - f) + at(i + 1, j + 1) * f) * g

    def rim(self, n=72, soft=2):
        """The floor's edge as a closed line, seen from the middle."""
        far = []
        for k in range(n):
            a, r = 2 * math.pi * k / n, 74.0
            while r > 5 and self.outside(r * math.cos(a), r * math.sin(a)) > 0.5:
                r -= 0.25
            far.append(r)
        for _ in range(soft):
            far = [(far[k - 1] + 2 * far[k] + far[(k + 1) % n]) / 4 for k in range(n)]
        self.far = far
        return [(r * math.cos(2 * math.pi * k / n), r * math.sin(2 * math.pi * k / n)) for k, r in enumerate(far)]

    def edge(self, x, z):
        """Metres past the rim, outwards."""
        n = len(self.far)
        t = (math.atan2(z, x) / (2 * math.pi) % 1.0) * n
        i = int(t) % n
        return math.hypot(x, z) - (self.far[i] * (1 - t % 1) + self.far[(i + 1) % n] * (t % 1))

    def room(self, x, z):
        """How far from a place the nearest cell's middle is that can be painted."""
        return min(math.hypot((i + 0.5) * CELL - 60 - x, (j + 0.5) * CELL - 60 - z) for i in range(N) for j in range(N) if not self.hard(i, j))

    def islands(self):
        """What stands on the floor: each clump of solid cells as (x, z, yaw, long, wide), long along its own z."""
        seen, found = set(), []
        for z in range(N):
            for x in range(N):
                if not self.hard(x, z) or (x, z) in seen or (x, z) in self.out:
                    continue
                todo, cells = [(x, z)], []
                while todo:
                    c = todo.pop()
                    if c in seen or c in self.out or not self.hard(*c):
                        continue
                    seen.add(c)
                    cells.append(c)
                    todo += [(c[0] + i, c[1] + j) for i in (-1, 0, 1) for j in (-1, 0, 1)]
                pts = [((c[0] + 0.5) * CELL - 60, (c[1] + 0.5) * CELL - 60) for c in cells]
                mx, mz = sum(p[0] for p in pts) / len(pts), sum(p[1] for p in pts) / len(pts)
                xx, zz, xz = (sum(f(p) for p in pts) for f in (lambda p: (p[0] - mx) ** 2, lambda p: (p[1] - mz) ** 2, lambda p: (p[0] - mx) * (p[1] - mz)))
                yaw = 0.5 * math.atan2(2 * xz, zz - xx) if abs(xx - zz) + abs(xz) > 1 else 0.0
                s, c = math.sin(yaw), math.cos(yaw)
                along, across = [(p[0] - mx) * s + (p[1] - mz) * c for p in pts], [(p[0] - mx) * c - (p[1] - mz) * s for p in pts]
                found.append((mx, mz, math.degrees(yaw), max(along) - min(along) + 3, max(across) - min(across) + 3))
        return found


def starts(b, m):
    """The mode's own ring (PaintMode.SpawnPose), here so the recipe can tell when something stands on it."""
    for k in range(12):
        a = math.radians(22.5 + k * 30)
        x, z = 37.2 * math.sin(a), 37.2 * math.cos(a)
        if not m.hard(int((x + 60) // 3), int((z + 60) // 3)):
            b.point('start', x, 0.6, z, math.degrees(math.atan2(-x, -z)))


def curb(b, line, part, material, y, high, thick, out=0.0):
    """A solid run along a closed line, outside of it."""
    for x, z, yaw, w in bars(walk(line + line[:1], 5.0)):
        r = math.hypot(x, z)
        d = thick / 2 + out
        b.box(f'{part}__{material}', x + x / r * d, y, z + z / r * d, w + thick * 0.35, high, thick, yaw)


# --- the paint works --------------------------------------------------------------------------------------------------------------

TINTS = ['Paint_b9482f', 'Paint_2a6f86', 'Paint_d3a237', 'Paint_4f7f4a', 'Paint_6b4a86', 'Paint_cc6a2c']
SHELL, LIMB, IRON, GALV = 'Brick_8a5240', 'Concrete_a7a49b', 'Metal_3b4a48', 'Brushed_9aa0a2'


def works(b):
    """The old paint works: a brick hall under north lights, the sun let in across a floor of poured bays, four mixing pans out on it, the
    storage tanks, drums and pallets on raised stands in the corners, pipes in the shop's colours along the walls, a travelling crane over all."""
    m = Mask('Factory')
    W, H, BAY = 61.0, 12.5, 11.1
    square = [(-60, -60), (60, -60), (60, 60), (-60, 60)]
    b.lay([dict(poly=square, y=0)])
    for i in range(10):
        for j in range(10):
            x, z = -60 + i * 12, -60 + j * 12
            d = fbm(x, z, 29, 6) + 0.2 * math.sin(i * 5.1 + j * 3.3)
            tone = 'Screed_8f8a80' if d > 0.16 else 'Screed_857f75' if d > -0.18 else 'Slab_989287'
            b.solid('FLOOR_Concrete_hall__' + tone, [[(x, 0, z), (x + 12, 0, z), (x + 12, 0, z + 12), (x, 0, z + 12)]], (x + 6, -50, z + 6))
            if i:
                strip(b, 'Concrete_5d5a54', (x, z), (x, z + 12), 0.1, 0.012)
            if j:
                strip(b, 'Concrete_5d5a54', (x, z), (x + 12, z), 0.1, 0.012)
    # the lorry road across the hall, its edges worn through; drains in iron
    for q in (-1, 1):
        for k in range(30):
            if fbm(k * 4, q * 30, 9, 3) > -0.2:
                for axis in (0, 1):
                    P, Q = (q * 5.4, -58 + k * 4), (q * 5.4, -58 + k * 4 + (3.9 if k % 5 else 2.2))
                    strip(b, 'Paint_b9a25a', P if axis == 0 else P[::-1], Q if axis == 0 else Q[::-1], 0.22, 0.018)
        for k in range(9):
            b.box('DECO_lines_drain__Plate_4c5152', q * 30, 0.0, -46 + k * 11.5, 0.7, 0.016, 3.4)
    tyre_marks(b, ((-50, -4), (-20, 2), (-4, 30)), ((-2, -52), (3, -20), (36, 2)), ((40, 50), (20, 46), (2, 20)), on='Screed_69645c')
    for k in range(40):
        x, z, r = b.random.uniform(-54, 54), b.random.uniform(-54, 54), b.random.uniform(0.2, 0.7)
        pts = [(x + r * b.random.uniform(0.7, 1.15) * math.cos(i * math.pi / 6), 0.024, z + r * b.random.uniform(0.7, 1.15) * math.sin(i * math.pi / 6)) for i in range(12)]
        b.solid('DECO_lines_drops__' + ('Paint_80695c', 'Paint_5f7378', 'Paint_94865f', 'Paint_6f7a62')[k % 4], [pts], (x, -50, z))
    for k, (x, z, yaw, long, wide) in enumerate(m.islands()):
        if max(abs(x), abs(z)) < 45:
            pan(b, x, z, 4.1, TINTS[k % 4], k)
    # stands along the walls wherever the mask keeps the paint off
    for z in range(N):
        x = 0
        while x < N:
            if (x, z) not in m.out:
                x += 1
                continue
            x1 = x
            while x1 + 1 < N and (x1 + 1, z) in m.out:
                x1 += 1
            X0, X1, Z = x * 3 - 60, x1 * 3 - 57, z * 3 - 58.5
            b.box('SOLID_stand__Concrete_8f8b81', (X0 + X1) / 2, -0.2, Z, X1 - X0, 1.0, 3.0)
            x = x1 + 1
    for c in m.out:
        if not (0 <= c[0] < N and 0 <= c[1] < N):
            continue
        x, z = c[0] * 3 - 58.5, c[1] * 3 - 58.5
        for i, j in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            n = (c[0] + i, c[1] + j)
            if 0 <= n[0] < N and 0 <= n[1] < N and n not in m.out:
                b.box('DECO_standedge__Paint_b99a3a', x + i * 1.44, 0.8, z + j * 1.44, 0.14 if i else 3.0, 0.03, 0.14 if j else 3.0)
    for q in (-1, 1):
        for e in (-1, 1):
            store(b, q, e, TINTS[(q + 1) + (e + 1) // 2])
    shell(b, W, H, BAY)
    shut(b, square + square[:1], 0, 18)
    lid(b, 62, 62, 17.5)
    starts(b, m)
    b.air = dict(style='Day', sun=[43, 24, 0], sunColour='FFE6BC', sunPower=2.0, fog='B9AF9F', haze=0.0026, sky='8FB2CC', above='C2C3B8', side='B3A594', under='74685A', reach=320)


def pan(b, x, z, r, colour, k):
    """An open mixing pan, its paint turning under a stirrer on a bridge."""
    b.cylinder('SOLID_pan__Concrete_8f8b81', x, -0.2, z, r, 0.45, 28)
    b.lathe(f'SOLID_pan__{GALV}', x, 0.25, z, [(r * 0.94, 0), (r * 0.94, 1.5), (r, 1.56), (r, 1.72), (r * 0.9, 1.72), (r * 0.9, 1.3)], 28)
    b.lathe(f'DECO_pan__{colour}', x, 0.25, z, [(r * 0.95, 0.5), (r * 0.95, 1.05)], 28)
    b.cylinder('DECO_panpaint__' + colour, x, 1.4, z, r * 0.91, 0.18, 28)
    for i in range(18):
        a, h = i * 0.349 + k, 0.3 + 0.75 * abs(math.sin(i * 1.9))
        p = lambda u, y: (x + (r + 0.02) * math.cos(a + u), y, z + (r + 0.02) * math.sin(a + u))
        b.solid('DECO_pan__' + colour, [[p(-0.045, 1.98), p(0.045, 1.98), p(0.03, 1.98 - h * 0.8), p(0, 1.98 - h), p(-0.03, 1.98 - h * 0.8)]], (x, 1.7, z))
    o = At(b, x, 0, z, 45 * (1 if k % 2 else -1))
    for q in (-1, 1):
        for e in (-0.5, 0.5):
            box(o, f'DECO_bridge__{IRON}', q * (r - 0.35), 0.2, e, 0.35, 3.6, 0.28)
        beam(o, f'DECO_bridge__{IRON}', (-r + 0.2, 3.75, q * 0.5), (r - 0.2, 3.75, q * 0.5), 0.42)
    box(o, 'DECO_bridge__Plate_59615f', 0, 3.95, 0, r * 2 - 0.5, 0.06, 1.1, bottom=True)
    box(o, 'DECO_bridge__Paint_b9a25a', 0, 4.0, 0, 1.3, 0.8, 0.95)
    b.cylinder(f'DECO_bridge__{GALV}', x, 4.8, z, 0.42, 1.0, 14)
    b.cylinder('DECO_bridge__Paint_b9a25a', x, 5.8, z, 0.48, 0.16, 14)
    b.hub(f'stir{k}', x, 1.55, z, 0, 'y', 40 if k % 2 else -40)
    b.cylinder(f'HUB_stir{k}_arm__{GALV}', 0, 0, 0, 0.14, 2.4, 10)
    for e in (-1, 1):
        beam(b, f'HUB_stir{k}_arm__{GALV}', (0, 0.35, 0), (e * r * 0.72, 0.35, 0), 0.2)
        for t in (0.3, 0.7):
            b.box(f'HUB_stir{k}_arm__{GALV}', e * r * t, -0.1, 0, 0.14, 0.5, 0.7)


def store(b, q, e, colour):
    """A corner of the hall: two storage tanks on the stand, drums on pallets before them."""
    for k, (x, z, r, h) in enumerate(((54.6, 54.6, 3.6, 8.4), (47.6, 56.6, 2.3, 6.4), (56.6, 47.4, 2.3, 7.2))):
        c = colour if k == 0 else TINTS[(k + 1 + (q > 0) * 2 + (e > 0)) % 6]
        X, Z = q * x, e * z
        b.lathe(f'DECO_tanks__{GALV}', X, 0.8, Z, [(r * 0.5, 0), (r, 0.9), (r, h), (r * 0.5, h + 0.9), (0, h + 1.0)], 22)
        b.lathe('DECO_tanks__' + c, X, 0.8, Z, [(r + 0.03, h * 0.5), (r + 0.03, h * 0.5 + 1.5)], 22)
        for i in range(4):
            a = math.pi / 4 + i * math.pi / 2
            b.box(f'DECO_tanks__{IRON}', X + r * 0.8 * math.cos(a), 0.7, Z + r * 0.8 * math.sin(a), 0.35, 1.5, 0.35)
        b.cylinder('DECO_pipes__' + c, X, h + 1.7, Z, 0.26, 10.6 - h - 1.7, 12)
        beam(b, 'DECO_pipes__' + c, (X, 10.6, Z), (X if k == 1 else q * 59.6, 10.6, Z if k == 2 else e * 59.6), 0.46)
    for k, (x, z) in enumerate(((49.2, 52.6), (52.0, 48.6))):
        o = At(b, q * x, 0.8, e * z, 20 * k)
        box(o, 'DECO_pallets__Wood_8a6a45', 0, 0, 0, 2.0, 0.22, 2.0, bottom=True)
        for i in (-0.48, 0.48):
            for j in (-0.48, 0.48):
                P = o.p((i, 0.22, j))
                b.cylinder('DECO_drums__' + TINTS[(k * 2 + (i > 0) + (q > 0)) % 6], P[0], P[1], P[2], 0.44, 1.15, 14)
                b.cylinder(f'DECO_drums__{GALV}', P[0], P[1] + 1.15, P[2], 0.46, 0.05, 14)


def shell(b, W, H, BAY):
    """Four brick walls with sash windows between piers, pipes along them, north lights over, the crane."""
    for side in range(4):
        yaw = side * 90
        c, s = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
        o = At(b, -W * s, 0, -W * c, yaw)
        box(o, f'SOLID_hallwall__{SHELL}', 0, -0.3, -0.45, 2 * W + 1.6, 3.5, 0.9)
        box(o, f'DECO_hallwall__{SHELL}', 0, H - 2.6, -0.45, 2 * W + 1.6, 2.7, 0.9, bottom=True)
        box(o, 'DECO_dado__Paint_3f5a52', 0, 0, 0.02, 2 * W, 1.9, 0.08)
        box(o, f'DECO_dado__{LIMB}', 0, 3.1, 0.05, 2 * W, 0.22, 0.5, bottom=True)
        for k in range(12):
            x = -W + (k + 0.5) * W / 6
            box(o, f'DECO_hallwall__{SHELL}', x - W / 12, 0, 0.1, 1.9, H, 1.1)
            box(o, f'DECO_dado__{LIMB}', x - W / 12, H - 1.3, 0.16, 2.3, 0.5, 1.5, bottom=True)
            gate = k in (5, 6) and side % 2 == 0
            if gate and k == 5:
                X = x + W / 12
                box(o, 'DECO_gate__Corrugated_4d6a66', X, 0, 0.1, 9.0, 6.0, 0.12, bottom=True)
                box(o, f'DECO_gate__{IRON}', X, 6.0, 0.2, 10.0, 1.0, 0.8, bottom=True)
            # panes of old glass with the day behind them
            box(o, 'DECO_panes__Glow_d9dfd8', x, 3.3, -0.6, W / 6 - 1.9, H - 5.8, 0.1, bottom=True)
            for i in range(1, 6):
                box(o, f'DECO_sash__{IRON}', x - (W / 6 - 1.9) * (0.5 - i / 6), 3.3, -0.4, 0.13 if i % 2 else 0.2, H - 5.8, 0.18, bottom=True)
            for i in range(1, 5):
                box(o, f'DECO_sash__{IRON}', x, 3.3 + (H - 5.8) * i / 5, -0.4, W / 6 - 1.9, 0.13, 0.16, bottom=True)
            if (k * 7 + side * 3) % 5 == 0 and not gate:
                for i in range(3):
                    for j in range(2):
                        box(o, 'DECO_cards__' + TINTS[(k + i * 2 + j + side) % 6], x - 2.2 + i * 2.2, 0.35 + j * 1.35, 0.1, 2.0, 1.2, 0.08)
            elif (k + side) % 3 == 1 and not gate:
                box(o, 'DECO_racks__Metal_54605f', x, 1.2, 0.45, 5.4, 0.1, 0.9, bottom=True)
                for i in range(9):
                    P = o.p((x - 2.4 + i * 0.6, 1.3, 0.45))
                    b.cylinder(f'DECO_drums__{GALV}', *P, 0.25, 0.46, 10)
                    b.cylinder('DECO_drums__' + TINTS[(i + k) % 6], P[0], P[1] + 0.1, P[2], 0.262, 0.24, 10)
        for i, t in enumerate((TINTS[side], TINTS[(side + 2) % 6], TINTS[(side + 4) % 6])):
            beam(o, 'DECO_pipes__' + t, (-W, 10.0 + i * 0.55, 1.0), (W, 10.0 + i * 0.55, 1.0), 0.4)
        for k in range(13):
            box(o, f'DECO_pipes__{IRON}', -W + k * W / 6, 9.6, 0.8, 0.2, 2.0, 1.0, bottom=True)
    # north lights: boards down one way, glazing bars the other, trusses under the gutters
    n = int(2 * W / BAY)
    for k in range(n):
        z0, z1 = -W + k * BAY, -W + (k + 1) * BAY
        b.solid('DECO_roof__Wood_7b6a55', [[(-W, H + 4.4, z0), (W, H + 4.4, z0), (W, H, z1), (-W, H, z1)]], (0, H + 30, z1))
        b.solid('DECO_roof__Roof_59606a', [[(-W, H + 4.5, z0 - 0.3), (W, H + 4.5, z0 - 0.3), (W, H + 0.1, z1), (-W, H + 0.1, z1)]], (0, H - 30, z0))
        b.box(f'DECO_truss__{IRON}', 0, H - 0.3, z0, 2 * W, 0.6, 0.6, bottom=True)
        b.box(f'DECO_truss__{IRON}', 0, H + 4.1, z0, 2 * W, 0.3, 0.3, bottom=True)
        for i in range(21):
            b.box(f'DECO_truss__{IRON}', -W + i * W / 10, H, z0, 0.14, 4.3, 0.14)
        for i in range(0, 21, 4):
            x = -W + i * W / 10
            beam(b, f'DECO_truss__{IRON}', (x, H + 4.2, z0), (x, H, z1), 0.3)
            beam(b, f'DECO_truss__{IRON}', (x, H - 0.1, z0), (x, H - 0.1, z1), 0.3)
            beam(b, f'DECO_truss__{IRON}', (x, H - 0.1, z0 + BAY * 0.4), (x, H + 2.6, z0 + BAY * 0.4), 0.2)
            beam(b, f'DECO_truss__{IRON}', (x, H - 0.1, z0 + BAY * 0.7), (x, H + 2.6, z0 + BAY * 0.4), 0.2)
    for q in (-1, 1):
        for k in range(n):
            z0, z1 = -W + k * BAY, -W + (k + 1) * BAY
            b.solid(f'DECO_hallwall__{SHELL}', [[(q * W, H, z0), (q * W, H, z1), (q * W, H + 4.4, z0)]], (0, H, z0))
    # the crane: two girders across the hall, a crab, a tin of the works' own hung from it
    for z in (16, 19.4):
        b.box('DECO_crane__Paint_c29a35', 0, H - 2.0, z, 2 * W - 2, 1.3, 0.6, bottom=True)
    for q in (-1, 1):
        b.box(f'DECO_crane__{IRON}', q * (W - 1.4), H - 2.5, 17.7, 1.2, 1.2, 7, bottom=True)
        b.box(f'DECO_crane__{IRON}', q * (W - 1.2), H - 3.0, 0, 0.7, 0.5, 2 * W, bottom=True)
    b.box(f'DECO_crane__{IRON}', -9, H - 0.8, 17.7, 3.4, 1.0, 4.2, bottom=True)
    b.hub('load', -9, 7.2, 17.7, 0)
    b.box('HUB_load_tin__Metal_3b4a48', 0, 0.9, 0, 0.16, 3.2, 0.16)
    b.cylinder(f'HUB_load_tin__{GALV}', 0, -1.9, 0, 1.25, 2.5, 20)
    b.cylinder('HUB_load_tin__Paint_2a6f86', 0, -1.5, 0, 1.28, 1.6, 20)
    b.cylinder('HUB_load_tin__Paint_ddd6c6', 0, -0.9, 0, 1.3, 0.55, 20)
    for q in (-1, 1):
        beam(b, 'HUB_load_tin__Metal_3b4a48', (q * 1.25, 0.3, 0), (0, 1.3, 0), 0.1)


# --- the frozen lake --------------------------------------------------------------------------------------------------------------

# a metre tall: the scale is the tree's height
PINES = ['ParkGen/Kit/Plants/Snowed_' + n for n in ('Pine0', 'Spruce0', 'Pine1', 'Pine2', 'Spruce1')]


def lake(b):
    """Clear dark ice swept of snow for the day, banks pushed up round it, fishing huts, a wooded islet, a jetty and lodges under the peaks."""
    m = Mask('IceLake')
    rim = m.rim()
    b.material('Ice', 'Art/Arenas/Party/M_PaintLakeIce')
    b.lay([dict(poly=rim, y=0)])
    b.solid('FLOOR_LakeIce_lake__Ice', [[(x, 0, z) for x, z in moved(rim, -3, True)]], (0, -50, 0))

    def ground(x, z):
        d = m.edge(x, z)
        y = -0.25 + 1.5 * smooth(0.0, 4.5, d + 1.2 * fbm(x, z, 7, 2)) + 0.5 * fbm(x, z, 9, 5) * smooth(2, 8, d)
        far = d + 26 * fbm(x, z, 70, 6)
        y += 9 * smooth(16, 110, far) * (0.5 + 0.9 * fbm(x, z, 46, 3))
        peak = abs(fbm(x, z, 150, 8)) * 1.0 + 0.5 * abs(fbm(x, z, 60, 4))
        side = 0.55 + 0.45 * smooth(-0.4, 0.8, z / (abs(x) + abs(z) + 1))
        y += 300 * side * smooth(150, 620, far) * (0.22 + 1.1 * peak) + 9 * fbm(x, z, 24, 7) * smooth(150, 260, far)
        return y
    steep = lambda x, z: math.hypot(ground(x + 1.5, z) - ground(x - 1.5, z), ground(x, z + 1.5) - ground(x, z - 1.5)) / 3

    def tone(x, z, y, up):
        d = m.edge(x, z)
        if d > 150 and up < 0.80 or y > 150 and up < 0.84:
            return 'Cliff_737b85_capeef3f8'
        if d < 2.2:
            return 'Snow_cfdbe4'
        return None
    b.land(ground, 'Snow_eef3f8', 760, 4.5, steep='Cliff_737b85', steep_at=0.6, paint=tone, hole=lambda x, z: m.edge(x, z) < -4.5)
    curb(b, rim, 'COL_bank', 'none', -0.3, 1.6, 1.4, 0.5)
    shut(b, [(x * (1 + 2.2 / math.hypot(x, z)), z * (1 + 2.2 / math.hypot(x, z))) for x, z in rim + rim[:1]], 0, 18)
    # lumps the plough left along the edge, stones under snow between them
    for k, (x, z, yaw, w) in enumerate(bars(walk(rim + rim[:1], 2.6))):
        r, size = math.hypot(x, z), b.random.uniform(0.9, 1.7)
        out = 1 + (0.9 + b.random.uniform(0, 0.8)) / r
        if k % 11 == 4:
            stone(b, 'DECO_rocks__Cliff_7f8790_capeef3f8', x * out * 1.01, -0.1, z * out * 1.01, size * 1.1, 0.7, k)
        else:
            stone(b, 'DECO_heaps__Snow_dfe8ef', x * out, -0.25, z * out, size, 0.55, k, 7)
    # cracks healed white, the plough's lanes and skate loops
    for k in range(26):
        x, z = b.random.uniform(-44, 44), b.random.uniform(-44, 44)
        a = b.random.uniform(0, 6.28)
        pts = [(x, z)]
        for s in range(6):
            a += b.random.uniform(-0.5, 0.5)
            pts.append((pts[-1][0] + 3.2 * math.cos(a), pts[-1][1] + 3.2 * math.sin(a)))
        for i, (p, q) in enumerate(zip(pts, pts[1:])):
            if m.edge(*p) < -3 and m.edge(*q) < -3 and not any(math.hypot(p[0] - s[0], p[1] - s[1]) < s[3] for s in m.islands()):
                strip(b, 'Snow_b9c8d2', p, q, 0.1 + 0.05 * (i % 2), 0.014)
    for k, (x, z, r) in enumerate(((-24, 22, 9), (24, 24, 7), (6, -36, 8), (-30, -14, 7))):
        pts = [(x + r * math.cos(t / 20 * 6.283) * (1 + 0.5 * math.sin(t / 20 * 6.283)), z + r * 0.8 * math.sin(t / 20 * 6.283)) for t in range(21)]
        for p, q in zip(pts, pts[1:]):
            if m.edge(*p) < -2 and m.edge(*q) < -2:
                strip(b, 'Snow_b4c3ce', p, q, 0.12, 0.012)
    clear = []
    for k, (x, z, yaw, long, wide) in enumerate(m.islands()):
        if max(long, wide) > 10:
            islet(b, x, z, min((long + wide) / 4, (m.room(x, z) - 0.3) / 1.1))
        elif max(long, wide) > 5:
            woodpile(b, x, z, yaw, long)
        elif m.edge(x, z) > -5:
            stone(b, 'SOLID_rocks__Cliff_7f8790_capeef3f8', x, -0.2, z, 1.9, 0.8, k)
        else:
            hut(b, x, z, (20, 130, 250, 75, 300)[k % 5], ('Wood_8a3f2e', 'Wood_4c6b62', 'Wood_a5803f', 'Wood_5b6f86')[k % 4])
    # the jetty at the south edge, a sledge path up to the lodges
    spots = [(-84, -52, 52, 1.5), (-98, -22, 80, 1.1), (-92, 14, 100, 1.25), (-66, -86, 30, 1.2), (-30, -92, 8, 1.4), (88, -62, -50, 1.1), (100, 18, -96, 1.25)]
    for x, z, yaw, s in spots:
        chalet(b, x, ground(x, z), z, yaw, s, b.random)
        clear.append((x, z, 15 * s))
    jx, jz = min(rim, key=lambda p: abs(math.atan2(p[1], p[0]) + 2.25))
    a = math.atan2(jz, jx)
    o = At(b, jx, 0, jz, math.degrees(math.atan2(-math.cos(a), -math.sin(a))))
    for k in range(-6, 3):
        box(o, 'DECO_jetty__Wood_7a5f45', 0, 0.9, k * 1.3 - 2.6, 3.6, 0.16, 1.24, bottom=True)
    for z in (-8, -4, 0.4):
        for q in (-1, 1):
            b.cylinder('DECO_jetty__Wood_54422f', *[o.p((q * 1.7, -0.5, z))[i] for i in range(3)], 0.24, 2.3, 8)
    for q in (-1, 1):
        for z0, z1 in ((-8, -4), (-4, 0.4)):
            beam(o, 'DECO_jetty__Wood_54422f', (q * 1.7, 1.6, z0), (q * 1.7, 1.6, z1), 0.13)
    # rink lamps on stout posts round the bank
    for k in range(0, len(rim), 9):
        x, z = rim[k]
        r = math.hypot(x, z)
        x, z = x * (1 + 4 / r), z * (1 + 4 / r)
        y = ground(x, z)
        b.cylinder('DECO_posts__Wood_54422f', x, y - 0.4, z, 0.2, 5.0, 8)
        box(At(b, x, y + 4.4, z, math.degrees(math.atan2(-x, -z))), 'DECO_posts__Wood_54422f', 0, 0, 0.6, 0.18, 0.18, 1.6, bottom=True)
        box(At(b, x, y + 3.5, z, math.degrees(math.atan2(-x, -z))), 'DECO_postlamps__Glow_ffd9a0', 0, 0, 1.2, 0.5, 0.75, 0.5, bottom=True)
        box(At(b, x, y + 4.25, z, math.degrees(math.atan2(-x, -z))), 'DECO_posts__Snow_f2f6fa', 0, 0, 1.2, 0.8, 0.2, 0.8, taper=0.3, bottom=True)
    wood = lambda x, z: m.edge(x, z) > 9 and steep(x, z) < 0.9 and fbm(x, z, 38, 13) > -0.25
    b.scatter(PINES, 120, lambda x, z: wood(x, z) and m.edge(x, z) < 60, lambda x, z: ground(x, z) - 0.2, 4.5, (7, 14), 130, clear=clear)
    b.scatter(PINES, 210, lambda x, z: m.edge(x, z) > 60 and steep(x, z) < 1.1, lambda x, z: ground(x, z) - 0.2, 7, (12, 22), 300, clear=clear)
    lid(b, 62, 62, 17.5)
    starts(b, m)
    b.air = dict(style='GoldenHour', sun=[21, 205, 0], sunColour='FFD8AC', sunPower=1.35, fog='AEC0D8', haze=0.0011, sky='3E79BC', above='7E9BC6', side='9FAEC8', under='76849E', reach=800)


def hut(b, x, z, yaw, wood):
    """An ice fisher's hut on runners: 2.9 m square, snow on its roof, one lit window."""
    o = At(b, x, 0, z, yaw)
    for q in (-1, 1):
        box(o, 'DECO_huts__Wood_54422f', q * 1.0, 0, 0, 0.25, 0.3, 3.3)
    box(o, 'SOLID_huts__' + wood, 0, 0.25, 0, 2.6, 2.1, 2.7, bottom=True)
    b.box('COL_huts__none', x, -0.1, z, 2.8, 4, 2.8, yaw)
    for q in (-1, 1):
        for e in (-1, 1):
            box(o, 'DECO_huts__Paint_ddd6c6', q * 1.31, 0.25, e * 1.36, 0.16, 2.1, 0.16)
        o.solid('DECO_huts__' + wood, [[(-1.3, 2.35, q * 1.35), (1.3, 2.35, q * 1.35), (0, 3.25, q * 1.35)]], (0, 2.5, 0))
        panel(o, 'DECO_huts__Wood_4a3022', [(0, 3.3, -1.7), (0, 3.3, 1.7), (q * 1.7, 2.12, 1.7), (q * 1.7, 2.12, -1.7)], 0.12)
        panel(o, 'DECO_hutsnow__Snow_f2f6fa', [(0, 3.5, -1.6), (0, 3.5, 1.6), (q * 1.6, 2.38, 1.6), (q * 1.6, 2.38, -1.6)], 0.26)
    box(o, 'DECO_huts__Paint_ddd6c6', 0, 0.28, 1.37, 1.0, 1.85, 0.08, bottom=True)
    box(o, 'DECO_huts__Wood_4a3022', 0, 0.3, 1.4, 0.8, 1.72, 0.08, bottom=True)
    for q in (-1, 1):
        box(o, 'DECO_huts__Paint_ddd6c6', q * 1.31, 1.0, 0, 0.08, 0.95, 1.1, bottom=True)
        box(o, 'DECO_hutglow__Glow_ffc978', q * 1.34, 1.1, 0, 0.08, 0.75, 0.9, bottom=True)
    b.cylinder('DECO_huts__Metal_3f474c', *o.p((0.7, 2.5, -0.7)), 0.14, 1.5, 8)


def woodpile(b, x, z, yaw, long):
    """Logs on a sledge, drawn up for the fire."""
    o = At(b, x, 0, z, yaw)
    half = long / 2 - 0.3
    for q in (-1, 1):
        box(o, 'DECO_sledge__Wood_54422f', q * 0.95, 0, 0, 0.2, 0.4, long)
        beam(o, 'DECO_sledge__Wood_54422f', (q * 0.95, 0.2, half), (q * 0.95, 1.0, half + 0.7), 0.2)
    for row, n in enumerate((4, 3, 2)):
        for k in range(n):
            c, y, r = (k - (n - 1) / 2) * 0.62, 0.72 + row * 0.53, 0.31
            ring = lambda e: [(c + r * math.cos(math.pi * i / 4), y + r * math.sin(math.pi * i / 4), e) for i in range(8)]
            A, B = ring(-half - 0.15 * (k % 2)), ring(half)
            o.solid('SOLID_sledge__Wood_7a5636', [[A[i], A[(i + 1) % 8], B[(i + 1) % 8], B[i]] for i in range(8)], (c, y, 0))
            o.solid('SOLID_sledge__Wood_c39a64', [A, B], (c, y, 0))
    box(o, 'SOLID_sledge__Wood_6e5138', 0, 0.2, 0, 2.3, 0.3, long - 0.4, bottom=True)
    box(o, 'DECO_hutsnow__Snow_f2f6fa', 0, 2.02, 0, 1.2, 0.16, long - 1.0, taper=0.2, bottom=True)
    b.box('COL_huts__none', x, -0.1, z, 2.6, 2.4, long, yaw)


def islet(b, x, z, r):
    """A rock in the lake with pines on it and a fire kept in the middle."""
    n = 18
    edge = [(x + (r - 0.1) * (1 + 0.1 * math.sin(k * 2.1)) * math.cos(2 * math.pi * k / n), z + (r - 0.1) * (1 + 0.1 * math.sin(k * 2.1)) * math.sin(2 * math.pi * k / n)) for k in range(n)]
    top = [(x + (p[0] - x) * 0.74, z + (p[1] - z) * 0.74) for p in edge]
    for k in range(n):
        j = (k + 1) % n
        b.solid('SOLID_rocks__Cliff_7f8790_capeef3f8', [[(edge[k][0], -0.2, edge[k][1]), (edge[j][0], -0.2, edge[j][1]), (top[j][0], 1.05 + 0.25 * math.sin(j * 1.7), top[j][1]), (top[k][0], 1.05 + 0.25 * math.sin(k * 1.7), top[k][1])]], (x, 0, z))
        b.solid('DECO_hutsnow__Snow_eef3f8', [[(top[k][0], 1.05 + 0.25 * math.sin(k * 1.7), top[k][1]), (top[j][0], 1.05 + 0.25 * math.sin(j * 1.7), top[j][1]), (x, 1.5, z)]], (x, -20, z))
    b.cylinder('COL_islet__none', x, -0.2, z, r * 0.94, 4, 16)
    for k in range(7):
        a = 2 * math.pi * k / 7
        stone(b, 'DECO_rocks__Cliff_7f8790_capeef3f8', x + r * 0.84 * math.cos(a), 0.1, z + r * 0.84 * math.sin(a), 0.8 + 0.3 * (k % 3), 0.8, k)
    for k, (a, d, s) in enumerate(((0.4, 0.55, 8.5), (1.5, 0.6, 6.5), (2.7, 0.5, 9.5), (3.9, 0.62, 6.0), (5.2, 0.55, 7.5))):
        b.prop(PINES[k], x + r * d * math.cos(a), 1.1, z + r * d * math.sin(a), None, s)


# --- the tulip garden -------------------------------------------------------------------------------------------------------------

BLOOMS = ['Paint_c23b3a', 'Paint_e0b23c', 'Paint_d9748c', 'Paint_e9e2d6', 'Paint_7d4a86', 'Paint_dd7a35']
ROWS = {'Paint_c23b3a': 'Turf_a63a36', 'Paint_e0b23c': 'Turf_c9a23a', 'Paint_d9748c': 'Turf_c26a7e', 'Paint_e9e2d6': 'Turf_cfc8b8', 'Paint_7d4a86': 'Turf_74487c', 'Paint_dd7a35': 'Turf_c26c34'}


def tulip(b, x, y, z, colour, high=0.55, size=0.15, bed='0'):
    """A tulip three times over, for near, middling and far (LOD_<bed>_<level>_, one group a bed): six cupped petals; a closed bud; a bud without leaves."""
    a = b.random.uniform(0, 2)
    x, z = x + b.random.uniform(-0.06, 0.06), z + b.random.uniform(-0.06, 0.06)
    part = lambda level, tone: f'LOD_{bed}_{level}__Tone_{tone}'
    colour, mid, green = colour.split('_')[1], (x, y + high, z), '557a3a'
    on = lambda r, h, t: (x + r * size * math.cos(t), y + high + h * size, z + r * size * math.sin(t))
    for ring, (wide, up) in enumerate(((1.0, 0.0), (0.86, 0.14))):
        for k in range(3):
            t = a + k * 2.0944 + ring * 1.0472
            foot, tip = on(0.18, -0.75, t), on(0.42 * wide, 1.62 + up, t)
            low = [on(0.98 * wide * f, -0.05 + up, t + e) for e, f in ((-1.0, 0.94), (0, 1.06), (1.0, 0.94))]
            top = [on(0.86 * wide * f, 0.85 + up, t + e) for e, f in ((-0.8, 0.94), (0, 1.06), (0.8, 0.94))]
            b.solid(part(0, colour), [[foot, low[0], low[1]], [foot, low[1], low[2]], [low[0], low[1], top[1], top[0]], [low[1], low[2], top[2], top[1]], [top[0], top[1], tip], [top[1], top[2], tip]], mid)
    stem = [[(x + 0.02 * math.cos(a + i * 2.0944), h, z + 0.02 * math.sin(a + i * 2.0944)) for i in range(3)] for h in (y, y + high - size * 0.7)]
    b.solid(part(0, '6f9450'), [[stem[0][i], stem[0][(i + 1) % 3], stem[1][(i + 1) % 3], stem[1][i]] for i in range(3)], (x, y + high / 2, z))
    lo, hi = [[on(r, h, a + i * 1.5708) for i in range(4)] for r, h in ((0.45, -0.7), (1, 0.2))]
    tip, foot = on(0, 1.5, 0), on(0, -0.9, 0)
    b.solid(part(1, colour), [[lo[i], lo[(i + 1) % 4], hi[(i + 1) % 4], hi[i]] for i in range(4)] + [[hi[i], hi[(i + 1) % 4], tip] for i in range(4)], mid)
    b.solid(part(2, colour), [[foot, hi[(i + 1) % 4], hi[i]] for i in range(4)] + [[hi[i], hi[(i + 1) % 4], tip] for i in range(4)], mid)
    for turn in (0, 1.5708):
        w = (math.cos(a + turn) * 0.16, math.sin(a + turn) * 0.16)
        for h in (-9, 9):
            for level in (0, 1)[:1 if turn else 2]:
                b.solid(part(level, green), [[(x - w[0] * 0.25, y, z - w[1] * 0.25), (x + w[0], y + high * 0.72, z + w[1]), (x, y + high * 0.95, z), (x - w[0], y + high * 0.6, z - w[1])]], (x + w[1] * h, y, z - w[0] * h))


def garden(b):
    """A mown lawn worn by feet and wheels inside a low brick wall, beds of tulips climbing away from it in rows, the canal with its mill and
    barges on the south side, bulb fields, villages and mills as far as one can see."""
    m = Mask('Tulip')
    rim = m.rim()
    b.lay([dict(poly=rim, y=0)])
    CANAL = -61.0
    on_canal = lambda x, z: abs(z - CANAL - 5 - 5 * math.sin(x / 120)) < 7.5
    # the mown lawn and what has been worn bare of it, in one
    path = lambda x, z: min(abs(x - 3 * math.sin(z / 14)), abs(z + 2 - 3 * math.sin(x / 12)), abs(math.hypot(x, z - 1) - 12.5)) + 1.3 * fbm(x, z, 6)
    b.material('Lawn', 'Art/Arenas/Party/M_GardenLawn')
    blend_ground(b, 'Lawn', lambda x, z: 0, lambda x, z: 0, lambda x, z: 1.5 - path(x, z), lambda x, z: 0.4 - m.edge(x, z), 62, 62, 1.5, 'FLOOR_Grass_smooth_lawn')

    def ground(x, z):
        d = m.edge(x, z)
        if on_canal(x, z) and abs(x) < 900:
            return -3.2
        y = -0.2 + (3.9 * smooth(2.5, 27, d) if z > -40 else 0.3 * smooth(3, 10, d))
        y *= smooth(60, 34, d) if d > 34 else 1
        return y + 0.5 * fbm(x, z, 40, 2) * smooth(40, 90, d) + 26 * smooth(560, 860, d) * (0.5 + fbm(x, z, 160, 3))

    def tone(x, z, y, up):
        d, a = m.edge(x, z), math.degrees(math.atan2(z, x))
        if d < 2.6:
            return 'Brick_9a6a52'
        if abs(d - 30) < 2.4:
            return 'Gravel_a8946e'
        if on_canal(x, z * 0.995) or z < CANAL + 14 and z > CANAL - 6:
            return 'Turf_5f7a3c'
        if d > 54 and d < 560:
            u, v = math.floor(x / 92), math.floor((z + 30) / 64)
            if min(x / 92 - u, 1 - x / 92 + u) < 0.05 or min((z + 30) / 64 - v, 1 - (z + 30) / 64 + v) < 0.06:
                return 'Turf_637d3e'
            kind = int(u * 7 + v * 11) % 6
            if kind < 2:
                return ('Turf_71893f', 'Earth_6d4d36')[kind]
            band = int((x if (u + v) % 2 else z) // 8) % 7
            return 'Earth_6d4d36' if band == 6 else list(ROWS.values())[(band // 2 + int(u * 3 + v)) % 6]
        return None
    b.land(ground, 'Turf_6a8340', 900, 4, paint=tone, hole=lambda x, z: m.edge(x, z) < -3.5)
    sea(b, -0.95)
    # the wall, its coping
    curb(b, rim, 'SOLID_wall', 'Brick_8f5a44_runs', -0.3, 1.0, 0.6)
    curb(b, rim, 'DECO_wall', 'Concrete_b9b3a5_runs', 0.7, 0.16, 0.8, -0.1)
    shut(b, [(x * (1 + 0.3 / math.hypot(x, z)), z * (1 + 0.3 / math.hypot(x, z))) for x, z in rim + rim[:1]], 0, 18)
    lid(b, 62, 62, 17.5)
    # beds: twelve rows climbing outwards, cut by paths; the first three are real tulips, the rest are mounds in their colours
    n = len(rim)
    for k in range(n):
        a0, a1 = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n
        if k % 12 in (0,) or math.sin((a0 + a1) / 2) * m.far[k] < -40:
            continue
        bed = k // 12
        at = lambda a, d, r0: ((r0 + d) * math.cos(a), (r0 + d) * math.sin(a))
        r0, r1 = m.far[k], m.far[(k + 1) % n]
        for row in range(11):
            d = 3.2 + row * 2.1
            colour = BLOOMS[(bed * 2 + row // 2) % 6]
            p, q, s, t = at(a0, d, r0), at(a1, d, r1), at(a1, d + 1.5, r1), at(a0, d + 1.5, r0)
            mp, mq = at(a0, d + 0.75, r0), at(a1, d + 0.75, r1)
            y = lambda c, h: (c[0], ground(c[0], c[1]) + h, c[1])
            tall, body = (0.24, 'Earth_6a4b34') if row < 3 else (0.62, ROWS[colour])
            b.solid(f'DECO_beds_smooth__{body}', [[y(p, -0.1), y(q, -0.1), y(mq, tall), y(mp, tall)], [y(mp, tall), y(mq, tall), y(s, -0.1), y(t, -0.1)]], (mp[0], -30, mp[1]))
            if row < 3:
                count = int(math.dist(mp, mq) / (0.5 + 0.2 * row))
                for c in range(count):
                    f = (c + 0.5) / count
                    for e in (-0.3, 0.3):
                        x, z = mp[0] + (mq[0] - mp[0]) * f + e * math.cos(a0), mp[1] + (mq[1] - mp[1]) * f + e * math.sin(a0)
                        tulip(b, x, ground(x, z) + 0.12, z, colour, b.random.uniform(0.5, 0.68), bed=f'rim{k // 3}')
    for k, (x, z, yaw, long, wide) in enumerate(m.islands()):
        flowerbed(b, x, z, min(max(long, wide) / 2, m.room(x, z) - 0.35), k)
    mill(b, 24, CANAL - 20, 0, ground(24, CANAL - 20) + 0.0, 1.15, 'mill')
    for x, z, yaw in ((-210, -190, 30), (250, -150, -20), (170, 260, 200), (-280, 150, 150)):
        mill(b, x, z, yaw, ground(x, z), 1.0, None)
    barge(b, -34, CANAL + 5 + 5 * math.sin(-34 / 120), 90, 'Paint_2f4f6b')
    barge(b, 62, CANAL + 5 + 5 * math.sin(62 / 120), 92, 'Paint_7c3029')
    # brick houses along the far bank, a flower barn by the lawn
    for k, x in enumerate((-128, -104, -84, -62, -14, 70, 92, 116, 140)):
        house(b, x, CANAL - 24 - (k % 3) * 2, 0, k, ground)
    barn(b, -104, 28, 76, ground)
    village(b, 300, 210, ground)
    village(b, -330, -230, ground)
    for q in (-1, 1):
        bridge(b, q * 48, CANAL + 5 + 5 * math.sin(q * 48 / 120))
    # avenues of trees: along the ring path, the field roads and the towpath
    for k in range(40):
        a = math.radians(-20 + k * 220 / 39)
        r = m.far[int(a / (2 * math.pi) * n) % n] + 33.5
        if k % 7 != 3:
            b.prop(LEAVES[k % 2], r * math.cos(a), ground(r * math.cos(a), r * math.sin(a)) - 0.1, r * math.sin(a), None, b.random.uniform(1.15, 1.6))
    for u in range(-5, 6):
        for v in range(-5, 6):
            x, z = u * 92, v * 64 - 30
            if m.edge(x, z) > 62 and not on_canal(x, z) and (u * 3 + v * 5) % 4 != 1:
                for e in range(2):
                    b.prop(LEAVES[(u + e) % 2], x + 3, ground(x, z) - 0.1, z + 8 + e * 18, None, b.random.uniform(1.2, 1.9))
    for k, (x, z, yaw) in enumerate(((-76, 62, 30), (-70, 66, 34), (74, 58, 320), (80, 53, 316), (-94, 44, 80))):
        parked(b, x, z, yaw, PAINTS[k * 3 % 8], ground(x, z), k % 2 == 0)
    starts(b, m)
    b.air = dict(style='Day', sun=[33, 218, 0], sunColour='FFEACB', sunPower=1.5, fog='C3D0DA', haze=0.0011, sky='4583C0', above='8FAFCB', side='BFC2A8', under='5E6B44', reach=900)
    tones_to_one(b)
    b.water_look = dict(shallow='5B7A68', deep='22423F', clarity=0.9, ripple=0.18, foam=0.1, wave=0.0)


def flowerbed(b, x, z, r, k):
    """A round bed in a stone kerb: tulips in rings, a tree, an urn or a beehive in the middle."""
    r -= 0.15
    n = 20
    ring = [(x + r * math.cos(2 * math.pi * i / n), z + r * math.sin(2 * math.pi * i / n)) for i in range(n)]
    for i in range(n):
        p, q = ring[i], ring[(i + 1) % n]
        mid = ((p[0] + q[0]) / 2, (p[1] + q[1]) / 2)
        yaw = math.degrees(math.atan2(-(q[1] - p[1]), q[0] - p[0]))
        b.box('SOLID_kerb__' + ('Concrete_b9b3a5_runs' if i % 2 else 'Concrete_aaa499_runs'), x + (mid[0] - x) * (1 - 0.2 / r), -0.2, z + (mid[1] - z) * (1 - 0.2 / r), math.dist(p, q) * 0.97, 0.85, 0.42, yaw)
    b.cylinder('COL_bed__none', x, -0.2, z, r * 0.95, 3.0, 14)
    b.cylinder('DECO_beds__Earth_5d412c', x, 0, z, r - 0.35, 0.5, n)
    colours = [BLOOMS[(k + i) % 6] for i in (0, 3, 1)]
    row, e = 0, r - 0.65
    while e > (1.1 if r > 3 else 0.5):
        count = max(4, int(2 * math.pi * e / 0.42))
        for i in range(count):
            a = 2 * math.pi * (i + 0.5 * (row % 2)) / count
            tulip(b, x + e * math.cos(a), 0.45, z + e * math.sin(a), colours[row // 2 % 3], 0.5 + 0.05 * row, 0.16, f'bed{k}')
        row, e = row + 1, e - 0.5
    if r > 5:
        # the middle of the lawn: an old fountain
        b.lathe('SOLID_fountain__Stone_b3a88f', x, 0.3, z, [(1.7, 0), (1.7, 0.9), (1.45, 0.95), (1.4, 0.7), (0.5, 0.6), (0.42, 2.2), (1.25, 2.6), (1.35, 2.85), (1.1, 2.8), (0.3, 2.7), (0.25, 3.6), (0.5, 3.8), (0, 4.1)], 16)
    elif r > 3.4:
        b.prop(LEAVES[0], x, 0.4, z, None, 0.95)
    else:
        b.lathe('SOLID_fountain__Stone_b3a88f', x, 0.4, z, [(0.42, 0), (0.42, 0.3), (0.2, 0.5), (0.26, 0.9), (0.62, 1.4), (0.68, 1.7), (0.55, 1.7), (0, 1.55)], 12)
        for i in range(9):
            a = i * 0.7
            tulip(b, x + 0.3 * math.cos(a) * (i > 0), 1.9, z + 0.3 * math.sin(a) * (i > 0), colours[2], 0.45, 0.15, f'bed{k}')


def mill(b, x, z, yaw, y, s, hub):
    """A smock mill: brick foot, a gallery, tarred boards, a cap of thatch and four lattice sails."""
    o = At(b, x, y, z, yaw)
    part = 'DECO_mill__' if hub else 'DECO_mills__'
    b.lathe(part + 'Brick_8f5a44', x, y - 1, z, [(5.6 * s, 0), (5.2 * s, 7 * s + 1)], 8)
    b.lathe(part + 'Wood_7d6248', x, y + 6.9 * s, z, [(5.0 * s, 0), (7.4 * s, 0), (7.4 * s, 0.35 * s), (5.0 * s, 0.35 * s)], 16 if hub else 8)
    b.lathe(part + 'Wood_4b4a42', x, y + 7.2 * s, z, [(4.9 * s, 0), (3.0 * s, 11 * s)], 8)
    b.lathe(part + 'Straw_8a7448', x, y + 18.1 * s, z, [(3.5 * s, 0), (3.5 * s, 0.5 * s), (2.9 * s, 2.0 * s), (1.5 * s, 3.3 * s), (0, 3.7 * s)], 10)
    trim = part + 'Paint_ddd6c6'
    if hub:
        for i in range(16):
            a = 2 * math.pi * i / 16
            p, q = [(7.2 * s * math.cos(t), 7.2 * s, 7.2 * s * math.sin(t)) for t in (a, a + math.pi / 8)]
            P, Q = (x + p[0], y + 8.3 * s, z + p[2]), (x + q[0], y + 8.3 * s, z + q[2])
            beam(b, trim, P, Q, 0.16)
            beam(b, trim, (P[0], y + 7.2 * s, P[2]), P, 0.16)
            if i % 2 == 0:
                beam(b, part + 'Wood_7d6248', (x + p[0] * 0.72, y + 4.2 * s, z + p[2] * 0.72), (P[0], y + 7.0 * s, P[2]), 0.26)
        for h, w in ((1.0, 1.0), (10, 0.8), (14, 0.7)):
            d = 5.5 if h < 7 else 4.9 - (h - 7.2) * 0.173
            box(o, trim, 0, h * s, (d - 0.25) * s, 1.5 * w * s, 1.9 * w * s + 0.2, 0.3, bottom=True)
            box(o, part + 'Glass_2b3f4a', 0, h * s + 0.12, (d - 0.14) * s, 1.2 * w * s, 1.7 * w * s, 0.3, bottom=True)
    hz = 4.3 * s
    beam(o, part + 'Wood_54422f', (0, 19.3 * s, 0), (0, 19.3 * s, hz), 0.7 * s)
    if hub:
        at = o.p((0, 19.3 * s, hz + 0.3))
        b.hub(hub, *at, yaw, 'z', 13.0)
        draw, name = b, f'HUB_{hub}_sails__'
    else:
        draw, name = At(b, *o.p((0, 19.3 * s, hz + 0.3)), yaw), part
    for k in range(4):
        a = math.pi / 2 * k + 0.5
        u, v = (math.cos(a), math.sin(a)), (-math.sin(a), math.cos(a))
        at = lambda r, w, e=0.0: ((u[0] * r + v[0] * w) * s, (u[1] * r + v[1] * w) * s, e)
        beam(draw, name + 'Wood_54422f', at(0, 0), at(12.5, 0), 0.34 * s)
        beam(draw, name + 'Wood_7d6248', at(2.4, 2.1), at(12.4, 2.1), 0.14 * s)
        for j in range(8 if hub else 4):
            r = 2.4 + j * (10 / (7 if hub else 3))
            beam(draw, name + 'Wood_7d6248', at(r, -0.5), at(r, 2.1), 0.13 * s)
        panel(draw, name + 'Fabric_d8cdb4', [at(3.0, 0.2, 0.1), at(12.0, 0.2, 0.1), at(12.0, 1.9, 0.1), at(3.0, 1.9, 0.1)], 0.05)


def barge(b, x, z, yaw, colour):
    o, y = At(b, x, -0.95, z, yaw), 'DECO_barge__'
    loft(o, y + colour, [(-10, 1.2, 0.9, 0.35), (-9, 2.0, 0.9, 0.35), (7, 2.1, 0.9, 0.35), (9, 1.5, 1.0, 0.5), (10.4, 0.2, 1.0, 0.8)])
    box(o, y + 'Wood_a07e58', 0, 1.15, -0.5, 3.7, 0.14, 16, bottom=True)
    box(o, y + 'Paint_ddd6c6', 0, 1.2, -6.8, 2.8, 1.7, 4.2, bottom=True)
    box(o, y + 'Glass_2b3f4a', 0, 1.9, -6.8, 2.86, 0.6, 3.4, bottom=True)
    box(o, y + colour, 0, 2.9, -6.8, 3.2, 0.16, 4.7, bottom=True)
    for i in range(5):
        for q in (-1, 1):
            box(o, y + 'Wood_8a6a45', q * 0.9, 1.25, -2.6 + i * 1.9, 1.5, 0.45, 1.5)
            box(o, 'DECO_beds__' + list(ROWS.values())[(i + q) % 6], q * 0.9, 1.7, -2.6 + i * 1.9, 1.35, 0.5, 1.35, taper=0.15)


def house(b, x, z, yaw, k, ground):
    """A narrow brick house with a stepped gable to the water."""
    w, d, h = 8.6 + k % 3, 12, 6.2 + 0.7 * (k % 4)
    y = ground(x, z) - 0.3
    o = At(b, x, y, z, yaw)
    brick = ('Brick_8f5a44', 'Brick_7a4a3a', 'Brick_a8795c', 'Plaster_ddd6c6')[k % 4]
    box(o, 'DECO_houses__' + brick, 0, 0, 0, w, h, d)
    b.gable('DECO_houses__Roof_' + ('7d4534', '4d525a')[k % 2], x, y + h, z, w, w * 0.62, d - 0.8, yaw, 0.2)
    for e in (-1, 1):
        for s in range(5):
            box(o, 'DECO_houses__' + brick, 0, h + s * w * 0.14, e * (d / 2 - 0.2), w * (1 - s * 0.2) + 0.3, w * 0.14, 0.5)
            box(o, 'DECO_houses__Paint_ddd6c6', 0, h + (s + 1) * w * 0.14, e * (d / 2 - 0.2), w * (1 - s * 0.2) + 0.5, 0.14, 0.66, bottom=True)
    for q in (-1, 0, 1):
        for f in (0.9, 3.9):
            box(o, 'DECO_houses__Paint_ddd6c6', q * w * 0.3, f, d / 2 + 0.02, 1.5, 1.95, 0.12, bottom=True)
            box(o, 'DECO_houses__' + ('Glass_2b3f4a' if q or f > 3 else 'Paint_35523f'), q * w * 0.3, f + 0.12 if q or f > 3 else 0.2, d / 2 + 0.06, 1.2, 1.7 if q or f > 3 else 2.4, 0.12, bottom=True)


def barn(b, x, z, yaw, ground):
    y = ground(x, z) - 0.3
    o = At(b, x, y, z, yaw)
    box(o, 'DECO_houses__Brick_8f5a44', 0, 0, 0, 16, 1.4, 30)
    box(o, 'DECO_houses__Wood_3f4a3f', 0, 1.4, 0, 15.8, 4.0, 29.8)
    b.gable('DECO_houses__Roof_7d4534', x, y + 5.4, z, 16, 6.5, 30, yaw, 0.7)
    for e in (-1, 1):
        o.solid('DECO_houses__Wood_3f4a3f', [[(-8, 5.4, e * 14.9), (8, 5.4, e * 14.9), (0, 11.9, e * 14.9)]], (0, 6, 0))
        box(o, 'DECO_houses__Paint_ddd6c6', 0, 0, e * 14.95, 5, 4.4, 0.16, bottom=True)
        box(o, 'DECO_houses__Wood_6e4a34', 0, 0, e * 15.0, 4.6, 4.1, 0.2, bottom=True)
    for i in range(7):
        box(o, 'DECO_beds__' + list(ROWS.values())[i % 6], 9.6, 1.1, -9 + i * 3, 1.5, 0.6, 2.4, taper=0.15)
        box(o, 'DECO_houses__Wood_8a6a45', 9.6, 0.2, -9 + i * 3, 1.7, 0.95, 2.6)


def bridge(b, x, z):
    """A white drawbridge over the canal."""
    o, W = At(b, x, 0, z, 0), 'DECO_bridge__Paint_ddd6c6'
    box(o, 'DECO_bridge__Wood_7d6248', 0, 0.1, 0, 4.2, 0.3, 20, bottom=True)
    for e in (-1, 1):
        box(o, 'DECO_bridge__Brick_8f5a44', 0, -3, e * 9, 5.4, 3.0, 3)
        for q in (-1, 1):
            beam(o, W, (q * 2.3, 1.2, e * 10), (q * 2.3, 1.2, 0), 0.16)
            for k in range(4):
                beam(o, W, (q * 2.3, 0.2, e * (k * 3 + 0.5)), (q * 2.3, 1.2, e * (k * 3 + 0.5)), 0.16)
    for q in (-1, 1):
        beam(o, W, (q * 2.4, 0, 7.4), (q * 2.4, 6.4, 7.4), 0.34)
        beam(o, W, (q * 2.0, 7.0, 13.5), (q * 2.0, 6.2, -1.5), 0.3)
        beam(o, W, (q * 2.0, 6.2, -1.5), (q * 2.2, 0.3, -1.5), 0.12)
    beam(o, W, (-2.6, 6.4, 7.4), (2.6, 6.4, 7.4), 0.34)
    beam(o, W, (-2.1, 7.0, 13.4), (2.1, 7.0, 13.4), 0.34)


# --- the painters' yard -----------------------------------------------------------------------------------------------------------

SPRAY = ['Paint_c9553f', 'Paint_2f7d86', 'Paint_e0b04a', 'Paint_e6dfd0', 'Paint_35405c', 'Paint_c97f93', 'Paint_6f9a5f']


def mural(o, w, h, seed, part='DECO_murals', y=0.0, z=0.0):
    """A wall painted over by hand, no letters: a ground colour, big shapes across it, a border that has run."""
    rnd = __import__('random').Random(seed)
    col = rnd.sample(SPRAY, 5)
    lay = [0.0]

    def flat(colour, pts):
        lay[0] += 1
        d = z + 0.012 + 0.004 * lay[0]
        pts = [(min(max(a, -w / 2), w / 2), y + min(max(u, 0.0), h)) for a, u in pts]
        o.solid(f'{part}__{colour}', [[(a, u, d) for a, u in pts]], (sum(p[0] for p in pts) / len(pts), y + h / 2, -40))
    flat(col[0], [(-w / 2, 0), (w / 2, 0), (w / 2, h), (-w / 2, h)])
    kind = seed % 4
    if kind == 0:
        # waves
        for k in range(3):
            base, n = h * (0.72 - 0.24 * k), 12
            pts = [(-w / 2 + w * i / n, base + h * 0.13 * math.sin(i * 1.05 + k * 1.7 + seed)) for i in range(n + 1)]
            for p, q in zip(pts, pts[1:]):
                flat(col[1 + k], [(p[0], 0), (q[0], 0), q, p])
                lay[0] -= 1
            lay[0] += 1
    elif kind == 1:
        # a sun and its rays
        cx, cy, r = rnd.uniform(-0.25, 0.25) * w, h * 0.42, h * 0.34
        for k in range(12):
            a = math.pi * 2 * k / 12 + 0.1
            flat(col[1 + k % 2], [(cx, cy), (cx + w * math.cos(a), cy + w * math.sin(a)), (cx + w * math.cos(a + 0.27), cy + w * math.sin(a + 0.27))])
            lay[0] -= 1
        lay[0] += 1
        for e, c in ((1.0, col[3]), (0.72, col[4]), (0.4, col[1])):
            flat(c, [(cx + r * e * math.cos(i * math.pi / 9), cy + r * e * math.sin(i * math.pi / 9)) for i in range(18)])
    elif kind == 2:
        # slabs leaning over one another
        for k in range(6):
            a, s, t = -w / 2 + w * (k + rnd.uniform(0, 0.5)) / 6, w * rnd.uniform(0.1, 0.2), h * rnd.uniform(0.3, 0.6)
            flat(col[1 + k % 4], [(a, 0), (a + s, 0), (a + s + t, h), (a + t, h)])
        for k in range(3):
            a, u, r = rnd.uniform(-0.4, 0.4) * w, rnd.uniform(0.3, 0.7) * h, h * rnd.uniform(0.1, 0.2)
            flat(col[(k + 2) % 5], [(a + r * math.cos(i * math.pi / 7), u + r * math.sin(i * math.pi / 7)) for i in range(14)])
    else:
        # leaves
        for k in range(7):
            a, u, t, r = -w / 2 + w * (k + 0.5) / 7, h * rnd.uniform(0.25, 0.65), rnd.uniform(0.4, 2.6), h * rnd.uniform(0.35, 0.6)
            for e, c in ((1.0, col[1 + k % 4]), (0.55, col[(1 + (k + 1) % 4)])):
                flat(c, [(a + r * e * (math.cos(t) * s - math.sin(t) * v), u + r * e * (math.sin(t) * s + math.cos(t) * v)) for s, v in ((-1, 0), (-0.5, 0.3), (0.1, 0.4), (1, 0), (0.1, -0.4), (-0.5, -0.3))])
    for k in range(int(w / 1.1)):
        a = -w / 2 + rnd.uniform(0, w)
        flat(col[3], [(a, h), (a + 0.09, h), (a + 0.07, h - rnd.uniform(0.3, 0.5) * h), (a + 0.02, h - rnd.uniform(0.25, 0.5) * h)])
        lay[0] -= 1


def yard(b):
    """An old goods yard the painters have taken over: patched concrete with rails still in it, painted walls all round, brick sheds, a railway on
    its steel viaduct, streets and blocks beyond."""
    m = Mask('Graffiti')
    n, R, H = 6, 12.0, 60.0
    poly = []
    for q, e, a0 in ((1, 1, 0), (-1, 1, 90), (-1, -1, 180), (1, -1, 270)):
        for k in range(n + 1):
            a = math.radians(a0 + 90 * k / n)
            poly.append((q * (H - R) + R * math.cos(a), e * (H - R) + R * math.sin(a)))
    b.lay([dict(poly=poly, y=0)])
    bay = [(x, z) for x in range(-60, 60, 12) for z in range(-60, 60, 10)]
    for i, (x, z) in enumerate(bay):
        cell = [(x, z), (x + 12, z), (x + 12, z + 10), (x, z + 10)]
        d = fbm(x, z, 31, 3) + 0.25 * math.sin(i * 7.7)
        b.solid('FLOOR_Concrete_yard__' + ('Slab_8d8b84' if d > 0.2 else 'Slab_827f78' if d > -0.2 else 'Slab_979389'), [[(p[0], 0, p[1]) for p in cell]], (x + 6, -50, z + 5))
    for k in range(-5, 6):
        for s in range(-6, 6):
            if abs(k) < 5:
                strip(b, 'Concrete_5f5d58', (k * 12, s * 10), (k * 12, s * 10 + 10), 0.1, 0.012)
            strip(b, 'Concrete_5f5d58', (s * 10, k * 10), (s * 10 + 10, k * 10), 0.1, 0.012)
    # tarmac let into it, and two tracks that went to the sheds
    for x, z, w, d, yaw in ((-31, 30, 9, 5, 0), (22, -38, 6, 11, 0), (40, 30, 7, 5, 0), (-14, 9, 4, 8, 0), (-44, -24, 5, 9, 0), (14, 44, 10, 4, 0)):
        b.solid('DECO_lines_patch__Asphalt_4f5152', [[(x - w / 2, 0.014, z - d / 2), (x + w / 2, 0.014, z - d / 2 + 0.3), (x + w / 2 - 0.3, 0.014, z + d / 2), (x - w / 2 + 0.2, 0.014, z + d / 2 - 0.2)]], (x, -50, z))
    for c in (-21.5, 21.5):
        strip(b, 'Concrete_6d6a63', (c, -60), (c, 60), 2.3, 0.015)
        for q in (-0.72, 0.72):
            strip(b, 'Void_1d1c1a', (c + q - 0.09, -60), (c + q - 0.09, 60), 0.1, 0.02)
            strip(b, 'Brushed_8f8a82', (c + q, -60), (c + q, 60), 0.09, 0.022)
    tyre_marks(b, ((-50, -44), (-10, -36), (30, -46)), ((46, 4), (34, 26), (4, 30)), ((-48, 12), (-34, 34), (-6, 44)), ((10, -24), (34, -14), (52, -30)), on='Slab_6d6a64')
    # what the painters dropped: dry splashes, small and dull so they pass for the floor's own
    for k in range(34):
        x, z, r = b.random.uniform(-52, 52), b.random.uniform(-52, 52), b.random.uniform(0.25, 0.8)
        pts = [(x + r * (0.7 + 0.45 * b.random.random()) * math.cos(i * math.pi / 6), 0.026, z + r * (0.7 + 0.45 * b.random.random()) * math.sin(i * math.pi / 6)) for i in range(12)]
        b.solid('DECO_lines_drops__' + ('Paint_8d6a60', 'Paint_6b8486', 'Paint_a3966f', 'Paint_a8a49a')[k % 4], [pts], (x, -50, z))
    # the wall: cast panels between posts, painted, mesh over it
    ring = poly + poly[:1]
    for k, (x, z, yaw, w) in enumerate(bars(walk(ring, 9.0))):
        o = At(b, x, 0, z, yaw)
        side = 1 if (o.p((0, 0, 1))[0] - x) * -x + (o.p((0, 0, 1))[2] - z) * -z > 0 else -1
        o = At(b, x, 0, z, yaw + (0 if side > 0 else 180))
        box(o, 'SOLID_wall__Concrete_8f8b81_runs', 0, -0.3, -0.35, w + 0.1, 3.5, 0.5)
        box(o, 'DECO_wallcap__Concrete_a7a49b', 0, 3.2, -0.35, w + 0.1, 0.16, 0.7, bottom=True)
        box(o, 'DECO_wallcap__Concrete_77756f_runs', w / 2, 0, -0.2, 0.5, 3.35, 0.5)
        if w > 4 and k % 7 != 5:
            mural(o, w - 0.6, 2.75, 31 + k * 5, y=0.2, z=-0.1)
        elif w > 2:
            mural(o, w - 0.5, 2.6, 7 + k, y=0.25, z=-0.1)
    shut(b, ring, 0, 18)
    lid(b, 62, 62, 17.5)
    b.material('Mesh', 'Art/TrackKit/Materials/M_Kit_Fence')
    catch_fence(b, [(x * 1.006, z * 1.006) for x, z in ring], 3.3, 3.0, 9.0, 'Metal_59636a', lean=0.0)
    for k, (x, z, yaw, long, wide) in enumerate(m.islands()):
        if abs(x) < 6 and abs(z) < 6:
            can(b, x, z, min(long, wide) / 2)
        elif max(abs(x), abs(z)) < 52:
            box_painted(b, x, z, yaw, max(long, wide), k)
    surroundings(b)
    starts(b, m)
    b.air = dict(style='GoldenHour', sun=[30, 236, 0], sunColour='FFDDB0', sunPower=1.55, fog='C9C4BC', haze=0.0016, sky='4A86BD', above='93AAC2', side='C2B49C', under='625C52', reach=800)


def box_painted(b, x, z, yaw, long, k):
    """A goods container cut to what stands there, painted on both sides."""
    o = At(b, x, 0, z, yaw)
    long = max(4.2, long - 1.2)
    col = ('Corrugated_2f6d86', 'Corrugated_a8573a', 'Corrugated_b8923a', 'Corrugated_54806a')[k % 4]
    box(o, 'SOLID_boxes__' + col, 0, 0.1, 0, 2.5, 2.5, long, bottom=True)
    for q in (-1, 1):
        for e in (-1, 1):
            box(o, 'DECO_boxes__Metal_3f474c', q * 1.22, 0, e * (long / 2 - 0.05), 0.22, 2.7, 0.22)
        box(o, 'DECO_boxes__Metal_3f474c', q * 1.22, 2.5, 0, 0.2, 0.2, long)
        box(o, 'DECO_boxes__Metal_3f474c', 0, 2.5, q * (long / 2 - 0.05), 2.5, 0.2, 0.2)
        s = At(b, *o.p((q * 1.26, 0, 0)), yaw + 90 * q)
        mural(s, long - 1.0, 2.0, 100 + k * 3 + q, y=0.35, z=0.02)
    for e in (-0.6, 0.6):
        box(o, 'DECO_boxes__Brushed_a9aeb0', e, 0.25, long / 2 + 0.04, 0.09, 2.2, 0.09)


def can(b, x, z, r):
    """The painters' mark: a steel tank stood on end and sprayed as a can, on a round plinth."""
    b.cylinder('SOLID_can__Concrete_8f8b81_runs', x, -0.2, z, r * 1.0, 0.9, 28)
    b.cylinder('DECO_can__Concrete_a7a49b', x, 0.7, z, r * 1.03, 0.14, 28)
    tall = lambda h, c, s=1.0, n=24: b.cylinder('SOLID_can__' + c, x, h[0], z, r * 0.68 * s, h[1] - h[0], n)
    tall((0.8, 1.2), 'Brushed_a9aeb0', 1.04)
    tall((1.2, 3.2), 'Paint_2f7d86')
    tall((3.2, 4.0), 'Paint_e6dfd0')
    tall((4.0, 5.2), 'Paint_e0b04a')
    tall((5.2, 7.0), 'Paint_c9553f')
    b.lathe('SOLID_can__Brushed_a9aeb0', x, 7.0, z, [(r * 0.71, 0), (r * 0.71, 0.25), (r * 0.5, 0.95), (r * 0.3, 1.1), (r * 0.3, 1.5), (0, 1.5)], 24)
    b.cylinder('SOLID_can__Paint_e6dfd0', x, 8.5, z, r * 0.2, 0.75, 16)
    for k in range(14):
        a, h = k * 0.449, 0.5 + 0.9 * abs(math.sin(k * 2.3))
        for c, top in (('Paint_c9553f', 5.25), ('Paint_e0b04a', 4.05)):
            t, e = a + top, r * 0.69
            p = lambda u, y: (x + e * math.cos(t + u), y, z + e * math.sin(t + u))
            b.solid('DECO_can__' + c, [[p(-0.05, top), p(0.05, top), p(0.035, top - h * 0.8), p(0, top - h), p(-0.035, top - h * 0.8)]], (x, top, z))


def shed(b, x, z, yaw, w, d, h, seed, brick='Brick_8a5644'):
    """A brick goods shed with a north-light roof; its long side, which the yard sees, is painted from ground to eaves."""
    o = At(b, x, 0, z, yaw)
    box(o, f'DECO_sheds__{brick}_runs', 0, -0.5, 0, w, h + 0.5, d)
    box(o, 'DECO_sheds__Concrete_a7a49b', 0, h, 0, w + 0.5, 0.5, d + 0.5)
    bays = max(2, int(w / 9))
    for k in range(bays):
        a, c = -w / 2 + w * k / bays, -w / 2 + w * (k + 1) / bays
        for e in (1, -1):
            o.solid(f'DECO_sheds__{brick}_runs', [[(a, h + 0.4, e * d / 2), (c, h + 0.4, e * d / 2), (a, h + 4.0, e * d / 2)]], (a + 1, h + 1, 0))
        o.solid('DECO_sheds__Roof_59606a', [[(a, h + 4.1, d / 2 + 0.3), (c, h + 0.5, d / 2 + 0.3), (c, h + 0.5, -d / 2 - 0.3), (a, h + 4.1, -d / 2 - 0.3)]], (a, -9, 0))
        o.solid('DECO_sheds__Glass_43586a', [[(a, h + 0.5, d / 2), (a, h + 4.1, d / 2), (a, h + 4.1, -d / 2), (a, h + 0.5, -d / 2)]], (a + 9, h, 0))
        box(o, f'DECO_sheds__{brick}_runs', a, 0, d / 2 + 0.15, 0.9, h, 0.5)
        if k % 3 != seed % 3:
            mural(At(b, *o.p(((a + c) / 2, 0, d / 2)), yaw), w / bays - 1.2, h * 0.84, seed * 9 + k, y=h * 0.06, z=0.02)
        else:
            box(o, 'DECO_sheds__Concrete_a7a49b', (a + c) / 2, h * 0.3, d / 2, w / bays - 2.2, h * 0.5, 0.3, bottom=True)
            box(o, 'DECO_sheds__Glass_3a4a56', (a + c) / 2, h * 0.34, d / 2 + 0.04, w / bays - 2.8, h * 0.42, 0.3, bottom=True)
            for j in range(1, 4):
                box(o, 'DECO_sheds__Metal_3f474c', (a + c) / 2 - (w / bays - 2.8) * (0.5 - j / 4), h * 0.34, d / 2 + 0.1, 0.14, h * 0.42, 0.3, bottom=True)


def surroundings(b):
    rnd = b.random

    def tone(x, z, y, up):
        ax, az = abs(x), abs(z)
        if 70 < ax < 84 and z > -62 or 96 < z < 110 or 168 < ax < 180 or 176 < az < 188:
            return 'Asphalt_505152'
        if 62 < ax < 92 and z > -62 or 90 < z < 116:
            return 'Paver_9a9489'
        if -76 < z < -60 or ax < 62 and z > 60:
            return 'Gravel_857c6e'
        return None
    b.land(lambda x, z: -0.12 + 34 * smooth(420, 760, math.hypot(x, z)) * (0.5 + fbm(x, z, 170, 4)), 'Concrete_827f78', 860, 6, paint=tone, hole=lambda x, z: max(abs(x), abs(z)) < 58)
    for q in (-1, 1):
        dashes(b, 'Paint_d8d2bd', (q * 77, -56), (q * 77, 170), 0.2, 3, 4, -0.07)
    dashes(b, 'Paint_d8d2bd', (-170, 103), (170, 103), 0.2, 3, 4, -0.07)
    # sheds to the north, across the siding
    shed(b, -32, 80, 180, 54, 20, 9.5, 2)
    shed(b, 30, 78, 180, 45, 18, 12.0, 5, 'Brick_7a4a3a')
    b.cylinder('DECO_stack__Brick_8a5644_runs', 61, 0, 84, 2.3, 34, 16, 1.5)
    b.cylinder('DECO_stack__Concrete_a7a49b', 61, 33, 84, 1.8, 1.4, 16)
    for k in range(6):
        crate_box(b, -52 + k * 20 + rnd.uniform(-3, 3), 65.5, 90 + rnd.uniform(-3, 3), ('Corrugated_2f6d86', 'Corrugated_a8573a', 'Corrugated_54806a')[k % 3], -0.1, False)
    # the railway: a deck on trestles along the south, a train running over it
    Y, Z = 8.6, -79.0
    for x in range(-420, 421, 20):
        for q in (-1, 1):
            beam(b, 'DECO_viaduct__Metal_4f6a66', (x, -0.5, Z + q * 4.2), (x, Y - 1.5, Z + q * 2.6), 0.75)
        beam(b, 'DECO_viaduct__Metal_4f6a66', (x, 3.4, Z - 3.6), (x, 3.4, Z + 3.6), 0.4)
        beam(b, 'DECO_viaduct__Metal_4f6a66', (x, Y - 1.6, Z - 4), (x, Y - 1.6, Z + 4), 0.8)
        for q in (-1, 1):
            b.box('DECO_viaduct__Concrete_8f8b81_runs', x, -0.4, Z + q * 4.2, 2.2, 1.3, 2.2)
            b.box('DECO_viaduct__Metal_4f6a66', x + 10, Y - 1.5, Z + q * 3.4, 19.8, 1.5, 0.3)
            if abs(x) < 210:
                for s in (0, 10):
                    beam(b, 'DECO_viaduct__Metal_5d7a75', (x + s, Y - 1.4, Z + q * 3.6), (x + s + 10, Y - 0.1, Z + q * 3.6), 0.22)
                beam(b, 'DECO_viaduct__Metal_5d7a75', (x, Y + 1.25, Z + q * 3.7), (x + 20, Y + 1.25, Z + q * 3.7), 0.14)
                for s in (0, 5, 10, 15):
                    b.box('DECO_viaduct__Metal_5d7a75', x + s, Y, Z + q * 3.7, 0.16, 1.25, 0.16)
    b.box('DECO_viaduct__Gravel_6f675c', 0, Y - 0.3, Z, 840, 0.3, 7.4, bottom=True)
    for q in (-1, 1):
        b.box('DECO_viaduct__Brushed_8f8a82', 0, Y, Z + q * 0.75, 840, 0.17, 0.12)
    train(b)
    b.run = dict(x=-130, y=Y + 0.1, z=Z, yaw=90, speed=16, push=0, lead=150, lane=170, length=TRAIN, width=6.0, boxes=BOXES)
    # blocks on the other three sides, older and lower near the yard, towers far off
    kinds = ['FacadeBrick', 'FacadeBrick', 'FacadeHotel', 'Facade']
    for gx in range(-9, 10):
        for gz in range(-9, 10):
            x, z = gx * 46 + (12 if gx > 0 else -12), gz * 46 + 8
            d = max(abs(x), abs(z))
            if d < 92 or d > 430 or abs(z - Z) < 22 or (abs(x) < 70 and 40 < z < 124) or rnd.random() < 0.08:
                continue
            w, l = rnd.uniform(26, 34), rnd.uniform(26, 34)
            far = smooth(150, 380, d)
            h = 3.3 * int(rnd.uniform(3, 6) + far * rnd.uniform(0, 1) ** 2 * 20)
            kind = rnd.choice(kinds if far < 0.5 else ['FacadeGlass', 'Facade', 'FacadeBrick', 'FacadeHotel'])
            b.box('DECO_city__' + kind, x, -0.5, z, w, h + 0.5, l)
            if d < 260:
                b.box('DECO_citytrim__Concrete_a7a49b', x, h - 0.3, z, w + 0.9, 0.9, l + 0.9, bottom=True)
                b.box('DECO_citytrim__Concrete_77756f', x + rnd.uniform(-6, 6), h + 0.5, z + rnd.uniform(-6, 6), 7, 2.6, 5)
                if d < 130:
                    b.box('DECO_citytrim__' + rnd.choice(['Plaster_cbb99a', 'Paint_35523f', 'Paint_6b3a31']), x, -0.3, z, w + 0.5, 3.8, l + 0.5)
                    for q in (-1, 1):
                        b.box('DECO_citytrim__Glass_2b3f4a', x + q * (w / 2 + 0.24), 0.5, z, 0.14, 2.5, l - 4, bottom=True)
                        b.box('DECO_citytrim__Fabric_' + rnd.choice(['a8573a', '3f6a5a', 'c9b98c']), x + q * (w / 2 + 1.1), 3.0, z, 2.0, 0.18, l - 5, bottom=True)
                if rnd.random() < 0.3:
                    tank(b, x + rnd.uniform(-7, 7), h + 0.5, z + rnd.uniform(-7, 7))
    for q in (-1, 1):
        for k in range(11):
            if rnd.random() < 0.8:
                parked(b, q * (72 if k % 2 else 82), -50 + k * 12 + rnd.uniform(-2, 2), 0 if q * (k % 2 - 0.5) > 0 else 180, rnd.choice(PAINTS), -0.12, k % 4 == 0)
        for k in range(8):
            b.prop(LEAVES[k % 2], q * 67.5, -0.1, -48 + k * 17, None, rnd.uniform(0.9, 1.25))
            b.prop(LEAVES[k % 2], q * 88.5, -0.1, -42 + k * 17, None, rnd.uniform(0.9, 1.25))
    for x, z, yaw in ((-54, 64, 135), (54, 64, 225), (-64, -58, 45), (64, -58, 315)):
        lamp_mast(b, x, z, 15, yaw)


def tank(b, x, y, z):
    """A roof's water tank on legs."""
    for q in (-1, 1):
        for e in (-1, 1):
            b.box('DECO_citytrim__Metal_3f474c', x + q * 1.2, y, z + e * 1.2, 0.3, 2.4, 0.3)
    b.cylinder('DECO_citytrim__Wood_6e5138', x, y + 2.3, z, 1.9, 3.0, 12)
    b.cylinder('DECO_citytrim__Roof_59606a', x, y + 5.3, z, 2.1, 1.3, 12, 0.1)


MAPS = {'paint_works': works, 'paint_lake': lake, 'paint_garden': garden, 'paint_yard': yard}
