import ast, bpy, math
from pathlib import Path
from mathutils import Vector
ROOT = Path('/Users/barankoca/car-party-game/ArtSource/Workshop')
scene = bpy.data.scenes['Workshop_04_Design']
collection = scene.collection
hall = scene.objects['Warm_Workshop_4_Bays']
cam = scene.objects['Workshop presentation']
tree = ast.parse((ROOT / '_build/build_workshop.py').read_text())
for node in tree.body:
    if isinstance(node, ast.FunctionDef) or (isinstance(node, ast.Assign) and any(isinstance(t, ast.Name) and t.id in ('cubev','cubef') for t in node.targets)):
        exec(compile(ast.Module(body=[node], type_ignores=[]), '<helpers>', 'exec'))
materials = {m for o in scene.objects if o.type in ('MESH', 'FONT') for m in o.data.materials}
mnode = next(n for n in tree.body if isinstance(n, ast.Assign) and any(isinstance(t,ast.Name) and t.id=='M' for t in n.targets))
M = {k.value: next(m for m in materials if m.name.startswith('WS_'+v.args[0].value)) for k,v in zip(mnode.value.keys,mnode.value.values)}
# Run after build_workshop.py in the same Blender namespace.
# Move shared branding forward so the cutaway roof does not hide it.
for name, y in [('Header sign',4.68),('Workshop title',4.54),('Workshop subtitle',4.53)]:
    o=next(o for o in scene.objects if o.name==name); o.location.y=y
# A few asymmetric props prevent a showroom-perfect repetition.
for idx in [0,2]:
    st=next(o for o in scene.objects if o.name=='Station_%02d'%(idx+1))
    x=-1.7
    box('Mobile tool cart',(x,4.8,.62),(.65,.6,.95),'red',st)
    box('Cart tray',(x,4.8,1.13),(.73,.68,.1),'steel',st)
    for xx in [-.24,.24]:
        for yy in [-.22,.22]:cylinder('Cart castor',(x+xx,4.8+yy,.13),.10,.06,'rubber',st,'X',12)
    for z in [.42,.67,.92]:box('Cart drawer pull',(x,4.46,z),(.40,.04,.04),'silver',st)
# Oil cans and a wall extinguisher by storage.
for x in [10.7,11.3]:
    cylinder('Oil drum',(x,.2,.48),.3,.96,'red',hall)
    for z in [.12,.84]:ring('Drum hoop',(x,.2,z),.31,.28,.05,'steel',hall,'Z')
    box('Oil label',(x,-.105,.52),(.26,.012,.23),'cream',hall)
cylinder('Extinguisher',(-9.65,6.9,1.2),.14,.60,'red',hall)
box('Extinguisher mount',(-9.65,7.1,1.3),(.38,.12,.85),'cream',hall)
# Gameplay-angle preview camera, without changing the presentation camera.
game_data=bpy.data.cameras.new('Gameplay preview lens')
game=bpy.data.objects.new('Gameplay preview',game_data); collection.objects.link(game)
game.location=(0,-25,9); game.rotation_euler=(Vector((0,2,2.6))-game.location).to_track_quat('-Z','Y').to_euler(); game_data.lens=34
scene.camera=cam
scene.render.filepath=str(ROOT/'previews/workshop_04_overview.png')
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'WarmWorkshop_04.blend'),copy=True)
print('Detail pass saved. Two cameras ready.')
# Gameplay readability pass: only outer supports at the open facade.
for o in list(scene.objects):
    if any(o.name.startswith(n) for n in ('Column foot','I beam web','I beam flange','Column safety paint')) and abs(o.location.y+3.5)<.01 and abs(o.location.x)<8:
        bpy.data.objects.remove(o,do_unlink=True)
for o in scene.objects:
    if o.name.startswith(('Pendant shade','Pendant diffuser')): o.location.z+=.85
    if o.name.startswith('Lamp cable'):
        o.location.z+=.425; o.scale.z=.30
for name in ['Header sign','Workshop title','Workshop subtitle']:scene.objects[name].location.z-=.65
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'WarmWorkshop_04.blend'),copy=True)
# Mount branding on the front crossbeam so it stays readable in both cameras.
for name,y,z in [('Header sign',-3.72,6.8),('Workshop title',-3.87,6.7),('Workshop subtitle',-3.88,6.36)]:
    scene.objects[name].location.y=y
    scene.objects[name].location.z=z
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'WarmWorkshop_04.blend'),copy=True)
import json
report_path=ROOT/'design_report.json'
report=json.loads(report_path.read_text())
report['objects']=len(scene.objects)
report['mesh_triangles']=sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in scene.objects if o.type=='MESH')
report_path.write_text(json.dumps(report,indent=2))
