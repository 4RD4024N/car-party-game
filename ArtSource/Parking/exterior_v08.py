import bpy, math, ast, random
s=bpy.context.scene
assert not bpy.data.collections.get('Exterior_Detail_v08')
C=bpy.data.collections.new('Exterior_Detail_v08');s.collection.children.link(C);cache={};rng=random.Random(28)
for node in ast.parse(open('/Users/barankoca/car-party-game/ArtSource/Parking/enclose_mall_parking.py').read()).body:
 if isinstance(node,ast.FunctionDef) and node.name in ['box','text']:
  exec(compile(ast.Module(body=[node],type_ignores=[]),'<helpers>','exec'))
def mat(name,color,rough=.75,em=0):
 m=bpy.data.materials.new(name);m.use_nodes=True;p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED');p.inputs['Base Color'].default_value=(*color,1);p.inputs['Roughness'].default_value=rough
 if em:p.inputs['Emission Color'].default_value=(*color,1);p.inputs['Emission Strength'].default_value=em
 return m
stone=mat('City | limestone',(.46,.40,.32));cool=mat('City | blue grey',(.25,.32,.37));brick=mat('City | terracotta',(.36,.19,.12));trim=mat('City | dark metal',(.075,.10,.12),.45);warm=mat('City | occupied windows',(.9,.56,.23),.35,.5);leaf=mat('City | foliage',(.12,.25,.09));bark=mat('City | bark',(.16,.1,.06));pave=mat('City | sidewalk',(.39,.39,.35));white=bpy.data.materials['Paint | ivory'];glass=bpy.data.materials['Exterior | windows'];teal=bpy.data.materials['Zone A | signature']
# Give existing buildings varied facades, roof caps and vertical bays.
for i,o in enumerate(sorted([o for o in s.objects if o.name.startswith('Neighbour_Building')],key=lambda o:o.name)):
 for slot in o.material_slots:slot.link='OBJECT';slot.material=[stone,cool,brick][i%3]
 x,y,z=o.location;w,d,h=o.dimensions;top=z+h/2
 box('City_RoofCap',(x,y,top+.15),(w+.5,d+.5,.3),trim)
 for dx in [-w/2+.4,w/2-.4]:box('City_FacadePier',(x+dx,y+d/2+.09,z),(.35,.18,h),pave)
 box('City_RooftopPlant',(x+2,y,top+.75),(3,2,1.2),trim)
 # Ground-floor shop frontage faces the road.
 box('City_ShopBand',(x,y+d/2+.15,-5.6),(w-.6,.18,1),teal if i%2 else trim)
 text('City_ShopName',['MARKET','OFIS','KAFE'][i%3],(x,y+d/2+.27,-5.8),.45,white,(math.pi/2,0,math.pi))
for o in list(s.objects):
 if o.name.startswith('Neighbour_Window') and rng.random()<.22:
  for slot in o.material_slots:slot.link='OBJECT';slot.material=warm
# Mall mass behind the north lobby; public deck and ramp remain untouched.
box('City_MallBody',(22.5,43,2),(91,30,20),stone)
for x in range(-20,68,6):box('City_MallPanelJoint',(x,27.92,4),(.10,.1,15),trim)
box('City_MallGlazing',(22.5,27.8,9),(85,.15,3.2),glass)
box('City_MallBrandPanel',(22.5,27.55,14),(26,.25,4),teal)
text('City_MallBrand','N O V A',(22.5,27.38,13.2),2.2,white)
for x in [-12,4,42,58]:box('City_MallVent',(x,40,12.9),(5,4,1.8),trim)
# Lower service road and pedestrian verge eight metres below the playing floor.
for y in [-76,-94]:box('City_Sidewalk',(22.5,y,-7.82),(180,3.2,.36),pave)
for x in range(-60,111,9):
 box('City_RoadDash',(x,-84,-8.01),(4,.17,.03),white)
for x in range(-55,111,22):
 box('City_LampPole',(x,-93,-4.2),(.12,.12,7.5),trim)
 box('City_LampArm',(x,-91.8,-.5),(.12,2.5,.12),trim)
 box('City_LampHead',(x,-90.6,-.57),(.48,.75,.13),warm)
# Low-poly tree crowns break up the facades without covering all open sky.
for x,y in [(-38,-78),(-10,-96),(18,-96),(48,-96),(78,-78),(-36,-42),(-40,0),(83,-45)]:
 box('City_TreeTrunk',(x,y,-4.5),(.36,.36,6.7),bark)
 for dx,dy,dz,sc in [(0,0,0,2.7),(1.5,.4,-.8,2),(-1.2,-.5,-.4,2.1)]:
  bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2,radius=1,location=(x+dx,y+dy,-.6+dz));o=bpy.context.object;o.name='City_TreeCrown';o.scale=(sc,sc*.85,sc*1.1);o.data.materials.append(leaf)
  for col in list(o.users_collection):col.objects.unlink(o)
  C.objects.link(o)
# Loading doors on the western mall end, visible through west openings.
for y in [33,44,55]:
 box('City_LoadingDoor',(-23.1,y,-5.2),(.15,5,5.3),trim)
 for z in [-7,-6,-5,-4,-3]:box('City_DoorSlat',(-23.21,y,z),(.08,4.7,.05),steel if (steel:=bpy.data.materials.get('Galvanised steel')) else trim)
bpy.ops.wm.save_as_mainfile(filepath='/Users/barankoca/car-party-game/ArtSource/Parking/MallParking_144_v08_Exterior.blend')
print('Exterior pass saved: mall, six dressed buildings, service road, lamps and eight trees.')
