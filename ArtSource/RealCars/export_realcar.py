"""
Exports a realistic car for Unity from its .blend (the .blend itself is not saved):

  blender -b <car>.blend --python export_realcar.py -- <root object name> <out .fbx>

e.g. -- sedan-sports Assets/_Game/Art/RealCars/sedan-sports/sedan-sports.fbx (textures beside it). The model: a root
empty named like the file, under it body (CarPaint for the paint), the four wheel-* nodes and a LampRig empty with
Headlight_L/R, Brake_L/R, TurnFront_L/R, TurnRear_L/R; Z up, front toward -Y, ground at Z 0.
Blender's FBX export does not turn meshes under an empty that is itself under an empty (root > LampRig > lamps) when
baking the axes, so the LampRig empty becomes a mesh object with one zero-area triangle first; its lamps keep their
place. The nodes below the root's children come with a stray quarter turn, which RealCarPostprocessor (Unity) removes.
"""
import bpy, bmesh, sys, os
args = sys.argv[sys.argv.index("--") + 1:]
root_name, out = args[0], args[1]

root = bpy.data.objects[root_name]
old = bpy.data.objects["LampRig"]
lamps = list(old.children)
mesh = bpy.data.meshes.new("LampRig")
bm = bmesh.new()
verts = [bm.verts.new((0.0, 0.0, 0.0)) for _ in range(3)]
verts[1].co.x = 1e-5
verts[2].co.y = 1e-5
bm.faces.new(verts)
bm.to_mesh(mesh)
bm.free()
rig = bpy.data.objects.new("LampRig_new", mesh)
bpy.context.scene.collection.objects.link(rig)
rig.parent = root
rig.matrix_world = old.matrix_world.copy()
for lamp in lamps:
    world = lamp.matrix_world.copy()
    lamp.parent = rig
    lamp.matrix_world = world
bpy.data.objects.remove(old)
rig.name = "LampRig"

bpy.ops.object.select_all(action="DESELECT")
keep = [root] + list(root.children_recursive)
for o in keep:
    o.hide_set(False)
    o.select_set(True)
bpy.context.view_layer.objects.active = root
bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
    apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
    use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='STRIP')
print("EXPORTED", out, os.path.getsize(out), len(keep), [o.name for o in rig.children])
