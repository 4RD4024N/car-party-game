"""
Tuning parts of the S13 coupe, cut from the car's own grid (cartuning.py says how a part works):

  blender -b --python gen_s13_parts.py -- <folder for the .fbx files> [<id> ...]
"""
import math, os, sys
import numpy as np
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import carfit as fit
import cartuning as ct
from cartuning import CREASE_Z, LIP_Z, Geo, Part, Reshaped, aero, box_picture, empty, foot, lerp, mouth, over_wing, part, pipes, punched, sm, stations
ARGS = sys.argv[sys.argv.index("--") + 1:]
OUT = os.path.abspath(ARGS[0])
C, car = ct.borrow("gen_s13_coupe", OUT)
from gen_s13_coupe import CI, F, S, T, pt, skin
height, cell = car.height, skin.cell


def side(c, z, out=0.0, sx=1):
    return ct.on_outline(skin, c, z, out, sx)


# ---- front ----------------------------------------------------------------------------------------------------------------
@part("bonnet-vented")
def bonnet_vented(h):
    """The stock bonnet with a louvred opening each side of the engine."""
    R0, R1, I0, I1 = 6, 10, 2, 5                                  # the shell's rows and columns the opening takes
    cells = skin.zones["bonnet"]
    vent = {fi for fi in cells if F[fi][1] == "top" and R0 <= F[fi][2] < R1 and I0 <= F[fi][3] < I1}
    P = Part()
    with skin.holes(vent):
        skin.skin_part(P, [fi for fi in cells if fi not in vent], C.paint, back="PanelCavity")
    for sx in (1, -1):
        skin.recess(P, [fi for fi in vent if F[fi][4] == sx], .030, "LampDark", "LampDark", Vector((0, 0, -1)))
    g = Geo()
    blades = 4
    for sx in (1, -1):
        for k in range(blades):
            path = []
            for i in range(I0, I1 + 1):                          # evenly spaced along the car, whatever the rows are
                y = lerp(T[R0][i].y, T[R1][i].y, (k + .50) / blades)
                a = next(r for r in range(R0, R1) if y <= T[r + 1][i].y)
                path.append(T[a][i].lerp(T[a + 1][i], (y - T[a][i].y) / (T[a + 1][i].y - T[a][i].y)))
            path = [Vector((sx * p.x, p.y, p.z)) for p in path][::sx]
            # leaning back: the front edge sunk, the rear edge just proud of the skin
            g.sweep(path, [(.017, -.0130), (.017, -.0165), (-.017, .0020), (-.017, .0065)], "Trim", up=(0, 0, 1))
    g.shade(40)
    P.geo(g)
    P.build("body_panel_bonnet", h)


@part("lip-street")
def lip_street(h):
    """A splitter under the front bumper, out to the bumper's furthest line."""
    cols = list(range(CI["SE"], 0, -1)), list(range(0, CI["SE"] + 1))
    row = [(c, -1) for c in cols[0]] + [(c, 1) for c in cols[1]]
    g = Geo()

    def at(c, sx, out, z):
        p = side(c, .46, out, sx)                                # (the outline at the bumper's widest)
        return Vector((p.x, p.y, z))
    inner = [pt(0, c, 0, .020, sx) for c, sx in row]
    rows = []
    for dz_in, out, z in ((.006, None, 0), (0, .006, .246), (0, .012, .240), (0, .010, .229), (-.010, None, 0)):
        rows.append([(inner[i] + Vector((0, 0, dz_in))) if out is None else at(c, sx, out - .030 * sm((c - CI["FE"]) / (CI["SE"] - CI["FE"])), z)
                     for i, (c, sx) in enumerate(row)])
    g.grid(rows[:2], "LampDark", (0, 0, 1))
    g.grid(rows[1:4], "Trim", lambda c: Vector((c.x * .6, -1, 0)), smooth=False)
    g.grid(rows[3:], "Trim", (0, 0, -1))
    for e, d in ((0, -1), (-1, 1)):
        g.poly([r[e] for r in rows], "Trim", (d, 1, 0))
    # small end plates
    for sx in (1, -1):
        c = CI["FD"]
        a, b = at(c, sx, .004, .229), at(CI["SE"] - 1, sx, -.010, .229)
        g.grid([[a, b], [a + Vector((0, 0, .075)), b + Vector((0, 0, .050))]], "Trim", (sx, -.3, 0), smooth=False)
        n = Vector((sx * .006, 0, 0))
        g.grid([[a - n, b - n], [a - n + Vector((0, 0, .075)), b - n + Vector((0, 0, .050))]], "Trim", (-sx, .3, 0), smooth=False)
        g.grid([[a + Vector((0, 0, .075)), b + Vector((0, 0, .050))], [a - n + Vector((0, 0, .075)), b - n + Vector((0, 0, .050))]], "Trim", (0, 0, 1), smooth=False)
        g.grid([[a, a + Vector((0, 0, .075))], [a - n, a - n + Vector((0, 0, .075))]], "Trim", (0, -1, 0), smooth=False)
    Part().geo(g).build("body_panel_bumper_front_lip", h)


# ---- sides ----------------------------------------------------------------------------------------------------------------
@part("bumper_front-street")
def bumper_front_street(h):
    """A deep drift bumper: one wide mouth with the intercooler in it, a meshed duct each side. Below the lamps it goes on over the
    front wing to the wheel arch, and its foot flares out all round."""
    ZF = list(skin.zones["bumper_front"]) + over_wing(skin, CI["SE"], CI["A0"])
    move = aero(skin, CI["SE"], CI["A0"], CI["FC"],
                [(LIP_Z, .030), (CREASE_Z, .004), (.30, -.004), (.40, -.020), (.436, 0.0)],
                [(LIP_Z, .046), (CREASE_Z, .018), (.30, .010), (.40, .003), (.424, 0.0)])
    with Reshaped(skin, move):
        turn = {fi for fi in ZF if C.R_MB <= cell(fi)[0] < C.R_MT and CI["F2"] <= cell(fi)[1] < CI["FC"]}
        big = {fi for fi in ZF if C.R_LI <= cell(fi)[0] < C.R_MB and cell(fi)[1] < CI["F2"] - 1}
        duct = {fi for fi in ZF if C.R_LI + 1 <= cell(fi)[0] < C.R_ML and CI["F2"] <= cell(fi)[1] < CI["FE"]}
        P = Part()
        punched(skin, P, ZF, turn | big | duct, mat="CarPaint", flange=.010)
        foot(skin, P, CI["SE"], CI["A0"])
        st, L = mouth(skin, P, big, .034, .085, lambda v, fi: (skin.V[v].x, skin.V[v].z), C.BACK, strips=16)
        lo, hi = L[:, 1].min(), L[:, 1].max()
        half = np.abs(L[:, 0]).max()
        y = min(skin.V[v].y for fi in big for v in F[fi][0]) + .062
        g = Geo()                                                # the cooler's end tanks and a bar over it
        for s in (1, -1):
            x0, x1 = sorted((s * (half - .105), s * (half - .050)))
            g.rbox((x0, y - .012, lo + .022), (x1, y + .02, hi - .020), "Exhaust", .012, 1)
        y0 = max(st.lift(q)[0].y for q in L) + .006              # a dark box round it all, for what the curved walls leave open
        x1, z0, z1 = half + .012, lo - .012, hi + .012
        ring = [(-x1, z0), (x1, z0), (x1, z1), (-x1, z1), (-x1, z0)]
        g.grid([[(a, y0, b) for a, b in ring], [(a, y + .06, b) for a, b in ring]], "LampDark", lambda c: Vector((-c.x / x1, 0, -(c.z - .5 * (z0 + z1)) / (z1 - z0))), smooth=False)
        g.poly([(-x1, y + .058, z0), (x1, y + .058, z0), (x1, y + .058, z1), (-x1, y + .058, z1)], "LampDark", (0, -1, 0))
        P.geo(g)
        box_picture(P, "cooler", -(half - .100), half - .100, lo + .018, hi - .018, y, -1)
        Q = Part()
        mouth(skin, Q, skin.left(duct), .016, .075, skin.along, C.BACK, mesh=.016, strips=5, over=.008)
        C.turn_signal(Q)
        fit.absorb(P, Q)
        fit.absorb(P, fit.mirror(Part, Q))
        back = Part()                                            # the openings from behind
        for fi in big | duct | turn:
            d = .092 if fi in big else .080 if fi in duct else .036
            back.face([back.vert(skin.V[v] + C.BACK * d) for v in reversed(F[fi][0])], "PanelCavity")
        fit.absorb(P, back.coarse(.15))
        P.build("body_panel_bumper_front", h)
    empty("Without_lip", (0, 0, 0), h)


@part("skirts-street")
def skirts_street(h):
    """Painted skirts along the sills with a dark blade under them, swelling toward the rear wheel."""
    c0, c1 = CI["A1"], CI["B0"]
    g = Geo()
    cols = list(range(c0, c1 + 1))
    rows = []
    for z, out, end in ((.318, -.016, 0), (.306, .0035, 0), (.262, .014, .010), (.222, .020, .014), (.196, .016, .010), (.186, .020, .010), (.176, .018, .010), (.174, -.060, 0)):
        line = []
        for c in cols:
            t = (c - c0) / (c1 - c0)
            swell = end * sm(t) + (out if out < .004 else out * (.35 + .65 * sm(t / .12)) * (1 - .25 * sm((t - .94) / .06)))
            line.append(side(c, z, swell))
        rows.append(line)
    g.grid(rows[:5], "CarPaint", lambda c: Vector((1, 0, .2)))
    g.grid(rows[4:7], "Trim", (1, 0, 0), smooth=False)
    g.grid(rows[6:], "Trim", (0, 0, -1), smooth=False)
    for e, d in ((0, -1), (-1, 1)):
        g.poly([r[e] for r in rows[:5]] + [rows[-1][e]], "CarPaint", (0, d, 0))
        g.poly([rows[4][e], rows[5][e], rows[6][e], rows[7][e]], "Trim", (0, d, 0))
    g.shade(35)
    P = Part().geo(g)
    P.build("body_skirt_L", h)
    fit.mirror(Part, P).build("body_skirt_R", h)


# ---- rear -----------------------------------------------------------------------------------------------------------------
@part("spoiler-none")
def spoiler_none(h):
    empty("body_panel_boot_spoiler", (0, 0, 0), h)


@part("spoiler-ducktail")
def spoiler_ducktail(h):
    """The boot lid swept up into a lip."""
    g = Geo()
    xs = stations(.655, 17)
    rows = []
    for x in xs:
        k = abs(x) / .655
        up = 1 - k ** 7                                          # runs out into the lid at its ends
        yt = S.TAIL_Y(x)
        y0 = yt - .200
        line = []
        for y, rise in ((y0, -.004), (y0 + .05, .003), (y0 + .105, .020), (y0 + .155, .047), (yt + .004, .074)):
            base = height(x, min(y, yt - .004))
            line.append(Vector((x, y, base - .004 + (rise + .004) * up)))
        tip = line[-1]
        line.append(tip + Vector((0, .006 * up, -.007 * up)))
        line.append(Vector((x, yt + .006 * up - .002, S.TAIL_Z(x) - .016)))
        rows.append(line)
    look = lambda c: Vector((0, .25, 1)) if c.y < 2.04 and c.z > .9 else Vector((0, 1, .2))
    g.grid([r[:5] for r in rows], "CarPaint", (0, -.2, 1))
    g.grid([r[4:6] for r in rows], "CarPaint", (0, 1, .6), smooth=False)
    g.grid([r[5:] for r in rows], "CarPaint", (0, 1, 0))
    g.shade(45)
    Part().geo(g).build("body_panel_boot_spoiler", h)


@part("spoiler-gt")
def spoiler_gt(h):
    """A wing on two uprights."""
    g = Geo()
    cy, cz, chord, half = 1.985, 1.140, .230, .690
    foil = [(-.50, .000), (-.46, .042), (-.28, .078), (0, .075), (.30, .046), (.50, .010), (.50, -.006), (.20, -.020), (-.20, -.032), (-.44, -.026)]
    tilt = math.radians(8)
    sec = []
    for a, b in foil:
        a, b = a * chord, b * chord
        sec.append((a * math.cos(tilt) - b * math.sin(tilt), a * math.sin(tilt) + b * math.cos(tilt)))
    rows = [[Vector((x, cy + a, cz + b)) for a, b in sec + sec[:1]] for x in (-half, -.35, 0, .35, half)]
    for a, b in zip(rows, rows[1:]):
        g.grid([a, b], "CarPaint", lambda c: Vector((0, c.y - cy, (c.z - cz - .004) * 3)))
    for s in (1, -1):
        x0, x1 = sorted((s * half, s * (half + .008)))
        plate = [(-.135, -.075), (-.150, .030), (-.120, .060), (.125, .078), (.135, .060), (.120, -.060)]
        for x, d in ((x0, -1), (x1, 1)):
            g.poly([(x, cy + a, cz + b) for a, b in plate], "Trim", (d, 0, 0))
        ring = plate + plate[:1]
        g.grid([[(x0, cy + a, cz + b) for a, b in ring], [(x1, cy + a, cz + b) for a, b in ring]], "Trim",
               lambda c: Vector((0, c.y - cy, (c.z - cz) * 2)), smooth=False)
        u = s * .400
        yb, yf = cy + .020, cy - .105
        feet = [(yf - .030, height(u, yf - .030) - .006), (yb - .010, height(u, min(yb - .010, 2.02)) - .006)]
        post = [feet[0], (yf + .020, cz - .020), (yb + .025, cz - .012), feet[1]]
        for x, d in ((u - .006, -1), (u + .006, 1)):
            g.poly([(x, a, b) for a, b in post], "Trim", (d, 0, 0))
        ring = post + post[:1]
        mid = Vector((u, sum(a for a, _ in post) / 4, sum(b for _, b in post) / 4))
        g.grid([[(u - .006, a, b) for a, b in ring], [(u + .006, a, b) for a, b in ring]], "Trim", lambda c, m=mid: Vector((0, c.y - m.y, c.z - m.z)), smooth=False)
        g.rbox((u - .022, feet[0][0] - .012, feet[0][1] - .004), (u + .022, feet[1][0] + .012, feet[0][1] + .010), "Trim", .003, 1)
    g.shade(40)
    Part().geo(g).build("body_panel_boot_spoiler", h)


@part("bumper_rear-street")
def bumper_rear_street(h):
    """The same at the back: one level, flared foot from wheel arch to wheel arch, over the quarter panels, a window for the pipes on
    the left and a meshed outlet in each corner."""
    ZR = list(skin.zones["bumper_rear"]) + over_wing(skin, CI["SR"], CI["B1"])
    move = aero(skin, CI["SR"], CI["B1"], CI["RC"],
                [(LIP_Z, .002), (.196, -.018), (.30, -.030), (.40, -.032), (.445, -.020), (.49, 0.0)],     # tucked in under the bar
                [(LIP_Z, .024), (.196, .007), (.30, .003), (.42, .0005), (.47, 0.0)],
                foot_z=lambda c: lerp(.182, .214, sm((c - CI["RC"]) / (CI["R1"] - CI["RC"]))), flare=.026, proud=.006)
    with Reshaped(skin, move, creases=[(C.R_MB, CI["SR"], S.NC)]):
        plate = {fi for fi in ZR if C.R_LI + 1 <= cell(fi)[0] < C.R_ML and cell(fi)[1] >= CI["R1"]}      # on the tucked-in face, under the bar
        vent = {fi for fi in ZR if C.R_LI + 1 <= cell(fi)[0] < C.R_LI + 2 and CI["RC"] - 1 <= cell(fi)[1] < CI["RC"] + 1}
        pipe = {fi for fi in ZR if C.R_LI <= cell(fi)[0] < C.R_LI + 2 and CI["R2"] - 1 <= cell(fi)[1] < CI["R2"] + 1 and F[fi][4] > 0}
        P = Part()
        punched(skin, P, ZR, plate | vent | pipe, mat="CarPaint")
        foot(skin, P, CI["SR"], CI["B1"])
        skin.recess(P, list(plate), .026, "CarPaint", "CarPaint", -C.BACK)
        y = max(skin.V[v].y for fi in plate for v in F[fi][0])
        zs = [skin.V[v].z for fi in plate for v in F[fi][0]]
        z0 = .5 * (min(zs) + max(zs)) - .048
        g = Geo()
        g.box((-.165, y - .0255, z0), (.165, y - .0165, z0 + .096), "LensWhite")
        P.geo(g)
        ct.cg.picture(P, "plate", [(.165, y - .016, z0), (-.165, y - .016, z0), (-.165, y - .016, z0 + .096), (.165, y - .016, z0 + .096)])
        Q = Part()
        mouth(skin, Q, skin.left(vent), .016, .060, skin.along, Vector((-.45, -.89, 0)), mesh=.013, strips=4, over=.006)
        fit.absorb(P, Q)
        fit.absorb(P, fit.mirror(Part, Q))
        st = skin.seat(list(pipe), skin.along)                    # the pipes' window: open, with a dark throat
        L, tags = st.rounded(.004, .034)
        L[:, 1] = L[:, 1].min() + (L[:, 1] - L[:, 1].min()) * .86            # no more height than the fattest pipe needs
        st.opening(P, L, tags, "CarPaint", depth=.012)
        st.wall(P, L, -C.BACK, [(-.004, .008), (-.010, .140)], "LampDark")
        back = Part()
        for fi in vent:
            back.face([back.vert(skin.V[v] - C.BACK * .066) for v in reversed(F[fi][0])], "PanelCavity")
        fit.absorb(P, back)
        P.build("body_panel_bumper_rear", h)


@part("exhaust-twin")
def exhaust_twin(h):
    pipes(h, [(.385, 2.215, .272, .032, .225), (.475, 2.215, .272, .032, .225)])


@part("exhaust-cannon")
def exhaust_cannon(h):
    pipes(h, [(.430, 2.240, .285, .050, .250)])


ct.export(car, OUT, ARGS[1:])
