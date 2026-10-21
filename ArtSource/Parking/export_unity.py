import bpy, bmesh, os, json, re, math
from mathutils import Vector
OUT='/Users/barankoca/car-party-game/ArtSource/Parking/UnityExport'
TEX='/Users/barankoca/car-party-game/Assets/_Game/Art/Parking/Textures'
os.makedirs(OUT,exist_ok=True); os.makedirs(TEX,exist_ok=True)
s=bpy.context.scene; dg=bpy.context.evaluated_depsgraph_get()
# Evaluated visible meshes and text; comparison car and presentation objects excluded.
objects=[o for o in s.objects if o.type in {'MESH','FONT','CURVE'} and o.visible_get() and not o.hide_render and not any(c.name=='Scale_Check_W124' for c in o.users_collection)]
materials={}
for o in objects:
 for slot in o.material_slots:
  if slot.material: materials[slot.material.name]=slot.material
safe=lambda n:re.sub('[^A-Za-z0-9_-]','_',n)
infos=[]
# Bake linked base-color networks to reusable 10 m tiles via emission (no light/shadow baked in).
bake=bpy.data.scenes.new('TEMP_Parking_TextureBake'); bake.render.engine='CYCLES'; bake.cycles.samples=1
bpy.context.window.scene=bake
for name,m in materials.items():
 p=next((n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED'),None) if m.use_nodes else None
 color=list(p.inputs['Base Color'].default_value) if p else list(m.diffuse_color)
 info={'name':name,'color':color,'metallic':p.inputs['Metallic'].default_value if p else 0,'roughness':p.inputs['Roughness'].default_value if p else .7,'emission':p.inputs['Emission Strength'].default_value if p else 0,'emissionColor':list(p.inputs['Emission Color'].default_value) if p else [0,0,0,1],'texture':'','tileSize':10}
 if p and p.inputs['Base Color'].is_linked:
  cp=m.copy(); nodes=cp.node_tree.nodes; links=cp.node_tree.links
  bs=next(n for n in nodes if n.type=='BSDF_PRINCIPLED'); out=next(n for n in nodes if n.type=='OUTPUT_MATERIAL')
  em=nodes.new('ShaderNodeEmission'); links.new(bs.inputs['Base Color'].links[0].from_socket,em.inputs['Color']); links.new(em.outputs[0],out.inputs['Surface'])
  image=bpy.data.images.new('Bake_'+safe(name),512,512,alpha=False); tex=nodes.new('ShaderNodeTexImage'); tex.image=image; nodes.active=tex
  bpy.ops.mesh.primitive_plane_add(size=10,location=(0,0,0)); plane=bpy.context.object; plane.data.materials.append(cp)
  bpy.ops.object.bake(type='EMIT',margin=4)
  filename=safe(name)+'.png'; image.filepath_raw=TEX+'/'+filename; image.file_format='PNG'; image.save(); info['texture']=filename; info['color']=[1,1,1,1]
  bpy.data.objects.remove(plane,do_unlink=True); bpy.data.materials.remove(cp); bpy.data.images.remove(image)
 infos.append(info)
bpy.context.window.scene=s; bpy.data.scenes.remove(bake)
groups={}; colliders=[]
def convert(v): return [v.x,v.z,v.y]
def group(name,material,collision=False):
 key=(name,material)
 if key not in groups: groups[key]={'name':name+'_'+safe(material),'material':material,'vertices':[],'normals':[],'triangles':[],'collision':collision,'bayId':-1}
 return groups[key]
for o in objects:
 name=o.name
 indicator=bool(re.match(r'[ABCD]_\d+_(StatusLens|DownLens)',name))
 # Never export tiny detail colliders. Static collision covers structure, columns, curbs and blockers.
 collision=(name.endswith('_Floor') or any(t in name for t in ['Perimeter','EndWall','NorthWall','UpperWall','Parapet','Facade_Pier','CentralPedestrianIsland','BackWalkway','Ramp_Block','Closed_Gate','Gate_Post','Lobby_Return','Entry_Back','Mall_Glass','EmergencyDoor_Back']) or bool(re.match(r'[ABCD]_Column(?:\.\d+)?$',name)))
 if indicator: cat='Indicator_'+name[:4]
 elif 'Exterior_Context_Below_Deck' in [c.name for c in o.users_collection]: cat='Exterior'
 else: cat='Collision' if collision else 'Visual'
 ev=o.evaluated_get(dg); me=ev.to_mesh(); bm=bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces)); bm.to_mesh(me); bm.free(); me.calc_loop_triangles(); matrix=o.matrix_world; norm=matrix.to_3x3().inverted().transposed()
 for tri in me.loop_triangles:
  ma=o.material_slots[tri.material_index].material if tri.material_index<len(o.material_slots) else None
  if not ma: continue
  g=group(cat,ma.name,collision)
  if indicator: g['bayId']=('ABCD'.index(name[0])*36)+int(name[2:4])-1
  start=len(g['vertices'])//3
  for index,loop_index in zip(tri.vertices,tri.loops):
   g['vertices']+=convert(matrix@me.vertices[index].co)
   g['normals']+=convert((norm@me.corner_normals[loop_index].vector).normalized())
  # Swapping Y/Z changes handedness.
  g['triangles'] += [start,start+2,start+1]
 ev.to_mesh_clear()
for g in groups.values():
 with open(OUT+'/'+g['name']+'.json','w') as f: json.dump(g,f,separators=(',',':'))
anchors=sorted([o for o in s.objects if o.get('role')=='parking_target'],key=lambda o:o['bay_id'])
bays=[{'id':o['bay_id'],'position':convert(o.matrix_world.translation),'into':[0,0,o['into_y']]} for o in anchors]
# 8 starts spread between both modules, not at bay mouths; each row 7 m apart along travel.
starts=[{'position':[x,.65,z],'forward':[1,0,0]} for z in [-11,-57] for x in [-10,0,35,45]]
manifest={'materials':infos,'groups':[{'name':g['name'],'bayId':g['bayId'],'collision':g['collision']} for g in groups.values()],'bays':bays,'starts':starts}
with open(OUT+'/manifest.json','w') as f: json.dump(manifest,f,indent=2)
print('Exported',len(objects),'objects into',len(groups),'mesh groups;',len(bays),'bays;',sum(bool(m['texture']) for m in infos),'baked textures')
