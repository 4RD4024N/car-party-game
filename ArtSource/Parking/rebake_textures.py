# Otoparkin pisirilmis renk dokularini (Assets/_Game/Art/Parking/Textures) daha yuksek cozunurlukte yeniden pisirir.
# export_unity.py ile ayni yontem (Base Color agi -> emission -> 10 m karo), yalniz dokular; mesh/manifest yazilmaz.
#   blender -b ArtSource/Parking/MallParking_144_v08_Exterior.blend --python ArtSource/Parking/rebake_textures.py -- 2048
import bpy, os, re, sys

HERE = os.path.dirname(os.path.abspath(__file__))
TEX = os.path.abspath(os.path.join(HERE, "..", "..", "Assets", "_Game", "Art", "Parking", "Textures"))
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
RES = int(argv[0]) if argv else 2048
safe = lambda n: re.sub('[^A-Za-z0-9_-]', '_', n)
existing = {f for f in os.listdir(TEX) if f.endswith(".png")}

s = bpy.context.scene
materials = {}
for o in s.objects:
    if o.type in {'MESH', 'FONT', 'CURVE'}:
        for slot in o.material_slots:
            if slot.material:
                materials[slot.material.name] = slot.material

bake = bpy.data.scenes.new('TEMP_Parking_TextureBake')
bake.render.engine = 'CYCLES'
bake.cycles.samples = 1
bpy.context.window.scene = bake
done = []
for name, m in materials.items():
    filename = safe(name) + '.png'
    if filename not in existing:
        continue
    p = next((n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None) if m.use_nodes else None
    if not p or not p.inputs['Base Color'].is_linked:
        continue
    cp = m.copy(); nodes = cp.node_tree.nodes; links = cp.node_tree.links
    bs = next(n for n in nodes if n.type == 'BSDF_PRINCIPLED'); out = next(n for n in nodes if n.type == 'OUTPUT_MATERIAL')
    em = nodes.new('ShaderNodeEmission')
    links.new(bs.inputs['Base Color'].links[0].from_socket, em.inputs['Color'])
    links.new(em.outputs[0], out.inputs['Surface'])
    image = bpy.data.images.new('Bake_' + safe(name), RES, RES, alpha=False)
    tex = nodes.new('ShaderNodeTexImage'); tex.image = image; nodes.active = tex
    bpy.ops.mesh.primitive_plane_add(size=10, location=(0, 0, 0))
    plane = bpy.context.object; plane.data.materials.append(cp)
    bpy.ops.object.bake(type='EMIT', margin=4 * RES // 512)
    image.filepath_raw = os.path.join(TEX, filename); image.file_format = 'PNG'; image.save()
    bpy.data.objects.remove(plane, do_unlink=True); bpy.data.materials.remove(cp); bpy.data.images.remove(image)
    done.append(filename)
bpy.context.window.scene = s
bpy.data.scenes.remove(bake)
print("[parking] rebaked %d at %d: %s" % (len(done), RES, ", ".join(done)))
print("[parking] not found:", ", ".join(sorted(existing - set(done))))
