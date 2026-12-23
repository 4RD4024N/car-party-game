"""
Tuning parts of rally-wedge (cartuning.py says how a part works):

  blender -b --python gen_rally_wedge_parts.py -- ../../Assets/_Game/Art/RealCars/rally-wedge/parts [<id> ...]

Three sets. Safari: big guarded lamps, a tube guard round the nose with a plate under it, red flaps, a spare wheel on a rack over the engine,
a tall scoop and an aerial. Circuit: a shelf of an apron out of the nose, wide arches, deep sills, a wing between two plates, no lamps on
the nose, a black bonnet, one big pipe. Road: the pop-up lamps up, no hoop, no wing, no flaps, a bright frame round the grille, four pipes.
"""
import bmesh, math, os, sys
import numpy as np
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import carfit as fit
import cartuning as ct
from cartuning import Geo, Part, empty, lerp, part, pipes, sm
ARGS = sys.argv[sys.argv.index("--") + 1:]
OUT = os.path.abspath(ARGS[0])
C, car = ct.borrow("gen_rally_wedge", OUT)
from gen_rally_wedge import AXF, AXR, BACK, CI, G, RA, R_SI, ZONES, on_hood, on_nose, on_side, skin
K = ct.Kit(C, car)
UP, DOWN = Vector((0, 0, 1)), Vector((0, 0, -1))


def sides(P, name, h):
    P.build(name % "L", h)
    fit.mirror(Part, P).build(name % "R", h)


def lamps(h, P, L_, lit):
    """The two head lamps with their glass and their light; the long lamp's clear half stays lit with them."""
    rig = ct._holder("LampRig", h.parent)
    fit.absorb(lit, C.CORNER_LIT)
    for sd, m in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
        m(P).build("body_panel_headlamp_" + sd, h)
        if L_.f:
            m(L_).build("body_panel_headlamp_%s_glass" % sd, h, lambda p: (p.x, p.z))
        m(lit).build("Headlight_" + sd, rig)


def both(g, make):
    for s in (1, -1):
        make(g, s)


# ---- safari -------------------------------------------------------------------------------------------------------------------
@part("headlamps-rally")
def headlamps_rally(h):
    """Four bigger lamps in black rings, a wire guard before each."""
    P, L_, lit = C.lid(), Part(), Part()
    r, xs, z = .1040, (.114, .330), .678
    C.pod(P, L_, lit, r, xs, z, ring="Trim")
    g = Geo()
    for x in xs:
        y = -1.722 + .10 * (x / .4) ** 2 - .030
        for d in (-.040, .040):
            w = math.sqrt(.099 ** 2 - d ** 2)
            for a, b in (((x + d, y, z - w), (x + d, y, z + w)), ((x - w, y, z + d), (x + w, y, z + d))):
                g.bar(a, b, .0060, .0060, "Trim", (0, -1, 0))
        for a in (45, 135, 225, 315):
            p = Vector((x + .088 * math.cos(math.radians(a)), y, z + .088 * math.sin(math.radians(a))))
            g.bar(p - Vector((0, .002, 0)), p + Vector((.010 * math.cos(math.radians(a)), .034, .010 * math.sin(math.radians(a)))), .007, .007, "Trim", (1, 0, 0))
        g.torus((x, y, z), (0, 1, 0), .098, .0038, "Trim", 20, 5)
    P.geo(g)
    lamps(h, P, L_, lit)


@part("lip-safari")
def lip_safari(h):
    """A tube guard round the nose: two bars across and one over the lamps' foot, posts between them, a ribbed plate under the chin."""
    g = Geo()
    R = .0165
    def loop(z, y, back, zb, x=.700):
        return [(-x - .100, back, zb), (-x - .035, y + .150, z), (-x + .030, y + .045, z), (-x + .120, y + .012, z), (0, y, z),
                (x - .120, y + .012, z), (x - .030, y + .045, z), (x + .035, y + .150, z), (x + .100, back, zb)]
    g.tube(loop(.262, -1.925, -1.46, .300), R, "Trim", 8)
    g.tube(loop(.475, -1.950, -1.47, .515), R, "Trim", 8)
    top = [(-.560, -1.934, .475), (-.560, -1.905, .640), (-.520, -1.895, .690), (-.440, -1.890, .708), (0, -1.900, .712), (.440, -1.890, .708), (.520, -1.895, .690), (.560, -1.905, .640), (.560, -1.934, .475)]
    g.tube(top, R, "Trim", 8)
    for s in (1, -1):
        g.tube([(s * .230, -1.920, .262), (s * .230, -1.944, .475), (s * .230, -1.898, .710)], .0130, "Trim", 6)
        g.tube([(s * .560, -1.905, .262), (s * .560, -1.934, .475)], .0130, "Trim", 6)
        g.tube([(s * .470, -1.918, .262), (s * .470, -1.700, .255)], .0130, "Trim", 6)
        for y, z in ((-1.46, .300), (-1.47, .515)):
            p, n = on_side(y, z)
            g.cyl((s * (p.x - .004), y, z), (s * .806, y, z), .024, "Trim", 10)
    prof = [(-1.768, .262), (-1.755, .236), (-1.700, .205), (-1.560, .182), (-1.360, .172)]
    rows = [[Vector((x, y + .05 * (abs(x) / .42) ** 3, z)) for x in np.linspace(-.42, .42, 7)] for y, z in prof]
    look = lambda c: Vector((0, -.6, -1))
    g.grid(rows, "BeamSteel", look)
    up = [[p + Vector((0, .006, .005)) for p in r] for r in rows]
    g.grid(up, "LampDark", lambda c: Vector((0, .6, 1)))
    for x in (-.28, -.14, 0, .14, .28):
        secs = [[Vector((x - .020, y - .0005, z - .0005)), Vector((x - .011, y - .004, z - .006)), Vector((x + .011, y - .004, z - .006)), Vector((x + .020, y - .0005, z - .0005))] for y, z in prof[1:]]
        g.grid(secs, "BeamSteel", look)
    g.shade(32)
    Part().geo(g).build("body_panel_bumper_front_lip", h)


@part("fenders-rally")
def fenders_rally(h):
    """Long red flaps behind all four wheels, each in a black bracket."""
    for nm, y, x0, x1, zt, zb, le in (("front", AXF + RA + .012, .560, .858, .200, .088, .030), ("rear", 1.612, .570, .930, .335, .085, .060)):
        g = Geo()
        g.prism([(y, zt), (y + .007, zt), (y + .007 + le, zb), (y + le, zb)], "Belt", (x0, 0, 0), (0, 1, 0), (0, 0, 1), x1 - x0)
        g.bar((x0 + .010, y - .003, zt - .016), (x1 - .010, y - .003, zt - .016), .026, .007, "Trim", (0, 1, 0))
        sides(Part().geo(g), "body_fender_%s_%%s" % nm, h)



@part("spoiler-safari")
def spoiler_safari(h):
    """The stock tail with a rack over the engine's lid and the spare wheel strapped on it."""
    P = car.panel("body_panel_boot_spoiler")
    g = Geo()
    zr = .955
    for s in (1, -1):
        g.tube([(s * .395, 1.330, on_hood(.395, 1.330)[0].z - .004), (s * .395, 1.350, zr), (s * .395, 1.800, zr), (s * .395, 1.845, .865)], .0135, "Trim", 7)
        g.tube([(s * .150, 1.350, zr), (s * .150, 1.800, zr)], .0100, "Trim", 6)
    for y in (1.350, 1.800):
        g.tube([(-.395, y, zr), (.395, y, zr)], .0135, "Trim", 7)
    c, A = Vector((0, 1.575, zr + .088)), UP
    R, w = .292, .078
    g.lathe([(-w * .82, .170), (-w, .200), (-w, .245), (-w * .80, R - .014), (-w * .45, R), (w * .45, R), (w * .80, R - .014), (w, .245), (w, .200), (w * .82, .170)], "Rubber", c, A, 28)
    g.lathe([(w * .82, .172), (w * .70, .164), (w * .10, .152), (w * .10, .060), (w * .30, .052), (w * .30, 0)], ["BeamSteel", "TrimGrey", "BeamSteel", "BeamSteel", "BeamSteel"], c, A, 24)
    g.lathe([(-w * .10, 0), (-w * .10, .165), (-w * .82, .172)], "TrimGrey", c, A, 20)
    for k in range(5):
        a = 2 * math.pi * k / 5
        g.disc(c + Vector((.105 * math.cos(a), .105 * math.sin(a), w * .10 + .002)), UP, .022, "LampDark", 10)
    for s in (1, -1):                                                # straps over the tyre
        x = s * .150
        half = math.sqrt(R * R - x * x) + .004
        ring = [(-half, zr), (-half, c.z + w * .55), (-half + .035, c.z + w + .004), (half - .035, c.z + w + .004), (half, c.z + w * .55), (half, zr)]
        for (a, za), (b, zb) in zip(ring, ring[1:]):
            n = Vector((0, -(zb - za), b - a)).normalized()
            g.bar((x, c.y + a, za), (x, c.y + b, zb), .030, .005, "Belt", n)
    P.geo(g)
    P.build("body_panel_boot_spoiler", h)


def scoop(g, hw, ys, tops, mouth=.90):
    """A hood on the roof, open to the front."""
    roof = lambda x, y: on_hood(x, y)[0].z
    sec = []
    for y, h_ in zip(ys, tops):
        r_ = [(hw + .012, -.002), (hw, h_ * .75), (hw - .014, h_), (0, h_ + .002)]
        sec.append([Vector((-x, y, roof(x, y) + z_)) for x, z_ in r_] + [Vector((x, y, roof(x, y) + z_)) for x, z_ in r_[-2::-1]])
    g.grid(sec, "CarPaint", UP)
    fr = sec[0]
    inn = [Vector((p.x * .93, p.y + .002, lerp(roof(p.x, p.y) + .004, p.z, mouth))) for p in fr]
    g.grid([fr, inn], "CarPaint", (0, -1, 0), smooth=False)
    g.poly([p + Vector((0, .004, 0)) for p in inn], "LampDark", (0, -1, 0))


@part("roof-rally")
def roof_rally(h):
    """The stock hoop, a taller and wider scoop, an aerial behind it."""
    g = Geo()
    scoop(g, .165, [-.080, -.020, .070, .190, .280], [.052, .060, .058, .036, .002])
    g.shade(42)
    z = on_hood(0, .400)[0].z
    g.lathe([(-.004, .024), (.010, .020), (.020, .010), (.036, .006), (.340, .0032), (.342, 0)], "Trim", (0, .400, z), Vector((0, .22, 1)).normalized(), 8)
    Part().geo(g).build("body_roof_scoop", h)


# ---- circuit ------------------------------------------------------------------------------------------------------------------
@part("headlamps-flush")
def headlamps_flush(h):
    """Nothing on the nose: the lids shut, the long lamps under the edge give the light."""
    lamps(h, C.lid(), Part(), Part())
    for sd in "LR":
        empty("body_panel_headlamp_%s_glass" % sd, (0, 0, 0), h)


@part("lip-circuit")
def lip_circuit(h):
    """A shelf in the car's paint that runs out of the chin, a black blade along its edge, two struts up to the nose."""
    row = G[R_SI]
    cs = [0, 4, CI["L0"], CI["K"], CI["P0"], CI["P1"] - 1, CI["P1"] + 1, CI["A0"]]
    root = [Vector((row[c].x - .002, row[c].y + .006, row[c].z + .010)) for c in cs]
    edge = [(0, -2.010), (.300, -2.004), (.560, -1.986), (.760, -1.950), (.822, -1.880), (.846, -1.720), (.852, -1.530), (.846, -1.352)]
    rows = []
    for f, z in ((0, None), (.35, .222), (.70, .182), (1, .166)):
        r = []
        for p, (x, y) in zip(root, edge):
            r.append(Vector((lerp(p.x, x, f), lerp(p.y, y, f), p.z if z is None else z)))
        rows.append(r)
    whole_ = lambda r: [Vector((-p.x, p.y, p.z)) for p in r[:0:-1]] + r
    g = Geo()
    g.grid([whole_(r) for r in rows], "CarPaint", lambda c: Vector((c.x * .2, -.4, 1)))
    def grown(d, z):
        out = []
        for i, (x, y) in enumerate(edge):
            a, b = edge[max(0, i - 1)], edge[min(len(edge) - 1, i + 1)]
            n = Vector((-(a[1] - b[1]), a[0] - b[0], 0)).normalized()
            n = -n if n.y > .2 or (abs(n.y) <= .2 and n.x < 0) else n
            if i == 0:
                n = Vector((0, -1, 0))
            out.append(Vector((x + n.x * d, y + n.y * d, z)))
        return whole_(out)
    blade = [grown(-.004, .1655), grown(.022, .160), grown(.024, .154), grown(.020, .147), grown(-.060, .147)]
    g.grid(blade[:2], "Trim", UP, smooth=False)
    g.grid(blade[1:4], "Trim", lambda c: Vector((c.x * .8, -1, 0)), smooth=False)
    g.grid(blade[3:], "LampDark", DOWN, smooth=False)
    g.grid([blade[4], [Vector((p.x * .84, max(p.y + .10, -1.80), .235)) for p in blade[4]]], "LampDark", DOWN, smooth=False)
    for s in (1, -1):                                                # its ends at the wheels
        q = [Vector((s * r[-1].x, r[-1].y, r[-1].z)) for r in rows]
        g.poly(q + [Vector((s * .846, -1.352, .147)), Vector((s * root[-1].x, root[-1].y, .160))], "CarPaint", BACK)
        g.prism([(-1.790, .300), (-1.775, .235), (-1.965, .168), (-1.985, .172)], "CarPaint", (s * .425 - .006, 0, 0), (0, 1, 0), (0, 0, 1), .012)
    g.shade(35)
    Part().geo(g).build("body_panel_bumper_front_lip", h)


@part("skirts-circuit")
def skirts_circuit(h):
    """The sill carried out in the car's paint to the arches' width, a black board under it."""
    y0, y1 = AXF + RA + .014, AXR - RA - .012
    ys = [y0, y0 + .030, y0 + .12, y0 + .35, .20, y1 - .25, y1 - .08, y1]
    k = [.45, .80, .95, 1, 1, 1.12, 1.25, 1.22]
    g = Geo()
    top = [[Vector((car.side(y, .318).x - .003, y, .318)), Vector((lerp(.815, .846, a), y, .290)), Vector((lerp(.815, .860, a), y, .235)), Vector((lerp(.800, .862, a), y, .150))] for y, a in zip(ys, k)]
    g.grid(top, "CarPaint", (1, 0, .3))
    low = [[Vector((.740, y, .1495)), Vector((lerp(.810, .884, a), y, .142)), Vector((lerp(.810, .886, a), y, .130)), Vector((.735, y, .128))] for y, a in zip(ys, k)]
    g.grid([r[:2] for r in low], "Trim", UP, smooth=False)
    g.grid([r[1:3] for r in low], "Trim", (1, 0, 0), smooth=False)
    g.grid([r[2:] for r in low], "LampDark", DOWN, smooth=False)
    for i, d in ((0, -1), (-1, 1)):
        g.poly(top[i] + [Vector((.735, ys[i], .150)), Vector((.735, ys[i], .318))], "CarPaint", (0, d, 0))
        g.poly(low[i], "Trim", (0, d, 0))
    g.shade(35)
    sides(Part().geo(g), "body_skirt_%s", h)


@part("fenders-circuit")
def fenders_circuit(h):
    """Wide arches: a flat band round each opening that stands off the wing and runs out on it."""
    K.flares(h, [("front", AXF, 33, 196, lambda a: lerp(.070, .100, sm((a - 90) / 60))), ("rear", AXR, -18, 126, lambda a: lerp(.050, .135, sm((a - 40) / 50)))],
             (.0360, .0400, .0360, .0250, .0015))


@part("bumper_rear-diffuser")
def bumper_rear_diffuser(h):
    """The stock tail over a tray that climbs behind the engine, with fins under it and a plate at each side."""
    g = Geo()
    X = .520
    prof = [(1.470, .143), (1.600, .178), (1.700, .212), (1.800, .236), (1.880, .246)]
    for d, look in ((0, -1), (.009, 1)):
        g.grid([[(-X, y, z + d), (X, y, z + d)] for y, z in prof], "Trim" if d else "LampDark", (0, 0, look), smooth=False)
    a, b = prof[-1]
    g.grid([[(-X, a, b + d), (X, a, b + d)] for d in (0, .009)], "Trim", BACK, smooth=False)
    for x in (-.330, -.165, 0, .165, .330):
        g.prism([(1.500, .150), (1.600, .180), (1.700, .214), (1.800, .238), (1.880, .249), (1.895, .240), (1.890, .190), (1.840, .140), (1.580, .115)], "Trim", (x - .004, 0, 0), (0, 1, 0), (0, 0, 1), .008)
    for s in (1, -1):
        g.prism([(1.480, .140), (1.550, .110), (1.830, .125), (1.895, .175), (1.900, .262), (1.860, .290), (1.700, .290), (1.600, .240)], "Trim", (s * X - .006, 0, 0), (0, 1, 0), (0, 0, 1), .012)
    Part().geo(g).build("body_panel_bumper_rear_diffuser", h)


@part("spoiler-circuit")
def spoiler_circuit(h):
    """A deep blade between two plates that stand on the deck's corners."""
    g = Geo()
    X = .640
    sec = [(1.640, .985), (1.652, .998), (1.700, 1.006), (1.800, 1.016), (1.920, 1.048), (2.010, 1.088), (2.013, 1.081), (1.925, 1.030), (1.800, .990), (1.700, .978)]
    xs = np.linspace(-X, X, 9)
    rows = [[Vector((x, y, z)) for y, z in sec + sec[:1]] for x in xs]
    cy, cz = np.mean([p[0] for p in sec]), np.mean([p[1] for p in sec])
    for a, b in zip(rows, rows[1:]):
        for j in range(len(sec)):
            m = (a[j] + b[j + 1]) / 2
            g.grid([[a[j], a[j + 1]], [b[j], b[j + 1]]], "CarPaint", (0, (m.y - cy) * .15, m.z - (.985 + (m.y - 1.64) * .24)))
    bmesh.ops.remove_doubles(g.bm, verts=g.bm.verts[:], dist=1e-5)
    g.shade(35)
    foot = lambda y: on_hood(X, y)[0].z - .006
    for s in (1, -1):
        g.prism([(1.600, foot(1.600)), (1.800, foot(1.800)), (1.872, .820), (2.045, .940), (2.052, 1.122), (2.036, 1.128), (1.680, 1.040), (1.622, 1.018)], "CarPaint", (s * X - .007, 0, 0), (0, 1, 0), (0, 0, 1), .014, bevel=.003)
        z = lambda y: on_hood(.220, y)[0].z - .006
        g.prism([(1.640, z(1.640)), (1.690, 1.000), (1.790, 1.004), (1.780, z(1.780))], "Trim", (s * .220 - .005, 0, 0), (0, 1, 0), (0, 0, 1), .010)
    Part().geo(g).build("body_panel_boot_spoiler", h)


@part("bonnet-carbon")
def bonnet_carbon(h):
    """The stock bonnet, left black."""
    P = car.panel("body_panel_bonnet")
    for i, m in enumerate(P.mat):
        if m == "CarPaint":
            P.mat[i], P.keep_uv[i] = "Trim_Atlas", [Part.swatch("Trim")] * len(P.f[i])
    P.build("body_panel_bonnet", h)


@part("exhaust-cannon")
def exhaust_cannon(h):
    """One big pipe out of the middle, from a box across the car that takes in both of the engine's pipes."""
    at = (0, 1.945, .314)
    g = Geo()
    ct.cp.exhaust_tip(g, at, r=.054, length=.270, N=14, facing=(0, 1, 0))
    ct.cp.exhaust_mouth(1, at, .054, h, (0, 1, 0))
    g.tube([(-.335, 1.688, .312), (.335, 1.688, .312)], .043, "BeamSteel", 12)
    Part().geo(g).build("body_exhaust", h)


# ---- road ---------------------------------------------------------------------------------------------------------------------
@part("headlamps-popup")
def headlamps_popup(h):
    """The pop-up lamps up: each lid turned about its rear edge, a black box under it with a round lamp in a bright ring."""
    P, L_, lit = C.lid(), Part(), Part()
    z = lambda x, y: on_hood(x, y)[0].z
    hy, hz = -1.511, z(.55, -1.511) - .004
    a = math.radians(31)
    turn = lambda p: Vector((p.x, hy + (p.y - hy) * math.cos(a) + (p.z - hz) * math.sin(a), hz - (p.y - hy) * math.sin(a) + (p.z - hz) * math.cos(a)))
    P.bend(turn)
    for i, n in enumerate(P.n):                                      # its shading turns with it
        if n is not None:
            P.n[i] = [Vector((q.x, q.y * math.cos(a) + q.z * math.sin(a), -q.y * math.sin(a) + q.z * math.cos(a))) for q in C_LID_N[i]]
    x0, x1 = .462, .643
    y_f = -1.722
    lift = lambda x, y, d: turn(Vector((x, y, z(x, y) - d)))
    g = Geo()
    tl, tr = lift(x0, y_f, .012), lift(x1, y_f, .012)
    yb = tl.y + .010
    foot = .040
    bl, br = Vector((x0, yb - .004, z(x0, yb) - foot)), Vector((x1, yb - .004, z(x1, yb) - foot))
    g.poly([bl, br, tr + Vector((0, .010, 0)), tl + Vector((0, .010, 0))], "TrimGrey", (0, -1, 0))
    for x, d in ((x0, -1), (x1, 1)):
        t = lift(x, y_f, .012) + Vector((0, .010, 0))
        g.poly([Vector((x, yb - .004, z(x, yb) - foot)), t, lift(x, -1.525, .012), Vector((x, -1.525, z(x, -1.525) - foot))], "CarPaint", (d, 0, 0))
    P.geo(g)
    xc = (x0 + x1) / 2
    zc = (tl.z + tr.z) / 2 - .060
    C.lamp_round(P, L_, lit, Vector((xc, yb - .016, zc)), .058)
    lamps(h, P, L_, lit)


C_LID_N = [n and [q.copy() for q in n] for n in C.lid().n]


@part("grille-chrome")
def grille_chrome(h):
    """The stock grille in a bright frame."""
    P = car.panel("body_panel_grille")
    st = C.seat(ZONES["grille"], C.whole)
    Q = Part()
    LG = C.LG
    st.ring(Q, [(st.inset(LG, .0010), -.0020), (st.inset(LG, .0014), .0035), (st.inset(LG, .0080), .0035), (st.inset(LG, .0095), -.0060)], "Chrome", smooth=False)
    fit.absorb(P, Q)
    P.build("body_panel_grille", h)


@part("bonnet-street")
def bonnet_street(h):
    """No pins; the louvres gathered in one black field before the screen."""
    P = skin.panel(ZONES["bonnet"], C.paint, wall_mat="LampDark")
    at = lambda x, y, d=.0022: (lambda q: q[0] + q[1] * d)(on_hood(x, y))
    n = 6
    xs = np.linspace(-.330, .330, 7)
    ys = np.linspace(-1.355, -1.060, 4)
    for x0, x1 in zip(xs, xs[1:]):
        for y0, y1 in zip(ys, ys[1:]):
            C.look_face(P, [at(x0, y0), at(x1, y0), at(x1, y1), at(x0, y1)], "LampDark", UP)
    for i in range(3):
        x = -.216 + .216 * i
        C.louvres(P, lambda f, u: on_hood(u, lerp(-1.068, -1.350, f)), 8, x - .100, x + .100, .0130, mat="Trim")
    P.build("body_panel_bonnet", h)


@part("roof-none")
def roof_none(h):
    empty("body_roof_hoop", (0, 0, 0), h)
    empty("body_roof_scoop", (0, 0, 0), h)


@part("spoiler-none")
def spoiler_none(h):
    empty("body_panel_boot_spoiler", (0, 0, 0), h)


@part("fenders-none")
def fenders_none(h):
    for nm in ("front", "rear"):
        for sd in "LR":
            empty("body_fender_%s_%s" % (nm, sd), (0, 0, 0), h)


@part("exhaust-quad")
def exhaust_quad(h):
    """Two bright pairs, close to the body."""
    pipes(h, [(x, 1.900, .306, .0260, .220) for x in (.290, .228, -.228, -.290)])


ct.export(car, OUT, ARGS[1:])
