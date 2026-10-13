
import subprocess, sys
B = r"D:\Steam\steamapps\common\Blender\blender.exe"; BD = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\ZFix\_build"; root = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game"
jobs = [("SumoArenas", r"\ArtSource\Arenas\SumoArenas.blend", 0.5), ("Lobby", r"\ArtSource\Lobby\Lobby.blend", 0.5), ("MountainPass", r"\ArtSource\Tracks\MountainPass.blend", 1.0), ("GrandPrix", r"\ArtSource\Tracks\GrandPrix.blend", 1.0), ("CoastalRoad", r"\ArtSource\Tracks\CoastalRoad.blend", 1.0), ("City", r"\ArtSource\City\City.blend", 1.0)]
for nm, path, st in jobs:
    subprocess.run([B, "--background", "--python", BD + r"\runpipe.py", "--", nm, root + path, str(st)], capture_output=True)
open(root + r"\ArtSource\ZFix\reports\CHAIN_DONE.txt", "w").write("done")
