# Builds docs/audit/model_zfight.json + .md from ArtSource/ZFix3/out/*.json
import json, glob, os, re, subprocess
BASE = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game"
OUT = os.path.join(BASE, "ArtSource", "ZFix3", "out")
INVIS = ("COL_", "MK_")

def py_files():
    fs = glob.glob(os.path.join(BASE, "ArtSource", "*", "_build", "*.py"))
    return [f for f in fs if "ZFix" not in f and "CarFix" not in f]
PY = {f: open(f, encoding="utf-8", errors="ignore").read() for f in py_files()}

def rel(p):
    return os.path.relpath(p, BASE).replace("\\", "/")

def script_for(fbx):
    area, name = fbx.split("/")[0], os.path.splitext(fbx.split("/")[-1])[0]
    fixed = {
        "Arenas/FootballBall.fbx": "ArtSource/Arenas/_build/build_ball.py",
        "Arenas/FootballField.fbx": "ArtSource/Arenas/_build/build_football.py",
        "Arenas/FootballField_Beach.fbx": "ArtSource/Arenas/_build/build_football_themes.py",
        "Arenas/FootballField_Street.fbx": "ArtSource/Arenas/_build/build_football_themes.py",
        "Arenas/SumoArenas.fbx": "ArtSource/Arenas/_build/build_sumo.py (+sumo_arenas_a.py, sumo_arenas_b.py, sumo_lib.py)",
        "Tracks/CoastalRoad.fbx": "ArtSource/Tracks/_build/build_coastal.py",
        "Tracks/GrandPrix.fbx": "ArtSource/Tracks/_build/build_grandprix.py",
        "Tracks/MountainPass.fbx": "ArtSource/Tracks/_build/build_mountain.py",
        "Lobby/Lobby.fbx": "ArtSource/Lobby/_build/build_lobby.py",
        "City/City.fbx": "ArtSource/City/City.blend (hand/gen scene; exported by ArtSource/ZFix/_build/export_city.py)",
        "RealCars/creature/creature.fbx": "ArtSource/Party/_build/build_creature.py",
    }
    if fbx in fixed:
        return fixed[fbx]
    if area == "Props":
        return "ArtSource/Props/_build/build_props.py"
    if area == "Drift":
        return "unity-generated (Drift/Models; placed by Assets/_Game/Scripts/Editor/DriftPortBuilder.cs / DriftMapBuilder.cs; no ArtSource build script)"
    if area == "CarKit":
        if "Lamps" in fbx:
            return "Tools/build_car_lamps.py"
        return "external (Kenney Car Kit, patched by ArtSource/CarFix/_build/carchain.py)"
    if area == "RealCars":
        car = fbx.split("/")[1]
        g = "ArtSource/RealCars/gen_%s.py" % car.replace("-", "_")
        if os.path.exists(os.path.join(BASE, g)):
            return g + " + ArtSource/RealCars/export_realcar.py"
        return "ArtSource/RealCars/export_realcar.py (from .blend, car-from-images)"
    if area == "Weapons":
        if name.startswith("Mount_"):
            return "ArtSource/Weapons/_build/build_mounts.py"
        if re.search(r"[\"']%s[\"']" % re.escape(name), PY.get(os.path.join(BASE, "ArtSource", "Weapons", "_build", "build_icons_new.py"), "")) and name.startswith("Icon_") \
                and not re.search(r"[\"']%s[\"']" % re.escape(name), PY.get(os.path.join(BASE, "ArtSource", "Weapons", "_build", "build_weapons.py"), "")):
            return "ArtSource/Weapons/_build/build_icons_new.py"
        return "ArtSource/Weapons/_build/build_weapons.py"
    if area == "Party":
        if name.startswith("BombContainer"):
            return "ArtSource/Party/_build/build_bomb_factory.py"
        if name.startswith("ScrapCube"):
            return "ArtSource/Party/_build/build_bomb_arenas.py"
        hits = [rel(f) for f, s in PY.items() if re.search(r"[\"']%s[\"']" % re.escape(name), s)]
        hits = [h for h in hits if "/Party/" in h] or hits
        return hits[0] if len(hits) == 1 else (" | ".join(sorted(hits)) if hits else "unknown")
    return "unknown"

def main():
    models = []
    for f in sorted(glob.glob(os.path.join(OUT, "*.json"))):
        r = json.load(open(f, encoding="utf-8"))
        if "error" in r:
            models.append({"fbx": r["fbx"], "error": r["error"], "script": script_for(r["fbx"])}); continue
        vis, inv = [], []
        for g in r["same"]:
            (inv if g["objA"].startswith(INVIS) or g["objB"].startswith(INVIS) else vis).append(g)
        opp_vis = [g for g in r["opp"] if not (g["objA"].startswith(INVIS) or g["objB"].startswith(INVIS))]
        flick = [g for g in vis if g["samecolor_pairs"] < g["polygon_pairs"]]
        m = {
            "fbx": "Assets/_Game/Art/" + r["fbx"], "script": script_for(r["fbx"]), "tris": r["tris"], "objects": r["objects"],
            "overlaps": sum(g["polygon_pairs"] for g in vis),
            "overlap_area_m2": round(sum(g["area_m2"] for g in vis), 3),
            "colour_mismatch_pairs": sum(g["polygon_pairs"] - g["samecolor_pairs"] for g in vis),
            "colour_mismatch_area_m2": round(sum(g["area_m2"] - g["samecolor_area_m2"] for g in vis), 3),
            "max_plane_gap_mm": round(1000 * max([g["max_plane_gap_m"] for g in vis] or [0]), 2),
            "underside_area_m2": round(sum(g["down_area_m2"] for g in vis), 3),
            "same_object_pairs": sum(g["polygon_pairs"] for g in vis if g["same_object"]),
            "cross_object_pairs": sum(g["polygon_pairs"] for g in vis if not g["same_object"]),
            "invisible_collider_pairs": sum(g["polygon_pairs"] for g in inv),
            "back_to_back_pairs": sum(g["polygon_pairs"] for g in opp_vis),
            "back_to_back_area_m2": round(sum(g["area_m2"] for g in opp_vis), 3),
            "groups": vis[:40], "groups_truncated": max(0, len(vis) - 40),
            "back_to_back_groups": opp_vis[:15],
        }
        models.append(m)
    hit = [m for m in models if m.get("overlaps")]
    fam = {}
    for m in hit:
        fam.setdefault(m["script"], []).append(m)
    families = []
    for s, ms in sorted(fam.items(), key=lambda kv: -sum(x["overlap_area_m2"] for x in kv[1])):
        ms.sort(key=lambda x: -x["overlap_area_m2"])
        families.append({"script": s, "models": [m["fbx"] for m in ms], "overlaps": sum(m["overlaps"] for m in ms),
                         "overlap_area_m2": round(sum(m["overlap_area_m2"] for m in ms), 2)})
    rep = {
        "method": {
            "tool": "ArtSource/ZFix3/_build/zscan_fbx.py (Blender 5.2 headless, FBX import, world-space triangles)",
            "plane_tolerance_m": 0.002, "normal_dot_min": 0.995, "min_overlap_area_m2": 2e-5, "min_overlap_width_m": 0.0005,
            "notes": ["overlaps = same-facing coplanar polygon pairs whose projected overlap > 0.2 cm^2 (edge-sharing neighbours ignored)",
                      "pairs where either object is COL_/MK_ (renderer removed by PrototypeBuilder.SetupPrefixed) are counted only as invisible_collider_pairs",
                      "colour_mismatch = the two faces sample different palette UVs (visible flicker); same-colour pairs are identical colour -> mostly invisible but still double overdraw / shadow acne",
                      "underside_area = overlap on faces pointing down (Z<-0.7), usually hidden under the floor",
                      "back_to_back = coplanar overlapping faces with opposite normals (two sides of a card / closed thin slab); not z-fighting with backface culling, listed separately",
                      "Drift Models: no Blender build script in ArtSource; marked unity-generated",
                      "colour check uses the 16x16 city palette cell of each face's mean UV; RealCars/CarKit are textured, so their colour_mismatch is only indicative",
                      "max_plane_gap_mm: largest normal offset among overlapping pairs; ~0 = exactly coplanar (duplicate/overlapping faces), 1-2 mm = decal/inset placed slightly above a surface"]},
        "scanned": len(models), "models_with_overlaps": len(hit),
        "models_with_back_to_back_only": len([m for m in models if not m.get("overlaps") and m.get("back_to_back_pairs")]),
        "families": families,
        "models": sorted(models, key=lambda m: -m.get("overlap_area_m2", 0)),
    }
    od = os.path.join(BASE, "docs", "audit"); os.makedirs(od, exist_ok=True)
    json.dump(rep, open(os.path.join(od, "model_zfight.json"), "w", encoding="utf-8"), indent=1)
    L = ["# Model z-fighting audit", "",
         "Scanner: `ArtSource/ZFix3/_build/zscan_fbx.py` (Blender headless). Coplanar = within 2 mm and normals within ~5.7 deg; "
         "overlap = projected intersection > 0.2 cm^2 (pairs that only share an edge are ignored). COL_/MK_ objects have no renderer in game and are excluded from the main counts.", "",
         "Scanned %d FBX, %d have visible same-facing overlaps, %d only have back-to-back faces." % (len(models), len(hit), rep["models_with_back_to_back_only"]), "",
         "Columns: pairs = overlapping polygon pairs; area = overlap m^2; mismatch = pairs/area whose two faces have different palette colours (these flicker visibly); under = area on downward faces; same/cross = within one mesh / between meshes of the FBX; COL = pairs involving invisible COL_/MK_ meshes; b2b = back-to-back pairs.", ""]
    for fm in families:
        L.append("## %s" % fm["script"]); L.append("")
        L.append("| model | pairs | area m2 | mismatch pairs | mismatch m2 | gap mm | under m2 | same/cross | COL | b2b | worst group (objA / objB, pairs, area, example at) |")
        L.append("|---|---|---|---|---|---|---|---|---|---|---|")
        for f in fm["models"]:
            m = next(x for x in hit if x["fbx"] == f)
            g = m["groups"][0]
            L.append("| %s | %d | %.3f | %d | %.3f | %.2f | %.3f | %d/%d | %d | %d | %s / %s, %d, %.3f, %s |" % (
                f.replace("Assets/_Game/Art/", ""), m["overlaps"], m["overlap_area_m2"], m["colour_mismatch_pairs"], m["colour_mismatch_area_m2"], m["max_plane_gap_mm"],
                m["underside_area_m2"], m["same_object_pairs"], m["cross_object_pairs"], m["invisible_collider_pairs"], m["back_to_back_pairs"],
                g["objA"], g["objB"], g["polygon_pairs"], g["area_m2"], g["examples"][0]["at"]))
        L.append("")
    b2b = [m for m in models if not m.get("overlaps") and m.get("back_to_back_pairs")]
    L.append("## Back-to-back only (no same-facing overlap)"); L.append("")
    L.append("| model | script | b2b pairs | area m2 |"); L.append("|---|---|---|---|")
    for m in sorted(b2b, key=lambda m: -m["back_to_back_area_m2"]):
        L.append("| %s | %s | %d | %.3f |" % (m["fbx"].replace("Assets/_Game/Art/", ""), m["script"], m["back_to_back_pairs"], m["back_to_back_area_m2"]))
    L.append("")
    clean = [m["fbx"].replace("Assets/_Game/Art/", "") for m in models if not m.get("overlaps") and not m.get("back_to_back_pairs") and "error" not in m]
    L.append("## Clean (%d)" % len(clean)); L.append(""); L.append(", ".join(clean)); L.append("")
    open(os.path.join(od, "model_zfight.md"), "w", encoding="utf-8").write("\n".join(L))
    print("models", len(models), "hit", len(hit), "families", len(families))
    for fm in families:
        print(fm["script"][:80], fm["overlaps"], fm["overlap_area_m2"], len(fm["models"]))

main()
