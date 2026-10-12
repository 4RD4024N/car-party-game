
import sys, bpy, json, os
argv = sys.argv[sys.argv.index("--") + 1:]
out = {}
for fn in os.listdir(argv[0]):
    if not fn.lower().endswith(".png"): continue
    img = bpy.data.images.load(os.path.join(argv[0], fn))
    w, h = img.size
    px = img.pixels[:]
    n = w * h
    step = max(1, n // 20000)
    r = g = b = 0.0; cnt = 0; cols = set()
    for i in range(0, n, step):
        r += px[i*4]; g += px[i*4+1]; b += px[i*4+2]; cnt += 1
        cols.add((round(px[i*4], 1), round(px[i*4+1], 1), round(px[i*4+2], 1)))
    out[fn] = {"size": [w, h], "mean": [round(r/cnt, 3), round(g/cnt, 3), round(b/cnt, 3)], "distinct_colors": len(cols)}
print("IMGCHK " + json.dumps(out))
