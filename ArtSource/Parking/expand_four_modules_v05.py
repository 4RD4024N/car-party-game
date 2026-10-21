import bpy, math, ast
from mathutils import Vector, Matrix
s=bpy.context.scene
assert not bpy.data.collections.get('MODULE_C_36'), 'Already expanded'
original=list(s.objects)
C=bpy.data.collections.new('Expansion_Architecture');s.collection.children.link(C)
D=C; cache={};red=bpy.data.materials['Services | fire red']
src=open('/Users/barankoca/car-party-game/ArtSource/Parking/enclose_mall_parking.py').read()
for node in ast.parse(src).body:
 if isinstance(node,ast.FunctionDef) and node.name in ['box','text','camera']:
  exec(compile(ast.Module(body=[node],type_ignores=[]),'<helpers>','exec'))
cement=bpy.data.materials['Concrete | warm'];teal=bpy.data.materials['Zone A | petrol'];amber=bpy.data.materials['Safety | amber'];white=bpy.data.materials['Paint | ivory']
def clone(o,col,delta,name=None,parent=None):
 q=o.copy();q.data=o.data;q.name=name or o.name+'_Extension';col.objects.link(q)
 mw=o.matrix_world.copy();mw.translation+=Vector(delta);q.parent=None;q.matrix_parent_inverse=Matrix.Identity(4);q.matrix_world=mw
 if parent:
  q.parent=parent;q.matrix_parent_inverse=parent.matrix_world.inverted();q.matrix_world=mw
 return q
bpy.context.view_layer.update()
for old,new in [('A','C'),('B','D')]:
 source=bpy.data.collections['MODULE_'+old+'_36']; dest=bpy.data.collections.new('MODULE_'+new+'_36');s.collection.children.link(dest)
 root=bpy.data.objects.new('Module_'+new+'_MOVE_THIS',None);dest.objects.link(root);root.location=(0 if old=='A' else 45,-46,0);root['bay_count']=36;bpy.context.view_layer.update()
 for o in list(source.objects):
  if o.type=='EMPTY' and not o.get('role')=='parking_target':continue
  q=clone(o,dest,(0,-46,0),o.name.replace(old+'_',new+'_',1),root)
  if 'bay_id' in q:q['bay_id']=int(q['bay_id'])+72
 for o in list(bpy.data.collections['Ceiling_Toggle_For_Interior'].objects):
  if o.name.startswith(old+'_'):clone(o,bpy.data.collections['Ceiling_Toggle_For_Interior'],(0,-46,0),o.name.replace(old+'_',new+'_',1),root)
# Continue services and actual ceiling lights across both new modules.
for cname in ['Ceiling_Services_v02','Interior_Lighting_v02']:
 for o in list(bpy.data.collections[cname].objects):
  if 'Lobby' in o.name or 'Entry' in o.name:continue
  clone(o,C,(0,-46,0))
for o in original:
 if o.name.startswith(('Wayfinding','SignSuspension','Oil_Stain','Tire_Turning_Trace')):
  q=clone(o,C,(0,-46,0))
  if q.type=='FONT':
   q.data=o.data.copy();q.data.body=q.data.body.replace('A  /','C  /').replace('B  /','D  /')
# Extend side fences from existing west facade; both extensions have no openings.
west=[o for o in original if o.name.startswith(('Fence_','Facade_Pier')) and abs(o.matrix_world.translation.x+22.5)<.05 and abs(o.dimensions.x)<1]
for o in west:
 clone(o,C,(0,-46,0));clone(o,C,(90,-46,0))
# Relocate the former south perimeter onto the new southern edge, opening the join.
for o in original:
 p=o.matrix_world.translation
 if not o.parent and -23.5<p.y<-22.7 and o.dimensions.y<1 and not any(c.name.startswith('MODULE_') for c in o.users_collection):
  if o.type in {'MESH','FONT'}:o.location.y-=46
# Emergency doors/signs sit slightly inside the perimeter.
for o in original:
 if o.name.startswith(('EmergencyDoor','DoorPanicBar','ExitSign','ExitText')) and -23.5<o.location.y<-22.5:o.location.y-=46
for o in original:
 if o.name.startswith(('EndWall','End_UpperWall')):
  if o.hide_render:continue
  o.dimensions.y=92;o.location.y=-23
# New east low wall (the existing split wall and blocked ramp remain in B).
box('Expansion_East_Parapet',(67.65,-46,.65),(.35,46,1.3),cement)
# The old side stripe is now the outer C/D stripe.
for o in original:
 if o.name.startswith('Zone_') and 'WallBand' in o.name and o.location.y>-30:o.location.y-=46
# Lower floor / external street context follows the expanded footprint.
for o in original:
 if o.name=='Lower_Parking_Deck':o.dimensions.y=92;o.location.y=-23
 if o.name=='Street_Level':o.dimensions.y=300;o.location.y=-23
 if o.name.startswith(('Neighbour_','Street_Lane_Mark')) and o.location.y<-30:o.location.y-=46
 if o.name.startswith('Lower_Level_Structure') and o.location.y<0:clone(o,C,(0,-46,0))
for offset,label,ma in [(0,'C',teal),(45,'D',amber)]:
 box('Zone_'+label+'_Sign',(offset,-68.6,2.5),(6,.16,1.3),ma)
 text('Zone_'+label+'_Label',label+'  /  P1',(offset,-68.48,2.5),.65,white,(math.pi/2,0,math.pi))
 text('Zone_'+label+'_Caption','36 PARK YERI',(offset,-68.47,2.13),.22,white,(math.pi/2,0,math.pi))
# Mark four regions in the editor and keep all IDs contiguous for network cells.
bays=sorted([o for o in s.objects if o.get('role')=='parking_target'],key=lambda o:o['bay_id'])
assert len(bays)==144 and [o['bay_id'] for o in bays]==list(range(144))
s['bay_count']=144;s['module_count']=4;s['floor_dimensions_m']='90 x 92';s['module_origins']=[0,0,45,0,0,-46,45,-46]
cam=camera('FourModule_Interior',(20,-42,3),(3,-60,2),23);s.camera=cam
s.render.filepath='/Users/barankoca/car-party-game/ArtSource/Parking/MallParking_144_Interior_v05.png'
bpy.context.view_layer.update()
bpy.ops.wm.save_as_mainfile(filepath='/Users/barankoca/car-party-game/ArtSource/Parking/MallParking_144_v05.blend')
bpy.ops.render.render(write_still=True)
print('Four modules saved; 144 unique bays. 90 x 92 m floor; join open along side corridors.')
