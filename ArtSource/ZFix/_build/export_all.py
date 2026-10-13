
import subprocess, os
exe='D:\\Steam\\steamapps\\common\\Blender\\blender.exe'; A='C:\\Users\\arda0\\OneDrive\\Masaüstü\\car-party-game\\ArtSource'; G='C:\\Users\\arda0\\OneDrive\\Masaüstü\\car-party-game\\Assets\\_Game\\Art'
jobs=[(A+r"\Arenas\SumoArenas.blend",A+r"\Arenas\_build\export_fbx.py",G+r"\Arenas\SumoArenas.fbx"),
(A+r"\Lobby\Lobby.blend",A+r"\Lobby\_build\export_fbx.py",G+r"\Lobby\Lobby.fbx"),
(A+r"\Tracks\MountainPass.blend",A+r"\Tracks\_build\export_fbx.py",G+r"\Tracks\MountainPass.fbx"),
(A+r"\Tracks\GrandPrix.blend",A+r"\Tracks\_build\export_fbx.py",G+r"\Tracks\GrandPrix.fbx"),
(A+r"\Tracks\CoastalRoad.blend",A+r"\Tracks\_build\export_fbx.py",G+r"\Tracks\CoastalRoad.fbx")]
for b,s,o in jobs:
    r=subprocess.run([exe,"--background",b,"--python",s,"--","\\?\\"[:0]+o],capture_output=True,text=True,errors="ignore")
    open(A+r"\ZFix\reports\exp_"+os.path.basename(o)+".txt","w",encoding="utf-8").write(r.stdout[-600:]+r.stderr[-300:])
open(A+r"\ZFix\reports\EXPORT_DONE.txt","w").write("x")
