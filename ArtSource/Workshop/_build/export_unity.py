"""Read-only Blender -> Unity mesh interchange. Run with Blender -b ... --python this_file.

Evaluates bevels and text, retains material slots, normals, UVs and feathered wear alpha.
All positions are in metres; (x,y,z) becomes Unity (x,z,y), with reversed winding.
The original .blend is never saved or changed. WorkshopImporter builds native mesh assets.
"""
import bpy
import bmesh
import json
import math
import re
from pathlib import Path
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'UnityExport'
OUT.mkdir(exist_ok=True)
scene = bpy.data.scenes['Workshop_04_Design']
bpy.context.window.scene = scene
# The design renderer displays both sides. Correct every solid before evaluating bevels
# so Unity's backface culling and direct/specular lighting agree on the outside surface.
for obj in scene.objects:
    if obj.type == 'MESH' and not obj.data.color_attributes.get('WearOpacity'):
        bm = bmesh.new()
        bm.from_mesh(obj.data)
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
        bm.to_mesh(obj.data)
        bm.free()
bpy.context.view_layer.update()
depsgraph = bpy.context.evaluated_depsgraph_get()
hall = scene.objects['Warm_Workshop_4_Bays']
used = set()
modules = []


def coords(v):
    return [round(float(v[0]), 6), round(float(v[2]), 6), round(float(v[1]), 6)]


def visual(objects):
    return [o for o in objects if o.type in {'MESH', 'FONT', 'CURVE'} and not o.get('preview_only')]


def descendants(name):
    return visual(scene.objects[name].children_recursive)


def export(name, objects, pivot, shadow_only=False):
    objects = visual(objects)
    vertices, normals, uv, colors = [], [], [], []
    by_mat = {}
    for obj in sorted(objects, key=lambda o: o.name):
        used.add(obj.name)
        evaluated = obj.evaluated_get(depsgraph)
        mesh = evaluated.to_mesh(preserve_all_data_layers=True, depsgraph=depsgraph)
        mesh.calc_loop_triangles()
        matrix = obj.matrix_world
        normal_matrix = matrix.to_3x3().inverted().transposed()
        layer = mesh.uv_layers.get('MaterialUV') or mesh.uv_layers.active
        alpha = mesh.color_attributes.get('WearOpacity')
        # Split at corners: bevel normals, hard edges, UV seams and vertex opacity survive.
        corner_indices = {}
        for tri in mesh.loop_triangles:
            material = mesh.materials[tri.material_index] if mesh.materials else None
            material_name = material.name if material else 'WS_Charcoal steel'
            indices = by_mat.setdefault(material_name, [])
            corners = []
            for li in tri.loops:
                if li not in corner_indices:
                    corner_indices[li] = len(vertices) // 3
                    loop = mesh.loops[li]
                    vertices.extend(coords(matrix @ mesh.vertices[loop.vertex_index].co - Vector(pivot)))
                    n = normal_matrix @ mesh.corner_normals[li].vector
                    normals.extend(coords(n.normalized()))
                    uv.extend([round(float(x), 6) for x in layer.data[li].uv] if layer else [0, 0])
                    a = alpha.data[li if alpha.domain == 'CORNER' else loop.vertex_index].color[3] if alpha else 1.0
                    # Bake the source wear's broad noise variation into exported vertex alpha.
                    if alpha:
                        from mathutils import noise
                        p = mesh.vertices[loop.vertex_index].co * 9
                        a *= max(.12, min(.9, .5 + .35 * noise.noise(p)))
                    colors.extend([1, 1, 1, round(float(a), 6)])
                corners.append(corner_indices[li])
            indices.extend([corners[0], corners[2], corners[1]])
        evaluated.to_mesh_clear()
    data = {'name': name, 'vertices': vertices, 'normals': normals, 'uv': uv, 'colors': colors,
            'submeshes': [{'material': k, 'triangles': v} for k, v in sorted(by_mat.items())]}
    (OUT / (name + '.json')).write_text(json.dumps(data, separators=(',', ':')))
    modules.append({'name': name, 'vertices': len(vertices)//3,
                    'triangles': sum(len(v)//3 for v in by_mat.values()), 'materials': list(sorted(by_mat)), 'shadowOnly': shadow_only})


for i in range(1, 5):
    structure = scene.objects[f'Structure_Slice_{i:02}']
    station = scene.objects[f'Station_{i:02}']
    x = station.location.x
    cracks = [o for o in scene.objects['Wear_Detail_Layer'].children if o.type == 'MESH' and
              o.name.startswith('Concrete hairline') and abs(sum((o.matrix_world @ v.co).x for v in o.data.vertices)/len(o.data.vertices)-x) <= 2.3]
    pieces=descendants(structure.name)
    export(f'Structure_{i:02}', [o for o in pieces if not o.get('unity_shadow_only')] + cracks, (x, 0, 0))
    occluders=[o for o in pieces if o.get('unity_shadow_only')]
    if occluders:export(f'RoofOccluder_{i:02}',occluders,(x,0,0),True)
    all_station = descendants(station.name)
    rotor = next(o for o in station.children if o.name.startswith('FanRotor'))
    animated = set(visual(rotor.children_recursive))
    roller_parts = [o for o in all_station if o.name.startswith(('RearRoller', 'FrontRoller', 'Roller grooves'))]
    animated.update(roller_parts)
    # Runtime TextMesh supplies the station number, name and live HP on the original screens.
    labels = {o for o in all_station if o.type == 'FONT' and o.name.startswith(('Bay number', 'Horsepower', 'Station front number'))}
    used.update(o.name for o in labels)
    wear_group = scene.objects[f'Bay_{i:02}_Wear']
    export(f'Station_{i:02}', [o for o in all_station if o not in animated and o not in labels] + descendants(wear_group.name), (x, 0, 0))
    # Geometry differs only in static wear/props. Reuse one set of animated meshes for all bays.
    if i == 1:
        export('FanRotor', visual(rotor.children_recursive), tuple(rotor.matrix_world.translation))
        group = [o for o in roller_parts if abs(o.location.y + 1.48) < .03]
        export('Roller', group, (x, -1.48, .38))
    used.update(o.name for o in animated)

# Move formerly hall-wide details with the appropriate end, rather than leaving floating props.
direct = visual(hall.children)
left, right = [], []
for obj in direct:
    if obj.name.startswith(('Drain channel', 'Drain slot', 'Pedestrian lane', 'Extinguisher', 'Oil drum', 'Drum hoop', 'Oil label')):
        (left if obj.location.x < 0 else right).append(obj)
for side, name, extra in [(-1, 'Office_End', left), (1, 'Storage_End', right)]:
    end = scene.objects[name]
    cracks = [o for o in scene.objects['Wear_Detail_Layer'].children if o.type == 'MESH' and o.location.x == 0 and
              o.name.startswith('Concrete hairline') and (sum((o.matrix_world @ v.co).x for v in o.data.vertices)/len(o.data.vertices))*side > 9]
    pieces=descendants(name)
    export(name, [o for o in pieces if not o.get('unity_shadow_only')] + extra + cracks, tuple(end.location))
    occluders=[o for o in pieces if o.get('unity_shadow_only')]
    if occluders:export(name+'_Occluder',occluders,tuple(end.location),True)

column_names = ('Column foot', 'I beam web', 'I beam flange', 'Column safety paint')
for name, yy in [('BoundaryRear', 7.5), ('BoundaryFront', -3.5)]:
    group = [o for o in direct if o.name.startswith(column_names) and abs(o.location.x + 9.2) < .02 and abs(o.location.y-yy) < .02]
    export(name, group, (-9.2, 0, 0))
used.update(o.name for o in direct if o.name.startswith(column_names))
export('Sign', [o for o in direct if o.name.startswith(('Header sign', 'Workshop title', 'Workshop subtitle'))], (0, 0, 0))

# Replace the original full-width copper conduits with a true 4.6m repeatable segment.
pipes = [o for o in direct if o.name.startswith('Copper service pipe')]
pipe_copies = []
for source in pipes:
    copy = source.copy()
    copy.data = source.data.copy()
    scene.collection.objects.link(copy)
    copy.parent = None
    copy.matrix_world = source.matrix_world.copy()
    copy.scale.z *= 4.6 / 25.6
    pipe_copies.append(copy)
bpy.context.view_layer.update()
export('Conduit', pipe_copies, (0, 0, 0))
used.update(o.name for o in pipes)
for copy in pipe_copies:
    bpy.data.objects.remove(copy, do_unlink=True)
used.update(o.name for o in direct if o.name.startswith('Pipe bracket'))

materials = []
names = {m for module in modules for m in module['materials']}
for name in sorted(names):
    m = bpy.data.materials.get(name)
    p = next((n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None) if m and m.use_nodes else None
    if not p:
        continue
    ns = list(m.node_tree.nodes)
    texture = next((n.image for n in ns if n.type == 'TEX_IMAGE' and n.image), None)
    vertex_alpha = any(n.type == 'VERTEX_COLOR' for n in ns)
    alpha = float(p.inputs['Alpha'].default_value)
    if vertex_alpha:
        alpha = {'oil': .68, 'dust': .32, 'tread': .38, 'rust': .52, 'scuff': .65}.get(
            next((o.get('decal_category') for o in scene.objects if o.type == 'MESH' and m in list(o.data.materials) and o.get('decal_category')), ''), .5)
    texname = Path(texture.filepath).name if texture else ''
    tile = 3.0 if 'concrete' in texname else 1.1 if 'red_paint' in texname else .85
    materials.append({'name': name, 'color': list(p.inputs['Base Color'].default_value),
        'metallic': float(p.inputs['Metallic'].default_value), 'roughness': float(p.inputs['Roughness'].default_value),
        'emissionColor': list(p.inputs['Emission Color'].default_value), 'emission': float(p.inputs['Emission Strength'].default_value),
        'alpha': alpha, 'vertexAlpha': vertex_alpha, 'texture': texname, 'tileSize': tile,
        'bump': .018 if 'concrete' in texname else .003 if 'red_paint' in texname else .008,
        'roughMin': .65 if 'concrete' in texname else .35 if 'red_paint' in texname else .72,
        'roughMax': .92 if 'concrete' in texname else .62 if 'red_paint' in texname else .98})

unassigned = [o.name for o in visual(scene.objects) if o.name not in used and not o.get('preview_only')]
# The centre floor crack is moved into its containing structural module on a future art pass.
report = {'source': 'WarmWorkshop_05.blend' if scene.get('architecture_v5') else 'WarmWorkshop_04.blend', 'bayWidth': 4.6, 'endWidth': 4, 'depth': 16,
          'modules': modules, 'materials': materials, 'unassigned': unassigned}
(OUT / 'manifest.json').write_text(json.dumps(report, indent=2))
print(json.dumps({'modules': len(modules), 'triangles': sum(m['triangles'] for m in modules), 'unassigned': unassigned}))
