# Writes a track's centre line (every ~8 m, road surface height) and its gate markers, in Blender coordinates, to
# ArtSource/Tracks/<Name>.path.json. Unity's builder maps it onto the imported FBX by matching the gates and hands the
# line to the bots (RaceTrackSet), so they follow the road instead of cutting across hairpins.
#   blender -b ArtSource/Tracks/<Name>.blend --python export_path.py -- <Name> <build module>
import sys, json, os, bpy
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
name, module = sys.argv[sys.argv.index("--") + 1:][:2]
gates = sorted((o for o in bpy.data.objects if o.name.startswith("MK_GATE_")), key=lambda o: o.name)
# Flat x, y, z lists (Unity's JsonUtility reads float arrays, not nested ones).
gate_points = [round(float(c), 3) for o in gates for c in o.matrix_world.translation]

tr = __import__(module).make_track()[0]
step = max(1, int(round(8.0 / tr.ds)))
path = [round(float(c), 3) for i in range(0, tr.N, step) for c in (tr.x[i], tr.y[i], tr.z[i])]

out = os.path.join(os.path.dirname(HERE), name + ".path.json")
with open(out, "w", encoding="utf-8") as f:
    json.dump({"gates": gate_points, "path": path}, f)
print("PATH", name, len(path) // 3, "points", len(gate_points) // 3, "gates ->", out)
