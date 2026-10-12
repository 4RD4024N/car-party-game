
import bpy, math
from mathutils import Vector
from mathutils.bvhtree import BVHTree

PREFIXES = ("ROAD_", "SOLID_", "COL_", "DECO_", "BRK_", "MK_", "ROT_", "ARENA_")

def build_trees(prefixes):
    bpy.context.view_layer.update()
    trees = {}
    for o in bpy.data.objects:
        if o.type != "MESH" or not any(o.name.startswith(p) for p in prefixes):
            continue
        mw = o.matrix_world
        me = o.data
        me.calc_loop_triangles()
        verts = [mw @ v.co for v in me.vertices]
        tris = [tuple(t.vertices) for t in me.loop_triangles]
        trees[o.name] = BVHTree.FromPolygons(verts, tris)
    return trees

def cast(trees, origin, direction, maxd=1000.0):
    best = None
    d = Vector(direction).normalized()
    for name, t in trees.items():
        loc, nor, idx, dist = t.ray_cast(Vector(origin), d, maxd)
        if loc is not None and (best is None or dist < best[0]):
            best = (dist, name, loc, nor)
    return best

def unprefixed():
    return [o.name for o in bpy.data.objects if not o.name.startswith(PREFIXES)]
