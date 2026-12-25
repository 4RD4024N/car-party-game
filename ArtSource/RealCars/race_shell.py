"""
The outer skin of the formula car (race), measured on the real thing: y from the front axle to the rear, 3.6 m between them, x, z in metres.
at() brings a point to the game's size: a shorter, slightly narrower car on the same proportions, close to the one it replaces.

One net of quads. Stations run along the car; a station's columns run from the top's middle over the shoulder and down:
  K0 top  K1 cockpit edge / cover's side  Q shoulder  J where the side pod's top leaves the tub
then, ahead: J S E0 C0, the tub's side and floor; and from Y_IN on: J M1 M2 U E, the pod's top, its widest line, its undercut, its foot.
"""
import math
import numpy as np
from mathutils import Vector
from cargrid import Mono, sm

SX, SY, SZ, Y0 = .93, .84, .92, -1.53
AXF, AXR, WR = Y0, Y0 + SY * 3.6, .36 * SZ
Y_NOSE, Y_TIP, Y_NC, Y_CK, Y_IN, Y_BOX, Y_EC, Y_END = -1.02, -.55, .55, .915, 1.10, 1.78, 2.06, 3.50


def at(x, y, z):
    return Vector((x * SX, Y0 + y * SY, z * SZ))


def T(*pts):
    return Mono(list(pts))


KEY = {
    "K0": (lambda y: 0.0, T((-1.02, .225), (-.9, .325), (-.7, .395), (-.5, .455), (-.28, .515), (0, .59), (.3, .665), (.6, .718), (.915, .748), (1.2, .765), (1.5, .86),
                            (1.70, 1.030), (1.78, 1.046), (1.95, 1.056), (2.15, 1.038), (2.45, .950), (2.75, .845), (3.0, .757), (3.2, .682), (3.5, .575))),
    "K1": (T((-1.02, .085), (-.7, .095), (-.3, .100), (0, .108), (.4, .128), (.75, .125), (.915, .110), (.96, .148), (1.03, .172), (1.15, .180), (1.4, .180), (1.6, .165),
             (1.72, .125), (1.78, .112), (2.0, .118), (2.3, .106), (2.6, .083), (3.0, .056), (3.5, .036)),
           T((-1.02, .220), (-.9, .318), (-.7, .388), (-.5, .447), (-.28, .506), (0, .580), (.3, .655), (.6, .709), (.915, .742), (1.15, .745), (1.4, .765), (1.6, .835),
             (1.72, .895), (1.78, .910), (2.0, .925), (2.3, .875), (2.6, .785), (3.0, .665), (3.5, .520))),
    "Q": (T((-1.02, .125), (-.9, .140), (-.7, .146), (-.3, .152), (0, .164), (.39, .194), (.64, .226), (.915, .256), (1.2, .280), (1.5, .296), (1.78, .292), (2.2, .262),
            (2.6, .206), (3.0, .148), (3.5, .082)),
          T((-1.02, .195), (-.9, .280), (-.7, .350), (-.5, .407), (-.28, .464), (0, .535), (.3, .612), (.6, .672), (.915, .706), (1.2, .708), (1.5, .720), (1.78, .728),
            (2.2, .690), (2.6, .628), (3.0, .556), (3.5, .455))),
    "J": (T((-1.02, .125), (-.9, .142), (-.5, .150), (0, .170), (.39, .202), (.64, .236), (1.1, .278), (1.5, .322), (2.0, .325), (2.5, .272), (3.0, .188), (3.5, .096)),
          T((-1.02, .180), (-.9, .225), (-.7, .288), (-.5, .338), (-.28, .396), (0, .470), (.3, .540), (.6, .595), (.915, .632), (1.1, .645), (1.5, .660), (2.0, .632),
            (2.5, .560), (3.0, .468), (3.5, .395))),
    "S": (T((-1.02, .110), (-.9, .130), (-.5, .138), (0, .152), (.6, .205), (1.1, .245), (2.06, .235)),
          T((-1.02, .165), (-.9, .188), (-.5, .272), (0, .385), (.4, .440), (.7, .420), (1.1, .330), (2.06, .25))),
    "E0": (T((-1.02, .080), (-.9, .098), (-.5, .100), (0, .110), (.6, .150), (1.1, .205), (2.06, .205)),
           T((-1.02, .155), (-.9, .165), (-.5, .240), (0, .345), (.4, .370), (.7, .320), (1.1, .135), (2.06, .125))),
    "C0": (lambda y: 0.0, T((-1.02, .152), (-.9, .160), (-.5, .235), (0, .340), (.4, .365), (.7, .315), (1.1, .130), (2.06, .120))),
    "M1": (T((1.1, .490), (1.5, .606), (1.9, .612), (2.3, .535), (2.7, .405), (3.1, .255), (3.5, .118)),
           T((1.1, .676), (1.5, .660), (1.9, .608), (2.3, .545), (2.7, .474), (3.1, .402), (3.5, .345))),
    "M2": (T((1.1, .580), (1.5, .724), (1.8, .752), (2.1, .722), (2.5, .588), (2.86, .405), (3.2, .235), (3.5, .128)),
           T((1.1, .602), (1.5, .548), (1.9, .458), (2.3, .392), (2.7, .345), (3.1, .315), (3.5, .300))),
    "U": (T((1.1, .480), (1.5, .628), (1.9, .682), (2.3, .625), (2.7, .458), (3.1, .262), (3.5, .118)),
          T((1.1, .494), (1.5, .395), (1.9, .285), (2.3, .228), (2.7, .215), (3.1, .225), (3.5, .250))),
    "E": (T((1.1, .268), (1.35, .300), (1.7, .455), (2.1, .555), (2.5, .505), (2.86, .352), (3.2, .200), (3.5, .100)),
          T((1.1, .468), (1.3, .355), (1.55, .215), (1.8, .128), (2.2, .116), (3.0, .118), (3.2, .130), (3.5, .205))),
}


def _calm(f, y0, w=.26):
    """The curve averaged over its neighbourhood from y0 to the tail, both ends left where they are: no waves in the paint."""
    ks = np.linspace(-1, 1, 21)
    ws = np.cos(ks * math.pi / 2) ** 2

    def g(y):
        h = min(w, y - y0, Y_END - y)
        return float(f(y)) if h <= 1e-4 else sum(float(f(y + k * h)) * q for k, q in zip(ks, ws)) / ws.sum()
    return g


for _k, _y in (("K0", 1.80), ("K1", 1.80), ("Q", .70), ("J", .70), ("M1", Y_IN), ("M2", Y_IN), ("U", Y_IN), ("E", Y_IN)):
    KEY[_k] = tuple(_calm(f, _y) for f in KEY[_k])
UPPER, LOWER, POD = ("K0", "K1", "Q", "J"), ("J", "S", "E0", "C0"), ("J", "M1", "M2", "U", "E")
SEG = {"K0": 5, "K1": 5, "Q": 4, "J": 3, "S": 4, "E0": 2}            # cells from each key to the next
SEGP = {"J": 6, "M1": 5, "M2": 4, "U": 5}


def key(k, y):
    fx, fz = KEY[k]
    return np.array((float(fx(y)), float(fz(y))))


def blunt(y, p):
    """The nose's front end drawn in round its middle."""
    t = min(1.0, max(0.0, (-.90 - y) / .125))
    s = math.sqrt(max(0.0, 1 - t * t)) * .82 + .18
    c = np.array((0.0, .195))
    return c + (p - c) * np.array((s ** .7, s)) if t > 0 else p


def curve(P, segs, before, after):
    """A centripetal Catmull-Rom curve through the points P, each stretch in its number of cells."""
    Q = [np.array(before)] + [np.array(p) for p in P] + [np.array(after)]
    out = []
    for i, n in enumerate(segs):
        p0, p1, p2, p3 = Q[i:i + 4]
        t = [0.0]
        for a, b in ((p0, p1), (p1, p2), (p2, p3)):
            t.append(t[-1] + max(1e-4, float(np.linalg.norm(b - a))) ** .5)
        for k in range(n):
            u = t[1] + (t[2] - t[1]) * k / n
            a1 = (t[1] - u) / (t[1] - t[0]) * p0 + (u - t[0]) / (t[1] - t[0]) * p1
            a2 = (t[2] - u) / (t[2] - t[1]) * p1 + (u - t[1]) / (t[2] - t[1]) * p2
            a3 = (t[3] - u) / (t[3] - t[2]) * p2 + (u - t[2]) / (t[3] - t[2]) * p3
            b1 = (t[2] - u) / (t[2] - t[0]) * a1 + (u - t[0]) / (t[2] - t[0]) * a2
            b2 = (t[3] - u) / (t[3] - t[1]) * a2 + (u - t[1]) / (t[3] - t[1]) * a3
            out.append((t[2] - u) / (t[2] - t[1]) * b1 + (u - t[1]) / (t[2] - t[1]) * b2)
    return out + [np.array(P[-1])]


def _steps(marks, step):
    out = []
    for a, b in zip(marks, marks[1:]):
        n = max(1, round((b - a) / step))
        out += [a + (b - a) * i / n for i in range(n)]
    return out + [marks[-1]]


YS = [-1.02, -1.012, -.995, -.97, -.935] + _steps((-.90, Y_TIP, Y_NC, Y_CK), .062)[:-1] + [Y_CK, .93, .95, .975, 1.0, 1.04] + _steps((Y_IN, Y_BOX, Y_EC, Y_END), .055)
NS = len(YS)
R = {n: min(range(NS), key=lambda i: abs(YS[i] - y)) for n, y in (("tip", Y_TIP), ("nc", Y_NC), ("ck", Y_CK), ("in", Y_IN), ("box", Y_BOX), ("ec", Y_EC))}
CK1, CQ, CJ = 5, 10, 14


def shear(y, x, xj):
    """How far back a pod's point stands from its station: the intakes' faces are swept."""
    return .36 * sm((x - xj) / .30) * (1 - sm((y - Y_IN) / 1.05))


def upper(y):
    P = [blunt(y, key(k, y)) for k in UPPER]
    nxt = blunt(y, key("M1" if y >= Y_IN else "S", y))
    return [at(p[0], y, p[1]) for p in curve(P, [SEG[k] for k in UPPER[:-1]], (-P[1][0], P[1][1]), nxt)]


def lower(y):
    P = [blunt(y, key(k, y)) for k in LOWER]
    return [at(p[0], y, p[1]) for p in curve(P, [SEG[k] for k in LOWER[:-1]], blunt(y, key("Q", y)), (-P[2][0], P[2][1]))]


def pod(y):
    P = [key(k, y) for k in POD]
    pts = curve(P, [SEGP[k] for k in POD[:-1]], key("Q", y), P[-1] + (P[-1] - P[-2]) * .5)
    return [at(p[0], y + shear(y, p[0], P[0][0]), p[1]) for p in pts]


UP = [upper(y) for y in YS]
LO = [lower(y) for y in YS[:R["ec"] + 1]]
PO = [pod(y) for y in YS[R["in"]:]]
