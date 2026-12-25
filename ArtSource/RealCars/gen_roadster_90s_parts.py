"""
Tuning parts of roadster-90s (cartuning.py says how a part works):

  blender -b --python gen_roadster_90s_parts.py -- ../../Assets/_Game/Art/RealCars/roadster-90s/parts [<id> ...]

Three sets. Street: a chin lip that climbs at the wheels, thin sill boards with a wide tail, a ducktail, lids half open, louvres, one fat pipe.
Circuit: a splitter with canards, bolted arches, deep sills, a wing, a tray under the tail, a roll bar, a black bonnet and mirrors, two pipes.
Classic: a hard top, or two humps behind the seats, lids shut, a bright frame in the mouth, a luggage rack with a case on it.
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
C, car = ct.borrow("gen_roadster_90s", OUT)
from gen_roadster_90s import AXF, AXR, BACK, CI, F, G, H, LAST, NC, NX, RA, SCR, W, ZC, ZONES, on_hood, on_side, skin
C.T = H
K = ct.Kit(C, car)
UP, DOWN = Vector((0, 0, 1)), Vector((0, 0, -1))
both = lambda row: [Vector((-p.x, p.y, p.z)) for p in row[:0:-1]] + row                 # a row from the middle out, on both sides


def sides(P, name, h):
    P.build(name % "L", h)
    fit.mirror(Part, P).build(name % "R", h)


def solid(P, secs, mats, angle=35, caps=True):
    """A closed body through sections with as many points each; mats: one material, or one per strip along it."""
    n = len(secs[0])
    mats = [mats] * n if isinstance(mats, str) else mats
    g = Geo()
    for j in range(n):
        g.grid([[s[j], s[(j + 1) % n]] for s in secs], mats[j])
    if caps:
        for s in (secs[0], secs[-1]):
            g.poly(s, mats[0], (0, 0, 1))
    bmesh.ops.remove_doubles(g.bm, verts=g.bm.verts[:], dist=1e-5)
    bmesh.ops.recalc_face_normals(g.bm, faces=g.bm.faces[:])
    g.shade(angle)
    P.geo(g)


def foot(c, z, out=0.0):
    """A point on the skin at the ring's column c and height z (below its foot: under the foot), 'out' metres off it."""
    col = [G[r][c] for r in range(LAST + 1) if G[r][c] is not None]
    k = next((i for i in range(len(col) - 1) if col[i + 1].z > z), len(col) - 2)
    t = max(0.0, (z - col[k].z) / (col[k + 1].z - col[k].z))
    p = col[k].lerp(col[k + 1], t)
    a, b = G[0][max(c - 1, 0)], G[0][min(c + 1, NC - 1)]
    a, b = a or G[0][c], b or G[0][c]
    n = Vector((b.y - a.y, -(b.x - a.x), 0)).normalized() if c not in (0, NC - 1) else Vector((0, -1 if c == 0 else 1, 0))
    return Vector((max(0.0, p.x + n.x * out) if c else 0.0, p.y + n.y * out, z))


# ---- street -------------------------------------------------------------------------------------------------------------------
@part("lip-street")
def lip_street(h):
    """A black chin under the bumper: a hollow slope to a lip that stands out before it, its ends climbing up to the wheels."""
    a0 = CI["A0"]
    cs = list(range(0, a0 + 1))
    secs = []
    for c in cs:
        t = sm((c - CI["F4"]) / (a0 - CI["F4"]))
        zt = lerp(.232, .345, t ** 1.6)
        o = lerp(1, .55, t)
        secs.append([foot(c, zt, .0015), foot(c, zt - .004, .0085), foot(c, lerp(.200, .235, t), .015 * o), foot(c, .172, .036 * o), foot(c, .154, .044 * o),
                     foot(c, .143, .042 * o), foot(c, .139, .034 * o), foot(c, .146, -.050), foot(c, .214, -.010)])
    P = Part()
    secs = [[Vector((-p.x, p.y, p.z)) for p in s] for s in secs[:0:-1]] + secs
    solid(P, secs, ["Trim"] * 6 + ["LampDark"] * 3)
    P.build("body_panel_bumper_front_lip", h)


@part("skirts-street")
def skirts_street(h):
    """A thin board under the sill, creased along its length, that widens into a rounded tail before the rear wheel."""
    y0, y1 = AXF + RA + .030, AXR - RA - .010
    ys = [y0, y0 + .03, y0 + .10, -.45, -.10, .25, .45, .58, .68, y1 - .05, y1 - .012, y1]
    out = [.004, .010, .014, .016, .018, .022, .032, .050, .064, .068, .060, .042]
    drop = [.142, .134, .130, .128, .126, .122, .117, .110, .105, .104, .108, .118]
    secs = []
    for y, o, d in zip(ys, out, drop):
        x = car.side(y, .200).x
        secs.append([Vector((x + .002, y, .196)), Vector((x + .007, y, .192)), Vector((x + .30 * o + .006, y, .164)), Vector((x + .55 * o + .006, y, .156)), Vector((x + o + .004, y, d + .007)),
                     Vector((x + o, y, d)), Vector((x - .05, y, d + .012)), Vector((x - .05, y, .160))])
    P = Part()
    solid(P, secs, ["Trim"] * 5 + ["LampDark"] * 3, 28)
    sides(P, "body_skirt_%s", h)


def lid_edge(x):
    """(y, z) of the boot lid's rear corner line at x."""
    e = [G[LAST][c] for c in range(CI["RC"], NC)][::-1]
    return float(np.interp(abs(x), [p.x for p in e], [p.y for p in e])), float(np.interp(abs(x), [p.x for p in e], [p.z for p in e]))


@part("spoiler-ducktail")
def spoiler_ducktail(h):
    """A tail that sweeps up out of the lid and stands out behind it, hollow behind, its ends drawn to points round the corner."""
    X = .538
    secs = []
    for x in ct.stations(X, 23, 2.8):
        t = abs(x) / X
        ye, ze = lid_edge(x)
        up = lerp(.078, .044, sm((t - .55) / .45)) + .004 * math.cos(t * 1.4)
        back = lerp(.052, .030, t ** 3)
        z = lambda y: on_hood(x, y)[0].z
        ya = ye - lerp(.150, .110, t ** 2)
        top = []
        for f in (0, .30, .55, .75, .90, 1):
            y = lerp(ya, ye + back, f)
            top.append(Vector((x, y, lerp(z(ya) + .001, ze + up, f ** 2.3) if f > .3 else z(y) + .001 + (ze + up - z(ya)) * f ** 2.3)))
        tip = top[-1]
        low = C.on_tail(x, ze - .040)[0]
        secs.append(top + [tip + Vector((0, .003, -.006)), Vector((x, lerp(low.y, tip.y, .16) - .003, lerp(low.z, tip.z, .52))), Vector((x, low.y + .004, low.z)), Vector((x, low.y - .012, low.z + .004)), Vector((x, ye - .020, ze - .012))])
    P = Part()
    solid(P, secs, ["CarPaint"] * 8 + ["LampDark"] * 3, 38)
    P.build("body_panel_boot_spoiler", h)


def headlamps(h, P, L_, lit):
    rig = ct._holder("LampRig", h.parent)
    for sd, m in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
        m(P).build("body_panel_headlamp_" + sd, h)
        if L_:
            m(L_).build("body_panel_headlamp_%s_glass" % sd, h, lambda p: (p.x, p.z))
        else:
            empty("body_panel_headlamp_%s_glass" % sd, (0, 0, 0), h)
        m(lit).build("Headlight_" + sd, rig)


@part("headlamps-sleepy")
def headlamps_sleepy(h):
    """The lids half open: a slit of the round lamps looks out under them."""
    headlamps(h, *C.popup(math.radians(23), -.006))


@part("bonnet-vented")
def bonnet_vented(h):
    """The stock bonnet with a louvred opening each side, over the engine's hot end."""
    J0, J1, I0, I1 = 12, 17, 3, 8
    cells = ZONES["bonnet"]
    vent = {fi for fi in cells if J0 <= F[fi][2] < J1 and I0 <= F[fi][3] < I1}
    P = Part()
    with skin.holes(vent):
        skin.skin_part(P, [fi for fi in cells if fi not in vent], C.paint, wall_mat="LampDark", back="PanelCavity")
    for sx in (1, -1):
        skin.recess(P, [fi for fi in vent if F[fi][4] == sx], .030, "LampDark", "LampDark", DOWN)
        for k in range(6):
            g = Geo()
            path = []
            for i in range(I0, I1 + 1):
                y = lerp(H[J0][i].y, H[J1][i].y, (k + .5) / 6)
                j = next(j for j in range(J0, J1) if y <= H[j + 1][i].y)
                q = H[j][i].lerp(H[j + 1][i], (y - H[j][i].y) / (H[j + 1][i].y - H[j][i].y))
                path.append(Vector((sx * q.x, q.y, q.z)))
            g.sweep(path[::sx], [(.017, -.0130), (.017, -.0165), (-.017, .0020), (-.017, .0065)], "Trim", up=(0, 0, 1))
            g.shade(40)
            P.geo(g)
    P.build("body_panel_bonnet", h)


@part("exhaust-cannon")
def exhaust_cannon(h):
    pipes(h, [(C.EX[0], 1.955, .190, .0500, .230)])


# ---- circuit ------------------------------------------------------------------------------------------------------------------
@part("lip-circuit")
def lip_circuit(h):
    """A flat black splitter from wheel to wheel on two stays, a big and a small canard on each corner of the bumper."""
    a0 = CI["A0"]
    P = Part()
    secs = []
    for c in range(0, a0 + 1):
        t = sm((c - CI["F4"]) / (a0 - CI["F4"]))
        o = lerp(.080, .034, t)
        secs.append([foot(c, .197, -.004), foot(c, .164, .006), foot(c, .160, o - .006), foot(c, .154, o), foot(c, .147, o - .003), foot(c, .147, -.090), foot(c, .200, -.040)])
    solid(P, [[Vector((-p.x, p.y, p.z)) for p in s] for s in secs[:0:-1]] + secs, ["Trim", "LampDark", "Trim", "Trim", "LampDark", "LampDark", "LampDark"])
    g = Geo()
    for s in (1, -1):
        c = CI["F3"]
        a, b = foot(c, .162, .058), foot(c, .300, .002)
        g.tube([(s * a.x, a.y, a.z), (s * b.x, b.y, b.z)], .0050, "BeamSteel", 6)
    P.geo(g)
    Q = Part()
    for z0, z1, wide, c0 in ((.262, .352, .068, CI["F4"]), (.372, .432, .044, CI["F4"] + 2)):
        c1 = a0 - 1
        secs = []
        for c in range(c0, c1 + 1):
            f = (c - c0) / (c1 - c0)
            z = lerp(z0, z1, f ** 1.5)
            w = wide * min(1, f / .62) ** .8 * (1 if f < .62 else lerp(1, .55, (f - .62) / .38)) + .003
            r, e = foot(c, z, -.004), foot(c, z + w * .16, w)
            secs.append([r + Vector((0, 0, .002)), e + Vector((0, 0, .002)), e - Vector((0, 0, .002)), r - Vector((0, 0, .002))])
        solid(Q, secs, "Trim")
    fit.absorb(P, Q)
    fit.absorb(P, fit.mirror(Part, Q))
    P.build("body_panel_bumper_front_lip", h)


@part("skirts-circuit")
def skirts_circuit(h):
    """The sill carried out in the car's paint, a black board under it."""
    y0, y1 = AXF + RA + .014, AXR - RA - .012
    ys = [y0, y0 + .030, y0 + .12, y0 + .35, .10, y1 - .25, y1 - .08, y1]
    k = [.45, .80, .95, 1, 1, 1.05, 1.12, 1.10]
    g = Geo()
    top = [[Vector((car.side(y, .300).x + .001, y, .300)), Vector((lerp(.812, .838, a), y, .268)), Vector((lerp(.808, .848, a), y, .222)), Vector((lerp(.795, .846, a), y, .146))] for y, a in zip(ys, k)]
    g.grid(top, "CarPaint", (1, 0, .3))
    low = [[Vector((.730, y, .1455)), Vector((lerp(.802, .868, a), y, .138)), Vector((lerp(.802, .870, a), y, .126)), Vector((.730, y, .124))] for y, a in zip(ys, k)]
    g.grid([r[:2] for r in low], "Trim", UP, smooth=False)
    g.grid([r[1:3] for r in low], "Trim", (1, 0, 0), smooth=False)
    g.grid([r[2:] for r in low], "LampDark", DOWN, smooth=False)
    for i, d in ((0, -1), (-1, 1)):
        g.poly(top[i] + [Vector((.730, ys[i], .146)), Vector((.730, ys[i], .300))], "CarPaint", (0, d, 0))
        g.poly(low[i], "Trim", (0, d, 0))
    g.shade(35)
    sides(Part().geo(g), "body_skirt_%s", h)


@part("fenders-circuit")
def fenders_circuit(h):
    """Arches bolted on: a flat band round each opening that stands off the wing, bolt heads along it."""
    arches = [("front", AXF, 37, 196, lambda a: lerp(.066, .088, sm((a - 90) / 60))), ("rear", AXR, -17, 138, lambda a: lerp(.100, .070, sm((a - 60) / 60)))]
    K.flares(h, arches, (.0320, .0360, .0330, .0230, .0015))
    for name, ax, t0, t1, wide in arches:
        g = Geo()
        for i in range(9):
            a = lerp(t0 + 18, t1 - 18, i / 8)
            r = RA - .008 + wide(a) * .78
            y, z = ax - r * math.cos(math.radians(a)), ZC + r * math.sin(math.radians(a))
            p = car.side(y, max(z, .20))
            if p is not None and z > .19:
                g.cyl((p.x + .006, y, z), (p.x + .0185, y, z), .0085, "BeamSteel", 8)
        sides(Part().geo(g), "body_fender_" + name + "_bolts_%s", h)


@part("spoiler-gt")
def spoiler_gt(h):
    """A deep black blade on two plates bolted to the lid, a plate at each end."""
    P = Part()
    X = .630
    prof = [(1.690, 1.098), (1.700, 1.108), (1.760, 1.118), (1.850, 1.126), (1.925, 1.146), (1.946, 1.158), (1.947, 1.152), (1.925, 1.130), (1.850, 1.104), (1.760, 1.092), (1.700, 1.091)]
    solid(P, [[Vector((x, y, z)) for y, z in prof] for x in np.linspace(-X, X, 9)], "Trim")
    g = Geo()
    for s in (1, -1):
        g.prism([(1.672, 1.060), (1.690, 1.128), (1.950, 1.180), (1.962, 1.172), (1.962, 1.070), (1.940, 1.040), (1.720, 1.040)], "Trim", (s * (X + .004) - .004, 0, 0), (0, 1, 0), (0, 0, 1), .008)
        z = lambda y: on_hood(.300, y)[0].z
        g.prism([(1.560, z(1.560) - .004), (1.640, .960), (1.725, 1.096), (1.830, 1.104), (1.800, 1.000), (1.745, z(1.745) - .004)], "Trim", (s * .300 - .004, 0, 0), (0, 1, 0), (0, 0, 1), .008)
        q = [Vector((s * .300 + dx, y, z(y) + .003)) for dx, y in ((-.028, 1.545), (.028, 1.545), (.028, 1.760), (-.028, 1.760))]
        ct.cg.sheet(g, [[q[0], q[1]], [q[3], q[2]]], "Trim", (0, 0, 1), thick=.006)
        for y in (1.575, 1.655, 1.735):
            for dx in (-.017, .017):
                g.cyl((s * .300 + dx, y, z(y)), (s * .300 + dx, y, z(y) + .008), .006, "BeamSteel", 6)
    P.geo(g)
    P.build("body_panel_boot_spoiler", h)


@part("bumper_rear-diffuser")
def bumper_rear_diffuser(h):
    """The stock bumper over a black tray that climbs out from under it, five fins below; it leaves the pipe its place."""
    g = Geo()
    X0, X1 = -.400, .400
    prof = [(1.735, .150), (1.800, .184), (1.870, .214), (1.935, .232)]
    for d, look in ((0, -1), (.009, 1)):
        g.grid([[(X0, y, z + d), (X1, y, z + d)] for y, z in prof], "Trim" if d else "LampDark", (0, 0, look), smooth=False)
    a, b = prof[-1]
    g.grid([[(X0, a, b + d), (X1, a, b + d)] for d in (0, .009)], "Trim", BACK, smooth=False)
    for x in (-.240, -.120, 0, .120, .240):
        g.prism([(1.750, .152), (1.870, .216), (1.935, .238), (1.950, .230), (1.946, .190), (1.905, .150), (1.780, .132)], "Trim", (x - .004, 0, 0), (0, 1, 0), (0, 0, 1), .008)
    for x in (X0, X1):
        g.prism([(1.720, .146), (1.770, .126), (1.910, .142), (1.956, .186), (1.962, .262), (1.800, .262)], "Trim", (x - .006, 0, 0), (0, 1, 0), (0, 0, 1), .012)
    Part().geo(g).build("body_panel_bumper_rear_diffuser", h)


@part("bonnet-carbon")
def bonnet_carbon(h):
    """The stock bonnet, left black."""
    P = car.panel("body_panel_bonnet")
    for i, m in enumerate(P.mat):
        if m == "CarPaint":
            P.mat[i], P.keep_uv[i] = "Trim_Atlas", [Part.swatch("Trim")] * len(P.f[i])
    P.build("body_panel_bonnet", h)


@part("mirrors-dark")
def mirrors_dark(h):
    for sd in "LR":
        P = car.panel("body_panel_mirror_" + sd)
        for i, m in enumerate(P.mat):
            if m == "CarPaint":
                P.mat[i], P.keep_uv[i] = "Trim_Atlas", [Part.swatch("Trim")] * len(P.f[i])
        P.build("body_panel_mirror_" + sd, h)


@part("exhaust-twin")
def exhaust_twin(h):
    pipes(h, [(-.458, 1.935, .196, .0290, .210), (-.530, 1.928, .196, .0290, .200)])


@part("roof-rollbar")
def roof_rollbar(h):
    """A hoop behind the seats with a brace across it and two stays to the rear, through the folded top."""
    P = Part()
    g = Geo()
    y, r = .772, .0215
    arc = lambda s: [Vector((s * (.445 + .080 * math.cos(a)), y, 1.092 + .080 * math.sin(a))) for a in np.linspace(0, math.pi / 2, 6)]
    g.tube([(.525, y, .600)] + arc(1) + arc(-1)[::-1] + [(-.525, y, .600)], r, "Trim", 10)
    g.tube([(.520, y, .800), (-.420, y, 1.166)], .0170, "Trim", 8)
    g.tube([(-.522, y - .004, .900), (.522, y - .004, .900)], .0150, "Trim", 8)
    for s in (1, -1):
        e = Vector((s * .455, 1.120, C.back_z(.455) - .004))
        g.tube([(s * .500, y, 1.140), e], .0170, "Trim", 8)
        g.cyl(e - Vector((0, 0, .004)), e + Vector((0, 0, .010)), .040, "Trim", 12)
        g.torus((s * .525, y, .812), (0, 0, 1), .026, .008, "Rubber", 12, 6)
    P.geo(g)
    P.build("body_roll_bar", h)


# ---- classic ------------------------------------------------------------------------------------------------------------------
XE = lambda y: float(np.interp(y, [p.y for p in C.loop], [p.x for p in C.loop])) if y > .588 else .729
ZE = lambda y: float(np.interp(y, [p.y for p in C.loop], [p.z for p in C.loop])) + .006 if y > .588 else .780
ZTOP = ct.cg.Spline(*zip(*[(.018, 1.140), (.180, 1.180), (.380, 1.194), (.600, 1.184), (.790, 1.148), (.940, 1.080), (1.100, .974), (1.254, .857)]))
RAIL = lambda y: float(np.interp(y, [.050, .160, .300, .410, .470, .515, .550, .580, .600], [1.066, 1.078, 1.080, 1.066, 1.040, .990, .920, .840, ZE(.600)]))


def top_at(y, v):
    """The hard top at y: v from the middle (0) to the car's edge (1)."""
    xe, ze, zc = XE(y), ZE(y), ZTOP(y)
    hi = zc - ze
    xr = min(lerp(.590, .560, sm(y / .8)), xe * .90)
    q = [Vector((0, y, zc)), Vector((.80 * xr, y, zc + .010 * hi)), Vector((1.09 * xr, y, zc - .16 * hi)), Vector((xe, y, ze))]
    a, b, c, d = (1 - v) ** 3, 3 * v * (1 - v) ** 2, 3 * v * v * (1 - v), v ** 3
    return q[0] * a + q[1] * b + q[2] * c + q[3] * d


def head_delta(q):
    """How far the screen's header stands from the top's own first row, a share q of the way out."""
    i = q * NX
    k = min(NX - 1, int(i))
    return W[-1][k].lerp(W[-1][k + 1], i - k) + Vector((0, .003, 0)) - top_at(.030, q * cut(.050))


def cut(y):
    """The share v at which the door's window begins."""
    if y >= .600:
        return 1.0
    lo, hi = 0.3, 1.0
    for _ in range(30):
        m = (lo + hi) / 2
        lo, hi = (m, hi) if top_at(y, m).z > RAIL(y) else (lo, m)
    return lo


def shell_at(y, q):
    if y <= .030:
        return top_at(.030, q * cut(.050)) + head_delta(q)
    return top_at(y, q * cut(max(y, .050))) + head_delta(q) * (1 - sm((y - .030) / .240))


def off(y, q, d):
    """The same place d metres out of the top."""
    s = -1 if q < 0 else 1
    q = abs(q)
    e = 2e-3
    p = shell_at(y, q)
    a = shell_at(y, min(1, q + e)) - shell_at(y, max(0, q - e))
    b = shell_at(min(1.2535, y + e), q) - shell_at(max(.031, y - e), q)
    n = a.cross(b) if q > 1e-6 else Vector((0, -b.z, b.y))
    n = -n if n.z < 0 else n
    p = p + n.normalized() * d
    return Vector((s * p.x, p.y, p.z))


@part("roof-hardtop")
def roof_hardtop(h):
    """The hard top in the car's paint: from the screen's header over the seats to the deck, one wrap-round pane in it. The soft top is gone, a flat
    shelf lies in its place."""
    QG, Y0, Y1 = .640, .850, 1.196
    qs = list(np.linspace(0, QG, 10)) + list(np.linspace(QG, 1, 7))[1:]
    ys = [.030, .070, .130, .200, .280, .360, .430, .470, .500, .525, .550, .575, .600, .660, .720, .785, Y0, .910, .970, 1.030, 1.085, 1.140, Y1, 1.222, 1.243, 1.2515]
    P, g = Part(), Geo()
    glass = lambda y, q: Y0 <= y < Y1 - 1e-6 and q < QG - 1e-6
    for s in (1, -1):
        for d, m, look in ((0, "CarPaint", 1), (-.016, "Interior", -1)):
            net = [[off(y, s * q if q else 1e-9 * s, d) for q in qs] for y in ys]
            for i in range(len(ys) - 1):
                for j in range(len(qs) - 1):
                    if not glass(ys[i], qs[j]):
                        g.grid([[net[i][j], net[i][j + 1]], [net[i + 1][j], net[i + 1][j + 1]]], m, lambda c, look=look: (c - Vector((0, .55, .60))) * look)
        rim = [[off(y, s, 0) for y in ys[:14]], [off(y, s, -.016) for y in ys[:14]]]                  # the window's edge and the pillar's
        g.grid(rim, "Rubber", lambda c: Vector((-c.x * .2, 0, -1)), smooth=False)
        g.tube([off(y, s, -.009) for y in ys[:13]], .0110, "Rubber", 6)
        g.grid([[off(.030, s * q, 0) for q in qs], [off(.030, s * q, -.016) for q in qs]], "Rubber", (0, -1, 0), smooth=False)
    bmesh.ops.remove_doubles(g.bm, verts=g.bm.verts[:], dist=1e-5)
    g.shade(40)
    P.geo(g)
    g = Geo()
    lp = [Vector((p.x, p.y, p.z + .004)) for p in C.loop]
    g.tube([Vector((-p.x, p.y, p.z)) for p in lp] + lp[-2::-1], .0095, "Rubber", 6)

    def outline(hw, y0, y1, rq, ry, n=6):
        o = []
        for cq, cy, a0 in ((hw - rq, y0 + ry, -90), (hw - rq, y1 - ry, 0), (-hw + rq, y1 - ry, 90), (-hw + rq, y0 + ry, 180)):
            o += [(cq + rq * math.cos(math.radians(a0 + 90 * k / n)), cy + ry * math.sin(math.radians(a0 + 90 * k / n))) for k in range(n + 1)]
        out = []
        for (a, b), (c, d) in zip(o, o[1:] + o[:1]):               # the long edges follow the top's curve
            k = max(1, math.ceil(abs(c - a) / .08), math.ceil(abs(d - b) / .06))
            out += [(lerp(a, c, i / k), lerp(b, d, i / k)) for i in range(k)]
        return out
    A, B_ = outline(QG + .020, Y0 - .014, Y1 + .012, .070, .046), outline(QG - .022, Y0 + .018, Y1 - .014, .055, .036)
    rows = [[off(y, q, d) for q, y in o + o[:1]] for o, d in ((A, -.002), (A, .0045), (B_, .0045), (B_, -.0200), (A, -.0200))]
    c0 = Vector((0, .80, .60))
    g.grid(rows[:3], "Trim", lambda c: c - c0, smooth=False)
    mid = sum(rows[2], Vector()) / len(rows[2])
    g.grid(rows[2:4], "Rubber", lambda c: mid - c, smooth=False)
    g.grid(rows[3:], "Trim", lambda c: c0 - c, smooth=False)
    xs = np.linspace(-.700, .700, 15)                              # the shelf
    g.grid([[Vector((x, lerp(C.front_y(x), C.back_y(x) - .006, u), lerp(.768, C.back_z(x) - .020, u))) for x in xs] for u in (0, .5, 1)], "Carpet", UP)
    g.grid([[Vector((x, C.front_y(x), .770)) for x in xs], [Vector((x, C.front_y(x) + .006, .600)) for x in xs]], "Carpet", (0, -1, 0))
    P.geo(g)
    P.build("body_hard_top", h)
    pane = Part()
    hw, ry, rq, y0, y1 = QG - .012, .040, .062, Y0 + .008, Y1 - .006
    ts = sorted(set([y0 + ry * (1 - math.cos(a)) for a in np.linspace(0, math.pi / 2, 5)] + list(np.linspace(y0 + ry, y1 - ry, 6)) + [y1 - ry * (1 - math.cos(a)) for a in np.linspace(0, math.pi / 2, 5)]))
    net = []
    for y in ts:
        e = min(y - y0, y1 - y)
        w = hw - (rq * (1 - math.sqrt(max(0, 1 - (1 - e / ry) ** 2))) if e < ry else 0)
        net.append([off(y, w * k / 10, .0010) for k in range(-10, 11)])
    for a, b in zip(net, net[1:]):
        for i in range(20):
            for look in (1, -1):
                q = [p - Vector((0, 0, .003 * (look < 0))) for p in (a[i], a[i + 1], b[i + 1], b[i])]
                C.look_face(pane, q, "Glass", (q[0] - c0) * look, True)
    pane.build("body_glass_rear", h, lambda p: (p.x, p.y))
    empty("body_soft_top", (0, 0, 0), h)


@part("roof-speedster")
def roof_speedster(h):
    """A hard cover over the folded top's place, a hump behind each seat that runs out to the deck."""
    P, g = Part(), Geo()
    xs = sorted({round(s * x, 4) for s in (1, -1) for x in (0, .07, .13, .165, .20, .235, .265, .295, .35, .405, .435, .465, .50, .535, .57, .61, .65, .68, .70, .712)})
    us = [0, .012, .035, .08, .16, .26, .38, .50, .62, .74, .86, .95, 1]
    net = []
    for x in xs:
        y0, y1, z1 = C.front_y(x), C.back_y(x) - .002, C.back_z(x) + .003
        hump = 1 - sm((abs(abs(x) - .350) - .055) / .165)          # flat on top, its flanks soft
        row = []
        for u in us:
            edge = 1 - .16 * (1 - min(1, u / .08)) ** 2.4                       # its front rounded over
            row.append(Vector((x, lerp(y0, y1, u), lerp(min(z1, .800), z1, u ** .8) + (.158 * hump * (1 - u ** 1.5) ** 1.5 + .010 * (1 - u)) * edge)))
        net.append(row)
    g.grid(net, "CarPaint", UP)
    fr = [r[0] for r in net]
    g.grid([fr, [p + Vector((0, .010, -.006)) for p in fr], [Vector((p.x, p.y + .012, .600)) for p in fr]], "Trim", (0, -1, 0), smooth=False)
    lp = [Vector((p.x, p.y, p.z + .002)) for p in C.loop]
    g.tube([Vector((-p.x, p.y, p.z)) for p in lp] + lp[-2::-1], .0075, "Rubber", 6)
    g.shade(45)
    P.geo(g)
    P.build("body_soft_top", h)


@part("headlamps-flush")
def headlamps_flush(h):
    """The lids shut; the clear inner ends of the nose lamps give the light."""
    P = skin.panel(C.left(ZONES["popup_L"]), "CarPaint", wall_mat="LampDark")
    lit = Part()
    n = 7
    at = lambda x, z: (lambda q: q[0] + q[1] * .0065)(C.on_nose(x, z))
    xs, lo = np.linspace(.340, .418, n), .5040
    hi = .5635
    for a, b in zip(xs, xs[1:]):
        for f0, f1 in ((0, .5), (.5, 1)):
            C.look_face(lit, [at(a, lerp(lo, hi, f0)), at(b, lerp(lo, hi, f0)), at(b, lerp(lo, hi, f1)), at(a, lerp(lo, hi, f1))], "LampShell", (0, -1, .3), True)
    headlamps(h, P, None, lit)


@part("grille-chrome")
def grille_chrome(h):
    """A bright frame round the mouth and slim bright bars across it."""
    P, g = Part(), Geo()
    st = skin.seat(ZONES["mouth"], C.whole)
    LM = C.LM
    st.ring(P, [(st.inset(LM, -.0010), -.0010), (st.inset(LM, .0004), .0042), (st.inset(LM, .0062), .0042), (st.inset(LM, .0080), -.0100)], "Chrome", smooth=False)
    for z, x1 in ((.278, .300), (.2955, .345), (.3125, .358), (.3295, .360), (.3465, .358)):
        y = lambda x: C.nose(x) + (.392 - z) * .56 + (.012 if z != .3125 else .000)
        g.tube([Vector((x, y(x), z)) for x in np.linspace(-x1, x1, 13)], .0046, "Chrome", 6)
    P.geo(g)
    P.build("body_panel_bumper_front_grille", h)


@part("spoiler-rack")
def spoiler_rack(h):
    """A bright luggage rack on the boot lid with a small leather case strapped to it."""
    g = Geo()
    z = lambda x, y: on_hood(x, y)[0].z
    Y0, Y1, X = 1.350, 1.720, .370
    rz = lambda y: z(0, y) + .050
    c = .045
    loop = [(-X, Y0 + c), (-X + c * .3, Y0 + c * .3), (-X + c, Y0), (X - c, Y0), (X - c * .3, Y0 + c * .3), (X, Y0 + c), (X, Y1 - c), (X - c * .3, Y1 - c * .3), (X - c, Y1), (-X + c, Y1), (-X + c * .3, Y1 - c * .3), (-X, Y1 - c)]
    g.tube([(x, y, rz(y)) for x, y in loop], .0085, "Chrome", 8, closed=True)
    for x in (-.240, -.120, 0, .120, .240):
        g.tube([(x, Y0, rz(Y0)), (x, Y1, rz(Y1))], .0060, "Chrome", 6)
    for s in (1, -1):
        for y in (Y0 + .060, Y1 - .060):
            g.tube([(s * X, y, rz(y)), (s * (X + .004), y, z(X, y) + .004)], .0080, "Chrome", 6)
            g.cyl((s * (X + .004), y, z(X, y) - .003), (s * (X + .004), y, z(X, y) + .006), .017, "Chrome", 10)
    zb = rz(Y0) + .010
    x0, y0, y1, zt = .275, 1.385, 1.665, zb + .150
    g.rbox((-x0, y0, zb), (x0, y1, zt), "Leather", .018, 2)
    g.rbox((-x0 - .0015, y0 - .0015, zb + .098), (x0 + .0015, y1 + .0015, zb + .103), "Dash", .002, 1)                    # the lid's line
    for s in (1, -1):
        x = s * .150
        ring = [(y0 - .003, zb - .008), (y0 - .003, zt - .012), (y0 + .012, zt + .003), (y1 - .012, zt + .003), (y1 + .003, zt - .012), (y1 + .003, zb - .012)]
        for (a, za), (b, z_b) in zip(ring, ring[1:]):
            g.bar((x, a, za), (x, b, z_b), .030, .005, "Dash", Vector((0, -(z_b - za), b - a)).normalized())
        g.rbox((x - .019, y1 + .004, zb + .070), (x + .019, y1 + .010, zb + .102), "Chrome", .002, 1)
        for y in (y0, y1):
            for z_ in (zb + .012, zt - .012):
                g.ball((s * (x0 - .010), lerp(y, (y0 + y1) / 2, .07), z_), .0155, "Dash", 8, 5)
    g.tube([(-.060, y1 + .002, zb + .078), (-.050, y1 + .024, zb + .070), (.050, y1 + .024, zb + .070), (.060, y1 + .002, zb + .078)], .0060, "Dash", 6)
    Part().geo(g).build("body_panel_boot_spoiler", h)


ct.export(car, OUT, ARGS[1:])
