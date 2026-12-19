"""
Template: tuning parts for a car that has only its .blend (every car before the S13). Works on any of them as it is:

  blender -b --python gen_parts_template.py -- <car .blend> <folder for the .fbx files> [<id> ...]

For a real car copy it to gen_<car>_parts.py and shape the parts after photographs of the real ones: what is here is only the way
each kind is made. Write the car's material names from the log (MATS); 'DARK' below picks one that is there.
"""
import os, sys
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import cartuning as ct
from cartuning import Geo, Part, lerp, part, sm
ARGS = sys.argv[sys.argv.index("--") + 1:]
car = ct.from_blend(ARGS[0])
print("MATS", sorted(car.mats))
DARK = next(m for m in ("LampDark", "Trim", "Trim_Atlas") if m in car.mats)
AXF, AXR, WR = car.wheels()


@part("bonnet-bulge")
def bonnet_bulge(h):
    """The stock bonnet with a power dome. The border stays where it is, so the gap round it stays even."""
    P = car.panel("body_panel_bonnet")
    x1 = max(abs(p.x) for p in P.v)
    y0, y1 = min(p.y for p in P.v), max(p.y for p in P.v)

    def move(p):
        across = 1 - sm((abs(p.x) - .10 * x1) / (.45 * x1))
        t = (p.y - y0) / (y1 - y0)
        up = across * sm((t - .12) / .30) * (1 - sm((t - .70) / .20))
        return p + Vector((0, 0, .045 * up)) if up > 0 else None
    P.bend(move).build("body_panel_bonnet", h)


@part("skirts-plain")
def skirts(h):
    """A strip along each sill from wheel to wheel: its section (z, out) laid on the car's own side."""
    ys = [lerp(AXF + WR + .09, AXR - WR - .09, i / 12) for i in range(13)]
    foot = min(p.z for p in (car.side(y, z) for y in ys[2:-2] for z in (.20, .24, .28, .32, .36)) if p)      # the lowest the side is found at
    for sx, s in ((1, "L"), (-1, "R")):
        # the side leans in toward its foot: the strip stands off its furthest place
        wide = [max(abs(p.x) for p in (car.side(y, z, 0, sx) for z in (foot, foot + .04, foot + .08, foot + .12)) if p) for y in ys]
        rows = [[Vector((sx * (w + out), y, foot + dz)) for w, y in zip(wide, ys)] for dz, out in ((.085, -.030), (.080, .006), (.030, .020), (-.030, .026), (-.034, -.060))]
        g = Geo()
        g.grid(rows[:4], "CarPaint", (sx, 0, .2))
        g.grid(rows[3:], DARK, (0, 0, -1), smooth=False)
        for e, d in ((0, -1), (-1, 1)):
            g.poly([r[e] for r in rows], "CarPaint", (0, d, 0))
        g.shade(35)
        Part().geo(g).build("body_skirt_" + s, h)


ct.export(car, os.path.abspath(ARGS[1]), ARGS[2:])
