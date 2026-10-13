
import subprocess
B = r"D:\Steam\steamapps\common\Blender\blender.exe"; BD = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\ZFix\_build"; tmp = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\ZFix\backup\Coastal_test.blend"; RP = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\ZFix\reports"
subprocess.run([B, "--background", tmp, "--python", BD + r"\probe.py", "--", "orig"], capture_output=True)
for rounds in (1, 2, 3):
    pass
subprocess.run([B, "--background", tmp, "--python", BD + r"\zfix_v14.py", "--", RP + r"\coast_test_fix.json", "--save"], capture_output=True)
subprocess.run([B, "--background", tmp, "--python", BD + r"\probe.py", "--", "fixed"], capture_output=True)
open(RP + r"\coast_probe_done.txt", "w").write("x")
