
import subprocess
r=subprocess.run(['D:\\Steam\\steamapps\\common\\Blender\\blender.exe',"--background","--python",'C:\\Users\\arda0\\OneDrive\\Masaüstü\\car-party-game\\ArtSource\\Weapons\\_build\\build_mounts.py'],capture_output=True,text=True,errors="ignore")
open('C:\\Users\\arda0\\OneDrive\\Masaüstü\\car-party-game\\ArtSource\\Weapons\\_build\\mounts_log.txt',"w",encoding="utf-8").write(r.stdout[-6000:]+"\n---ERR---\n"+r.stderr[-3000:])
