"""
Tuning parts of the rally sedan (cartuning.py says how a part works):

  blender -b --python gen_rally_sedan_parts.py -- <folder for the .fbx files> [<id> ...]
"""
import os, sys
import numpy as np
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import cartuning as ct
from cartuning import Geo, Part, lerp, part, sm
ARGS = sys.argv[sys.argv.index("--") + 1:]
OUT = os.path.abspath(ARGS[0])
C, car = ct.borrow("gen_rally_sedan", OUT)


@part("spoiler-rally")
def spoiler_rally(h):
    """The tall wing. The stock car has no spoiler, so this one is only added."""
    g = Geo()                                                        # the tall wing: a blade on two swept feet, plates at its ends
    blade = [(0.0, 0.0), (.014, .018), (.070, .034), (.150, .038), (.222, .050), (.228, .038), (.120, .006), (.030, -.014)]
    secs = []
    for x in np.linspace(-.690, .690, 9):
        k = abs(x) / .690
        y0, z0 = 1.925 - .030 * k ** 2, 1.212 - .020 * k ** 2
        secs.append([Vector((x, y0 + a, z0 + b)) for a, b in blade])
    for a, b in zip(secs, secs[1:]):
        g.grid([a + a[:1], b + b[:1]], "CarPaint", lambda c: c - Vector((c.x, 2.02, 1.222)))
    for s in (1, -1):
        out = [(1.870, 1.150), (2.100, 1.140), (2.150, 1.175), (2.155, 1.275), (2.080, 1.272), (1.880, 1.222)]
        for x, d in ((.688, -1), (.702, 1)):
            g.poly([(s * x, y, z) for y, z in out], "CarPaint", (s * d, 0, 0))
        g.grid([[(s * x, y, z) for y, z in out + out[:1]] for x in (.688, .702)], "CarPaint", lambda c: Vector((0, c.y - 2.01, (c.z - 1.205) * 3)), smooth=False)
        rows = []
        for k in (0, .12, .5, .85, 1):                               # a foot: broad on the lid, narrower and further back under the blade
            z = lerp(1.004, 1.222, k)
            ya, yb = lerp(1.770, 1.940, k), lerp(2.010, 2.120, k)
            w = lerp(.044, .030, sm(k * 1.5))
            x = lerp(.490, .505, k)
            rows.append([Vector((s * x + dx * w, y, z)) for y, dx in ((ya, 0), (lerp(ya, yb, .25), 1), (lerp(ya, yb, .7), 1), (yb, 0), (lerp(ya, yb, .7), -1), (lerp(ya, yb, .25), -1), (ya, 0))])
        g.grid(rows, "CarPaint", lambda c, s=s: Vector((c.x - s * .497, (c.y - 1.96) * .15, 0)))
    g.shade(45)
    Part().geo(g).build("body_panel_boot_spoiler", h)


ct.export(car, OUT, ARGS[1:])
