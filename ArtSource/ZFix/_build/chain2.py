
import subprocess
B = r"D:\Steam\steamapps\common\Blender\blender.exe"; BD = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\ZFix\_build"; root = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game"; RP = root + r"\ArtSource\ZFix\reports"
for nm, path, st in [("CoastalRoad", r"\ArtSource\Tracks\CoastalRoad.blend", 1.0), ("City", r"\ArtSource\City\City.blend", 1.0)]:
    r = subprocess.run([B, "--background", "--python", BD + r"\runpipe.py", "--", nm, root + path, str(st)], capture_output=True, text=True)
    open(RP + r"\%s_log.txt" % nm, "w", encoding="utf-8").write("rc=%s\n" % r.returncode + r.stdout[-3000:] + "\nERR\n" + r.stderr[-3000:])
open(RP + r"\CHAIN2_DONE.txt", "w").write("done")
