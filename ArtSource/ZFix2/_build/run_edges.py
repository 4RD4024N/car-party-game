
import subprocess
exe='D:\\Steam\\steamapps\\common\\Blender\\blender.exe'; A='C:\\Users\\arda0\\OneDrive\\Masaüstü\\car-party-game\\ArtSource'; S={'City': 'C:\\Users\\arda0\\OneDrive\\Masaüstü\\car-party-game\\ArtSource\\City\\City.blend', 'SumoArenas': 'C:\\Users\\arda0\\OneDrive\\Masaüstü\\car-party-game\\ArtSource\\Arenas\\SumoArenas.blend', 'Lobby': 'C:\\Users\\arda0\\OneDrive\\Masaüstü\\car-party-game\\ArtSource\\Lobby\\Lobby.blend', 'CoastalRoad': 'C:\\Users\\arda0\\OneDrive\\Masaüstü\\car-party-game\\ArtSource\\Tracks\\CoastalRoad.blend', 'GrandPrix': 'C:\\Users\\arda0\\OneDrive\\Masaüstü\\car-party-game\\ArtSource\\Tracks\\GrandPrix.blend', 'MountainPass': 'C:\\Users\\arda0\\OneDrive\\Masaüstü\\car-party-game\\ArtSource\\Tracks\\MountainPass.blend'}
E=A+r"\ZFix2\_build\edgecount.py"
for n in ['City', 'SumoArenas', 'Lobby', 'CoastalRoad', 'GrandPrix', 'MountainPass']:
    for tag,path in (("backup",A+r"\ZFix\backup\"+n+".blend"),("current",S[n])):
        subprocess.run([exe,"--background",path,"--python",E,"--",A+r"\ZFix2\reports\edges_"+n+"_"+tag+".json"],capture_output=True,text=True,errors="ignore")
open(A+r"\ZFix2\reports\EDGES_DONE.txt","w").write("x")
