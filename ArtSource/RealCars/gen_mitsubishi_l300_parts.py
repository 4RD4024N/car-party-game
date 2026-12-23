"""
Tuning parts of mitsubishi-l300 (cartuning.py says how a part works):

  blender -b --python gen_mitsubishi_l300_parts.py -- ../../Assets/_Game/Art/RealCars/mitsubishi-l300/parts [<id> ...]

"body-pickup": the works' own dropside truck. Everything behind the front doors' pillars goes (body_rear and its kin, the sliding doors, the
tailgate); in its place a low roof, the cab's back wall with its window, a flat bed on a ladder frame. The bed's three gates bear the names of
the panels they stand for (rdoor_L, rdoor_R, boot), so a hit takes them off and a repair puts them back.
"""
import math, os, sys
import numpy as np
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import carfit as fit
import carparts as cp
import cartuning as ct
from cartuning import Geo, Part, empty, lerp, part, sm
from cargrid import Mono, Spline, fair
ARGS = sys.argv[sys.argv.index("--") + 1:]
OUT = os.path.abspath(ARGS[0])
C, car = ct.borrow("gen_mitsubishi_l300", OUT)
from gen_mitsubishi_l300 import AXR, BACK, CI, FIELD, G, LAST, NX, R_B1, R_WT, WR, ZFL, skin
ATLAS = Part.atlas
UP = Vector((0, 0, 1))
S0, LE = CI["S0"], CI["LE"]


def net(P, rows, mat, look, fixed=None, skip=None, flip=False):
    """A smooth sheet of quads. look(c): which way is out; fixed {(row, col): normal}: where it meets the car's own skin; flip: seen from behind."""
    nr, nc = len(rows), len(rows[0])
    N = [[Vector() for _ in range(nc)] for _ in range(nr)]
    cells = []
    for i in range(nr - 1):
        for j in range(nc - 1):
            q = [(i, j), (i, j + 1), (i + 1, j + 1), (i + 1, j)]
            p = [rows[a][b] for a, b in q]
            n = (p[2] - p[0]).cross(p[3] - p[1])
            if n.dot(look(sum(p, Vector()) / 4)) < 0:
                q.reverse()
                n.negate()
            for a, b in q:
                N[a][b] += n
            if not (skip and skip(i, j)):
                cells.append(q)
    for (a, b), n in (fixed or {}).items():
        N[a][b] = n
    ix = [[P.vert(p) for p in r] for r in rows]
    for q in cells:
        if flip:
            q = q[::-1]
        P.face([ix[a][b] for a, b in q], mat, [(-N[a][b] if flip else N[a][b]).normalized() for a, b in q])
    return N


def mirrored(row):
    """A row from the middle out -> right across the car, right side first."""
    return [Vector((-p.x, p.y, p.z)) for p in row[:0:-1]] + list(row)


def outline(w, z0, z1, r, d=0.0, n=4):
    """A rounded rectangle about x = 0, drawn in by d: [(x, z)]."""
    w, z0, z1, r = w - d, z0 + d, z1 - d, max(.004, r - d)
    out = []
    for cx, cz, a0 in ((w - r, z1 - r, 0), (-w + r, z1 - r, 90), (-w + r, z0 + r, 180), (w - r, z0 + r, 270)):
        out += [(cx + r * math.cos(math.radians(a0 + 90 * k / n)), cz + r * math.sin(math.radians(a0 + 90 * k / n))) for k in range(n + 1)]
    return out


# ---- the cab's back ----------------------------------------------------------------------------------------------------------
HOLE = dict(w=.475, z0=1.275, z1=1.602, r=.060)
CORNER, DEEP, FLAT, HC = .095, .078, 10, 7                       # the corner's reach across and back; the column where the flat begins, the window's edge


def wall_y(x, y0, xk):
    return y0 + DEEP + .010 * (1 - min(1, abs(x) / xk) ** 2)


def back_wall():
    """W[row][i]: from the middle out to the pillar's edge, on the ring's own rows."""
    W = []
    zh = {R_B1 + 1 + k: lerp(HOLE["z0"], HOLE["z1"], k / 4) for k in range(5)}
    for r in range(LAST + 1):
        g0 = G[r][S0]
        v = skin.vid((g0.x, g0.y, g0.z))
        e = C.POS[v][0]
        xk, y0 = e.x - CORNER, e.y
        row = []
        for i in range(FLAT):
            x = HOLE["w"] * i / HC if i <= HC else lerp(HOLE["w"], xk, (i - HC) / (FLAT - HC))
            z = lerp(e.z, zh.get(r, e.z), 1 if i <= HC + 1 else .5)
            row.append(Vector((x, wall_y(x, y0, xk), z)))
        n = NX - FLAT
        for k in range(n + 1):                                   # the corner, from the wall round to the flank
            a = math.pi / 2 * k / n
            row.append(Vector((xk + CORNER * math.sin(a) ** .9, y0 + DEEP * math.cos(a) ** .9 if k < n else y0, e.z)))
        up = {R_WT: .012, R_WT + 1: .034, LAST: .046}.get(r, 0)  # its head is arched: the roof stays high to the back
        for p in row:
            p.z += up * (1 - min(1, p.x / (xk + CORNER * .7)) ** 2)
        W.append(row)
    return W


def low_roof(rear):
    """The standard roof: from the screen's head to the back wall's, over the gutter."""
    F, R = [G[LAST][i] for i in range(NX + 1)], rear
    mid = Spline(*zip((F[0].y, F[0].z), (-1.42, 1.808), (-1.22, 1.834), (-.95, 1.846), (-.72, 1.838), (-.58, 1.814), (R[0].y, R[0].z)))
    rise = Mono([(0, 0), (.03, .20), (.08, .45), (.16, .68), (.30, .85), (.55, .96), (1, 1)])
    ti = [math.sin(math.pi / 2 * i / NX) for i in range(NX + 1)]
    T = []
    for c in range(LE, S0 + 1):
        E = G[LAST][c]
        if c in (LE, S0):
            T.append([p.copy() for p in (F if c == LE else R)])
            continue
        kf, kr = 1 - sm((E.y - F[NX].y) / .45), 1 - sm((R[NX].y - E.y) / .28)
        row = []
        for i in range(NX + 1):
            t = lerp(lerp(ti[i], F[i].x / F[NX].x, kf), R[i].x / R[NX].x, kr)
            off = lambda k: (F[k].y - F[NX].y) * kf + (R[k].y - R[NX].y) * kr
            z = E.z + (mid(max(F[0].y, min(R[0].y, E.y + off(0)))) - E.z) * rise(1 - t)
            row.append(E.copy() if i == NX else Vector((E.x * t, E.y + off(i), z)))
        T.append(row)
    fair(T + [[r[i] for r in T] for i in range(NX + 1)], [r[NX] for r in T] + T[0] + T[-1], .010, (2,))
    return T


def cab(P, glass):
    W = back_wall()
    rows = [mirrored(r) for r in W]
    mid = NX
    hole = lambda i, j: R_B1 + 1 <= i < R_B1 + 5 and abs(j + .5 - mid) < HC
    look = lambda c: Vector((0 if abs(c.x) < .5 else math.copysign(.8, c.x), 1, 0))
    fixed = {}
    for r in range(LAST + 1):
        n = C.POS[skin.vid(tuple(G[r][S0]))][1]
        fixed[(r, 2 * NX)] = Vector(n)
        fixed[(r, 0)] = Vector((-n[0], n[1], n[2]))
    N = net(P, rows, "CarPaint", look, fixed, hole)
    net(P, [[p - n.normalized() * .018 for p, n in zip(a, b)] for a, b in zip(rows, N)], "Interior", look, None, hole, flip=True)
    # the window: painted corners, the rubber, the pane
    ys = {r: (W[r][0].y, W[r][HC].y) for r in (R_B1 + 1, R_B1 + 5)}
    def on(x, z, o=0.0):
        f = (z - HOLE["z0"]) / (HOLE["z1"] - HOLE["z0"])
        a, b = (lerp(ys[R_B1 + 1][k], ys[R_B1 + 5][k], f) for k in (0, 1))
        return Vector((x, a + (b - a) * (x / HOLE["w"]) ** 2 + o, z))
    L = outline(**HOLE)
    for k, (sx, sz) in enumerate(((1, 1), (-1, 1), (-1, -1), (1, -1))):
        c = on(sx * HOLE["w"], HOLE["z1"] if sz > 0 else HOLE["z0"])
        arc = [on(*q) for q in L[k * 5:k * 5 + 5]]
        for a, b in zip(arc, arc[1:]):
            t = [c, a, b]
            if (t[1] - t[0]).cross(t[2] - t[0]).y < 0:
                t.reverse()
            P.face([P.vert(p) for p in t], "CarPaint", [Vector((0, 1, .05)).normalized()] * 3)
    rings = [[on(x, z, o) for x, z in outline(d=d, **HOLE)] for d, o in ((-.006, -.001), (-.004, .006), (.012, .006), (.014, .001), (.014, -.024))]
    g = Geo()
    zc = (HOLE["z0"] + HOLE["z1"]) / 2
    for k, (a, b) in enumerate(zip(rings, rings[1:])):
        inward = k >= 2
        g.grid([a + a[:1], b + b[:1]], "Rubber", (lambda c: Vector((-c.x, 0, zc - c.z))) if inward else (lambda c: Vector((c.x * .3, 1, (c.z - zc) * .3))))
    P.geo(g)
    pane = [[on(x * f, zc + (z - zc) * f, .001) for x, z in outline(d=.012, **HOLE)] for f in (1, .55)]
    pane = [r + r[:1] for r in pane]
    net(glass, pane, "Glass", lambda c: BACK)
    m = glass.vert(on(0, zc, .001))
    q = pane[1]
    for a, b in zip(q, q[1:]):
        t = [glass.vert(a), glass.vert(b)]
        tri = [m] + (t if (a - glass.v[m]).cross(b - glass.v[m]).y > 0 else t[::-1])
        glass.face(tri, "Glass", [BACK] * 3)
    # the roof, its headlining, the gutter
    T = low_roof(W[LAST])
    N = net(P, [mirrored(r) for r in T], "CarPaint", lambda c: UP)
    net(P, [[p - n.normalized() * .020 for p, n in zip(a, b)][::2] for a, b in list(zip([mirrored(r) for r in T], N))[::2] + [(mirrored(T[-1]), N[-1])]], "Interior", lambda c: UP, flip=True)
    g = Geo()
    C.gutter(g, [G[LAST][c] for c in range(S0)] + W[LAST][::-1], lambda c, sx: (sx if abs(c.x) > .56 else 0, -1 if c.y < -1.45 else 1 if c.y > -.56 else 0))
    for x in np.linspace(-.500, .500, 6):                        # the pressed ribs under the window
        y = wall_y(x, G[R_B1][S0].y, .69)
        g.rbox((x - .026, y - .012, .80), (x + .026, y + .0055, 1.175), "CarPaint", .005, 1)
    P.geo(g)


# ---- the bed -----------------------------------------------------------------------------------------------------------------
Y0, Y1, XB = -.440, 2.172, .845                                  # the headboard's face, the side gates' end, half the bed's width
ZF, ZT = .745, 1.080                                             # the floor, the gates' top
THICK = .030
# a groove under 4 cm across is thinner than a pixel from the player's camera and breaks up into dots
PROF = [(.009, .737), (.009, .826), (-.004, .842), (-.004, .858), (.009, .874), (.009, .936), (-.004, .952), (-.004, .968), (.009, .984), (.009, 1.060)]


def gate(name, h, A, B, out):
    """A dropside from A to B (on its middle, at floor level), pressed bands outside, flat inside, a dark rail along its top."""
    g = Geo()
    n = 6
    line = [A.lerp(B, k / n) for k in range(n + 1)]
    at = lambda p, o, z: Vector((p.x, p.y, 0)) + out * o + UP * z
    g.grid([[at(p, THICK / 2 + o, z) for p in line] for o, z in PROF], "CarPaint", out, smooth=False)
    g.grid([[at(p, -THICK / 2, z) for p in line] for z in (PROF[0][1], .90, PROF[-1][1])], "CarPaint", -out, smooth=False)
    along = (B - A).normalized()
    for p, w in ((A, -along), (B, along)):
        for (o0, z0), (o1, z1) in zip(PROF, PROF[1:]):           # the end follows the pressing, else one looks in under it
            if z1 - z0 > 1e-6:
                g.poly([at(p, -THICK / 2, z0), at(p, THICK / 2 + o0, z0), at(p, THICK / 2 + o1, z1), at(p, -THICK / 2, z1)], "CarPaint", w)
    g.poly([at(p, o, PROF[0][1]) for p, o in ((A, -THICK / 2), (B, -THICK / 2), (B, THICK / 2), (A, THICK / 2))], "CarPaint", -UP)
    c = (A + B) / 2
    half = (B - A).length / 2
    g.slab(at(c, .003, 1.070), along, out, (half, .024, .012), "Trim", .004, 1)
    for k in range(4):                                           # hinges
        p = A.lerp(B, (k + .5) / 4)
        g.slab(at(p, THICK / 2 + .008, .752), along, out, (.030, .010, .018), "CarPaint", .004, 1)
    Part().geo(g).build(name, h)


def bed(P):
    g = Geo()
    # the floor: pressed ribs lengthwise. Rows at 2.01 and 2.13: the garage's aerial looks for points to stand on there
    xs, zs = [-.815], [ZF]
    for x in np.linspace(-.735, .735, 8):
        for dx, dz in ((-.066, 0), (-.048, .012), (.048, .012), (.066, 0)):
            xs.append(x + dx)
            zs.append(ZF + dz)
    xs.append(.815)
    zs.append(ZF)
    g.grid([[Vector((x, y, z)) for x, z in zip(xs, zs)] for y in (Y0 + .02, .4, 1.2, 2.01, 2.13, 2.205)], "Frame", UP, smooth=False)
    g.poly([(-.82, Y0, .712), (.82, Y0, .712), (.82, 2.20, .712), (-.82, 2.20, .712)], "Underbody", -UP)
    for s in (1, -1):
        lo, hi = sorted((s * .795, s * (XB - .004)))
        g.rbox((lo, Y0, .684), (hi, 2.176, .734), "CarPaint", .006, 1)
        lo, hi = sorted((s * .792, s * XB))
        g.rbox((lo, 2.176, .684), (hi, 2.236, ZT + .006), "CarPaint", .006, 1)                      # corner posts
        lo, hi = sorted((s * .770, s * .796))                    # closes the gaps between posts and gates
        g.box((lo, 2.150, .750), (hi, 2.194, 1.056), "CarPaint")
        g.box((lo, Y0 + .022, .750), (hi, Y0 + .056, 1.056), "CarPaint")
        lo, hi = sorted((s * (XB - .002), s * (XB + .010)))
        g.rbox((lo, 2.186, .965), (hi, 2.214, 1.050), "BeamSteel", .004, 1)                          # their latches
        lo, hi = sorted((s * .800, s * XB))
        g.rbox((lo, Y0 - .004, .690), (hi, Y0 + .034, ZT + .006), "CarPaint", .006, 1)
    g.rbox((-.790, 2.180, .668), (.790, 2.226, .733), "CarPaint", .006, 1)
    g.rbox((-.802, Y0, .715), (.802, Y0 + .026, 1.062), "CarPaint", .005, 1)                        # headboard
    g.rbox((-.802, Y0 - .008, 1.058), (.802, Y0 + .034, 1.082), "Trim", .004, 1)
    # the guard behind the cab
    y = Y0 + .013
    hoop = cp.fillet([Vector(p) for p in ((-.640, y, 1.075), (-.590, y, 1.850), (.590, y, 1.850), (.640, y, 1.075))], .10, 5)
    g.tube(hoop, .0175, "Trim", 8)
    for x in (-.200, .200):
        g.cyl((x, y, 1.075), (x, y, 1.845), .0115, "Trim", 8)
    g.cyl((-.625, y, 1.235), (.625, y, 1.235), .0115, "Trim", 8)
    for x in (-.640, .640):
        g.rbox((x - .035, y - .022, 1.080), (x + .035, y + .022, 1.094), "Trim", .004, 1)
    P.geo(g)
    # mudguards and their flaps
    g = Geo()
    for s in (1, -1):
        rows = []
        for a in np.radians(np.linspace(8, 172, 13)):
            p = lambda x, r: Vector((s * x, AXR + r * math.cos(a), WR + .004 + r * math.sin(a)))
            rows.append([p(.560, .368), p(.812, .368), p(.824, .352)])
        off = lambda c: Vector((0, c.y - AXR, c.z - WR))
        N = net(P, rows, "CarPaint", off)
        net(P, [[p - n.normalized() * .006 for p, n in zip(a, b)] for a, b in zip(rows, N)], "LampDark", off, flip=True)
        lo, hi = sorted((s * .580, s * .815))
        g.rbox((lo, AXR + .366, .150), (hi, AXR + .376, .400), "Rubber", .003, 1)
    P.geo(g)


def tail(P, pane, rig):
    """The lamp units under the tailgate, outer end amber: the van's lens picture laid on its side."""
    X0, X1, Z0, Z1, Y = .500, .770, .572, .660, 2.232
    g = Geo()
    g.rbox((X0 - .008, 2.150, Z0 - .008), (X1 + .008, Y - .002, Z1 + .006), "LampBlack", .006, 1)
    P.geo(g)
    ts = [0, FIELD[0], .47, FIELD[1], 1]
    ss = [0, C.CLEAR, .6, 1]
    def fields(Q, mat, o, dome, keep=None, uv=False):
        lev = lambda s, t: Y + o + dome * (1 - (2 * s - 1) ** 4) * (1 - (2 * t - 1) ** 6)
        for t0, t1 in zip(ts, ts[1:]):
            for s0, s1 in zip(ss, ss[1:]):
                if keep and not keep((s0 + s1) / 2, (t0 + t1) / 2):
                    continue
                q = [(s0, t0), (s1, t0), (s1, t1), (s0, t1)]
                p = [Vector((lerp(X0, X1, t), lev(s, t), lerp(Z0, Z1, s))) for s, t in q]
                if (p[1] - p[0]).cross(p[2] - p[0]).y < 0:
                    q.reverse()
                    p.reverse()
                Q.face([Q.vert(v) for v in p], mat, None, mat != "Trim", [ATLAS.uv("tail", s, t) for s, t in q] if uv else None)
    fields(P, "Trim", .0005, 0, None, True)
    fields(pane, "GlassTail", .0040, .004)
    red = lambda s, t: FIELD[0] < t < FIELD[1] or (t < FIELD[0] and s < C.CLEAR)
    for nm, keep in (("TurnRear", lambda s, t: t > FIELD[1]), ("Brake", red), ("Reverse", lambda s, t: t < FIELD[0] and s > C.CLEAR)):
        fields(rig[nm], "LampShell", .0070, .004, keep)


@part("body-pickup")
def body_pickup(h):
    P, glass = Part(), Part()
    cab(P, glass)
    bed(P)
    Q, pane, rig = Part(), Part(), {k: Part() for k in ("TurnRear", "Brake", "Reverse")}
    tail(Q, pane, rig)
    fit.absorb(P, Q)
    fit.absorb(P, fit.mirror(Part, Q))
    g = Geo()
    g.rbox((-.300, 2.196, .548), (.300, 2.224, .672), "Trim", .005, 1)
    P.geo(g)
    C.plate(P, 2.238, .610, 1)
    P.build("body_rear", h)
    glass.build("body_glass_back", h, lambda p: (p.x, p.z * 1.3))
    holder = ct._holder("LampRig", h.parent)
    for sd, m in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
        m(pane).build("body_glass_tail_" + sd, h, lambda p: (p.x, p.z))
        for nm in rig:
            m(rig[nm]).build("%s_%s" % (nm, sd), holder)
    for sd, s in (("L", 1), ("R", -1)):
        x = s * (XB - .006 - THICK / 2 - .009)
        gate("body_panel_rdoor_" + sd, h, Vector((x, Y0 + .038, 0)), Vector((x, Y1 - .001, 0)), Vector((s, 0, 0)))
    gate("body_panel_boot", h, Vector((-.787, 2.212, 0)), Vector((.787, 2.212, 0)), BACK)
    g = Geo()                                                    # the bar under it, a step
    g.grid([[Vector((x, y, z)) for x in (-.600, 0, .600)] for y, z in ((2.196, .440), (2.262, .436), (2.272, .446), (2.272, .500), (2.262, .510), (2.196, .506))], "Trim",
           lambda c: Vector((0, c.y - 2.22, (c.z - .473) * 1.5)), smooth=False)
    for s in (1, -1):
        g.poly([(s * .600, y, z) for y, z in ((2.196, .440), (2.262, .436), (2.272, .446), (2.272, .500), (2.262, .510), (2.196, .506))], "Trim", (s, 0, 0))
        lo, hi = sorted((s * .355, s * .425))
        g.box((lo, 2.120, .452), (hi, 2.198, .496), "Chassis")
    Part().geo(g).build("body_panel_bumper_rear", h)
    # the frame under the bed; axle, springs, tank and pipe are the van's
    g = Geo()
    for s in (1, -1):
        lo, hi = sorted((s * .355, s * .420))
        g.box((lo, -.600, .500), (hi, 2.160, .622), "Chassis")
        for y in (AXR - .62, AXR + .62):                         # the springs' hangers
            g.bar((s * .450, y, .275), (s * .400, y, .510), .050, .012, "Chassis", (0, 1, 0))
    for y in (-.400, .080, .560, 1.690, 2.080):
        g.box((-.780, y - .025, .622), (.780, y + .025, .712), "Chassis")
    g.rbox((.500, -.300, .345), (.765, .200, .600), "Trim", .012, 1)                                  # battery box
    g.rbox((.492, -.308, .585), (.773, .208, .622), "Slat", .008, 1)
    g.rbox((-.765, -.300, .400), (-.500, .420, .610), "Chassis", .030, 1)                             # tool chest
    g.poly([(-.745, -.600, .345), (.745, -.600, .345), (.745, -.500, .345), (-.745, -.500, .345)], "Underbody", -UP)
    Part().geo(g).build("body_under_rear", h)
    g = Geo()
    g.poly([(-.735, C.YC, ZFL), (.735, C.YC, ZFL), (.735, -.505, ZFL), (-.735, -.505, ZFL)], "Interior", UP)
    Part().geo(g).build("body_interior_rear", h)
    for nm in ("body_details_rear", "body_glass_quarter_L", "body_glass_quarter_R", "body_panel_rdoor_L_glass", "body_panel_rdoor_R_glass", "body_panel_boot_glass", "body_inner_rear",
               "Without_bumper_rear", "Without_spoiler", "Without_taillamps", "Without_roof"):
        empty(nm, (0, 0, 0), h)


ct.export(car, OUT, ARGS[1:])
