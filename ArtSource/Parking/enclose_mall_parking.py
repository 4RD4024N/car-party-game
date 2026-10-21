import bpy, math
from mathutils import Vector, Matrix
s=bpy.context.scene
C=bpy.data.collections.new('Interior_Architecture_v02'); s.collection.children.link(C)
D=bpy.data.collections.new('Ceiling_Services_v02'); s.collection.children.link(D)
L=bpy.data.collections.new('Interior_Lighting_v02'); s.collection.children.link(L)
def material(name,c,metal=0,em=0):
 m=bpy.data.materials.new(name); m.diffuse_color=(*c,1); m.use_nodes=True
 p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED'); p.inputs['Base Color'].default_value=(*c,1); p.inputs['Roughness'].default_value=.55; p.inputs['Metallic'].default_value=metal
 if em: p.inputs['Emission Color'].default_value=(*c,1); p.inputs['Emission Strength'].default_value=em
 return m
cement=bpy.data.materials['Concrete | warm']; dark=bpy.data.materials['Rubber | charcoal']; teal=bpy.data.materials['Zone A | petrol']; amber=bpy.data.materials['Safety | amber']; white=bpy.data.materials['Paint | ivory']; steel=bpy.data.materials['Galvanised steel']; glow=bpy.data.materials['Luminaire | diffuser']
red=material('Services | fire red',(.5,.025,.018),.35); wall=material('Walls | light ivory',(.66,.69,.65)); exitmat=material('Emergency | green',(.025,.43,.18),em=.7)
cache={}
def box(name,loc,size,mat,c=C):
 key=tuple(size)
 if key not in cache:
  x,y,z=[t/2 for t in size]; me=bpy.data.meshes.new(name); me.from_pydata([(-x,-y,-z),(-x,-y,z),(-x,y,-z),(-x,y,z),(x,-y,-z),(x,-y,z),(x,y,-z),(x,y,z)],[],[(0,4,6,2),(1,3,7,5),(0,1,5,4),(2,6,7,3),(0,2,3,1),(4,5,7,6)]); me.update(); cache[key]=me
 o=bpy.data.objects.new(name,cache[key]); c.objects.link(o); o.location=loc
 if not o.data.materials: o.data.materials.append(mat)
 o.material_slots[0].link='OBJECT'; o.material_slots[0].material=mat; return o
def text(name,body,loc,size,mat,rot=(math.pi/2,0,0)):
 me=bpy.data.curves.new(name,'FONT'); me.body=body; me.align_x='CENTER'; me.size=size; me.extrude=.001; me.materials.append(mat); ob=bpy.data.objects.new(name,me); C.objects.link(ob); ob.location=loc; ob.rotation_euler=rot; return ob
def pipe(name,a,b,r,mat=red):
 a,b=Vector(a),Vector(b); length=(b-a).length; verts=[]
 for z in [-length/2,length/2]:
  for i in range(12): verts.append((r*math.cos(i*math.tau/12),r*math.sin(i*math.tau/12),z))
 faces=[tuple(reversed(range(12))),tuple(range(12,24))]+[(i,(i+1)%12,(i+1)%12+12,i+12) for i in range(12)]
 me=bpy.data.meshes.new(name); me.from_pydata(verts,[],faces); me.materials.append(mat); ob=bpy.data.objects.new(name,me); D.objects.link(ob); ob.location=(a+b)/2; ob.rotation_euler=(b-a).to_track_quat('Z','Y').to_euler(); return ob
# 6 m clear architecture, 5.2 m lighting; no camera-facing wall removal.
roof=bpy.data.collections['Ceiling_Toggle_For_Interior']; roof.hide_viewport=False; roof.hide_render=False
for label in ['A','B']:
 beams=sorted([o for o in roof.objects if o.name.startswith(label+'_CeilingBeam')],key=lambda o:o.name)
 for o,x in zip(beams,[-14.8,-4.8,4.8,14.8]):
  o.matrix_parent_inverse=Matrix.Identity(4); o.location=(x,0,5.65)
 for o in roof.objects:
  if o.name.startswith(label+'_CeilingSlab'):
   o.matrix_parent_inverse=Matrix.Identity(4); o.location=(0,0,6.05)
for o in list(s.objects):
 if o.name.startswith(('A_Column.','B_Column.')) or o.name in ['A_Column','B_Column']:
  o.scale.z=6/4.2; o.location.z=3
 if 'LightHousing' in o.name or 'LightDiffuser' in o.name: o.location.z+=1.5
 if 'SensorStem' in o.name:
  o.scale.z=5.2; o.location.z=4.55
# Entire perimeter, with a real opening for the glass entry lobby.
box('South_UpperWall',(22.5,-23.15,3.85),(90.6,.35,5.1),wall)
for x in [-22.65,67.65]: box('End_UpperWall',(x,0,3.85),(.35,46,5.1),wall)
for x in [-2,47]: box('North_UpperWall',(x,23.15,3.85),(41,.35,5.1),wall)
box('Entry_Lintel',(22.5,23.15,5.25),(8,.35,2.3),wall)
# Lobby extends beyond north edge, sealed at its existing glazed facade.
box('Lobby_Roof',(22.5,25,6.05),(16.4,4.5,.4),cement,D)
for x in [14.4,30.6]: box('Lobby_Return',(x,25,3),(.2,4.3,6),wall)
box('Lobby_UpperFacade',(22.5,26.95,5.4),(16.4,.3,1.5),wall)
# Zone accents on inward-facing walls.
for offset,ma,label in [(0,teal,'A'),(45,amber,'B')]:
 box('Zone_'+label+'_WallBand',(offset,-22.95,1.6),(44.9,.025,.42),ma)
 text('Zone_'+label+'_Large',label+'  /  P1',(offset,-22.91,2.6),1.15,ma,(math.pi/2,0,math.pi))
 # Long galvanized ventilation runs and red sprinkler mains.
 for y in [-9,9]:
  box('SupplyDuct',(offset,y,5.63),(43,.75,.5),steel,D)
  for x in [-18,-9,0,9,18]:
   box('DuctJoint',(offset+x,y,5.63),(.08,.82,.57),dark,D)
   box('SupplyGrille',(offset+x,y,5.36),(1,.55,.025),dark,D)
   for dx in [-.36,-.18,0,.18,.36]: box('GrilleSlat',(offset+x+dx,y,5.337),(.035,.52,.025),steel,D)
 pipe('Fire_Main',(offset-21,0,5.65),(offset+21,0,5.65),.075)
 for x in [-12,0,12]:
  pipe('SprinklerBranch',(offset+x,-20,5.65),(offset+x,20,5.65),.037)
  for y in [-18,-4,4,18]:
   pipe('SprinklerDrop',(offset+x,y,5.65),(offset+x,y,5.3),.023)
   box('SprinklerHead',(offset+x,y,5.28),(.15,.15,.035),steel,D)
 # Fixtures already modelled; area lights represent groups of lamps.
 for y in [-11,11]:
  for x in [-12,0,12]:
   ld=bpy.data.lights.new(f'Zone{label}_CeilingLight','AREA'); ld.energy=1500; ld.shape='RECTANGLE'; ld.size=9; ld.size_y=5; ld.color=(.84,.91,1)
   ob=bpy.data.objects.new(ld.name,ld); L.objects.link(ob); ob.location=(offset+x,y,5.1)
 # Hanging direction signs face both approaches.
 for y in [-11,11]:
  x=offset+16
  box('WayfindingPanel',(x,y,4.55),(.16,3.4,.85),ma)
  for dy in [-1.3,1.3]: pipe('SignSuspension',(x,y+dy,4.98),(x,y+dy,5.9),.018,steel)
  for sign in [-1,1]:
   text('Wayfinding',label+'  /  PARK',(x+sign*.09,y,4.55),.28,white,(math.pi/2,0,sign*math.pi/2))
   text('WayfindingSub','AVM  >',(x+sign*.09,y,4.24),.19,white,(math.pi/2,0,sign*math.pi/2))
# Wall-mounted safety and service details.
for x in [-18,18,40,63]:
 box('FireCabinet',(x,22.83,1.3),(1,.22,1.15),red)
 box('FireCabinetInset',(x,22.7,1.3),(.78,.025,.84),dark)
 text('FireLabel','YANGIN',(x,22.675,1.42),.13,white)
 text('FireLabel','FIRE',(x,22.675,1.16),.16,white)
for x in [-18,63]:
 box('EmergencyDoor',(x,-22.91,1.15),(1.2,.08,2.3),teal)
 box('DoorPanicBar',(x,-22.83,1.05),(.9,.06,.05),steel)
 box('ExitSign',(x,-22.85,2.65),(1.3,.08,.36),exitmat)
 text('ExitText','EXIT  >',(x,-22.79,2.53),.21,white,(math.pi/2,0,math.pi))
# Entrance lighting and strip over walkway.
ld=bpy.data.lights.new('Entry_WarmLight','AREA'); ld.energy=900; ld.size=7; ld.color=(1,.83,.6)
o=bpy.data.objects.new(ld.name,ld); L.objects.link(o); o.location=(22.5,24.8,5.5)
box('EntryLinearLight',(22.5,24,5.6),(7,.2,.1),glow,D)
# Preview sun no longer needed in enclosed scene.
for o in s.objects:
 if o.name=='Preview_Sun': o.hide_render=True; o.hide_set(True)
# Interior camera, roughly chase-camera height; not a gameplay camera implementation.
def camera(name,pos,target,lens):
 d=bpy.data.cameras.new(name); d.lens=lens; d.clip_start=.1; d.clip_end=250
 o=bpy.data.objects.new(name,d); s.collection.objects.link(o); o.location=pos; o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler(); return o
cam=camera('Interior_Chase_Preview',(-18,-11.5,2.65),(18,-4,2.45),24)
camera('Interior_Entry_Preview',(22.5,7,2.7),(22.5,25,2.6),25)
s.camera=cam
s.render.resolution_x=1440; s.render.resolution_y=900; s.render.resolution_percentage=85
s.render.image_settings.file_format='PNG'; s.render.filepath='/Users/barankoca/car-party-game/ArtSource/Parking/MallParking_Interior_v02.png'
s['ceiling_height_m']=5.85; s['stage']='Enclosed mall environment; gameplay and camera collision untested'
for area in bpy.context.screen.areas:
 if area.type=='VIEW_3D':
  area.spaces.active.region_3d.view_perspective='CAMERA'
  area.spaces.active.shading.type='MATERIAL'
  area.spaces.active.shading.use_scene_world=True; area.spaces.active.shading.use_scene_lights=True
bpy.context.view_layer.update()
assert len([o for o in s.objects if o.get('role')=='parking_target'])==72
bpy.ops.wm.save_as_mainfile(filepath='/Users/barankoca/car-party-game/ArtSource/Parking/MallParking_72_v02_Enclosed.blend')
bpy.ops.render.render(write_still=True)
print('Enclosed version saved. Roof visible. 72 parking anchors preserved. Interior rendered.')
