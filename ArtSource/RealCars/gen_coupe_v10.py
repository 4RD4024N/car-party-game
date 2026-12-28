"""
The long-bonnet ten-cylinder coupe of the nineties (coupe-v10), built from nothing:

  blender -b --python gen_coupe_v10.py -- <out .blend>

coupe_v10_shell.py holds the outer skin; how it is cut, seated, checked and saved is cargrid.py's; the openings are outlines drawn on the
skin, as in gen_coupe_fd.py. This car's own: a bonnet in one piece with the front wings, deep scoops behind the front wheels that the door
runs into, almond lamps across the bonnet's seam, a hatch that is nearly all glass and runs out in the tail's lip. No badges.
"""
import bpy, bmesh, math, os, sys
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import carparts as cp
import carwheels as cw
import carheadlamps as hl
import cargrid as cg
import carfit as fit
import coupe_v10_shell as S
from caratlas import Atlas, KIND, GLOSS, RUBBER, TILES
from cargrid import Part, glow, picture, sheet, thin, lerp, sm
from carfit import soft, oval, drawn
from coupe_v10_shell import CI, RI, NX, NR, NC, SK, JS, AXF, AXR, WR, ZC, RAF, RAR

Geo = cp.Geo
NAME = "coupe-v10"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None


class Mine(Atlas):
    """This car's own pictures."""

    def _tail(self, s, t):
        """The red pill, s 0 its inner end: pressed glass, a thin line down it and one along its foot, the reflector below."""
        rib = self._prisms(s * 7.0, t * 2.2, 5)
        c = np.array((.36, .009, .009)) * (.70 + .34 * rib)[..., None]
        for k in (.27, .70):                                     # the bulbs' bowls
            c = c + np.array((.24, .016, .010)) * np.exp(-((s - k) / .10) ** 2 - ((t - .62) / .24) ** 2)[..., None]
        c = self._mix(c, np.array((.30, .008, .008)) * (.7 + .5 * self._prisms(s * 16, t * 5, 5))[..., None], 1 - self._step(t, .27, .02))
        return self._mix(c, (.030, .004, .004), np.maximum(self._band(s, .452, .460, .003), self._band(t, .262, .285, .012)) * .85)

    def _turn(self, s, t):
        """The slim pill under it, s 0 its inner end: clear for reversing, amber outside."""
        flute = .78 + .30 * (np.sin(s * np.pi * 2 * 44) > 0)
        c = self._mix(np.array((.50, .51, .52)) * flute[..., None], np.array((.74, .23, .014)) * (.72 + .32 * self._prisms(s * 6, t * 1.1, 5))[..., None], self._step(s, .455, .008))
        return self._mix(c, (.02, .02, .02), self._band(s, .449, .461, .004))

    def _lamp(self, s, t):
        """The reflector under the clear cover, s 0 its inner tip: upright flutes, smooth and darker where the projectors stand."""
        flute = .5 + .5 * np.cos(s * math.pi * 2 * 40)
        c = np.array((.62, .64, .67)) * (.52 + .40 * flute * self._step(.42 - s, 0, .12) + .22 * t)[..., None]
        c = self._mix(c, (.34, .35, .37), self._band(s, .42, .97, .06) * .75)
        return self._mix(c, (.10, .10, .11), 1 - self._band(t, .03, .97, .05))

    def _corner(self, s, t):
        """The fog lamp: upright flutes over a bright bowl, the bulb's dark shade in the middle."""
        x, y = (s - .5) * 2, (t - .5) * 2
        r = np.hypot(x, y)
        flute = .5 + .5 * np.cos(x * math.pi * 13)
        c = np.array((.34, .37, .40)) * ((.46 + .42 * flute) * (1.12 - .45 * r))[..., None]
        return self._mix(c, (.10, .105, .115), np.clip(1.25 - np.hypot(x * 1.2, y * 1.6) / .26, 0, 1))

    def _core(self, s, t):
        """The radiator deep in the mouth: fine dark fins, thin tubes."""
        c = np.repeat((.006 + .009 * (.5 + .5 * np.sin(s * np.pi * 2 * 110)))[..., None], 3, 2)
        return self._mix(c, (.022, .023, .025), (1 - self._band((t * 9) % 1, .16, .84, .06)) * .8)


cp.reset()
ATLAS = Mine(NAME)
KIND.update({k: RUBBER for k in ("Seat", "Carpet", "Interior")})
for k in ("LensRed", "LensAmber", "LensRedDeep"):
    KIND[k] = GLOSS
for k in ("tail", "turn"):
    x_, y_, w_, h_ = TILES[k]
    ATLAS.alpha[y_:y_ + h_, x_:x_ + w_] = GLOSS
cg.materials(ATLAS, Rim=((.560, .570, .590), .8, .22), RimShade=((.330, .335, .345), .6, .45), TrimGrey=((0.060, 0.061, 0.064), 0.0, 0.65), BeamSteel=((0.50, 0.52, 0.55), 0.0, 0.50), Gloss=((.0065, .0065, .0075), 0.0, .2),
             Seat=((.017, .017, .018), 0.0, 0.70), Carpet=((.024, .024, .025), 0.0, .95), Caliper=((.050, .052, .056), 0.0, .5), Interior=((0.020, 0.020, 0.022), 0.0, 0.75))
cp.mat("GlassLamp", (.34, .39, .43), 0.0, .05, .04)              # clearer glass and a brighter reflector than the shared ones
cp.mat("LampSilver", (.90, .91, .93), 0.0, .25)
hl.materials()
root = cp.empty(NAME)
LAST = NR - 1

# ---- the whole skin, both sides ------------------------------------------------------------------------------------------
G, T, W = S.build()
print("FAIR moved", ["%.1f mm" % (d * 1000) for d in S.FAIRED])
skin = cg.Skin(S)
skin.add(G, "ring")
skin.add(T, "top")
skin.add(W, "side", CI["WB"])
R_LI, R_L2, R_SL, R_M0, R_M1, R_M2, R_AR, R_WD, R_ST, R_HI = (RI[k] for k in ("li", "l2", "sl", "m0", "m1", "m2", "ar", "wd", "st", "hi"))
skin.sharpen([G[LAST][c] for c in range(CI["WB"], CI["BX"] + 1)])   # the belt under the windows
skin.sharpen([G[LAST][c] for c in range(CI["RC"], NC)])          # the tail's lip
skin.sharpen([G[r][CI["RC"]] for r in range(R_AR, NR)])          # the rear wing's edge
skin.sharpen([G[R_AR][c] for c in range(CI["RC"], NC)])          # the bumper's shelf
skin.sharpen([G[R_SL][c] for c in range(0, CI["A0"] + 1)])       # the splitter's crease
for r in (R_SL, R_M0):
    skin.sharpen([G[r][c] for c in range(CI["A1"], CI["B0"] + 1)])
for c in ("HR", "WB"):
    skin.sharpen(T[CI[c] - NX])
V, F = skin.V, skin.F
BVH = BVHTree.FromPolygons([tuple(v) for v in V], [f[0] for f in F])


def hit(at, way):
    """(point, outward normal) where a ray meets the skin."""
    p, n, _i, _d = BVH.ray_cast(Vector(at), Vector(way).normalized(), 6.0)
    assert p is not None, ("no skin there", at, way)
    return p, (n if n.dot(Vector(way)) < 0 else -n)


on_hood = lambda x, y: hit((x, y, 3), (0, 0, -1))
on_side = lambda y, z: hit((3, y, z), (-1, 0, 0))
on_nose = lambda x, z: hit((x, -4, z), (0, 1, 0))
on_tail = lambda x, z: hit((x, 4, z), (0, -1, 0))
UP, BACK = Vector((0, 0, 1)), Vector((0, 1, 0))


def unroll(row, cols):
    """The way along a row seen from above, for any point beside it."""
    plan = [Vector((G[row][c].x, G[row][c].y, 0)) for c in cols]
    at = [0.0]
    for a, b in zip(plan, plan[1:]):
        at.append(at[-1] + (b - a).length)

    def along(p):
        p, best = Vector((p.x, p.y, 0)), None
        for a, b, s0 in zip(plan, plan[1:], at):
            d = b - a
            t = (p - a).dot(d) / d.length_squared
            t = t if a is plan[0] and t < 0 or b is plan[-1] and t > 1 else max(0.0, min(1.0, t))
            e = (p - a - d * t).length
            if best is None or e < best[0]:
                best = e, s0 + t * d.length
        return best[1]
    return along


# ---- the openings: outlines drawn on the skin laid flat --------------------------------------------------------------------------
def inside(q, L):
    x, y = q
    a, b = L, np.roll(L, -1, 0)
    c = (a[:, 1] > y) != (b[:, 1] > y)
    xx = a[c, 0] + (y - a[c, 1]) / (b[c, 1] - a[c, 1]) * (b[c, 0] - a[c, 0])
    return int(np.sum(xx > x)) % 2 == 1


OPEN = {}                                                        # name -> (patch, cells, outline, flat, both)


def opening(name, tag, r0, r1, c0, c1, flat, L, both=False, box=False):
    """The cells of a patch's run that the outline L touches, counted on the left; both: it lies across the middle; box: every cell of
    their rows and columns, for an outline with a waist."""
    dens = fit.dense([tuple(q) for q in L], .012)
    out = set()
    for f in F:
        if f[1] != tag or f[4] < 0 or not (r0 <= f[2] < r1 and c0 <= f[3] < c1):
            continue
        Q_ = np.array([flat(V[v]) for v in f[0]])
        if any(inside(q, L) for q in Q_) or any(inside(q, Q_) for q in dens):
            out.add((f[2], f[3]))
    if box:
        rs, cs = [k[0] for k in out], [k[1] for k in out]
        out = {(r, c) for r in range(min(rs), max(rs) + 1) for c in range(min(cs), max(cs) + 1)}
    OPEN[name] = (tag, out, L, flat, both)
    return out


def ccw(L, tol=.0004, step=.075):
    """The outline anticlockwise, without the points it can do without."""
    L = L if float(np.sum(L[:, 0] * np.roll(L[:, 1], -1) - L[:, 1] * np.roll(L[:, 0], -1))) > 0 else L[::-1]
    n, keep, i = len(L), [0], 0
    while i < n:
        j = i + 1
        while j + 1 <= n:
            a, b = L[i % n], L[(j + 1) % n]
            d = b - a
            ln = max(float(np.hypot(*d)), 1e-9)
            if ln > step or max(abs(d[0] * (L[k % n][1] - a[1]) - d[1] * (L[k % n][0] - a[0])) / ln for k in range(i + 1, j + 1)) > tol:
                break
            j += 1
        if j >= n:
            break
        keep.append(j)
        i = j
    return L[keep]


def flow(pts, step=.012):
    """A closed smooth curve through the points."""
    P_ = np.array(pts, float)
    n, out = len(P_), []
    for i in range(n):
        p = [P_[(i + k) % n] for k in (-1, 0, 1, 2)]
        t = [0.0]
        for a, b in zip(p, p[1:]):
            t.append(t[-1] + max(float(np.hypot(*(b - a))), 1e-6) ** .5)
        k = max(2, int(np.hypot(*(p[2] - p[1])) / step))
        for j in range(k):
            u = lerp(t[1], t[2], j / k)
            a = [(p[m] * (t[m + 1] - u) + p[m + 1] * (u - t[m])) / (t[m + 1] - t[m]) for m in range(3)]
            b = [(a[m] * (t[m + 2] - u) + a[m + 1] * (u - t[m])) / (t[m + 2] - t[m]) for m in range(2)]
            out.append((b[0] * (t[2] - u) + b[1] * (u - t[1])) / (t[2] - t[1]))
    return np.array(out)


XZ, XY = (lambda p: (p.x, p.z)), (lambda p: (p.x, p.y))
both_ = lambda half: [(-x, z) for x, z in half[::-1]] + list(half)       # an outline from its left half, listed from the foot's middle up

ALN = unroll(R_AR, range(0, CI["A0"] + 1))
ALT = unroll(R_WD, range(NC - 1, CI["RC"] - 1, -1))
FN, FT = (lambda p: (ALN(p), p.z)), (lambda p: (ALT(p), p.z))
N_ = lambda pts: [FN(on_nose(x, z)[0]) for x, z in pts]
T_ = lambda pts: [FT(on_tail(x, z)[0]) for x, z in pts]
# the almond lamp across the bonnet's seam, the round fog lamp
L_LAMP = ccw(flow(N_([(.414, .6070), (.424, .5985), (.470, .5920), (.560, .5900), (.700, .6010), (.800, .6200), (.846, .6400), (.862, .6590), (.850, .6800), (.805, .7010), (.730, .7120), (.640, .7020), (.540, .6680), (.455, .6290), (.424, .6150)])), .0005, .05)
C_FOG = FN(on_nose(.742, .405)[0])
opening("lamp", "ring", R_M2, LAST, CI["F1"], CI["A0"], FN, L_LAMP)
opening("fog", "ring", R_SL, R_AR, CI["F2"], CI["A0"], FN, oval(C_FOG, .0830, .0830, 30))
# the mouth: a wide slot whose ends run out in the paint
MOUTH = [(.0, .2760), (.22, .2765), (.35, .2810), (.44, .2960), (.488, .3200), (.503, .3470), (.488, .3780), (.430, .4060), (.330, .4190), (.160, .4220)]
L_MOUTH = ccw(soft(both_(MOUTH[1:]), [.06, .06, .10, .06, .06, .035, .035, .06, .12, .3] [::-1][1:] + [.3, .12, .06, .035, .035, .06, .06, .10, .06], .045, 5))
opening("mouth", "ring", R_SL, R_AR, 0, CI["F4"], XZ, L_MOUTH, True)
# the scoop in the bonnet's nose, the louvres, the two intakes before the windscreen
L_SCOOP = ccw(soft(both_([(.058, -1.975), (.072, -1.905), (.112, -1.850), (.156, -1.815), (.150, -1.785)]), [.010, .02, .05, .04, .010, .010, .04, .05, .02, .010], .03, 4))
opening("scoop", "ring", R_AR, LAST, 0, CI["F2"], XY, L_SCOOP, True, True)
L_LOUV = ccw(soft([(.478, -1.455), (.690, -1.425), (.702, -1.135), (.490, -1.135)], [.020] * 4, .05, 4))
opening("louvre", "top", CI["A0"] - NX, CI["HR"] - NX, 0, NX, XY, L_LOUV, box=True)
L_COWL = ccw(soft([(.352, -.562), (.345, -.700), (.375, -.830), (.450, -.880), (.520, -.825), (.558, -.690), (.594, -.400)], [.006, .12, .07, .06, .08, .20, .006], .035, 6))
opening("cowl", "top", CI["A1"] - NX, CI["HR"] - NX, 0, NX, XY, L_COWL, box=True)
# the door's window, laid along its slope
LEAN = Vector((-.51, 0, .86)).normalized()
YL = lambda p: (p.y, p.dot(LEAN))
belt = lambda y: float(np.interp(y, [G[LAST][c].y for c in range(CI["DF"], CI["B0"] + 1)], [G[LAST][c].z for c in range(CI["DF"], CI["B0"] + 1)]))
_d = [(y, belt(y) + .005) for y in (.035, .20, .40, .60, .78, .872)] + [(.905, .905), (.915, .985), (.893, 1.042), (.830, 1.072), (.70, 1.0940), (.55, 1.1010), (.42, 1.0930), (.32, 1.0690), (.24, 1.0270), (.14, .9460), (.045, .8580)]
L_DOOR = ccw(soft([YL(on_side(y, z)[0]) for y, z in _d], [.012, .3, .3, .3, .3, .022, .08, .06, .05, .12, .2, .3, .3, .2, .2, .3, .03], .05, 5))
opening("window", "side", 0, SK - 1, CI["WB"], CI["BX"], YL, L_DOOR)
# the hatch's glass
_h = [(.20, 1.0360), (.38, 1.0400), (.490, 1.0550), (.560, 1.0950), (.612, 1.1900), (.654, 1.3400), (.676, 1.4900), (.668, 1.6100), (.615, 1.7300), (.520, 1.8250), (.380, 1.8830), (.200, 1.9080), (.0, 1.9140)]
L_HATCH = ccw(soft([(-x, y) for x, y in _h[:-1]][::-1] + _h, [.4, .4, .25, .15, .12, .15, .3, .3, .2, .10, .06, .3] + [.3, .06, .10, .2, .3, .3, .15, .12, .15, .25, .4, .4, .4], .07, 4))
opening("hatch", "top", CI["B0"] - NX, CI["RC"] - NX, 0, NX, XY, L_HATCH, True)
# the tail: the red pill, the slim one under it, the plate's hollow, the bumper's slot, the pipes' window
L_TAIL = ccw(soft(T_([(.478, .6010), (.810, .6010), (.858, .6130), (.838, .6640), (.760, .7060), (.650, .7240), (.478, .7210)]), [.048, .03, .012, .05, .10, .15, .052], .035, 5))
L_SLIM = ccw(soft(T_([(.478, .5460), (.772, .5460), (.780, .5900), (.478, .5900)]), [.016, .012, .012, .016], .035, 4))
L_PLATE = ccw(soft([(-.288, .5520), (.288, .5520), (.300, .7180), (-.300, .7180)], [.028] * 4, .06, 4))
L_SLOT = ccw(soft([(-.625, .3560), (-.30, .3510), (.30, .3510), (.625, .3560), (.632, .3980), (.30, .3980), (-.30, .3980), (-.632, .3980)], [.012, .3, .3, .012, .012, .3, .3, .012], .07, 3))
L_PIPE = ccw(soft([(-.140, 1.9500), (.140, 1.9500), (.128, 2.0900), (-.128, 2.0900)], [.004, .004, .035, .035], .05, 4))
opening("tail", "ring", R_AR + 1, R_HI, CI["RC"], CI["T2"], FT, L_TAIL)
opening("slim", "ring", R_AR, R_AR + 1, CI["RC"], CI["T2"], FT, L_SLIM)
opening("plate", "ring", R_AR, R_HI, CI["T3"], NC, XZ, L_PLATE, True)
opening("slot", "ring", R_L2, R_M1, CI["T5"], NC, XZ, L_SLOT, True)
opening("pipe", "ring", 0, R_L2, CI["T3"], NC, XY, L_PIPE, True)
OF_RING = {}
for n_, (t_, cells_, _l, _f, b_) in OPEN.items():
    for k_ in cells_:
        assert (t_, k_) not in OF_RING, (n_, OF_RING[(t_, k_)], k_)
        OF_RING[(t_, k_)] = (n_, b_)


# ---- which cell belongs to what -------------------------------------------------------------------------------------------
def zone(f):
    _v, tag, r, c, sx = f
    s = "_L" if sx > 0 else "_R"
    o = OF_RING.get((tag, (r, c)))
    if o:
        return o[0] if o[1] else o[0] + s
    if tag == "ring":
        if c < CI["A0"] and r < R_AR:
            return "bumper_front"
        if c < CI["HR"] and (r >= R_M0 or c < CI["A0"]):
            return "bonnet"
        if CI["HR"] <= c < CI["DF"] and r >= R_M0:
            return "vent" + s
        if CI["DF"] <= c < CI["DR"] and r >= R_M0:
            return "door" + s
        if c >= CI["RC"] and r >= R_HI + 2:
            return "boot"                                        # the tail's lip belongs to the hatch
        return "bumper_rear" if c >= CI["B1"] and r < R_AR else "body"
    if tag == "top":                                             # its rows are the ring's columns, its columns run out from the middle
        cc = r + NX
        if cc < CI["HR"]:
            return "bonnet"
        if CI["WB"] <= cc < CI["WT"]:
            return "glass_front"
        return "boot" if cc >= CI["B0"] else "body"
    return "body"


skin.close(zone)
ZONES = skin.zones
seat, left, cell = skin.seat, skin.left, skin.cell


def seat_of(name):
    """(seat, outline) of an opening on the car's left, or across the middle."""
    _t, _c, L, flat, b = OPEN[name]
    return seat(ZONES[name] if b else left(ZONES[name + "_L"]), lambda v, fi: flat(V[v])), L


def spread(src, pick):
    """A part's faces over to the parts pick(their middle) names."""
    for i, f in enumerate(src.f):
        to = pick(sum((src.v[j] for j in f), Vector()) / len(f))
        to.face([to.vert(src.v[j]) for j in f], src.mat[i], src.n[i], src.smooth[i], src.tex[i])


def paint(fi):
    _v, t, r, c, _s = F[fi]
    return "LampDark" if t == "top" and CI["HR"] <= r + NX < CI["WB"] else "CarPaint"       # the cowl


def look_face(part, ps, mat, look, smooth=False, uv=None):
    """A quad that looks along 'look'."""
    n = (ps[2] - ps[0]).cross(ps[-1] - ps[1])
    turn = n.dot(Vector(look)) <= 0
    part.face([part.vert(p) for p in (ps[::-1] if turn else ps)], mat, None, smooth, (uv[::-1] if turn else uv) if uv else None)


def flip_x(p, sx):
    return Vector((sx * p.x, p.y, p.z))


def tray(g, ax0, ax1, x_min=.10):
    """The flat underside between a run of the ring's lowest points."""
    pts = sorted([p for p in G[0] if p is not None and p.x > x_min and ax0 - .03 <= p.y <= ax1 + .02], key=lambda p: p.y)
    keep_ = [pts[0]]
    for p in pts[1:]:
        if p.y - keep_[-1].y > .004:
            keep_.append(p)
    if len(keep_) > 1:
        g.grid([[(-p.x + .004, p.y, p.z + .010) for p in keep_], [(p.x - .004, p.y, p.z + .010) for p in keep_]], "Underbody", (0, 0, -1), smooth=False)


def ribbon(part, pts, half, lift, mat, sides=(1, -1)):
    """A thin line laid on the skin's side: pts (point, outward normal) along it."""
    for sx in sides:
        rows = []
        for p, n in pts:
            up = Vector((0, 0, 1)) - n * n.z
            up.normalize()
            rows.append([flip_x(p + n * lift + up * d, sx) for d in (-half, half)])
        for a, b in zip(rows, rows[1:]):
            look_face(part, [a[0], b[0], b[1], a[1]], mat, flip_x(pts[0][1] + pts[-1][1], sx), True)


def row_n(r, c):
    """The outward normal, level, of the ring's row r at column c."""
    a, b = G[r][max(c - 1, 0)], G[r][min(c + 1, NC - 1)]
    a, b = a if a is not None else G[r][c], b if b is not None else G[r][c]
    return Vector((b.y - a.y, -(b.x - a.x), 0)).normalized()


BOTH = lambda dst, q: (fit.absorb(dst, q), fit.absorb(dst, fit.mirror(Part, q)))

# ---- body -----------------------------------------------------------------------------------------------------------------
B, BUMP, REAR, BOOT, BON = Part(), Part(), Part(), Part(), Part()
INF, INR, _bc, _bf, _br = Part(), Part(), Part(), Part(), Part()   # inner front, inner rear; the skin's back: cabin, front, rear


def body_back(fi):
    _v, t, r, c, _s = F[fi]
    return "CarPaint" if t == "ring" and (c < CI["HR"] or c >= CI["B1"]) else "Interior"


def back_home(fi):
    _v, t, r, c, _s = F[fi]
    if t == "ring" and c < CI["HR"]:
        return _bf
    return _br if t == "ring" and c >= CI["B1"] else _bc


HOLES = [fi for z in ("glass_front", "window_L", "window_R", "tail_L", "tail_R", "slim_L", "slim_R", "plate", "vent_L", "vent_R") for fi in ZONES[z]]
with skin.holes(HOLES):
    skin.skin_part(B, ZONES["body"], paint, flange=.018, wall_mat="LampDark", back=body_back, back_to=back_home)
fit.absorb(B, _bc.coarse(.4))
fit.absorb(INF, _bf.coarse(.25))
fit.absorb(INR, _br.coarse(.25))

# behind the gap between the door and the rear wing: without it the sky shows through
c = CI["DR"]
for sx in (1, -1):
    rows_ = []
    for r in range(R_M0 - 1, NR):
        p, w_ = G[r][c], (G[r][c + 1] - G[r][c - 1]).normalized()
        n = w_.cross(G[min(r + 1, LAST)][c] - G[max(r - 1, 0)][c]).normalized()
        n = n if n.x > 0 else -n
        rows_.append([flip_x(p + w_ * d - n * .022, sx) for d in (-.030, .030)])
    for a, b in zip(rows_, rows_[1:]):
        look_face(B, [a[0], a[1], b[1], b[0]], "LampDark", (sx, 0, .1))
        look_face(B, [p - Vector((sx * .004, 0, 0)) for p in (a[0], a[1], b[1], b[0])], "Interior", (-sx, 0, 0))

# the scoop behind the front wheel: the wing's edge hangs over a deep dark hollow, the door's front end sweeps into it; it runs out to a
# mere gap at the top
Q = Part()
c0, c1 = CI["HR"], CI["DF"]
rows_ = []
for r in range(R_M0, NR):
    a, b = G[r][c0], G[r][c1]
    d_ = (b - a).normalized()
    n = d_.cross(G[min(r + 1, LAST)][c0] - G[max(r - 1, R_M0)][c0]).normalized()
    n = n if n.x > 0 else -n
    w_ = (b - a).length
    dp = min(.080, .62 * w_) * sm((w_ - .050) / .055)
    rows_.append((dp, [a - d_ * .012 - n * .0145, a + d_ * .004 - n * (.0145 + .35 * dp), a + d_ * .12 * w_ - n * (.012 + .86 * dp), a + d_ * .36 * w_ - n * (.006 + 1.0 * dp),
                       a + d_ * .60 * w_ - n * (.002 + .62 * dp), a + d_ * .82 * w_ - n * (.0005 + .20 * dp), b - d_ * .0038, b - n * .015 - d_ * .003, b + d_ * .034 - n * .024]))
for (da, a), (db, b) in zip(rows_, rows_[1:]):
    for i in range(len(a) - 1):
        dark = i < 2 or i == 2 and da + db > .05 or i >= 6
        ps = [a[i], a[i + 1], b[i + 1], b[i]]
        look_face(Q, ps, "LampDark" if dark else "CarPaint", (0, 1, 0) if i == 6 else (1, .35 if i < 3 else -.35, 0), True)
        look_face(Q, [p - Vector((.004, 0, 0)) for p in ps], "Interior", (-1, 0, 0))
a = rows_[0][1]
mid_ = (G[R_M0][c0] + G[R_M0][c1]) / 2
for i in range(len(a) - 1):
    n_ = (a[i + 1] - a[i]).cross(mid_ - a[i])
    tri = [a[i], a[i + 1], mid_]
    Q.face([Q.vert(p) for p in (tri if n_.z > 0 else tri[::-1])], "LampDark", None, False)
look_face(Q, [Vector((x, y, G[R_M0][c0].z - .004)) for x, y in ((.70, G[R_M0][c0].y - .04), (G[R_M0][c0].x - .003, G[R_M0][c0].y - .04), (G[R_M0][c1].x - .003, G[R_M0][c1].y + .04), (.70, G[R_M0][c1].y + .04))], "LampDark", (0, 0, 1))
for c in range(CI["A1"], CI["DR"] + 2):                          # behind the seam over the sill
    q = [G[R_M0][k] - row_n(R_M0, k) * .021 + Vector((0, 0, z)) for k, z in ((c, -.020), (c + 1, -.020), (c + 1, .034), (c, .034))]
    if not CI["HR"] <= c < CI["DF"]:
        look_face(Q, q, "LampDark", (1, 0, 0))
        look_face(Q, [p - Vector((.003, 0, 0)) for p in q], "Interior", (-1, 0, 0))
for c in range(CI["RC"], NC - 1):                                # behind the seam over the rear bumper's shelf
    a, b = G[R_AR][c], G[R_AR][c + 1]
    na, nb = row_n(R_WD, c), row_n(R_WD, c + 1)
    look_face(Q, [a - na * .024 + UP * .020, b - nb * .024 + UP * .020, b + nb * .016 - UP * .022, a + na * .016 - UP * .022], "LampDark", na + UP)
BOTH(B, Q)

# ---- windscreen, the doors' openings with their seal ---------------------------------------------------------------------------------
glass = {}
foot, head = T[CI["WB"] - NX][0], T[CI["WT"] - NX][0]
P = Part()
way_ = (head - foot).normalized()
row_ = [(p.x, p.dot(way_)) for p in T[CI["WB"] - NX]]
foot_b = lambda x: float(np.interp(abs(x), [p[0] for p in row_], [p[1] for p in row_]))
WS_ = [(p.dot(way_), p.x) for p in (T[c - NX][NX] for c in range(CI["WB"], CI["WT"] + 1))]
side_ = lambda q: abs(q[0]) / float(np.interp(q[1], [a for a, _x in WS_], [x for _a, x in WS_]))
skin.window(ZONES["glass_front"], B, P, skin.on_plane((1, 0, 0), head - foot), lambda q: .004 + .024 * sm((side_(q) - .86) / .14), .035, lambda q: "Trim" if q[1] < foot_b(q[0]) + .03 else "CarPaint", .015, .0042, band=.030, n=10, rows=5)
glass["body_glass_front"] = (P, lambda p: (p.x, p.z * 1.4))
stW, LW = seat_of("window")
Q = Part()
drawn(stW, Q, LW, "CarPaint", .010, inside="Interior")
stW.ring(Q, [(LW, .0004), (stW.inset(LW, .003), .0034), (stW.inset(LW, .008), .0034), (stW.inset(LW, .0125), .0006), (stW.inset(LW, .0145), -.010)], "Trim")       # the black seal the door's glass closes on
BOTH(B, Q)

# ---- wheel arches: the skin's edge turned in, a liner, the inner wall ---------------------------------------------------------
LIP_F, LIP_R = Part(), Part()                                    # what of the edges belongs to the bumpers
XW = .565
for ax, c0, cm, c1, row, ra in S.ARCH:
    r1 = RI[row]
    edge = [G[r][c0] for r in range(r1 + 1)] + [G[r1][c] for c in range(c0 + 1, c1)] + [G[r][c1] for r in range(r1, -1, -1)]
    ne = len(edge) - 1
    I_ = INF if ax < 0 else INR
    for sx in (1, -1):
        m = [flip_x(p, sx) for p in edge]
        m1 = [Vector((sx * (p.x - .024), p.y, p.z)) for p in edge]
        m2 = [Vector((sx * XW, ax + (p.y - ax) * 1.03, ZC + (p.z - ZC) * 1.03)) for p in edge]
        for i in range(ne):
            if ax < 0:
                own = LIP_F if i < r1 else BON if i < ne - R_M0 else B
            else:
                own = LIP_R if i >= ne - r1 else B
            c_ = (m[i] + m[i + 1]) / 2
            look = Vector((0, ax - c_.y, ZC - c_.z))
            look = look if look.length > 1e-3 else Vector((0, ax - c_.y, 0))
            look_face(own, [m[i], m[i + 1], m1[i + 1], m1[i]], "CarPaint", look)
            look_face(B, [m1[i], m1[i + 1], m2[i + 1], m2[i]], "LampDark", look, True)
            look_face(I_, [m1[i], m1[i + 1], m2[i + 1], m2[i]], "CarPaint", -look)
            for flip in (False, True):
                J_ = I_ if flip else B
                tri = [m2[i], m2[i + 1], Vector((sx * XW, ax, ZC - .06))]
                n = (tri[1] - tri[0]).cross(tri[2] - tri[0])
                if (n.x * sx < 0) != flip:
                    tri.reverse()
                J_.face([J_.vert(p) for p in tri], "CarPaint" if flip else "LampDark", None, False)

# ---- the tail's lamps and the plate's hollow --------------------------------------------------------------------------------------------
RIGP = {n: Part() for n in ("Headlight", "TurnFront", "TurnSide", "Brake", "TurnRear", "Reverse")}
Q = Part()
for nm_, tile, lens in (("tail", "tail", (("Brake", 0, 1),)), ("slim", "turn", (("Reverse", 0, .449), ("TurnRear", .461, 1)))):
    st, L = seat_of(nm_)
    drawn(st, Q, L, "CarPaint", .012)
    st.bead(Q, L, .0036, .0008, "LampDark", sink=.006)
    N = st.inset(L, .0030)
    a0, a1, z0, z1 = N[:, 0].min(), N[:, 0].max(), N[:, 1].min(), N[:, 1].max()
    lev = lambda q, e, x, f, up=0.0: -.0022 + .0072 * sm(e / .016) + up
    fuv = lambda qs, a0=a0, a1=a1, z0=z0, z1=z1, tile=tile: [ATLAS.uv(tile, min(1, max(0, (q[0] - a0) / (a1 - a0))), min(1, max(0, (q[1] - z0) / (z1 - z0)))) for q in qs]
    st.ladder(Q, N, 10, [0, .12, .5, .88, 1], "Trim", lev, face_uv=fuv, exact=True)
    for rig_, f0, f1 in lens:
        cuts = tuple(lerp(a0, a1, f) for f in (f0, f1) if 0 < f < 1)
        st.ladder(RIGP[rig_], N, 10, [0, .12, .5, .88, 1], "LampShell", glow(lev), stops=cuts, exact=True, keep=lambda x, f, f0=f0, f1=f1, a0=a0, a1=a1: lerp(a0, a1, f0) < x < lerp(a0, a1, f1))
BOTH(B, Q)
st, L = seat_of("plate")
drawn(st, B, L, "CarPaint", .012)
Y_PLR = on_tail(0, .64)[0].y - .030
st.ring(B, [(L, -.002), (st.inset(L, .006), -.012)], "CarPaint")
flat_ = [Vector((q[0] * .955, Y_PLR, .635 + (q[1] - .635) * .87)) for q in L]
lip_ = [st.lift(q, -.012)[0] for q in st.inset(L, .006)]
for i in range(len(L)):
    j = (i + 1) % len(L)
    c_ = (lip_[i] + lip_[j]) / 2
    look_face(B, [lip_[i], lip_[j], flat_[j], flat_[i]], "CarPaint", Vector((-c_.x, .25, .635 - c_.z)), True)
g = Geo()
g.poly(flat_, "CarPaint", (0, 1, 0))
for s in (1, -1):                                                # the plate's two small lamps
    g.rbox((s * .11 - .022, Y_PLR - .004, .6985), (s * .11 + .022, Y_PLR + .010, .7065), "Trim", .003, 1)
B.geo(g)

# ---- what is only seen with parts gone: plain shapes, the detail drawn in the atlas ---------------------------------------
_nose, _tail = S.across("ar"), S.across("m2", False)
nose = lambda x: _nose(abs(x))
tail = lambda x: _tail(abs(x))
Z_BAY, X_BAY, Y_RAD, Y_FW = .235, .470, -1.735, -.400
g = Geo()
for sx in (1, -1):                                               # the bay's sides, frame rails, what stands before the door with the wings lifted off
    rows = []
    for y in np.linspace(-1.72, Y_FW, 7):
        zt = on_hood(X_BAY + .06, y)[0].z
        rows.append([Vector((sx * a, y, z)) for a, z in ((.640 if y > -1.0 else X_BAY + .085, zt - .085), (X_BAY + .03, zt - .080), (X_BAY, zt - .16), (X_BAY, Z_BAY))])
    sheet(g, rows, "CarPaint", lambda c, sx=sx: Vector((-sx, 0, .6)))
    g.rbox(*[tuple(p) for p in ((min(sx * .395, sx * .475), -1.90, .330), (max(sx * .395, sx * .475), -.55, .425))], "BeamSteel", .012, 1)
    zs = S.HOOD_Z(AXF) - .120
    g.cyl((sx * .515, AXF, .52), (sx * .515, AXF, zs), .070, "CarPaint", 10, r1=.062, caps=False)
    g.cyl((sx * .515, AXF, zs - .004), (sx * .515, AXF, zs + .004), .058, "BeamSteel", 10)
    post = [Vector((sx * a, -.470, z)) for a, z in ((X_BAY, .240), (.800, .300), (.820, .560), (.790, .690), (.690, .770), (X_BAY, .780))]
    g.poly(post, "CarPaint", (0, -1, 0))
    g.poly([(sx * a, y, .296) for a, y in ((X_BAY, -1.00), (.850, -1.00), (.860, -.47), (X_BAY, -.47))], "EngineBay", (0, 0, 1))
g.bar((-.51, AXF, S.HOOD_Z(AXF) - .112), (.51, AXF, S.HOOD_Z(AXF) - .112), .034, .016, "BeamSteel", (0, 0, 1), .004)       # the bar between the towers
g.poly([(-X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_FW, Z_BAY), (-X_BAY, Y_FW, Z_BAY)], "EngineBay", (0, 0, 1))
hr_ = T[CI["HR"] - NX]
fw = [Vector((s * hr_[i].x, hr_[i].y + .012, hr_[i].z - .016)) for s, i in [(-1, k) for k in range(NX, 0, -3)] + [(1, k) for k in range(NX % 3, NX + 1, 3)]]
sheet(g, [fw, [Vector((p.x, max(p.y, Y_FW + .02), .700)) for p in fw], [Vector((p.x * .75, Y_FW, Z_BAY)) for p in fw]], "CarPaint", (0, -1, 0), other="Interior")
fs = g.sweep([Vector((x, nose(x) + .150, .470)) for x in np.linspace(-.560, .560, 11)], [(.020, .045), (.004, .015), (.004, -.015), (.020, -.045), (-.018, -.045), (-.018, .045)], "BeamSteel", up=(0, 0, 1))
g.shade(35, fs)
for s in (1, -1):
    g.box((min(s * .40, s * .47), nose(.45) + .140, .420), (max(s * .40, s * .47), -1.86, .500), "EngineMetal")
ZE = .700                                                        # ten cylinders in a long V: red covers, a silver plenum down the middle with ribbed runners
g.rbox((-.200, -1.360, .300), (.200, -.560, .500), "EngineBlock", .030, 1)
for s in (1, -1):
    m_ = (s * .220, -.955, .605)
    ax_ = Vector((math.cos(math.radians(40)), 0, -s * math.sin(math.radians(40))))
    up_ = Vector((s * math.sin(math.radians(40)), 0, math.cos(math.radians(40))))
    g.slab(m_, ax_, (0, 1, 0), (.078, .390, .034), "EngineCoverRed", .018, 2)
    g.slab(Vector(m_) - up_ * .075, ax_, (0, 1, 0), (.085, .395, .050), "EngineBlock", .008, 1)
    for k in range(5):
        y = -1.265 + .155 * k
        g.tube([(s * .040, y, ZE - .012), (s * .110, y, ZE + .004), (s * .160, y, ZE - .040), (s * .165, y, ZE - .100)], .031, "EngineCoverSilver", 8)
        g.cyl(Vector(m_) + Vector((0, (k - 2) * .150, 0)) + up_ * .030, Vector(m_) + Vector((0, (k - 2) * .150, 0)) + up_ * .042, .012, "EngineBright", 6)
        g.tube([(s * .300, y, .510), (s * .345, y + .02, .450), (s * .350, y + .05, .360)], .019, "EngineHeader", 6)
g.rbox((-.055, -1.350, ZE - .060), (.055, -.560, ZE + .010), "EngineCoverSilver", .022, 2)
g.tube([(0, -1.340, ZE - .025), (0, -1.440, ZE - .030), (0, -1.540, ZE - .050)], .048, "EnginePlastic", 10)
g.rbox((-.250, -1.680, .560), (.250, -1.520, .690), "EnginePlastic", .022, 1)                                             # the air box across the front
g.cyl((0, -1.385, .420), (0, -1.360, .420), .080, "EngineMetal", 16)
for x, z, r in ((.150, .520, .045), (-.150, .520, .050), (.110, .350, .040)):
    g.cyl((x, -1.400, z), (x, -1.360, z), r, "EngineMetal", 14)
g.rbox((-.440, -.640, .560), (-.300, -.470, .700), "Battery", .010, 1)
g.cyl((.390, -.560, .560), (.390, -.560, .700), .048, "Reservoir", 10)
g.cyl((.340, -.460, .650), (.340, -.400, .650), .095, "Dash", 14)
INF.geo(g)
for s in (1, -1):
    a, b = sorted((0.0, s * .360))
    picture(INF, "rad", [(a, Y_RAD - .020, .240), (b, Y_RAD - .020, .240), (b, Y_RAD - .020, .530), (a, Y_RAD - .020, .530)], s < 0)
    picture(INF, "fan", [(b, Y_RAD + .030, .245), (a, Y_RAD + .030, .245), (a, Y_RAD + .030, .545), (b, Y_RAD + .030, .545)], s < 0)

# the hatch's hollow: a carpeted deck seen through the glass, its sides, the tail's frame
Z_DECK, Y_K0, Y_K1 = .740, .800, 1.930                         # over the arches' liners (.721)
bg, it = Geo(), Geo()                                            # it: the cabin; what the glass shows belongs there, body_inner_* is not drawn while the panels are on
for sx in (1, -1):
    rows = []
    for c in thin(range(CI["B0"], CI["RC"] + 1), 9):
        e = T[c - NX][NX]
        y = min(e.y, Y_K1)
        rows.append([Vector((sx * a, y, z)) for a, z in ((e.x + .004, e.z - .020), (e.x - .030, e.z - .036), (min(.600, e.x - .034), .790 if e.z > .84 else e.z - .06), (min(.580, e.x - .036), Z_DECK))])
    sheet(it, rows, "Carpet", lambda c, sx=sx: Vector((-sx, 0, .5)))
it.poly([(-.62, Y_K0 - .05, Z_DECK), (.62, Y_K0 - .05, Z_DECK), (.575, Y_K1, Z_DECK), (-.575, Y_K1, Z_DECK)], "Carpet", (0, 0, 1))
le = [G[LAST][c] for c in thin(range(CI["RC"] + 1, NC), 7)]
le = le + [flip_x(p, -1) for p in le[-2::-1]]
sheet(it, [[p + Vector((0, -.050, -.040)) for p in le], [Vector((p.x * .97, p.y - .085, p.z - .065)) for p in le], [Vector((p.x * .95, min(Y_K1, p.y - .11), Z_DECK + .001)) for p in le]], "Carpet", (0, -1, .6), other="CarPaint")
sheet(bg, [[Vector((x, tail(x) - .100, z)) for x in np.linspace(-.62, .62, 9)] for z in (.340, .520)], "CarPaint", (0, 1, 0))
for s in (1, -1):
    lo, hi = sorted((s * .400, s * .490))
    bg.box((lo, tail(.45) - .098, .390), (hi, tail(.45) - .062, .470), "EngineMetal")
fs = bg.sweep([Vector((x, tail(x) - .062, .440)) for x in np.linspace(.600, -.600, 11)], [(.020, .042), (.004, .010), (.004, -.010), (.020, -.042), (-.018, -.042), (-.018, .042)], "BeamSteel", up=(0, 0, 1))
bg.shade(35, fs)
INR.geo(bg)

# ---- panels ---------------------------------------------------------------------------------------------------------------
# the bonnet with the wings in one: the scoop in its nose, louvres, two intakes, half of each lamp's opening
P = BON
HB = [fi for z in ("scoop", "louvre_L", "louvre_R", "cowl_L", "cowl_R", "lamp_L", "lamp_R") for fi in ZONES[z]]
with skin.holes(HB):
    skin.skin_part(P, ZONES["bonnet"], paint, wall_mat="LampDark", back="PanelCavity")
cp.PROTECT.append("body_panel_bonnet")
st, L = seat_of("scoop")
drawn(st, P, L, "CarPaint", .006)
y0, y1 = L[:, 1].min(), L[:, 1].max()
deep = lambda q: -.0015 - .044 * sm((q[1] - y0) / (y1 - y0) * 1.05)
st.ring(P, [(st.inset(L, .0002), -.0008), (st.inset(L, .0050), lambda q: min(-.0035, deep(q)))], ["CarPaint"])
N = st.inset(L, .0050)
st.ladder(P, N, 10, [0, .25, .5, .72, .86, 1], lambda x, f: "LampDark" if f > .72 else "CarPaint", lambda q, e, x, f: min(-.0035, deep(q)), exact=True)
rear = [(x, y1 - .0030) for x in np.linspace(-.142, .142, 9)]      # the dark mouth: a lid's edge over its rear end
for a, b in zip(rear, rear[1:]):
    p0, p1 = (st.lift(q, .0010)[0] for q in (a, b))
    p2, p3 = (st.lift((q[0] * .97, y1 - .042 + .16 * abs(q[0]) ** 1.6), -.0035)[0] for q in (b, a))
    look_face(P, [p0, p1, p2, p3], "CarPaint", (0, -.3, 1), True)
Q = Part()
st, L = seat_of("louvre")
drawn(st, Q, L, "CarPaint", .006)
st.ring(Q, [(L, -.0002), (st.inset(L, .006), -.0040)], "CarPaint")
N = st.inset(L, .006)
st.ladder(Q, N, 3, 3, "LampDark", lambda q, e, x, f: -.017, exact=True)
st.wall(Q, N, -UP, [(.0, .0035), (.0, .018)], "LampDark")
y0, y1 = N[:, 1].min(), N[:, 1].max()
n_sl = 6
for k in range(n_sl):
    ya, yb = lerp(y0, y1, k / n_sl), lerp(y0, y1, (k + .66) / n_sl)
    row = []
    for u in (0, .25, .5, .75, 1):
        ps = []
        for y_, l_ in ((ya + .004, -.013), (lerp(ya, yb, .5), -.0010), (yb, .0030), (yb + .0006, -.0040)):
            xs = [p[0] for p in [a + (b - a) * ((y_ - a[1]) / (b[1] - a[1])) for a, b in zip(N, np.roll(N, -1, 0)) if (a[1] - y_) * (b[1] - y_) < 0]]
            ps.append(st.lift((lerp(min(xs) + .001, max(xs) - .001, u), y_), l_)[0])
        row.append(ps)
    for a, b in zip(row, row[1:]):
        for i in range(3):
            look_face(Q, [a[i], b[i], b[i + 1], a[i + 1]], "CarPaint" if i < 2 else "LampDark", (0, 0, 1) if i < 2 else (0, 1, 0), i < 2)
st, L = seat_of("cowl")
drawn(st, Q, L, "CarPaint", .006)
yf, yr = L[:, 1].min(), L[:, 1].max()
back_y = lambda x: float(np.interp(x, [p.x for p in hr_], [p.y for p in hr_]))
lev = lambda q, e, x, f: -.0010 - .034 * sm((e - .002) / .030) * sm((-.545 - q[1]) / .24)
st.ladder(Q, st.inset(L, .0002), 9, [0, .06, .16, .30, .44, .54, .70, .86, 1], lambda x, f: "LampDark" if .06 < f < .44 and L[:, 0].min() + .018 < x < L[:, 0].max() - .022 else "CarPaint", lev, exact=True)
BOTH(P, Q)

# the head lamps: a clear almond over a fluted reflector, two projectors, a small amber one toward the nose
H, L_ = Part(), Part()
st, L = seat_of("lamp")
Q = Part()
drawn(st, Q, L, "CarPaint", .012)
SEAM = sorted((ALN(G[R_AR][c]), G[R_AR][c].z) for c in range(0, CI["A0"] + 1))
seam_z = lambda p: float(np.interp(ALN(flip_x(p, 1 if p.x > 0 else -1)), [q[0] for q in SEAM], [q[1] for q in SEAM]))
for m_ in (lambda p: p, lambda p: fit.mirror(Part, p)):
    spread(m_(Q), lambda p: BON if p.z > seam_z(p) else BUMP)
st.bead(H, L, .0058, .0010, "LampDark", sink=.008)
GO = Vector((-.12, .99, -.06)).normalized()
st.wall(H, st.inset(L, .0050), GO, [(.0, .001), (.003, .012)], "LampBlack")
st.wall(H, st.inset(L, .0080), GO, [(.0, .012), (.004, .105)], "LampBezel")
N = st.inset(L, .0115)
st.ladder(H, N, 9, [0, .5, 1], "lamp", lambda q, e, x, f: .104, go=GO, exact=True, uv=lambda a, f: ATLAS.uv("lamp", a, f))
N = st.inset(L, .0050)
st.ladder(L_, N, 11, [0, .12, .5, .88, 1], "GlassLamp", lambda q, e, x, f: -.0012 + .0046 * sm(e / .018), exact=True)
g, g2, g3 = Geo(), Geo(), Geo()
for x, z, r, dp, kind in ((.772, .6600, .0370, .060, 1), (.645, .6500, .0355, .062, 1), (.540, .6260, .0160, .044, 0)):
    p = on_nose(x, z)[0] + Vector((0, dp, 0))
    LOOK = Vector((0, -1, 0))
    g.lathe([(-.040, r * .92), (.000, r + .0040), (.0030, r + .0030), (.0032, r + .0002), (-.002, r - .0030)], ["LampBezel", "LampSilver", "LampSilver", "LampBlack"], p, LOOK, 20)
    g.dome(p + LOOK * -.002, LOOK, r - .0024, .014 if kind else .008, "LampLens" if kind else "LensAmber", 18, 4)
    (g2 if kind else g3).dome(p + LOOK * .0012, LOOK, r - .0020, .014 if kind else .008, "LampShell", 18, 4)
H.geo(g)
RIGP["Headlight"].geo(g2)
RIGP["TurnFront"].geo(g3)
k = Part()                                                       # from behind
st.ladder(k, st.inset(L, .004), 4, 1, "PanelCavity", lambda q, e, x, f: .112, go=GO)
for f in k.f:
    f.reverse()
fit.absorb(H, k)
BUMP_L = Part()

# the front bumper with the nose: the wide mouth with a blade across it, round fog lamps, the splitter under its crease
P = BUMP
with skin.holes([fi for z in ("mouth", "lamp_L", "lamp_R", "fog_L", "fog_R") for fi in ZONES[z]]):
    skin.skin_part(P, ZONES["bumper_front"], paint, back="PanelCavity", flange=.010, wall_mat="LampDark")
st, L = seat_of("mouth")
drawn(st, P, L, "CarPaint", .006)
XE = L[:, 0].max()
dish = lambda x: sm((XE - abs(x)) / .17)
stops = tuple(s * x for s in (-1, 1) for x in (.300, .350, .385, .410, .450))
st.ladder(P, st.inset(L, .0002), 14, [0, .05, .14, .32, .68, .86, .95, 1], lambda x, f: "LampDark" if abs(x) < .385 and .05 < f < .95 else "CarPaint",
          lambda q, e, x, f: .0010 + (.018 * sm(e / .008) + .100 * sm((e - .003) / .022)) * dish(q[0]) ** 1.3, go=BACK, stops=stops, exact=True)
picture(P, "core", [Vector((x, -2.085, z)) for x, z in ((-.330, .290), (.330, .290), (.330, .410), (-.330, .410))])
g = Geo()                                                        # the blade, its ends sunk in the dished paint; the post in the middle
secs = []
for x in np.linspace(-.484, .484, 23):
    k = sm((.492 - abs(x)) / .10)
    y = on_nose(x, .3450)[0].y
    f_ = y - .004 * k + .010 * (1 - k)
    d_ = lerp(.020, .056, k)
    zc = .3500
    secs.append([Vector((x, f_ + a * d_, zc + b * lerp(.45, 1, k))) for a, b in ((0, -.003), (.05, .0065), (.25, .0120), (.62, .0130), (1, .0070), (1, -.004), (.55, -.0090), (.14, -.0100))])
for a, b in zip(secs, secs[1:]):
    g.grid([a + a[:1], b + b[:1]], "CarPaint", lambda c, m=sum(a, Vector()) / 8: Vector((0, c.y - m.y, c.z - m.z)))
yp = on_nose(0, .345)[0].y
post = [[Vector((a * wx, y + b * .030, z)) for a, b in ((-1, 1), (-1, .2), (-.6, -.5), (0, -.75), (.6, -.5), (1, .2), (1, 1))] for y, z, wx in ((yp + .000, .4240, .030), (yp + .026, .3850, .024), (yp + .020, .3500, .024), (yp + .024, .3120, .024), (yp - .010, .2740, .032))]
g.grid(post, "CarPaint", (0, -1, 0))
bmesh.ops.remove_doubles(g.bm, verts=g.bm.verts[:], dist=1e-5)
g.shade(50)
P.geo(g)
Q = Part()
st, L = seat_of("fog")
drawn(st, Q, L, "CarPaint", .012)
st.ring(Q, [(L, -.0030), (st.inset(L, .0035), .0012), (st.inset(L, .0075), .0010), (st.inset(L, .0095), -.0040)], "LampDark")
N = st.inset(L, .0085)
st.wall(Q, N, BACK, [(.0, .002), (.010, .034)], "LampBezel")
cx, cz = C_FOG
st.ladder(Q, st.inset(L, .0180), 8, [0, .5, 1], "corner", lambda q, e, x, f: .034, go=BACK, exact=True, face_uv=lambda qs: [ATLAS.uv("corner", min(1, max(0, .5 + (q[0] - cx) / .134)), min(1, max(0, .5 + (q[1] - cz) / .134))) for q in qs])
st.ladder(BUMP_L, N, 8, [0, .12, .5, .88, 1], "GlassLamp", lambda q, e, x, f: -.0030 + .0110 * sm(e / .045), exact=True)
# the amber marker on the bumper's side
YM, ZM = -1.788, .482
mk = soft([(-.043, -.0255), (.043, -.0255), (.043, .0255), (-.043, .0255)], .012, .03, 3)
for part_, mat_, l0, l1, k_ in ((Q, "LampDark", .0006, .0022, 1.07), (Q, "LensAmber", .0018, .0080, .97), (RIGP["TurnSide"], "LampShell", .0045, .0108, .96)):
    pts = [on_side(YM + a * k_, ZM + b * k_) for a, b in mk]
    inn = [on_side(YM + a * k_ * .86, ZM + b * k_ * .80) for a, b in mk]
    c_ = on_side(YM, ZM)
    for i in range(len(pts)):
        j = (i + 1) % len(pts)
        look_face(part_, [pts[i][0] + pts[i][1] * l0, pts[j][0] + pts[j][1] * l0, inn[j][0] + inn[j][1] * l1, inn[i][0] + inn[i][1] * l1], mat_, c_[1], True)
    ids = [part_.vert(p + n * l1) for p, n in inn]
    n_ = (part_.v[ids[1]] - part_.v[ids[0]]).cross(part_.v[ids[2]] - part_.v[ids[1]])
    ids = ids if n_.dot(c_[1]) > 0 else ids[::-1]
    for i in range(1, len(ids) - 1):
        part_.face([ids[0], ids[i], ids[i + 1]], mat_, None, True)
ribbon(Q, [(G[R_SL][c], row_n(R_SL, c)) for c in range(CI["F2"], CI["A0"] + 1)], .0016, .0008, "LampDark", (1,))        # the splitter's seam
ribbon(Q, [(Vector((x, *on_nose(x, G[R_AR][0].z)[0].yz)), (on_nose(x, G[R_AR][0].z)[1])) for x in np.linspace(0, .200, 5)], .0024, .0010, "LampDark", (1,))   # the bonnet's seam under the scoop
BOTH(P, Q)
BOTH(P, BUMP_L)
k = Part()
for z, d in (("mouth", .125), ("fog_L", .045), ("fog_R", .045)):
    for fi in ZONES[z]:
        k.face([k.vert(V[v] + BACK * d) for v in reversed(F[fi][0])], "PanelCavity")
fit.absorb(P, k.coarse(.25))
fit.absorb(P, LIP_F)
g = Geo()
tray(g, -2.05, AXF - RAF)
P.geo(g)

# rear bumper: a long slot, the window the two pipes stand in
P = REAR
with skin.holes([fi for z in ("slot", "pipe") for fi in ZONES[z]]):
    skin.skin_part(P, ZONES["bumper_rear"], paint, back="PanelCavity", wall_mat="LampDark", flange=.010)
st, L = seat_of("slot")
drawn(st, P, L, "CarPaint", .010)
st.wall(P, L, -BACK, [(.0, .006), (.003, .032)], "LampDark")
st.ladder(P, st.inset(L, .0025), 10, 1, "LampDark", lambda q, e, x, f: .031, go=-BACK, exact=True)
g = Geo()
for s in (1, -1):                                                # two studs in it
    p = on_tail(s * .325, .375)[0]
    g.rbox((s * .325 - .026, p.y - .030, .357), (s * .325 + .026, p.y - .002, .395), "CarPaint", .008, 2)
st, L = seat_of("pipe")
drawn(st, P, L, "CarPaint", .012)
st.wall(P, L, UP, [(.0, .008), (.004, .060)], "LampDark")
st.ladder(P, st.inset(L, .003), 4, 1, "LampDark", lambda q, e, x, f: .058, go=UP, exact=True)
fit.absorb(P, LIP_R)
tray(g, AXR + RAR, 1.935)
P.geo(g)

# ---- the hatch: nearly all glass, running out in the tail's lip ------------------------------------------------------------------------------
P, RG = BOOT, Part()
with skin.holes(ZONES["hatch"]):
    skin.skin_part(P, ZONES["boot"], paint, back=lambda fi: "Interior", wall_mat="LampDark", skip_back=lambda fi: F[fi][1] == "ring" or F[fi][2] + NX >= CI["RC"] - 1)
st, L = seat_of("hatch")
drawn(st, P, L, "CarPaint", .008, inside="Interior")
st.bead(P, L, .0060, .0014, "Trim")
st.ring(P, [(st.inset(L, .005), -.0010), (st.inset(L, .046), -.0008)], "Trim")
st.ladder(RG, st.inset(L, .041), 12, 6, "Glass", lambda q, e, x, f: -.0014, exact=True)

TIP_ = [G[r][CI["RC"]] for r in range(R_HI, NR)] + [G[LAST][c] for c in range(CI["RC"] - 2, CI["E1"] + 2)]
for part_ in (B, BOOT):                                          # where the lip runs out to an edge nothing fits between its two sides: no walls, no back there
    for i in range(len(part_.f) - 1, -1, -1):
        c_ = sum((part_.v[j] for j in part_.f[i]), Vector()) / len(part_.f[i])
        if part_.mat[i] != "CarPaint" and min((flip_x(c_, 1 if c_.x > 0 else -1) - p).length for p in TIP_) < .046:
            for l_ in (part_.f, part_.n, part_.mat, part_.smooth, part_.tex):
                del l_[i]
SIDE_ = [G[LAST][c] for c in range(CI["BX"], CI["RC"] + 1)] + [G[r][CI["RC"]] for r in range(R_HI + 2, NR)]
for i, f in enumerate(BOOT.f):                                   # the lid stands a little proud along the wings: its edge is paint, only the gap is dark
    if BOOT.mat[i] == "LampDark":
        c_ = sum((BOOT.v[j] for j in f), Vector()) / len(f)
        if min((flip_x(c_, 1 if c_.x > 0 else -1) - p).length for p in SIDE_) < .032:
            BOOT.mat[i] = "CarPaint"

GAP_ = [G[R_HI + 2][c] for c in range(CI["RC"] + 1, CI["T4"] + 1)] # dark behind the seam under the lip there
for s in (1, -1):
    for a_, b_, wa, wb in zip(GAP_, GAP_[1:], [.0045] + [.007] * 20, [.007] * 20):
        look_face(B, [flip_x(p, s) + Vector((0, -.007, dz)) for p, dz in ((a_, -wa), (b_, -wb), (b_, wb), (a_, wa))], "LampDark", (0, 1, 0))

body = B.build("body", root)
for nm, (P, uv) in glass.items():
    P.build(nm, body, uv)
INF.build("body_inner_front", body)
INR.build("body_inner_rear", body)
BON.build("body_panel_bonnet", body)
BUMP.build("body_panel_bumper_front", body)
REAR.build("body_panel_bumper_rear", body)
BOOT.build("body_panel_boot", body)
RG.build("body_panel_boot_glass", body, lambda p: (p.x, p.z * 1.4))
for s, m in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m(H).build("body_panel_headlamp_" + s, body)
    m(L_).build("body_panel_headlamp_%s_glass" % s, body, lambda p: (p.x, p.z))

# ---- doors: no frame, the handle's cup in a black panel behind the glass -------------------------------------------------------------------
XC = .700                                                        # the card's face
DG, DH = Part(), Part()
N = stW.inset(LW, .0110)
CUT, LN_ = .790, .56
strip = dict(lean=LN_, stops=(CUT,), exact=True)
stW.ladder(DG, N, 11, 4, "Glass", lambda q, e, x, f: -.0030, keep=lambda x, f: x < CUT, **strip)
stW.ladder(DH, N, 11, 4, "Trim", lambda q, e, x, f: -.0012, keep=lambda x, f: x > CUT, **strip)
stW.ladder(DH, N, 11, 4, "Interior", lambda q, e, x, f: -.0120, keep=lambda x, f: x > CUT - .012, lean=LN_, stops=(CUT - .012,), exact=True)
k0 = len(DH.f) // 2
for i in range(k0, len(DH.f)):
    DH.f[i].reverse()
g = Geo()
hy, hz = .842, .893                                              # the cup, its lever, the lock above
cup = soft([(hy - .036, hz - .024), (hy + .030, hz - .024), (hy + .032, hz + .016), (hy + .004, hz + .026), (hy - .022, hz + .016)], [.016, .016, .016, .018, .018], .03, 4)
cp_ = [on_side(a, b) for a, b in cup]
mid = on_side(hy, hz)
for i in range(len(cp_)):
    a, b = cp_[i], cp_[(i + 1) % len(cp_)]
    g.poly([mid[0] + mid[1] * .0008, a[0] + a[1] * .0008, b[0] + b[1] * .0008], "LampDark", mid[1])
q = [on_side(hy + a, hz + b) for a, b in ((-.024, -.006), (.026, -.006), (.026, .010), (-.016, .010))]
g.poly([p + n * .0050 for p, n in q], "Gloss", mid[1])
p, n = on_side(.872, .952)
g.lathe([(.000, .0100), (.0025, .0095), (.0025, .0065), (.0012, .0060), (.0012, 0)], ["Trim", "Trim", "Chrome", "Chrome"], p, n, 12)
DH.geo(g)
for s, sx in (("L", 1), ("R", -1)):
    P = Part()
    skin.skin_part(P, ZONES["door_" + s], paint, back=lambda fi: "Interior", wall_mat="LampDark")
    fit.absorb(P, DH if s == "L" else fit.mirror(Part, DH))
    be = [G[LAST][c] for c in range(CI["DF"], CI["DR"] + 1)]
    be[0], be[-1] = be[0].lerp(be[1], .06), be[-1].lerp(be[-2], .04)
    prof = [("Rubber", lambda p: (p.x - .003, p.z - .010)), ("Rubber", lambda p: (p.x - .020, p.z - .012)), ("Trim", lambda p: (p.x - .024, p.z - .012)),
            ("Trim", lambda p: (max(XC, p.x - .045), p.z - .016)), ("Dash", lambda p: (XC - .004, p.z - .050)), ("Interior", lambda p: (XC, p.z - .085)), ("Interior", lambda p: (XC + .002, .590)), ("Dash", lambda p: (XC - .004, .575)),
            ("Dash", lambda p: (XC + .002, .440)), ("Dash", lambda p: (XC + .030, .315))]
    rows = [[Vector((sx * f(p)[0], min(p.y, lerp(.44, .84, sm((f(p)[1] - .30) / .52))), f(p)[1])) for p in be] for _m, f in prof]
    for k in range(len(rows) - 1):
        for i in range(len(be) - 1):
            look_face(P, [rows[k][i], rows[k][i + 1], rows[k + 1][i + 1], rows[k + 1][i]], prof[k + 1][0], (sx, 0, .5) if k == 0 else (-sx, 0, .9), True)
    g = Geo()
    lo, hi = sorted((sx * XC, sx * (XC - .052)))
    g.rbox((lo, .060, .545), (hi, .470, .590), "Dash", .014, 2)                                               # armrest, inner handle, a speaker
    g.rbox((lo + (0 if sx < 0 else .040), .020, .690), (hi - (0 if sx > 0 else .040), .120, .725), "Chrome", .005, 1)
    P.geo(g)
    P.build("body_panel_door_" + s, body)
    (DG if s == "L" else fit.mirror(Part, DG)).build("body_panel_door_%s_glass" % s, body, lambda p: (p.y, p.z))

# mirrors: a smooth pod whose inner end bends down into its own stalk
g = Geo()
PATH = [((.742, -.068, .790), .040, .030), ((.752, -.064, .820), .036, .027), ((.764, -.052, .850), .036, .030), ((.786, -.036, .878), .042, .042), ((.820, -.020, .896), .050, .055), ((.862, -.010, .900), .054, .061),
        ((.905, -.004, .898), .053, .060), ((.940, .000, .893), .046, .051), ((.960, .003, .889), .030, .034), ((.967, .004, .888), .004, .005)]
Y_M = .034                                                       # the glass' plane: the pod's back is cut flat there
rows = []
for i, (p_, a_, b_) in enumerate(PATH):
    p0, p1 = Vector(PATH[max(i - 1, 0)][0]), Vector(PATH[min(i + 1, len(PATH) - 1)][0])
    t_ = (p1 - p0).normalized()
    v1 = (Vector((0, 1, 0)) - t_ * t_.y).normalized()
    v2 = t_.cross(v1)
    ring = [Vector(p_) + v1 * a_ * 1.15 * math.cos(t) + v2 * b_ * math.sin(t) for t in (2 * math.pi * k / 20 for k in range(21))]
    rows.append([Vector((q.x, min(q.y, Y_M), q.z)) for q in ring])
cen = lambda c: min((Vector(p_) for p_, _a, _b in PATH), key=lambda q: (q - c).length)
g.grid(rows, "CarPaint", lambda c: c - cen(c))
g.shade(60)
face = [Vector((.868 + .076 * math.cos(t) * (1 if math.cos(t) > 0 else .92), Y_M + .0012, .898 + .046 * math.sin(t))) for t in (2 * math.pi * k / 22 for k in range(22))]
rim = [Vector((.868 + (p.x - .868) * 1.07, Y_M + .0006, .898 + (p.z - .898) * 1.10)) for p in face]
g.poly(rim, "Trim", (0, 1, 0))
g.poly(face, "Mirror", (0, 1, 0))
cp.side_pair(g, "body_panel_mirror", body)

# ---- small parts on the body ------------------------------------------------------------------------------------------------
P = Part()
d = Geo()
SG = cp.Surf(bpy.data.objects["body_glass_front"], body)
cp.wiper(d, SG, (.44, -.385), (.02, -.435), blade=.52)
cp.wiper(d, SG, (-.12, -.480), (-.52, -.310), blade=.46)
p, n = hit((-3, 1.008, .940), (1, 0, 0))                          # the polished filler cap on the right quarter, in its own round hollow
d.lathe([(.0006, .0640), (.0030, .0610), (.0004, .0570)], "LampDark", p, n, 28)
d.lathe([(-.004, .0570), (.0060, .0560), (.0100, .0525), (.0100, .0470), (.0160, .0440), (.0200, .0310), (.0210, 0)], "Chrome", p, n, 28)
fw_ = (Vector((0, 1, 0)) - n * n.y).normalized()
up_ = n.cross(fw_)
for t in (0, 120, 240):
    q = p + (fw_ * math.cos(math.radians(t + 90)) + up_ * math.sin(math.radians(t + 90))) * .0510 + n * .0095
    d.cyl(q, q + n * .004, .0042, "ChromeDark", 6)
d.slab(p + fw_ * .054 + n * .011, fw_, n, (.013, .017, .006), "Chrome", .003, 1)
P.geo(d)
P.build("body_details", body)
rig = cp.empty("LampRig", root)
for nm in ("Headlight", "TurnFront", "TurnSide", "Brake", "TurnRear", "Reverse"):
    RIGP[nm].build(nm + "_L", rig)
    fit.mirror(Part, RIGP[nm]).build(nm + "_R", rig)

g = Geo()                                                        # the twin tail pipe by itself: the garage changes it
EX = [(.066, 2.078, .266), (-.066, 2.078, .266)]
for e in EX:
    cp.exhaust_tip(g, e, r=.0420, length=.22, N=20, mat_name="ChromeDark")
Part().geo(g).build("body_exhaust", body)
for i, e in enumerate(EX):
    cp.exhaust_mouth(i + 1, e, .0420, body)

# ---- cabin -------------------------------------------------------------------------------------------------------------------------
ZFL, YF, YB, X0 = .175, -.380, .665, .700
it.poly([(-X0, YF + .06, ZFL), (X0, YF + .06, ZFL), (X0, YB, ZFL), (-X0, YB, ZFL)], "Carpet", (0, 0, 1))
it.grid([[(x, y, z) for x in (-X0, -.3, 0, .3, X0)] for y, z in ((YF + .06, ZFL), (YF - .01, .36), (YF, .780))], "Carpet", (0, 1, .2))
for s in (1, -1):
    ys_ = (YF, -.05, .3, YB)
    it.grid([[(s * X0, y, ZFL) for y in ys_], [(s * (X0 + .004), y, .308) for y in ys_]], "Carpet", (-s, 0, 0))
    it.grid([[(s * (X0 + .004), y, .308) for y in ys_], [(s * .860, y, .308) for y in ys_]], "Trim", (0, 0, 1), smooth=False)                             # the sill
    it.grid([[(s * (X0 + .006), y, z) for y in (YF, -.200)] for z in (.20, .795)], "Dash", (-s, 0, 0))                                                   # by the feet
    side_ = [(.42, .308), (.50, .36), (.60, .48), (.72, .62), (.80, .78), (.815, .830)]                                                                     # behind the door's sweeping rear edge
    it.grid([[(s * a, y + .012, z) for a in (X0 + .010, .800 if z < .75 else .712)] for y, z in side_], "Interior", (0, -1, 0), smooth=False)
    it.grid([[(s * (X0 + .008), y, z) for y in (y0_ + .010, 1.00 if z > .73 else max(y0_ + .020, AXR - .012 - math.sqrt(max(0, (RAR * 1.03) ** 2 - (z - ZC) ** 2))))] for y0_, z in side_], "Interior", (-s, 0, 0), smooth=False)
    it.grid([[(s * a, y, z) for a, y in zip(xs_, (.80, 1.02, 1.20))] for xs_, z in (((.700, .680, .660), .850), ((.62,) * 3, .820), ((.575,) * 3, Z_DECK))], "Interior", (-s, 0, .6))              # the shelf beside the deck
it.grid([[(x, y, z) for x in (-X0, -.3, 0, .3, X0)] for y, z in ((YB, ZFL), (YB, .55), (YB + .06, .68), (Y_K0, Z_DECK + .001))], "Carpet", (0, -1, .3))
for s in (1, -1):                                                # the hoops' trimmed bulkhead behind the seats
    it.tube([(s * .640, .905, .760), (s * .600, .915, .960), (s * .500, .925, 1.040)], .022, "Interior", 6)
ZD = .775
cp.dashboard(it, -.240, .030, ZD, .682, .420, cluster_x=.350, vents=False)
shelf = [(-1, i) for i in range(NX, 0, -2)] + [(1, i) for i in range(NX % 2, NX + 1, 2)]                                     # from the dashboard's top on to the screen's foot
WB_ = T[CI["WB"] - NX]
it.grid([[Vector((s * min(WB_[i].x * .97, .690), WB_[i].y + .012, WB_[i].z - .016)) for s, i in shelf], [Vector((s * min(WB_[i].x * .97, .682), max(-.200, WB_[i].y + .05), ZD - .001)) for s, i in shelf]], "Dash", (0, 0, 1))
for x in (-.600, -.150, .150, .600):                              # round vents
    y = .034
    it.lathe([(-.004, .040), (.008, .038), (.010, .033), (.000, .030)], ["Dash", "TrimGrey", "Dash"], (x, y - .004, ZD - .085), (0, 1, .15), 14)
    it.disc((x, y - .003, ZD - .085), (0, 1, .15), .030, "LampDark", 12)
it.rbox((-.105, -.040, .430), (.105, .060, .700), "TrimGrey", .014, 1)                                                  # the middle: four small dials in a row, radio, heater
for k in range(4):
    c_ = (-.072 + .048 * k, .0615, .668)
    it.lathe([(-.002, .0215), (.003, .0205), (.003, .0180)], "Dash", c_, (0, 1, 0), 12)
    it.disc((c_[0], c_[1] + .001, c_[2]), (0, 1, 0), .0180, "LensWhite" if False else "LampDark", 12)
it.rbox((-.088, .054, .570), (.088, .064, .622), "LampDark", .003, 1)
for x in (-.058, 0, .058):
    it.cyl((x, .058, .510), (x, .076, .510), .017, "Dash", 10)
cp.steering_wheel(it, (.350, .190, .715), tilt=20.0, r=.182, spokes=3, mat_name="Dash", column=.22)
it.slab((.350, .168, .703), (1, 0, 0), (0, -math.sin(math.radians(20)), math.cos(math.radians(20))), (.070, .052, .020), "Dash", .014, 2)
A_ = math.radians(23)
for s in (1, -1):
    x, ys, zs, cu, bh = s * .355, .215, .330, .47, .50
    cp.seat(it, x, ys, zs, w=.490, cushion=cu, back_h=bh, recline=23.0, bolster=.055, headrest=False)
    up = Vector((0, math.sin(A_), math.cos(A_)))
    base = Vector((x, ys + cu - .03, zs - .03))
    it.slab(base + up * (bh + .075) + Vector((0, .040, 0)), (1, 0, 0), up, (.120, .110, .040), "Seat", .034, 3)                    # the head's part, one with the back
    it.bar((s * .650, .800, .900), (s * .665, .660, .320), .045, .004, "Interior", (-s, -.6, .2))                              # the belt
it.rbox((-.120, -.060, ZFL), (.120, .665, .430), "Dash", .030, 2)                                                          # the broad tunnel, its lid, lever, handbrake
it.rbox((-.095, .400, .425), (.095, .660, .500), "Seat", .018, 2)
it.lathe([(0, .060), (.030, .038), (.075, .012)], "Seat", (0, .180, .425), (0, .05, 1), 12)
it.cyl((0, .180, .485), (0, .195, .575), .007, "Chrome", 8)
it.ball((0, .197, .590), .025, "Dash", 12, 7)
it.bar((-.070, .390, .445), (-.070, .180, .500), .026, .024, "Dash", (0, 0, 1), .008)
cp.rearview_mirror(it, (0.0, .235, 1.090), w=.215, h=.056)
for s in (1, -1):                                                # sun visors
    it.slab((s * .270, .250, 1.108), (1, 0, 0), (0, .97, .22), (.130, .050, .006), "Interior", .004, 1)
for x, w_ in ((.250, .05), (.335, .05), (.440, .035)):              # pedals
    it.slab((x, -.280, .330), (1, 0, 0), (0, .35, .94), (w_ / 2, .035, .006), "BeamSteel")
it.to_object("body_interior", body)

# ---- underside ------------------------------------------------------------------------------------------------------------
u_ = Geo()
tray(u_, AXF + RAF, AXR - RAR)
for ax, ra in ((AXF, RAF), (AXR, RAR)):
    u_.poly([(-.570, ax - ra - .01, .205), (.570, ax - ra - .01, .205), (.570, ax + ra + .01, .205), (-.570, ax + ra + .01, .205)], "Underbody", (0, 0, -1))
u_.rbox((-.16, -1.38, .146), (.16, -.50, .195), "Chassis", .03)
u_.cyl((0, -.50, .182), (0, AXR - .12, .185), .032, "Chassis", 6)
u_.ball((0, AXR, .205), .085, "Chassis", 8, 4)
for s in (1, -1):
    u_.cyl((s * .08, AXR, .205), (s * .64, AXR, WR), .022, "Chassis", 8)
    for ax in (AXF, AXR):
        u_.cyl((s * .40, ax + .16, .195), (s * .62, ax, WR - .10), .020, "Chassis", 8)
        u_.cyl((s * .40, ax - .16, .195), (s * .62, ax, WR - .10), .020, "Chassis", 8)
    u_.tube([(s * .30, -.95, .178), (s * .26, -.50, .182), (s * .24, .60, .184), (s * .30, 1.05, .190), (s * .30, 1.50, .215)], .028, "Exhaust", 6)
    u_.tube([(s * .22, 1.780, .255), (s * .10, 1.840, .262), (s * .066, 1.885, .266)], .034, "Exhaust", 8)
u_.rbox((-.420, 1.535, .205), (.420, 1.790, .305), "Chassis", .045, 2)                                                      # the silencer lies across
Part().geo(u_).build("body_under", body)

# ---- wheels: five broad spokes, polished, a big hexagon in the middle ---------------------------------------------------------------------------
WW, RIM = .270, .219
WWR = .300


def wheel_(ww):
    af = cw.flange_a(ww)
    return dict(R=WR, W=ww, rim_R=RIM, N=36, rim_mat="Rim", barrel_mat="RimShade", tyre=dict(grooves=0, bulge=.006), valve=False,
                disc=dict(r=.158, a=af - .104, th=.026), caliper=dict(mat="Caliper"),
                face=[dict(kind="spokes", n=5, r0=.040, r1=.112, a0=af - .024, a1=af - .017, w0=.104, w1=.064, th=.030, K=2, mat="Rim", side_mat="Rim"),
                      dict(kind="spokes", n=5, r0=.112, r1=.170, a0=af - .017, a1=af - .0110, w0=.064, w1=.063, th=.030, K=1, mat="Rim", side_mat="Rim"),
                      dict(kind="spokes", n=5, r0=.170, r1=.196, a0=af - .0110, a1=af - .0085, w0=.063, w1=.086, th=.028, K=1, mat="Rim", side_mat="Rim"),
                      dict(kind="spokes", n=5, r0=.196, r1=RIM - .001, a0=af - .0085, a1=af - .0060, w0=.086, w1=.150, th=.026, K=2, mat="Rim", side_mat="Rim"),
                      dict(kind="ring", prof=[(af - .064, 0.0), (af - .064, .070), (af - .030, .070), (af - .019, .062), (af - .017, .044), (af - .017, 0)], mat="Rim", N=30),
                      dict(kind="cap", r=.0400, a=af - .012, h=.007, mat="Chrome", shape="flat", N=30),
                      dict(kind="cap", r=.0270, a=af - .0045, h=.011, mat="ChromeDark", shape="flat", N=6)])


cw.add_wheels(root, wheel_(WW), wheel_(WWR), .762, .776, AXF, AXR)

DIAL = (.350, ZD + .022)                                         # between the dials, and their height (cp.dashboard)
cg.finish(root, rig, NAME, OUT, (WR, WW, RIM), DIAL, interior=.80, panels=[p for p in cp.PANELS if p != "grille"])
cg.save(OUT)
