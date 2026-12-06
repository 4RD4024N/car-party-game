"""Preview renders of the Gulf Night kit: Blender -b ArtSource/TrackGen/GulfVenue.blend -P gulf_preview.py -- <outdir>"""
import math
import os
import sys

import bpy
from mathutils import Vector

out = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else "/tmp"
colours = {
    "GV_Concrete": (0.85, 0.84, 0.8), "GV_Steel": (0.6, 0.62, 0.66), "GV_Housing": (0.15, 0.15, 0.17), "GV_Lamp": (1, 1, 0.9),
    "GV_Seat": (0.1, 0.55, 0.6), "GV_CrowdA": (0.85, 0.15, 0.15), "GV_CrowdB": (0.95, 0.95, 0.95), "GV_CrowdC": (0.1, 0.25, 0.6),
    "GV_CrowdD": (0.95, 0.75, 0.1), "GV_CrowdE": (0.15, 0.15, 0.15), "GV_Skin": (0.8, 0.6, 0.45), "GV_Membrane": (0.97, 0.97, 0.95),
    "GV_Accent": (0.95, 0.8, 0.1), "GV_Glass": (0.2, 0.35, 0.45), "GV_Team": (0.1, 0.2, 0.55), "GV_Dark": (0.08, 0.08, 0.09),
    "GV_Sign": (0.1, 0.1, 0.12), "GV_SignGlow": (0.3, 0.8, 1), "GV_Screen": (0.3, 0.7, 1), "GV_Tyre": (0.05, 0.05, 0.05),
    "GV_Structure": (0.9, 0.9, 0.9), "GV_Floor": (0.5, 0.5, 0.5), "GV_Warm": (1, 0.8, 0.5), "GV_PalmTrunk": (0.55, 0.42, 0.28),
    "GV_PalmLeaf": (0.25, 0.5, 0.18), "GV_Coconut": (0.35, 0.25, 0.1), "GV_Shrub": (0.3, 0.45, 0.2), "GV_Facade": (0.3, 0.35, 0.42),
    "GV_Window": (1, 0.85, 0.55), "GV_Hull": (0.95, 0.95, 0.95), "GV_Deck": (0.6, 0.45, 0.3),
    "GV_Render": (0.88, 0.82, 0.7), "GV_WindowDark": (0.15, 0.2, 0.25), "GV_Paving": (0.72, 0.7, 0.66), "GV_Pool": (0.2, 0.8, 0.9),
    "GV_Red": (1, 0.1, 0.1), "GV_Green": (0.1, 1, 0.2), "GV_Paint": (1, 1, 1),
}
for m in bpy.data.materials:
    c = colours.get(m.name, (1, 0, 1))
    m.diffuse_color = (*c, 1)

scene = bpy.context.scene
scene.render.engine = "BLENDER_WORKBENCH"
scene.display.shading.light = "STUDIO"
scene.display.shading.color_type = "MATERIAL"
scene.display.shading.show_shadows = True
scene.render.resolution_x, scene.render.resolution_y = 900, 700
cam_data = bpy.data.cameras.new("cam")
cam = bpy.data.objects.new("cam", cam_data)
scene.collection.objects.link(cam)
scene.camera = cam

for obj in [o for o in bpy.data.objects if o.type == "MESH"]:
    for other in bpy.data.objects:
        if other.type == "MESH":
            other.hide_render = other is not obj
    bb = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
    lo = Vector((min(p.x for p in bb), min(p.y for p in bb), min(p.z for p in bb)))
    hi = Vector((max(p.x for p in bb), max(p.y for p in bb), max(p.z for p in bb)))
    centre, size = (lo + hi) / 2, (hi - lo).length
    # from the front-left, the road side (-Y)
    direction = Vector((-0.55, -1.0, 0.45)).normalized()
    cam.location = centre + direction * size * 1.25
    cam.rotation_euler = (centre - cam.location).to_track_quat("-Z", "Y").to_euler()
    cam_data.lens = 40
    scene.render.filepath = os.path.join(out, obj.name + ".png")
    bpy.ops.render.render(write_still=True)
