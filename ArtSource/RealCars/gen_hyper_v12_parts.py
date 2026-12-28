"""
Tuning parts of hyper-v12 (cartuning.py says how a part works):

  blender -b --python gen_hyper_v12_parts.py -- ../../Assets/_Game/Art/RealCars/hyper-v12/parts [<id> ...]

Two sets. Sport: a deeper black blade under the nose, sill blades, a painted ducktail, black mirrors. Circuit, after the track-only cars:
a splitter with canards, a board along the sills, a tall wing, a long finned diffuser, a scoop on the roof, one big pipe a side.
The engine-* parts are gen_induction_parts.py's.
"""
import math, os, sys
import numpy as np
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import carfit as fit
import cartuning as ct
from cartuning import Geo, Part, lerp, part, pipes, sm
ARGS = sys.argv[sys.argv.index("--") + 1:]
OUT = os.path.abspath(ARGS[0])
C, car = ct.borrow("gen_hyper_v12", OUT)
from gen_hyper_v12 import AXF, AXR, BACK, RF, RR, S, TR, look_face, on_side, on_top, yt
UP, DOWN, OUTW = Vector((0, 0, 1)), Vector((0, 0, -1)), Vector((1, 0, 0))
Y0, Y1 = AXF + RF + .030, AXR - RR - .030                          # the sill between the wheels


def sides(P, name, h):
    P.build(name % "L", h)
    fit.mirror(Part, P).build(name % "R", h)


def both(P):
    Q = Part()
    fit.absorb(Q, P)
    fit.absorb(Q, fit.mirror(Part, P))
    return Q


def board(g, inn, out, z0, z1, mat="Trim"):
    """A flat board between two lines (x, y), z0 its underside, z1 its top; both ends closed."""
    at = lambda q, z: [Vector((x, y, z)) for x, y in q]
    g.grid([at(inn, z1), at(out, z1)], mat, UP, smooth=False)
    g.grid([at(out, z1), at(out, z0)], mat, lambda c: Vector((c.x if c.y > -2.1 else c.x * .4, -1 if c.y < -1.8 else 0, 0)), smooth=False)
    g.grid([at(inn, z0), at(out, z0)], "Underbody", DOWN, smooth=False)
    for k, w in ((0, -1), (-1, 1)):
        g.poly([at(inn, z1)[k], at(out, z1)[k], at(out, z0)[k], at(inn, z0)[k]], mat, (0, w, 0) if inn[0][0] > .01 or k else (-1, 0, 0))


def blade(half, y0, chord, sweep, z, mat, th=1.0, rise=.13, curve=0.0, n=13):
    """A wing's blade from end to end. -> (Geo, height(x, y), leading edge(x), chord(x))"""
    foil = [(0.00, .004), (.07, .017), (.32, .026), (.72, .021), (1.00, .011), (1.00, .003), (.60, -.004), (.18, -.004), (.02, -.003)]
    lead = lambda x: y0 + sweep * abs(x) / half
    deep = lambda x: lerp(chord[0], chord[1], abs(x) / half)
    high = lambda x, y: z + rise * (y - lead(x)) + curve * max(0, (y - lead(x)) / deep(x)) ** 2
    g = Geo()
    rings = [[(x, lead(x) + s * deep(x), high(x, lead(x) + s * deep(x)) + v * th) for s, v in foil] for x in np.linspace(-half, half, n)]
    fs = g.grid(rings, mat, closed=True)
    fs += g.poly(rings[0], mat) + g.poly(rings[-1], mat)
    g.solid(fs)
    g.shade(35)
    return g, high, lead, deep


def dark(name, h, sides_=("",)):
    """The stock panel in black instead of the car's paint."""
    for s in sides_:
        P = car.panel(name + s)
        for i, m in enumerate(P.mat):
            if m == "CarPaint":
                P.mat[i], P.keep_uv[i] = "Trim_Atlas", [Part.swatch("Trim")] * len(P.f[i])
        P.build(name + s, h)


def off(q, d):
    """A line (x, y) moved d outward, seen from the car's middle."""
    out = []
    for i, (x, y) in enumerate(q):
        a, b = q[max(0, i - 1)], q[min(len(q) - 1, i + 1)]
        n = Vector((-(b[1] - a[1]), b[0] - a[0])).normalized()
        n = n if n.dot(Vector((x, y + .6))) > 0 else -n
        out.append((x + n.x * d if i else 0, y + n.y * d))
    return out


# ---- sport --------------------------------------------------------------------------------------------------------------------
@part("lip-sport")
def lip_sport(h):
    """A second black blade under the tray, a painted edge on it, turned up at its ends."""
    g = Geo()
    board(g, off(TR, -.120), off(TR, .030), .108, .120, "Gloss")
    e0, e1 = off(TR, .031), off(TR, .018)
    g.grid([[Vector((x, y, .1185)) for x, y in e0], [Vector((x, y, .1235)) for x, y in e1]], "CarPaint", lambda c: Vector((c.x, -1, 1)), smooth=False)
    x, y = off(TR, .024)[-1]
    g.prism([(y - .300, .118), (y, .118), (y, .215), (y - .060, .215)], "Gloss", (x - .010, 0, 0), (0, 1, 0), (0, 0, 1), .009)
    both(Part().geo(g)).build("body_panel_bumper_front_lip", h)


@part("skirts-sport")
def skirts_sport(h):
    """A black blade along the sill that widens and kicks up before the rear wheel."""
    g = Geo()
    ys = np.linspace(Y0, Y1, 11)
    w = [.018 + .040 * sm((y + .2) / .9) for y in ys]
    inn, out = [(.880, y) for y in ys], [(.948 + k, y) for y, k in zip(ys, w)]
    board(g, inn, out, .096, .108, "Gloss")
    x = out[-1][0]
    g.prism([(Y1 - .260, .106), (Y1, .106), (Y1, .235), (Y1 - .055, .235)], "Gloss", (x - .010, 0, 0), (0, 1, 0), (0, 0, 1), .009)
    sides(Part().geo(g), "body_skirt_%s", h)


@part("spoiler-ducktail")
def spoiler_ducktail(h):
    """The deck's edge carried up into a painted tail between the lamps."""
    g = Geo()
    xs = np.linspace(-.600, .600, 17)
    rows = []
    for x in xs:
        k = sm((.600 - abs(x)) / .16)
        y1 = S.EDGE(abs(x))[0] - .004
        y0 = y1 - .200
        z = lambda y: on_top(x, y)[0].z
        rows.append([Vector((x, y0, z(y0) - .003)), Vector((x, y0 + .080, z(y0 + .080) + .010 * k)), Vector((x, y1 - .040, z(y1 - .040) + .036 * k)), Vector((x, y1 + .022 * k, z(y1 - .012) + .066 * k)),
                     Vector((x, y1 + .026 * k, z(y1 - .012) + .058 * k)), Vector((x, y1 + .004, z(y1 - .012) - .006))])
    g.grid([r[:4] for r in rows], "CarPaint", UP)
    g.grid([r[3:] for r in rows], "Gloss", BACK, smooth=False)
    g.shade(40)
    Part().geo(g).build("body_panel_boot_spoiler", h)


@part("mirrors-dark")
def mirrors_dark(h):
    dark("body_panel_mirror_", h, ("L", "R"))


@part("bonnet-carbon")
def bonnet_carbon(h):
    dark("body_panel_bonnet", h)


# ---- circuit ------------------------------------------------------------------------------------------------------------------
@part("lip-circuit")
def lip_circuit(h):
    """A splitter well ahead of the nose, two canards at each corner."""
    g = Geo()
    board(g, off(TR, -.120), off(TR, .062), .104, .117)
    x, y = off(TR, .058)[-1]
    g.prism([(y - .260, .116), (y, .116), (y, .250), (y - .090, .250)], "Trim", (x - .012, 0, 0), (0, 1, 0), (0, 0, 1), .010)
    for z0, z1, y0, y1, w in ((.385, .455, -2.030, -1.740, .060), (.285, .340, -2.045, -1.760, .054)):
        rows = []
        for i in range(7):
            f = i / 6
            y, z = lerp(y0, y1, f), lerp(z0, z1, f ** 1.3)
            p, n = on_side(y, z)
            n = Vector((n.x, n.y, 0)).normalized()
            k = w * math.sin(math.pi * (.10 + .72 * f)) ** .8
            rows.append((p - n * .005, p + n * k + UP * .006))
        g.grid(rows, "Trim", UP)
        g.grid([(a - UP * .006, b - UP * .005) for a, b in rows], "Trim", DOWN)
        g.grid([(b, b - UP * .005) for a, b in rows], "Trim", OUTW, smooth=False)
        for (a, b), way in ((rows[0], -BACK), (rows[-1], BACK)):
            g.poly([a, b, b - UP * .005, a - UP * .006], "Trim", way)
    g.shade(30)
    both(Part().geo(g)).build("body_panel_bumper_front_lip", h)


@part("skirts-circuit")
def skirts_circuit(h):
    """A broad board out from the sill, four fins on it, an upright plate at its end."""
    g = Geo()
    ys = np.linspace(Y0, Y1, 11)
    inn, out = [(.880, y) for y in ys], [(lerp(.975, 1.030, sm((y - Y0) / .7)), y) for y in ys]
    board(g, inn, out, .094, .107)
    x = out[-1][0]
    g.prism([(Y1 - .330, .105), (Y1, .105), (Y1, .290), (Y1 - .110, .290)], "Trim", (x - .012, 0, 0), (0, 1, 0), (0, 0, 1), .010)
    for k in range(4):
        y = lerp(-.62, .30, k / 3)
        xo = float(np.interp(y, ys, [p[0] for p in out]))
        g.prism([(.925, .106), (xo - .004, .106), (xo - .010, .128), (.935, .165)], "Trim", (0, y - .004, 0), (1, 0, 0), (0, 0, 1), .008)
    sides(Part().geo(g), "body_skirt_%s", h)


@part("spoiler-gt")
def spoiler_gt(h):
    """A tall black wing on two swan necks from the deck, a plate at each end."""
    g, high, lead, deep = blade(.880, 1.800, (.300, .270), .050, 1.120, "Trim", 1.1, .12, .040)
    a, b = lead(.88) - .020, lead(.88) + deep(.88) + .020
    for s in (1, -1):
        g.prism([(a, 1.060), (b, 1.080), (b, 1.215), (b - .03, 1.226), (a + .08, 1.180), (a, 1.150)], "Trim", (s * .880 - .006, 0, 0), (0, 1, 0), (0, 0, 1), .012, bevel=.003)
        X, w, zf = s * .420, .009, lambda y: on_top(.420, y)[0].z - .005
        y0, y1, c, d = 1.700, 1.880, 1.850, 1.985
        g.hexa([(X - w, y0, zf(y0)), (X + w, y0, zf(y0)), (X + w, y1, zf(y1)), (X - w, y1, zf(y1)),
                (X - w, c, high(X, c) + .004), (X + w, c, high(X, c) + .004), (X + w, d, high(X, d) + .004), (X - w, d, high(X, d) + .004)], "Trim")
    Part().geo(g).build("body_panel_boot_spoiler", h)


@part("bumper_rear-diffuser")
def bumper_rear_diffuser(h):
    """The stock tail; its two ducts carried out behind the car over a board, each with three fins."""
    g = Geo()
    prof = [(1.800, .118), (1.950, .122), (2.080, .140), (2.175, .172)]
    X = .600
    for d, look, m in ((0, -1, "Underbody"), (.010, 1, "Trim")):
        g.grid([[(-X, y, z + d), (X, y, z + d)] for y, z in prof], m, (0, 0, look), smooth=False)
    a, b = prof[-1]
    g.grid([[(-X, a, b + d), (X, a, b + d)] for d in (0, .010)], "Trim", BACK, smooth=False)
    g.grid([[(-X, prof[0][0], prof[0][1] + d), (X, prof[0][0], prof[0][1] + d)] for d in (0, .010)], "Trim", -BACK, smooth=False)
    fin = [(1.840, .124), (1.960, .126), (2.080, .146), (2.170, .178), (2.180, .260), (2.140, .330), (2.050, .330), (1.900, .240)]
    for s in (1, -1):
        for x in (.190, .395, .465):
            g.prism(fin, "Trim", (s * x - .004, 0, 0), (0, 1, 0), (0, 0, 1), .008)
        g.prism([(1.800, .100), (2.090, .110), (2.195, .150), (2.200, .250), (2.120, .250), (1.960, .150), (1.800, .136)], "Trim", (s * X - .006, 0, 0), (0, 1, 0), (0, 0, 1), .012)
    Part().geo(g).build("body_panel_bumper_rear_diffuser", h)


@part("roof-scoop")
def roof_scoop(h):
    """A low scoop on the roof's back edge that feeds the engine, a fin behind it."""
    g = Geo()
    z = lambda x, y: on_top(abs(x) + 1e-4, y)[0].z
    rows, n = [], 11
    for y, w, hi in ((.060, .150, .060), (.120, .156, .068), (.260, .140, .060), (.400, .105, .036), (.520, .060, .008)):
        row = []
        for i in range(n):
            t = math.pi * i / (n - 1)
            x = w * math.copysign(abs(math.cos(t)) ** .55, math.cos(t))
            row.append(Vector((x, y, z(x, y) - .004 + (hi + .004) * math.sin(t) ** .55)))
        rows.append(row)
    g.grid(rows, "Trim", lambda c: Vector((c.x * 2, 0, .3)))
    m = rows[0]
    in_ = [Vector((p.x * .92, p.y, lerp(z(0, p.y) + .010, p.z, .88))) for p in m]
    g.grid([m, in_], "Trim", -BACK, smooth=False)
    g.poly([p + BACK * .010 for p in in_], "LampDark", -BACK)
    g.grid([in_, [p + BACK * .010 for p in in_]], "LampDark", lambda c: Vector((-c.x, 0, -.2)), smooth=False)
    g.poly([m[0], m[-1], in_[-1], in_[0]], "Trim", -BACK)
    g.shade(40)
    Part().geo(g).build("body_roof_scoop", h)


@part("exhaust-twin")
def exhaust_twin(h):
    """One large bright pipe a side, where the pair was."""
    pipes(h, [(x, 2.058, .328, .062, .100) for x in (.690, -.690)])


@part("exhaust-cannon")
def exhaust_cannon(h):
    """A big pipe in the middle of each duct."""
    pipes(h, [(x, 2.120, .320, .056, .160) for x in (.300, -.300)])


ct.export(car, OUT, ARGS[1:])
