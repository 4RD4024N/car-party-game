import bpy, math, json, os
from mathutils import Vector, Quaternion
OUT='/Users/barankoca/car-party-game/ArtSource/Parking'
scene=bpy.data.scenes.new('Mall_Parking_72')
bpy.context.window.scene=scene
scene['description']='Two reusable 36-bay mall modules. Preview indicators only; gameplay integration pending.'
def coll(name, parent=None):
 c=bpy.data.collections.new(name); (parent.children if parent else scene.collection.children).link(c); return c
A=coll('MODULE_A_36'); ENV=coll('Mall_Perimeter'); PRE=coll('Presentation'); ROOF=coll('Ceiling_Toggle_For_Interior')
def mat(name,color,metal=0,rough=.65,em=0):
 m=bpy.data.materials.new(name); m.diffuse_color=(*color,1); m.use_nodes=True
 p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED'); p.inputs['Base Color'].default_value=(*color,1); p.inputs['Roughness'].default_value=rough; p.inputs['Metallic'].default_value=metal
 if em: p.inputs['Emission Color'].default_value=(*color,1); p.inputs['Emission Strength'].default_value=em
 return m
floor=mat('Concrete | graphite',(.19,.23,.25)); concrete=mat('Concrete | warm',(.55,.58,.57)); white=mat('Paint | ivory',(.88,.92,.87)); teal=mat('Zone A | petrol',(.025,.42,.42)); amber=mat('Safety | amber',(.96,.55,.055)); black=mat('Rubber | charcoal',(.035,.045,.055)); steel=mat('Galvanised steel',(.32,.4,.44),.7,.32); green=mat('Indicator | AVAILABLE',(.04,1,.23),em=3); red=mat('Indicator | OCCUPIED',(1,.035,.015),em=3); lamp=mat('Luminaire | diffuser',(.77,.9,1),em=2); blue=mat('Glazing | blue',(.035,.15,.22),.45,.2)
meshcache={}
def box(name,loc,size,ma,c=A):
 key=tuple(size)
 if key not in meshcache:
  x,y,z=[v/2 for v in size]; me=bpy.data.meshes.new('BoxGeometry'); me.from_pydata([(-x,-y,-z),(-x,-y,z),(-x,y,-z),(-x,y,z),(x,-y,-z),(x,-y,z),(x,y,-z),(x,y,z)],[],[(0,4,6,2),(1,3,7,5),(0,1,5,4),(2,6,7,3),(0,2,3,1),(4,5,7,6)]); me.update(); meshcache[key]=me
 o=bpy.data.objects.new(name,meshcache[key]); c.objects.link(o); o.location=loc
 if not o.data.materials: o.data.materials.append(ma)
 o.material_slots[0].link='OBJECT'; o.material_slots[0].material=ma
 return o
def text(name,body,loc,size,ma,c=A,rot=(0,0,0)):
 d=bpy.data.curves.new(name,'FONT'); d.body=body; d.size=size; d.align_x='CENTER'; d.extrude=.001
 o=bpy.data.objects.new(name,d); c.objects.link(o); o.location=loc; o.rotation_euler=rot; d.materials.append(ma); return o
def rod(name,a,b,r,ma,c=A):
 a,b=Vector(a),Vector(b); o=box(name,(a+b)/2,(r,r,(b-a).length),ma,c); o.rotation_euler=(b-a).to_track_quat('Z','Y').to_euler(); return o
def cone(name,x,y,c=ENV):
 box(name+'_base',(x,y,.06),(.65,.65,.12),black,c)
 verts=[]
 for z,r in [(.12,.25),(.48,.13),(.61,.09),(.85,.035)]:
  for i in range(12):
   a=i*math.tau/12; verts.append((x+r*math.cos(a),y+r*math.sin(a),z))
 faces=[]
 for k in range(3):
  for i in range(12): faces.append((k*12+i,k*12+(i+1)%12,(k+1)*12+(i+1)%12,(k+1)*12+i))
 me=bpy.data.meshes.new(name); me.from_pydata(verts,[],faces); me.materials.append(amber); me.materials.append(white)
 for p in me.polygons: p.material_index=1 if 12<=p.index<24 else 0
 o=bpy.data.objects.new(name,me); c.objects.link(o)
# 45 x 46 m tile; 3.2 x 6 m spaces, 8 m drive aisles.
box('A_Floor',(0,0,-.18),(45,46,.36),floor)
box('A_CentralPedestrianIsland',(0,0,.08),(30.4,2,.16),concrete)
for y in [-22,22]: box('A_BackWalkway',(0,y,.08),(30.4,2,.16),concrete)
bays=[]
for row,y in enumerate([-18,-4,4,18]):
 into=-1 if row in (0,2) else 1
 for j in range(10): box('A_ParkingLine',(-14.4+j*3.2,y,.018),(.10,6,.025),white)
 for j in range(9):
  x=(j-4)*3.2; n=row*9+j+1; ident=f'A_{n:02d}'
  box(ident+'_BackLine',(x,y+into*2.96,.02),(3.2,.10,.028),white)
  stop=box(ident+'_WheelStop',(x,y+into*2.45,.13),(1.8,.25,.26),black)
  for dx in [-.56,.56]: box(ident+'_StopReflector',(x+dx,y+into*2.45,.267),(.34,.26,.015),amber)
  text(ident+'_Number',f'{n:02d}',(x,y-into*1.85,.036),.5,white,rot=(0,0,math.pi if into==-1 else 0))
  o=bpy.data.objects.new(ident+'_ParkingAnchor',None); A.objects.link(o); o.location=(x,y,0); o['bay_id']=n-1; o['bay_width']=3.2; o['bay_depth']=6.; o['into_y']=into; o['role']='parking_target'
  fy=y-into*2.7
  rod(ident+'_SensorStem',(x,fy,3.75),(x,fy,3.25),.045,steel)
  box(ident+'_SensorHousing',(x,fy,3.2),(.38,.32,.16),black)
  led=box(ident+'_StatusLens',(x,fy-into*.17,3.2),(.26,.035,.09),green if n%5 else red); led['preview_only']=True; led['bay_id']=n-1
  box(ident+'_DownLens',(x,fy,3.11),(.22,.18,.02),green if n%5 else red)
  bays.append({'id':ident,'position':[x,y,0],'into':[0,into,0],'size':[3.2,6]})
# Columns are on islands, outside all target rectangles.
for y in [-22,0,22]:
 for x in [-14.8,-4.8,4.8,14.8]:
  box('A_Column',(x,y,2.1),(.65,.65,4.2),concrete)
  box('A_ColumnColour',(x,y,1.25),(.67,.67,1.3),teal)
  box('A_ColumnFoot',(x,y,.22),(.82,.82,.44),black)
  for side in [-1,1]:
   text('A_ColumnLabel','P1',(x,y+side*.342,2.25),.27,white,rot=(math.pi/2,0,math.pi if side==1 else 0))
for y in [-11,11]:
 for x in [-12.8,-6.4,0,6.4,12.8]:
  box('A_LightHousing',(x,y,3.85),(2.5,.3,.15),black)
  box('A_LightDiffuser',(x,y,3.765),(2.3,.24,.025),lamp)
 for x in [-10,0,10]:
  box('A_LaneDash',(x,y,.022),(2,.09,.025),amber)
 # arrows are mesh marks on floor
 for x in [-8,8]:
  for dy,direction in [(-2.1,1),(2.1,-1)]:
   xx=x; yy=y+dy
   me=bpy.data.meshes.new('Arrow'); vs=[(-.8,-.12,0),(.25,-.12,0),(.25,-.4,0),(.9,0,0),(.25,.4,0),(.25,.12,0),(-.8,.12,0)]; me.from_pydata([(xx+vx*direction,yy+vy,.037) for vx,vy,vz in vs],[],[tuple(range(7))]); me.materials.append(white); o=bpy.data.objects.new('A_DirectionArrow',me); A.objects.link(o)
for x in [-14.8,-4.8,4.8,14.8]: box('A_CeilingBeam',(x,0,4.15),(.45,46,.4),concrete,ROOF)
box('A_CeilingSlab',(0,0,4.55),(45,46,.4),concrete,ROOF)
# Module B linked duplicates: shared meshes, distinct named targets and material slots.
B=coll('MODULE_B_36')
for o in list(A.objects):
 q=o.copy(); q.data=o.data; q.name=o.name.replace('A_','B_',1); B.objects.link(q); q.location.x+=45
 if 'bay_id' in q: q['bay_id']=int(q['bay_id'])+36
for o in list(ROOF.objects):
 q=o.copy(); q.data=o.data; q.name=o.name.replace('A_','B_',1); q.location.x+=45; ROOF.objects.link(q)
ROOF.hide_render=True; ROOF.hide_viewport=True
for b in list(bays): bays.append(dict(b,id=b['id'].replace('A_','B_'),position=[b['position'][0]+45,b['position'][1],0]))
# Low perimeter for readable cutaway; north side is the mall facade.
for y in [-23.15,23.15]: box('Perimeter',(22.5,y,.65),(90.6,.3,1.3),concrete,ENV)
for x in [-22.65,67.65]: box('EndWall',(x,0,.65),(.3,46,1.3),concrete,ENV)
for y in [-23.32,22.98]: box('PerimeterStripe',(22.5,y,.9),(90,.025,.26),teal,ENV)
# Entrance centered between modules, outside the circulation area.
box('Mall_Entry_Platform',(22.5,25,.15),(16,4,.3),concrete,ENV)
box('Mall_Entry_Back',(22.5,27,2.4),(16,.3,4.8),black,ENV)
for x in [16.5,19.5,22.5,25.5,28.5]:
 box('Mall_Glass',(x,26.8,2),(2.8,.12,3.7),blue,ENV)
 box('DoorFrame',(x-1.45,26.67,2),(.09,.15,4),steel,ENV)
box('Entry_Header',(22.5,26.5,4.25),(16,.5,.8),teal,ENV)
text('Mall_Name','NOVA  /  AVM',(22.5,26.22,4.05),.58,white,ENV,(math.pi/2,0,0))
text('Entry_Subtitle','GIRIS   /   ENTRANCE',(22.5,26.61,2.9),.25,white,ENV,(math.pi/2,0,0))
# pedestrian crossing through the broad shared side aisle
for y in range(15,24): box('ZebraCrossing',(22.5,y,.03),(4,.45,.03),white,ENV)
# remove short facade barrier across entrance by splitting existing north perimeter
for o in list(ENV.objects):
 if o.name.startswith('Perimeter') and o.location.y>22:
  ENV.objects.unlink(o)
for x,w in [(-2,41),(47,41)]:
 box('NorthWall',(x,23.15,.65),(w,.3,1.3),concrete,ENV)
 box('NorthStripe',(x,22.98,.9),(w,.03,.26),teal,ENV)
# area signs on back wall
for x,label in [(0,'A'),(45,'B')]:
 box('ZoneSign',(x,22.7,2.6),(6,.22,1.5),teal if label=='A' else amber,ENV)
 text('ZoneLetter',label+'  /  P1',(x,22.56,2.65),.65,white,ENV,(math.pi/2,0,0))
 text('ZoneSub','36 PARK YERI',(x,22.55,2.17),.23,white,ENV,(math.pi/2,0,0))
# prop clusters off the drive lanes
for x,y in [(15.7,24.1),(29.3,24.1),(-17,21),(63,21)]: cone('TrafficCone',x,y)
for x in [14,31]:
 box('Bollard',(x,24, .55),(.16,.16,1.1),steel,ENV)
 box('BollardBand',(x,24,.78),(.18,.18,.14),amber,ENV)
# shopping carts, wire baskets and handles
for k in range(3):
 x=33+k*.95; y=25
 for dx in [-.27,.27]:
  rod('CartLeg',(x+dx,y-.4,.18),(x+dx,y+.3,.85),.045,steel,ENV)
  rod('CartRail',(x+dx,y-.4,.5),(x+dx,y+.4,.5),.045,steel,ENV)
  for dy in [-.35,.35]: box('CartWheel',(x+dx,y+dy,.12),(.10,.18,.23),black,ENV)
 for z in [.55,.95]:
  for dy in [-.4,.4]: rod('BasketRim',(x-.3,y+dy,z),(x+.3,y+dy,z),.025,steel,ENV)
  for dx in [-.3,.3]: rod('BasketRim',(x+dx,y-.4,z),(x+dx,y+.4,z),.025,steel,ENV)
 for dx in [-.3,-.15,0,.15,.3]:
  for dy in [-.4,.4]: rod('BasketWire',(x+dx,y+dy,.55),(x+dx,y+dy,.95),.012,steel,ENV)
 for dy in [-.4,-.2,0,.2,.4]:
  for dx in [-.3,.3]: rod('BasketWire',(x+dx,y+dy,.55),(x+dx,y+dy,.95),.012,steel,ENV)
 rod('CartHandle',(x-.33,y+.5,1.04),(x+.33,y+.5,1.04),.055,teal,ENV)
for x in [10,39]:
 box('PaymentMachine',(x,25,.95),(.7,.55,1.9),black,ENV)
 box('PaymentScreen',(x,24.71,1.3),(.5,.025,.38),lamp,ENV)
 text('PaymentLabel','P / PAY',(x,24.7,1.68),.14,white,ENV,(math.pi/2,0,0))
# Eight start markers: editor-only empties.
SP=coll('Gameplay_Anchors')
for i in range(8):
 o=bpy.data.objects.new(f'Spawn_{i+1:02}',None); SP.objects.link(o); o.location=(-10+(i%4)*7,-11 if i<4 else 11,.2); o['role']='player_spawn'
# Presentation camera + lighting
world=bpy.data.worlds.new('Mall_Preview_World'); world.use_nodes=True; scene.world=world
bg=next(n for n in world.node_tree.nodes if n.type=='BACKGROUND'); bg.inputs['Color'].default_value=(.55,.65,.8,1); bg.inputs['Strength'].default_value=.5
ld=bpy.data.lights.new('Preview_Sun','SUN'); ld.energy=2.2; ob=bpy.data.objects.new('Preview_Sun',ld); PRE.objects.link(ob); ob.rotation_euler=(.4,-.6,-.3)
camd=bpy.data.cameras.new('Overview'); cam=bpy.data.objects.new('Overview',camd); PRE.objects.link(cam); cam.location=(92,-102,100); target=Vector((22.5,1,0)); cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler(); camd.type='ORTHO'; camd.ortho_scale=112; scene.camera=cam
scene.render.resolution_x=1600; scene.render.resolution_y=1050; scene.render.resolution_percentage=100
for area in bpy.context.screen.areas:
 if area.type=='VIEW_3D':
  area.spaces.active.region_3d.view_perspective='CAMERA'
  area.spaces.active.shading.color_type='MATERIAL'
scene['module_dimensions_m']='45 x 46'; scene['bay_count']=72
with open(OUT+'/parking_layout.json','w') as f: json.dump({'coordinate_system':'Blender Z-up; map to Unity (x,z,y)','module_size':[45,46],'bay_size':[3.2,6],'bays':bays},f,indent=2)
bpy.ops.wm.save_as_mainfile(filepath=OUT+'/MallParking_72_v01.blend')
print('CREATED',len(scene.objects),'objects; bays',len(bays),'file',bpy.data.filepath)
