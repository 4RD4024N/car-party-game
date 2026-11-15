"""Anadolu Grand Prix centre line: Intercity Istanbul Park (Turkish GP circuit), anticlockwise, scaled down.

REAL is the real circuit's centre line in metres (x east, y north; traced from the bacinger/f1-circuits GeoJSON of
Istanbul Park, 5.31 km). gp_pts() scales it to ~4.3 km, turns it so the pit straight runs along +x, centres it on the
origin (MK_TRACK_CENTER), opens up the corners that would get tighter than R_MIN once scaled, and starts the list at
the start/finish line on the pit straight. Everything here is plain numpy (no bpy) so it can be checked outside Blender.
"""
import math
import numpy as np

def arcpts(cx, cy, R, a0, a1, n):
    return [(cx + R * math.cos(math.radians(a0 + (a1 - a0) * k / n)), cy + R * math.sin(math.radians(a0 + (a1 - a0) * k / n))) for k in range(n + 1)]

# Real Istanbul Park, anticlockwise, starting just after the start line (point 0) and ending with Turn 14's exit.
REAL = [(-214, -541), (12, -491), (29, -483), (38, -467), (35, -454), (21, -394), (12, -362), (12, -338), (18, -304),
        (39, -268), (72, -236), (140, -195), (180, -179), (229, -163), (318, -146), (375, -143), (407, -143), (453, -149),
        (473, -146), (494, -137), (515, -116), (525, -92), (530, -69), (520, 6), (522, 21), (533, 30), (549, 30),
        (597, 24), (640, 24), (663, 30), (673, 42), (675, 56), (663, 122), (656, 136), (641, 148), (273, 334), (250, 352),
        (242, 369), (242, 385), (247, 399), (257, 410), (288, 429), (315, 435), (337, 437), (449, 416), (542, 395),
        (589, 381), (612, 376), (626, 380), (700, 420), (709, 433), (732, 503), (732, 521), (725, 537), (697, 585),
        (672, 614), (634, 651), (616, 659), (590, 661), (554, 656), (88, 518), (61, 503), (52, 491), (53, 475), (70, 447),
        (81, 424), (81, 398), (-67, -62), (-85, -86), (-114, -113), (-715, -439), (-726, -450), (-729, -466), (-726, -481),
        (-713, -497), (-700, -502), (-660, -499), (-649, -503), (-643, -512), (-645, -531), (-656, -600), (-655, -613),
        (-645, -622), (-632, -622)]

# Corners by REAL point index (the real circuit's turn numbers).
#  T1  downhill left, T2 right at the bottom, T3 long uphill left, T4 left at the top of the hill, T5 right,
#  T6 double-apex left, T7 right hairpin, T8 the quad-apex left (four apexes), T9 left / T10 right (the 9-10 complex
#  onto the back straight), T11 flat-out left kink on the back straight, T12 left, T13 right, T14 left onto the straight.
CORNERS = dict(t1=3, t2=6, t3=10, t4=21, t5=25, t6=31, t6b=34, t7=38, t8a=48, t8b=51, t8c=54, t8d=57, t9=62, t10=65,
               t11=68, t12=72, t13=78, t14=82)

SCALE = 0.81          # 5.31 km -> ~4.3 km
R_MIN = 26.0          # corners tighter than this (centreline radius, m) are opened up by relaxing the line
START_BEFORE_T1 = 280.0  # start/finish line this far (m, along the straight) before REAL[1] (Turn 1's braking zone)
ROT = -math.atan2(-491 - -622, 12 - -632)  # pit straight (REAL[-1] -> REAL[1]) along +x

def _xf(p, c=(0.0, 0.0)):
    x, y = p[0] * SCALE, p[1] * SCALE
    ca, sa = math.cos(ROT), math.sin(ROT)
    return (x * ca - y * sa - c[0], x * sa + y * ca - c[1])

def _center():
    P = [_xf(p) for p in REAL]
    xs, ys = [p[0] for p in P], [p[1] for p in P]
    return (0.5 * (min(xs) + max(xs)), 0.5 * (min(ys) + max(ys)))

CENTER = _center()

def real_xy(k):
    """REAL point k in track coordinates (scaled, turned, centred)"""
    return _xf(REAL[k], CENTER)

def _resample(P, step):
    P = np.asarray(P, float); Q = np.vstack([P, P[:1]])
    seg = np.hypot(*np.diff(Q, axis=0).T); cum = np.concatenate([[0], np.cumsum(seg)])
    n = max(8, int(round(cum[-1] / step))); s = np.arange(n) * cum[-1] / n
    return np.stack([np.interp(s, cum, Q[:, 0]), np.interp(s, cum, Q[:, 1])], 1)

def _radius(P):
    a, b, c = np.roll(P, 1, 0), P, np.roll(P, -1, 0)
    ab, bc, ca = np.hypot(*(b - a).T), np.hypot(*(c - b).T), np.hypot(*(a - c).T)
    cr = np.abs((b - a)[:, 0] * (c - a)[:, 1] - (b - a)[:, 1] * (c - a)[:, 0])
    return ab * bc * ca / np.maximum(2 * cr, 1e-9)

def _relax(P, rmin, it=4000):
    """Local Laplacian relaxation: only where the three-point radius over a 3-point stencil is < rmin (plus neighbours)."""
    P = P.copy()
    for _ in range(it):
        # radius over a wider stencil (k=3 points either side) so 4 m wobble does not dominate
        k = 3
        a, c = np.roll(P, k, 0), np.roll(P, -k, 0)
        ab, bc, ca = np.hypot(*(P - a).T), np.hypot(*(c - P).T), np.hypot(*(a - c).T)
        cr = np.abs((P - a)[:, 0] * (c - a)[:, 1] - (P - a)[:, 1] * (c - a)[:, 0])
        r = ab * bc * ca / np.maximum(2 * cr, 1e-9)
        bad = r < rmin
        if not bad.any(): break
        m = bad | np.roll(bad, 1) | np.roll(bad, -1) | np.roll(bad, 2) | np.roll(bad, -2)
        mid = 0.5 * (np.roll(P, 1, 0) + np.roll(P, -1, 0))
        P[m] = P[m] + 0.5 * (mid[m] - P[m])
    return P

def gp_pts():
    P = [_xf(p, CENTER) for p in REAL]
    D = _resample(P, 4.0)
    D = _relax(D, R_MIN)
    # start/finish: on the pit straight, START_BEFORE_T1 before REAL[1] (the straight runs along +x)
    t1x, t1y = real_xy(1)
    sx = t1x - START_BEFORE_T1
    straight = [i for i in range(len(D)) if abs(D[i][1] - t1y) < 40 and real_xy(len(REAL) - 1)[0] < D[i][0] < t1x]
    i0 = min(straight, key=lambda i: abs(D[i][0] - sx))
    D = np.roll(D, -i0, axis=0)
    D = D[::2]  # 8 m spacing for the Catmull-Rom through-points
    return [(float(x), float(y)) for x, y in D]
