
import bpy, json
BASE = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game"
a = bpy.data.images.load(BASE + r"\ArtSource\Arenas\_build\city_palette_original.png")
b = bpy.data.images.load(BASE + r"\Assets\_Game\Art\City\city_palette.png")
pa = [int(round(v * 255)) for v in a.pixels[:]]
pb = [int(round(v * 255)) for v in b.pixels[:]]
changed = {}
for y in range(256):
    for x in range(256):
        i = (y * 256 + x) * 4
        if pa[i:i+4] != pb[i:i+4]:
            changed[(x // 16, y // 16)] = "%02x%02x%02x" % tuple(pb[i:i+3])
# every changed cell must be uniform and previously empty grey
bad = []
for (cx, cy), col in changed.items():
    old = pa[((cy*16+8)*256 + cx*16+8)*4:((cy*16+8)*256 + cx*16+8)*4+4]
    if old != [128,128,128,255]: bad.append((cx, cy, old))
print("PALCHK " + json.dumps({"size_a": list(a.size), "size_b": list(b.size), "changed_cells": {"%d,%d" % k: v for k, v in sorted(changed.items())}, "overwrote_non_empty": bad}))
