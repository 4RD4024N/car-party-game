"""
The rotary coupe of the nineties, late series (coupe-fd), built from nothing:

  blender -b --python gen_coupe_fd.py -- <out .blend>

coupe_fd_shell.py holds the outer skin; how it is cut, seated, checked and saved is cargrid.py's. This car's own: every opening is an
outline drawn on the skin (the cells it touches are its seat), pop-up lamps that stand up, three round lamps a side behind a black pane
across the tail, a hatch that is nearly all glass, a wing on two fins. No badges.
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
import coupe_fd_shell as S
from caratlas import Atlas, KIND, RUBBER, TILES
from cargrid import Part, glow, picture, sheet, thin, lerp, sm
from carfit import soft, oval, drawn
from coupe_fd_shell import CI, RI, NX, NR, NC, SK, JS, AXF, AXR, WR, ZC, RA

Geo = cp.Geo
NAME = "coupe-fd"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None
# the tail lamp laid flat, metres from its inner end and its foot: two red rounds, the amber one outside
TL_W, TL_H, TL_R = .440, .170, .0415


class Mine(Atlas):
    """This car's own pictures."""

    def _tail(self, s, t):
        """Behind the smoked pane: three rounds of pressed glass in black."""
        x, y = s * TL_W, t * TL_H
        c = np.full(s.shape + (3,), .007)
        c = self._mix(c, (.018, .018, .020), self._band((y / .012) % 1, .42, .58, .2) * .5)
        for (cx, cy), col in zip(TL_AT, ((.80, .022, .020), (.80, .022, .020), (.78, .22, .016))):
            d = np.hypot(x - cx, y - cy)
            ring = .72 + .42 * np.clip(1.4 - 3 * np.abs(((d / .0075) % 1) - .5), 0, 1)
            rib = self._prisms((x - cx) / .044, (y - cy) / .044, 6)
            c = self._mix(c, (.05, .05, .053), 1 - self._step(d, TL_R + .0045, .002))
            c = self._mix(c, np.array(col) * (np.where(d < .026, rib, ring))[..., None], 1 - self._step(d, TL_R, .002))
        return c

    def _lamp(self, s, t):
        """The raised lamp's bowl behind upright flutes, brighter round the bulb."""
        x, y = (s - .5) * 2, (t - .5) * 2
        r = np.hypot(x * .95, y * .80)
        flute = .5 + .5 * np.cos(x * math.pi * 26)
        c = np.array((.60, .62, .65)) * ((.44 + .36 * flute) * (1.10 - .38 * r))[..., None]
        c = self._mix(c, (.90, .91, .92), np.exp(-((r - .42) / .13) ** 2) * .5 * flute)
        c = self._mix(c, (.15, .16, .18), np.clip(1 - np.hypot(x * 1.6, y) / .22, 0, 1))
        c = self._mix(c, (.30, .31, .33), self._band(y, -.30, -.27, .03) * .7)
        return self._mix(c, (.16, .17, .19), 1 - self._band(s, .02, .98, .02) * self._band(t, .035, .965, .03))

    def _core(self, s, t):
        """The radiator deep in the middle opening: fine dark fins, thin tubes, a black frame."""
        c = np.repeat((.007 + .010 * (.5 + .5 * np.sin(s * np.pi * 2 * 110)))[..., None], 3, 2)
        c = self._mix(c, (.024, .025, .027), (1 - self._band((t * 11) % 1, .16, .84, .06)) * .8)
        return c * (1.0 - .45 * t)[..., None] * (self._band(s, .02, .98, .01))[..., None]

    def _corner(self, s, t):
        """The seats' red cloth: a fine weave, a darker seam round it, three stitched flutes."""
        w = .5 + .5 * np.sin(s * 256 * 2.1) * np.sin(t * 128 * 2.1)
        f = (t * 4) % 1
        v = (.80 + .25 * w) * (.84 + .22 * np.sin(math.pi * f) ** .5)
        c = np.array((.36, .012, .014)) * v[..., None]
        return self._mix(c, (.030, .004, .004), 1 - self._band(s, .03, .97, .015) * self._band(t, .03, .97, .02))


TL_AT = [(.101, .070), (.193, .070), (.288, .072)]                # their middles from the lamp's inner end and foot, measured on the skin (printed below)
cp.reset()
ATLAS = Mine(NAME)
KIND.update({k: RUBBER for k in ("Seat", "Cloth", "Carpet", "Interior")})
x_, y_, w_, h_ = TILES["corner"]
ATLAS.alpha[y_:y_ + h_, x_:x_ + w_] = RUBBER
cg.materials(ATLAS, Rim=((.215, .221, .233), .8, .30), RimShade=((.085, .088, .092), .6, .45), TrimGrey=((0.045, 0.047, 0.050), 0.0, 0.65), LipGrey=((.028, .029, .032), 0.0, .6), BeamSteel=((0.50, 0.52, 0.55), 0.0, 0.50), Gloss=((.0065, .0065, .0075), 0.0, .2),
             Seat=((.017, .017, .018), 0.0, 0.70), Cloth=((.36, .012, .014), 0.0, .9), Carpet=((.024, .024, .025), 0.0, .95), Caliper=((.50, .020, .012), 0.0, .4),
             Interior=((0.020, 0.020, 0.022), 0.0, 0.75))
cp.mat("GlassLamp", (.34, .39, .43), 0.0, .05, .04)              # clearer glass and a brighter reflector than the shared ones
cp.mat("LampSilver", (.90, .91, .93), 0.0, .25)
hl.materials()
cp.mat("GlassTail", (.030, .032, .036), 0.0, .05, .10)
root = cp.empty(NAME)
LAST = NR - 1

# ---- the whole skin, both sides ------------------------------------------------------------------------------------------
G = S.ring()
T = S.top(G)
W = S.side(G, T)
print("FAIR moved", ["%.1f mm" % (d * 1000) for d in S.FAIRED])
skin = cg.Skin(S)
skin.add(G, "ring")
skin.add(T, "top")
skin.add(W, "side", CI["WB"])
R_LI, R_M0, R_M1, R_AR, R_WD, R_ST, R_HI = (RI[k] for k in ("li", "m0", "m1", "ar", "wd", "st", "hi"))
skin.sharpen([G[LAST][c] for c in range(CI["WB"], CI["BX"] + 1)])   # the belt under the windows
skin.sharpen([G[LAST][c] for c in range(CI["RC"], NC)])          # the tail's upper edge
skin.sharpen([G[R_LI][c] for c in range(CI["A1"], CI["B0"] + 1)])
for c in ("HR", "WB"):
    skin.sharpen(T[CI[c] - NX])
V, F = skin.V, skin.F
BVH = BVHTree.FromPolygons([tuple(v) for v in V], [f[0] for f in F])


def hit(at, way):
    """(point, outward normal) where a ray meets the skin."""
    p, n, _i, _d = BVH.ray_cast(Vector(at), Vector(way).normalized(), 6.0)
    return p, (n if n.dot(Vector(way)) < 0 else -n)


on_hood = lambda x, y: hit((x, y, 3), (0, 0, -1))
on_side = lambda y, z: hit((3, y, z), (-1, 0, 0))
on_nose = lambda x, z: hit((x, -4, z), (0, 1, 0))
on_tail = lambda x, z: hit((x, 4, z), (0, -1, 0))
UP, BACK = Vector((0, 0, 1)), Vector((0, 1, 0))


def unroll(row, cols):
    """flat(vertex, cell) -> (way along the row seen from above, height)."""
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


OPEN = {}                                                        # name -> (cells, outline, flat)


def opening(name, tag, r0, r1, c0, c1, flat, L, both=False):
    """The cells of a patch's run that the outline L touches, counted on the left; both: it lies across the middle."""
    dens = fit.dense([tuple(q) for q in L], .012)
    out = set()
    for f in F:
        if f[1] != tag or f[4] < 0 or not (r0 <= f[2] < r1 and c0 <= f[3] < c1):
            continue
        Q_ = np.array([flat(V[v]) for v in f[0]])
        if any(inside(q, L) for q in Q_) or any(inside(q, Q_) for q in dens):
            out.add((f[2], f[3]))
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


XZ, XY = (lambda p: (p.x, p.z)), (lambda p: (p.x, p.y))
both_ = lambda half: [(-x, z) for x, z in half[::-1]] + list(half)       # an outline from its left half, listed from the foot's middle up

ALN = unroll(R_AR + 1, range(0, CI["A0"] + 1))
ALT = unroll(R_HI, range(NC - 1, CI["B1"], -1))
ALB = unroll(R_AR, range(NC - 1, CI["B1"], -1))
FN, FT, FB = (lambda p: (ALN(p), p.z)), (lambda p: (ALT(p), p.z)), (lambda p: (ALB(p), p.z))
N_ = lambda pts: [FN(on_nose(x, z)[0]) for x, z in pts]
# the nose lamp: tall and round outside, a point inside; the two mouths beside the middle one
L_NOSE = ccw(soft(N_([(.436, .4270), (.500, .4215), (.600, .4330), (.694, .4500), (.710, .5190), (.610, .5260), (.512, .4930)]), [.010, .12, .2, .024, .030, .10, .10], .035, 5))
L_SIDE = ccw(soft(N_([(.468, .2620), (.650, .2560), (.722, .2950), (.728, .3900), (.424, .3800)]), [.020, .05, .06, .018, .014], .04, 5))
_h = [(.0, .2350), (.12, .2355), (.24, .2385), (.330, .2560), (.360, .3300), (.366, .3830)]
L_MID = ccw(soft(both_(_h[1:]), [.012, .05, .05, .2, .2, .2, .2, .05, .05, .012], .05, 4))
opening("lamp", "ring", R_AR - 1, R_ST, CI["F2"], CI["SE"], FN, L_NOSE)
opening("mouths", "ring", R_LI, R_AR - 1, CI["F2"], CI["SE"], FN, L_SIDE)
opening("mouth", "ring", R_LI, R_AR - 1, 0, CI["F2"], XZ, L_MID, True)
# the scoop behind the front wheel
L_VENT = ccw(soft([(-.800, .497), (-.866, .468), (-.880, .385), (-.848, .300), (-.780, .272), (-.690, .284), (-.622, .335), (-.616, .430), (-.668, .488)], [.06, .06, .10, .06, .06, .10, .06, .06, .08], .030, 8), .0002, .028)
YZ = lambda p: (p.y, p.z)
opening("vent", "ring", R_LI, R_WD, CI["A1"], CI["DF"], YZ, L_VENT)
# the door's window, laid along its slope
LEAN = Vector((-.51, 0, .86)).normalized()
YL = lambda p: (p.y, p.dot(LEAN))
belt = lambda y: float(np.interp(y, [G[LAST][c].y for c in range(CI["DF"], CI["B0"] + 1)], [G[LAST][c].z for c in range(CI["DF"], CI["B0"] + 1)]))
_d = [(y, belt(y) + .005) for y in (-.415, -.20, 0, .20, .40, .58, .676)] + [(.693, .935), (.671, 1.005), (.622, 1.085), (.548, 1.142), (.45, 1.163), (.30, 1.168), (.20, 1.163), (.10, 1.142), (0, 1.097), (-.20, .984)]
L_DOOR = ccw(soft([YL(on_side(y, z)[0]) for y, z in _d], [.008, .3, .3, .3, .3, .3, .018, .05, .16, .16, .16, .2, .3, .3, .25, .25, .4], .05, 5))
opening("window", "side", 0, SK - 1, CI["WB"], CI["BX"], YL, L_DOOR)
# the hatch's glass
_h = [(.18, .7870), (.36, .7870), (.500, .7860), (.548, .8240), (.588, .9250), (.611, 1.0400), (.606, 1.1800), (.560, 1.3400), (.470, 1.4900), (.330, 1.6030), (.170, 1.6520), (.0, 1.6660)]
L_HATCH = ccw(soft([(-x, y) for x, y in _h[:-1]][::-1] + _h, [.4] * 7 + [.05, .05, .4, .4, .4, .4, .05, .05] + [.4] * 8, .07, 4))
opening("hatch", "top", CI["B0"] - NX, CI["TL"] - NX, 0, NX, XY, L_HATCH, True)
# the tail lamp from the lid's slanted seam round to the wing; the long lens in the bumper; the plate's place
T_ = lambda f, pts: [f(on_tail(x, z)[0]) for x, z in pts]
_o = lambda y, z: FT(on_side(y, z)[0])
L_TAIL = ccw(soft(T_(FT, [(.434, .6720), (.560, .6715)]) + [_o(1.840, .6900), _o(1.795, .7500), _o(1.815, .8180)] + T_(FT, [(.560, .8350), (.345, .8440), (.342, .8040)]), [.034, .2, .035, .05, .035, .2, .010, .022], .035, 5))
L_BUMP = ccw(soft(T_(FB, [(.422, .4640), (.560, .4640), (.662, .4800), (.640, .5060), (.422, .5100)]), [.016, .1, .012, .05, .016], .035, 4))
L_PLATE = ccw(soft([(-.178, .3420), (.178, .3420), (.186, .5020), (-.186, .5020)], [.016] * 4, .06, 3))
opening("tail", "ring", R_ST, LAST, CI["SB"], CI["R1"], FT, L_TAIL)
opening("fog", "ring", R_M0, R_WD, CI["T5"], CI["R1"], FB, L_BUMP)
opening("plate", "ring", R_M0, R_WD, CI["T4"], NC, XZ, L_PLATE, True)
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
        if c < CI["SE"] or c < CI["A0"] and r < R_AR:
            return "bumper_front"
        if CI["DF"] <= c < CI["DR"] and r >= R_M0:
            return "door" + s
        if c >= CI["B1"] and r < (R_AR + 1 if c < CI["TL"] else R_ST):
            return "bumper_rear"
        return "boot" if r >= R_ST and c >= CI["TI"] or R_ST <= r < R_HI and c >= CI["T4"] else "body"
    if tag == "top":                                             # its rows are the ring's columns, its columns run out from the middle
        cc = r + NX
        if cc < CI["A0"] and c >= S.LID:
            return "popup" + s
        if cc < CI["HR"]:
            return "bonnet"
        if CI["WB"] <= cc < CI["WT"] and c < NX - 1:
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
    if t == "top" and CI["HR"] <= r + NX < CI["WB"]:
        return "LampDark"                                        # the cowl: as Trim its sky rim made a pale band before the screen
    if t == "ring" and c >= CI["TI"] and r >= R_HI:
        return "Gloss"                                           # the pane between the lamps
    return "Trim" if t == "ring" and c >= CI["B1"] and r < R_M0 else "CarPaint"      # the valance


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


def side_line(r, c0, c1, trim0=0.0, trim1=0.0):
    """Points and normals along the ring's row r."""
    out = []
    for c in range(c0, c1 + 1):
        p = G[r][c]
        a, b = G[r][max(c - 1, 0)], G[r][min(c + 1, NC - 1)]
        if a is None or b is None or in_open(c - 1) or in_open(c + 1):
            a, b = (a if a is not None and not in_open(c - 1) else p), (b if b is not None and not in_open(c + 1) else p)
        n = Vector((b.y - a.y, -(b.x - a.x), 0)).normalized()
        out.append((p.copy(), n))
    if trim0:
        out[0] = (out[0][0].lerp(out[1][0], trim0 / (out[1][0] - out[0][0]).length), out[0][1])
    if trim1:
        out[-1] = (out[-1][0].lerp(out[-2][0], trim1 / (out[-2][0] - out[-1][0]).length), out[-1][1])
    return out


def side_lens(P, y0, y1, z, mat, lit=None):
    """A slim oval lens lying on the bumper's side."""
    ys = [lerp(y0, y1, t) for t in (0, .06, .20, .50, .80, .94, 1)]
    hs = [.35, .78, 1, 1, 1, .78, .35]
    for part, m_, lift, grow in ((P, "LampDark", .0030, 1.0), (P, mat, .0075, .80)) + (((lit, "LampShell", .0105, .82),) if lit is not None else ()):
        cols = []
        for y, h_ in zip(ys, hs):
            y = lerp(.5 * (y0 + y1), y, 1 if grow == 1 else .955)
            col = []
            for f in (-1, -.5, .5, 1):
                p, n = on_side(y, z + f * .0170 * h_ * grow)
                col.append(p + n * (lift if abs(f) < 1 else lift * (.15 if part is P else .55)))
            cols.append(col)
        for a, b in zip(cols, cols[1:]):
            for i in range(3):
                look_face(part, [a[i], b[i], b[i + 1], a[i + 1]], m_, (1, 0, 0), True)


in_open = lambda c: any(a[1] < c < a[3] for a in S.ARCH)
BOTH = lambda dst, q: (fit.absorb(dst, q), fit.absorb(dst, fit.mirror(Part, q)))

# ---- body -----------------------------------------------------------------------------------------------------------------
B, BUMP, BOOT, BON = Part(), Part(), Part(), Part()
INF, INR, _bc, _bf, _br = Part(), Part(), Part(), Part(), Part()   # inner front, inner rear; the skin's back: cabin, front, rear


def body_back(fi):
    _v, t, r, c, _s = F[fi]
    return "CarPaint" if t == "ring" and (c < CI["HR"] or c >= CI["B1"]) else "Interior"


def back_home(fi):
    _v, t, r, c, _s = F[fi]
    if t == "ring" and c < CI["HR"]:
        return _bf
    return _br if t == "ring" and c >= CI["B1"] else _bc


HOLES = [fi for z in ("glass_front", "window_L", "window_R", "tail_L", "tail_R", "vent_L", "vent_R", "popup_L", "popup_R") for fi in ZONES[z]]
with skin.holes(HOLES):
    skin.skin_part(B, ZONES["body"], paint, flange=.018, wall_mat="LampDark", back=body_back, back_to=back_home,
                   skip_back=lambda fi: F[fi][1] == "ring" and CI["DF"] <= F[fi][3] < CI["DR"])
fit.absorb(B, _bc.coarse(.4))
fit.absorb(INF, _bf.coarse(.25))
fit.absorb(INR, _br.coarse(.25))

# behind the gap between the wing and the door, the door and the rear: without it the sky shows through
for c in (CI["DF"], CI["DR"]):
    for sx in (1, -1):
        rows_ = []
        for r in range(R_LI, NR):
            p, w_ = G[r][c], (G[r][c + 1] - G[r][c - 1]).normalized()
            n = w_.cross(G[min(r + 1, LAST)][c] - G[max(r - 1, 0)][c]).normalized()
            n = n if n.x > 0 else -n
            rows_.append([flip_x(p + w_ * d - n * .022, sx) for d in (-.030, .030)])
        for a, b in zip(rows_, rows_[1:]):
            look_face(B, [a[0], a[1], b[1], b[0]], "LampDark", (sx, 0, .1))
            look_face(B, [p - Vector((sx * .004, 0, 0)) for p in (a[0], a[1], b[1], b[0])], "Interior", (-sx, 0, 0))
le_ = [G[R_ST][c] for c in range(CI["TI"], NC)]                    # behind the seam under the hatch
for sx in (1, -1):
    for a, b in zip(le_, le_[1:]):
        q = [flip_x(p + Vector((0, -.022, dz)), sx) for p, dz in ((a, -.026), (b, -.026), (b, .030), (a, .030))]
        look_face(B, q, "LampDark", (0, 1, 0))
        look_face(B, [p + Vector((0, -.003, 0)) for p in q], "Interior", (0, -1, 0))

# ---- windscreen, the doors' openings with their seal ---------------------------------------------------------------------------------
glass = {}
foot, head = T[CI["WB"] - NX][0], T[CI["WT"] - NX][0]
P = Part()
way_ = (head - foot).normalized()
row_ = [(p.x, p.dot(way_)) for p in T[CI["WB"] - NX]]
foot_b = lambda x: float(np.interp(abs(x), [p[0] for p in row_], [p[1] for p in row_]))
skin.window(ZONES["glass_front"], B, P, skin.on_plane((1, 0, 0), head - foot), .004, .045, lambda q: "Trim" if q[1] < foot_b(q[0]) + .03 else "CarPaint", .015, .0042, band=.026, n=10, rows=5)
glass["body_glass_front"] = (P, lambda p: (p.x, p.z * 1.4))
stW, LW = seat_of("window")
Q = Part()
drawn(stW, Q, LW, "CarPaint", .010, inside="Interior")
stW.ring(Q, [(LW, .0004), (stW.inset(LW, .004), .0042), (stW.inset(LW, .010), .0042), (stW.inset(LW, .0165), .0006), (stW.inset(LW, .0185), -.010)], "Trim")       # the broad black seal the door's glass closes on
BOTH(B, Q)

# ---- wheel arches: the skin's edge turned in, a liner, the inner wall ---------------------------------------------------------
LIP_F, LIP_R = Part(), Part()                                    # what of the edges belongs to the bumpers
XW = .500
for ax, c0, cm, c1, row in S.ARCH:
    r1 = RI[row]
    edge = [G[r][c0] for r in range(r1 + 1)] + [G[r1][c] for c in range(c0 + 1, c1)] + [G[r][c1] for r in range(r1, -1, -1)]
    I_ = INF if ax < 0 else INR
    for sx in (1, -1):
        m = [flip_x(p, sx) for p in edge]
        m1 = [Vector((sx * (p.x - .024), p.y, p.z)) for p in edge]
        m2 = [Vector((sx * XW, ax + (p.y - ax) * 1.03, ZC + (p.z - ZC) * 1.03)) for p in edge]
        for i in range(len(edge) - 1):
            own = LIP_F if ax < 0 and i < r1 else LIP_R if ax > 0 and i >= len(edge) - 1 - r1 else B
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



RIGP = {}
# the scoop behind the front wheel: a long shallow hollow in the paint, deep and dark at its round front end, running out to nothing at the door
st, L = seat_of("vent")
Q = Part()
drawn(st, Q, L, "CarPaint", .006)
y0_, y1_ = L[:, 0].min(), L[:, 0].max()
way = lambda x: (x - y0_) / (y1_ - y0_)                           # 0 at the front end, 1 by the door
MID_ = np.array((lerp(y0_, y1_, .52), (L[:, 1].min() + L[:, 1].max()) / 2))
rows = []
dark_w = lambda o: .19 * (1 - sm(way(o[0]) / .30))                # the dark end: a crescent that thins out along the edge
for t_ in (0, 0, .10, .22, .40, .66, 1):                   # the outline drawn together to a point, each ring as deep as its place asks
    T_ = [0.0 if not rows else lerp(max(dark_w(o), .004), 1, t_) for o in L]
    q = [o + (MID_ - o) * t for o, t in zip(L, T_)]
    rows.append([st.lift(p, -.050 * (1 - max(0, min(1, (way(p[0]) - .14) / .84))) ** 1.15 * sm(t / lerp(.20, .62, sm((way(o[0]) - .06) / .30))))[0] for p, o, t in zip(q, L, T_)])
ids = [[Q.vert(p) for p in w] for w in rows[:-1]] + [[Q.vert(rows[-1][0])] * len(L)]
for k, (a, b) in enumerate(zip(ids, ids[1:])):
    for i in range(len(L)):
        j = (i + 1) % len(L)
        dark = k == 0 and way((L[i][0] + L[j][0]) / 2) < .30
        st.face(Q, [a[i], a[j], b[j], b[i]] if k < len(rows) - 2 else [a[i], a[j], b[i]], "LampDark" if dark else "CarPaint", None, True)
BOTH(B, Q)

# ---- the pop-up lamps' pots and the corners of their openings --------------------------------------------------------------------------
stP = seat(left(ZONES["popup_L"]), lambda v, fi: XY(V[v]))
LP, tags = stP.rounded(1e-5, lambda q: .030 if q[0] < .5 else (.055 if q[1] > -1.70 else .10))
Q = Part()
stP.opening(Q, LP, tags, "CarPaint", depth=.014)
for m_ in (lambda p: p, lambda p: fit.mirror(Part, p)):
    spread(m_(Q), lambda p: BON if abs(p.x) < .55 and p.y > -1.93 or p.y > -1.79 else BUMP)
Q = Part()
stP.wall(Q, LP, UP, [(.0010, -.0155), (.004, -.110)], "LampDark")
stP.ladder(Q, stP.inset(LP, .003), 5, 2, "LampDark", lambda q, e, x, f: -.110, go=UP)
BOTH(B, Q)

for sx in (1, -1):                                               # behind the point where bonnet, bumper and lid meet
    q = [flip_x(Vector((x, y, z)), sx) for x, y, z in ((.405, -1.962, .566), (.480, -1.950, .566), (.480, -1.905, .580), (.405, -1.915, .580))]
    look_face(B, q, "LampDark", (0, -.4, 1))

# ---- the tail lamps: three rounds in black behind a smoked pane --------------------------------------------------------------------------
BED = .0170
Q, PANE_T = Part(), Part()
st, L = seat_of("tail")
drawn(st, Q, L, "CarPaint", .014)
seam = [on_tail(x, z)[0] for x, z in ((.343, .800), (.434, .672))]
a_in = L[:, 0].min()
for m_ in (lambda p: p, lambda p: fit.mirror(Part, p)):
    spread(m_(Q), lambda p: BOOT if abs(p.x) < .343 + (.800 - p.z) / .128 * .090 + .005 and p.z < .815 or abs(p.x) < .350 and p.z < .85 else B)
Q = Part()
st.bead(Q, L, .0042, .0010, "LampDark", sink=.006)
N, N2 = st.inset(L, .0034), st.inset(L, .0050)
a0, z0 = N2[:, 0].min(), N2[:, 1].min()
x0, x1 = N[:, 0].min(), N[:, 0].max()
st.ladder(PANE_T, N, 11, [0, .12, .5, .88, 1], "GlassTail", lambda q, e, x, f: -.0010 + .0040 * sm(e / .030), exact=True)
st.ring(Q, [(N, -.0040), (N2, -BED)], "LampDark", smooth=False)
fit_uv = lambda qs: [ATLAS.uv("tail", min(1, max(0, (q[0] - a0) / TL_W)), min(1, max(0, (q[1] - z0) / TL_H))) for q in qs]
st.ladder(Q, N2, 13, [0, .5, 1], "tail", lambda q, e, x, f: -BED, face_uv=fit_uv, exact=True)
st.ladder(Q, L, 9, 2, "LampDark", lambda q, e, x, f: -BED - .006)
P_ = {n: Part() for n in ("Brake", "TurnRear")}
at = lambda c: (a0 + c[0], z0 + c[1])
for c_, n_ in zip(TL_AT, ("Brake", "Brake", "TurnRear")):
    st.ladder(P_[n_], oval(at(c_), TL_R - .001, TL_R - .001, 20), 6, 2, "LampShell", lambda q, e, x, f: -BED + .0030, exact=True)
RIGP.update(P_)
print("TAIL LAMP inner %.3f foot %.3f, size %.3f x %.3f; rounds should be at" % (a0, z0, N2[:, 0].max() - a0, N2[:, 1].max() - z0), [tuple(round(v - o, 3) for v, o in zip(FT(on_tail(x, .733)[0]), (a0, z0))) for x in (.432, .525, .622)])
BOTH(B, Q)

# ---- what is only seen with parts gone: plain shapes, the detail drawn in the atlas ---------------------------------------
_nose, _tail = S.across("ar"), S.across("ar", False)
nose = lambda x: _nose(abs(x))
tail = lambda x: _tail(abs(x))
Z_BAY, X_BAY, Y_RAD, Y_FW = .250, .470, -1.760, -.720
g = Geo()
for sx in (1, -1):                                               # the bay's sides under the bonnet's edge, strut towers
    rows = []
    for c in thin(range(CI["A0"], CI["HR"] + 1), 8):
        e = G[LAST][c]
        rows.append([Vector((sx * a, e.y, z)) for a, z in ((e.x + .012, e.z - .016), (e.x - .030, e.z - .024), (X_BAY + .02, min(.660, e.z - .060)), (X_BAY, Z_BAY))])
    sheet(g, rows, "CarPaint", lambda c, sx=sx: Vector((-sx, 0, .6)))
    zs = S.HOOD_Z(AXF) - .090
    g.cyl((sx * .405, AXF, .60), (sx * .405, AXF, zs), .088, "CarPaint", 10, r1=.078, caps=False)
    g.cyl((sx * .405, AXF, zs - .004), (sx * .405, AXF, zs + .004), .074, "BeamSteel", 10)
g.bar((-.405, AXF, S.HOOD_Z(AXF) - .078), (.405, AXF, S.HOOD_Z(AXF) - .078), .036, .018, "EngineCoverRed", (0, 0, 1), .004)       # the bar between the towers
g.poly([(-X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_FW, Z_BAY), (-X_BAY, Y_FW, Z_BAY)], "EngineBay", (0, 0, 1))
hr_ = T[CI["HR"] - NX]
fw = [Vector((s * hr_[i].x, hr_[i].y + .012, hr_[i].z - .016)) for s, i in [(-1, k) for k in (12, 9, 6, 3)] + [(1, k) for k in (0, 3, 6, 9, 12)]]
sheet(g, [fw, [Vector((p.x, max(p.y, Y_FW + .02), .700)) for p in fw], [Vector((p.x * .75, Y_FW, Z_BAY)) for p in fw]], "CarPaint", (0, -1, 0), other="Interior")
front_ = [Vector((x, nose(x) + .165, .560 - .02 * (abs(x) / .42) ** 2)) for x in np.linspace(-.42, .42, 7)]
sheet(g, [front_, [Vector((p.x, max(Y_RAD, p.y + .04), p.z - .010)) for p in front_], [Vector((p.x, max(Y_RAD, p.y + .04), Z_BAY)) for p in front_]], "CarPaint", (0, .4, 1))
for s in (1, -1):                                                # frame legs and crush cans
    lo, hi = sorted((s * .350, s * .435))
    g.box((lo, Y_RAD, .330), (hi, AXF - RA - .02, .430), "CarPaint")
    g.box((lo + .008, nose(.40) + .165, .345), (hi - .008, Y_RAD, .425), "EngineMetal")
fs = g.sweep([Vector((x, nose(x) + .150, .425)) for x in np.linspace(-.400, .400, 9)], [(.020, .030), (.004, .010), (.004, -.010), (.020, -.030), (-.018, -.030), (-.018, .030)], "BeamSteel", up=(0, 0, 1))
g.shade(35, fs)
ze = .660                                                        # the small rotary far back: housings, the silver plenum and its elbow, two turbos, the black air box in front
for k in range(5):
    g.cyl((0, -1.250 + .085 * k, .400), (0, -1.175 + .085 * k, .400), .150 if k % 2 else .138, "EngineBlock" if k % 2 else "EngineMetal", 14)
g.rbox((-.080, -1.270, ze - .080), (.190, -.880, ze), "EngineCoverSilver", .030, 2)
for k in range(3):
    g.bar((.180, -1.200 + .13 * k, ze - .040), (.300, -1.200 + .13 * k, ze - .120), .050, .044, "EngineBright", (0, 1, 0), .012)
g.tube([(.040, -1.260, ze - .040), (.030, -1.420, ze - .050), (-.200, -1.500, ze - .080)], .044, "EngineMetal", 10)
for y in (-1.190, -.990):
    g.cyl((-.255, y - .060, .480), (-.255, y + .060, .480), .078, "EngineHeader", 12)
    g.cyl((-.255, y - .085, .480), (-.255, y - .060, .480), .046, "EngineBright", 10)
g.rbox((-.405, -1.640, .420), (-.090, -1.440, .640), "EnginePlastic", .020, 1)
g.rbox((-.390, -1.625, .636), (-.105, -1.455, .652), "Dash", .006, 1)
g.rbox((.180, -1.660, .400), (.390, -1.480, .600), "Battery", .010, 1)
g.tube([(-.060, -1.27, .560), (-.020, Y_RAD + .07, .520)], .020, "Hose", 6)
g.cyl((.395, -.930, .560), (.395, -.930, .690), .050, "Reservoir", 10)
g.cyl((.330, -.870, .640), (.330, -.760, .640), .100, "Dash", 14)
INF.geo(g)
for s in (1, -1):
    a, b = sorted((0.0, s * .330))
    picture(INF, "rad", [(a, Y_RAD - .020, .255), (b, Y_RAD - .020, .255), (b, Y_RAD - .020, .530), (a, Y_RAD - .020, .530)], s < 0)
    picture(INF, "fan", [(b, Y_RAD + .030, .262), (a, Y_RAD + .030, .262), (a, Y_RAD + .030, .545), (b, Y_RAD + .030, .545)], s < 0)

# the hatch's hollow: a flat carpeted deck seen through the glass, its sides, the tail's frame
Z_DECK, Y_K0, Y_K1 = .705, .800, 1.900                         # over the arches' liners (.701)
bg, it = Geo(), Geo()                                            # it: the cabin; what the glass shows belongs there, body_inner_* is not drawn while the panels are on
for sx in (1, -1):
    rows = []
    for c in thin(range(CI["B0"], CI["RC"] + 1), 9):
        e = T[c - NX][NX]
        y = min(e.y, Y_K1)
        rows.append([Vector((sx * a, y, z)) for a, z in ((e.x + .004, e.z - .020), (e.x - .030, e.z - .036), (min(.575, e.x - .034), .760 if e.z > .80 else e.z - .06), (min(.565, e.x - .036), Z_DECK))])
    sheet(it, rows, "Carpet", lambda c, sx=sx: Vector((-sx, 0, .5)))
it.poly([(-.60, Y_K0 - .05, Z_DECK), (.60, Y_K0 - .05, Z_DECK), (.575, Y_K1, Z_DECK), (-.575, Y_K1, Z_DECK)], "Carpet", (0, 0, 1))
le = [G[R_ST][c] for c in thin(range(CI["TI"], NC), 4)]
le = le + [flip_x(p, -1) for p in le[-2::-1]]
sheet(it, [[p + Vector((0, -.020, .002)) for p in le], [Vector((p.x, p.y - .060, p.z + .004)) for p in le], [Vector((p.x * 1.6, Y_K1, Z_DECK + .001)) for p in le]], "Carpet", (0, -1, .6), other="CarPaint")
sheet(bg, [[Vector((x, on_tail(x, .52)[0].y - .070, z)) for x in np.linspace(-.60, .60, 9)] for z in (.390, .550)] + [[Vector((x, Y_K1 - .004, Z_DECK - .003)) for x in np.linspace(-.575, .575, 9)]], "CarPaint", (0, 1, 0))
for s in (1, -1):
    lo, hi = sorted((s * .400, s * .490))
    bg.box((lo, tail(.45) - .150, .370), (hi, tail(.45) - .110, .460), "EngineMetal")
fs = bg.sweep([Vector((x, tail(x) - .100, .420)) for x in np.linspace(.560, -.560, 9)], [(.020, .045), (.004, .010), (.004, -.010), (.020, -.045), (-.018, -.045), (-.018, .045)], "BeamSteel", up=(0, 0, 1))
bg.shade(35, fs)
INR.geo(bg)

body = B.build("body", root)
for nm, (P, uv) in glass.items():
    P.build(nm, body, uv)
for s, m in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m(PANE_T).build("body_glass_tail_" + s, body, lambda p: (p.x + p.y, p.z))
INF.build("body_inner_front", body)
INR.build("body_inner_rear", body)

# ---- panels ---------------------------------------------------------------------------------------------------------------
with skin.holes(ZONES["popup_L"] + ZONES["popup_R"]):
    skin.skin_part(BON, ZONES["bonnet"], paint, wall_mat="LampDark", back="PanelCavity")
cp.PROTECT.append("body_panel_bonnet")

# the nose and front bumper in one: the slanted lamps, three mouths, the plate's stand
P, L_ = BUMP, Part()
with skin.holes([fi for z in ("mouth", "mouths_L", "mouths_R", "lamp_L", "lamp_R", "popup_L", "popup_R") for fi in ZONES[z]]):
    skin.skin_part(P, ZONES["bumper_front"], paint, back="PanelCavity", flange=.010, wall_mat="LampDark")
st, L = seat_of("mouth")
drawn(st, P, L, "CarPaint", .018)
st.wall(P, L, BACK, [(-.0012, .002), (.006, .130)], "LampDark")
st.ladder(P, st.inset(L, .004), 8, 1, "core", lambda q, e, x, f: .115, go=BACK, uv=lambda a, f: ATLAS.uv("core", a, f), exact=True)

Q = Part()
st, L = seat_of("mouths")
drawn(st, Q, L, "CarPaint", .016)
IN_ = Vector((-.10, 1, 0)).normalized()
st.wall(Q, L, IN_, [(-.0012, .002), (.008, .110)], "LampDark")
st.ladder(Q, st.inset(L, .005), 6, 1, "LampDark", lambda q, e, x, f: .105, go=IN_, exact=True)
g = Geo()                                                        # the round fog lamp at its inner end
c_ = Vector((.495, on_nose(.495, .324)[0].y + .034, .324))
g.lathe([(.000, .0465), (.006, .0460), (.009, .0430), (.004, .0410), (-.014, .029), (-.022, .010), (-.020, 0)], ["LampBlack", "LampSilver", "LampSilver", "LampSilver", "LampSilver", "LampBezel"], c_, (0, -1, 0), 20)
g.cyl(c_ + Vector((0, .024, 0)), c_ + Vector((0, .080, 0)), .043, "LampDark", 12)
Q.geo(g)
g = Geo()
g.dome(c_ + Vector((0, -.005, 0)), (0, -1, 0), .0420, .009, "GlassLamp", 20, 3)
L_.geo(g)

st, L = seat_of("lamp")                                          # the nose lamp: a dark bowl, an amber round outside, a clear one inside
drawn(st, Q, L, "CarPaint", .014)
st.bead(Q, L, .0050, .0010, "LampDark", sink=.006)
GO = Vector((-.22, .96, -.10)).normalized()
st.wall(Q, st.inset(L, .0040), GO, [(.0, .002), (.004, .022), (.010, .048)], "LampBlack")
st.ladder(Q, st.inset(L, .0060), 6, 1, "LampBlack", lambda q, e, x, f: .050, go=GO, exact=True)
N = st.inset(L, .0044)
st.ladder(L_, N, 9, [0, .15, .85, 1], "GlassLamp", lambda q, e, x, f: -.0012 + .0034 * sm(e / .014), exact=True)
g, g2 = Geo(), Geo()
for x, z, r, deep_, amber in ((.640, .4815, .0265, .024, True), (.545, .4605, .0235, .022, False)):
    p = on_nose(x, z)[0] + GO * deep_
    LOOK = Vector((.10, -.99, .06)).normalized()
    g.lathe([(-.018, r + .003), (.002, r + .003), (.0045, r + .0012), (.002, r - .002), (-.010, r * .80), (-.016, r * .40), (-.016, 0)], ["LampBlack"] + ["LampSilver"] * 4 + ["LampBezel"], p, LOOK, 20)
    g.dome(p + LOOK * .0005, LOOK, r - .002, .009, "LensAmber" if amber else "LampLens", 18, 3)
    if amber:
        g2.dome(p + LOOK * .0035, LOOK, r - .0015, .009, "LampShell", 18, 3)
Q.geo(g)
RIGP["TurnFront"] = Part().geo(g2)
BOTH(P, Q)
q = L_
L_ = Part()
BOTH(L_, q)
fit.absorb(P, L_)
k = Part()
for z, d in (("mouth", .135), ("mouths_L", .118), ("mouths_R", .118), ("lamp_L", .060), ("lamp_R", .060)):
    for fi in ZONES[z]:
        k.face([k.vert(V[v] + BACK * d) for v in reversed(F[fi][0])], "PanelCavity")
fit.absorb(P, k.coarse(.15))
fit.absorb(P, LIP_F)
g = Geo()
tray(g, -1.90, AXF - RA)
rr = lambda w0, w1, z0, z1, y, r: [Vector((a, y(a), b)) for a, b in soft([(-w0, z0), (w0, z0), (w1, z1), (-w1, z1)], r, .09, 3)]
Y_PL = -2.1400                                                   # the plate's stand: a flat face on the nose, a slot in its foot
f0 = rr(.180, .186, .3900, .5140, lambda x: Y_PL + .10 * x * x, .012)
f1 = [p + Vector((0, .003, 0)) + Vector((p.x, 0, p.z - .455)).normalized() * .003 for p in f0]
f2 = [Vector((p.x * 1.055, 0, .455 + (p.z - .455) * 1.12)) for p in f0]
f2 = [Vector((p.x, on_nose(p.x, max(.386, p.z))[0].y + .004, p.z)) for p in f2]
g.poly(f0, "CarPaint", (0, -1, 0))
cc_ = Vector((0, -1.9, .455))
g.grid([f0 + f0[:1], f1 + f1[:1], f2 + f2[:1]], "CarPaint", lambda c: c - cc_)
g.shade(50)
g.rbox((-.120, Y_PL - .0008, .4020), (.120, Y_PL + .02, .4150), "LampDark", .003, 1)
g.sweep([Vector((x, nose(x) + .112, .296)) for x in np.linspace(-.320, .320, 9)], [(.006, .006), (-.006, .006), (-.006, -.006), (.006, -.006)], "Trim", up=(0, 0, 1))
P.geo(g)
P.build("body_panel_bumper_front", body)

# the grey lip under it, a part of its own: it stands out along the ground and rises in two horns at the corners
g = Geo()
cols = list(range(0, CI["A0"] + 1))
arc = [0.0]
for a, b in zip(cols, cols[1:]):
    arc.append(arc[-1] + (G[0][b] - G[0][a]).length)
lip = []
for k, c in enumerate(cols):
    p, a, b = G[0][c], G[0][max(c - 1, 0)], G[0][min(c + 1, cols[-1])]
    n = Vector((b.y - a.y, -(b.x - a.x), 0)).normalized() if c else Vector((0, -1, 0))
    u = arc[k] / arc[-1]
    horn = math.exp(-((u - .70) / .105) ** 2)
    out_ = lerp(.084, .030, sm((u - .30) / .62)) + .012 * horn
    z_t = max(lerp(.2180, .2360, sm((u - .15) / .40)), p.z + .010) + .034 * horn
    zb = lerp(.156, .162, sm((u - .6) / .4))
    pr = [(.0015, z_t + .002), (.0085 + .010 * horn, z_t - .006), (.26 * out_ + .010 * horn, lerp(z_t, zb, .52)), (.62 * out_, lerp(z_t, zb, .72)), (.96 * out_, zb + .021), (out_, zb + .012), (.94 * out_, zb), (-.060, zb + .004)]
    off = lambda z: float(np.interp(z, [G[r][c].z for r in range(R_M1 + 1)], [(G[r][c] - p).dot(n) for r in range(R_M1 + 1)])) if z > p.z else 0.0
    lip.append([p + n * (o + off(z)) + Vector((0, 0, z - p.z)) for o, z in pr])
for s in (1, -1):
    g.grid([[flip_x(p, s) for p in r] for r in lip], "LipGrey", lambda c, s=s: Vector((c.x, (c.y + 1.75) if c.y < -1.80 else -.2, -.35 if c.z < .150 else .25)))
    g.poly([flip_x(p, s) for p in lip[-1]] + [flip_x(lip[-1][-1] + Vector((0, 0, .08)), s)], "LipGrey", (0, 1, 0))
bmesh.ops.remove_doubles(g.bm, verts=g.bm.verts[:], dist=1e-5)
g.shade(42)
Part().geo(g).build("body_panel_bumper_front_lip", body)

# rear bumper: the long lenses, the plate's hollow, a red lens on each side
P = Part()
with skin.holes([fi for z in ("plate", "fog_L", "fog_R") for fi in ZONES[z]]):
    skin.skin_part(P, ZONES["bumper_rear"], paint, back="PanelCavity", wall_mat="LampDark", flange=.010)
st, L = seat_of("plate")
drawn(st, P, L, "CarPaint", .010)
st.wall(P, L, -BACK, [(.0, .009), (.004, .024)], "CarPaint")
st.ladder(P, st.inset(L, .0035), 4, 1, "CarPaint", lambda q, e, x, f: .0235, go=-BACK, exact=True)
Q = Part()
st, L = seat_of("fog")
drawn(st, Q, L, "CarPaint", .012)
st.bead(Q, L, .0034, .0010, "LampDark", sink=.006)
N = st.inset(L, .0028)
cut_ = N[:, 0].min() + .082
lev = lambda q, e, x, f, up=0.0: -.0020 + .0060 * sm(e / .014) + up
st.ladder(Q, N, 8, [0, .15, .5, .85, 1], lambda x, f: "LensWhite" if x < cut_ else "LensRed", lev, stops=(cut_,), exact=True)
RIGP["Reverse"] = Part()
st.ladder(RIGP["Reverse"], N, 8, [0, .15, .5, .85, 1], "LampShell", glow(lev), stops=(cut_,), exact=True, keep=lambda x, f: x < cut_)
side_lens(Q, 1.595, 1.735, .492, "LensRed")
BOTH(P, Q)
fit.absorb(P, LIP_R)
g = Geo()
tray(g, AXR + RA, 1.99)
for s in (1, -1):                                                # the plate's two small lamps
    y_ = on_tail(.10, .497)[0].y - .012
    g.rbox((s * .10 - .020, y_ - .010, .4925), (s * .10 + .020, y_ + .006, .5010), "Trim", .003, 1)
P.geo(g)
P.build("body_panel_bumper_rear", body)

# ---- the hatch: nearly all glass --------------------------------------------------------------------------------------------------------
P, RG = BOOT, Part()
with skin.holes(ZONES["hatch"] + ZONES["tail_L"] + ZONES["tail_R"]):
    skin.skin_part(P, ZONES["boot"], paint, back=lambda fi: "Interior" if F[fi][1] == "top" else "PanelCavity", wall_mat="LampDark")
st, L = seat_of("hatch")
drawn(st, P, L, "CarPaint", .010, inside="Interior")
st.bead(P, L, .0080, .0026, "Trim")
st.ring(P, [(st.inset(L, .006), -.0012), (st.inset(L, .034), -.0010)], "Trim")
st.ladder(RG, st.inset(L, .029), 12, 6, "Glass", lambda q, e, x, f: -.0016, exact=True)
q0 = [on_tail(x, z) for z in (.8200, .8420) for x in np.linspace(-.105, .105, 7)]          # the high lamp in the black pane
HB = Part()
for i in range(6):
    q = [q0[i], q0[i + 1], q0[i + 8], q0[i + 7]]
    look_face(P, [p + n * .0022 for p, n in q], "LensRedDeep", (0, 1, 0), True)
    if i >= 3:
        look_face(HB, [p + n * .0050 for p, n in q], "LampShell", (0, 1, 0), True)
fit.absorb(RIGP["Brake"], HB)
P.build("body_panel_boot", body)
RG.build("body_panel_boot_glass", body, lambda p: (p.x, p.z * 1.4))
BON.build("body_panel_bonnet", body)

# the wing: a blade between two fins whose feet run inward along the hatch's edge
g = Geo()
edge_y = lambda x: float(np.interp(x, [G[LAST][c].x for c in range(NC - 1, CI["RC"] - 1, -1)], [G[LAST][c].y for c in range(NC - 1, CI["RC"] - 1, -1)]))
FIN = soft([(1.548, .890), (1.640, .882), (1.870, .866), (1.925, .915), (2.000, 1.0480), (1.985, 1.0700), (1.900, 1.0680), (1.760, 1.0300), (1.640, .9620)], [.016, .2, .10, .10, .020, .020, .15, .25, .2], .06, 4)
cen = np.array((1.80, .965))
for s in (1, -1):
    loops = []
    for d, x_ in ((.0, .0), (.030, .0110), (.11, .0185), (.26, .0215)):
        L_f = cen + (FIN - cen) * (1 - d)
        loops.append([(q, x_) for q in L_f])
    xm = lambda q: .612 - .010 * sm((q[1] - .90) / .16) - .030 * sm((q[0] - 1.80) / .30)
    at3 = lambda q, x_: Vector((s * (xm(q) + x_), q[0], q[1]))
    for sg in (1, -1):
        rows = [[at3(q, sg * x_) for q, x_ in l] for l in loops]
        g.grid([r + r[:1] for r in rows], "CarPaint", lambda c, sg=sg: Vector((s * sg * 1.0, (c.y - cen[0]) * 2, (c.z - cen[1]) * 2)))
        g.poly(rows[-1], "CarPaint", (s * sg, 0, 0))
    rows = []                                                    # the foot
    for t in (0, .05, .11, .20, .36, .56, .78, 1):              # it rises out of the hatch under the fin, highest beside it
        x = lerp(.618, .320, t)
        h_ = .052 * (1 - t) ** 1.7 * sm(t / .13) - .003 * t
        ye = min(1.985, edge_y(x) - .014)
        ps = [(ye - lerp(.150, .070, t), .0), (ye - lerp(.110, .046, t), .55), (ye - lerp(.060, .024, t), 1.0), (ye - .012, .9), (ye, .0)]
        rows.append([Vector((s * x, y, on_hood(x, y)[0].z - .005 + (h_ + .005) * k)) for y, k in ps])
    g.grid(rows, "CarPaint", lambda c: Vector((0, (c.y - 1.92) * 4, 1)))
blade = [(1.768, 1.0190), (1.790, 1.0300), (1.850, 1.0400), (1.930, 1.0440), (1.988, 1.0430), (1.988, 1.0350), (1.920, 1.0220), (1.840, 1.0090), (1.785, 1.0070)]
secs = [[Vector((x, a - .030 * (abs(x) / .6) ** 2 * 0 , b + .006 * (1 - (x / .6) ** 2))) for a, b in blade] for x in np.linspace(-.590, .590, 7)]
for a, b in zip(secs, secs[1:]):
    g.grid([a + a[:1], b + b[:1]], "CarPaint", lambda c: c - Vector((c.x, 1.875, 1.030)))
bmesh.ops.remove_doubles(g.bm, verts=g.bm.verts[:], dist=1e-5)
g.shade(42)
Part().geo(g).build("body_panel_boot_spoiler", body)

# ---- the pop-up lamps, up: the lid turned about its rear edge, a black hood under it with a broad fluted lamp ------------------------------------
TURN = math.radians(30)
H, L_, LIT = Part(), Part(), Part()
N = stP.inset(LP, .0042)
stP.ladder(H, N, 8, 5, "CarPaint", lambda q, e, x, f: -.0002, exact=True)
k = len(H.f)
stP.ring(H, [(N, -.0002), (stP.inset(N, .0004), -.012), (stP.inset(N, .012), -.012)], ["CarPaint", "LampDark"], smooth=False)     # the edge and the underside look out and down: turned below
stP.ladder(H, stP.inset(N, .002), 4, 2, "PanelCavity", lambda q, e, x, f: -.013)
for i in range(k, len(H.f)):
    H.f[i].reverse()
back_ = [T[CI["A0"] - NX][i] for i in range(S.LID, NX + 1)]
HY, HZ = sum(p.y for p in back_) / len(back_), sum(p.z for p in back_) / len(back_) - .006
turn = lambda p, a=TURN: Vector((p.x, HY + (p.y - HY) * math.cos(a) + (p.z - HZ) * math.sin(a), HZ - (p.y - HY) * math.sin(a) + (p.z - HZ) * math.cos(a)))
H.v = [turn(p) for p in H.v]
run = [q for q in stP.inset(N, .008)]                            # the hood's wall: the lid's own outline from its rear inner corner round the front to its rear outer one
i0 = min(range(len(run)), key=lambda i: run[i][0] - run[i][1])     # rear inner corner: small x, large y
i1 = max(range(len(run)), key=lambda i: run[i][0] + run[i][1])
idx = []
i = i0
while True:
    idx.append(i)
    if i == i1:
        break
    i = (i + 1) % len(run)
pts = [stP.lift(run[i], -.012)[0] for i in idx]
up_ = [turn(p) for p in pts]
ZB = .545
front_y = lambda x: float(np.interp(x, [T[0][i].x for i in range(NX + 1)], [T[0][i].y for i in range(NX + 1)])) + .010
up_ = [Vector((p.x, max(p.y, front_y(p.x) + .026), p.z)) for p in up_]
low = [Vector((p.x, p.y + .004, min(ZB, p.z - .004))) for p in up_]
mid_ = Vector((.575, -1.78, .62))
for a, b, c, d in zip(low, low[1:], up_[1:], up_):
    look_face(H, [a, b, c, d], "Trim", (a + b) / 2 - mid_, True)
XL, ZL, YL_ = .5580, .6500, front_y(.480) - .001                       # the lamp; its outer end lies a little back, with the nose
YAW = .15
rect = lambda w, h, r, y: [Vector((XL + a, y + YAW * (a + .08), ZL + b)) for a, b in soft([(-w, -h), (w, -h), (w, h), (-w, h)], r, 9, 5)]
RW, RH = .0920, .0520
r0 = rect(RW + .012, RH + .010, .034, YL_ + .060)
r1 = rect(RW + .012, RH + .010, .034, YL_ + .004)
r2 = rect(RW + .009, RH + .007, .032, YL_)
r3 = rect(RW, RH, .028, YL_ + .001)
r4 = rect(RW - .001, RH - .001, .027, YL_ + .010)
g = Geo()
cl = Vector((XL, YL_ + YAW * .08, ZL))
for a, b, m_, o_ in ((r0, r1, "Trim", 1), (r1, r2, "Trim", 1), (r2, r3, "Trim", 0), (r3, r4, "ChromeDark", -1)):
    g.grid([a + a[:1], b + b[:1]], m_, lambda c, o_=o_: (Vector((c.x - cl.x, 0, c.z - cl.z)).normalized() * o_ + Vector((0, -1.0 if o_ <= 0 else -.3, 0))))
g.shade(35)
H.geo(g)


def pane(part, mat, loop, bulge, tile=None):
    """The lamp's face: rings from its border to its middle, crowned."""
    fr_ = (1, .86, .5)
    y0 = sum(p.y for p in loop) / len(loop)
    rows = [[Vector((XL + (p.x - XL) * f, y0 + (p.y - y0) * f - bulge * (1 - f * f), ZL + (p.z - ZL) * f)) for p in loop] for f in fr_]
    mid = Vector((XL, y0 - bulge, ZL))
    uv = lambda p: ATLAS.uv(tile, .5 + (p.x - XL) / (2 * RW), .5 + (p.z - ZL) / (2 * RH)) if tile else None
    for a, b in zip(rows, rows[1:]):
        for i in range(len(loop)):
            j = (i + 1) % len(loop)
            q = [a[i], a[j], b[j], b[i]]
            look_face(part, q, mat, (0, -1, 0), True, [uv(p) for p in q] if tile else None)
    for i in range(len(loop)):
        q = [rows[-1][i], rows[-1][(i + 1) % len(loop)], mid]
        q = q if (q[1] - q[0]).cross(q[2] - q[0]).y < 0 else q[::-1]
        part.face([part.vert(p) for p in q], mat, None, True, [uv(p) for p in q] if tile else None)


pane(H, "Trim", r4, .001, "lamp")
pane(L_, "GlassLamp", rect(RW - .0005, RH - .0005, .0275, YL_ + .0015), .0080)
pane(LIT, "LampShell", rect(RW - .003, RH - .003, .0255, YL_ - .0018), .0085)
RIGP["Headlight"] = LIT
print("POPUP hinge y %.5f z %.5f, lid front z %.3f, lamp y %.3f; shut, the lamp's top comes to" % (HY, HZ, max(p.z for p in up_), YL_), [round(v, 3) for v in turn(Vector((XL, YL_, ZL + RH + .010)), -TURN)])
for x in (.48, .56, .64):                                        # shut: every point of the hood under the bonnet's skin
    for z in (.60, .65, .708):
        q = turn(Vector((x, YL_ - .008 + YAW * (x - XL + .08), z)), -TURN)
        f_ = on_nose(q.x, q.z)[0]
        assert f_.y < q.y - .008 and on_hood(q.x, q.y)[0].z > q.z + .006, ("the shut lamp comes through", q, f_)
for s, m in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m(H).build("body_panel_headlamp_" + s, body)
    m(L_).build("body_panel_headlamp_%s_glass" % s, body, lambda p: (p.x, p.z))

# ---- doors: no frame, the handle in a black triangle behind the glass -------------------------------------------------------------------
XC = .690                                                        # the card's face
DG, DH = Part(), Part()
N = stW.inset(LW, .0150)
CUT, LN_ = .582, .20
strip = dict(lean=LN_, stops=(CUT,), exact=True)
stW.ladder(DG, N, 11, 4, "Glass", lambda q, e, x, f: -.0030, keep=lambda x, f: x < CUT, **strip)
stW.ladder(DH, N, 11, 4, "Trim", lambda q, e, x, f: -.0012, keep=lambda x, f: x > CUT, **strip)
stW.ladder(DH, N, 11, 4, "Interior", lambda q, e, x, f: -.0120, keep=lambda x, f: x > CUT - .012, lean=LN_, stops=(CUT - .012,), exact=True)
k0 = len(DH.f) // 2
for i in range(k0, len(DH.f)):
    DH.f[i].reverse()
g = Geo()
hy, hz = .634, .942                                              # the cup with its flap, the lock above
cup = soft([(hy - .024, hz - .030), (hy + .024, hz - .026), (hy + .021, hz + .014), (hy - .004, hz + .030), (hy - .018, hz + .020)], [.010, .016, .018, .014, .012], .03, 4)
cp_ = [on_side(a, b) for a, b in cup]
mid = on_side(hy, hz)
for i in range(len(cp_)):
    a, b = cp_[i], cp_[(i + 1) % len(cp_)]
    g.poly([mid[0] + mid[1] * .0008, a[0] + a[1] * .0008, b[0] + b[1] * .0008], "LampDark", mid[1])
    up1, up2 = (p[0].lerp(mid[0] + Vector((0, 0, .012)), .16) for p in (a, b))
    if (a[0].z + b[0].z) / 2 > hz - .008:
        g.poly([mid[0] + mid[1] * .0045 + Vector((0, 0, -.004)), up1 + a[1] * .003, up2 + b[1] * .003], "Gloss", mid[1])
p, n = on_side(.622, .992)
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
            ("Dash", lambda p: (XC + .002, .420)), ("Dash", lambda p: (XC + .030, .290))]
    rows = [[Vector((sx * f(p)[0], min(p.y, lerp(.34, .70, sm((f(p)[1] - .30) / .40))), f(p)[1])) for p in be] for _m, f in prof]
    for k in range(len(rows) - 1):
        for i in range(len(be) - 1):
            look_face(P, [rows[k][i], rows[k][i + 1], rows[k + 1][i + 1], rows[k + 1][i]], prof[k + 1][0], (sx, 0, .5) if k == 0 else (-sx, 0, .9), True)
    g = Geo()
    lo, hi = sorted((sx * XC, sx * (XC - .052)))
    g.rbox((lo, -.220, .545), (hi, .200, .590), "Dash", .014, 2)                                               # armrest, inner handle, a speaker
    g.rbox((lo + (0 if sx < 0 else .040), -.330, .690), (hi - (0 if sx > 0 else .040), -.230, .725), "Chrome", .005, 1)
    g.cyl((sx * (XC + .012), -.400, .440), (sx * (XC - .006), -.400, .440), .080, "Trim", 16)
    P.geo(g)
    P.build("body_panel_door_" + s, body)
    (DG if s == "L" else fit.mirror(Part, DG)).build("body_panel_door_%s_glass" % s, body, lambda p: (p.y, p.z))

# mirrors: a round pod on a neck that flows out of the door
g = Geo()
C_ = Vector((.872, -.235, .890))
rows = []
for f, k in ((-1.0, 0.02), (-.94, .36), (-.74, .68), (-.38, .92), (0, 1.0), (.16, .985)):
    rows.append([C_ + Vector((.098 * k * math.cos(t), f * .094 + .12 * .098 * k * math.cos(t), .059 * k * math.sin(t))) for t in (2 * math.pi * i / 22 for i in range(23))])
g.grid(rows, "CarPaint", lambda c: c - C_ - Vector((0, .02, 0)))
in_ = [C_ + (p - C_) * .93 + Vector((0, -.004, 0)) for p in rows[-1]]
g.grid([rows[-1], in_], "Trim", (0, 1, 0), smooth=False)
g.poly([p + Vector((0, -.003, 0)) for p in in_[:-1]], "Mirror", (0, 1, 0))
neck = []
for p_, a_, b_ in (((.752, -.345, .796), .044, .064), ((.772, -.330, .826), .031, .050), ((.798, -.305, .852), .027, .042), ((.830, -.275, .872), .032, .042)):
    w1, w2 = Vector((.75, .10, -.60)).normalized(), Vector((.05, 1, .10)).normalized()
    neck.append([Vector(p_) + w1 * a_ * math.cos(t) + w2 * b_ * math.sin(t) for t in (2 * math.pi * i / 14 for i in range(15))])
g.grid(neck, "CarPaint", lambda c: c - Vector((.790, -.310, .840)) - Vector((.80, .20, .60)).normalized() * (c - Vector((.790, -.310, .840))).dot(Vector((.80, .20, .60)).normalized()))
bmesh.ops.remove_doubles(g.bm, verts=g.bm.verts[:], dist=1e-5)
cp.side_pair(g, "body_panel_mirror", body)

# ---- small parts on the body ------------------------------------------------------------------------------------------------
P, Q = Part(), Part()
RIGP["TurnSide"] = Part()
side_lens(Q, -.830, -.728, .592, "LensAmber", RIGP["TurnSide"])
BOTH(P, Q)
d = Geo()
SG = cp.Surf(bpy.data.objects["body_glass_front"], body)
cp.wiper(d, SG, (.50, -.655), (.16, -.690), blade=.52)
cp.wiper(d, SG, (-.08, -.735), (-.40, -.655), blade=.46)
p, n = on_side(1.700, .800)
p, n = on_hood(.700, 1.640)
d.lathe([(-.002, .022), (.006, .020), (.014, .012), (.024, .009), (.028, 0)], "Trim", p, n, 12)       # the aerial's foot on the left wing
P.geo(d)
c_ = (1.530, .672)                                                # the filler's round lid
q = [[(lambda h_: h_[0] + h_[1] * .0018)(on_side(c_[0] + (.0740 + d) * math.cos(t), c_[1] + (.0740 + d) * math.sin(t))) for d in (-.0022, .0022)] for t in (2 * math.pi * i / 44 for i in range(44))]
for a, b in zip(q, q[1:] + q[:1]):
    look_face(P, [a[0], b[0], b[1], a[1]], "LampDark", (1, 0, 0), True)
P.build("body_details", body)
rig = cp.empty("LampRig", root)
for nm in ("Headlight", "TurnFront", "TurnSide", "Brake", "TurnRear", "Reverse"):
    RIGP[nm].build(nm + "_L", rig)
    fit.mirror(Part, RIGP[nm]).build(nm + "_R", rig)

g = Geo()                                                        # the twin tail pipe by itself: the garage changes it. On the car's right
EX = [(-.478, 2.026, .259), (-.564, 2.014, .259)]
for e in EX:
    cp.exhaust_tip(g, e, r=.038, length=.20, N=18)
Part().geo(g).build("body_exhaust", body)
for i, e in enumerate(EX):
    cp.exhaust_mouth(i + 1, e, .038, body)

# ---- cabin -------------------------------------------------------------------------------------------------------------------------
PIC = Part()
ZFL, YF, YB, X0 = .175, -.700, .660, .690
it.poly([(-X0, YF + .06, ZFL), (X0, YF + .06, ZFL), (X0, YB, ZFL), (-X0, YB, ZFL)], "Carpet", (0, 0, 1))
it.grid([[(x, y, z) for x in (-X0, -.3, 0, .3, X0)] for y, z in ((YF + .06, ZFL), (YF - .01, .36), (YF, .790))], "Carpet", (0, 1, .2))
for s in (1, -1):
    ys_ = (YF, -.3, .1, YB)
    it.grid([[(s * X0, y, ZFL) for y in ys_], [(s * (X0 + .004), y, .285) for y in ys_]], "Carpet", (-s, 0, 0))
    it.grid([[(s * (X0 + .004), y, .285) for y in ys_], [(s * .795, y, .285) for y in ys_]], "Trim", (0, 0, 1), smooth=False)                             # the sill
    it.grid([[(s * (X0 + .006), y, z) for y in (YF, -.560)] for z in (.20, .815)], "Dash", (-s, 0, 0))                                                   # by the feet
    side_ = [(.30, .285), (.42, .34), (.56, .47), (.66, .62), (.70, .80), (.70, .880)]                                                                     # behind the door's sweeping rear edge
    it.grid([[(s * a, y + .012, z) for a in (X0 + .010, .770 if z < .75 else .702)] for y, z in side_], "Interior", (0, -1, 0), smooth=False)
    it.grid([[(s * (X0 + .008), y, z) for y in (y0_ + .010, .86)] for y0_, z in side_], "Interior", (-s, 0, 0), smooth=False)
    it.grid([[(s * a, y, z) for a, y in zip(xs_, (.715, .95, 1.12))] for xs_, z in (((.690, .650, .622), .852), ((.60,) * 3, .800), ((.565,) * 3, Z_DECK))], "Interior", (-s, 0, .6))              # the shelf beside the deck
it.grid([[(x, y, z) for x in (-X0, -.3, 0, .3, X0)] for y, z in ((YB, ZFL), (YB, .55), (YB + .05, .655), (Y_K0, Z_DECK + .001))], "Carpet", (0, -1, .3))    # two bins behind the seats, the deck's front edge
for s in (1, -1):
    lo, hi = sorted((s * .080, s * .560))
    it.rbox((lo, YB - .010, .420), (hi, YB + .080, .650), "Dash", .014, 1)
it.tube([(-.640, 1.060, .800), (.640, 1.060, .800)], .017, "BeamSteel", 8)                                                                                  # the bar between the rear towers
ZD = .826
cp.dashboard(it, -.560, -.290, ZD, .672, .430, cluster_x=.350, vents=False)
shelf = [(-1, i) for i in range(NX, 0, -2)] + [(1, i) for i in range(0, NX + 1, 2)]                                     # from the dashboard's top on to the screen's foot
WB_ = T[CI["WB"] - NX]
it.grid([[Vector((s * min(WB_[i].x * .97, .672), WB_[i].y + .012, WB_[i].z - .016)) for s, i in shelf], [Vector((s * min(WB_[i].x * .97, .672), max(-.520, WB_[i].y + .03), ZD - .003)) for s, i in shelf]], "Dash", (0, 0, 1))
for x in (-.585, .065, -.065, .585):                              # round vents
    y = -.286
    it.lathe([(-.004, .044), (.008, .042), (.010, .037), (.000, .034)], ["Dash", "TrimGrey", "Dash"], (x, y - .004, .738), (0, 1, .15), 16)
    it.disc((x, y - .003, .738), (0, 1, .15), .034, "LampDark", 14)
for x, r_ in ((.488, .033), (.225, .033)):                       # three more round dials beside the two big ones
    it.lathe([(-.012, r_ + .008), (.004, r_ + .007), (.004, r_)], "Dash", (x, -.292, ZD + .012), (0, 1, .25), 14)
    it.disc((x, -.291, ZD + .012), (0, 1, .25), r_, "LampDark", 14)
it.rbox((-.105, -.345, .455), (.105, -.262, .690), "TrimGrey", .012, 1)                                                  # radio and heater
it.rbox((-.088, -.268, .600), (.088, -.256, .655), "LampDark", .003, 1)
for x in (-.058, 0, .058):
    it.cyl((x, -.264, .530), (x, -.246, .530), .018, "Chrome", 10)
cp.steering_wheel(it, (.350, -.120, .760), tilt=20.0, r=.180, spokes=3, mat_name="Dash", column=.22)
it.slab((.350, -.142, .748), (1, 0, 0), (0, -math.sin(math.radians(20)), math.cos(math.radians(20))), (.058, .044, .018), "Dash", .012, 2)
A5, A_ = math.radians(5), math.radians(23)
for s in (1, -1):
    x, ys, zs, cu, bh = s * .365, -.020, .370, .48, .52
    cp.seat(it, x, ys, zs, w=.500, cushion=cu, back_h=bh, recline=23.0, bolster=.050, headrest=False)
    up = Vector((0, math.sin(A_), math.cos(A_)))
    base = Vector((x, ys + cu - .03, zs - .03))
    it.slab(base + up * (bh + .085) + Vector((0, .040, 0)), (1, 0, 0), up, (.125, .115, .040), "Seat", .034, 3)                    # the head's part, one with the back
    v_ = Vector((0, math.cos(A5), -math.sin(A5)))
    n = Vector((0, -math.cos(A_), math.sin(A_)))
    uv = [ATLAS.uv("corner", a, b) for a, b in ((0, 0), (1, 0), (1, 1), (0, 1))]
    c_ = Vector((x, ys + cu / 2 + .010, zs + .0030))
    look_face(PIC, [c_ + Vector((a * .150, 0, 0)) + v_ * (b * .195) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))], "Trim", (0, 0, 1), False, uv)
    c_ = base + up * (bh * .53) + Vector((0, .0385, 0)) + n * (.11 * .42 + .0030)
    look_face(PIC, [c_ + Vector((a * .145, 0, 0)) + up * (b * .205) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))], "Trim", n, False, uv)
    c_ = base + up * (bh + .085) + Vector((0, .040, 0)) + n * .0432
    look_face(PIC, [c_ + Vector((a * .085, 0, 0)) + up * (b * .075) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))], "Trim", n, False, uv)
    it.bar((s * .640, .690, .900), (s * .655, .560, .300), .045, .004, "Interior", (-s, -.6, .2))                              # the belt
it.rbox((-.100, -.330, ZFL), (.100, .660, .430), "Dash", .030, 2)                                                          # the tall tunnel, its lid, lever, handbrake
it.rbox((-.088, .270, .425), (.088, .640, .490), "Seat", .018, 2)
it.lathe([(0, .060), (.030, .038), (.075, .012)], "Seat", (0, -.090, .425), (0, .05, 1), 12)
it.cyl((0, -.090, .485), (0, -.075, .575), .007, "Chrome", 8)
it.ball((0, -.073, .590), .024, "Dash", 12, 7)
it.bar((.066, .190, .445), (.066, -.010, .500), .026, .024, "Dash", (0, 0, 1), .008)
cp.rearview_mirror(it, (0.0, -.085, 1.140), w=.215, h=.056)
for s in (1, -1):                                                # sun visors
    it.slab((s * .270, -.020, 1.168), (1, 0, 0), (0, .97, .22), (.150, .062, .006), "Interior", .004, 1)
for x, w_ in ((.250, .05), (.335, .05), (.440, .035)):              # pedals
    it.slab((x, -.600, .330), (1, 0, 0), (0, .35, .94), (w_ / 2, .035, .006), "BeamSteel")
it.to_object("body_interior", body)
PIC.build("body_interior_cloth", body)

# ---- underside ------------------------------------------------------------------------------------------------------------
u_ = Geo()
tray(u_, AXF + RA, AXR - RA)
for ax in (AXF, AXR):
    u_.poly([(-.505, ax - RA - .01, .200), (.505, ax - RA - .01, .200), (.505, ax + RA + .01, .200), (-.505, ax + RA + .01, .200)], "Underbody", (0, 0, -1))
u_.rbox((-.13, -1.38, .142), (.13, -.62, .190), "Chassis", .03)
u_.cyl((0, -.62, .175), (0, AXR - .12, .180), .030, "Chassis", 6)
u_.ball((0, AXR, .190), .080, "Chassis", 8, 4)
for s in (1, -1):
    u_.cyl((s * .08, AXR, .190), (s * .64, AXR, WR), .020, "Chassis", 8)
    for ax in (AXF, AXR):
        u_.cyl((s * .40, ax + .16, .185), (s * .62, ax, WR - .10), .020, "Chassis", 8)
        u_.cyl((s * .40, ax - .16, .185), (s * .62, ax, WR - .10), .020, "Chassis", 8)
u_.tube([(-.18, -.95, .170), (-.12, -.55, .172), (-.12, .75, .176), (-.24, 1.05, .175), (-.30, 1.52, .200)], .026, "Exhaust", 6)
u_.rbox((-.640, 1.560, .165), (-.120, 1.790, .275), "Exhaust", .045, 2)                                                      # the silencer lies across
for e in EX:
    u_.tube([(e[0], 1.770, .236), (e[0], 1.842, .259)], .030, "Exhaust", 8)
Part().geo(u_).build("body_under", body)

# ---- wheels: eight forked spokes, five nuts, red calipers ---------------------------------------------------------------------------------
WW, RIM = .225, .222
af = cw.flange_a(WW)
RF = .104                                                        # where a spoke forks
arm = dict(kind="spokes", n=8, r0=RF - .006, r1=RIM - .008, a0=af - .024, a1=af - .012, w0=.019, w1=.014, th=.020, K=2, mat="Rim", side_mat="RimShade", curve=1.0)
wheel = dict(R=WR, W=WW, rim_R=RIM, N=36, rim_mat="Rim", barrel_mat="RimShade", tyre=dict(grooves=0, bulge=.006), valve=False,
             disc=dict(r=.152, a=af - .082, th=.022), caliper=dict(mat="Caliper"),
             face=[dict(kind="spokes", n=8, r0=.040, r1=RF + .004, a0=af - .028, a1=af - .023, w0=.044, w1=.027, th=.022, K=2, mat="Rim", side_mat="RimShade", curve=1.0),
                   dict(arm, sweep=.046), dict(arm, sweep=-.046),
                   dict(kind="ring", prof=[(af - .064, 0.0), (af - .064, .076), (af - .034, .078), (af - .027, .071), (af - .027, .030), (af - .030, 0)], mat="Rim", N=20),
                   dict(kind="cap", r=.030, a=af - .029, h=.006, mat="Gloss", shape="flat"),
                   dict(kind="lugs", n=5, r=.054, a=af - .028, mat="RimDark", size=.009, h=.009, phase=90.0)])
cw.add_wheels(root, wheel, wheel, .728, .730, AXF, AXR)

DIAL = (.350, ZD + .022)                                         # between the dials, and their height (cp.dashboard)
cg.finish(root, rig, NAME, OUT, (WR, WW, RIM), DIAL, interior=.80, panels=[p for p in cp.PANELS if p != "grille"])
cg.save(OUT)
