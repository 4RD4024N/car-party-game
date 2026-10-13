
import subprocess
exe='D:\\Steam\\steamapps\\common\\Blender\\blender.exe'; A='C:\\Users\\arda0\\OneDrive\\Masaüstü\\car-party-game\\ArtSource'
for c in ['sedan', 'sedan-sports', 'suv', 'truck', 'van', 'race', 'race-future', 'hatchback-sports']:
    subprocess.run([exe,"--background","--python",A+r"\CarFix\_build\carrender.py","--",c],capture_output=True)
open(A+r"\CarFix\reports\RENDER_DONE.txt","w").write("x")
