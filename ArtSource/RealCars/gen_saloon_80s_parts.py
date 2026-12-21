"""
Tuning parts of saloon-80s (cartuning.py says how a part works):

  blender -b --python gen_saloon_80s_parts.py -- ../../Assets/_Game/Art/RealCars/saloon-80s/parts [<id> ...]

Two sets and some single parts. "circuit": the touring-car look, deep bumpers from arch to arch, a splitter, flared arches, a tall wing on
two broad feet, a visor over the rear window. "sport": the tuner's street kit, smooth painted bumpers with fine lamellae, plain skirts, a low
lip on the boot. This car has no LampMesh, so its openings hold bars and a radiator, not honeycomb.
"""
import bmesh, math, os, sys
import numpy as np
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import carfit as fit
import cartuning as ct
from cartuning import CREASE_Z, LIP_Z, Geo, Part, Reshaped, aero, empty, foot, lerp, part, pipes, punched, sm, stations
ARGS = sys.argv[sys.argv.index("--") + 1:]
OUT = os.path.abspath(ARGS[0])
C, car = ct.borrow("gen_saloon_80s", OUT)
from gen_saloon_80s import CI, F, NX, S, T, skin
height, cell, BACK = car.height, skin.cell, C.BACK
R_LI, R_ML, R_MB, R_MT = C.R_LI, C.R_ML, C.R_MB, C.R_MT
X_PIPE, Z_PIPE = .505, .275


def side(c, z, out=0.0, sx=1):
    return ct.on_outline(skin, c, z, out, sx)


def flat_x(v, fi):
    return skin.V[v].x, skin.V[v].z


def both(P, make):
    Q = Part()
    make(Q)
    fit.absorb(P, Q)
    fit.absorb(P, fit.mirror(Part, Q))


def intake(P, cells, radius, depth, flat, bars=(), thick=.10, core=True, strips=12, go=BACK):
    """A rounded opening, its dark walls, at its end a radiator, across it 'bars' (their places from foot to head, 0..1)."""
    st = skin.seat(cells, flat)
    L, tags = st.rounded(.002, radius)
    st.opening(P, L, tags, "CarPaint", depth=.014)
    st.wall(P, L, go, [(-.004, .009), (.004, depth)], "LampDark")
    st.ladder(P, st.inset(L, -.012), strips, 1, "LampDark", lambda q, e, x, f: depth - .0005, go=go, close=False,
              uv=(lambda a, f: Part.atlas.uv("core", a, .1 + .8 * f)) if core else None)
    x0, z0, x1, z1 = L[:, 0].min() + .001, L[:, 1].min(), L[:, 0].max() - .001, L[:, 1].max()
    box = np.array([(x0, z0), (x1, z0), (x1, z1), (x0, z1)])     # square, so the bars stay level to their ends in the walls
    for b in bars:
        h = thick * .5
        st.ladder(P, box, strips, [b - h * 1.3, b - h, b + h, b + h * 1.3], "Trim", lambda q, e, x, f, b=b: .013 if abs(f - b) < h * 1.1 else .030, go=go, close=False)
    return st, L


def cavity(P, cells, d, way):
    back = Part()                                                # the openings from behind
    for fi in cells:
        back.face([back.vert(skin.V[v] + way * d) for v in reversed(F[fi][0])], "PanelCavity")
    fit.absorb(P, back.coarse(.2) if len(cells) > 8 else back)


# ---- front ------------------------------------------------------------------------------------------------------------------
def blade(P, cols, reach, z0, z1, root):
    """A black splitter: a flat blade under the bumper; reach(column): how far it stands out of the car's outline, root(column): where it begins."""
    row = [(c, -1) for c in cols[:0:-1]] + [(c, 1) for c in cols]
    g = Geo()

    def at(c, sx, out, z):
        p = side(c, .44, out, sx)
        return Vector((p.x, p.y, z))
    rows = [[at(c, s, root(c), z1 + .002) for c, s in row], [at(c, s, reach(c) - .004, z1) for c, s in row], [at(c, s, reach(c), .5 * (z0 + z1)) for c, s in row],
            [at(c, s, reach(c) - .003, z0) for c, s in row], [at(c, s, root(c), z0) for c, s in row]]
    g.grid(rows[:2], "LampDark", (0, 0, 1), smooth=False)
    g.grid(rows[1:4], "Trim", lambda c: Vector((c.x * .6, -1, 0)), smooth=False)
    g.grid(rows[3:], "LampDark", (0, 0, -1), smooth=False)
    for e, d in ((0, -1), (-1, 1)):
        g.poly([r[e] for r in rows], "Trim", (d, 1, 0))
    P.geo(g)


@part("bumper_front-circuit")
def bumper_front_circuit(h):
    """Deep and painted: one wide mouth under the number plate, a brake duct in each corner, a splitter held by two stays."""
    ZF = list(skin.zones["bumper_front"])
    move = aero(skin, CI["LE"], CI["A0"], CI["FC"],
                [(LIP_Z, .018), (CREASE_Z, -.014), (.30, -.034), (.37, -.030), (.406, -.004)],
                [(LIP_Z, .014), (CREASE_Z, .000), (.30, -.006), (.406, -.004)], proud=0)
    with Reshaped(skin, move, creases=[(R_MB, 0, CI["A0"])]):
        big = {fi for fi in ZF if R_LI <= cell(fi)[0] < R_ML and cell(fi)[1] < CI["F2"]}
        duct = {fi for fi in ZF if R_LI <= cell(fi)[0] < R_ML - 1 and CI["F2"] + 1 <= cell(fi)[1] < CI["FD"]}
        P = Part()
        punched(skin, P, ZF, big | duct, mat="CarPaint", flange=.010, wall_mat="LampDark")
        foot(skin, P, CI["LE"], CI["A0"])
        intake(P, big, .040, .085, flat_x, bars=(.36, .70), thick=.07, strips=16)
        both(P, lambda Q: intake(Q, skin.left(duct), .022, .070, skin.along, core=False, strips=6))
        cavity(P, big, .100, BACK)
        cavity(P, duct, .084, BACK)
    cols = list(range(0, CI["SE"] + 1))
    out = lambda c: lerp(.058, .012, sm(c / CI["SE"]) ** 1.4)
    blade(P, cols, out, .150, .162, lambda c: -.060)
    g = Geo()
    for s in (1, -1):                                            # the stays
        a, b = side(CI["F1"] - 1, .158, .040, s), side(CI["F1"] - 1, .385, -.020, s)
        g.cyl(a, b, .0045, "Trim", 6)
    P.geo(g)
    C.number_plate(P, C.nose(0) - .008, .440, -1)
    P.build("body_panel_bumper_front", h)
    empty("Without_lip", (0, 0, 0), h)


@part("bumper_front-sport")
def bumper_front_sport(h):
    """The street kit's: painted, closed and smooth, a slim opening with lamellae, a square duct where the fog lamps would be, a drawn-out lip."""
    ZF = list(skin.zones["bumper_front"])
    move = aero(skin, CI["LE"], CI["A0"], CI["FC"],
                [(LIP_Z, .010), (CREASE_Z, -.010), (.24, -.020), (.33, -.022), (.406, -.004)],
                [(LIP_Z, .014), (CREASE_Z, .003), (.30, -.003), (.406, -.003)], proud=0, flare=.030)
    with Reshaped(skin, move, creases=[(R_MB, 0, CI["A0"])]):
        low = {fi for fi in ZF if R_LI + 1 <= cell(fi)[0] < R_ML and cell(fi)[1] < CI["FG"]}
        duct = {fi for fi in ZF if R_LI + 1 <= cell(fi)[0] < R_ML and CI["F2"] <= cell(fi)[1] < CI["FC"] - 1}
        P = Part()
        punched(skin, P, ZF, low | duct, mat="CarPaint", flange=.010, wall_mat="LampDark")
        foot(skin, P, CI["LE"], CI["A0"])
        intake(P, low, .014, .060, flat_x, bars=(.18, .39, .60, .81), thick=.09, strips=12)
        both(P, lambda Q: intake(Q, skin.left(duct), .012, .055, skin.along, bars=(.5,), thick=.12, core=False, strips=4))
        cavity(P, low, .074, BACK)
        cavity(P, duct, .069, BACK)
    C.number_plate(P, C.nose(0) - .008, .440, -1)
    P.build("body_panel_bumper_front", h)
    empty("Without_lip", (0, 0, 0), h)


def painted(name, keep=lambda c: False):
    """The stock bumper in the car's colour."""
    P = car.panel(name)
    grey = Part.swatch("TrimGrey")
    for i, uv in enumerate(P.keep_uv):
        c = sum((P.v[k] for k in P.f[i]), Vector()) / len(P.f[i])
        if P.mat[i] == "Trim_Atlas" and uv and all(abs(a - b) < 1e-4 for q in uv for a, b in zip(q, grey)) and not keep(c):
            P.mat[i], P.keep_uv[i] = "CarPaint", None
    return P


@part("bumper_front-painted")
def bumper_front_painted(h):
    painted("body_panel_bumper_front", lambda c: abs(c.x) < .53 and .235 < c.z < .345).build("body_panel_bumper_front", h)


@part("bumper_rear-painted")
def bumper_rear_painted(h):
    painted("body_panel_bumper_rear").build("body_panel_bumper_rear", h)


@part("lip-sport")
def lip_sport(h):
    """A black blade under the stock bumper."""
    P = Part()
    cols = list(range(0, CI["LE"]))
    stock = lambda c: -float(np.interp(S._colpos[c], S.AT["lo"].x, S.AT["lo"].y))
    blade(P, cols, lambda c: lerp(stock(c) + .085, stock(c) + .030, sm(c / CI["LE"])), .198, .212, lambda c: stock(c) - .030)
    P.build("body_panel_bumper_front_lip", h)


@part("grille-dark")
def grille_dark(h):
    """The stock grille with its chrome blacked out."""
    P = car.panel("body_panel_grille")
    a, b = Part.swatch("Bright"), Part.swatch("Gloss")
    for i, uv in enumerate(P.keep_uv):
        if uv and all(abs(q[0] - a[0]) + abs(q[1] - a[1]) < 1e-4 for q in uv):
            P.keep_uv[i] = [b] * len(uv)
    P.build("body_panel_grille", h)


@part("bonnet-vented")
def bonnet_vented(h):
    """The stock bonnet with a louvred opening each side, between its creases."""
    R0, R1, I0, I1 = 8, 12, 2, 4
    cells = skin.zones["bonnet"]
    vent = {fi for fi in cells if F[fi][1] == "top" and R0 <= F[fi][2] < R1 and I0 <= F[fi][3] < I1}
    P = Part()
    with skin.holes(vent):
        skin.skin_part(P, [fi for fi in cells if fi not in vent], C.paint, back="PanelCavity")
    for sx in (1, -1):
        skin.recess(P, [fi for fi in vent if F[fi][4] == sx], .030, "LampDark", "LampDark", Vector((0, 0, -1)))
    g = Geo()
    blades = 5
    for sx in (1, -1):
        for k in range(blades):
            path = []
            for i in range(I0, I1 + 1):
                y = lerp(T[R0][i].y, T[R1][i].y, (k + .50) / blades)
                a = next(r for r in range(R0, R1) if y <= T[r + 1][i].y)
                path.append(T[a][i].lerp(T[a + 1][i], (y - T[a][i].y) / (T[a + 1][i].y - T[a][i].y)))
            path = [Vector((sx * p.x, p.y, p.z)) for p in path][::sx]
            g.sweep(path, [(.017, -.0130), (.017, -.0165), (-.017, .0020), (-.017, .0065)], "Trim", up=(0, 0, 1))
    g.shade(40)
    P.geo(g)
    P.build("body_panel_bonnet", h)


# ---- sides ------------------------------------------------------------------------------------------------------------------
def skirts(h, prof, black, swell):
    """prof: [(z, out)...] of the painted skirt from the door's foot down, black: of the blade under it; swell: how much more toward the rear wheel."""
    c0, c1 = CI["A1"], CI["B0"]
    cols = list(range(c0, c1 + 1))

    def line(z, out):
        r = []
        for c in cols:
            t = (c - c0) / (c1 - c0)
            r.append(side(c, z, out if out < 0 else out * (.55 + .45 * sm(t / .10)) + swell * sm(t) * sm((.298 - z) / .06)))
        return r
    A, K = [line(*q) for q in prof], [line(*q) for q in black]
    g = Geo()
    g.grid(A, "CarPaint", lambda c: Vector((1, 0, .2)))
    K = [A[-1]] + K
    g.grid(K[:-1], "Trim", (1, 0, 0), smooth=False)
    g.grid(K[-2:], "LampDark", (0, 0, -1), smooth=False)
    for e, d in ((0, -1), (-1, 1)):
        g.poly([r[e] for r in A] + [K[-1][e]], "CarPaint", (0, d, 0))
        g.poly([r[e] for r in K], "Trim", (0, d, 0))
    g.shade(35)
    P = Part().geo(g)
    P.build("body_skirt_L", h)
    fit.mirror(Part, P).build("body_skirt_R", h)


@part("skirts-sport")
def skirts_sport(h):
    skirts(h, [(.298, -.034), (.293, -.004), (.262, .006), (.222, .014), (.192, .012)], [(.184, .017), (.174, .016), (.172, -.080)], .004)


@part("skirts-circuit")
def skirts_circuit(h):
    skirts(h, [(.298, -.034), (.293, .002), (.268, .010), (.226, .016), (.196, .024)], [(.186, .040), (.176, .040), (.172, -.080)], .010)


@part("fenders-circuit")
def fenders_circuit(h):
    """Flared arches: a flat band round the opening, a crease, a slope running out on the wing. It stays clear of the rear door's edge."""
    for ax, t0, t1, wide in ((S.AXF, 39, 198, lambda a: lerp(.080, .135, sm((a - 70) / 90))), (S.AXR, -18, 141, lambda a: lerp(.034, .110, sm((a - 45) / 50)))):
        # the angle runs from the car's nose over the top to its tail
        front = ax < 0
        n = 26
        ts, outs = [0, .10, .42, .55, 1.0], [.0235, .0260, .0250, .0180, .0015]
        net = []
        for i in range(n + 1):
            a = lerp(t0, t1, i / n)
            ca, sa = -math.cos(math.radians(a)), math.sin(math.radians(a))
            w = wide(a)
            ends = .12 + .88 * sm(((a - t0) if front else (t1 - a)) / 16)                     # it runs out at the bumper
            row = []
            for t, o in zip(ts, outs):
                r = S.RA - .008 + w * t
                y, z = ax + r * ca, max(.172, S.ZC + r * sa)
                p = None
                for dr in (0, .006, .012, .02):                  # at the opening's very edge the ray may slip past the skin
                    q = car.side(ax + (r + dr) * ca, max(.190, S.ZC + (r + dr) * sa))
                    if q and q.x > .6:
                        p = Vector((q.x + o * ends, y, z))
                        break
                row.append(p)
            net.append(row)
        for i, row in enumerate(net):                            # a point that found nothing takes its neighbour's width
            for k, p in enumerate(row):
                if p is None:
                    near = next(q for q in row[k:] + row[:k][::-1] if q)
                    row[k] = Vector((near.x, near.y, near.z))
        inner = [Vector((row[0].x - .050, row[0].y, row[0].z)) for row in net]
        g = Geo()
        mid = Vector((0, ax, S.ZC))
        for i in range(n):
            for k in range(len(ts) - 1):
                q = [[net[i][k], net[i][k + 1]], [net[i + 1][k], net[i + 1][k + 1]]]
                g.grid(q, "CarPaint", (1, 0, .1))
            g.grid([[inner[i], net[i][0]], [inner[i + 1], net[i + 1][0]]], "LampDark", lambda c, m=mid: Vector((0, m.y - c.y, m.z - c.z)), smooth=False)
        for i, d in ((0, 1), (n, 1)):                            # its ends
            row = net[i]
            e = net[i][1] - net[1 if i == 0 else n - 1][1]
            g.poly([row[k] for k in range(len(ts))] + [Vector((row[-1].x - .02, row[-1].y, row[-1].z)), Vector((row[0].x - .05, row[0].y, row[0].z))], "CarPaint", e)
        bmesh.ops.remove_doubles(g.bm, verts=g.bm.verts, dist=1e-5)
        g.shade(24)
        P = Part().geo(g)
        for sd, m in (("L", P), ("R", fit.mirror(Part, P))):
            m.build("body_fender_%s_%s" % ("front" if front else "rear", sd), h)


# ---- rear -------------------------------------------------------------------------------------------------------------------
def rear_bumper(h, centre, sides, foot_z, flare, insert):
    """From arch to arch over the quarter panels, a window for the pipes on the left. insert(P, cells): what fills its middle, or None."""
    ZR = list(skin.zones["bumper_rear"]) + [fi for fi in skin.zones["body"] if F[fi][1] == "ring" and cell(fi)[0] < C.R_BI and CI["B1"] <= cell(fi)[1] < CI["SR"]]     # up to the stock bumper's top edge
    low = aero(skin, CI["SR"], CI["B1"], CI["RC"], centre, sides, foot_z=lambda c: foot_z, flare=flare, proud=.005)

    def move(r, c, p):
        if R_MT < r <= C.R_BI and c >= CI["B1"]:                 # the edge over the quarter panel stands off it, running out at the lamp
            _o, n = ct.off_outline(skin, c, p)
            return p + n * (.005 * (1 - sm((c - CI["SR"] + 2) / 2)))
        return low(r, c, p)
    with Reshaped(skin, move, creases=[(R_MB, CI["B1"], S.NC)]):
        pipe = {fi for fi in ZR if R_LI <= cell(fi)[0] < R_LI + 2 and CI["RC"] <= cell(fi)[1] < CI["R2"] and F[fi][4] > 0}
        mid = {fi for fi in ZR if R_LI <= cell(fi)[0] < R_ML - 1 and cell(fi)[1] >= CI["R1"] - 1} if insert else set()
        P = Part()
        punched(skin, P, ZR, pipe | mid, mat="CarPaint", wall_mat="LampDark", back_at=.024)
        foot(skin, P, CI["SR"], CI["B1"])
        st = skin.seat(list(pipe), skin.along)
        L, tags = st.rounded(.004, .036)
        st.opening(P, L, tags, "CarPaint", depth=.012)
        st.wall(P, L, -BACK, [(-.004, .008), (-.010, .140)], "LampDark")
        if insert:
            insert(P, mid)
        P.build("body_panel_bumper_rear", h)


@part("bumper_rear-circuit")
def bumper_rear_circuit(h):
    """Tucked in under the bar, flared again at its foot; in the middle a dark diffuser with upright fins."""
    def fins(P, cells):
        st, L = intake(P, cells, .018, .080, flat_x, core=False, strips=12, go=-BACK)
        lo, hi = L[:, 1].min(), L[:, 1].max()
        g = Geo()
        for x in (-.24, -.12, 0, .12, .24):
            y = st.lift(np.array((x, .5 * (lo + hi))))[0].y
            g.poly([(x - .004, y - .078, lo), (x - .004, y - .006, lo), (x - .004, y - .030, hi), (x - .004, y - .078, hi)], "Trim", (-1, 0, 0))
            g.poly([(x + .004, y - .078, lo), (x + .004, y - .006, lo), (x + .004, y - .030, hi), (x + .004, y - .078, hi)], "Trim", (1, 0, 0))
            g.grid([[(x - .004, y - .006, lo), (x + .004, y - .006, lo)], [(x - .004, y - .030, hi), (x + .004, y - .030, hi)]], "Trim", (0, 1, .2), smooth=False)
        P.geo(g)
        cavity(P, cells, .094, -BACK)
    rear_bumper(h, [(LIP_Z, .002), (.200, -.026), (.30, -.040), (.40, -.030), (.430, -.004)],
                [(LIP_Z, .022), (.200, .012), (.30, .006), (.42, .003), (.50, .001)], .188, .030, fins)


@part("bumper_rear-sport")
def bumper_rear_sport(h):
    """Painted and plain, one soft fall to a small lip."""
    rear_bumper(h, [(LIP_Z, -.022), (.195, -.036), (.30, -.026), (.40, -.012), (.430, -.004)],
                [(LIP_Z, .014), (.195, .006), (.30, .005), (.42, .003), (.50, .001)], .205, .024, None)


def lid_lip(g, rise, half=.585, depth=.170, mat="CarPaint"):
    """A lip along the boot lid's edge, running out at its ends."""
    rows = []
    for x in stations(half, 17):
        up = 1 - (abs(x) / half) ** 8
        yt = S.TAIL_Y(x)
        line = []
        for k in (0, .30, .60, .85, 1):
            y = yt - depth * (1 - k)
            line.append(Vector((x, y + .010 * k * up, height(x, min(y, yt - .006)) - .003 + (rise * k ** 2.2 + .004) * up)))
        line.append(line[-1] + Vector((0, .005 * up, -.007 * up)))
        line.append(Vector((x, yt + .010 * up, S.TAIL_Z(x) - .022)))
        rows.append(line)
    g.grid([r[:5] for r in rows], mat, (0, -.2, 1))
    g.grid([r[4:6] for r in rows], mat, (0, 1, .6), smooth=False)
    g.grid([r[5:] for r in rows], mat, (0, 1, 0))


@part("spoiler-lip")
def spoiler_lip(h):
    g = Geo()
    lid_lip(g, .042)
    g.shade(45)
    Part().geo(g).build("body_panel_boot_spoiler", h)


@part("spoiler-circuit")
def spoiler_circuit(h):
    """The tall wing: a blade across the whole car between two broad, leaning feet, a black lip on the lid's edge under it."""
    g = Geo()
    lid_lip(g, .022, half=.50, depth=.090, mat="Trim")
    foil = [(0, .000), (.012, .013), (.060, .024), (.120, .025), (.168, .034), (.172, .026), (.110, .004), (.040, -.008)]
    x1, y0, z0 = .612, 2.010, 1.225
    secs = []
    for x in np.linspace(-x1, x1, 11):
        k = abs(x) / x1
        secs.append([Vector((x, y0 + a - .012 * k ** 2, z0 + b - .016 * k ** 3)) for a, b in foil])
    for a, b in zip(secs, secs[1:]):
        g.grid([a + a[:1], b + b[:1]], "CarPaint", lambda c: Vector((0, c.y - (y0 + .085), (c.z - z0 - .010) * 4)))
    for s in (1, -1):
        rows = []
        for k in (0, .06, .25, .5, .75, .92, 1):                 # from the lid up to the blade: long at its foot, a fin at its head
            e = 1 - (1 - k) ** 2.0
            z = lerp(.930, z0 + .022, k)
            ya, yb = lerp(1.690, y0 - .006, e), lerp(2.085, y0 + .172, k)
            w = lerp(.030, .012, sm(k * 1.4))
            x = lerp(.566, x1 - .006, sm(k * 1.2))
            row = []
            for f, d in ((0, 0), (.12, .7), (.4, 1), (.75, .85), (1, .25), (1, -.25), (.75, -.85), (.4, -1), (.12, -.7), (0, 0)):
                y = lerp(ya, yb, f)
                zz = max(z, height(min(x, .59), min(y, 2.06)) - .008) if k < .06 else z
                row.append(Vector((s * (x + d * w), y, zz)))
            rows.append(row)
        g.grid(rows, "CarPaint", lambda c, s=s: Vector((c.x - s * lerp(.566, x1 - .006, sm((c.z - .93) / .317 * 1.2)), (c.y - 1.97) * .12, 0)))
        g.poly(rows[-1][:-1], "CarPaint", (0, 0, 1))
    g.shade(42)
    Part().geo(g).build("body_panel_boot_spoiler", h)


@part("roof-visor")
def roof_visor(h):
    """A dark blade over the rear window's head."""
    a, b = T[CI["BX"] - NX], T[CI["BX"] - NX + 1]
    n = Vector((0, .52, .855))
    g = Geo()
    half = list(range(NX - 1, 0, -1))
    pts = [(-1, i) for i in half] + [(1, i) for i in range(0, NX)]

    def line(f, up):
        r = []
        for s, i in pts:
            q = a[i].lerp(b[i], f)
            e = 1 - .75 * (i / (NX - 1)) ** 10
            r.append(Vector((s * q.x, q.y, q.z)) + n * up * e)
        return r
    A = [line(-.02, .002), line(.10, .009), line(.45, .020), line(.86, .034)]
    U = [line(.86, .029), line(.45, .015), line(.10, .003)]
    g.grid(A, "Trim", (0, .4, 1))
    g.grid([A[-1], U[0]], "Trim", (0, 1, -.3), smooth=False)
    g.grid(U, "LampDark", (0, -.4, -1))
    for e, d in ((0, -1), (-1, 1)):
        g.poly([r[e] for r in A] + [r[e] for r in U], "Trim", (d, 0, 0))
    g.shade(35)
    Part().geo(g).build("body_roof_visor", h)


@part("exhaust-twin")
def exhaust_twin(h):
    pipes(h, [(X_PIPE - .033, 2.165, Z_PIPE, .027, .225), (X_PIPE + .033, 2.165, Z_PIPE, .027, .225)])


@part("exhaust-cannon")
def exhaust_cannon(h):
    pipes(h, [(X_PIPE, 2.190, Z_PIPE + .004, .044, .250)])


ct.export(car, OUT, ARGS[1:])
