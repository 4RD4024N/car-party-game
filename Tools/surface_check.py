#!/usr/bin/env python3
"""Which surface texture each colour in a map's build script lands on (ART_BIBLE §3: colour = surface).

Every palette cell carries a surface (Assets/_Game/Art/Surfaces/surfaces.json, drawn by CarParty/Surface Triplanar).
The build scripts snap their colours to the nearest palette cell, so a colour picked by eye can land on hay or painted
metal. This lists every hex literal in the given files with the cell it snaps to, that cell's surface and its L*.

usage: python3 Tools/surface_check.py ArtSource/Maps/_build/SumoMarket.py [more files...] [--floor]
  --floor  only flag the colours whose surface is not a floor surface (for the play-surface colours you pass)
"""
import json, os, re, sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
PALETTE = os.path.join(ROOT, "Assets", "_Game", "Art", "City", "city_palette.png")
SURFACES = os.path.join(ROOT, "Assets", "_Game", "Art", "Surfaces", "surfaces.json")
FLOOR = {"Asphalt", "AsphaltWorn", "Concrete", "ConcretePanels", "Sand", "Dirt", "Gravel", "Grass", "GrassPitch", "Stone",
         "WoodPlanks", "RockCliff"}


def cells():
    from PIL import Image
    im = Image.open(PALETTE).convert("RGB")
    cp = im.width // 16
    return ["%02x%02x%02x" % im.getpixel((cx * cp + cp // 2, cy * cp + cp // 2)) for cy in range(16) for cx in range(16)]


def lstar(h):
    r, g, b = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    f = lambda c: ((c + 0.055) / 1.055) ** 2.4 if c > 0.04045 else c / 12.92
    y = 0.2126 * f(r) + 0.7152 * f(g) + 0.0722 * f(b)
    return round(116 * y ** (1 / 3) - 16 if y > 0.008856 else 903.3 * y)


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    floor_only = "--floor" in sys.argv
    pal = cells()
    surf = {e["hex"].lower().lstrip("#"): (e.get("surface") or "-", e.get("use") or "") for e in json.load(open(SURFACES))["palette"]}

    def near(h):
        rgb = tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))
        return min(pal, key=lambda c: sum((int(c[i * 2:i * 2 + 2], 16) - rgb[i]) ** 2 for i in range(3)))

    for path in args:
        text = open(path, encoding="utf-8").read()
        seen = {}
        for m in re.finditer(r'["\']#?([0-9a-fA-F]{6})["\']', text):
            h = m.group(1).lower()
            if h in seen:
                continue
            line = text.count("\n", 0, m.start()) + 1
            name = re.search(r'["\']?(\w+)["\']?\s*[:=]\s*["\']#?' + h, text[max(0, m.start() - 40):m.end()], re.I)
            seen[h] = (line, name.group(1) if name else "")
        print("==", os.path.relpath(path, ROOT))
        for h, (line, name) in sorted(seen.items(), key=lambda kv: kv[1][0]):
            n = near(h)
            s, use = surf.get(n, ("-", ""))
            bad = s not in FLOOR
            if floor_only and not bad:
                continue
            flag = "  <-- not a floor surface" if bad and floor_only else ""
            snap = "" if n == h else f" -> #{n}"
            print(f"  {line:5d} {name:14s} #{h}{snap:10s} {s:15s} {use:6s} L*{lstar(n):3d}{flag}")


if __name__ == "__main__":
    main()
