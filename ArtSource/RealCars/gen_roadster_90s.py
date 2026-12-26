"""
The small open two-seater of the nineties (roadster-90s), built from nothing:

  blender -b --python gen_roadster_90s.py -- <out .blend>

roadster_90s_shell.py holds the outer skin; how it is cut, seated, checked and saved is cargrid.py's. This car's own: no roof (a
screen in a frame of its own, the top folded behind the seats, a cabin seen from above), pop-up lamps that stand up, oval lamps in the
nose and the tail, a mouth instead of a grille. No badges.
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
import carskin as sk
import cargrid as cg
import carfit as fit
import roadster_90s_shell as S
from caratlas import Atlas, KIND, RUBBER, TILES
from cargrid import Part, glow, picture, sheet, thin, lerp, sm
from carfit import soft, oval, drawn
from roadster_90s_shell import CI, RI, NX, NR, NC, SCR, AXF, AXR, WR, ZC, RA

Geo = cp.Geo
NAME = "roadster-90s"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None
# the tail lamp laid flat, metres from its inner end and its foot: the reversing lamp's round, the red ring round it, the indicator's oval
TL_W, TL_H = .392, .150
T_REV, T_RING, T_AMB = ((.082, .078), .034), .058, ((.272, .078), .076, .046)


class Mine(Atlas):
    """This car's own pictures."""

    def _tail(self, s, t):
        """Behind the clear pane, s from the lamp's inner end: a pale round in a red ring, a red field, an amber oval, all in dark red."""
        x, y = s * TL_W, t * TL_H
        rib = self._prisms(x / .070, y / .070, 10)
        c = np.array((.115, .004, .006)) * (.75 + .5 * rib)[..., None]
        c = self._mix(c, np.array((.62, .016, .016)) * rib[..., None], self._band(x, .070, .196, .006) * self._band(y, .022, .134, .006))
        (cx, cy), r = T_REV
        d = np.hypot(x - cx, y - cy)
        c = self._mix(c, (.03, .003, .003), 1 - self._step(d, T_RING + .005, .003))
        ring = .75 + .45 * np.clip(1.5 - 3 * np.abs(((d / .006) % 1) - .5), 0, 1)
        c = self._mix(c, np.array((.66, .018, .018)) * ring[..., None], 1 - self._step(d, T_RING, .002))
        c = self._mix(c, (.05, .03, .03), 1 - self._step(d, r + .003, .002))
        c = self._mix(c, np.array((.58, .59, .62)) * (.80 + .25 * (np.sin(x * 2 * math.pi / .0055) > 0))[..., None], 1 - self._step(d, r, .002))
        (ax, ay), rx, ry = T_AMB
        e = np.hypot((x - ax) / rx, (y - ay) / ry)
        c = self._mix(c, (.035, .006, .004), 1 - self._step(e, 1.07, .03))
        return self._mix(c, np.array((.80, .235, .016)) * rib[..., None], 1 - self._step(e, 1.0, .03))

    def _turn(self, s, t):
        """The nose lamp: an amber middle between two clear ends, upright flutes, a bright bowl behind."""
        fl = .80 + .28 * np.cos(s * 2 * math.pi * 34)
        bowl = .55 + .60 * np.sin(math.pi * np.clip(t, 0, 1)) ** .8
        c = np.array((.62, .64, .67)) * (fl * bowl)[..., None]
        amb = np.array((.82, .25, .015)) * (fl * (.7 + .5 * bowl))[..., None]
        c = self._mix(c, amb, self._band(s, .30, .72, .02))
        for k in (.17, .86):
            c = self._mix(c, (.20, .21, .23), (1 - self._step(np.hypot((s - k) * 4.4, t - .5), .20, .05)) * .7)
        return c

    def _lamp(self, s, t):
        """The round lamp's bowl and pressed glass."""
        x, y = (s - .5) * 2, (t - .5) * 2
        r = np.hypot(x, y)
        flute = .5 + .5 * np.cos(x * math.pi * 17)
        c = np.array((.60, .62, .65)) * ((.44 + .38 * flute) * (1.12 - .45 * r))[..., None]
        c = self._mix(c, (.88, .89, .90), np.clip(1 - np.abs(r - .52) / .10, 0, 1) * .45 * flute)
        c = self._mix(c, (.16, .17, .19), np.clip(1 - r / .20, 0, 1))
        return self._mix(c, (.20, .21, .23), np.clip((r - .90) / .07, 0, 1))

    def _corner(self, s, t):
        """The seats' and the doors' pleated leather: t runs across the pleats."""
        f = (t * 6) % 1
        v = .80 + .28 * np.sin(math.pi * f) ** .6
        c = np.array(TAN) * v[..., None]
        c = self._mix(c, np.array(TAN) * .22, self._band(f, .0, .055, .03) + self._band(f, .945, 1.0, .03))
        return self._mix(c, np.array(TAN) * .30, 1 - self._band(s, .025, .975, .015) * self._band(t, .02, .98, .01))

    def _slats(self, s, t):
        """The folded top's cloth: a fine weave, two soft folds along it."""
        w = .5 + .5 * np.sin(s * 512 * 2.2) * np.sin(t * 64 * 2.2)
        fold = 1 - .45 * np.exp(-((t - .34) / .05) ** 2) - .45 * np.exp(-((t - .70) / .05) ** 2)
        return np.array((.0235, .0235, .0255)) * ((.80 + .35 * w) * fold)[..., None]


TAN = (.335, .175, .080)
cp.reset()
ATLAS = Mine(NAME)
KIND.update({k: RUBBER for k in ("Seat", "Leather", "Cloth", "Carpet", "Interior")})       # leather and cloth do not shine: an open car shows them to the sky
for k in ("slats", "corner"):
    x_, y_, w_, h_ = TILES[k]
    ATLAS.alpha[y_:y_ + h_, x_:x_ + w_] = RUBBER
cg.materials(ATLAS, TrimGrey=((0.045, 0.047, 0.050), 0.0, 0.65), BeamSteel=((0.50, 0.52, 0.55), 0.0, 0.50), Gloss=((.0065, .0065, .0075), 0.0, .2),
             Seat=(TAN, 0.0, 0.70), Leather=((.215, .108, .048), 0.0, .7), Cloth=((.0225, .0225, .0245), 0.0, .9), Carpet=((.026, .025, .025), 0.0, .95),
             Interior=((0.020, 0.020, 0.022), 0.0, 0.75))
hl.materials()
cp.mat("GlassTail", (.030, .032, .036), 0.0, .05, .10)             # the tail lamps' own clear pane; what shows of it is its shine
root = cp.empty(NAME)
LAST = NR - 1

# ---- the whole skin, both sides ------------------------------------------------------------------------------------------
G = S.ring()
H = S.hood(G)
W = S.screen(H)
D = S.deck(G)
print("FAIR moved", ["%.1f mm" % (d * 1000) for d in S.FAIRED])
skin = cg.Skin(S)
skin.ring = G
for patch, tag in ((G, "ring"), (H, "hood"), (W, "screen"), (D, "deck")):
    skin.add(patch, tag)
R_LI, R_BU, R_ST, R_AR, R_MD, R_HI = (RI[k] for k in ("li", "bu", "st", "ar", "md", "hi"))
skin.sharpen([G[R_LI][c] for c in range(CI["A1"], CI["B0"] + 1)])
skin.sharpen([G[R_AR][c] for c in range(CI["TL"], NC)])
skin.sharpen(H[-1])                                              # the screen's foot
skin.sharpen(H[CI["HR"] - NX])
skin.sharpen(W[SCR])
skin.sharpen(D[0])
places = [(p, skin.vid(p)) for patch in (G, H, W, D) for row in patch for p in row if p is not None]
S.soften(skin)
for p, i in places:                                              # the patches follow
    p.x, p.y, p.z = skin.V[i]


# ---- which cell belongs to what -------------------------------------------------------------------------------------------
def zone(f):
    _v, tag, r, c, sx = f
    s = "_L" if sx > 0 else "_R"
    if tag == "ring":
        if R_LI <= r < R_BU and c < CI["F3"]:
            return "mouth"
        if R_AR <= r < R_HI and CI["F2"] <= c < CI["F4"]:
            return "turn" + s
        if r < R_AR and c < CI["A0"] or c < NX:
            return "bumper_front"
        if r < R_AR and c >= CI["B1"]:
            return "bumper_rear"
        if CI["DF"] <= c < CI["DR"] and r >= R_LI:
            return "door" + s
        if R_AR + 2 <= r < R_HI and CI["TL"] - 1 <= c < CI["TI"]:
            return "taillamp" + s
        return "boot" if c >= CI["RC"] and r >= R_HI else "body"
    if tag == "hood":                                            # its rows are the ring's columns
        cc = r + NX
        if cc < CI["A0"] and c >= S.LID:
            return "popup" + s
        return "bonnet" if cc < CI["HR"] else "body"
    if tag == "screen":
        return "glass_front" if r < SCR and c < NX - 1 else "frame"
    return "boot" if r >= CI["LF"] - CI["B1"] else "body"


skin.close(zone)
V, F, ZONES = skin.V, skin.F, skin.zones
seat, left, cell = skin.seat, skin.left, skin.cell
BACK = Vector((0, 1, 0))
BVH = BVHTree.FromPolygons([tuple(v) for v in V], [f[0] for f in F if f[1] != "screen"])


def hit(at, way):
    """(point, outward normal) where a ray meets the skin (without the screen)."""
    p, n, _i, _d = BVH.ray_cast(Vector(at), Vector(way).normalized(), 6.0)
    return p, (n if n.dot(Vector(way)) < 0 else -n)


on_hood = lambda x, y: hit((x, y, 3), (0, 0, -1))
on_side = lambda y, z: hit((3, y, z), (-1, 0, 0))
on_nose = lambda x, z: hit((x, -4, z), (0, 1, 0))
on_tail = lambda x, z: hit((x, 4, z), (0, -1, 0))
whole = lambda v, fi: (V[v].x, V[v].z)


def paint(fi):
    _v, t, r, c, _s = F[fi]
    return "Trim" if t == "hood" and r + NX >= CI["HR"] else "CarPaint"              # the cowl is black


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


in_open = lambda c: any(a[1] < c < a[3] for a in S.ARCH)

# ---- body -----------------------------------------------------------------------------------------------------------------
B = Part()
INF, INR, _bc, _bf, _br = Part(), Part(), Part(), Part(), Part()   # inner front, inner rear; the skin's back: cabin, front, rear


def body_back(fi):
    _v, t, r, c, _s = F[fi]
    return "CarPaint" if t == "hood" or t == "ring" and (c < CI["HR"] or c >= CI["B1"]) else "Interior"


def back_home(fi):
    _v, t, r, c, _s = F[fi]
    if t == "ring" and c < CI["HR"]:
        return _bf
    return _br if t == "deck" or t == "ring" and c >= CI["B0"] else _bc


OPEN = [fi for z in ("taillamp_L", "taillamp_R") for fi in ZONES[z]]
with skin.holes(OPEN):
    skin.skin_part(B, ZONES["body"], paint, flange=.018, wall_mat="LampDark", back=body_back, back_to=back_home,
                   skip_back=lambda fi: F[fi][1] == "ring" and CI["DF"] <= F[fi][3] < CI["DR"])
fit.absorb(B, _bc.coarse(.5))
fit.absorb(INF, _bf.coarse(.25))
fit.absorb(INR, _br.coarse(.25))
for z_ in ("popup_L", "popup_R"):                                 # the pots the lamps stand in
    skin.recess(B, ZONES[z_], .085, "LampDark", "LampDark", push=Vector((0, .15, -1)))
for c0, c1, t0, t1 in ((CI["A1"], CI["DF"], .002, .004), (CI["DR"], CI["B0"], .004, .002)):      # the groove along the side
    ribbon(B, side_line(R_ST, c0, c1, t0, t1), .0032, .0010, "LampDark")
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

le_ = [G[R_HI][c] for c in range(CI["RC"], NC)]                    # behind the seam under the boot lid
for sx in (1, -1):
    for a, b in zip(le_, le_[1:]):
        q = [flip_x(p + Vector((-.012 if p.x > .3 else 0, -.022, dz)), sx) for p, dz in ((a, -.026), (b, -.026), (b, .030), (a, .030))]
        look_face(B, q, "LampDark", (0, 1, 0))
        look_face(B, [p + Vector((0, -.003, 0)) for p in q], "Interior", (0, -1, 0))

seam_ = [G[R_HI][c] for c in range(CI["RC"], NC)]                  # and a dark line under it, so that the seam does not break up from afar
rows_ = []
for k, p in enumerate(seam_):
    a, b = seam_[max(k - 1, 0)], seam_[min(k + 1, len(seam_) - 1)]
    rows_.append((p, Vector((b.y - a.y, -(b.x - a.x), 0)).normalized()))
rows_[-1] = (rows_[-1][0], Vector((0, 1, 0)))
rows_[0] = (rows_[0][0].lerp(rows_[1][0], .15), rows_[0][1])
ribbon(B, rows_, .0042, .0012, "LampDark")

# ---- the screen in its frame: painted outside, black where the top and the door glass seal against it --------------------------
FR_, PANE_F = Part(), Part()
with skin.holes(ZONES["glass_front"]):
    skin.skin_part(FR_, ZONES["frame"], "CarPaint", depth=.034, back="Trim", back_at=.034, coarse=1.0)
head_, foot_ = W[SCR][0], W[0][0]
way_ = (head_ - foot_).normalized()
row_ = [(p.x, p.dot(way_)) for p in W[0]]
foot_b = lambda x: float(np.interp(abs(x), [p[0] for p in row_], [p[1] for p in row_]))
skin.window(ZONES["glass_front"], FR_, PANE_F, skin.on_plane((1, 0, 0), head_ - foot_), lambda q: .030 if q[1] < foot_b(q[0]) + .02 else .004, .040,
            lambda q: "Trim" if q[1] < foot_b(q[0]) + .045 else "CarPaint", .013, .0040, band=.022, n=10, rows=4)
FR_.mat = ["Trim" if n is None and m == "CarPaint" else m for n, m in zip(FR_.n, FR_.mat)]
for i in range(len(PANE_F.f)):                                    # the pane from the driver's side: this car is looked into from behind
    f = PANE_F.f[i]
    PANE_F.face([PANE_F.vert(PANE_F.v[j] + Vector((0, .003, -.002))) for j in reversed(f)], "Glass")
g = Geo()                                                        # the rubber the door glass and the top close against
edge = [W[k][NX] for k in range(1, SCR + 4)]
for s in (1, -1):
    path = [Vector((s * (p.x - .012), p.y + .020, p.z - .018)) for p in edge[:-1]]
    g.tube(path, .0125, "Rubber", 6)
hd = [Vector((x, W[-1][i].y + .004, W[-1][i].z - .016)) for i in range(0, NX + 1, 2) for x in (W[-1][i].x,)]
g.tube([flip_x(p, -1) for p in hd[:0:-1]] + hd, .0120, "Rubber", 6)
for s in (1, -1):                                                # sun visors folded up under the header, the top's two catches
    q = [Vector((s * x, W[SCR][0].y + dy + .040 * (x / .5) ** 2, 1.112 - .040 * (x / .5) ** 2 + dz)) for x, dy, dz in ((.10, -.105, -.062), (.44, -.105, -.062), (.44, .020, -.006), (.10, .020, -.006))]
    sheet(g, [[q[0], q[1]], [q[3], q[2]]], "Dash", (0, .5, -1), thick=.012)
    g.rbox((s * .455 - .022, W[-1][10].y - .014, 1.058), (s * .455 + .022, W[-1][10].y + .020, 1.078), "Chrome", .005, 1)
FR_.geo(g)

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


# ---- lamps in the nose and the tail: ovals drawn on the skin laid flat ------------------------------------------------------------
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


RIGP = {}


def nose_lamp(P, L_):
    """The left lamp in the nose: a deep-set flat oval, narrower outward; amber between clear ends."""
    along = unroll(R_AR + 3, range(CI["F2"] - 1, CI["F4"] + 3))
    st = seat(left(ZONES["turn_L"]), lambda v, fi: (along(V[v]), V[v].z))
    a0 = along(on_nose(.335, .530)[0])
    LN = soft([(a0, .4985), (a0 + .312, .4985), (a0 + .322, .528), (a0 + .235, .5605), (a0 + .120, .5690), (a0, .5690)], [.030, .013, .022, .25, .25, .030], .035, 5)
    ccw = LN if float(np.sum(LN[:, 0] * np.roll(LN[:, 1], -1) - LN[:, 1] * np.roll(LN[:, 0], -1))) > 0 else LN[::-1]
    drawn(st, P, ccw, "CarPaint", .014)
    st.bead(P, ccw, .0050, .0008, "LampDark", sink=.006)
    N = st.inset(ccw, .0042)
    st.ladder(P, N, 9, 2, "turn", lambda q, e, x, f: -.0160, uv=lambda a, f: ATLAS.uv("turn", a, f), exact=True)
    st.ring(P, [(N, -.0030), (st.inset(N, .0006), -.0165)], "LampBezel", smooth=False)
    lev = lambda q, e, x, f, up=0.0: -.0026 + .0036 * sm(e / .012) + up
    st.ladder(L_, N, 9, [0, .15, .5, .85, 1], "GlassLamp", lev, exact=True)
    P_ = RIGP["TurnFront"] = Part()
    st.ladder(P_, N, 9, [0, .15, .5, .85, 1], "LampShell", glow(lev), exact=True)


BED = .0150


def tail_lamp(Q, pane):
    """The left tail lamp: coloured fields behind a crowned clear pane, round the car's corner."""
    along = unroll(R_AR + 4, range(CI["R1"], CI["TL"] - 3, -1))
    st = seat(left(ZONES["taillamp_L"]), lambda v, fi: (along(V[v]), V[v].z))
    a0, z0 = along(on_tail(.337, .640)[0]), .5650
    LT = soft([(a0, z0), (a0 + TL_W - .022, z0), (a0 + TL_W, z0 + .062), (a0 + TL_W - .052, z0 + TL_H), (a0, z0 + TL_H)], [.068, .030, .060, .080, .068], .035, 7)
    if float(np.sum(LT[:, 0] * np.roll(LT[:, 1], -1) - LT[:, 1] * np.roll(LT[:, 0], -1))) < 0:
        LT = LT[::-1]
    drawn(st, Q, LT, "CarPaint", .014)
    st.bead(Q, LT, .0062, .0014, "LampDark", sink=.006)
    N, N2 = st.inset(LT, .0052), st.inset(LT, .0062)
    x0, x1 = N[:, 0].min(), N[:, 0].max()
    st.ladder(pane, N, 13, [0, .10, .30, .5, .70, .90, 1], "GlassTail", lambda q, e, x, f: -.0016 + .0075 * (1 - abs(2 * f - 1) ** 2.3) * sm(min(x - x0, x1 - x) / .05), exact=True)
    st.ring(Q, [(N, -.0040), (N2, -BED)], "LampDark", smooth=False)
    fit_uv = lambda qs: [ATLAS.uv("tail", min(1, max(0, (q[0] - a0) / TL_W)), min(1, max(0, (q[1] - z0) / TL_H))) for q in qs]
    st.ladder(Q, N2, 13, [0, .25, .5, .75, 1], "tail", lambda q, e, x, f: -BED, face_uv=fit_uv, exact=True)
    st.ladder(Q, LT, 9, 2, "LampDark", lambda q, e, x, f: -BED - .006)
    P_ = {n: Part() for n in ("Brake", "TurnRear", "Reverse")}
    lit = lambda q, e, x, f: -BED + .0030
    at = lambda c: (a0 + c[0], z0 + c[1])
    st.ladder(P_["Reverse"], oval(at(T_REV[0]), T_REV[1], T_REV[1], 20), 6, 3, "LampShell", lit, exact=True)
    st.ladder(P_["TurnRear"], oval(at(T_AMB[0]), T_AMB[1], T_AMB[2], 24), 8, 3, "LampShell", lit, exact=True)
    st.ring(P_["Brake"], [(oval(at(T_REV[0]), T_RING, T_RING, 24), -BED + .0030), (oval(at(T_REV[0]), T_REV[1] + .003, T_REV[1] + .003, 24), -BED + .0030)], "LampShell")
    zs = np.linspace(.029, .127, 11)                                # the red field, hollowed round the ring so that the two read as one lamp
    rows = [[st.lift(at((lerp(T_REV[0][0] + math.sqrt((T_RING + .0035) ** 2 - (z - T_REV[0][1]) ** 2), .190, t), z)), lit(None, 0, 0, 0))[0] for t in (0, .33, .67, 1)] for z in zs]
    n_ = st.lift(at((.16, .078)))[1]
    for a_, b_ in zip(rows, rows[1:]):
        for i in range(3):
            look_face(P_["Brake"], [a_[i], a_[i + 1], b_[i + 1], b_[i]], "LampShell", n_, True)
    RIGP.update(P_)
    print("TAIL LAMP from x %.3f y %.3f to x %.3f y %.3f" % (*st.lift(N[np.argmin(N[:, 0])])[0].xy, *st.lift(N[np.argmax(N[:, 0])])[0].xy))


Q, PANE_T = Part(), Part()
tail_lamp(Q, PANE_T)
fit.absorb(B, Q)
fit.absorb(B, fit.mirror(Part, Q))

# ---- what is only seen with parts gone: plain shapes, the detail drawn in the atlas ---------------------------------------
_nose, _tail = S.across("bu"), S.across("bu", False)
nose = lambda x: _nose(abs(x))
tail = lambda x: _tail(abs(x))
Z_BAY, X_BAY, Y_RAD, Y_FW = .250, .470, -1.560, -.700
g = Geo()
for sx in (1, -1):                                               # the bay's sides under the bonnet's edge, strut towers
    rows = []
    for c in thin(range(NX, CI["HR"] + 1), 8):
        e = G[LAST][c]
        y = max(e.y, Y_RAD)
        rows.append([Vector((sx * a, y, z)) for a, z in ((e.x + .012, e.z - .016), (e.x - .030, e.z - .024), (X_BAY + .02, min(.640, e.z - .060)), (X_BAY, Z_BAY))])
    sheet(g, rows, "CarPaint", lambda c, sx=sx: Vector((-sx, 0, .6)))
    zs = S.HOOD_Z(AXF) - .090
    g.cyl((sx * .520, AXF, .60), (sx * .520, AXF, zs), .088, "CarPaint", 10, r1=.078, caps=False)
    g.cyl((sx * .520, AXF, zs - .004), (sx * .520, AXF, zs + .004), .074, "BeamSteel", 10)
g.poly([(-X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_RAD, Z_BAY), (X_BAY, Y_FW, Z_BAY), (-X_BAY, Y_FW, Z_BAY)], "EngineBay", (0, 0, 1))
fw = [Vector((s * H[CI["HR"] - NX][i].x, H[CI["HR"] - NX][i].y + .012, H[CI["HR"] - NX][i].z - .016)) for s, i in [(-1, k) for k in (16, 12, 8, 4)] + [(1, k) for k in (0, 4, 8, 12, 16)]]
sheet(g, [fw, [Vector((p.x, max(p.y, Y_FW + .02), .700)) for p in fw], [Vector((p.x * .75, Y_FW, Z_BAY)) for p in fw]], "CarPaint", (0, -1, 0), other="Interior")
front_ = [Vector((x, nose(x) + .150 + .02 * abs(x), .590 - .03 * (abs(x) / .5) ** 2)) for x in np.linspace(-.52, .52, 7)]
sheet(g, [front_, [Vector((p.x, max(Y_RAD, p.y + .04), p.z - .010)) for p in front_], [Vector((p.x, max(Y_RAD, p.y + .04), Z_BAY)) for p in front_]], "CarPaint", (0, .4, 1))
for s in (1, -1):                                                # frame legs and crush cans
    lo, hi = sorted((s * .360, s * .445))
    g.box((lo, Y_RAD, .330), (hi, AXF - RA - .02, .430), "CarPaint")
    g.box((lo + .008, nose(.40) + .070, .345), (hi - .008, Y_RAD, .425), "EngineMetal")
fs = g.sweep([Vector((x, nose(x) + .072, .425)) for x in np.linspace(-.560, .560, 9)], [(.020, .040), (.004, .010), (.004, -.010), (.020, -.040), (-.018, -.040), (-.018, .040)], "BeamSteel", up=(0, 0, 1))
g.shade(35, fs)
ze = .690                                                        # the engine lengthways: block, silver twin-cam cover, plenum, header
g.box((-.110, -1.330, .270), (.110, -.800, ze - .110), "EngineBlock")
g.box((-.125, -1.320, ze - .110), (.125, -.810, ze - .030), "EngineCoverSilver")
for x in (-.070, .070):
    g.cyl((x, -1.320, ze - .034), (x, -.810, ze - .034), .044, "EngineCoverSilver", 10)
g.box((-.018, -1.290, ze - .032), (.018, -.840, ze - .016), "EnginePlastic")
for k in range(4):
    y = -1.255 + .125 * k
    g.cyl((0, y, ze - .020), (0, y, ze + .002), .014, "Hose", 6)
    g.bar((-.115, y, ze - .150), (-.225, y, ze - .120), .034, .034, "EngineBlock")
    g.bar((.110, y, ze - .150), (.185, y, ze - .220), .030, .030, "EngineHeader")
g.cyl((-.245, -1.300, ze - .115), (-.245, -.840, ze - .115), .040, "EngineBright", 8)
g.box((.165, -1.290, ze - .260), (.210, -.850, ze - .200), "EngineHeader")
g.box((-.095, -1.365, .300), (.095, -1.330, ze - .060), "EnginePlastic")
g.tube([(-.245, -1.300, ze - .115), (-.250, -1.440, ze - .110), (.300, -1.450, ze - .120)], .030, "Hose", 6)
g.box((.250, -1.470, .400), (.400, -1.280, .585), "EnginePlastic")
g.tube([(.05, -1.35, ze - .060), (.10, Y_RAD + .05, .560)], .020, "Hose", 6)
g.cyl((-.340, -1.400, .440), (-.340, -1.400, .600), .050, "Reservoir", 10)
INF.geo(g)
for s in (1, -1):
    a, b = sorted((0.0, s * .340))
    picture(INF, "rad", [(a, Y_RAD - .020, .255), (b, Y_RAD - .020, .255), (b, Y_RAD - .020, .560), (a, Y_RAD - .020, .560)], s < 0)
    picture(INF, "fan", [(b, Y_RAD + .030, .262), (a, Y_RAD + .030, .262), (a, Y_RAD + .030, .575), (b, Y_RAD + .030, .575)], s < 0)

Z_BOOT, XB, Y_B0, Y_B1 = .420, .500, 1.300, 1.790                  # the boot, the tail's frame
bg = Geo()
for sx in (1, -1):
    rows = []
    for c in thin(range(CI["LF"], CI["RC"] + 1), 5):
        e = G[LAST][c]
        rows.append([Vector((sx * a, min(e.y, Y_B1), z)) for a, z in ((e.x + .010, e.z - .016), (e.x - .030, e.z - .024), (XB, e.z - .060), (XB, Z_BOOT))])
    sheet(bg, rows, "BootLiner", lambda c, sx=sx: Vector((-sx, 0, .5)), other="CarPaint")
fr = [D[CI["LF"] - CI["B1"]][i] for i in (0, 4, 8, 12, 16)]
fr = [(-1, q) for q in fr[:0:-1]] + [(1, q) for q in fr]
sheet(bg, [[Vector((s * p.x, p.y - .006, p.z - .016)) for s, p in fr], [Vector((s * min(p.x, XB), p.y + .012, .770)) for s, p in fr], [Vector((s * min(p.x, XB), Y_B0, Z_BOOT)) for s, p in fr]], "BootLiner", (0, 1, .4))
le = [G[R_HI][c] for c in thin(range(CI["RC"], NC), 6)]
le = le + [flip_x(p, -1) for p in le[-2::-1]]
sheet(bg, [[p + Vector((0, -.016, 0)) for p in le], [Vector((p.x * .96, p.y - .055, p.z - .008)) for p in le], [Vector((max(-XB, min(XB, p.x)), Y_B1, Z_BOOT)) for p in le]], "BootLiner", (0, -1, .6), other="CarPaint")
bg.box((-XB, Y_B0, Z_BOOT - .006), (XB, Y_B1, Z_BOOT), "BootLiner")
bg.torus((-.130, 1.560, .455), (0, 0, 1), .200, .050, "Rubber", 18, 6)
sheet(bg, [[Vector((x, on_tail(x, .52)[0].y - .030, z)) for x in np.linspace(-.60, .60, 9)] for z in (.270, .500)], "CarPaint", (0, 1, 0))
for s in (1, -1):
    lo, hi = sorted((s * .400, s * .490))
    bg.box((lo, tail(.45) - .130, .350), (hi, tail(.45) - .060, .440), "EngineMetal")
fs = bg.sweep([Vector((x, tail(x) - .058, .400)) for x in np.linspace(.600, -.600, 9)], [(.020, .045), (.004, .010), (.004, -.010), (.020, -.045), (-.018, -.045), (-.018, .045)], "BeamSteel", up=(0, 0, 1))
bg.shade(35, fs)
INR.geo(bg)

body = B.build("body", root)
FR_.build("body_windscreen_frame", body)
PANE_F.build("body_glass_front", body, lambda p: (p.x, p.z * 1.4))
for s, m in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m(PANE_T).build("body_glass_tail_" + s, body, lambda p: (p.x + p.y, p.z))
INF.build("body_inner_front", body)
INR.build("body_inner_rear", body)

# ---- panels ---------------------------------------------------------------------------------------------------------------
skin.panel(ZONES["bonnet"], paint, wall_mat="LampDark").build("body_panel_bonnet", body)
cp.PROTECT.append("body_panel_bonnet")

# the nose and front bumper in one: the oval lamps, the mouth with its smile
P, L_ = Part(), Part()
with skin.holes(ZONES["mouth"] + ZONES["turn_L"] + ZONES["turn_R"]):
    skin.skin_part(P, ZONES["bumper_front"], paint, back="PanelCavity", flange=.010, wall_mat="LampDark")
Q = Part()
nose_lamp(Q, L_)
for q in (Q, L_):
    fit.absorb(P, q)
    fit.absorb(P, fit.mirror(Part, q))
st = seat(ZONES["mouth"], whole)
foot = lambda x: .2440 + .026 * (abs(x) / .30) ** 2
pts = [(x, foot(x)) for x in np.linspace(-.285, .285, 9)] + [(.372, .306), (.372, .366), (-.372, .366), (-.372, .306)]
LM = soft(pts, [.2] * 9 + [.05, .032, .032, .05], .05, 5)
drawn(st, P, LM, "CarPaint", .020)
st.wall(P, LM, BACK, [(.0002, .012), (.006, .120)], "LampDark")
st.ladder(P, st.inset(LM, .004), 8, 2, "core", lambda q, e, x, f: .105, go=BACK, uv=lambda a, f: ATLAS.uv("core", a, f), exact=True)
k = Part()
for fi in ZONES["mouth"] + ZONES["turn_L"] + ZONES["turn_R"]:
    k.face([k.vert(V[v] + BACK * (.122 if fi in ZONES["mouth"] else .030)) for v in reversed(F[fi][0])], "PanelCavity")
fit.absorb(P, k.coarse(.15))
ln = side_line(R_ST, 0, CI["A0"], 0, .003)
ribbon(P, ln, .0032, .0010, "LampDark")


def round_lens(P, y, z, rad, mat, lit):
    """A small domed lens on the wing."""
    n = 16
    for part, m_, k, lev in ((P, "LampDark", 1.0, .0016), (P, mat, .82, .0065), (lit, "LampShell", .84, .0095)):
        c, nn = on_side(y, z)
        rows = [[(lambda h_: h_[0] + h_[1] * lev * (1 - f ** 3 * .8))(on_side(y + rad * k * f * math.cos(2 * math.pi * i / n), z + rad * k * f * math.sin(2 * math.pi * i / n))) for i in range(n)] for f in (.55, 1)]
        for i in range(n):
            j = (i + 1) % n
            for q in ([c + nn * lev, rows[0][i], rows[0][j]], [rows[0][i], rows[1][i], rows[1][j], rows[0][j]]):
                q = q if (q[1] - q[0]).cross(q[2] - q[0]).dot(nn) > 0 else q[::-1]
                part.face([part.vert(p) for p in q], m_, None, True)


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


Q = Part()
RIGP["TurnSide"] = Part()
side_lens(Q, -1.655, -1.520, .415, "LensAmber", RIGP["TurnSide"])
fit.absorb(P, Q)
fit.absorb(P, fit.mirror(Part, Q))
fit.absorb(P, LIP_F)
g = Geo()
tray(g, -1.80, AXF - RA)
g.sweep([Vector((x, nose(x) + .062, .3125)) for x in np.linspace(-.350, .350, 9)], [(.012, .012), (-.012, .008), (-.012, -.008), (.012, -.012)], "Trim", up=(0, 0, 1))   # the bar across the mouth, the tie-down hooks
for s_ in (1, -1):
    g.torus((s_ * .262, nose(.262) + .040, .3125), (1, 0, 0), .017, .0045, "Trim", 12, 6)
P.geo(g)
P.build("body_panel_bumper_front", body)

# rear bumper: a shelf on top, a groove round it, a red reflector on each side
P = Part()
skin.skin_part(P, ZONES["bumper_rear"], paint, back="PanelCavity", wall_mat="LampDark", flange=.010)
ribbon(P, side_line(R_ST, CI["B1"], NC - 1, .003, 0), .0028, .0010, "LampDark")
Q = Part()
side_lens(Q, 1.520, 1.655, .415, "LensRedDeep")
fit.absorb(P, Q)
fit.absorb(P, fit.mirror(Part, Q))
fit.absorb(P, LIP_R)
P.build("body_panel_bumper_rear", body)
skin.panel(ZONES["boot"], paint, wall_mat="LampDark").build("body_panel_boot", body)

# ---- the pop-up lamps, up: the lid turned about its rear edge, a black face under its front edge with one round lamp ------------------
TURN = math.radians(45)


def popup(a=TURN, up=.080, lit=None):
    """The left lamp: its lid open by 'a', the round lamp's middle 'up' over the pot's front edge. -> (lid and lamp, glass, light)."""
    P, L_, lit = Part(), Part(), Part() if lit is None else lit
    cells = left(ZONES["popup_L"])
    pos = skin.skin_part(P, cells, "CarPaint", gap=.0035, wall_mat="CarPaint", back="PanelCavity", depth=.010, back_at=.010)
    back_ = [H[CI["A0"] - NX][i] for i in range(S.LID, NX + 1)]
    hy, hz = sum(p.y for p in back_) / len(back_), sum(p.z for p in back_) / len(back_) - .004
    turn = lambda p: Vector((p.x, hy + (p.y - hy) * math.cos(a) + (p.z - hz) * math.sin(a), hz - (p.y - hy) * math.sin(a) + (p.z - hz) * math.cos(a)))
    spin = lambda q: Vector((q.x, q.y * math.cos(a) + q.z * math.sin(a), -q.y * math.sin(a) + q.z * math.cos(a)))
    P.v = [turn(p) for p in P.v]
    P.n = [n and [spin(q) for q in n] for n in P.n]
    under = lambda i, j, d: turn(H[j][i] + Vector((0, 0, -d)))
    n_ = CI["A0"] - NX
    i0, i1 = S.LID, NX
    into = lambda p: Vector((min(max(p.x, H[0][i0].x + .012), H[0][i1].x - .014), p.y, p.z))
    top_ = [into(under(i, 0, .010)) for i in range(i0, i1 + 1)]
    y_f = max(max(p.y for p in top_) + .006, max(H[0][i].y for i in range(i0, i1 + 1)) + .030)      # a lid half open: the lamp keeps behind the pot's edge
    top_ = [Vector((p.x, y_f, p.z - max(0, y_f - p.y - .012) * math.tan(a))) for p in top_]
    z_b = H[0][(i0 + i1) // 2].z - .060
    low = [Vector((p.x, y_f, z_b)) for p in top_]
    for a_, b_, c_, d_ in zip(low, low[1:], top_[1:], top_):
        look_face(P, [a_, b_, c_, d_], "Trim", (0, -1, 0))
    for i, d in ((i0, -1), (i1, 1)):                              # its cheeks
        up_ = [into(under(i, j, .010)) for j in range(n_ + 1)]
        up_[0] = top_[0 if i == i0 else -1]                       # the face's own corner, under the lid: shut, it must not come through the bonnet
        for p, q in zip(up_, up_[1:]):
            look_face(P, [Vector((p.x, p.y, z_b)), Vector((q.x, q.y, z_b)), q, p], "Trim", (d, 0, 0))
    xc, zc = (top_[0].x + top_[-1].x) / 2, H[0][(i0 + i1) // 2].z + up
    R = .080
    at = Vector((xc, y_f, zc))
    g = Geo()
    g.lathe([(.000, R + .0085), (.010, R + .0075), (.013, R + .004), (.011, R), (-.002, R - .001)], ["Chrome", "Chrome", "ChromeDark", "ChromeDark"], at, (0, -1, 0), 26)
    P.geo(g)
    disc(P, "Trim", at, R - .0005, lambda f: .0035 - .001 * f, "lamp")
    disc(L_, "GlassLamp", at, R, lambda f: .0100 + .012 * (1 - f * f))
    disc(lit, "LampShell", at, R - .0008, lambda f: .0135 + .012 * (1 - f * f))
    print("POPUP front edge z %.3f, lamp at x %.3f y %.3f z %.3f, width %.3f" % (top_[4].z, xc, y_f, zc, top_[-1].x - top_[0].x))
    return P, L_, lit


def disc(part, mat, at, r, level, tile=None, n=26):
    """A round face looking ahead, in three rings: level(share of the radius) out of 'at'."""
    fr_ = (0, .36, .68, 1)
    rows = [[at + Vector((r * f * math.cos(2 * math.pi * i / n), -level(f), r * f * math.sin(2 * math.pi * i / n))) for i in range(n)] for f in fr_]
    ids = [[part.vert(p) for p in (row[:1] if k == 0 else row)] for k, row in enumerate(rows)]
    uv = lambda p: ATLAS.uv(tile, .5 + (p.x - at.x) / (2 * r), .5 + (p.z - at.z) / (2 * r))
    for k in range(3):
        for i in range(n):
            j = (i + 1) % n
            q = [(ids[k][i % len(ids[k])], rows[k][i]), (ids[k][j % len(ids[k])], rows[k][j]), (ids[k + 1][j], rows[k + 1][j]), (ids[k + 1][i], rows[k + 1][i])]
            q = q[1:] if k == 0 else q
            q = q if (q[1][1] - q[0][1]).cross(q[2][1] - q[1][1]).y < 0 else q[::-1]
            part.face([a for a, _p in q], mat, None, True, [uv(p) for _a, p in q] if tile else None)


LAMP = popup()
RIGP["Headlight"] = LAMP[2]
for s, m in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m(LAMP[0]).build("body_panel_headlamp_" + s, body)
    m(LAMP[1]).build("body_panel_headlamp_%s_glass" % s, body, lambda p: (p.x, p.z))

# ---- doors: glass wound down, the little fixed pane before it stands -----------------------------------------------------------------
XC = .640                                                        # the card's face
V_A, V_B, V_C = Vector((.704, -.312, .782)), Vector((.720, -.020, .776)), Vector((.598, .042, 1.030))
for s, sx in (("L", 1), ("R", -1)):
    P = Part()
    skin.skin_part(P, ZONES["door_" + s], paint, back=lambda fi: "Interior", wall_mat="LampDark")
    ribbon(P, side_line(R_ST, CI["DF"], CI["DR"], .004, .004), .0032, .0010, "LampDark", sides=(sx,))
    be = [G[LAST][c] for c in range(CI["DF"], CI["DR"] + 1)]
    be[0], be[-1] = be[0].lerp(be[1], .06), be[-1].lerp(be[-2], .04)
    prof = [("Rubber", lambda p: (p.x - .001, p.z - .006)), ("Rubber", lambda p: (p.x - .006, p.z + .005)), ("Rubber", lambda p: (p.x - .020, p.z + .005)), ("Trim", lambda p: (p.x - .024, p.z - .002)),
            ("Trim", lambda p: (XC + .030, p.z - .004)), ("Leather", lambda p: (XC + .004, p.z - .026)), ("Seat", lambda p: (XC, p.z - .060)), ("Seat", lambda p: (XC + .002, .560)), ("Leather", lambda p: (XC - .004, .548)),
            ("Leather", lambda p: (XC + .002, .420)), ("Leather", lambda p: (XC + .030, .262))]
    rows = [[Vector((sx * f(p)[0], p.y, f(p)[1])) for p in be] for _m, f in prof]
    for k in range(len(rows) - 1):
        for i in range(len(be) - 1):
            look_face(P, [rows[k][i], rows[k][i + 1], rows[k + 1][i + 1], rows[k + 1][i]], prof[k + 1][0], (sx, 0, .5) if k == 0 else (-sx, 0, .9), k not in (3, 7))
    for i, d in ((0, -1), (-1, 1)):                              # the door's thickness at both ends
        col = [r[i] for r in rows]
        out_ = [flip_x(G[r][CI["DF"] if i == 0 else CI["DR"]], sx) - Vector((sx * .016, d * .010, 0)) for r in range(LAST, R_LI, -3)]
        out_ = [Vector((sx * abs(p.x), col[0].y if p.z > .7 else p.y, p.z)) for p in out_]
        for z0, z1 in zip((.262, .42, .56, .70), (.42, .56, .70, .762)):
            pick = lambda L__, z: min(L__, key=lambda p: abs(p.z - z))
            a, b = pick(out_, z0), pick(out_, z1)
            look_face(P, [Vector((sx * (XC + .012), col[0].y, z0)), Vector((sx * (XC + .012), col[0].y, z1)), Vector((b.x, b.y, z1)), Vector((a.x, a.y, z0))], "PanelCavity", (0, d, 0))
    g = Geo()
    lo, hi = sorted((sx * XC, sx * (XC - .052)))
    g.rbox((lo, -.155, .505), (hi, .235, .548), "Leather", .014, 2)                                            # armrest, the winder, the inner handle, a speaker
    g.cyl((sx * (XC + .002), .030, .440), (sx * (XC - .018), .030, .440), .016, "Dash", 8)
    g.bar((sx * (XC - .018), .030, .440), (sx * (XC - .022), .110, .468), .014, .010, "Dash", (1, 0, 0))
    g.rbox((lo + (0 if sx < 0 else .040), -.260, .600), (hi - (0 if sx > 0 else .040), -.170, .630), "Chrome", .005, 1)
    g.cyl((sx * (XC + .012), -.330, .390), (sx * (XC - .006), -.330, .390), .075, "Dash", 16)
    y0, z0 = .495, .655                                          # the outer handle: an oval cup with a bright flap
    fr_ = [on_side(y0 + .062 * math.cos(t), z0 + .0225 * math.sin(t)) for t in (2 * math.pi * i / 18 for i in range(18))]
    P.geo(g)
    for k_, lev, m_ in ((1.0, .0016, "LampDark"), (.80, .0050, "Chrome")):
        c_, n_ = on_side(y0 - (0 if k_ == 1 else .006), z0)
        q = [on_side(y0 - (0 if k_ == 1 else .006) + .062 * k_ * math.cos(t), z0 + .0225 * k_ * math.sin(t)) for t in (2 * math.pi * i / 18 for i in range(18))]
        c_ = flip_x(c_ + n_ * lev, sx)
        q = [flip_x(p + n * lev * (1 if k_ == 1 else .6), sx) for p, n in q]
        for a, b in zip(q, q[1:] + q[:1]):
            n = (a - c_).cross(b - c_)
            P.face([P.vert(p) for p in ((c_, a, b) if n.x * sx > 0 else (c_, b, a))], m_, None, False)
    g = Geo()                                                    # the small pane's black frame
    for a, b, w_ in ((V_A, V_C, .020), (V_B, V_C, .020), (V_A, V_B, .016)):
        g.bar(flip_x(a, sx), flip_x(b, sx), w_, .014, "Trim", (sx, 0, .4), .003)
    P.geo(g)
    P.build("body_panel_door_" + s, body)
    P = Part()
    a, b, c = (flip_x(p, sx) for p in (V_A, V_B, V_C))
    ab, bc, ca = (a + b) / 2, (b + c) / 2, (c + a) / 2
    for t in ((a, ab, ca), (ab, b, bc), (ca, bc, c), (ab, bc, ca)):
        n = (t[1] - t[0]).cross(t[2] - t[0])
        t = t if n.x * sx > 0 else t[::-1]
        P.face([P.vert(p) for p in t], "Glass", None, False)
        P.face([P.vert(p - Vector((sx * .003, 0, 0))) for p in t[::-1]], "Glass", None, False)
    P.build("body_panel_door_%s_glass" % s, body, lambda p: (p.y, p.z))

# mirrors: a round shell on a short foot at the door's front
g = Geo()
C_ = Vector((.828, -.070, .842))
rows = []
for f, k in ((-1.0, 0.02), (-.92, .38), (-.70, .70), (-.35, .92), (0, 1.0), (.12, .975)):
    rows.append([C_ + Vector((.082 * k * math.cos(t), f * .075 + .10 * .082 * k * math.cos(t), .054 * k * math.sin(t) * (1.0 if math.sin(t) > 0 else .92))) for t in (2 * math.pi * i / 20 for i in range(21))])
g.grid(rows, "CarPaint", lambda c: c - C_ - Vector((0, .02, 0)))
in_ = [C_ + (p - C_) * .93 + Vector((0, -.003, 0)) for p in rows[-1]]
g.grid([rows[-1], in_], "Trim", (0, 1, 0), smooth=False)
g.poly([p + Vector((0, -.003, 0)) for p in in_[:-1]], "Mirror", (0, 1, 0))
g.tube([(.768, -.085, .752), (.785, -.080, .785), (.815, -.072, .806)], .017, "CarPaint", 8)
bmesh.ops.remove_doubles(g.bm, verts=g.bm.verts[:], dist=1e-5)
cp.side_pair(g, "body_panel_mirror", body)

# ---- the folded top behind the seats: a padded cloth stack in a rubber edge -----------------------------------------------------------
XT, TOP = .700, Part()
loop = [G[LAST][c] for c in range(CI["DR"], CI["B1"] + 1)] + [D[0][i] for i in range(NX - 1, -1, -1)]      # the opening's edge, from the door back to the middle
g = Geo()
inn = [Vector((p.x, p.y, p.z)) for p in loop]
g.tube([flip_x(p + Vector((-.004 if p.x > .1 else 0, -.004, .004)), 1) for p in inn] + [flip_x(p + Vector((-.004 if p.x > .1 else 0, -.004, .004)), -1) for p in inn[-2::-1]], .0085, "Rubber", 6)
TOP.geo(g)
back_y = lambda x: float(np.interp(abs(x), [p.x for p in loop[::-1]], [p.y for p in loop[::-1]]))
back_z = lambda x: float(np.interp(abs(x), [p.x for p in loop[::-1]], [p.z for p in loop[::-1]]))
front_y = lambda x: .742 - .125 * sm((abs(x) - .585) / .11)
xs = np.array([0, .10, .20, .30, .40, .48, .55, .60, .64, .672, .694, .712])
us = [0, .04, .14, .26, .34, .42, .56, .66, .70, .75, .88, 1]
puff = [-.030, .002, .016, .019, .011, .019, .021, .017, .010, .014, .010, -.002]
net = []
for x in list(-xs[:0:-1]) + list(xs):
    y0, y1, z1 = front_y(x), back_y(x) - .004, back_z(x)
    k = 1 - sm((abs(x) - .56) / .15) * .75
    net.append([Vector((x, lerp(y0, y1, u), lerp(min(z1, .790), z1, u ** .8) + h_ * k)) for u, h_ in zip(us, puff)])
for a, b, xa, xb in zip(net, net[1:], np.linspace(0, 1, len(net)), np.linspace(0, 1, len(net))[1:]):
    for i in range(len(us) - 1):
        look_face(TOP, [a[i], b[i], b[i + 1], a[i + 1]], "Trim", (0, 0, 1), True, [ATLAS.uv("slats", xa, us[i]), ATLAS.uv("slats", xb, us[i]), ATLAS.uv("slats", xb, us[i + 1]), ATLAS.uv("slats", xa, us[i + 1])])
g = Geo()
fr_ = [r[0] for r in net]
g.grid([fr_, [Vector((p.x, p.y + .006, .600)) for p in fr_]], "Cloth", (0, -1, 0))
for s in (1, -1):                                                # the folded frame's hinge, bright
    g.rbox((s * .640 - .018, .640, .770), (s * .640 + .018, .760, .800), "TrimGrey", .006, 1)
g.tube([(-.560, .752, .800), (.560, .752, .800)], .012, "TrimGrey", 6)
TOP.geo(g)
TOP.build("body_soft_top", body)

print("PLATE rear between z %.3f and %.3f" % (G[R_AR][-1].z, G[R_HI][-1].z))

# ---- small parts on the body ------------------------------------------------------------------------------------------------
P = Part()
Q = Part()
round_lens(Q, -.640, .560, .0240, "LensAmber", RIGP["TurnSide"])
fit.absorb(P, Q)
fit.absorb(P, fit.mirror(Part, Q))
g = Geo()


def on_glass(x, up, out):
    """A point on the screen, 'up' metres along it above the visible glass's foot, 'out' off it."""
    for a, b in zip(W[0], W[0][1:]):
        if a.x <= abs(x) <= b.x:
            q = a.lerp(b, (abs(x) - a.x) / (b.x - a.x))
            n_ = (b - a).cross(way_).normalized()
            n_ = n_ if n_.z > 0 else -n_
            q = q + way_ * (.040 + up) + n_ * out
            return Vector((math.copysign(q.x, x), q.y, q.z)), n_


for xp, x0, x1 in ((.545, .020, .440), (-.010, -.500, -.090)):     # parked along the foot: the blade bends with the glass, the arm over it
    run = [on_glass(x, .020 + .012 * t, .013) for x, t in zip(np.linspace(x1, x0, 7), np.linspace(0, 1, 7))]
    for (a, na), (b, _n) in zip(run, run[1:]):
        g.bar(a, b, .014, .011, "Rubber", na, .002)
    (a, na), (b, nb_) = on_glass(xp, -.030, .012), run[3]
    b = b + nb_ * .010
    g.bar(a, b, .013, .007, "Trim", nb_, .002)
    g.cyl(a - na * .020, a + na * .008, .014, "Trim", 8)
p, n = on_hood(-.620, 1.365)
g.lathe([(-.002, .017), (.006, .016), (.014, .008), (.030, .006)], "Trim", p, n, 10)
g.cyl(p + n * .02, p + Vector((0, .045, .400)), .0032, "Chrome", 5, r1=.0020)
P.geo(g)
for r_, w_, m_, lev in ((.0640, .0026, "LampDark", .0022),):       # the filler's lid on the left wing
    c_ = (.668, 1.300)
    q = [[(lambda h_: h_[0] + h_[1] * lev)(on_hood(c_[0] + (r_ + d) * math.cos(t), c_[1] + (r_ + d) * math.sin(t))) for d in (-w_, w_)] for t in (2 * math.pi * i / 40 for i in range(40))]
    for a, b in zip(q, q[1:] + q[:1]):
        look_face(P, [a[0], b[0], b[1], a[1]], m_, (0, 0, 1), True)
P.build("body_details", body)
rig = cp.empty("LampRig", root)
for nm in ("Headlight", "TurnFront", "TurnSide", "Brake", "TurnRear", "Reverse"):
    RIGP[nm].build(nm + "_L", rig)
    fit.mirror(Part, RIGP[nm]).build(nm + "_R", rig)

g = Geo()                                                        # the tail pipe by itself: the garage changes it. On the car's right
EX = (-.490, 1.925, .197)
cp.exhaust_tip(g, EX, r=.033, length=.21, N=16)
Part().geo(g).build("body_exhaust", body)
cp.exhaust_mouth(1, EX, .033, body)

# ---- cabin -------------------------------------------------------------------------------------------------------------------------
it, PIC = Geo(), Part()
ZFL, YF, YB, X0 = .185, -.690, .735, .655
Y_A = AXF + RA + .015
it.poly([(-X0, YF + .06, ZFL), (X0, YF + .06, ZFL), (X0, YB, ZFL), (-X0, YB, ZFL)], "Carpet", (0, 0, 1))
it.grid([[(x, y, z) for x in (-X0, -.3, 0, .3, X0)] for y, z in ((YF + .06, ZFL), (YF - .02, .36), (YF, .740))], "Carpet", (0, 1, .2))
for s in (1, -1):
    it.grid([[(s * X0, y, ZFL) for y in (YF, -.3, .1, YB)], [(s * (X0 + .004), y, .262) for y in (YF, -.3, .1, YB)]], "Carpet", (-s, 0, 0))
    it.grid([[(s * (X0 + .004), y, .262) for y in (YF, -.3, .1, YB)], [(s * .775, y, .262) for y in (YF, -.3, .1, YB)]], "Trim", (0, 0, 1), smooth=False)        # the sill
    it.grid([[(s * (X0 + .006), y, z) for y in (YF, -.500)] for z in (.20, .765)], "Dash", (-s, 0, 0))                                                    # by the feet
    it.grid([[(s * a, .605, z) for a in (X0 - .015, .735)] for z in (.255, .752)], "Interior", (0, -1, 0), smooth=False)                                     # behind the door
    it.grid([[(s * (X0 - .015), y, z) for y in (.605, YB + .02)] for z in (ZFL, .800)], "Dash", (-s, 0, 0))
it.grid([[(x, y, z) for x in (-X0, -.3, 0, .3, X0)] for y, z in ((YB, ZFL), (YB, .56), (YB + .03, .640), (YB + .035, .795))], "Carpet", (0, -1, .1))
ZD = .772
cp.dashboard(it, -.470, -.215, ZD, .628, .420, cluster_x=.350, vents=False)
shelf = [(-1, i) for i in range(NX, 0, -2)] + [(1, i) for i in range(0, NX + 1, 2)]                                     # from the dashboard's top on to the screen's foot
it.grid([[Vector((s * min(W[0][i].x * .97, .665), W[0][i].y + .010, W[0][i].z - .014)) for s, i in shelf], [Vector((s * min(W[1][i].x * .97, .665), W[1][i].y + .018, min(W[1][i].z - .040, .790))) for s, i in shelf], [Vector((s * min(W[1][i].x * .97, .628), -.425, ZD - .002)) for s, i in shelf]], "Dash", (0, 0, 1))
for x in (-.545, .060, -.060, .545):                              # round vents, as on the car: two in the middle, one at each end
    y = -.212
    it.lathe([(-.004, .044), (.008, .042), (.010, .037), (.000, .034)], ["Dash", "Chrome", "Dash"], (x, y - .004, .690), (0, 1, .15), 16)
    it.disc((x, y - .003, .690), (0, 1, .15), .034, "LampDark", 14)
it.rbox((-.095, -.260, .440), (.095, -.196, .640), "TrimGrey", .010, 1)                                                  # radio and heater
it.rbox((-.080, -.200, .560), (.080, -.190, .610), "LampDark", .003, 1)
for x in (-.055, 0, .055):
    it.cyl((x, -.198, .500), (x, -.180, .500), .017, "Chrome", 10)
it.rbox((-.485, -.224, .600), (-.130, -.206, .690), "Leather", .012, 1)                                                  # the glove box side in leather
cp.steering_wheel(it, (.350, -.070, .725), tilt=21.0, r=.178, spokes=3, mat_name="Dash", column=.20)
it.slab((.350, -.062 - .028, .720 - .010), (1, 0, 0), (0, -math.sin(math.radians(21)), math.cos(math.radians(21))), (.062, .046, .018), "Dash", .012, 2)
A5, A_ = math.radians(5), math.radians(21)
for s in (1, -1):
    x, ys, zs, cu, bh = s * .350, .045, .375, .47, .47
    cp.seat(it, x, ys, zs, w=.470, cushion=cu, back_h=bh, recline=21.0, bolster=.048, headrest=False)
    up = Vector((0, math.sin(A_), math.cos(A_)))
    base = Vector((x, ys + cu - .03, zs - .03))
    it.slab(base + up * (bh + .070) + Vector((0, .040, 0)), (1, 0, 0), up, (.128, .105, .040), "Seat", .034, 3)                    # the head's part, one with the back
    v_ = Vector((0, math.cos(A5), -math.sin(A5)))
    c_ = Vector((x, ys + cu / 2 + .010, zs + .0030))
    uv = [ATLAS.uv("corner", a, b) for a, b in ((0, 0), (1, 0), (1, 1), (0, 1))]
    look_face(PIC, [c_ + Vector((a * .145, 0, 0)) + v_ * (b * .185) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))], "Trim", (0, 0, 1), False, uv)
    n = Vector((0, -math.cos(A_), math.sin(A_)))
    c_ = base + up * (bh * .53) + Vector((0, .0385, 0)) + n * (.11 * .42 + .0030)
    look_face(PIC, [c_ + Vector((a * .140, 0, 0)) + up * (b * .185) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))], "Trim", n, False, uv)
    it.bar((s * .600, .690, .770), (s * .590, .600, .300), .045, .004, "Belt" if "Belt" in cp.M else "Trim", (0, -1, .2))                    # the belt
it.rbox((-.092, -.240, ZFL), (.092, .640, .385), "Dash", .030, 2)                                                          # the tunnel, its lid, lever, handbrake
it.rbox((-.080, .250, .380), (.080, .620, .440), "Leather", .018, 2)
it.lathe([(0, .058), (.030, .036), (.075, .012)], "Leather", (0, -.050, .380), (0, .05, 1), 12)
it.cyl((0, -.050, .440), (0, -.035, .530), .007, "Chrome", 8)
it.ball((0, -.033, .545), .024, "Dash", 12, 7)
it.bar((-.062, .200, .400), (-.062, .010, .450), .026, .024, "Dash", (0, 0, 1), .008)
cp.rearview_mirror(it, (0.0, -.105, 1.068), w=.215, h=.056)
for x, w_ in ((.250, .05), (.330, .05), (.440, .035)):              # pedals
    it.slab((x, -.560, .330), (1, 0, 0), (0, .35, .94), (w_ / 2, .035, .006), "BeamSteel")
it.to_object("body_interior", body)
PIC.build("body_interior_pleats", body)

# ---- underside ------------------------------------------------------------------------------------------------------------
u_ = Geo()
tray(u_, AXF + RA, AXR - RA)
tray(u_, AXR + RA, 1.86)
for ax in (AXF, AXR):
    u_.poly([(-.505, ax - RA - .01, .200), (.505, ax - RA - .01, .200), (.505, ax + RA + .01, .200), (-.505, ax + RA + .01, .200)], "Underbody", (0, 0, -1))
u_.rbox((-.13, -1.38, .120), (.13, -.62, .185), "Chassis", .03)
u_.cyl((0, -.62, .150), (0, AXR - .12, .165), .030, "Chassis", 6)
u_.ball((0, AXR, .190), .080, "Chassis", 8, 4)
for s in (1, -1):
    u_.cyl((s * .08, AXR, .190), (s * .62, AXR, WR), .020, "Chassis", 8)
    for ax in (AXF, AXR):
        u_.cyl((s * .40, ax + .16, .185), (s * .61, ax, WR - .10), .020, "Chassis", 8)
        u_.cyl((s * .40, ax - .16, .185), (s * .61, ax, WR - .10), .020, "Chassis", 8)
u_.tube([(.16, -.95, .150), (.12, -.55, .128), (.12, .75, .128), (-.20, 1.05, .150), (-.20, 1.50, .175)], .024, "Exhaust", 6)
u_.rbox((-.420, 1.500, .135), (.120, 1.715, .230), "Exhaust", .045, 2)                                                       # the silencer lies across
u_.tube([(-.400, 1.610, .185), (-.470, 1.680, .190), (EX[0], 1.780, EX[2])], .026, "Exhaust", 8)
Part().geo(u_).build("body_under", body)

# ---- wheels: the seven-spoke alloy ---------------------------------------------------------------------------------------------
WW, RIM = .188, .188
af = cw.flange_a(WW)
wheel = dict(R=WR, W=WW, rim_R=RIM, N=36, rim_mat="Rim", barrel_mat="RimShade", tyre=dict(grooves=0, bulge=.007), valve=False,
             disc=dict(r=.128, a=af - .078, th=.020), caliper=dict(mat="EngineMetal"),
             face=[dict(kind="spokes", n=7, r0=.036, r1=RIM - .006, a0=af - .034, a1=af - .012, w0=.036, w1=.052, th=.026, mat="Rim", side_mat="RimShade", curve=.6),
                   dict(kind="ring", prof=[(af - .060, 0.0), (af - .060, .060), (af - .030, .058), (af - .030, 0.0)], mat="Rim", N=16),
                   dict(kind="cap", r=.030, a=af - .030, h=.009, mat="RimShade", shape="flat"),
                   dict(kind="lugs", n=4, r=.046, a=af - .031, mat="RimDark", size=.008, h=.010, phase=45.0)])
cw.add_wheels(root, wheel, wheel, .705, .714, AXF, AXR)

DIAL = (.350, ZD + .022)                                         # between the dials, and their height (cp.dashboard)
cg.finish(root, rig, NAME, OUT, (WR, WW, RIM), DIAL, interior=.80, panels=[p for p in cp.PANELS if p != "grille"])
cg.save(OUT)
