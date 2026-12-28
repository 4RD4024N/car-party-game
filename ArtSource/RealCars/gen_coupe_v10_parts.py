"""
Tuning parts of coupe-v10 (cartuning.py says how a part works; the turbo and the supercharger come from gen_induction_parts.py):

  blender -b --python gen_coupe_v10_parts.py -- ../../Assets/_Game/Art/RealCars/coupe-v10/parts [<id> ...]

A track set: a splitter under the nose, boards under the sills, a wing over the tail, and pipes along the sills that end before the rear wheels.
"""
import bmesh, math, os, sys
import numpy as np
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import carfit as fit
import carparts as cp
import cartuning as ct
from cartuning import Geo, Part, lerp, part, sm
ARGS = sys.argv[sys.argv.index("--") + 1:]
OUT = os.path.abspath(ARGS[0])
C, car = ct.borrow("gen_coupe_v10", OUT)
from gen_coupe_v10 import CI, G


def solid(P, secs, mats, angle=35):
    """A closed body through sections with as many points each; mats: one material, or one per strip along it."""
    n = len(secs[0])
    mats = [mats] * n if isinstance(mats, str) else mats
    g = Geo()
    for j in range(n):
        g.grid([[s[j], s[(j + 1) % n]] for s in secs], mats[j])
    for s in (secs[0], secs[-1]):
        g.poly(s, mats[0], (0, 0, 1))
    bmesh.ops.remove_doubles(g.bm, verts=g.bm.verts[:], dist=1e-5)
    bmesh.ops.recalc_face_normals(g.bm, faces=g.bm.faces[:])
    g.shade(angle)
    P.geo(g)


@part("lip-circuit")
def lip_circuit(h):
    """A flat black splitter under the bumper, its ends turned up before the wheels, two stays up to the bumper."""
    cs = list(range(0, CI["A0"]))
    secs = []
    for i, c in enumerate(cs):
        p, q = G[1][c], G[0][c]
        a, b = G[1][max(c - 1, 0)], G[1][c + 1]
        n = Vector((b.y - a.y, -(b.x - a.x), 0)).normalized() if c else Vector((0, -1, 0))
        t = sm((c - CI["F4"]) / (cs[-1] - CI["F4"]))
        out = lerp(.062, .030, t)
        up = .034 * t ** 2
        at = lambda o, z: Vector((max(0.0, p.x + n.x * o) if c else 0.0, p.y + n.y * o, z))
        z = .134 + up * .4
        inn = at(-.130, 0)
        secs.append([Vector((inn.x, inn.y, max(q.z, z + .012) + .012)), at(-.030, z + .014), at(out - .010, z + .012 + up), at(out, z + .007 + up), at(out - .006, z + up), Vector((inn.x, inn.y, z))])
    secs = [[Vector((-p.x, p.y, p.z)) for p in s] for s in secs[:0:-1]] + secs
    P = Part()
    solid(P, secs, ["LampDark", "Trim", "Trim", "Trim", "LampDark", "LampDark"], 30)
    P.build("body_panel_bumper_front_lip", h)


@part("skirts-circuit")
def skirts_circuit(h):
    """A flat board under each sill, wider toward the rear wheel; it stays under the side pipe."""
    ys = [-.905, -.86, -.75, -.40, 0, .35, .52, .62, .655]
    outs = [.006, .024, .034, .036, .036, .038, .046, .050, .046]
    secs = []
    for y, o in zip(ys, outs):
        x = max(car.side(y, z).x for z in (.20, .24) if car.side(y, z))
        secs.append([Vector((x - .110, y, .122)), Vector((x - .110, y, .134)), Vector((x + o - .004, y, .130)), Vector((x + o, y, .126)), Vector((x + o - .004, y, .121))])
    P = Part()
    solid(P, secs, "Trim", 30)
    P.build("body_skirt_L", h)
    fit.mirror(Part, P).build("body_skirt_R", h)


@part("spoiler-gt")
def spoiler_gt(h):
    """A deep black blade on two leaning plates bolted to the hatch, its ends dropped a little, a plate at each."""
    X = .735
    prof = [(1.950, 1.108), (1.962, 1.119), (2.030, 1.129), (2.110, 1.139), (2.175, 1.157), (2.196, 1.169), (2.198, 1.163), (2.175, 1.141), (2.110, 1.115), (2.030, 1.101), (1.965, 1.101)]
    dip = lambda x: -.030 * sm((abs(x) - .46) / .275)
    P = Part()
    solid(P, [[Vector((x, y, z + dip(x))) for y, z in prof] for x in np.linspace(-X, X, 17)], "Trim")
    g = Geo()
    for s in (1, -1):
        d = dip(X)
        g.prism([(1.925, 1.062 + d), (1.940, 1.140 + d), (2.196, 1.192 + d), (2.210, 1.184 + d), (2.210, 1.080 + d), (2.180, 1.046 + d), (1.965, 1.040 + d)], "Trim", (s * (X + .004) - .004, 0, 0), (0, 1, 0), (0, 0, 1), .008)
        x = s * .430
        z = lambda y: car.height(x, y)
        g.prism([(1.800, z(1.800) - .004), (1.905, 1.010), (1.985, 1.108), (2.090, 1.116), (2.050, 1.010), (2.010, z(2.010) - .004)], "Trim", (x - .005, 0, 0), (0, 1, 0), (0, 0, 1), .010)
        rows = [[Vector((x + dx, y, z(y) + .003)) for dx in (-.028, .028)] for y in (1.785, 1.86, 1.94, 2.025)]
        ct.cg.sheet(g, rows, "Trim", (0, 0, 1), thick=.006)
        for y in (1.815, 1.905, 1.995):
            for dx in (-.018, .018):
                g.cyl((x + dx, y, z(y)), (x + dx, y, z(y) + .010), .006, "BeamSteel", 6)
    P.geo(g)
    P.build("body_panel_boot_spoiler", h)


@part("exhaust-side")
def exhaust_side(h):
    """A fat pipe along each sill's foot, out of the wing and away from the car before the rear wheel, in place of the two at the tail."""
    g = Geo()
    Z, R = .184, .040
    out = Vector((.45, .89, 0)).normalized()
    for i, s in enumerate((1, -1)):
        way = Vector((s * out.x, out.y, out.z))
        tip = Vector((s * 1.012, .610, Z))
        g.tube([(s * .850, -.935, Z), (s * .915, -.880, Z), (s * .938, -.800, Z), (s * .950, -.40, Z), (s * .954, 0, Z), (s * .954, .380, Z), (s * .962, .470, Z), tuple(tip - way * .062)], R, "Exhaust", 12)
        for y in (-.70, -.12, .36):                              # its clamps
            x = float(np.interp(y, [-.8, -.4, 0, .4], [.938, .950, .954, .954]))
            g.lathe([(-.014, R), (-.014, R + .005), (.014, R + .005), (.014, R)], "BeamSteel", (s * x, y, Z), (0, 1, 0), 12)
        cp.exhaust_tip(g, tip, r=R + .006, length=.055, N=18, facing=way)
        cp.exhaust_mouth(i + 1, tip, R + .006, h, way)
    Part().geo(g).build("body_exhaust", h)


ct.export(car, OUT, ARGS[1:])
