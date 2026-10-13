
import subprocess, sys, json, os
jobs = json.load(open(sys.argv[1], encoding="utf-8"))
done = sys.argv[2]
for j in jobs:
    cmd = [j["exe"], "--background"] + ([j["blend"]] if j.get("blend") else []) + ["--python", j["script"]] + (["--"] + j["args"] if j.get("args") else [])
    r = subprocess.run(cmd, capture_output=True, text=True, errors="ignore")
    if j.get("log"):
        open(j["log"], "w", encoding="utf-8").write(r.stdout[-6000:] + "\n--ERR--\n" + r.stderr[-3000:])
open(done, "w").write("x")
