# -*- coding: utf-8 -*-
# tron map "Yörünge" (parts for the code-built arena, TronMode.Map.Orbit.cs): a hexagonal deck in orbit over a ringed gas giant
# run: blender -b --factory-startup --python ArtSource/Maps/_build/TronOrbit.py
# out: Assets/_Game/Art/Resources/Party/TronOrbit<Part>.fbx, ArtSource/Maps/TronOrbit.blend, TronOrbit_report.json
# Blender (x, y, z) is Unity (x, z, height) once ArenaKit has turned the model. The deck's top is z = 0 and its middle the origin;
# the hexagon's flat sides face x and the two axes 60 degrees either side of it (corners on the y axis), as in the map's edge maths.
# Deck, Pylon and Asteroid take the city palette; Lines, Lights, PylonGlow and Hazard get one flat glowing colour from the code,
# Planet and Rings a colour ramp along v (planet: south to north) and u (rings: inner to outer edge), both shaded smooth.
# The map's own shaders (Assets/_Game/Resources/Shaders/TronOrbit*.shader) draw over that where they are there: the deck's floor
# by its place in the world (the panel grid below, 8 m, every other row half a panel along), the planet by the direction from its
# middle, the rings by u, the hazard ring by the angle round its middle. The ramps are only what a missing shader falls back to
import bpy, bmesh, math, os, sys, json, random
from mathutils import Vector, noise

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402
A = F.A

OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "TronOrbit.blend")
OUT_REPORT = os.path.join(HERE, "TronOrbit_report.json")

PANEL = ["#18181A", "#1C1C1E", "#1F1F24", "#1C1C1E", "#18181A", "#232428", "#1C1C1E", "#1F1F24"]
PANEL_BLUE = "#16223A"
SEAM = "#050508"
WALL = "#232428"
WALL_TOP = "#33373D"
APRON = "#1F1F24"
HULL = ["#232428", "#16223A", "#232428", "#2B2B30", "#33373D", "#2B2B30"]
ENGINE = "#2B2B30"
ENGINE_D = "#18181A"
MAST = "#4A4F57"
MAST_D = "#3A3C41"
MAST_L = "#5A5F66"
ROCK = ["#5B5146", "#6F6A5C", "#7D746A", "#575246", "#6F6A5C"]
ROCK_D = "#45423D"
ROCK_L = "#8D8478"
ANY = "#C9CDD2"  # parts the code paints with one flat colour

# the map's measures (TronMode.Map.Orbit.cs): the deadly edge starts at EDGE, the stop wall's inner face is at WALL_IN
EDGE = 90.0
WALL_IN = 92.0
WALL_OUT = 93.6
APRON_OUT = 97.0
ORBITS = [40.0, 70.0, 82.0]
START = 14.0
MAST_AT = 110.0
PLANET = 100.0
RING_IN, RING_OUT = 130.0, 215.0
C30 = math.cos(math.radians(30.0))


def J(seed):
    r = random.Random(seed)
    return lambda a, b: r.uniform(a, b)


def hexagon(inradius):
    """Corners of the hexagon whose flat sides are this far from the middle, counter-clockwise from 30 degrees."""
    r = inradius / C30
    return [(r * math.cos(math.radians(30 + 60 * k)), r * math.sin(math.radians(30 + 60 * k))) for k in range(6)]


def clip_hex(poly, inradius):
    for k in range(6):
        nx, ny = math.cos(math.radians(60 * k)), math.sin(math.radians(60 * k))
        out = []
        for i in range(len(poly)):
            a, b = poly[i], poly[(i + 1) % len(poly)]
            da, db = nx * a[0] + ny * a[1] - inradius, nx * b[0] + ny * b[1] - inradius
            if da <= 0:
                out.append(a)
            if (da < 0 < db) or (db < 0 < da):
                t = da / (da - db)
                out.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t))
        poly = A.dedupe(out)
        if len(poly) < 3:
            return []
    return poly


def area(poly):
    return abs(sum(poly[i][0] * poly[(i + 1) % len(poly)][1] - poly[(i + 1) % len(poly)][0] * poly[i][1] for i in range(len(poly)))) / 2


def hex_loft(mb, prof, cols):
    """Hexagonal rings along a profile of (inradius, z), walked with the solid on its left."""
    for s in range(len(prof) - 1):
        (r0, z0), (r1, z1) = prof[s], prof[s + 1]
        a, b = hexagon(r0), hexagon(r1)
        for i in range(6):
            k = (i + 1) % 6
            m = math.radians(60 * i + 60)
            mb.face([(a[i][0], a[i][1], z0), (a[k][0], a[k][1], z0), (b[k][0], b[k][1], z1), (b[i][0], b[i][1], z1)], cols[s % len(cols)],
                    hint=(math.cos(m) * (z1 - z0), math.sin(m) * (z1 - z0), r0 - r1))


def flat_ngon(mb, pts, z, col, up=True):
    mb.face([(p[0], p[1], z) for p in pts], col, hint=(0, 0, 1 if up else -1))


def ring_pts(r, n, z, cx=0.0, cy=0.0, rot=0.0):
    return [(cx + r * math.cos(rot + 2 * math.pi * i / n), cy + r * math.sin(rot + 2 * math.pi * i / n), z) for i in range(n)]


# DECK: the whole static platform. Panels inside the wall (seams are the bed showing between them), the low wall, the apron
# outside it, the hull underneath with its engines and a mast on each corner
def deck(mb):
    j = J(7311)
    flat_ngon(mb, hexagon(WALL_IN), -0.03, SEAM)
    size, gap = 8.0, 0.05
    rows = int(math.ceil(WALL_IN / C30 / size)) + 1
    for r in range(-rows, rows):
        y0 = r * size
        shift = size / 2 if r % 2 else 0.0
        for c in range(-rows - 1, rows + 1):
            x0 = c * size + shift
            poly = clip_hex([(x0 + gap, y0 + gap), (x0 + size - gap, y0 + gap), (x0 + size - gap, y0 + size - gap), (x0 + gap, y0 + size - gap)],
                            WALL_IN - gap)
            if len(poly) < 3 or area(poly) < 0.05:
                continue
            col = PANEL_BLUE if j(0, 1) < 0.07 else PANEL[int(j(0, len(PANEL) - 0.001))]
            flat_ngon(mb, poly, 0.0, col)

    hex_loft(mb, [(WALL_OUT, 0.0), (WALL_OUT, 1.9), (WALL_OUT - 0.3, 2.2), (WALL_IN + 0.35, 2.2), (WALL_IN, 1.7), (WALL_IN, 0.0)],
             [WALL, WALL_TOP, WALL_TOP, WALL_TOP, WALL])
    hex_loft(mb, [(APRON_OUT, 0.0), (WALL_OUT, 0.0)], [APRON])
    hex_loft(mb, [(8.0, -16.0), (10.0, -13.5), (30.0, -12.0), (60.0, -9.0), (90.0, -4.5), (APRON_OUT + 0.6, -2.2), (APRON_OUT + 1.2, -0.9),
                  (APRON_OUT, 0.0)], [ENGINE] + HULL)
    flat_ngon(mb, hexagon(8.0), -16.0, ENGINE_D, up=False)

    for k in range(6):
        a = math.radians(60 * k)
        x, y = 55.0 * math.cos(a), 55.0 * math.sin(a)
        F.cyl(mb, x, y, -13.2, -8.6, 2.8, 1.7, 10, ENGINE, bottom=True, bcol=ENGINE_D)
        F.cyl(mb, x, y, -11.4, -11.0, 2.5, 2.4, 10, MAST_D, bottom=False)

    for k in range(6):
        a = math.radians(30 + 60 * k)
        dx, dy = math.cos(a), math.sin(a)
        x, y = MAST_AT * dx, MAST_AT * dy
        F.cyl(mb, x, y, 0.0, 1.0, 1.2, 0.9, 8, MAST_D, top=WALL_TOP, bottom=False)
        F.cyl(mb, x, y, 1.0, 14.0, 0.34, 0.2, 6, MAST, bottom=False)
        for (z, reach) in ((10.5, 1.9), (12.6, 1.1)):
            F.beam(mb, (x + dy * reach, y - dx * reach, z), (x - dy * reach, y + dx * reach, z), 0.16, MAST_L)
        F.beam(mb, (x, y, 5.0), (x - dx * 2.6, y - dy * 2.6, 0.9), 0.14, MAST_D)


# LINES: what is painted on the deck, a hair above it: the asteroids' orbits as dashed rings, the start pad's outline, a spoke
# to every corner
def lines(mb):
    z = 0.02
    for r in ORBITS:
        dash, gap, w = 3.0, 3.0, 0.2
        n = int(round(2 * math.pi * r / (dash + gap)))
        step = 2 * math.pi / n
        for i in range(n):
            a0, a1 = step * i, step * i + step * dash / (dash + gap)
            am = (a0 + a1) / 2
            pts = [((r - w / 2) * math.cos(a0), (r - w / 2) * math.sin(a0)), ((r + w / 2) * math.cos(a0), (r + w / 2) * math.sin(a0)),
                   ((r + w / 2) * math.cos(am), (r + w / 2) * math.sin(am)), ((r + w / 2) * math.cos(a1), (r + w / 2) * math.sin(a1)),
                   ((r - w / 2) * math.cos(a1), (r - w / 2) * math.sin(a1)), ((r - w / 2) * math.cos(am), (r - w / 2) * math.sin(am))]
            flat_ngon(mb, pts[:3] + pts[5:], z, ANY)
            flat_ngon(mb, pts[2:6], z, ANY)
    for (r, w) in ((START, 0.3), (5.0, 0.2)):
        a, b = hexagon(r - w / 2), hexagon(r + w / 2)
        for i in range(6):
            k = (i + 1) % 6
            flat_ngon(mb, [a[i], b[i], b[k], a[k]], z, ANY)
    for k in range(6):
        a = math.radians(30 + 60 * k)
        dx, dy = math.cos(a), math.sin(a)
        r0, r1, w = START / C30 + 1.0, WALL_IN / C30 - 0.6, 0.08
        flat_ngon(mb, [(dx * r0 + dy * w, dy * r0 - dx * w), (dx * r1 + dy * w, dy * r1 - dx * w), (dx * r1 - dy * w, dy * r1 + dx * w),
                       (dx * r0 - dy * w, dy * r0 + dx * w)], z, ANY)


# LIGHTS: the lit parts of the deck: a strip round the inside of the wall, a row of lamps on the apron, the masts' lamps and
# the engines' glow
def lights(mb):
    a = hexagon(WALL_IN - 0.04)
    for i in range(6):
        k = (i + 1) % 6
        m = math.radians(60 * i + 60)
        mb.face([(a[i][0], a[i][1], 1.2), (a[k][0], a[k][1], 1.2), (a[k][0], a[k][1], 1.42), (a[i][0], a[i][1], 1.42)], ANY,
                hint=(-math.cos(m), -math.sin(m), 0))
    for i in range(6):
        m = math.radians(60 * i)
        nx, ny = math.cos(m), math.sin(m)
        for s in range(-6, 7):
            cx, cy = nx * 95.3 - ny * s * 7.5, ny * 95.3 + nx * s * 7.5
            flat_ngon(mb, [(cx - ny * 0.45 - nx * 0.15, cy + nx * 0.45 - ny * 0.15), (cx - ny * 0.45 + nx * 0.15, cy + nx * 0.45 + ny * 0.15),
                           (cx + ny * 0.45 + nx * 0.15, cy - nx * 0.45 + ny * 0.15), (cx + ny * 0.45 - nx * 0.15, cy - nx * 0.45 - ny * 0.15)], 0.02, ANY)
    for k in range(6):
        ang = math.radians(30 + 60 * k)
        dx, dy = math.cos(ang), math.sin(ang)
        x, y = MAST_AT * dx, MAST_AT * dy
        F.cyl(mb, x, y, 14.0, 14.6, 0.3, 0.3, 6, ANY)
        for (z, reach) in ((10.5, 1.9), (12.6, 1.1)):
            for s in (-1, 1):
                px, py = x + s * dy * reach, y - s * dx * reach
                F.b2(mb, px - 0.14, px + 0.14, py - 0.14, py + 0.14, z - 0.14, z + 0.14, ANY)
    for k in range(6):
        ang = math.radians(60 * k)
        mb.face(ring_pts(2.3, 10, -13.25, 55.0 * math.cos(ang), 55.0 * math.sin(ang)), ANY, hint=(0, 0, -1))
    flat_ngon(mb, hexagon(6.6), -16.03, ANY, up=False)


# PYLON 3 across at the foot (the code's deadly circle is 1.5), 5.6 high: a relay post standing on the deck
def pylon(mb):
    F.cyl(mb, 0, 0, 0.0, 0.35, 1.5, 1.5, 6, "#2B2B30", top="#3A3C41", rot=math.radians(30), bottom=False)
    F.cyl(mb, 0, 0, 0.35, 0.7, 1.15, 1.0, 8, "#3A3C41", top="#4A4F57", bottom=False)
    F.cyl(mb, 0, 0, 0.7, 5.2, 0.8, 0.5, 8, "#4A4F57", bottom=False)
    F.cyl(mb, 0, 0, 5.2, 5.6, 0.85, 0.85, 8, "#3A3C41", top="#2B2B30")
    for k in range(3):
        a = math.radians(90 + 120 * k)
        F.beam(mb, (0.7 * math.cos(a), 0.7 * math.sin(a), 1.5), (1.3 * math.cos(a), 1.3 * math.sin(a), 0.35), 0.16, "#3A3C41", h=0.3)


# PYLON GLOW: its lit bands and the emitter on top, put at the pylon's own origin
def pylon_glow(mb):
    for (z, r) in ((1.7, 0.79), (3.2, 0.69), (4.5, 0.6)):
        F.cyl(mb, 0, 0, z - 0.09, z + 0.09, r, r - 0.01, 8, ANY, bottom=False)
    F.cyl(mb, 0, 0, 5.6, 6.5, 0.45, 0.22, 8, ANY, bottom=False)


# ASTEROID about 2 across (mean radius 1, the code scales it): a lumpy rock with a few shallow craters
def asteroid(seed, craters):
    def build(mb):
        j = J(seed)
        off = Vector((j(-40, 40), j(-40, 40), j(-40, 40)))
        pits = [(Vector((j(-1, 1), j(-1, 1), j(-1, 1))).normalized(), j(0.35, 0.6), j(0.05, 0.09)) for _ in range(craters)]

        def lump(d):
            n = noise.noise(d * 1.2 + off) * 0.13 + noise.noise(d * 2.9 + off) * 0.05
            for (pd, pr, depth) in pits:
                ang = d.angle(pd)
                if ang < pr:
                    n -= depth * (1.0 - (ang / pr) ** 2)
            return n

        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=3, radius=1.0)
        dirs = {v.index: v.co.normalized() for v in bm.verts}
        mean = sum(1.0 + lump(d) for d in dirs.values()) / len(dirs)
        for f in bm.faces:
            pts = [tuple(dirs[v.index] * ((1.0 + lump(dirs[v.index])) / mean)) for v in f.verts]
            c = sum((Vector(p) for p in pts), Vector()).normalized()
            pit = max((1.0 - c.angle(pd) / pr for (pd, pr, _) in pits), default=0.0)
            t = noise.noise(c * 2.3 + off * 1.7)
            col = ROCK_D if pit > 0.35 else ROCK_L if t > 0.42 else ROCK[int((t * 0.5 + 0.5) * (len(ROCK) - 0.001))]
            mb.face(pts, col, away=(0, 0, 0))
        bm.free()
    return build


# HAZARD: a flat ring of radius 1 the code scales to an obstacle's deadly circle and lays on the deck
def hazard(mb):
    n = 64
    a, b = ring_pts(0.93, n, 0.03), ring_pts(1.0, n, 0.03)
    for i in range(n):
        k = (i + 1) % n
        mb.face([a[i], b[i], b[k], a[k]], ANY, hint=(0, 0, 1))


def smooth_object(name, bm):
    me = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = True
    me.update()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


# PLANET radius 100, poles on z: enough segments to stay round at any size. v runs south to north with a slow wave in it, so the
# code's band colours (a ramp along v) drift a little instead of lying dead level
def planet(name):
    seg, rows = 128, 72
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")

    def v_of(lat, lon):
        v = (lat + math.pi / 2) / math.pi
        wave = 0.0045 * math.sin(3 * lon + 9 * lat) + 0.0028 * math.sin(7 * lon - 15 * lat) + 0.0016 * math.sin(13 * lon + 31 * lat)
        return min(0.999, max(0.001, v + wave * math.cos(lat)))

    south = bm.verts.new((0, 0, -PLANET))
    north = bm.verts.new((0, 0, PLANET))
    grid = []
    for r in range(1, rows):
        lat = -math.pi / 2 + math.pi * r / rows
        grid.append([bm.verts.new((PLANET * math.cos(lat) * math.cos(2 * math.pi * s / seg), PLANET * math.cos(lat) * math.sin(2 * math.pi * s / seg),
                                   PLANET * math.sin(lat))) for s in range(seg)])

    def face(corners):
        f = bm.faces.new([c[0] for c in corners])
        for loop, (_, lat, lon) in zip(f.loops, corners):
            loop[uvl].uv = (0.5, v_of(lat, lon))

    lat_of = lambda r: -math.pi / 2 + math.pi * r / rows
    lon_of = lambda s: 2 * math.pi * s / seg
    for s in range(seg):
        q = (s + 1) % seg
        face([(south, lat_of(0), lon_of(s + 0.5)), (grid[0][q], lat_of(1), lon_of(s + 1)), (grid[0][s], lat_of(1), lon_of(s))])
        face([(north, lat_of(rows), lon_of(s + 0.5)), (grid[-1][s], lat_of(rows - 1), lon_of(s)), (grid[-1][q], lat_of(rows - 1), lon_of(s + 1))])
        for r in range(1, rows - 1):
            face([(grid[r - 1][s], lat_of(r), lon_of(s)), (grid[r - 1][q], lat_of(r), lon_of(s + 1)),
                  (grid[r][q], lat_of(r + 1), lon_of(s + 1)), (grid[r][s], lat_of(r + 1), lon_of(s))])
    return smooth_object(name, bm)


# RINGS round the planet's equator (z = 0), seen from both sides; u runs from the inner edge to the outer
def rings(name):
    seg, bands = 192, 6
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    for side in (1, -1):
        grid = [[bm.verts.new((r * math.cos(2 * math.pi * s / seg), r * math.sin(2 * math.pi * s / seg), 0.0)) for s in range(seg)]
                for r in [RING_IN + (RING_OUT - RING_IN) * b / bands for b in range(bands + 1)]]
        for b in range(bands):
            for s in range(seg):
                q = (s + 1) % seg
                corners = [(grid[b][s], b), (grid[b][q], b), (grid[b + 1][q], b + 1), (grid[b + 1][s], b + 1)]
                if side < 0:
                    corners.reverse()
                f = bm.faces.new([c[0] for c in corners])
                for loop, (_, band) in zip(f.loops, corners):
                    loop[uvl].uv = (band / bands, 0.5)
    return smooth_object(name, bm)


PARTS = [
    ("TronOrbitDeck", deck),
    ("TronOrbitLines", lines),
    ("TronOrbitLights", lights),
    ("TronOrbitPylon", pylon),
    ("TronOrbitPylonGlow", pylon_glow),
    ("TronOrbitAsteroidA", asteroid(5113, 3)),
    ("TronOrbitAsteroidB", asteroid(9247, 4)),
    ("TronOrbitHazard", hazard),
]
SMOOTH = [("TronOrbitPlanet", planet), ("TronOrbitRings", rings)]
TRI_MAX = {"TronOrbitDeck": 4000, "TronOrbitLines": 1200, "TronOrbitLights": 700, "TronOrbitPylon": 200, "TronOrbitPylonGlow": 120,
           "TronOrbitAsteroidA": 400, "TronOrbitAsteroidB": 400, "TronOrbitHazard": 140, "TronOrbitPlanet": 20000, "TronOrbitRings": 5000}


def bounds(ob):
    me = ob.data
    return ([min(v.co[i] for v in me.vertices) for i in range(3)], [max(v.co[i] for v in me.vertices) for i in range(3)])


def export(key, ob, smooth):
    loc = ob.location.copy()
    ob.location = (0, 0, 0)
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=os.path.join(F.OUT_FBX, key + ".fbx"), use_selection=True, object_types={"MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                             bake_space_transform=True, use_mesh_modifiers=True, mesh_smooth_type="OFF" if smooth else "FACE",
                             add_leaf_bones=False, bake_anim=False, path_mode="AUTO")
    ob.location = loc


def main():
    A.new_scene()
    objs = []
    for key, fn in PARTS:
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
        objs.append((key, ob, False))
    for key, fn in SMOOTH:
        objs.append((key, fn(key), True))
    x = 0.0
    sizes = {}
    for key, ob, _ in objs:
        lo, hi = bounds(ob)
        sizes[key] = (lo, hi)
        ob.location = (x - lo[0], 0, 0)
        x += hi[0] - lo[0] + 20
    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    new = A.finish(OUT_BLEND)
    os.makedirs(F.OUT_FBX, exist_ok=True)
    rep = []
    for key, ob, smooth in objs:
        export(key, ob, smooth)
        lo, hi = sizes[key]
        tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
        entry = {"key": key, "min": [round(v, 3) for v in lo], "max": [round(v, 3) for v in hi], "tris": tris,
                 "tris_ok": tris <= TRI_MAX.get(key, 3000), "smooth": smooth, "fbx_bytes": os.path.getsize(os.path.join(F.OUT_FBX, key + ".fbx"))}
        if not smooth:
            entry["uv_in_cells"] = F.check_mesh(ob)[1]
        if key.startswith("TronOrbitAsteroid"):
            radii = [v.co.length for v in ob.data.vertices]
            entry["radius"] = [round(min(radii), 3), round(sum(radii) / len(radii), 3), round(max(radii), 3)]
        rep.append(entry)
    with open(OUT_REPORT, "w", encoding="utf-8") as fh:
        json.dump({"parts": rep, "palette_cells_added": len(new),
                   "measures": {"edge": EDGE, "wall_in": WALL_IN, "wall_out": WALL_OUT, "apron_out": APRON_OUT, "orbits": ORBITS,
                                "start_pad": START, "planet_radius": PLANET, "ring_in": RING_IN, "ring_out": RING_OUT}}, fh, indent=1)
    for r in rep:
        print("ORBIT_PART", r["key"], r["min"], r["max"], r["tris"], r["tris_ok"], r.get("uv_in_cells", "-"), r["fbx_bytes"])
    print("ORBIT_PALETTE_ADDED", len(new))


if __name__ == "__main__":
    main()
