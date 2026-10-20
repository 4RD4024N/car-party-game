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
import json
if scene.get('windows_lighting_v2'):
    raise RuntimeError('Window/light pass already applied; reopen the v1 blend to rebuild.')
# Keep the first approved study available as a separate file.
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'WarmWorkshop_04_before_windows.blend'),copy=True)
M['window']=mat('Daylight glazing',(.34,.55,.64),.05,.22)
p=next(n for n in M['window'].node_tree.nodes if n.type=='BSDF_PRINCIPLED')
p.inputs['Alpha'].default_value=.24
if 'Transmission Weight' in p.inputs:p.inputs['Transmission Weight'].default_value=.35
if hasattr(M['window'],'surface_render_method'):
    M['window'].surface_render_method=enum(bpy.types.Material,'surface_render_method','DITHERED')
M['officeglass']=mat('Office clear glazing',(.28,.42,.38),.05,.18)
p=next(n for n in M['officeglass'].node_tree.nodes if n.type=='BSDF_PRINCIPLED');p.inputs['Alpha'].default_value=.13
if hasattr(M['officeglass'],'surface_render_method'):
    M['officeglass'].surface_render_method=enum(bpy.types.Material,'surface_render_method','DITHERED')
M['sky']=mat('Window sky reflection',(.36,.58,.69),rough=.7,emission=.35)
for k in range(4):
    M['brick'+str(k)]=next(m for m in materials if m.name.startswith('WS_Brick '+str(k)))
# Replace painted-on glazing with actual openings in the rear wall.
for idx in range(4):
    part=scene.objects['Structure_Slice_%02d'%(idx+1)]
    for o in list(part.children):
        if o.name.startswith(('Rear wall','Brickwork','High window frame','Amber clerestory pane','Rear roof band')):bpy.data.objects.remove(o,do_unlink=True)
    box('Window wall lower',(0,7.9,2.35),(4.6,.3,4.7),'grout',part)
    box('Window wall lintel',(0,7.9,6.95),(4.6,.3,1.3),'grout',part)
    for side in [-1,1]:box('Window masonry pier',(side*2.15,7.9,5.5),(.3,.3,1.6),'grout',part)
    for tint in range(4):
        vs=[];fs=[]
        for row in range(24):
            z=1.45+row*.245
            for col in range(9):
                xx=-2.3+col*.58+(row%2)*.29; left=max(-2.3,xx);right=min(2.3,xx+.55)
                if right<=left or (row+col*3+idx)%4!=tint:continue
                if z+.11>4.7 and z-.11<6.3:
                    if left<0:right=min(right,-2)
                    else:left=max(left,2)
                    if right<=left:continue
                at=((left+right)/2,7.70,z);size=(right-left,.10,.22);base=len(vs)
                vs.extend([(at[0]+v[0]*size[0]/2,at[1]+v[1]*size[1]/2,at[2]+v[2]*size[2]/2) for v in cubev]);fs.extend([tuple(base+i for i in f) for f in cubef])
        mesh('Window brickwork '+str(tint),vs,fs,'brick'+str(tint),part)
    for x in [-2,2]:box('Window jamb',(x,7.76,5.5),(.09,.23,1.65),'steel',part)
    for z in [4.7,5.5,6.3]:box('Window horizontal',(0,7.76,z),(4.08,.23,.07),'steel',part)
    box('Concrete windowsill',(0,7.58,4.64),(4.2,.65,.12),'cream',part)
    for x in [-1.2,-.4,.4,1.2]:box('Window mullion',(x,7.76,5.5),(.055,.17,1.6),'steel',part)
    for column in range(5):
        for z in [5.1,5.9]:box('Clear daylight pane',(-1.6+column*.8,7.8,z),(.74,.025,.73),'window',part,0)
    # Four real roof apertures, one per module, in the retained rear roof strip.
    for x in [-1.75,1.75]:box('Roof side panel',(x,6.4,7.2),(1.1,3.1,.12),'steel',part)
    for y in [5.1,7.7]:box('Roof end panel',(0,y,7.2),(2.4,.5,.12),'steel',part)
    for x in [-1.2,1.2]:box('Skylight curb',(x,6.4,7.32),(.1,2.2,.24),'steel',part)
    for y in [5.3,7.5]:box('Skylight curb',(0,y,7.32),(2.5,.1,.24),'steel',part)
    box('Skylight glass',(0,6.4,7.43),(2.3,2.1,.035),'window',part)
    for y in [5.7,6.4,7.1]:box('Skylight glazing bar',(0,y,7.46),(2.4,.045,.055),'silver',part)
    x=part.location.x
    a=area('Window daylight %02d'%idx,(x,7.35,5.6),(x-1.5,-1,0),420,3,(.64,.80,1))
    a['unity_lighting_role']='Bake daylight contribution; use actual apertures for final Unity sun bake.'
    area('Roof daylight %02d'%idx,(x,6.4,7.05),(x,3.0,0),230,2,(.72,.86,1))
# Replace solid office volume by a room with a visible interior.
o=scene.objects['Office_End']
for obj in list(o.children):
    if obj.name.startswith(('Office shell','Office front trim','Office window','Door window')):bpy.data.objects.remove(obj,do_unlink=True)
box('Office rear interior',(0,7.5,1.4),(3.6,.12,2.8),'cream',o)
for x in [-1.8,1.8]:box('Office side',(x,5.2,1.4),(.12,4.8,2.8),'cream',o)
box('Office ceiling',(0,5.2,2.85),(3.7,4.9,.12),'cream',o)
box('Office low sill',(-.6,2.76,.55),(2.35,.12,1.1),'cream',o)
box('Office glazing header',(-.6,2.76,2.62),(2.35,.12,.32),'cream',o)
for x in [-1.8,-.65,.5]:box('Office window frame',(x,2.68,1.8),(.06,.12,1.4),'steel',o)
for x in [-1.22,-.075]:box('Office clear pane',(x,2.68,1.8),(1.08,.025,1.35),'officeglass',o,0)
box('Office door clear pane',(1.02,2.58,1.65),(.7,.025,.9),'officeglass',o,0)
# Door panel was opaque behind its window: keep lower panel and outline instead.
door=next(obj for obj in o.children if obj.name=='Office door')
door.scale.z=.42;door.location.z=.58
for x in [.55,1.49]:box('Door upright',(x,2.65,1.55),(.065,.10,1.55),'wood',o)
box('Door top',(1.02,2.65,2.33),(.98,.10,.07),'wood',o)
box('Interior desk',(-.6,4.4,.84),(1.8,.85,.10),'wood',o)
for x in [-1.3,.1]:box('Desk support',(x,4.4,.41),(.09,.65,.82),'steel',o)
box('Desk computer',(-.5,4.6,1.18),(.65,.10,.4),'steel',o)
box('Office monitor',(-.5,4.54,1.18),(.57,.02,.31),'cyan',o)
for z in [1.0,1.65,2.3]:
    box('Office shelf',(-.6,7.1,z),(1.9,.42,.06),'wood',o)
    for k in range(6):box('Parts binder',(-1.3+k*.22,7.05,z+.2),(.15,.26,.34),'red' if k%2 else 'cream',o)
box('Office warm ceiling panel',(-.5,5,2.76),(1.5,.5,.04),'lamp',o)
area('Office interior light',(-11.7,4.8,2.68),(-11.7,4.5,.5),140,1.4,(1,.64,.32))
# Workbench task lamps, separate from general bay lighting.
for idx in range(4):
    st=scene.objects['Station_%02d'%(idx+1)]
    box('Task light housing',(0,7.13,2.98),(2.5,.22,.1),'steel',st)
    box('Task light diffuser',(0,7.11,2.92),(2.3,.15,.025),'lamp',st)
    area('Workbench task light %02d'%idx,(st.location.x,6.9,2.85),(st.location.x,6.4,1.2),80,1.8,(1,.87,.66))
# Reduce broad fill to retain warm pools of light and daylight contrast.
for light in scene.objects:
    if light.type!='LIGHT':continue
    if light.name.startswith('Warm bay light'):light.data.energy=420
    elif light.name=='Front daylight':light.data.energy=1600
    elif light.name in ('Office warm fill','Storage warm fill'):light.data.energy=320
bg=next(n for n in scene.world.node_tree.nodes if n.type=='BACKGROUND');bg.inputs['Strength'].default_value=.22
# Distinguish windows against a pale exterior, visible through real openings.
backdrop=box('Exterior sky backdrop',(0,8.12,5.5),(18.4,.05,1.6),'sky',hall,0)
backdrop['preview_only']=True
scene['windows_lighting_v2']=True
scene['lighting_stage']='Blender lighting study. Unity lightmaps not baked. Roof/front cutaway for presentation.'
scene.camera=cam
scene.render.filepath=str(ROOT/'previews/workshop_04_windows_overview.png')
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'WarmWorkshop_04.blend'),copy=True)
report=json.loads((ROOT/'design_report.json').read_text());report['windows_lighting_v2']=True;report['objects']=len(scene.objects);report['unity_baked']=False
(ROOT/'design_report.json').write_text(json.dumps(report,indent=2))
print('Added real clerestory openings, four glazed roof apertures, office interior and task lighting.')
