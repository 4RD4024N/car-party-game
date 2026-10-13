import sys, json, traceback
a = sys.argv[sys.argv.index("--") + 1:]
name, path, step = a[0], a[1], float(a[2])
exec(open(r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\ZFix\_build\pipeline.py", encoding="utf-8").read())
try:
    r = pipeline(name, path, step=step)
    r["fix"] = [x[-300:] for x in r["fix"]]
except Exception:
    r = {"error": traceback.format_exc()}
json.dump(r, open(RP + r"\%s_pipe.json" % name, "w"))
