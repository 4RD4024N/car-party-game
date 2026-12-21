"""
Tuning parts of s1-quattro (cartuning.py says how a part works):

  blender -b --python gen_s1_quattro_parts.py -- ../../Assets/_Game/Art/RealCars/s1-quattro/parts [<id> ...]

Three sets, one for each life the real car had. "hill": the mountain climb car, a wing before the chin, a wing as wide as the car behind it,
pipes out of the sill. "rally": the night stage, six round lamps and mud flaps. "street": the road car, no chin and no fences, a clean bonnet,
a low black spoiler. The shell has no outline of its own (s1_quattro_shell.py), so what follows the car's edge goes by the ring's lowest row.
"""
import math, os, sys
import numpy as np
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import carfit as fit
import cartuning as ct
from cartuning import Geo, Part, Reshaped, empty, lerp, part, pipes, punched, sm, stations
ARGS = sys.argv[sys.argv.index("--") + 1:]
OUT = os.path.abspath(ARGS[0])
C, car = ct.borrow("gen_s1_quattro", OUT)
from gen_s1_quattro import ATLAS, AXF, BACK, CI, F, G, GLASS_END, NX, R_AR, R_BB, R_RG, RA, S, T, ZC, skin
height, cell = car.height, skin.cell
K = ct.Kit(C, car)
UP, DOWN = Vector((0, 0, 1)), Vector((0, 0, -1))


def way_out(row, c, a=0, b=None):
    """The level way out of the car at column c of a ring row."""
    b = len(row) - 1 if b is None else b
    t = row[min(c + 1, b)] - row[max(c - 1, a)]
    if c == 0:
        return Vector((0, -1, 0))
    return Vector((t.y, -t.x, 0)).normalized()


def across(fn, c1):
    """Points from the car's right to its left: fn(column) on the left side."""
    left = [fn(c) for c in range(0, c1 + 1)]
    return [Vector((-p.x, p.y, p.z)) for p in left[:0:-1]] + left


# ---- hill climb ---------------------------------------------------------------------------------------------------------------
@part("lip-hill")
def lip_hill(h):
    """The wing before the chin: two blades meeting swept back in the middle, a plate at each end standing on the chin's corner."""
    g = Geo()
    x1 = .872
    for s in (1, -1):
        secs = []
        for k in (0, .5, 1):
            x = lerp(.012, x1, k)
            le, te = lerp(-2.205, -2.310, k), lerp(-2.030, -2.045, k)
            zl, zt = .292, .438
            line = [(0, 0, .0), (.10, .10, .010), (.45, .38, .010), (.80, .78, .008), (1, 1, .004), (.97, .97, -.006), (.78, .72, -.010), (.42, .33, -.012), (.08, .05, -.010)]
            secs.append([Vector((s * x, lerp(le, te, a), lerp(zl, zt, b) + c)) for a, b, c in line])
        g.grid([a[:5] for a in secs], "CarPaint", (0, -.5, 1))
        g.grid([a[4:] + a[:1] for a in secs], "CarPaint", (0, .4, -1))
        g.poly(secs[0], "CarPaint", (-s, 0, 0))
        plate = [(-1.900, .210), (-1.880, .345), (-1.965, .452), (-2.060, .490), (-2.310, .400), (-2.362, .318), (-2.300, .222), (-2.080, .142), (-1.960, .142)]
        g.prism(plate, "CarPaint", (s * (x1 + .004) - .005, 0, 0), (0, 1, 0), (0, 0, 1), .010)
        for x, y in ((.030, -2.075), (.450, -2.080)):              # stays from the chin
            g.bar((s * x, y + .030, .245), (s * x, y - .030, .345), .040, .008, "Trim", (1, 0, 0))
    g.shade(40)
    Part().geo(g).build("body_panel_bumper_front_lip", h)
    empty("Without_headlamps", (0, 0, 0), h)


@part("skirts-hill")
def skirts_hill(h):
    """A flat shelf along the sill, a black board under it."""
    g = Geo()
    ys = [-.610, -.540, -.10, .30, .700, .775]
    x = [.922, .985, .992, .998, 1.004, .940]
    top = [[Vector((.880, y, .246)), Vector((a - .006, y, .240)), Vector((a, y, .234)), Vector((a - .002, y, .214)), Vector((.880, y, .212))] for y, a in zip(ys, x)]
    g.grid([r[:2] for r in top], "CarPaint", (0, 0, 1), smooth=False)
    g.grid([r[1:4] for r in top], "CarPaint", (1, 0, .1), smooth=False)
    g.grid([r[3:] for r in top], "LampDark", (0, 0, -1), smooth=False)
    for r, d in ((top[0], -1), (top[-1], 1)):
        g.poly(r, "CarPaint", (.3, d, 0))
    b = [[Vector((.915, y, .214)), Vector((.905, y, .184)), Vector((.840, y, .182))] for y in (-.600, .770)]
    g.grid([r[:2] for r in b], "Trim", (1, 0, 0), smooth=False)
    g.grid([r[1:] for r in b], "LampDark", (0, 0, -1), smooth=False)
    for r, d in ((b[0], -1), (b[1], 1)):
        g.poly([r[0], r[1], r[2], Vector((.840, r[0].y, .214))], "Trim", (0, d, 0))
    P = Part().geo(g)
    P.build("body_skirt_L", h)
    fit.mirror(Part, P).build("body_skirt_R", h)


def foil(g, sec, x1, mat="CarPaint"):
    g.prism(sec, mat, (-x1, 0, 0), (0, 1, 0), (0, 0, 1), 2 * x1)


@part("spoiler-hill")
def spoiler_hill(h):
    """The wing of the mountain climb: two blades as wide as the car between tall plates that grow out of its rear corners, two fins inside."""
    g = Geo()
    X = .904
    plate = [(1.950, .372), (1.930, .480), (1.930, .770), (1.900, .960), (1.852, 1.130), (1.836, 1.240), (1.868, 1.300), (2.150, 1.352), (2.352, 1.412), (2.372, 1.392), (2.262, .980), (2.120, .500), (2.060, .372)]
    for s in (1, -1):
        g.prism(plate, "CarPaint", (s * X - .007, 0, 0), (0, 1, 0), (0, 0, 1), .014)
        x = s * .600
        low = lambda y: height(.600, y) - .006
        fin = [(1.700, low(1.70)), (1.850, low(1.85)), (2.000, low(2.0)), (2.120, 1.215), (1.900, 1.190), (1.720, 1.236), (1.650, 1.225)]
        g.prism(fin, "CarPaint", (x - .006, 0, 0), (0, 1, 0), (0, 0, 1), .012)
    foil(g, [(1.905, 1.176), (1.925, 1.194), (2.020, 1.204), (2.130, 1.228), (2.240, 1.286), (2.330, 1.374), (2.338, 1.368), (2.262, 1.268), (2.150, 1.202), (2.020, 1.172)], X - .006)
    foil(g, [(1.640, 1.222), (1.655, 1.236), (1.730, 1.240), (1.820, 1.254), (1.866, 1.274), (1.870, 1.267), (1.825, 1.236), (1.730, 1.216)], .640)
    g.shade(38)
    Part().geo(g).build("body_panel_boot_spoiler", h)


@part("exhaust-side")
def exhaust_side(h):
    """Two pipes out from under the right sill, before the rear wheel."""
    pipes(h, [(-.950, y, .143, .033, .300, (-1, 0, 0)) for y in (.440, .522)])


@part("roof-scoop")
def roof_scoop(h):
    """A low box on the roof's front, its mouth behind a mesh."""
    g = Geo()
    y0 = .150
    st = [(y0, .064, .170), (y0 + .035, .070, .172), (y0 + .140, .064, .168), (y0 + .270, .046, .158), (y0 + .390, .022, .142), (y0 + .470, .000, .128)]
    sec = [(-1, 0), (-.97, .55), (-.90, .90), (-.76, 1), (-.38, 1), (0, 1), (.38, 1), (.76, 1), (.90, .90), (.97, .55), (1, 0)]
    rows = [[Vector((a * w, y, height(a * w, y) - .003 + b * r)) for a, b in sec] for y, r, w in st]
    g.grid(rows, "CarPaint", lambda c: Vector((c.x * 4, -.1, 1)))
    rim = rows[0]
    mid = Vector((0, y0, rim[0].z + .030))
    inn = [mid + (p - mid) * .90 + Vector((0, .002, 0)) for p in rim]
    deep = [p + Vector((0, .045, 0)) for p in inn]
    g.grid([rim, inn], "CarPaint", (0, -1, 0), smooth=False)
    g.grid([inn, deep], "LampDark", lambda c: mid - c, smooth=False)
    g.poly(deep, "GrilleDark", (0, -1, 0))
    g.grid([[inn[0], inn[-1]], [deep[0], deep[-1]]], "LampDark", (0, 0, 1), smooth=False)
    g.shade(40)
    P = Part().geo(g)
    net = [p + Vector((0, .010, 0)) for p in inn]
    n = len(net)
    for i in range(n // 2):                                          # the mesh in strips from side to side
        q = [net[i], net[n - 1 - i], net[n - 2 - i], net[i + 1]] if n - 2 - i > i + 1 else [net[i], net[n - 1 - i], net[i + 1]]
        P.face([P.vert(p) for p in q], "LampMesh", None, False, ATLAS.mesh_uv([(p.x, p.z) for p in q]))
    P.build("body_roof_scoop", h)


# ---- rally --------------------------------------------------------------------------------------------------------------------
def round_lamp(P, L_, lit, at, r):
    """A round driving lamp looking ahead: black shell, ribbed reflector, crowned glass (L_), the lit skin over it (lit)."""
    N = 20
    at = Vector(at)
    g = Geo()
    ring = [(.078, r * .30), (.066, r * .62), (.036, r * .93), (.006, r), (-.004, r * .99), (-.004, r * .91), (.010, r * .88)]
    pts = [[at + Vector((q * math.cos(a), d, q * math.sin(a))) for a in np.linspace(0, 2 * math.pi, N + 1)] for d, q in ring]
    g.grid(pts[:5], "Trim", lambda c: Vector((c.x - at.x, .02, c.z - at.z)))
    g.grid(pts[4:6], "Trim", (0, -1, 0), smooth=False)
    g.grid(pts[5:], "Trim", lambda c: Vector((at.x - c.x, -.02, at.z - c.z)), smooth=False)
    g.poly(pts[0][:-1], "Trim", (0, 1, 0))
    g.shade(35)
    P.geo(g)

    def disc(Q, mat, q, lev, uv=None, smooth=True):
        """Rings to a middle, level(share out) before the lamp's face."""
        fr = (0, .55, 1)
        for i in range(N):
            a, b = (2 * math.pi * k / N for k in (i, i + 1))
            for f0, f1 in zip(fr, fr[1:]):
                w = [(f0, a), (f1, a), (f1, b), (f0, b)] if f0 else [(0, a), (f1, a), (f1, b)]
                ps = [at + Vector((q * f * math.cos(t), -lev(f), q * f * math.sin(t))) for f, t in w]
                tx = [ATLAS.uv("lamp", .5 + .49 * f * math.cos(t), .5 + .49 * f * math.sin(t)) for f, t in w] if uv else None
                if (ps[1] - ps[0]).cross(ps[2] - ps[0]).y > 0:
                    ps.reverse()
                    tx = tx and tx[::-1]
                Q.face([Q.vert(p) for p in ps], mat, None, smooth, tx)
    disc(P, "lamp", r * .885, lambda f: -.010 - .016 * (1 - f * f), uv=True)
    disc(L_, "GlassLamp", r * .905, lambda f: .001 + .010 * (1 - f * f))
    disc(lit, "LampShell", r * .905, lambda f: .004 + .010 * (1 - f * f))


@part("headlamps-rally")
def headlamps_rally(h):
    """Six more lamps before the stock ones: four on a bar over the chin, two at the bonnet's edge. They light with the headlamps."""
    rig = ct._holder("LampRig", h.parent)
    P, L_, lit = Part(), Part(), Part()
    fit.absorb(lit, C.RIGP["Headlight"])
    for x, y, z in ((.185, -2.040, .487), (.395, -2.030, .487), (.292, -1.990, .672)):
        round_lamp(P, L_, lit, (x, y, z), .090 if z < .6 else .094)
        g = Geo()
        g.bar((x, y + .070, z - .020), (x, y + .150, z - .030), .030, .010, "BeamSteel", UP)
        if z > .6:                                                   # its foot down to the bar
            g.bar((x, y + .100, z), (x, y + .064, .505), .026, .010, "BeamSteel", BACK)
        P.geo(g)
    g = Geo()
    g.cyl((.0, -1.955, .487), (.415, -1.945, .487), .012, "BeamSteel", 8)
    for x in (.060, .330):
        g.bar((x, -1.950, .487), (x, -1.880, .487), .026, .012, "BeamSteel", UP)
    P.geo(g)
    for sd, m in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
        m(P).build("body_panel_headlamp_%s_rally" % sd, h)
        m(L_).build("body_panel_headlamp_%s_rally_glass" % sd, h, lambda p: (p.x, p.z))
        m(lit).build("Headlight_" + sd, rig)


@part("fenders-rally")
def fenders_rally(h):
    """Mud flaps behind all four wheels, in their brackets."""
    for name, y, z1, x0 in (("front", -.648, .330, .640), ("rear", 1.552, .390, .640)):
        g = Geo()
        rows = [(z1, y), (.250, y + .002), (.165, y + .010), (.092, y + .030)]
        for d, look in ((0, -1), (.007, 1)):
            g.grid([[(x0, a + d, z), (.896, a + d, z)] for z, a in rows], "Belt", (0, look, 0))
        for x, d in ((x0, -1), (.896, 1)):
            g.grid([[(x, a, z), (x, a + .007, z)] for z, a in rows], "Belt", (d, 0, 0), smooth=False)
        g.grid([[(x0, rows[-1][1], .092), (.896, rows[-1][1], .092)], [(x0, rows[-1][1] + .007, .092), (.896, rows[-1][1] + .007, .092)]], "Belt", DOWN, smooth=False)
        g.bar((x0, y - .004, z1 - .055), (.890, y - .004, z1 - .055), .022, .006, "BeamSteel", BACK)
        P = Part().geo(g)
        P.build("body_fender_%s_L" % name, h)
        fit.mirror(Part, P).build("body_fender_%s_R" % name, h)


# ---- street -------------------------------------------------------------------------------------------------------------------
ZS = [.196, .212, .232, .272, .318, .362, .386, .416]             # the short bumper's rows, foot to band, before the car
OUTS = [-.030, -.006, .012, .028, .033, .034, .034, .022]          # and how far they stand off the band's lower edge


def short_nose(r, c, p):
    """The chin drawn back under the band, the fences laid down into the wing; at the wheel arch it is the stock car again."""
    if r >= R_BB or c > CI["A0"]:
        return None
    B = G[R_BB][c]
    w = sm((c - CI["SD"]) / (CI["A0"] - CI["SD"]))
    up = (B.z - .446) / .29                                          # 0 before the car, 1 at the arch
    z = ZS[r] if r < R_AR else lerp(ZS[r], p.z, max(w, up))
    n = way_out(G[R_BB], c)
    q = B + n * OUTS[r]
    if r < R_AR:                                                     # its foot goes on level to the arch, on the arch's circle there
        y = p.y + AXF - math.sqrt(RA * RA - (ZS[R_AR - 1] - ZC) ** 2) - G[r][CI["A0"]].y
        return Vector((lerp(q.x, .902, w), lerp(q.y, y, w), z))
    return Vector((lerp(q.x, p.x, w), lerp(q.y, p.y, w), z))


@part("bumper_front-short")
def bumper_front_short(h):
    """The road car's: short and upright, one wide mouth, the dark strip carried round from the arches."""
    ZF = list(skin.zones["bumper_front"])
    with Reshaped(skin, short_nose):
        V = skin.V
        low = {fi for fi in ZF if R_AR <= cell(fi)[0] < R_RG - 1 and cell(fi)[1] < CI["FC"] - 1}
        turn = set(C.up_turn)
        mesh = list(C.up_mesh)
        P = Part()
        punched(skin, P, ZF, low | turn | set(mesh), mat=lambda fi: "LampDark" if cell(fi)[0] == R_RG - 1 else "CarPaint", flange=.010)
        K.intake(P, low, .016, .070, K.flat_x, strips=14, mesh=.016)
        K.cavity(P, low, .084, BACK)
        skin.recess(P, mesh, .060, "LampDark", "Trim", BACK, inset=.004)
        for fi in mesh:
            vs = F[fi][0]
            P.face([P.vert(V[v] + BACK * .010) for v in vs], "LampMesh", [skin.CN[(fi, v)] for v in vs], True, ATLAS.mesh_uv([(V[v].x, V[v].z) for v in vs]))
        K.cavity(P, mesh, .066, BACK)
        K.cavity(P, turn, .030, BACK)
        K.both(P, C.turn_signal)
        row = [short_nose(0, c, G[0][c]) for c in range(0, CI["A0"] + 1)]
        g = Geo()
        inn = [p - way_out(row, c) * .050 + UP * .010 for c, p in enumerate(row)]
        g.grid([across(lambda c: row[c], CI["A0"]), across(lambda c: inn[c], CI["A0"])], "LampDark", DOWN, smooth=False)
        C.tray(g, [p + UP * .004 for p in inn], -2.11, AXF - RA + .04)
        edge = [short_nose(r, CI["A0"], G[r][CI["A0"]]) for r in range(0, R_AR + 1)]
        for s in (1, -1):                                            # its edge along the wheel, on inward as the arch's lining
            g.grid([[Vector((s * x(p), p.y, p.z)) for p in edge] for x in (lambda p: p.x - .004, lambda p: .520)], "LampDark", BACK, smooth=False)
            g.poly([(s * .520, p.y, p.z) for p in edge] + [(s * .520, AXF, ZC - .06)], "Underbody", (s, 0, 0))
        P.geo(g)
        P.build("body_panel_bumper_front", h)
    empty("Without_lip", (0, 0, 0), h)


@part("bonnet-street")
def bonnet_street(h):
    """Clean, but for a slot at its front and the gills on the right."""
    P = skin.panel(skin.zones["bonnet"], C.paint)
    C.blades(P, C.hood_edge(-1.640, -1.700, -.200, .200), 2, .0100, .0014, m=4, fill=.80, mat="CarPaint", plate=C.DARK, lip=.008)
    for k in range(5):
        y = -1.180 - .092 * k
        C.blades(P, C.hood_edge(y, y - .044, -.500, -.632, slant=-.060), 1, .0125, .0012, fill=.86, at=.10, mat="CarPaint", plate=C.DARK, lip=.010)
    P.build("body_panel_bonnet", h)


@part("spoiler-ducktail")
def spoiler_ducktail(h):
    """The road car's black rubber blade across the tail's edge, standing clear of it in the middle."""
    g = Geo()
    half, rows = .640, []
    for x in stations(half, 21):
        k = abs(x) / half
        up = .052 * (1 - k ** 5)
        y0 = 1.945 - .030 * k ** 2
        zb = [height(x, y) for y in (y0, y0 + .075)]
        lo = zb[0] - .003 + .020 * (1 - k ** 8)
        rows.append([Vector((x, y0 - .010, lo)), Vector((x, y0 + .012, lo + .010)), Vector((x, y0 + .060, zb[1] + up * .62 + .006)), Vector((x, y0 + .112, zb[1] + up + .012)),
                     Vector((x, y0 + .118, zb[1] + up + .004)), Vector((x, y0 + .070, zb[1] + up * .40 - .006)), Vector((x, y0 + .010, lo - .010))])
    g.grid([r[:4] for r in rows], "Trim", (0, -.3, 1))
    g.grid([r[3:5] for r in rows], "Trim", (0, 1, .2), smooth=False)
    g.grid([r[4:] + r[:1] for r in rows], "Trim", (0, .3, -1))
    for r, d in ((rows[0], -1), (rows[-1], 1)):
        g.poly(r, "Trim", (d, 0, 0))
    for x in (-.30, 0, .30):
        z = height(x, 1.985)
        g.box((x - .012, 1.965, z - .004), (x + .012, 2.005, z + .036), "Trim")
    g.shade(40)
    Part().geo(g).build("body_panel_boot_spoiler", h)


@part("spoiler-none")
def spoiler_none(h):
    empty("body_panel_boot_spoiler", (0, 0, 0), h)


# ---- for any of them ------------------------------------------------------------------------------------------------------------
@part("lip-sport")
def lip_sport(h):
    """A black blade under the chin, round its corners."""
    row, c1 = G[0], CI["SD"]
    g = Geo()

    def line(out, z):
        def f(c):
            d = out - (.030 * sm((c - CI["K"]) / (c1 - CI["K"])) if out > 0 else 0)
            p = row[c] + way_out(row, c) * d
            return Vector((p.x, p.y, z))
        return across(f, c1)
    rows = [line(-.060, .122), line(.040, .117), line(.044, .109), line(.041, .100), line(-.060, .100)]
    g.grid(rows[:2], "LampDark", UP, smooth=False)
    g.grid(rows[1:4], "Trim", lambda c: Vector((c.x * .8, -1, 0)), smooth=False)
    g.grid(rows[3:], "LampDark", DOWN, smooth=False)
    for e, d in ((0, -1), (-1, 1)):
        g.poly([r[e] for r in rows], "Trim", (d, 1, 0))
    Part().geo(g).build("body_panel_bumper_front_lip", h)


@part("bumper_rear-diffuser")
def bumper_rear_diffuser(h):
    """Under the stock bumper: a dark tray rising to the tail between two boards, upright fins in it, left of the pipe."""
    g = Geo()
    x0, x1 = -.290, .610
    prof = [(1.560, .158), (1.700, .176), (1.860, .232), (1.990, .306), (2.030, .338)]
    for d, look in ((0, -1), (.010, 1)):
        g.grid([[(x0, y, z + d), (x1, y, z + d)] for y, z in prof], "Trim", (0, 0, look), smooth=False)
    g.grid([[(x0, prof[-1][0], prof[-1][1] + d), (x1, prof[-1][0], prof[-1][1] + d)] for d in (0, .010)], "Trim", BACK, smooth=False)
    for i, x in enumerate(np.linspace(x0, x1, 7)):
        end = i in (0, 6)
        out = [(1.640, .168), (1.700, .178), (1.860, .234), (1.990, .308), (2.040, .344), (2.044, .286 if end else .306), (1.985, .250 if end else .268), (1.860, .182 if end else .198), (1.720, .140 if end else .150)]
        g.prism(out, "Trim", (x - .004, 0, 0), (0, 1, 0), (0, 0, 1), .008)
    Part().geo(g).build("body_panel_bumper_rear_diffuser", h)


@part("exhaust-twin")
def exhaust_twin(h):
    pipes(h, [(-.450 + d, 2.010, .295, .030, .190) for d in (-.037, .037)])


@part("exhaust-cannon")
def exhaust_cannon(h):
    pipes(h, [(-.450, 2.050, .292, .056, .230)])


@part("roof-louvres")
def roof_louvres(h):
    """Slats over the rear window."""
    j0, j1 = CI["B1"] - NX, GLASS_END - NX
    ii = [(-1, i) for i in range(NX - 1, 0, -1)] + [(1, i) for i in range(0, NX)]
    a0, a1 = T[j0][0], T[j1][0]
    n = Vector((0, -(a1.z - a0.z), a1.y - a0.y)).normalized()

    def at(f, s, i, up):
        k = f * (j1 - j0)
        j = min(int(k), j1 - j0 - 1)
        p = T[j0 + j][i].lerp(T[j0 + j + 1][i], k - j)
        return Vector((s * p.x, p.y, p.z)) + n * up
    g = Geo()
    m = 7
    for k in range(m):
        f0, f1 = lerp(.02, .90, k / m), lerp(.02, .90, (k + .86) / m)
        rows = [[at(f, s, i, up) for s, i in ii] for f, up in ((f0, .014), (f1, .044), (f1, .038), (f0, .009))]
        g.grid(rows[:2], "Trim", n)
        g.grid(rows[1:3], "Trim", BACK, smooth=False)
        g.grid(rows[2:], "LampDark", n * -1)
        for e, d in ((0, -1), (-1, 1)):
            g.poly([r[e] for r in rows], "Trim", (d, 0, 0))
    for s, i in ((1, NX - 1), (1, 3), (-1, 3), (-1, NX - 1)):
        g.sweep([at(f, s, i, .012) for f in np.linspace(.0, .92, 5)], [(-.007, -.010), (.007, -.010), (.007, .012), (-.007, .012)], "Trim", up=n)
    g.shade(35)
    Part().geo(g).build("body_roof_louvres", h)


ct.export(car, OUT, ARGS[1:])
