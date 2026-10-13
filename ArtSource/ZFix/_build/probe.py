
import bpy, json, sys
from mathutils import Vector
from mathutils.bvhtree import BVHTree
o = bpy.data.objects["DECO_ground"]
dg = bpy.context.evaluated_depsgraph_get()
bv = BVHTree.FromObject(o, dg)
h = bv.ray_cast(Vector((-337.5, -156.93, 500)), Vector((0, 0, -1)))
open(r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\ZFix\reports\coast_probe.txt", "a").write("%s z=%s\n" % (sys.argv[-1], h[0].z if h[0] else None))
