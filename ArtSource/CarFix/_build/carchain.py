
import subprocess
B = r"D:\Steam\steamapps\common\Blender\blender.exe"; BD = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\CarFix\_build"; root = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game"
for c in ["sedan", "sedan-sports", "hatchback-sports", "race", "race-future", "suv", "truck", "van"]:
    subprocess.run([B, "--background", "--python", BD + r"\carfix.py", "--", c, root + r"\ArtSource\CarKit_backup\Models", root + r"\ArtSource\CarFix\out\%s.fbx" % c, root + r"\ArtSource\CarFix\reports\%s_fix.json" % c], capture_output=True)
    r = subprocess.run([B, "--background", "--python", BD + r"\carcmp.py", "--", c, root + r"\ArtSource\CarKit_backup\Models", root + r"\ArtSource\CarFix\out"], capture_output=True, text=True)
    open(root + r"\ArtSource\CarFix\reports\%s_cmp.txt" % c, "w").write(r.stdout[-800:])
open(root + r"\ArtSource\CarFix\reports\CARCHAIN_DONE.txt", "w").write("x")
