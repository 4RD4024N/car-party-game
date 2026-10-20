"""Warm industrial Dyno design study. Run in Blender via MCP. Preserves existing scenes.
Blender coordinates: X bay row, +Y rear wall, Z up. Units metres.
All measurements are concept dimensions pending in-game camera review.
"""
import bpy, math, random, os, json
from mathutils import Vector
from pathlib import Path
ROOT = Path('/Users/barankoca/car-party-game/ArtSource/Workshop')
random.seed(41)
scene = bpy.data.scenes.new('Workshop_04_Design')
bpy.context.window.scene = scene
scene.unit_settings.system = next(i.identifier for i in scene.unit_settings.bl_rna.properties['system'].enum_items if i.identifier == 'METRIC')
collection = scene.collection

def enum(cls, prop, wanted):
    return next(i.identifier for i in cls.bl_rna.properties[prop].enum_items if i.identifier == wanted)

def mat(name, color, metal=0, rough=.5, emission=0):
    m=bpy.data.materials.new('WS_'+name); m.diffuse_color=(*color,1); m.use_nodes=True
    p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    p.inputs['Base Color'].default_value=(*color,1)
    p.inputs['Metallic'].default_value=metal; p.inputs['Roughness'].default_value=rough
    if emission:
        p.inputs['Emission Color'].default_value=(*color,1); p.inputs['Emission Strength'].default_value=emission
    return m
M={
 'floor':mat('Warm concrete',(.25,.24,.21),rough=.83),
 'grout':mat('Mortar',(.22,.18,.14),rough=.9),
 'steel':mat('Charcoal steel',(.045,.055,.057),.65,.32),
 'silver':mat('Brushed aluminium',(.42,.46,.45),.75,.3),
 'red':mat('Oxide red enamel',(.38,.055,.035),.3,.36),
 'yellow':mat('Mustard safety paint',(.88,.48,.055),.15,.5),
 'rubber':mat('Rubber',(.018,.022,.022),rough=.9),
 'cream':mat('Warm ivory',(.7,.61,.44),rough=.65),
 'wood':mat('Oak worktop',(.31,.16,.065),rough=.6),
 'screen':mat('Screen dark',(.008,.022,.026),.15,.25),
 'cyan':mat('Telemetry mint',(.15,.75,.68),emission=1.5),
 'lamp':mat('Warm lamp', (1,.62,.25),emission=4),
 'glass':mat('Office smoky glass',(.12,.23,.23),.5,.2),
}
for i,c in enumerate([(.35,.12,.065),(.43,.17,.09),(.28,.085,.045),(.39,.14,.07)]): M['brick'+str(i)]=mat('Brick '+str(i),c,rough=.85)
# Subtle concrete variation, no external textures.
p=next(n for n in M['floor'].node_tree.nodes if n.type=='BSDF_PRINCIPLED')
nodes=M['floor'].node_tree.nodes; links=M['floor'].node_tree.links
noise=nodes.new('ShaderNodeTexNoise'); noise.inputs['Scale'].default_value=38
bump=nodes.new('ShaderNodeBump'); bump.inputs['Strength'].default_value=.18; bump.inputs['Distance'].default_value=.035
links.new(noise.outputs['Fac'],bump.inputs['Height']); links.new(bump.outputs['Normal'],p.inputs['Normal'])

def empty(name, at=(0,0,0), parent=None):
    o=bpy.data.objects.new(name,None); collection.objects.link(o); o.location=at; o.parent=parent; return o

def mesh(name, verts, faces, material, parent=None):
    me=bpy.data.meshes.new(name); me.from_pydata(verts,[],faces); me.update()
    o=bpy.data.objects.new(name,me); collection.objects.link(o); o.parent=parent
    me.materials.append(M[material]); return o

cubev=[(-1,-1,-1),(-1,-1,1),(-1,1,-1),(-1,1,1),(1,-1,-1),(1,-1,1),(1,1,-1),(1,1,1)]
cubef=[(0,4,6,2),(1,3,7,5),(0,1,5,4),(2,6,7,3),(0,2,3,1),(4,5,7,6)]
def box(name, at, size, material, parent=None, bevel=.025):
    o=mesh(name,[(v[0]*size[0]/2,v[1]*size[1]/2,v[2]*size[2]/2) for v in cubev],cubef,material,parent); o.location=at
    if bevel:
        mod=o.modifiers.new('Soft manufactured edges',enum(bpy.types.Modifier,'type','BEVEL')); mod.width=bevel; mod.segments=2
    return o

def cylinder(name, at, radius, depth, material, parent=None, axis='Z', n=24):
    vs=[(radius*math.cos(i*2*math.pi/n),radius*math.sin(i*2*math.pi/n),z) for z in [-depth/2,depth/2] for i in range(n)]
    fs=[tuple(reversed(range(n))),tuple(range(n,n*2))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
    o=mesh(name,vs,fs,material,parent); o.location=at
    if axis=='X': o.rotation_euler[1]=math.pi/2
    if axis=='Y': o.rotation_euler[0]=math.pi/2
    return o

def ring(name,at,outer,inner,depth,material,parent=None,axis='Y',n=32):
    vs=[]
    for z,r in [(-depth/2,outer),(depth/2,outer),(-depth/2,inner),(depth/2,inner)]:
        vs.extend([(r*math.cos(i*2*math.pi/n),r*math.sin(i*2*math.pi/n),z) for i in range(n)])
    fs=[]
    for i in range(n):
        j=(i+1)%n
        fs.extend([(i,j,n+j,n+i),(2*n+i,3*n+i,3*n+j,2*n+j),(i,2*n+i,2*n+j,j),(n+i,n+j,3*n+j,3*n+i)])
    o=mesh(name,vs,fs,material,parent); o.location=at
    if axis=='Y':o.rotation_euler[0]=math.pi/2
    if axis=='X':o.rotation_euler[1]=math.pi/2
    return o

def beam(name,a,b,width,material,parent=None):
    a,b=Vector(a),Vector(b); o=box(name,(a+b)/2,(width,width,(b-a).length),material,parent,.008)
    o.rotation_euler=(b-a).to_track_quat('Z','Y').to_euler(); return o

def label(name,text,at,size,material='cream',parent=None):
    cu=bpy.data.curves.new(name,next(i.identifier for i in bpy.data.curves.bl_rna.functions['new'].parameters['type'].enum_items if i.identifier == 'FONT')); cu.body=text; cu.size=size
    cu.align_x=enum(bpy.types.TextCurve,'align_x','CENTER'); cu.extrude=.001
    o=bpy.data.objects.new(name,cu); collection.objects.link(o); o.parent=parent; o.location=at
    o.rotation_euler=(math.pi/2,0,0); cu.materials.append(M[material]); return o

def area(name,at,target,power,size,color):
    d=bpy.data.lights.new(name,enum(bpy.types.Light,'type','AREA')); d.energy=power; d.shape=enum(bpy.types.AreaLight,'shape','DISK'); d.size=size; d.color=color
    o=bpy.data.objects.new(name,d); collection.objects.link(o); o.location=at; o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler(); return o

hall=empty('Warm_Workshop_4_Bays')
hall['bay_pitch_m']=4.6; hall['layout_capacity']=4; hall['design_stage']='Visual study, not yet Unity integrated'
# Four independently movable construction slices.
for idx in range(4):
    x=(idx-1.5)*4.6; part=empty('Structure_Slice_%02d'%(idx+1),(x,0,0),hall)
    box('Concrete tile', (0,0,-.14),(4.6,16,.28),'floor',part)
    for y in [-4,0,4]:box('Expansion joint',(0,y,.003),(4.6,.018,.006),'grout',part,0)
    box('Rear wall',(0,7.9,3.8),(4.6,.3,7.6),'grout',part)
    # Brick geometry batched by tint per slice.
    for tint in range(4):
        vs=[]; fs=[]
        for row in range(23):
            for col in range(9):
                xx=-2.3+col*.58+(row%2)*.29
                left=max(-2.3,xx); right=min(2.3,xx+.55)
                if right<=left or (row+col*3+idx)%4!=tint: continue
                at=((left+right)/2,7.70,1.45+row*.245); size=(right-left,.10,.22); base=len(vs)
                vs += [(at[0]+v[0]*size[0]/2,at[1]+v[1]*size[1]/2,at[2]+v[2]*size[2]/2) for v in cubev]
                fs += [tuple(base+i for i in f) for f in cubef]
        mesh('Brickwork_%d'%tint,vs,fs,'brick'+str(tint),part)
    box('Wall concrete plinth',(0,7.64,.65),(4.6,.12,1.3),'floor',part)
    box('Rear upper steel',(0,7.4,7.0),(4.6,.26,.34),'steel',part)
    box('High window frame',(0,7.48,5.5),(3.7,.2,.85),'steel',part)
    for w in range(5):box('Amber clerestory pane',(-1.45+w*.72,7.35,5.5),(.66,.04,.68),'glass',part)
    for yy in [-3.5,3.4]:
        box('Overhead crossbeam',(0,yy,6.8),(4.6,.17,.26),'steel',part)
        cylinder('Lamp cable',(0,yy,6.05),.015,1.2,'rubber',part)
        cylinder('Pendant shade',(0,yy,5.48),.45,.18,'steel',part)
        cylinder('Pendant diffuser',(0,yy,5.37),.37,.025,'lamp',part)
        area('Warm bay light %d'%idx,(x,yy,5.3),(x,yy,0),650,3,(1,.71,.43))
    # Narrow rear roof band; front cut away for presentation.
    box('Rear roof band',(0,6.4,7.2),(4.6,3.1,.12),'steel',part)
    station=empty('Station_%02d'%(idx+1),(x,0,0),hall)
    station['module_width_m']=4.6
    box('Safety perimeter',(0,-.3,.018),(3.9,7.4,.035),'yellow',station)
    box('Bay floor',(0,-.3,.04),(3.7,7.2,.045),'steel',station)
    box('Dyno deck',(0,-.15,.18),(2.9,5.8,.28),'steel',station)
    for side in [-1,1]:
        box('Walk rail',(side*1.32,-.15,.335),(.26,5.7,.04),'silver',station)
        for yy in [-2.3,-1.5,-.7,.1,.9,1.7,2.5]:box('Deck grip',(side*1.32,yy,.36),(.23,.035,.015),'rubber',station,0)
    for axle in [-1.25,1.25]:
        for offset in [-.23,.23]:
            r=cylinder('RearRoller' if axle<0 else 'FrontRoller',(0,axle+offset,.38),.23,2.35,'silver',station,'X')
            r['animated_axis']='local Z'
            for xx in [-.95,-.5,0,.5,.95]: ring('Roller grooves',(xx,axle+offset,.38),.233,.225,.025,'steel',station,'X',24)
    # Short approach ramps with shaped side profile.
    verts=[(-1.45,-3.8,.06),(1.45,-3.8,.06),(-1.45,-3,.31),(1.45,-3,.31),(-1.45,-3,.06),(1.45,-3,.06)]
    mesh('Approach ramp',verts,[(0,1,3,2),(0,2,4),(1,5,3),(4,2,3,5),(0,4,5,1)],'steel',station)
    for side in [-1,1]:
        for k in range(4):box('Ramp caution',(side*1.25,-3.7+k*.18,.085+k*.055),(.14,.10,.02),'yellow',station,0)
    # Fan and stand, rotor separately editable.
    box('Fan base',(0,3.8,.12),(1.55,.9,.24),'yellow',station)
    for side in [-1,1]:box('Fan yoke',(side*.63,3.8,.7),(.12,.16,1.2),'steel',station)
    ring('Fan casing',(0,3.8,1.3),.7,.6,.35,'red',station)
    rotor=empty('FanRotor',(0,3.65,1.3),station)
    cylinder('Fan hub',(0,0,0),.16,.18,'silver',rotor,'Y')
    for a in range(6):
        theta=a*math.tau/6; blade=box('Fan blade',(.33*math.cos(theta),.04,.33*math.sin(theta)),(.58,.06,.15),'steel',rotor)
        blade.rotation_euler[1]=-theta
    for rr in [.28,.44,.59]:ring('Fan grille',(0,3.55,1.3),rr,rr-.012,.02,'silver',station)
    for angle in [0,math.pi/3,2*math.pi/3]:beam('Grille spoke',(-.6*math.cos(angle),3.53,1.3-.6*math.sin(angle)),(.6*math.cos(angle),3.53,1.3+.6*math.sin(angle)),.018,'silver',station)
    # Rear tool cabinet and perforated board.
    box('Tool chest',(0,6.65,.65),(2.6,.85,1.3),'red',station)
    box('Workbench oak top',(0,6.6,1.35),(2.8,1,.12),'wood',station)
    for z in [.25,.5,.75,1]:
        box('Drawer seam',(0,6.20,z),(2.5,.025,.025),'steel',station,0)
        for xx in [-.63,.63]:box('Drawer handle',(xx,6.14,z+.1),(.42,.08,.035),'silver',station)
    box('Pegboard',(0,7.48,2.25),(2.6,.1,1.25),'steel',station)
    for k in range(8):
        xx=-1.06+k*.3
        beam('Hanging wrench',(xx,7.35,1.95),(xx,7.35,2.45),.045,'silver',station)
        ring('Wrench head',(xx,7.35,2.48),.075,.04,.035,'silver',station)
    box('Telemetry frame',(0,7.30,3.75),(3.45,.22,1.35),'steel',station)
    box('Telemetry glass',(0,7.17,3.75),(3.24,.025,1.13),'screen',station)
    label('Bay number','0%d   /   DYNO'%(idx+1),(0,7.13,4.0),.25,'cream',station)
    label('Horsepower','READY   -- HP',(0,7.12,3.48),.25,'cyan',station)
    label('Station front number','0%d'%(idx+1),(0,-3.96,.19),.18,'cream',station)
    # Independent mobile control console.
    box('Console base',(1.65,2.6,.1),(.55,.65,.2),'steel',station)
    box('Console upright',(1.65,2.6,.72),(.13,.13,1.1),'steel',station)
    box('Control head',(1.65,2.6,1.35),(.6,.35,.48),'red',station)
    box('Control display',(1.65,2.41,1.4),(.42,.025,.24),'screen',station)
    cylinder('Emergency stop',(1.84,2.37,1.2),.05,.04,'yellow',station,'Y',12)

# Columns on structural module boundaries.
for i in range(5):
    x=-9.2+i*4.6
    for y in [7.5,-3.5]:
        box('Column foot',(x,y,.10),(.5,.5,.2),'steel',hall)
        box('I beam web',(x,y,3.5),(.12,.24,7),'steel',hall)
        for d in [-.15,.15]:box('I beam flange',(x+d,y,3.5),(.06,.38,7),'steel',hall)
        box('Column safety paint',(x,y,.8),(.36,.4,1.3),'yellow',hall)
# Fixed end sections: 4m each.
for sign in [-1,1]:
    end=empty('Office_End' if sign<0 else 'Storage_End',(sign*11.2,0,0),hall)
    box('End floor',(0,0,-.14),(4,16,.28),'floor',end)
    box('End rear wall',(0,7.9,3.8),(4,.3,7.6),'floor',end)
    box('Outer side wall',(sign*1.9,1.8,2.25),(.2,12.2,4.5),'grout',end)
    box('Low perimeter wall',(sign*1.9,-5.3,.65),(.2,2,1.3),'floor',end)
# Office glazing and door.
o=next(o for o in scene.objects if o.name.startswith('Office_End'))
box('Office shell',(0,5.2,1.4),(3.6,4.8,2.8),'cream',o)
box('Office front trim',(0,2.76,1.7),(3.65,.14,2.2),'steel',o)
for x in [-1.15,-.1]:box('Office window',(x,2.66,1.9),(.96,.06,1.3),'glass',o)
box('Office door', (1.02,2.65,1.27),(.95,.10,2.35),'wood',o)
box('Door window',(1.02,2.58,1.65),(.7,.04,.9),'glass',o)
box('Door handle',(1.35,2.5,1.1),(.05,.08,.25),'silver',o)
box('Office cornice',(0,2.65,2.95),(3.8,.25,.26),'red',o)
label('Office sign','SERVICE / OFFICE',(0,2.49,2.89),.19,'cream',o)
box('Reception counter',(0,1.1,.55),(2.9,.9,1.1),'red',o)
box('Reception top',(0,1.1,1.14),(3.1,1.1,.12),'wood',o)
box('Reception screen',(.4,1.1,1.5),(.65,.12,.42),'steel',o)
# Storage shelf and real hollow tires.
s=next(o for o in scene.objects if o.name.startswith('Storage_End'))
for xx in [-1.35,1.35]:box('Rack upright',(xx,6.5,1.7),(.1,.7,3.4),'red',s)
for z in [.25,1.35,2.45]:
    box('Rack shelf',(0,6.5,z),(2.8,1.1,.08),'steel',s)
    for xx in [-.9,0,.9]:ring('Stored tire',(xx,6.5,z+.43),.42,.23,.32,'rubber',s)
label('Parts sign','PARTS & TYRES',(0,7.4,3.9),.3,'cream',s)
for xx in [-.65,.65]:
    cylinder('Compressor foot',(xx,2.9,.18),.1,.36,'steel',s)
cylinder('Compressor tank',(0,2.9,.65),.43,2.0,'red',s,'X')
box('Compressor motor',(0,2.9,1.24),(.75,.5,.45),'steel',s)
for k in range(5):box('Cooling fin',(-.30+k*.15,2.9,1.24),(.035,.60,.48),'silver',s)
# Shared central signage; branding is a placeholder.
box('Header sign',(0,7.17,6.45),(8.5,.2,1.0),'steel',hall)
label('Workshop title','REDLINE  /  MOTOR WORKS',(0,7.03,6.35),.43,'cream',hall)
label('Workshop subtitle','D Y N O   •   S E R V I C E   •   P E R F O R M A N C E',(0,7.02,6.01),.13,'yellow',hall)
# Conduit along rear wall.
for z in [4.65,4.85]:beam('Copper service pipe',(-12.8,7.32,z),(12.8,7.32,z),.055,'wood',hall)
for xx in [-8,-4,0,4,8]:box('Pipe bracket',(xx,7.37,4.75),(.08,.18,.42),'steel',hall)
# Floor lanes and drains.
for x in [-9.4,9.4]:box('Pedestrian lane',(x,-.8,.008),(.09,13,.012),'yellow',hall,0)
for x in [-11.3,11.3]:
    box('Drain channel',(x,-3.8,.012),(2.8,.32,.02),'steel',hall,0)
    for k in range(20):box('Drain slot',(x-1.3+k*.135,-3.8,.025),(.045,.27,.008),'rubber',hall,0)
# Large soft fill from open facade, warm work lights provide interior contrast.
area('Front daylight', (0,-9,10),(0,3,1),3800,15,(.78,.87,1))
area('Office warm fill',(-10,0,6),(-11,3,0),700,4,(1,.67,.38))
area('Storage warm fill',(10,0,6),(11,3,0),700,4,(1,.67,.38))
world=bpy.data.worlds.new('Workshop world'); world.use_nodes=True; scene.world=world
bg=next(n for n in world.node_tree.nodes if n.type=='BACKGROUND'); bg.inputs['Color'].default_value=(.19,.22,.26,1); bg.inputs['Strength'].default_value=.35
camdata=bpy.data.cameras.new('Workshop presentation'); cam=bpy.data.objects.new('Workshop presentation',camdata); collection.objects.link(cam)
cam.location=(20,-29,20); cam.rotation_euler=(Vector((0,1.5,1.5))-cam.location).to_track_quat('-Z','Y').to_euler(); camdata.lens=43; scene.camera=cam
scene.render.resolution_x=1600; scene.render.resolution_y=1100; scene.render.resolution_percentage=100
scene.render.image_settings.file_format=enum(bpy.types.ImageFormatSettings,'file_format','PNG')
scene.render.filepath=str(ROOT/'previews/workshop_04_overview.png')
scene['presentation_note']='Front and forward roof cut away to show interior. No vehicle models yet.'
for a in bpy.context.screen.areas:
    if a.type=='VIEW_3D':
        a.spaces.active.region_3d.view_perspective=next(i.identifier for i in bpy.types.RegionView3D.bl_rna.properties['view_perspective'].enum_items if i.identifier=='CAMERA')
# Save as copy so the user's prior unsaved/default scene remains recoverable in this project.
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'WarmWorkshop_04.blend'),copy=True)
report={'scene':scene.name,'capacity':4,'bay_width_m':4.6,'building_width_m':26.4,'depth_m':16,'objects':len(scene.objects),'mesh_triangles':sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in scene.objects if o.type=='MESH'),'unity_integrated':False}
(ROOT/'design_report.json').write_text(json.dumps(report,indent=2))
print(json.dumps(report))
