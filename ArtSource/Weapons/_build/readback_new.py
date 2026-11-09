
import bpy, os, json, math, sys
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\ZFix2\_build")
from io_scene_fbx import parse_fbx
D = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\Assets\_Game\Art\Resources\Weapons"
NAMES = ["Icon_Emp", "Mount_Emp", "Icon_Mystery"]
def raw_bbox(path):
    root, ver = parse_fbx.parse(path)
    verts = None; gs = {}
    for e in root.elems:
        if e.id == b"GlobalSettings":
            for sub in e.elems:
                if sub.id == b"Properties70":
                    for p in sub.elems:
                        if p.props and p.props[0] in (b"UpAxis", b"FrontAxis", b"CoordAxis"):
                            gs[p.props[0].decode()] = p.props[4]
        if e.id == b"Objects":
            for g in e.elems:
                if g.id == b"Geometry":
                    for s in g.elems:
                        if s.id == b"Vertices":
                            verts = list(s.props[0])
    pts = [(verts[i], verts[i+1], verts[i+2]) for i in range(0, len(verts), 3)]
    return [[round(min(p[i] for p in pts), 4), round(max(p[i] for p in pts), 4)] for i in range(3)], gs
import edgecount
res = {}
for n in NAMES:
    path = os.path.join(D, n + ".fbx")
    rb, gs = raw_bbox(path)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    ms = [o for o in bpy.data.objects if o.type == "MESH"]
    vs = [o.matrix_world @ v.co for o in ms for v in o.data.vertices]
    bb = [[round(min(v[i] for v in vs), 4), round(max(v[i] for v in vs), 4)] for i in range(3)]
    oe = {o.name: edgecount.count_obj(o) for o in ms}
    res[n] = {"raw_file_bbox_xyz": rb, "file_axes": gs, "reimport_blender_bbox_xyz": bb, "meshes": len(ms), "names": [o.name for o in ms], "scale": [round(c, 4) for o in ms for c in o.scale][:3],
              "tris": sum(len(p.vertices) - 2 for o in ms for p in o.data.polygons), "fbx_bytes": os.path.getsize(path), "open_edges_reimported": oe}
json.dump(res, open(r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Weapons\_build\new3_readback.json", "w", encoding="utf-8"))
print("RB_DONE")
