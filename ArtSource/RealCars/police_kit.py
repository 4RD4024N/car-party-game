"""
A four-door patrol saloon built on sedan_grid.py: everything the police cars share. build(car) makes the whole car; 'car' (gen_patrol_sedan.py,
gen_interceptor.py) gives its shell, its colours and the parts that are its own: lamps, grille, bumper openings, livery, light bar, wheels.
The steps are gen_rally_sedan.py's. Nodes the game knows besides ARABA_MODELI_TEKNIK.md's: body_lightbar_red, body_lightbar_blue, the
lenses PoliceLights.cs lights. No lettering.
"""
import bpy, math, os, sys
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
import carparts as cp
import carwheels as cw
import carheadlamps as hl
import carskin as sk
import cargrid as cg
import carfit as fit
from cargrid import Part, glow, picture, sheet, thin, lerp, sm

Geo = cp.Geo
BACK = Vector((0, 1, 0))


class Kit:
    """What a car's own functions work with: K.skin, K.S, K.G, K.hit(at, way), ..."""


def twice(dst, fn):
    """Builds fn(part) on the left into dst, and its mirror image."""
    Q = Part()
    fn(Q)
    fit.absorb(dst, Q)
    fit.absorb(dst, fit.mirror(Part, Q))


def halves(P):
    """A part cut into its left and right half, by where each face lies."""
    out = {}
    for s, sx in (("L", 1), ("R", -1)):
        Q = Part()
        for f, n, m, sm_, t in zip(P.f, P.n, P.mat, P.smooth, P.tex):
            if sum(P.v[i].x for i in f) * sx > 0:
                Q.face([Q.vert(P.v[i]) for i in f], m, n, sm_, t)
        out[s] = Q
    return out


def decal(K, P, rings, mats, sx, lift=.0016):
    """A flat sign on the car's side: rings of (y, z) points from the outside in, laid onto the skin; the last ring is filled."""
    rows = []
    for r in rings:
        row = []
        for y, z in r:
            p, n = K.hit((3 * sx, y, z), (-sx, 0, 0))
            row.append((P.vert(p + n * lift), n))
        rows.append(row)
    def put(q, m):
        a, b, c = (P.v[v[0]] for v in q[:3])
        if (b - a).cross(c - a).x * sx < 0:
            q = q[::-1]
        P.face([v[0] for v in q], m, [v[1] for v in q])
    for k, (a, b) in enumerate(zip(rows, rows[1:])):
        for i in range(len(a)):
            j = (i + 1) % len(a)
            put([a[i], a[j], b[j], b[i]], mats[k])
    r = rings[-1]
    y, z = sum(p[0] for p in r) / len(r), sum(p[1] for p in r) / len(r)
    p, n = K.hit((3 * sx, y, z), (-sx, 0, 0))
    mid = (P.vert(p + n * lift), n)
    for i in range(len(r)):
        put([mid, rows[-1][i], rows[-1][(i + 1) % len(r)]], mats[-1])


def band(K, P, y0, y1, lo, hi, mat, sx, n=8, lift=.0014):
    """A stripe along the side between the heights lo(y) and hi(y)."""
    ys = [lerp(y0, y1, i / n) for i in range(n + 1)]
    rows = []
    for f in (0, .5, 1):
        row = []
        for y in ys:
            p, nn = K.hit((3 * sx, y, lerp(lo(y), hi(y), f)), (-sx, 0, 0))
            row.append((P.vert(p + nn * lift), nn))
        rows.append(row)
    for a, b in zip(rows, rows[1:]):
        for i in range(n):
            q = [a[i], a[i + 1], b[i + 1], b[i]]
            u, v, w = (P.v[x[0]] for x in q[:3])
            if (v - u).cross(w - u).x * sx < 0:
                q = q[::-1]
            P.face([x[0] for x in q], mat, [x[1] for x in q])


def spotlight(d, at, s, pillar):
    """The search light at the windscreen pillar: a black pot, a chrome rim, its clear face to the front."""
    c, A = Vector((s * at[0], at[1], at[2])), Vector((s * .06, -1, -.02)).normalized()
    d.lathe([(-.075, .016), (-.062, .044), (-.030, .066), (.0, .072), (.006, .072)], "Gloss", c, A, 20)
    d.lathe([(.006, .072), (.010, .068), (.006, .062), (-.012, .054), (-.036, .024), (-.040, 0)], ["Chrome", "Chrome", "LampSilver", "LampSilver", "LampLens"], c, A, 20)
    p = Vector((s * pillar[0], pillar[1], pillar[2]))
    d.cyl(c - A * .055, p, .011, "Gloss", 8)
    d.ball(p, .020, "Gloss", 10, 5)


def bar_lens(K, name, tile, xs, prof, mid, half):
    """One half of the light bar, a node of its own: PoliceLights.cs lights it. xs [(x, size)] from the middle out, the section prof [(y, z)] about
    'mid' (y, z) from its front foot over the top to its rear foot; half 0 or 1: which half of the tile."""
    P = Part()
    L = [0.0]
    for a, b in zip(prof, prof[1:]):
        L.append(L[-1] + math.hypot(b[0] - a[0], b[1] - a[1]))
    x0, x1 = xs[0][0], xs[-1][0]
    rows = [[P.vert((x, mid[0] + y * k, mid[1] + z * k)) for y, z in prof] for x, k in xs]
    at = lambda x, j: K.ATLAS.uv(tile, abs((x - x0) / (x1 - x0)), .5 * half + .01 + .48 * L[j] / L[-1])
    ends = Vector(((x0 + x1) / 2, mid[0], mid[1]))
    for i in range(len(xs) - 1):
        for j in range(len(prof) - 1):
            q, u = [rows[i][j], rows[i + 1][j], rows[i + 1][j + 1], rows[i][j + 1]], [at(xs[i][0], j), at(xs[i + 1][0], j), at(xs[i + 1][0], j + 1), at(xs[i][0], j + 1)]
            c = (P.v[q[0]] + P.v[q[2]]) / 2 - ends
            c.x = 0
            if (P.v[q[1]] - P.v[q[0]]).cross(P.v[q[2]] - P.v[q[0]]).dot(c) < 0:
                q, u = q[::-1], u[::-1]
            P.face(q, tile, None, True, u)
    for i, way in ((0, -1), (-1, 1)):                                # its two ends
        s = way * (1 if x1 > x0 else -1)
        c = P.vert((xs[i][0], *mid))
        for j in range(len(prof)):
            q = [c, rows[i][j], rows[i][(j + 1) % len(prof)]]
            if (P.v[q[1]] - P.v[q[0]]).cross(P.v[q[2]] - P.v[q[0]]).x * s < 0:
                q = q[::-1]
            P.face(q, tile, None, False, [at(xs[i][0], len(prof) // 2)] * 3)
    P.build(name, K.body)


def push_bar(K, P, xb, z0, z1, rungs, out=.060, wings=(), mat="Trim", arms=(.47, .54)):
    """The push bar: two flat uprights that follow the nose, tubes between them; wings [(low, high, how far round)] run round to the lamps."""
    S = K.S
    g = Geo()
    face = lambda x, more=0: S.outline(S.s_nose(abs(x)))[1] - out - more
    y = face(xb)
    prof = [(y + .075, z0), (y + .022, z0 + .035), (y, z0 + .10), (y, lerp(z0, z1, .55)), (y + .004, z1 - .10), (y + .012, z1 - .045), (y + .026, z1)]
    for s in (1, -1):
        g.sweep([Vector((s * xb, a, b)) for a, b in prof], [(-.007, -.034), (.007, -.034), (.007, .034), (-.007, .034)], mat, up=(0, 1, .2))
        for z in arms:                                               # on the painted bumper, not in its mesh
            g.box((s * xb - .010, y + .030, z - .020), (s * xb + .010, y + out + .075, z + .020), mat)
    for z in rungs:
        g.tube([Vector((lerp(-xb, xb, i / 4), face(lerp(-xb, xb, i / 4)) + .004, z)) for i in range(5)], .0165, mat, 8)
    for lo, hi, y1 in wings:
        s0, s1 = S.s_nose(xb), S.s_y(y1)
        for s in (1, -1):
            def at(t, z):
                x, yy, nx, ny = S.outline(lerp(s0, s1, t))
                return Vector((s * (x + nx * out * .85), yy + ny * out * .85, z))
            m = .5 * (lo + hi)
            r = .5 * (hi - lo)
            path = [at(t, lo) for t in (0, .2, .4, .6, .78)] + [at(.93, lo + r * .25), at(1, m - r * .3), at(1, m + r * .3), at(.93, hi - r * .25)] + [at(t, hi) for t in (.78, .6, .4, .2, 0)]
            g.tube(path, .0150, mat, 8)
    g.shade(45)
    P.geo(g)


def build(car):
    S, NAME, OUT, ATLAS = car.SHELL, car.NAME, car.OUT, car.ATLAS
    CI, RI, NX, NR, NC, SK, JS = S.CI, S.RI, S.NX, S.NR, S.NC, S.SK, S.JS
    AXF, AXR, WR, ZC, RA = S.AXF, S.AXR, S.WR, S.ZC, S.RA
    LAST, TL, KW = NR - 1, S.outline(S.SMAX)[1], S.outline(S.s_y(0))[0] / .861
    XWB = .580                                                   # the wheel boxes' inner wall
    YSM = S.cols["DF"][1][1] - .165                              # the side repeater, behind the front wheel
    root = cp.empty(NAME)
    G = S.ring()
    T = S.top(G)
    W = S.side(G, T)
    skin = cg.Skin(S)
    skin.ring = G
    skin.add(G, "ring")
    skin.add(T, "top")             # row j is ring column NX + j
    skin.add(W, "side", CI["WB"])
    for row in ("bi", "lb", "ch"):                                   # the creases
        skin.sharpen([G[RI[row]][c] for c in range(CI["LE"] + 1)])
        skin.sharpen([G[RI[row]][c] for c in range(CI["LR"], NC)])
    skin.sharpen([G[RI["li"]][c] for c in range(NC)])
    skin.sharpen([G[S.SHOULDER][c] for c in range(CI["LE"] + 2, CI["BX"] + 2)])
    skin.sharpen([G[LAST][c] for c in range(CI["WB"], CI["B1"] + 1)])
    skin.sharpen([T[c - NX][NX] for c in range(CI["WB"], CI["B1"] + 1)])
    for c in ("HR", "WB", "B1"):
        skin.sharpen(T[CI[c] - NX])
    skin.sharpen([T[j][S.CREASE] for j in range(2, CI["HR"] - NX + 1)])

    R_BI, R_LB, R_CH, R_MB, R_MT, R_LI, R_ML = (RI[k] for k in ("bi", "lb", "ch", "mb", "mt", "li", "ml"))
    DOOR_R0 = R_LI + 1
    def zone(f):
        _v, tag, r, c, sx = f
        s = "_L" if sx > 0 else "_R"
        if tag == "ring":
            if r < R_LB and c < CI["A0"]:
                return "bumper_front"
            if r < R_BI and c >= CI["B1"]:
                return "bumper_rear"
            if R_LB <= r < R_CH and c < CI["F1"]:
                return "grille"
            if R_LB <= r < R_CH and c < CI["FG"]:
                return car.strip
            if R_LB <= r < R_CH and c < CI["LE"]:
                return "headlamp" + s
            if r >= R_CH and c < NX:
                return "bonnet"
            if CI["DF"] <= c < CI["DR"] and r >= DOOR_R0:
                return "door" + s
            if CI["DR"] <= c < CI["DE"] and r >= DOOR_R0:
                return "rdoor" + s
            if car.tail_across and R_LB <= r < R_CH and c >= CI["SR"]:
                return "taillamp"
            if c >= CI["RC"] and r >= R_CH:
                return "boot"
            if c >= CI["R1"] and R_LB + 2 <= r < R_CH:
                return "boot"
            if R_LB <= r < R_CH and CI["SR"] <= c < CI["R1"]:
                return "taillamp" + s
            return "body"
        if tag == "top":                                             # its rows are the ring's columns, its columns run out from the middle
            cc = r + NX
            if cc < CI["HR"]:
                return "bonnet"
            if CI["WB"] <= cc < CI["WT"] and c < NX - 1:
                return "glass_front"
            if CI["BX"] <= cc < CI["B1"] and c < NX - 1:
                return "glass_rear"
            return "boot" if cc >= CI["B1"] else "body"
        if 1 <= r < SK - 2 and CI["GS"] <= c < CI["BF"]:
            return "doorglass" + s
        if 1 <= r < SK - 2 and CI["BG"] <= c < CI["GE"]:
            return "rdoorglass" + s
        if r < SK - 2:
            if CI["DF"] <= c < CI["DR"]:
                return "door" + s
            if CI["DR"] <= c < CI["DE"]:
                return "rdoor" + s
        return "body"

    skin.close(zone)
    V, F, ZONES = skin.V, skin.F, skin.zones
    seat, left, cell = skin.seat, skin.left, skin.cell
    along_skin = skin.along
    AT = {}                                                          # skin point -> (row, column, side) of the ring
    for r_ in range(NR):
        for c_ in range(NC):
            if G[r_][c_] is not None:
                for sx in (1, -1):
                    AT.setdefault(skin.vid((sx * G[r_][c_].x, G[r_][c_].y, G[r_][c_].z)), (r_, c_, sx))
    BVH = BVHTree.FromPolygons([tuple(v) for v in V], [f[0] for f in F])

    def whole(v, fi):
        """A ring point laid flat, both sides of the car at once: arc length from the car's end (right side negative), height."""
        r, c, sx = AT[v]
        s = S.col_s(c, V[v].z)
        return sx * (s if c < NC / 2 else S.SMAX - s), V[v].z

    def hit(at, way):
        """(point, outward normal) where a ray meets the skin."""
        p, n, _i, _d = BVH.ray_cast(Vector(at), Vector(way).normalized(), 6.0)
        return p, (n if n.dot(Vector(way)) < 0 else -n)

    def pt(r, c, f=0.0, inn=0.0, sx=1):
        """A point on the ring at row r, dense column c (fraction f toward the next row), set 'inn' into the body."""
        c0 = min(int(c), NC - 2)
        q = c - c0
        a = G[r][c0].lerp(G[r][c0 + 1], q)
        if f:
            a = a.lerp(G[r + 1][c0].lerp(G[r + 1][c0 + 1], q), f)
        t = (G[r][min(c0 + 1, NC - 1)] - G[r][max(c0 - 1, 0)])
        n = Vector((t.y, -t.x, 0)).normalized()
        a = a - n * inn
        return Vector((sx * a.x, a.y, a.z))

    def both_row(fn, c0, c1):
        """Points across the car from the right to the left: fn(c, sx)."""
        return [fn(c, -1) for c in range(c1, c0, -1)] + [fn(c, 1) for c in range(c0, c1 + 1)]

    def paint(fi):
        _v, t, r, c, _s = F[fi]
        if t == "top" and r + NX == CI["HR"]:
            return "Trim"
        if t == "side":
            if r == 0 and CI["DF"] <= c < CI["DE"]:
                return "Trim"
            if 1 <= r < SK - 2 and (CI["DF"] <= c < CI["GS"] or CI["GE"] <= c < CI["DE"] or car.black_post and CI["BF"] <= c < CI["BG"]):
                return "Trim"
        return car.paint(t, r, c, S)

    K = Kit()
    for n_, v_ in dict(S=S, G=G, T=T, W=W, skin=skin, V=V, F=F, ZONES=ZONES, CI=CI, RI=RI, NX=NX, seat=seat, left=left, cell=cell, along=along_skin, whole=whole, hit=hit, pt=pt,
                       both_row=both_row, ATLAS=ATLAS).items():
        setattr(K, n_, v_)
    RIGP = K.RIGP = {}
    LID = K.LID = Part()
    PANES = {}

    def body_back(fi):
        _v, t, r, c, _s = F[fi]
        if t == "ring" and not (CI["HR"] <= c < CI["B1"]):
            return "CarPaint"
        return "Interior"

    def no_back(fi):
        _v, t, r, c, _s = F[fi]
        return t == "ring" and (CI["DF"] <= c < CI["DE"]) and r < 3

    B = Part()
    OPEN = [fi for z in ("glass_front", "glass_rear", "taillamp_L", "taillamp_R", "taillamp") if z in ZONES for fi in ZONES[z]] + \
           [fi for z in ("headlamp_L", "headlamp_R") for fi in ZONES[z] if F[fi][3] >= CI["FC"]]
    INF, INR, _bc = Part(), Part(), Part()                           # inner front, inner rear; the cabin's lining
    _bf, _br = Part(), Part()

    def back_home(fi):
        _v, t, r, c, _s = F[fi]
        if t == "ring" and c < CI["HR"]:
            return _bf
        if t == "ring" and c >= CI["B1"]:
            return _br
        return _bc

    with skin.holes(OPEN):
        skin.skin_part(B, ZONES["body"], paint, depth=.020, flange=0.015, wall_mat="LampDark", back=body_back, skip_back=no_back, back_to=back_home)
    rim = [V[v] for z in ZONES if z.startswith(("taillamp", "headlamp")) for fi in ZONES[z] for v in F[fi][0]]
    for i, f in enumerate(B.f):                                      # the turned-in edge under the lamps' frames: dark, a painted one shines past it
        if B.mat[i] == "CarPaint" and not B.smooth[i] and all(min((B.v[k] - q).length for q in rim) < .027 for k in f):
            B.mat[i] = "LampDark"
    fit.absorb(B, _bc.coarse(.5))
    fit.absorb(INF, _bf.coarse(.25))
    fit.absorb(INR, _br.coarse(.25))

    # ---- windows and tail lamps: units of their own, seated in rounded openings ---------------------------------------------
    glass = {}
    for z, nm, foot, head in (("glass_front", "body_glass_front", T[CI["WB"] - NX][0], T[CI["WT"] - NX][0]), ("glass_rear", "body_glass_rear", T[CI["B1"] - NX][0], T[CI["BX"] - NX][0])):
        P = Part()
        row_ = [(p.x, p.dot((head - foot).normalized())) for p in T[CI["WB"] - NX]]
        foot_b = lambda x: float(np.interp(abs(x), [p[0] for p in row_], [p[1] for p in row_]))
        skin.window(ZONES[z], B, P, skin.on_plane((1, 0, 0), head - foot), .004, .058, car.frame if z == "glass_rear" else (lambda q: "Trim" if q[1] < foot_b(q[0]) + .03 else car.frame),
               .015, .0045, band=.026, n=8, rows=4)
        glass[nm] = (P, lambda p: (p.x, p.z * 1.4))
    LEAN = Vector((-.47, 0, .88)).normalized()                                           # the side windows' tumblehome
    # the middle pillar, behind the gap between the two doors: without it the sky shows through
    post = [(G[r][CI["DR"]], (G[r][CI["DR"] + 1] - G[r][CI["DR"] - 1]).normalized()) for r in range(2, NR)] + [(W[r][CI["DR"] - CI["WB"]], (W[r][CI["DR"] + 1 - CI["WB"]] - W[r][CI["DR"] - 1 - CI["WB"]]).normalized()) for r in range(1, SK)]
    for sx in (1, -1):
        for out_ in (True, False):
            rows_ = []
            for i, (p, along_) in enumerate(post):
                a, b = post[max(0, i - 1)][0], post[min(len(post) - 1, i + 1)][0]
                n = along_.cross(b - a).normalized()
                q = [p + along_ * d - n * (.028 if out_ else .050) for d in (-.050, .050)]
                rows_.append([B.vert((sx * v.x, v.y, v.z)) for v in q])
            for a, b in zip(rows_, rows_[1:]):
                q = [a[0], a[1], b[1], b[0]]
                B.face(q if (sx > 0) == out_ else q[::-1], "LampDark" if out_ else "Interior", None, not out_)

    # behind the corner where the rear bumper's end meets the tail lamp's panel
    for sx in (1, -1):
        net = [[B.vert(pt(r_, c_, 0, .036 if r_ < R_BI else .022, sx) - Vector((0, 0, .010 if r_ < R_BI else 0))) for c_ in range(CI["SR"] - 1, CI["SR"] + 3)] for r_ in range(R_BI - 1, R_BI + 2)]
        for a_, b_ in zip(net, net[1:]):
            for i_ in range(len(a_) - 1):
                q = [a_[i_], a_[i_ + 1], b_[i_ + 1], b_[i_]]
                B.face(q if sx > 0 else q[::-1], "LampDark", None, False)

    def tip_corners(Q):
        st = seat([fi for fi in left(ZONES["headlamp_L"]) if F[fi][3] >= CI["FC"]], along_skin)
        a1 = st.P[:, 0].max()
        L, tags = st.rounded(1e-5, lambda q: car.lamp_radii(q, a1))
        st.opening(Q, L, tags, "CarPaint", depth=.012, only=lambda q: q[0] > a1 - .105)

    Q = Part()
    tip_corners(Q)
    fit.absorb(B, Q)
    fit.absorb(B, fit.mirror(Part, Q))
    PANES.update(car.tail(K, B))                                      # the tail lamps go into the body; their panes come back by side

    # wheel arches: the skin's edge turned in, a liner, the inner wall
    AR = []
    LIP_F, LIP_R = Part(), Part()                                     # the arches' turned-in edge along the bumpers: it comes off with them
    for ax, c0, cm, c1, row in S.ARCH:
        r1 = RI[row]
        edge = [G[r][c0] for r in range(0, r1 + 1)] + [G[r1][c] for c in range(c0 + 1, c1)] + [G[r][c1] for r in range(r1, -1, -1)]
        AR.append((ax, edge))
        for sx in (1, -1):
            e0 = [B.vert((sx * p.x, p.y, p.z)) for p in edge]
            e1 = [B.vert((sx * (p.x - .026), p.y, p.z)) for p in edge]
            e1b = [B.vert((sx * (p.x - .026), p.y, p.z)) for p in edge]
            e2 = [B.vert((sx * XWB, ax + (p.y - ax) * 1.02, ZC + (p.z - ZC) * 1.02)) for p in edge]
            for i in range(len(edge) - 1):
                q = [e0[i], e0[i + 1], e1[i + 1], e1[i]]
                q2 = [e1b[i], e1b[i + 1], e2[i + 1], e2[i]]
                if sx < 0:
                    q.reverse()
                    q2.reverse()
                m = B.v
                n = (m[q[1]] - m[q[0]]).cross(m[q[2]] - m[q[0]])
                c_ = (m[q[0]] + m[q[2]]) / 2
                if n.dot(Vector((0, ax - c_.y, ZC - c_.z))) < 0:
                    q.reverse()
                n = (m[q2[1]] - m[q2[0]]).cross(m[q2[2]] - m[q2[0]])
                if n.dot(Vector((0, ax - c_.y, ZC - c_.z))) < 0:
                    q2.reverse()
                own = LIP_F if ax < 0 and i < R_LB else LIP_R if ax > 0 and i >= len(edge) - 1 - R_BI else None
                if own:
                    own.face([own.vert(m[v]) for v in q], "CarPaint", None, False)
                else:
                    B.face(q, "CarPaint", None, False)
                B.face(q2, "LampDark")
                I_ = INF if ax < 0 else INR
                I_.face([I_.vert(m[i_]) for i_ in reversed(q2)], "CarPaint" if ax < 0 else "Underbody")      # the liner's other side
            inner = [B.v[i] for i in e2]
            for a, b in zip(inner, inner[1:]):
                for flip, mt in ((False, "Underbody"), (True, "CarPaint" if ax < 0 else "Underbody")):
                    I_ = B if not flip else INF if ax < 0 else INR
                    tri = [I_.vert(a), I_.vert(b), I_.vert((sx * XWB, ax, ZC - .06))]
                    n = (I_.v[tri[1]] - I_.v[tri[0]]).cross(I_.v[tri[2]] - I_.v[tri[0]])
                    if (n.x * sx < 0) != flip:
                        tri.reverse()
                    I_.face(tri, mt, None, False)

    Z_BAY, X_BAY, Y_RAD, Y_FW, YB = 0.270, .560, -TL + .340, S.cols["HR"][1][1] - .030, S.back(0)[0]
    ZCOWL = S.foot(0)[1]
    def nose(x):
        """The nose's skin at x on the bumper's height."""
        return S.outline(S.s_nose(abs(x)))[1]

    def tail(x):
        return S.outline(S.s_tail(abs(x)))[1]

    g = Geo()
    for sx in (1, -1):                                               # the bay's sides, strut towers
        rows = []
        for c in thin(range(NX, CI["HR"] + 1), 8):
            e = G[LAST][c]
            zt, y = e.z - 0.016, max(e.y, Y_RAD)
            rows.append([Vector((sx * x, y, z)) for x, z in ((e.x + 0.012, zt), (e.x - 0.035, zt - 0.006), (X_BAY + 0.02, min(0.700, zt - 0.045)), (X_BAY, Z_BAY))])
        sheet(g, rows, "CarPaint", lambda c, sx=sx: Vector((-sx, 0, .6)))
        zs = S.HOOD_Z(AXF) - 0.085
        g.cyl((sx * .620, AXF + .02, 0.70), (sx * .620, AXF + .02, zs), 0.096, "CarPaint", 10, r1=0.084, caps=False)
        g.cyl((sx * .620, AXF + .02, zs - .004), (sx * .620, AXF + .02, zs + .004), 0.080, "BeamSteel", 10)
    g.poly([(-X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_FW, Z_BAY), (-X_BAY, Y_FW, Z_BAY)], "EngineBay", (0, 0, 1))
    sheet(g, [[Vector((x, Y_FW - y, z)) for x in (-.735 * KW, -.37 * KW, 0, .37 * KW, .735 * KW)] for y, z in ((.05, ZCOWL - .035), (0, .74), (0, Z_BAY))], "CarPaint", (0, -1, 0), other="Interior")
    hr = [T[CI["HR"] - NX][i] for i in (0, 3, 6, 8, 10)]
    hr = [(-1, q) for q in hr[:0:-1]] + [(1, q) for q in hr]
    sheet(g, [[Vector((s * p.x, p.y + .002, p.z - .016)) for s, p in hr], [Vector((s * p.x, min(p.y + .05, Y_FW - .005), ZCOWL - .035)) for s, p in hr]], "CarPaint", (0, -.3, 1))
    slam0 = both_row(lambda c, s: pt(R_CH, c, 0, .022, s) + Vector((0, 0, -.002)), 0, CI["FC"])
    slam0 = thin(slam0, 9)
    slam1 = [Vector((p.x * (0.97 if abs(p.x) > .5 else 1), max(Y_RAD, p.y + .02), .700)) for p in slam0]
    sheet(g, [slam0, slam1, [Vector((p.x, p.y, .650)) for p in slam1]], "CarPaint", (0, .5, 1))
    for s in (1, -1):                                                # radiator frame, legs, crush cans
        g.box((s * .450, Y_RAD - .016, .215) if s > 0 else (-.560, Y_RAD - .016, .215), (.560, Y_RAD + .012, .664) if s > 0 else (-.450, Y_RAD + .012, .664), "CarPaint")
        lo, hi = sorted((s * .400, s * .490))
        g.box((lo, Y_RAD + .010, .375), (hi, AXF - .258, .485), "CarPaint")
        g.box((lo + .005, nose(.45) + .099, .414), (hi - .005, Y_RAD - .016, .496), "EngineMetal")
    g.box((-.560, Y_RAD - .030, .200), (.560, Y_RAD + .020, .248), "Chassis")
    xs = np.linspace(-.610, .610, 9)
    fs = g.sweep([Vector((x, nose(x) + .090, .455)) for x in xs], [(0.022, 0.046), (0.004, 0.012), (0.004, -0.012), (0.022, -0.046), (-0.018, -0.046), (-0.018, 0.046)], "BeamSteel", up=(0, 0, 1))
    g.shade(35, fs)
    g.box((-.700, Y_RAD - .03, .300), (-.610, Y_RAD + .10, .470), "Reservoir")
    INF.geo(g)
    for s in (1, -1):                                                # radiator from the front, the fans from the engine's side
        a, b = sorted((0.0, s * .450))
        picture(INF, "rad", [(a, Y_RAD, .250), (b, Y_RAD, .250), (b, Y_RAD, .625), (a, Y_RAD, .625)], s < 0)
        picture(INF, "fan", [(b, Y_RAD + .045, .262), (a, Y_RAD + .045, .262), (a, Y_RAD + .045, .655), (b, Y_RAD + .045, .655)], s < 0)
    g = Geo()
    g.box((-.440, Y_RAD + .030, .640), (.440, Y_RAD + .050, .672), "EngineBlock")
    # the engine: a V8 along the car, its two banks, the plenum between them
    ye0, ye1 = Y_RAD + .20, Y_RAD + .86
    ze = S.HOOD_Z(ye0 + .10) - .085
    g.rbox((-.230, ye0, .340), (.230, ye1, .560), "EngineBlock", .030, 1)
    for s in (1, -1):
        lo, hi = sorted((s * .130, s * .330))
        g.rbox((lo, ye0 + .02, .540), (hi, ye1 - .04, .690), "EngineMetal", .025, 1)
        lo, hi = sorted((s * .335, s * .385))
        g.box((lo, ye0 + .06, .430), (hi, ye1 - .10, .560), "EngineMetal")
    g.box((-.140, ye0 + .05, .560), (.140, ye0 + .42, ze - .004), "EnginePlastic")
    g.tube([(0, ye0 + .05, ze - .06), (.16, ye0 - .04, ze - .07), (.34, ye0 - .08, ze - .10)], .042, "Hose", 6)
    g.box((.350, ye0 - .06, .420), (.520, ye0 + .14, .640), "Battery")
    g.box((-.540, ye0 - .06, .420), (-.360, ye0 + .20, .670), "EnginePlastic")
    INF.geo(g)
    picture(INF, "cover", [(-.135, ye0 + .055, ze), (.135, ye0 + .055, ze), (.135, ye0 + .415, ze), (-.135, ye0 + .415, ze)])

    # ---- behind the rear bumper and under the boot lid
    Z_BOOT, XB = 0.430, .570
    bg = Geo()
    for sx in (1, -1):
        rows = []
        for c in thin(range(CI["B1"], CI["RC"] + 1), 5):
            e = G[LAST][c]
            rows.append([Vector((sx * e.x + sx * .010, e.y, e.z - .016)), Vector((sx * .600, min(e.y, TL - .247), .840)), Vector((sx * XB, min(e.y, TL - .257), .815)), Vector((sx * XB, min(e.y, TL - .267), Z_BOOT))])
        sheet(bg, rows, "BootLiner", lambda c, sx=sx: Vector((-sx, 0, .5)), other="CarPaint")
    b1 = [T[CI["B1"] - NX][i] for i in (0, 4, 7, 10)]
    fr = [(-1, q) for q in b1[:0:-1]] + [(1, q) for q in b1]
    sheet(bg, [[Vector((s * p.x, p.y - .006, p.z - .016)) for s, p in fr], [Vector((s * min(p.x, XB), min(p.y, YB - .12) + .02, .80)) for s, p in fr],
               [Vector((s * min(p.x, XB), YB - .18, Z_BOOT)) for s, p in fr]], "BootLiner", (0, 1, .4))

    def lid_edge(c, s):
        return pt(R_CH if c < CI["R1"] or "taillamp" in ZONES else R_LB + 2, c, 0, .016, s) + Vector((0, 0, .002))

    le = [lid_edge(c, 1) for c in (CI["RC"], CI["R2"])] + [pt(R_CH, CI["R1"], 0, .016, 1)] + [lid_edge(c, 1) for c in (CI["R1"], CI["R0"])]
    le = le + [Vector((-p.x, p.y, p.z)) for p in le[-2::-1]]
    sheet(bg, [le, [Vector((p.x * .96, min(p.y - .05, TL - .237), p.z - .006)) for p in le], [Vector((max(-XB, min(XB, p.x)), TL - .262, Z_BOOT)) for p in le]], "BootLiner", (0, -1, .6), other="CarPaint")
    bg.box((-XB, YB - .18, Z_BOOT - .006), (XB, TL - .262, Z_BOOT), "BootLiner")

    def tail_in(x, z):
        return Vector((x, tail(x) - .128, z))

    sheet(bg, [[tail_in(x, z) for x in np.linspace(-.660 * KW, .660 * KW, 9)] for z in (.345, .655)], "CarPaint", (0, 1, 0))
    for s in (1, -1):
        e = tail_in(.660 * KW, .4)
        sheet(bg, [[Vector((s * .660 * KW, y, z)) for y in (e.y, AXR + RA + .02)] for z in (.345, .655)], "CarPaint", (s, 0, 0))
        lo, hi = sorted((s * .440, s * .550))
        bg.box((lo, tail(.5) - .130, .410), (hi, tail(.5) - .078, .530), "EngineMetal")
    fs = bg.sweep([Vector((x, tail(x) - .062, .470)) for x in np.linspace(.625, -.625, 9)], [(.022, .052), (.004, .012), (.004, -.012), (.022, -.052), (-.018, -.052), (-.018, .052)],
                  "BeamSteel", up=(0, 0, 1))
    bg.shade(35, fs)
    bg.cyl((-.150, TL - .50, .300), (-.150, TL - .50, .425), .200, "Underbody", 14)
    INR.geo(bg)

    body = K.body = B.build("body", root)
    for nm, (P, uv) in glass.items():
        P.build(nm, body, uv)
    for s_ in "LR":
        PANES[s_].build("body_glass_tail_" + s_, body, lambda p: (p.x + p.y, p.z))
    INF.build("body_inner_front", body)
    INR.build("body_inner_rear", body)

    P = skin.panel(ZONES["bonnet"], paint)
    P.build("body_panel_bonnet", body)
    cp.PROTECT.append("body_panel_bonnet")

    # front bumper
    ZF = ZONES["bumper_front"]
    mouths = car.mouths(K, ZF)                                       # [(cells, radius, strips, both sides at once)]
    hole = {fi for cells, *_r in mouths for fi in cells}
    P = Part()
    with skin.holes(hole):
        skin.skin_part(P, [fi for fi in ZF if fi not in hole], paint, back="PanelCavity", flange=.010)

    def intake(Q, cells, radii, deep, n):
        """A rounded opening with dark walls, the mesh a little way in and the radiator at its end."""
        st = seat(cells, whole)
        L, tags = st.rounded(.0020, radii)
        st.opening(Q, L, tags, "CarPaint", depth=.016)
        LI = st.inset(L, .0015)
        st.ring(Q, [(LI, -.012), (LI, -deep)], "LampDark", smooth=False)
        st.ladder(Q, LI, n, 4, "LampMesh", lambda q, e, x, f: -.0180, close=False, face_uv=ATLAS.mesh_uv, exact=True)
        z0, z1 = LI[:, 1].min(), LI[:, 1].max()
        st.ladder(Q, st.inset(LI, -.002), n, 2, "core", lambda q, e, x, f: -deep, close=False, uv=lambda a, f: ATLAS.uv("core", a, .12 + .62 * f), exact=True)

    for cells, rad_, n_, across in mouths:
        if across:
            intake(P, cells, lambda q, r=rad_: r, .062, n_)
        else:
            twice(P, lambda Q, r=rad_, n=n_, k=left(cells): intake(Q, k, lambda q: r, .060, n))
    k = Part()                                                       # its openings from behind
    for fi in hole:
        k.face([k.vert(V[v] - skin.CN[(fi, v)] * .068) for v in reversed(F[fi][0])], "PanelCavity")
    if k.f:
        fit.absorb(P, k.coarse(.2))
    fit.absorb(P, LIP_F)
    car.front(K, P)
    P.build("body_panel_bumper_front", body)

    # rear bumper: the number plate's recess
    ZR_ = ZONES["bumper_rear"]
    plate = {fi for fi in ZR_ if R_ML + 1 <= cell(fi)[0] < RI["bt"] - 1 and cell(fi)[1] >= CI["R1"] + 1} if car.plate_recess else set()
    P = Part()
    with skin.holes(plate):
        skin.skin_part(P, [fi for fi in ZR_ if fi not in plate], paint, back="PanelCavity")
    if plate:
        skin.recess(P, list(plate), 0.026, "CarPaint", "CarPaint", -BACK)
    fit.absorb(P, LIP_R)
    P.build("body_panel_bumper_rear", body)

    with skin.holes([fi for z in ZONES if z.startswith("taillamp") for fi in ZONES[z]]):
        P = skin.panel(ZONES["boot"], paint)
    car.boot(K, P)
    fit.absorb(P, LID)
    fit.absorb(P, fit.mirror(Part, LID))
    P.build("body_panel_boot", body)
    # doors with their glass
    belt = lambda n: S.cols[n][1][1]
    DOORS = {"door": ("doorglass_", belt("DR") - .115, lambda q, hi: .016),
             "rdoor": ("rdoorglass_", belt("DE") - .200, lambda q, hi: car.rear_glass_r(q, hi))}

    def side_x(y, z):
        p, _n = hit((3, y, z), (-1, 0, 0))
        return p.x

    for nm, (gz, yh, rad) in DOORS.items():
        DQ, DG = Part(), Part()
        cells = ZONES[gz + "L"]
        hi = max(V[v].dot(LEAN) for fi in cells for v in F[fi][0])
        skin.window(cells, DQ, DG, skin.on_plane((0, 1, 0), LEAN), .003, lambda q: rad(q, hi), "Trim", .013, .0034, turn=16.0, n=9, rows=3)
        for s, sx in (("L", 1), ("R", -1)):
            P = Part()
            with skin.holes(ZONES[gz + s]):
                skin.skin_part(P, ZONES[nm + "_" + s], paint, back=lambda fi: "Interior", wall_mat="LampDark")
            fit.absorb(P, DQ if sx > 0 else fit.mirror(Part, DQ))
            g = Geo()
            zh = S.EZ(yh) - .150
            x0 = side_x(yh, zh)
            g.rbox((sx * (x0 - .020), yh - .078, zh - .019), (sx * (x0 + .0060), yh + .078, zh - .006), "LampDark", .004, 1)        # the hollow under the bar
            g.rbox((sx * (x0 - .010), yh - .092, zh - .012), (sx * (x0 + .022), yh + .092, zh + .020), car.handle, .010, 1)
            x1 = side_x(yh - .45, .45)
            lo, hi_ = sorted((sx * (x1 - .105), sx * (x1 - .150)))
            g.box((lo, yh - .66, .450), (hi_, yh - .10, .520), "Dash")                                                             # its card inside
            g.shade(35)
            P.geo(g)
            car.door(K, P, nm, sx)
            P.build("body_panel_%s_%s" % (nm, s), body)
            (DG if sx > 0 else fit.mirror(Part, DG)).build("body_panel_%s_%s_glass" % (nm, s), body, lambda p: (p.y, p.z))

    P = Part()
    car.grille(K, P)
    k = Part()
    for fi in ZONES["grille"]:
        k.face([k.vert(V[v] + BACK * .060) for v in reversed(F[fi][0])], "PanelCavity")
    fit.absorb(P, k.coarse(.3))
    P.build("body_panel_grille", body)

    # head lamps
    H, L_ = Part(), Part()
    zl = left(ZONES["headlamp_L"])
    _c = seat(zl, along_skin).P
    ca = _c[:, 0].max()
    cdir = (BACK * .86 + Vector((-.50, 0, 0))).normalized()
    st, N, rib, (cut, args) = skin.lamp_unit(H, L_, zl, lambda q: car.lamp_radii(q, ca), cdir, .050, "lamp", 9, "GlassLamp", lean=car.lamp_split[0], split=car.lamp_split[1], exact=True)
    P = Part()
    st.ladder(P, N, 7, [0, .12, .88, 1], "LampShell", glow(rib), keep=lambda x, f: x > cut + .0013, **args)
    RIGP["TurnFront"] = P
    g = Geo()                                                        # the lamp's inner end and its roof, dark: the housing leans inward there
    end_ = [pt(r, CI["FG"], 0, .004) + Vector((.006, 0, 0)) for r in range(R_LB, R_CH + 1)]
    roof_ = [pt(R_CH, c, 0, .004) - Vector((0, 0, .006)) for c in range(CI["FG"], CI["LE"])]
    g.grid([end_, [p + cdir * .062 + Vector((.026, 0, 0)) for p in end_]], "LampBlack", (1, 0, 0))
    g.grid([roof_, [p + cdir * .060 for p in roof_]], "LampBlack", (0, 0, -1))
    H.geo(g)
    k = Part()                                                       # and all of it once more behind the reflector, whose slanted end leaves a corner open
    for fi in zl:
        k.face([k.vert(V[v] + cdir * .076) for v in F[fi][0]], "LampBlack")
    fit.absorb(H, k)
    car.lamp(K, H, st, N)
    for s, m in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
        m(H).build("body_panel_headlamp_" + s, body)
        m(L_).build("body_panel_headlamp_%s_glass" % s, body, lambda p: (p.x, p.z))
    x = S.outline(S.s_y(YSM))[0] + .002                                   # the side repeater's lit shell, 3 mm out of it all round
    g = Geo()
    g.rbox((x - .001, YSM - .0315, .6725), (x + .0092, YSM + .0295, .7015), "LampShell", .004, 1)
    RIGP["TurnSide"] = Part().geo(g)
    rig = cp.empty("LampRig", root)
    for nm in [n for n in ("Headlight", "TurnFront", "TurnSide", "Brake", "TurnRear", "Reverse") if n in RIGP]:
        RIGP[nm].build(nm + "_L", rig)
        fit.mirror(Part, RIGP[nm]).build(nm + "_R", rig)

    # mirrors
    g = Geo()
    yg = belt("GS")
    xg, zg = S.EX(yg), S.EZ(yg)
    x0, x1, y0, y1, z0, z1 = xg + .060, xg + .235, yg - .045, yg + .065, zg + .008, zg + .126
    m_ = Geo()
    m_.rbox((x0, y0, z0), (x1, y1, z1), car.mirror, .038, 2)
    cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
    for v in m_.bm.verts:
        t = max(0.0, min(1.0, (v.co.y - y0) / (y1 - y0)))
        k = lerp(.62, 1.0, t ** .5)
        v.co.x, v.co.z = cx + (v.co.x - cx) * k, cz + (v.co.z - cz) * k
        v.co.y += .16 * (v.co.x - x0)
    m_.shade(50)
    g.stamp(m_)
    m_.bm.free()
    out = [(p.x, p.y) for p in sk.round_poly([(x0 + .014, z0 + .012), (x1 - .014, z0 + .012), (x1 - .014, z1 - .012), (x0 + .014, z1 - .012)], [.028] * 4, 3)]
    g.poly([(a, y1 + .0015 + .16 * (a - x0), b) for a, b in out], "Mirror", (0, 1, 0))
    g.bar((xg - .025, y0 - .010, zg + .016), (x0 + .03, y0 + .045, zg + .033), .070, .036, car.mirror, (0, 0, 1), .012)
    cp.side_pair(g, "body_panel_mirror", body)

    # small parts on the body
    d = Geo()
    fy = lambda x: S.foot(x / S.EX(belt("WB")))[0]
    SG = cp.Surf(bpy.data.objects["body_glass_front"], body)
    cp.wiper(d, SG, (.60, fy(.60) + .090), (.18, fy(.18) + .060), blade=.56)
    cp.wiper(d, SG, (-.06, fy(.06) + .040), (-.46, fy(.46) + .085), blade=.52)
    for s in (1, -1):
        x = S.outline(S.s_y(YSM))[0] + .002
        lo, hi = sorted((s * (x - .006), s * (x + .0062)))            # the side repeater
        d.rbox((lo, YSM - .029, .6750), (hi, YSM + .027, .6990), "LensAmber", .004, 1)
    for x_, y_, z_, r_ in car.pipes:
        lo, hi = sorted((x_ - .16, x_ + .10)) if x_ > 0 else sorted((x_ + .16, x_ - .10))
        d.rbox((lo, TL - .56, .185), (hi, TL - .26, .300), "Exhaust", .045, 1)
    car.details(K, d)
    Part().geo(d).build("body_details", body)
    d = Geo()                                                        # the tail pipes by themselves: the garage changes them
    for x_, y_, z_, r_ in car.pipes:
        cp.exhaust_tip(d, (x_, y_, z_), r=r_, length=.22, N=16)
    Part().geo(d).build("body_exhaust", body)
    for i_, (x_, y_, z_, r_) in enumerate(car.pipes):
        cp.exhaust_mouth(i_ + 1, (x_, y_, z_), r_, body)
    car.lightbar(K)

    # ---- cabin ----------------------------------------------------------------------------------------------------------------
    it = Geo()
    ZFL, YF, YS, YR = .230, Y_FW, AXR - RA - .030, car.seat_back                       # floor, front wall, where the wheel boxes begin, the rear seat's back
    XI = .700 * KW
    XF, XG, YQ, YC = .755 * KW, .712 * KW, S.back(1)[0] - .030, S.back(0)[0] - .055
    ZQ = S.EZ(1.0) - .020
    DY0 = belt("DF") + .145
    DASH1 = belt("DR") - .77
    it.poly([(-XI, YF, ZFL), (XI, YF, ZFL), (XI, YS, ZFL), (XWB, YS, ZFL), (XWB, YR, ZFL), (-XWB, YR, ZFL), (-XWB, YS, ZFL), (-XI, YS, ZFL)], "Interior", (0, 0, 1))
    for s in (1, -1):
        it.grid([[(s * XI, y, ZFL) for y in (YF, DY0)], [(s * XI, y, .86) for y in (YF, DY0)]], "Interior", (-s, 0, 0))
        it.grid([[(s * XI, y, ZFL) for y in (DY0, 0, YS - .21)], [(s * XF, y, .330) for y in (DY0, 0, YS - .21)]], "Interior", (-s, 0, 0))
        low_ = [(XI, YS - .21), (XI, YS), (XWB, YS), (XWB, YR)]
        it.grid([[(s * x, y, ZFL) for x, y in low_], [(s * x, y, .80) for x, y in low_]], "Interior", lambda c, s=s: Vector((-s, -.4, 0)), smooth=False)
        it.poly([(s * XWB, YS, .80), (s * XI, YS, .80), (s * XI, YR, .80), (s * XWB, YR, .80)], "Interior", (0, 0, 1))
        it.grid([[(s * XG, y, .80) for y in (YS - .03, .5 * (YS + YR), YR, YQ)], [(s * x, y, ZQ) for x, y in ((XG, YS - .03), (XG, .5 * (YS + YR)), (XG, YR), (XG - .012, YQ))]], "Interior", (-s, 0, 0))
        it.rbox((s * .725 * KW, DY0 + .04, .300), (s * .790 * KW, YS - .21, .320), "Trim", .006, 1)                                          # sill plate
    it.poly([(-XG, YR, ZFL), (XG, YR, ZFL), (XG, YR, ZQ), (-XG, YR, ZQ)], "Interior", (0, -1, 0))
    it.poly([(-XG, YR, ZQ), (XG, YR, ZQ), (XG - .02, YQ, ZQ + .005), (.50, YC, ZQ + .015), (-.50, YC, ZQ + .015), (-XG + .02, YQ, ZQ + .005)], "Interior", (0, 0, 1))      # the shelf under the rear window
    DX, DZ = .370, car.dash_z
    cp.dashboard(it, YF + .015, DASH1, DZ, .68 * KW, .50, cluster_x=DX)
    cp.steering_wheel(it, (DX, DASH1 + .125, DZ - .075), tilt=22.0, r=.185, spokes=3, column=.20)
    for s in (1, -1):
        cp.seat(it, s * DX, belt("DR") - .385, .480, w=.53, cushion=.48, back_h=.60, recline=18.0, bolster=.045)
    cp.seat(it, 0.0, YR - .56, .490, w=1.16, cushion=.44, back_h=.50, recline=18.0, bench=True)
    it.rbox((-.090, DASH1 - .09, ZFL), (.090, belt("DR") + .10, .450), "Dash", .03)
    it.rbox((-.080, DASH1 + .06, .450), (.080, DASH1 + .30, .560), "Trim", .012, 1)                 # the radio stack between the seats
    cp.rearview_mirror(it, (0.0, S.roof[0][0] - .035, S.roof[0][1] - .085))
    it.to_object("body_interior", body)

    # ---- underside ------------------------------------------------------------------------------------------------------------
    u_ = Geo()
    zu = .200
    half = []
    for c in range(NC):
        p = G[0][c]
        if p is None:
            continue
        half.append(p)
    ys = sorted({round(p.y, 3) for p in half})
    for ax0, ax1 in ((-TL + .18, AXF - RA), (AXF + RA, AXR - RA), (AXR + RA, TL - .48)):
        pts = [p for p in half if ax0 - .03 <= p.y <= ax1 + .012 and abs(p.x) > .60]
        pts.sort(key=lambda p: p.y)
        if len(pts) > 1:
            u_.grid([[(-p.x + .004, p.y, p.z + .010) for p in pts], [(p.x - .004, p.y, p.z + .010) for p in pts]], "Underbody", (0, 0, -1), smooth=False)
    for ax in (AXF, AXR):
        u_.poly([(-XWB, ax - RA, zu), (XWB, ax - RA, zu), (XWB, ax + RA, zu), (-XWB, ax + RA, zu)], "Underbody", (0, 0, -1))
    u_.rbox((-.15, AXF - .10, .125), (.15, AXF + .45, .200), "Chassis", .03)
    u_.rbox((-.11, AXF + .45, .13), (.11, AXF + .95, .19), "Chassis", .03)
    u_.cyl((0, AXF + .95, .160), (0, AXR - .12, .165), .030, "Chassis", 6)
    u_.ball((0, AXR, .185), .075, "Chassis", 8, 4)
    for s in (1, -1):
        u_.cyl((s * .08, AXR, .185), (s * .70, AXR, WR), .022, "Chassis", 8)
        u_.cyl((s * .50, AXR - .20, .185), (s * .69, AXR, WR - .10), .024, "Chassis", 8)
        u_.cyl((s * .47, AXF, .230), (s * .70, AXF, WR), .020, "Chassis", 8)
        u_.cyl((s * .47, AXF + .16, .185), (s * .69, AXF, WR - .10), .024, "Chassis", 8)
    for x_, y_, z_, r_ in car.pipes:
        s = 1 if x_ > 0 else -1
        u_.tube([(s * .16, AXF + .40, .165), (s * .25, AXF + .85, .150), (s * .25, AXR - .45, .150), (s * .36, AXR + .15, .215), (x_ * .86, TL - .50, .240)], .028, "Exhaust", 6)
        u_.tube([(x_, TL - .28, z_), (x_, TL - .18, z_)], r_ * .8, "Exhaust", 8)
    Part().geo(u_).build("body_under", body)

    wheel = dict(R=WR, N=40, valve=False, **car.wheel)
    cw.add_wheels(root, wheel, wheel, *car.tracks, AXF, AXR)
    cg.finish(root, rig, NAME, OUT, (WR, wheel["W"], wheel["rim_R"]), (DX, DZ + .022), interior=.40, panels=cp.PANELS4)
    cg.save(OUT)
