"""
The short mid-engined rally wedge of 1974 (rally-wedge), built from nothing:

  blender -b --python gen_rally_wedge.py -- <out .blend>

rally_wedge_shell.py holds the outer skin (one grid of quads whose lines are the car's own part lines); here it is divided into parts along
those lines (cargrid.py). What is this car's own: a nose that comes to an edge, with four round lamps on it and the pop-up lids shut behind
them; a black grille and two long lamps under that edge; a screen bent round like a visor; louvres in the bonnet and slats over the engine
between two buttresses; round tail lamps sunk in black rings under a tail that sweeps up into a wing; a hoop over the roof's end.
Game-ready: one texture (rally-wedge.png beside the .blend). No badges, no lettering, no plates.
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
import rally_wedge_shell as S
from caratlas import Atlas
from cargrid import Part, glow, picture, sheet, thin, lerp, sm
from rally_wedge_shell import CI, RI, NX, NR, NC, SK, AXF, AXR, WR, ZC, RA

Geo = cp.Geo
NAME = "rally-wedge"
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None
SPLIT = .53                                                      # the tail lamp: amber above this share of its height, red below


class Mine(Atlas):
    """This car's own pictures."""

    def _cooler(self, s, t):
        """The round tail lamp: amber over red, pressed in rings and rays, a dark rib between the two."""
        x, y = (s - .5) * 2, (t - .5) * 2
        r, a = np.hypot(x, y), np.arctan2(y, x)
        up = np.clip((t - SPLIT) / .012, 0, 1)[..., None]
        c = np.array((.40, .010, .012)) * (1 - up) + np.array((.62, .150, .018)) * up
        rib = np.clip(1.5 - 3 * np.abs(((r * 9) % 1) - .5), 0, 1) * .6 + np.clip(1.4 - 3 * np.abs(((a * 30 / math.pi) % 1) - .5), 0, 1) * .4
        c = c * ((.55 + .60 * rib) * (1.08 - .35 * r))[..., None]
        c = self._mix(c, (.03, .004, .004), self._band(t, SPLIT - .016, SPLIT + .016, .010))
        return self._mix(c, (.05, .008, .006), np.clip((r - .95) / .03, 0, 1))

    def _slats(self, s, t):
        """The clear half of the long front lamp: a silver bowl behind upright flutes."""
        flute = .5 + .5 * np.cos(s * 2 * math.pi * 26)
        c = np.array((.58, .60, .63)) * ((.50 + .34 * flute) * (.72 + .45 * np.sin(math.pi * np.clip(t, 0, 1))))[..., None]
        return self._mix(c, (.20, .21, .23), np.clip(1 - np.hypot((s - .27) * 5.2, t - .5) / .20, 0, 1))

    def _lamp(self, s, t):
        """The round driving lamps' glass and bowl: upright flutes, a brighter middle, a dark bulb behind it."""
        x, y = (s - .5) * 2, (t - .5) * 2
        r = np.hypot(x, y)
        flute = .5 + .5 * np.cos(x * 34)
        c = np.array((.60, .62, .65)) * ((.46 + .36 * flute) * (1.10 - .45 * r))[..., None]
        c = self._mix(c, (.86, .87, .88), np.clip(1 - np.abs(r - .52) / .10, 0, 1) * .45 * flute)
        c = self._mix(c, (.16, .17, .19), np.clip(1 - r / .20, 0, 1))
        return self._mix(c, (.22, .23, .25), np.clip((r - .90) / .07, 0, 1))


cp.reset()
ATLAS = Mine(NAME)
cg.materials(ATLAS, TrimGrey=((0.030, 0.031, 0.033), 0.0, 0.70), Gloss=((0.0065, 0.0065, 0.0075), 0.0, 0.2), BeamSteel=((0.50, 0.52, 0.55), 0.0, 0.50),
             Seat=((0.045, 0.045, 0.050), 0.0, 0.70), Cage=((0.60, 0.61, 0.62), 0.0, 0.45), Belt=((0.42, 0.030, 0.026), 0.0, 0.70),
             Rim=((0.60, 0.43, 0.16), 0.5, 0.38), Pipe=((.20, .20, .21), 0.0, .5))
hl.materials()
root = cp.empty(NAME)
LAST = NR - 1

# ---- the whole skin, both sides ------------------------------------------------------------------------------------------
G = S.ring()
T = S.top(G)
print("FAIR moved", ["%.1f mm" % (d * 1000) for d in S.FAIRED])
W = S.side(G, T)
skin = cg.Skin(S)
skin.ring = G
skin.add(G, "ring")
skin.add(T, "top")                                               # row j is ring column NX + j
skin.add(W, "side", CI["DF"])
R_SI, R_G0, R_AR, R_FL, R_SH, R_H1, R_H2 = (RI[k] for k in ("si", "g0", "ar", "fl", "sh", "h1", "h2"))
C_BO, C_SL, C_LID = CI["P0"] + 2, CI["RF"], CI["BZ"]             # where the bonnet, the slats, the engine's lid begin
I_BUT = NX - 1                                                   # the buttress' inner edge


def crease(row, a, b):
    skin.sharpen([G[row][c] for c in range(CI[a], CI[b] + 1) if G[row][c] is not None])


for r_ in (R_SI, R_AR):
    crease(r_, "F0", "A0")
    crease(r_, "A1", "B0")
    crease(r_, "B1", "R0")
crease(R_G0, "F0", "P0")
crease(R_SH, "F0", "A0")
crease(R_SH, "HR", "RF")
crease(R_SH, "RS", "R0")
crease(LAST, "DF", "BX")
skin.sharpen([G[r][CI["K"]] for r in range(R_SH + 1)])
skin.sharpen([G[r][CI["TC"]] for r in range(R_SH + 1)])
skin.sharpen([T[c - NX][NX] for c in range(CI["DF"], CI["WT"] + 1)])
for c in ("HR", "DF", "WT", "CF", "BY"):
    skin.sharpen(T[CI[c] - NX])
skin.sharpen([T[c - NX][I_BUT] for c in range(CI["CF"], CI["BY"] + 1)])


# ---- which cell belongs to what -------------------------------------------------------------------------------------------
def zone(f):
    _v, tag, r, c, sx = f
    s = "_L" if sx > 0 else "_R"
    if tag == "ring":
        if R_SI <= r < R_AR and c < NX:
            return "grille"
        if R_G0 <= r < R_AR and NX <= c < CI["K"]:
            return "corner" + s
        if r < R_AR and c < CI["A0"]:
            return "bumper_front"
        if CI["DF"] <= c < CI["DR"] and r >= R_SI:
            return "door" + s
        if CI["P0"] <= c < CI["P1"] and R_H1 <= r < R_H2:
            return "popup" + s
        if CI["TC"] <= c < CI["LI"] and R_AR <= r < R_SH:
            return "taillamp" + s
        if c >= CI["LI"] and r < R_SI + 2 and r >= 0:
            return "valance"
        if c >= CI["B1"] and r < R_AR:
            return "bumper_rear"
        if c >= CI["LI"] and r >= R_SH:
            return "boot"
        return "body"
    if tag == "top":                                             # its rows are the ring's columns, its columns run out from the middle
        cc = r + NX
        if C_BO <= cc < CI["HR"]:
            return "bonnet"
        if CI["DF"] <= cc < CI["WT"] and c < NX - 1:
            return "glass_front"
        if C_SL <= cc < CI["BY"] - 1 and c < I_BUT:
            return "slope"
        return "boot" if cc >= C_LID else "body"
    if 1 <= r < SK - 2 and CI["GS"] <= c < CI["DR"]:
        return "doorglass" + s
    if CI["DF"] <= c < CI["DR"] and r < SK - 2:
        return "door" + s
    return "body"


skin.close(zone)
V, F, ZONES = skin.V, skin.F, skin.zones
seat, left, cell = skin.seat, skin.left, skin.cell
BACK = Vector((0, 1, 0))
AT = {}                                                          # skin point -> (row, column, side) of the ring
for r_ in range(NR):
    for c_ in range(NC):
        if G[r_][c_] is not None:
            for sx in (1, -1):
                AT.setdefault(skin.vid((sx * G[r_][c_].x, G[r_][c_].y, G[r_][c_].z)), (r_, c_, sx))
BVH = BVHTree.FromPolygons([tuple(v) for v in V], [f[0] for f in F])


def whole(v, fi):
    """A ring point laid flat, both sides of the car at once: its place across the car, its height."""
    return V[v].x, V[v].z


def hit(at, way):
    """(point, outward normal) where a ray meets the skin."""
    p, n, _i, _d = BVH.ray_cast(Vector(at), Vector(way).normalized(), 6.0)
    return p, (n if n.dot(Vector(way)) < 0 else -n)


on_hood = lambda x, y: hit((x, y, 3), (0, 0, -1))
on_side = lambda y, z: hit((3, y, z), (-1, 0, 0))
on_nose = lambda x, z: hit((x, -4, z), (0, 1, 0))
on_tail = lambda x, z: hit((x, 4, z), (0, -1, 0))


def paint(fi):
    """Paint; black: the screen's cowl, the seal along the side window's foot."""
    _v, t, r, c, _s = F[fi]
    if t == "top" and r + NX == CI["WM"]:
        return "Trim"
    if t == "side" and r == 0 and CI["DF"] <= c < CI["DR"]:
        return "Trim"
    return "CarPaint"


def look_face(part, ps, mat, look, smooth=False):
    """A quad that looks along 'look'."""
    n = (ps[2] - ps[0]).cross(ps[3] - ps[1])
    part.face([part.vert(p) for p in (ps if n.dot(look) > 0 else ps[::-1])], mat, None, smooth)


def tray(g, row, ax0, ax1):
    """The flat underside between a run of the ring's lowest points."""
    pts = sorted([p for p in row if p is not None and p.x > .10 and ax0 - .03 <= p.y <= ax1 + .02], key=lambda p: p.y)
    keep_ = [pts[0]]
    for p in pts[1:]:
        if p.y - keep_[-1].y > .004:
            keep_.append(p)
    if len(keep_) > 1:
        g.grid([[(-p.x + .004, p.y, p.z + .010) for p in keep_], [(p.x - .004, p.y, p.z + .010) for p in keep_]], "Underbody", (0, 0, -1), smooth=False)


def drawn(st, part, L, mat, depth, inside=None):
    """An opening of any drawn outline L in the seat's cells: each of its points is tied to the nearest corner of the border, in order all
    the way round (the least sum of squares), so that no face of the strip between them reaches over the opening."""
    area = lambda q: float(np.sum(q[:, 0] * np.roll(q[:, 1], -1) - q[:, 1] * np.roll(q[:, 0], -1)))
    assert area(L) * area(st.P) > 0, "the outline runs the other way round"
    n, nb = len(L), len(st.P)
    D = ((L[:, None, :] - st.P[None, :, :]) ** 2).sum(2)
    k0 = int(np.argmin(D[0]))
    D = D[:, [(k0 + j) % nb for j in range(nb)]]
    cost, came = D[0] + 1e3 * (np.arange(nb) > 0), []
    for i in range(1, n):
        best = np.minimum.accumulate(cost)
        came.append([int(np.argmin(cost[:j + 1])) for j in range(nb)])
        cost = best + D[i]
    j = int(np.argmin(cost))
    tags = [j]
    for row in came[::-1]:
        j = row[j]
        tags.append(j)
    st.opening(part, L, [k0 + j for j in tags[::-1]], mat, depth=depth, inside=inside)


def dense(pts, step):
    """A closed outline with points at least every 'step'."""
    out = []
    for a, b in zip(pts, pts[1:] + pts[:1]):
        k = max(1, int(math.ceil(math.dist(a, b) / step)))
        out += [(lerp(a[0], b[0], i / k), lerp(a[1], b[1], i / k)) for i in range(k)]
    return np.array(out)



def clamp(st, L, d=.004):
    """A drawn outline kept d inside its cells."""
    B_ = st.inset(st.P, d)
    out_ = []
    def inside(q):
        n = False
        for a, b in zip(B_, np.roll(B_, -1, 0)):
            if (a[1] > q[1]) != (b[1] > q[1]) and q[0] < (b[0] - a[0]) * (q[1] - a[1]) / (b[1] - a[1]) + a[0]:
                n = not n
        return n
    moved = 0.0
    for q in np.asarray(L, float):
        if not inside(q):
            best = None
            for a, b in zip(B_, np.roll(B_, -1, 0)):
                u = b - a
                t = max(0.0, min(1.0, float(np.dot(q - a, u) / max(1e-12, np.dot(u, u)))))
                p = a + u * t
                e = float(np.linalg.norm(p - q))
                if best is None or e < best[0]:
                    best = (e, p)
            moved = max(moved, best[0])
            q = best[1]
        if not out_ or np.linalg.norm(out_[-1] - q) > 1.5e-3:
            out_.append(q)
    if np.linalg.norm(out_[0] - out_[-1]) < 1.5e-3:
        out_.pop()
    print("OUTLINE moved in by up to %.1f mm" % (moved * 1000))
    return np.array(out_)


def soft(pts, radii, step=.04, n=4):
    """A closed outline with rounded corners, points at least every 'step'."""
    return dense([(p.x, p.y) for p in sk.round_poly(list(pts), radii if isinstance(radii, (list, tuple)) else [radii] * len(pts), n)], step)


# ---- body -----------------------------------------------------------------------------------------------------------------
def body_back(fi):
    _v, t, r, c, _s = F[fi]
    return "CarPaint" if t == "ring" and not (CI["HR"] <= c < CI["B0"]) else "Interior"


def no_back(fi):
    _v, t, r, c, _s = F[fi]
    return t == "ring" and (CI["DF"] <= c < CI["DR"]) and r < R_SI


B = Part()
OPEN = [fi for z in ("glass_front", "taillamp_L", "taillamp_R", "slope") for fi in ZONES[z]]
INF, INR, _bc = Part(), Part(), Part()                           # inner front, inner rear; the cabin's lining
_bf, _br = Part(), Part()


def back_home(fi):
    _v, t, r, c, _s = F[fi]
    if t == "ring" and c < CI["HR"] or t == "top" and r + NX < CI["HR"]:
        return _bf
    if t == "ring" and c >= CI["B0"] or t == "top" and r + NX >= CI["BY"]:
        return _br
    return _bc


with skin.holes(OPEN):
    POS = skin.skin_part(B, ZONES["body"], paint, flange=0.018, wall_mat="LampDark", back=body_back, skip_back=no_back, back_to=back_home)
for z_ in ("popup_L", "popup_R"):                                 # the pots of the pop-up lamps; their lids belong to the lamps
    skin.recess(B, ZONES[z_], .060, "LampDark", "LampDark", push=Vector((0, 0, -1)))
fit.absorb(B, _bc.coarse(.5))
fit.absorb(INF, _bf)
fit.absorb(INR, _br)

# the flange under the hard line at the nose and the tail follows the undercut below it, it does not stand out before it
for i, p in enumerate(B.v):
    if p.y < -1.68 and .390 < p.z < .4338:
        q = on_nose(p.x, min(p.z, .428))[0]
        if q is not None and p.y < q.y + .012:
            B.v[i] = Vector((p.x, q.y + .012, p.z))
    elif p.y > 1.80 and .465 < p.z < .4965:
        q = on_tail(p.x, min(p.z, .490))[0]
        if q is not None and p.y > q.y - .012:
            B.v[i] = Vector((p.x, q.y - .012, p.z))
# behind the gap between the door and the body: without it the sky shows through
post = [(G[r][CI["DR"]], (G[r][CI["DR"] + 1] - G[r][CI["DR"] - 1]).normalized()) for r in range(R_SI, NR)] + [(W[r][CI["DR"] - CI["DF"]], (W[r][CI["DR"] + 1 - CI["DF"]] - W[r][CI["DR"] - 1 - CI["DF"]]).normalized()) for r in range(1, SK)]
for sx in (1, -1):
    for out_ in (True, False):
        rows_ = []
        for i, (p, along_) in enumerate(post):
            a, b = post[max(0, i - 1)][0], post[min(len(post) - 1, i + 1)][0]
            n = along_.cross(b - a).normalized()
            q = [p + along_ * d - n * (.024 if out_ else .040) for d in (-.034, .030)]
            rows_.append([B.vert((sx * v.x, v.y, v.z)) for v in q])
        for a, b in zip(rows_, rows_[1:]):
            q = [a[0], a[1], b[1], b[0]]
            B.face(q if (sx > 0) == out_ else q[::-1], "LampDark" if out_ else "Interior", None, not out_)

# ---- windscreen, the engine's slats ----------------------------------------------------------------------------------------
glass = {}
foot, head = T[CI["DF"] - NX][0], T[CI["WT"] - NX][0]
P = Part()
skin.window(ZONES["glass_front"], B, P, skin.on_plane((1, 0, 0), head - foot), .004, .030, "Trim", .015, .0042, band=.018, n=14, rows=4)
glass["body_glass_front"] = (P, lambda p: (p.x, p.z * 1.4))
skin.recess(B, ZONES["slope"], .050, "LampDark", "LampDark")
LEAN = Vector((-.455, 0, .890)).normalized()                      # the side windows' tumblehome
RIGP = {k: Part() for k in ("Headlight", "TurnFront", "TurnSide", "Brake", "TurnRear", "Reverse")}

# ---- tail lamps: round, sunk in a black ring -------------------------------------------------------------------------------------
LX, LZ, LR, RR = .632, .642, .090, .121                           # their middle, the glass' and the ring's radius
Q = Part()
st = seat(left(ZONES["taillamp_L"]), whole)
circle = lambda r, n=36: np.array([(LX + r * math.cos(2 * math.pi * k / n), LZ + r * math.sin(2 * math.pi * k / n)) for k in range(n)])
L = circle(RR)
L = L if float(np.sum(st.P[:, 0] * np.roll(st.P[:, 1], -1) - st.P[:, 1] * np.roll(st.P[:, 0], -1))) > 0 else L[::-1]
drawn(st, Q, clamp(st, L, .006), "CarPaint", .010)
g, g2, g3 = Geo(), Geo(), Geo()
face_y = on_tail(LX, LZ)[0].y
C0 = Vector((LX, face_y, LZ))
g.lathe([(-.075, RR + .001), (.002, RR + .001), (.004, RR - .003), (.001, RR - .008), (-.028, LR + .010), (-.030, LR + .004), (-.024, LR + .001), (-.030, LR - .002)],
        ["LampDark", "LampDark", "TrimGrey", "TrimGrey", "TrimGrey", "TrimGrey", "TrimGrey"], C0, (0, 1, 0), 32)
Q.geo(g)


def round_face(Q_, mat, at, look, r, lev, tile=None, lo=-2.0, hi=2.0, n=24, rings=(0, .55, 1)):
    """A round face, crowned by lev(share of the radius), between two heights lo..hi (shares of the radius); tile: its picture."""
    look = Vector(look).normalized()
    across = Vector((0, 0, 1)).cross(look).normalized()
    up = look.cross(across)
    def row(z):
        w = math.sqrt(max(0.0, 1 - z * z))
        return [(w * math.cos(math.pi * k / 10), z) for k in range(10, -1, -1)]
    z0, z1 = max(-1.0, lo), min(1.0, hi)
    if lo <= -1 and hi >= 1:
        cells = []
        for i in range(n):
            a, b = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            for f0, f1 in zip(rings, rings[1:]):
                w = [(f0, a), (f1, a), (f1, b), (f0, b)] if f0 else [(0, a), (f1, a), (f1, b)]
                cells.append([(f * math.cos(t), f * math.sin(t)) for f, t in w])
    else:
        a0, a1 = math.asin(z0), math.asin(z1)
        rows = [row(math.sin(lerp(a0, a1, k / 6))) for k in range(7)]
        cells = [[a[i], a[i + 1], b[i + 1], b[i]] for a, b in zip(rows, rows[1:]) for i in range(10)]
    for q in cells:
        q = [p for i, p in enumerate(q) if math.dist(p, q[i - 1]) > 1e-5]
        if len(q) < 3:
            continue
        ps = [Vector(at) + across * (x * r) + up * (z * r) + look * lev(math.hypot(x, z)) for x, z in q]
        tx = [ATLAS.uv(tile, .5 + .49 * x, .5 + .49 * z) for x, z in q] if tile else None
        if (ps[1] - ps[0]).cross(ps[2] - ps[0]).dot(look) < 0:
            ps.reverse()
            tx = tx and tx[::-1]
        Q_.face([Q_.vert(p) for p in ps], mat, None, True, tx)


crown = lambda up=0.0: (lambda f: -.026 + up + .012 * (1 - f * f))
round_face(Q, "Trim", C0, (0, 1, 0), LR, crown(), "cooler")
mid = 2 * SPLIT - 1
round_face(RIGP["Brake"], "LampShell", C0, (0, 1, 0), LR * .97, crown(.003), lo=-1, hi=mid - .03)
round_face(RIGP["TurnRear"], "LampShell", C0, (0, 1, 0), LR * .97, crown(.003), lo=mid + .03, hi=1)
FL_ = Part()                                                     # the lamp's back, seen from inside the tail
g = Geo()
g.lathe([(-.075, RR + .003), (-.090, .070), (-.090, 0)], "PanelCavity", C0, (0, 1, 0), 16)
g.lathe([(.0, RR + .003), (-.075, RR + .003)], "PanelCavity", C0, (0, 1, 0), 16)
FL_.geo(g)
fit.absorb(INR, FL_)
fit.absorb(INR, fit.mirror(Part, FL_))
# the reversing lamps: small clear boxes on the tail's face
g, gl = Geo(), Geo()
x0, x1, z0, z1 = .355, .465, .618, .682
ps = [on_tail(x, z)[0] for x, z in ((x0, z0), (x1, z0), (x1, z1), (x0, z1))]
o_ = max(p.y for p in ps)
g.rbox((x0, o_ - .030, z0), (x1, o_ + .010, z1), "Trim", .006, 2)
Q.geo(g)
for k, (mat_, lev_, to) in enumerate((("Trim", .0112, Q), ("LampShell", .0150, RIGP["Reverse"]))):
    n_ = 6
    for i in range(n_):
        a, b = lerp(x0 + .007, x1 - .007, i / n_), lerp(x0 + .007, x1 - .007, (i + 1) / n_)
        q = [(a, z0 + .007), (b, z0 + .007), (b, z1 - .007), (a, z1 - .007)]
        ps = [Vector((x, o_ + lev_, z)) for x, z in q][::-1]
        to.face([to.vert(p) for p in ps], mat_, None, False, [ATLAS.uv("lamp", lerp(.24, .76, (x - x0) / (x1 - x0)), lerp(.60, .84, (z - z0) / (z1 - z0))) for x, z in q][::-1] if k == 0 else None)
fit.absorb(B, Q)
fit.absorb(B, fit.mirror(Part, Q))

def follow(part, pos):
    """A panel's corner where a gap meets a lamp's opening is drawn in by the gap, the opening's strip was built to the skin's own corner:
    its points are put where the panel's are, else a hair-thin wedge stays open between the two."""
    key = lambda p: (round(p.x, 5), round(p.y, 5), round(p.z, 5))
    to = {key(V[v]): p for v, (p, _n, d) in pos.items() if d.length > 1e-9}
    n = 0
    for i, p in enumerate(part.v):
        if key(p) in to:
            part.v[i] = to[key(p)].copy()
            n += 1
    print("FOLLOW %d points moved onto the panel's corners" % n)


follow(B, POS)

# ---- wheel arches: the skin's edge turned in, a liner, the inner wall ------------------------------------------------------
XW = .520
LIP_F, LIP_R = Part(), Part()                                     # the arches' edges on the bumpers: they come off with them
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
            for flip in (False, True):
                J_ = B if not flip else I_
                tri = [m2[i], m2[i + 1], Vector((sx * XW, ax, ZC - .06))]
                n = (tri[1] - tri[0]).cross(tri[2] - tri[0])
                if (n.x * sx < 0) != flip:
                    tri.reverse()
                J_.face([J_.vert(p) for p in tri], "LampDark" if not flip else "Underbody", None, False)


# ---- what is only seen with parts gone: plain shapes, the detail drawn in the atlas ---------------------------------------
_nose, _tail = S.across("si"), S.across("si", False)
nose = lambda x: _nose(abs(x))
tail = lambda x: _tail(abs(x))
Z_BAY, X_BAY, Y_RAD, Y_FW = .330, .430, -1.500, -.800
y_b0 = T[C_BO - NX][0].y
g = Geo()
for sx in (1, -1):                                               # the front hold's sides under the bonnet's edge
    rows = []
    for c in thin(range(C_BO, CI["HR"] + 1), 8):
        e = G[LAST][c]
        rows.append([Vector((sx * (e.x + .012), e.y, e.z - .016)), Vector((sx * (e.x - .014), e.y, e.z - .024)), Vector((sx * X_BAY * .97, e.y, e.z - .070)), Vector((sx * X_BAY * .97, e.y, Z_BAY))])
    sheet(g, rows, "CarPaint", lambda c, sx=sx: Vector((-sx, 0, .6)))
g.poly([(-X_BAY, -1.60, Z_BAY), (X_BAY, -1.60, Z_BAY), (X_BAY, Y_FW, Z_BAY), (-X_BAY, Y_FW, Z_BAY)], "Underbody", (0, 0, 1))
sheet(g, [[Vector((x, y - .004 * abs(x), z)) for x in (-.43, -.2, 0, .2, .43)] for y, z in ((Y_FW + .03, .752), (Y_FW + .02, .60), (Y_FW + .02, Z_BAY))], "CarPaint", (0, -1, 0), other="Interior")
fr_ = [Vector((x, y_b0 - .012 + .036 * (abs(x) / .42) ** 2, on_hood(x, y_b0 - .012)[0].z - .018)) for x in np.linspace(-.42, .42, 7)]
sheet(g, [fr_, [Vector((p.x, p.y + .030, p.z - .010)) for p in fr_], [Vector((p.x, p.y + .030, Z_BAY)) for p in fr_]], "CarPaint", (0, 1, .4))
g.torus((0, -1.190, .455), Vector((0, .12, 1)), .205, .062, "Rubber", 20, 8)                                                     # the spare lying in the nose
g.lathe([(.026, .146), (.008, .134), (.006, .060), (.022, .050), (.022, 0)], "BeamSteel", (0, -1.190, .455), Vector((0, .12, 1)), 16)
g.box((.255, -1.02, Z_BAY), (.400, -.860, .560), "Battery")
g.cyl((-.330, -.94, Z_BAY), (-.330, -.94, .560), .055, "EnginePlastic", 10)
for s in (1, -1):                                                # frame legs and crush cans behind the front panel
    lo, hi = sorted((s * .400, s * .480))
    g.box((lo, -1.640, .300), (hi, AXF - RA - .02, .400), "CarPaint")
    g.box((lo + .008, nose(.44) + .060, .308), (hi - .008, -1.640, .392), "EngineMetal")
sheet(g, [[Vector((x, -1.590 + .10 * (abs(x) / .62) ** 2, z)) for x in np.linspace(-.62, .62, 7)] for z in (.250, .480)], "CarPaint", (0, -1, 0))
fs = g.sweep([Vector((x, nose(x) + .055, .352)) for x in np.linspace(-.560, .560, 9)], [(0.020, 0.036), (0.004, 0.010), (0.004, -0.010), (0.020, -0.036), (-0.018, -0.036), (-0.018, 0.036)], "BeamSteel", up=(0, 0, 1))
g.shade(35, fs)
INF.geo(g)
for s in (1, -1):                                                # the radiator lies behind the grille
    a, b = sorted((0.0, s * .380))
    picture(INF, "rad", [(a, -1.612, .262), (b, -1.612, .262), (b, -1.606, .440), (a, -1.606, .440)], s < 0)

# ---- under the engine's lid: the six across, its tub; behind the lower tail: a frame and the silencer
Z_TUB, XB, Y_B0, Y_B1 = .400, .430, 1.290, 1.790
bg = Geo()
for sx in (1, -1):
    rows = []
    for c in range(C_LID, CI["LI"] + 1):
        e = G[LAST][c]
        rows.append([Vector((sx * (e.x + .010), e.y, e.z - .016)), Vector((sx * (e.x - .014), min(e.y, 1.79), e.z - .024)), Vector((sx * XB * .97, min(e.y, 1.78), e.z - .070)), Vector((sx * XB * .97, min(e.y, 1.78), Z_TUB))])
    sheet(bg, rows, "CarPaint", lambda c, sx=sx: Vector((-sx, 0, .6)))
row_t = [Vector((x, 0, 0)) for x in np.linspace(-.415, .415, 7)]
sheet(bg, [[Vector((p.x, on_tail(p.x, .76)[0].y - .006, .778)) for p in row_t], [Vector((p.x, 1.820, .770)) for p in row_t], [Vector((p.x, 1.800, Z_TUB)) for p in row_t]], "CarPaint", (0, -1, .4), other="PanelCavity")
sheet(bg, [[Vector((p.x, Y_B0 - .006, .862)) for p in row_t], [Vector((p.x, Y_B0 - .002, .830)) for p in row_t]], "CarPaint", (0, 1, .3))
bg.poly([(-XB, .80, Z_TUB), (XB, .80, Z_TUB), (XB, 1.80, Z_TUB), (-XB, 1.80, Z_TUB)], "EngineBay", (0, 0, 1))
for s in (1, -1):                                                # the engine's room goes on forward under the slats
    sheet(bg, [[Vector((s * XB * 1.02, y, z)) for y in (.72, 1.02, 1.32)] for z in (Z_TUB, .845)], "PanelCavity", (-s, 0, 0))
sheet(bg, [[Vector((x, .72, z)) for x in (-XB, 0, XB)] for z in (Z_TUB, .900)], "PanelCavity", (0, 1, 0))
bg.box((-.300, 1.02, .30), (.300, 1.420, .560), "EngineBlock")
for s, y0 in ((-1, 1.100), (1, 1.345)):                           # two banks across the car, crackle red covers
    bg.box((-.260, y0 - .062, .555), (.260, y0 + .062, .640), "EngineBlock")
    bg.box((-.250, y0 - .055, .640), (.250, y0 + .055, .682), "EngineCoverRed")
for k in range(3):                                               # three twin carburettors' trumpets between them
    for d in (-.030, .030):
        x = -.170 + .170 * k + d
        bg.cyl((x, 1.222, .600), (x, 1.222, .735), .023, "EngineBright", 8, r1=.029)
        bg.tube([(x, 1.400, .600), (x, 1.470, .560), (x * .9, 1.500, .440)], .017, "EngineHeader", 5)
bg.box((-.390, 1.500, Z_TUB), (-.250, 1.690, .580), "Battery")
bg.cyl((.330, 1.600, Z_TUB), (.330, 1.600, .640), .075, "EngineMetal", 12)
bg.box((-.200, 1.560, Z_TUB), (.200, 1.760, .530), "EnginePlastic")
sheet(bg, [[Vector((x, 1.625 - .03 * (abs(x) / .66) ** 2 + (z - .28) * .60, z)) for x in np.linspace(-.66, .66, 7)] for z in (.300, .560)], "CarPaint", (0, 1, 0))
for s in (1, -1):
    lo, hi = sorted((s * .470, s * .560))
    bg.box((lo, AXR + RA + .02, .330), (hi, 1.760, .430), "EngineMetal")
bg.cyl((-.360, 1.545, .318), (.360, 1.545, .318), .062, "Exhaust", 14)
INR.geo(bg)

body = B.build("body", root)
for nm, (P, uv) in glass.items():
    P.build(nm, body, uv)
INF.build("body_inner_front", body)
INR.build("body_inner_rear", body)


# ---- panels ---------------------------------------------------------------------------------------------------------------
def louvres(P, at, n, u0, u1, high, fill=.66, mat="CarPaint"):
    """n louvres pressed up out of the panel: at(f, u) -> (point, normal), f from the open edge of the first to the far end."""
    for k in range(n):
        f0, f1 = (k + .10) / n, (k + .10 + fill) / n
        a, b, c, d = at(f0, u0), at(f0, u1), at(f1, u1), at(f1, u0)
        tp = [a[0] + a[1] * high, b[0] + b[1] * high, c[0] + c[1] * .0006, d[0] + d[1] * .0006]
        lo = [a[0] + a[1] * .0006, b[0] + b[1] * .0006]
        look_face(P, tp, mat, a[1], True)
        look_face(P, [lo[0], lo[1], lo[1].lerp(tp[1], .68), lo[0].lerp(tp[0], .68)], "LampDark", a[0] - d[0])
        look_face(P, [lo[0].lerp(tp[0], .68), lo[1].lerp(tp[1], .68), tp[1], tp[0]], mat, a[0] - d[0])
        for p_, q_, e_ in ((lo[0], tp[0], d), (lo[1], tp[1], c)):
            way = (a[0] - b[0]) if e_ is d else (b[0] - a[0])
            m = (lo[1] - lo[0]).normalized() * (.004 if e_ is d else -.004)
            for f in ((p_, q_, e_[0] + e_[1] * .0006),):
                n_ = (f[1] - f[0]).cross(f[2] - f[0])
                P.face([P.vert(v) for v in (f if n_.dot(way) > 0 else f[::-1])], mat, None, False)


P = skin.panel(ZONES["bonnet"], paint, wall_mat="LampDark")
for i in range(4):
    x = -.291 + .194 * i
    louvres(P, lambda f, u: on_hood(u, lerp(-1.075, -1.515, f)), 11, x - .084, x + .084, .0135)
for s in (1, -1):                                                # its pins
    for y in (-1.545, -1.020):
        p, n = on_hood(s * .388, y)
        g = Geo()
        g.lathe([(.0005, .016), (.0035, .014), (.004, .006), (.011, .005), (.012, .0)], ["Trim", "Trim", "BeamSteel", "BeamSteel"], p, n, 10)
        P.geo(g)
P.build("body_panel_bonnet", body)
cp.PROTECT.append("body_panel_bonnet")


# front panel under the nose's edge: the slatted grille, a long lamp in each corner, amber outside and clear inside
def mesh_uv(qs):
    return ATLAS.mesh_uv([(q[0] * .72, q[1] * .72) for q in qs])


P, GR = Part(), Part()
with skin.holes(ZONES["grille"] + ZONES["corner_L"] + ZONES["corner_R"]):
    skin.skin_part(P, ZONES["bumper_front"], paint, back="PanelCavity", flange=.010, wall_mat="LampDark")
st = seat(ZONES["grille"], whole)
LG = clamp(st, soft([(-.392, .290), (.392, .290), (.412, .416), (-.412, .416)], .012, .06), .0045)
drawn(st, P, LG, "CarPaint", .022)
st.ring(GR, [(st.inset(LG, .0012), -.0045), (st.inset(LG, .0070), -.0065), (st.inset(LG, .0085), -.0220)], "TrimGrey", smooth=False)
st.ladder(GR, st.inset(LG, .0014), 10, 3, "LampDark", lambda q, e, x, f: -.0420, close=False, exact=True)
st.ring(GR, [(st.inset(LG, .0014), -.0080), (st.inset(LG, .0014), -.0420)], "LampDark", smooth=False)
g = Geo()
for k in range(5):                                               # five bars across
    z = .309 + .022 * k
    w_ = lerp(.390, .406, k / 4)
    pts = [on_nose(x, z)[0] + Vector((0, .015, 0)) for x in np.linspace(-w_, w_, 7)]
    for a, b in zip(pts, pts[1:]):
        g.bar(a, b, .016, .005, "TrimGrey", (0, .35, 1))
GR.geo(g)
k = Part()
for fi in ZONES["grille"]:
    k.face([k.vert(V[v] + BACK * .050) for v in reversed(F[fi][0])], "PanelCavity")
fit.absorb(GR, k.coarse(.15))
GR.build("body_panel_grille", body)
H, L_ = Part(), Part()
st, N, lev, (cut_, args) = skin.lamp_unit(H, L_, left(ZONES["corner_L"]), .012, Vector((-.10, .97, .22)).normalized(), .034, "slats", 9, "GlassLamp", split=.46)
RIGP["Headlight"], RIGP["TurnFront"] = Part(), Part()
st.ladder(RIGP["Headlight"], N, 7, [0, .12, .88, 1], "LampShell", glow(lev), keep=lambda x, f: x < cut_ - .0013, **args)
st.ladder(RIGP["TurnFront"], N, 7, [0, .12, .88, 1], "LampShell", glow(lev), keep=lambda x, f: x > cut_ + .0013, **args)
for q in (H, L_):
    fit.absorb(P, q)
    fit.absorb(P, fit.mirror(Part, q))
fit.absorb(P, LIP_F)
g = Geo()                                                        # its underside goes with it
tray(g, G[0], -2.00, AXF - RA)
P.geo(g)
P.build("body_panel_bumper_front", body)

# four round lamps in a low pod on the nose, and the pop-up lamps' lids, shut: a side comes off together
def lid():
    """The left pop-up lamp's lid as it lies in the wing."""
    Q = Part()
    skin.skin_part(Q, ZONES["popup_L"], "CarPaint", gap=.0030, wall_mat="LampDark", back="PanelCavity")
    return Q


def lamp_round(P, L_, lit, at, r, shell="Trim", ring="Chrome"):
    """A round lamp looking ahead: shell, bright ring, bowl, crowned glass (L_), the lit skin over it (lit)."""
    k = r / .0925
    prof = [(-.105, .030), (-.085, .062), (-.045, .086), (-.004, .0915), (.006, .0925), (.010, .0895), (.0085, .0835), (.000, .0820)]
    g = Geo()
    g.lathe([(a * k, q * k) for a, q in prof], [shell] * 3 + [ring] * 3 + ["ChromeDark" if ring == "Chrome" else ring], at, (0, -1, 0), 24)
    P.geo(g)
    round_face(P, "Trim", at, (0, -1, 0), .0830 * k, lambda f: -.002 + .004 * (1 - f * f), "lamp")
    round_face(L_, "GlassLamp", at, (0, -1, 0), .0830 * k, lambda f: .0015 + .011 * (1 - f * f))
    round_face(lit, "LampShell", at, (0, -1, 0), .0825 * k, lambda f: .0045 + .011 * (1 - f * f))


def pod(P, L_, lit, r, xs_, zl, ring="Chrome"):
    """Two lamps on the left and the wedge they stand in, which falls back to the bonnet."""
    yf = lambda x: -1.722 + .10 * (x / .4) ** 2
    for x in xs_:
        lamp_round(P, L_, lit, Vector((x, yf(x), zl)), r, ring=ring)
    g = Geo()
    rows = []
    xs = [.004, .058, .114, .170, .216, .262, .318, .372, .412]
    skin_z = lambda x, y: on_hood(x, y)[0].z
    for f in (0, .35, .70, 1):
        r_ = []
        for x in xs:
            y = lerp(yf(x) + .030, y_b0 - .022 + .03 * (x / .41) ** 2, f)
            r_.append(Vector((x, y, lerp(zl + .024, skin_z(x, y) + .0015, sm(f) * .55 + f * .45))))
        rows.append(r_)
    g.grid(rows, "CarPaint", (0, .2, 1))
    foot_ = [Vector((p.x, p.y - .006, skin_z(p.x, p.y) - .002)) for p in rows[0]]
    g.grid([rows[0], foot_], "CarPaint", (0, -1, 0), smooth=False)
    for e, w_ in ((-1, 1), (0, -1)):
        top_ = [r[e] for r in rows]
        g.grid([top_, [Vector((p.x + (.010 if w_ > 0 else 0), p.y, skin_z(p.x, p.y) - .002)) for p in top_]], "CarPaint", (w_, 0, .1), smooth=False)
    g.shade(40)
    P.geo(g)


CORNER_LIT = Part()                                              # the long lamp's clear half alone, for lamps without the pod
fit.absorb(CORNER_LIT, RIGP["Headlight"])
P, L_ = lid(), Part()
pod(P, L_, RIGP["Headlight"], .0925, (.114, .318), .665)
LAMPS = (P, L_)

# lower tail: the undercut with the open middle, where the pipes come out
P = Part()
with skin.holes(ZONES["valance"]):
    skin.skin_part(P, ZONES["bumper_rear"], paint, back="PanelCavity", wall_mat="LampDark")
st = seat(ZONES["valance"], whole)
z_lo, z_hi = st.P[:, 1].min(), st.P[:, 1].max()
L = clamp(st, soft([(-.440, z_lo + .004), (.440, z_lo + .004), (.340, z_hi - .012), (-.340, z_hi - .012)], [.004, .004, .030, .030], .06), .0035)
drawn(st, P, L, "CarPaint", .016)
st.ladder(P, st.inset(L, .0005), 10, 3, "LampDark", lambda q, e, x, f: -.0700, close=False, exact=True)
st.ring(P, [(st.inset(L, .0005), -.0150), (st.inset(L, .0005), -.0700)], "LampDark", smooth=False)
fit.absorb(P, LIP_R)
P.build("body_panel_bumper_rear", body)

# ---- the engine's lid and the tail that sweeps up into a wing --------------------------------------------------------------------
P = Part()
skin.skin_part(P, ZONES["boot"], paint, back="PanelCavity", wall_mat="LampDark")
for s in (1, -1):
    louvres(P, lambda f, u: on_hood(u, lerp(1.560, 1.350, f)), 5, s * .255 - .095, s * .255 + .095, .0090)
P.build("body_panel_boot", body)

ST = [((0, 1.690, .84), (0, 1.958, .878), (0, 1.866, .780), (0, 0, 1)), ((.20, 1.690, .84), (.20, 1.957, .878), (.20, 1.865, .780), (0, 0, 1)),
      ((.40, 1.686, .84), (.41, 1.954, .877), (.40, 1.862, .780), (0, 0, 1)), ((.56, 1.676, .84), (.585, 1.950, .875), (.56, 1.857, .782), (0, 0, 1)),
      ((.660, 1.655, .83), (.695, 1.944, .871), (.66, 1.850, .786), (.15, 0, 1)), ((.712, 1.625, .82), (.762, 1.936, .856), (.716, 1.845, .784), (.7, 0, .7)),
      ((.755, 1.590, .77), (.800, 1.926, .815), (.757, 1.843, .745), (1, 0, .45)), ((.800, 1.560, .69), (.822, 1.912, .735), (.784, 1.843, .680), (1, 0, .25)),
      ((.850, 1.540, .598), (.838, 1.895, .612), (.803, 1.842, .592), (1, 0, .05))]
FS = (0, .06, .20, .34, .48, .62, .76, .88, 1)
u_ = [0.0]                                                         # the stations' own curve, twice as many as given
for a, b in zip(ST, ST[1:]):
    u_.append(u_[-1] + (Vector(a[1]) - Vector(b[1])).length + .5 * (Vector(a[0]) - Vector(b[0])).length)
cv = [[cg.Mono([(u, q[k][d]) for u, q in zip(u_, ST)]) for d in range(3)] for k in range(4)]
ST = [tuple(tuple(f(u) for f in c) for c in cv) for u in [w for a, b in zip(u_, u_[1:]) for w in (a, (a + b) / 2)] + [u_[-1]]]
up_rows, lo_rows = [], []
for A_, E_, U_, d_ in ST:
    A_, E_, U_, d_ = Vector(A_), Vector(E_), Vector(U_), Vector(d_).normalized()
    row = []
    e_rise = None
    for f in FS:
        p = A_.lerp(E_, f)
        h_ = BVH.ray_cast(p + d_ * .6, -d_, .9)
        if h_[0] is not None and p.y < 1.846:
            q = h_[0] + d_ * (-.003 if f == 0 else .0075)
            rise = max(0.0, (E_ - q).dot(d_)) if d_.z > .5 else max(0.0, (p - q).dot(d_))
            p = q + d_ * rise * f ** 2.1
        row.append(p)
    up_rows.append(row)
    e = row[-1]
    e2 = e + Vector((0, -.003, 0)) - d_ * .013
    m1 = e2.lerp(U_, .45) + Vector((0, -.016, 0)) - Vector((0, 0, .0)) + d_ * .010
    lo_rows.append([e, e2, m1, U_ + Vector((0, -.006, 0)) - d_ * .012])
g = Geo()
for s in (1, -1):
    m_ = lambda p: Vector((s * p.x, p.y, p.z))
    for i in range(len(ST) - 1):
        d_ = Vector(ST[i][3]) + Vector(ST[i + 1][3])
        d_ = Vector((s * d_.x, 0, d_.z))
        g.grid([[m_(p) for p in up_rows[i]], [m_(p) for p in up_rows[i + 1]]], "CarPaint", d_)
        g.grid([[m_(p) for p in lo_rows[i][:2]], [m_(p) for p in lo_rows[i + 1][:2]]], "CarPaint", (0, 1, 0))
        g.grid([[m_(p) for p in lo_rows[i][1:]], [m_(p) for p in lo_rows[i + 1][1:]]], "CarPaint", -d_ + Vector((0, .5, 0)))
    g.poly([m_(p) for p in up_rows[-1] + lo_rows[-1][1:]], "CarPaint", (0, 0, -1))
bmesh.ops.remove_doubles(g.bm, verts=g.bm.verts[:], dist=1e-5)
g.shade(38)
Part().geo(g).build("body_panel_boot_spoiler", body)

# ---- doors with their glass -----------------------------------------------------------------------------------------------
def flat_side(y, z):
    p, _n = on_side(y, z)
    return y, p.dot(LEAN)


def door_window(Q, P):
    st = seat(left(ZONES["doorglass_L"]), skin.on_plane((0, 1, 0), LEAN))
    pts = [(-.262, .826), (.060, .846), (.272, .868), (.400, .912), (.472, .968), (.488, 1.012), (.462, 1.030), (.250, 1.042), (.000, 1.046), (-.040, 1.036)]
    L = clamp(st, soft([flat_side(y, z) for y, z in pts], [.012, .4, .25, .20, .10, .022, .020, .4, .03, .03], .05), .003)
    drawn(st, Q, L, "Trim", .007, inside="Interior")
    st.bead(Q, L, .013, .0036, "Trim")
    st.ladder(P, st.inset(L, .010), 10, 3, "Glass", lambda q, e, x, f: -.0016, exact=True)


for s, sx in (("L", 1), ("R", -1)):
    P = Part()
    with skin.holes(ZONES["doorglass_" + s]):
        skin.skin_part(P, ZONES["door_" + s], paint, back=lambda fi: "Interior", wall_mat="LampDark")
    if s == "L":
        DQ, DG = Part(), Part()
        door_window(DQ, DG)
    fit.absorb(P, DQ if s == "L" else fit.mirror(Part, DQ))
    gl = DG if s == "L" else fit.mirror(Part, DG)
    y0, y1, z0, z1 = .235, .385, .680, .736                      # the handle: a dark square cup, a flap in it
    for (a, b, c, d), lev, m_ in (((y0, y1, z0, z1), .0015, "Trim"), ((y0 + .010, y1 - .010, z0 + .009, z1 - .009), .0025, "LampDark"), ((y0 + .060, y1 - .014, z0 + .012, z1 - .012), .0060, "BeamSteel")):
        q = [on_side(*p) for p in ((a, c), (b, c), (b, d), (a, d))]
        look_face(P, [Vector((sx * (p.x + n.x * lev), p.y, p.z + n.z * lev)) for p, n in q], m_, Vector((sx, 0, 0)))
    g = Geo()                                                    # the door's card inside
    lo, hi = sorted((sx * .770, sx * .735))
    g.box((lo, -.50, .420), (hi, .26, .470), "Dash")
    P.geo(g)
    P.build("body_panel_door_" + s, body)
    gl.build("body_panel_door_%s_glass" % s, body, lambda p: (p.y, p.z))

for s, m in (("L", lambda p: p), ("R", lambda p: fit.mirror(Part, p))):
    m(LAMPS[0]).build("body_panel_headlamp_" + s, body)
    m(LAMPS[1]).build("body_panel_headlamp_%s_glass" % s, body, lambda p: (p.x, p.z))

# mirrors: a round bullet on a thin foot
g = Geo()
C_ = Vector((.800, -.300, .888))
g.lathe([(.058, .047), (.061, .053), (.052, .056), (.010, .054), (-.030, .044), (-.058, .024), (-.066, 0)][::-1], "CarPaint", C_, (0, 1, 0), 18)
g.disc(C_ + Vector((0, .0575, 0)), (0, 1, 0), .048, "Mirror", 18)
p, n = on_hood(.690, -.345)
g.tube([p - n * .006, p + Vector((.020, .010, .045)), C_ + Vector((-.012, .0, -.040))], .0095, "CarPaint", 8)
g.lathe([(0, .024), (.006, .022), (.009, .012)], "CarPaint", p, n, 12)
cp.side_pair(g, "body_panel_mirror", body)

# ---- small parts on the body ---------------------------------------------------------------------------------------------------
d = Geo()
SG = cp.Surf(bpy.data.objects["body_glass_front"], body)
cp.wiper(d, SG, (0, -.735), (.215, -.500), blade=.42)
P = Part().geo(d)
Z_SL = lambda y: 1.0740 - (y - .690) / .572 * .192
g = Geo()
for k in range(5):                                               # five slats over the engine, each level enough to stand off the slope
    y0 = .752 + .089 * k
    zf, w_ = Z_SL(y0), lerp(.420, .444, k / 4)
    prof = [(y0, zf - .003), (y0 + .092, zf - .012), (y0 + .100, zf - .017), (y0 + .092, zf - .021), (y0, zf - .012)]
    g.prism(prof, "Trim", (-w_, 0, 0), (0, 1, 0), (0, 0, 1), 2 * w_)
for s in (1, -1):                                                # the small pointed opening in the buttress
    tri = [(.772, .982), (.965, .918), (.752, .888)]
    mid_ = (sum(p[0] for p in tri) / 3, sum(p[1] for p in tri) / 3)
    for k_, lev, m_ in ((1.0, .0030, "Trim"), (.76, .0065, "LampDark")):
        q = [on_side(lerp(mid_[0], y, k_), lerp(mid_[1], z, k_)) for y, z in tri]
        q2 = [on_side(*(lerp(a, b, .5) for a, b in zip((lerp(mid_[0], u[0], k_), lerp(mid_[1], u[1], k_)), (lerp(mid_[0], w[0], k_), lerp(mid_[1], w[1], k_))))) for u, w in ((tri[0], tri[1]), (tri[1], tri[2]), (tri[2], tri[0]))]
        q = [Vector((s * (p.x + n.x * lev), p.y + n.y * lev, p.z + n.z * lev)) for p, n in q]
        q2 = [Vector((s * (p.x + n.x * lev), p.y + n.y * lev, p.z + n.z * lev)) for p, n in q2]
        for t_ in ((q[0], q2[0], q2[2]), (q2[0], q[1], q2[1]), (q2[2], q2[1], q[2]), (q2[0], q2[1], q2[2])):
            n_ = (t_[1] - t_[0]).cross(t_[2] - t_[0])
            P.face([P.vert(p) for p in (t_ if n_.x * s > 0 else t_[::-1])], m_, None, False)
P.geo(g)
# the hoop over the roof's end: up from the buttresses, straight across
g = Geo()
hoop = [((.535, .860, .952), (.535, .985, .930)), ((.524, .800, 1.040), (.522, .915, 1.018)), ((.508, .762, 1.098), (.505, .872, 1.092)), ((.480, .742, 1.128), (.477, .852, 1.130)),
        ((.430, .734, 1.142), (.428, .846, 1.148)), ((.220, .728, 1.150), (.220, .842, 1.158)), ((0, .726, 1.152), (0, .841, 1.161))]
hoop = [((-a[0], a[1], a[2]), (-b[0], b[1], b[2])) for a, b in hoop] + hoop[-2::-1]
secs = []
for i, (a, b) in enumerate(hoop):
    a, b = Vector(a), Vector(b)
    p0, p1 = Vector(hoop[max(0, i - 1)][0]), Vector(hoop[min(len(hoop) - 1, i + 1)][0])
    n = (b - a).cross(p1 - p0).normalized()
    n = n if n.dot(Vector((a.x, 0, .5))) > 0 else -n
    secs.append([a, a.lerp(b, .12) + n * .009, a.lerp(b, .45) + n * .011, b, a.lerp(b, .45) - n * .007, a.lerp(b, .12) - n * .007, a])
for a, b in zip(secs, secs[1:]):
    mid_ = sum(a[:-1] + b[:-1], Vector()) / 12
    for j in range(6):
        c_ = (a[j] + a[j + 1] + b[j] + b[j + 1]) / 4
        g.grid([[a[j], a[j + 1]], [b[j], b[j + 1]]], "CarPaint", c_ - mid_)
bmesh.ops.remove_doubles(g.bm, verts=g.bm.verts[:], dist=1e-5)
HOOP = Part().geo(g)
HOOP.build("body_roof_hoop", body)
g = Geo()
roof = lambda x, y: on_hood(x, y)[0].z                            # the small air scoop at the roof's front edge
ys, hw = [-.075, -.030, .050, .150, .215], .088
tops = [.030, .036, .036, .022, .002]
sec = []
for y, h_ in zip(ys, tops):
    r_ = [(hw + .010, -.002), (hw, h_ * .75), (hw - .012, h_), (0, h_ + .002)]
    sec.append([Vector((-x, y, roof(x, y) + z_)) for x, z_ in r_] + [Vector((x, y, roof(x, y) + z_)) for x, z_ in r_[-2::-1]])
g.grid(sec, "CarPaint", (0, 0, 1))
g.grid([sec[0], [Vector((p.x * .5, p.y + .002, roof(p.x * .5, p.y) + .004)) for p in sec[0]]], "LampDark", (0, -1, 0))
g.poly([Vector((p.x * .92, p.y + .001, lerp(roof(p.x, p.y), p.z, .90))) for p in sec[0]], "LampDark", (0, -1, 0))
g.shade(42)
Part().geo(g).build("body_roof_scoop", body)
g = Geo()
for s in (1, -1):                                                # the side indicators
    p, n = on_side(-1.415, .545)
    m = Geo()
    m.lathe([(.0, .0245), (.005, .0235), (.007, .019)], "Trim", (0, 0, 0), (0, 0, 1), 16)
    m.dome((0, 0, .0055), (0, 0, 1), .0195, .006, "LensAmber", 16, 2)
    u_ = Vector((0, 1, 0)) - n * n.y
    fr = cp.frame_matrix(p, u_.normalized(), n.cross(u_.normalized()), n)
    for v in m.bm.verts:
        v.co = fr @ Vector((v.co.x * 1.75, v.co.y, v.co.z))
    if s < 0:
        for v in m.bm.verts:
            v.co.x *= -1
        bmesh.ops.reverse_faces(m.bm, faces=m.bm.faces[:])
    g.stamp(m)
    m.bm.free()
P.geo(g)
P.build("body_details", body)
for nm, y, x0, x1, zt, zb, le in (("front", AXF + RA + .012, .600, .800, .190, .085, .020), ("rear", 1.612, .640, .862, .330, .100, .045)):      # flaps behind the wheels
    g = Geo()
    g.prism([(y, zt), (y + .006, zt), (y + .006 + le, zb), (y + le, zb)], "Trim", (x0, 0, 0), (0, 1, 0), (0, 0, 1), x1 - x0)
    P = Part().geo(g)
    P.build("body_fender_%s_L" % nm, body)
    fit.mirror(Part, P).build("body_fender_%s_R" % nm, body)
p, n = on_side(-1.415, .545)
m = Geo()
m.dome((0, 0, .0085), (0, 0, 1), .0195, .006, "LampShell", 16, 2)
u_ = (Vector((0, 1, 0)) - n * n.y).normalized()
fr = cp.frame_matrix(p, u_, n.cross(u_), n)
for v in m.bm.verts:
    v.co = fr @ Vector((v.co.x * 1.75, v.co.y, v.co.z))
RIGP["TurnSide"].geo(m)
rig = cp.empty("LampRig", root)
for nm in RIGP:
    RIGP[nm].build(nm + "_L", rig)
    fit.mirror(Part, RIGP[nm]).build(nm + "_R", rig)

d = Geo()                                                        # two straight pipes out of the open tail: the garage changes them
EXS, EY, EZ = (.265, -.265), 1.925, .302
for x in EXS:
    cp.exhaust_tip(d, (x, EY, EZ), r=.036, length=.250, mat_name="Exhaust", N=16)
Part().geo(d).build("body_exhaust", body)
for i, x in enumerate(EXS):
    cp.exhaust_mouth(i + 1, (x, EY, EZ), .036, body)

# ---- cabin: two bucket seats, a cage, a wall to the engine --------------------------------------------------------------------
it = Geo()
ZFL, YF, YB, X0, X1 = .215, -.900, .640, .690, .745
Y_F1 = AXF + RA + .022
it.poly([(-X0, Y_F1, ZFL), (-.500, Y_F1, ZFL), (-.500, YF, ZFL), (.500, YF, ZFL), (.500, Y_F1, ZFL), (X0, Y_F1, ZFL), (X0, YB, ZFL), (-X0, YB, ZFL)], "Interior", (0, 0, 1))
it.grid([[(x, YF, z) for x in (-.5, 0, .5)] for z in (ZFL, .70)], "Interior", (0, 1, 0))
for s in (1, -1):
    it.grid([[(s * .500, y, ZFL) for y in (YF, Y_F1)], [(s * .500, y, .70) for y in (YF, Y_F1)]], "Interior", (-s, 0, 0))
    it.grid([[(s * x, Y_F1, ZFL) for x in (.500, X1)], [(s * x, Y_F1, .70) for x in (.500, X1)]], "Interior", (0, 1, 0))
    it.grid([[(s * X0, y, ZFL) for y in (Y_F1, 0, YB)], [(s * X1, y, .330) for y in (Y_F1, 0, YB)]], "Interior", (-s, 0, 0))
wall_ = [(.745, ZFL), (.745, .700), (.660, .800), (.572, .860), (.465, 1.020), (.25, 1.046)]
it.poly([(-x, YB, z) for x, z in wall_] + [(x, YB, z) for x, z in wall_[::-1]], "Interior", (0, -1, 0))
it.poly([(x, YB - .004, z) for x, z in ((-.330, .880), (.330, .880), (.300, 1.000), (-.300, 1.000))], "LampDark", (0, -1, 0))
Z_D = .745
cp.dashboard(it, -.640, -.250, Z_D, .600, .420, cluster_x=.33)
cp.steering_wheel(it, (.33, -.140, .690), tilt=22.0, r=.165, spokes=3, column=.16)
for s in (1, -1):
    cp.seat(it, s * .33, .020, .345, w=.46, cushion=.42, back_h=.46, recline=24.0, bolster=.060)
    for dx in (-.070, .070):                                      # the harness
        it.bar((s * .33 + dx, .505, .730), (s * .33 + dx * .6, .350, .410), .042, .006, "Belt", (0, -1, .3))
it.rbox((-.070, -.36, ZFL), (.070, .50, .360), "Dash", .03)
cp.gear_lever(it, 0.0, .02, .360, h=.18)
cp.rearview_mirror(it, (0.0, -.100, 1.020))
CR = .0180
hoop_ = [(.640, .600, .260), (.630, .598, .760), (.540, .596, .930), (.455, .596, 1.018), (.380, .596, 1.036)]
it.tube(hoop_ + [(-x, y, z) for x, y, z in hoop_[::-1]], CR, "Cage", 6)
it.tube([(-.600, .590, .760), (.430, .590, 1.010)], CR, "Cage", 6)
for s in (1, -1):
    it.tube([(s * .455, .590, 1.016), (s * .455, .060, 1.030), (s * .445, -.020, 1.010), (s * .520, -.320, .800), (s * .600, -.560, .640), (s * .640, -.600, .260)], CR, "Cage", 6)
    it.tube([(s * .640, .590, .360), (s * .640, -.560, .520)], CR, "Cage", 6)                                          # across the door
it.tube([(-.445, -.020, 1.010), (.445, -.020, 1.010)], CR, "Cage", 6)
it.cyl((-.140, -.020, ZFL + .060), (-.480, -.020, ZFL + .060), .052, "CapRed", 10)                                      # the extinguisher
it.to_object("body_interior", body)

# ---- underside ------------------------------------------------------------------------------------------------------------
u_ = Geo()
zu = .200
tray(u_, G[0], AXF + RA, AXR - RA)
sheet_ = [G[0][c] for c in thin(range(CI["B1"], NC), 7)]
u_.grid([[(s * p.x * .985, p.y - .020, p.z + .012) for p in sheet_] for s in (-1, 1)], "Underbody", (0, 0, -1), smooth=False)
for ax in (AXF, AXR):
    u_.poly([(-.52, ax - RA - .01, zu), (.52, ax - RA - .01, zu), (.52, ax + RA + .01, zu), (-.52, ax + RA + .01, zu)], "Underbody", (0, 0, -1))
u_.rbox((-.28, .98, .125), (.28, 1.42, .195), "Chassis", .03)
for s in (1, -1):
    for ax in (AXF, AXR):
        if ax > 0:
            u_.cyl((s * .08, ax, .230), (s * .66, ax, WR), .022, "Chassis", 8)
        u_.cyl((s * .42, ax + .15, .190), (s * .62, ax, WR - .11), .022, "Chassis", 8)
        u_.cyl((s * .42, ax - .15, .190), (s * .62, ax, WR - .11), .022, "Chassis", 8)
    u_.tube([(s * .16, 1.46, .180), (s * .20, 1.58, .230), (s * .265, 1.66, .300), (s * .265, EY - .235, EZ)], .030, "Exhaust", 6)
Part().geo(u_).build("body_under", body)

# ---- wheels: a five-pointed star in a deep rim ----------------------------------------------------------------------------------
WW, RIM = .235, .205
af = cw.flange_a(WW)
wheel = dict(R=WR, W=WW, rim_R=RIM, N=36, rim_mat="Rim", barrel_mat="TrimGrey", tyre=dict(grooves=0, bulge=.007), valve=False,
             disc=dict(r=.140, a=af - .095, th=.022), caliper=dict(mat="Caliper"),
             face=[dict(kind="spokes", n=5, r0=.040, r1=RIM - .001, a0=af - .046, a1=af - .026, w0=.026, w1=.019, th=.026, twin=.046, mat="Rim", side_mat="Rim", curve=.8, K=3),
                   dict(kind="ring", prof=[(af - .072, 0.0), (af - .072, .074), (af - .040, .066), (af - .040, 0.0)], mat="Rim", N=20),
                   dict(kind="cap", r=.030, a=af - .040, h=.010, mat="TrimGrey", shape="flat"),
                   dict(kind="lugs", n=5, r=.050, a=af - .041, mat="BeamSteel", size=.008, h=.010, phase=54.0)])
cw.add_wheels(root, wheel, wheel, .714, .778, AXF, AXR)
for o in root.children_recursive:                                 # the hat and the caliper's bolts to the atlas: one material less
    if o.type == 'MESH':
        for i, m in enumerate(o.data.materials):
            if m.name in ("RimShade", "RimDark"):
                o.data.materials[i] = cp.M["TrimGrey"]

DIAL = (.33, Z_D + .022)                                         # between the dials, and their height (cp.dashboard)
cg.finish(root, rig, NAME, OUT, (WR, WW, RIM), DIAL, interior=.44)
cg.save(OUT)
