"""
The mid-engined V12 wedge of the eighties (lamborghini-countach), built from nothing:

  blender -b --python gen_lamborghini_countach.py -- <out .blend>

lamborghini_countach_shell.py holds the outer skin; how it is cut, seated, checked and saved is cargrid.py's. This car's own: clear lamps
lying in the wings with the pop-up lids shut behind them, a slatted nose, doors cut through by a black air duct, boxes over the air
intakes, bolted wheel arches, a lid with two humps sunk between the spines, a big wing, gold wheels with five round holes. No badges.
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
import lamborghini_countach_shell as S
from caratlas import Atlas, KIND, RUBBER, TILES
from cargrid import Part, glow, picture, sheet, thin, lerp, sm
from carfit import soft, drawn
from lamborghini_countach_shell import CI, RI, NX, NK, NT, NR, NC, AXF, AXR, WR, ZC, RA, R_LIP

Geo = cp.Geo
NAME = "lamborghini-countach"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None
TX0, TX1, TZ0, TZ1 = .428, .846, .568, .690                        # the tail lamps: inner and outer end, foot and head
CUT_W, CUT_R, REV_T = .335, .675, .46                               # where the inner block ends, where the amber begins (shares of the length); red over white
T_CUT = .58                                               # the wing lamp is amber outside this share
TAN = (.36, .185, .078)


class Mine(Atlas):
    """This car's own pictures."""

    def _tail(self, s, t):
        """Three blocks, s from the car's middle outward: red over the clear reversing lamp, red, amber."""
        rib = self._prisms(s * 8, t * 2.4, 5)
        c = np.array((.56, .012, .014)) * rib[..., None]
        c = self._mix(c, np.array((.78, .205, .012)) * rib[..., None], self._step(s, CUT_R, .004))
        flute = .84 + .22 * np.cos(s * 2 * math.pi * 90)
        c = self._mix(c, np.array((.60, .60, .62)) * flute[..., None], (1 - self._step(s, CUT_W, .004)) * (1 - self._step(t, REV_T, .02)))
        dark = self._band(s, CUT_W - .012, CUT_W + .012, .004) + self._band(s, CUT_R - .012, CUT_R + .012, .004) + (1 - self._band(s, .010, .990, .004)) + (1 - self._band(t, .035, .965, .012))
        return self._mix(c, (.012, .010, .010), np.clip(dark, 0, 1))

    def _turn(self, s, t):
        """The wing's lamp, s outward, t to the rear: a bright fluted bowl its outer end amber."""
        fl = .78 + .28 * np.cos(s * 2 * math.pi * 40)
        d = np.maximum(np.abs(s - .5), np.abs(t - .5)) * 2
        c = np.array((.66, .68, .71)) * (fl * (1.10 - .50 * d))[..., None]
        k = self._band(s, T_CUT, .985, .012)
        c = self._mix(c, np.array((.72, .24, .035)) * fl[..., None], k * .85)
        return self._mix(c, (.10, .10, .11), 1 - self._band(s, .015, .985, .01) * self._band(t, .04, .96, .03))

    def _lamp(self, s, t):
        """A lamp's bowl behind pressed glass: upright flutes, a bright ring, the bulb."""
        x, y = (s - .5) * 2, (t - .5) * 2
        q = np.hypot(x, y)
        flute = .5 + .5 * np.cos(x * math.pi * 17)
        c = np.array((.60, .62, .65)) * ((.44 + .38 * flute) * (1.12 - .45 * np.clip(q, 0, 1.2)))[..., None]
        c = self._mix(c, (.88, .89, .90), np.clip(1 - np.abs(q - .52) / .10, 0, 1) * .45 * flute)
        return self._mix(c, (.16, .17, .19), np.clip(1 - q / .20, 0, 1))

    def _corner(self, s, t):
        """The seats' stitched leather squares."""
        a, b = (s * 5) % 1, (t * 5) % 1
        v = .72 + .34 * (np.sin(math.pi * a) * np.sin(math.pi * b)) ** .5
        c = np.array(TAN) * v[..., None]
        return self._mix(c, np.array(TAN) * .28, np.clip((1 - self._band(a, .05, .95, .04)) + (1 - self._band(b, .05, .95, .04)), 0, 1))


cp.reset()
ATLAS = Mine(NAME)
KIND.update({k: RUBBER for k in ("Seat", "Interior", "Carpet")})
x_, y_, w_, h_ = TILES["corner"]
ATLAS.alpha[y_:y_ + h_, x_:x_ + w_] = RUBBER
cg.materials(ATLAS, TrimGrey=((.030, .031, .033), 0.0, .70), Gloss=((.0065, .0065, .0075), 0.0, .2), BeamSteel=((.50, .52, .55), 0.0, .50),
             Seat=(TAN, 0.0, .70), Carpet=((.120, .060, .026), 0.0, .95), Interior=((.026, .024, .023), 0.0, .75), Rim=((.60, .43, .16), .5, .38))
hl.materials()
cp.mat("GlassTail", (.030, .032, .036), 0.0, .05, .10)
root = cp.empty(NAME)
K, DF, WT, DR, RE, EN, TC = (CI[k] for k in ("K", "DF", "WT", "DR", "RE", "EN", "TC"))
R_SI, R_ST, R_RC, R_WA, R_AR, R_FL, R_SH, LAST = (RI[k] for k in ("si", "st", "rc", "wa", "ar", "fl", "sh", "be"))

# ---- the whole skin, both sides ------------------------------------------------------------------------------------------
G = S.ring()
FT = S.ftop(G)
H = S.hood(G, FT)
T = S.top(G, FT, H)
W = S.side(G, FT, T)
skin = cg.Skin(S)
skin.ring = G
skin.add(G, "ring")
skin.add(FT, "ftop")                                               # row = ring column - K, column 0 at the bonnet .. NK at the crest
skin.add(H, "hood")
skin.add(T, "top")                                                 # row = ring column - DF, column 0 in the middle .. NT at the spine
skin.add(W, "side", DF)                                            # row 0 at the crest .. NK at the spine
I_FOLD, I_LID = 6, NT - 1                                          # the sunk lid's fold; its shut line
C_CUT = CI["BX"] + 2                                               # the engine's lid ends, the boot's begins
for r_ in (R_SI, R_ST, R_RC, R_WA):
    for a, b in ((0, CI["A0"]), (CI["A1"], CI["B0"]), (CI["B1"], NC - 1)):
        skin.sharpen(G[r_][a:b + 1])
skin.sharpen(G[R_FL][TC:])
skin.sharpen(G[LAST][:K + 1])
skin.sharpen(G[LAST][TC:])
for c in (K, TC, TC + NK, TC + NK + 3):
    skin.sharpen([G[r][c] for r in range(NR)])
skin.sharpen(H[-1])
skin.sharpen([FT[c - K][0] for c in range(CI["AX"], DF + 1)])
skin.sharpen(FT[-1])
skin.sharpen([r[NT] for r in T])
for c in (WT, RE, EN):
    skin.sharpen(T[c - DF])
skin.sharpen([T[c - DF][I_FOLD] for c in range(RE, TC + 1)])


# ---- which cell belongs to what -------------------------------------------------------------------------------------------
def zone(f):
    _v, tag, r, c, sx = f
    s = "_L" if sx > 0 else "_R"
    if tag == "ring":
        if R_WA <= r < R_SH and 3 <= c < NX + 6:
            return "mouth" + s
        if R_ST <= r < R_RC and c < NX + 4:
            return "slot" + s
        if c < K or r < R_WA and c < CI["A0"]:
            return "bumper_front"
        if CI["MD"] <= c < EN and R_AR <= r < R_SH:
            return "duct" + s
        if DF <= c < DR and r >= R_WA:
            return "door" + s
        if c >= TC and r >= R_FL and c < TC + NK + 5:
            return "taillamp" + s
        if c >= TC + NK + 3 and r < R_FL:
            return "valance"
        if c >= TC and r < R_FL or c >= CI["B1"] and r < R_AR:
            return "bumper_rear"
        return "body"
    if tag == "ftop":
        cc = r + K
        if 1 <= c < NK - 1:
            if CI["LA0"] <= cc < CI["LA1"]:
                return "wlamp" + s
            if CI["LA1"] <= cc < CI["PU1"]:
                return "popup" + s
        return "body"
    if tag == "hood":
        return "bonnet" if r + K < CI["A0"] else "body"
    if tag == "top":
        cc = r + DF
        if cc < WT:
            return "glass_front"
        if cc == RE and c < I_FOLD:
            return "glass_rear"
        if cc >= EN and c < I_LID:
            return "lid" if cc < C_CUT else "boot"
        return "body"
    if DF <= c < DR:
        return ("doorglass" if 1 <= r < NK - 1 and DF < c < CI["DP"] else "door") + s
    if 1 <= r < NK - 1 and CI["DQ"] <= c < EN:
        return "quarter" + s
    if 1 <= r < NK - 1 and EN <= c < EN + 2:
        return "intake" + s
    if 2 <= r < NK - 2 and C_CUT <= c < CI["B1"] + 2:
        return "louvre" + s
    return "body"


skin.close(zone)
V, F, ZONES = skin.V, skin.F, skin.zones
seat, left = skin.seat, skin.left
BACK, DOWN = Vector((0, 1, 0)), Vector((0, 0, -1))
BVH = BVHTree.FromPolygons([tuple(v) for v in V], [f[0] for f in F])
FRONTAL = skin.on_plane((1, 0, 0), (0, 0, 1))                       # nose and tail laid flat: x, z
FLANK = skin.on_plane((0, 1, 0), (0, 0, 1))                         # y, z
ROOFY = skin.on_plane((0, 1, 0), (-1, 0, 0))                        # the slope over the crest: y, -x
PLAN = skin.on_plane((1, 0, 0), (0, 1, 0))                          # x, y


def hit(at, way):
    p, n, _i, _d = BVH.ray_cast(Vector(at), Vector(way).normalized(), 6.0)
    return p, (n if n.dot(Vector(way)) < 0 else -n)


on_top = lambda x, y: hit((x, y, 3), (0, 0, -1))
on_side = lambda y, z: hit((3, y, z), (-1, 0, 0))
on_nose = lambda x, z: hit((x, -4, z), (0, 1, 0))
on_tail = lambda x, z: hit((x, 4, z), (0, -1, 0))


def look_face(part, ps, mat, look, smooth=False, tex=None):
    """A face that looks along 'look'; tex: its corners' places in the atlas."""
    n = (ps[2] - ps[0]).cross(ps[-1] - ps[1])
    if n.dot(Vector(look)) < 0:
        ps, tex = ps[::-1], tex and tex[::-1]
    part.face([part.vert(p) for p in ps], mat, None, smooth, tex)


def rect(part, x0, x1, z0, z1, y, mat, look, tile=None, st=(0, 1, 0, 1)):
    """An upright picture or plate across the car."""
    s0, s1, t0, t1 = st
    look_face(part, [Vector((x0, y, z0)), Vector((x1, y, z0)), Vector((x1, y, z1)), Vector((x0, y, z1))], mat, look, False,
              [ATLAS.uv(tile, a, b) for a, b in ((s0, t0), (s1, t0), (s1, t1), (s0, t1))] if tile else None)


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


# ---- body -----------------------------------------------------------------------------------------------------------------
B, INF, INR = Part(), Part(), Part()                               # the body, what lies under the front, under the rear
_bc, _bf, _br = Part(), Part(), Part()


def place_y(fi):
    return sum(V[v].y for v in F[fi][0]) / len(F[fi][0])


def back_home(fi):
    y = place_y(fi)
    return _bf if y < -1.06 else _br if y > .52 else _bc


OPEN = [fi for z in ("glass_front", "glass_rear", "quarter", "intake", "louvre", "taillamp", "duct") for s in ("", "_L", "_R") for fi in ZONES.get(z + s, [])]
with skin.holes(OPEN):
    POS = skin.skin_part(B, ZONES["body"], "CarPaint", flange=.018, wall_mat="LampDark", back=lambda fi: "Interior" if -1.06 < place_y(fi) < .52 else "CarPaint",
                         skip_back=lambda fi: F[fi][1] == "ring" and F[fi][2] < R_WA, back_to=back_home)
sink(B, 0, len(POS))
fit.absorb(B, _bc.coarse(.5))
fit.absorb(INF, _bf)
fit.absorb(INR, _br)
for s in ("_L", "_R"):                                             # the pots of the lamps in the wings
    skin.recess(B, ZONES["popup" + s] + ZONES["wlamp" + s], .060, "LampDark", "LampDark", push=DOWN)

# behind the gap between the door and the body: without it the sky shows through
post = [(G[r][DR], (G[r][DR + 1] - G[r][DR - 1]).normalized()) for r in range(R_WA, NR)] + [(W[r][DR - DF], (W[r][DR + 1 - DF] - W[r][DR - 1 - DF]).normalized()) for r in range(1, NK + 1)]
front_post = [(G[r][DF], (G[r][DF + 1] - G[r][DF - 1]).normalized()) for r in range(R_WA, NR)] + [(W[r][0], Vector((.2, 1, 0)).normalized()) for r in range(1, NK + 1)]
sill_post = [(G[R_WA][c], Vector((0, 0, 1))) for c in range(DF, DR + 1)]
for run in (post, front_post, sill_post):
    for sx in (1, -1):
        for out_ in (True, False):
            rows_ = []
            for i, (p, along_) in enumerate(run):
                a, b = run[max(0, i - 1)][0], run[min(len(run) - 1, i + 1)][0]
                n = along_.cross(b - a).normalized()
                n = n if n.dot(Vector((1, 0, .4))) > 0 else -n
                rows_.append([p + along_ * d - n * (.024 if out_ else .034) for d in (-.030, .030)])
            for a, b in zip(rows_, rows_[1:]):
                q = [Vector((sx * v.x, v.y, v.z)) for v in (a[0], a[1], b[1], b[0])]
                look_face(B, q, "LampDark" if out_ else "Interior", Vector((sx, 0, .4)) if out_ else Vector((-sx, 0, -.4)))

# ---- windows of the body ---------------------------------------------------------------------------------------------------
RIGP = {k: Part() for k in ("Headlight", "TurnFront", "TurnSide", "Brake", "TurnRear", "Reverse")}
GF, GR_, GQ = Part(), Part(), Part()
foot, head = T[0][0], T[WT - DF][0]
skin.window(ZONES["glass_front"], B, GF, skin.on_plane((1, 0, 0), head - foot), .011, .022, "CarPaint", .013, .0038, band=.020, n=14, rows=4)
skin.window(ZONES["glass_rear"], B, GR_, skin.on_plane((1, 0, 0), (0, 0, 1)), .014, .016, "CarPaint", .010, .003, band=.008, n=6, rows=2)
Q = Part()                                                         # what is built on the left and mirrored
st = seat(left(ZONES["quarter_L"]), ROOFY)
L = ccw(st, soft([(.302, -.822), (.462, -.822), (.462, -.520), (.302, -.520)], .012, .06))
drawn(st, Q, L, "CarPaint", .007, inside="Interior")
st.bead(Q, L, .011, .003, "Trim")
st.ladder(GQ, st.inset(L, .008), 4, 4, "Glass", lambda q, e, x, f: -.0016, exact=True)

# ---- the black slats behind the side window and the box over them -------------------------------------------------------------
st = seat(left(ZONES["intake_L"]), ROOFY)
y0, y1 = st.P[:, 0].min() + .004, st.P[:, 0].max() - .012
L = ccw(st, soft([(y0, -.826), (y1, -.826), (y1, -.516), (y0, -.516)], .008, .06))
drawn(st, Q, L, "CarPaint", .010)
st.ring(Q, [(L, -.009), (L, -.060)], "LampDark", smooth=False)
st.ladder(Q, L, 3, 3, "LampDark", lambda q, e, x, f: -.060, exact=True, close=False)
for k in range(7):                                                 # slats lying along the car, stepped up the slope
    x = lerp(.800, .545, k / 6)
    a, b = [st.lift((y, -x), .002)[0] for y in (y0 + .002, y1 - .002)], [st.lift((y, -(x - .034)), -.026)[0] for y in (y0 + .002, y1 - .002)]
    look_face(Q, [a[0], a[1], b[1], b[0]], "Trim", (.2, 0, 1))
    look_face(Q, [a[0], a[1], a[1] + Vector((-.004, 0, -.008)), a[0] + Vector((-.004, 0, -.008))], "Trim", (1, 0, 0))
g = Geo()
YB0, YB1 = .655, 1.112
SEC = [(.822, 0.0), (.806, .92), (.792, 1.0), (.560, 1.0), (.545, .92), (.530, 0.0)]   # across: x, share of the height
box = []
for y, hgt in ((YB0, .098), (.80, .083), (.95, .054), (1.06, .022), (YB1, .0015)):
    k = (y - YB0) / (YB1 - YB0)
    row = []
    for i, (x, f) in enumerate(SEC):
        x = x - .012 * k * (1 if x > .7 else -1)
        p, n = on_top(x, y + (.020 if f else 0) * (1 - k))
        row.append(p + n * (hgt * f - (.007 if f == 0 else 0)))
    box.append(row)
g.grid(box, "CarPaint", (.4, .2, 1))
rim_ = [p + BACK * .012 - Vector((0, 0, .008 if 0 < i < 5 else 0)) for i, p in enumerate(box[0])]
mid = sum(rim_, Vector()) / 6
inn = [mid + (p - mid) * .95 for p in rim_]
g.grid([box[0], [p.lerp(q, .6) for p, q in zip(box[0], inn)]], "CarPaint", (0, -1, 0), smooth=False)
g.shade(28)
Q.geo(g)
look_face(Q, [inn[0], inn[1], inn[4], inn[5]], "LampDark", (0, -1, 0))
for k in range(1, 6):                                              # slats in its mouth
    a, b = inn[0].lerp(inn[1], k / 6), inn[5].lerp(inn[4], k / 6)
    look_face(Q, [a + Vector((0, -.010, 0)), b + Vector((0, -.010, 0)), b + Vector((0, -.004, .010)), a + Vector((0, -.004, .010))], "Trim", (0, -1, .3))

# ---- the black louvres over the rear wheels -----------------------------------------------------------------------------------
st = seat(left(ZONES["louvre_L"]), ROOFY)
L, tags = st.rounded(.004, .010)
st.opening(Q, L, tags, "CarPaint", depth=.008)
st.ring(Q, [(L, -.001), (st.inset(L, .008), .0015), (st.inset(L, .010), -.030)], "Trim", smooth=False)
st.ladder(Q, st.inset(L, .008), 4, 2, "LampDark", lambda q, e, x, f: -.030, exact=True, close=False)
y0, y1 = L[:, 0].min() + .012, L[:, 0].max() - .012
x0, x1 = -L[:, 1].max() + .010, -L[:, 1].min() - .010
for k in range(9):
    ya, yb = lerp(y0, y1, k / 9), lerp(y0, y1, (k + .74) / 9)
    q = [st.lift((ya, -x), -.016)[0] for x in (x0, x1)] + [st.lift((yb, -x), .0060)[0] for x in (x1, x0)]
    look_face(Q, q, "TrimGrey", (0, 0, 1))
    look_face(Q, [q[2], q[3], q[3] + Vector((0, -.003, -.008)), q[2] + Vector((0, -.003, -.008))], "Trim", (0, 1, 0))

# ---- tail lamps: three blocks in a black tray ----------------------------------------------------------------------------------
st = seat(left(ZONES["taillamp_L"]), FRONTAL)
L = ccw(st, soft([(TX0 - .008, TZ0 - .008), (TX1 + .006, TZ0 - .004), (TX1 + .006, TZ1 + .006), (TX0 - .008, TZ1 + .010)], .010, .05))
drawn(st, Q, L, "CarPaint", .010)
N = st.inset(L, .0060)
st.ring(Q, [(L, -.009), (st.inset(L, .0005), -.0200), (N, -.0200), (N, -.0110)], ["LampDark", "LampDark", "LampDark"], smooth=False)
place = lambda q: ATLAS.uv("tail", min(1, max(0, (q[0] - TX0) / (TX1 - TX0))), min(1, max(0, (q[1] - TZ0) / (TZ1 - TZ0))))
flat_ = lambda up: (lambda q, e, x, f: -.0140 + .0040 * sm(e / .008) + up)
st.ladder(Q, N, 8, [0, .1, .5, .9, 1], "Trim", flat_(0), face_uv=lambda qs: [place(q) for q in qs])
GT = Part()
st.ladder(GT, N, 5, [0, .1, .9, 1], "GlassTail", flat_(.0030))
xw, xr = (lerp(N[:, 0].min(), N[:, 0].max(), k) for k in (CUT_W, CUT_R))
lit = lambda part, keep: st.ladder(part, N, 9, [0, .1, REV_T, .9, 1], "LampShell", flat_(.0055), stops=(xw - .005, xw + .005, xr - .005, xr + .005), keep=keep)
lit(RIGP["TurnRear"], lambda x, f: x > xr + .005)
lit(RIGP["Brake"], lambda x, f: xw + .005 < x < xr - .005 or x < xw - .005 and f > REV_T)
lit(RIGP["Reverse"], lambda x, f: x < xw - .005 and f < REV_T)
fl_ = Part()                                                       # the tray from behind
st.ladder(fl_, L, 4, 1, "PanelCavity", lambda q, e, x, f: -.026, close=False)
for f_ in fl_.f:
    f_.reverse()
fit.absorb(INR, fl_)
fit.absorb(INR, fit.mirror(Part, fl_))

# ---- the duct pressed into the flank: it runs from the door into the body, so it is built whole and cut at the gap ---------------
st = seat(left(ZONES["duct_L"]), FLANK)
TIP = -.037
pts = [(TIP, .629), (.180, .566), (.400, .534), (.470, .533), (.484, .580), (.484, .700), (.468, .727), (.320, .724), (.170, .692), (.060, .660), (TIP, .640)]
L = ccw(st, soft(pts, [.003, .2, .2, .012, .05, .05, .014, .3, .3, .3, .003], .035))
DU = Part()
drawn(st, DU, L, "CarPaint", .003)
deep = lambda q: -.003 - .072 * min(1.0, max(0.0, (q[0] - TIP) / .46)) ** 1.1
st.ring(DU, [(L, -.003), (st.inset(L, .0015), deep)], "Trim", smooth=False)
st.ladder(DU, st.inset(L, .0015), 12, 2, "Trim", lambda q, e, x, f: deep(q), exact=True, close=False)
seam = sorted((G[r][DR].z, G[r][DR].y) for r in range(R_WA, NR))
Y_DR = lambda z: float(np.interp(z, [a for a, _b in seam], [b for _a, b in seam]))


def cut(P, way, g=.0036):
    """P's part before (way -1) or behind (+1) the door's rear edge, its cut edge turned in."""
    out = Part()
    side_ = lambda p: way * (p.y - Y_DR(p.z)) - g
    for f, n, m, s in zip(P.f, P.n, P.mat, P.smooth):
        q = [(P.v[i], n[k] if n else None, side_(P.v[i])) for k, i in enumerate(f)]
        r = []
        for a, b in zip(q, q[1:] + q[:1]):
            if a[2] >= 0:
                r.append(a)
            if (a[2] >= 0) != (b[2] >= 0):
                t = a[2] / (a[2] - b[2])
                r.append((a[0].lerp(b[0], t), a[1].lerp(b[1], t).normalized() if n else None, 0.0))
        r = [a for i, a in enumerate(r) if (a[0] - r[i - 1][0]).length > 1e-6]
        if len(r) < 3:
            continue
        ix = [out.vert(a[0]) for a in r]
        for k in (range(1, len(r) - 1) if len(r) > 4 else (None,)):
            pick = list(range(len(r))) if k is None else [0, k, k + 1]
            out.face([ix[i] for i in pick], m, [r[i][1] for i in pick] if n else None, s)
        if m == "CarPaint":
            for a, b in zip(r, r[1:] + r[:1]):
                if abs(a[2]) < 1e-7 and abs(b[2]) < 1e-7:
                    look_face(out, [a[0], b[0], b[0] - Vector((.014, 0, 0)), a[0] - Vector((.014, 0, 0))], "LampDark", (0, -way, 0))
    return out


def meet(part, pos):
    """The cut strip's two corners at the door's edge go where the panel's corners are."""
    for r in (R_AR, R_SH):
        t_ = pos[skin.vid(G[r][DR])][0]
        for i, p in enumerate(part.v):
            if (p - t_).length < .006:
                part.v[i] = t_.copy()


DUCT_DOOR, DUCT_BODY = cut(DU, -1), cut(DU, 1)
meet(DUCT_BODY, POS)
fit.absorb(Q, DUCT_BODY)
g = Geo()                                                          # the side indicator
p, n = on_side(-1.770, .462)
u_ = (BACK - n * n.y).normalized()
g.slab(p + n * .002, u_, n.cross(u_), (.034, .0135, .005), "Trim", .002, 1)
g.slab(p + n * .006, u_, n.cross(u_), (.030, .0100, .005), "LensAmber", .003, 1)
Q.geo(g)
g = Geo()
g.slab(p + n * .0085, u_, n.cross(u_), (.0295, .0095, .005), "LampShell", .003, 1)
RIGP["TurnSide"].geo(g)
fit.absorb(B, Q)
fit.absorb(B, fit.mirror(Part, Q))


def follow(part, pos):
    """A panel's corner where a gap meets an opening is drawn in by the gap; the opening's strip was built to the skin's own corner: it follows."""
    key = lambda p: (round(p.x, 5), round(p.y, 5), round(p.z, 5))
    to = {key(V[v]): p for v, (p, _n, d) in pos.items() if d.length > 1e-9}
    for i, p in enumerate(part.v):
        if key(p) in to:
            part.v[i] = to[key(p)].copy()


follow(B, POS)

# ---- wheel openings: the skin's edge turned in, the wheel's house, the bolted arches ----------------------------------------------
XW = .520
LIP_F, LIP_R = Part(), Part()
for ax, c0, cm, c1, row in S.ARCH:
    r1 = RI[row]
    edge = [G[r][c0] for r in range(0, r1 + 1)] + [G[r1][c] for c in range(c0 + 1, c1)] + [G[r][c1] for r in range(r1, -1, -1)]
    for sx in (1, -1):
        m = [Vector((sx * p.x, p.y, p.z)) for p in edge]
        m1 = [Vector((sx * (p.x - .022), p.y, p.z)) for p in edge]
        m2 = [Vector((sx * XW, ax + (p.y - ax) * 1.02, ZC + (p.z - ZC) * 1.02)) for p in edge]
        for i in range(len(edge) - 1):
            own = LIP_F if ax < 0 and i < r1 else LIP_R if ax > 0 and i >= len(edge) - 1 - r1 else B
            c_ = (m[i] + m[i + 1]) / 2
            look = Vector((0, ax - c_.y, ZC - c_.z))
            look = look if look.length > 1e-3 else Vector((0, ax - c_.y, 0))
            look_face(own, [m[i], m[i + 1], m1[i + 1], m1[i]], "CarPaint", look)
            look_face(B, [m1[i], m1[i + 1], m2[i + 1], m2[i]], "LampDark", look, True)
            I_ = INF if ax < 0 else INR
            look_face(I_, [m1[i], m1[i + 1], m2[i + 1], m2[i]], "Underbody", -look)
            for J_, w_, m_ in ((B, 1, "LampDark"), (I_, -1, "Underbody")):
                tri = [m2[i], m2[i + 1], Vector((sx * XW, ax, ZC - .06))]
                if (tri[1] - tri[0]).cross(tri[2] - tri[0]).length > 1e-9:
                    look_face(J_, tri, m_, (sx * w_, 0, 0))
FLARE = {}


def skin_x(y, z):
    """The flank's half width; the drawn surface where the wheel's opening leaves none."""
    p = BVH.ray_cast(Vector((3, y, z)), Vector((-1, 0, 0)), 2.4)[0]
    return p.x if p is not None else S.flank(y, z)


def flare(ax, xo, ro, t0, t1, band=.030, bolts=0):
    """A bolted arch round the left wheel at ax: half width xo, outer radius ro, from angle t0 over the top to t1, a flat band, a slope to the wing."""
    n_ = 26
    rows = []
    for i in range(n_ + 1):
        t = math.radians(lerp(t0, t1, i / n_))
        cy, sz = math.cos(t), math.sin(t)
        e = max(0.0, 1 - min(i, n_ - i) / 5)                         # the ends come down onto the sill and the chin
        at = lambda r: (ax + cy * r, ZC + sz * r)
        (ya, za), (yb, zb), (yc, zc) = at(R_LIP), at(R_LIP + band), at(ro)
        o = skin_x(yc, max(zc, .360))
        o2 = skin_x(at(RA + .004)[0], max(at(RA + .004)[1], .360))
        rows.append([Vector((o2 - .050, ya, za)), Vector((xo - .004, ya, za)), Vector((xo, ax + cy * (R_LIP + .004), ZC + sz * (R_LIP + .004))),
                     Vector((xo - .003, yb, zb)), Vector((lerp(xo, o, .60), ax + cy * lerp(R_LIP + band, ro, .62), ZC + sz * lerp(R_LIP + band, ro, .62))), Vector((o + .0015, yc, zc)), Vector((o - .012, yc, zc))])
    g = Geo()
    for k in range(6):
        for a, b in zip(rows, rows[1:]):
            c_ = (a[k] + b[k + 1]) / 2
            rad = Vector((0, c_.y - ax, c_.z - ZC)).normalized()
            g.grid([[a[k], a[k + 1]], [b[k], b[k + 1]]], "CarPaint", -rad if k == 0 else rad if k == 5 else Vector((1, 0, 0)) + rad * .6)
    for r in (rows[0], rows[-1]):
        g.poly([Vector(p) for p in r[1:-1]] + [Vector((r[-2].x - .01, r[1].y, r[1].z))], "CarPaint", (0, 0, -1))
    bmesh.ops.remove_doubles(g.bm, verts=g.bm.verts[:], dist=1e-5)
    g.shade(32)
    for k in range(bolts):                                         # screw heads along its outer edge
        r_ = rows[2 + round((n_ - 4) * k / (bolts - 1))]
        p_ = r_[4].lerp(r_[5], .55)
        n__ = (r_[5] - r_[4]).cross(Vector((0, -(p_.z - ZC), p_.y - ax))).normalized()
        n__ = n__ if n__.x > 0 else -n__
        g.lathe([(-.002, .0085), (.0025, .0075), (.0035, 0)], "BeamSteel", p_, n__, 8)
    foot_ = Geo()                                                  # under its ends the sill and the chin go on to the wheel's edge
    for y0, y1, s_ in ((ax - R_LIP, ax - RA - .001, -1), (ax + R_LIP, ax + RA + .001, 1)):
        if ax > 0 and s_ > 0:
            continue
        run = [G[r][next(a for a in S.ARCH if a[0] == ax)[1 if s_ < 0 else 3]] for r in range(0, R_WA + 1)][::-1]
        zs_, xx = [p.z for p in run], [p.x + .0015 for p in run]
        zs_[0] = .356
        foot_.grid([[Vector((x, y0, z)), Vector((x, y1, z))] for x, z in zip(xx, zs_)], "CarPaint", (1, 0, .1))
        foot_.grid([[Vector((x, y0, z)), Vector((x - .16, y0, z))] for x, z in zip(xx, zs_)], "CarPaint", (0, -s_, 0), smooth=False)
        foot_.grid([[Vector((xx[-1], y, zs_[-1])), Vector((xx[-1] - .16, y, zs_[-1]))] for y in (y0, y1)], "CarPaint", (0, 0, -1), smooth=False)
    foot_.shade(30)
    return Part().geo(g).geo(foot_)


for nm, ax, xo, ro, t0, t1 in (("front", AXF, .946, .424, 180 - 8, 7), ("rear", AXR, 1.000, .468, 180 - 7, -4)):
    FLARE[nm] = flare(ax, xo, ro, t0, t1)


# ---- what is only seen with parts gone: plain shapes, the detail drawn in the atlas ---------------------------------------
Z_BAY = .270
g = Geo()
for sx in (1, -1):                                                 # the front hold's sides under the bonnet's edge
    rows = []
    for c in range(K, CI["A0"] + 1):
        e = FT[c - K][0]
        rows.append([Vector((sx * (e.x + .010), e.y + .012, e.z - .016)), Vector((sx * (e.x - .014), e.y + .014, e.z - .022)), Vector((sx * (e.x - .024), e.y + .016, max(Z_BAY, e.z - .20)))])
    sheet(g, rows, "CarPaint", lambda c, sx=sx: Vector((-sx, 0, .6)))
g.poly([(-.44, -2.12, Z_BAY), (.44, -2.12, Z_BAY), (.34, -1.36, Z_BAY), (-.34, -1.36, Z_BAY)], "Underbody", (0, 0, 1))
sheet(g, [[Vector((x, -1.372, z)) for x in (-.36, 0, .36)] for z in (S.bonnet(0, -1.38) - .020, Z_BAY)], "CarPaint", (0, -1, 0), other="Interior")
sheet(g, [[Vector((x, -2.085, z)) for x in np.linspace(-.62, .62, 7)] for z in (.225, .325)], "CarPaint", (0, -1, 0))
for y, z, m_ in ((-2.110, .300, "BeamSteel"),):
    g.box((-.600, y, z - .030), (.600, y + .020, z + .030), m_)
g.torus((0, -1.640, .395), Vector((0, .30, 1)), .205, .055, "Rubber", 20, 8)
g.lathe([(.026, .146), (.008, .134), (.006, .060), (.022, .050), (.022, 0)], "BeamSteel", (0, -1.640, .395), Vector((0, .30, 1)), 16)
g.box((.215, -1.930, Z_BAY), (.360, -1.840, .400), "Battery")
g.cyl((-.280, -1.880, Z_BAY), (-.280, -1.880, .410), .050, "EnginePlastic", 10)
for s in (1, -1):
    lo, hi = sorted((s * .470, s * .540))
    g.box((lo, -2.060, .240), (hi, AXF - RA - .02, .320), "CarPaint")
INF.geo(g)

Z_TUB = .420
g = Geo()
for sx in (1, -1):
    rows = []
    for c in thin(range(EN, TC + 1), 9):
        e = T[c - DF][I_LID]
        rows.append([Vector((sx * (e.x + .004), min(e.y, 1.925), e.z - .016)), Vector((sx * (e.x - .016), min(e.y, 1.915), e.z - .024)), Vector((sx * .430, min(e.y, 1.90), e.z - .090)), Vector((sx * .430, min(e.y, 1.90), Z_TUB))])
    sheet(g, rows, "CarPaint", lambda c, sx=sx: Vector((-sx, 0, .6)))
xs = np.linspace(-.44, .44, 7)
sheet(g, [[Vector((x, 1.925, .700)) for x in xs], [Vector((x, 1.900, .690)) for x in xs], [Vector((x, 1.890, Z_TUB)) for x in xs]], "CarPaint", (0, -1, .4), other="PanelCavity")
g.poly([(-.43, .50, Z_TUB), (.43, .50, Z_TUB), (.43, 1.89, Z_TUB), (-.43, 1.89, Z_TUB)], "EngineBay", (0, 0, 1))
sheet(g, [[Vector((x, .500, z)) for x in (-.43, 0, .43)] for z in (Z_TUB, .860)], "PanelCavity", (0, 1, 0))
sheet(g, [[Vector((x, 1.440, z)) for x in (-.42, 0, .42)] for z in (Z_TUB, .775)], "CarPaint", (0, 1, 0))
g.box((-.215, .600, Z_TUB), (.215, 1.340, .600), "EngineBlock")
for s in (1, -1):                                                  # the V12: two banks, red covers, six twin carburettors between and beside them
    a, b = sorted((s * .115, s * .235))
    g.box((a, .620, .595), (b, 1.320, .690), "EngineBlock")
    g.box((a + .008, .630, .690), (b - .008, 1.310, .726), "EngineCoverRed")
    for k in range(6):
        y = .690 + .114 * k
        g.cyl((s * .058, y, .600), (s * .058, y, .752), .024, "EngineBright", 8, r1=.031)
        g.tube([(s * .235, y, .640), (s * .300, y + .02, .600), (s * .320, y + .05, .470)], .017, "EngineHeader", 5)
g.box((-.390, 1.520, Z_TUB), (.390, 1.860, .600), "Interior")
sheet(g, [[Vector((x, 1.870, z)) for x in np.linspace(-.80, .80, 7)] for z in (.330, .540)], "CarPaint", (0, 1, 0))
g.cyl((-.400, 1.720, .400), (.400, 1.720, .400), .085, "Exhaust", 14)
INR.geo(g)

body = B.build("body", root)
GF.build("body_glass_front", body, lambda p: (p.x, p.z * 1.4))
GR_.build("body_glass_rear", body, lambda p: (p.x, p.z))
GQ.build("body_glass_L2", body, lambda p: (p.y, p.z))
fit.mirror(Part, GQ).build("body_glass_R2", body, lambda p: (p.y, p.z))
for s, m in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m(GT).build("body_glass_tail_" + s, body, lambda p: (p.x, p.z))
    for nm in FLARE:
        m(FLARE[nm]).build("body_fender_%s_%s" % (nm, s), body)
INF.build("body_inner_front", body)
INR.build("body_inner_rear", body)

# ---- panels: bonnet -----------------------------------------------------------------------------------------------------------
P = skin.panel(ZONES["bonnet"], "CarPaint", wall_mat="LampDark")
P.build("body_panel_bonnet", body)
cp.PROTECT.append("body_panel_bonnet")

# front panel: on each side a rectangular lamp and a slatted grille in one opening; the chin with its two ducts
MX0, MX1, MZ0, MZ1, X_DIV = .262, .664, .2500, .3230, .366
P, GR = Part(), Part()
with skin.holes([fi for z in ("mouth_L", "mouth_R", "slot_L", "slot_R") for fi in ZONES[z]]):
    PF = skin.skin_part(P, ZONES["bumper_front"], "CarPaint", back="PanelCavity", flange=.010, wall_mat="LampDark")
sink(P, 0, len(PF))
H1 = Part()
st = seat(left(ZONES["mouth_L"]), FRONTAL)
L = ccw(st, soft([(MX0, MZ0), (MX1 + .004, MZ0), (MX1 - .002, MZ1), (MX0, MZ1)], .006, .05))
drawn(st, H1, L, "CarPaint", .016)
st.ring(H1, [(L, -.015), (L, -.060)], "LampDark", smooth=False)
yn = lambda x, z: st.lift((x, z))[0].y
GRL = Part()                                                       # the left grille
st.ladder(GRL, st.inset(L, -.004), 6, 1, "LampDark", lambda q, e, x, f: -.048, close=False, exact=True)
g = Geo()
for k in range(5):
    z = lerp(MZ0 + .008, MZ1 - .008, k / 4)
    pts = [Vector((x, yn(x, z) + .010, z)) for x in np.linspace(X_DIV + .006, MX1 - .004, 5)]
    for a, b in zip(pts, pts[1:]):
        g.bar(a, b, .014, .0045, "TrimGrey", (0, .3, 1))
for x in (X_DIV + .010, .515, MX1 - .008):
    g.box((x - .002, yn(x, .287) + .012, MZ0 + .001), (x + .002, yn(x, .287) + .030, MZ1 - .001), "TrimGrey")
GRL.geo(g)
fit.absorb(GR, GRL)
fit.absorb(GR, fit.mirror(Part, GRL))
g = Geo()                                                          # the lamp: a box with a frame, a fluted bowl, a clear pane
lx0, lx1, lz0, lz1 = MX0 + .003, X_DIV - .003, MZ0 + .003, MZ1 - .003
yl = yn(.31, .287) + .006
g.box((lx0, yl + .006, lz0), (lx1, yl + .046, lz1), "Trim")
for a, b in (((lx0, lz0), (lx1, lz0 + .005)), ((lx0, lz1 - .005), (lx1, lz1)), ((lx0, lz0), (lx0 + .005, lz1)), ((lx1 - .005, lz0), (lx1, lz1))):
    g.box((a[0], yl - .002, a[1]), (b[0], yl + .008, b[1]), "Trim")
H1.geo(g)
ins = (lx0 + .005, lx1 - .005, lz0 + .005, lz1 - .005)
rect(H1, *ins, yl + .0045, "Trim", (0, -1, 0), "lamp", (.22, .78, .12, .88))
LG = Part()
rect(LG, *ins, yl + .0010, "GlassLamp", (0, -1, 0))
rect(RIGP["Headlight"], *ins, yl - .0025, "LampShell", (0, -1, 0))
st = seat(left(ZONES["slot_L"]), FRONTAL)
zb, zt = st.P[:, 1].min(), st.P[:, 1].max()
L = ccw(st, soft([(.090, zb + .006), (.540, zb + .006), (.510, zt - .003), (.090, zt - .003)], .004, .05))
drawn(st, H1, L, "CarPaint", .006)
st.ring(H1, [(L, -.005), (L, -.040)], "LampDark", smooth=False)
st.ladder(H1, st.inset(L, -.006), 6, 1, "LampDark", lambda q, e, x, f: -.036, close=False, exact=True)
for a, b in (((-2.000, .165), (-2.000, .335)), ((-2.085, .160), (-2.000, .165))):      # dark behind the whole nose panel
    look_face(H1, [Vector((0, a[0], a[1])), Vector((.690, a[0], a[1])), Vector((.690, b[0], b[1])), Vector((0, b[0], b[1]))], "LampDark", (0, -1, .5))
g = Geo()
for x in (.205, .320, .435):
    a, b = st.lift((x, zb + .006), -.002)[0], st.lift((x, zt - .003), -.002)[0]
    g.bar(a, b, .008, .030, "CarPaint", (1, 0, 0))
H1.geo(g)
for q in (H1, fit.mirror(Part, H1), LIP_F):
    fit.absorb(P, q)
follow(P, PF)
g = Geo()
tray(g, G[0], -2.12, AXF - RA)
P.geo(g)
P.build("body_panel_bumper_front", body)
GR.build("body_panel_grille", body)
LAMP_GLASS = LG

# the clear lamp in the wing and the pop-up lid behind it, shut: a side comes off together
def lid():
    """The left pop-up lamp's lid as it lies in the wing."""
    P_ = Part()
    skin.skin_part(P_, ZONES["popup_L"], "CarPaint", gap=.0030, wall_mat="LampDark", back="PanelCavity")
    return P_


Q, L_ = Part(), Part()
st = seat(left(ZONES["wlamp_L"]), PLAN)
L, tags = st.rounded(.0045, .009)
st.opening(Q, L, tags, "CarPaint", depth=.010)
st.bead(Q, L, .0065, .0014, "Trim", sink=.004)
N = st.inset(L, .0055)
st.wall(Q, L, DOWN, [(.0060, .002), (.0140, .034)], "LampBezel")
st.ladder(Q, st.inset(L, .0138), 8, 2, "Trim", lambda q, e, x, f: .034, go=DOWN, close=False, uv=lambda a, f: ATLAS.uv("turn", a, f))
level = lambda q, e, x, f, up=0.0: -.0012 + .0030 * sm(e / .012) + up
st.ladder(L_, N, 8, [0, .12, .88, 1], "GlassLamp", level)
xc = lerp(N[:, 0].min(), N[:, 0].max(), T_CUT)
rows_ = [0, .12, .88, 1]
st.ladder(RIGP["TurnFront"], N, 8, rows_, "LampShell", glow(level), stops=(xc - .004, xc + .004), keep=lambda x, f: x > xc + .004)
st.ladder(RIGP["Headlight"], N, 8, rows_, "LampShell", glow(level), stops=(xc - .004, xc + .004), keep=lambda x, f: x < xc - .004)
follow(Q, skin.shrink(ZONES["popup_L"] + ZONES["wlamp_L"], .0030)[0])
bk = Part()
st.ladder(bk, L, 4, 1, "PanelCavity", lambda q, e, x, f: .040, go=DOWN, close=False)
for f_ in bk.f:
    f_.reverse()
fit.absorb(Q, bk)
WING_LAMP = Q
Q = lid()
fit.absorb(Q, WING_LAMP)
for s, m in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m(Q).build("body_panel_headlamp_" + s, body)
    m(L_).build("body_panel_headlamp_%s_glass" % s, body, lambda p: (p.x, p.y))
    m(LAMP_GLASS).build("body_panel_bumper_front_glass_" + s, body, lambda p: (p.x, p.z))

# the lower tail: it slants forward under the crease; its black middle with the plate's place, the perforated sheet and the pipes
P = Part()
with skin.holes(ZONES["valance"]):
    PR = skin.skin_part(P, ZONES["bumper_rear"], "CarPaint", back="PanelCavity", wall_mat="LampDark", flange=.010)
sink(P, 0, len(PR))
skin.recess(P, ZONES["valance"], .085, "LampDark", "LampDark", push=-BACK, behind="PanelCavity")
g = Geo()
g.box((-.285, 1.868, .372), (.285, 1.912, .498), "Trim")            # the number plate's place
for s in (1, -1):
    lo, hi = sorted((s * .16, s * .20))
    g.box((lo, 1.760, .42), (hi, 1.880, .46), "Trim")
P.geo(g)
for x0, x1 in ((-.42, -.21), (-.21, 0), (0, .21), (.21, .42)):       # the perforated sheet between the pipes
    look_face(P, [Vector((x, 1.794 + (z - .262) * .40, z)) for x, z in ((x0, .258), (x1, .258), (x1, .372), (x0, .372))], "LampDark", BACK)
    for z0, z1 in ((.262, .312), (.312, .366)):
        q = [Vector((x, 1.806 + (z - .262) * .40, z)) for x, z in ((x0, z0), (x1, z0), (x1, z1), (x0, z1))]
        look_face(P, q, "LampMesh", BACK, False, ATLAS.mesh_uv([(p.x * .62, p.z * .62) for p in q]))
g = Geo()                                                           # its frame
g.box((-.428, 1.792, .250), (.428, 1.814, .264), "Trim")
g.poly([(-.428, 1.640, .374), (.428, 1.640, .374), (.428, 1.845, .374), (-.428, 1.845, .374)], "LampDark", (0, 0, 1))      # over the pipes' elbows
for s in (1, -1):
    g.hexa([(s * .428 - .006, 1.792, .252), (s * .428 + .006, 1.792, .252), (s * .428 + .006, 1.814, .252), (s * .428 - .006, 1.814, .252),
            (s * .428 - .006, 1.834, .372), (s * .428 + .006, 1.834, .372), (s * .428 + .006, 1.856, .372), (s * .428 - .006, 1.856, .372)], "Trim")
P.geo(g)
fit.absorb(P, LIP_R)
follow(P, PR)
P.build("body_panel_bumper_rear", body)

# ---- the lid between the spines: engine's cover with two humps, the boot behind it -------------------------------------------------
P = Part()
for z_ in ("lid", "boot"):
    skin.skin_part(P, ZONES[z_], "CarPaint", back="PanelCavity", wall_mat="LampDark")
hump = Part()
HY = [(.515, .016), (.80, .048), (1.115, .096), (1.150, .094), (1.385, .002)]   # along: y, height over the lid
hx = lambda y: (lerp(.100, .108, (y - .5) / .9), lerp(.322, .306, (y - .5) / .9))


def on_hump(x, y):
    """The hump's flat top at (x, y)."""
    h_ = float(np.interp(y, [a for a, _b in HY], [b for _a, b in HY]))
    return Vector((x, y, S.LID_Z(y) + h_))


g = Geo()
rows = []
for y in sorted([a for a, _b in HY] + [.62, .96, 1.26]):
    a, b = hx(y)
    t_ = on_hump(0, y).z
    lo = S.LID_Z(y) - .003
    w_ = min(.028, (t_ - lo) * .45)
    rows.append([Vector((a, y, lo)), Vector((a + w_, y, t_ - .005)), Vector((a + w_ + .008, y, t_)), Vector(((a + b) / 2, y, t_ + .002)), Vector((b - w_ - .008, y, t_)), Vector((b - w_, y, t_ - .005)), Vector((b, y, lo))])
g.grid(rows, "CarPaint", (0, 0, 1))
g.poly(rows[0], "CarPaint", (0, -1, 0))
g.shade(24)
hump.geo(g)
sx0, sx1 = .150, .205                                               # the black louvre strip sunk along the hump's inner half
for k in range(12):
    ya, yb = lerp(.600, 1.080, k / 12), lerp(.600, 1.080, (k + 1) / 12)
    q = [on_hump(x, y) + Vector((0, 0, .0042)) for x, y in ((sx0, ya), (sx1, ya), (sx1, yb), (sx0, yb))]
    look_face(hump, q, "LampDark", (0, 0, 1))
    ym = lerp(ya, yb, .72)
    q = [on_hump(x, y) + Vector((0, 0, u)) for x, y, u in ((sx0 + .004, ya + .004, .0105), (sx1 - .004, ya + .004, .0105), (sx1 - .004, ym, .0052), (sx0 + .004, ym, .0052))]
    look_face(hump, q, "Trim", (0, 0, 1))
    look_face(hump, [q[0], q[1], q[1] - Vector((0, 0, .005)), q[0] - Vector((0, 0, .005))], "Trim", (0, -1, 0))
for q in (hump, fit.mirror(Part, hump)):
    fit.absorb(P, q)
for k in range(9):                                                 # louvres in the channel between them
    ya, yb = lerp(.640, 1.060, k / 9), lerp(.640, 1.060, (k + 1) / 9)
    q = [Vector((x, y, S.LID_Z(y) + .0035)) for x, y in ((-.070, ya), (.070, ya), (.070, yb), (-.070, yb))]
    look_face(P, q, "LampDark", (0, 0, 1))
    q = [Vector((x, y, S.LID_Z(y) + u)) for x, y, u in ((-.066, ya + .005, .0120), (.066, ya + .005, .0120), (.066, yb - .012, .0050), (-.066, yb - .012, .0050))]
    look_face(P, q, "Trim", (0, 0, 1))
    look_face(P, [q[0], q[1], q[1] - Vector((0, 0, .007)), q[0] - Vector((0, 0, .007))], "Trim", (0, -1, 0))
P.build("body_panel_boot", body)

# the wing: an arrow seen from above, two thin posts, end plates
X_W = .860
FOIL = [(0.00, .004), (.07, .017), (.32, .026), (.72, .021), (1.00, .011), (1.00, .003), (.60, -.004), (.18, -.004), (.02, -.003)]
wing = lambda x: (lerp(1.690, 1.800, abs(x) / X_W), lerp(.320, .230, abs(x) / X_W), 1.040)
wing_z = lambda x, y: wing(x)[2] + .13 * (y - wing(x)[0])
g = Geo()
rings = []
for x in np.linspace(-X_W, X_W, 13):
    y0, c, z0 = wing(x)
    rings.append([(x, y0 + s * c, z0 + .13 * s * c + v) for s, v in FOIL])
fs = g.grid(rings, "Trim", closed=True)
fs += g.poly(rings[0], "Trim") + g.poly(rings[-1], "Trim")
g.solid(fs)
g.shade(35)
y0, c, z0 = wing(X_W)
plate = [(y0 - .012, z0 - .030), (y0 + c + .012, z0 + .13 * c - .022), (y0 + c + .012, z0 + .13 * c + .034), (y0 + .4 * c, z0 + .046), (y0 - .012, z0 + .026)]
for m in (False, True):
    g.prism(plate, "Trim", (X_W - .004, 0, 0), (0, 1, 0), (0, 0, 1), .016, bevel=.003, mirror=m)
for s in (1, -1):
    x, w_ = s * .405, .007
    yb0, yb1, yt0, yt1 = 1.735, 1.815, 1.800, 1.870
    zf = lambda y: on_top(abs(x), y)[0].z - .004
    g.hexa([(x - w_, yb0, zf(yb0)), (x + w_, yb0, zf(yb0)), (x + w_, yb1, zf(yb1)), (x - w_, yb1, zf(yb1)),
            (x - w_, yt0, wing_z(x, yt0) - .001), (x + w_, yt0, wing_z(x, yt0) - .001), (x + w_, yt1, wing_z(x, yt1) - .001), (x - w_, yt1, wing_z(x, yt1) - .001)], "Trim")
Part().geo(g).build("body_panel_boot_spoiler", body)

# ---- doors with their glass -----------------------------------------------------------------------------------------------
DQ, DG = Part(), Part()
st = seat(left(ZONES["doorglass_L"]), ROOFY)
L = ccw(st, soft([(-.900, -.828), (.236, -.828), (.206, -.512), (-.360, -.512), (-.872, -.790)], [.008, .014, .014, .020, .010], .05))
drawn(st, DQ, L, "CarPaint", .007, inside="Interior")
st.bead(DQ, L, .012, .0034, "Trim")
N = st.inset(L, .009)
st.ladder(DG, N, 10, 4, "Glass", lambda q, e, x, f: -.0016, exact=True)
strip(st, DQ, [(-.600, -.822), (-.590, -.740), (-.575, -.640)], .014, .0008, "Trim")            # the bars: a short upright, a long one along the car
strip(st, DQ, [(y, -lerp(.690, .672, (y + .59) / .8)) for y in np.linspace(-.590, .218, 7)], .014, .0010, "Trim")
for s, sx in (("L", 1), ("R", -1)):
    P = Part()
    with skin.holes(ZONES["doorglass_" + s] + [fi for fi in ZONES["duct_" + s] if F[fi][3] < DR]):
        PD = skin.skin_part(P, ZONES["door_" + s], "CarPaint", back="Interior", wall_mat="LampDark")
    if s == "L":
        meet(DUCT_DOOR, PD)
        fit.absorb(DQ, DUCT_DOOR)
    m = (lambda p: p) if s == "L" else (lambda p: fit.mirror(Part, p))
    fit.absorb(P, m(DQ))
    follow(P, PD)
    g = Geo()                                                      # the door's card inside
    lo, hi = sorted((sx * .800, sx * .765))
    g.box((lo, -.62, .420), (hi, .05, .540), "Seat")
    P.geo(g)
    P.build("body_panel_door_" + s, body)
    m(DG).build("body_panel_door_%s_glass" % s, body, lambda p: (p.y, p.z))
g = Geo()
b_ = on_top(.846, -.640)[0]
cp.side_mirror(g, (b_.x, b_.y, b_.z + .010), 1, w=.150, h=.090, d=.075, arm=.040, stalk_drop=.040, mat_name="Trim", r=.026)
cp.side_pair(g, "body_panel_mirror", body)

# ---- small parts on the body ---------------------------------------------------------------------------------------------------
d = Geo()
SG = cp.Surf(bpy.data.objects["body_glass_front"], body)
cp.wiper(d, SG, (0, -1.190), (.200, -.930), blade=.55)
Part().geo(d).build("body_details", body)
rig = cp.empty("LampRig", root)
for nm in RIGP:
    RIGP[nm].build(nm + "_L", rig)
    fit.mirror(Part, RIGP[nm]).build(nm + "_R", rig)
d = Geo()                                                          # four pipes: the garage changes them
EXS, EY, EZ, ER = (.355, .262, -.262, -.355), 1.955, .322, .036
for x in EXS:
    cp.exhaust_tip(d, (x, EY, EZ), r=ER, length=.180, mat_name="ChromeDark", N=14)
Part().geo(d).build("body_exhaust", body)
for i, x in enumerate(EXS):
    cp.exhaust_mouth(i + 1, (x, EY, EZ), ER, body)

# ---- cabin: two reclined seats under a low roof, a wall to the engine --------------------------------------------------------------
it = Geo()
ZFL, YF, YB, X0, X1 = .200, -1.170, .485, .720, .790
Y_F1 = AXF + RA + .022
it.poly([(-X0, Y_F1, ZFL), (-.500, Y_F1, ZFL), (-.500, YF, ZFL), (.500, YF, ZFL), (.500, Y_F1, ZFL), (X0, Y_F1, ZFL), (X0, YB, ZFL), (-X0, YB, ZFL)], "Carpet", (0, 0, 1))
it.grid([[(x, YF, z) for x in (-.5, 0, .5)] for z in (ZFL, .690)], "Interior", (0, 1, 0))
for s in (1, -1):
    it.grid([[(s * .500, y, ZFL) for y in (YF, Y_F1)], [(s * .500, y, .690) for y in (YF, Y_F1)]], "Carpet", (-s, 0, 0))
    it.grid([[(s * x, Y_F1, ZFL) for x in (.500, X1)], [(s * x, Y_F1, .690) for x in (.500, X1)]], "Carpet", (0, 1, 0))
    it.grid([[(s * X0, y, ZFL) for y in (Y_F1, 0, YB)], [(s * X1, y, .360) for y in (Y_F1, 0, YB)]], "Seat", (-s, 0, 0))
    it.grid([[(s * X1, y, .360) for y in (.20, YB)], [(s * X1, y, .760) for y in (.20, YB)]], "Interior", (-s, 0, 0))
wall_ = [(.790, ZFL), (.790, .760), (.44, .985), (.36, .880)]
it.poly([(-x, YB, z) for x, z in wall_[:2]] + [(-.60, YB, .872), (.60, YB, .872)] + [(x, YB, z) for x, z in wall_[1::-1]], "Interior", (0, -1, 0))
Z_D = .700
cp.dashboard(it, -.980, -.560, Z_D, .660, .430, cluster_x=.34)
it.rbox((-.62, -.700, .470), (.10, -.548, .640), "Seat", .02, 1)
cp.steering_wheel(it, (.34, -.430, .650), tilt=20.0, r=.165, spokes=3, column=.16)
PADS = Part()
for s in (1, -1):
    cp.seat(it, s * .34, -.300, .330, w=.48, cushion=.44, back_h=.50, recline=34.0, bolster=.060)
    a = math.radians(34)
    up, fw = Vector((0, math.sin(a), math.cos(a))), Vector((0, -math.cos(a), math.sin(a)))
    c0 = Vector((s * .34, -.300 + .44 - .03, .300)) + fw * .012
    q = [c0 + Vector((x, 0, 0)) + up * u for x, u in ((-.150, .10), (.150, .10), (.150, .46), (-.150, .46))]
    look_face(PADS, q, "Trim", fw, False, [ATLAS.uv("corner", *w) for w in ((0, 0), (1, 0), (1, 1), (0, 1))])
    q = [Vector((s * .34 + x, y, .334 - (y + .300) * .085)) for x, y in ((-.160, -.270), (.160, -.270), (.160, .080), (-.160, .080))]
    look_face(PADS, q, "Trim", (0, 0, 1), False, [ATLAS.uv("corner", *w) for w in ((0, 0), (1, 0), (1, 1), (0, 1))])
it.rbox((-.095, -.60, ZFL), (.095, .46, .400), "Seat", .03)
cp.gear_lever(it, 0.0, -.20, .400, h=.12)
cp.rearview_mirror(it, (0.0, -.330, .985))
it.to_object("body_interior", body)
PADS.build("body_interior_pads", body)

# ---- underside ------------------------------------------------------------------------------------------------------------
u_ = Geo()
zu = .190
tray(u_, G[0], AXF + RA, AXR - RA)
sheet_ = [G[0][c] for c in thin(range(CI["B1"], NC), 7)]
u_.grid([[(s * p.x * .985, p.y - .020, p.z + .012) for p in sheet_] for s in (-1, 1)], "Underbody", (0, 0, -1), smooth=False)
for ax in (AXF, AXR):
    u_.poly([(-.52, ax - RA - .01, zu), (.52, ax - RA - .01, zu), (.52, ax + RA + .01, zu), (-.52, ax + RA + .01, zu)], "Underbody", (0, 0, -1))
u_.rbox((-.26, .70, .125), (.26, 1.45, .185), "Chassis", .03)
for s in (1, -1):
    for ax in (AXF, AXR):
        if ax > 0:
            u_.cyl((s * .08, ax, .230), (s * .66, ax, WR), .024, "Chassis", 8)
        u_.cyl((s * .42, ax + .15, .185), (s * .64, ax, WR - .11), .022, "Chassis", 8)
        u_.cyl((s * .42, ax - .15, .185), (s * .64, ax, WR - .11), .022, "Chassis", 8)
    for x in EXS[:2]:
        u_.tube([(s * x * .85, 1.60, .300), (s * x, 1.70, .318), (s * x, EY - .165, EZ)], .030, "Exhaust", 6)
Part().geo(u_).build("body_under", body)

# ---- wheels: a gold dish with five round holes, each with its own collar ------------------------------------------------------------
W_F, W_R, RIM = .235, .300, .205


def collars(g, el):
    for k in range(5):
        t = 2 * math.pi * k / 5 + math.pi / 2
        c = Vector((el["a"], el["r"] * math.cos(t), el["r"] * math.sin(t)))
        d_ = el["d"] / 2
        g.lathe([(-.040, d_ - .004), (.004, d_ - .004), (.0065, d_), (.0045, d_ + .006), (-.004, d_ + .008)], "Rim", c, (1, 0, 0), 16)


cw.FACE["collars"] = collars


def dial(w, dish):
    af = cw.flange_a(w)
    a0 = af - dish
    return dict(R=WR, W=w, rim_R=RIM, N=36, rim_mat="Rim", barrel_mat="Rim", tyre=dict(grooves=0, bulge=.009), valve=False,
                disc=dict(r=.145, a=a0 - .070, th=.022), caliper=dict(mat="Caliper"),
                face=[dict(kind="disc", prof=[(a0 - .006, 0.0), (a0 - .006, .050), (a0, .085), (a0 + .004, .130), (a0 + .010, .172), (min(af - .012, a0 + .018), RIM - .010)], N=30,
                           th=.014, mat="Rim", wall="TrimGrey", back_mat="TrimGrey", holes=dict(n=5, shape="round", r=.127, d=.080, seg=16, phase=90.0)),
                      dict(kind="collars", r=.127, d=.080, a=a0 + .004),
                      dict(kind="cap", r=.030, a=a0 - .006, h=.012, mat="Rim", shape="flat"),
                      dict(kind="lugs", n=5, r=.062, a=a0 - .004, mat="BeamSteel", size=.0085, h=.014, phase=126.0)])


cw.add_wheels(root, dial(W_F, .030), dial(W_R, .075), .768, .803, AXF, AXR)
for o in root.children_recursive:                                  # the hat and the caliper's bolts to the atlas: one material less
    if o.type == 'MESH':
        for i, m in enumerate(o.data.materials):
            if m.name in ("RimShade", "RimDark"):
                o.data.materials[i] = cp.M["TrimGrey"]

cg.finish(root, rig, NAME, OUT, (WR, .270, RIM), (.34, Z_D + .022), interior=.5)
cg.save(OUT)
