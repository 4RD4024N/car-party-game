"""Bake model-specific lamp surfaces from Kenney Car Kit FBX meshes in Blender.

Run from a shell (any machine, the repo root is found from this file's location):
    blender --background --python Tools/build_car_lamps.py
or inside Blender's Python console (set CAR_PARTY_ROOT first, or the default below is used):
    exec(compile(open(r'<repo>/Tools/build_car_lamps.py').read(), 'build_car_lamps.py', 'exec'))

Lamp layers sit LAMP_OFFSET (1.5 cm) above the lens faces they copy, and the rear indicator layer a further
1.5 cm above the brake layer, so no two surfaces closer than 1 cm are coplanar (z-fighting).
The lens face indices below refer to the ORIGINAL body meshes (ArtSource/CarKit_backup/Models): the shipped
Models/*.fbx have had their hidden/overlapping faces cut out, which renumbers polygons.

The original FBXs stay untouched. Each lamp rig uses the original lens face vertices,
so the lit mesh sits directly over its painted lens instead of guessing from bounds.
"""

import os
import bpy

LAMP_OFFSET = 0.015     # was 0.008
REAR_INDICATOR_OFFSET = 0.030   # layer above the brake lamp (brake = LAMP_OFFSET)


def _repo_root():
    env = os.environ.get("CAR_PARTY_ROOT")
    if env:
        return env
    try:
        return os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    except NameError:
        return r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game"


REPO = _repo_root()
ROOT = os.path.join(REPO, "Assets", "_Game", "Art", "CarKit")
OUT = os.path.join(ROOT, "Lamps")
_BACKUP = os.path.join(REPO, "ArtSource", "CarKit_backup", "Models")
SRC_MODELS = _BACKUP if os.path.isdir(_BACKUP) else os.path.join(ROOT, "Models")
os.makedirs(OUT, exist_ok=True)

# Front white, front amber, rear red: left/right face indices on the source body mesh.
FACES = {
    "sedan": ((176, 146), (182, 152), (189, 159)),
    "sedan-sports": ((216, 164), (222, 170), (229, 177)),
    "hatchback-sports": ((204, 176), (208, 180), (215, 187)),
    "suv": ((232, 184), (238, 190), (245, 197)),
    "truck": ((220, 172), (226, 178), (233, 185)),
    "van": ((232, 172), (238, 178), (245, 185)),
    "race-future": ((166, 148), None, None),
    "race": (None, None, None),
}


def face_mesh(source, index, name, parent):
    poly = source.data.polygons[index]
    points = [source.data.vertices[i].co + poly.normal * LAMP_OFFSET for i in poly.vertices]
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(points, [], [tuple(range(len(points)))])
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.parent = parent
    return obj


def rectangle(name, parent, x0, x1, y0, y1, z, front):
    mesh = bpy.data.meshes.new(name)
    vertices = [(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)]
    mesh.from_pydata(vertices, [], [(0, 1, 2, 3) if front else (3, 2, 1, 0)])
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.parent = parent
    return obj


def rear_indicator(source, face_index, name, parent, left):
    poly = source.data.polygons[face_index]
    points = [source.data.vertices[i].co for i in poly.vertices]
    xmin, xmax = min(p.x for p in points), max(p.x for p in points)
    ymin, ymax = min(p.y for p in points), max(p.y for p in points)
    width = (xmax - xmin) * 0.27
    if left:
        return rectangle(name, parent, xmin, xmin + width, ymin, ymax,
                         min(p.z for p in points) - REAR_INDICATOR_OFFSET, False)
    return rectangle(name, parent, xmax - width, xmax, ymin, ymax,
                     min(p.z for p in points) - REAR_INDICATOR_OFFSET, False)


for car, (white, amber, red) in FACES.items():
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(SRC_MODELS, car + ".fbx"))
    imported = [obj for obj in bpy.data.objects if obj not in before]
    source_root = next(obj for obj in imported if obj.parent is None and obj.type == "EMPTY")
    body = next(obj for obj in imported if obj.type == "MESH" and obj.name.startswith("body"))

    rig = bpy.data.objects.new("CarLampRig", None)
    bpy.context.collection.objects.link(rig)
    rig.matrix_world = source_root.matrix_world.copy()
    lamps = []

    for side, face in zip(("L", "R"), white or (None, None)):
        lamps.append(face_mesh(body, face, "Headlight_" + side, rig) if face is not None else
                     rectangle("Headlight_" + side, rig, -0.75 if side == "L" else 0.55,
                               -0.55 if side == "L" else 0.75, 0.12, 0.22, 1.915, True))
    for side, face in zip(("L", "R"), amber or (None, None)):
        if face is not None:
            lamps.append(face_mesh(body, face, "TurnFront_" + side, rig))
        elif car == "race-future":
            lamps.append(rectangle("TurnFront_" + side, rig,
                                   -0.75 if side == "L" else 0.68,
                                   -0.68 if side == "L" else 0.75,
                                   0.32, 0.40, 1.915, True))
        else:
            lamps.append(rectangle("TurnFront_" + side, rig,
                                   -0.91 if side == "L" else 0.84,
                                   -0.84 if side == "L" else 0.91,
                                   0.12, 0.22, 1.915, True))
    for side, face in zip(("L", "R"), red or (None, None)):
        if face is not None:
            lamps.append(face_mesh(body, face, "Brake_" + side, rig))
            lamps.append(rear_indicator(body, face, "TurnRear_" + side, rig, side == "L"))
        else:
            x0, x1 = ((-0.78, -0.54) if side == "L" else (0.54, 0.78))
            y0, y1 = ((0.55, 0.67) if car == "race" else (0.48, 0.60))
            lamps.append(rectangle("Brake_" + side, rig, x0, x1, y0, y1, -1.915, False))
            if side == "L":
                x1 = x0 + (x1 - x0) * 0.27
            else:
                x0 = x1 - (x1 - x0) * 0.27
            lamps.append(rectangle("TurnRear_" + side, rig, x0, x1, y0, y1, -1.930, False))

    bpy.ops.object.select_all(action="DESELECT")
    for obj in [rig] + lamps:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, car + "-lamps.fbx"),
                             use_selection=True, apply_unit_scale=True,
                             bake_space_transform=False, add_leaf_bones=False)
    print(car, "exported", len(lamps), "surfaces")

    for obj in lamps + [rig] + imported:
        bpy.data.objects.remove(obj, do_unlink=True)
