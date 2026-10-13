
import subprocess, bpy, os, shutil, json, math
root = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game"
BK = root + r"\ArtSource\ZFix\backup"
RP = root + r"\ArtSource\ZFix\reports"
BD = root + r"\ArtSource\ZFix\_build"
B = bpy.app.binary_path
os.makedirs(BK, exist_ok=True)
STAT = BD + r"\objstat.py"
def run(args, to=2400):
    r = subprocess.run([B, "--background"] + args, capture_output=True, text=True, timeout=to)
    return r.stdout + ("\nSTDERR:" + r.stderr[-800:] if r.returncode else "")
def pick(o):
    return [l[:2500] for l in o.splitlines() if l.startswith(("ZFIX", "ZSCAN", "RAYCMP", "Traceback", "STDERR")) or "Error" in l]
def pipeline(name, path, restore=True, step=0.5, save=True):
    b = BK + "\\" + name + ".blend"
    if not os.path.exists(b):
        shutil.copy2(path, b)
    elif restore:
        shutil.copy2(b, path)
    s0, s1 = BK + "\\" + name + "_stat0.json", BK + "\\" + name + "_stat1.json"
    r0, r1 = BK + "\\" + name + "_ray0.json", BK + "\\" + name + "_ray1.json"
    if not os.path.exists(RP + r"\%s_before_v5.json" % name):
        run([b, "--python", BD + r"\zscan_v5.py", "--", RP + r"\%s_before_v5.json" % name, "0.0299"])
    if not os.path.exists(r0):
        run([b, "--python", STAT, "--", s0]); run([b, "--python", BD + r"\raycmp.py", "--", r0, str(step)])
    o1 = run([path, "--python", BD + r"\zfix_v22.py", "--", RP + r"\%s_fix.json" % name] + (["--save"] if save else []))
    o2 = run([path, "--python", BD + r"\zscan_v5.py", "--", RP + r"\%s_after.json" % name, "0.0299"])
    run([path, "--python", STAT, "--", s1]); o3 = run([path, "--python", BD + r"\raycmp.py", "--", r1, str(step)])
    a = json.load(open(s0)); c = json.load(open(s1))
    ra = json.load(open(r0)); rc = json.load(open(r1))
    holes, cls, missing = [], 0, 0
    for k, (z, n) in ra.items():
        if k not in rc:
            missing += 1; continue
        z2, n2 = rc[k]
        if abs(z - z2) > 0.035:
            holes.append((k, z, z2, n, n2))
        elif n.split("_")[0] in ("ROAD",) and n2.split("_")[0] not in ("ROAD", "DECO"):
            cls += 1
    roadchg = {k: [a[k][:2], c[k][:2]] for k in a if k.startswith("ROAD_") and k in c and a[k] and c[k] and (a[k][2] != c[k][2] or a[k][3] != c[k][3])}
    return {"fix": pick(o1), "scan": pick(o2), "ray": pick(o3), "removed": [k for k in a if k not in c], "added": [k for k in c if k not in a],
            "road_z_changed": roadchg, "ray_samples": len(ra), "ray_missing": missing, "ray_dz_bad": len(holes), "ray_dz_examples": holes[:8], "road_to_nonroad_hits": cls}
