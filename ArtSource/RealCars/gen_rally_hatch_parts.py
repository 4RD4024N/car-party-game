"""
Tuning parts of rally-hatch (cartuning.py says how a part works):

  blender -b --python gen_rally_hatch_parts.py -- ../../Assets/_Game/Art/RealCars/rally-hatch/parts [<id> ...]

Three sets. Gravel: four round lamps before the bonnet, mud flaps, a metal guard under the chin, vents and an aerial on the roof. Tarmac: a
deep black lip with canards, low skirts, a long diffuser, a wing on its own plates, a black bonnet. Street: the road car, no splitter, no
holes in the bonnet, a small painted spoiler or none, twin pipes. The shell has no outline of its own (rally_hatch_shell.py), so what
follows the car's edge goes by the ring's rows (off()).
"""
import math, os, sys
import numpy as np
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import carfit as fit
import cartuning as ct
from cartuning import Geo, Part, Reshaped, empty, lerp, part, pipes, sm, stations
ARGS = sys.argv[sys.argv.index("--") + 1:]
OUT = os.path.abspath(ARGS[0])
C, car = ct.borrow("gen_rally_hatch", OUT)
from gen_rally_hatch import ATLAS, AXF, AXR, BACK, CI, G, NX, R_LI, R_LT, R_SP, RA, T, ZC, ZONES, skin
height = car.height
K = ct.Kit(C, car)
UP, DOWN = Vector((0, 0, 1)), Vector((0, 0, -1))


def way_out(row, c):
    """The level way out of the car at column c of a ring row."""
    if c in (0, len(row) - 1):
        return Vector((0, -1 if c == 0 else 1, 0))
    t = (row[c + 1] or row[c]) - row[c - 1]                          # (the lower rows end at the wheel arch)
    return Vector((t.y, -t.x, 0)).normalized()


def off(c, z, out=0.0):
    """The skin at column c and height z on the left side, 'out' metres off it."""
    r = next(r for r in range(len(G) - 1) if G[r + 1][c].z >= z)
    a, b = G[r][c], G[r + 1][c]
    p = a.lerp(b, max(0, (z - a.z) / (b.z - a.z)))
    n = way_out(G[r + 1], c)
    return Vector((p.x + n.x * out, p.y + n.y * out, z))


def across(fn, c1):
    """Points from the car's right to its left: fn(column) on the left side."""
    left = [fn(c) for c in range(0, c1 + 1)]
    return [Vector((-p.x, p.y, p.z)) for p in left[:0:-1]] + left


def sides(P, name, h):
    P.build(name % "L", h)
    fit.mirror(Part, P).build(name % "R", h)


# ---- gravel -------------------------------------------------------------------------------------------------------------------
def round_lamp(P, L_, lit, at, r):
    """A round driving lamp looking ahead: black shell, ribbed reflector, crowned glass (L_), the lit skin over it (lit)."""
    N = 20
    at = Vector(at)
    g = Geo()
    ring = [(.080, r * .34), (.066, r * .64), (.036, r * .93), (.006, r), (-.004, r * .99), (-.004, r * .91), (.010, r * .88)]
    pts = [[at + Vector((q * math.cos(a), d, q * math.sin(a))) for a in np.linspace(0, 2 * math.pi, N + 1)] for d, q in ring]
    g.grid(pts[:5], "Trim", lambda c: Vector((c.x - at.x, .02, c.z - at.z)))
    g.grid(pts[4:6], "Trim", (0, -1, 0), smooth=False)
    g.grid(pts[5:], "Trim", lambda c: Vector((at.x - c.x, -.02, at.z - c.z)), smooth=False)
    g.poly(pts[0][:-1], "Trim", (0, 1, 0))
    g.shade(35)
    P.geo(g)

    def disc(Q, mat, q, lev, uv=False):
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
                Q.face([Q.vert(p) for p in ps], mat, None, True, tx)
    disc(P, "lamp", r * .885, lambda f: -.010 - .016 * (1 - f * f), uv=True)
    disc(L_, "GlassLamp", r * .905, lambda f: .001 + .010 * (1 - f * f))
    disc(lit, "LampShell", r * .905, lambda f: .004 + .010 * (1 - f * f))


@part("headlamps-rally")
def headlamps_rally(h):
    """Four round lamps on a bar before the bonnet's edge, the bar on legs from the nose. They light with the headlamps."""
    rig = ct._holder("LampRig", h.parent)
    P, L_, lit = Part(), Part(), Part()
    fit.absorb(lit, C.RIGP["Headlight"])
    r, zb = .088, .640
    y = lambda x: -2.020 + .42 * x * x
    for x in (.106, .312):
        round_lamp(P, L_, lit, (x, y(x), .706), r)
        g = Geo()
        g.bar((x, y(x) + .050, .706), (x, y(x) + .050, zb), .050, .010, "BeamSteel", BACK)
        P.geo(g)
    g = Geo()
    g.tube([(x, y(x) + .050, zb) for x in (0, .10, .20, .30, .385)], .013, "Trim", 8)
    for x in (.205,):
        g.bar((x, y(x) + .045, zb), (x, car.front(x, .600).y + .030, .606), .032, .012, "Trim", UP)
    P.geo(g)
    sides(P, "body_panel_headlamp_%s_rally", h)
    for sd, m in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
        m(L_).build("body_panel_headlamp_%s_rally_glass" % sd, h, lambda p: (p.x, p.z))
        m(lit).build("Headlight_" + sd, rig)


@part("fenders-rally")
def fenders_rally(h):
    """Mud flaps behind all four wheels, a hand's breadth wider than the body's foot, in their brackets."""
    for name, x0, x1, rows in (("front", .640, .938, [(.300, -.840), (.230, -.840), (.160, -.838), (.092, -.836)]),
                               ("rear", .600, .925, [(.400, 1.668), (.290, 1.672), (.180, 1.684), (.092, 1.706)])):
        g = Geo()
        wide = lambda z: x1 if z < .30 else x1 - .035
        for d, look in ((0, -1), (.007, 1)):
            g.grid([[(x0, a + d, z), (wide(z), a + d, z)] for z, a in rows], "Belt", (0, look, 0))
        for x, d in ((lambda z: x0, -1), (wide, 1)):
            g.grid([[(x(z), a, z), (x(z), a + .007, z)] for z, a in rows], "Belt", (d, 0, 0), smooth=False)
        a = rows[-1][1]
        g.grid([[(x0, a, .092), (x1, a, .092)], [(x0, a + .007, .092), (x1, a + .007, .092)]], "Belt", DOWN, smooth=False)
        g.bar((x0, rows[1][1] - .004, rows[1][0]), (x1 - .012, rows[1][1] - .004, rows[1][0]), .022, .006, "Trim", BACK)
        sides(Part().geo(g), "body_fender_%s_%%s" % name, h)


@part("lip-rally")
def lip_rally(h):
    """The guard: a metal plate laid over the splitter's middle, bent under the chin and back beneath the engine, six ribs pressed in it."""
    g = Geo()
    c1, row = CI["L0"], G[R_SP]
    prof = [(-.026, .1705), (.008, .162), (.014, .150), (.012, .134), (-.028, .101), (-.100, .089)]

    def line(out, z):
        return across(lambda c: Vector((row[c].x * .94 + way_out(row, c).x * out, row[c].y + way_out(row, c).y * out, z)), c1)
    rows = [line(*q) for q in prof]
    rows.append([Vector((p.x * .82, -1.420, .087)) for p in rows[-1]])
    look = lambda c: Vector((0, -1, -.5))
    g.grid(rows, "BeamSteel", look)
    for e, d in ((0, -1), (-1, 1)):                                  # its ends reach back into the splitter
        g.grid([[r[e] for r in rows[:6]], [r[e] + Vector((0, .040, .012)) for r in rows[:6]]], "BeamSteel", (d, 0, 0), smooth=False)

    def on(i, x):
        r = rows[i]
        return Vector((x, float(np.interp(x, [p.x for p in r], [p.y for p in r])), r[0].z))
    way = [None, Vector((0, -.8, .6)), Vector((0, -1, .1)), Vector((0, -.85, -.5)), Vector((0, -.45, -.9)), Vector((0, -.1, -1)), DOWN]
    for x in (-.350, -.210, -.070, .070, .210, .350):
        w = .022
        up = [0, .005, .006, .006, .006, .004]
        secs = [[on(i, x - w) - way[i] * .001, on(i, x - w * .55) + way[i] * up[i], on(i, x + w * .55) + way[i] * up[i], on(i, x + w) - way[i] * .001] for i in range(1, 6)]
        g.grid(secs, "BeamSteel", look)
    g.shade(28)
    Part().geo(g).build("body_panel_bumper_front_lip", h)


@part("roof-vent")
def roof_vent(h):
    """Behind the scoop: two louvred hoods that open to the rear, an aerial between them."""
    g = Geo()
    for s in (1, -1):
        for k in range(3):
            y0 = .560 + .115 * k
            xs = np.linspace(.105, .335, 6)
            up = lambda x: .030 * (1 - abs((x - .220) / .115) ** 6)
            rows = [[Vector((s * x, y0 + .125 * f, height(x, y0 + .125 * f) + .001 + up(x) * f ** .8)) for x in xs] for f in (0, .35, .7, 1)]
            g.grid(rows, "CarPaint", UP)
            back = [Vector((p.x, p.y - .004, p.z - .005)) if 0 < i < 5 else p.copy() for i, p in enumerate(rows[-1])]
            foot_ = [Vector((p.x, p.y - .030, height(abs(p.x), p.y - .030) + .002)) for p in rows[-1]]
            g.grid([rows[-1], back], "CarPaint", (0, 1, 0), smooth=False)
            g.grid([back, foot_], "LampDark", BACK, smooth=False)
    g.shade(40)
    z = height(0, .640)
    g.lathe([(-.004, .026), (.010, .022), (.022, .010), (.040, .0065), (.300, .0035), (.302, 0)], "Trim", (0, .640, z), Vector((0, .30, 1)).normalized(), 8)
    Part().geo(g).build("body_roof_vent", h)


# ---- tarmac -------------------------------------------------------------------------------------------------------------------
@part("lip-canards")
def lip_canards(h):
    """A deep black apron under the splitter, wider at its corners, with a plate at each end; two canards on the bumper's corners."""
    c1 = CI["SD"]
    row = G[R_SP]
    g = Geo()

    def line(out, z):
        def f(c):
            p = row[c] + way_out(row, c) * out
            return Vector((p.x, p.y, z))
        return across(f, c1)
    rows = [line(-.060, .134), line(.006, .137), line(.012, .130), line(.046, .104), line(.052, .096), line(.048, .087), line(-.070, .087)]
    g.grid(rows[:2], "LampDark", UP, smooth=False)
    g.grid(rows[1:6], "Trim", lambda c: Vector((c.x * .8, -1, .3)))
    g.grid(rows[5:], "LampDark", DOWN, smooth=False)
    for e, d in ((0, -1), (-1, 1)):
        g.poly([r[e] for r in rows], "Trim", (d, 1, 0))
    for s in (1, -1):                                                # the end plates, level with the wheel's face
        e = [r[-1] for r in rows]
        x = e[4].x + .001
        g.prism([(-1.745, .087), (-1.585, .087), (-1.570, .150), (-1.600, .215), (-1.655, .205), (-1.735, .120)], "Trim", (s * x - .004, 0, 0), (0, 1, 0), (0, 0, 1), .008)
    g.shade(38)

    def canards(Q):
        k = Geo()
        for z0, z1, cs in ((.330, .392, (CI["FC"] + 1, CI["A0"] - .6)), (.412, .468, (CI["FC"] + 2.0, CI["A0"] - .6))):
            m = 9
            secs = []
            for i in range(m):
                f = i / (m - 1)
                c = lerp(cs[0], cs[1], f)
                z = lerp(z0, z1, f ** 1.3)
                a = off(int(c), z).lerp(off(int(c) + 1, z), c - int(c))
                n = way_out(G[R_LT + 2], int(c)).lerp(way_out(G[R_LT + 2], int(c) + 1), c - int(c)).normalized()
                w = .052 * min(1, (f + .02) * 5) ** .6
                secs.append([a - n * .006, a + n * w + UP * .006, a + n * (w - .002) + UP * -.001, a - n * .006 - UP * .008])
            k.grid([[q[0], q[1]] for q in secs], "Trim", (0, -.3, 1))
            k.grid([[q[1], q[2]] for q in secs], "Trim", lambda c: Vector((c.x, -1, 0)), smooth=False)
            k.grid([[q[2], q[3]] for q in secs], "Trim", (0, 0, -1))
            e, n = secs[-1], way_out(G[R_LT + 2], CI["A0"] - 1)
            k.poly(e, "Trim", (0, 1, 0))
        k.shade(35)
        Q.geo(k)
    P = Part().geo(g)
    K.both(P, canards)
    P.build("body_panel_bumper_front_lip", h)


@part("skirts-circuit")
def skirts_circuit(h):
    """The sill carried out and down in the car's paint, a black board under it with a fin before the rear wheel."""
    y0, y1 = AXF + RA + .012, AXR - RA - .010
    ys = [y0, y0 + .030, y0 + .10, y0 + .25, -.2, .2, .55, y1 - .12, y1 - .030, y1]
    k = [.35, .80, .95, 1, 1, 1, 1.06, 1.14, 1.14, 1.08]
    g = Geo()
    top = [[Vector((car.side(y, .214).x - .003, y, .214)), Vector((lerp(.880, .914, a), y, .196)), Vector((lerp(.890, .934, a), y, .166)), Vector((lerp(.890, .936, a), y, .134))] for y, a in zip(ys, k)]
    g.grid(top, "CarPaint", (1, 0, .3))
    low = [[Vector((.860, y, .1335)), Vector((lerp(.900, .966, a), y, .124)), Vector((lerp(.900, .968, a), y, .112)), Vector((.850, y, .110))] for y, a in zip(ys, k)]
    g.grid([r[:2] for r in low], "Trim", UP, smooth=False)
    g.grid([r[1:3] for r in low], "Trim", (1, 0, 0), smooth=False)
    g.grid([r[2:] for r in low], "LampDark", DOWN, smooth=False)
    for i, d in ((0, -1), (-1, 1)):
        g.poly(top[i] + [Vector((.850, ys[i], .134)), Vector((.850, ys[i], .214))], "CarPaint", (0, d, 0))
        g.poly(low[i], "Trim", (0, d, 0))
    x = lerp(.900, .966, 1.10)
    g.prism([(y1 - .200, .118), (y1 - .030, .118), (y1 - .026, .222), (y1 - .066, .232), (y1 - .110, .196)], "Trim", (x - .012, 0, 0), (0, 1, 0), (0, 0, 1), .008)
    g.shade(35)
    sides(Part().geo(g), "body_skirt_%s", h)


@part("bumper_rear-diffuser")
def bumper_rear_diffuser(h):
    """A long tray under the stock bumper that rises to the tail, upright fins under it, a tall plate at each side."""
    g = Geo()
    X = .560
    prof = [(1.640, .130), (1.760, .138), (1.870, .160), (1.950, .188), (1.990, .204)]
    for d, look in ((0, -1), (.009, 1)):
        g.grid([[(-X, y, z + d), (X, y, z + d)] for y, z in prof], "Trim", (0, 0, look), smooth=False)
    a, b = prof[-1]
    g.grid([[(-X, a, b + d), (X, a, b + d)] for d in (0, .009)], "Trim", BACK, smooth=False)
    for x in (-.400, -.240, -.080, .080, .240, .400):
        g.prism([(1.700, .134), (1.870, .162), (1.990, .206), (2.004, .200), (2.000, .150), (1.940, .106), (1.770, .096)], "Trim", (x - .004, 0, 0), (0, 1, 0), (0, 0, 1), .008)
    for s in (1, -1):
        g.prism([(1.660, .128), (1.720, .094), (1.930, .100), (2.008, .150), (2.018, .222), (1.965, .258), (1.850, .258), (1.740, .206)], "Trim", (s * X - .006, 0, 0), (0, 1, 0), (0, 0, 1), .012)
    Part().geo(g).build("body_panel_bumper_rear_diffuser", h)


def wing(g, sec, xs, dz=lambda x: 0.0, mat="Trim"):
    """A blade across the car of one section [(y, z)...], raised by dz(x)."""
    rows = [[Vector((x, y, z + dz(x))) for y, z in sec + sec[:1]] for x in xs]
    cy, cz = np.mean([p[0] for p in sec]), np.mean([p[1] for p in sec])
    for a, b in zip(rows, rows[1:]):
        for j in range(len(sec)):
            m = (a[j] + b[j + 1]) / 2
            g.grid([[a[j], a[j + 1]], [b[j], b[j + 1]]], mat, (0, (m.y - cy) * .15, m.z - cz - dz(m.x)))
    for r, d in ((rows[0], -1), (rows[-1], 1)):
        g.poly(r[:-1], mat, (d, 0, 0))


@part("spoiler-circuit")
def spoiler_circuit(h):
    """Higher and wider than the stock wing: a deep blade on two swan necks from the hatch, big plates at its ends, a second blade below."""
    import bmesh
    g = Geo()
    X = .715
    wing(g, [(1.640, 1.492), (1.650, 1.506), (1.690, 1.516), (1.770, 1.522), (1.870, 1.546), (1.935, 1.582), (1.938, 1.576), (1.880, 1.526), (1.780, 1.494), (1.690, 1.484)], np.linspace(-X, X, 9))
    wing(g, [(1.690, 1.318), (1.698, 1.328), (1.750, 1.334), (1.830, 1.354), (1.882, 1.382), (1.884, 1.376), (1.836, 1.338), (1.750, 1.310)], np.linspace(-X, X, 5))
    bmesh.ops.remove_doubles(g.bm, verts=g.bm.verts[:], dist=1e-5)
    g.shade(35)
    for s in (1, -1):
        g.prism([(1.612, 1.330), (1.650, 1.270), (1.840, 1.262), (1.912, 1.300), (1.962, 1.560), (1.950, 1.606), (1.690, 1.560), (1.618, 1.520)], "Trim", (s * X - .007, 0, 0), (0, 1, 0), (0, 0, 1), .014, bevel=.003)
        z = lambda y: C.hit((s * .340, y, 3), (0, 0, -1))[0].z
        neck = [(1.545, z(1.545) + .004), (1.560, 1.330), (1.600, 1.470), (1.655, 1.540), (1.735, 1.554), (1.790, 1.522), (1.700, 1.508), (1.655, 1.440), (1.645, 1.330), (1.668, z(1.668) - .010)]
        g.prism(neck, "Trim", (s * .340 - .007, 0, 0), (0, 1, 0), (0, 0, 1), .014)
    Part().geo(g).build("body_panel_boot_spoiler", h)


@part("bonnet-carbon")
def bonnet_carbon(h):
    """The stock bonnet, left black (Gloss mirrors the sky on a face this large and reads silver)."""
    P = car.panel("body_panel_bonnet")
    for i, m in enumerate(P.mat):
        if m == "CarPaint":
            P.mat[i], P.keep_uv[i] = "Trim_Atlas", [Part.swatch("Trim")] * len(P.f[i])
    P.build("body_panel_bonnet", h)


# ---- street -------------------------------------------------------------------------------------------------------------------
def no_splitter(r, c, p):
    """The splitter's two rows drawn back under the chin; at the wheel arch the stock car again."""
    if r >= R_LI or c >= CI["A0"]:
        return None
    w = sm((c - CI["K"]) / (CI["A0"] - CI["K"]))
    B, n = G[R_LI][c], way_out(G[R_LI], c)
    q = B + n * (.003 if r == R_SP else -.030)
    q.z = .146 if r == R_SP else .124
    return q.lerp(G[r][c], w)


@part("bumper_front-short")
def bumper_front_short(h):
    """The road car's: no splitter, the chin in the car's paint rolled under it. Mouth and ducts are the stock ones."""
    ZF = ZONES["bumper_front"]
    gone = set(C.mouth) | set(C.ducts)
    was = C.RIGP, C.FOG
    C.RIGP, C.FOG = {k: Part() for k in C.RIGP}, Part()             # the duct's lamp is lit by the stock rig
    with Reshaped(skin, no_splitter):
        P = Part()
        with skin.holes(list(gone) + ZONES["grille"]):
            skin.skin_part(P, [fi for fi in ZF if fi not in gone], lambda fi: "CarPaint", back="PanelCavity", flange=.010, wall_mat="LampDark")
        C.drawn(C.seat(ZONES["grille"], C.whole), P, C.LG, "CarPaint", .026)
        st = C.seat(C.mouth, C.whole)
        L = C.clamp(st, C.soft([(-.425, .172), (.425, .172), (.372, .282), (-.372, .282)], .020, .06), .004)
        C.drawn(st, P, L, "CarPaint", .022)
        st.ring(P, [(st.inset(L, .0010), -.0060), (st.inset(L, .0070), -.0090), (st.inset(L, .0090), -.0240)], "TrimGrey", smooth=False)
        st.ladder(P, st.inset(L, .0080), 12, 2, "LampMesh", lambda q, e, x, f: -.0180, close=False, face_uv=C.mesh_uv, exact=True)
        st.ring(P, [(st.inset(L, .0010), -.0200), (st.inset(L, .0030), -.0640)], "LampDark", smooth=False)
        st.ladder(P, st.inset(L, .0020), 10, 2, "LampDark", lambda q, e, x, f: -.0620, close=False, exact=True)
        K.both(P, C.duct)
        K.both(P, lambda Q: fit.absorb(Q, C.FOG))
        K.cavity(P, list(gone), .068, BACK)
    C.RIGP, C.FOG = was
    fit.absorb(P, C.LIP_F)
    g = Geo()
    low = [no_splitter(0, c, None) or G[0][c] for c in range(0, CI["A0"] + 1)]
    C.tray(g, [p + UP * .004 for p in low], -2.00, AXF - RA)
    P.geo(g)
    P.build("body_panel_bumper_front", h)
    empty("Without_lip", (0, 0, 0), h)


@part("bonnet-street")
def bonnet_street(h):
    """Closed: no black mesh behind the lamps, no pins."""
    skin.panel(ZONES["bonnet"], C.paint, wall_mat="LampDark").build("body_panel_bonnet", h)


@part("spoiler-lip")
def spoiler_lip(h):
    """A painted blade that carries the roof's own lip on, a black edge under it."""
    g = Geo()
    a = [T[CI["B1"] - NX][i] for i in range(NX + 1)]
    secs = []
    for i, p in enumerate(a):
        k = i / NX
        ye = 1.690 - .075 * k ** 3
        z = lambda y: p.z + .0015 - (y - p.y) * .150
        x = lambda f: p.x * (.985 - .020 * f)
        ys = [1.440, 1.500, 1.560, lerp(1.560, ye, .6), ye]
        up = [.001, .009, .015, .024, .036]
        top = [Vector((x(f), y, z(y) + u * (1 - .45 * k ** 6))) for f, y, u in zip((0, .3, .5, .8, 1), ys, up)]
        e = top[-1]
        low = [e + Vector((0, -.003, -.012)), Vector((x(.8), ye - .050, e.z - .022)), Vector((x(.5), 1.545, z(1.545) - .016))]
        secs.append((top, low))
    for s in (1, -1):
        m = lambda q: Vector((s * q.x, q.y, q.z))
        g.grid([[m(q) for q in t] for t, _l in secs], "CarPaint", (0, -.1, 1))
        g.grid([[m(t[-1]), m(l[0])] for t, l in secs], "Trim", (0, 1, 0), smooth=False)
        g.grid([[m(q) for q in l] for _t, l in secs], "Trim", (0, .2, -1))
        t, l = secs[-1]
        g.poly([m(q) for q in t + l], "CarPaint", (s, 0, 0))
    g.shade(35)
    Part().geo(g).build("body_panel_boot_spoiler", h)


@part("spoiler-none")
def spoiler_none(h):
    empty("body_panel_boot_spoiler", (0, 0, 0), h)


@part("exhaust-twin")
def exhaust_twin(h):
    """Two pipes side by side in the stock round opening."""
    x, y, z = C.TIP
    pipes(h, [(x + d, y + .022, z, .0285, .170) for d in (-.0315, .0315)])


ct.export(car, OUT, ARGS[1:])
