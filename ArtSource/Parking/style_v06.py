import bpy, math
s=bpy.context.scene
palette={'A':(.025,.42,.38,1),'B':(.9,.22,.045,1),'C':(.045,.22,.65,1),'D':(.40,.12,.58,1)}
mats={}
for letter,color in palette.items():
 m=bpy.data.materials.get('Zone '+letter+' | signature') or bpy.data.materials.new('Zone '+letter+' | signature');m.use_nodes=True
 p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED');p.inputs['Base Color'].default_value=color;p.inputs['Roughness'].default_value=.48;m.diffuse_color=color;mats[letter]=m

def assign(o,m):
 for slot in o.material_slots:slot.link='OBJECT';slot.material=m

def region(o):
 p=o.matrix_world.translation
 return ('A' if p.x<22.5 else 'B') if p.y>-23 else ('C' if p.x<22.5 else 'D')
for o in s.objects:
 if o.name[:2] in ['A_','B_','C_','D_'] and 'ColumnColour' in o.name:assign(o,mats[o.name[0]])
 if o.name[:2] in ['A_','B_','C_','D_'] and 'ColumnLabel' in o.name:
  o.data=o.data.copy();o.data.body=o.name[0];o.data.size=.48
 if o.name.startswith('WayfindingPanel'):assign(o,mats[region(o)])
 if o.name.startswith('Zone_') and ('WallBand' in o.name or 'Sign' in o.name):assign(o,mats[region(o)])
 # Legacy south lettering overlapped new C/D signs.
 if o.name in ['Zone_A_Large','Zone_B_Large']:o.hide_render=True;o.hide_viewport=True
# Dedicated polished concrete retains existing dirt texture, with a restrained sheen.
base=bpy.data.materials['Concrete | graphite'];floor=base.copy();floor.name='Floor | satin concrete'
p=next(n for n in floor.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
for link in list(p.inputs['Roughness'].links):floor.node_tree.links.remove(link)
p.inputs['Roughness'].default_value=.38
for o in s.objects:
 if o.name in [a+'_Floor' for a in 'ABCD']:assign(o,floor)
for o in s.objects:
 if o.type=='LIGHT' and o.data.type=='SUN':
  o.rotation_euler=(math.radians(68),math.radians(-25),math.radians(-35));o.data.color=(1,.66,.38);o.data.energy=2
s['visual_style']='Four signature zones; warm low sun; satin concrete'
bpy.ops.wm.save_as_mainfile(filepath='/Users/barankoca/car-party-game/ArtSource/Parking/MallParking_144_v06_Style.blend')
print('v06 saved; four zone palettes and satin floor')
