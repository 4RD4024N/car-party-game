# The room's lobby (Map_Lobby): "Car Party Motorpark" — FIA-style circuit wrapping around the central
# paddock (Pit Garages, Open-Air Car Exhibition, Tire-Change Drift V2 Bay, Drift Park), with a wide 18 m
# pit lane, crystal-clear Pit Exit gantry & markings, tall concrete/red-white walls with FIA catch-fencing,
# wide gravel run-off traps, zero-clipping carved terrain, and well-spaced spawns.
#
#   /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python ArtSource/Maps/_build/LobbyGarage.py
#
# Blender (x, y, z) lands in Unity as (-x, z, -y); an empty's -Y is Unity's forward.
import sys, os, math, json, random

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import bpy, bmesh
import arena_lib as L
from arena_lib import MB, mk, face_dir_deg

OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Lobby", "LobbyGarage.fbx")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "LobbyGarage.blend")
OUT_REPORT = os.path.join(HERE, "LobbyGarage_report.json")

_orig_cell_of = L.cell_of
def _strict_cell_of(hexstr):
    c = _orig_cell_of(hexstr)
    if L._P["new"]:
        raise RuntimeError("colour %s is not a palette cell" % hexstr)
    return c
L.cell_of = _strict_cell_of

WHITE, YEL, YEL2, RED, BLACK = "f2f2ed", "f2c230", "f5cc1a", "d62828", "1c1c1e"
CONC2, CONC_L, CONC_LL = "8e8e88", "b9b8b0", "d0cfc8"
BRICK, METAL, METAL_D, METAL_L, ROOF, TRIM = "8f4230", "7c828a", "5a5f66", "b6bdc4", "4a4f57", "d9d9d3"
WOOD_D, WOOD = "8a6a2e", "9a5a3c"
BLUE = "1f66d9"
GREEN_GO = "4cf26a"
TUFT_GREENS = ("579940", "6ead4d", "5c9e4d", "4f8f45", "8fc35a")
TUFT_DRY = ("8fc35a", "6ead4d")

# ---- Central Paddock Campus (inside the circuit loop, level at z = 0)
PLAY_X, PLAY_S, PLAY_N = 195.0, -108.0, 156.0
SHOW_X0, SHOW_X1, SHOW_Y0, SHOW_Y1, SHOW_Z = -70.0, -32.0, -10.0, 12.0, 0.12
SHOW_CUT = (-58.0, -44.0)
G_C = (-14.0, 2.05)                                   # Pit Garage center (open front at y = -6)
G_HX, G_HY, G_H = 13.25, 8.05, 7.95
G_Y0, G_Y1 = G_C[1] - G_HY, G_C[1] + G_HY
SHELL_T = 0.35
GX0, GX1 = G_C[0] - G_HX - SHELL_T, G_C[0] + G_HX + SHELL_T
TIRE_BAY = (8.0, 24.0, -9.0, 5.0)                     # Tire Change Pit Bay (Drift V2 toggle!)
DRIFT_PAD = (30.0, 88.0, -10.0, 46.0)                 # Dedicated Drift Park inside the paddock!

rnd = random.Random(2029)
INFO = {"props": {}, "decals": 0, "tufts": 0}
ROOT = None

# ---- Continuous 3D Motorpark Terrain Topology
def smoothstep(edge0, edge1, x):
    t = max(0.0, min(1.0, (x - edge0) / (edge1 - edge0)))
    return t * t * (3.0 - 2.0 * t)

def rect_dist(x, y, x0, x1, y0, y1):
    dx = max(x0 - x, 0.0, x - x1)
    dy = max(y0 - y, 0.0, y - y1)
    return math.hypot(dx, dy)

def terrain_z(x, y):
    """Smooth continuous 3D elevation: level central paddock + elevated sweeping circuit + outer valley."""
    d_paddock = rect_dist(x, y, -104.0, 102.0, -48.0, 50.0)
    flat_blend = smoothstep(0.0, 26.0, d_paddock)

    north_ridge = 5.6 * smoothstep(58.0, 122.0, y) * (0.78 + 0.22 * math.cos(x * 0.024))
    west_climb = 4.2 * smoothstep(-112.0, -162.0, x) * smoothstep(-36.0, 48.0, y)
    east_climb = 3.8 * smoothstep(112.0, 162.0, x) * smoothstep(-36.0, 48.0, y)
    gentle_wave = 0.70 * math.sin(x * 0.028) * math.cos(y * 0.032)

    inner_h = (north_ridge + west_climb + east_climb + gentle_wave) * flat_blend

    d_outer = rect_dist(x, y, -195.0, 195.0, -104.0, 156.0)
    ang = math.atan2(y, x)
    ridge_shape = 0.75 + 0.25 * math.sin(ang * 3.0 + 0.6) + 0.18 * math.cos(ang * 5.0 - 0.8) + 0.12 * math.sin(ang * 9.0)
    outer_h = 44.0 * smoothstep(6.0, 165.0, d_outer) * ridge_shape

    return inner_h + outer_h

# ---- FIA-Style Circuit Wrapping Around the Central Paddock (~1,160 m, 15.6 m wide, smooth corner radii >= 24 m!)
# South Main Straight sits at y = -34 (giving a HUGE 18 m wide Pit Lane between Garages & Pit Wall at y = -25!)
TRACK_CTRL = [
    (-96.0, -34.0),    # South Main Straight (west)
    (-14.0, -34.0),    # Start/Finish Line directly across from Pit Garages!
    (76.0, -34.0),     # South Main Straight (east)
    (132.0, -30.0),    # Turn 1 fast entry
    (156.0, 4.0),      # Turn 1-2 wide sweeping east corner (generous gravel run-off!)
    (136.0, 42.0),     # East fast sweeper
    (148.0, 92.0),     # North-East climbing entry
    (118.0, 124.0),    # North-East broad hairpin (smooth radius, zero kerb pinch!)
    (82.0, 102.0),     # Flowing descent onto back straight
    (52.0, 74.0),      # North-center transition
    (-48.0, 74.0),     # North back straight behind the paddock
    (-82.0, 102.0),    # North-West climbing loop
    (-118.0, 124.0),   # North-West broad hairpin (smooth radius, zero kerb pinch!)
    (-150.0, 90.0),    # West downhill sweeper
    (-134.0, 38.0),    # West fast bend
    (-156.0, -4.0),    # Final sweeping bowl corner onto South Main Straight!
]
TRACK_HALF_W = 7.8     # 15.6 m wide proper racing circuit!

def catmull_rom_closed(pts, samples_per_seg=14):
    n = len(pts)
    out = []
    for i in range(n):
        p0 = pts[(i - 1) % n]
        p1 = pts[i]
        p2 = pts[(i + 1) % n]
        p3 = pts[(i + 2) % n]
        for s in range(samples_per_seg):
            t = s / samples_per_seg
            t2, t3 = t * t, t * t * t
            x = 0.5 * ((2 * p1[0]) + (-p0[0] + p2[0]) * t + (2 * p0[0] - 5 * p1[0] + 4 * p2[0] - p3[0]) * t2 + (-p0[0] + 3 * p1[0] - 3 * p2[0] + p3[0]) * t3)
            y = 0.5 * ((2 * p1[1]) + (-p0[1] + p2[1]) * t + (2 * p0[1] - 5 * p1[1] + 4 * p2[1] - p3[1]) * t2 + (-p0[1] + 3 * p1[1] - 3 * p2[1] + p3[1]) * t3)
            out.append((x, y))
    return out

TRACK_PTS = catmull_rom_closed(TRACK_CTRL, 14)

def track_dist(x, y):
    best = 1e9
    for (tx, ty) in TRACK_PTS:
        d = math.hypot(x - tx, y - ty)
        if d < best:
            best = d
    return best

def normal_at(a, b):
    dx, dy = b[0] - a[0], b[1] - a[1]
    l = max(1e-6, math.hypot(dx, dy))
    return (-dy / l, dx / l)  # points LEFT of travel (inward for CCW loop)

def signed_curvature(p_prev, p, p_next):
    v1x, v1y = p[0] - p_prev[0], p[1] - p_prev[1]
    v2x, v2y = p_next[0] - p[0], p_next[1] - p[1]
    l1, l2 = max(1e-6, math.hypot(v1x, v1y)), max(1e-6, math.hypot(v2x, v2y))
    return (v1x * v2y - v1y * v2x) / (l1 * l2)

# Precompute smooth outer run-off widths (used by both gravel traps, outer wall, AND terrain carving!)
def compute_runoff_widths():
    n = len(TRACK_PTS)
    raw = []
    for i in range(n):
        curv = abs(signed_curvature(TRACK_PTS[(i - 2) % n], TRACK_PTS[i], TRACK_PTS[(i + 2) % n]))
        raw.append(9.5 + min(16.0, curv * 56.0))
    out = []
    for i in range(n):
        out.append(sum(raw[(i + k) % n] for k in range(-5, 6)) / 11.0)
    return out

RUNOFF_W = compute_runoff_widths()

# ---------------------------------------------------------------- helpers
def build(mb, name, loc=(0, 0, 0)):
    return mb.build(name, loc, ROOT)

class Ground:
    """A ground mesh in metres: UVs are x, y so Unity tiles seamlessly, normals always +Z."""
    def __init__(self):
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new("UVMap")
        self.vc = {}

    def v(self, p):
        k = (round(p[0], 4), round(p[1], 4), round(p[2], 4))
        if k not in self.vc:
            self.vc[k] = self.bm.verts.new(p)
        return self.vc[k]

    def face(self, pts):
        vs = [self.v(p) for p in pts]
        try:
            f = self.bm.faces.new(vs)
        except ValueError:
            return
        for l in f.loops:
            l[self.uv].uv = (l.vert.co.x, l.vert.co.y)

    def rect(self, x0, x1, y0, y1, z=0.0):
        self.face([(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)])

    def build(self, name):
        self.bm.normal_update()
        for f in self.bm.faces:
            if f.normal.z < 0.0:
                f.normal_flip()
        me = bpy.data.meshes.new(name)
        self.bm.to_mesh(me)
        self.bm.free()
        me.update()
        o = bpy.data.objects.new(name, me)
        bpy.context.collection.objects.link(o)
        o.parent = ROOT
        return o

def paint_mesh_object(name, me, color, loc=(0, 0, 0)):
    bm = bmesh.new()
    bm.from_mesh(me)
    uv = bm.loops.layers.uv.verify()
    cx, cy = L.cell_of(color)
    cu, cv = (cx + 0.5) / 16.0, (cy + 0.5) / 16.0
    for f in bm.faces:
        for l in f.loops:
            l[uv].uv = (cu, cv)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(L.get_material())
    o = bpy.data.objects.new(name, me)
    o.location = loc
    bpy.context.collection.objects.link(o)
    o.parent = ROOT
    return o

def text_mesh(body, size, depth, rot_x=90.0, rot_z=0.0):
    c = bpy.data.curves.new("_t", "FONT")
    c.body = body
    c.size = size
    c.extrude = depth
    c.align_x = "CENTER"
    c.align_y = "CENTER"
    c.resolution_u = 3
    o = bpy.data.objects.new("_t", c)
    o.rotation_euler = (math.radians(rot_x), 0.0, math.radians(rot_z))
    bpy.context.collection.objects.link(o)
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(o.evaluated_get(dg))
    me.transform(o.matrix_world)
    bpy.data.objects.remove(o, do_unlink=True)
    bpy.data.curves.remove(c, do_unlink=True)
    return me

def ring(cx, cy, z, r, n, a0=0.0):
    return [(cx + r * math.cos(a0 + 2 * math.pi * i / n), cy + r * math.sin(a0 + 2 * math.pi * i / n), z) for i in range(n)]

def lathe(mb, cx, cy, profile, colors, n=16, cap_top=None, cap_bottom=None):
    rings = [ring(cx, cy, z, r, n) for (z, r) in profile]
    mb.loft(rings, colors, cap_top=cap_top, cap_bottom=cap_bottom)

def prop(kind, x, y, face=None, z=None):
    INFO["props"][kind] = INFO["props"].get(kind, 0) + 1
    ang = face_dir_deg(*face) if face else rnd.uniform(0, 360)
    zz = terrain_z(x, y) if z is None else z
    mk("MK_PROP_%s_%03d" % (kind, INFO["props"][kind]), (x, y, zz), ang, parent=ROOT, size=0.6)

def decal(kind, x, y, w, l, angle_deg, z=None):
    INFO["decals"] += 1
    zz = (terrain_z(x, y) + 0.25) if z is None else z
    mk("MK_DECAL_%s_%03d" % (kind, INFO["decals"]), (x, y, zz), angle_deg, scale=(w, l, 1.0), parent=ROOT, size=0.5)

def quad(mb, x0, x1, y0, y1, color, z=0.02):
    mb.face([(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)], color, hint=(0, 0, 1))

def strip(mb, pts, w, color, z=0.02, dash=None, on_terrain=False):
    acc = 0.0
    for i in range(len(pts) - 1):
        a, b = pts[i], pts[i + 1]
        l = math.hypot(b[0] - a[0], b[1] - a[1])
        if l < 1e-6:
            continue
        ux, uy = (b[0] - a[0]) / l, (b[1] - a[1]) / l
        nx, ny = -uy * w / 2, ux * w / 2
        def seg(t0, t1):
            pa = (a[0] + ux * t0, a[1] + uy * t0)
            pb = (a[0] + ux * t1, a[1] + uy * t1)
            pts4 = [(pa[0] - nx, pa[1] - ny), (pb[0] - nx, pb[1] - ny), (pb[0] + nx, pb[1] + ny), (pa[0] + nx, pa[1] + ny)]
            mb.face([(px, py, (terrain_z(px, py) + z) if on_terrain else z) for (px, py) in pts4], color, hint=(0, 0, 1))
        if dash:
            period = dash[0] + dash[1]
            t = 0.0
            while t < l:
                ph = (acc + t) % period
                if ph < dash[0]:
                    t1 = min(l, t + max(1e-4, dash[0] - ph))
                    seg(t, t1)
                    t = t1 + 1e-4
                else:
                    t += max(1e-4, period - ph)
        else:
            seg(0.0, l)
        acc += l

def add_barrier_seg(mb, p0, p1, z0, z1, h=1.65, thick=0.65, top_col=RED):
    """Tall, beefy FIA motorsport barrier wall (concrete jersey base + red/white top rail)."""
    dx, dy = p1[0] - p0[0], p1[1] - p0[1]
    l = math.hypot(dx, dy)
    if l < 0.05:
        return
    nx, ny = (-dy / l) * (thick * 0.5), (dx / l) * (thick * 0.5)
    a0 = (p0[0] - nx, p0[1] - ny)
    b0 = (p0[0] + nx, p0[1] + ny)
    a1 = (p1[0] - nx, p1[1] - ny)
    b1 = (p1[0] + nx, p1[1] + ny)
    zb0, zb1 = z0 - 0.65, z1 - 0.65
    zm0, zm1 = z0 + h * 0.70, z1 + h * 0.70
    zt0, zt1 = z0 + h, z1 + h
    c = ((p0[0] + p1[0]) * 0.5, (p0[1] + p1[1]) * 0.5, (z0 + z1) * 0.5 + h * 0.5)
    mb.face([(a0[0], a0[1], zb0), (a1[0], a1[1], zb1), (a1[0], a1[1], zm1), (a0[0], a0[1], zm0)], CONC_L, away=c)
    mb.face([(b1[0], b1[1], zb1), (b0[0], b0[1], zb0), (b0[0], b0[1], zm0), (b1[0], b1[1], zm1)], CONC_L, away=c)
    mb.face([(a0[0], a0[1], zm0), (a1[0], a1[1], zm1), (a1[0], a1[1], zt1), (a0[0], a0[1], zt0)], top_col, away=c)
    mb.face([(b1[0], b1[1], zm1), (b0[0], b0[1], zm0), (b0[0], b0[1], zt0), (b1[0], b1[1], zt1)], top_col, away=c)
    mb.face([(a0[0], a0[1], zt0), (a1[0], a1[1], zt1), (b1[0], b1[1], zt1), (b0[0], b0[1], zt0)], top_col, away=c)

def add_catch_fence_seg(fmb, p0, p1, z0, z1, wall_h=1.65, fence_h=2.9, add_post=True):
    """Authentic FIA debris catch-fencing on top of the outer safety wall: steel posts + horizontal tension cables!"""
    dx, dy = p1[0] - p0[0], p1[1] - p0[1]
    l = math.hypot(dx, dy)
    if l < 0.05:
        return
    nx, ny = (-dy / l), (dx / l)  # inward normal
    # Vertical steel post at p0
    if add_post:
        fmb.box(p0[0] - 0.07, p0[0] + 0.07, p0[1] - 0.07, p0[1] + 0.07, z0 + wall_h - 0.1, z0 + wall_h + fence_h, METAL_D, bottom=False, bevel=0)
    # 4 horizontal tension cables + top rail between p0 and p1
    for frac, thick in ((0.24, 0.04), (0.50, 0.04), (0.76, 0.04), (1.0, 0.08)):
        za = z0 + wall_h + fence_h * frac
        zb = z1 + wall_h + fence_h * frac
        ox, oy = nx * thick, ny * thick
        fmb.face([(p0[0] - ox, p0[1] - oy, za - thick), (p1[0] - ox, p1[1] - oy, zb - thick),
                  (p1[0] - ox, p1[1] - oy, zb + thick), (p0[0] - ox, p0[1] - oy, za + thick)], METAL_L, hint=(-nx, -ny, 0))
        fmb.face([(p1[0] + ox, p1[1] + oy, zb - thick), (p0[0] + ox, p0[1] + oy, za - thick),
                  (p0[0] + ox, p0[1] + oy, za + thick), (p1[0] + ox, p1[1] + oy, zb + thick)], METAL_L, hint=(nx, ny, 0))

# ---------------------------------------------------------------- 3D Terrain (Carved Under Road/Gravel!) + FIA Circuit + Tall Walls & Catch-Fence
def build_terrain_and_circuit():
    # Helper: gently depress grass under road/kerb/gravel so ZERO grass pokes through kerbs, while ROAD_ kerb bridges smoothly!
    def grass_z(x, y):
        z = terrain_z(x, y)
        if -90.0 <= x <= 96.0 and -28.0 <= y <= 50.0:
            return z - 0.14
        d = track_dist(x, y)
        carve = 0.18 * (1.0 - smoothstep(TRACK_HALF_W + 3.5, TRACK_HALF_W + 12.0, d))
        return z - 0.04 - carve

    # 1. High-res 3D Terrain Heightfield (6 m grid for silky smooth hillside transitions)
    g = Ground()
    step = 6.0
    xs = [-210.0 + i * step for i in range(71)]
    ys = [-114.0 + j * step for j in range(47)]
    for i in range(len(xs) - 1):
        for j in range(len(ys) - 1):
            x0, x1 = xs[i], xs[i + 1]
            y0, y1 = ys[j], ys[j + 1]
            g.face([(x0, y0, grass_z(x0, y0)), (x1, y0, grass_z(x1, y0)),
                    (x1, y1, grass_z(x1, y1)), (x0, y1, grass_z(x0, y1))])
    g.build("ROAD_LobbyTerrain__Grass")

    # Outer valley hills (out to 390 m)
    go = Ground()
    oxs = [-390.0 + i * 24.0 for i in range(34)]
    oys = [-290.0 + j * 24.0 for j in range(31)]
    for i in range(len(oxs) - 1):
        for j in range(len(oys) - 1):
            x0, x1 = oxs[i], oxs[i + 1]
            y0, y1 = oys[j], oys[j + 1]
            cx, cy = (x0 + x1) * 0.5, (y0 + y1) * 0.5
            if -206.0 < cx < 206.0 and -110.0 < cy < 158.0:
                continue
            go.face([(x0, y0, terrain_z(x0, y0) - 0.08), (x1, y0, terrain_z(x1, y0) - 0.08),
                     (x1, y1, terrain_z(x1, y1) - 0.08), (x0, y1, terrain_z(x0, y1) - 0.08)])
    go.build("DECO_LobbyOutside__Grass")

    # 2. FIA Circuit Asphalt + Kerbs + Wide Gravel Run-Off Traps + Tall Outer Wall + Catch-Fencing!
    tr = Ground()
    gravel = Ground()
    kerb_mb = MB()
    paint_mb = MB()
    wall_mb = MB()
    fence_mb = MB()
    n = len(TRACK_PTS)

    outer_wall_pts = []
    for i in range(n):
        p0 = TRACK_PTS[i]
        p1 = TRACK_PTS[(i + 1) % n]
        p_prev = TRACK_PTS[(i - 1) % n]
        p_next = TRACK_PTS[(i + 2) % n]
        n0 = normal_at(p_prev, p1)
        n1 = normal_at(p0, p_next)
        w = TRACK_HALF_W

        l0 = (p0[0] + n0[0] * w, p0[1] + n0[1] * w)   # inner edge (toward paddock)
        r0 = (p0[0] - n0[0] * w, p0[1] - n0[1] * w)   # outer edge (toward run-off & perimeter wall)
        l1 = (p1[0] + n1[0] * w, p1[1] + n1[1] * w)
        r1 = (p1[0] - n1[0] * w, p1[1] - n1[1] * w)

        # Smooth drivable asphalt deck (0.10 m above terrain_z, seamlessly bridged to grass/gravel by ROAD_ kerbs!)
        z_off = 0.10
        zc0 = terrain_z(p0[0], p0[1]) + z_off
        zc1 = terrain_z(p1[0], p1[1]) + z_off
        zl0 = max(zc0, terrain_z(l0[0], l0[1]) + z_off) * 0.65 + zc0 * 0.35
        zr0 = max(zc0, terrain_z(r0[0], r0[1]) + z_off) * 0.65 + zc0 * 0.35
        zl1 = max(zc1, terrain_z(l1[0], l1[1]) + z_off) * 0.65 + zc1 * 0.35
        zr1 = max(zc1, terrain_z(r1[0], r1[1]) + z_off) * 0.65 + zc1 * 0.35
        tr.face([(r0[0], r0[1], zr0), (p0[0], p0[1], zc0), (p1[0], p1[1], zc1), (r1[0], r1[1], zr1)])
        tr.face([(p0[0], p0[1], zc0), (l0[0], l0[1], zl0), (l1[0], l1[1], zl1), (p1[0], p1[1], zc1)])

        # Wide open Pit Entry & Pit Exit openings along the north side of the South Main Straight!
        in_pit_open = (-94.0 < p0[0] < 92.0 and -42.0 < p0[1] < -24.0)
        for sgn, (e0, e1, ze0, ze1) in ((1, (l0, l1, zl0, zl1)), (-1, (r0, r1, zr0, zr1))):
            if in_pit_open and sgn > 0:
                continue
            wi0 = (e0[0] - sgn * n0[0] * 0.32, e0[1] - sgn * n0[1] * 0.32)
            wi1 = (e1[0] - sgn * n1[0] * 0.32, e1[1] - sgn * n1[1] * 0.32)
            paint_mb.face([(wi0[0], wi0[1], ze0 + 0.015), (e0[0], e0[1], ze0 + 0.015),
                           (e1[0], e1[1], ze1 + 0.015), (wi1[0], wi1[1], ze1 + 0.015)], WHITE, hint=(0, 0, 1))
            # Gentle 1.8 m wide drivable ROAD_ kerb ramp staying cleanly ABOVE grass & gravel (zero z-clip, zero lip!)
            k0 = (e0[0] + sgn * n0[0] * 1.80, e0[1] + sgn * n0[1] * 1.80)
            k1 = (e1[0] + sgn * n1[0] * 1.80, e1[1] + sgn * n1[1] * 1.80)
            col = RED if (i % 2 == 0) else WHITE
            zk0 = terrain_z(k0[0], k0[1]) + 0.03
            zk1 = terrain_z(k1[0], k1[1]) + 0.03
            kerb_mb.face([(e0[0], e0[1], ze0 + 0.014), (k0[0], k0[1], zk0),
                          (k1[0], k1[1], zk1), (e1[0], e1[1], ze1 + 0.014)], col, hint=(0, 0, 1))
            # Outer lip skirt from kerb outer edge smoothly down into grass_z (makes climbing back from grass 100% seamless!)
            s0 = (e0[0] + sgn * n0[0] * 2.50, e0[1] + sgn * n0[1] * 2.50)
            s1 = (e1[0] + sgn * n1[0] * 2.50, e1[1] + sgn * n1[1] * 2.50)
            kerb_mb.face([(k0[0], k0[1], zk0), (s0[0], s0[1], grass_z(s0[0], s0[1]) - 0.02),
                          (s1[0], s1[1], grass_z(s1[0], s1[1]) - 0.02), (k1[0], k1[1], zk1)], CONC_L, hint=(0, 0, 1))

        # Wide FIA Gravel Run-Off Traps spanning cleanly from the kerb to the outer perimeter wall!
        rw0, rw1 = RUNOFF_W[i], RUNOFF_W[(i + 1) % n]
        ow0 = (p0[0] - n0[0] * (w + rw0), p0[1] - n0[1] * (w + rw0))
        ow1 = (p1[0] - n1[0] * (w + rw1), p1[1] - n1[1] * (w + rw1))
        outer_wall_pts.append(ow0)
        if rw0 > 11.5 or rw1 > 11.5:
            gi0 = (p0[0] - n0[0] * (w + 1.50), p0[1] - n0[1] * (w + 1.50))
            gi1 = (p1[0] - n1[0] * (w + 1.50), p1[1] - n1[1] * (w + 1.50))
            go0 = (p0[0] - n0[0] * (w + rw0 + 0.4), p0[1] - n0[1] * (w + rw0 + 0.4))
            go1 = (p1[0] - n1[0] * (w + rw1 + 0.4), p1[1] - n1[1] * (w + rw1 + 0.4))
            gravel.face([(gi0[0], gi0[1], terrain_z(gi0[0], gi0[1]) + 0.02),
                         (go0[0], go0[1], terrain_z(go0[0], go0[1]) + 0.01),
                         (go1[0], go1[1], terrain_z(go1[0], go1[1]) + 0.01),
                         (gi1[0], gi1[1], terrain_z(gi1[0], gi1[1]) + 0.02)])

    # ONE continuous tall outer perimeter safety wall + FIA debris catch-fencing enclosing the ENTIRE Motorpark!
    for i in range(n):
        a = outer_wall_pts[i]
        b = outer_wall_pts[(i + 1) % n]
        za, zb = terrain_z(a[0], a[1]), terrain_z(b[0], b[1])
        top_col = RED if ((i // 2) % 2 == 0) else WHITE
        add_barrier_seg(wall_mb, a, b, za, zb, h=1.65, thick=0.65, top_col=top_col)
        add_catch_fence_seg(fence_mb, a, b, za, zb, wall_h=1.65, fence_h=2.9, add_post=(i % 2 == 0))

    # Compact Pit Wall (x = -26..+26 at y = -25.2) -> leaves HUGE 18 m wide Pit Lane + 50 m wide Pit Exit & Entry!
    for k in range(8):
        xa = -24.0 + k * 6.0
        xb = xa + 6.0
        add_barrier_seg(wall_mb, (xa, -25.2), (xb, -25.2), 0.08, 0.08, h=1.15, thick=0.50, top_col=WHITE if k % 2 == 0 else RED)

    tr.build("ROAD_LobbyCircuit__Asphalt")
    gravel.build("ROAD_LobbyRunoff__Gravel")
    build(kerb_mb, "ROAD_LobbyCircuitKerbs")
    build(wall_mb, "SOLID_LobbyPerimeterWall")
    build(fence_mb, "DECO_LobbyCatchFence")

    # 3. Massive Wide Central Paddock & Pit Lane Apron (extends seamlessly under the Pit Straight: ZERO green trench gap!)
    g = Ground()
    g.rect(-104.0, 102.0, -34.0, 14.0, 0.09)
    g.build("ROAD_LobbyPaddock__Concrete")

    # 4. Dedicated Drift Park Pad inside the Central Paddock!
    g = Ground()
    g.rect(DRIFT_PAD[0], DRIFT_PAD[1], DRIFT_PAD[2], DRIFT_PAD[3], 0.10)
    g.build("ROAD_LobbyDriftPark__AsphaltWorn")

    # 5. Open-Air Car Exhibition Plaza Tile Floor
    g = Ground()
    g.rect(SHOW_X0, SHOW_X1, SHOW_Y0, SHOW_Y1, SHOW_Z + 0.06)
    g.build("ROAD_LobbyShowroomFloor__ShowroomTile")

    # 6. Start/Finish Line, Grid Boxes, Crystal-Clear Pit Exit / Entry Markings & Drift Park Twin-Donut Rings
    for r in range(2):
        for k in range(15):
            x0 = -14.8 + r * 0.8
            y0 = -41.5 + k * 1.0
            col = WHITE if (r + k) % 2 == 0 else BLACK
            quad(paint_mb, x0, x0 + 0.8, y0, y0 + 1.0, col, z=0.125)
    for i in range(8):
        gx = -22.0 - (i // 2) * 6.0 - (i % 2) * 2.5
        gy = -30.5 if (i % 2 == 0) else -37.5
        quad(paint_mb, gx, gx + 0.30, gy - 1.4, gy + 1.4, WHITE, z=0.122)
        quad(paint_mb, gx - 3.0, gx + 0.30, gy - 1.4, gy - 1.15, WHITE, z=0.122)
        quad(paint_mb, gx - 3.0, gx + 0.30, gy + 1.15, gy + 1.4, WHITE, z=0.122)

    # Wide Pit Lane center guide line + BOLD GREEN/YELLOW PIT EXIT MERGE CHEVRONS!
    strip(paint_mb, [(-78.0, -18.5), (32.0, -18.5)], 0.24, YEL2, z=0.115, dash=(3.5, 2.2))
    strip(paint_mb, [(28.0, -18.5), (66.0, -28.0)], 0.30, GREEN_GO, z=0.120, dash=(2.8, 1.5))
    for (ax, ay) in ((32.0, -19.5), (42.0, -22.0), (52.0, -24.5)):
        paint_mb.face([(ax, ay + 1.5, 0.122), (ax + 2.8, ay - 0.6, 0.122), (ax - 0.6, ay - 1.7, 0.122)], GREEN_GO, hint=(0, 0, 1))
    strip(paint_mb, [(-76.0, -28.0), (-34.0, -18.5)], 0.28, YEL2, z=0.120, dash=(2.8, 1.5))
    for (ax, ay) in ((-66.0, -25.8), (-54.0, -23.0), (-42.0, -20.2)):
        paint_mb.face([(ax, ay - 1.5, 0.122), (ax + 2.8, ay + 0.6, 0.122), (ax - 0.6, ay + 1.7, 0.122)], YEL2, hint=(0, 0, 1))

    # Garage bay safety yellow-black band
    for k in range(int((GX1 - GX0) / 0.8)):
        x = GX0 + 0.2 + k * 0.8
        if x + 0.4 < GX1:
            quad(paint_mb, x, x + 0.4, G_Y0 - 0.9, G_Y0 - 0.45, YEL if k % 2 == 0 else BLACK, z=0.115)
    for ax in (25.0, 28.0):
        paint_mb.face([(ax, -3.6, 0.118), (ax + 1.8, -2.0, 0.118), (ax, -0.4, 0.118)], YEL2, hint=(0, 0, 1))
    for (sx, sy) in ((59.0, 8.0), (59.0, 30.0)):
        sr = 7.8
        for r, w, dash, col in ((sr + 3.0, 0.22, None, WHITE), (sr - 3.0, 0.20, None, WHITE), (sr, 0.16, (1.3, 1.1), YEL2)):
            strip(paint_mb, [(sx + r * math.cos(2 * math.pi * k / 64), sy + r * math.sin(2 * math.pi * k / 64)) for k in range(65)], w, col, z=0.125, dash=dash)
        for k in range(32):
            a0, a1 = 2 * math.pi * k / 32, 2 * math.pi * (k + 1) / 32
            kr0, kr1 = sr + 3.1, sr + 3.85
            col = RED if k % 2 == 0 else WHITE
            paint_mb.face([(sx + kr0 * math.cos(a0), sy + kr0 * math.sin(a0), 0.125), (sx + kr1 * math.cos(a0), sy + kr1 * math.sin(a0), 0.125),
                           (sx + kr1 * math.cos(a1), sy + kr1 * math.sin(a1), 0.125), (sx + kr0 * math.cos(a1), sy + kr0 * math.sin(a1), 0.125)], col, hint=(0, 0, 1))
    build(paint_mb, "DECO_LobbyPaint")

    # Sleek Pass-Through PIT EXIT Overhead Gantry with bright glowing green exit lights!
    pg = MB()
    px_g = 28.0
    for py_g in (-24.5, -12.5):
        pg.box(px_g - 0.25, px_g + 0.25, py_g - 0.25, py_g + 0.25, 0.18, 5.6, METAL_D, bottom=False)
    pg.box(px_g - 0.35, px_g + 0.35, -24.8, -12.2, 5.2, 6.4, BLACK)
    build(pg, "DECO_LobbyPitExitGantry")
    pgg = MB()
    for py_g in (-22.5, -18.5, -14.5):
        pgg.box(px_g - 0.40, px_g + 0.40, py_g - 0.6, py_g + 0.6, 5.3, 5.65, GREEN_GO, bevel=0)
    build(pgg, "DECO_LobbyGlow_pitexit")

# ---------------------------------------------------------------- Open-Air Car Exhibition Plaza (Showroom)
def build_showroom():
    x0, x1, y0, y1 = SHOW_X0, SHOW_X1, SHOW_Y0, SHOW_Y1
    fz = SHOW_Z + 0.14
    mb = MB()
    for (a, b, c, d) in ((x0, x1, y0, y0 + 0.12), (x0, x1, y1 - 0.12, y1), (x0, x0 + 0.12, y0, y1), (x1 - 0.12, x1, y0, y1)):
        mb.box(a, b, c, d, 0.16, fz + 0.04, CONC_L, bottom=False, bevel=0)
    H = 5.4
    for x in (x0 + 0.6, x1 - 0.6):
        mb.box(x - 0.22, x + 0.22, y0 + 0.2, y0 + 0.64, fz, H, METAL_D, bottom=False)
    mb.box(x0 + 0.2, x1 - 0.2, y0 + 0.15, y0 + 0.7, H - 0.3, H + 1.15, BLACK)
    mb.box(x0 + 0.2, x1 - 0.2, y0 + 0.10, y0 + 0.16, H - 0.35, H - 0.24, "22e6ff", bevel=0)
    mb.box(x0 + 2.0, x1 - 2.0, y1 - 0.5, y1 - 0.1, fz, fz + 1.4, "29292e", top=METAL_L, bottom=False)
    build(mb, "DECO_LobbyShowroomFrame")

    mb = MB()
    slots = []
    podium_h = 0.48
    for row_y in (-3.0, 5.5):
        for x in (-63.5, -55.0, -46.5, -38.0):
            lathe(mb, x, row_y,
                  [(fz + podium_h, 2.75), (fz + podium_h - 0.04, 2.85), (fz + 0.24, 2.95), (fz + 0.22, 3.25), (fz, 3.35)],
                  ["e6e6ea", "3a3c41", "29292e", "3a3c41"], n=28, cap_top="e6e6ea")
            slots.append((x, row_y))
    build(mb, "ROAD_LobbyShowroomPlatforms")

    glow = MB()
    for (x, y) in slots:
        n = 28
        for k in range(n):
            a0, a1 = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n
            glow.face([(x + 2.86 * math.cos(a0), y + 2.86 * math.sin(a0), fz + 0.26), (x + 2.88 * math.cos(a0), y + 2.88 * math.sin(a0), fz + 0.26),
                       (x + 2.88 * math.cos(a1), y + 2.88 * math.sin(a1), fz + 0.44), (x + 2.86 * math.cos(a1), y + 2.86 * math.sin(a1), fz + 0.44)],
                      "22e6ff", away=(x, y, fz + 0.35))
    ex, ey = (SHOW_CUT[0] + SHOW_CUT[1]) / 2, -13.0
    n = 40
    for k in range(n):
        a0, a1 = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n
        glow.face([(ex + 2.2 * math.cos(a0), ey + 2.2 * math.sin(a0), 0.21), (ex + 2.55 * math.cos(a0), ey + 2.55 * math.sin(a0), 0.21),
                   (ex + 2.55 * math.cos(a1), ey + 2.55 * math.sin(a1), 0.21), (ex + 2.2 * math.cos(a1), ey + 2.2 * math.sin(a1), 0.21)], "22e6ff", hint=(0, 0, 1))
    for k in range(3):
        y = ey - 0.9 + k * 0.8
        glow.face([(ex - 0.8, y, 0.215), (ex, y + 0.6, 0.215), (ex + 0.8, y, 0.215), (ex + 0.8, y + 0.25, 0.215), (ex, y + 0.85, 0.215), (ex - 0.8, y + 0.25, 0.215)], "22e6ff", hint=(0, 0, 1))
    build(glow, "DECO_LobbyGlow_showroom")

    for i, (x, y) in enumerate(slots, 1):
        mk("MK_SHOWROOM_SLOT_%d" % i, (x, y, fz + podium_h), face_dir_deg(0.35, -1.0), parent=ROOT)
        mk("MK_SHOWROOM_LIGHT_%d" % i, (x, y - 1.2, 5.2), parent=ROOT)
    mk("MK_SHOWROOM_ENTRY", (ex, ey, 0.18), face_dir_deg(0, 1), scale=(2.5, 2.5, 1.0), parent=ROOT)
    mk("MK_SHOWROOM_EXIT", (ex + 8.0, -18.5, 0.20), face_dir_deg(1, 0), parent=ROOT)
    mk("MK_SHOWROOM_VIEW", ((x0 + x1) / 2, y0 + 1.5, 3.0), parent=ROOT)

    extra = MB()
    for (px, py) in ((-77.0, -3.0), (-77.0, 5.5)):
        lathe(extra, px, py, [(0.62, 2.7), (0.56, 2.85), (0.16, 3.1)], ["e6e6ea", "3a3c41"], n=24, cap_top="e6e6ea")
        prop("parkedcar", px, py, (0.4, -1.0), z=0.64)
    build(extra, "ROAD_LobbyExtraPodiums")

# ---------------------------------------------------------------- Pit Garages & Tire Change Bay
def build_garage_shell():
    mb = MB()
    x0, x1, T = G_C[0] - G_HX, G_C[0] + G_HX, SHELL_T
    for (a0, a1, b0, b1) in ((x0 - T, x1 + T, G_Y1, G_Y1 + T), (x0 - T, x0, G_Y0, G_Y1), (x1, x1 + T, G_Y0, G_Y1)):
        mb.box(a0, a1, b0, b1, 0.16, 3.4, BRICK, bottom=False)
        mb.box(a0, a1, b0, b1, 3.4, G_H + 0.05, METAL, bottom=False)
    build(mb, "SOLID_LobbyGarageShell")
    mb = MB()
    mb.box(x0 - T - 0.3, x1 + T + 0.3, G_Y0 - 0.6, G_Y1 + T + 0.3, G_H + 0.05, G_H + 0.4, ROOF)
    for (a0, a1, b0, b1) in ((x0 - T - 0.3, x1 + T + 0.3, G_Y0 - 0.6, G_Y0 - 0.3), (x0 - T - 0.3, x1 + T + 0.3, G_Y1 + T, G_Y1 + T + 0.3),
                             (x0 - T - 0.3, x0 - T, G_Y0 - 0.6, G_Y1 + T + 0.3), (x1 + T, x1 + T + 0.3, G_Y0 - 0.6, G_Y1 + T + 0.3)):
        mb.box(a0, a1, b0, b1, G_H + 0.4, G_H + 1.0, TRIM, bottom=False)
    build(mb, "ROAD_LobbyGarageRoof")
    mb = MB()
    for k in range(int((x1 - x0 + 2 * T) / 0.9)):
        x = x0 - T + 0.6 + k * 0.9
        mb.box(x - 0.05, x + 0.05, G_Y1 + T, G_Y1 + T + 0.06, 3.5, G_H, METAL_L, bottom=False, bevel=0)
    for (ux, uy) in ((G_C[0] - 6.0, G_C[1] + 3.0), (G_C[0] + 5.0, G_C[1] + 1.5)):
        mb.box(ux - 1.4, ux + 1.4, uy - 1.0, uy + 1.0, G_H + 0.4, G_H + 1.7, METAL_L)
        lathe(mb, ux, uy, [(G_H + 1.75, 0.65), (G_H + 1.7, 0.7)], [METAL_D], n=12, cap_top=METAL_D)
    build(mb, "DECO_LobbyGarageShellTrim")
    mb = MB()
    fy = G_Y0 - 0.25
    mb.box(x0 - T - 0.3, x1 + T + 0.3, fy - 0.35, fy, G_H - 0.9, G_H + 2.2, BLACK)
    mb.box(x0 - T - 0.3, x1 + T + 0.3, fy - 0.4, fy - 0.33, G_H - 1.0, G_H - 0.88, YEL, bevel=0)
    build(mb, "SOLID_LobbyFascia")

def build_tire_bay():
    x0, x1, y0, y1 = TIRE_BAY
    cx, cy = (x0 + x1) * 0.5, (y0 + y1) * 0.5
    H = 4.9
    deco = MB()
    for x in (x0 + 0.4, x1 - 0.4):
        for y in (y0 + 0.4, y1 - 0.4):
            deco.box(x - 0.22, x + 0.22, y - 0.22, y + 0.22, 0.18, H, METAL_D, bottom=False)
    deco.box(x0 - 0.6, x1 + 0.6, y0 - 0.6, y1 + 0.6, H, H + 0.55, BLACK, top=ROOF)
    deco.box(x0 - 0.65, x1 + 0.65, y0 - 0.65, y1 + 0.65, H - 0.05, H + 0.08, "f2268c", top=ROOF, bevel=0)
    build(deco, "DECO_LobbyTireBay")
    glow = MB()
    n = 40
    for k in range(n):
        a0, a1 = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n
        glow.face([(cx + 3.4 * math.cos(a0), cy + 3.4 * math.sin(a0), 0.21), (cx + 3.9 * math.cos(a0), cy + 3.9 * math.sin(a0), 0.21),
                   (cx + 3.9 * math.cos(a1), cy + 3.9 * math.sin(a1), 0.21), (cx + 3.4 * math.cos(a1), cy + 3.4 * math.sin(a1), 0.21)], "f2268c", hint=(0, 0, 1))
    glow.box(x0 + 1.2, x1 - 1.2, cy - 0.25, cy + 0.25, H - 0.08, H - 0.02, "ffe9a8", bevel=0)
    build(glow, "DECO_LobbyGlow_tirebay")
    mk("MK_TIRE_BAY", (cx, cy, 0.18), face_dir_deg(1, 0), scale=(4.2, 4.2, 1.0), parent=ROOT)
    prop("g_rack", x0 + 1.4, y1 - 1.2, (0, -1), z=0.18)
    prop("g_rack", x1 - 1.4, y1 - 1.2, (0, -1), z=0.18)
    prop("g_chest", cx, y1 - 1.2, (0, -1), z=0.18)
    prop("g_jack", x0 + 2.2, cy + 2.6, (1, 0), z=0.18)
    prop("g_jack", x1 - 2.2, cy + 2.6, (-1, 0), z=0.18)
    prop("tirestack", x0 + 1.3, y0 + 1.2, z=0.18)
    prop("tirestack", x1 - 1.3, y0 + 1.2, z=0.18)

# ---------------------------------------------------------------- Car Bowling (north infield, before the grandstand)
# A polished lane run up to from the paddock's north edge, gutters either side, ten giant pins (BRK_pin_: rolling
# capsules, networked; the lobby's LobbyBowling stands them up again) and a padded back wall to stop them.
BOWL = (-22.0, -10.0, 14.0, 50.0)                     # lane x0, x1, the run-up end y0, the back wall y1
BOWL_HEAD_Y = 39.0                                    # the head pin
BOWL_Z = 0.11

def build_bowling():
    x0, x1, y0, y1 = BOWL
    cx = (x0 + x1) * 0.5
    g = Ground()
    g.rect(x0 + 0.9, x1 - 0.9, y0, y1 - 0.6, BOWL_Z)
    g.build("ROAD_LobbyBowlingLane__ShowroomTile")
    g = Ground()
    g.rect(x0, x0 + 0.9, y0, y1 - 0.6, BOWL_Z - 0.07)
    g.rect(x1 - 0.9, x1, y0, y1 - 0.6, BOWL_Z - 0.07)
    g.build("ROAD_LobbyBowlingGutter__Concrete")

    # Markings: the foul line, the aiming arrows, a spot under every pin, the name on the run-up.
    paint = MB()
    pz = BOWL_Z + 0.012
    quad(paint, x0 + 0.9, x1 - 0.9, y0 + 3.0, y0 + 3.35, RED, z=pz)
    for k in range(-3, 4):
        ax, ay = cx + k * 1.3, y0 + 12.0 + abs(k) * 0.9
        paint.face([(ax - 0.32, ay - 0.6, pz), (ax + 0.32, ay - 0.6, pz), (ax, ay + 0.7, pz)], BLUE if k else RED, hint=(0, 0, 1))
    pins = []
    for row in range(4):
        for i in range(row + 1):
            pins.append((cx + (i - row * 0.5) * 1.8, BOWL_HEAD_Y + row * 1.56))
    for (px, py) in pins:
        paint.face([(px + 0.42 * math.cos(2 * math.pi * k / 12), py + 0.42 * math.sin(2 * math.pi * k / 12), pz) for k in range(12)], BLACK, hint=(0, 0, 1))
    build(paint, "DECO_LobbyBowlingPaint")

    # The pins: 2.2 m tall, white with two red bands, standing on their spots (origin at the foot).
    profile = [(0.0, 0.22), (0.12, 0.30), (0.45, 0.39), (0.75, 0.40), (1.02, 0.34), (1.26, 0.22), (1.40, 0.18), (1.48, 0.18),
               (1.56, 0.185), (1.66, 0.21), (1.88, 0.235), (2.04, 0.20), (2.14, 0.12), (2.20, 0.0)]
    colors = [WHITE] * 7 + [RED, WHITE, RED] + [WHITE] * 3
    for k, (px, py) in enumerate(pins, 1):
        mb = MB()
        lathe(mb, 0.0, 0.0, profile, colors, n=14, cap_top=WHITE)
        build(mb, "BRK_pin_%02d" % k, loc=(px, py, BOWL_Z))
    mk("MK_BOWLING", (cx, BOWL_HEAD_Y + 2.3, BOWL_Z), face_dir_deg(0, 1), parent=ROOT)

    # The pit: a padded back wall and low side walls round the pin deck, so the pins stay to be stood up again.
    walls = MB()
    walls.box(x0 - 0.6, x1 + 0.6, y1 - 0.6, y1 + 0.2, BOWL_Z - 0.2, 1.9, BLACK, top=YEL2)
    for (a, b) in ((x0 - 0.6, x0 - 0.1), (x1 + 0.1, x1 + 0.6)):
        walls.box(a, b, BOWL_HEAD_Y - 4.0, y1 - 0.6, BOWL_Z - 0.2, 1.1, CONC_L, top=RED)
    build(walls, "SOLID_LobbyBowlingPit")
    brnd = random.Random(1010)   # its own: the rest of the map's random layout stays as it was
    for (sx, f) in ((x0 - 2.6, (1, 0)), (x1 + 2.6, (-1, 0))):
        for y in (24.0, 30.0, 36.0, 42.0):
            prop(brnd.choice(("spectator_cheer", "spectator_stand")), sx, y + brnd.uniform(-1.0, 1.0), f)
    prop("floodlight", x0 - 2.0, y1 - 1.5, (1, -1))
    prop("floodlight", x1 + 2.0, y1 - 1.5, (-1, -1))

def build_bunting_and_bounds():
    bnt = MB()
    pennant_colors = (RED, YEL2, BLUE, WHITE, "ff8a1f", "22e6ff")
    def bunting_line(a, b, z_end=8.2, sag=1.0, step=1.6):
        l = math.hypot(b[0] - a[0], b[1] - a[1])
        n = max(4, int(l / step))
        ux, uy = (b[0] - a[0]) / l, (b[1] - a[1]) / l
        nx, ny = -uy * 0.03, ux * 0.03
        for i in range(n):
            t0, t1 = i / n, (i + 1) / n
            tm = (t0 + t1) * 0.5
            x0, y0 = a[0] + (b[0] - a[0]) * t0, a[1] + (b[1] - a[1]) * t0
            x1, y1 = a[0] + (b[0] - a[0]) * t1, a[1] + (b[1] - a[1]) * t1
            xm, ym = a[0] + (b[0] - a[0]) * tm, a[1] + (b[1] - a[1]) * tm
            z0 = z_end - sag * 4.0 * t0 * (1.0 - t0)
            z1 = z_end - sag * 4.0 * t1 * (1.0 - t1)
            zm = z_end - sag * 4.0 * tm * (1.0 - tm) - 0.72
            col = pennant_colors[i % len(pennant_colors)]
            bnt.face([(x0, y0, z0), (x1, y1, z1), (xm, ym, zm)], col, hint=(nx, ny, 0))
            bnt.face([(x1 + nx, y1 + ny, z1), (x0 + nx, y0 + ny, z0), (xm + nx, ym + ny, zm)], col, hint=(-nx, -ny, 0))
    for x in (-70.0, -34.0, -2.0, 26.0):
        bunting_line((x, -12.0), (x, -42.0))
    build(bnt, "DECO_LobbyBunting")

    col = MB()
    E = PLAY_X
    def wall(a, b, H=28.0):
        l = math.hypot(b[0] - a[0], b[1] - a[1])
        ux, uy = (b[0] - a[0]) / l, (b[1] - a[1]) / l
        nx, ny = -uy * 0.2, ux * 0.2
        pts = [(a[0] - nx, a[1] - ny), (b[0] - nx, b[1] - ny), (b[0] + nx, b[1] + ny), (a[0] + nx, a[1] + ny)]
        bot = [(p[0], p[1], -2.0) for p in pts]
        top = [(p[0], p[1], H) for p in pts]
        c = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, H / 2)
        col.face(top, BLACK, away=c)
        col.face(bot, BLACK, away=c)
        for i in range(4):
            j = (i + 1) % 4
            col.face([bot[i], bot[j], top[j], top[i]], BLACK, away=c)
    for (a, b) in (((-E, PLAY_S), (E, PLAY_S)), ((-E, PLAY_N), (E, PLAY_N)), ((-E, PLAY_S), (-E, PLAY_N)), ((E, PLAY_S), (E, PLAY_N))):
        wall(a, b, H=28.0)
    build(col, "COL_LobbyBounds")
    lid = MB()
    lid.box(-E - 1, E + 1, PLAY_S - 1, PLAY_N + 1, 28.0, 28.4, BLACK, bevel=0)
    build(lid, "COL_LobbyLid")

# ---------------------------------------------------------------- Lush Grass Details on 3D Terrain
def tuft(mb, x, y, z, h, col):
    for b in range(6):
        a = rnd.uniform(0, 2 * math.pi)
        lean = rnd.uniform(0.14, 0.40) * h
        w = 0.065 + rnd.random() * 0.035
        bx, by = x + math.cos(a) * 0.08, y + math.sin(a) * 0.08
        px, py = -math.sin(a) * w, math.cos(a) * w
        top = (bx + math.cos(a) * lean, by + math.sin(a) * lean, z + h * rnd.uniform(0.65, 1.0))
        c = col if rnd.random() > 0.12 else rnd.choice(TUFT_DRY)
        ox, oy = math.cos(a) * 0.004, math.sin(a) * 0.004
        mb.face([(bx - px, by - py, z - 0.05), (bx + px, by + py, z - 0.05), top], c, hint=(math.cos(a), math.sin(a), 0.35))
        mb.face([(bx + px - ox, by + py - oy, z - 0.05), (bx - px - ox, by - py - oy, z - 0.05), (top[0] - ox, top[1] - oy, top[2])], c, hint=(-math.cos(a), -math.sin(a), 0.35))

def build_tufts():
    chunks = {}
    count = 0
    def is_grass(x, y):
        if -96.0 <= x <= 96.0 and -29.0 <= y <= 50.0:
            return False
        if track_dist(x, y) < TRACK_HALF_W + 14.0:
            return False
        return True

    def cluster(cx, cy, n=5, spread=1.4, h_lo=0.18, h_hi=0.40):
        nonlocal count
        if not is_grass(cx, cy):
            return
        key = (int((cx + 400) // 60), int((cy + 400) // 60))
        if key not in chunks:
            chunks[key] = MB()
        for _ in range(n):
            tx, ty = cx + rnd.gauss(0, spread), cy + rnd.gauss(0, spread)
            if not is_grass(tx, ty):
                continue
            tuft(chunks[key], tx, ty, terrain_z(tx, ty) - 0.06, rnd.uniform(h_lo, h_hi), rnd.choice(TUFT_GREENS))
            count += 1

    for _ in range(420):
        cluster(rnd.uniform(-180.0, 180.0), rnd.uniform(-75.0, 138.0), n=5, spread=1.4)
    for k, mb in chunks.items():
        build(mb, "DECO_LobbyTufts_%d_%d" % k)
    INFO["tufts"] = count

# ---------------------------------------------------------------- Markers, Generously Spaced Spawns, Props & Spectators
def build_markers():
    mk("MK_LOBBY_CENTER", (0, 0, 0), parent=ROOT)
    mk("MK_WORKSHOP", (G_C[0], G_C[1], 0.18), face_dir_deg(0, -1), parent=ROOT)

    # 8 Generously spaced spawn points — ZERO back-to-back stacking or garage-pillar collisions!
    # Spawns 1-4: clean front of the 4 Garage bays facing South out onto the wide 18 m Pit Lane
    # Spawns 5-8: staggered along the wide Pit Lane apron facing East straight toward the Pit Exit!
    spawn_poses = [
        (G_C[0] - 7.5, -7.8, face_dir_deg(0, -1)),
        (G_C[0] - 2.5, -7.8, face_dir_deg(0, -1)),
        (G_C[0] + 2.5, -7.8, face_dir_deg(0, -1)),
        (G_C[0] + 7.5, -7.8, face_dir_deg(0, -1)),
        (-28.0, -17.5, face_dir_deg(1, 0)),
        (-16.0, -17.5, face_dir_deg(1, 0)),
        (-4.0, -17.5, face_dir_deg(1, 0)),
        (8.0, -17.5, face_dir_deg(1, 0)),
    ]
    for idx, (sx, sy, srot) in enumerate(spawn_poses, 1):
        mk("MK_LOBBY_SPAWN_%d" % idx, (sx, sy, 0.22), srot, parent=ROOT)

    # Inside Pit Garage: workbenches, tire racks, jacks, drums
    gx, gy = G_C
    ry = gy + 7.1
    for dx, (a, b) in zip((-6.9, -2.3, 2.3, 6.9), (("g_chest", "g_bottles"), ("g_rack", "g_cab"), ("g_chest", "oildrum"), ("g_cab", "g_rack"))):
        prop(a, gx + dx - 1.15, ry, (0, -1), z=0.18)
        prop(b, gx + dx + 1.15, ry, (0, -1), z=0.18)
    prop("g_jack", gx - 4.6, gy + 5.6, (1, 0), z=0.18)
    prop("g_jack", gx + 4.6, gy + 5.6, (-1, 0), z=0.18)
    prop("g_tarp", gx - 11.2, gy - 3.5, (0, -1), z=0.18)
    prop("g_rack", GX0 + 1.0, G_Y0 - 1.6, (1, 0), z=0.18)
    prop("tirestack", GX1 - 1.2, G_Y0 - 1.3, z=0.18)

    # ---- Circuit Pass-Through Arches, Apex Chevrons & Tire Barriers
    prop("festivalarch", -14.0, -34.0, (1, 0), z=0.20)    # Start/Finish Arch!
    prop("festivalarch", 0.0, 74.0, (1, 0))               # North Back-Straight Arch!
    prop("festivalarch", 156.0, 4.0, (0, 1))              # East Hairpin Arch!
    prop("festivalarch", -156.0, -4.0, (0, -1))           # West Bowl Arch!
    for (x, y, f) in ((174.0, 4.0, (-1, 0)), (120.0, 144.0, (0, -1)), (-120.0, 144.0, (0, -1)), (-174.0, -4.0, (1, 0))):
        prop("racechevron", x, y, f)
    for (x, y, f) in ((171.0, -2.0, (-1, 0)), (171.0, 10.0, (-1, 0)),
                      (-171.0, -10.0, (1, 0)), (-171.0, 2.0, (1, 0))):
        prop("tirebarrier", x, y, f)

    # ---- Trackside Grandstands, Service Tents & Cheering Spectators
    prop("grandstand", -42.0, -60.0, (0, 1))
    prop("grandstand", -6.0, -60.0, (0, 1))
    prop("grandstand", 34.0, -60.0, (0, 1))
    prop("eventdisplay", 14.0, -56.0, (0, 1))
    for x in (-48.0, -44.0, -38.0, -12.0, -8.0, -2.0, 28.0, 32.0, 38.0):
        prop(rnd.choice(("spectator_cheer", "spectator_stand")), x, -54.0, (0, 1))
    for (x, y, f) in ((-74.0, -60.0, (0, 1)), (68.0, -60.0, (0, 1)),
                      (-106.0, 46.0, (-1, 0)), (-108.0, 86.0, (-1, 0.4)),
                      (108.0, 78.0, (1, 0.3)), (108.0, 38.0, (1, 0))):
        prop("servicetent", x, y, f)
        prop("g_chest", x + 2.6, y + 1.2, f)
        prop("tirestack", x - 2.6, y + 1.2)
    prop("grandstand", -16.0, 56.0, (0, 1))
    prop("grandstand", -104.0, 66.0, (-1, 0))
    prop("grandstand", 108.0, 60.0, (1, 0))
    prop("eventdisplay", 12.0, 58.0, (0, 1))
    for (x, y) in ((-76.0, -46.0), (-26.0, -46.0), (24.0, -46.0), (74.0, -46.0),
                   (-48.0, 58.0), (36.0, 58.0), (-96.0, 18.0), (100.0, 18.0)):
        prop("flagbanner", x, y, (0, 1))

    # ---- Dedicated Drift Park inside the Central Paddock!
    for (sx, sy) in ((59.0, 8.0), (59.0, 30.0)):
        prop("tirestack_big", sx, sy, z=0.19)
        prop("flagbanner", sx, sy, (-1, 0), z=0.19)
        for k in range(6):
            a = 2 * math.pi * k / 6
            prop("cone", sx + 2.9 * math.cos(a), sy + 2.9 * math.sin(a), z=0.19)
    for y in (0.0, 14.0, 26.0, 40.0):
        prop("sponsorbarrier", 86.5, y, (-1, 0), z=0.19)
        prop("flagbanner", 32.0, y, (1, 0), z=0.19)
    prop("eventdisplay", 59.0, 44.5, (0, -1), z=0.19)
    for (x, y, f) in ((33.0, 43.0, (1, -1)), (86.0, 43.0, (-1, -1)), (86.0, -8.0, (-1, 1)), (-84.0, -14.0, (1, 1))):
        prop("floodlight", x, y, f)
    for (x, y, f) in ((40.0, 40.0, (0, -1)), (78.0, 40.0, (0, -1)), (42.0, -6.0, (0, -1)), (-85.0, 3.0, (0.4, -1.0))):
        prop("parkedcar", x, y, f, z=0.22)

    # ---- Lush Pine / Spruce / Alder Forest & Boulders outside the outer perimeter wall + infield trees
    for _ in range(250):
        ang = rnd.uniform(0, 2 * math.pi)
        rad = rnd.uniform(175.0, 270.0)
        x = rad * math.cos(ang) * 1.12
        y = rad * math.sin(ang) * 0.85 + 22.0
        if track_dist(x, y) < TRACK_HALF_W + 30.0:
            continue
        if -165.0 < x < 165.0 and -58.0 < y < 130.0:
            continue
        prop(rnd.choice(("tree_pine", "tree_pine", "tree_spruce", "tree_alder")), x, y)
    for (x, y) in ((-54.0, 40.0), (-74.0, 46.0), (-36.0, 48.0), (14.0, 42.0), (114.0, 14.0), (-110.0, 16.0)):
        prop(rnd.choice(("tree_pine", "tree_alder")), x, y)
    for _ in range(44):
        ang = rnd.uniform(0, 2 * math.pi)
        rad = rnd.uniform(195.0, 260.0)
        prop("boulder", rad * math.cos(ang), rad * math.sin(ang) + 22.0)

    # ---- Decals: Skid marks on Drift Park & Circuit braking zones, Oil in Pit Apron
    for (sx, sy) in ((59.0, 8.0), (59.0, 30.0)):
        for _ in range(9):
            a = rnd.uniform(0, 360)
            r = rnd.uniform(6.2, 9.8)
            decal("Skid", sx + r * math.cos(math.radians(a)), sy + r * math.sin(math.radians(a)), 2.2, rnd.uniform(5, 8), a, z=0.22)
    for (x, y, a) in ((128.0, -28.0, 12), (154.0, 0.0, 82), (120.0, 120.0, 155), (-116.0, 120.0, -140), (-152.0, -8.0, -78)):
        decal("Skid", x, y, 2.4, 8.5, a)
    for (x, y) in ((-18.0, -9.0), (-8.0, -8.5), (14.0, -4.0), (19.0, -2.0)):
        decal("Oil", x, y, 1.6, 2.0, rnd.uniform(0, 360), z=0.22)

# ---------------------------------------------------------------- export & checks
def export_fbx(path):
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in bpy.data.objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                             use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='AUTO')

def check():
    problems = []
    names = [o.name for o in bpy.data.objects]
    if len([n for n in names if n.startswith("MK_LOBBY_SPAWN_")]) != 8:
        problems.append("not 8 spawns")
    if len([n for n in names if n.startswith("MK_SHOWROOM_SLOT_")]) != 8:
        problems.append("not 8 showroom slots")
    if "MK_TIRE_BAY" not in names:
        problems.append("missing MK_TIRE_BAY")
    for o in bpy.data.objects:
        if o.type == "MESH" and o.name.split("_")[0] not in ("ROAD", "SOLID", "COL", "DECO", "BRK", "GATE", "SPIN"):
            problems.append("unprefixed " + o.name)
    return problems

def main():
    global ROOT
    L.new_scene()
    ROOT = mk("LOBBY_motors", (0, 0, 0), display="PLAIN_AXES", size=3.0)
    build_terrain_and_circuit()
    build_showroom()
    build_garage_shell()
    build_tire_bay()
    build_bowling()
    build_bunting_and_bounds()
    build_tufts()
    build_markers()
    assert not L._P["new"], "palette untouched"
    bpy.context.view_layer.update()
    per, total = L.stats()
    problems = check()
    report = dict(fbx=OUT_FBX, tris_total=total, objects=len(per), per_object=per, props=INFO["props"], decals=INFO["decals"],
                  tufts=INFO["tufts"], problems=problems)
    os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND, compress=False)
    json.dump(report, open(OUT_REPORT, "w"), indent=1)
    if problems:
        raise RuntimeError("LobbyGarage: " + "; ".join(problems))
    export_fbx(OUT_FBX)
    print("EXPORTED", OUT_FBX, os.path.getsize(OUT_FBX), "TRIS", total, "OBJECTS", len(per), "PROPS", sum(INFO["props"].values()),
          "DECALS", INFO["decals"], "TUFTS", INFO["tufts"])

main()
