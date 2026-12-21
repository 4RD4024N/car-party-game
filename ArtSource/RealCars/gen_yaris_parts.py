"""
Tuning parts of yaris (cartuning.py says how a part works):

  blender -b --python gen_yaris_parts.py -- ../../Assets/_Game/Art/RealCars/yaris/parts [<id> ...]

"circuit": the one-make racer's look, read off photographs of a kit for this car: one rounded mouth, a square duct and an upright gill in
each corner, a shelf of a lip; at the back painted corners that reach low beside a dark middle. "sport": the works' own trim, a painted
lip, sills and a roof spoiler whose ends run down beside the rear window. "rally": the big wing on end plates.
"""
import math, os, sys
import numpy as np
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import cartuning as ct
from cartuning import BACK, Geo, Part, Reshaped, empty, foot, lerp, part, pipes, sm
ARGS = sys.argv[sys.argv.index("--") + 1:]
OUT = os.path.abspath(ARGS[0])
C, car = ct.borrow("gen_yaris", OUT)
from gen_yaris import CI, F, NX, S, T, skin
cell = skin.cell
K = ct.Kit(C, car)
R_LI, R_ML, R_MT, R_BB = C.R_LI, C.R_ML, C.R_MT, C.R_BB
SECT = {}


def stock(c, z):
    """How far the stock skin stands off the car's outline at column c, height z."""
    if c not in SECT:
        SECT[c] = list(zip(*S.section(c)))
    zs, a = SECT[c]
    return -float(np.interp(z, zs, a))


def skin_at(c, z, out=0.0, sx=1):
    return K.side(c, z, stock(c, z) + out, sx)


# ---- front ------------------------------------------------------------------------------------------------------------------
@part("bumper_front-circuit")
def bumper_front_circuit(h):
    ZF, GZ = list(skin.zones["bumper_front"]), list(skin.zones["grille"])
    move = K.lowered(CI["A0"], CI["F4"], R_BB, [(0, .086), (.124, .044), (.27, -.012), (.60, .004), (1, 0)], [(0, .076), (.124, .046), (.27, .014), (.6, .004), (1, 0)], .145, .050)
    with Reshaped(skin, move, creases=[(R_LI, 0, CI["A0"])]):
        big = {fi for fi in ZF if R_ML <= cell(fi)[0] < R_MT + 1 and cell(fi)[1] < CI["F1"]}
        duct = {fi for fi in ZF if R_ML + 1 <= cell(fi)[0] < R_MT + 1 and CI["FI"] <= cell(fi)[1] < CI["F3"] + 1}
        gill = {fi for fi in ZF if R_MT <= cell(fi)[0] < R_BB + 1 and CI["F4"] + 1 <= cell(fi)[1] < CI["LE"]}
        gone = big | duct | gill
        P = Part()
        with skin.holes(list(gone) + GZ):
            skin.skin_part(P, [fi for fi in ZF if fi not in gone], C.paint, back="PanelCavity", flange=.010, wall_mat="LampDark")
        foot(skin, P, CI["A0"] - 1, CI["A0"])
        K.intake(P, big, .058, .085, C.whole, strips=16, mesh=.040, mesh_uv=C.mesh_uv)
        K.both(P, lambda Q: K.intake(Q, skin.left(duct), .026, .060, C.whole, core=False, strips=6, mesh=.022, mesh_uv=C.mesh_uv))
        K.both(P, lambda Q: K.intake(Q, skin.left(gill), .020, .030, C.whole, core=False, strips=4, go=Vector((-.75, .66, 0))))
        K.cavity(P, big, .100, BACK)
        K.cavity(P, duct, .074, BACK)
        K.cavity(P, gill, .040, BACK)
        st = skin.seat(GZ, C.whole)                               # the upper opening: a bowed foot instead of the stock one's point
        half = [(0, .6000), (.090, .6035), (.180, .6150), (.260, .6340), (.318, .6610), (.3460, .6950), (.3500, .7200), (.3390, .7370), (.3150, .7410), (.160, .7450), (0, .7470)]
        LG = C.dense([(a, b) for a, b in half] + [(-a, b) for a, b in half[-2:0:-1]], .045)
        C.drawn(st, P, LG, "CarPaint", .024)
        P.build("body_panel_bumper_front", h)
        GR = Part()
        st.ring(GR, [(st.inset(LG, .0010), -.0100), (st.inset(LG, .0010), -.0700)], "LampDark", smooth=False)
        st.ladder(GR, st.inset(LG, .0010), 16, 3, "LampMesh", lambda q, e, x, f: -.0230, close=False, face_uv=C.mesh_uv, exact=True)
        st.ladder(GR, st.inset(LG, .0012), 10, 2, "GrilleDark", lambda q, e, x, f: -.0680, close=False, exact=True)
        K.cavity(GR, GZ, .074, BACK)
        GR.build("body_panel_grille", h)
    canards(h, .012)
    empty("Without_lip", (0, 0, 0), h)
    empty("Without_grille", (0, 0, 0), h)


def canards(h, off):
    """A dark blade over each corner: it leaves the lip before the wheel, rises and widens to the middle of its run."""
    n = 10
    rows = []
    for i in range(n + 1):
        t = i / n
        c = lerp(CI["FI"] + 1.0, CI["LE"] + .5, t)
        z = .262 + .130 * t ** 1.7
        c0 = int(c)
        at = lambda out, dz: K_pt(c0, c - c0, z + dz, out)
        w = .010 + .046 * math.sin(math.pi * min(1, .12 + .80 * t)) ** .8
        rows.append([at(-.012, .0025), at(off + w, .0070), at(off + w + .002, .0040), at(off + w, .0010), at(-.012, -.0045)])
    g = Geo()
    A = list(map(list, zip(*rows)))
    g.grid(A[:2], "Gloss", (0, -.2, 1))
    g.grid(A[1:4], "Gloss", lambda c: Vector((c.x * .8, -1, 0)), smooth=False)
    g.grid(A[3:], "LampDark", (0, .2, -1))
    g.poly(rows[0], "Gloss", (-1, -.2, -.3))
    g.poly(rows[-1], "Gloss", (.2, 1, .3))
    g.shade(35)
    P = Part()
    K.both(P, lambda Q: Q.geo(g))
    P.build("body_panel_bumper_front_canards", h)


def K_pt(c, f, z, out):
    a, b = skin_at(c, z, out), skin_at(c + 1, z, out)
    return a.lerp(b, f)


@part("lip-canards")
def lip_canards(h):
    canards(h, 0.0)


@part("lip-sport")
def lip_sport(h):
    """Painted, laid over the stock bumper's foot, its upper edge rising toward the wheels."""
    cols = list(range(0, CI["A0"] + 1))
    k = lambda c: sm(c / CI["A0"])
    head = lambda c: lerp(.258, .330, k(c) ** 2.2)
    line = lambda fz, fo: [K.side(c, fz(c), fo(c)) for c in cols]
    prof = [line(head, lambda c: stock(c, head(c)) - .003), line(lambda c: head(c) - .006, lambda c: stock(c, head(c)) + .009),
            line(lambda c: lerp(.222, .240, k(c)), lambda c: lerp(.016, .010, k(c))), line(lambda c: .186, lambda c: lerp(.034, .024, k(c))),
            line(lambda c: .166, lambda c: lerp(.036, .026, k(c))), line(lambda c: .158, lambda c: lerp(.028, .018, k(c)))]
    under = [prof[-1], line(lambda c: .164, lambda c: -.075)]

    def make(Q):
        g = Geo()
        out = lambda c: Vector((c.x * .8, -1, .1))
        g.grid(prof, "CarPaint", out)
        g.grid(under, "LampDark", (0, 0, -1), smooth=False)
        g.poly([r[-1] for r in prof] + [under[-1][-1]], "CarPaint", (0, 1, 0))
        g.shade(38)
        Q.geo(g)
    P = Part()
    K.both(P, make)
    P.build("body_panel_bumper_front_lip", h)


@part("grille-chrome")
def grille_chrome(h):
    K.repaint("body_panel_grille", "Gloss", "Chrome").build("body_panel_grille", h)


@part("bonnet-vented")
def bonnet_vented(h):
    K.vented_bonnet(h, 13, 18, 2, 5, 4)


@part("bonnet-carbon")
def bonnet_carbon(h):
    """The stock bonnet, left black."""
    P = car.panel("body_panel_bonnet")
    for i, m in enumerate(P.mat):
        if m == "CarPaint":
            P.mat[i], P.keep_uv[i] = "Trim_Atlas", [Part.swatch("Gloss")] * len(P.f[i])
    P.build("body_panel_bonnet", h)


# ---- sides ------------------------------------------------------------------------------------------------------------------
@part("skirts-sport")
def skirts_sport(h):
    K.skirts(h, [(.290, -.040), (.284, -.008), (.258, .003), (.222, .013), (.194, .011)], [(.186, .015), (.176, .014), (.174, -.080)], .005)


@part("skirts-circuit")
def skirts_circuit(h):
    K.skirts(h, [(.290, -.040), (.284, .000), (.262, .010), (.216, .022), (.168, .032)], [(.160, .044), (.150, .044), (.146, -.080)], .014)


@part("fenders-circuit")
def fenders_circuit(h):
    """They stay clear of the doors' edges and end at the bumpers."""
    K.flares(h, [("front", S.AXF, 72, 192, lambda a: lerp(.105, .080, sm((a - 90) / 60))), ("rear", S.AXR, -12, 108, lambda a: lerp(.046, .100, sm((a - 40) / 50)))],
             (.0220, .0250, .0235, .0170, .0015))


# ---- rear -------------------------------------------------------------------------------------------------------------------
def reach(c, middle, corner):
    """The foot's height: the corners reach down beside the pipe, which keeps its place."""
    return lerp(corner, middle, sm((c - CI["RC"] + 2.6) / 2.4))


def rear_bumper(h, middle, corner, centre, sides, fill):
    ZR = list(skin.zones["bumper_rear"])

    def move(r, c, p):
        return K.lowered(CI["B1"], CI["RC"], R_BB, centre, sides, reach(c, middle, corner), .030)(r, c, p)
    with Reshaped(skin, move):
        holes, build = fill(ZR)
        P = Part()
        ct.punched(skin, P, ZR, holes, mat="CarPaint", wall_mat="LampDark", back_at=.024)
        foot(skin, P, CI["B1"] + 1, CI["B1"])
        build(P)
        P.build("body_panel_bumper_rear", h)


@part("bumper_rear-circuit")
def bumper_rear_circuit(h):
    """A dark field between the painted corners, a red reflector at each of its ends, short fins under it."""
    def fill(ZR):
        a = CI["RC"] - 1
        field = {fi for fi in ZR if R_LI <= cell(fi)[0] < R_MT + 1 and cell(fi)[1] >= a}
        low = {fi for fi in ZR if cell(fi)[0] < R_LI and cell(fi)[1] >= a}
        lens = {fi for fi in field if cell(fi)[0] >= R_ML and cell(fi)[1] < CI["RC"]}

        def build(P):
            Q = Part()
            skin.recess(Q, list((field | low) - lens), .016, "TrimGrey", "LampDark", -BACK)
            at = [skin.V[v] for fi in lens for v in skin.F[fi][0]]
            x0, x1, z0, z1 = min(abs(p.x) for p in at), max(abs(p.x) for p in at), min(p.z for p in at), max(p.z for p in at)
            # the fluted red of the tail lamp's own picture: a plain dark red is lost beside red paint
            flutes = lambda p: Part.atlas.uv("cooler", lerp(.055, .230, (abs(p.x) - x0) / (x1 - x0)), lerp(.060, .490, (p.z - z0) / (z1 - z0)))
            skin.recess(Q, list(lens), .004, "TailWall", "LampDark", -BACK, tile=flutes)
            ct.carfit.absorb(P, Q)
            K.cavity(P, field | low, .030, -BACK)
            g = Geo()
            for x in (-.30, -.15, 0, .15, .30):
                p = skin_at_rear(x, .400)
                y0, z0 = p.y - .016, .400
                for d in (-1, 1):
                    g.poly([(x + d * .0035, y0 - .070, .262), (x + d * .0035, y0 + .012, .262), (x + d * .0035, y0 + .014, .290), (x + d * .0035, y0, z0), (x + d * .0035, y0 - .070, z0)], "Trim", (d, 0, 0))
                ring = [(y0 - .070, .262), (y0 + .012, .262), (y0 + .014, .290), (y0, z0)]
                g.grid([[(x - .0035, a_, b_) for a_, b_ in ring], [(x + .0035, a_, b_) for a_, b_ in ring]], "Trim", lambda c: Vector((0, 1, -.4)), smooth=False)
            P.geo(g)
        return field | low, build
    rear_bumper(h, .285, .165, [(0, .050), (.12, .030), (.4, .006), (1, 0)], [(0, .078), (.12, .052), (.45, .012), (1, 0)], fill)


def skin_at_rear(x, z):
    p, _n = C.hit((x, 4, z), (0, -1, 0))
    return p


@part("bumper_rear-sport")
def bumper_rear_sport(h):
    """Painted corners with a pocket of honeycomb low in each, the middle drawn up between them."""
    def fill(ZR):
        pods = {fi for fi in ZR if 1 <= cell(fi)[0] < R_ML + 1 and CI["B1"] + 2 <= cell(fi)[1] < CI["RC"] - 1}

        def build(P):
            K.both(P, lambda Q: K.intake(Q, skin.left(pods), .012, .034, skin.along, core=False, strips=5, go=Vector((-.45, -.9, 0)), mesh=.012, mesh_uv=C.mesh_uv))
            K.cavity(P, pods, .044, -BACK)
        return pods, build
    rear_bumper(h, .290, .190, [(0, .046), (.12, .026), (.4, .004), (1, 0)], [(0, .064), (.12, .046), (.45, .010), (1, 0)], fill)


@part("exhaust-twin")
def exhaust_twin(h):
    pipes(h, [(x, C.PY + .012, .232, .025, .170) for x in (-.394, -.456)])


@part("exhaust-cannon")
def exhaust_cannon(h):
    pipes(h, [(-.425, C.PY + .040, .226, .044, .200)])


# ---- roof spoilers ----------------------------------------------------------------------------------------------------------
def visor(g, long_, deep, tail_down):
    """The roof carried on over the rear window, its ends drawn down beside the glass. -> the upper rear edge, from the middle out."""
    t0, t1 = T[CI["B1"] - NX], T[C.C_GL - NX]
    secs = []
    for i in range(NX + 1):
        a, b, k = t0[i], t1[i], i / NX
        ln = long_ * (1 - .30 * k ** 3)
        up = [a + Vector((0, .006, .0015)), a + Vector((0, ln * .30, -.0030)), a + Vector((0, ln * .65, -.0060)), a + Vector((0, ln * .92, -.0015)), a + Vector((0, ln, .0040))]
        low = [a + Vector((0, ln + .003, -.0060)), a + Vector((0, ln * .90, -deep)), a + Vector((0, ln * .55, -deep - .010)), b + (b - a).normalized() * -.004 + Vector((0, .006, .003))]
        secs.append((up, low))
    edge = [T[j][NX] for j in range(CI["B1"] - NX, CI["RC"] - NX + 1)]                    # the window's side, from the roof down
    at = [0.0]
    for p, q in zip(edge, edge[1:]):
        at.append(at[-1] + (q - p).length)

    def down(d):
        i = min(max(0, next((k for k, v in enumerate(at) if v >= d), len(at) - 1) - 1), len(at) - 2)
        return edge[i].lerp(edge[i + 1], (d - at[i]) / (at[i + 1] - at[i]))
    u, l = secs[-1]
    for s in (1, -1):
        m = lambda p: Vector((s * p.x, p.y, p.z))
        g.grid([[m(p) for p in a] for a, _b in secs], "CarPaint", (0, .1, 1))
        g.grid([[m(a[-1]), m(b[0])] for a, b in secs], "CarPaint", (0, 1, 0))       # the edge itself: a hint of its own, or it turns over
        g.grid([[m(p) for p in b] for _a, b in secs], "CarPaint", (0, .1, -1))
        n = 6
        fins = []                                                # its end: an outer face and an inner one, narrowing to nothing
        for i in range(n + 1):
            t = i / n
            p = down(lerp(.004, tail_down, t))
            w = long_ * .70 * (1 - t) ** 1.25 + .012
            o = Vector((.0045, 0, 0))
            back = Vector((-.010 * (1 - t), w, lerp(-.004, .010, t)))
            fins.append([m(p + o + Vector((0, -.004, .002))), m(p + o * 1.6 + back * .5), m(p + o + back), m(p + back + Vector((-.012, -.002, -.003))), m(p + back * .5 + Vector((-.014, 0, -.004))), m(p + Vector((-.012, .010, -.004)))])
        g.grid([f[:3] for f in fins], "CarPaint", (s, 0, .2))
        g.grid([f[2:4] for f in fins], "CarPaint", (0, 1, -.2), smooth=False)
        g.grid([f[3:] for f in fins], "CarPaint", (-s, 0, -.2))
        g.poly(fins[-1], "CarPaint", (0, .3, -1))
        g.poly([m(p) for p in u + l], "CarPaint", (s, 0, 0))
    return [a[-1] for a, _b in secs]


@part("spoiler-sport")
def spoiler_sport(h):
    g = Geo()
    lip = visor(g, .225, .034, .300)
    n = 9                                                        # a dark gap across its middle, the upper face carried on behind it
    xs = np.linspace(-.300, .300, n)
    t0 = T[CI["B1"] - NX]
    top = lambda x, d: Vector((x, float(np.interp(abs(x), [p.x for p in t0], [p.y for p in t0])) + d, float(np.interp(abs(x), [p.x for p in t0], [p.z for p in t0]))))
    a = [top(x, .128) for x in xs]
    g.grid([[p + Vector((0, 0, -.0035)) for p in a], [p + Vector((0, .022, -.0035)) for p in a]], "LampDark", (0, 0, 1), smooth=False)
    g.shade(40)
    Part().geo(g).build("body_panel_boot_spoiler", h)


@part("spoiler-rally")
def spoiler_rally(h):
    """The roof's edge drawn out, over it a full blade between two tall end plates."""
    g = Geo()
    lip = visor(g, .190, .030, .240)
    foil = [(-.120, .000), (-.114, .013), (-.066, .025), (.020, .034), (.086, .048), (.092, .040), (.020, .010), (-.066, -.008)]
    x1, y0, z0 = .552, 1.500, 1.552
    xs = np.linspace(-x1, x1, 13)
    secs = [[Vector((x, y0 + a - .020 * (abs(x) / x1) ** 2, z0 + b - .012 * (abs(x) / x1) ** 2)) for a, b in foil] for x in xs]
    for a, b in zip(secs, secs[1:]):
        mid = sum(a + b, Vector()) / (2 * len(a))
        g.grid([a + a[:1], b + b[:1]], "CarPaint", lambda c, m=mid: Vector((0, (c.y - m.y) * .5, (c.z - m.z - (c.y - m.y) * .14) * 6)))
    for s in (1, -1):
        out = [(1.318, 1.430), (1.356, 1.530), (1.384, 1.566), (1.580, 1.612), (1.604, 1.604), (1.606, 1.548), (1.556, 1.450), (1.480, 1.396), (1.420, 1.392)]
        lean = lambda z: x1 + .004 - .020 * (1.60 - z)
        for d in (0, 1):
            g.poly([(s * (lean(z) + .009 * d), y, z) for y, z in out], "Gloss", (s * (2 * d - 1), 0, 0))
        ring = out + out[:1]
        g.grid([[(s * (lean(z) + .009 * d), y, z) for y, z in ring] for d in (0, 1)], "Gloss", lambda c: Vector((0, c.y - 1.470, c.z - 1.500)), smooth=False)
    for x in (-.190, .190):                                      # two stays in the middle
        e = np.interp(abs(x), [p.x for p in lip], [p.y for p in lip])
        g.bar((x, float(e) - .060, 1.468), (x, y0 - .020, z0 + .006), .060, .008, "Gloss", (1, 0, 0))
    g.shade(40)
    Part().geo(g).build("body_panel_boot_spoiler", h)


@part("spoiler-none")
def spoiler_none(h):
    empty("body_panel_boot_spoiler", (0, 0, 0), h)


ct.export(car, OUT, ARGS[1:])
