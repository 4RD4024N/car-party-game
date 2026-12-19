#!/usr/bin/env python3
"""Pictures of library cars in the game's own shaders, taken by the open Unity editor (MCP for Unity must be running).

  python3 car_shots.py <out folder> <model> [<model> ...] [--dent] [--port 6400] [--dark]

<model> is the FBX's name (s13-coupe, porsche-911). Every lamp is lit, the sky rim is on. Works in a preview scene: the open
scene is not touched. --dent recomputes the normals the way a hit does. --dark leaves the lamps off.
Writes <model>_<view>.png (960x540, MSAA 4x) and <model>_<view>_small.png (480x270, no anti-aliasing, as a far car looks).
"""
import json, os, socket, struct, sys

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


def main():
    args = sys.argv[1:]
    port = 6400
    if "--port" in args:
        i = args.index("--port")
        port = int(args[i + 1])
        del args[i:i + 2]
    dent, dark = "--dent" in args, "--dark" in args
    args = [a for a in args if not a.startswith("--")]
    if len(args) < 2:
        sys.exit(__doc__)
    out = os.path.abspath(args[0]).replace("\\", "/")
    os.makedirs(out, exist_ok=True)
    code = open(os.path.join(HERE, "car_shots.cs"), encoding="utf-8").read()
    code = (code.replace("@OUT@", out).replace("@CARS@", ",".join(args[1:]))
            .replace("@DENT@", str(dent).lower()).replace("@DARK@", str(dark).lower()))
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
