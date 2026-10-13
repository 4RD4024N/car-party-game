
import subprocess,os
exe='D:\\Steam\\steamapps\\common\\Blender\\blender.exe'; A='C:\\Users\\arda0\\OneDrive\\Masaüstü\\car-party-game\\ArtSource\\Weapons\\_build'; B='C:\\Users\\arda0\\OneDrive\\Masaüstü\\car-party-game\\ArtSource'
def run(args,log):
    r=subprocess.run([exe,"--background"]+args,capture_output=True,text=True,errors="ignore")
    open(A+"\\"+log,"w",encoding="utf-8").write(r.stdout[-5000:]+"\n--ERR--\n"+r.stderr[-2000:])
run(["--python",A+"\\build_weapons.py"],"build_log.txt")
run(["--python",A+"\\readback_weapons.py"],"readback_log.txt")
run([B+"\\Weapons.blend","--python",A+"\\render_weapons.py"],"render_log.txt")
run([B+"\\Weapons.blend","--python",B+"\\ZFix\\_build\\zscan_v5.py","--",A+"\\zscan_weapons.json","0.0299"],"zscan_log.txt")
open(A+"\\CHAIN_DONE.txt","w").write("x")
