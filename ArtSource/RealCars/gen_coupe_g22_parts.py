"""
Tuning parts of coupe-g22 (cartuning.py says how a part works):

  blender -b --python gen_coupe_g22_parts.py -- ../../Assets/_Game/Art/RealCars/coupe-g22/parts [<id> ...]

The stock car already wears the sports look, so the set is "circuit", the track car: one black mouth across the whole front with a deep honeycomb in
each end, a splitter with upturned ends, two flicks at each corner, flared arches, four pipes round a big finned diffuser, a low wing on two
raked feet; besides it some single parts. The stock bumpers already run from arch to arch, so the new ones are cut from the same cells; the
grille is a panel of its own and stays with every front bumper.
"""
import math, os, sys
import numpy as np
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import carfit as fit
import carskin as sk
import cartuning as ct
from cartuning import Geo, Part, Reshaped, empty, lerp, part, pipes, sm, stations
ARGS = sys.argv[sys.argv.index("--") + 1:]
OUT = os.path.abspath(ARGS[0])
C, car = ct.borrow("gen_coupe_g22", OUT)
from gen_coupe_g22 import CI, F, NX, RI, S, T, ZONES, across, behind, box_in, diffuser, fin, outline, skin, slab, slats, tail
cell, left, seat, along = skin.cell, skin.left, skin.seat, skin.along
K = ct.Kit(C, car)
R_LI, R_ML, R_MB, R_MT, R_BT, R_BI = (RI[k] for k in ("li", "ml", "mb", "mt", "bt", "bi"))
SN, ST, SY = S.s_nose, S.s_tail, S.s_y
FRONT, REAR = ZONES["bumper_front"], ZONES["bumper_rear"]
GRILLE = ZONES["grille"]


# ---- shapes -----------------------------------------------------------------------------------------------------------------
def panel(P, zone, holes, mat, gone=()):
    """A bumper cut from its stock cells, 'holes' left open and closed again from behind."""
    with skin.holes(set(holes) | set(gone)):
        skin.skin_part(P, [fi for fi in zone if fi not in set(holes)], mat, back="PanelCavity", wall_mat="LampDark", flange=.010 if zone is FRONT else .014)


def shelf(g, line, mat="Gloss", thick=.007):
    """A plate along the body: line [(root point, outer point)...]."""
    up = Vector((0, 0, thick))
    a, b = [p for p, _q in line], [q for _p, q in line]
    g.grid([a, b], mat, (0, 0, 1), smooth=False)
    g.grid([[p - up for p in a], [q - up for q in b]], mat, (0, 0, -1), smooth=False)
    out = sum((q - p for p, q in line), Vector())
    g.grid([b, [q - up for q in b]], mat, out, smooth=False)
    for i, j in ((0, 1), (-1, -2)):
        g.poly([a[i], b[i], b[i] - up, a[i] - up], mat, a[i] - a[j])


def splitter(P, last, reach, z0, z1, root=-.085, tip=None):
    """The black blade under a front bumper, from arch to arch. tip(column): how much its edge turns up."""
    tip = tip or (lambda c: 0.0)
    row = [(c, -1) for c in range(last, 0, -1)] + [(c, 1) for c in range(0, last + 1)]

    def at(c, sx, out, z):
        p = K.side(c, .44, out, sx)
        return Vector((p.x, p.y, z))
    g = Geo()
    # (its root lies above the bumper's own foot, inside it: no slit is seen between the two)
    rows = [[at(c, s, root(c) if callable(root) else root, .172) for c, s in row], [at(c, s, reach(c) - .012, z1 + .55 * tip(c)) for c, s in row], [at(c, s, reach(c) - .002, z1 + tip(c)) for c, s in row],
            [at(c, s, reach(c), z1 - .006 + tip(c)) for c, s in row], [at(c, s, reach(c) - .004, z0) for c, s in row], [at(c, s, -.10, z0) for c, s in row]]
    g.grid(rows[:3], "Gloss", (0, 0, 1), smooth=False)
    g.grid(rows[2:5], "Gloss", lambda c: Vector((c.x * .6, -1, 0)), smooth=False)
    g.grid(rows[4:], "LampDark", (0, 0, -1), smooth=False)
    for e, d in ((0, -1), (-1, 1)):
        g.poly([r[e] for r in rows], "Gloss", (d * .3, 1, 0))
    P.geo(g)


# ---- front ------------------------------------------------------------------------------------------------------------------
def front_paint(fi):
    return "TrimGrey" if cell(fi)[0] < R_LI else "CarPaint"


def bulge(prof, c0, c1, c2, c3):
    """move(): the skin further out by prof [(z, out)...], between columns c0..c3, all of it from c1 to c2."""
    zs, os_ = zip(*prof)

    def move(r, c, p):
        k = sm((c - c0) / (c1 - c0)) * (1 - sm((c - c2) / (c3 - c2)))
        if k <= 0 or r >= R_BI:
            return None
        _o, n = ct.off_outline(skin, c, p)
        return p + n * (k * float(np.interp(p.z, zs, os_)))
    return move


@part("bumper_front-circuit")
def bumper_front_circuit(h):
    """One black mouth right across under the grille, higher at the corners, a deep honeycomb in each end; flicks and a splitter."""
    hole = C.mouth
    with Reshaped(skin, bulge([(.17, .016), (.24, .020), (.36, .014), (.50, .004), (.55, 0)], C.C_GR, CI["F2"] + 1, CI["FC"], CI["A0"])):
        P = Part()
        panel(P, FRONT, hole, front_paint, GRILLE)
        st = seat(GRILLE, C.whole)
        L, tags = outline(st, *across(C.HEX, SN))
        st.opening(P, L, tags, "CarPaint", depth=.014)
        st = seat(hole, C.whole)
        far = SY(-2.045)
        x_ = lambda x: SN(x) if x < .85 else far
        L, tags = outline(st, *across([(0, .203, 0), (.640, .203, .03), (.780, .214, .04), (.853, .262, .03), (.8531, .455, .035), (.790, .498, .025), (.690, .432, .05), (.590, .345, .05),
                                       (.450, .3085, .04), (0, .3085, 0)], x_))
        st.opening(P, L, tags, lambda q: "TrimGrey" if q[1] < .23 and abs(q[0]) < SN(.50) else "CarPaint", depth=.018)
        box_in(st, P, L, .066, n=24)
        mid = np.array([(-SN(.560), .206), (SN(.560), .206), (SN(.560), .306), (-SN(.560), .306)])
        st.ladder(P, mid, 18, 2, "LampMesh", lambda q, e, x, f: -.036, close=False, face_uv=C.ATLAS.mesh_uv)

        for sx in (1, -1):                                       # the ends: a deep honeycomb behind a thick dark edge
            rim_ = np.array([(p.x, p.y) for p in sk.round_poly([Vector((sx * SN(x), z)) for x, z in ((.590, .222), (.780, .232), (.838, .280), (.838, .440), (.790, .478), (.690, .414), (.590, .332))], [.004, .03, .03, .03, .02, .05, .004], 4)])
            if sk.area2(rim_) < 0:
                rim_ = rim_[::-1]
            st.ring(P, [(rim_, -.030), (st.inset(rim_, .0015), -.0120), (st.inset(rim_, .0100), -.0140), (st.inset(rim_, .0150), -.036)], "Trim")
            st.ladder(P, st.inset(rim_, .0145), 6, 4, "LampMesh", lambda q, e, x, f: -.034, close=False, exact=True, face_uv=C.ATLAS.mesh_uv)
        behind(P, hole, .070)
    fit.absorb(P, C.LIP_F)
    lip = CI["A0"]
    splitter(P, lip, lambda c: lerp(.030, .034, sm(c / lip)), .132, .146, tip=lambda c: .085 * sm((c - CI["F2"]) / (CI["LE"] - CI["F2"])) ** 1.6)
    g = Geo()
    for s in (1, -1):
        for z, c0 in ((.500, 11.6), (.566, 11.6)):               # the flicks, behind the opening
            line = []
            for t in np.linspace(0, 1, 6):
                c = lerp(c0, CI["A0"] - .35, t)
                zz = z + .034 * t ** 1.5
                line.append((K.side(c, zz, -.024, s), K.side(c, zz + .010, lerp(.004, .046, sm(t * 1.3)), s)))
            shelf(g, line)
    P.geo(g)
    C.one_sheet(P)
    P.build("body_panel_bumper_front", h)
    empty("Without_lip", (0, 0, 0), h)


@part("lip-sport")
def lip_sport(h):
    """A gloss black splitter under the stock bumper."""
    P = Part()
    e = CI["A0"]
    splitter(P, e, lambda c: lerp(.012, -.004, sm(c / e)), .142, .160, tip=lambda c: .010 * sm(c / e) + .018 * sm((c - CI["FG"]) / 3) * (1 - sm((c - CI["FC"]) / 3)))
    P.build("body_panel_bumper_front_lip", h)


@part("grille-dark")
def grille_dark(h):
    """The frame blacked out; the shield stays bright."""
    K.repaint("body_panel_grille", "ChromeDark", "Gloss", keep=lambda c: abs(c.x) < .072 and .485 < c.z < .590).build("body_panel_grille", h)


@part("bonnet-vented")
def bonnet_vented(h):
    K.vented_bonnet(h, 6, 10, 4, 7, 5)


@part("mirrors-dark")
def mirrors_dark(h):
    """The stock mirrors with gloss black caps."""
    for s in "LR":
        P = car.panel("body_panel_mirror_" + s)
        for i, m in enumerate(P.mat):
            if m == "CarPaint":
                P.mat[i], P.keep_uv[i] = "Trim_Atlas", [Part.swatch("Gloss")] * len(P.f[i])
        P.build("body_panel_mirror_" + s, h)


# ---- sides ------------------------------------------------------------------------------------------------------------------
@part("skirts-sport")
def skirts_sport(h):
    K.skirts(h, [(.238, -.046), (.232, -.026), (.212, -.018), (.186, -.012), (.166, -.012)], [(.160, .004), (.148, .004), (.146, -.090)], .004)


@part("skirts-circuit")
def skirts_circuit(h):
    """Wider toward the rear wheel, a black blade under it that ends in an upright winglet."""
    K.skirts(h, [(.238, -.046), (.232, -.020), (.212, -.008), (.186, .000), (.164, .004)], [(.154, .030), (.142, .030), (.140, -.090)], .010)
    g = Geo()
    c1 = CI["B0"]
    for s in (1, -1):
        p = K.side(c1 - 1.6, .145, .034, s)
        y1 = K.side(c1, .145, 0, s).y
        fin(g, p.x, [(p.y, .143), (y1 - .012, .143), (y1 - .012, .250), (y1 - .040, .250)], half=.004)
    Part().geo(g).build("body_skirt_blades", h)


@part("fenders-circuit")
def fenders_circuit(h):
    """Flares that begin over the bumpers' ends and stay clear of the lamps."""
    K.flares(h, [("front", S.AXF, 47, 196, lambda a: lerp(.040, .100, sm((a - 62) / 60))), ("rear", S.AXR, -14, 134, lambda a: lerp(.050, .110, sm((a - 5) / 50)))])


# ---- rear -------------------------------------------------------------------------------------------------------------------
def rear_paint(fi):
    r, c = cell(fi)[:2]
    return "TrimGrey" if r < R_LI + 1 else "CarPaint"


@part("bumper_rear-circuit")
def bumper_rear_circuit(h):
    """A deeper black part with four round pipes and a big finned diffuser that stands out behind the car."""
    hole = C.rear_hole
    P = Part()
    panel(P, REAR, hole + C.pocket, rear_paint)
    st = C.rear_insert(P, hole, [(0, .2745, 0), (.800, .2755, .004), (.806, .2850, .010), (.750, .3360, .05), (.690, .4460, .04), (.560, .466, .05), (.300, .452, .05), (0, .452, 0)], .022, "Gloss")
    for s in (1, -1):
        slab(st, P, [(s * C.ST_(x), z) for x, z in ((.500, .404), (.665, .400), (.655, .420), (.515, .424))], [.003] * 4, "LensRed", -.008, -.024, 6, 1)
    behind(P, hole + C.pocket, .042)
    g = Geo()
    diffuser(g, .372, (.380, .020), (.168, -.004), (-.360, -.215, -.072, .072, .215, .360), .026)
    for s in (1, -1):                                            # the blade under the pipes, out to the corner
        line = [(Vector((s * x, tail(x) - .070, z)), Vector((s * x, tail(x) + o, z))) for x, z, o in ((.372, .180, .012), (.500, .182, .010), (.620, .188, .008), (.720, .198, .002), (.790, .212, -.010))]
        shelf(g, line)
    P.geo(g)
    C.outlets(P)
    fit.absorb(P, C.LIP_R)
    C.one_sheet(P)
    P.build("body_panel_bumper_rear", h)
    pipes(h, [(s * x, tail(x) + .016, .290, .047, .16) for x in (.455, .575) for s in (1, -1)])
    empty("Without_exhaust", (0, 0, 0), h)


@part("exhaust-quad")
def exhaust_quad(h):
    """Two round pipes a side in place of the framed tips."""
    pipes(h, [(s * x, tail(x) + .010, .276, .042, .17) for x in (.545, .652) for s in (1, -1)])


@part("exhaust-cannon")
def exhaust_cannon(h):
    pipes(h, [(s * .600, tail(.600) + .026, .282, .058, .19) for s in (1, -1)])


def lid_blade(g, rise, half, depth):
    """A black lip on the lid's edge; it stays a hair above the lid out to its ends, so they are not cut ragged by it."""
    rows = []
    for x in stations(half, 25):
        up = max(0.0, 1 - (abs(x) / half) ** 5)
        yt = S.TAIL_Y(x)
        line = [Vector((x, y, car.height(x, min(y, yt - .006)) + (-.004 if k == 0 else .0035) + rise * k ** 2 * up)) for k, y in ((k, yt - depth * (.45 + .55 * up) * (1 - k)) for k in (0, .12, .40, .70, 1))]
        line[-1].y += .008 * up
        rows.append(line + [line[-1] + Vector((0, .004, -.006)), Vector((x, yt + .003, S.TAIL_Z(x) - .016))])
    g.grid([r[:5] for r in rows], "Gloss", (0, -.2, 1))
    g.grid([r[4:6] for r in rows], "Gloss", (0, 1, .6), smooth=False)
    g.grid([r[5:] for r in rows], "Gloss", (0, 1, 0))
    for r, d in ((rows[0], -1), (rows[-1], 1)):
        g.poly(r, "Gloss", (d, 0, 0))


@part("spoiler-lip")
def spoiler_lip(h):
    """A black lip along the lid's edge."""
    g = Geo()
    lid_blade(g, .034, .625, .110)
    g.shade(45)
    Part().geo(g).build("body_panel_boot_spoiler", h)


@part("spoiler-circuit")
def spoiler_circuit(h):
    """A low black wing on two raked feet, its ends turned down into slanting plates; a small lip on the lid under it."""
    g = Geo()
    lid_blade(g, .012, .610, .070)
    foil = [(0, .000), (.010, .010), (.055, .020), (.120, .024), (.195, .040), (.199, .033), (.120, .006), (.040, -.006)]
    x1, y0, z0 = .700, 2.105, 1.160
    drop = lambda x: -.026 * (abs(x) / x1) ** 3
    fwd = lambda x: -.050 * (abs(x) / x1) ** 2.4
    secs = [[Vector((x, y0 + a + fwd(x), z0 + b + drop(x))) for a, b in foil] for x in np.linspace(-x1, x1, 15)]
    for a, b in zip(secs, secs[1:]):
        g.grid([a[:6], b[:6]], "Gloss", (0, -.1, 1))
        g.grid([a[5:] + a[:1], b[5:] + b[:1]], "Gloss", (0, .2, -1))
    for s in (1, -1):
        y, z = y0 + fwd(x1), z0 + drop(x1)
        fin(g, s * x1, [(y - .030, z - .070), (y + .120, z - .062), (y + .212, z + .046), (y + .050, z + .030)], half=.006)
        x = s * .335                                             # a foot: from the lid up and back, then over the blade's nose
        zl = lambda yy: car.height(x, min(yy, 2.31)) - .006
        fin(g, x, [(2.020, zl(2.020)), (2.175, zl(2.175)), (2.215, z0 + .012), (2.250, z0 + .034), (2.140, z0 + .044), (2.085, z0 + .030)], half=.009)
    g.shade(38)
    Part().geo(g).build("body_panel_boot_spoiler", h)


ct.export(car, OUT, ARGS[1:])
