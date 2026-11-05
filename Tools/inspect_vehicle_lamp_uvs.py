# Run with: Blender -b --python Tools/inspect_vehicle_lamp_uvs.py
# Reports candidate UV regions; a region alone does not identify a lamp.
import bpy,glob,collections
for p in glob.glob(str(__import__('pathlib').Path(__file__).resolve().parents[1] / 'Assets/_Game/Art/ImportedVehicles/AssetsvilleTown/SK_*.FBX')):
 bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False);bpy.ops.import_scene.fbx(filepath=p)
 for o in bpy.context.scene.objects:
  if o.type!='MESH' or not o.data.uv_layers.active:continue
  uv=o.data.uv_layers.active.data; verts=o.data.vertices; xs=[v.co.x for v in verts]; lo=min(xs); hi=max(xs); groups=collections.Counter()
  for f in o.data.polygons:
   if f.material_index>=len(o.data.materials) or 'ColorPalette' not in o.data.materials[f.material_index].name:continue
   c=f.center
   if c.x<lo+(hi-lo)*.2 and f.normal.x<-.3: end='back'
   elif c.x>hi-(hi-lo)*.2 and f.normal.x>.3: end='front'
   else:continue
   if any(any(a.weight>.5 and 'wheel' in o.vertex_groups[a.group].name.lower() for a in verts[i].groups) for i in f.vertices): continue
   u=sum(uv[i].uv.x for i in f.loop_indices)/len(f.loop_indices);v=sum(uv[i].uv.y for i in f.loop_indices)/len(f.loop_indices)
   groups[(end,round(u,2),round(v,2))]+=1
  print('RESULT',p.split('/')[-1],groups.most_common(16))
