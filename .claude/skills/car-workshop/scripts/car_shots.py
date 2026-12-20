#!/usr/bin/env python3
"""Pictures of library cars in the game's own shaders, taken by the open Unity editor (MCP for Unity must be running).

  python3 car_shots.py <out folder> <model> [<model> ...] [--dent] [--port <n>] [--dark] [--close] [--flat] [--mouths]
                         [--cam <angle>,<height>,<distance>[,<lens>]] [--sun-behind] [--batch <Unity executable>]

<model> is the FBX's name (s13-coupe, porsche-911), with parts as the garage fits them: s13-coupe+bonnet-vented+exhaust-twin. Every lamp is lit, the sky rim is on. Works in a preview scene: the open
scene is not touched. --dent recomputes the normals the way a hit does. --dark leaves the lamps off.
--flat: front, side, rear and top without any perspective, 1 m = 159 pixels, to lay over a measured drawing.
--cam: one picture from where a photo was taken, to hold beside it: angle round the car in degrees (0 its nose, 90 its left side, 180 its tail,
-90 its right), the camera's height and its distance from the car's middle in metres, the lens as on a 35 mm camera (default 50).
--sun-behind: the sun stands behind the car instead of before it: without it a tail lamp's pane is always in the shade and never shines.
--mouths: an orange rod out of every exhaust mouth the game knows, as wide and the way the flame goes.
--close: details instead of the whole car (intake, face, lamp, stop, wheel, rear). --batch: with the project closed, starts Unity by
itself, brings the car library up to date first and takes the pictures (about a minute).
Writes <model>_<view>.png (960x540, MSAA 4x) and <model>_<view>_small.png (480x270, no anti-aliasing, as a far car looks).
"""
import glob, json, math, os, socket, struct, subprocess, sys

HERE = os.path.dirname(os.path.abspath(__file__))


def run(code, port, timeout=300):
    s = socket.create_connection(("127.0.0.1", port), 5)
    s.settimeout(timeout)
    hello = b""
    while not hello.endswith(b"\n"):
        hello += s.recv(1)
    data = json.dumps({"type": "execute_code", "params": {"action": "execute", "code": code, "safety_checks": True, "compiler": "auto"}}).encode()
    s.sendall(struct.pack(">Q", len(data)) + data)

    def take(n):
        b = b""
        while len(b) < n:
            c = s.recv(n - len(b))
            if not c:
                raise EOFError("the editor closed the connection")
            b += c
        return b
    while True:
        n = struct.unpack(">Q", take(8))[0]
        if n:
            return json.loads(take(n).decode())


def editor_port():
    """The port this project's editor listens on, from the status files MCP for Unity keeps; 6400 when there are none."""
    root = os.path.abspath(os.path.join(HERE, "..", "..", "..", "..", "Assets")).replace("\\", "/")
    for f in sorted(glob.glob(os.path.expanduser("~/.unity-mcp/unity-mcp-status-*.json")), key=os.path.getmtime, reverse=True):
        try:
            s = json.load(open(f, encoding="utf-8"))
        except (OSError, ValueError):
            continue
        if s.get("project_path", "").replace("\\", "/").rstrip("/") == root:
            return s.get("unity_port", 6400)
    return 6400


def batch(code, unity):
    """The same with the editor closed: the code goes into a script that is gone again afterwards."""
    root = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
    script = os.path.join(root, "Assets", "_Game", "Scripts", "Editor", "TmpCarShots.cs")
    log = os.path.join(root, "Logs", "car_shots.log")
    with open(script, "w", encoding="utf-8") as f:
        f.write("using UnityEngine; using UnityEditor;\npublic static class TmpCarShots {\n public static void Run() { CarParty.EditorTools.PrototypeBuilder."
                "RunCarUpkeepOnce(); Debug.Log(\"CAR SHOTS \" + Take()); }\n static string Take() {\n" + code + "\n}\n}\n")
    try:
        done = subprocess.run([unity, "-batchmode", "-quit", "-projectPath", root, "-executeMethod", "TmpCarShots.Run", "-logFile", log]).returncode
    finally:
        for f in (script, script + ".meta"):
            if os.path.exists(f):
                os.remove(f)
    lines = open(log, encoding="utf-8", errors="replace").read().splitlines()
    said = [x for x in lines if x.startswith("CAR SHOTS ")]
    trouble = [x for x in lines if "error CS" in x or "another Unity instance" in x or x.startswith("[CarParty]") and ("missing" in x or "not a part" in x)]
    print("\n".join(dict.fromkeys(trouble)))
    if not said:
        sys.exit("Unity ended with %d; see %s" % (done, log))
    print(said[-1][10:])


def main():
    args = sys.argv[1:]
    port = editor_port()
    if "--port" in args:
        i = args.index("--port")
        port = int(args[i + 1])
        del args[i:i + 2]
    unity = None
    if "--batch" in args:
        i = args.index("--batch")
        unity = args[i + 1]
        del args[i:i + 2]
    cams = ""
    if "--flat" in args:
        cams = ("ortho = true; names = new[] { \"flat_front\", \"flat_side\", \"flat_rear\", \"flat_top\" }; "
                "from = new[] { new Vector3(0, .7f, 10), new Vector3(-10, .7f, 0), new Vector3(0, .7f, -10), new Vector3(0, 10, 0) }; "
                "at = new[] { new Vector3(0, .7f, 0), new Vector3(0, .7f, 0), new Vector3(0, .7f, 0), Vector3.zero }; fov = new[] { 30f, 30f, 30f, 30f };")
    if "--cam" in args:
        i = args.index("--cam")
        try:
            n = [float(v) for v in args[i + 1].split(",")]
            angle, height, distance = n[:3]
        except (IndexError, ValueError):
            sys.exit("--cam <angle>,<height>,<distance>[,<lens>]   e.g. --cam 35,1.5,6,50")
        del args[i:i + 2]
        lens = n[3] if len(n) > 3 else 50.0
        a = math.radians(angle)
        fov = math.degrees(2 * math.atan(36.0 * 9 / 16 / 2 / lens))            # the picture is 16:9, as wide as the film
        cams = ('ortho = false; names = new[] { "cam%d" }; from = new[] { new Vector3(%.4ff, %.4ff, %.4ff) }; at = new[] { new Vector3(0, .6f, 0) }; '
                "fov = new[] { %.4ff };" % (round(angle), -math.sin(a) * distance, height, math.cos(a) * distance, fov))
    dent, dark, close, mouths = ("--" + w in args for w in ("dent", "dark", "close", "mouths"))
    args = [a for a in args if not a.startswith("--")]
    if len(args) < 2:
        sys.exit(__doc__)
    out = os.path.abspath(args[0]).replace("\\", "/")
    os.makedirs(out, exist_ok=True)
    code = open(os.path.join(HERE, "car_shots.cs"), encoding="utf-8").read()
    if "--sun-behind" in sys.argv:
        sun = "Quaternion.Euler(45, 120, 0)"
        assert code.count(sun) == 1
        code = code.replace(sun, "Quaternion.Euler(34, 28, 0)")
    code = (code.replace("@OUT@", out).replace("@CARS@", ",".join(args[1:]))
            .replace("@CAMS@", cams).replace("@DENT@", str(dent).lower()).replace("@DARK@", str(dark).lower()).replace("@CLOSE@", str(close).lower()).replace("@MOUTHS@", str(mouths).lower())
            .replace("@REF@", "" if unity else "ref "))                 # an 'in' parameter: the editor's own C# 6 wants ref, the project's C# 9 does not take it)
    if unity:
        batch(code, unity)
        print("pictures in", out)
        return
    try:
        r = run(code, port)
    except OSError as e:
        sys.exit("Unity editor not reachable on port %d (%s). Open the project and start MCP for Unity." % (port, e))
    r = r.get("result", r)
    if not r.get("success"):
        sys.exit("failed: %s" % (r.get("error") or r))
    print((r.get("data") or {}).get("result"))
    print("pictures in", out)


if __name__ == "__main__":
    main()
