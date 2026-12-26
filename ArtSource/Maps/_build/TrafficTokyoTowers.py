# -*- coding: utf-8 -*-
# the towers of the traffic hunt's Neon Tokyo (TrafficTokyo.cs), drawn by CarParty/Tokyo Tower: windows, tiles and neon come from the shader, so they
# are few triangles. UV0.x says what a face is ((kind + 0.5) / 8), UV0.y a number of its own per part; UV1 is metres along the wall and up
# kinds: 0 curtain wall, 1 tiled wall, 2 neon line, 3 flats (windows and balconies), 4 shop front, 5 roof, 6 metal
# run: blender -b --factory-startup --python ArtSource/Maps/_build/TrafficTokyoTowers.py
# out: Assets/_Game/Art/Resources/Party/TrafficTokyoTower{,B,C,D,E}.fbx and TrafficTokyoScreenTower.fbx, ArtSource/Maps/TrafficTokyoTowers.blend. +Y is the street side; bases at z = 0, middle in the middle
import bpy, math, os, random

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
OUT = os.path.join(BASE, "Assets", "_Game", "Art", "Resources", "Party")
GLASS, TILE, NEON, FLATS, SHOP, ROOF, METAL = range(7)


class Part:
    def __init__(self, name):
        self.name, self.v, self.f, self.uv0, self.uv1 = name, [], [], [], []
        self.seed = 0.1

    def face(self, pts, kind, uv, hint):
        # newell normal against the hint
        nx = ny = nz = 0.0
        for i in range(len(pts)):
            a, b = pts[i], pts[(i + 1) % len(pts)]
            nx += (a[1] - b[1]) * (a[2] + b[2]); ny += (a[2] - b[2]) * (a[0] + b[0]); nz += (a[0] - b[0]) * (a[1] + b[1])
        if nx * hint[0] + ny * hint[1] + nz * hint[2] < 0:
            pts, uv = pts[::-1], uv[::-1]
        k = len(self.v)
        self.v += pts
        self.f.append(list(range(k, k + len(pts))))
        self.uv0 += [((kind + 0.5) / 8, self.seed)] * len(pts)
        self.uv1 += uv

    def walls(self, low, high, z0, z1, kind, v0=None, each=None):
        """walls between two outlines of as many points, counter-clockwise from above; metres run round it from the first point"""
        n, u = len(low), 0.0
        v0 = z0 if v0 is None else v0
        for i in range(n):
            j = (i + 1) % n
            a, b, c, d = low[i], low[j], high[j], high[i]
            w = math.hypot(b[0] - a[0], b[1] - a[1])
            if w < 1e-4:
                continue
            out = (b[1] - a[1], a[0] - b[0], 0.0)
            k = each(i, w) if each else kind
            self.face([(*a, z0), (*b, z0), (*c, z1), (*d, z1)], k, [(u, v0), (u + w, v0), (u + w, v0 + z1 - z0), (u, v0 + z1 - z0)], out)
            u += w

    def top(self, pts, z, kind=ROOF, up=1):
        self.face([(x, y, z) for x, y in pts], kind, [(x, y) for x, y in pts], (0, 0, up))

    def box(self, x0, x1, y0, y1, z0, z1, kind, roof=ROOF, floor=False):
        o = [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]
        self.walls(o, o, z0, z1, kind)
        self.top(o, z1, roof)
        if floor:
            self.top(o, z0, METAL, -1)

    def build(self):
        me = bpy.data.meshes.new(self.name)
        me.from_pydata(self.v, [], self.f)
        a, b = me.uv_layers.new(name="UVMap"), me.uv_layers.new(name="Metres")
        for i in range(len(me.loops)):
            k = me.loops[i].vertex_index
            a.data[i].uv, b.data[i].uv = self.uv0[k], self.uv1[k]
        ob = bpy.data.objects.new(self.name, me)
        bpy.context.collection.objects.link(ob)
        return ob


def rounded(hx, hy, r, seg=5, cx=0.0, cy=0.0, corners=(1, 1, 1, 1)):
    """a rectangle with round corners, counter-clockwise from its front right... corners: ++, -+, --, +-"""
    out = []
    for k, (sx, sy) in enumerate(((1, 1), (-1, 1), (-1, -1), (1, -1))):
        q = r if corners[k] else 0.02
        n = seg if corners[k] else 1
        for i in range(n + 1):
            a = math.radians(90 * k + 90.0 * i / n)
            out.append((cx + sx * (hx - q) + q * math.cos(a), cy + sy * (hy - q) + q * math.sin(a)))
    return out


def scaled(pts, k, cx=0.0, cy=0.0):
    return [(cx + (x - cx) * k, cy + (y - cy) * k) for x, y in pts]


def ledge(p, outline, z, h=0.5, k=1.03, kind=METAL):
    big = scaled(outline, k)
    p.walls(big, big, z, z + h, kind)
    p.top(big, z + h, METAL)
    p.top(big, z, METAL, -1)


def plant(p, x0, x1, y0, y1, z):
    """roof machinery behind a screen, a stair head, a tank on legs"""
    w, d = x1 - x0, y1 - y0
    p.box(x0 + w * 0.08, x0 + w * 0.5, y0 + d * 0.1, y0 + d * 0.55, z, z + 2.4, METAL)
    p.box(x0 + w * 0.62, x0 + w * 0.9, y0 + d * 0.15, y0 + d * 0.45, z, z + 3.2, TILE)
    cx, cy, r = x0 + w * 0.3, y0 + d * 0.78, min(w, d) * 0.13
    ring = [(cx + r * math.cos(math.radians(a)), cy + r * math.sin(math.radians(a))) for a in range(0, 360, 45)]
    p.walls(ring, ring, z + 1.2, z + 3.6, METAL)
    p.top(ring, z + 3.6, METAL)
    for sx in (-0.6, 0.6):
        p.box(cx + sx * r - 0.12, cx + sx * r + 0.12, cy - 0.12, cy + 0.12, z, z + 1.2, METAL)


def podium(p, hx, hy, h, r=1.2):
    o = rounded(hx, hy, r, 3)
    p.walls(o, o, 0, 4.4, SHOP)
    p.walls(o, o, 4.4, h, TILE)
    canopy = scaled(o, 0.995)
    p.top(o, h)
    return canopy


def tower_a():
    # podium, a shaft with big round corners, a slimmer one stepping out of it, a lit crown of fins: 22 x 22 x 46
    p = Part("TrafficTokyoTower")
    podium(p, 11, 11, 7.4)
    o = rounded(9.2, 9.2, 4.2, 6)
    p.seed = 0.3
    p.walls(o, o, 7.4, 30.0, GLASS)
    ledge(p, o, 30.0, 0.7, 1.03)
    p.top(o, 30.7)
    q = rounded(6.8, 6.8, 3.4, 6, cy=-1.2)
    p.seed = 0.55
    p.walls(q, q, 30.7, 41.0, GLASS)
    ledge(p, q, 40.8, 0.35, 1.03, NEON)
    p.top(q, 41.0)
    n = 18
    for i in range(n):
        x, y = q[int(i * len(q) / n)]
        l = math.hypot(x, y + 1.2)
        ux, uy = x / l, (y + 1.2) / l
        s = [(x - uy * 0.12, y + ux * 0.12), (x + uy * 0.12, y - ux * 0.12), (x - ux * 0.9 + uy * 0.12, y - uy * 0.9 - ux * 0.12), (x - ux * 0.9 - uy * 0.12, y - uy * 0.9 + ux * 0.12)][::-1]
        p.walls(s, s, 41.0, 44.2, METAL)
        p.top(s, 44.2, METAL)
    p.box(-2.6, 2.6, -3.8, 1.4, 41.0, 43.4, METAL)
    p.box(-0.18, 0.18, -1.4, -1.04, 43.4, 46.0, METAL)
    # a stair of light up one side of the shaft
    p.seed = 0.8
    p.box(9.0, 9.5, -1.0, 1.0, 7.4, 29.6, NEON)
    return p, (22, 22, 46)


def tower_c():
    # leaning slab with a curved front, terraces down one side: 22 x 22 x 50
    p = Part("TrafficTokyoTowerC")
    podium(p, 11, 11, 6.4)
    front = lambda hx, bulge, y0, y1: [(-hx, y0), (hx, y0)] + [(hx * math.cos(math.radians(a)), y1 + bulge * math.sin(math.radians(a))) for a in range(0, 181, 15)]
    levels = ((6.4, 20.0, 9.8), (20.0, 32.0, 8.2), (32.0, 43.0, 6.4))
    for k, (z0, z1, hx) in enumerate(levels):
        p.seed = 0.2 + 0.23 * k
        o = [(x + (9.8 - hx), y) for x, y in front(hx, 4.6 - k * 0.6, -9.0 + k * 0.8, 4.2 - k * 0.5)]
        p.walls(o, o, z0, z1, GLASS, each=lambda i, w: TILE if i == 0 else GLASS)
        c = (9.8 - hx, 0)
        big = scaled(o, 1.02, *c)
        p.walls(big, big, z1 - 0.1, z1 + 0.9, METAL)
        p.top(big, z1 + 0.9, ROOF)
        p.top(big, z1 - 0.1, METAL, -1)
    # the lit seam where the curve meets the flat
    p.box(9.5, 9.95, 3.6, 4.4, 6.4, 45.0, NEON)
    plant(p, -1.0, 7.5, -7.0, 2.5, 43.9)
    p.box(8.7, 9.1, -0.2, 0.2, 43.9, 50.0, METAL)
    return p, (22, 22, 50)


def tower_d():
    # four boxes stacked, each turned out over the last, gardens on the steps: 22 x 22 x 44
    p = Part("TrafficTokyoTowerD")
    podium(p, 11, 11, 6.0)
    stack = ((6.0, 16.5, 9.4, 9.4, 0.9, -0.9), (17.3, 26.5, 8.4, 9.0, -1.9, 0.9), (27.3, 34.5, 8.6, 7.6, 1.7, -1.6), (35.3, 41.0, 6.6, 6.6, -1.8, 0.6))
    for k, (z0, z1, hx, hy, cx, cy) in enumerate(stack):
        p.seed = 0.15 + 0.2 * k
        o = rounded(hx, hy, 1.4, 3, cx, cy)
        p.walls(o, o, z0, z1, GLASS if k % 2 == 0 else FLATS)
        p.top(o, z1)
        p.top(o, z0, METAL, -1)
        rim = scaled(o, 1.015, cx, cy)
        p.walls(rim, rim, z1, z1 + 0.9, TILE)
        inner = scaled(o, 0.97, cx, cy)
        # the wall's inside, seen from the street above
        for i in range(len(inner)):
            a, b = inner[i], inner[(i + 1) % len(inner)]
            p.face([(*a, z1), (*b, z1), (*b, z1 + 0.9), (*a, z1 + 0.9)], TILE, [(0, 0), (1, 0), (1, 1), (0, 1)], (cx - a[0], cy - a[1], 0))
        if k:
            neck = rounded(hx * 0.8, hy * 0.8, 1.0, 2, (cx + stack[k - 1][4]) / 2, (cy + stack[k - 1][5]) / 2)
            p.walls(neck, neck, z0 - 0.8, z0, NEON if k == 2 else METAL)
    plant(p, -6.5, 2.5, -4.0, 5.0, 41.0)
    p.box(-2.0, -1.7, 0.4, 0.7, 41.0, 44.0, METAL)
    return p, (22, 22, 44)


def tower_screen():
    # the crossing's tower: flat faces for the LED bands (at 10.8, from 18 to 46 up), round corners, a stepped lit crown: 22 x 22 x 52
    p = Part("TrafficTokyoScreenTower")
    podium(p, 11, 11, 6.0)
    o = rounded(10.6, 10.6, 1.5, 4)
    p.seed = 0.4
    p.walls(o, o, 6.0, 47.0, GLASS)
    ledge(p, o, 16.6, 0.8, 1.02)
    ledge(p, o, 46.6, 0.8, 1.02)
    q = rounded(7.6, 7.6, 2.4, 4)
    p.walls(q, q, 47.4, 50.2, TILE)
    ledge(p, q, 49.4, 0.4, 1.02, NEON)
    p.top(q, 50.2)
    p.box(-2.2, 2.2, -2.2, 2.2, 50.2, 52.0, METAL)
    return p, (22, 22, 52)


def tower_b():
    # pencil block of flats: balconies every storey on a rounded front, an open stair at the back: 10 x 22.5 x 28
    p = Part("TrafficTokyoTowerB")
    o = rounded(5.0, 10.4, 1.6, 4, 0, -0.85, corners=(1, 1, 0, 0))
    p.walls(o, o, 0, 3.8, SHOP)
    p.seed = 0.4
    p.walls(o, o, 3.8, 25.0, FLATS)
    p.top(o, 25.0)
    rim = scaled(o, 1.0)
    p.walls(rim, rim, 25.0, 25.9, TILE)
    for k in range(6):
        z = 6.9 + k * 3.03
        slab = [(-4.4, 9.0), (4.4, 9.0), (4.0, 10.9), (2.2, 11.25), (-2.2, 11.25), (-4.0, 10.9)]
        p.walls(slab, slab, z, z + 0.25, METAL)
        p.top(slab, z + 0.25, METAL)
        p.top(slab, z, METAL, -1)
        rail = scaled(slab, 0.99, 0, 10)
        p.walls(rail, rail, z + 0.25, z + 1.15, TILE)
    plant(p, -4.4, 4.4, -9.5, 3.0, 25.0)
    p.box(4.7, 5.0, 5.0, 5.5, 4.0, 25.6, NEON)
    return p, (10, 22.5, 28.6)


def tower_e():
    # narrow office with a folded glass front and a sloping head: 10 x 22.5 x 30
    p = Part("TrafficTokyoTowerE")
    o = [(-5, -11.25), (5, -11.25), (5, 9.0), (2.4, 11.25), (0.4, 9.8), (-2.4, 11.25), (-5, 9.4)]
    p.walls(o, o, 0, 4.2, SHOP)
    ledge(p, [(x * 0.96, y * 0.96) for x, y in o], 4.2, 0.4, 1.02)
    p.seed = 0.66
    p.walls(o, o, 4.6, 22.0, GLASS, each=lambda i, w: TILE if i in (1, 6) else GLASS)
    head = [(x * 0.92, y * 0.72 - 2.0) for x, y in o]
    p.walls(o, head, 22.0, 27.6, GLASS)
    p.top(head, 27.6)
    p.box(-2.4, 2.4, -8.0, -3.0, 27.6, 29.4, METAL)
    p.box(1.9, 2.15, -4.2, -3.95, 27.6, 31.0, METAL)
    p.box(4.75, 5.02, 8.3, 8.8, 4.6, 22.0, NEON)
    return p, (10, 22.5, 31)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    x = 0.0
    for make in (tower_a, tower_b, tower_c, tower_d, tower_e, tower_screen):
        p, dims = make()
        mn = [min(v[i] for v in p.v) for i in range(3)]
        mx = [max(v[i] for v in p.v) for i in range(3)]
        c = [(mn[0] + mx[0]) / 2, (mn[1] + mx[1]) / 2, (mn[2] + mx[2]) / 2]
        p.v = [(v[0] - c[0], v[1] - c[1], v[2] - c[2]) for v in p.v]
        ob = p.build()
        bpy.ops.object.select_all(action="DESELECT")
        ob.select_set(True)
        bpy.context.view_layer.objects.active = ob
        bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, p.name + ".fbx"), use_selection=True, object_types={"MESH"}, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
                                 axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False)
        size = [round(mx[i] - mn[i], 2) for i in range(3)]
        flag = "" if all(abs(size[i] - dims[i]) < 0.35 for i in range(3)) else " <<<"
        print("PART", p.name, "size", size, "wanted", dims, "tris", sum(len(f) - 2 for f in p.f), flag, flush=True)
        ob.location = (x, 0, size[2] / 2)
        x += 30
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(BASE, "ArtSource", "Maps", "TrafficTokyoTowers.blend"), compress=True)


if __name__ == "__main__":
    main()
