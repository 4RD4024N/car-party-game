"""Gulf Night venue kit for the track generator: floodlight mast, tent-roofed grandstand, pit garage, pit wall stand,
palms, shrub, skyline towers and a yacht.

Run:  Blender -b -P ArtSource/TrackGen/_build/gulf_venue.py
Writes one FBX per model to Assets/_Game/TrackGen/Biomes/GulfNight/Models and the scene to ArtSource/TrackGen/GulfVenue.blend.

Conventions (Blender axes): metres, Z up, the side that faces the road is -Y (stands climb towards +Y), the foot is at z 0.
Material slots are named GV_*; the Unity side (GulfVenueKit.cs) maps them by name onto its own materials.
"""
import math
import os
import random

import bmesh
import bpy
from mathutils import Matrix, Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
OUT = os.path.join(ROOT, "Assets", "_Game", "TrackGen", "Biomes", "GulfNight", "Models")
BLEND = os.path.join(ROOT, "ArtSource", "TrackGen", "GulfVenue.blend")


class Model:
    def __init__(self, name):
        self.name = name
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new("UVMap")
        self.mats = []
        self.xf = None  # optional point transform for what is added next

    def mat(self, name):
        if name not in self.mats:
            self.mats.append(name)
        return self.mats.index(name)

    def v(self, p):
        p = Vector(p)
        if self.xf:
            p = Vector(self.xf(p))
        return self.bm.verts.new(p)

    def face(self, verts, mat):
        try:
            f = self.bm.faces.new(verts)
        except ValueError:
            return None
        f.material_index = self.mat(mat)
        return f

    def box(self, x0, x1, y0, y1, z0, z1, mat):
        x0, x1 = min(x0, x1), max(x0, x1)
        y0, y1 = min(y0, y1), max(y0, y1)
        z0, z1 = min(z0, z1), max(z0, z1)
        c = [self.v((x1 if i & 4 else x0, y1 if i & 2 else y0, z1 if i & 1 else z0)) for i in range(8)]
        for q in ((0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)):
            self.face([c[k] for k in q], mat)

    def boxc(self, cx, cy, cz, sx, sy, sz, mat):
        self.box(cx - sx / 2, cx + sx / 2, cy - sy / 2, cy + sy / 2, cz - sz / 2, cz + sz / 2, mat)

    def cyl(self, cx, cy, z0, z1, r0, r1, seg, mat, caps=True):
        bottom, top = [], []
        for i in range(seg):
            a = 2 * math.pi * i / seg
            bottom.append(self.v((cx + r0 * math.cos(a), cy + r0 * math.sin(a), z0)))
            top.append(self.v((cx + r1 * math.cos(a), cy + r1 * math.sin(a), z1)))
        for i in range(seg):
            j = (i + 1) % seg
            self.face([bottom[i], bottom[j], top[j], top[i]], mat)
        if caps:
            self.face(top, mat)
            self.face(list(reversed(bottom)), mat)

    def tube(self, points, radii, seg, mat):
        """A tube through 3D points (each ring perpendicular to the path), closed at both ends."""
        rings = []
        for k, p in enumerate(points):
            p = Vector(p)
            d = (Vector(points[min(k + 1, len(points) - 1)]) - Vector(points[max(k - 1, 0)])).normalized()
            side = d.cross(Vector((0, 0, 1)))
            if side.length < 1e-4:
                side = Vector((1, 0, 0))
            side.normalize()
            up = side.cross(d).normalized()
            ring = []
            for i in range(seg):
                a = 2 * math.pi * i / seg
                ring.append(self.v(p + (side * math.cos(a) + up * math.sin(a)) * radii[k]))
            rings.append(ring)
        for k in range(len(rings) - 1):
            for i in range(seg):
                j = (i + 1) % seg
                self.face([rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]], mat)
        self.face(list(reversed(rings[0])), mat)
        self.face(rings[-1], mat)

    def prism_x(self, poly_yz, x0, x1, mat):
        """A polygon in the (y, z) plane pushed out along x."""
        area = sum(poly_yz[i][0] * poly_yz[(i + 1) % len(poly_yz)][1] - poly_yz[(i + 1) % len(poly_yz)][0] * poly_yz[i][1]
                   for i in range(len(poly_yz)))
        if area < 0:
            poly_yz = list(reversed(poly_yz))
        a = [self.v((x0, y, z)) for y, z in poly_yz]
        b = [self.v((x1, y, z)) for y, z in poly_yz]
        self.face(b, mat)
        self.face(list(reversed(a)), mat)
        n = len(poly_yz)
        for k in range(n):
            m = (k + 1) % n
            self.face([a[k], a[m], b[m], b[k]], mat)

    def sheet(self, grid, mat, double=True):
        """grid[i][j]: i along x, j along y; faces up (+z) and, if double, down too."""
        verts = [[self.v(p) for p in row] for row in grid]
        back = [[self.v(p) for p in row] for row in grid] if double else None
        for i in range(len(grid) - 1):
            for j in range(len(grid[0]) - 1):
                self.face([verts[i][j], verts[i + 1][j], verts[i + 1][j + 1], verts[i][j + 1]], mat)
                if double:
                    self.face([back[i][j], back[i][j + 1], back[i + 1][j + 1], back[i + 1][j]], mat)

    def blob(self, c, r, mat, squash=1.0, subdiv=1):
        res = bmesh.ops.create_icosphere(self.bm, subdivisions=subdiv, radius=r)
        verts = res["verts"]
        for vert in verts:
            p = Vector((vert.co.x, vert.co.y, vert.co.z * squash)) + Vector(c)
            vert.co = Vector(self.xf(p)) if self.xf else p
        idx = self.mat(mat)
        for f in {f for vert in verts for f in vert.link_faces}:
            f.material_index = idx

    def finish(self):
        bm = self.bm
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
        # box-projected UVs in metres: enough for tiling textures
        for f in bm.faces:
            n = f.normal
            ax = max(range(3), key=lambda i: abs(n[i]))
            for loop in f.loops:
                p = loop.vert.co
                if ax == 0:
                    loop[self.uv].uv = (p.y, p.z)
                elif ax == 1:
                    loop[self.uv].uv = (p.x, p.z)
                else:
                    loop[self.uv].uv = (p.x, p.y)
        mesh = bpy.data.meshes.new(self.name)
        bm.to_mesh(mesh)
        bm.free()
        for name in self.mats:
            m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
            mesh.materials.append(m)
        obj = bpy.data.objects.new(self.name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        return obj


def rot_x(pivot, degrees):
    a = math.radians(degrees)
    c, s = math.cos(a), math.sin(a)
    px, py, pz = pivot

    def f(p):
        y, z = p[1] - py, p[2] - pz
        return (p[0], py + y * c - z * s, pz + y * s + z * c)
    return f


# ---------------------------------------------------------------- floodlight mast

def floodlight():
    m = Model("GV_Floodlight")
    m.box(-0.7, 0.7, -0.7, 0.7, -0.4, 0.6, "GV_Concrete")
    m.cyl(0, 0, 0.6, 24.2, 0.36, 0.2, 8, "GV_Steel")
    for z in (8.0, 16.0):  # flange rings
        m.cyl(0, 0, z - 0.08, z + 0.08, 0.36 - z * 0.006, 0.36 - z * 0.006, 8, "GV_Steel")
    # service platform and rail
    m.box(-2.5, 2.5, -0.9, 0.7, 24.1, 24.25, "GV_Steel")
    m.box(-2.5, 2.5, 0.62, 0.7, 24.25, 25.2, "GV_Steel")
    for x in (-2.45, 2.45):
        m.box(x - 0.04, x + 0.04, -0.9, 0.7, 24.25, 25.2, "GV_Steel")
    # lamp head tilted to face down the road side
    pivot = (0.0, 0.0, 26.0)
    m.xf = rot_x(pivot, 28.0)
    m.box(-2.4, 2.4, 0.1, 0.35, 24.6, 27.4, "GV_Housing")
    for col in range(4):
        for row in range(3):
            x = -1.8 + col * 1.2
            z = 25.05 + row * 0.95
            m.box(x - 0.5, x + 0.5, -0.45, 0.1, z - 0.4, z + 0.4, "GV_Housing")
            m.box(x - 0.42, x + 0.42, -0.5, -0.45, z - 0.33, z + 0.33, "GV_Lamp")
    m.xf = None
    # arm from pole to head
    m.box(-0.15, 0.15, -0.1, 0.45, 23.0, 26.2, "GV_Steel")
    return m


# ---------------------------------------------------------------- grandstand

STAND_W, STAND_ROWS, ROW_D, ROW_RISE, FRONT_H = 12.0, 10, 0.85, 0.45, 1.2
STAND_TOP = FRONT_H + STAND_ROWS * ROW_RISE          # 5.7
STAND_D = STAND_ROWS * ROW_D                          # 8.5
ROOF_EDGE, ROOF_PEAK = STAND_TOP + 3.0, STAND_TOP + 7.2


def crowd_person(m, rnd, x, y, z, standing):
    colours = ("GV_CrowdA", "GV_CrowdB", "GV_CrowdC", "GV_CrowdD", "GV_CrowdE")
    shirt = colours[rnd.randrange(len(colours))]
    h = 0.62 if standing else 0.5
    m.box(x - 0.19, x + 0.19, y - 0.13, y + 0.13, z, z + h, shirt)
    m.boxc(x, y, z + h + 0.12, 0.2, 0.2, 0.22, "GV_Skin")
    if standing and rnd.random() < 0.35:  # arms up
        for s in (-1, 1):
            m.box(x + s * 0.2, x + s * 0.27, y - 0.04, y + 0.04, z + h - 0.1, z + h + 0.45, shirt)


def stand_module():
    m = Model("GV_StandModule")
    rnd = random.Random(7)
    hx = STAND_W / 2
    # stepped terraces
    m.box(-hx, hx, -0.3, 0.0, 0.0, FRONT_H + 0.25, "GV_Concrete")
    m.box(-hx, hx, -0.32, -0.3, FRONT_H - 0.55, FRONT_H + 0.15, "GV_Accent")  # fascia band
    for r in range(STAND_ROWS):
        y0, y1 = r * ROW_D, (r + 1) * ROW_D
        top = FRONT_H + (r + 1) * ROW_RISE
        m.box(-hx, hx, y0, y1, 0.0, top, "GV_Concrete")
        # bench with backrest
        m.box(-hx + 0.1, hx - 0.1, y0 + 0.3, y0 + 0.72, top, top + 0.42, "GV_Seat")
        m.box(-hx + 0.1, hx - 0.1, y0 + 0.68, y0 + 0.75, top + 0.42, top + 0.85, "GV_Seat")
        # aisle step at the module's edge
        m.box(-hx, -hx + 0.9, y0, y1, top, top + 0.02, "GV_Concrete")
        for k in range(20):
            x = -hx + 1.3 + k * 0.53
            if rnd.random() > 0.78:
                continue
            standing = rnd.random() < 0.25
            crowd_person(m, rnd, x, y0 + (0.42 if standing else 0.5), top + (0.0 if standing else 0.42), standing)
    m.box(-hx, hx, STAND_D, STAND_D + 0.3, 0.0, STAND_TOP + 1.3, "GV_Concrete")
    # tent roof: two peaked bays held by masts at the back and slim columns at the front
    for bay in (-1, 1):
        cx = bay * hx / 2
        n = 10
        grid = []
        for i in range(n + 1):
            u = -1 + 2 * i / n
            row = []
            for j in range(n + 1):
                v = -1 + 2 * j / n
                r = min(1.0, math.sqrt(u * u + v * v) / math.sqrt(2))
                base = ROOF_EDGE - 0.55 * (1 - (u * u) * (v * v))
                z = base + (ROOF_PEAK - ROOF_EDGE + 0.55) * (1 - r) ** 2.4
                row.append((cx + u * hx / 2, STAND_D * 0.5 - 0.6 + v * (STAND_D / 2 + 1.6), z))
            grid.append(row)
        m.sheet(grid, "GV_Membrane")
        cy = STAND_D * 0.5 - 0.6
        m.cyl(cx, cy, ROOF_PEAK - 0.4, ROOF_PEAK + 1.6, 0.12, 0.06, 6, "GV_Steel")  # peak mast tip
        m.blob((cx, cy, ROOF_PEAK + 1.7), 0.14, "GV_Lamp")
    for x in (-hx, 0.0):
        m.cyl(x, STAND_D + 0.5, 0.0, ROOF_EDGE + 0.3, 0.22, 0.16, 8, "GV_Steel")
        m.cyl(x, -1.5, FRONT_H, ROOF_EDGE - 0.2, 0.09, 0.07, 6, "GV_Steel")
    return m


def stand_end():
    m = Model("GV_StandEnd")
    m.prism_x([(-0.3, 0.0), (-0.3, FRONT_H + 0.25), (STAND_D + 0.3, STAND_TOP + 1.3), (STAND_D + 0.3, 0.0)], 0.0, 0.35,
              "GV_Concrete")
    m.box(0.0, 0.35, -0.32, -0.3, FRONT_H - 0.55, FRONT_H + 0.15, "GV_Accent")
    m.cyl(0.0, STAND_D + 0.5, 0.0, ROOF_EDGE + 0.3, 0.22, 0.16, 8, "GV_Steel")
    m.cyl(0.0, -1.5, FRONT_H, ROOF_EDGE - 0.2, 0.09, 0.07, 6, "GV_Steel")
    # stair tower beside the stand
    for k in range(8):
        z = k * (STAND_TOP / 8)
        m.box(0.35, 2.2, 1.0 + k * 0.9, 1.9 + k * 0.9, 0.0, z + 0.2, "GV_Concrete")
    m.box(2.1, 2.2, 1.0, 8.6, 0.0, STAND_TOP + 1.2, "GV_Steel")
    return m


# ---------------------------------------------------------------- pit building

PIT_W, PIT_D = 12.0, 20.0


def f1_car(m, cx, cy, mat):
    """A low single-seater on stands, nose towards -Y."""
    m.box(cx - 0.45, cx + 0.45, cy - 2.6, cy + 2.2, 0.35, 0.85, mat)          # tub and engine cover
    m.box(cx - 0.18, cx + 0.18, cy - 3.6, cy - 2.6, 0.3, 0.6, mat)           # nose
    m.box(cx - 0.95, cx + 0.95, cy - 3.9, cy - 3.5, 0.2, 0.3, mat)           # front wing
    m.box(cx - 0.6, cx + 0.6, cy + 2.2, cy + 2.6, 0.9, 1.25, mat)            # rear wing
    m.box(cx - 0.35, cx + 0.35, cy - 0.8, cy + 0.6, 0.85, 1.25, "GV_Dark")  # airbox / halo
    m.box(cx - 0.85, cx + 0.85, cy - 0.9, cy + 1.2, 0.35, 0.7, mat)          # sidepods
    for wx in (-1.0, 1.0):
        for wy in (-2.4, 1.6):
            m.box(cx + wx - 0.2, cx + wx + 0.2, cy + wy - 0.38, cy + wy + 0.38, 0.0, 0.72, "GV_Tyre")
    for wy in (-3.2, 2.0):  # stands
        m.box(cx - 0.3, cx + 0.3, cy + wy - 0.2, cy + wy + 0.2, 0.0, 0.3, "GV_Steel")


def pit_garage():
    m = Model("GV_PitGarage")
    rnd = random.Random(3)
    hx = PIT_W / 2
    # ground floor: the garage
    m.box(-hx, hx, -0.2, PIT_D, -0.3, 0.05, "GV_Floor")
    m.box(-hx + 1.0, hx - 1.0, 1.0, PIT_D - 2.5, 0.05, 0.07, "GV_Team")    # epoxy floor in the team's colour
    m.box(-hx, -hx + 0.6, -0.2, PIT_D, 0.0, 6.2, "GV_Structure")        # pillar / dividing wall
    m.box(-hx, hx, PIT_D - 2.0, PIT_D, 0.0, 6.0, "GV_Team")             # team-coloured back wall
    m.box(-hx + 1.5, hx - 1.5, PIT_D - 2.05, PIT_D - 2.0, 1.2, 4.6, "GV_Screen")  # big screen on the back wall
    m.box(-hx + 0.6, hx, PIT_D - 0.3, PIT_D, 0.0, 15.0, "GV_Structure")
    m.box(-hx + 0.6, hx, 2.0, PIT_D - 2.0, 5.6, 6.0, "GV_Dark")          # ceiling
    for x in (-3.0, 0.5, 4.0):                                           # light strips
        m.box(x - 0.15, x + 0.15, 2.5, PIT_D - 2.5, 5.45, 5.6, "GV_Lamp")
    # opening: steel frame, shutter rolled up, fascia with the team's panel and a lit strip
    m.box(-hx + 0.6, hx, -0.25, 0.1, 5.0, 5.15, "GV_Steel")
    m.box(hx - 0.15, hx, -0.25, 0.1, 0.0, 5.0, "GV_Steel")
    m.box(-hx + 0.6, hx, -0.15, 0.35, 5.15, 5.65, "GV_Steel")            # shutter box
    m.box(-hx, hx, -0.6, 2.0, 5.65, 6.5, "GV_Sign")                      # fascia
    m.box(-hx + 1.0, -hx + 4.5, -0.66, -0.6, 5.8, 6.35, "GV_Team")       # team panel
    m.box(-hx + 4.8, -hx + 6.0, -0.66, -0.6, 5.8, 6.35, "GV_Structure")  # number board
    m.box(-hx + 6.3, hx - 0.6, -0.65, -0.6, 5.95, 6.2, "GV_SignGlow")
    # inside: tool chests, tyre racks under blankets, the car on stands, a timing desk
    for k in range(5):
        y = 3.0 + k * 2.6
        m.box(-hx + 0.6, -hx + 1.3, y, y + 2.2, 0.0, 1.1, "GV_Team")
        m.box(-hx + 0.62, -hx + 1.32, y + 0.05, y + 2.15, 1.1, 1.14, "GV_Steel")
    for s_ in range(3):
        tx, ty = hx - 1.0, 3.5 + s_ * 3.0
        m.box(tx - 0.55, tx + 0.55, ty - 1.2, ty + 1.2, 0.0, 0.08, "GV_Steel")
        for k in range(4):
            m.box(tx - 0.42, tx + 0.42, ty - 1.05 + (k % 2) * 1.1, ty - 0.05 + (k % 2) * 1.1, 0.08 + (k // 2) * 0.7, 0.75 + (k // 2) * 0.7,
                  "GV_Team" if (k + s_) % 2 else "GV_Tyre")
    f1_car(m, 0.0, 8.0, "GV_Team")
    m.box(-2.2, 2.2, 14.0, 15.0, 0.0, 1.0, "GV_Dark")
    for x in (-1.4, 0.0, 1.4):
        m.box(x - 0.6, x + 0.6, 14.45, 14.5, 1.05, 1.75, "GV_Screen")
    for x in (-1.5, 1.5):  # mechanics
        crowd_person(m, rnd, x, 2.6, 0.0, True)
    # first floor: hospitality behind glass
    m.box(-hx, hx, -0.4, PIT_D, 6.5, 6.9, "GV_Structure")
    m.box(-hx + 0.6, hx, 0.6, 0.7, 6.9, 10.0, "GV_Glass")
    m.box(-hx, -hx + 0.6, 0.4, PIT_D, 6.9, 10.0, "GV_Structure")
    for x in (-hx + 3.0, 0.0, hx - 3.0):
        m.box(x - 0.06, x + 0.06, 0.5, 0.7, 6.9, 10.0, "GV_Steel")
    m.box(-hx + 0.6, hx, 0.5, 0.6, 8.35, 8.45, "GV_Steel")
    m.box(-hx + 0.6, hx, 0.7, PIT_D - 0.3, 6.9, 7.0, "GV_Warm")         # lit room floor seen through glass
    m.box(-hx + 0.6, hx, PIT_D - 0.6, PIT_D - 0.3, 7.0, 10.0, "GV_Warm")
    for k in range(3):  # guests at the window
        crowd_person(m, rnd, -3.5 + k * 3.2, 1.4, 6.9, True)
    # sponsor band with a lit edge
    m.box(-hx, hx, -0.9, 1.0, 10.0, 11.4, "GV_Accent")
    m.box(-hx, hx, -0.95, -0.9, 10.0, 10.12, "GV_SignGlow")
    # second floor: open terrace with a few rows of seats and fans
    m.box(-hx, hx, -0.9, PIT_D, 11.4, 11.7, "GV_Structure")
    m.box(-hx, hx, -0.9, -0.8, 11.7, 12.7, "GV_Glass")
    m.box(-hx, hx, -0.95, -0.75, 12.7, 12.78, "GV_Steel")
    for r in range(4):
        y = 1.0 + r * 1.0
        z = 11.7 + r * 0.35
        m.box(-hx, hx, y, PIT_D - 1.0 if r == 3 else y + 1.0, 11.7, z, "GV_Structure")
        m.box(-hx + 0.4, hx - 0.4, y + 0.25, y + 0.6, z, z + 0.42, "GV_Seat")
        for k in range(18):
            if rnd.random() > 0.7:
                continue
            crowd_person(m, rnd, -hx + 0.9 + k * 0.6, y + 0.45, z + 0.42, rnd.random() < 0.3)
    m.box(-hx, hx, 6.0, PIT_D - 0.3, 11.7, 15.0, "GV_Glass")
    # roof canopy with a lit edge, plant on the roof
    m.box(-hx, hx, -3.2, PIT_D + 0.4, 15.6, 16.0, "GV_Structure")
    m.box(-hx, -hx + 0.25, -3.0, -2.75, 12.7, 15.6, "GV_Steel")
    m.box(-hx + 0.6, hx, -3.25, -3.2, 15.5, 15.75, "GV_SignGlow")
    m.box(-3.0, 0.0, 10.0, 13.0, 16.0, 17.2, "GV_Steel")
    m.cyl(3.0, 12.0, 16.0, 19.5, 0.05, 0.03, 5, "GV_Steel")
    return m


def pit_box():
    """Painted on the working lane in front of a bay: a white outline, a team-coloured stop bar, the jack marks."""
    m = Model("GV_PitBox")
    w, d, t, h = 4.2, 3.2, 0.15, 0.01
    m.box(-w, w, -d, -d + t, 0.0, h, "GV_Paint")
    m.box(-w, w, d - t, d, 0.0, h, "GV_Paint")
    m.box(-w, -w + t, -d, d, 0.0, h, "GV_Paint")
    m.box(w - t, w, -d, d, 0.0, h, "GV_Paint")
    m.box(-3.6, -2.4, -0.9, 0.9, 0.0, h * 1.5, "GV_Team")      # stop board painted where the nose stops
    for x in (-2.2, 2.2):                                       # wheel marks
        for y in (-1.6, 1.6):
            m.box(x - 0.5, x + 0.5, y - 0.07, y + 0.07, 0.0, h * 1.5, "GV_Paint")
    return m


def pit_gantry():
    """Over the pit lane: posts either side, a lit sign and the lights; faces -Y (the cars coming)."""
    m = Model("GV_PitGantry")
    span = 8.0
    for x in (-span, span):
        m.box(x - 0.25, x + 0.25, -0.25, 0.25, 0.0, 6.6, "GV_Steel")
        m.box(x - 0.5, x + 0.5, -0.5, 0.5, -0.3, 0.2, "GV_Concrete")
    m.box(-span - 0.3, span + 0.3, -0.4, 0.4, 6.0, 7.4, "GV_Sign")
    m.box(-span + 0.5, span - 0.5, -0.46, -0.4, 6.25, 7.15, "GV_SignGlow")
    for k, mat in enumerate(("GV_Red", "GV_Red", "GV_Green")):
        x = -1.2 + k * 1.2
        m.box(x - 0.45, x + 0.45, -0.7, -0.4, 4.9, 5.8, "GV_Housing")
        m.box(x - 0.3, x + 0.3, -0.75, -0.7, 5.05, 5.65, mat)
    return m


def pit_end():
    m = Model("GV_PitEnd")
    m.box(0.0, 0.6, -0.9, PIT_D, 0.0, 15.6, "GV_Structure")
    m.box(0.0, 0.6, -3.2, PIT_D + 0.4, 15.6, 16.0, "GV_Structure")
    m.box(0.0, 0.25, -3.0, -2.75, 12.7, 15.6, "GV_Steel")
    m.box(0.6, 3.6, 4.0, 12.0, 0.0, 14.0, "GV_Structure")  # stair core
    m.box(0.6, 3.65, 5.0, 11.0, 2.0, 13.0, "GV_Glass")
    return m


def pit_wall_stand():
    m = Model("GV_PitWallStand")
    m.box(-1.8, 1.8, -1.2, 1.2, 0.0, 0.5, "GV_Structure")
    m.box(-1.7, 1.7, -1.1, -0.6, 0.5, 1.3, "GV_Dark")      # desk
    for x in (-1.1, 0.0, 1.1):
        m.box(x - 0.45, x + 0.45, -0.9, -0.85, 1.35, 1.95, "GV_Screen")
        m.box(x - 0.48, x + 0.48, -0.85, -0.78, 1.32, 1.98, "GV_Dark")
    for x in (-1.0, 1.0):  # stools and engineers
        m.cyl(x, 0.0, 0.5, 1.2, 0.18, 0.18, 6, "GV_Steel")
        m.box(x - 0.2, x + 0.2, -0.15, 0.15, 1.2, 1.8, "GV_Team")
        m.boxc(x, 0.0, 1.95, 0.2, 0.2, 0.24, "GV_Skin")
    for x in (-1.75, 1.75):
        m.box(x - 0.06, x + 0.06, 0.9, 1.05, 0.5, 2.8, "GV_Steel")
    m.box(-1.9, 1.9, -1.4, 1.3, 2.8, 2.95, "GV_Team")
    return m


# ---------------------------------------------------------------- vegetation

def palm(name, seed, height, lean):
    m = Model(name)
    rnd = random.Random(seed)
    pts, radii = [], []
    n = 9
    for k in range(n + 1):
        t = k / n
        pts.append((lean * t * t, 0.0, height * t))
        radii.append(0.26 - 0.1 * t)
    m.tube(pts, radii, 7, "GV_PalmTrunk")
    for k in range(1, n):  # rings
        x, _, z = pts[k]
        m.cyl(x, 0.0, z - 0.05, z + 0.05, radii[k] + 0.04, radii[k] + 0.04, 7, "GV_PalmTrunk", caps=False)
    top = Vector(pts[-1])
    m.blob((top.x, 0, top.z - 0.15), 0.35, "GV_PalmTrunk", squash=0.8)
    for c in range(4):
        a = c * math.pi / 2 + 0.4
        m.blob((top.x + math.cos(a) * 0.28, math.sin(a) * 0.28, top.z - 0.35), 0.14, "GV_Coconut", subdiv=1)
    fronds = 10
    for f in range(fronds):
        yaw = 2 * math.pi * f / fronds + rnd.uniform(-0.15, 0.15)
        length = rnd.uniform(3.2, 4.2)
        lift = rnd.uniform(0.35, 0.9)
        d = Vector((math.cos(yaw), math.sin(yaw), 0.0))
        side = Vector((-d.y, d.x, 0.0))
        segs = 6
        grid = []
        for i in range(segs + 1):
            t = i / segs
            centre = top + d * (length * t) + Vector((0, 0, lift * math.sin(t * math.pi * 0.6) * 1.2 - 1.9 * t * t))
            w = 0.75 * math.sin(math.pi * min(1.0, t * 1.1 + 0.08)) + 0.05
            droop = Vector((0, 0, -0.25 * w))
            grid.append([tuple(centre - side * w + droop), tuple(centre), tuple(centre + side * w + droop)])
        m.sheet(grid, "GV_PalmLeaf")
    return m


def shrub():
    m = Model("GV_Shrub")
    rnd = random.Random(11)
    for k in range(6):
        a = rnd.uniform(0, 2 * math.pi)
        r = rnd.uniform(0.0, 0.55)
        m.blob((math.cos(a) * r, math.sin(a) * r, 0.35 + rnd.uniform(0, 0.2)), rnd.uniform(0.35, 0.55), "GV_Shrub", squash=0.75)
    return m


# ---------------------------------------------------------------- skyline and marina

def tower(name, seed, w, d, h, setbacks):
    m = Model(name)
    rnd = random.Random(seed)
    z = 0.0
    for s in range(setbacks):
        top = h * (s + 1) / setbacks
        shrink = 1.0 - 0.14 * s
        hw, hd = w / 2 * shrink, d / 2 * shrink
        m.box(-hw, hw, -hd, hd, z, top, "GV_Facade")
        fz = z + 1.8
        while fz < top - 1.0:
            if rnd.random() < 0.8:
                m.box(-hw - 0.08, hw + 0.08, -hd - 0.08, hd + 0.08, fz, fz + 0.9, "GV_Window")
            fz += 3.6
        z = top
    m.cyl(0, 0, z, z + h * 0.12, 0.6, 0.15, 6, "GV_Steel")
    m.blob((0, 0, z + h * 0.12 + 0.2), 0.5, "GV_Lamp")
    return m


def plinth(m, hx, hy, margin=5.0):
    """A paved plot round a building, deep enough to sit on uneven ground."""
    m.box(-hx - margin, hx + margin, -hy - margin, hy + margin, -2.0, 0.12, "GV_Paving")
    m.box(-hx - margin, hx + margin, -hy - margin - 0.25, -hy - margin, 0.0, 0.25, "GV_Concrete")


def lit_bands(m, rnd, hx, hy, z0, z1, floor=3.4, lit=0.55):
    """Window bands on all four faces, some floors lit and some dark."""
    z = z0 + 1.0
    while z < z1 - 1.2:
        mat = "GV_Window" if rnd.random() < lit else "GV_WindowDark"
        m.box(-hx - 0.06, hx + 0.06, -hy - 0.06, hy + 0.06, z, z + floor * 0.42, mat)
        z += floor


def block_apartment():
    m = Model("GV_Block0")
    rnd = random.Random(31)
    hx, hy, top = 11.0, 8.0, 28.0
    plinth(m, hx, hy)
    m.box(-hx, hx, -hy, hy, 0.0, top, "GV_Render")
    lit_bands(m, rnd, hx, hy, 3.5, top, 3.2, 0.5)
    z = 3.5
    while z < top - 2:  # balconies front and back
        for y0, y1 in ((-hy - 1.4, -hy), (hy, hy + 1.4)):
            m.box(-hx + 1, hx - 1, y0, y1, z, z + 0.2, "GV_Structure")
            m.box(-hx + 1, hx - 1, y0 if y0 < 0 else y1 - 0.08, y0 + 0.08 if y0 < 0 else y1, z + 0.2, z + 1.1, "GV_Glass")
        z += 3.2
    m.box(-hx - 0.3, hx + 0.3, -hy - 0.3, hy + 0.3, 0.0, 3.5, "GV_Accent")  # shops at street level
    m.box(-hx + 1, hx - 1, -hy - 0.35, -hy - 0.3, 0.4, 3.0, "GV_Warm")
    m.box(-4, 4, -3, 3, top, top + 2.5, "GV_Render")
    m.cyl(6, 4, top, top + 3.0, 1.2, 1.2, 8, "GV_Steel")
    return m


def block_office():
    m = Model("GV_Block1")
    rnd = random.Random(32)
    hx, hy, top = 13.0, 13.0, 54.0
    plinth(m, hx, hy, 6.0)
    m.box(-hx, hx, -hy, hy, 0.0, top, "GV_Glass")
    lit_bands(m, rnd, hx - 0.05, hy - 0.05, 4.0, top, 3.6, 0.65)
    for k in range(9):  # vertical fins
        x = -hx + k * (2 * hx / 8)
        m.box(x - 0.15, x + 0.15, -hy - 0.5, -hy, 0.0, top + 1.0, "GV_Steel")
        m.box(x - 0.15, x + 0.15, hy, hy + 0.5, 0.0, top + 1.0, "GV_Steel")
    m.box(-hx - 0.5, hx + 0.5, -hy - 0.5, hy + 0.5, top, top + 1.4, "GV_Structure")
    m.box(-hx - 0.55, hx + 0.55, -hy - 0.55, hy + 0.55, top + 1.4, top + 1.8, "GV_SignGlow")  # crown
    m.box(-hx - 2.0, hx + 2.0, -hy - 3.5, -hy, 4.5, 5.0, "GV_Structure")                      # entrance canopy
    return m


def shop_row():
    m = Model("GV_Shops")
    rnd = random.Random(33)
    hx, hy = 18.0, 8.0
    plinth(m, hx, hy, 6.0)
    m.box(-hx, hx, -hy, hy, 0.0, 7.0, "GV_Render")
    for k in range(6):
        x = -hx + 1.0 + k * 6.0
        m.box(x, x + 5.0, -hy - 0.05, -hy, 0.3, 3.8, "GV_Warm" if rnd.random() < 0.8 else "GV_WindowDark")
        m.box(x, x + 5.0, -hy - 0.1, -hy, 4.2, 5.2, ("GV_SignGlow", "GV_Accent", "GV_Team")[k % 3])
    m.box(-hx - 0.5, hx + 0.5, -hy - 3.0, -hy, 3.9, 4.15, "GV_Structure")  # arcade canopy
    for k in range(7):
        m.box(-hx + k * 6.0 - 0.12, -hx + k * 6.0 + 0.12, -hy - 2.9, -hy - 2.65, 0.0, 3.9, "GV_Steel")
    for k in range(4):  # roof plant
        m.box(-12 + k * 7, -9 + k * 7, -2, 2, 7.0, 8.2, "GV_Steel")
    return m


def hotel():
    m = Model("GV_Hotel")
    rnd = random.Random(34)
    plinth(m, 18.0, 12.0, 8.0)
    m.box(-18, 18, -12, 12, 0.0, 8.0, "GV_Structure")                 # podium
    m.box(-18.1, 18.1, -12.1, -11.9, 1.0, 6.5, "GV_Warm")
    m.box(-12, 12, -24, -12, 5.5, 6.0, "GV_Structure")                # drop-off canopy
    z, hx, hy = 8.0, 14.0, 8.0
    for step in range(3):
        top = z + (30.0, 20.0, 14.0)[step]
        m.box(-hx, hx, -hy, hy, z, top, "GV_Facade")
        lit_bands(m, rnd, hx, hy, z, top, 3.3, 0.7)
        m.box(-hx - 0.3, hx + 0.3, -hy - 0.3, hy + 0.3, top - 0.4, top, "GV_SignGlow")
        z, hx, hy = top, hx - 3.0, hy - 1.5
    m.cyl(0, 0, z, z + 10.0, 1.6, 0.3, 8, "GV_Steel")
    m.blob((0, 0, z + 10.3), 0.7, "GV_Lamp")
    # pool on the podium
    m.box(8, 16, -10, -2, 8.0, 8.15, "GV_Pool")
    return m


def villa():
    m = Model("GV_Villa")
    plinth(m, 9.0, 8.0, 3.0)
    m.box(-9.3, 9.3, -8.3, 8.3, 0.0, 1.6, "GV_Render")                 # garden wall
    m.box(-8.8, 8.8, -7.8, 7.8, 1.0, 1.05, "GV_Shrub")                 # lawn inside it
    m.box(-6, 3, -1, 6, 0.0, 3.6, "GV_Structure")
    m.box(-3, 6, 1, 6.5, 3.6, 6.8, "GV_Structure")
    m.box(-5.9, 2.9, -1.05, -1.0, 0.4, 3.0, "GV_Warm")
    m.box(-2.9, 5.9, 0.95, 1.0, 4.0, 6.3, "GV_Glass")
    m.box(-7, 4, -3.5, -1, 3.4, 3.6, "GV_Structure")                    # pergola roof
    m.box(-6.5, 1.5, -7.0, -2.5, 1.0, 1.12, "GV_Pool")
    return m


def yacht():
    m = Model("GV_Yacht")
    # hull: a tapered prism, bow towards -Y
    hull = [(-9.0, 1.2), (-6.5, -0.6), (6.0, -0.6), (7.0, 1.4), (-9.6, 1.6)]
    m.prism_x([(y, z) for y, z in hull], -2.0, 2.0, "GV_Hull")
    m.box(-1.6, 1.6, -4.5, 5.0, 1.4, 3.2, "GV_Hull")
    m.box(-1.65, 1.65, -3.8, 3.5, 2.0, 2.8, "GV_Glass")
    m.box(-1.2, 1.2, -2.0, 3.0, 3.2, 4.6, "GV_Hull")
    m.box(-1.25, 1.25, -1.6, 2.2, 3.6, 4.3, "GV_Glass")
    m.box(-2.0, 2.0, 4.0, 6.8, 1.35, 1.45, "GV_Deck")
    m.cyl(0, 1.0, 4.6, 7.0, 0.08, 0.05, 6, "GV_Steel")
    return m


def export(obj, name):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    path = os.path.join(OUT, name + ".fbx")
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True, use_mesh_modifiers=True,
                             mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False, path_mode="AUTO")
    print("[gulf_venue] wrote", path, len(obj.data.polygons), "faces")


def main():
    os.makedirs(OUT, exist_ok=True)
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    builders = [
        floodlight(), stand_module(), stand_end(), pit_garage(), pit_end(), pit_wall_stand(),
        palm("GV_Palm0", 1, 8.5, 0.6), palm("GV_Palm1", 2, 10.5, 1.2), palm("GV_Palm2", 3, 7.0, -0.3),
        shrub(), tower("GV_Tower0", 21, 26, 26, 96, 3), tower("GV_Tower1", 22, 34, 22, 132, 4),
        tower("GV_Tower2", 23, 22, 22, 72, 2), yacht(),
        pit_box(), pit_gantry(), block_apartment(), block_office(), shop_row(), hotel(), villa(),
    ]
    spacing = 0.0
    for b in builders:
        obj = b.finish()
        export(obj, b.name)
        obj.location.x = spacing  # laid out side by side in the .blend
        spacing += 40.0
    os.makedirs(os.path.dirname(BLEND), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)


main()
