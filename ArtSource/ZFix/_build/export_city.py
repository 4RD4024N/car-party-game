
import subprocess
exe='D:\\Steam\\steamapps\\common\\Blender\\blender.exe'; A='C:\\Users\\arda0\\OneDrive\\Masaüstü\\car-party-game\\ArtSource'; G='C:\\Users\\arda0\\OneDrive\\Masaüstü\\car-party-game\\Assets\\_Game\\Art'
r=subprocess.run([exe,"--background",A+r"\City\City.blend","--python",A+r"\Lobby\_build\export_fbx.py","--",G+r"\City\City.fbx"],capture_output=True,text=True,errors="ignore")
open(A+r"\ZFix\reports\exp_City.txt","w",encoding="utf-8").write(r.stdout[-400:]+r.stderr[-300:])
