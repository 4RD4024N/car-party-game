# Kartal Gecidi centre line: a ~0.64 scale Spa-Francorchamps, clockwise, dressed as the mountain pass.
# Pure python (no bpy) so the layout can be checked outside Blender:  python mountain_pts.py
#
# The lap is a list of straights ("S", length) and arcs ("A", radius, degrees; negative = right turn). Curvature is
# Gaussian smoothed (transition curves), integrated into a polyline every 2 m and closed by solving a few straight
# lengths (Newton on the raw arcs, like track_lib.solve_closure) and spreading the tiny remaining drift.
import math

SEGS = [
    # Corner angles and the straights between them follow the real lap (OpenStreetMap-derived centre line, 7.0 km),
    # lengths x0.64; the tight corners keep a drivable radius instead (La Source and the Bus Stop >= 23 m) and the
    # Kemmel straight is capped at ~450 m. FREE straights below absorb the closure.
    ("S", 150.0, "start"),             # start/finish line -> La Source
    ("A", 23.0, -147.0, "lasource"),   # La Source hairpin (right)
    ("S", 90.0, "oldpits1"),           # downhill past the old pits ...
    ("A", 320.0, -24.0, "oldpits_bend"),
    ("S", 172.0, "oldpits2"),          # ... to the bottom of the valley
    ("A", 83.0, 18.0, "eaurouge"),     # Eau Rouge: left at the bottom (stream / bridge)
    ("S", 28.0, "er_gap"),
    ("A", 84.0, -50.0, "raidillon"),   # Raidillon: steep uphill right
    ("S", 20.0, "raid_gap"),
    ("A", 87.0, 25.0, "raid_top"),     # blind left on the crest
    ("S", 150.0, "kemmel1"),           # Kemmel straight (~450 m incl. the gentle bend)
    ("A", 300.0, -16.0, "kemmel_bend"),
    ("S", 215.0, "kemmel2"),
    ("A", 37.0, -78.0, "combes_r"),    # Les Combes right ...
    ("S", 6.0, "combes_gap"),
    ("A", 35.0, 75.0, "combes_l"),     # ... left
    ("S", 50.0, "malmedy_in"),
    ("A", 43.0, -68.0, "malmedy"),     # Malmedy right
    ("S", 186.0, "rivage_in"),         # downhill to Bruxelles / Rivage
    ("A", 30.0, -183.0, "rivage"),     # Bruxelles / Rivage: long tight downhill right
    ("S", 79.0, "t11_in"),
    ("A", 33.0, 77.0, "t11"),          # the unnamed left after Rivage
    ("S", 90.0, "pouhon_in"),          # downhill to Pouhon (slight right)
    ("A", 600.0, -9.0, "pouhon_kink"),
    ("S", 93.0, "pouhon_in2"),
    ("A", 63.0, 77.0, "pouhon1"),      # Pouhon: fast double-apex left
    ("S", 40.0, "pouhon_mid"),
    ("A", 90.0, 72.0, "pouhon2"),
    ("S", 191.0, "fagnes_in"),
    ("A", 49.0, -100.0, "fagnes_r"),   # Fagnes right-left
    ("S", 18.0, "fagnes_gap"),
    ("A", 48.0, 90.0, "fagnes_l"),
    ("S", 115.0, "campus_in"),
    ("A", 31.0, -93.0, "campus"),      # Campus right
    ("S", 82.0, "stavelot_in"),
    ("A", 63.0, -74.0, "stavelot"),    # Stavelot right
    ("S", 40.0, "carriere_in"),
    ("A", 259.0, -42.0, "carriere"),   # Courbe de la Carriere: long right through the forest
    ("S", 116.0, "blanch_in"),
    ("A", 213.0, 39.0, "blanchimont1"),  # Blanchimont: fast left sweepers
    ("S", 63.0, "blanch_mid"),
    ("A", 87.0, 46.0, "blanchimont2"),
    ("S", 145.0, "busstop_in"),
    ("A", 376.0, -17.0, "busstop_bend"),
    ("S", 86.0, "busstop_in2"),
    ("A", 24.0, -102.0, "busstop_r"),  # Bus Stop chicane right ...
    ("S", 10.0, "busstop_gap"),
    ("A", 24.0, None, "busstop_l"),    # ... left (angle closes the heading to exactly -360)
    ("S", 201.0, "pit"),               # pit straight -> start line
]
FIXED = ("start", "kemmel1", "kemmel2", "pit", "busstop_gap", "combes_gap")  # the other straights close the loop
HEAD0 = math.radians(120.0)            # start heading (Blender XY): the long axis lies along Blender Y (Unity Z)
KSIG = 9.0                             # curvature smoothing (m): transition curves


def _segs():
    tot = sum(sg[2] for sg in SEGS if sg[0] == "A" and sg[2] is not None)
    out = []
    for sg in SEGS:
        if sg[0] == "A" and sg[2] is None:
            out.append(("A", sg[1], -360.0 - tot, sg[3]))
        else:
            out.append(sg)
    return out


def _raw_end(segs, lens):
    x = y = 0.0; h = HEAD0
    for sg in segs:
        if sg[0] == "S":
            l = lens.get(sg[2], sg[1])
            x += l * math.cos(h); y += l * math.sin(h)
        else:
            R, a = sg[1], math.radians(sg[2]); sgn = 1 if a > 0 else -1
            cx, cy = x - sgn * R * math.sin(h), y + sgn * R * math.cos(h)
            h += a
            x, y = cx + sgn * R * math.sin(h), cy - sgn * R * math.cos(h)
    return x, y


def _solve(segs):
    """Close the loop by stretching the straights: weighted minimum-norm Newton steps, each straight's weight its
    length squared (so every one changes by about the same fraction); FIXED ones keep their length."""
    lens = {sg[2]: sg[1] for sg in segs if sg[0] == "S"}
    names = [n for n in lens if n not in FIXED]
    wt = {n: lens[n] ** 2 for n in names}
    for _ in range(40):
        ex, ey = _raw_end(segs, lens)
        if math.hypot(ex, ey) < 1e-4: break
        J = []
        for n in names:
            l2 = dict(lens); l2[n] += 0.5
            e2 = _raw_end(segs, l2)
            J.append(((e2[0] - ex) / 0.5, (e2[1] - ey) / 0.5))
        a = sum(wt[n] * j[0] * j[0] for n, j in zip(names, J)); b = sum(wt[n] * j[0] * j[1] for n, j in zip(names, J))
        c = sum(wt[n] * j[1] * j[1] for n, j in zip(names, J))
        det = a * c - b * b
        u = (c * -ex - b * -ey) / det; v = (-b * -ex + a * -ey) / det
        for n, j in zip(names, J):
            lens[n] += wt[n] * (j[0] * u + j[1] * v)
    return lens


def _gsmooth(a, sig, ds):
    n = len(a); k = int(math.ceil(4 * sig / ds))
    w = [math.exp(-0.5 * (q * ds / sig) ** 2) for q in range(-k, k + 1)]; sw = sum(w)
    return [sum(w[q + k] * a[(i + q) % n] for q in range(-k, k + 1)) / sw for i in range(n)]


def layout(ds=2.0):
    """-> (points every ds metres, {segment name: (s0, s1) arc-length range}, total length)."""
    segs = _segs()
    lens = _solve(segs)
    parts = []; rng = {}; s = 0.0
    for sg in segs:
        if sg[0] == "S":
            l = lens.get(sg[2], sg[1]); parts.append((l, 0.0)); rng[sg[2]] = (s, s + l)
        else:
            l = sg[1] * math.radians(abs(sg[2])); parts.append((l, (1 if sg[2] > 0 else -1) / sg[1])); rng[sg[3]] = (s, s + l)
        s += l
    tot = s
    N = int(round(tot / ds)); ds = tot / N
    k = [0.0] * N; edges = []; acc = 0.0
    for (l, kk) in parts:
        edges.append((acc, acc + l, kk)); acc += l
    e = 0
    for i in range(N):
        si = (i + 0.5) * ds
        while e < len(edges) - 1 and si >= edges[e][1]: e += 1
        k[i] = edges[e][2]
    k = _gsmooth(k, KSIG, ds)
    corr = (math.radians(-360.0) - sum(k) * ds) / tot
    k = [q + corr for q in k]
    x = [0.0]; y = [0.0]; h = HEAD0
    for i in range(N):
        hm = h + 0.5 * k[i] * ds
        x.append(x[-1] + ds * math.cos(hm)); y.append(y[-1] + ds * math.sin(hm)); h += k[i] * ds
    ex, ey = x[N], y[N]
    P = [(x[i] - ex * i / N, y[i] - ey * i / N) for i in range(N)]
    # centre the bounding box on the origin (MK_TRACK_CENTER), whole metres
    ox = round(-0.5 * (min(p[0] for p in P) + max(p[0] for p in P)))
    oy = round(-0.5 * (min(p[1] for p in P) + max(p[1] for p in P)))
    P = [(p[0] + ox, p[1] + oy) for p in P]
    return P, rng, tot


def mountain_pts():
    return layout()[0]


if __name__ == "__main__":
    P, rng, tot = layout()
    print("L %.1f  pts %d" % (tot, len(P)))
    xs = [p[0] for p in P]; ys = [p[1] for p in P]
    print("bbox x %.0f..%.0f  y %.0f..%.0f" % (min(xs), max(xs), min(ys), max(ys)))
    for n, (a, b) in rng.items(): print("  %-14s %7.1f %7.1f" % (n, a, b))
