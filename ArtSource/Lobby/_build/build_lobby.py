import sys, os
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Lobby\_build")
import lobby_a as A, lobby_b as Bm

# Full build:   blender -b --factory-startup --python build_lobby.py
#   -> writes ArtSource/Lobby/Lobby.blend (+ kart path / meta json).
#   NOTE: the shipped Lobby.blend was post-processed by ArtSource/ZFix/_build (kart road cut out of the ground grid,
#   start line / sumo edge imprinted ...). A full rebuild loses that; prefer the patch mode below.
# Patch build:  set LOBBY_KEYS=DECO_sign_letters,SOLID_goal_red,...   (prefixes allowed, e.g. BRK_planter_)
#   -> builds the scene in a temp file, then replaces only the listed objects (mesh + transform) inside the
#      existing Lobby.blend and saves it. Everything else in the blend is left untouched.
LOBBY_PATCH_DEFAULT = "SOLID_field_walls,DECO_sign_letters,DECO_clouds,SOLID_goal_red,SOLID_goal_blue,DECO_ferris_wheel,BRK_planter_"

def patch(keys):
    import bpy
    real_out = A.OUT
    tmp = os.path.join(os.path.dirname(real_out), "_tmp_patch_build.blend")
    Bm.OUT = tmp
    Bm.KART_JSON = tmp.replace(".blend", ".kart.path.json")
    bpy.context.preferences.filepaths.save_version = 0
    rnd = A.build()
    Bm.build_rest(rnd)
    fresh = {o.name: (o.data.name, o.location.copy(), o.rotation_euler.copy(), o.scale.copy())
             for o in bpy.data.objects if o.type == "MESH" and any(o.name == k or (k.endswith("_") and o.name.startswith(k)) for k in keys)}
    bpy.ops.wm.open_mainfile(filepath=real_out)
    mat = bpy.data.materials["M_CityPalette"]
    mesh_names = sorted(set(v[0] for v in fresh.values()))
    with bpy.data.libraries.load(tmp, link=False) as (src, dst):
        dst.meshes = list(mesh_names)
    newm = dict(zip(mesh_names, dst.meshes))
    done = []
    for name, (mname, loc, rot, sc) in sorted(fresh.items()):
        o = bpy.data.objects.get(name)
        if o is None:
            print("PATCH missing object in Lobby.blend:", name); continue
        old = o.data; me = newm[mname]
        me.materials.clear(); me.materials.append(mat)
        o.data = me; o.location, o.rotation_euler, o.scale = loc, rot, sc
        if old.users == 0: bpy.data.meshes.remove(old)
        me.name = name
        done.append(name)
    for m in [m for m in bpy.data.materials if m.users == 0]: bpy.data.materials.remove(m)
    for im in [im for im in bpy.data.images if im.users == 0]: bpy.data.images.remove(im)
    bpy.context.preferences.filepaths.save_version = 0   # do not rotate Lobby.blend1
    bpy.ops.wm.save_as_mainfile(filepath=real_out, compress=False)
    for f in (tmp, tmp + "1", Bm.KART_JSON, tmp.replace(".blend", ".meta.json")):
        if os.path.exists(f): os.remove(f)
    print("PATCHED", len(done), done)

if __name__ == "__main__":
    keys = [k.strip() for k in os.environ.get("LOBBY_KEYS", "").split(",") if k.strip()]
    if os.environ.get("LOBBY_KEYS", "").strip().lower() == "default":
        keys = LOBBY_PATCH_DEFAULT.split(",")
    if keys:
        patch(keys)
    else:
        rnd = A.build()
        Bm.build_rest(rnd)
