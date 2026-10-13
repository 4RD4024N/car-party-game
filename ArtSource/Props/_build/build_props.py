
# Props (LootBag, RaceGatePillar, RaceGateBanner, TrafficCone, Crate, Tree_A, Tree_B)
# Run: blender --background --python build_props.py
# Every prop: single DECO_ object, origin at the centre of its base, Z up, scale 1, metres, palette colours only.
# Output: ArtSource/Props/Props.blend and Assets/_Game/Art/Props/<Name>.fbx (one FBX per prop).
import sys, math, json, os
import bpy
from mathutils import Vector
BASE = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game"
sys.path.insert(0, BASE + r"\ArtSource\Arenas\_build")
import arena_lib as L
from arena_lib import MB

OUT_BLEND = BASE + r"\ArtSource\Props\Props.blend"
OUT_DIR = BASE + r"\Assets\_Game\Art\Props"

def ring(n, r, z, rot=0.0, cx=0.0, cy=0.0):
    return [(cx + r * math.cos(rot + 2 * math.pi * i / n), cy + r * math.sin(rot + 2 * math.pi * i / n), z) for i in range(n)]

def band(mb, r0, r1, colors, n_ok=True):
    """side surface between two rings (outward normals)"""
    n = len(r0)
    cx = sum(p[0] for p in r0) / n; cy = sum(p[1] for p in r0) / n
    for i in range(n):
        j = (i + 1) % n
        q = [r0[i], r0[j], r1[j], r1[i]]
        zc = sum(p[2] for p in q) / 4
        mb.face(q, colors[i % len(colors)] if isinstance(colors, (list, tuple)) else colors, away=(cx, cy, zc))

def cap(mb, rg, color, up):
    mb.face(rg, color, hint=(0, 0, 1 if up else -1))

def prism_bands(mb, x0, x1, y0, y1, bands):
    """closed box made of stacked colour bands: no internal faces, front/back/ends are plain per band"""
    zt = bands[-1][1]; zb = bands[0][0]
    cz = (zb + zt) / 2.0; c = ((x0 + x1) / 2, (y0 + y1) / 2, cz)
    for (za, zz, col) in bands:
        mb.face([(x0, y0, za), (x1, y0, za), (x1, y0, zz), (x0, y0, zz)], col, away=c)
        mb.face([(x0, y1, za), (x1, y1, za), (x1, y1, zz), (x0, y1, zz)], col, away=c)
        mb.face([(x0, y0, za), (x0, y1, za), (x0, y1, zz), (x0, y0, zz)], col, away=c)
        mb.face([(x1, y0, za), (x1, y1, za), (x1, y1, zz), (x1, y0, zz)], col, away=c)
    mb.face([(x0, y0, zb), (x1, y0, zb), (x1, y1, zb), (x0, y1, zb)], bands[0][2], away=c)
    mb.face([(x0, y0, zt), (x1, y0, zt), (x1, y1, zt), (x0, y1, zt)], bands[-1][2], away=c)

def sphere(mb, c, r, nseg, nlat, colfn):
    pts = []
    for k in range(nlat + 1):
        a = math.pi * k / nlat
        pts.append([(c[0] + r * math.sin(a) * math.cos(2 * math.pi * i / nseg), c[1] + r * math.sin(a) * math.sin(2 * math.pi * i / nseg), c[2] + r * math.cos(a)) for i in range(nseg)])
    for k in range(nlat):
        for i in range(nseg):
            j = (i + 1) % nseg
            if k == 0:
                q = [(c[0], c[1], c[2] + r), pts[1][j], pts[1][i]]
            elif k == nlat - 1:
                q = [pts[k][i], pts[k][j], (c[0], c[1], c[2] - r)]
            else:
                q = [pts[k][i], pts[k][j], pts[k + 1][j], pts[k + 1][i]]
            mb.face(q, colfn(k, i), away=c)

def extrude_poly(mb, poly_xz, y_back, y_front, color, front_dir):
    """vertical glyph prism: poly in the XZ plane, front face at y_front (front_dir = -1 faces -Y). No back face (it sits on a surface)."""
    P_f = [(x, y_front, z) for (x, z) in poly_xz]
    mb.face(P_f, color, hint=(0, front_dir, 0))
    m = len(poly_xz)
    cen = (sum(p[0] for p in poly_xz) / m, (y_back + y_front) / 2, sum(p[1] for p in poly_xz) / m)
    for i in range(m):
        j = (i + 1) % m
        a, b = poly_xz[i], poly_xz[j]
        mb.face([(a[0], y_back, a[1]), (b[0], y_back, b[1]), (b[0], y_front, b[1]), (a[0], y_front, a[1])], color, away=cen)

# ------------------------------------------------------------------ props
def loot_bag():
    GOLD, SHADE, ROPE = "f5cc1a", "c99a12", "734d29"
    mb = MB()
    N = 8
    rot = math.radians(22.5)                  # flat facets face +-X/+-Y
    R = 0.55 / math.cos(math.radians(22.5))   # apothem 0.55 -> 1.10 m wide
    profile = [(0.00, 0.80, SHADE), (0.28, 1.00, SHADE), (0.34, 1.00, GOLD), (0.80, 1.00, GOLD), (0.98, 0.55, GOLD), (1.08, 0.40, SHADE)]
    rings = [ring(N, R * s * (1.0), z, rot) for (z, s, _) in profile]
    # fix the neck: the rope sits on the narrow part
    for k in range(len(rings) - 1):
        band(mb, rings[k], rings[k + 1], profile[k][2] if k < 2 else profile[k][2])
    cap(mb, rings[0], SHADE, up=False)
    # rope: slightly fatter than the neck (3.5 cm), closed by thin annuli so nothing is coplanar
    zr0, zr1 = 1.08, 1.20
    neck = R * 0.40
    rope_r = neck + 0.035
    n_in0 = ring(N, neck, zr0, rot); n_in1 = ring(N, neck * 0.92, zr1, rot)
    # neck continues from the last profile ring up to the top of the rope
    band(mb, rings[-1], n_in1, SHADE)
    r_out0 = ring(N, rope_r, zr0 + 0.0, rot); r_out1 = ring(N, rope_r, zr1, rot)
    band(mb, r_out0, r_out1, ROPE)
    mb.face_ring = None
    # annulus bottom (down) and top (up) of the rope
    for i in range(N):
        j = (i + 1) % N
        mb.face([n_in0[i], n_in0[j], r_out0[j], r_out0[i]], ROPE, hint=(0, 0, -1))
        mb.face([n_in1[i], n_in1[j], ring(N, rope_r, zr1, rot)[j], ring(N, rope_r, zr1, rot)[i]], ROPE, hint=(0, 0, 1))
    # gathered, flaring top
    t0 = ring(N, neck * 0.92, zr1 + 0.02, rot)
    t1 = ring(N, R * 0.62, 1.40, rot)
    band(mb, ring(N, neck * 0.92, zr1, rot), t0, SHADE)
    band(mb, t0, t1, GOLD)
    inner = ring(N, R * 0.44, 1.34, rot)
    for i in range(N):
        j = (i + 1) % N
        mb.face([t1[i], t1[j], inner[j], inner[i]], SHADE, hint=(0, 0, 1))
    cap(mb, inner, "6e4a10", up=True)
    # embossed "$" on the -Y facet (vertical wall z 0.28..0.80, flat plane y = -0.55)
    w, h, t = 0.26, 0.40, 0.058
    a, b = -w / 2, w / 2
    m0, m1 = h / 2 - t / 2, h / 2 + t / 2
    S = [(a, 0), (b, 0), (b, m1), (a + t, m1), (a + t, h - t), (b, h - t), (b, h), (a, h), (a, m0), (b - t, m0), (b - t, t), (a, t)]
    z0 = 0.34
    S = [(x, z + z0) for (x, z) in S]
    extrude_poly(mb, S, -0.55, -0.55 - 0.03, "c99a12", -1)
    extrude_poly(mb, [(-0.026, z0 + h), (0.026, z0 + h), (0.026, z0 + h + 0.06), (-0.026, z0 + h + 0.06)], -0.55, -0.55 - 0.03, "c99a12", -1)
    extrude_poly(mb, [(-0.026, z0 - 0.06), (0.026, z0 - 0.06), (0.026, z0), (-0.026, z0)], -0.55, -0.55 - 0.03, "c99a12", -1)
    return mb

def pillar():
    RED, WHITE, CONC = "d62828", "f2f2ed", "9a9a94"
    mb = MB()
    mb.box(-0.5, 0.5, -0.5, 0.5, 0.0, 0.25, CONC)
    mb.box(-0.4, 0.4, -0.4, 0.4, 0.25, 0.45, "8a8a85", bottom=False)
    N = 12
    z = 0.45
    k = 0
    zs = [0.45 + 0.5 * i for i in range(10)] + [5.0]
    zs = sorted(set(round(v, 4) for v in zs))
    rings = [ring(N, 0.30, v, math.radians(15)) for v in zs]
    for i in range(len(rings) - 1):
        band(mb, rings[i], rings[i + 1], RED if i % 2 == 0 else WHITE)
    cap(mb, rings[-1], WHITE, up=True)
    return mb

def banner():
    mb = MB()
    prism_bands(mb, -0.5, 0.5, -0.2, 0.2, [(0.0, 0.12, "333339"), (0.12, 1.04, "f2f2ed"), (1.04, 1.2, "d62828")])
    return mb

def cone():
    OR, WH, BK = "f2801a", "f2f2ed", "1f1f24"
    mb = MB()
    mb.box(-0.21, 0.21, -0.21, 0.21, 0.0, 0.04, BK)
    N = 12
    def r_at(z):
        return 0.15 - (z - 0.04) * (0.125 / 0.66)
    zs = [0.04, 0.20, 0.30, 0.38, 0.48, 0.70]
    cols = [OR, WH, OR, WH, OR]
    rings = [ring(N, r_at(z), z, math.radians(15)) for z in zs]
    for i in range(len(rings) - 1):
        band(mb, rings[i], rings[i + 1], cols[i])
    cap(mb, rings[-1], OR, up=True)
    return mb

def crate():
    CORE, FR = "6e4330", "9a5a3c"
    mb = MB()
    mb.box(-0.47, 0.47, -0.47, 0.47, 0.03, 0.97, CORE)
    for sx in (-1, 1):
        for sy in (-1, 1):
            x0, x1 = (0.38, 0.5) if sx > 0 else (-0.5, -0.38)
            y0, y1 = (0.38, 0.5) if sy > 0 else (-0.5, -0.38)
            mb.box(x0, x1, y0, y1, 0.0, 1.0, FR)
    # rim bars between the posts (top and bottom), along X and along Y
    for (z0, z1) in ((0.0, 0.12), (0.88, 1.0)):
        for sy in (-1, 1):
            y0, y1 = (0.38, 0.5) if sy > 0 else (-0.5, -0.38)
            mb.box(-0.38, 0.38, y0, y1, z0, z1, FR)
        for sx in (-1, 1):
            x0, x1 = (0.38, 0.5) if sx > 0 else (-0.5, -0.38)
            mb.box(x0, x1, -0.38, 0.38, z0, z1, FR)
    # mid slats on all four sides (sunk 3 cm into the core so nothing is coplanar)
    for sx in (-1, 1):
        x0, x1 = (0.44, 0.5) if sx > 0 else (-0.5, -0.44)
        mb.box(x0, x1, -0.38, 0.38, 0.44, 0.56, FR)
    for sy in (-1, 1):
        y0, y1 = (0.44, 0.5) if sy > 0 else (-0.5, -0.44)
        mb.box(-0.38, 0.38, y0, y1, 0.44, 0.56, FR)
    return mb

def tree_a():
    TR, LI, DK = "734d29", "6ead4d", "579940"
    mb = MB()
    N = 8
    t = [ring(N, 0.30, 0.0), ring(N, 0.26, 1.2), ring(N, 0.20, 3.3)]
    for i in range(2):
        band(mb, t[i], t[i + 1], TR)
    cap(mb, t[0], TR, up=False)
    cap(mb, t[-1], TR, up=True)
    sphere(mb, (0, 0, 4.35), 1.65, 10, 6, lambda k, i: (LI if (k < 2 or (k == 2 and i % 2 == 0)) else DK))
    return mb

def tree_b():
    TR, LI, DK = "734d29", "6ead4d", "579940"
    mb = MB()
    N = 10
    t = [ring(N, 0.30, 0.0), ring(N, 0.20, 1.9)]
    band(mb, t[0], t[1], TR)
    cap(mb, t[0], TR, up=False)
    cap(mb, t[1], TR, up=True)
    layers = [(1.15, 1.95, 3.55, DK), (2.35, 1.55, 4.80, LI), (3.55, 1.15, 6.00, DK)]
    for (zb, r, zt, col) in layers:
        rb = ring(N, r, zb, math.radians(18))
        cap(mb, rb, col, up=False)
        for i in range(N):
            j = (i + 1) % N
            mb.face([rb[i], rb[j], (0, 0, zt)], col if (i % 2 == 0) else (LI if col == DK else DK), away=(0, 0, (zb + zt) / 2))
    return mb

PROPS = [("LootBag", loot_bag, 0.0), ("RaceGatePillar", pillar, 3.0), ("RaceGateBanner", banner, 6.0), ("TrafficCone", cone, 9.0), ("Crate", crate, 12.0), ("Tree_A", tree_a, 16.0), ("Tree_B", tree_b, 22.0)]

def export_one(ob):
    keep = ob.location.copy()
    ob.location = (0, 0, 0)
    bpy.context.view_layer.update()
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    path = os.path.join(OUT_DIR, ob.name[5:] + ".fbx")
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH'}, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                             axis_forward='-Z', axis_up='Y', bake_space_transform=True, use_mesh_modifiers=True, mesh_smooth_type='FACE',
                             add_leaf_bones=False, bake_anim=False, path_mode='AUTO')
    ob.location = keep
    return path

if __name__ == "__main__":
    L.new_scene()
    INFO = {}
    objs = []
    for name, fn, x in PROPS:
        mb = fn()
        ob = mb.build("DECO_" + name, loc=(x, 0, 0))
        objs.append(ob)
    bpy.context.view_layer.update()
    for ob in objs:
        vs = [v.co for v in ob.data.vertices]
        bb = [(min(c[i] for c in vs), max(c[i] for c in vs)) for i in range(3)]
        tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
        INFO[ob.name[5:]] = {"size_xyz": [round(b - a, 4) for a, b in bb], "bbox": [[round(a, 4), round(b, 4)] for a, b in bb], "tris": tris, "origin": [round(c - (x if i == 0 else 0), 4) for i, c in enumerate(ob.location) for x in [PROPS[objs.index(ob)][2]]],
                             "scale": [round(c, 4) for c in ob.scale], "faces": len(ob.data.polygons)}
    new = L.finish(OUT_BLEND)
    paths = {}
    for ob in objs:
        paths[ob.name[5:]] = export_one(ob)
    INFO["_palette_new_cells"] = new
    INFO["_fbx"] = {k: os.path.getsize(v) for k, v in paths.items()}
    print("PROPS_INFO " + json.dumps(INFO))
