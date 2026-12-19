"""
Tuning parts of the S13 coupe, one FBX each, made on the car's own shell (gen_s13_coupe.py is run first):

  blender -b --python gen_s13_parts.py -- <folder for the .fbx files> [<id> ...]

A part is a function below with @part("<slot>-<variant>"); slots are CarPartSlots in CarParts.cs. It puts its nodes under the
holder it is given, in the car's own place:
  a node named like one of the car's replaces it (body_panel_bonnet), the rest are added
  a node whose name starts with a panel's comes off with that panel (body_panel_bumper_front_lip)
  an empty named like a node of the car takes that node away
  an empty named ExhaustMouth* is where flame and smoke come out
  an empty named Without_<slot> keeps that slot's parts off while this one is on (a bumper with a lip of its own)
Only the car's materials and the swatches its atlas already has: a part brings no texture.
"""
import bpy, math, os, sys
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
ARGS = sys.argv[sys.argv.index("--") + 1:]
OUT, ONLY = os.path.abspath(ARGS[0]), ARGS[1:]
os.environ["CAR_PARTS"] = "1"
sys.argv = [sys.argv[0], "--", os.path.join(OUT, "_car.blend")]      # (its atlas lands beside this; removed at the end)
os.makedirs(OUT, exist_ok=True)
import gen_s13_coupe as C
from gen_s13_coupe import CI, F, Geo, Part, S, V, T, cp, fit, pt, sm, lerp

SWATCHES = set(C.ATLAS.cells)
Part.made = []
PARTS = {}
CAR = {o.name for o in C.root.children_recursive}


def part(name):
    def keep(fn):
        PARTS[name] = fn
        return fn
    return keep


SKIN = BVHTree.FromPolygons([tuple(p) for p in V], [f[0] for f in F])


def height(x, y):
    """The shell's top at (x, y)."""
    hit = SKIN.ray_cast(Vector((x, y, 2.0)), Vector((0, 0, -1)))[0]
    return hit.z


def side(c, z, out=0.0, sx=1):
    """A point on the car's outline at dense column c and height z, 'out' metres off it."""
    x, y, nx, ny = S.outline(S.col_s(c, z))
    return Vector((sx * (x + nx * out), y + ny * out, z))


def empty(name, at, holder):
    e = bpy.data.objects.new(name, None)
    cp.scene.collection.objects.link(e)
    e.parent = holder
    e.location = at
    return e


def stations(half, n, bend=2.2):
    """x across the car, closer together toward the ends."""
    t = np.linspace(-1, 1, n)
    return [half * math.copysign(1 - (1 - abs(a)) ** (bend / 2), a) for a in t]


class Reshaped:
    """The car's shell with some of its points moved, for a panel of another form: with Reshaped(move): skin_part(...) as ever.
    move(row, column, point on the left side) -> the new point, or None to leave it. The ring's points only. The normals are worked
    out again for the whole shell, so the panel still shades on into its neighbours."""

    def __init__(self, move, creases=()):
        """creases: [(row, first column, last)...] lines to be sharp that are not on the stock car."""
        self.move, self.creases = move, creases

    def __enter__(self):
        self.old = C.V, C.CN, C.FN
        NV = [p.copy() for p in C.V]
        seen = set()
        for vs, tag, r, c, sx in C.F:
            if tag != "ring":
                continue
            order = vs if sx > 0 else list(reversed(vs))
            if len(order) != 4:
                continue
            for v, (dr, dc) in zip(order, ((0, 0), (0, 1), (1, 1), (1, 0))):
                if v in seen:
                    continue
                seen.add(v)
                p = C.V[v]
                q = self.move(r + dr, c + dc, Vector((abs(p.x), p.y, p.z)))
                if q is not None:
                    NV[v] = Vector((math.copysign(q.x, p.x) if abs(p.x) > 1e-6 else 0.0, q.y, q.z))
        sharp = set(C.SHARP)
        for vs, tag, r, c, sx in C.F:
            if tag == "ring" and len(vs) == 4:
                o = vs if sx > 0 else list(reversed(vs))
                for row, c0, c1 in self.creases:
                    if r == row and c0 <= c < c1:
                        sharp.add((min(o[0], o[1]), max(o[0], o[1])))
        me = bpy.data.meshes.new("skin")
        me.from_pydata([tuple(p) for p in NV], [], [f[0] for f in C.F])
        for p in me.polygons:
            p.use_smooth = True
        for e in me.edges:
            if (min(e.vertices), max(e.vertices)) in sharp:
                e.use_edge_sharp = True
        me.update()
        cn = [Vector(c.vector) for c in me.corner_normals]
        C.V = NV
        C.CN = {(p.index, me.loops[li].vertex_index): cn[li] for p in me.polygons for li in p.loop_indices}
        C.FN = [Vector(p.normal) for p in me.polygons]
        bpy.data.meshes.remove(me)
        return self

    def __exit__(self, *_):
        C.V, C.CN, C.FN = self.old


def ring_cell(fi):
    return F[fi][2], F[fi][3]


def punched(P, sel, holes, mat=None, **kw):
    """A panel without some of its cells (an opening each), no gap round them."""
    keep = C.shrink
    C.shrink = C.shrink_in(set(holes))
    C.skin_part(P, [fi for fi in sel if fi not in holes], mat or C.paint, back="PanelCavity", **kw)
    C.shrink = keep


def mouth(P, cells, radius, depth, flat, mesh=None, lip=.010, strips=12, go=None, over=.014):
    """A rounded opening over a run of cells: body-coloured edge, dark walls going 'depth' in, a dark floor. mesh: how far in a
    honeycomb stands across it, with a radiator's core on the floor to be seen through the holes."""
    st = C.seat(cells, flat)
    L, tags = st.rounded(.002, radius)
    st.opening(P, L, tags, "CarPaint", depth=lip)
    back = go or (C.BACK if P_FRONT[0] else -C.BACK)
    st.wall(P, L, back, [(-.004, lip * .7), (.004, depth)], "LampDark")      # from behind the skin, so nothing shows between
    uv = (lambda a, f: C.ATLAS.uv("core", .2 + .3 * a, f)) if mesh else None
    # (wider than the opening: few strips cut its round corners, and nothing may show through there)
    st.ladder(P, st.inset(L, -over), strips, 1, "LampDark", lambda q, e, x, f: depth - .0005, go=back, close=False, uv=uv)
    if mesh:
        high = L[:, 1].max() - L[:, 1].min() + 2 * over
        st.ladder(P, st.inset(L, -min(over, .006)), strips, max(1, math.ceil(high / .09)), "LampMesh", lambda q, e, x, f: mesh, go=back, close=False,
                  face_uv=C.ATLAS.mesh_uv)
    return st, L


P_FRONT = [True]


# ---- aero bumpers -----------------------------------------------------------------------------------------------------------
# An aftermarket bumper does not end at the stock seam. Above, it does (the wing or quarter panel is there); below, it goes on over
# the wing as far as the WHEEL ARCH, a few millimetres proud of it, and all along its foot runs one level, flared lip.
LIP_Z, CREASE_Z = .168, .208                                      # the foot, and the crease the flare starts from (the skirts' height)


def off_outline(c, p):
    """How far a shell point stands outside the car's outline at its column, and the way out there."""
    x, y, nx, ny = S.outline(S.col_s(c, p.z))
    return (p.x - x) * nx + (p.y - y) * ny, Vector((nx, ny, 0))


def aero(seam, arch, inner, centre, side_prof, foot_z=lambda c: LIP_Z, flare=CREASE_Z - LIP_Z, proud=.010):
    """move() for an aero bumper. seam: the column of the stock bumper's end; arch: the wheel arch's column; inner: the column
    (toward the car's middle) from where it is all bumper. centre, side_prof: [(z, out)...] its section before the car and over
    the wing. The wing's own section must stay inside side_prof. z counts as if the foot were at LIP_Z.
    foot_z(column): how low it really goes; flare: the height of the flared band; proud: how far the top stands off the wing."""
    def move(r, c, p):
        lo_, hi_ = min(inner, arch), max(inner, arch)
        ramp = sm((c - inner) / (seam - inner)) if inner != seam else 1.0
        if (c - arch) * (arch - seam) > 0 or r > C.R_MT:
            return None
        if r >= C.R_MB:                                          # the upper part: stock before the car, proud of the wing
            if ramp <= 0:
                return None
            _o, n = off_outline(c, p)
            return p + n * (proud * ramp)
        lo, li, ml = C.G[0][c].z, C.G[C.R_LI][c].z, C.G[C.R_ML][c].z
        top = C.G[C.R_MB][c].z
        z = float(np.interp(p.z, [lo, li, ml, top], [foot_z(c), foot_z(c) + flare, lerp(foot_z(c) + flare, top, .84), top]))
        t = LIP_Z + (z - foot_z(c)) * (top - LIP_Z) / (top - foot_z(c))
        f = lambda prof: float(np.interp(t, [a for a, _ in prof], [b for _, b in prof]))
        return side(c, z, lerp(f(centre), f(side_prof), ramp))
    return move


def over_wing(seam, arch):
    """The wing's cells such a bumper covers."""
    a, b = min(seam, arch), max(seam, arch)
    return [fi for fi in C.ZONES["body"] if F[fi][1] == "ring" and a <= F[fi][3] < b and F[fi][2] < C.R_MT]


def foot(P, cols, arch):
    """The underside of the lip turned in, and the edge along the wheel arch: nobody looks into the hollow bumper."""
    at = {}
    for vs, tag, r, c, sx in C.F:
        if tag == "ring" and len(vs) == 4:
            for v, (dr, dc) in zip(vs if sx > 0 else list(reversed(vs)), ((0, 0), (0, 1), (1, 1), (1, 0))):
                at[(r + dr, c + dc, sx)] = C.V[v]
    g = Geo()
    for sx in (1, -1):
        line = [at[(0, c, sx)] for c in cols]
        inn = []
        for c, p in zip(cols, line):
            _x, _y, nx, ny = S.outline(S.col_s(c, LIP_Z))
            inn.append(p + Vector((-nx * sx * .060, -ny * .060, .006)))
        g.grid([line, inn], "LampDark", (0, 0, -1), smooth=False)
        edge = [at[(r, arch, sx)] for r in range(0, C.R_MT + 1)]
        g.grid([edge, [q + Vector((-sx * .055, 0, 0)) for q in edge]], "LampDark", (0, 1 if arch < CI["WB"] else -1, 0), smooth=False)
    P.geo(g)


def box_picture(P, tile, x0, x1, z0, z1, y, look):
    """An upright picture across the car at y, seen from the front (look -1) or the rear (1)."""
    a, b = (x0, x1) if look < 0 else (x1, x0)
    C.picture(P, tile, [(a, y, z0), (b, y, z0), (b, y, z1), (a, y, z1)])


# ---- front ----------------------------------------------------------------------------------------------------------------
@part("bonnet-vented")
def bonnet_vented(h):
    """The stock bonnet with a louvred opening each side of the engine."""
    R0, R1, I0, I1 = 6, 10, 2, 5                                  # the shell's rows and columns the opening takes
    cells = C.ZONES["bonnet"]
    vent = {fi for fi in cells if F[fi][1] == "top" and R0 <= F[fi][2] < R1 and I0 <= F[fi][3] < I1}
    keep = C.shrink
    C.shrink = C.shrink_in(vent)
    P = Part()
    C.skin_part(P, [fi for fi in cells if fi not in vent], C.paint, back="PanelCavity")
    C.shrink = keep
    for sx in (1, -1):
        C.recess(P, [fi for fi in vent if F[fi][4] == sx], .030, "LampDark", "LampDark", Vector((0, 0, -1)))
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
    ZF = list(C.ZONES["bumper_front"]) + over_wing(CI["SE"], CI["A0"])
    move = aero(CI["SE"], CI["A0"], CI["FC"],
                [(LIP_Z, .030), (CREASE_Z, .004), (.30, -.004), (.40, -.020), (.436, 0.0)],
                [(LIP_Z, .046), (CREASE_Z, .018), (.30, .010), (.40, .003), (.424, 0.0)])
    P_FRONT[0] = True
    with Reshaped(move):
        turn = {fi for fi in ZF if C.R_MB <= ring_cell(fi)[0] < C.R_MT and CI["F2"] <= ring_cell(fi)[1] < CI["FC"]}
        big = {fi for fi in ZF if C.R_LI <= ring_cell(fi)[0] < C.R_MB and ring_cell(fi)[1] < CI["F2"] - 1}
        duct = {fi for fi in ZF if C.R_LI + 1 <= ring_cell(fi)[0] < C.R_ML and CI["F2"] <= ring_cell(fi)[1] < CI["FE"]}
        P = Part()
        punched(P, ZF, turn | big | duct, mat="CarPaint", flange=.010)
        foot(P, range(0, CI["A0"] + 1), CI["A0"])
        st, L = mouth(P, big, .034, .085, lambda v, fi: (C.V[v].x, C.V[v].z), strips=16)
        lo, hi = L[:, 1].min(), L[:, 1].max()
        half = np.abs(L[:, 0]).max()
        y = min(C.V[v].y for fi in big for v in F[fi][0]) + .062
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
        mouth(Q, C.left(duct), .016, .075, C.along_skin, mesh=.016, strips=5, over=.008)
        C.turn_signal(Q)
        fit.absorb(P, Q)
        fit.absorb(P, fit.mirror(Part, Q))
        back = Part()                                            # the openings from behind
        for fi in big | duct | turn:
            d = .092 if fi in big else .080 if fi in duct else .036
            back.face([back.vert(C.V[v] + C.BACK * d) for v in reversed(F[fi][0])], "PanelCavity")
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
    ZR = list(C.ZONES["bumper_rear"]) + over_wing(CI["SR"], CI["B1"])
    move = aero(CI["SR"], CI["B1"], CI["RC"],
                [(LIP_Z, .002), (.196, -.018), (.30, -.030), (.40, -.032), (.445, -.020), (.49, 0.0)],     # tucked in under the bar
                [(LIP_Z, .024), (.196, .007), (.30, .003), (.42, .0005), (.47, 0.0)],
                foot_z=lambda c: lerp(.182, .214, sm((c - CI["RC"]) / (CI["R1"] - CI["RC"]))), flare=.026, proud=.006)
    P_FRONT[0] = False
    with Reshaped(move, creases=[(C.R_MB, CI["SR"], S.NC)]):
        plate = {fi for fi in ZR if C.R_LI + 1 <= ring_cell(fi)[0] < C.R_ML and ring_cell(fi)[1] >= CI["R1"]}      # on the tucked-in face, under the bar
        vent = {fi for fi in ZR if C.R_LI + 1 <= ring_cell(fi)[0] < C.R_LI + 2 and CI["RC"] - 1 <= ring_cell(fi)[1] < CI["RC"] + 1}
        pipe = {fi for fi in ZR if C.R_LI <= ring_cell(fi)[0] < C.R_LI + 2 and CI["R2"] - 1 <= ring_cell(fi)[1] < CI["R2"] + 1 and F[fi][4] > 0}
        P = Part()
        punched(P, ZR, plate | vent | pipe, mat="CarPaint")
        foot(P, range(CI["B1"], S.NC), CI["B1"])
        C.recess(P, list(plate), .026, "CarPaint", "CarPaint", -C.BACK)
        y = max(C.V[v].y for fi in plate for v in F[fi][0])
        zs = [C.V[v].z for fi in plate for v in F[fi][0]]
        z0 = .5 * (min(zs) + max(zs)) - .048
        g = Geo()
        g.box((-.165, y - .0255, z0), (.165, y - .0165, z0 + .096), "LensWhite")
        P.geo(g)
        C.picture(P, "plate", [(.165, y - .016, z0), (-.165, y - .016, z0), (-.165, y - .016, z0 + .096), (.165, y - .016, z0 + .096)])
        Q = Part()
        mouth(Q, C.left(vent), .016, .060, C.along_skin, mesh=.013, strips=4, go=Vector((-.45, -.89, 0)), over=.006)
        fit.absorb(P, Q)
        fit.absorb(P, fit.mirror(Part, Q))
        st = C.seat(list(pipe), C.along_skin)                    # the pipes' window: open, with a dark throat
        L, tags = st.rounded(.004, .034)
        L[:, 1] = L[:, 1].min() + (L[:, 1] - L[:, 1].min()) * .86            # no more height than the fattest pipe needs
        st.opening(P, L, tags, "CarPaint", depth=.012)
        st.wall(P, L, -C.BACK, [(-.004, .008), (-.010, .140)], "LampDark")
        back = Part()
        for fi in vent:
            back.face([back.vert(C.V[v] - C.BACK * .066) for v in reversed(F[fi][0])], "PanelCavity")
        fit.absorb(P, back)
        P.build("body_panel_bumper_rear", h)


def pipes(h, tips):
    g = Geo()
    for i, (x, y, z, r, length) in enumerate(tips):
        cp.exhaust_tip(g, (x, y, z), r=r, length=length, N=14)
        empty("ExhaustMouth%d" % (i + 1), (x, y, z), h)
    Part().geo(g).build("body_exhaust", h)


@part("exhaust-twin")
def exhaust_twin(h):
    pipes(h, [(.385, 2.215, .272, .032, .225), (.475, 2.215, .272, .032, .225)])


@part("exhaust-cannon")
def exhaust_cannon(h):
    pipes(h, [(.430, 2.240, .285, .050, .250)])


# ---- build and export -------------------------------------------------------------------------------------------------------
def holder(name, root):
    """A node with one zero-area triangle: the FBX export does not bake axes for meshes under an empty inside an empty."""
    me = bpy.data.meshes.new(name)
    me.from_pydata([(0, 0, 0), (1e-5, 0, 0), (0, 1e-5, 0)], [], [(0, 1, 2)])
    ob = bpy.data.objects.new(name, me)
    cp.scene.collection.objects.link(ob)
    ob.parent = root
    return ob


C.root.name = "_car"
for o in list(C.root.children_recursive):
    o.name = "_car_" + o.name
bad = 0
for name, make in PARTS.items():
    if ONLY and name not in ONLY:
        continue
    root = bpy.data.objects.new(name, None)
    cp.scene.collection.objects.link(root)
    h = holder("body", root)
    Part.made = []
    make(h)
    Part.shade()
    nodes = [o for o in h.children if o.type == 'MESH']
    new = set(C.ATLAS.cells) - SWATCHES
    if new:
        print("PART ERROR %s: colours the car's atlas lacks: %s" % (name, sorted(new)))
        bad += 1
    tris, loose = 0, 0
    for o in nodes:
        uv = o.data.uv_layers.active.data
        for p in o.data.polygons:
            tris += len(p.vertices) - 2
            if o.data.materials[p.material_index].name == "CarPaint":
                for li in p.loop_indices:
                    uv[li].uv = (0.0, 0.0)
    lows = [min((o.matrix_world @ Vector(c)).z for c in o.bound_box) for o in nodes]
    if lows and min(lows) < .08:
        print("PART ERROR %s: %.3f m over the ground" % (name, min(lows)))
        bad += 1
    bpy.ops.object.select_all(action="DESELECT")
    for o in [root] + list(root.children_recursive):
        o.select_set(True)
    bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + ".fbx"), use_selection=True, object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True, use_mesh_modifiers=True,
        mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='STRIP')
    print("PART %-18s %5d tris  %s" % (name, tris, ", ".join(("= " if o.name in CAR else "+ ") + o.name for o in h.children)))
    for o in [root] + list(root.children_recursive):             # their names are free for the next part
        o.name = "_done_" + o.name
for f in ("_car.blend", C.NAME + ".png"):
    f = os.path.join(OUT, f)
    if os.path.exists(f):
        os.remove(f)
if os.environ.get("PARTS_BLEND"):                               # to look at them in Blender: the FBX comes back into it lying down
    bpy.ops.wm.save_as_mainfile(filepath=os.environ["PARTS_BLEND"])
print("PARTS", "OK" if not bad else "%d ERRORS" % bad)
