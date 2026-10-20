"""Warm workshop architecture pass, executed in the live Blender through MCP.
Adds editable wall detail and a closed roof/facade. Tagged cutaway geometry exports
as Unity ShadowsOnly, so the camera sees inside while windows still control daylight.
"""
import ast
import bpy
import bmesh
import math
import json
from pathlib import Path
from mathutils import Vector

ROOT = Path('/Users/barankoca/car-party-game/ArtSource/Workshop')
scene = bpy.data.scenes['Workshop_04_Design']
bpy.context.window.scene = scene
collection = scene.collection
hall = scene.objects['Warm_Workshop_4_Bays']
if scene.get('architecture_v5'):
    raise RuntimeError('Architecture pass already applied; edit its source objects instead of applying twice.')

tree = ast.parse((ROOT / '_build/build_workshop.py').read_text())
for node in tree.body:
    if isinstance(node, ast.FunctionDef) or (isinstance(node, ast.Assign) and any(isinstance(t,ast.Name) and t.id in ('cubev','cubef') for t in node.targets)):
        exec(compile(ast.Module(body=[node],type_ignores=[]),'<workshop helpers>','exec'))
materials = {m for o in scene.objects if o.type in {'MESH','FONT'} for m in o.data.materials}
def existing(prefix):
    return next(m for m in materials if m.name.startswith('WS_'+prefix))
M = {k:existing(n) for k,n in {
    'floor':'Warm concrete','steel':'Charcoal steel','silver':'Brushed aluminium',
    'red':'Oxide red enamel','yellow':'Mustard safety paint','rubber':'Rubber',
    'cream':'Warm ivory','wood':'Oak worktop','grout':'Mortar','lamp':'Warm lamp',
    **{'brick'+str(i):'Brick '+str(i) for i in range(4)}
}.items()}
M['plaster']=mat('Aged warm plaster',(.39,.35,.28),rough=.91)
M['dado']=mat('Faded olive grey dado',(.14,.16,.145),rough=.8)
M['roof']=mat('Galvanized roof underside',(.19,.22,.23),.35,.72)
M['duct']=mat('Oxidized galvanized duct',(.28,.31,.30),.4,.57)
M['paper']=mat('Aged notice paper',(.56,.50,.37),rough=.95)

def tagged(obj):
    obj['unity_shadow_only']=True
    obj['purpose']='Camera cutaway / closed light-occluding envelope; keep for baking and shadow casting.'
    obj.visible_camera=False  # Cycles: invisible to the presentation camera, still a ray occluder.
    return obj

def pipe(name, points, radius, material, parent):
    curve=bpy.data.curves.new(name,'CURVE');curve.dimensions='3D';curve.resolution_u=1
    curve.bevel_depth=radius;curve.bevel_resolution=2
    spline=curve.splines.new('POLY');spline.points.add(len(points)-1)
    for p,co in zip(spline.points,points):p.co=(*co,1)
    obj=bpy.data.objects.new(name,curve);collection.objects.link(obj);obj.parent=parent;curve.materials.append(M[material])
    return obj

def side_label(name,text,x,y,z,size,side,parent,material='cream'):
    obj=label(name,text,(x,y,z),size,material,parent)
    obj.rotation_euler=(math.pi/2,0,-side*math.pi/2)
    return obj

# Strong architectural rhythm on the two ends; detail remains attached when the hall changes width.
for side,endname in [(-1,'Office_End'),(1,'Storage_End')]:
    end=scene.objects[endname]
    for obj in list(end.children):
        if obj.name.startswith(('Outer side wall','Low perimeter wall')):
            bpy.data.objects.remove(obj,do_unlink=True)
    wall=empty('Office wall architecture' if side<0 else 'Storage wall architecture',parent=end)
    xx=side*1.9
    box('Concrete wall footing',(xx,0,.40),(.30,16,.80),'floor',wall)
    box('Painted workshop dado',(xx,.0,1.10),(.23,16,.60),'dado',wall)
    box('Warm plaster wall',(xx,0,3.00),(.24,16,3.20),'plaster',wall)
    box('Upper exposed brick backing',(xx,0,6.10),(.25,16,3.0),'grout',wall)
    # Brickwork is real shallow geometry, batched into four tint meshes per wall.
    for tint in range(4):
        verts=[];faces=[]
        for row in range(12):
            for col in range(29):
                lo=-8+col*.57+(row%2)*.285;hi=min(8,lo+.54);lo=max(-8,lo)
                if hi<=lo or (row+3*col)%4!=tint:continue
                at=(xx-side*.145,(lo+hi)/2,4.70+row*.245);size=(.06,hi-lo,.22);start=len(verts)
                verts.extend([(at[0]+v[0]*size[0]/2,at[1]+v[1]*size[1]/2,at[2]+v[2]*size[2]/2) for v in cubev])
                faces.extend([tuple(start+i for i in f) for f in cubef])
        mesh('Side wall fired brick '+str(tint),verts,faces,'brick'+str(tint),wall)
    for yy in [-7.85,-3.9,.05,4.0,7.85]:
        box('Wall column concrete shoe',(xx-side*.10,yy,.28),(.46,.48,.56),'floor',wall)
        box('Wall column web',(xx-side*.11,yy,3.65),(.18,.18,6.75),'steel',wall)
        for d in [-.18,.18]:box('Wall column flange',(xx-side*.15,yy+d,3.65),(.28,.055,6.75),'steel',wall)
        box('Column lower wear guard',(xx-side*.30,yy,.9),(.035,.43,.65),'yellow',wall)
        for zz in [.2,.4]:cylinder('Anchor bolt',(xx-side*.32,yy,zz),.035,.055,'silver',wall,'X',12)
        beam('Wall knee brace',(xx-side*.15,yy,5.95),(xx-side*.15,yy+(.8 if yy<0 else -.8),7.05),.12,'steel',wall)
    for zz in [1.42,4.57,7.32]:box('Horizontal wall rail',(xx-side*.18,0,zz),(.12,16,.12),'steel',wall)
    # Raised service lines and brackets create long, readable surface shadows.
    for zz,r in [(3.65,.035),(3.86,.025)]:
        pipe('Wall electrical conduit',[(xx-side*.25,-7.7,zz),(xx-side*.25,7.65,zz)],r,'silver',wall)
    for yy in [-6,-2,2,6]:box('Conduit wall bracket',(xx-side*.24,yy,3.75),(.08,.08,.46),'steel',wall)
    pipe('Lower service pipe',[(xx-side*.28,-6.7,1.65),(xx-side*.28,5.8,1.65),(xx-side*.28,5.8,3.60)],.045,'red',wall)
    for yy in [-5.3,4.5]:
        cylinder('Pipe shutoff spindle',(xx-side*.35,yy,1.65),.032,.20,'silver',wall,'X',12)
        ring('Red pipe valve',(xx-side*.47,yy,1.65),.13,.105,.025,'red',wall,'X',20)
    # A complete ceiling over the end sections, hidden only from the game camera.
    tagged(box('End roof closure',(0,0,7.23),(4,16,.16),'roof',end))
    tagged(box('End front closure',(0,-7.95,3.58),(4,.18,7.16),'plaster',end))
    for yy in [-7.7,-3.7,.3,4.3,7.7]:
        tagged(box('End roof joist',(0,yy,7.04),(4,.16,.24),'steel',end))
    if side<0:
        # Quieter office side: noticeboard, local distribution panel and a metal evacuation sign.
        box('Office notice board frame',(xx-side*.27,-4.9,2.65),(.14,2.20,1.35),'steel',wall)
        box('Notice board cork',(xx-side*.35,-4.9,2.65),(.025,2.04,1.19),'wood',wall)
        for yy,zz,sy,sz in [(-5.45,2.83,.43,.55),(-4.88,2.7,.48,.7),(-4.32,2.91,.45,.40)]:
            box('Pinned job sheet',(xx-side*.37,yy,zz),(.008,sy,sz),'paper',wall,0)
            for row in range(4):box('Printed notice line',(xx-side*.378,yy,zz+.12-row*.07),(.004,sy*.68,.008),'dado',wall,0)
        box('Distribution cabinet',(xx-side*.34,-1.8,2.35),(.35,.82,1.22),'cream',wall)
        box('Cabinet door inset',(xx-side*.525,-1.8,2.35),(.025,.74,1.10),'dado',wall)
        for zz in [2.17,2.5]:box('Electrical cabinet handle',(xx-side*.55,-2.04,zz),(.04,.05,.18),'silver',wall)
        pipe('Panel supply conduit',[(xx-side*.32,-1.8,2.96),(xx-side*.32,-1.8,3.86)],.035,'silver',wall)
        box('Safety sign backing',(xx-side*.30,-6.9,2.9),(.07,.8,.48),'yellow',wall)
        side_label('Safety instruction','SAFETY\nFIRST',xx-side*.345,-6.9,2.9,.12,side,wall,'steel')
    else:
        # Busier storage side: extractor duct, hose reel and tools, with useful visual silhouettes.
        box('Extractor duct',(xx-side*.45,1.2,5.55),(.62,11.0,.55),'duct',wall)
        for yy in [-3.9,-1.2,1.5,4.2,6.6]:
            box('Duct flange',(xx-side*.45,yy,5.55),(.69,.07,.62),'steel',wall)
            for zz in [5.34,5.76]:cylinder('Duct fastener',(xx-side*.82,yy,zz),.025,.03,'silver',wall,'X',10)
        box('Extractor drop',(xx-side*.45,-4.25,4.86),(.62,.55,1.42),'duct',wall)
        box('Vent grille frame',(xx-side*.79,-4.25,4.25),(.05,.8,.68),'steel',wall)
        for zz in [4.02+i*.085 for i in range(6)]:box('Vent louvre',(xx-side*.83,-4.25,zz),(.10,.71,.035),'silver',wall)
        box('Hose reel mount',(xx-side*.29,.6,1.95),(.15,.68,.72),'steel',wall)
        cylinder('Hose reel core',(xx-side*.47,.6,1.95),.30,.30,'rubber',wall,'X',24)
        for dx in [-.17,.17]:ring('Hose reel cheek',(xx-side*.47+dx,.6,1.95),.37,.12,.055,'red',wall,'X',28)
        hose=[(xx-side*.72,.6+.12*math.sin(t*math.tau),1.65-t*1.25) for t in [i/32 for i in range(33)]]
        hose += [(xx-side*.72,.60,.18),(xx-side*.74,1.1,.12),(xx-side*.75,1.35,.38)]
        pipe('Hanging pneumatic hose',hose,.026,'rubber',wall)
        box('Storage wall tool rail',(xx-side*.3,3.1,2.35),(.1,2.1,.14),'red',wall)
        for yy in [2.4,2.8,3.2,3.6]:
            beam('Stored pry bar',(xx-side*.36,yy,1.55),(xx-side*.36,yy,2.35),.045,'silver',wall)
            ring('Tool hook',(xx-side*.4,yy,2.4),.07,.045,.03,'steel',wall,'X',16)
        box('Extraction warning backing',(xx-side*.30,-6.65,2.85),(.07,1.0,.52),'yellow',wall)
        side_label('Extraction warning','AIR / EXTRACT',xx-side*.345,-6.65,2.85,.105,side,wall,'steel')

# Repeatable roof slices. Rear skylights remain visible; the forward roof and fascia occlude light only.
for i in range(1,5):
    part=scene.objects[f'Structure_Slice_{i:02}']
    roof=empty(f'Roof_Slice_{i:02}',parent=part)
    tagged(box('Opaque forward roof',(0,-1.57,7.23),(4.6,12.84,.16),'roof',roof))
    tagged(box('Front light closure',(0,-7.95,3.58),(4.6,.18,7.16),'plaster',roof))
    # Original visual study used a full-width rear top beam across the actual window opening.
    # Retain its framing but give it a natural structural thickness.
    for yy in [-7.6,-3.5,.5,4.5]:
        for zz in [6.70,7.05]:tagged(box('Roof truss chord',(0,yy,zz),(4.6,.11,.11),'steel',roof))
        for k in range(4):
            xa=-2.3+k*1.15;xb=xa+1.15
            tagged(beam('Roof truss diagonal',(xa,yy,6.70 if k%2==0 else 7.05),(xb,yy,7.05 if k%2==0 else 6.70),.065,'steel',roof))
        tagged(beam('Roof truss end',(-2.25,yy,6.70),(-2.25,yy,7.05),.065,'steel',roof))
    for xx in [-1.7,0,1.7]:tagged(box('Long roof purlin',(xx,-1.5,7.05),(.09,12.8,.12),'steel',roof))
    # Junction plates remain visible around the existing rear roof; they read as structural joints.
    for xx in [-2.18,2.18]:
        box('Rear truss junction plate',(xx,7.37,6.95),(.22,.035,.37),'steel',part)
        for zz in [6.83,7.07]:cylinder('Truss plate bolt',(xx,7.33,zz),.025,.03,'silver',part,'Y',10)
    # Cable ladder is tucked into the rear roof band, clear of screens and window openings.
    for yy in [6.83,7.10]:box('Rear cable tray rail',(0,yy,6.65),(4.6,.035,.08),'steel',part)
    for xx in [-2.1+j*.35 for j in range(13)]:box('Cable tray rung',(xx,6.96,6.65),(.035,.30,.035),'silver',part)

# Correct source solids as well as Unity export, and give new textured solids the same metre UV projection.
for obj in scene.objects:
    if obj.type!='MESH' or obj.data.color_attributes.get('WearOpacity'):continue
    bm=bmesh.new();bm.from_mesh(obj.data);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(obj.data);bm.free();obj.data.update()
bpy.context.view_layer.update()
for obj in scene.objects:
    if obj.type!='MESH' or obj.data.uv_layers.get('MaterialUV'):continue
    textured={i:m for i,m in enumerate(obj.data.materials) if m and m.use_nodes and any(n.type=='TEX_IMAGE' for n in m.node_tree.nodes)}
    if not textured:continue
    uv=obj.data.uv_layers.new(name='MaterialUV')
    for poly in obj.data.polygons:
        if poly.material_index not in textured:continue
        m=textured[poly.material_index]
        tile=3.0 if m.name.startswith('WS_Warm concrete') else 1.1 if m.name.startswith('WS_Oxide red') else .85
        n=obj.matrix_world.to_3x3().inverted().transposed()@poly.normal;axis=max(range(3),key=lambda k:abs(n[k]))
        for li in poly.loop_indices:
            p=obj.matrix_world@obj.data.vertices[obj.data.loops[li].vertex_index].co
            a,b=(p.x,p.y) if axis==2 else (p.x,p.z) if axis==1 else (p.y,p.z)
            uv.data[li].uv=(a/tile,b/tile)

# Daylight enters from the rear / roof apertures. Broad front fill is no longer the main light.
for obj in scene.objects:
    if obj.type!='LIGHT':continue
    if obj.name=='Front daylight':obj.data.energy=100
    elif obj.name.startswith(('Window daylight','Roof daylight')):obj.data.energy=35
    elif obj.name.startswith('Warm bay light'):
        obj.data.energy=550;obj.data.size=1.2;obj.data.color=(1,.70,.40)
sun_data=bpy.data.lights.new('Window sunlight','SUN');sun_data.energy=1.25;sun_data.angle=math.radians(3)
sun_data.color=(.80,.88,1)
sun=bpy.data.objects.new('Window sunlight',sun_data);collection.objects.link(sun)
sun.rotation_euler=Vector((-.22,-1,-.65)).to_track_quat('-Z','Y').to_euler()
sun['unity_role']='Rear-window key, directional with soft shadows; do not illuminate through the cutaway facade.'
next(n for n in scene.world.node_tree.nodes if n.type=='BACKGROUND').inputs['Strength'].default_value=.10
scene['architecture_v5']=True
scene['architecture_note']='Closed modular roof and front light envelope; detailed asymmetric side walls. Tagged unity_shadow_only geometry is invisible to the presentation camera but retained for shadows and bake.'
scene.camera=scene.objects['Workshop presentation']
scene.camera.location=(0,-30,14)
scene.camera.rotation_euler=(Vector((0,1,2.5))-scene.camera.location).to_track_quat('-Z','Y').to_euler()
scene.camera.data.lens=32
for obj in scene.objects:
    if obj.get('preview_only'):obj.hide_render=True
for obj in scene.objects:
    if obj.get('unity_shadow_only'):obj.hide_set(True)
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'WarmWorkshop_05.blend'),copy=True)
print(json.dumps({'scene':scene.name,'objects':len(scene.objects),'shadow_only_objects':sum(bool(o.get('unity_shadow_only')) for o in scene.objects),'side_wall_architecture':True,'roof_slices':4}))
