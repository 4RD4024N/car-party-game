import bpy, math, random, ast
from mathutils import Vector
s=bpy.context.scene
# Reuse only helper definitions, without rerunning the previous scene build.
src=open('/Users/barankoca/car-party-game/ArtSource/Parking/enclose_mall_parking.py').read()
C=bpy.data.collections.new('Midlevel_Architecture_v03'); s.collection.children.link(C)
D=bpy.data.collections.new('Midlevel_Details_v03'); s.collection.children.link(D)
cache={}
red=bpy.data.materials['Services | fire red']
for node in ast.parse(src).body:
 if isinstance(node,ast.FunctionDef) and node.name in ['box','text','pipe','material','camera']:
  exec(compile(ast.Module(body=[node],type_ignores=[]),'<helpers>','exec'))
cement=bpy.data.materials['Concrete | warm']; steel=bpy.data.materials['Galvanised steel']; dark=bpy.data.materials['Rubber | charcoal']; amber=bpy.data.materials['Safety | amber']; white=bpy.data.materials['Paint | ivory']; teal=bpy.data.materials['Zone A | petrol']
# All procedural textures are embedded in the blend, no external file dependencies.
def weather(m,lo,hi,scale,bump=.07):
 n=m.node_tree.nodes; l=m.node_tree.links; p=next(x for x in n if x.type=='BSDF_PRINCIPLED')
 tc=n.new('ShaderNodeTexCoord'); noise=n.new('ShaderNodeTexNoise'); noise.inputs['Scale'].default_value=scale; noise.inputs['Detail'].default_value=4; noise.inputs['Roughness'].default_value=.75
 l.new(tc.outputs['Object'],noise.inputs['Vector']); ramp=n.new('ShaderNodeValToRGB'); ramp.color_ramp.elements[0].position=.22; ramp.color_ramp.elements[0].color=(*lo,1); ramp.color_ramp.elements[1].position=.8; ramp.color_ramp.elements[1].color=(*hi,1); l.new(noise.outputs['Fac'],ramp.inputs[0]); l.new(ramp.outputs['Color'],p.inputs['Base Color'])
 fine=n.new('ShaderNodeTexNoise'); fine.inputs['Scale'].default_value=45; fine.inputs['Detail'].default_value=2; l.new(tc.outputs['Object'],fine.inputs['Vector']); b=n.new('ShaderNodeBump'); b.inputs['Strength'].default_value=.28; b.inputs['Distance'].default_value=bump; l.new(fine.outputs['Fac'],b.inputs['Height']); l.new(b.outputs[0],p.inputs['Normal']); p.inputs['Roughness'].default_value=.88
weather(bpy.data.materials['Concrete | graphite'],(.085,.085,.075),(.26,.27,.25),.55,.035)
weather(cement,(.27,.27,.235),(.62,.62,.56),1.2,.025)
weather(bpy.data.materials['Walls | light ivory'],(.32,.33,.29),(.68,.69,.62),.8,.025)
weather(white,(.37,.37,.32),(.86,.87,.78),9,.005)
# Large open sides above existing crash parapets, solid mall facade retained north.
for o in list(s.objects):
 if o.name.startswith('South_UpperWall') or o.name.startswith('End_UpperWall'):
  o.dimensions.z=.7; o.location.z=5.7
 if o.name.startswith('Zone_') and ('WallBand' in o.name): o.location.z=.9
 if o.name.startswith('Zone_') and ('Large' in o.name): o.hide_render=True; o.hide_set(True)
# Remove only east parapet to make actual ramp opening; replace with split segments.
for o in list(s.objects):
 if o.name.startswith('EndWall') and o.location.x>60:
  o.hide_render=True; o.hide_set(True)
for y,length in [(-19,8),(8,30)]: box('East_Parapet_Split',(67.65,y,.65),(.35,length,1.3),cement)
# Welded-wire perimeter panels between concrete piers.
def fence(a,b):
 a,b=Vector(a),Vector(b); length=(b-a).length; direction=(b-a).normalized(); count=math.ceil(length/4)
 for i in range(count+1):
  q=a+(b-a)*i/count; box('Facade_Pier',(q.x,q.y,3.05),(.32,.32,6.1),cement)
 for z in [1.4,3.7]: pipe('Fence_Frame',(a.x,a.y,z),(b.x,b.y,z),.035,steel)
 for i in range(int(length/.22)+1):
  q=a+direction*i*.22; pipe('Fence_Vertical',(q.x,q.y,1.4),(q.x,q.y,3.7),.007,steel)
 for z in [1.6+i*.22 for i in range(10)]: pipe('Fence_Horizontal',(a.x,a.y,z),(b.x,b.y,z),.007,steel)
fence((-22.5,-23,0),(67.5,-23,0)); fence((-22.5,-23,0),(-22.5,23,0)); fence((67.5,-23,0),(67.5,-15,0)); fence((67.5,-7,0),(67.5,23,0))
# Solid backing around emergency doors inside otherwise open facade.
for x in [-18,63]: box('EmergencyDoor_Back',(x,-23.02,1.6),(1.65,.12,3.2),cement)
# Ramp rises outside the main ceiling footprint; 30 m run / 6 m rise.
def slope(name,x1,x2,y,width,z1,z2,thick,ma):
 vs=[(x1,y-width/2,z1),(x1,y+width/2,z1),(x2,y+width/2,z2),(x2,y-width/2,z2)]
 vs+= [(x,y,z-thick) for x,y,z in vs]
 me=bpy.data.meshes.new(name); me.from_pydata(vs,[],[(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]); me.materials.append(ma); o=bpy.data.objects.new(name,me); C.objects.link(o); o['visual_only']=True; return o
slope('Upper_Ramp_Deck',67.5,97.5,-11,8,0,6,.4,bpy.data.materials['Concrete | graphite'])
slope('Upper_Ramp_Canopy',67.5,97.5,-11,8.6,5.85,11.85,.35,cement)
box('Upper_Landing',(100.5,-11,5.8),(6,8,.4),cement)
for y in [-15.15,-6.85]:
 slope('Ramp_Concrete_Guard',67.5,97.5,y,.3,1.3,7.3,1.3,cement)
 pipe('Ramp_Guardrail',(67.5,y,1.5),(97.5,y,7.5),.055,steel)
 for x in [70,80,90,97]:
  z=(x-67.5)*.2; box('Ramp_Support',(x,y,(z-8)/2),(.6,.6,z+8),cement)
  pipe('Ramp_Canopy_Post',(x,y,z+1.3),(x,y,z+5.85),.08,steel)
# Physical-looking blocked entry: concrete jersey-style barriers and striped gate.
for y in [-13.7,-11,-8.3]:
 box('Ramp_Block_Base',(68.3,y,.18),(.85,2.35,.36),cement)
 box('Ramp_Block',(68.3,y,.67),(.45,2.35,.75),amber)
 for yy in [-.8,-.4,0,.4,.8]:
  ob=box('Barrier_BlackStripe',(68.06,y+yy,.68),(.018,.19,.67),dark); ob.rotation_euler.x=-.35
for y in [-14.7,-7.3]: box('Gate_Post',(68.4,y,1.3),(.22,.22,2.6),red)
box('Closed_Gate',(68.4,-11,1.9),(.16,7.6,.16),red)
box('Ramp_Overhead_Sign',(67.65,-11,4.2),(.2,6.8,1.05),teal)
text('Ramp_Sign','P2  /  UST KAT',(67.52,-11,4.3),.47,white,(math.pi/2,0,-math.pi/2))
text('Ramp_Closure','GECIS KAPALI',(67.51,-11,3.9),.27,amber,(math.pi/2,0,-math.pi/2))
# Dark destination screen makes the visual ramp terminate cleanly.
box('Upper_Level_Closed_Shutter',(103.4,-11,8),( .2,8,4),dark)
for z in [6.2+i*.25 for i in range(15)]: box('ShutterSlat',(103.26,-11,z),(.05,7.8,.05),steel)
# Exterior is below the parking deck, establishing a middle-floor viewpoint.
OUT=bpy.data.collections.new('Exterior_Context_Below_Deck'); s.collection.children.link(OUT)
ground=material('Exterior | asphalt',(.085,.1,.105)); building=material('Exterior | pale building',(.38,.43,.45)); glass=material('Exterior | windows',(.09,.2,.24),.4)
box('Street_Level',(25,0,-8.3),(240,200,.5),ground,OUT)
for x in [-22.5,0,22.5,45,67.5]:
 for y in [-23,23]: box('Lower_Level_Structure',(x,y,-4),(.8,.8,8),cement,OUT)
# Visible slab edge below parapet, lower deck, and street lane marks.
box('Lower_Parking_Deck',(22.5,0,-4),(90,46,.35),cement,OUT)
for x in range(-60,120,8): box('Street_Lane_Mark',(x,-40,-8.025),(3,.16,.025),white,OUT)
for x,y,h,w in [(-45,-65,19,18),(-12,-70,26,22),(25,-64,15,23),(60,-72,31,20),(95,-60,22,15),(-60,12,24,20)]:
 box('Neighbour_Building',(x,y,-8+h/2),(w,15,h),building,OUT)
 for z in range(-4,int(h-8),4):
  for dx in range(-int(w/2)+2,int(w/2)-1,4): box('Neighbour_Window',(x+dx,y+7.53,z),(2,.035,1.7),glass,OUT)
# Surface stains and broken tire traces, kept clear enough to read bay markings.
rng=random.Random(72); grime=material('Oil and rubber residue',(.055,.052,.042)); weather(grime,(.035,.032,.025),(.12,.11,.085),7,.006)
def patch(name,x,y,rx,ry):
 vs=[(x,y,.008)]; count=22
 for i in range(count):
  a=math.tau*i/count; r=rng.uniform(.7,1.05); vs.append((x+math.cos(a)*rx*r,y+math.sin(a)*ry*r,.008))
 me=bpy.data.meshes.new(name); me.from_pydata(vs,[],[(0,i+1,(i+1)%count+1) for i in range(count)]); me.materials.append(grime); o=bpy.data.objects.new(name,me); D.objects.link(o)
for offset in [0,45]:
 for i in range(16): patch('Oil_Stain',offset+rng.choice([-12.8,-9.6,-6.4,-3.2,0,3.2,6.4,9.6,12.8])+rng.uniform(-.5,.5),rng.choice([-18,-4,4,18]),rng.uniform(.15,.55),rng.uniform(.2,.75))
 for y in [-11,11]:
  for lane in [-1.6,1.6]:
   for i in range(9):
    x=offset-12+i*3+rng.uniform(-.3,.3)
    box('Broken_Tire_Trace',(x,y+lane,.007),(rng.uniform(.7,2.1),.13,.006),grime,D)
# Vertical drip texture using stretched object coordinates.
drip=material('Parapet | rain streaks',(.2,.21,.18)); weather(drip,(.12,.14,.11),(.47,.48,.41),1,.01)
n=drip.node_tree.nodes; links=drip.node_tree.links; noise=next(q for q in n if q.type=='TEX_NOISE'); tc=next(q for q in n if q.type=='TEX_COORD'); vm=n.new('ShaderNodeVectorMath'); vm.operation='MULTIPLY'; vm.inputs[1].default_value=(14,14,.5); links.new(tc.outputs['Object'],vm.inputs[0]); links.new(vm.outputs[0],noise.inputs['Vector'])
for x in range(-20,67,4): box('RainStreak_Parapet',(x,-22.982,.72),(1.3,.018,1.05),drip,D)
# Daylight supplements electric lighting.
world=s.world; bg=next(n for n in world.node_tree.nodes if n.type=='BACKGROUND'); bg.inputs['Color'].default_value=(.55,.69,.85,1); bg.inputs['Strength'].default_value=.65
sun=bpy.data.objects.get('Preview_Sun'); sun.hide_render=False; sun.hide_set(False); sun.data.energy=1.8; sun.rotation_euler=(.5,-.45,-.6)
for x in [0,30,60]:
 ld=bpy.data.lights.new('Facade_Daylight','AREA'); ld.energy=2300; ld.shape='RECTANGLE'; ld.size=20; ld.size_y=3; ld.color=(.72,.84,1)
 ob=bpy.data.objects.new(ld.name,ld); C.objects.link(ob); ob.location=(x,-24,3.8); ob.rotation_euler=(Vector((x,-6,1))-ob.location).to_track_quat('-Z','Y').to_euler()
camera('Midlevel_Ramp_Preview',(50,-17,2.8),(78,-10,3.2),23)
camera('Midlevel_OpenSide_Preview',(-17,-8,2.7),(12,-20,2.5),23)
s.camera=bpy.data.objects['Midlevel_Ramp_Preview']; s.render.filepath='/Users/barankoca/car-party-game/ArtSource/Parking/MallParking_Ramp_v03.png'
s['stage']='Midlevel open-sided parking; procedural weathering; blocked decorative upper ramp.'
bpy.context.view_layer.update()
assert len([o for o in s.objects if o.get('role')=='parking_target'])==72
bpy.ops.wm.save_as_mainfile(filepath='/Users/barankoca/car-party-game/ArtSource/Parking/MallParking_72_v03_Midlevel.blend')
bpy.ops.render.render(write_still=True)
print('v03 saved: 72 targets, open sides, exterior below deck, blocked ramp, embedded procedural weathering.')
