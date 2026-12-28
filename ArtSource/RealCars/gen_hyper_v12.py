"""
The mid-engined V12 hybrid of 2013 (hyper-v12), built from nothing:

  blender -b --python gen_hyper_v12.py -- <out .blend>

hyper_v12_shell.py holds the outer skin; how it is cut, seated, checked and saved is cargrid.py's. This car's own: a nose that hangs over
an open mouth on a painted blade, a second blade and a black tray under it, an air shaft through the bonnet, doors pressed in down to the
sill with the intake behind them, a black cabin, a glass lid that shows the engine between two strips of mesh, an open tail. No badges.
"""
import bpy, bmesh, math, os, sys
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import carparts as cp
import carwheels as cw
import cargrid as cg
import carfit as fit
import hyper_v12_shell as S
from caratlas import Atlas, KIND, RUBBER, TILES
from cargrid import Part, glow, sheet, thin, lerp, sm
from carfit import soft, drawn
from hyper_v12_shell import CI, RI, NX, NR, NC, AXF, AXR, WR, SK

Geo = cp.Geo
NAME = "hyper-v12"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None


class Mine(Atlas):
    """This car's own pictures."""

    def _tail(self, s, t):
        """The round tail lamp seen from behind: a clear middle pressed in rings, a red ring of small prisms, a smooth deep red edge."""
        x, y = s * 2 - 1, t * 2 - 1
        r, a = np.hypot(x, y), np.arctan2(y, x)
        ring = .80 + .24 * np.cos(r * 2 * math.pi * 9)
        c = np.array((.80, .80, .82)) * ring[..., None]
        c = self._mix(c, (.30, .30, .31), 1 - self._step(r, .10, .02))
        cell = self._band((a / (2 * math.pi) * 44) % 1, .10, .90, .08) * self._band((r - .45) / .115 % 1, .10, .92, .08)
        red = np.array((.20, .006, .007)) + np.array((.42, .012, .014)) * cell[..., None]
        c = self._mix(c, red, self._step(r, .45, .01))
        c = self._mix(c, (.020, .004, .004), self._band(r, .425, .455, .008))
        c = self._mix(c, (.17, .006, .007), self._step(r, .80, .01))
        return self._mix(c, (.34, .012, .013), self._band(r, .885, .94, .02))

    def _turn(self, s, t):
        """The strip of light along the head lamp's outer edge."""
        v = .62 + .16 * np.cos(s * 2 * math.pi * 26) + .10 * np.cos(t * 2 * math.pi * 5)
        edge = self._band(t, .06, .94, .06)
        return np.array((.98, 1.0, 1.04)) * (v * (.45 + .55 * edge))[..., None]

    def _lamp(self, s, t):
        """The other strip: bright ribbed blocks between dark gaps."""
        a = (s * 7) % 1
        rib = .40 + .22 * np.cos(t * 2 * math.pi * 14)
        c = np.array((.97, 1.0, 1.03)) * rib[..., None]
        c = self._mix(c, (.012, .012, .014), 1 - self._band(a, .10, .66, .03))
        return self._mix(c, (.20, .21, .22), self._band(a, .78, .84, .02))

    def _mesh(self, s, t):
        return super()._mesh(s, t) * .45

    def _corner(self, s, t):
        """The seats' cloth: upright quilting, dark."""
        v = .60 + .40 * np.abs(np.sin(s * math.pi * 7)) ** .5
        return np.array((.050, .050, .054)) * v[..., None]


cp.reset()
ATLAS = Mine(NAME)
KIND.update({k: RUBBER for k in ("Seat", "Interior", "Carpet")})
x_, y_, w_, h_ = TILES["corner"]
ATLAS.alpha[y_:y_ + h_, x_:x_ + w_] = RUBBER
cg.materials(ATLAS, TrimGrey=((.045, .046, .050), 0.0, .60), Gloss=((.0075, .0075, .0085), 0.0, .2), BeamSteel=((.50, .52, .55), 0.0, .50), Silver=((.60, .61, .63), .8, .35), LensDim=((.075, .078, .085), .3, .25), Lens=((.075, .085, .10), 0.0, .1),
             Seat=((.050, .050, .054), 0.0, .70), SeatRed=((.36, .014, .014), 0.0, .70), Carpet=((.030, .030, .032), 0.0, .95), Interior=((.022, .022, .024), 0.0, .75),
             Rim=((.60, .61, .63), .6, .34))
cp.mat("GlassLamp", (.78, .82, .86), 0.0, .05, .16)
cp.mat("GlassTail", (.42, .020, .020), 0.0, .05, .16)
root = cp.empty(NAME)
R_SL, R_SB, R_SU, LAST = RI["sl"], RI["sb"], RI["su"], NR - 1
A0, A1, FE, VE, DR, IN, IE, P1, B0, B1, LO, H_ = (CI[k] for k in ("A0", "A1", "FE", "VE", "DR", "IN", "IE", "P1", "B0", "B1", "LO", "H"))
C_GF, C_RF, C_BT = CI["AX"], CI["V3"], IE                           # the windscreen's foot, its head, the engine lid's front edge

# ---- the whole skin, both sides ------------------------------------------------------------------------------------------
G = S.ring()
T = S.top(G)
W = S.side(G, T)
skin = cg.Skin(S)
skin.add(G, "ring")
skin.add(T, "top")                                                 # row = ring column - NX, column 0 in the middle .. NX at the edge
skin.add(W, "side", VE)                                            # row 0 at the belt .. SK - 1 at the roof
for r_, a, b in ((R_SU, 0, CI["C9"]), (R_SU, VE, P1), (R_SL, CI["V2"], P1), (R_SU, H_, NC - 1), (R_SL, H_, NC - 1), (LAST, VE, LO), (LAST, 0, NX)):
    skin.sharpen(G[r_][a:b + 1])
for c in (FE, VE):
    skin.sharpen([G[r][c] for r in range(R_SL, NR)])
skin.sharpen([G[r][IE] for r in range(R_SL, R_SU + 1)])
skin.sharpen([r[-1] for r in T[C_GF - NX:]])
skin.sharpen(T[C_GF - NX])
skin.sharpen([T[k][S.FLUTE] for k in range(0, 20)])


# ---- which cell belongs to what -------------------------------------------------------------------------------------------
def zone(f):
    _v, tag, r, c, sx = f
    s = "_L" if sx > 0 else "_R"
    if tag == "ring":
        if r < R_SB and 1 <= c < 15:
            return "mouth" + s
        if r < R_SU and c < A0:
            return "bumper_front"
        if 12 <= r < 16 and 14 <= c < A0 + 4:
            return "headlamp" + s
        if VE <= c < DR:
            return "door" + s
        if c == FE and 9 <= r < 17:
            return "slot" + s
        if DR + 1 <= c < IE and R_SL <= r < R_SU:
            return "intake" + s
        if 15 <= r < 20 and CI["BX"] + 2 <= c < CI["LP"]:
            return "airexit" + s
        if LO <= c < H_ and 3 <= r < 15:
            return "taillamp" + s
        if LO + 1 <= c < H_ and r < 3 or c >= H_ and r < R_SL:
            return "tail"
        if c >= B1 and r < R_SL or c >= H_ and r < R_SB:
            return "bumper_rear"
        return "body"
    if tag == "top":
        cc = r + NX
        if cc < C_GF:
            return "shaft" if 12 <= cc < 21 and c < 4 else "bonnet"
        if cc < C_RF:
            return "glass_front"
        if cc < C_BT:
            return "body"
        if IE + 1 <= cc < LO and c < 5:
            return "glass_lid"
        if cc < B1 and 5 <= c < 8:
            return "strip" + s
        return "boot"
    if c < DR:
        return ("doorglass" if 1 <= r < SK - 2 and c > VE else "door") + s
    return "body"


skin.close(zone)
V, F, ZONES = skin.V, skin.F, skin.zones
seat, left = skin.seat, skin.left
BACK, DOWN = Vector((0, 1, 0)), Vector((0, 0, -1))
BVH = BVHTree.FromPolygons([tuple(v) for v in V], [f[0] for f in F])
FRONTAL = skin.on_plane((1, 0, 0), (0, 0, 1))                       # nose and tail laid flat: x, z
FLANK = skin.on_plane((0, 1, 0), (0, 0, 1))                         # y, z
ROOFY = skin.on_plane((0, 1, 0), (-1, 0, 0))                        # from above: y, -x
PLAN = skin.on_plane((1, 0, 0), (0, 1, 0))                          # from above: x, y


def paint_of(fi):
    """What the skin is made of at a cell: the black parts of the body."""
    _v, tag, r, c, _s = F[fi]
    if tag != "ring":
        return "Gloss"
    if c == A1 and R_SB <= r < R_SU:
        return "LampDark"
    if (IE <= c < B0 or B1 <= c < LO) and R_SL <= r < R_SU or c >= H_ and R_SB <= r < R_SU:
        return "Trim"
    return "CarPaint"


def hit(at, way):
    p, n, _i, _d = BVH.ray_cast(Vector(at), Vector(way).normalized(), 6.0)
    return p, (n if n.dot(Vector(way)) < 0 else -n)


on_top = lambda x, y: hit((x, y, 3), (0, 0, -1))
on_side = lambda y, z: hit((3, y, z), (-1, 0, 0))
on_nose = lambda x, z: hit((x, -4, z), (0, 1, 0))
on_tail = lambda x, z: hit((x, 4, z), (0, -1, 0))


def look_face(part, ps, mat, look, smooth=False, tex=None):
    """A face that looks along 'look'; tex: its corners' places in the atlas."""
    ps = [Vector(p) for p in ps]
    n = (ps[2] - ps[0]).cross(ps[-1] - ps[1])
    if n.dot(Vector(look)) < 0:
        ps, tex = ps[::-1], tex and tex[::-1]
    part.face([part.vert(p) for p in ps], mat, None, smooth, tex)


def ccw(st, L):
    """The outline turned as the seat's border runs."""
    L = np.asarray(L)
    area = lambda q: float(np.sum(q[:, 0] * np.roll(q[:, 1], -1) - q[:, 1] * np.roll(q[:, 0], -1)))
    return L if area(L) * area(st.P) > 0 else L[::-1]


def strip(st, part, pts, w, lev, mat):
    """A flat bar on a seat's surface along pts."""
    pts = [np.array(p, float) for p in pts]
    rows = []
    for i, p in enumerate(pts):
        d = pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]
        n = np.array((-d[1], d[0])) / np.linalg.norm(d) * w / 2
        rows.append([st.lift(p + n, lev), st.lift(p - n, lev)])
    for a, b in zip(rows, rows[1:]):
        look_face(part, [a[0][0], a[1][0], b[1][0], b[0][0]], mat, a[0][1])


def mesh_sheet(part, x0, x1, z0, z1, y, look, nx=1, nz=1, dark=None, lean=0.0):
    """Honeycomb across the car between x0..x1 and z0..z1 at depth y (a number, or y(x)); 'dark': a black sheet that far behind."""
    yf = y if callable(y) else (lambda x: y)
    s = 1 if look[1] < 0 else -1                                   # behind: away from the eye
    xs, zs = np.linspace(x0, x1, nx + 1), np.linspace(z0, z1, nz + 1)
    for a, b in zip(xs, xs[1:]):
        for c, d in zip(zs, zs[1:]):
            q = [Vector((x, yf(x) + lean * (z - z0), z)) for x, z in ((a, c), (b, c), (b, d), (a, d))]
            look_face(part, q, "LampMesh", look, False, ATLAS.mesh_uv([(p.x, p.z) for p in q]))
        if dark:
            look_face(part, [Vector((x, yf(x) + lean * (z - z0) + s * dark, z)) for x, z in ((a, z0), (b, z0), (b, z1), (a, z1))], "LampDark", look)


def tray(g, row, ax0, ax1):
    """The flat underside between a run of the ring's lowest points."""
    pts = sorted([p for p in row if p is not None and p.x > .10 and ax0 - .03 <= p.y <= ax1 + .02], key=lambda p: p.y)
    keep_ = [pts[0]]
    for p in pts[1:]:
        if p.y - keep_[-1].y > .004:
            keep_.append(p)
    if len(keep_) > 1:
        g.grid([[(-p.x + .004, p.y, p.z + .010) for p in keep_], [(p.x - .004, p.y, p.z + .010) for p in keep_]], "Underbody", (0, 0, -1), smooth=False)


def sink(part, k, n):
    """Of what skin_part put in at k: the turned-in edges and flanges (after its n points on the skin) stay inside the skin at a sharp corner."""
    for i in range(k + n, len(part.v)):
        q, nn, _i, _d = BVH.find_nearest(part.v[i])
        if (part.v[i] - q).dot(nn) > -.007:
            part.v[i] = q - nn * .012


def follow(part, pos):
    """A panel's corner where a gap meets an opening is drawn in by the gap; the opening's strip was built to the skin's own corner: it follows."""
    key = lambda p: (round(p.x, 5), round(p.y, 5), round(p.z, 5))
    to = {key(V[v]): p for v, (p, _n, d) in pos.items() if d.length > 1e-9}
    for i, p in enumerate(part.v):
        if key(p) in to:
            part.v[i] = to[key(p)].copy()


# ---- body -----------------------------------------------------------------------------------------------------------------
B, INF, INR = Part(), Part(), Part()                               # the body, what lies under the front, under the rear
_bc, _bf, _br = Part(), Part(), Part()


def place_y(fi):
    return sum(V[v].y for v in F[fi][0]) / len(F[fi][0])


def back_home(fi):
    y = place_y(fi)
    return _bf if y < -1.06 else _br if y > .56 else _bc


OPEN = [fi for z in ("glass_front", "headlamp", "slot", "intake", "airexit", "taillamp", "bumper_front") for s in ("", "_L", "_R") for fi in ZONES.get(z + s, [])]
with skin.holes(OPEN):
    POS = skin.skin_part(B, ZONES["body"], paint_of, flange=.018, wall_mat="LampDark", back=lambda fi: "Interior" if -1.06 < place_y(fi) < .56 else "PanelCavity",
                         skip_back=lambda fi: F[fi][1] == "ring" and F[fi][2] < R_SL, back_to=back_home)
sink(B, 0, len(POS))
fit.absorb(B, _bc.coarse(.5))
fit.absorb(INF, _bf)
fit.absorb(INR, _br)

# behind the gap between the door and the body: without it the sky shows through
post = [(G[r][DR], (G[r][DR + 1] - G[r][DR - 1]).normalized()) for r in range(1, NR)] + [(W[r][DR - VE], (W[r][DR + 1 - VE] - W[r][DR - 1 - VE]).normalized()) for r in range(1, SK)]
front_post = [(G[r][VE], (G[r][VE + 1] - G[r][VE]).normalized()) for r in range(1, NR)]
head_post = [(W[SK - 1][c], (T[c + VE - NX][NX - 1] - W[SK - 2][c]).normalized()) for c in range(1, DR - VE + 1)]
for run in (post, front_post, head_post):
    for sx in (1, -1):
        for out_ in (True, False):
            rows_ = []
            for i, (p, along_) in enumerate(run):
                a, b = run[max(0, i - 1)][0], run[min(len(run) - 1, i + 1)][0]
                n = along_.cross(b - a).normalized()
                n = n if n.dot(Vector((1, 0, .4))) > 0 else -n
                rows_.append([p + along_ * d - n * (.022 if out_ else .032) for d in (-.026, .026)])
            for a, b in zip(rows_, rows_[1:]):
                q = [Vector((sx * v.x, v.y, v.z)) for v in (a[0], a[1], b[1], b[0])]
                look_face(B, q, "LampDark" if out_ else "Interior", Vector((sx, 0, .4)) if out_ else Vector((-sx, 0, -.4)))

# ---- the windscreen: black all round, deepest at its foot ---------------------------------------------------------------------
RIGP = {k: Part() for k in ("Headlight", "TurnFront", "TurnSide", "Brake", "TurnRear", "Reverse")}
GF = Part()
Q = Part()                                                         # what is built on the left and mirrored
st = seat(ZONES["glass_front"], PLAN)
half = [(0, -1.285), (.12, -1.272), (.26, -1.215), (.40, -1.105), (.52, -.960), (.595, -.835), (.612, -.790), (.590, -.690), (.548, -.575), (.500, -.545), (.25, -.552), (0, -.556)]
L = ccw(st, soft(half + [(-x, y) for x, y in half[-2:0:-1]], [0, .3, .3, .3, .3, .05, .03, .2, .03, .06, .3, 0] + [.3, .06, .03, .2, .03, .05, .3, .3, .3, .3], .06))
drawn(st, B, L, "Gloss", .008, inside="Interior")
st.bead(B, L, .008, .0016, "Trim")
st.ladder(GF, st.inset(L, .005), 14, 5, "Glass", lambda q, e, x, f: -.0014, exact=True)

# ---- air exits in the rear wings ----------------------------------------------------------------------------------------------
st = seat(left(ZONES["airexit_L"]), PLAN)
vy = S.vent_y
L = ccw(st, soft([(.530, vy(.530) + .010), (.580, vy(.58) + .003), (.660, vy(.66) + .003), (.720, vy(.72) + .006), (.706, vy(.706) + .034), (.640, vy(.64) + .056), (.565, vy(.565) + .050)], [.01, .1, .1, .008, .02, .1, .03], .03))
drawn(st, Q, L, "CarPaint", .010)
st.ring(Q, [(L, -.009), (L, -.046)], "LampDark", smooth=False)
st.ladder(Q, L, 6, 2, "LampDark", lambda q, e, x, f: -.044, exact=True, close=False)
st.ladder(Q, st.inset(L, -.002), 6, 1, "LampMesh", lambda q, e, x, f: -.020, exact=True, close=False, face_uv=lambda qs: ATLAS.mesh_uv([tuple(q) for q in qs]))

# ---- the intake behind the door -----------------------------------------------------------------------------------------------
def wall_of(cells, way, depth, part):
    """The skin's hole at 'cells' carried on inward: its walls, dark, and its end."""
    skin.recess(part, cells, depth, "LampDark", "LampDark", push=way)


st = seat(left(ZONES["slot_L"]), FRONTAL)                          # the air's way out behind the front wheel
L = ccw(st, soft([(.752, .566), (.872, .560), (.900, .592), (.886, .640), (.848, .676), (.752, .686)], [.002, .02, .02, .03, .02, .002], .03))
drawn(st, Q, L, "CarPaint", .012)
st.ring(Q, [(L, -.011), (st.inset(L, .004), -.060)], "LampDark", smooth=False)
st.ladder(Q, L, 5, 2, "LampDark", lambda q, e, x, f: -.058, exact=True, close=False)
wall_of(left(ZONES["intake_L"]), Vector((-.35, 1, 0)).normalized(), .085, Q)

# ---- tail lamps: a round barrel standing in a dark ring --------------------------------------------------------------------------
TL, TLR, YL = Vector((.765, 0, .707)), .0900, 2.030
st = seat(left(ZONES["taillamp_L"]), FRONTAL)
L = ccw(st, fit.oval((TL.x, TL.z), TLR + .0085, TLR + .0085, 28))
drawn(st, Q, L, "CarPaint", .016)
strip(st, Q, [(.9025, .7195), (.880, .7190), (TL.x + TLR + .010, .7180)], .023, .0012, "Trim")   # the black line runs on to the lamp
ring_ = lambda r, y: [Vector((TL.x + r * math.cos(2 * math.pi * i / 28), y, TL.z + r * math.sin(2 * math.pi * i / 28))) for i in range(28)]
for a, b, mat, look in (([st.lift(q, -.014)[0] for q in fit.oval((TL.x, TL.z), TLR + .0085, TLR + .0085, 28)], ring_(TLR + .006, 1.800), "LampDark", -1), (ring_(TLR + .006, 1.800), ring_(TLR - .004, 1.800), "LampDark", 0)):
    for i in range(28):
        j = (i + 1) % 28
        c_ = (a[i] + a[j]) / 2 - Vector((TL.x, 0, TL.z))
        look_face(Q, [a[i], a[j], b[j], b[i]], mat, Vector((c_.x, 0, c_.z)) * look if look else BACK)
prof = [(1.800, TLR - .003), (YL - .034, TLR), (YL - .030, TLR - .0025), (YL - .012, TLR - .0035), (YL - .003, TLR - .008)]
for (y0, r0), (y1, r1), m_ in zip(prof, prof[1:], ("LensRedDeep", "Trim", "LensRed", "LensRed")):
    a, b = ring_(r0, y0), ring_(r1, y1)
    for i in range(28):
        j = (i + 1) % 28
        c_ = (a[i] + a[j]) / 2 - Vector((TL.x, 0, TL.z))
        look_face(Q, [a[i], a[j], b[j], b[i]], m_, Vector((c_.x, .3, c_.z)), True)


def round_face(part, mat, lev, r0, r1, tile=None, n=28, keep=None):
    """A round pane at the tail lamp between the shares r0 and r1 of its radius, looking back; lev(share): how far behind it stands."""
    R_ = TLR - .008
    for i in range(n):
        a, b = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        fr = [r0] + [f for f in (.46, .80) if r0 + .02 < f < r1 - .02] + [r1]
        for f0, f1 in zip(fr, fr[1:]):
            w = [(f0, a), (f1, a), (f1, b), (f0, b)] if f0 else [(0, a), (f1, a), (f1, b)]
            q = [(f * math.cos(t), f * math.sin(t)) for f, t in w]
            look_face(part, [Vector((TL.x + x * R_, YL + lev(math.hypot(x, z)), TL.z + z * R_)) for x, z in q], mat, BACK, True, [ATLAS.uv(tile, .5 + .49 * x, .5 + .49 * z) for x, z in q] if tile else None)


GT = Part()
round_face(Q, "Trim", lambda f: -.010 + .006 * (1 - f * f) - .004 * (f < .44), 0, 1, "tail")
round_face(GT, "GlassTail", lambda f: -.003 + .010 * (1 - f * f), 0, 1)
round_face(RIGP["Brake"], "LampShell", lambda f: .001 + .010 * (1 - f * f), .46, .985)
round_face(RIGP["TurnRear"], "LampShell", lambda f: .001 + .010 * (1 - f * f), 0, .43)

fit.absorb(B, Q)
fit.absorb(B, fit.mirror(Part, Q))

# ---- drawn seams: the nose panel's edge, from the bonnet to the lamp ----------------------------------------------------------------
Q = Part()


def seam(part, pts, w=.0045, lev=.0014, mat="LampDark"):
    """A thin dark line laid on the skin along pts (x, y seen from above)."""
    P_ = [on_top(*p) for p in pts]
    rows = []
    for i, (p, n) in enumerate(P_):
        d = P_[min(i + 1, len(P_) - 1)][0] - P_[max(i - 1, 0)][0]
        s = n.cross(d).normalized() * w / 2
        rows.append((p + s + n * lev, p - s + n * lev, n))
    for a, b in zip(rows, rows[1:]):
        look_face(part, [a[0], a[1], b[1], b[0]], mat, a[2])


def dense2(pts, step=.03):
    out = [pts[0]]
    for a, b in zip(pts, pts[1:]):
        k = max(1, int(math.dist(a, b) / step))
        out += [(lerp(a[0], b[0], i / k), lerp(a[1], b[1], i / k)) for i in range(1, k + 1)]
    return out


seam(Q, dense2([(.302, -2.268), (.40, -2.222), (.52, -2.158), (.628, -2.098)], .008))
circ = [(.545 + .062 * math.cos(2 * math.pi * i / 22), .560 + .066 * math.sin(2 * math.pi * i / 22)) for i in range(23)]
seam(Q, circ, .0035)                                                 # the filler's round flap on the buttress
fit.absorb(B, Q)
fit.absorb(B, fit.mirror(Part, Q))
follow(B, POS)

# ---- wheel openings: the skin's edge turned in, the wheel's house ------------------------------------------------------------------
XW = .500
LIP_F, LIP_R = Part(), Part()
for ax, c0, cm, c1, row in S.ARCH:
    zc = S.ZF if ax < 0 else S.ZR
    r1 = RI[row]
    edge = [G[r][c0] for r in range(0, r1 + 1)] + [G[r1][c] for c in range(c0 + 1, c1)] + [G[r][c1] for r in range(r1, -1, -1)]
    for sx in (1, -1):
        m = [Vector((sx * p.x, p.y, p.z)) for p in edge]
        m1 = [Vector((sx * (p.x - .020), p.y, p.z)) for p in edge]
        m2 = [Vector((sx * XW, ax + (p.y - ax) * 1.02, zc + (p.z - zc) * 1.02)) for p in edge]
        for i in range(len(edge) - 1):
            own = LIP_F if ax < 0 and i < r1 else LIP_R if ax > 0 and i >= len(edge) - 1 - R_SL else B
            c_ = (m[i] + m[i + 1]) / 2
            look = Vector((0, ax - c_.y, zc - c_.z))
            look = look if look.length > 1e-3 else Vector((0, ax - c_.y, 0))
            strip_ = ax > 0 and (R_SL <= i < R_SU or len(edge) - 1 - R_SU <= i < len(edge) - 1 - R_SL)
            look_face(own, [m[i], m[i + 1], m1[i + 1], m1[i]], "Trim" if strip_ else "CarPaint", look)
            look_face(B, [m1[i], m1[i + 1], m2[i + 1], m2[i]], "LampDark", look, True)
            I_ = INF if ax < 0 else INR
            look_face(I_, [m1[i], m1[i + 1], m2[i + 1], m2[i]], "Underbody", -look)
            for J_, w_, m_ in ((B, 1, "LampDark"), (I_, -1, "Underbody")):
                tri = [m2[i], m2[i + 1], Vector((sx * XW, ax, zc - .06))]
                if (tri[1] - tri[0]).cross(tri[2] - tri[0]).length > 1e-9:
                    look_face(J_, tri, m_, (sx * w_, 0, 0))

# ---- what is only seen with parts gone: plain shapes, the detail drawn in the atlas ---------------------------------------
Z_BAY = .270
RF, RR = S.RF, S.RR
g = Geo()
for sx in (1, -1):                                                 # the front hold's sides under the bonnet's edge
    rows = []
    for c in range(NX, A0 + 7):
        e = G[LAST][c]
        rows.append([Vector((sx * (e.x + .010), e.y + .010, e.z - .016)), Vector((sx * (e.x - .014), e.y + .012, e.z - .024)), Vector((sx * (min(e.x, .47) - .030), e.y + .016, max(Z_BAY, e.z - .22)))])
    sheet(g, rows, "CarPaint", lambda c, sx=sx: Vector((-sx, 0, .6)))
g.poly([(-.36, -2.16, Z_BAY), (.36, -2.16, Z_BAY), (.44, -1.40, Z_BAY), (-.44, -1.40, Z_BAY)], "Underbody", (0, 0, 1))
sheet(g, [[Vector((x, -1.385, z)) for x in (-.44, 0, .44)] for z in (.690, Z_BAY)], "CarPaint", (0, -1, 0), other="Interior")
g.rbox((-.300, -1.700, Z_BAY), (.300, -1.420, .560), "Interior", .04, 2)      # the luggage box
g.rbox((-.310, -1.710, .545), (.310, -1.410, .575), "EnginePlastic", .012, 1)
g.box((.215, -1.930, Z_BAY), (.340, -1.830, .400), "Battery")
g.cyl((-.270, -1.880, Z_BAY), (-.270, -1.880, .400), .045, "EnginePlastic", 10)
g.cyl((-.270, -1.880, .400), (-.270, -1.880, .418), .026, "CapBlue", 8)
g.box((-.600, -2.170, .300), (.600, -2.135, .350), "BeamSteel")
for s in (1, -1):
    lo, hi = sorted((s * .440, s * .500))
    g.box((lo, -2.140, .260), (hi, AXF - RF - .02, .330), "CarPaint")
    g.prism([(-2.12, .20), (-1.98, .20), (-2.02, .36), (-2.16, .36)], "Interior", (s * .30 - .16, 0, 0), (0, 1, 0), (0, 0, 1), .32)
INF.geo(g)

# the engine lies behind glass: it is always drawn, so it is a node of its own (body_inner_rear is hidden while the lid is shut)
Z_TUB = .420
EN_ = Part()
g = Geo()
lid_x = lambda y: float(np.interp(y, [.60, .80, 1.0, 1.2, 1.4, 1.60], [.446, .404, .360, .314, .264, .208]))
for sx in (1, -1):                                                 # the bay's walls under the lid's edge
    rows = []
    for y in (.615, .80, 1.0, 1.2, 1.4, 1.60, 1.70):
        p = Vector((lid_x(y) if y < 1.65 else .165, y, 0))
        z = on_top(max(.02, p.x - .004), y)[0].z
        rows.append([Vector((sx * (p.x + .012), y, z - .022)), Vector((sx * (p.x + .016), y, z - .10)), Vector((sx * max(.250, p.x - .02), y, Z_TUB + .14)), Vector((sx * .330, y, Z_TUB))])
    sheet(g, rows, "EngineBay", lambda c, sx=sx: Vector((-sx, 0, .4)))
g.poly([(-.34, .60, Z_TUB), (.34, .60, Z_TUB), (.34, 1.80, Z_TUB), (-.34, 1.80, Z_TUB)], "EngineBay", (0, 0, 1))
sheet(g, [[Vector((x * w, .606, z)) for x in (-1, 0, 1)] for w, z in ((.40, Z_TUB), (.40, .930), (.32, 1.012))], "EngineBay", (0, 1, 0))
sheet(g, [[Vector((x, y, z)) for x in (-.30, 0, .30)] for y, z in ((1.80, Z_TUB), (1.79, .700), (1.765, .800))], "EngineBay", (0, -1, .2))
g.box((-.150, .700, Z_TUB), (.150, 1.320, .640), "EngineBlock")
for s in (1, -1):                                                  # two banks under black intake boxes, a red bar between them
    a, b = sorted((s * .055, s * .235))
    g.rbox((a, .740, .640), (b, 1.130, .776), "Gloss", .045, 3)
    a, b = sorted((s * .090, s * .225))
    g.box((a, .720, .560), (b, 1.330, .650), "EngineCoverRed")
    for k in range(6):
        y = .765 + .098 * k
        g.tube([(s * .225, y, .600), (s * .270, y + .02, .570), (s * .285, y + .05, .450)], .017, "EngineHeader", 6)
    g.tube([(s * .150, 1.130, .705), (s * .175, 1.200, .712), (s * .165, 1.290, .700), (s * .105, 1.330, .690)], .038, "Hose", 10)
    for k in range(5):
        p, q = Vector((s * .172, 1.175 + .024 * k, .710)), Vector((0, 1, 0))
        g.torus(p, q, .037, .005, "EngineMetal", 10, 5)
g.rbox((-.016, .760, .700), (.016, 1.140, .790), "EngineCoverRed", .008, 1)
g.rbox((-.095, 1.150, .600), (.095, 1.600, .726), "EngineBright", .035, 3)      # the silver plenum, its oval lid
g.lathe([(0, .078), (.016, .076), (.026, .064), (.028, 0)], "Silver", (0, 1.260, .724), (0, .10, 1), 20)
g.lathe([(0, .034), (.010, .030), (.011, 0)], "EngineMetal", (0, 1.470, .724), (0, .10, 1), 14)
g.box((-.110, 1.600, Z_TUB), (.110, 1.770, .640), "EngineMetal")
g.shade(35)
EN_.geo(g)

g = Geo()                                                          # the tail's inside, behind the mesh and the bumper
xs = np.linspace(-.72, .72, 7)
sheet(g, [[Vector((x, 1.880, z)) for x in xs] for z in (.200, .640)], "CarPaint", (0, 1, 0), other="PanelCavity")
g.box((-.600, 1.885, .455), (.600, 1.935, .520), "BeamSteel")
for s in (1, -1):
    g.cyl((s * .38, 1.76, .360), (s * .72, 1.76, .360), .080, "Exhaust", 12)
INR.geo(g)

body = B.build("body", root)
GF.build("body_glass_front", body, lambda p: (p.x, p.z * 1.4))
EN_.build("body_interior_engine", body)
SIDES = (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p)))
for s, m in SIDES:
    m(GT).build("body_glass_tail_" + s, body, lambda p: (p.x, p.z))
INF.build("body_inner_front", body)
INR.build("body_inner_rear", body)

# ---- panels: the bonnet with its air shaft ---------------------------------------------------------------------------------------
P = Part()
with skin.holes(ZONES["shaft"]):
    PB = skin.skin_part(P, ZONES["bonnet"], "CarPaint", wall_mat="LampDark", back="PanelCavity")
st = seat(ZONES["shaft"], PLAN)
half = [(0, -2.176), (.075, -2.168), (.112, -2.140), (.132, -2.075), (.172, -1.880), (.162, -1.864), (0, -1.860)]
L = ccw(st, soft(half + [(-x, y) for x, y in half[-2:0:-1]], [0, .04, .04, .05, .012, .010, 0, .010, .012, .05, .04, .04], .04))
drawn(st, P, L, "CarPaint", .012)
sh_y0, sh_y1 = -2.176, -1.860
deep = lambda y: .085 - .060 * sm((y - sh_y0 - .15) / (sh_y1 - sh_y0 - .15)) if y > -2.03 else .085
low = [st.lift(q)[0] + DOWN * deep(q[1]) for q in L]
top_ = [st.lift(q, -.011)[0] for q in L]
mid = sum(top_, Vector()) / len(top_)
for i in range(len(L)):
    j = (i + 1) % len(L)
    look_face(P, [top_[i], top_[j], low[j], low[i]], "LampDark", mid - (top_[i] + top_[j]) / 2)
st.ladder(P, L, 6, [0, .2, .45, .7, 1], "LampDark", lambda q, e, x, f: deep(q[1]), go=DOWN, close=False, exact=True)
wx = lambda y: float(np.interp(y, [-2.135, -2.075, -1.880], [.112, .132, .172]))
bar_ = lambda y0, y1, lev0, lev1, mat, n=6, over=.004: [look_face(P, [st.lift((sx_ * a, y), l)[0] for a, y, l in ((x0, y0, lev0), (x1, y0, lev0), (x1 * wx(y1) / wx(y0), y1, lev1), (x0 * wx(y1) / wx(y0), y1, lev1))], mat, (0, -.3, 1), True)
                                                        for sx_ in (1, -1) for x0, x1 in zip(np.linspace(0, wx(y0) + over, n)[:-1], np.linspace(0, wx(y0) + over, n)[1:])]
bar_(-2.050, -1.985, -.030, -.002, "CarPaint")                       # the painted blade across it
bar_(-2.050, -2.049, -.050, -.030, "CarPaint")
bar_(-1.985, -1.984, -.002, -.018, "LampDark")
nose_ = [(x, -2.176 + .012 * (x / .075) ** 2) for x in np.linspace(-.110, .110, 9)]
for (xa, ya), (xb, yb) in zip(nose_, nose_[1:]):                    # its black front lip
    look_face(P, [st.lift((xa, ya - .004), .0012)[0], st.lift((xb, yb - .004), .0012)[0], st.lift((xb * 1.04, yb + .040), -.012)[0], st.lift((xa * 1.04, ya + .040), -.012)[0]], "Gloss", (0, .2, 1), True)
follow(P, PB)
P.build("body_panel_bonnet", body)
cp.PROTECT.append("body_panel_bonnet")

# ---- the front panel: the mouth, its blade, the painted wing, the black tray -----------------------------------------------------------
P = Part()
with skin.holes([fi for z in ("mouth_L", "mouth_R") for fi in ZONES[z]]):
    PF = skin.skin_part(P, ZONES["bumper_front"], "CarPaint", gap=.0009, back="PanelCavity", flange=0, wall_mat="LampDark", depth=.010)
sink(P, 0, len(PF))
H1 = Part()
st = seat(left(ZONES["mouth_L"]), FRONTAL)
MOUTH = [(.040, .2095), (.300, .2085), (.500, .2050), (.690, .1965), (.668, .245), (.590, .388), (.500, .392), (.300, .3835), (.080, .368), (.056, .345)]
L = ccw(st, soft(MOUTH, [.004, .2, .2, .012, .1, .030, .2, .2, .030, .02], .035))
drawn(st, H1, L, lambda q: "LampDark" if q[1] < .236 and .012 < q[0] < .70 else "CarPaint", .012)
back_y = lambda x: float(np.interp(x, [0, .44, .50, .60, .70], [-2.262, -2.262, -2.20, -2.07, -1.93]))
front_ = [st.lift(q, -.010)[0] for q in L]
rear_ = [Vector((p.x, max(back_y(p.x), p.y + .012), p.z)) for p in front_]
mid = Vector((.35, 0, .30))
for i in range(len(L)):
    j = (i + 1) % len(L)
    look_face(H1, [front_[i], front_[j], rear_[j], rear_[i]], "LampDark", Vector((mid.x, 0, mid.z)) - Vector(((front_[i].x + front_[j].x) / 2, 0, (front_[i].z + front_[j].z) / 2)))
cut_ = [.03, .24, .44, .50, .56, .62, .70]
for a, b in zip(cut_, cut_[1:]):
    look_face(H1, [Vector((x, back_y(x) - .001, z)) for x, z in ((a, .190), (b, .190), (b, .40), (a, .40))], "LampDark", (0, -1, 0))
GRL = Part()
for a, b in ((.035, .24), (.24, .445)):
    for z0, z1 in ((.205, .300), (.300, .398)):
        q = [Vector((x, back_y(x) - .018, z)) for x, z in ((a, z0), (b, z0), (b, z1), (a, z1))]
        look_face(GRL, q, "LampMesh", (0, -1, 0), False, ATLAS.mesh_uv([(p.x, p.z) for p in q]))
GR = Part()
fit.absorb(GR, GRL)
fit.absorb(GR, fit.mirror(Part, GRL))
g = Geo()                                                          # the bent upright vane
rows = []
for k in range(6):
    f = k / 5
    z = lerp(.202, .392, f)
    x = .492 + .022 * f + .016 * math.sin(math.pi * f)
    yf = on_nose(x, max(.21, z))[0].y + .020
    rows.append([Vector((x - .004, yf + .11, z)), Vector((x - .010, yf + .004, z)), Vector((x, yf, z)), Vector((x + .010, yf + .010, z)), Vector((x + .034, yf + .12, z))])
g.grid(rows, "Gloss", lambda c: Vector((c.x - .505, -.4, 0)))
H1.geo(g)

# the wing under the mouth: leading edge, trailing edge over x, a flat lens in section
LE = [(0, -2.536), (.10, -2.514), (.20, -2.474), (.30, -2.426), (.40, -2.372), (.50, -2.310), (.58, -2.254), (.64, -2.204), (.668, -2.176)]
TE = [(0, -2.405), (.10, -2.395), (.20, -2.366), (.30, -2.330), (.40, -2.288), (.50, -2.246), (.58, -2.210), (.64, -2.186), (.668, -2.172)]
g = Geo()
rows = []
for (x, a), (_x, b) in zip(LE, TE):
    k = 1 - (x / .668) ** 3
    z0 = .152 + .010 * (x / .668) ** 2
    rows.append([Vector((x, b, z0 + .040 * k + .004)), Vector((x, lerp(a, b, .45), z0 + .030 * k + .003)), Vector((x, lerp(a, b, .12), z0 + .013 * k + .002)), Vector((x, a, z0)), Vector((x, lerp(a, b, .10), z0 - .009 * k - .001)), Vector((x, b, z0 - .004 * k - .001))])
g.grid([r[:4] for r in rows], "CarPaint", Vector((0, -.3, 1)))
g.grid([r[3:] for r in rows], "CarPaint", Vector((0, -.2, -1)))
g.grid([[r[5], r[0]] for r in rows], "CarPaint", BACK, smooth=False)
g.shade(50)
H1.geo(g)

# the tray: its edge over x, y; the inner run lies under the skin's foot
TR = [(0, -2.440), (.20, -2.412), (.38, -2.330), (.55, -2.252), (.70, -2.168), (.82, -2.055), (.905, -1.915), (.955, -1.780), (.975, -1.690)]
TI_ = [(0, -2.240), (.20, -2.235), (.38, -2.200), (.52, -2.120), (.62, -2.020), (.70, -1.930), (.78, -1.840), (.84, -1.760), (.86, -1.690)]
g = Geo()
at = lambda q, z: [Vector((x, y, z(i))) for i, (x, y) in enumerate(q)]
rise = lambda i: .006 * sm((i - 3) / 4)
zi = lambda i: float(np.interp(i, [0, 3, 5, 8], [.180, .180, .172, .162]))
g.grid([at(TI_, zi), at([(lerp(a, c, .86), lerp(b, d, .86)) for (a, b), (c, d) in zip(TI_, TR)], lambda i: .132 + rise(i)), at(TR, lambda i: .137 + rise(i))], "Trim", (0, 0, 1))
g.grid([at(TR, lambda i: .137 + rise(i)), at(TR, lambda i: .123 + rise(i))], "Gloss", lambda c: Vector((c.x * .6, -1 if c.x < .8 else -.2, 0)), smooth=False)
g.grid([at(TR, lambda i: .123 + rise(i)), at(TI_, lambda i: .118)], "Underbody", DOWN, smooth=False)
g.poly([at(TR, lambda i: .137 + rise(i))[-1], at(TR, lambda i: .123 + rise(i))[-1], at(TI_, lambda i: .118)[-1], at(TI_, zi)[-1]], "Trim", BACK)
H1.geo(g)
for q in (H1, fit.mirror(Part, H1), LIP_F):
    fit.absorb(P, q)
follow(P, PF)
P.build("body_panel_bumper_front", body)
GR.build("body_panel_grille", body)

# ---- head lamps -------------------------------------------------------------------------------------------------------------------
Q, L_ = Part(), Part()
st = seat(left(ZONES["headlamp_L"]), ROOFY)
OUTER = [(-2.076, .714), (-2.045, .757), (-1.975, .813), (-1.880, .853), (-1.750, .876), (-1.650, .893), (-1.556, .904)]
INNER = [(-1.568, .874), (-1.640, .838), (-1.760, .802), (-1.860, .755), (-1.940, .706), (-2.022, .646), (-2.080, .626)]
L = ccw(st, soft([(y, -x) for y, x in OUTER + INNER], [.025, .2, .3, .3, .3, .3, .008, .012, .3, .3, .3, .3, .06, .02], .035))
drawn(st, Q, L, "CarPaint", .010)
st.bead(Q, L, .0045, .0010, "Trim", sink=.004)
N = st.inset(L, .0040)
st.ring(Q, [(N, -.003), (st.inset(L, .009), -.040)], "LampDark", smooth=False)
st.ladder(Q, st.inset(L, .008), 12, 2, "LampDark", lambda q, e, x, f: -.040, exact=True, close=False)
out_x = lambda y: float(np.interp(y, [p[0] for p in OUTER], [p[1] for p in OUTER]))
inn_ = INNER[::-1]
in_x = lambda y: float(np.interp(y, [p[0] for p in inn_], [p[1] for p in inn_]))


def ribbon(part, y0, y1, a, b, lev, mat, tile=None, n=10, look=None):
    """A band along the lamp between the shares a and b of its width (0 the outer edge)."""
    ys = np.linspace(y0, y1, n + 1)
    x = lambda y, s: lerp(out_x(y) - .010, in_x(y) + .010, s)
    for i, (p, q) in enumerate(zip(ys, ys[1:])):
        ps = [st.lift((y, -x(y, s)), lev)[0] for y, s in ((p, a), (q, a), (q, b), (p, b))]
        tx = [ATLAS.uv(tile, u, v) for u, v in ((i / n, 0), ((i + 1) / n, 0), ((i + 1) / n, 1), (i / n, 1))] if tile else None
        look_face(part, ps, mat, st.lift(((p + q) / 2, -x((p + q) / 2, a)))[1], False, tx)


ribbon(Q, -1.965, -1.565, 0, .30, -.012, "Trim", "turn")
ribbon(Q, -1.965, -1.565, .30, .37, -.010, "Gloss")
ribbon(Q, -1.870, -1.575, .40, 1.0, -.016, "Trim", "lamp", 7)
g = Geo()                                                          # the projector in its black tub
c_ = st.lift((-2.008, -.708), -.030)[0]
g.lathe([(-.03, .038), (.020, .038), (.024, .034), (.018, .030)], ["Gloss", "Gloss", "ChromeDark"], c_, Vector((.12, -1, .28)), 18)
g.dome(c_ + Vector((.12, -1, .28)).normalized() * .008, Vector((.12, -1, .28)).normalized(), .030, .014, "Lens", 14, 4)
g.shade(40)
Q.geo(g)
level = lambda q, e, x, f, up=0.0: -.0010 + .0026 * sm(e / .012) + up
rows_ = [0, .10, .34, .90, 1]
st.ladder(L_, N, 12, rows_, "GlassLamp", level, exact=True)
lit = dict(stops=(-1.975, -1.955, -1.880), exact=True)
st.ladder(RIGP["Headlight"], N, 12, rows_, "LampShell", glow(level), keep=lambda x, f: x > -1.965 and f < .34 or -2.05 < x < -1.975 and .10 < f < .90, **lit)
st.ladder(RIGP["TurnFront"], N, 12, rows_, "LampShell", glow(level), keep=lambda x, f: x > -1.880 and f > .34, **lit)
bk = Part()
st.ladder(bk, L, 6, 1, "PanelCavity", lambda q, e, x, f: -.046, close=False, exact=True)
for f_ in bk.f:
    f_.reverse()
fit.absorb(Q, bk)
for s, m in SIDES:
    m(Q).build("body_panel_headlamp_" + s, body)
    m(L_).build("body_panel_headlamp_%s_glass" % s, body, lambda p: (p.x, p.y))

# ---- the tail: the painted flap and corners, in the opening mesh, a black bar, pipes, the tunnel's fins, two painted tongues ----------
P = Part()
with skin.holes(ZONES["tail"] + ZONES["taillamp_L"] + ZONES["taillamp_R"]):
    PR = skin.skin_part(P, ZONES["bumper_rear"], "CarPaint", back="PanelCavity", wall_mat="LampDark", flange=.010)
sink(P, 0, len(PR))
st = seat(ZONES["tail"], FRONTAL)
half = [(.606, .1500), (.612, .226), (.812, .244), (.838, .305), (.798, .450), (.742, .548), (.700, .5640), (.664, .600), (.634, .684)]
L = ccw(st, soft(half + [(-x, z) for x, z in half[::-1]], [.004, .010, .03, .04, .2, .02, .02, .02, .010] + [.010, .02, .02, .02, .2, .04, .03, .010, .004], .03))
drawn(st, P, L, lambda q: "Trim" if q[1] < .20 and abs(q[0]) < .607 else "CarPaint", .018)
yt = lambda x: S.outline(S.s_tail(min(.90, max(1e-3, abs(x)))))[1]
front_ = [st.lift(q, -.016)[0] for q in L]
rear_ = [Vector((p.x, min(1.93, p.y - .03), p.z)) for p in front_]
for i in range(len(L)):
    j = (i + 1) % len(L)
    look_face(P, [front_[i], front_[j], rear_[j], rear_[i]], "LampDark", Vector((0, 0, .42)) - Vector(((front_[i].x + front_[j].x) / 2, 0, (front_[i].z + front_[j].z) / 2)))
XS = np.linspace(0, .84, 9)
for s in (1, -1):
    for a, b in zip(XS, XS[1:]):
        look_face(P, [Vector((s * x, min(1.945, yt(x) - .125), z)) for x, z in ((a, .15), (b, .15), (b, .69), (a, .69))], "LampDark", BACK)
Q = Part()
ym = lambda x: yt(x) - .085
mesh_sheet(Q, .070, .580, .566, .686, ym, (0, 1, 0), 4, 1)              # (its outer end lower: the lamp stands there)
mesh_sheet(Q, .580, .640, .566, .655, ym, (0, 1, 0), 1, 1)
mesh_sheet(Q, .640, .700, .566, .600, ym, (0, 1, 0), 1, 1)              # over the bar
for (za, xa), (zb, xb) in zip(((.238, .546), (.300, .521), (.350, .500)), ((.300, .521), (.350, .500), (.425, .474))):   # round the pipes, up to the frame's slanting wall
    for x0, x1, x2, x3 in ((xa, .680, .680, xb), (.680, .830, .830, .680)):
        q = [Vector((x, yt(x) - .088, z)) for x, z in ((x0, za), (x1, za), (x2, zb), (x3, zb))]
        look_face(Q, q, "LampMesh", BACK, False, ATLAS.mesh_uv([(p.x, p.z) for p in q]))
g = Geo()                                                          # the bar across, from paint to paint
prof = [(-.075, .572), (-.030, .566), (-.004, .548), (.006, .505), (-.004, .452), (-.022, .430), (-.075, .424)]
end_x = [.735, .738, .752, .778, .800, .806, .806]
rows = [[Vector((ex * f, yt(ex * f) + o, z)) for (o, z), ex in zip(prof, end_x)] for f in np.linspace(0, 1, 9)]
g.grid(rows, "Trim", lambda c: Vector((0, 1, (c.z - .5) * 12)))
g.shade(45)
for x0, x1 in ((.335, .425), (.425, .515)):                         # the reflectors
    q = [Vector((x, yt(x) + .0055 + (z - .452) * .19, z)) for x, z in ((x0, .456), (x1, .457), (x1, .481), (x0, .480))]
    g.poly([p + BACK * .003 for p in q], "LensRed", BACK)
    g.grid([[q[3] + BACK * .003, q[2] + BACK * .003], [q[3], q[2]]], "LensRed", (0, 0, 1), smooth=False)
Q.geo(g)
g = Geo()                                                          # the tunnel: a roof that climbs, a frame down at each side, a small flap
X0, X1 = .125, .500
roof_ = [(1.62, .135), (1.78, .190), (1.92, .265), (2.04, .345)]
g.grid([[Vector((X0, y, z)), Vector((X1, y, z))] for y, z in roof_], "LampDark", DOWN)
path = [(.126, .152), (.119, .200), (.116, .340), (.119, .378), (.132, .398), (.155, .406), (.420, .405), (.452, .398), (.474, .380), (.492, .345), (.550, .205), (.566, .178), (.600, .158)]
rows = []
for i, q in enumerate(path):                                         # a thick round-edged frame, deep where it stands before the tunnel
    a, b = path[max(0, i - 1)], path[min(len(path) - 1, i + 1)]
    d = Vector((b[0] - a[0], 0, b[1] - a[1])).normalized()
    o_ = Vector((-d.z, 0, d.x))                                      # away from the duct
    c_, yf = Vector((q[0], 0, q[1])), yt(q[0]) + .014
    yb = lerp(1.80, 2.02, sm((q[1] - .16) / .22))
    rows.append([c_ + o_ * u + BACK * y for u, y in ((-.009, yb), (-.009, yf - .008), (-.004, yf), (.005, yf), (.011, yf - .008), (.011, yb))])
g.grid(rows, "Gloss")
g.poly(rows[-1], "Gloss", DOWN)
g.poly(rows[0], "Gloss", DOWN)
bmesh.ops.recalc_face_normals(g.bm, faces=g.bm.faces[:])
g.shade(50)
Q.geo(g)
for a, b in zip(np.linspace(.06, .58, 5), np.linspace(.06, .58, 5)[1:]):   # the black panel between the bar and the frame
    look_face(Q, [Vector((a, yt(a) - .024, .442)), Vector((b, yt(b) - .024, .442)), Vector((b, yt(b) - .034, .392)), Vector((a, yt(a) - .034, .392))], "Gloss", BACK)
g = Geo()
g.box((X0 + .004, 1.94, .232), (.530, 2.092, .243), "Trim")
g.box((X0 + .004, 2.088, .230), (.530, 2.096, .247), "Gloss")
Q.geo(g)


def tongue(g, rows, mat):
    """A painted tongue: rows from its head to its foot (z, half width, y, depth), its edges rounded."""
    net = []
    for z, w, y, d in rows:
        net.append([Vector((w, y - d, z)), Vector((w, y - .014, z)), Vector((w - .006, y - .004, z)), Vector((w - .018, y, z)), Vector((0, y + .003, z))])
    g.grid(net, mat, lambda c: Vector((c.x * 3, 1, 0)))


g = Geo()
tongue(g, [(.772, .165, 2.0835, .03), (.748, .134, 2.090, .04), (.718, .108, 2.103, .06), (.690, .096, 2.117, .07), (.630, .088, 2.131, .09), (.575, .084, 2.136, .09), (.548, .083, 2.134, .06)], "CarPaint")
g.poly([(0, 2.137, .548), (.077, 2.130, .548), (.083, 2.06, .548), (0, 2.06, .548)], "CarPaint", DOWN)
tongue(g, [(.428, .066, 2.110, .06), (.360, .064, 2.128, .08), (.290, .061, 2.148, .12), (.200, .057, 2.160, .16), (.168, .050, 2.152, .16), (.160, .040, 2.140, .14)], "CarPaint")
g.poly([(0, 2.140, .160), (.034, 2.137, .160), (.040, 2.00, .160), (0, 2.00, .160)], "CarPaint", DOWN)
Q.geo(g)
lamp_y = lambda z: float(np.interp(z, [.168, .200, .290, .360], [2.155, 2.163, 2.151, 2.131])) + .0035
for z0, z1 in ((.192, .200), (.200, .245), (.245, .290), (.290, .332)):
    look_face(Q, [Vector((x, lamp_y(z), z)) for x, z in ((0, z0), (.037, z0), (.037, z1), (0, z1))], "Gloss", BACK)
for k in range(4):                                                   # its twelve lights, three across (the middle ones shared by both halves)
    z0 = .204 + .0320 * k
    for x0, x1 in ((0, .008), (.014, .031)):
        look_face(Q, [Vector((x, lamp_y(z) + .0015, z)) for x, z in ((x0, z0), (x1, z0), (x1, z0 + .021), (x0, z0 + .021))], "LensDim", BACK)
        look_face(RIGP["Reverse"], [Vector((x, lamp_y(z) + .0035, z)) for x, z in ((x0 + .0005, z0), (x1, z0), (x1, z0 + .021), (x0 + .0005, z0 + .021))], "LampShell", BACK)
g = Geo()                                                          # the number plate's place on the bar
g.box((0, 2.110, .4270), (.268, 2.1360, .5490), "Trim")
Q.geo(g)
for q in (Q, fit.mirror(Part, Q), LIP_R):
    fit.absorb(P, q)
follow(P, PR)
P.build("body_panel_bumper_rear", body)

# ---- the engine's lid: a black frame, a big pane, a strip of mesh along each side ----------------------------------------------------
P, GL = Part(), Part()
with skin.holes([fi for z in ("glass_lid", "strip_L", "strip_R") for fi in ZONES[z]]):
    PT = skin.skin_part(P, ZONES["boot"], "Gloss", back="PanelCavity", wall_mat="LampDark")
st = seat(ZONES["glass_lid"], PLAN)
half = [(0, .752), (.150, .752), (.236, .835), (.226, .960), (.192, 1.180), (.148, 1.430), (.110, 1.625), (.075, 1.700), (0, 1.716)]
L = ccw(st, soft(half + [(-x, y) for x, y in half[-2:0:-1]], [0, .03, .03, .2, .3, .3, .06, .04, 0, .04, .06, .3, .3, .2, .03, .03], .06))
drawn(st, P, L, "Gloss", .006, inside="PanelCavity")
st.bead(P, L, .006, .0012, "Trim")
st.ladder(GL, st.inset(L, .004), 8, 5, "Glass", lambda q, e, x, f: -.0014, exact=True)
Q = Part()
st = seat(left(ZONES["strip_L"]), PLAN)
half_w = lambda y: float(np.interp(y, [.6, .8, 1.0, 1.2, 1.4, 1.5], [.446, .404, .360, .314, .264, .238]))
ys = [.625, .75, .90, 1.05, 1.20, 1.35, 1.480]
sh_in, sh_out = (lambda y: lerp(.715, .705, (y - .6) / .9)), (lambda y: lerp(.918, .870, (y - .6) / .9))
L = ccw(st, soft([(half_w(y) * sh_in(y), y) for y in ys] + [(half_w(y) * sh_out(y), y) for y in ys[::-1]], [.010] + [.3] * 5 + [.012, .012] + [.3] * 5 + [.012], .06))
drawn(st, Q, L, "Gloss", .008)
st.ring(Q, [(st.inset(L, -.0045), .0008), (L, .0014), (st.inset(L, .002), -.012)], "Silver", smooth=False)
st.ladder(Q, L, 2, 1, "LampDark", lambda q, e, x, f: -.030, exact=True, close=False)
ym_ = [ys[0] + .001] + ys[1:-1] + [ys[-1] - .001]
for a, b in zip(ym_, ym_[1:]):                                       # grey honeycomb, true to size along the strip
    q = [(half_w(y) * s_(y), y) for s_, y in ((sh_in, a), (sh_out, a), (sh_out, b), (sh_in, b))]
    look_face(Q, [st.lift(p, -.010)[0] for p in q], "LampMesh", (0, 0, 1), False, ATLAS.mesh_uv([(p[1], p[0]) for p in q]))
fit.absorb(P, Q)
fit.absorb(P, fit.mirror(Part, Q))
follow(P, PT)
P.build("body_panel_boot", body)
GL.build("body_panel_boot_glass", body, lambda p: (p.x, p.y))

# ---- doors with their glass -----------------------------------------------------------------------------------------------
DQ, DG = Part(), Part()
st = seat(left(ZONES["doorglass_L"]), FLANK)
lo_, up_ = lambda y: S.BELT(y).z, lambda y: S.ROOF(y).z
low = [(y, lo_(y) + .027) for y in (-.660, -.45, -.25, -.05, .06, .13, .185)]
upp = [(.150, up_(.150) - .060), (.0, up_(0) - .052), (-.15, up_(-.15) - .050), (-.30, up_(-.30) - .056), (-.42, up_(-.42) - .070), (-.54, up_(-.54) - .088)]
L = ccw(st, soft(low + upp, [.010, .3, .3, .3, .2, .1, .012, .012, .2, .2, .2, .2, .1], .06))
drawn(st, DQ, L, "Gloss", .007, inside="Interior")
st.bead(DQ, L, .008, .0016, "Trim")
st.ladder(DG, st.inset(L, .005), 12, 4, "Glass", lambda q, e, x, f: -.0014, exact=True)
for s, m in SIDES:
    sx = 1 if s == "L" else -1
    P = Part()
    with skin.holes(ZONES["doorglass_" + s]):
        PD = skin.skin_part(P, ZONES["door_" + s], lambda fi: "Gloss" if F[fi][1] == "side" else "CarPaint", back="Interior", wall_mat="LampDark")
    q = Part()
    fit.absorb(q, DQ)
    g = Geo()                                                      # the round side marker
    p_, n_ = on_side(-.838, .425)
    g.lathe([(-.004, .0135), (.0025, .0130), (.0035, .0105)], "Trim", p_, n_, 14)
    g.lathe([(.0025, .0112), (.0050, .008), (.0058, 0)], "LensAmber", p_, n_, 12)
    q.geo(g)
    if s == "L":
        g = Geo()
        g.lathe([(.0050, .0116), (.0078, .0082), (.0088, 0)], "LampShell", p_, n_, 12)
        RIGP["TurnSide"].geo(g)
    if s == "L":                                                   # the air slot behind the wheel runs on down into the door's dish
        SLOT = Part()

        def on_grid(r, c):
            """A point of the door's skin between its grid's rows and columns, a little out."""
            r0, c0 = min(int(r), LAST - 1), int(c)
            a, b = G[r0][c0].lerp(G[r0][c0 + 1], c - c0), G[r0 + 1][c0].lerp(G[r0 + 1][c0 + 1], c - c0)
            n = (G[r0][c0 + 1] - G[r0][c0]).cross(G[r0 + 1][c0] - G[r0][c0]).normalized()
            return a.lerp(b, r - r0) + (n if n.x > 0 else -n) * .0040
        way_ = [(16.0, .06, .22), (15.0, .06, .36), (13.0, .06, .46), (11.0, .06, .52), (9.0, .10, .60), (8.0, .16, .74), (7.0, .28, .92), (6.4, .42, .99), (6.0, .60, .99), (5.75, .82, .95)]
        run_ = [tuple(lerp(u, v, f) for u, v in zip(a2, b2)) for a2, b2 in zip(way_, way_[1:]) for f in (0, .25, .5, .75)] + [way_[-1]]
        for (r2, a2, b2), (r3, a3, b3) in zip(run_, run_[1:]):
            q4 = [on_grid(r2, VE + a2), on_grid(r2, VE + b2), on_grid(r3, VE + b3), on_grid(r3, VE + a3)]
            look_face(SLOT, q4, "LampDark", (1, .4, .3))
    fit.absorb(q, SLOT)
    fit.absorb(P, m(q))
    follow(P, PD)
    g = Geo()                                                      # the door's card inside
    lo, hi = sorted((sx * .745, sx * .700))
    g.rbox((lo, -.62, .430), (hi, .10, .560), "Seat", .02, 1)
    P.geo(g)
    P.build("body_panel_door_" + s, body)
    m(DG).build("body_panel_door_%s_glass" % s, body, lambda p: (p.y, p.z))

# mirrors: a painted shell on a long black arm from the windscreen's foot
g = Geo()
c0 = Vector((.978, 0, .925))
rows = []
for y, k in ((-.772, .30), (-.765, .52), (-.745, .75), (-.712, .92), (-.665, 1.0), (-.606, 1.0), (-.598, .96)):
    rows.append([c0 + Vector((.080 * k * math.copysign(abs(math.cos(t)) ** .72, math.cos(t)) + .020 * (y + .66), y - .10 * .080 * k * math.cos(t), .056 * k * math.copysign(abs(math.sin(t)) ** .80, math.sin(t)))) for t in [2 * math.pi * i / 16 for i in range(16)]])
fs = g.grid(rows, "CarPaint", closed=True)
fs += g.poly(rows[-1], "Trim")
g.solid(fs)
g.shade(40)
g.poly(rows[0], "CarPaint", -BACK)
cm = sum(rows[-1], Vector()) / 16
g.poly([cm + (p - cm) * .90 + BACK * .003 for p in rows[-1]], "Mirror", BACK)
a_, n_ = on_side(-.735, .748)
arm = [Vector((a_.x - .012, -.735, .752)), Vector((.760, -.722, .784)), Vector((.850, -.702, .836)), Vector((.925, -.690, .884))]
g.sweep(arm, [(-.030, -.006), (.030, -.006), (.026, .007), (-.026, .007)], "Trim", up=(0, 0, 1))
cp.side_pair(g, "body_panel_mirror", body)

# ---- small parts on the body ---------------------------------------------------------------------------------------------------
d = Geo()
SG = cp.Surf(bpy.data.objects["body_glass_front"], body)
cp.wiper(d, SG, (.055, -1.262), (.330, -1.010), blade=.62)
Part().geo(d).build("body_details", body)
rig = cp.empty("LampRig", root)
for nm in RIGP:
    RIGP[nm].build(nm + "_L", rig)
    fit.mirror(Part, RIGP[nm]).build(nm + "_R", rig)
d = Geo()                                                          # four pipes: the garage changes them
EXS, EY, EZ, ER = (.752, .640, -.640, -.752), (2.050, 2.066), .328, .0485
for i, x in enumerate(EXS):
    y = EY[0 if abs(x) > .7 else 1]
    cp.exhaust_tip(d, (x, y, EZ), r=ER, length=.095, mat_name="Silver", N=20)
Part().geo(d).build("body_exhaust", body)
for i, x in enumerate(EXS):
    cp.exhaust_mouth(i + 1, (x, EY[0 if abs(x) > .7 else 1], EZ), ER, body)

# ---- cabin: two fixed shells against the engine's wall ----------------------------------------------------------------------------
it = Geo()
ZFL, YF, YB, X0, X1 = .190, -1.180, .520, .690, .730
Y_F1 = AXF + RF + .022
it.poly([(-X0, Y_F1, ZFL), (-.480, Y_F1, ZFL), (-.480, YF, ZFL), (.480, YF, ZFL), (.480, Y_F1, ZFL), (X0, Y_F1, ZFL), (X0, YB, ZFL), (-X0, YB, ZFL)], "Carpet", (0, 0, 1))
it.grid([[(x, YF, z) for x in (-.48, 0, .48)] for z in (ZFL, .690)], "Interior", (0, 1, 0))
for s in (1, -1):
    it.grid([[(s * .480, y, ZFL) for y in (YF, Y_F1)], [(s * .480, y, .690) for y in (YF, Y_F1)]], "Carpet", (-s, 0, 0))
    it.grid([[(s * x, Y_F1, ZFL) for x in (.480, X1)], [(s * x, Y_F1, .690) for x in (.480, X1)]], "Carpet", (0, 1, 0))
    it.grid([[(s * X0, y, ZFL) for y in (Y_F1, 0, YB)], [(s * X1, y, .400) for y in (Y_F1, 0, YB)]], "Seat", (-s, 0, 0))
    it.grid([[(s * X1, y, .400) for y in (.20, YB)], [(s * X1, y, .780) for y in (.20, YB)]], "Interior", (-s, 0, 0))
it.poly([(x, YB, z) for x, z in ((-X0, ZFL), (-X1, .40), (-X1, .78), (-.50, .955), (-.36, 1.010), (.36, 1.010), (.50, .955), (X1, .78), (X1, .40), (X0, ZFL))], "Interior", (0, -1, 0))
Z_D = .735
cp.dashboard(it, -1.040, -.600, Z_D, .620, .430, cluster_x=.35)
it.rbox((-.60, -.740, .500), (.12, -.588, .660), "Seat", .02, 1)
cp.steering_wheel(it, (.35, -.455, .665), tilt=22.0, r=.165, spokes=3, column=.16)
PADS = Part()
for s in (1, -1):
    cp.seat(it, s * .35, -.300, .330, w=.46, cushion=.44, back_h=.52, recline=32.0, bolster=.060)
    a = math.radians(32)
    up, fw = Vector((0, math.sin(a), math.cos(a))), Vector((0, -math.cos(a), math.sin(a)))
    b0 = Vector((s * .35, -.300 + .44 - .03, .300)) + fw * .012
    q = [b0 + Vector((x, 0, 0)) + up * u for x, u in ((-.145, .10), (.145, .10), (.145, .48), (-.145, .48))]
    look_face(PADS, q, "Trim", fw, False, [ATLAS.uv("corner", *w) for w in ((0, 0), (1, 0), (1, 1), (0, 1))])
    q = [Vector((s * .35 + x, y, .334 - (y + .300) * .085)) for x, y in ((-.150, -.270), (.150, -.270), (.150, .080), (-.150, .080))]
    look_face(PADS, q, "Trim", (0, 0, 1), False, [ATLAS.uv("corner", *w) for w in ((0, 0), (1, 0), (1, 1), (0, 1))])
it.rbox((-.080, -.62, ZFL), (.080, .48, .400), "Seat", .03)
it.rbox((-.050, -.42, .395), (.050, -.10, .450), "Gloss", .02, 1)       # the bridge with the gear buttons
for k, m_ in enumerate(("CapRed", "Silver", "Silver")):
    it.cyl((0, -.36 + .09 * k, .448), (0, -.36 + .09 * k, .456), .016, m_, 8)
cp.rearview_mirror(it, (0.0, -.500, 1.005))
it.to_object("body_interior", body)
PADS.build("body_interior_pads", body)

# ---- underside ------------------------------------------------------------------------------------------------------------
u_ = Geo()
zu = .185
tray(u_, G[0], AXF + RF, AXR - RR)
for ax, r_ in ((AXF, RF), (AXR, RR)):
    u_.poly([(-.50, ax - r_ - .01, zu), (.50, ax - r_ - .01, zu), (.50, ax + r_ + .09, zu), (-.50, ax + r_ + .09, zu)], "Underbody", (0, 0, -1))
u_.poly([(-.78, AXF - RF, .150), (.78, AXF - RF, .150), (.60, -2.06, .150), (.36, -2.25, .150), (-.36, -2.25, .150), (-.60, -2.06, .150)], "Underbody", DOWN)
u_.grid([[(x, y, z) for x in (-.85, .85)] for y, z in ((AXR + RR, .180), (1.93, .260))], "Underbody", DOWN)
u_.rbox((-.26, .70, .120), (.26, 1.45, .185), "Chassis", .03)
for s in (1, -1):                                                   # the sill's black foot
    pts = [(s * x, y) for x, y in ((.930, AXF + RF + .02), (.935, -.45), (.940, .20), (.945, AXR - RR - .02))]
    u_.grid([[(x, y, .138) for x, y in pts], [(x + s * .006, y, .108) for x, y in pts]], "Trim", (s, 0, 0), smooth=False)
    u_.grid([[(x + s * .006, y, .108) for x, y in pts], [(x - s * .10, y, .108) for x, y in pts]], "Underbody", DOWN, smooth=False)
    for ax in (AXF, AXR):
        if ax > 0:
            u_.cyl((s * .08, ax, .230), (s * .66, ax, WR), .024, "Chassis", 8)
        u_.cyl((s * .42, ax + .15, .185), (s * .64, ax, WR - .11), .022, "Chassis", 8)
        u_.cyl((s * .42, ax - .15, .185), (s * .64, ax, WR - .11), .022, "Chassis", 8)
    for x in EXS[:2]:
        u_.tube([(s * x * .92, 1.77, .350), (s * x, 1.83, .332), (s * x, 1.875, EZ)], .036, "Exhaust", 8)
Part().geo(u_).build("body_under", body)

# ---- wheels: five blades with a ridge, a big centre nut, red calipers -------------------------------------------------------------------
W_F, W_R, RIM = .250, .318, .252


def star(g, el):
    """Five blades that spring broad from the hub, narrow, and broaden into the rim; each folded along its middle, one flank wide and one steep."""
    X, n = Vector((1, 0, 0)), 5
    r0, r1, a0, a1, th = el["r0"], el["r1"], el["a0"], el["a1"], el["th"]
    K_ = [(0, .056, .046), (.16, .042, .037), (.38, .030, .028), (.62, .0225, .0215), (.84, .0185, .0190), (.95, .025, .027), (1.0, .038, .040)]   # share of the way, half widths
    for k in range(n):
        phi = 2 * math.pi * k / n + math.pi / 2
        er, et = Vector((0, math.cos(phi), math.sin(phi))), Vector((0, -math.sin(phi), math.cos(phi)))
        rings = []
        for f, wa, wb in K_:
            r, a = lerp(r0, r1, f), lerp(a0, a1, f ** 1.25)
            c = X * a + er * r
            rings.append([c - et * wa - X * th, c - et * wa - X * th * .42, c - et * .004, c + et * .004, c + et * wb - X * th * .55, c + et * wb - X * th])
        fs = g.grid(rings, "Rim", closed=False)
        fs += g.grid([[r_[5], r_[0]] for r_ in rings], "RimShade")
        g.solid(fs)


cw.FACE["star"] = star


def dial(w, dish):
    af = cw.flange_a(w)
    a0 = af - dish
    return dict(R=WR, W=w, rim_R=RIM, N=40, rim_mat="Rim", barrel_mat="RimShade", tyre=dict(grooves=0, bulge=.008), valve=False,
                disc=dict(r=.198, a=a0 - .072, th=.026), caliper=dict(mat="Caliper", span=34.0),
                face=[dict(kind="star", r0=.036, r1=RIM - .006, a0=a0, a1=af - .004, th=.034),
                      dict(kind="ring", prof=[(a0 - .040, .058), (a0 - .003, .058), (a0 + .002, .054), (a0 + .003, .040)], N=20),
                      dict(kind="cap", r=.034, a=a0 + .003, h=.026, mat="ChromeDark", shape="flat", N=12),
                      dict(kind="cap", r=.022, a=a0 + .027, h=.004, mat="Gloss", shape="flat", N=12)])


cw.add_wheels(root, dial(W_F, .040), dial(W_R, .062), .838, .824, AXF, AXR)
for o in root.children_recursive:                                  # the hat and the caliper's bolts to the atlas: one material less
    if o.type == 'MESH':
        for i, m in enumerate(o.data.materials):
            if m.name in ("RimShade", "RimDark"):
                o.data.materials[i] = cp.M["TrimGrey"]

cg.finish(root, rig, NAME, OUT, (WR, .285, RIM), (.35, Z_D + .022), interior=.5)
cg.save(OUT)
