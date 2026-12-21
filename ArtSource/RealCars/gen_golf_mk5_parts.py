"""
Tuning parts of golf-mk5 (cartuning.py says how a part works):

  blender -b --python gen_golf_mk5_parts.py -- ../../Assets/_Game/Art/RealCars/golf-mk5/parts [<id> ...]

"circuit": the wide show car's look, one mouth right across the nose under a slim grille, swollen arches, four pipes in a dark slot at the
back, a long roof wing. "sport": the street kit's lip, sills and bonnet. The stock bumpers run from arch to arch already.
"""
import os, sys
import numpy as np
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import cartuning as ct
from cartuning import BACK, Geo, Part, Reshaped, empty, foot, lerp, part, pipes, punched, sm
ARGS = sys.argv[sys.argv.index("--") + 1:]
OUT = os.path.abspath(ARGS[0])
C, car = ct.borrow("gen_golf_mk5", OUT)
from gen_golf_mk5 import CI, F, LAST, NX, S, T, skin
cell = skin.cell
K = ct.Kit(C, car)
R_LI, R_ML, R_MT, R_BT = C.R_LI, C.R_ML, C.R_MT, C.R_BT


# ---- front ------------------------------------------------------------------------------------------------------------------
@part("bumper_front-circuit")
def bumper_front_circuit(h):
    """The shield is gone: a painted band between a slim grille and one wide meshed mouth."""
    GZ = skin.zones["grille"]
    slim = [fi for fi in GZ if cell(fi)[0] >= R_BT]
    ZF = list(skin.zones["bumper_front"]) + [fi for fi in GZ if cell(fi)[0] < R_BT]
    move = K.lowered(CI["A0"], CI["F4"], R_MT, [(0, .034), (.13, .006), (.35, 0), (1, 0)], [(0, .034), (.13, .018), (.5, .008), (1, 0)], .150, .036)
    with Reshaped(skin, move):
        big = {fi for fi in ZF if R_ML <= cell(fi)[0] < R_MT - 1 and cell(fi)[1] < CI["F3"]}
        P = Part()
        punched(skin, P, ZF, big, mat="CarPaint", flange=.010, wall_mat="LampDark")
        foot(skin, P, CI["A0"] - 1, CI["A0"])
        K.intake(P, big, lambda q: .070 if q[1] > .33 else .034, .090, C.whole, strips=18, mesh=.018, mesh_uv=C.mesh_uv)
        K.cavity(P, big, .104, BACK)
    cols = list(range(0, CI["F4"] + 1))
    K.blade(P, cols, lambda c: lerp(.030, .004, sm(c / CI["F4"])), .132, .146, lambda c: -.060)
    P.build("body_panel_bumper_front", h)
    G = Part()
    skin.recess(G, slim, .034, "GrilleDark", "LampDark", BACK, inset=.004)
    for fi in slim:
        vs = F[fi][0]
        G.face([G.vert(skin.V[v] + BACK * .014) for v in vs], "LampMesh", [skin.CN[(fi, v)] for v in vs], True, C.mesh_uv([(skin.V[v].x, skin.V[v].z) for v in vs]))
    K.cavity(G, slim, .037, BACK)
    g = Geo()                                                    # the red line along its foot
    path = C.both_row(lambda c, s: C.pt(R_BT, c, .12, .002, s), 0, CI["F1"])
    path[0].x += .006
    path[-1].x -= .006
    g.shade(30, g.sweep(path, [(-.010, -.0045), (.0020, -.0035), (.0020, .0035), (-.010, .0045)], "RedLine", up=(0, 0, 1)))
    G.geo(g)
    G.build("body_panel_grille", h)
    empty("Without_lip", (0, 0, 0), h)
    empty("Without_grille", (0, 0, 0), h)


@part("bumper_front-painted")
def bumper_front_painted(h):
    K.repaint("body_panel_bumper_front", keep=lambda c: c.z > .29).build("body_panel_bumper_front", h)


@part("lip-sport")
def lip_sport(h):
    P = Part()
    K.blade(P, list(range(0, CI["LE"])), lambda c: lerp(.024, -.004, sm(c / CI["LE"])), .150, .166, lambda c: -.090)
    P.build("body_panel_bumper_front_lip", h)


@part("grille-dark")
def grille_dark(h):
    K.repaint("body_panel_grille", "RedLine", "Gloss").build("body_panel_grille", h)


@part("bonnet-vented")
def bonnet_vented(h):
    K.vented_bonnet(h, 13, 18, 3, 6, 5)


# ---- sides ------------------------------------------------------------------------------------------------------------------
@part("skirts-sport")
def skirts_sport(h):
    K.skirts(h, [(.296, -.040), (.290, -.006), (.262, .004), (.222, .012), (.190, .010)], [(.182, .015), (.172, .014), (.170, -.080)], .004)


@part("skirts-circuit")
def skirts_circuit(h):
    K.skirts(h, [(.296, -.040), (.290, .000), (.265, .012), (.222, .022), (.182, .030)], [(.172, .044), (.160, .044), (.156, -.080)], .010)


@part("fenders-circuit")
def fenders_circuit(h):
    """Swollen arches down to the bumpers' upper edges."""
    K.flares(h, [("front", S.AXF, 57, 198, lambda a: lerp(.085, .130, sm((a - 70) / 90))), ("rear", S.AXR, -18, 121, lambda a: lerp(.044, .115, sm((a - 45) / 50)))],
             (.0230, .0265, .0250, .0190, .0015))


# ---- rear -------------------------------------------------------------------------------------------------------------------
@part("bumper_rear-circuit")
def bumper_rear_circuit(h):
    """Painted to its foot; a dark slot from side to side with two pipes at each end, the number plate over it."""
    ZR = skin.zones["bumper_rear"]
    move = K.lowered(CI["B1"], CI["RC"], R_MT - 1, [(0, .060), (.14, .016), (.4, .0), (1, 0)], [(0, .040), (.14, .014), (.5, .006), (1, 0)], .168, .032)
    with Reshaped(skin, move):
        plate = {fi for fi in ZR if R_MT - 1 <= cell(fi)[0] < R_MT + 2 and cell(fi)[1] >= CI["R2"] + 2}
        slot = {fi for fi in ZR if R_ML <= cell(fi)[0] < R_MT - 2 and cell(fi)[1] >= CI["RC"]}
        P = Part()
        punched(skin, P, ZR, plate | slot, mat="CarPaint", wall_mat="LampDark", back_at=.024)
        foot(skin, P, CI["B1"] + 1, CI["B1"])
        st, L = K.intake(P, slot, .040, .110, C.whole, core=False, strips=16, go=-BACK, mesh=.040, mesh_uv=C.mesh_uv)
        K.cavity(P, slot, .124, -BACK)
        skin.recess(P, list(plate), .022, "CarPaint", "CarPaint", -BACK)
        zp = .5 * (L[:, 1].min() + L[:, 1].max())
    yp = C.tail(0) - .022
    g = Geo()
    g.box((-.264, yp - .004, .497), (.264, yp + .0040, .617), "LampDark")
    xs = np.linspace(-.40, .40, 9)                                # under it a dark bar bent with the foot, short fins standing in it
    g.sweep([Vector((x, C.tail(x) - .040, .163)) for x in xs], [(-.060, -.006), (.016, -.006), (.020, .010), (-.060, .012)], "TrimGrey", up=(0, 0, 1))
    for x in xs[1:-1]:
        g.box((x - .004, C.tail(x) - .110, .134), (x + .004, C.tail(x) - .024, .160), "Trim")
    P.geo(g)
    ct.cg.picture(P, "plate", [(.260, yp + .0046, .501), (-.260, yp + .0046, .501), (-.260, yp + .0046, .613), (.260, yp + .0046, .613)])
    P.build("body_panel_bumper_rear", h)
    pipes(h, [(s * x, C.tail(x) + .012, zp, .040, .150) for s in (1, -1) for x in (.360, .446)])
    empty("Without_exhaust", (0, 0, 0), h)


@part("bumper_rear-painted")
def bumper_rear_painted(h):
    K.repaint("body_panel_bumper_rear").build("body_panel_bumper_rear", h)


@part("exhaust-cannon")
def exhaust_cannon(h):
    pipes(h, [(.510, C.PY + .030, .270, .052, .210)])


@part("spoiler-none")
def spoiler_none(h):
    empty("body_panel_boot_spoiler", (0, 0, 0), h)


@part("spoiler-circuit")
def spoiler_circuit(h):
    """The roof carried on over the rear window, a second blade over its end between two plates."""
    g = Geo()
    t0, t1 = T[CI["B1"] - NX], T[C.C_GL - NX]
    secs = []
    for i in range(NX + 1):
        a, b, k = t0[i], t1[i], i / NX
        ln, e = .285 - .045 * k ** 3, k ** 6
        up = [a + Vector((0, .006, .0015)), a + Vector((0, ln * .30, -.004)), a + Vector((0, ln * .65, -.006)), a + Vector((0, ln * .90, .004)), a + Vector((0, ln, .012))]
        low = [a + Vector((0, ln + .002, .004)), a + Vector((0, ln * .90, -.024 - .010 * e)), a + Vector((0, ln * .60, -.044 - .012 * e)), b + (b - a).normalized() * -.004 + Vector((0, .006, .003))]
        secs.append((up, low))
    foil = [(-.050, .0), (-.044, .008), (-.010, .014), (.045, .022), (.049, .017), (.0, .001), (-.030, -.006)]
    for s in (1, -1):
        m = lambda p: Vector((s * p.x, p.y, p.z))
        g.grid([[m(p) for p in u] for u, _l in secs], "CarPaint", (0, .1, 1))
        g.grid([[m(p) for p in [u[-1]] + l] for u, l in secs], "CarPaint", (0, .3, -1))
        u, l = secs[-1]
        g.poly([m(p) for p in u + l], "CarPaint", (s, 0, 0))
        rows = []                                                # the second blade
        for i in range(NX):
            q = secs[i][0][-1]
            rows.append([m(q + Vector((0, a, .042 + b))) for a, b in foil])
        for i in range(len(rows) - 1):                           # strip by strip: it bends, so each has a middle of its own
            mid = (secs[i][0][-1] + secs[i + 1][0][-1]) * .5
            g.grid([rows[i] + rows[i][:1], rows[i + 1] + rows[i + 1][:1]], "Gloss", lambda c, m=mid: Vector((0, c.y - m.y, (c.z - m.z - .050) * 6)))
        q = secs[NX - 1][0][-1]                                  # the plate at its end
        out = [(-.135, -.052), (-.070, -.060), (.060, -.012), (.066, .072), (-.058, .058), (-.150, -.020)]
        for x, d in ((q.x - .001, -1), (q.x + .007, 1)):
            g.poly([(s * x, q.y + a, q.z + b) for a, b in out], "Gloss", (s * d, 0, 0))
        ring = out + out[:1]
        g.grid([[(s * x, q.y + a, q.z + b) for a, b in ring] for x in (q.x - .001, q.x + .007)], "Gloss", lambda c, q=q: Vector((0, c.y - q.y + .03, (c.z - q.z) * 2)), smooth=False)
    g.shade(40)
    Part().geo(g).build("body_panel_boot_spoiler", h)


ct.export(car, OUT, ARGS[1:])
