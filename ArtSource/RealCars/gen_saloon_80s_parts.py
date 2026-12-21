"""
Tuning parts of saloon-80s (cartuning.py says how a part works):

  blender -b --python gen_saloon_80s_parts.py -- ../../Assets/_Game/Art/RealCars/saloon-80s/parts [<id> ...]

Two sets and some single parts. "circuit": the touring-car look, deep bumpers from arch to arch, a splitter, flared arches, a tall wing on
two broad feet, a visor over the rear window. "sport": the tuner's street kit, smooth painted bumpers with fine lamellae, plain skirts, a low
lip on the boot. This car has no LampMesh, so its openings hold bars and a radiator, not honeycomb.
"""
import math, os, sys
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
K = ct.Kit(C, car)
R_LI, R_ML, R_MB, R_MT = C.R_LI, C.R_ML, C.R_MB, C.R_MT
X_PIPE, Z_PIPE = .505, .275


# ---- front ------------------------------------------------------------------------------------------------------------------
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
        K.intake(P, big, .040, .085, K.flat_x, bars=(.36, .70), thick=.07, strips=16)
        K.both(P, lambda Q: K.intake(Q, skin.left(duct), .022, .070, skin.along, core=False, strips=6))
        K.cavity(P, big, .100, BACK)
        K.cavity(P, duct, .084, BACK)
    cols = list(range(0, CI["SE"] + 1))
    out = lambda c: lerp(.058, .012, sm(c / CI["SE"]) ** 1.4)
    K.blade(P, cols, out, .150, .162, lambda c: -.060)
    g = Geo()
    for s in (1, -1):                                            # the stays
        a, b = K.side(CI["F1"] - 1, .158, .040, s), K.side(CI["F1"] - 1, .385, -.020, s)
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
        K.intake(P, low, .014, .060, K.flat_x, bars=(.18, .39, .60, .81), thick=.09, strips=12)
        K.both(P, lambda Q: K.intake(Q, skin.left(duct), .012, .055, skin.along, bars=(.5,), thick=.12, core=False, strips=4))
        K.cavity(P, low, .074, BACK)
        K.cavity(P, duct, .069, BACK)
    C.number_plate(P, C.nose(0) - .008, .440, -1)
    P.build("body_panel_bumper_front", h)
    empty("Without_lip", (0, 0, 0), h)


@part("bumper_front-painted")
def bumper_front_painted(h):
    K.repaint("body_panel_bumper_front", keep=lambda c: abs(c.x) < .53 and .235 < c.z < .345).build("body_panel_bumper_front", h)


@part("bumper_rear-painted")
def bumper_rear_painted(h):
    K.repaint("body_panel_bumper_rear").build("body_panel_bumper_rear", h)


@part("lip-sport")
def lip_sport(h):
    """A black blade under the stock bumper."""
    P = Part()
    cols = list(range(0, CI["LE"]))
    stock = lambda c: -float(np.interp(S._colpos[c], S.AT["lo"].x, S.AT["lo"].y))
    K.blade(P, cols, lambda c: lerp(stock(c) + .085, stock(c) + .030, sm(c / CI["LE"])), .198, .212, lambda c: stock(c) - .030)
    P.build("body_panel_bumper_front_lip", h)


@part("grille-dark")
def grille_dark(h):
    """The stock grille with its chrome blacked out."""
    P = K.repaint("body_panel_grille", "Bright", "Gloss")
    P.build("body_panel_grille", h)


@part("bonnet-vented")
def bonnet_vented(h):
    """Its openings lie between the creases."""
    K.vented_bonnet(h, 8, 12, 2, 4, 5)


# ---- sides ------------------------------------------------------------------------------------------------------------------
@part("skirts-sport")
def skirts_sport(h):
    K.skirts(h, [(.298, -.034), (.293, -.004), (.262, .006), (.222, .014), (.192, .012)], [(.184, .017), (.174, .016), (.172, -.080)], .004)


@part("skirts-circuit")
def skirts_circuit(h):
    K.skirts(h, [(.298, -.034), (.293, .002), (.268, .010), (.226, .016), (.196, .024)], [(.186, .040), (.176, .040), (.172, -.080)], .010)


@part("fenders-circuit")
def fenders_circuit(h):
    """They stay clear of the rear door's edge."""
    K.flares(h, [("front", S.AXF, 39, 198, lambda a: lerp(.080, .135, sm((a - 70) / 90))), ("rear", S.AXR, -18, 141, lambda a: lerp(.034, .110, sm((a - 45) / 50)))])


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
        st, L = K.intake(P, cells, .018, .080, K.flat_x, core=False, strips=12, go=-BACK)
        lo, hi = L[:, 1].min(), L[:, 1].max()
        g = Geo()
        for x in (-.24, -.12, 0, .12, .24):
            y = st.lift(np.array((x, .5 * (lo + hi))))[0].y
            g.poly([(x - .004, y - .078, lo), (x - .004, y - .006, lo), (x - .004, y - .030, hi), (x - .004, y - .078, hi)], "Trim", (-1, 0, 0))
            g.poly([(x + .004, y - .078, lo), (x + .004, y - .006, lo), (x + .004, y - .030, hi), (x + .004, y - .078, hi)], "Trim", (1, 0, 0))
            g.grid([[(x - .004, y - .006, lo), (x + .004, y - .006, lo)], [(x - .004, y - .030, hi), (x + .004, y - .030, hi)]], "Trim", (0, 1, .2), smooth=False)
        P.geo(g)
        K.cavity(P, cells, .094, -BACK)
    rear_bumper(h, [(LIP_Z, .002), (.200, -.026), (.30, -.040), (.40, -.030), (.430, -.004)],
                [(LIP_Z, .022), (.200, .012), (.30, .006), (.42, .003), (.50, .001)], .188, .030, fins)


@part("bumper_rear-sport")
def bumper_rear_sport(h):
    """Painted and plain, one soft fall to a small lip."""
    rear_bumper(h, [(LIP_Z, -.022), (.195, -.036), (.30, -.026), (.40, -.012), (.430, -.004)],
                [(LIP_Z, .014), (.195, .006), (.30, .005), (.42, .003), (.50, .001)], .205, .024, None)


@part("spoiler-lip")
def spoiler_lip(h):
    g = Geo()
    K.lid_lip(g, lambda x: (S.TAIL_Y(x), S.TAIL_Z(x)), .042)
    g.shade(45)
    Part().geo(g).build("body_panel_boot_spoiler", h)


@part("spoiler-circuit")
def spoiler_circuit(h):
    """The tall wing: a blade across the whole car between two broad, leaning feet, a black lip on the lid's edge under it."""
    g = Geo()
    K.lid_lip(g, lambda x: (S.TAIL_Y(x), S.TAIL_Z(x)), .022, half=.50, depth=.090, mat="Trim")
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
