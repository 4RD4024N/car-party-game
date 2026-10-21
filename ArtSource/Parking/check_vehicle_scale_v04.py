import bpy, math, json
from mathutils import Vector
s=bpy.context.scene
c=bpy.data.collections.get('Scale_Check_W124')
if c is None:
 c=bpy.data.collections.new('Scale_Check_W124'); s.collection.children.link(c)
 with bpy.data.libraries.load('/Users/barankoca/car-party-game/ArtSource/RealCars/mercedes-w124.blend',link=False) as (src,dst): dst.objects=src.objects
 for o in dst.objects:
  if o: c.objects.link(o)
root=next(o for o in c.objects if not o.parent)
root.location=(0,0,0); root.rotation_euler=(0,0,0); root.scale=(1,1,1)
bpy.context.view_layer.update()
def bounds(objects):
 pts=[o.matrix_world@Vector(v) for o in objects if o.type=='MESH' for v in o.bound_box]
 return Vector([min(p[i] for p in pts) for i in range(3)]),Vector([max(p[i] for p in pts) for i in range(3)])
lo,hi=bounds(c.objects); size=hi-lo
root.location=Vector((0,-18,0))-Vector(((lo.x+hi.x)/2,(lo.y+hi.y)/2,lo.z))
root['purpose']='1:1 game asset scale check; Mercedes W124 library scale=1'; root['source']='/ArtSource/RealCars/mercedes-w124.blend'
bpy.context.view_layer.update()
lo,hi=bounds(c.objects)
report={'car':'Mercedes W124','asset_scale':1,'width':size.x,'length':size.y,'height':size.z,'bay_width':3.2,'bay_depth':6,'side_clearance_each':(3.2-size.x)/2,'front_rear_clearance_each':(6-size.y)/2,'aisle_clear_width':8,'two_cars_remaining_width':8-size.x*2,'ceiling_underside':5.85,'beam_underside':5.45,'bay_indicator_underside':3.1,'car_to_indicator_vertical_gap':3.1-size.z,'parked_world_bounds':[list(lo),list(hi)],'limitations':'Static mesh envelope only. Door opening, turning circle, physics colliders and gameplay chase-camera collision are not tested.'}
# Bay outer row runs -21 to -15. Verify car remains inside, at floor elevation.
assert lo.x>-1.6 and hi.x<1.6 and lo.y>-21 and hi.y<-15 and abs(lo.z)<.001
# Parked tires should remain in front of the rear wheel stop.
wheelbounds={}
for o in c.objects:
 if o.name.startswith('wheel-'):
  a,b=bounds([o]); wheelbounds[o.name]=[list(a),list(b)]
report['wheel_bounds']=wheelbounds
out='/Users/barankoca/car-party-game/ArtSource/Parking/'
with open(out+'vehicle_scale_check.json','w') as f: json.dump(report,f,indent=2)
def cam(name,loc,target,lens=28,ortho=None):
 d=bpy.data.cameras.new(name); d.lens=lens
 if ortho: d.type='ORTHO'; d.ortho_scale=ortho
 o=bpy.data.objects.new(name,d); s.collection.objects.link(o); o.location=loc; o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler(); return o
persp=cam('Vehicle_Check_Perspective',(5.5,-10.5,4.5),(0,-18,.6),30)
top=cam('Vehicle_Check_Top',(0,-18,5.25),(0,-18,0),ortho=8)
s.render.resolution_x=1440; s.render.resolution_y=1050; s.render.resolution_percentage=85
s.camera=persp; s.render.filepath=out+'MallParking_CarScale_v04.png'; bpy.ops.render.render(write_still=True)
s.camera=top; s.render.filepath=out+'MallParking_CarScale_Top_v04.png'; bpy.ops.render.render(write_still=True)
s.camera=persp; s.render.filepath=out+'MallParking_CarScale_v04.png'
s['scale_check']='W124 original scale=1, measured and parked in A05. Static clearances in vehicle_scale_check.json.'
bpy.ops.wm.save_as_mainfile(filepath=out+'MallParking_72_v04_CarScale.blend')
print(json.dumps(report,indent=2))
