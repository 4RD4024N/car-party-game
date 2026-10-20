import bpy,bmesh,json
from pathlib import Path
from mathutils import Vector
ROOT=Path('/Users/barankoca/car-party-game/ArtSource/Workshop')
TEX=Path('/Users/barankoca/car-party-game/Assets/_Game/Art/Workshop/Textures')
s=bpy.data.scenes['Workshop_04_Design']
if s.get('texture_v4'):raise RuntimeError('Texture pass already applied.')
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'WarmWorkshop_04_before_textures.blend'),copy=True)
def enum(cls,prop,value):return next(i.identifier for i in cls.bl_rna.properties[prop].enum_items if i.identifier==value)
materials={m for o in s.objects if o.type=='MESH' for m in o.data.materials}
used={}
def setup(m,file,tile,bump_distance,rough_min,rough_max):
    ns=m.node_tree.nodes;lk=m.node_tree.links
    p=next(n for n in ns if n.type=='BSDF_PRINCIPLED')
    im=bpy.data.images.load(str(TEX/file),check_existing=True)
    tex=ns.new('ShaderNodeTexImage');tex.image=im;tex.label='Generated albedo';tex.extension=enum(bpy.types.ShaderNodeTexImage,'extension','REPEAT')
    uv=ns.new('ShaderNodeUVMap');uv.uv_map='MaterialUV';lk.new(uv.outputs['UV'],tex.inputs['Vector'])
    lk.new(tex.outputs['Color'],p.inputs['Base Color'])
    bw=ns.new('ShaderNodeRGBToBW');lk.new(tex.outputs['Color'],bw.inputs[0])
    bump=ns.new('ShaderNodeBump');bump.inputs['Strength'].default_value=.24;bump.inputs['Distance'].default_value=bump_distance
    lk.new(bw.outputs[0],bump.inputs['Height']);lk.new(bump.outputs['Normal'],p.inputs['Normal'])
    ramp=ns.new('ShaderNodeValToRGB');ramp.color_ramp.elements[0].color=(rough_min,rough_min,rough_min,1);ramp.color_ramp.elements[1].color=(rough_max,rough_max,rough_max,1)
    lk.new(bw.outputs[0],ramp.inputs[0]);lk.new(ramp.outputs['Color'],p.inputs['Roughness'])
    # Painted steel is dielectric except bare chips; don't treat the entire paint layer as metal.
    if 'red_paint' in file:p.inputs['Metallic'].default_value=.08
    used[m]=tile
for m in materials:
    if m.name.startswith('WS_Warm concrete'):setup(m,'workshop_concrete_albedo_v1.png',3.0,.018,.65,.92)
    elif m.name.startswith('WS_Oxide red enamel'):setup(m,'workshop_red_paint_albedo_v1.png',1.1,.003,.35,.62)
    elif m.name.startswith('WS_Brick '):setup(m,'workshop_clay_albedo_v1.png',.85,.008,.72,.98)
# Planar material UVs in real-world metres. Continuous on adjacent floor sections.
count=0
for o in s.objects:
    if o.type!='MESH' or not any(m in used for m in o.data.materials):continue
    me=o.data
    bm=bmesh.new();bm.from_mesh(me);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(me);bm.free();me.update()
    uv=me.uv_layers.get('MaterialUV') or me.uv_layers.new(name='MaterialUV')
    normalmat=o.matrix_world.to_3x3().inverted().transposed()
    for poly in me.polygons:
        m=me.materials[poly.material_index]
        if m not in used:continue
        tile=used[m];n=normalmat@poly.normal;axis=max(range(3),key=lambda i:abs(n[i]))
        for li in poly.loop_indices:
            p=o.matrix_world@me.vertices[me.loops[li].vertex_index].co
            a,b=(p.x,p.y) if axis==2 else ((p.x,p.z) if axis==1 else (p.y,p.z))
            uv.data[li].uv=(a/tile,b/tile)
    count+=1
# Brushed roller metal should not remain perfectly smooth either.
for m in materials:
    if not m.name.startswith('WS_Brushed aluminium'):continue
    ns=m.node_tree.nodes;lk=m.node_tree.links;p=next(n for n in ns if n.type=='BSDF_PRINCIPLED')
    tc=ns.new('ShaderNodeTexCoord');v=ns.new('ShaderNodeVectorMath');v.operation=enum(bpy.types.ShaderNodeVectorMath,'operation','MULTIPLY');v.inputs[1].default_value=(90,90,2)
    lk.new(tc.outputs['Object'],v.inputs[0]);noise=ns.new('ShaderNodeTexNoise');noise.inputs['Scale'].default_value=4
    lk.new(v.outputs[0],noise.inputs['Vector']);b=ns.new('ShaderNodeBump');b.inputs['Strength'].default_value=.13;b.inputs['Distance'].default_value=.0007
    lk.new(noise.outputs['Fac'],b.inputs['Height']);lk.new(b.outputs[0],p.inputs['Normal']);p.inputs['Roughness'].default_value=.34
# Pack images for portable source, while keeping the original PNGs in Unity's Assets tree.
for im in bpy.data.images:
    if im.source=='FILE' and 'workshop_' in im.name and im.filepath:im.pack()
s['texture_v4']=True;s['texture_note']='Generated albedo textures; bump/roughness estimated in shader, not measured PBR scans. Tile seams still require in-engine inspection.'
s.camera=s.objects['Workshop presentation']
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'WarmWorkshop_04.blend'),copy=True)
p=ROOT/'design_report.json';r=json.loads(p.read_text());r['texture_v4']=True;r['textured_meshes']=count;r['albedo_files']=[p.name for p in TEX.glob('*.png')];p.write_text(json.dumps(r,indent=2))
print('Applied generated textures to %d meshes, %d materials.'%(count,len(used)))
