
import sys, bpy, json, os
argv = sys.argv[sys.argv.index("--") + 1:]
out = {}
for fn in sorted(os.listdir(argv[0])):
    if not (fn.lower().endswith(".png") and fn.startswith(argv[1])): continue
    img = bpy.data.images.load(os.path.join(argv[0], fn))
    w, h = img.size; px = img.pixels[:]
    n = w * h; step = max(1, n // 30000); cnt = {}
    for i in range(0, n, step):
        k = (round(px[i*4], 1), round(px[i*4+1], 1), round(px[i*4+2], 1)); cnt[k] = cnt.get(k, 0) + 1
    tot = sum(cnt.values()); top = sorted(cnt.items(), key=lambda kv: -kv[1])[:2]
    sky = (0.6, 0.8, 1.0)
    out[fn] = {"colors": len(cnt), "dominant_frac": round(top[0][1] / tot, 2), "dominant": top[0][0], "second_frac": round(top[1][1] / tot, 2) if len(top) > 1 else 0}
print("IMGCHK " + json.dumps(out))
