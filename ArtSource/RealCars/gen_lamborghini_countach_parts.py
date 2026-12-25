"""
Tuning parts of lamborghini-countach (cartuning.py says how a part works):

  blender -b --python gen_lamborghini_countach_parts.py -- ../../Assets/_Game/Art/RealCars/lamborghini-countach/parts [<id> ...]

Three sets. Sport, after the last cars: strakes let into the sills and the chin, a painted bar across the tail, a painted wing and mirrors.
Circuit: wide screwed arches, a splitter with canards, deep sills, a tall wing, a finned tray, louvres in the bonnet, one big pipe.
Classic, after the first cars: slim arches, no wing, a black nose, the pop-up lamps up, two pipes; and slats over the rear window.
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
C, car = ct.borrow("gen_lamborghini_countach", OUT)
from gen_lamborghini_countach import AXF, AXR, BACK, CI, G, RA, R_SI, R_ST, S, ZC, ZONES, look_face, on_side, on_top, skin, skin_x
UP, DOWN, OUTW = Vector((0, 0, 1)), Vector((0, 0, -1)), Vector((1, 0, 0))


def sides(P, name, h):
    P.build(name % "L", h)
    fit.mirror(Part, P).build(name % "R", h)


def both(P):
    """P and its mirror image as one part."""
    Q = Part()
    fit.absorb(Q, P)
    fit.absorb(Q, fit.mirror(Part, P))
    return Q


def strake(g, line, z, deep, high, mat="CarPaint"):
    """A fin along the side: line(share) -> the point it stands on, growing from nothing to 'deep' out and 'high' thick; its hollow beneath is dark."""
    rows, dark = [], []
    for i in range(9):
        f = i / 8
        p = line(f, z)
        k = sm(f / .85) if f < .94 else .55
        rows.append([p + Vector((-.004, 0, high * .9)), p + Vector((deep * k, 0, high * .25 * k)), p + Vector((deep * k, 0, -high * .10 * k)), p + Vector((-.004, 0, -high * .35 * k))])
        q = line(f, z - high * .35)
        dark.append([q + Vector((.0015, 0, 0)), line(f, z - high * (.35 + .95 * k)) + Vector((.0015, 0, 0))])
    g.grid([r[:2] for r in rows], mat, Vector((.5, 0, 1)))
    g.grid([r[1:3] for r in rows], mat, OUTW, smooth=False)
    g.grid([r[2:] for r in rows], "Trim", Vector((.3, 0, -1)), smooth=False)
    g.grid(dark, "LampDark", OUTW, smooth=False)
    g.poly(rows[-1], mat, BACK if rows[-1][0].y > rows[0][0].y else -BACK)


def blade(half, y0, chord, sweep, z, mat, th=1.0, rise=.13, curve=0.0, n=13):
    """A wing's blade from end to end, its section thicker with th, its middle ahead of its ends by sweep. -> (Geo, height(x, y), leading edge(x), chord(x))"""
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


def plates(g, half, prof, mat, th=.014):
    for s in (1, -1):
        g.prism(prof, mat, (s * half - th / 2, 0, 0), (0, 1, 0), (0, 0, 1), th, bevel=.003)


def posts(g, x, foot, head, high, w, mat):
    """Two posts from the lid (foot: y0, y1) to the blade (head: y0, y1)."""
    zf = lambda y: on_top(x, y)[0].z - .005
    for s in (1, -1):
        X, (a, b), (c, d) = s * x, foot, head
        g.hexa([(X - w, a, zf(a)), (X + w, a, zf(a)), (X + w, b, zf(b)), (X - w, b, zf(b)),
                (X - w, c, high(x, c) - .001), (X + w, c, high(x, c) - .001), (X + w, d, high(x, d) - .001), (X - w, d, high(x, d) - .001)], mat)


# ---- sport --------------------------------------------------------------------------------------------------------------------
@part("skirts-sport")
def skirts_sport(h):
    """Four strakes that grow out of the sill toward the rear wheel."""
    g = Geo()
    for k in range(4):
        z = .282 - .031 * k
        y0, y1 = (.02 + .055 * k), .846
        strake(g, lambda f, z_, y0=y0, y1=y1: Vector((skin_x(lerp(y0, y1, f), z_), lerp(y0, y1, f), z_)), z, .026, .016)
    g.shade(35)
    sides(Part().geo(g), "body_skirt_%s", h)


@part("lip-sport")
def lip_sport(h):
    """A deeper chin in the car's paint, a dark duct in each corner, three strakes along its ends."""
    cs = list(range(0, CI["A0"] + 1))
    a, b = [G[R_ST][c] for c in cs], [G[0][c] for c in cs]
    def away(c, p, d):
        q, r = G[R_ST][max(0, c - 1)], G[R_ST][min(CI["A0"], c + 1)]
        n = Vector((-(q.y - r.y), q.x - r.x, 0))
        n = n.normalized() if n.length > 1e-6 else -BACK
        n = n if n.dot(Vector((p.x, p.y + 1.4, 0))) > 0 else -n
        return p + n * d if c else p + Vector((0, -d, 0))
    end = lambda c: 1 - .8 * sm((c - CI["PU1"]) / max(1, CI["A0"] - CI["PU1"]))
    rows = [[away(c, p, .0015) + Vector((0, 0, .004)) for c, p in zip(cs, a)], [away(c, p, .020 * end(c)) + Vector((0, 0, -.004)) for c, p in zip(cs, a)],
            [away(c, Vector((p.x, p.y, .148)), .028 * end(c)) for c, p in zip(cs, a)], [away(c, Vector((p.x, p.y, .128)), .040 * end(c)) for c, p in zip(cs, a)],
            [away(c, Vector((p.x, p.y, .122)), .034 * end(c)) for c, p in zip(cs, a)], [away(c, Vector((p.x, p.y, .124)), -.070) for c, p in zip(cs, a)]]
    look = lambda c: Vector((c.x * .8, -1 if abs(c.x) < .80 else -.1, .3))
    g = Geo()
    for i in range(4):
        g.grid(rows[i:i + 2], "CarPaint", look if i else (lambda c: look(c) + UP * 2), smooth=False)
    g.grid(rows[4:], "LampDark", DOWN, smooth=False)
    g.poly([r[-1] for r in rows], "CarPaint", BACK)
    for k in range(3):
        z = .262 - .030 * k
        strake(g, lambda f, z_: Vector((skin_x(lerp(-1.98, -1.625, f), z_), lerp(-1.98, -1.625, f), z_)), z, .020, .015)
    for x0, x1 in ((.470, .640),):                                    # the brakes' ducts
        yf = lambda x: float(np.interp(x, [p.x for p in rows[1]][:14], [p.y for p in rows[1]][:14]))
        z0, z1 = .145, .182
        g.poly([Vector((x, yf(x) - .0105 - (.182 - z) * .14, z)) for x, z in ((x0, z0), (x1, z0), (x1 - .012, z1), (x0 + .012, z1))], "LampDark", -BACK)
        g.bar((x0, yf(x0) - .013, .163), (x1, yf(x1) - .013, .163), .008, .004, "CarPaint", UP)
    both(Part().geo(g)).build("body_panel_bumper_front_lip", h)


@part("bumper_rear-sport")
def bumper_rear_sport(h):
    """The stock tail with a painted bar across it, carried round the corners to the wheels."""
    pts = [(0, 2.052), (.40, 2.046), (.74, 2.022), (.868, 1.985), (.926, 1.900), (.950, 1.780), (.957, 1.690)]
    path = [Vector((x, y, 0)) for x, y in pts]
    sec = [(-.050, .492), (-.004, .496), (.006, .484), (0, .440), (-.004, .392), (-.020, .368), (-.060, .362)]
    rows = []
    for i, p in enumerate(path):
        d = path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]
        n = Vector((-d.y, d.x, 0)).normalized()
        n = n if n.dot(Vector((p.x, p.y - 1.2, 0))) > 0 else -n
        n = BACK if i == 0 else n
        drop = .010 * sm((i - 2) / 4)
        rows.append([p + n * o + Vector((0, 0, z - drop)) for o, z in sec])
    g = Geo()
    g.grid(rows, "CarPaint", lambda c: Vector((c.x if c.x > .8 else 0, 1, (c.z - .43) * 14)))
    g.poly(rows[-1], "CarPaint", -BACK)
    g.grid([[r[0] for r in rows], [r[-1] for r in rows]], "LampDark", (0, -1, 0), smooth=False)
    step = [(r[0], Vector((r[0].x * (1 - .10 * i / 5), r[0].y - .150 * (1 - .7 * i / 5), r[0].z - .006))) for i, r in enumerate(rows[:6])]
    g.grid(step, "Trim", UP, smooth=False)                            # a dark step from its top into the tail
    g.shade(30)
    both(Part().geo(g)).build("body_panel_bumper_rear_bar", h)


@part("spoiler-sport")
def spoiler_sport(h):
    """The wing in the car's paint, its tail edge curled up, on two broad painted blades."""
    g, high, lead, deep = blade(.800, 1.700, (.330, .270), .080, 1.010, "CarPaint", 1.15, .10, .030)
    a, b = lead(.80) - .012, lead(.80) + deep(.80) + .012
    plates(g, .800, [(a, high(.8, a) - .028), (b, high(.8, b) - .020), (b, high(.8, b) + .036), (a + .1, high(.8, a) + .034), (a, high(.8, a) + .020)], "CarPaint")
    posts(g, .405, (1.590, 1.850), (1.745, 1.930), high, .011, "CarPaint")
    Part().geo(g).build("body_panel_boot_spoiler", h)


@part("mirrors-painted")
def mirrors_painted(h):
    """The stock mirrors in the car's paint."""
    was = Part.swatch("Trim")
    for sd in "LR":
        P = car.panel("body_panel_mirror_" + sd)
        for i, uv in enumerate(P.keep_uv):
            if uv and all(abs(a - b) < 1e-4 for q in uv for a, b in zip(q, was)):
                P.mat[i], P.keep_uv[i] = "CarPaint", None
        P.build("body_panel_mirror_" + sd, h)


# ---- circuit ------------------------------------------------------------------------------------------------------------------
@part("fenders-circuit")
def fenders_circuit(h):
    """Wider arches with a broad flat band, screwed on."""
    for nm, ax, xo, ro, t0, t1 in (("front", AXF, .985, .446, 172, 7), ("rear", AXR, 1.045, .500, 173, -4)):
        sides(C.flare(ax, xo, ro, t0, t1, band=.046, bolts=11), "body_fender_%s_%%s" % nm, h)


@part("lip-circuit")
def lip_circuit(h):
    """A black splitter round the chin on two struts, two canards at each corner."""
    cs = list(range(0, CI["A0"] + 1))
    base = [G[R_SI][c] for c in cs]
    out = [(0, -2.176), (.350, -2.170), (.640, -2.150), (.800, -2.090), (.905, -1.960), (.955, -1.780), (.972, -1.590)]
    inn = [(0, -2.030), (.330, -2.030), (.600, -2.015), (.700, -1.960), (.770, -1.860), (.800, -1.720), (.800, -1.590)]
    g = Geo()
    at = lambda q, z, d=0.0: [Vector((x * (1 + d), y, z)) for x, y in q]
    g.grid([at(inn, .160), at(out, .149)], "Trim", UP, smooth=False)
    g.grid([at(out, .149), at(out, .137, -.002)], "Trim", lambda c: Vector((c.x, -1, 0)), smooth=False)
    g.grid([at(inn, .134), at(out, .137, -.002)], "LampDark", DOWN, smooth=False)
    g.poly([at(inn, .160)[-1], at(out, .149)[-1], at(out, .137, -.002)[-1], at(inn, .134)[-1]], "Trim", BACK)
    g.cyl((.420, -2.106, .245), (.440, -2.152, .148), .0055, "BeamSteel", 8)
    for z0, z1, y0, y1, w in ((.372, .428, -1.985, -1.735, .058), (.300, .338, -2.030, -1.800, .050)):
        rows = []
        for i in range(6):
            f = i / 5
            y = lerp(y0, y1, f)
            z = lerp(z0, z1, f ** 1.3)
            p = on_side(y, z)[0]
            k = w * math.sin(math.pi * (.10 + .72 * f)) ** .8
            rows.append((Vector((p.x - .004, y, z)), Vector((p.x + k, y + .006, z + .006))))
        g.grid(rows, "Trim", UP)
        g.grid([(a - UP * .006, b - UP * .005) for a, b in rows], "Trim", DOWN)
        g.grid([(b, b - UP * .005) for a, b in rows], "Trim", OUTW, smooth=False)
        for (a, b), way in ((rows[0], -BACK), (rows[-1], BACK)):
            g.poly([a, b, b - UP * .005, a - UP * .006], "Trim", way)
    g.shade(30)
    both(Part().geo(g)).build("body_panel_bumper_front_lip", h)


@part("skirts-circuit")
def skirts_circuit(h):
    """The sill carried out to the wide arches, a black board under it with an upright end plate."""
    y0, y1 = AXF + RA + .004, AXR - RA - .004
    ys = [y0, y0 + .10, y0 + .35, 0, .35, y1 - .25, y1 - .10, y1]
    k = [.75, .8, .85, .9, 1, 1.3, 1.6, 1.7]
    x = lambda y, z: skin_x(min(max(y, y0 + .02), y1 - .02), z)
    g = Geo()
    top = [[Vector((x(y, .292) - .003, y, .296)), Vector((x(y, .27) + .022 * a, y, .272)), Vector((x(y, .22) + .030 * a, y, .215)), Vector((x(y, .22) + .028 * a, y, .158))] for y, a in zip(ys, k)]
    g.grid(top, "CarPaint", Vector((1, 0, .3)))
    low = [[Vector((.780, y, .1575)), Vector((x(y, .22) + .058 * a, y, .148)), Vector((x(y, .22) + .058 * a, y, .136)), Vector((.780, y, .134))] for y, a in zip(ys, k)]
    for i, (m, w) in enumerate((("Trim", UP), ("Trim", OUTW), ("LampDark", DOWN))):
        g.grid([r[i:i + 2] for r in low], m, w, smooth=False)
    for i, d in ((0, -1), (-1, 1)):
        g.poly(top[i] + [Vector((.780, ys[i], .158)), Vector((.780, ys[i], .296))], "CarPaint", (0, d, 0))
        g.poly(low[i], "Trim", (0, d, 0))
    X = low[-2][1].x - .004
    g.prism([(y1 - .230, .140), (y1 - .012, .140), (y1 - .012, .262), (y1 - .060, .262)], "Trim", (X - .008, 0, 0), (0, 1, 0), (0, 0, 1), .008)
    g.shade(35)
    sides(Part().geo(g), "body_skirt_%s", h)


@part("spoiler-gt")
def spoiler_gt(h):
    """A tall black wing across the car's whole width between two big plates."""
    g, high, lead, deep = blade(.930, 1.740, (.300, .300), .0, 1.185, "Trim", 1.1, .10, .040)
    a, b = 1.700, 2.075
    plates(g, .930, [(a, 1.120), (b, 1.105), (b, 1.285), (b - .03, 1.300), (a + .10, 1.262), (a, 1.225)], "Trim")
    posts(g, .405, (1.560, 1.720), (1.800, 1.900), high, .007, "Trim")
    Part().geo(g).build("body_panel_boot_spoiler", h)


@part("bumper_rear-diffuser")
def bumper_rear_diffuser(h):
    """The stock tail over a tray that climbs behind the engine, fins under it, a plate at each side."""
    g = Geo()
    X = .560
    prof = [(1.560, .150), (1.660, .176), (1.760, .206), (1.860, .232), (1.945, .245)]
    for d, look in ((0, -1), (.008, 1)):
        g.grid([[(-X, y, z + d), (X, y, z + d)] for y, z in prof], "Trim" if d else "LampDark", (0, 0, look), smooth=False)
    a, b = prof[-1]
    g.grid([[(-X, a, b + d), (X, a, b + d)] for d in (0, .008)], "Trim", BACK, smooth=False)
    for x in (-.375, -.225, -.075, .075, .225, .375):
        g.prism([(1.580, .154), (1.660, .178), (1.760, .208), (1.860, .234), (1.945, .247), (1.962, .238), (1.955, .185), (1.900, .138), (1.640, .118)], "Trim", (x - .004, 0, 0), (0, 1, 0), (0, 0, 1), .008)
    for s in (1, -1):
        g.prism([(1.560, .146), (1.620, .115), (1.900, .125), (1.965, .175), (1.975, .300), (1.930, .405), (1.700, .280)], "Trim", (s * X - .006, 0, 0), (0, 1, 0), (0, 0, 1), .012)
    Part().geo(g).build("body_panel_bumper_rear_diffuser", h)


@part("bonnet-vented")
def bonnet_vented(h):
    """Two black fields of louvres in the bonnet."""
    P = skin.panel(ZONES["bonnet"], "CarPaint", wall_mat="LampDark")
    Q = Part()
    ya, yb, n = -1.840, -1.500, 9
    x0 = lambda y: .070
    x1 = lambda y: lerp(.345, .285, (y - ya) / (yb - ya))
    at = lambda x, y, d: (lambda q: q[0] + q[1] * d)(on_top(x, y))
    for k in range(n):
        a, b = lerp(ya, yb, k / n), lerp(ya, yb, (k + 1) / n)
        look_face(Q, [at(x0(a) - .006, a, .0022), at(x1(a) + .006, a, .0022), at(x1(b) + .006, b, .0022), at(x0(b) - .006, b, .0022)], "LampDark", UP)
        c = lerp(a, b, .78)                                          # open to the rear: the air comes out
        q = [at(x0(a), a + .003, .0030), at(x1(a), a + .003, .0030), at(x1(c), c, .0135), at(x0(c), c, .0135)]
        look_face(Q, q, "Trim", UP)
        look_face(Q, [q[2], q[3], q[3] - UP * .004, q[2] - UP * .004], "Trim", BACK)
        for i, j, w in ((0, 3, -1), (1, 2, 1)):
            look_face(Q, [q[i], q[j], at(q[j].x, q[j].y, .0024)], "Trim", (w, 0, 0))
    fit.absorb(P, both(Q))
    P.build("body_panel_bonnet", h)


@part("exhaust-cannon")
def exhaust_cannon(h):
    """One big pipe out of the middle under the number plate, through the perforated sheet."""
    at = (0, 1.965, .306)
    g = Geo()
    ct.cp.exhaust_tip(g, at, r=.056, length=.230, mat_name="Chrome", N=16)
    ct.cp.exhaust_mouth(1, at, .056, h)
    Part().geo(g).build("body_exhaust", h)


# ---- classic ------------------------------------------------------------------------------------------------------------------
@part("fenders-slim")
def fenders_slim(h):
    """No wide arches: a narrow rolled edge in the car's own lines."""
    for nm, ax, xo, ro, t0, t1 in (("front", AXF, .912, .384, 172, 7), ("rear", AXR, .962, .404, 173, -2)):
        sides(C.flare(ax, xo, ro, t0, t1, band=.010), "body_fender_%s_%%s" % nm, h)


@part("spoiler-none")
def spoiler_none(h):
    empty("body_panel_boot_spoiler", (0, 0, 0), h)


@part("bumper_front-classic")
def bumper_front_classic(h):
    """The nose's upright face in black."""
    P = car.panel("body_panel_bumper_front")
    lo, hi = G[C.R_WA][0].z - .002, G[C.LAST][0].z + .004
    for i, f in enumerate(P.f):
        c = sum((P.v[k] for k in f), Vector()) / len(f)
        if P.mat[i] == "CarPaint" and lo < c.z < hi + .004 and abs(c.x) < .722 and c.y < -2.095:
            P.mat[i], P.keep_uv[i] = "Trim_Atlas", [Part.swatch("Trim")] * len(f)
    P.build("body_panel_bumper_front", h)
    for sd in "LR":
        car.panel("body_panel_bumper_front_glass_" + sd).build("body_panel_bumper_front_glass_" + sd, h)


def round_face(Q, mat, at, r, lev, tile=None, n=20):
    """A round pane looking ahead, crowned by lev(share of the radius)."""
    for i in range(n):
        a, b = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        for f0, f1 in ((0, .55), (.55, 1)):
            w = [(f0, a), (f1, a), (f1, b), (f0, b)] if f0 else [(0, a), (f1, a), (f1, b)]
            q = [(f * math.cos(t), f * math.sin(t)) for f, t in w]
            ps = [Vector(at) + Vector((x * r, -lev(math.hypot(x, z)), z * r)) for x, z in q]
            tx = [C.ATLAS.uv(tile, .5 + .49 * x, .5 + .49 * z) for x, z in q] if tile else None
            if (ps[1] - ps[0]).cross(ps[2] - ps[0]).y > 0:
                ps, tx = ps[::-1], tx and tx[::-1]
            Q.face([Q.vert(p) for p in ps], mat, None, True, tx)


@part("headlamps-popup")
def headlamps_popup(h):
    """The pop-up lamps up: each lid turned about its rear edge, under it a black box with two round lamps."""
    P, L_, lit = C.lid(), Part(), Part()
    fit.absorb(lit, C.RIGP["Headlight"])
    z = lambda x, y: on_top(x, y)[0].z
    hy, hz, a = -1.604, z(.62, -1.604) - .004, math.radians(36)
    ca, sa = math.cos(a), math.sin(a)
    turn = lambda p: Vector((p.x, hy + (p.y - hy) * ca + (p.z - hz) * sa, hz - (p.y - hy) * sa + (p.z - hz) * ca))
    N = [n and [Vector((q.x, q.y * ca + q.z * sa, -q.y * sa + q.z * ca)) for q in n] for n in P.n]
    P.v = [turn(p) for p in P.v]
    P.n = N
    x0, x1, yf = .492, .764, -1.846
    lift = lambda x, y: turn(Vector((x, y, z(x, y) - .013)))
    foot = lambda x, y: Vector((x, y, z(x, y) - .035))
    tl, tr = lift(x0, yf), lift(x1, yf)
    y_ = max(tl.y, tr.y) + .014
    top = lambda x: lerp(tl.z, tr.z, (x - x0) / (x1 - x0)) - .004
    g = Geo()
    g.poly([foot(x0, y_), foot(x1, y_), Vector((x1, y_, top(x1))), Vector((x0, y_, top(x0)))], "TrimGrey", (0, -1, 0))
    for x, d in ((x0, -1), (x1, 1)):
        g.poly([foot(x, y_), Vector((x, y_, top(x))), lift(x, -1.625), foot(x, -1.625)], "CarPaint", (d, 0, 0))
    P.geo(g)
    r = .059
    for x in (.562, .695):
        at = Vector((x, y_ - .012, top(x) - .068))
        g = Geo()
        g.lathe([(-.030, r + .004), (.004, r + .006), (.008, r + .002), (.006, r - .003), (0, r - .004)], ["Trim", "Chrome", "Chrome", "ChromeDark"], at, (0, -1, 0), 20)
        P.geo(g)
        round_face(P, "Trim", at, r - .003, lambda f: -.001, "lamp")
        round_face(L_, "GlassLamp", at, r - .003, lambda f: .001 + .008 * (1 - f * f))
        round_face(lit, "LampShell", at, r - .004, lambda f: .004 + .008 * (1 - f * f))
    fit.absorb(P, C.WING_LAMP)
    fit.absorb(L_, C.L_)
    rig = ct._holder("LampRig", h.parent)
    for sd, m in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
        m(P).build("body_panel_headlamp_" + sd, h)
        m(L_).build("body_panel_headlamp_%s_glass" % sd, h, lambda p: (p.x, p.y + p.z))
        m(lit).build("Headlight_" + sd, rig)


@part("exhaust-twin")
def exhaust_twin(h):
    """A single bright pipe on each side."""
    pipes(h, [(x, 1.955, .318, .044, .200) for x in (.305, -.305)])


@part("roof-louvres")
def roof_louvres(h):
    """Slats from spine to spine over the sunk rear window."""
    g = Geo()
    zt = lambda y: S.SPINE_Z(y) - .006 - .022 * sm((y - .44) / .1)
    w = lambda y: S.SPINE_X(y) - .030
    free = [y for y in np.arange(.60, 1.12, .02) if zt(y) - .024 > C.on_hump(0, y).z + .012]
    end = 1.100 if len(free) >= 26 else .590                         # over the lid's own vents, or short of them
    print("LOUVRES end", end, len(free))
    ys = np.linspace(.440, end - .066, 9 if end > 1 else 3)
    for y in ys:
        a, b = y, y + .066
        prof = [(a, zt(a) + .004), (b, zt(b) - .016), (b + .003, zt(b) - .021), (a, zt(a) - .003)]
        g.prism(prof, "Trim", (-w(y), 0, 0), (0, 1, 0), (0, 0, 1), 2 * w(y))
    for s in (1, -1):                                                # the frame they lie in, and its feet on the lid
        X = s * (w(.6) - .006)
        g.prism([(.436, zt(.436) - .004), (end, zt(end) - .010), (end, zt(end) - .034), (.436, zt(.436) - .030)], "Trim", (X - .006, 0, 0), (0, 1, 0), (0, 0, 1), .012)
        for y in (.480, end - .020):
            g.cyl((X, y, on_top(abs(X), y)[0].z - .004), (X, y, zt(y) - .014), .008, "Trim", 8)
    Part().geo(g).build("body_panel_boot_louvres", h)


@part("bonnet-carbon")
def bonnet_carbon(h):
    """The stock bonnet, left black."""
    P = car.panel("body_panel_bonnet")
    for i, m in enumerate(P.mat):
        if m == "CarPaint":
            P.mat[i], P.keep_uv[i] = "Trim_Atlas", [Part.swatch("Trim")] * len(P.f[i])
    P.build("body_panel_bonnet", h)


@part("grille-chrome")
def grille_chrome(h):
    """The stock grilles, each in a bright frame."""
    P = car.panel("body_panel_grille")
    Q = Part()
    st = C.seat(C.left(ZONES["mouth_L"]), C.FRONTAL)
    x0, x1, z0, z1 = C.X_DIV + .001, C.MX1 + .001, C.MZ0 + .001, C.MZ1 - .001
    L = C.ccw(st, C.soft([(x0, z0), (x1, z0), (x1 - .005, z1), (x0, z1)], .004, .06))
    st.ring(Q, [(L, -.006), (st.inset(L, .0005), .0028), (st.inset(L, .0060), .0028), (st.inset(L, .0070), -.0060)], "Chrome", smooth=False)
    fit.absorb(P, both(Q))
    P.build("body_panel_grille", h)


ct.export(car, OUT, ARGS[1:])
