"""Line drawings of a car, side / front / top, for modelle.py's background: blender -b <car .blend> --python referans.py -- <out folder>
One picture is 5.4 x 2.7 m of the car's space, centred on x 0, y 0, z 0.8 (the top one on x 0, y 0)."""
import bpy, sys, math
from mathutils import Vector
out = sys.argv[sys.argv.index("--") + 1]; sc = bpy.context.scene
for o in bpy.data.objects:
    if o.parent and o.parent.name.startswith("LampRig"): o.hide_render = True
cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); sc.collection.objects.link(cam); sc.camera = cam; cam.data.type = "ORTHO"; cam.data.ortho_scale = 5.4
r = sc.render; r.engine = "BLENDER_WORKBENCH"; r.resolution_x, r.resolution_y, r.resolution_percentage = 2160, 1080, 100; r.film_transparent = False
s = sc.display.shading; s.light = "FLAT"; s.color_type = "SINGLE"; s.single_color = (.93, .94, .95); s.show_object_outline = True; s.object_outline_color = (.08, .10, .14)
s.show_cavity = True; s.cavity_type = "BOTH"; s.cavity_valley_factor = 2.5; s.cavity_ridge_factor = 0; s.curvature_valley_factor = 2; s.curvature_ridge_factor = 0
s.background_type = "VIEWPORT"; s.background_color = (.80, .83, .87); sc.view_settings.view_transform = "Standard"
for n, at, rot in (("yan", (20, 0, .8), (90, 0, 90)), ("on", (0, -20, .8), (90, 0, 0)), ("ust", (0, 0, 20), (0, 0, 90))):
    cam.location = at; cam.rotation_euler = [math.radians(a) for a in rot]; r.filepath = f"{out}/{n}.png"; bpy.ops.render.render(write_still=True)
