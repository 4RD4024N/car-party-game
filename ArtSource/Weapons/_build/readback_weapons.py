
# Reads the exported FBX files back. Raw FBX vertex data (file axes) + re-import with the exporter's axis settings.
import bpy, sys, os, json, math
from mathutils import Vector
from io_scene_fbx import parse_fbx
D = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\Assets\_Game\Art\Resources\Weapons"
OUT = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Weapons\_build\readback.json"
def raw_info(path):
    root, ver = parse_fbx.parse(path)
    gs = {}
    verts = None
    for e in root.elems:
        if e.id == b"GlobalSettings":
            for sub in e.elems:
                if sub.id == b"Properties70":
                    for p in sub.elems:
                        if p.props and p.props[0] in (b"UpAxis", b"UpAxisSign", b"FrontAxis", b"FrontAxisSign", b"CoordAxis", b"CoordAxisSign"):
                            gs[p.props[0].decode()] = p.props[4]
        if e.id == b"Objects":
            for g in e.elems:
                if g.id == b"Geometry":
                    for s in g.elems:
                        if s.id == b"Vertices":
                            verts = list(s.props[0])
    pts = [(verts[i], verts[i + 1], verts[i + 2]) for i in range(0, len(verts), 3)]
    return pts, gs
def ends(pts, ax, tol=0.05):
    lo = min(p[ax] for p in pts); hi = max(p[ax] for p in pts)
    o = [i for i in range(3) if i != ax]
    def rad(sel):
        return max(math.hypot(p[o[0]], p[o[1]]) for p in sel)
    return {"min": round(lo, 4), "max": round(hi, 4),
            "cross_radius_at_min_end": round(rad([p for p in pts if p[ax] < lo + tol]), 4),
            "cross_radius_at_max_end": round(rad([p for p in pts if p[ax] > hi - tol]), 4)}
res = {}
for name in ("Rocket", "HomingRocket"):
    path = os.path.join(D, name + ".fbx")
    pts, gs = raw_info(path)
    ext = [max(p[i] for p in pts) - min(p[i] for p in pts) for i in range(3)]
    ax = ext.index(max(ext))
    e = ends(pts, ax)
    nose_end = "max" if e["cross_radius_at_max_end"] < e["cross_radius_at_min_end"] else "min"
    raw = {"file_global_axes": gs, "long_axis": "XYZ"[ax], "extent": [round(x, 4) for x in ext], "ends": e, "nose_end": nose_end,
           "nose_axis_in_file": ("+" if nose_end == "max" else "-") + "XYZ"[ax]}
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    ob = [o for o in bpy.data.objects if o.type == "MESH"][0]
    vs = [ob.matrix_world @ v.co for v in ob.data.vertices]
    ext2 = [max(v[i] for v in vs) - min(v[i] for v in vs) for i in range(3)]
    ax2 = ext2.index(max(ext2))
    e2 = ends([tuple(v) for v in vs], ax2)
    ne2 = "max" if e2["cross_radius_at_max_end"] < e2["cross_radius_at_min_end"] else "min"
    res[name] = {"raw": raw, "reimport": {"long_axis": "XYZ"[ax2], "extent": [round(x, 4) for x in ext2], "ends": e2, "nose_axis": ("+" if ne2 == "max" else "-") + "XYZ"[ax2],
                                          "object_rot_deg": [round(math.degrees(a), 2) for a in ob.rotation_euler], "object_scale": [round(a, 4) for a in ob.scale]}}
# bbox / triangle check of all 15 files after re-import (Blender axes)
allb = {}
for fn in sorted(os.listdir(D)):
    if fn.endswith(".fbx"):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=os.path.join(D, fn))
        ms = [o for o in bpy.data.objects if o.type == "MESH"]
        vs = [o.matrix_world @ v.co for o in ms for v in o.data.vertices]
        allb[fn] = {"meshes": len(ms), "tris": sum(len(p.vertices) - 2 for o in ms for p in o.data.polygons),
                    "size": [round(max(v[i] for v in vs) - min(v[i] for v in vs), 4) for i in range(3)],
                    "centre": [round((max(v[i] for v in vs) + min(v[i] for v in vs)) / 2, 4) for i in range(3)]}
res["_all"] = allb
json.dump(res, open(OUT, "w", encoding="utf-8"))
print("READBACK_DONE")
