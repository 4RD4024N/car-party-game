
import subprocess,os
exe='D:\\Steam\\steamapps\\common\\Blender\\blender.exe'; A='C:\\Users\\arda0\\OneDrive\\Masaüstü\\car-party-game\\ArtSource\\Weapons\\_build'; M=os.path.dirname(A)+"\\Mounts.blend"
def run(args,log):
    r=subprocess.run([exe,"--background"]+args,capture_output=True,text=True,errors="ignore")
    open(A+"\\"+log,"w",encoding="utf-8").write(r.stdout[-5000:]+"\n--ERR--\n"+r.stderr[-2000:])
run(["--python",A+"\\build_mounts.py"],"mounts_log.txt")
run(["--python",A+"\\readback_mounts.py"],"mounts_rb_log.txt")
run([M,"--python",A+"\\render_weapons.py"],"mounts_render_log.txt")
run([M,"--python",'C:\\Users\\arda0\\OneDrive\\Masaüstü\\car-party-game\\ArtSource\\ZFix\\_build\\zscan_v5.py',"--",A+"\\zscan_mounts.json","0.0299"],"mounts_z_log.txt")
open(A+"\\MOUNTS_DONE.txt","w").write("x")
