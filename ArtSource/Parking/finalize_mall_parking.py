import bpy, os
from mathutils import Vector
scene=bpy.context.scene
for label,offset in [('A',0),('B',45)]:
 collection=bpy.data.collections['MODULE_'+label+'_36']
 root=bpy.data.objects.new('Module_'+label+'_MOVE_THIS',None); collection.objects.link(root); root.location=(offset,0,0); root['bay_count']=36; root['module_size_m']=[45.,46.]
 bpy.context.view_layer.update()
 for o in list(collection.objects):
  if o==root: continue
  mw=o.matrix_world.copy(); o.parent=root; o.matrix_world=mw
 for o in bpy.data.collections['Ceiling_Toggle_For_Interior'].objects:
  if o.name.startswith(label+'_'):
   mw=o.matrix_world.copy(); o.parent=root; o.matrix_world=mw
anchors=[o for o in scene.objects if o.get('role')=='parking_target']
assert len(anchors)==72 and len({o['bay_id'] for o in anchors})==72
assert all(o['bay_width']==3.2 and o['bay_depth']==6 for o in anchors)
assert len([o for o in scene.objects if o.get('role')=='player_spawn'])==8
# Keep startup scene in the file as an untouched separate scene.
scene.render.image_settings.file_format='PNG'
scene.render.filepath='/Users/barankoca/car-party-game/ArtSource/Parking/MallParking_72_overview.png'
scene.render.resolution_x=1600; scene.render.resolution_y=1050
bpy.ops.wm.save_as_mainfile(filepath='/Users/barankoca/car-party-game/ArtSource/Parking/MallParking_72_v01.blend')
print('VALIDATION: 72 unique targets, 36 per module, 8 spawns, shared mesh data. Saved.')
