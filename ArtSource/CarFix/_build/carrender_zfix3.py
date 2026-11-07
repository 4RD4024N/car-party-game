
import bpy, sys, os, math, json
from mathutils import Vector
CK = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\Assets\_Game\Art\CarKit"; BKP = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\CarKit_backup"; OUTD = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\CarFix\out"; RD = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Renders\CarKit"
cars = sys.argv[sys.argv.index("--") + 1:]
PRE = os.path.join(os.path.dirname(OUTD), "pre_zfix3"); RD = os.path.join(os.path.dirname(RD), "CarKit", "zfix3"); os.makedirs(RD, exist_ok=True)
COL = {"Headlight": (1, 1, 0.85, 1), "TurnFront": (1, 0.55, 0.05, 1), "Brake": (0.9, 0.02, 0.02, 1), "TurnRear": (1, 0.35, 0.02, 1)}
def make_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.samples = 24; sc.cycles.device = "CPU"; sc.cycles.use_denoising = False
    sc.render.resolution_x, sc.render.resolution_y = 960, 640
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.55, 0.65, 0.8, 1); w.node_tree.nodes["Background"].inputs[1].default_value = 1.0
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN")); sun.data.energy = 3.5; sun.rotation_euler = (math.radians(50), math.radians(15), math.radians(140))
    sc.collection.objects.link(sun)
    gm = bpy.data.meshes.new("g"); gm.from_pydata([(-20, -20, -0.01), (20, -20, -0.01), (20, 20, -0.01), (-20, 20, -0.01)], [], [(0, 1, 2, 3)])
    g = bpy.data.objects.new("ground", gm); sc.collection.objects.link(g)
    gmat = bpy.data.materials.new("gm"); gmat.use_nodes = True; gmat.node_tree.nodes["Principled BSDF"].inputs[0].default_value = (0.35, 0.36, 0.38, 1); g.data.materials.append(gmat)
    return sc
def fix_materials(objs, img):
    for o in objs:
        if o.type != "MESH": continue
        base = o.name.split("_")[0]
        for i, slot in enumerate(o.material_slots):
            m = slot.material
            if m is None: continue
            m.use_nodes = True
            nt = m.node_tree
            for n in list(nt.nodes):
                if n.type == "TEX_IMAGE": nt.nodes.remove(n)
            tex = nt.nodes.new("ShaderNodeTexImage"); tex.image = img; tex.interpolation = "Closest"
            bsdf = nt.nodes.get("Principled BSDF")
            nt.links.new(tex.outputs[0], bsdf.inputs[0])
            bsdf.inputs["Roughness"].default_value = 0.6
        if base in COL:
            m = bpy.data.materials.new("lamp_" + base); m.use_nodes = True
            b = m.node_tree.nodes["Principled BSDF"]; b.inputs[0].default_value = COL[base]
            b.inputs["Emission Color"].default_value = COL[base]; b.inputs["Emission Strength"].default_value = 0.6
            o.data.materials.clear(); o.data.materials.append(m)
for car in cars:
    for state in ("before", "after"):
        for view, loc, tgt in (("rear34", (2.3, 4.0, 1.25), (0.0, 1.9, 0.55)), ("wheel", (2.0, 2.2, 0.55), (0.9, 1.25, 0.32)), ("front34", (-2.6, -4.2, 1.6), (0.0, -0.3, 0.5))):
            sc = make_scene()
            img = bpy.data.images.load(os.path.join(CK, "colormap.png")); img.colorspace_settings.name = "sRGB"
            mdir = PRE if state == "before" else os.path.join(CK, "Models")
            before = set(bpy.data.objects)
            bpy.ops.import_scene.fbx(filepath=os.path.join(mdir, car + ".fbx"))
            lp = os.path.join(CK, "Lamps", car + "-lamps.fbx")
            if os.path.exists(lp): bpy.ops.import_scene.fbx(filepath=lp)
            fix_materials([o for o in bpy.data.objects if o not in before], img)
            cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
            cam.data.lens = 50; cam.data.clip_start = 0.1
            cam.location = Vector(loc); d = Vector(tgt) - cam.location
            cam.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
            sc.render.filepath = os.path.join(RD, "%s_%s_%s.png" % (car, view, state))
            bpy.ops.render.render(write_still=True)
            print("RENDERED", car, view, state, flush=True)
