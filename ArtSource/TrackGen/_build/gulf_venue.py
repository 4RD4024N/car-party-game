"""Gulf Night venue kit for the track generator: floodlight mast, tent-roofed grandstand, the pit kit (bay, end piece, pit
box, gantry, pit wall stand), palms, shrub, skyline towers and a yacht.

Run:  Blender -b --factory-startup -P ArtSource/TrackGen/_build/gulf_venue.py
      ... -- pit                     only the pit kit's five models are written
      ... -- buildings               only the town's and the works' buildings
      ... -- airport                 only the airport's (airport_kit.py)
      ... -- GV_PitBox GV_Yacht      only the models named
      ... -- pit --out=<folder>      a trial run: FBX files into that folder, the .blend left alone
Writes one FBX per model to Assets/_Game/TrackGen/Biomes/GulfNight/Models and the scene to ArtSource/TrackGen/GulfVenue.blend.

Conventions (Blender axes): metres, Z up, the side that faces the road is -Y (stands climb towards +Y), the foot is at z 0.
Material slots are named GV_*; the Unity side (GulfNightKit.cs) maps them by name onto its own materials.
"""
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import airport_kit

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
OUT = os.path.join(ROOT, "Assets", "_Game", "TrackGen", "Biomes", "GulfNight", "Models")
BLEND = os.path.join(ROOT, "ArtSource", "TrackGen", "GulfVenue.blend")


class Model:
    def __init__(self, name):
        self.name = name
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new("UVMap")
        # window bays across, storeys up (CarParty/Building Facade draws the windows); -1: none on this face
        self.win = self.bm.loops.layers.uv.new("Windows")
        self.walls = []
        self.wall_of = self.bm.faces.layers.int.new("wall")
        # a screen's display (CarParty/Pit Screen): what it shows + 1 on the face, where on it (0..1) on its corners
        self.screen_of = self.bm.faces.layers.int.new("screen")
        self.su = self.bm.verts.layers.float.new("su")
        self.sv = self.bm.verts.layers.float.new("sv")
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

    def wall(self, x0, x1, y0, y1, z0, z1, mat, bay=3.2, storey=3.4, first=0.0):
        """A box whose sides have windows: whole bays across each side, whole storeys from `first` m above its foot."""
        before = set(self.bm.faces)
        self.box(x0, x1, y0, y1, z0, z1, mat)
        self.walls.append((x0, x1, y0, y1, z0 + first, max(1, round((x1 - x0) / bay)), max(1, round((y1 - y0) / bay)),
                           max(1, round((z1 - z0 - first) / storey)) / (z1 - z0 - first),
                           round(max(0.0, z0) / storey)))  # storeys go on counting up a stepped tower
        for f in set(self.bm.faces) - before:
            f[self.wall_of] = len(self.walls)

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
                loop[self.win].uv = (-1.0, -1.0)
            shows = f[self.screen_of]
            if shows:
                # the kind in the whole part, across in the fraction (kept off the next whole), up as it is
                for loop in f.loops:
                    u = min(max(loop.vert[self.su], 0.0), 1.0)
                    loop[self.win].uv = (shows - 1 + 0.002 + u * 0.996, loop.vert[self.sv])
                continue
            k = f[self.wall_of]
            if k and ax < 2:
                x0, x1, y0, y1, foot, across_x, across_y, per_m, below = self.walls[k - 1]
                for loop in f.loops:
                    p = loop.vert.co
                    u = (p.y - y0) / (y1 - y0) * across_y if ax == 0 else (p.x - x0) / (x1 - x0) * across_x
                    loop[self.win].uv = (u, (p.z - foot) * per_m + below)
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



def floodlight():
    m = Model("GV_Floodlight")
    m.box(-0.7, 0.7, -0.7, 0.7, -0.4, 0.6, "GV_Concrete")
    m.cyl(0, 0, 0.6, 24.2, 0.36, 0.2, 8, "GV_Steel")
    for z in (8.0, 16.0):  # flange rings
        m.cyl(0, 0, z - 0.08, z + 0.08, 0.36 - z * 0.006, 0.36 - z * 0.006, 8, "GV_Steel")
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
    m.box(-0.15, 0.15, -0.1, 0.45, 23.0, 26.2, "GV_Steel")
    return m


# grandstand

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
    m.box(-hx, hx, -0.32, -0.3, FRONT_H - 0.55, FRONT_H + 0.15, "GV_Accent")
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
        m.cyl(cx, cy, ROOF_PEAK - 0.4, ROOF_PEAK + 1.6, 0.12, 0.06, 6, "GV_Steel")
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


# pit building
#
# One bay per team, 12 m along the row and 20 m deep, the lane on -Y. The section the bay and the end piece share, from the
# ground up:
#   garage     0 .. 5.0      behind its roller door, a pier and the wall to the next bay on the bay line (-x side)
#   fascia     5.55 .. 6.8   the team's panel over the door
#   balcony    6.8 .. 8.3    a canopy over the working lane out to y -2.6, hospitality behind glass
#   band       10.3 .. 11.9  the team's colour right across the bay: the terrace's parapet
#   terrace    10.7 .. 15.4  seats and fans under the roof
#   roof       15.4 .. 16.2  out to y -3.4, its leading edge lit
#
# The generator builds no colliders from these meshes: it closes the row with a wall of its own 1.5 m inside the fronts
# (VenueMeshBuilder.PitWalls), on the keep-out line painted across each bay. Nothing a car could reach is modelled in
# front of it but the piers. The lobby uses the same bay and gives it colliders of its own (TrackLobbySetup).

PIT_W, PIT_D = 12.0, 20.0
PIT_HX = PIT_W / 2
PIT_FLOOR = 0.05                    # the garage floor over the lane
PIT_WALL = 0.25                     # half the wall between two bays; it stands on the bay line
PIT_PAINT = 0.012                   # paint over what it lies on
# the car's box on the garage floor (x0, x1, y0, y1); the lobby spawns a player's car in its middle (x 0, y 8) and
# TrackLobbySetup keeps its own copy of these numbers
PIT_BOX = (-2.2, 2.2, 4.6, 11.4)
# what a display shows (CarParty/Pit Screen): the race order, the circuit with the cars on it, the TV pictures, the
# car's data
SCREEN_TIMING, SCREEN_MAP, SCREEN_TV, SCREEN_TELEMETRY = 0, 1, 2, 3
BALCONY_Y, BALCONY_Z = -2.6, 7.15
BAND_Y, TERRACE_Z = -1.2, 10.7
ROOF_Y, ROOF_SOFFIT = -3.4, 15.4
ROOF = [(ROOF_Y, 15.72), (ROOF_Y, 15.94), (PIT_D + 0.3, 16.15), (PIT_D + 0.3, ROOF_SOFFIT), (0.0, ROOF_SOFFIT)]


class Kit(Model):
    """Model plus what the pit kit is built from: boxes with faces left out, bevelled solids, lofts, lathes, panels, paint.

    What keeps the exports free of z-fighting: solids that meet sink into each other instead of sharing a plane, a face
    buried in another solid is left out, and whatever lies flat on a surface stands at least 1 cm proud of it.
    """

    AXES = {"x": lambda a, u, v: (a, u, v), "y": lambda a, u, v: (u, a, v), "z": lambda a, u, v: (u, v, a)}

    def poly(self, pts, mat, away=None):
        """A face through pts; with away (a point) it is turned to face away from it."""
        pts = [Vector(p) for p in pts]
        pts = [p for i, p in enumerate(pts) if (p - pts[i - 1]).length > 1e-6]
        if len(pts) < 3:
            return None
        if away is not None:
            n = Vector((0.0, 0.0, 0.0))
            for i, p in enumerate(pts):
                q = pts[(i + 1) % len(pts)]
                n += Vector(((p.y - q.y) * (p.z + q.z), (p.z - q.z) * (p.x + q.x), (p.x - q.x) * (p.y + q.y)))
            centre = sum(pts, Vector((0.0, 0.0, 0.0))) / len(pts)
            if n.dot(centre - Vector(away)) < 0:
                pts.reverse()
        return self.face([self.v(p) for p in pts], mat)

    def bx(self, x0, x1, y0, y1, z0, z1, mat, skip=""):
        """A box without the faces named in skip: W E (-x +x), S N (-y +y), B T (-z +z)."""
        x0, x1 = min(x0, x1), max(x0, x1)
        y0, y1 = min(y0, y1), max(y0, y1)
        z0, z1 = min(z0, z1), max(z0, z1)
        c = [(x1 if i & 4 else x0, y1 if i & 2 else y0, z1 if i & 1 else z0) for i in range(8)]
        centre = ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)
        for key, q in (("W", (0, 1, 3, 2)), ("E", (4, 6, 7, 5)), ("S", (0, 4, 5, 1)), ("N", (2, 3, 7, 6)),
                       ("B", (0, 2, 6, 4)), ("T", (1, 5, 7, 3))):
            if key not in skip:
                self.poly([c[k] for k in q], mat, centre)

    def flat(self, x0, x1, y0, y1, z, mat):
        """Paint: one face looking up."""
        x0, x1 = min(x0, x1), max(x0, x1)
        y0, y1 = min(y0, y1), max(y0, y1)
        self.poly([(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)], mat, ((x0 + x1) / 2, (y0 + y1) / 2, z - 1.0))

    def loft(self, rings, mat, cap0=True, cap1=True, mats=None, cap0_mat=None, cap1_mat=None):
        """Rings of points (the same number in each, each a loop round the solid) joined by quads; mats: one per span."""
        rings = [[Vector(p) for p in ring] for ring in rings]
        mids = [sum(ring, Vector((0.0, 0.0, 0.0))) / len(ring) for ring in rings]
        n = len(rings[0])
        for k in range(len(rings) - 1):
            inside = (mids[k] + mids[k + 1]) / 2
            for i in range(n):
                j = (i + 1) % n
                self.poly([rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]], mats[k] if mats else mat, inside)
        if cap0:
            self.poly(rings[0], cap0_mat or (mats[0] if mats else mat), mids[1])
        if cap1:
            self.poly(rings[-1], cap1_mat or (mats[-1] if mats else mat), mids[-2])

    def cbox(self, x0, x1, y0, y1, z0, z1, mat, cp=0.0, ct=0.0, cb=0.0, top=True, bottom=False, top_mat=None):
        """A box with its upright edges cut by cp and its top and bottom edges by ct and cb; no bottom face unless asked."""
        x0, x1 = min(x0, x1), max(x0, x1)
        y0, y1 = min(y0, y1), max(y0, y1)

        def ring(z, inset):
            a0, a1, b0, b1 = x0 + inset, x1 - inset, y0 + inset, y1 - inset
            if cp <= 0:
                return [(a0, b0, z), (a1, b0, z), (a1, b1, z), (a0, b1, z)]
            return [(a0 + cp, b0, z), (a1 - cp, b0, z), (a1, b0 + cp, z), (a1, b1 - cp, z),
                    (a1 - cp, b1, z), (a0 + cp, b1, z), (a0, b1 - cp, z), (a0, b0 + cp, z)]

        rings = [ring(z0, cb), ring(z0 + cb, 0.0)] if cb > 0 else [ring(z0, 0.0)]
        rings += [ring(z1 - ct, 0.0), ring(z1, ct)] if ct > 0 else [ring(z1, 0.0)]
        self.loft(rings, mat, cap0=bottom, cap1=top, cap1_mat=top_mat)

    def prism(self, axis, poly, a0, a1, mat, mats=None, skip=(), cap0=True, cap1=True):
        """A polygon pushed out along an axis from a0 to a1: (y, z) points for x, (x, z) for y, (x, y) for z. Edge k runs
        from poly[k] to poly[k + 1]; mats gives some edges their own material, skip leaves edges out."""
        to3 = self.AXES[axis]
        a0, a1 = min(a0, a1), max(a0, a1)
        n = len(poly)
        area = sum(poly[i][0] * poly[(i + 1) % n][1] - poly[(i + 1) % n][0] * poly[i][1] for i in range(n))
        ccw = (area > 0) != (axis == "y")  # (u, v, axis) is right-handed for x and z, left-handed for y
        lo = [to3(a0, u, v) for u, v in poly]
        hi = [to3(a1, u, v) for u, v in poly]
        if cap1:
            self.face([self.v(p) for p in (hi if ccw else hi[::-1])], mat)
        if cap0:
            self.face([self.v(p) for p in (lo[::-1] if ccw else lo)], mat)
        for k in range(n):
            if k in skip:
                continue
            j = (k + 1) % n
            quad = [lo[k], lo[j], hi[j], hi[k]] if ccw else [lo[j], lo[k], hi[k], hi[j]]
            self.face([self.v(p) for p in quad], (mats or {}).get(k, mat))

    def plate(self, axis, sign, u0, u1, v0, v1, at, proud, mat, bevel=0.03, sink=0.03):
        """A bevelled panel on a surface at `at` along an axis, facing sign along it and standing proud of it; its back is
        sunk into the surface and left open. (u, v) as in prism."""
        to3 = self.AXES[axis]
        u0, u1 = min(u0, u1), max(u0, u1)
        v0, v1 = min(v0, v1), max(v0, v1)

        def ring(a, inset):
            return [to3(a, u0 + inset, v0 + inset), to3(a, u1 - inset, v0 + inset),
                    to3(a, u1 - inset, v1 - inset), to3(a, u0 + inset, v1 - inset)]

        rings = [ring(at - sign * sink, 0.0)]
        if bevel > 0:
            rings += [ring(at + sign * (proud - bevel), 0.0), ring(at + sign * proud, bevel)]
        else:
            rings.append(ring(at + sign * proud, 0.0))
        self.loft(rings, mat, cap0=False)

    def screen(self, axis, sign, u0, u1, v0, v1, at, proud, shows, bevel=0.012, sink=0.02):
        """A display: a dark bezelled panel as plate() makes it, its glass a face just proud of it that tells CarParty/Pit
        Screen what to show (SCREEN_*) and where on the display each corner is."""
        u0, u1 = min(u0, u1), max(u0, u1)
        v0, v1 = min(v0, v1), max(v0, v1)
        self.plate(axis, sign, u0, u1, v0, v1, at, proud, "GV_Dark", bevel=bevel, sink=sink)
        to3 = self.AXES[axis]
        b = bevel + 0.012
        corners = [(u0 + b, v0 + b), (u1 - b, v0 + b), (u1 - b, v1 - b), (u0 + b, v1 - b)]
        verts = []
        for u, v in corners:
            vert = self.v(to3(at + sign * (proud + 0.004), u, v))
            # across as the viewer sees it: facing -y or +x runs with u, the others against it
            across = (u - u0) / (u1 - u0)
            if (axis == "y" and sign > 0) or (axis == "x" and sign < 0):
                across = 1.0 - across
            vert[self.su] = across
            vert[self.sv] = (v - v0) / (v1 - v0)
            verts.append(vert)
        face = self.face(verts, "GV_Screen")
        if face is None:
            return
        face.normal_update()
        mid = ((u0 + u1) / 2, (v0 + v1) / 2)
        out, base = to3(at + sign, *mid), to3(at, *mid)
        if self.xf:
            out, base = self.xf(out), self.xf(base)
        if face.normal.dot(Vector(out) - Vector(base)) < 0:
            face.normal_flip()
        face[self.screen_of] = shows + 1

    def frame(self, x0, x1, y0, y1, w, z0, z1, mat):
        """A level rectangular ring of beams w wide, mitred at the corners."""
        outer = [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]
        inner = [(x0 + w, y0 + w), (x1 - w, y0 + w), (x1 - w, y1 - w), (x0 + w, y1 - w)]
        for i in range(4):
            j = (i + 1) % 4
            o0, o1, i0, i1 = outer[i], outer[j], inner[i], inner[j]
            mid = ((o0[0] + o1[0] + i0[0] + i1[0]) / 4, (o0[1] + o1[1] + i0[1] + i1[1]) / 4, (z0 + z1) / 2)
            self.poly([(*o0, z0), (*o1, z0), (*o1, z1), (*o0, z1)], mat, mid)
            self.poly([(*i0, z0), (*i1, z0), (*i1, z1), (*i0, z1)], mat, mid)
            self.poly([(*o0, z1), (*o1, z1), (*i1, z1), (*i0, z1)], mat, mid)
            self.poly([(*o0, z0), (*o1, z0), (*i1, z0), (*i0, z0)], mat, mid)

    def lathe(self, axis, origin, profile, seg, mat, mats=None, cap0=None, cap1=None, mirror=False):
        """A profile turned about an axis through origin. profile: (radius, along) pairs running round the half section with
        the solid on the axis' side: out along the low end, up the outside, back in along the high end. mats: one per span.
        cap0, cap1: materials of discs closing the first and the last ring. mirror: along runs the other way."""
        o = Vector(origin)

        def point(r, a, i):
            t = 2 * math.pi * i / seg
            c, s = math.cos(t) * r, math.sin(t) * r
            a = -a if mirror else a
            return o + Vector({"x": (a, c, s), "y": (s, a, c), "z": (c, s, a)}[axis])

        rings = [[point(r, a, i) for i in range(seg)] for r, a in profile]

        def add(pts, material):
            self.face([self.v(p) for p in (pts[::-1] if mirror else pts)], material)

        for k in range(len(rings) - 1):
            for i in range(seg):
                j = (i + 1) % seg
                add([rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]], mats[k] if mats else mat)
        if cap0:
            add(rings[0][::-1], cap0)
        if cap1:
            add(rings[-1], cap1)

    def finish(self):
        bm = self.bm
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
        bmesh.ops.triangulate(bm, faces=bm.faces[:], quad_method="BEAUTY", ngon_method="EAR_CLIP")
        thin = [f for f in bm.faces if f.calc_area() < 1e-8]
        if thin:
            bmesh.ops.delete(bm, geom=thin, context="FACES")
        return super().finish()


def place(m, x, y, z, yaw=0.0):
    """What is added next is turned yaw degrees about z and moved to (x, y, z); m.xf = None ends it."""
    a = math.radians(yaw)
    c, s = math.cos(a), math.sin(a)
    m.xf = lambda p: (x + p[0] * c - p[1] * s, y + p[0] * s + p[1] * c, z + p[2])


def figure(m, x, y, z, yaw, shirt, legs="GV_Dark", pose="stand", arms="down", cap=None, hair=None):
    """A chunky person facing -Y before yaw: standing on z, or (pose sit) on a seat whose top is z. hair: the back of the
    head, for those seen from behind."""
    place(m, x, y, z, yaw)
    if pose == "sit":
        # thighs forward and shins down as one piece; open where it lies on the seat and stands on the floor
        m.prism("x", [(0.1, 0.0), (0.1, 0.17), (-0.42, 0.17), (-0.42, -0.44), (-0.27, -0.44), (-0.27, 0.0)], -0.19, 0.19,
                legs, skip=(3, 5))
        base = 0.12
    else:
        for s in (-1, 1):
            m.bx(s * 0.03, s * 0.2, -0.1, 0.1, -0.02, 0.86, legs, skip="BT")
        base = 0.82
    m.loft([[(-0.2, -0.11, base), (0.2, -0.11, base), (0.2, 0.12, base), (-0.2, 0.12, base)],
            [(-0.25, -0.13, base + 0.56), (0.25, -0.13, base + 0.56), (0.25, 0.13, base + 0.56), (-0.25, 0.13, base + 0.56)],
            [(-0.17, -0.1, base + 0.64), (0.17, -0.1, base + 0.64), (0.17, 0.11, base + 0.64), (-0.17, 0.11, base + 0.64)]],
           shirt, cap0=pose != "sit")
    neck = base + 0.62
    m.bx(-0.125, 0.125, -0.13, 0.12, neck, neck + 0.3, "GV_Skin", skip="B")
    if hair:
        m.bx(-0.132, 0.132, 0.0, 0.128, neck + 0.08, neck + 0.315, hair, skip="S")
    if cap:
        m.bx(-0.14, 0.14, -0.17, 0.135, neck + 0.2, neck + 0.33, cap)
    shoulder = base + 0.6
    for s in (-1, 1):
        if arms == "up":
            m.bx(s * 0.2, s * 0.31, -0.06, 0.06, shoulder - 0.14, shoulder + 0.5, shirt, skip="B")
        elif arms == "forward":
            m.bx(s * 0.2, s * 0.31, -0.6, 0.06, shoulder - 0.2, shoulder - 0.08, shirt)
        elif arms == "down":
            m.bx(s * 0.235, s * 0.345, -0.065, 0.065, shoulder - 0.6, shoulder - 0.02, shirt)
    m.xf = None


def monitor(m, x, y, z, w, h, yaw=0.0, shows=None):
    """A thick screen on a foot standing on z, its display facing -Y before yaw; shows: SCREEN_*, telemetry if none."""
    place(m, x, y, z, yaw)
    m.bx(-0.09, 0.09, -0.02, 0.1, -0.02, 0.2, "GV_Dark", skip="BT")
    m.cbox(-w / 2, w / 2, -0.03, 0.09, 0.16, 0.16 + h, "GV_Dark", ct=0.02, bottom=True)
    m.screen("y", -1, -w / 2 + 0.03, w / 2 - 0.03, 0.19, 0.13 + h, -0.03, 0.015,
             SCREEN_TELEMETRY if shows is None else shows, bevel=0.008, sink=0.02)
    m.xf = None


def hung_screen(m, x, y, w, h, yaw, shows, bottom=3.0, ceiling=5.7):
    """A broadcast screen hung from the ceiling on two rods, its bottom edge at `bottom`, facing -Y before yaw."""
    place(m, x, y, 0.0, yaw)
    top = bottom + h
    for s in (-1, 1):
        m.bx(s * w * 0.3 - 0.03, s * w * 0.3 + 0.03, 0.02, 0.08, top - 0.05, ceiling + 0.02, "GV_Steel", skip="BT")
    m.cbox(-w / 2, w / 2, -0.04, 0.1, bottom, top, "GV_Dark", cp=0.02, ct=0.02, bottom=True)
    m.screen("y", -1, -w / 2 + 0.02, w / 2 - 0.02, bottom + 0.02, top - 0.02, -0.04, 0.015, shows, bevel=0.01)
    m.xf = None


def stool(m, x, y, z):
    """A round stool standing on z; its seat is 0.79 over it."""
    m.lathe("z", (x, y, z - 0.01), [(0.2, 0.0), (0.2, 0.05), (0.08, 0.09), (0.08, 0.7), (0.21, 0.72), (0.21, 0.8)], 8,
            "GV_Steel", mats=["GV_Steel", "GV_Steel", "GV_Steel", "GV_Dark", "GV_Dark"], cap1="GV_Dark")


def tyre_stack(m, x, y, z, count, blanket=None, seg=10):
    """Slicks stacked on z, a groove between each two; bare with a marked side wall, or under a blanket of that material."""
    pitch, r = 0.37, 0.39 if blanket else 0.36
    body = blanket or "GV_Tyre"
    profile, mats = [(r - 0.06, 0.0)], []
    for k in range(count):
        z0 = k * pitch
        profile += [(r, z0 + 0.06), (r, z0 + pitch - 0.06), (r - 0.06, z0 + pitch)]
        mats += [body] * 3
    top = count * pitch
    if blanket:
        m.lathe("z", (x, y, z), profile, seg, body, mats=mats, cap1=body)
        return
    profile += [(0.26, top), (0.215, top), (0.19, top - 0.09)]
    mats += ["GV_Accent", "GV_Tyre", "GV_Steel"]
    m.lathe("z", (x, y, z), profile, seg, body, mats=mats, cap1="GV_Steel")


def oct_ring(y, x0, x1, z0, z1, c):
    """An eight-sided section in the (x, z) plane at y."""
    return [(x0 + c, y, z0), (x1 - c, y, z0), (x1, y, z0 + c), (x1, y, z1 - c), (x1 - c, y, z1), (x0 + c, y, z1),
            (x0, y, z1 - c), (x0, y, z0 + c)]


def race_car(m, cx, cy, floor, lift, body):
    """An open-wheel racer on its jacks, nose towards -Y, its wheels hanging `lift` over the floor."""
    place(m, cx, cy, floor + lift)
    hull = [(-2.72, 0.10, 0.30, 0.40, 0.03), (-2.2, 0.17, 0.27, 0.47, 0.05), (-1.2, 0.30, 0.22, 0.62, 0.08),
            (-0.45, 0.40, 0.18, 0.74, 0.10), (0.75, 0.42, 0.18, 0.80, 0.10), (1.7, 0.30, 0.20, 0.62, 0.08),
            (2.45, 0.15, 0.26, 0.46, 0.05)]
    m.loft([oct_ring(y, -w, w, z0, z1, c) for y, w, z0, z1, c in hull], body)
    m.cbox(-0.8, 0.8, -1.1, 2.25, 0.11, 0.2, "GV_Dark", cp=0.12, bottom=True)
    m.cbox(-0.26, 0.26, -0.4, 0.5, 0.66, 0.86, "GV_Dark", cp=0.06, ct=0.05)
    m.blob((0.0, 0.12, 0.93), 0.15, "GV_Accent")                                                  # the driver's helmet
    m.loft([oct_ring(0.55, -0.15, 0.15, 0.74, 1.06, 0.05), oct_ring(1.0, -0.17, 0.17, 0.74, 1.08, 0.05),
            oct_ring(2.1, -0.06, 0.06, 0.5, 0.7, 0.02)], "GV_Paint", cap0_mat="GV_Dark")
    pod = [(-0.3, 0.36, 0.86, 0.17, 0.60, 0.07), (0.6, 0.36, 0.92, 0.17, 0.60, 0.08), (1.5, 0.26, 0.56, 0.17, 0.46, 0.06),
           (2.05, 0.18, 0.36, 0.19, 0.36, 0.04)]
    for s in (-1, 1):
        m.loft([oct_ring(y, min(s * x0, s * x1), max(s * x0, s * x1), z0, z1, c) for y, x0, x1, z0, z1, c in pod], body,
               cap0_mat="GV_Dark")
        # front wing: flap, end plate and the pylon under the nose
        m.bx(s * 0.16, s * 0.95, -2.72, -2.42, 0.21, 0.27, "GV_Paint")
        m.cbox(s * 0.93, s * 1.01, -3.04, -2.3, 0.07, 0.38, body, bottom=True)
        m.bx(s * 0.02, s * 0.09, -2.74, -2.55, 0.15, 0.34, "GV_Dark", skip="BT")
        m.bx(s * 0.5, s * 0.57, 2.05, 2.82, 0.4, 1.14, body)
        m.prism("z", [(s * 0.18, -1.28), (s * 0.66, -1.69), (s * 0.66, -1.81), (s * 0.18, -1.74)], 0.42, 0.48, "GV_Dark")
        m.prism("z", [(s * 0.2, 1.35), (s * 0.62, 1.68), (s * 0.62, 1.82), (s * 0.2, 1.9)], 0.36, 0.42, "GV_Dark")
        for y, r, hw in ((-1.75, 0.33, 0.16), (1.75, 0.35, 0.2)):
            m.lathe("x", (s * 0.8, y, r),
                    [(0.16, -hw), (r - 0.05, -hw), (r, -hw + 0.05), (r, hw - 0.05), (r - 0.05, hw), (0.25, hw), (0.21, hw),
                     (0.19, hw - 0.07)], 12, "GV_Tyre",
                    mats=["GV_Tyre", "GV_Tyre", "GV_Tyre", "GV_Tyre", "GV_Accent", "GV_Tyre", "GV_Steel"],
                    cap0="GV_Dark", cap1="GV_Steel", mirror=s < 0)
    m.cbox(-0.98, 0.98, -3.02, -2.52, 0.10, 0.17, "GV_Dark", cp=0.05, bottom=True)
    m.bx(-0.52, 0.52, 2.28, 2.72, 0.99, 1.06, "GV_Dark", skip="WE")
    m.bx(-0.52, 0.52, 2.5, 2.79, 1.08, 1.115, "GV_Paint", skip="WE")
    m.bx(-0.52, 0.52, 2.3, 2.58, 0.5, 0.56, "GV_Dark", skip="WE")
    m.bx(-0.05, 0.05, 2.14, 2.4, 0.4, 1.0, "GV_Dark", skip="BT")
    place(m, cx, cy, floor - 0.02)
    m.cbox(-0.3, 0.3, -1.3, -0.9, 0.0, lift + 0.26, "GV_Accent", cp=0.05)
    m.cbox(-0.42, 0.42, 1.6, 2.0, 0.0, lift + 0.15, "GV_Accent", cp=0.05)
    m.xf = None


def spare_nose(m, x, y, z, yaw, body):
    """A spare nose with its front wing lying at z, the nose pointing -Y before yaw."""
    place(m, x, y, z, yaw)
    m.cbox(-0.95, 0.95, -0.25, 0.25, 0.0, 0.07, "GV_Dark", cp=0.05, bottom=True)
    for s in (-1, 1):
        m.cbox(s * 0.9, s * 0.98, -0.3, 0.42, -0.02, 0.28, body, bottom=True)
        m.bx(s * 0.16, s * 0.92, 0.02, 0.3, 0.1, 0.16, "GV_Paint")
    m.loft([oct_ring(-0.3, -0.1, 0.1, 0.1, 0.2, 0.03), oct_ring(0.2, -0.17, 0.17, 0.08, 0.28, 0.05),
            oct_ring(1.1, -0.3, 0.3, 0.05, 0.45, 0.08)], body, cap1_mat="GV_Dark")
    m.xf = None


def tool_chest(m, wall, y0, y1, h, rows):
    """A roller cabinet against the wall at x = wall, its drawers facing +x."""
    x0, x1 = wall - 0.05, wall + 0.78
    m.bx(wall - 0.02, x1 - 0.06, y0 + 0.06, y1 - 0.06, 0.0, 0.16, "GV_Dark", skip="BTW")
    m.cbox(x0, x1, y0, y1, 0.13, h, "GV_Team", cp=0.04, top=False)
    m.cbox(x0 + 0.02, x1 + 0.04, y0 - 0.03, y1 + 0.03, h - 0.03, h + 0.06, "GV_Dark", ct=0.025, bottom=True)
    step = (h - 0.33) / rows
    for k in range(rows):
        za = 0.21 + k * step
        m.plate("x", 1, y0 + 0.09, y1 - 0.09, za, za + step - 0.05, x1, 0.035, "GV_Team", bevel=0.015, sink=0.02)
        zc = za + step - 0.14
        m.plate("x", 1, y0 + 0.3, y1 - 0.3, zc - 0.035, zc + 0.035, x1 + 0.035, 0.03, "GV_Paint", bevel=0.012, sink=0.01)


def pit_garage():
    """One pit bay, the same on every race track and in the lobby: front at the origin facing -Y, 12 m wide, 20 m deep;
    bays stand side by side. A room for one car that sees its neighbours: a low wall and glass on the bay line, not a
    solid wall. No car is modelled in it: on a race track the box stays empty, in the lobby a player's car stands in it.
    The panel over the door and the band over the balcony are left bare: the team's or the player's name is written on
    them in the game (PitSigns)."""
    m = Kit("GV_PitGarage")
    rnd = random.Random(3)
    hx = PIT_HX
    k = 1.0                           # what is spread across the bay is spread over its width
    d = PIT_D
    wall_in = -hx + PIT_WALL          # the garage's side of its own wall
    inner = hx - PIT_WALL             # and of the next bay's, on +x
    floor = PIT_FLOOR
    paint = floor + PIT_PAINT
    crowd = ("GV_CrowdA", "GV_CrowdB", "GV_CrowdC", "GV_CrowdD", "GV_CrowdE")

    def across(n, margin):
        """n points spread evenly between -hx + margin and hx - margin"""
        if n <= 1:
            return [0.0]
        a = -hx + margin
        return [a + i * (2 * (hx - margin)) / (n - 1) for i in range(n)]

    lamps = (-3.6, 0.0, 3.6)
    panes = max(1, round(2 * hx / 3.0))       # suite windows across the bay; mullions on their lines
    mullions = [-hx + i * 2 * hx / panes for i in range(panes)]

    # shell: floor with a lip down to the lane, back wall, the slab over the garage. What runs the whole width ends on
    # the bay lines and meets the next bay's there; none of those ends overlap one another.
    m.prism("x", [(-0.42, -0.3), (-0.42, 0.0), (-0.22, floor), (d - 0.4, floor), (d - 0.4, -0.3)], -hx, hx, "GV_Floor",
            skip=(3, 4))
    m.bx(-hx, hx, d - 0.4, d, -0.3, ROOF_SOFFIT, "GV_Structure", skip="BT")
    m.bx(-hx, hx, 0.8, d - 0.4, 5.7, 6.8, "GV_Dark", skip="TSN")
    for s in (-1, 1):                 # the upper floors' ends
        m.poly([(s * hx, 1.0, 6.8), (s * hx, d - 0.4, 6.8), (s * hx, d - 0.4, 10.3), (s * hx, 1.0, 10.3)], "GV_Structure",
               (0.0, 10.0, 8.0))
        m.poly([(s * hx, 5.5, TERRACE_Z), (s * hx, d - 0.4, TERRACE_Z), (s * hx, d - 0.4, ROOF_SOFFIT),
                (s * hx, 5.5, ROOF_SOFFIT)], "GV_Structure", (0.0, 10.0, 13.0))

    # the bay line: posts, a dark dado with a sill, glass to a head beam; the back past the team's wall stays solid
    x0, x1 = -hx - PIT_WALL, wall_in
    for y0, y1 in ((0.6, 1.15), (8.25, 8.55)):
        m.cbox(x0, x1, y0, y1, 0.0, 5.75, "GV_Structure", cp=0.04, top=False)
    m.bx(x0, x1, 16.2, d - 0.3, 0.0, 5.75, "GV_Structure", skip="BTN")
    m.bx(x0 + 0.04, x1 - 0.04, 1.15, 16.2, 0.0, 0.9, "GV_Dark", skip="BSN")
    m.bx(x0 + 0.02, x1 - 0.02, 1.15, 16.2, 0.9, 1.0, "GV_Structure", skip="BSN")
    m.bx(-hx - 0.015, -hx + 0.015, 1.15, 16.2, 1.0, 4.95, "GV_GlassClear", skip="BTSN")
    m.bx(x0, x1, 1.15, 16.2, 4.95, 5.75, "GV_Structure", skip="TSN")
    for s in (-1, 1):                 # the glass's frame in the sill and the head
        m.bx(-hx + s * 0.03 - 0.02, -hx + s * 0.03 + 0.02, 1.15, 16.2, 0.98, 1.06, "GV_Dark", skip="BSN")
        m.bx(-hx + s * 0.03 - 0.02, -hx + s * 0.03 + 0.02, 1.15, 16.2, 4.89, 4.97, "GV_Dark", skip="TSN")

    # front: a pier on the bay line with a lit bar, the roller door half up in its housing, the name panel over it
    m.cbox(-hx - 0.35, -hx + 0.35, -0.5, 0.7, -0.3, 5.75, "GV_Structure", cp=0.1, top=False)
    m.cbox(-hx - 0.42, -hx + 0.42, -0.57, 0.77, -0.3, 0.6, "GV_Dark", cp=0.1, ct=0.06)
    m.plate("y", -1, -hx - 0.11, -hx + 0.11, 1.3, 4.7, -0.5, 0.07, "GV_SignGlow", bevel=0.03, sink=0.02)
    m.prism("x", [(-0.75, 5.67), (-0.63, 5.55), (0.8, 5.55), (0.8, 6.8), (-0.75, 6.8)], -hx, hx, "GV_Sign",
            mats={0: "GV_SignGlow"}, skip=(3,))
    m.prism("x", [(-0.32, 5.12), (-0.2, 5.0), (0.62, 5.0), (0.62, 5.62), (-0.32, 5.62)], -hx + 0.3, hx - 0.3, "GV_Steel",
            skip=(3,))
    slat = [(0.22, 4.37), (0.14, 4.37)]
    for j in range(3):
        z = 4.37 + j * 0.23
        slat += [(0.06, z + 0.06), (0.06, z + 0.17), (0.14, z + 0.23)]
    slat.append((0.22, 5.06))
    m.prism("x", slat, -hx + 0.4, hx - 0.4, "GV_Structure", skip=(0, 10), cap0=False, cap1=False)
    m.bx(-hx + 0.4, hx - 0.4, 0.03, 0.25, 4.2, 4.4, "GV_Accent", skip="WE")
    for s in (-1, 1):
        m.bx(s * (hx - 0.55), s * (hx - 0.32), -0.02, 0.32, 0.0, 5.05, "GV_Steel", skip="BT")
        m.plate("y", -1, s * (hx - 1.2), s * (hx - 0.5), 5.92, 6.5, -0.75, 0.05, "GV_Accent", bevel=0.02)
    m.plate("y", -1, -(hx - 1.32), hx - 1.32, 5.8, 6.62, -0.75, 0.09, "GV_Team", bevel=0.04)
    m.plate("y", -1, -(hx - 1.5), hx - 1.5, 5.9, 6.52, -0.84, 0.012, "GV_Sign", bevel=0.006, sink=0.01)

    # first floor: the canopy over the working lane is the hospitality suite's balcony, a glass rail at its edge
    m.prism("x", [(0.9, 6.8), (-1.2, 6.8), (BALCONY_Y, 6.98), (BALCONY_Y, BALCONY_Z), (0.9, BALCONY_Z)], -hx, hx,
            "GV_Structure", skip=(4,))
    for x in lamps:
        m.plate("z", -1, x - 0.9, x + 0.9, -1.16, -0.84, 6.8, 0.04, "GV_Lamp", bevel=0.02)
    m.bx(-hx, hx, BALCONY_Y + 0.07, BALCONY_Y + 0.11, BALCONY_Z, 8.1, "GV_GlassClear", skip="BTWE")
    m.bx(-hx, hx, BALCONY_Y - 0.06, BALCONY_Y + 0.24, 8.1, 8.28, "GV_Structure")
    for x in (-hx, -2.0, 2.0):
        m.bx(x - 0.15, x + 0.15, BALCONY_Y - 0.09, BALCONY_Y + 0.27, BALCONY_Z - 0.05, 8.15, "GV_Structure")
    # the suite behind its glass: rooms the window shader draws (GV_Suite), mullions on the window lines
    m.wall(-hx, hx, 0.9, 1.0, BALCONY_Z, 9.5, "GV_Suite", bay=2 * hx / panes, storey=9.5 - BALCONY_Z)
    m.bx(-hx, hx, 0.88, 1.0, 9.5, 10.3, "GV_Warm", skip="TN")
    for x in mullions:
        m.bx(x - 0.14, x + 0.14, 0.78, 1.0, BALCONY_Z - 0.05, 10.33, "GV_Structure", skip="BTN")
    m.lathe("z", (2.9 * k, -0.7, BALCONY_Z - 0.01), [(0.26, 0.0), (0.26, 0.06), (0.07, 0.1), (0.07, 1.0), (0.36, 1.02),
            (0.36, 1.1)], 8, "GV_Dark", mats=["GV_Dark", "GV_Dark", "GV_Dark", "GV_Paint", "GV_Paint"], cap1="GV_Paint")
    guests = ((-4.3, -1.95, 0, "down"), (-3.5, -1.9, 15, "up"), (0.9, -1.95, -10, "down"), (2.2, -0.65, 90, "down"),
         (3.6, -0.75, -90, "down"), (4.9, -1.9, 0, "down"))
    for x, y, yaw, arms in guests:
        figure(m, x, y, BALCONY_Z, yaw, crowd[rnd.randrange(len(crowd))], arms=arms, hair="GV_Dark")

    # second floor: its slab's front is the terrace's parapet, the team's colour right across the bay over a lit line
    m.prism("x", [(BAND_Y, 10.3), (BAND_Y, 11.9), (BAND_Y + 0.3, 11.9), (BAND_Y + 0.3, TERRACE_Z), (d - 0.4, TERRACE_Z),
                  (d - 0.4, 10.3)], -hx, hx, "GV_Structure", skip=(1, 4))
    m.bx(-hx, hx, BAND_Y - 0.05, BAND_Y + 0.35, 11.9, 12.02, "GV_Dark")
    m.bx(-hx, hx, BAND_Y - 0.04, BAND_Y + 0.1, 10.34, 10.46, "GV_SignGlow", skip="WEN")
    m.plate("y", -1, -hx + 0.1, hx - 0.1, 10.55, 11.75, BAND_Y, 0.1, "GV_Team", bevel=0.04)
    for x in lamps:
        m.plate("z", -1, x - 0.9, x + 0.9, -0.75, 0.35, 10.3, 0.04, "GV_Warm", bevel=0.02)

    # terrace: fans at the parapet, four rows of seats, the lounge behind glass
    rise = 0.38
    tiers = [(0.9, TERRACE_Z)]
    for r in range(4):
        tiers += [(0.9 + r, TERRACE_Z + (r + 1) * rise), (0.9 + r + (1.5 if r == 3 else 1.0), TERRACE_Z + (r + 1) * rise)]
    tiers.append((5.4, TERRACE_Z))
    m.prism("x", tiers, -hx, hx, "GV_Structure", skip=(8, 9))
    for r in range(4):
        a, top = 0.9 + r + 0.32, TERRACE_Z + (r + 1) * rise
        bench = [(a, top), (a, top + 0.42), (a + 0.34, top + 0.42), (a + 0.36, top + 0.82), (a + 0.46, top + 0.82),
                 (a + 0.44, top)]
        for bx0, bx1 in ((-hx + 0.4, -0.5), (0.5, hx - 0.4)):
            m.prism("x", bench, bx0, bx1, "GV_Seat", skip=(5,))
            x = bx0 + 0.4
            while x < bx1 - 0.3:
                if rnd.random() < 0.6:
                    figure(m, x, a + 0.2, top + 0.42, 0, crowd[rnd.randrange(len(crowd))], pose="sit",
                           arms="up" if rnd.random() < 0.15 else "none")
                x += 0.62
    fans = max(2, round(6 * k))
    for x in across(fans, 1.1):
        figure(m, x + rnd.uniform(-0.3, 0.3), -0.45, TERRACE_Z, rnd.uniform(-20, 20),
               crowd[rnd.randrange(len(crowd))], arms="up" if rnd.random() < 0.4 else "down")
    m.wall(-hx, hx, 5.4, 5.5, TERRACE_Z, 14.6, "GV_Suite", bay=2 * hx / panes, storey=14.6 - TERRACE_Z)
    m.bx(-hx, hx, 5.38, 5.5, 14.6, ROOF_SOFFIT, "GV_Warm", skip="TN")
    for x in mullions:
        m.bx(x - 0.14, x + 0.14, 5.28, 5.5, 12.2, ROOF_SOFFIT + 0.03, "GV_Structure", skip="BTN")

    # roof: a wedge out over the lane on a fin on the bay line, its leading edge lit; plant and a skylight on top
    m.prism("x", ROOF, -hx, hx, "GV_Structure", mats={0: "GV_SignGlow"})
    m.prism("x", [(-0.8, 10.6), (0.1, 10.6), (0.9, 15.5), (-3.0, 15.78), (-3.0, 15.5), (-0.8, 12.6)], -hx - 0.2, -hx + 0.2,
            "GV_Structure", skip=(0, 2))
    for x in (-hx / 2, hx / 2):
        m.plate("z", -1, x - 1.2 * k, x + 1.2 * k, 0.6, 1.4, ROOF_SOFFIT, 0.05, "GV_Lamp", bevel=0.02)
    m.cbox(-4.6 * k, -1.8 * k, 9.0, 12.4, 15.98, 17.0, "GV_Steel", cp=0.12, ct=0.1)
    m.plate("z", 1, -4.2 * k, -2.2 * k, 9.4, 12.0, 17.0, 0.04, "GV_Dark", bevel=0.02, sink=0.02)
    m.cbox(1.6 * k, 4.4 * k, 13.0, 16.8, 15.98, 16.8, "GV_Steel", cp=0.12, ct=0.1)
    m.plate("z", 1, 2.0 * k, 4.0 * k, 13.4, 16.4, 16.8, 0.04, "GV_Dark", bevel=0.02, sink=0.02)
    m.cbox(-2.75 * k, 2.75 * k, 1.85, 6.15, 15.93, 16.12, "GV_Structure")
    m.cbox(-2.6 * k, 2.6 * k, 2.0, 6.0, 15.95, 16.42, "GV_Glass", ct=0.18)

    # the paddock side: base course, loading door, a door, the suites' glass, the team's band again
    m.bx(-hx + 0.02, hx - 0.02, d - 0.05, d + 0.07, -0.3, 0.9, "GV_Dark", skip="BS")
    m.plate("y", 1, -2.95 * k, 2.95 * k, 0.0, 4.65, d, 0.05, "GV_Structure", bevel=0.02)
    m.plate("y", 1, -2.6 * k, 2.6 * k, 0.02, 4.3, d, 0.1, "GV_Steel", bevel=0.03)
    m.plate("y", 1, 3.7, 4.8, 0.02, 2.35, d, 0.1, "GV_Dark", bevel=0.03)
    m.wall(-hx + 0.8, hx - 0.8, d, d + 0.06, 7.4, 9.5, "GV_Suite", bay=2 * hx / panes, storey=2.1)
    m.plate("y", 1, -hx + 0.1, hx - 0.1, 10.55, 11.75, d, 0.08, "GV_Team", bevel=0.04)
    m.wall(-hx + 0.8, hx - 0.8, d, d + 0.06, 12.5, 14.6, "GV_Suite", bay=2 * hx / panes, storey=2.1)

    # inside. Floor paint: the door's track, a keep-out line, the car's box in the team's colour
    m.flat(-hx + 0.56, hx - 0.56, 0.06, 0.28, paint, "GV_Steel")
    m.flat(-hx + 0.5, hx - 0.5, 1.2, 1.4, paint, "GV_Accent")
    bx0, bx1, by0, by1 = PIT_BOX
    bw = 0.28
    m.flat(bx0, bx1, by0, by0 + bw, paint, "GV_Team")
    m.flat(bx0, bx1, by1 - bw, by1, paint, "GV_Team")
    m.flat(bx0, bx0 + bw, by0 + bw, by1 - bw, paint, "GV_Team")
    m.flat(bx1 - bw, bx1, by0 + bw, by1 - bw, paint, "GV_Team")
    # the team's wall across the back: a lit stripe, the big screens (race order, TV, the circuit), the engineers' desk
    m.bx(-hx + 0.2, hx - 0.1, 16.4, 16.7, 0.0, 5.75, "GV_Team", skip="BTNWE")
    m.plate("y", -1, -hx + 0.4, hx - 0.6, 4.65, 5.1, 16.4, 0.05, "GV_Paint", bevel=0.02)
    shows = (SCREEN_TIMING, SCREEN_TV, SCREEN_MAP)
    sw = 1.84
    span = len(shows) * sw + (len(shows) - 1) * 0.1
    m.plate("y", -1, -span / 2 - 0.14, span / 2 + 0.14, 2.0, 4.3, 16.4, 0.1, "GV_Dark", bevel=0.04)
    for j, what in enumerate(shows):
        sx0 = -span / 2 + j * (sw + 0.1)
        m.screen("y", -1, sx0, sx0 + sw, 2.16, 4.14, 16.3, 0.03, what, bevel=0.015, sink=0.02)
    m.plate("y", -1, 4.0, 5.2, floor + 0.01, 2.35, 16.4, 0.05, "GV_Dark", bevel=0.02)
    m.plate("y", -1, 4.12, 4.22, 1.0, 1.3, 16.35, 0.04, "GV_Paint", bevel=0.012, sink=0.01)
    dx = min(3.1, inner - 0.6)
    m.cbox(-dx, dx, 15.35, 16.45, 0.0, 0.95, "GV_Dark", cp=0.05, top=False)
    m.cbox(-dx - 0.1, dx + 0.1, 15.25, 16.43, 0.92, 1.02, "GV_Paint", ct=0.025, bottom=True)
    m.plate("y", -1, -dx + 0.2, dx - 0.2, 0.18, 0.8, 15.35, 0.04, "GV_Team", bevel=0.02)
    desk = ((-2.0, SCREEN_TELEMETRY), (0.0, SCREEN_MAP), (2.0, SCREEN_TELEMETRY))
    for x, what in desk:
        monitor(m, x, 15.95, 1.02, 1.2, 0.6, shows=what)
    stool(m, 1.2, 14.7, floor)
    figure(m, 1.2, 14.7, floor + 0.78, 180, "GV_Team", pose="sit", arms="down", cap="GV_Paint", hair="GV_Dark")
    figure(m, -0.9, 14.75, floor, 170, "GV_Team", arms="down", cap="GV_Paint", hair="GV_Dark")

    # ceiling: a long light down each side, and a lighting rig hung over the car
    for s in (-1, 1):
        m.plate("z", -1, s * (inner - 0.75), s * (inner - 0.3), 2.6, 15.6, 5.7, 0.06, "GV_Lamp", bevel=0.03)
    rx, ry0, ry1 = 2.7, 4.9, 11.1
    m.frame(-rx, rx, ry0, ry1, 0.3, 4.5, 4.78, "GV_Steel")
    for x in (-rx + 0.15, rx - 0.15):
        for y in (ry0 + 0.15, ry1 - 0.15):
            m.bx(x - 0.08, x + 0.08, y - 0.08, y + 0.08, 4.7, 5.75, "GV_Steel", skip="BT")
    for y in (ry0 + 0.04, ry1 - 0.26):
        m.plate("z", -1, -rx + 0.8, rx - 0.8, y, y + 0.22, 4.5, 0.04, "GV_Lamp", bevel=0.02, sink=0.02)
    for s in (-1, 1):
        m.plate("z", -1, s * (rx - 0.26), s * (rx - 0.04), ry0 + 0.9, ry1 - 0.9, 4.5, 0.04, "GV_Lamp", bevel=0.02, sink=0.02)

    # the -x side, along the glass: roller cabinets, a bench with the day's bits on it, a TV hung over them that the
    # crew watch from the car
    tool_chest(m, wall_in, 3.0, 4.9, 1.0, 3)
    tool_chest(m, wall_in, 6.7, 8.6, 1.0, 3)
    monitor(m, wall_in + 0.36, 7.65, 1.06, 0.9, 0.55, yaw=90, shows=SCREEN_TELEMETRY)
    b0, b1 = 8.95, 11.6
    m.cbox(wall_in - 0.03, wall_in + 0.86, b0, b1, 0.9, 1.0, "GV_Dark", ct=0.025, bottom=True)
    for y in (b0 + 0.05, b1 - 0.17):
        m.bx(wall_in + 0.02, wall_in + 0.8, y, y + 0.12, 0.0, 0.92, "GV_Steel", skip="BTW")
    m.bx(wall_in + 0.02, wall_in + 0.78, b0 + 0.11, b1 - 0.11, 0.32, 0.4, "GV_Steel", skip="WSN")
    m.cbox(wall_in + 0.1, wall_in + 0.7, b0 + 0.35, b0 + 1.05, 0.38, 0.8, "GV_Accent", cp=0.03, ct=0.03)
    m.cbox(wall_in + 0.1, wall_in + 0.7, b0 + 1.25, b0 + 2.25, 0.38, 0.72, "GV_Team", cp=0.03, ct=0.03)
    m.cbox(wall_in + 0.15, wall_in + 0.65, b0 + 0.25, b0 + 0.95, 0.98, 1.3, "GV_Paint", cp=0.03, ct=0.03)
    monitor(m, wall_in + 0.42, b0 + 1.75, 1.0, 0.7, 0.42, yaw=80, shows=SCREEN_TIMING)
    hung_screen(m, wall_in + 0.55, 9.2, 1.9, 1.05, 75, SCREEN_TV, bottom=3.05)

    # the +x side: slicks, more under blankets on a trolley, the air bottles, a data rack with its screen
    ox = inner - 0.55                 # the middle of what stands along that side
    for x, y, count in ((ox, 3.3, 4), (ox, 4.12, 4), (ox - 0.8, 3.7, 3)):
        tyre_stack(m, x, y, floor - 0.01, count)
    m.cbox(ox - 0.5, ox + 0.5, 5.6, 7.45, 0.0, 0.2, "GV_Steel", cp=0.06, ct=0.03)
    tyre_stack(m, ox, 6.1, 0.19, 4, blanket="GV_Team")
    tyre_stack(m, ox, 6.95, 0.19, 3, blanket="GV_Team")
    m.cbox(ox - 0.4, ox + 0.4, 8.5, 9.1, 0.0, 0.2, "GV_Dark", cp=0.05, ct=0.04)
    for x in (ox - 0.18, ox + 0.18):
        m.lathe("z", (x, 8.8, 0.18), [(0.15, 0.0), (0.15, 1.1), (0.07, 1.28), (0.07, 1.4)], 8, "GV_Steel",
                mats=["GV_Steel", "GV_Accent", "GV_Dark"], cap1="GV_Dark")
    m.cbox(ox - 0.45, ox + 0.45, 10.2, 11.4, 0.0, 2.2, "GV_Dark", cp=0.05, ct=0.05)
    m.screen("x", -1, 10.35, 11.25, 1.25, 1.95, ox - 0.45, 0.03, SCREEN_TELEMETRY, bevel=0.012)
    m.plate("x", -1, 10.35, 11.25, 0.3, 1.05, ox - 0.45, 0.04, "GV_Team", bevel=0.02)
    m.plate("y", -1, ox - 0.35, ox + 0.25, 0.3, 1.95, 10.2, 0.04, "GV_Team", bevel=0.02)
    for y in (13.4, 14.6):          # spare noses on a rack
        m.cbox(inner - 0.4, inner - 0.14, y, y + 0.26, 0.0, 2.0, "GV_Steel", cp=0.04)
        for z in (0.8, 1.5):
            m.bx(inner - 1.2, inner - 0.3, y + 0.06, y + 0.2, z, z + 0.09, "GV_Steel", skip="E")
    for z in (0.9, 1.6):
        spare_nose(m, inner - 1.2, 14.13, z, -90, "GV_Team")
    return m


def pit_end():
    """Closes the row: its wall stands on the last bay line at x 0 with the row on its -x side (mirrored for the other
    end); the stair tower, race control and a store stand outside it. The wall's outline is the bay's section, a little
    larger, so it takes in whatever of the last bay reaches the line."""
    m = Kit("GV_PitEnd")
    d = PIT_D
    fin = [(-1.0, -0.3), (-1.0, 6.0), (-2.85, 6.62), (-2.85, 8.45), (-1.5, 8.9), (-1.5, 14.5), (ROOF_Y - 0.22, 15.5),
           (ROOF_Y - 0.22, 16.12), (d + 0.5, 16.34), (d + 0.5, -0.3)]
    m.prism("x", fin, -0.26, 0.5, "GV_Structure", skip=(9,))
    # at the door it is as thick as a pier, round the last bay's own pier or the door's guide rail
    m.cbox(-0.5, -0.2, -1.08, 0.95, -0.3, 5.62, "GV_Structure", cp=0.08)
    m.cbox(-0.57, 0.57, -1.15, 1.02, -0.3, 0.64, "GV_Dark", cp=0.1, ct=0.06)
    m.plate("y", -1, 0.01, 0.23, 1.3, 4.7, -1.0, 0.07, "GV_SignGlow", bevel=0.03, sink=0.02)
    m.plate("y", -1, -0.14, 0.38, 6.95, 8.2, -2.85, 0.05, "GV_Accent", bevel=0.02)
    m.plate("y", -1, 0.0, 0.24, 9.4, 14.0, -1.5, 0.07, "GV_SignGlow", bevel=0.03, sink=0.02)
    m.plate("y", -1, -0.2, 0.44, 15.7, 15.96, ROOF_Y - 0.22, 0.04, "GV_SignGlow", bevel=0.015)
    m.plate("x", -1, 0.98, 16.36, PIT_FLOOR + 0.03, 1.3, -0.26, 0.06, "GV_Dark", bevel=0.02)
    # stair tower, over the roof
    m.cbox(0.4, 4.3, 4.0, 13.0, -0.3, 17.5, "GV_Structure", ct=0.25)
    m.bx(0.45, 4.36, 3.94, 13.06, -0.3, 0.9, "GV_Dark", skip="BW")
    m.wall(1.45, 3.25, 3.92, 4.0, 1.0, 16.6, "GV_Suite", bay=1.8, storey=3.9)
    for z in (5.6, 9.8, 13.6):
        m.plate("y", -1, 1.35, 3.35, z, z + 0.4, 4.0, 0.13, "GV_Structure", bevel=0.03)
    m.wall(4.3, 4.38, 5.0, 12.0, 6.6, 15.9, "GV_Suite", bay=2.33, storey=3.1)
    for z in (9.4, 12.5):
        m.plate("x", 1, 4.9, 12.1, z, z + 0.4, 4.3, 0.13, "GV_Structure", bevel=0.03)
    m.plate("x", 1, 5.2, 11.8, 15.05, 15.7, 4.38, 0.03, "GV_Warm", bevel=0.012, sink=0.02)
    m.plate("x", 1, 12.3, 12.7, 1.0, 16.6, 4.3, 0.05, "GV_Accent", bevel=0.02)
    m.plate("x", 1, 7.8, 9.2, 0.0, 2.4, 4.3, 0.1, "GV_Dark", bevel=0.03)
    m.bx(4.2, 5.1, 7.5, 9.5, 2.6, 2.82, "GV_Dark", skip="W")
    # race control in front of it, a store behind
    m.bx(0.4, 4.05, 0.9, 4.1, -0.3, 6.9, "GV_Structure", skip="BWNT")
    m.bx(0.35, 4.13, 0.82, 4.05, 6.85, 7.1, "GV_Dark", skip="WN")
    m.bx(0.45, 4.11, 0.84, 4.02, -0.3, 0.88, "GV_Dark", skip="BWN")
    m.wall(0.95, 3.6, 0.83, 0.9, 2.2, 4.9, "GV_Suite", bay=2.65, storey=2.7)
    m.wall(4.05, 4.12, 1.4, 3.6, 2.2, 4.9, "GV_Suite", bay=2.2, storey=2.7)
    m.bx(0.4, 3.5, 12.9, d - 0.2, -0.3, 5.2, "GV_Structure", skip="BWST")
    m.bx(0.35, 3.58, 12.95, d - 0.12, 5.15, 5.4, "GV_Dark", skip="WS")
    m.bx(0.45, 3.56, 12.95, d - 0.14, -0.3, 0.88, "GV_Dark", skip="BWS")
    m.plate("x", 1, 14.2, 18.2, 0.0, 3.8, 3.5, 0.09, "GV_Steel", bevel=0.03)
    return m


def pit_box():
    """Paint on the working lane in front of a bay, a car standing in it along x: a white outline with cut corners, the
    team's stripes down both sides and its stop bars across the ends, white wheel and jack marks."""
    m = Kit("GV_PitBox")
    z = PIT_PAINT
    x1, y0, y1, c, w = 4.1, -2.6, 2.1, 0.55, 0.22

    def outline(inset):
        a, b0, b1, k = x1 - inset, y0 + inset, y1 - inset, c - 0.5858 * inset
        return [(-a + k, b0), (a - k, b0), (a, b0 + k), (a, b1 - k), (a - k, b1), (-a + k, b1), (-a, b1 - k), (-a, b0 + k)]

    outer, inner = outline(0.0), outline(w)
    for i in range(8):
        j = (i + 1) % 8
        m.poly([(*outer[i], z), (*outer[j], z), (*inner[j], z), (*inner[i], z)], "GV_Paint", (0.0, 0.0, -1.0))
    mid = (y0 + y1) / 2
    m.flat(-2.7, 2.7, y0 + 0.36, y0 + 0.6, z, "GV_Team")
    m.flat(-2.7, 2.7, y1 - 0.6, y1 - 0.36, z, "GV_Team")
    for s in (-1, 1):
        m.flat(s * 3.05, s * 3.5, mid - 1.5, mid + 1.5, z, "GV_Team")
        m.flat(s * 2.45, s * 2.61, mid - 0.45, mid + 0.45, z, "GV_Paint")
        for t in (-1, 1):
            m.flat(s * 1.0, s * 1.9, mid + t * 1.14, mid + t * 1.3, z, "GV_Paint")
    return m


def pit_gantry():
    """Over the pit lane where the bays begin and end, facing -Y (the cars coming). The lane is 16.5 m from the pit wall
    to the garages' fronts and the gantry stands on its middle: one post on the wall's line, the other behind the lane's
    outer wall, neither where a car drives. The lit board and the lights hang between."""
    m = Kit("GV_PitGantry")
    post, top = 10.25, 7.9
    for s in (-1, 1):
        x = s * post
        m.cbox(x - 0.25, x + 0.25, -0.3, 0.3, -0.3, top - 0.1, "GV_Steel", cp=0.07, top=False)
        m.cbox(x - 0.31, x + 0.31, -0.42, 0.42, -0.3, 0.5, "GV_Concrete", cp=0.08, ct=0.08)
        m.cbox(x - 0.28, x + 0.28, -0.33, 0.33, 0.45, 1.5, "GV_Accent", cp=0.07, ct=0.03, top=False)
        m.prism("y", [(s * (post - 0.2), 5.1), (s * (post - 0.2), 6.58), (s * (post - 1.7), 6.58)], -0.2, 0.2, "GV_Steel",
                skip=(0, 1))
    m.prism("x", [(-0.45, 6.62), (-0.33, 6.5), (0.33, 6.5), (0.45, 6.62), (0.45, top - 0.12), (0.33, top), (-0.33, top),
                  (-0.45, top - 0.12)], -post - 0.38, post + 0.38, "GV_Sign")
    for k in range(6):
        a = -9.45 + k * 3.2
        m.plate("y", -1, a, a + 2.9, 6.78, 7.62, -0.45, 0.06, "GV_Accent" if k in (0, 5) else "GV_SignGlow", bevel=0.03)
    m.plate("y", 1, -9.45, 9.45, 6.82, 7.58, 0.45, 0.05, "GV_Steel", bevel=0.03)
    for x in (-6.0, 6.0):
        m.plate("z", -1, x - 1.0, x + 1.0, -0.2, 0.2, 6.5, 0.04, "GV_Lamp", bevel=0.02)
    # the lights: two amber, one green, each under a hood
    m.cbox(-1.95, 1.95, -0.62, 0.12, 5.3, 6.56, "GV_Housing", cp=0.08, cb=0.08, bottom=True)
    for x, mat in ((-1.25, "GV_Red"), (0.0, "GV_Red"), (1.25, "GV_Green")):
        m.lathe("y", (x, -0.62, 5.93), [(0.36, -0.03), (0.36, 0.04), (0.3, 0.08)], 8, mat, cap1=mat, mirror=True)
        m.bx(x - 0.44, x + 0.44, -1.0, -0.6, 6.33, 6.43, "GV_Housing", skip="N")
    return m


def pit_wall_stand():
    """The engineers' stand in the apron by the pit wall. The generator turns it half round from the bays, so +Y is the
    wall and the track, -Y the pit lane: the crew sit with their backs to the lane, their screens before them under a roof
    held from behind."""
    m = Kit("GV_PitWallStand")
    top = 0.3
    m.cbox(-2.2, 2.2, -1.35, 1.5, -0.3, top, "GV_Concrete", cp=0.12, ct=0.06)
    m.flat(-1.9, 1.9, -1.2, -0.98, top + PIT_PAINT, "GV_Accent")
    m.cbox(-2.0, 2.0, 0.55, 1.25, top - 0.02, 1.12, "GV_Dark", cp=0.05, top=False)
    m.cbox(-2.06, 2.06, 0.28, 1.3, 1.08, 1.18, "GV_Paint", ct=0.025, bottom=True)
    m.cbox(-2.08, 2.08, 1.22, 1.36, top - 0.02, 2.15, "GV_Team", ct=0.04)
    m.plate("y", 1, -1.7, 1.7, 1.45, 1.75, 1.36, 0.03, "GV_Paint", bevel=0.012, sink=0.02)
    for x in (-1.5, -0.5, 0.5, 1.5):
        monitor(m, x, 0.98, 1.18, 0.86, 0.6)
    roof = [(1.55, 2.88), (1.55, 3.14), (-1.55, 3.34), (-1.55, 3.2)]
    m.prism("x", roof, -2.35, 2.35, "GV_Team", mats={2: "GV_Paint"})
    m.bx(-1.6, 1.6, -0.6, -0.3, 3.03, 3.12, "GV_Lamp", skip="T")
    for s in (-1, 1):
        m.cbox(s * 1.8, s * 2.12, 1.02, 1.42, top - 0.02, 3.0, "GV_Steel", cp=0.05, top=False)
        m.prism("x", [(1.06, 2.2), (1.06, 2.97), (-0.2, 3.09), (-0.2, 2.98)], s * 1.88, s * 2.04, "GV_Steel", skip=(0, 1))
    for x in (-1.3, 0.0, 1.3):
        stool(m, x, -0.3, top)
        figure(m, x, -0.3, top + 0.78, 180, "GV_Team", pose="sit", arms="forward", cap="GV_Paint", hair="GV_Dark")
    return m


# vegetation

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


# skyline and marina

def rail(m, x0, x1, y0, y1, z, mat="GV_Steel", h=1.0, t=0.12):
    """A parapet round a roof."""
    m.box(x0, x1, y0, y0 + t, z, z + h, mat)
    m.box(x0, x1, y1 - t, y1, z, z + h, mat)
    m.box(x0, x0 + t, y0 + t, y1 - t, z, z + h, mat)
    m.box(x1 - t, x1, y0 + t, y1 - t, z, z + h, mat)


def tower(name, seed, w, d, h, setbacks):
    m = Model(name)
    z = 0.0
    for s in range(setbacks):
        top = h * (s + 1) / setbacks
        shrink = 1.0 - 0.14 * s
        hw, hd = w / 2 * shrink, d / 2 * shrink
        m.wall(-hw, hw, -hd, hd, z, top, "GV_Facade", 3.0, 3.6)
        # corner piers and a crown at each step
        for sx in (-1, 1):
            for sy in (-1, 1):
                m.boxc(sx * hw, sy * hd, (z + top) / 2 + 0.4, 1.1, 1.1, top - z + 0.8, "GV_Steel")
        m.box(-hw - 0.35, hw + 0.35, -hd - 0.35, hd + 0.35, top - 0.9, top, "GV_Steel")
        rail(m, -hw, hw, -hd, hd, top, "GV_Steel", 1.1, 0.3)
        z = top
    m.box(-4.0, 4.0, -3.0, 3.0, z, z + 3.2, "GV_Housing")
    m.box(2.0, 5.5, -5.0, -2.0, z, z + 1.8, "GV_Steel")
    m.cyl(0, 0, z + 3.2, z + h * 0.12, 0.5, 0.15, 6, "GV_Steel")
    m.blob((0, 0, z + h * 0.12 + 0.2), 0.5, "GV_Lamp")
    return m


def plinth(m, hx, hy, margin=5.0):
    """A paved plot round a building, deep enough to sit on uneven ground."""
    m.box(-hx - margin, hx + margin, -hy - margin, hy + margin, -2.0, 0.12, "GV_Paving")
    m.box(-hx - margin, hx + margin, -hy - margin - 0.25, -hy - margin, 0.0, 0.25, "GV_Concrete")


def block_apartment():
    m = Model("GV_Block0")
    rnd = random.Random(31)
    hx, hy, top = 11.0, 8.0, 29.1
    plinth(m, hx, hy)
    m.wall(-hx, hx, -hy, hy, 3.5, top, "GV_Render", 2.75, 3.2)
    m.wall(-hx - 0.3, hx + 0.3, -hy - 0.3, hy + 0.3, 0.0, 3.5, "GV_Shopfront", 3.7, 3.5)
    z = 3.5
    while z < top - 2:  # balconies front and back, in pairs: not every flat has one
        for y0, y1 in ((-hy - 1.3, -hy), (hy, hy + 1.3)):
            for k in range(4):
                if rnd.random() < 0.2:
                    continue
                x0 = -hx + 0.5 + k * 5.5
                m.box(x0, x0 + 4.5, y0, y1, z, z + 0.18, "GV_Structure")
                m.box(x0, x0 + 4.5, y0 if y0 < 0 else y1 - 0.08, y0 + 0.08 if y0 < 0 else y1, z + 0.18, z + 1.05, "GV_Structure" if k % 2 else "GV_Steel")
        z += 3.2
    m.box(-hx - 0.4, hx + 0.4, -hy - 0.4, hy + 0.4, top, top + 0.35, "GV_Structure")
    rail(m, -hx, hx, -hy, hy, top + 0.35, "GV_Structure", 0.8, 0.25)
    m.box(-4, 4, -3, 3, top, top + 2.8, "GV_Render")
    m.cyl(6, 4, top, top + 3.2, 1.2, 1.2, 8, "GV_Steel")
    for k in range(3):  # air plant
        m.box(-9.5 + k * 2.2, -8.1 + k * 2.2, 3.5, 5.0, top + 0.35, top + 1.5, "GV_Steel")
    return m


def block_office():
    m = Model("GV_Block1")
    hx, hy, top = 13.0, 13.0, 54.4
    plinth(m, hx, hy, 6.0)
    m.wall(-hx + 0.5, hx - 0.5, -hy + 0.5, hy - 0.5, 0.0, 4.0, "GV_Shopfront", 4.2, 4.0)
    m.wall(-hx, hx, -hy, hy, 4.0, top, "GV_FacadeGlass", 3.25, 3.6)
    for k in range(9):  # vertical fins
        x = -hx + k * (2 * hx / 8)
        m.box(x - 0.12, x + 0.12, -hy - 0.45, -hy, 4.0, top + 1.0, "GV_Steel")
        m.box(x - 0.12, x + 0.12, hy, hy + 0.45, 4.0, top + 1.0, "GV_Steel")
    m.box(-hx - 0.5, hx + 0.5, -hy - 0.5, hy + 0.5, top, top + 1.4, "GV_Structure")
    m.box(-5, 5, -4, 4, top + 1.4, top + 4.2, "GV_Housing")
    m.box(-hx + 1.0, -hx + 9.0, -hy - 0.62, -hy - 0.5, top + 0.2, top + 1.2, "GV_SignGlow")
    m.box(-hx - 2.0, hx + 2.0, -hy - 3.5, -hy, 4.2, 4.6, "GV_Structure")
    return m


def shop_row():
    m = Model("GV_Shops")
    hx, hy = 18.0, 8.0
    plinth(m, hx, hy, 6.0)
    m.wall(-hx, hx, -hy, hy, 4.0, 7.4, "GV_Render", 3.0, 3.4)
    m.wall(-hx + 0.1, hx - 0.1, -hy + 0.1, hy - 0.1, 0.0, 4.0, "GV_Shopfront", 6.0, 4.0)
    for k in range(6):
        x = -hx + 0.6 + k * 6.0
        m.box(x, x + 4.8, -hy - 0.18, -hy, 4.25, 5.0, ("GV_SignGlow", "GV_Accent", "GV_Team")[k % 3])
    m.box(-hx - 0.5, hx + 0.5, -hy - 3.0, -hy, 3.9, 4.15, "GV_Structure")
    for k in range(7):
        m.box(-hx + k * 6.0 - 0.12, -hx + k * 6.0 + 0.12, -hy - 2.9, -hy - 2.65, 0.0, 3.9, "GV_Steel")
    rail(m, -hx, hx, -hy, hy, 7.4, "GV_Structure", 0.7, 0.25)
    for k in range(4):  # roof plant
        m.box(-12 + k * 7, -9 + k * 7, -2, 2, 7.4, 8.6, "GV_Steel")
    return m


def hotel():
    m = Model("GV_Hotel")
    plinth(m, 18.0, 12.0, 8.0)
    m.wall(-18, 18, -12, 12, 0.0, 8.0, "GV_Shopfront", 4.5, 4.0)
    m.box(-18.3, 18.3, -12.3, 12.3, 7.5, 8.2, "GV_Structure")
    m.box(-12, 12, -24, -12, 5.5, 6.0, "GV_Structure")
    for x in (-11.0, 11.0):
        m.box(x - 0.3, x + 0.3, -23.5, -22.9, 0.0, 5.5, "GV_Structure")
    z, hx, hy = 8.2, 14.0, 8.0
    for step in range(3):
        top = z + (29.7, 19.8, 13.2)[step]
        m.wall(-hx, hx, -hy, hy, z, top, "GV_FacadeHotel", 3.0, 3.3)
        m.box(-hx - 0.3, hx + 0.3, -hy - 0.3, hy + 0.3, top - 0.5, top, "GV_Structure")
        rail(m, -hx, hx, -hy, hy, top, "GV_Structure", 0.9, 0.25)
        z, hx, hy = top, hx - 3.0, hy - 1.5
    m.box(-5.0, 5.0, -5.15, -5.0, z - 2.8, z - 1.0, "GV_SignGlow")
    m.cyl(0, 0, z, z + 10.0, 1.6, 0.3, 8, "GV_Steel")
    m.blob((0, 0, z + 10.3), 0.7, "GV_Lamp")
    # pool on the podium
    m.box(8, 16, -10, -2, 8.2, 8.35, "GV_Pool")
    return m


# works: what a port's hinterland is made of

def factory():
    """Brick halls under a saw-tooth roof, loading doors to the road."""
    m = Model("GV_Factory")
    hx, hy, top = 20.0, 12.0, 8.0
    m.box(-hx - 4, hx + 4, -hy - 7, hy + 4, -2.0, 0.1, "GV_Concrete")
    m.wall(-hx, hx, -hy, hy, 0.0, top, "GV_FacadeBrick", 4.0, 4.0)
    teeth = 5
    w = 2 * hx / teeth
    for k in range(teeth):
        x0 = -hx + k * w
        a = [m.v((x0, y, z)) for y, z in ((-hy, top), (hy, top))]
        b = [m.v((x0, y, top + 3.6)) for y in (-hy, hy)]
        c = [m.v((x0 + w, y, top)) for y in (-hy, hy)]
        m.face([b[0], b[1], c[1], c[0]], "GV_Steel")
        m.face([a[0], a[1], b[1], b[0]], "GV_Glass")
        m.face([a[0], b[0], c[0]], "GV_Concrete")
        m.face([a[1], c[1], b[1]], "GV_Concrete")
    for k in range(3):
        x = -13.0 + k * 13.0
        m.box(x - 2.4, x + 2.4, -hy - 0.25, -hy, 0.1, 4.6, "GV_Housing")
        m.box(x - 2.1, x + 2.1, -hy - 0.32, -hy - 0.25, 0.1, 4.2, "GV_Accent" if k == 1 else "GV_Steel")
        m.box(x - 2.8, x + 2.8, -hy - 2.2, -hy, 4.7, 4.95, "GV_Steel")
    for k in range(4):
        m.cyl(-14.0 + k * 9.0, 6.0, top + 1.0, top + 5.4, 0.7, 0.7, 8, "GV_Steel")
    return m


def mill():
    """An old brick warehouse, five storeys and a water tank."""
    m = Model("GV_Mill")
    hx, hy, top = 15.0, 9.0, 19.0
    m.box(-hx - 3, hx + 3, -hy - 5, hy + 3, -2.0, 0.1, "GV_Concrete")
    m.wall(-hx, hx, -hy, hy, 0.0, top, "GV_FacadeBrick", 3.0, 3.8)
    m.box(-hx - 0.35, hx + 0.35, -hy - 0.35, hy + 0.35, top, top + 0.6, "GV_Concrete")
    m.box(-hx + 1, -hx + 7, -hy + 2, -hy + 8, top + 0.6, top + 5.2, "GV_FacadeBrick")
    m.box(-2.2, 2.2, -hy - 0.3, -hy, 0.1, 4.4, "GV_Housing")
    m.box(-3.0, 3.0, -hy - 3.0, -hy, 4.6, 4.9, "GV_Steel")
    for sx in (-1, 1):
        for sy in (-1, 1):
            m.boxc(8.0 + sx * 1.7, 2.0 + sy * 1.7, top + 2.4, 0.3, 0.3, 3.8, "GV_Steel")
    m.cyl(8.0, 2.0, top + 4.2, top + 8.4, 2.6, 2.6, 12, "GV_Deck")
    m.cyl(8.0, 2.0, top + 8.4, top + 10.0, 2.8, 0.2, 12, "GV_Steel")
    return m


def tank():
    """A fuel tank in its bund, a stair winding up it."""
    m = Model("GV_Tank")
    r, h = 9.0, 11.0
    m.box(-12.5, 12.5, -12.5, 12.5, -2.0, 0.1, "GV_Concrete")
    rail(m, -12.5, 12.5, -12.5, 12.5, 0.1, "GV_Concrete", 1.1, 0.4)
    m.cyl(0, 0, 0.1, h, r, r, 28, "GV_Structure")
    m.cyl(0, 0, h, h + 1.2, r, 1.0, 28, "GV_Structure")
    for z in (3.6, 7.2, h - 0.3):
        m.cyl(0, 0, z, z + 0.3, r + 0.12, r + 0.12, 28, "GV_Steel", caps=True)
    m.cyl(0, 0, 8.0, 9.8, r + 0.06, r + 0.06, 28, "GV_TeamRed", caps=False)
    steps = 26
    for k in range(steps):
        a = math.radians(-120 + k * 5.5)
        z = 0.4 + k * (h - 0.4) / steps
        m.boxc(math.cos(a) * (r + 0.7), math.sin(a) * (r + 0.7), z, 1.1, 1.1, 0.14, "GV_Accent")
    for k in range(12):
        a = 2 * math.pi * k / 12
        m.boxc(math.cos(a) * (r - 0.2), math.sin(a) * (r - 0.2), h + 0.6, 0.12, 0.12, 1.2, "GV_Steel")
    m.tube([(r, 0, 1.0), (r + 3.0, 0, 1.0), (r + 3.0, 0, 0.0)], [0.35, 0.35, 0.35], 8, "GV_Steel")
    return m


def stack():
    """A power station's chimney, banded for aircraft."""
    m = Model("GV_Stack")
    h = 58.0
    m.box(-6, 6, -6, 6, -2.0, 0.3, "GV_Concrete")
    bands = 8
    for k in range(bands):
        z0, z1 = h * k / bands, h * (k + 1) / bands
        r0, r1 = 3.2 - 1.5 * k / bands, 3.2 - 1.5 * (k + 1) / bands
        m.cyl(0, 0, z0, z1, r0, r1, 16, "GV_TeamRed" if k >= 3 and k % 2 == 1 else "GV_Structure", caps=(k == 0))
    m.cyl(0, 0, h, h + 0.5, 1.95, 1.95, 16, "GV_Housing")
    for z in (h * 0.5, h * 0.86):
        m.cyl(0, 0, z, z + 0.25, 3.5, 3.5, 16, "GV_Steel")
        for k in range(4):
            a = math.pi / 4 + k * math.pi / 2
            m.blob((math.cos(a) * 3.3, math.sin(a) * 3.3, z + 0.6), 0.32, "GV_Red")
    m.wall(-9, -3, -4, 4, 0.0, 7.6, "GV_FacadeMetal", 3.0, 3.8)
    return m


def pipe_rack():
    """Twenty-four metres of overhead pipes; several in a row make a line."""
    m = Model("GV_PipeRack")
    for x in (-12.0, -4.0, 4.0, 12.0):
        for y in (-2.2, 2.2):
            m.box(x - 0.2, x + 0.2, y - 0.2, y + 0.2, -1.0, 7.4, "GV_Accent")
        for z in (5.0, 7.2):
            m.box(x - 0.18, x + 0.18, -2.6, 2.6, z, z + 0.3, "GV_Accent")
    for y, z, r, mat in ((-1.7, 5.75, 0.42, "GV_Structure"), (-0.5, 5.65, 0.32, "GV_TeamTeal"), (0.5, 5.65, 0.32, "GV_Steel"),
                         (1.6, 5.7, 0.38, "GV_Structure"), (-1.4, 7.95, 0.42, "GV_Steel"), (0.0, 7.85, 0.32, "GV_TeamRed"), (1.4, 7.95, 0.45, "GV_Structure")):
        m.tube([(-12.0, y, z), (12.0, y, z)], [r, r], 8, mat)
    return m


def silos():
    """Grain silos with the elevator house over them."""
    m = Model("GV_Silos")
    m.box(-14, 14, -8, 8, -2.0, 0.2, "GV_Concrete")
    for x in (-9.0, -3.0, 3.0, 9.0):
        for y in (-3.0, 3.0):
            m.cyl(x, y, 0.2, 22.0, 2.95, 2.95, 14, "GV_Concrete")
    m.box(-12.2, 12.2, -3.4, 3.4, 22.0, 26.5, "GV_FacadeMetal")
    m.wall(12.0, 18.0, -3.5, 3.5, 0.0, 30.4, "GV_FacadeMetal", 3.0, 3.8)
    m.box(11.6, 18.4, -3.9, 3.9, 30.4, 31.0, "GV_Steel")
    m.box(-12.35, 4.0, -3.5, -3.4, 23.2, 25.6, "GV_TeamRed")
    return m


def plant():
    """A small refinery unit: columns, vessels and platforms full of lamps."""
    m = Model("GV_Plant")
    rnd = random.Random(77)
    m.box(-15, 15, -10, 10, -2.0, 0.1, "GV_Concrete")
    for x, y, r, h in ((-10, 2, 1.6, 27.0), (-5.0, 4.0, 1.2, 21.0), (0.5, 2.5, 1.9, 33.0), (6.0, 4.5, 1.3, 18.0)):
        m.cyl(x, y, 0.1, h, r, r, 14, "GV_Structure")
        m.cyl(x, y, h, h + r * 0.7, r, r * 0.3, 14, "GV_Structure")
        z = 5.0
        while z < h - 1.0:
            m.cyl(x, y, z, z + 0.2, r + 1.0, r + 1.0, 14, "GV_Steel")
            a = rnd.uniform(0, 6.28)
            m.blob((x + math.cos(a) * (r + 0.95), y + math.sin(a) * (r + 0.95), z + 0.7), 0.26, "GV_Lamp")
            z += 5.2
    for x in (-9.0, -2.0, 5.0):  # lying vessels
        m.tube([(x - 2.8, -5.5, 2.6), (x - 2.2, -5.5, 2.6), (x + 2.2, -5.5, 2.6), (x + 2.8, -5.5, 2.6)], [0.5, 1.5, 1.5, 0.5], 12, "GV_Structure")
        for dx in (-1.5, 1.5):
            m.box(x + dx - 0.25, x + dx + 0.25, -6.6, -4.4, 0.1, 1.6, "GV_Concrete")
    for k in range(3):  # the frame that carries the pipes
        z = 4.5 + k * 4.5
        m.box(9.5, 14.0, -8.0, 7.0, z, z + 0.25, "GV_Steel")
        m.blob((9.4, -3.0 + k * 3.0, z + 0.8), 0.26, "GV_Lamp")
    for x in (9.7, 13.8):
        for y in (-7.8, -0.5, 6.8):
            m.box(x - 0.18, x + 0.18, y - 0.18, y + 0.18, 0.1, 14.0, "GV_Accent")
    for k in range(5):
        z = 5.2 + k * 1.9
        m.tube([(-10, 2, z), (-10, -2.0, z), (11.0, -2.0 + k * 0.5, z), (11.0, 5.0, z)], [0.22] * 4, 6, ("GV_Steel", "GV_TeamTeal", "GV_Structure")[k % 3])
    m.cyl(12.0, 8.6, 0.1, 24.0, 0.35, 0.3, 8, "GV_Steel")
    m.blob((12.0, 8.6, 24.5), 0.7, "GV_Red")
    return m


def villa():
    m = Model("GV_Villa")
    plinth(m, 9.0, 8.0, 3.0)
    m.box(-9.3, 9.3, -8.3, 8.3, 0.0, 1.6, "GV_Render")
    m.box(-8.8, 8.8, -7.8, 7.8, 1.0, 1.05, "GV_Shrub")
    m.box(-6, 3, -1, 6, 0.0, 3.6, "GV_Structure")
    m.box(-3, 6, 1, 6.5, 3.6, 6.8, "GV_Structure")
    m.wall(-5.9, 2.9, -1.1, -0.9, 0.3, 3.2, "GV_Shopfront", 2.9, 2.9)
    m.wall(-2.9, 5.9, 0.9, 1.1, 3.9, 6.4, "GV_Shopfront", 2.2, 2.5)
    m.box(-7, 4, -3.5, -1, 3.4, 3.6, "GV_Structure")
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


BUILDINGS = ("GV_Tower0", "GV_Tower1", "GV_Tower2", "GV_Block0", "GV_Block1", "GV_Shops", "GV_Hotel", "GV_Villa",
             "GV_Factory", "GV_Mill", "GV_Tank", "GV_Stack", "GV_PipeRack", "GV_Silos", "GV_Plant")
PIT_KIT = ("GV_PitGarage", "GV_PitEnd", "GV_PitBox", "GV_PitGantry", "GV_PitWallStand")


def main():
    global OUT
    # after "--": the models to export (or "pit" for the pit kit), none for all of them; --out=<folder> for a trial run
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    only = set()
    trial = False
    for a in args:
        if a.startswith("--out="):
            OUT, trial = os.path.abspath(a[len("--out="):]), True
        elif a == "pit":
            only.update(PIT_KIT)
        elif a == "buildings":
            only.update(BUILDINGS)
        elif a == "airport":
            only.update(airport_kit.AIRPORT)
        else:
            only.add(a)
    os.makedirs(OUT, exist_ok=True)
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    builders = [
        floodlight(), stand_module(), stand_end(), pit_garage(), pit_end(), pit_wall_stand(),
        palm("GV_Palm0", 1, 8.5, 0.6), palm("GV_Palm1", 2, 10.5, 1.2), palm("GV_Palm2", 3, 7.0, -0.3),
        shrub(), tower("GV_Tower0", 21, 26, 26, 96, 3), tower("GV_Tower1", 22, 34, 22, 132, 4),
        tower("GV_Tower2", 23, 22, 22, 72, 2), yacht(),
        pit_box(), pit_gantry(), block_apartment(), block_office(), shop_row(), hotel(), villa(),
        factory(), mill(), tank(), stack(), pipe_rack(), silos(), plant(),
        *airport_kit.builders(),
    ]
    for name in sorted(only - {b.name for b in builders}):
        print("[gulf_venue] no model called", name)
    spacing = 0.0
    for b in builders:
        obj = b.finish()  # every model is built, so the .blend stays whole; only the ones asked for are written out
        if not only or b.name in only:
            export(obj, b.name)
        obj.location.x = spacing  # laid out side by side in the .blend
        spacing += 40.0
    if trial:
        return
    os.makedirs(os.path.dirname(BLEND), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)


main()
