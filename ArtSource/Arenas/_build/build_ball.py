
# Football (truncated icosahedron): 12 black pentagons + 20 white hexagons, projected on a sphere.
# Seams are real geometry: every panel is a slightly raised cap with a short wall; the gaps between the
# panels are a sunken dark network. No overlapping / coplanar layers anywhere.
# Run: blender --background --python build_ball.py
import sys, math, json
import bpy
from mathutils import Vector
BUILD = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Arenas\_build"
sys.path.insert(0, BUILD)
import arena_lib as L
from arena_lib import MB

L.new_scene()
WHITE, BLACK, SEAM = "f2f2ed", "1f1f24", "3a3a40"
RADIUS = 1.5          # collider radius used by Unity: the mesh bounding box is exactly 2*RADIUS
GAP = 0.06            # total seam width (m)
DEPTH = 0.025         # seam depth (m)
K = 2                 # segments per panel edge
RING = 0.55           # inner ring scale of the panel tessellation
H = GAP / 2.0
RT = math.sqrt(RADIUS ** 2 + H ** 2)   # radius of the panel tops -> extents on the 2-fold axes are exactly RADIUS
RB = RT - DEPTH

phi = (1 + 5 ** 0.5) / 2
ICO = []
for a in (-1, 1):
    for b in (-phi, phi):
        ICO.append(Vector((0, a, b)))
        ICO.append(Vector((a, b, 0)))
        ICO.append(Vector((b, 0, a)))
NV = len(ICO)
edges = [(i, j) for i in range(NV) for j in range(i + 1, NV) if abs((ICO[i] - ICO[j]).length - 2.0) < 1e-6]
adj = {i: [] for i in range(NV)}
for i, j in edges:
    adj[i].append(j); adj[j].append(i)
tris = [(i, j, k) for (i, j) in edges for k in adj[i] if k > j and k in adj[j]]
assert len(ICO) == 12 and len(edges) == 30 and len(tris) == 20, (len(edges), len(tris))

def cut(u, v):
    return ICO[u] + (ICO[v] - ICO[u]) / 3.0

faces = []   # dict(kind, pts)
for (a, b, c) in tris:
    pts = [cut(a, b), cut(b, a), cut(b, c), cut(c, b), cut(c, a), cut(a, c)]
    faces.append({"kind": "H", "pts": pts})
for v in range(NV):
    axis = ICO[v].normalized()
    t0 = Vector((0, 0, 1)) if abs(axis.z) < 0.9 else Vector((1, 0, 0))
    e1 = (t0 - axis * t0.dot(axis)).normalized()
    e2 = axis.cross(e1)
    nb = sorted(adj[v], key=lambda w: math.atan2((ICO[w] - ICO[v]).dot(e2), (ICO[w] - ICO[v]).dot(e1)))
    faces.append({"kind": "P", "pts": [cut(v, w) for w in nb]})
for f in faces:
    f["pts"] = [p.normalized() for p in f["pts"]]
    cen = sum(f["pts"], Vector()).normalized()
    n = (f["pts"][1] - f["pts"][0]).cross(f["pts"][2] - f["pts"][1])
    if n.dot(cen) < 0:
        f["pts"].reverse()
    f["c"] = cen
assert sum(1 for f in faces if f["kind"] == "H") == 20 and sum(1 for f in faces if f["kind"] == "P") == 12

def vkey(p):
    return (round(p.x, 5), round(p.y, 5), round(p.z, 5))

def build_panel(f):
    c = f["c"]
    t0 = Vector((0, 0, 1)) if abs(c.z) < 0.9 else Vector((1, 0, 0))
    u = (t0 - c * t0.dot(c)).normalized()
    v = c.cross(u)
    pts = f["pts"]
    n = len(pts)
    P2 = []
    for p in pts:
        q = p / p.dot(c) - c
        P2.append((q.dot(u) * RT, q.dot(v) * RT))
    # inset by H (miter)
    ins = []
    for i in range(n):
        p0, p1, p2 = P2[i - 1], P2[i], P2[(i + 1) % n]
        d0 = Vector((p1[0] - p0[0], p1[1] - p0[1])).normalized()
        d1 = Vector((p2[0] - p1[0], p2[1] - p1[1])).normalized()
        n0, n1 = Vector((-d0.y, d0.x)), Vector((-d1.y, d1.x))
        m = (n0 + n1) / (1.0 + n0.dot(n1))
        ins.append((p1[0] + m.x * H, p1[1] + m.y * H))
    def to3(x, y, rad):
        w = (c * RT + u * x + v * y).normalized()
        return w * rad
    bnd2 = []
    for i in range(n):
        a, b = ins[i], ins[(i + 1) % n]
        for t in range(K):
            s = t / K
            bnd2.append((a[0] + (b[0] - a[0]) * s, a[1] + (b[1] - a[1]) * s))
    f["top"] = [to3(x, y, RT) for (x, y) in bnd2]
    f["bot"] = [to3(x, y, RB) for (x, y) in bnd2]
    f["ring"] = [to3(x * RING, y * RING, RT) for (x, y) in bnd2]
    f["ctop"] = c * RT

for f in faces:
    build_panel(f)

mb = MB()
tri_top = 0
for f in faces:
    col = BLACK if f["kind"] == "P" else WHITE
    top, ring, bot, N = f["top"], f["ring"], f["bot"], len(f["top"])
    for j in range(N):
        k = (j + 1) % N
        mb.face([f["ctop"], ring[j], ring[k]], col, away=(0, 0, 0))
        mb.face([ring[j], ring[k], top[k], top[j]], col, away=(0, 0, 0))
        mb.face([top[j], top[k], bot[k], bot[j]], SEAM, away=f["ctop"])           # wall
# sunken seam network: ladders along every edge + one triangle per original vertex
edge_map = {}
for fi, f in enumerate(faces):
    n = len(f["pts"])
    for i in range(n):
        a, b = vkey(f["pts"][i]), vkey(f["pts"][(i + 1) % n])
        idx = [(i * K + t) % (n * K) for t in range(K + 1)]
        edge_map.setdefault(frozenset((a, b)), []).append((fi, a, idx))
nladder = 0
for key, lst in edge_map.items():
    assert len(lst) == 2, len(lst)
    (f1, a1, i1), (f2, a2, i2) = lst
    p1 = [faces[f1]["bot"][m] for m in i1]
    p2 = [faces[f2]["bot"][m] for m in i2][::-1]
    for t in range(K):
        mb.face([p1[t], p1[t + 1], p2[t + 1], p2[t]], SEAM, away=(0, 0, 0))
        nladder += 1
corner_map = {}
for fi, f in enumerate(faces):
    n = len(f["pts"])
    for i in range(n):
        corner_map.setdefault(vkey(f["pts"][i]), []).append(f["bot"][i * K])
assert len(corner_map) == 60 and all(len(v) == 3 for v in corner_map.values())
for key, three in corner_map.items():
    mb.face(three, SEAM, away=(0, 0, 0))

ob = mb.build("DECO_ball")
me = ob.data
# smooth shading: radial normals on caps and seam floor, flat normals on the thin seam walls
for p in me.polygons:
    p.use_smooth = True
cn = []
for p in me.polygons:
    cen = p.center
    radial_dot = abs(p.normal.dot(cen.normalized()))
    for li in p.loop_indices:
        if radial_dot > 0.5:
            cn.append(tuple(me.vertices[me.loops[li].vertex_index].co.normalized()))
        else:
            cn.append(tuple(p.normal))
normals_ok = True
try:
    me.normals_split_custom_set(cn)
except Exception as e:
    normals_ok = str(e)
me.update()
# make the bounding box exactly 2*RADIUS on all three axes (uniform scale of the mesh data; object scale stays 1)
ext = max(abs(v.co[i]) for v in me.vertices for i in range(3))
fac = RADIUS / ext
for v in me.vertices:
    v.co = v.co * fac
me.update()
bpy.context.view_layer.update()

# ---- measurements
vs = [v.co for v in me.vertices]
bb = [(min(c[i] for c in vs), max(c[i] for c in vs)) for i in range(3)]
radii = [c.length for c in vs]
per, total = L.stats()
bad_out = sum(1 for p in me.polygons if p.normal.dot(p.center) <= 0)
INFO = {"tris": total, "polys": len(me.polygons), "verts": len(me.vertices), "bbox": [[round(a, 5), round(b, 5)] for a, b in bb],
        "diameter_xyz": [round(b - a, 5) for a, b in bb], "r_min": round(min(radii), 5), "r_max": round(max(radii), 5),
        "inward_facing_polys": bad_out, "custom_normals": normals_ok, "ladder_quads": nladder,
        "origin": [round(x, 6) for x in ob.location], "scale": [round(x, 6) for x in ob.scale], "rot": [round(x, 6) for x in ob.rotation_euler],
        "objects": [o.name for o in bpy.data.objects], "new_palette_cells": None}
INFO["new_palette_cells"] = L.finish(r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Arenas\FootballBall.blend")
print("BALL_INFO " + json.dumps(INFO))
