# top-down ray comparison between two states of a .blend.  usage: blender -b file --python raycmp.py -- out.json step
import bpy, sys, json, numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
a = sys.argv[sys.argv.index("--") + 1:]
out, step = a[0], float(a[1])
V, T, names = [], [], []
off = 0
tri_obj = []
for o in bpy.data.objects:
    if o.type != "MESH" or o.name.startswith(("COL_", "MK_")): continue
    me = o.data; me.calc_loop_triangles()
    if not len(me.loop_triangles): continue
    for v in me.vertices: V.append(tuple(o.matrix_world @ v.co))
    for t in me.loop_triangles: T.append(tuple(i + off for i in t.vertices)); tri_obj.append(len(names))
    names.append(o.name); off += len(me.vertices)
tree = BVHTree.FromPolygons(V, T)
xs = [v[0] for v, in [(V[i],) for i in range(len(V))]]
ys = [v[1] for v in V]
x0, x1, y0, y1 = min(xs), max(xs), min(ys), max(ys)
res = {}
x = x0 + step / 2
n = 0
while x < x1:
    y = y0 + step / 2
    while y < y1:
        h = tree.ray_cast(Vector((x, y, 500.0)), Vector((0, 0, -1)))
        if h[0] is not None:
            res["%.2f,%.2f" % (x, y)] = [round(h[0].z, 4), names[tri_obj[h[2]]]]
        y += step
    x += step
json.dump(res, open(out, "w"))
print("RAYCMP", len(res))
