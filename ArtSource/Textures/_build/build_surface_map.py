# Palet rengi -> yuzey dokusu eslemesi. Kodu yalnizca okur, Assets/_Game/Art/Surfaces/surfaces.json yazar.
#   blender -b --factory-startup --python build_surface_map.py
import os, re, glob, json, collections, colorsys
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
OUT = os.path.join(ROOT, "Assets", "_Game", "Art", "Surfaces", "surfaces.json")
PARTS = os.path.join(HERE, "_report_parts")
RUNTIME = os.path.join(ROOT, "Assets", "_Game", "Scripts", "Runtime")

NULL = "__null__"
# (desen, anahtar ya da NULL, neden) - sirasi onemli, ilk eslesen kazanir
RULES = [
    (r"(fade|ribbon|trail|^fx$|smoke|spark|blood)", NULL, "saydam/efekt malzemesi"),
    (r"(neon|lamp|led$|^led|glow|light|beacon|flame|fire|^lit|lit$|litcolor|exit|screen|cyan|emiss|signalhead)", NULL, "isik/neon/ekran"),
    (r"(glass|window|water|sky|abyss)", NULL, "cam/su/gokyuzu/bosluk"),
    (r"(skin|hair|blush|eye|mouth|face|cheek|lip)", NULL, "karakter detayi"),
    (r"(^p_|team|player)", NULL, "oyuncu rengi"),
    (r"(hz_|hazard|warn|stripe|line|^paint$|zone|grid|mark|arrow|number|curbred|^tankstripe)", NULL, "oyunun cizdigi isaret/serit/uyari"),
    (r"(^hole$)", NULL, "delik/bosluk"),
    (r"(tron|^t_)", "TronFloor", ""),
    (r"(lotasph|asph_p|asph_dp|oil|patch)", "AsphaltWorn", ""),
    (r"(tarmac|asph|road)", "Asphalt", ""),
    (r"(skid)", NULL, "lastik izi (oyun ciziyor)"),
    (r"(paving|paver|slab|panel|tile|cellcolor|^cell)", "ConcretePanels", ""),
    (r"(ice|frost|snow|solida|solidb)", "Ice", ""),
    (r"(tallgrass|grass|lawn|turf|pitch)", "Grass", ""),
    (r"(hedge|leaf|bush|moss|shrub|foliage|^tree)", "Hedge", ""),
    (r"(gravel|pebble)", "Gravel", ""),
    (r"(dirt|soil|mud|crater|^track$|ground|earth|mine|^path)", "Dirt", ""),
    (r"(sand|dune|beach)", "Sand", ""),
    (r"(rock|cliff|boulder|cave)", "RockCliff", ""),
    (r"(stone|cobble|castle|rubble)", "Stone", ""),
    (r"(brick|chimney)", "BrickWall", ""),
    (r"(roof|shed|warehouse|cladding|corrug)", "MetalCorrugated", ""),
    (r"(tread|walkway|grate|catwalk|deck)", "MetalTread", ""),
    (r"(tyre|tire|rubber|belt|wheel|bumper)", "Rubber", ""),
    (r"(hay|straw|bale|scarecrow|fuse)", "Hay", ""),
    (r"(wood|plank|crate|pallet|boxes|bench|trunk|twig|deadwood|^dead|log|board|barn|fence)", "WoodPlanks", ""),
    (r"(conc|concrete|curb|pillar|platform|epoxy|cement|kerb|plinth|coping|groove|fountain|^wall_j|^floor)", "Concrete", ""),
    (r"(plaster|stucco|facade|house|building|bldg|kcore|kband|krib|kcorner|apart|shop|chapel|^wall|booth|station|cream|beige|terra|sage|mold|soot|char$|burnt)", "Plaster", ""),
    (r"(steel|metal|iron|frame|rail|beam|girder|crane|upright|pipe|tank|post|pole|bollard|cont|container|sign|barrier|trim|housing|rim|bomb|rust|silver|gold|^mh$|manhole|machine|hub|truss|cage|mount|gun|turret|plate|chrome|cap$|^cap|scaffold|silo|sweeper|wire|door|ramp)", "PaintedMetal", ""),
    (r"(plastic|toy|cone|barrel|bucket|ball|flag|ring|cushion|duck|balloon|pad|button|velvet|tarp|fabric|cloth|khaki|olive|canvas|tent|seat|watcher|skull|collar|card|tape|bone)", "Plastic", ""),
]
LINE_RULES = [(r"\bTEAM\b", NULL, "oyuncu takim rengi"), (r"\bCONT\b\s*=", "PaintedMetal", ""), (r"ArenaKit\.Fade", NULL, "saydam/efekt malzemesi")]
FILE_RULES = {  # dosyaya ozgu duzeltmeler: (dosya parcasi, ad deseni) -> anahtar
    ("TrafficCity.cs", r"^(white|yellow)$"): (NULL, "yol boyasi (oyun ciziyor)"),
    ("TronMode.cs", r"^floor$"): ("TronFloor", ""),
    ("LabyrinthMode.cs", r"^wallcolor$"): ("Hedge", ""),
    ("LabyrinthMode.cs", r"^floorcolor$"): ("Gravel", ""),
    ("PaintMode.cs", r"^floor$"): ("Concrete", ""),
    ("football", r"grass"): ("GrassPitch", ""),
    ("build_traffic.py", r"^(red|yellow|green)$"): (NULL, "trafik isigi rengi"),
    ("build_traffic.py", r"^lobby$"): (NULL, "cam/vitrin"),
}
DETAIL_ONLY = {"PaintedMetal", "Plastic"}

def hx_rgb(h): return tuple(int(h[i:i + 2], 16) / 255.0 for i in (1, 3, 5))
def hx(r, g, b):
    f = lambda x: max(0, min(255, int(round(float(x) * 255))))
    return "#%02X%02X%02X" % (f(r), f(g), f(b))

def classify(name, line, path):
    n = name.lower()
    for (fp, pat), res in FILE_RULES.items():
        if fp.lower() in path.lower() and re.search(pat, n):
            return res
    for pat, key, why in LINE_RULES:
        if re.search(pat, line):
            return key, why
    for pat, key, why in RULES:
        if re.search(pat, n):
            return key, why
    return None, ""

def collect():
    occ = []  # (hex, source, name, line, path)
    key_re = re.compile(r"""["']?([A-Za-z_][A-Za-z0-9_]*)["']?\s*[:=]\s*\(?\s*["'](#[0-9A-Fa-f]{6})["']""")
    hex_re = re.compile(r"""["'](#[0-9A-Fa-f]{6})["']""")
    for p in sorted(glob.glob(os.path.join(ROOT, "ArtSource", "*", "_build", "*.py"))):
        if os.path.abspath(p).startswith(HERE):
            continue
        rel = os.path.relpath(p, ROOT).replace("\\", "/")
        for i, l in enumerate(open(p, encoding="utf-8", errors="ignore").read().splitlines()):
            if l.strip().startswith("#"):
                continue
            named = {m.start(2): (m.group(2).upper(), m.group(1)) for m in key_re.finditer(l)}
            last = None
            for m in hex_re.finditer(l):
                h = m.group(1).upper()
                pos = m.start(1)
                nm = None
                for k, (hh, kk) in named.items():
                    if abs(k - pos) <= 1:
                        nm = kk
                if nm is None:
                    nm = last or "?"
                last = nm
                occ.append((h, "%s:%d:%s" % (rel, i + 1, nm), nm, l, rel))
    num = r"(-?[0-9]*\.?[0-9]+)f?"
    re_static = re.compile(r"static\s+readonly\s+Color\s+(\w+)\s*=\s*new(?:\s*Color)?\s*\(\s*" + num + r"\s*,\s*" + num + r"\s*,\s*" + num)
    re_inline = re.compile(r"new\s+Color\s*\(\s*" + num + r"\s*,\s*" + num + r"\s*,\s*" + num)
    for p in sorted(glob.glob(os.path.join(RUNTIME, "Modes", "**", "*.cs"), recursive=True)):
        rel = os.path.relpath(p, RUNTIME).replace("\\", "/")
        for i, l in enumerate(open(p, encoding="utf-8", errors="ignore").read().splitlines()):
            m = re_static.search(l)
            if m:
                occ.append((hx(*m.group(2, 3, 4)), "%s:%s" % (rel, m.group(1)), m.group(1), l, rel))
                continue
            if "ArenaKit." in l:
                q = re.search(r'"([^"]+)"', l)
                v = re.match(r"\s*(?:var\s+)?(\w+)", l)
                nm = q.group(1) if q else (v.group(1) if v else "?")
                for m2 in re_inline.finditer(l):
                    occ.append((hx(*m2.groups()), "%s:%d:%s" % (rel, i + 1, nm), nm, l, rel))
    return occ

def palette_cells():
    try:
        import bpy
        import numpy as np
        p = os.path.join(ROOT, "Assets", "_Game", "Art", "City", "city_palette.png")
        img = bpy.data.images.load(p, check_existing=False)
        img.colorspace_settings.name = "Non-Color"
        w, h = img.size
        a = np.empty(w * h * 4, np.float32); img.pixels.foreach_get(a); a = a.reshape(h, w, 4)
        bpy.data.images.remove(img)
        cells = {}
        for cy in range(16):
            for cx in range(16):
                px = a[cy * 16 + 8, cx * 16 + 8]
                h_ = hx(px[0], px[1], px[2])
                if h_ != "#808080":
                    cells.setdefault(h_, (cx, cy))
        return cells
    except Exception as e:
        print("palette read failed", e)
        return {}

def main():
    sets = {}
    for f in sorted(os.listdir(PARTS)):
        r = json.load(open(os.path.join(PARTS, f)))
        sets[r["key"]] = r
    occ = collect()
    per = collections.defaultdict(list)
    for h, src, nm, line, path in occ:
        key, why = classify(nm, line, path)
        if key is None:
            r, g, b = hx_rgb(h)
            hh, ss, vv = colorsys.rgb_to_hsv(r, g, b)
            if ss > 0.6 and vv > 0.85:
                key, why = NULL, "cok doygun/parlak renk: isik ya da oyun rengi"
            else:
                key, why = "Plastic", "genel renk adi, varsayilan (dusuk guven)"
        per[h].append(dict(source=src, wanted=None if key == NULL else key, why=why, name=nm))
    cells = palette_cells()
    for h, cell in cells.items():
        if h in per:
            continue
        r, g, b = hx_rgb(h)
        hh, ss, vv = colorsys.rgb_to_hsv(r, g, b)
        lum = 0.2126 * r + 0.7152 * g + 0.0722 * b
        if ss > 0.6 and vv > 0.85:
            k, why = None, "kod kaynagi yok; doygun/parlak: isik veya boya"
        elif ss < 0.12 and lum < 0.22:
            k, why = "Asphalt", "kod kaynagi yok; koyu gri (sehir paketi), renkten tahmin"
        elif ss < 0.15:
            k, why = "Concrete", "kod kaynagi yok; notr gri, renkten tahmin"
        elif 0.18 < hh < 0.45 and ss > 0.25:
            k, why = "Grass", "kod kaynagi yok; yesil, renkten tahmin"
        elif 0.02 < hh < 0.13 and vv < 0.7:
            k, why = "WoodPlanks", "kod kaynagi yok; kahverengi, renkten tahmin"
        else:
            k, why = "Plaster", "kod kaynagi yok; sehir bina rengi varsayimi, renkten tahmin"
        per[h].append(dict(source="Assets/_Game/Art/City/city_palette.png:cell(%d,%d)" % cell, wanted=k, why=why, name="cell"))

    palette, conflicts = [], []
    stat = collections.Counter()
    for h in sorted(per):
        uses = per[h]
        cnt = collections.Counter(u["wanted"] for u in uses)
        top = max(cnt.values())
        cands = [k for k, c in cnt.items() if c == top]
        chosen = next((k for k in cands if k is not None), None) if len(cands) > 1 else cands[0]
        if chosen is not None and chosen not in sets:
            chosen = None
        first = next(u for u in uses if u["wanted"] == chosen) if any(u["wanted"] == chosen for u in uses) else uses[0]
        entry = {"hex": h, "source": first["source"], "uses": len(uses)}
        if chosen is None:
            entry.update(surface=None, use=None, why=first["why"] or "dokusuz")
            stat["null"] += 1
        else:
            r, g, b = hx_rgb(h)
            mean = sets[chosen]["basecolor_mean_srgb"]
            dist = ((r - mean[0]) ** 2 + (g - mean[1]) ** 2 + (b - mean[2]) ** 2) ** 0.5
            use = "detail" if (chosen in DETAIL_ONLY or dist > 0.12) else "base"
            entry.update(surface=chosen, use=use)
            if "tahmin" in first["why"] or "varsayilan" in first["why"]:
                entry["why"] = first["why"]; entry["confidence"] = "low"
            stat[chosen] += 1
        palette.append(entry)
        distinct = set(u["wanted"] for u in uses)
        if len(distinct) > 1:
            conflicts.append({"hex": h, "chosen": chosen,
                              "uses": [{"source": u["source"], "wanted": u["wanted"]} for u in uses]})
    out_sets = []
    for k, r in sets.items():
        out_sets.append({"key": k, "tileMeters": r["tileMeters"], "resolution": r["resolution"],
                         "metallic": r["metallic"], "smoothness": r["smoothness"], "directional": r["directional"],
                         "files": r["files"], **({"why": r["why"]} if r.get("why") else {})})
    json.dump({"sets": out_sets, "palette": palette, "conflicts": conflicts}, open(OUT, "w", encoding="utf-8"),
              indent=2, ensure_ascii=False)
    summary = {"colors": len(palette), "by_surface": dict(stat), "conflicts": len(conflicts)}
    json.dump(summary, open(os.path.join(HERE, "_map_summary.json"), "w"), indent=1)
    print("[surfaces-map]", json.dumps(summary), flush=True)
    return summary

if __name__ == "__main__":
    main()
