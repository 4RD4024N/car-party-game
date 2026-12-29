"""
Tuning parts of hatch-80s (cartuning.py says how a part works):

  blender -b --python gen_hatch_80s_parts.py -- ../../Assets/_Game/Art/RealCars/hatch-80s/parts [<id> ...]

What these cars were given in their own time: bumpers and mirrors in the car's paint, the grille without its red line or with frowning lids
over the lamps, one lamp a side as on the plain models, a deep chin, box arches, a longer roof lip, a luggage basket on the roof.
The shell has no outline of its own, so what follows the car's edge goes by the ring's columns (off()).
"""
import math, os, sys
import numpy as np
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import carfit as fit
import cartuning as ct
from cartuning import BACK, Geo, Part, empty, lerp, part, pipes, sm
ARGS = sys.argv[sys.argv.index("--") + 1:]
OUT = os.path.abspath(ARGS[0])
C, car = ct.borrow("gen_hatch_80s", OUT)
from gen_hatch_80s import AXF, AXR, CI, G, NX, RA, T, ZC, skin
K = ct.Kit(C, car)
height = car.height
UP, DOWN, AHEAD = Vector((0, 0, 1)), Vector((0, 0, -1)), Vector((0, -1, 0))


def off(c, z, out=0.0, sx=1):
    """The skin at column c of the nose and height z, 'out' metres off it."""
    r = next(r for r in range(len(G) - 1) if G[r + 1][c].z >= z)
    a, b = G[r][c], G[r + 1][c]
    p = a.lerp(b, max(0, (z - a.z) / (b.z - a.z)))
    t = G[r][min(c + 1, CI["A0"])] - G[r][max(c - 1, 0)]
    n = Vector((t.y, -t.x, 0)).normalized() if c else AHEAD
    return Vector((sx * (p.x + n.x * out), p.y + n.y * out, z))


def nose_row(z, out, last):
    """Points along the nose from the car's right to its left, 'out' (a function of the column) metres off the skin."""
    return [off(c, z, out(c), -1) for c in range(last, 0, -1)] + [off(c, z, out(c)) for c in range(last + 1)]


def sides(P, name, h):
    P.build(name % "L", h)
    fit.mirror(Part, P).build(name % "R", h)


# ---- nose -------------------------------------------------------------------------------------------------------------------
@part("bumper_front-painted")
def bumper_front_painted(h):
    C.front_bumper("CarPaint").build("body_panel_bumper_front", h)


@part("lip-street")
def lip_street(h):
    """A deep black chin over the stock one, leaning forward, to the wheel arches."""
    last = CI["A0"]
    fade = lambda c: 1 - .7 * sm((c - CI["K"]) / (last - CI["K"]))
    A0, A = nose_row(.268, lambda c: -.002, last), nose_row(.262, lambda c: .010, last)
    M = nose_row(.196, lambda c: .014 + .012 * fade(c), last)
    B0 = [p + Vector((0, 0, -.062)) for p in nose_row(.196, lambda c: .014 + .026 * fade(c), last)]
    B1 = [p + Vector((0, 0, -.064)) for p in nose_row(.196, lambda c: .002 + .014 * fade(c), last)]
    IN = nose_row(.182, lambda c: -.040, last)
    g = Geo()
    look = lambda c: Vector((c.x * .8, -1, .2))
    g.grid([A0, A], "Trim", UP, smooth=False)
    g.grid([A, M, B0], "Trim", look)
    g.grid([B0, B1], "Trim", DOWN, smooth=False)
    g.grid([B1, IN], "LampDark", (0, 1, -.4), smooth=False)
    for e, d in ((0, -1), (-1, 1)):
        g.poly([r[e] for r in (A0, A, M, B0, B1, IN)], "Trim", (0, 1, 0))
    g.shade(40)
    Part().geo(g).build("body_panel_bumper_front_lip", h)


@part("lip-circuit")
def lip_circuit(h):
    """A flat board under the chin on two stays."""
    last = CI["A0"] - 1
    out = lambda c: .075 - .055 * sm((c - CI["F2"]) / (last - CI["F2"]))
    lay = lambda o, z: [Vector((p.x, p.y, z)) for p in nose_row(.182, o, last)]
    rows = [lay(lambda c: -.060, .172), lay(lambda c: out(c) - .004, .170), lay(out, .165), lay(out, .160), lay(lambda c: out(c) - .004, .156), lay(lambda c: -.060, .156)]
    g = Geo()
    g.grid(rows[:2], "Trim", UP, smooth=False)
    g.grid(rows[1:5], "Trim", lambda c: Vector((c.x * .7, -1, 0)), smooth=False)
    g.grid(rows[4:], "LampDark", DOWN, smooth=False)
    for e in (0, -1):
        g.poly([r[e] for r in rows], "Trim", (0, 1, 0))
    c = CI["F1"]
    for s in (1, -1):
        g.cyl(off(c, .300, -.004, s), Vector((s * G[0][c].x, G[0][c].y - .062, .168)), .0050, "Chrome", 8)
    g.shade(40)
    Part().geo(g).build("body_panel_bumper_front_lip", h)


@part("grille-dark")
def grille_dark(h):
    """No red line."""
    C.grille(red=None).build("body_panel_grille", h)


@part("grille-badlook")
def grille_badlook(h):
    """Painted lids across the lamps' upper halves, lower toward the middle: the car frowns."""
    P = C.grille(red=None)
    top = C.MZ1 - .004
    xs = [.215, .250, .300, .360, .420, .480, .540, .600, C.MX - .006]
    low = lambda x: lerp(.6560, .6990, sm((x - .22) / .42) * .4 + .6 * min(1, max(0, (x - .22) / .42)))
    y = lambda x, z: C.hit((x, -4, z), (0, 1, 0))[0].y
    g = Geo()
    for s in (1, -1):
        front, back = [], []
        for i, x in enumerate(xs):
            z0 = low(x) if i else top - .012
            zs = [z0, lerp(z0, top, .3), lerp(z0, top, .7), top]
            front.append([Vector((s * x, y(x, z) - .022, z)) for z in zs])
            back.append([Vector((s * x, y(x, z) - .001, z)) for z in zs])
        g.grid(front, "CarPaint", AHEAD)
        g.grid([[a[0], b[0]] for a, b in zip(front, back)], "CarPaint", DOWN, smooth=False)
        g.grid([[a[-1], b[-1]] for a, b in zip(front, back)], "CarPaint", UP, smooth=False)
        g.grid(back, "LampDark", BACK)
        for i, d in ((0, -s), (-1, s)):
            g.grid([front[i], back[i]], "CarPaint", (d, 0, 0), smooth=False)
    P.geo(g)
    P.build("body_panel_grille", h)


@part("headlamps-single")
def headlamps_single(h):
    """One round lamp a side, as on the plain models; the blades run on where the inner one stood."""
    C.grille(lamps=C.LAMPS[:1]).build("body_panel_grille", h)
    empty("Without_grille", (0, 0, 0), h)
    C.RIGP["Headlight"] = Part()
    P, L_ = Part(), Part()
    C.sealed_beam(P, L_, *C.LAMPS[0])
    lit = C.RIGP["Headlight"]
    rig = ct._holder("LampRig", h.parent)
    for sd, m in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
        m(P).build("body_panel_headlamp_" + sd, h)
        m(L_).build("body_panel_headlamp_%s_glass" % sd, h, lambda p: (p.x, p.z))
        m(lit).build("Headlight_" + sd, rig)


@part("bonnet-vented")
def bonnet_vented(h):
    """A louvred opening each side, over the engine."""
    r0, r1, i0, i1, n = 9, 14, 2, 5, 5
    cells = skin.zones["bonnet"]
    vent = {fi for fi in cells if skin.F[fi][1] == "top" and r0 <= skin.F[fi][2] < r1 and i0 <= skin.F[fi][3] < i1}
    P = Part()
    with skin.holes(vent):
        skin.skin_part(P, [fi for fi in cells if fi not in vent], C.paint, back="PanelCavity", wall_mat="LampDark")
    g = Geo()
    for sx in (1, -1):
        skin.recess(P, [fi for fi in vent if skin.F[fi][4] == sx], .030, "LampDark", "LampDark", DOWN)
        for k in range(n):
            path = []
            for i in range(i0, i1 + 1):
                y = lerp(T[r0][i].y, T[r1][i].y, (k + .5) / n)
                a = next(r for r in range(r0, r1) if y <= T[r + 1][i].y)
                path.append(T[a][i].lerp(T[a + 1][i], (y - T[a][i].y) / (T[a + 1][i].y - T[a][i].y)))
            g.sweep([Vector((sx * p.x, p.y, p.z)) for p in path][::sx], [(.022, -.0130), (.022, -.0165), (-.022, .0020), (-.022, .0060)], "Trim", up=(0, 0, 1))
    g.shade(40)
    P.geo(g)
    P.build("body_panel_bonnet", h)


@part("bonnet-carbon")
def bonnet_carbon(h):
    """The stock bonnet left black."""
    P = car.panel("body_panel_bonnet")
    for i, m in enumerate(P.mat):
        if m == "CarPaint":
            P.mat[i], P.keep_uv[i] = "Trim_Atlas", [Part.swatch("Trim")] * len(P.f[i])
    P.build("body_panel_bonnet", h)


# ---- sides ------------------------------------------------------------------------------------------------------------------
@part("skirts-street")
def skirts_street(h):
    """The sill carried out and down in the car's paint, a black edge under it."""
    y0, y1 = AXF + RA + .066, AXR - RA - .066                    # between the arches' trims
    ys = [y0, y0 + .02, y0 + .08, y0 + .25, 0, .4, y1 - .22, y1 - .08, y1 - .02, y1]
    k = [.25, .70, .95, 1, 1, 1, 1, 1.05, .85, .35]
    x = lambda y, z: car.side(y, max(z, .215)).x
    top = [[Vector((x(y, .333) - .003, y, .333)), Vector((x(y, .328) + .005 * a, y, .328)), Vector((x(y, .262) + .012 * a, y, .262)), Vector((x(y, .22) + .030 * a, y, .218)), Vector((x(y, .22) + .040 * a, y, .172))] for y, a in zip(ys, k)]
    low = [[t[-1] + Vector((.001, 0, 0)), t[-1] + Vector((.006 * a, 0, -.004)), t[-1] + Vector((.006 * a, 0, -.018)), Vector((.782, y, .154))] for t, y, a in zip(top, ys, k)]
    g = Geo()
    g.grid(top, "CarPaint", (1, 0, .3))
    g.grid([r[:3] for r in low], "Trim", (1, 0, .1), smooth=False)
    g.grid([r[2:] for r in low], "LampDark", DOWN, smooth=False)
    for i, d in ((0, -1), (-1, 1)):
        g.poly(top[i] + [Vector((.782, ys[i], .172)), Vector((.782, ys[i], .333))], "CarPaint", (0, d, 0))
        g.poly(low[i] + [Vector((.782, ys[i], .172))], "Trim", (0, d, 0))
    g.shade(35)
    sides(Part().geo(g), "body_skirt_%s", h)


@part("fenders-wide")
def fenders_wide(h):
    """Box arches in the car's paint over the black trims."""
    band = [(.0015, -.026), (.0015, .0300), (.0060, .0345), (.0480, .0330), (.0580, .0290), (.0800, .0100), (.0880, -.0030)]
    for name, ax, z_end, way in (("front", AXF, .5290, -1), ("rear", AXR, .5880, 1)):
        P = Part()
        C.arch_band(P, ax, z_end, way, 1, band, "CarPaint", .0058)
        r = lambda d: RA + d
        g = Geo()
        for z in (.212, z_end):                                  # its two ends
            ps = []
            for d, o in band:
                e = .0058 if d < .002 else 0
                y = ax - way * r(d) if z < ZC else ax + way * math.sqrt(r(d) ** 2 - (z_end - ZC) ** 2)
                p, n = C.on_side(y, z)
                a = math.pi - math.asin((z_end - ZC) / r(d))
                by = Vector((0, way * e, 0)) if z < ZC else Vector((0, way * e * math.cos(a), -e * math.sin(a)))
                ps.append(p + n * o + by)
            g.poly(ps, "CarPaint", DOWN)
        P.geo(g)
        sides(P, "body_fender_" + name + "_%s", h)


@part("mirrors-painted")
def mirrors_painted(h):
    for s in "LR":
        P = car.panel("body_panel_mirror_" + s)
        x0 = .800                                                # the arm stays black
        for i, m in enumerate(P.mat):
            c = sum((P.v[k] for k in P.f[i]), Vector()) / len(P.f[i])
            uv = P.keep_uv[i]
            if m == "Trim_Atlas" and uv and abs(c.x) > x0 and any(all(abs(a - b) < 1e-4 for q in uv for a, b in zip(q, Part.swatch(t))) for t in ("Trim", "TrimGrey")):
                P.mat[i], P.keep_uv[i] = "CarPaint", None
        P.build("body_panel_mirror_" + s, h)


# ---- roof and tail ----------------------------------------------------------------------------------------------------------
@part("roof-rack")
def roof_rack(h):
    """A luggage basket: two bars on the gutters, a floor of slats, a rail round it."""
    g = Geo()
    ya, yb, x1 = .060, .800, .520
    z0 = max(height(0, y) for y in (ya, .4, yb)) + .045
    for y in (ya + .10, yb - .10):
        e = max(p.x for p in (T[j][NX] for j in range(CI["WT"] - NX, CI["B1"] - NX + 1)))
        g.rbox((-e - .012, y - .016, z0 - .024), (e + .012, y + .016, z0 - .004), "Trim", .004, 1)
        for s in (1, -1):                                        # its feet, clamped round the gutter
            g.rbox((min(s * (e - .030), s * (e + .016)), y - .026, height(e - .012, y) - .012), (max(s * (e - .030), s * (e + .016)), y + .026, z0 - .010), "Trim", .006, 1)
    for x in np.linspace(-x1 + .09, x1 - .09, 6):
        g.box((x - .016, ya, z0 - .004), (x + .016, yb, z0 + .004), "Chrome")
    for z, r in ((z0 + .002, .010), (z0 + .070, .010)):
        ring = [Vector((sx * (x1 - dx), y + dy, z)) for sx, y, dx, dy in ((-1, ya, 0, .05), (-1, ya, .05, 0), (1, ya, .05, 0), (1, ya, 0, .05), (1, yb, 0, -.05), (1, yb, .05, 0), (-1, yb, .05, 0), (-1, yb, 0, -.05))]
        g.tube(ring + ring[:1], r, "Trim", 7)
    for sx in (1, -1):
        for y in np.linspace(ya + .06, yb - .06, 4):
            g.cyl((sx * x1, y, z0), (sx * x1, y, z0 + .070), .006, "Trim", 6)
    for y in (ya, yb):
        for x in (-.30, 0, .30):
            g.cyl((x, y, z0), (x, y, z0 + .070), .006, "Trim", 6)
    g.shade(40)
    Part().geo(g).build("body_roof_rack", h)


@part("spoiler-none")
def spoiler_none(h):
    empty("body_panel_boot_spoiler", (0, 0, 0), h)


@part("spoiler-sport")
def spoiler_sport(h):
    """A longer, flatter lip in the car's paint."""
    Part().geo(C.lip(.185, .13, "CarPaint", .002)).build("body_panel_boot_spoiler", h)


@part("spoiler-circuit")
def spoiler_circuit(h):
    """The stock lip with a blade standing over it on two plates."""
    P = Part().geo(C.lip(.135, .16, "Trim"))
    g = Geo()
    E = [T[CI["B1"] - NX][i] for i in range(NX + 1)]
    foil = [(-.075, .000), (-.068, .009), (-.020, .017), (.050, .026), (.078, .040), (.080, .034), (.050, .014), (-.010, .001), (-.055, -.006)]
    ps = [Vector((s * E[i].x, E[i].y, E[i].z)) for s, i in [(-1, i) for i in range(NX, 0, -1)] + [(1, i) for i in range(NX + 1)]]
    secs = [[Vector((p.x * .97, p.y + .085 + a, p.z + .050 + b)) for a, b in foil] for p in ps]
    for i in range(len(secs) - 1):
        m = (ps[i] + ps[i + 1]) / 2
        g.grid([secs[i] + secs[i][:1], secs[i + 1] + secs[i + 1][:1]], "Trim", lambda c, m=m: Vector((0, (c.y - m.y - .085) * .4, (c.z - m.z - .060) * 6)))
    for s, sec in ((-1, secs[0]), (1, secs[-1])):                # the plates at its ends, down to the lip
        q = Vector((s * E[NX].x * .97, E[NX].y, E[NX].z))
        out = [(-.004, -.004), (.004, .062), (.030, .074), (.176, .098), (.172, .050), (.128, -.026), (.060, -.016)]
        for x, d in ((q.x - s * .003, -s), (q.x + s * .005, s)):
            g.poly([(x, q.y + a, q.z + b) for a, b in out], "Trim", (d, 0, 0))
        ring = out + out[:1]
        g.grid([[(x, q.y + a, q.z + b) for a, b in ring] for x in (q.x - s * .003, q.x + s * .005)], "Trim", lambda c, q=q: Vector((0, c.y - q.y - .08, c.z - q.z - .035)), smooth=False)
    g.shade(40)
    P.geo(g)
    P.build("body_panel_boot_spoiler", h)


@part("bumper_rear-painted")
def bumper_rear_painted(h):
    C.rear_bumper("CarPaint").build("body_panel_bumper_rear", h)


@part("exhaust-cannon")
def exhaust_cannon(h):
    """One wide pipe."""
    pipes(h, [(.430, C.PY + .022, .252, .048, .19)])


@part("exhaust-quad")
def exhaust_quad(h):
    """Two pipes a side."""
    pipes(h, [(s * x, C.PY, z, .0290, .17) for s in (1, -1) for x, z in C.PIPES])
    g = Geo()
    for x, z in C.PIPES:
        g.tube([(-.43, 1.70, .252), (-x, C.PY - .15, z)], .022, "Exhaust", 8)
    Part().geo(g).build("body_exhaust_pipe", h)


ct.export(car, OUT, ARGS[1:])
