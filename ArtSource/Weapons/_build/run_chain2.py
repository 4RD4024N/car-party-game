
import subprocess,os
exe='D:\\Steam\\steamapps\\common\\Blender\\blender.exe'; A='C:\\Users\\arda0\\OneDrive\\Masaüstü\\car-party-game\\ArtSource\\Weapons\\_build'; W='C:\\Users\\arda0\\OneDrive\\Masaüstü\\car-party-game\\ArtSource\\Weapons\\Weapons.blend'; Z='C:\\Users\\arda0\\OneDrive\\Masaüstü\\car-party-game\\ArtSource\\ZFix\\_build\\zscan_v5.py'
def run(args,log):
    r=subprocess.run([exe,"--background"]+args,capture_output=True,text=True,errors="ignore")
    open(A+"\\"+log,"w",encoding="utf-8").write(r.stdout[-5000:]+"\n--ERR--\n"+r.stderr[-2000:])
run([W,"--python",A+"\\render_weapons.py"],"render_log.txt")
run([W,"--python",Z,"--",A+"\\zscan_weapons.json","0.0299"],"zscan_log.txt")
open(A+"\\CHAIN2_DONE.txt","w").write("x")
