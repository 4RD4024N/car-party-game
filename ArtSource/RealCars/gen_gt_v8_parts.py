"""
Tuning parts of gt-v8 (cartuning.py says how a part works):

  blender -b --python gen_gt_v8_parts.py -- ../../Assets/_Game/Art/RealCars/gt-v8/parts [<id> ...]

The set is "circuit", the car as it is raced: a deep splitter with upright ends and two flicks at each corner, blades along the sills, flared
arches, four pipes, a big finned diffuser that stands out behind, a tall wing on two swan-neck feet; besides it single parts for the road.
The stock bumpers already run from arch to arch and carry the car's face, so the circuit ones keep their skin and build on it.
"""
import math, os, sys
import numpy as np
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import cartuning as ct
from cartuning import Geo, Part, empty, lerp, part, pipes, sm, stations
ARGS = sys.argv[sys.argv.index("--") + 1:]
OUT = os.path.abspath(ARGS[0])
C, car = ct.borrow("gen_gt_v8", OUT)
from gen_gt_v8 import CI, NX, S, across, diffuser, fin, tail
K = ct.Kit(C, car)
SN, ST, SY = S.s_nose, S.s_tail, S.s_y
S_END = SY(-1.775)                                                # the front bumper ends here, before the wheel


# ---- shapes -----------------------------------------------------------------------------------------------------------------
def shelf(g, line, mat="Gloss", thick=.006):
    """A plate along the body: line [(root point, outer point)...]."""
    up = Vector((0, 0, thick))
    a, b = [p for p, _q in line], [q for _p, q in line]
    g.grid([a, b], mat, (0, 0, 1), smooth=False)
    g.grid([[p - up for p in a], [q - up for q in b]], mat, (0, 0, -1), smooth=False)
    out = sum((q - p for p, q in line), Vector())
    g.grid([b, [q - up for q in b]], mat, out, smooth=False)
    for i, j in ((0, 1), (-1, -2)):
        g.poly([a[i], b[i], b[i] - up, a[i] - up], mat, a[i] - a[j])


def splitter(P, reach, z0, z1, tip=lambda s: 0.0):
    """A black blade under the nose, over the stock one. reach(s): how far out, tip(s): how much its edge turns up; s: 0 the middle .. 1 the wheel."""
    ss = [t * S_END for t in np.linspace(0, 1, 17)]
    row = [(s, -1) for s in ss[:0:-1]] + [(s, 1) for s in ss]
    at = lambda s, sx, out, z: C.lip_at(s, out, z, sx)
    t = lambda s: s / S_END
    g = Geo()
    rows = [[at(s, sx, -.060, .2120) for s, sx in row], [at(s, sx, reach(t(s)) - .012, z1 + .55 * tip(t(s))) for s, sx in row], [at(s, sx, reach(t(s)) - .002, z1 + tip(t(s))) for s, sx in row],
            [at(s, sx, reach(t(s)), z1 - .006 + tip(t(s))) for s, sx in row], [at(s, sx, reach(t(s)) - .004, z0) for s, sx in row], [at(s, sx, -.11, z0) for s, sx in row]]
    g.grid(rows[:3], "Gloss", (0, 0, 1), smooth=False)
    g.grid(rows[2:5], "Gloss", lambda c: Vector((c.x * .6, -1, 0)), smooth=False)
    g.grid(rows[4:], "LampDark", (0, 0, -1), smooth=False)
    for e, d in ((0, -1), (-1, 1)):
        g.poly([r[e] for r in rows], "Gloss", (d * .3, 1, 0))
    P.geo(g)


# ---- front ------------------------------------------------------------------------------------------------------------------
@part("bumper_front-circuit")
def bumper_front_circuit(h):
    """The stock face over a deep splitter whose ends stand up, two flicks at each corner, a slim stay on each side of the mouth."""
    P = car.panel("body_panel_bumper_front")
    splitter(P, lambda t: lerp(.050, .058, sm(t)), .118, .136, tip=lambda t: .060 * sm((t - .80) / .20) ** 1.5)
    g = Geo()
    for sx in (1, -1):
        for z, w in ((.330, .040), (.425, .034)):
            line = []
            for t in np.linspace(0, 1, 7):
                c = lerp(CI["NX"] - 2.6, CI["A0"] - .30, t)
                zz = z + .040 * t ** 1.5
                line.append((K.side(c, zz, -.012, sx), K.side(c, zz + .008, lerp(.002, w, sm(t * 1.4)), sx)))
            shelf(g, line)
        a, b = C.lip_at(SN(.46), .034, .134, sx), C.lip_at(SN(.46), -.004, .236, sx)
        g.cyl(a, b, .005, "Titan", 8)
    P.geo(g)
    P.build("body_panel_bumper_front", h)
    empty("Without_lip", (0, 0, 0), h)


@part("lip-sport")
def lip_sport(h):
    """A longer blade under the stock one."""
    P = Part()
    splitter(P, lambda t: lerp(.036, .040, sm(t)), .160, .176, tip=lambda t: .022 * sm((t - .55) / .45))
    P.build("body_panel_bumper_front_lip", h)


@part("grille-vane")
def grille_vane(h):
    """The mouth with bright level vanes before the mesh, bowed like its upper edge."""
    P = car.panel("body_panel_grille")
    g = Geo()
    HALF = {.292: .612, .340: .560, .388: .460, .436: .355}      # the vanes' heights and half widths: inside the mesh's edge
    for z, w in HALF.items():
        rows = []
        for x in np.linspace(-w, w, 19):
            s = SN(abs(x))
            p = C.lip_at(s, 0, z, 1 if x >= 0 else -1)
            a = .5 * (np.interp(z, [.24, .30, .40, .52], S_ROW) + 0)
            x0, y0, nx, ny = S.outline(s)
            back = Vector((-nx * (1 if x >= 0 else -1), -ny, 0))
            bow = Vector((0, 0, .010 * (1 - (x / w) ** 2)))
            q = p + back * (2 * a + .020) + bow
            rows.append([q + back * .016 + Vector((0, 0, .003)), q + Vector((0, 0, .0045)), q - back * .003, q + Vector((0, 0, -.0045)), q + back * .016 + Vector((0, 0, -.003))])
        g.grid([[r[k] for r in rows] for k in range(3)], "Chrome", (0, -.4, 1))
        g.grid([[r[k] for r in rows] for k in range(2, 5)], "ChromeDark", (0, -.4, -1))
    P.geo(g)
    P.build("body_panel_grille", h)


S_ROW = [S.ROWA["li"][1], S.ROWA["lw"][1], S.ROWA["md"][1], S.ROWA["up"][1]]


@part("bonnet-vented")
def bonnet_vented(h):
    K.vented_bonnet(h, 6, 10, 4, 7, 5)


@part("mirrors-painted")
def mirrors_painted(h):
    """The mirrors' heads in the car's paint; arm and glass stay as they are."""
    black = Part.swatch("Gloss")
    for s in "LR":
        P = car.panel("body_panel_mirror_" + s)
        for i, uv in enumerate(P.keep_uv):
            c = sum((P.v[k] for k in P.f[i]), Vector()) / len(P.f[i])
            if P.mat[i] == "Trim_Atlas" and uv and all(abs(a - b) < 1e-4 for q in uv for a, b in zip(q, black)) and c.z > .962:
                P.mat[i], P.keep_uv[i] = "CarPaint", None
        P.build("body_panel_mirror_" + s, h)


# ---- sides ------------------------------------------------------------------------------------------------------------------
@part("skirts-sport")
def skirts_sport(h):
    K.skirts(h, [(.250, -.046), (.244, -.010), (.226, .002), (.204, .008), (.186, .008)], [(.178, .028), (.166, .028), (.164, -.090)], .006)


@part("skirts-circuit")
def skirts_circuit(h):
    """Wider toward the rear wheel, a black blade under it that ends in an upright winglet."""
    K.skirts(h, [(.250, -.046), (.244, -.004), (.224, .012), (.198, .020), (.172, .022)], [(.160, .056), (.148, .056), (.146, -.090)], .012)
    g = Geo()
    c1 = CI["B0"]
    for s in (1, -1):
        p = K.side(c1 - 1.6, .152, .060, s)
        y1 = K.side(c1, .152, 0, s).y
        fin(g, p.x, [(p.y - .06, .150), (y1 - .012, .150), (y1 - .012, .262), (y1 - .045, .262)], half=.004)
    Part().geo(g).build("body_skirt_blades", h)


@part("fenders-circuit")
def fenders_circuit(h):
    K.flares(h, [("front", S.AXF, 47, 188, lambda a: lerp(.040, .085, sm((a - 62) / 60))), ("rear", S.AXR, -10, 134, lambda a: lerp(.050, .095, sm((a - 5) / 50)))])


# ---- rear -------------------------------------------------------------------------------------------------------------------
QUAD = [(s * x, tail(x) - .004, .392, .036, .11) for x in (.655, .737) for s in (1, -1)]


@part("bumper_rear-circuit")
def bumper_rear_circuit(h):
    """The stock skin; under it a big finned diffuser that stands out behind, and a pair of pipes in each hollow."""
    P = car.panel("body_panel_bumper_rear")
    g = Geo()
    diffuser(g, .520, (.300, .030), (.142, -.004), (-.500, -.300, -.100, .100, .300, .500), .030, wide=.030, mat="Gloss", fin_half=.005)
    for s in (1, -1):
        line = [(Vector((s * x, tail(x) - .150, z)), Vector((s * x, tail(x) + o, z))) for x, z, o in ((.545, .186, .020), (.640, .190, .018), (.740, .198, .012), (.830, .210, .004), (.890, .224, -.010))]
        shelf(g, line)
    P.geo(g)
    P.build("body_panel_bumper_rear", h)
    pipes(h, QUAD)
    empty("Without_exhaust", (0, 0, 0), h)


@part("exhaust-quad")
def exhaust_quad(h):
    """Two round pipes a side."""
    pipes(h, QUAD)


@part("exhaust-cannon")
def exhaust_cannon(h):
    pipes(h, [(s * .690, tail(.690) + .010, .392, .058, .12) for s in (1, -1)])


def tail_blade(g, rise, half, depth, mat="Gloss"):
    """A lip on the tail's upturned edge, a hair above it out to its ends."""
    rows = []
    for x in stations(half, 23):
        up = max(0.0, 1 - (abs(x) / half) ** 5)
        yt = S.TAIL_Y(abs(x))
        line = [Vector((x, y, car.height(x, min(y, yt - .006)) + (-.004 if k == 0 else .0035) + rise * k ** 2 * up)) for k, y in ((k, yt - depth * (.45 + .55 * up) * (1 - k)) for k in (0, .12, .40, .70, 1))]
        line[-1].y += .010 * up
        rows.append(line + [line[-1] + Vector((0, .003, -.006)), Vector((x, yt + .002, S.TAIL_Z(abs(x)) - .004))])
    g.grid([r[:5] for r in rows], mat, (0, -.2, 1))
    g.grid([r[4:6] for r in rows], mat, (0, 1, .6), smooth=False)
    g.grid([r[5:] for r in rows], mat, (0, 1, 0))
    for r, d in ((rows[0], -1), (rows[-1], 1)):
        g.poly(r, mat, (d, 0, 0))


@part("spoiler-lip")
def spoiler_lip(h):
    """The upturned tail carried on in a black lip; the lamp under it stays free."""
    g = Geo()
    tail_blade(g, .034, .470, .110)
    g.shade(45)
    Part().geo(g).build("body_panel_boot_spoiler", h)


@part("spoiler-circuit")
def spoiler_circuit(h):
    """A tall black wing held from above by two swan-neck feet, with upright end plates; a small lip on the tail under it."""
    g = Geo()
    tail_blade(g, .012, .460, .070)
    foil = [(0, .000), (.010, .010), (.060, .018), (.135, .020), (.225, .042), (.230, .034), (.135, .002), (.045, -.012)]
    x1, y0, z0 = .800, 2.060, 1.215
    fwd = lambda x: -.030 * (abs(x) / x1) ** 2.4
    secs = [[Vector((x, y0 + a + fwd(x), z0 + b)) for a, b in foil] for x in np.linspace(-x1, x1, 15)]
    for a, b in zip(secs, secs[1:]):
        g.grid([a[:6], b[:6]], "Gloss", (0, -.1, 1))
        g.grid([a[5:] + a[:1], b[5:] + b[:1]], "Gloss", (0, .2, -1))
    for s in (1, -1):
        y = y0 + fwd(x1)
        fin(g, s * x1, [(y - .030, z0 - .090), (y + .200, z0 - .090), (y + .250, z0 + .070), (y + .020, z0 + .050)], half=.005)
        x = s * .360                                             # a foot: from the deck up before the wing, over and down on its top
        zl = lambda yy: car.height(x, yy) - .008
        foot = [(1.880, zl(1.880)), (2.010, zl(2.010)), (2.016, 1.150), (2.032, 1.224), (2.056, 1.241), (2.104, 1.242), (2.122, 1.230),
                (2.186, 1.234), (2.172, 1.254), (2.130, 1.265), (2.050, 1.263), (2.000, 1.238), (1.970, 1.150)]
        fin(g, x, foot, half=.007)
    g.shade(38)
    Part().geo(g).build("body_panel_boot_spoiler", h)


ct.export(car, OUT, ARGS[1:])
