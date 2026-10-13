
import bpy, sys, json, os
from mathutils import Vector
from mathutils.bvhtree import BVHTree
car, d0, d1 = sys.argv[sys.argv.index("--") + 1:][:3]
def load(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    V, T = [], []
    for o in bpy.data.objects:
        if o.type != "MESH": continue
        off = len(V)
        V += [tuple(o.matrix_world @ v.co) for v in o.data.vertices]
        o.data.calc_loop_triangles()
        T += [tuple(i + off for i in t.vertices) for t in o.data.loop_triangles]
    return BVHTree.FromPolygons(V, T)
b0 = load(os.path.join(d0, car + ".fbx")); b1 = load(os.path.join(d1, car + ".fbx"))
bad = tot = 0
step = 0.04
ex = []
def cast(bv, o, d):
    h = bv.ray_cast(Vector(o), Vector(d))
    return None if h[0] is None else h[3]
for axis, (o_fn, d) in {"top": (lambda a, b: (a, b, 5.0), (0, 0, -1)), "front": (lambda a, b: (a, -6.0, b), (0, 1, 0)), "side": (lambda a, b: (-6.0, a, b), (1, 0, 0))}.items():
    ranges = {"top": ((-1.1, 1.1), (-2.0, 2.0)), "front": ((-1.1, 1.1), (0.0, 2.0)), "side": ((-2.0, 2.0), (0.0, 2.0))}[axis]
    a = ranges[0][0]
    while a < ranges[0][1]:
        b = ranges[1][0]
        while b < ranges[1][1]:
            o = o_fn(a, b)
            d0_ = cast(b0, o, d); d1_ = cast(b1, o, d)
            tot += 1
            if (d0_ is None) != (d1_ is None) or (d0_ is not None and abs(d0_ - d1_) > 0.003):
                bad += 1
                if len(ex) < 4: ex.append((axis, round(a, 2), round(b, 2), d0_, d1_))
            b += step
        a += step
print("CARCMP", car, tot, bad, json.dumps(ex))
