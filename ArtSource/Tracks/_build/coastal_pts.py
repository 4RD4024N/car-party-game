"""Ege Sahil Yolu centre line: a wide, party-game take on the Circuit de Monaco, clockwise (seen from above, +Z).

The line is drawn as a turtle (straights and circular arcs, + = left, - = right) and sampled every ~6 m; the
Catmull-Rom spline in track_lib.spline_xy smooths it. Two straights are solved so the loop closes exactly.
Frame: x = east, y = north. The start/finish straight runs north along x = 0, the hill (Casino) lies to the
north-east, the sea and the harbour lie outside the loop on the left of the return leg (tunnel -> quay -> pool).

    coastal_pts()   -> [(x, y), ...]  (closed, no repeated end point; the first point is the start line)
    coastal_marks() -> {name: (x, y)} named spots (corner entries/exits) for the height/width/zone tables
"""
import math

# (kind, ...): ("S", length, mark) or ("A", radius, degrees, mark); mark names the point at the END of the piece.
# "S?" straights are the two solved for closure (their listed length is a first guess).
PLAN = [
    ("S?", 255.0, "devote_in"),                       # Boulevard: start/finish straight, heading north
    ("A", 30.0, -90.0, "devote_out"),                 # Sainte Devote (tight right)
    ("S", 150.0, "rivage_a"),                         # Beau Rivage climb
    ("A", 320.0, 22.0, "rivage_b"),                   #   its gentle left kink
    ("S", 190.0, "massenet_in"),
    ("A", 75.0, 68.0, "massenet_out"),                # Massenet (long left sweep)
    ("S", 25.0, "casino_in"),
    ("A", 42.0, -125.0, "casino_out"),                # Casino Square (right)
    ("S", 150.0, "mirabeau_in"),                      # down the Spelugues
    ("A", 32.0, -100.0, "mirabeau_out"),              # Mirabeau Haute (right)
    ("S", 100.0, "hairpin_in"),                        # down to the hotel
    ("A", 22.0, 180.0, "hairpin_out"),                # Grand Hotel hairpin (left, 180 deg, r 22 m)
    ("S", 90.0, "mbas_in"),
    ("A", 40.0, -80.0, "mbas_out"),                   # Mirabeau Bas (right)
    ("S", 90.0, "portier_in"),
    ("A", 34.0, -90.0, "portier_out"),                # Portier (right) onto the seafront
    ("S", 70.0, "tunnel_in"),
    ("A", 380.0, -55.0, "tunnel_mid"),                # the tunnel, curving right along the sea
    ("S", 90.0, "tunnel_out"),
    ("S?", 120.0, "chicane_in"),                      # fast downhill run to the harbour
    ("A", 40.0, 24.0, "chicane_mid"),                 # Nouvelle Chicane: left ...
    ("A", 40.0, -24.0, "chicane_out"),                #   ... right
    ("S", 140.0, "tabac_in"),
    ("A", 45.0, 75.0, "tabac_out"),                   # Tabac (left)
    ("S", 60.0, "pool1_in"),
    ("A", 60.0, 35.0, "pool1_a"),                     # Swimming pool 1: left ...
    ("A", 60.0, -20.0, "pool1_out"),                  #   ... right
    ("S", 70.0, "pool2_in"),
    ("A", 55.0, -28.0, "pool2_a"),                    # Swimming pool 2: right ...
    ("A", 55.0, 28.0, "pool2_out"),                   #   ... left
    ("S", 95.0, "rascasse_in"),
    ("A", 24.0, -130.0, "rascasse_out"),              # La Rascasse (tight right)
    ("S", 30.0, "noghes_in"),
    ("A", 30.0, -50.0, "noghes_out"),                 # Anthony Noghes (right) back onto the straight
    ("S", 95.0, "finish"),
]
START_HEADING = 90.0
# the start line sits here so the loop is centred on the origin (MK_TRACK_CENTER = Blender origin)
ORIGIN = (-440.0, -290.0)
STEP = 6.0


def _walk(plan):
    x, y, h = ORIGIN[0], ORIGIN[1], math.radians(START_HEADING)
    pts, marks = [(x, y)], {}
    for p in plan:
        if p[0] in ("S", "S?"):
            n = max(1, int(math.ceil(p[1] / STEP)))
            for k in range(n):
                x += math.cos(h) * p[1] / n; y += math.sin(h) * p[1] / n
                pts.append((x, y))
            marks[p[2]] = (x, y)
        else:
            r, a = p[1], math.radians(p[2])
            ln = r * abs(a)
            n = max(2, int(math.ceil(ln / STEP)))
            sg = 1.0 if a > 0 else -1.0
            cx, cy = x - sg * math.sin(h) * r, y + sg * math.cos(h) * r
            for k in range(1, n + 1):
                hh = h + a * k / n
                pts.append((cx + sg * math.sin(hh) * r, cy - sg * math.cos(hh) * r))
            h += a
            x, y = pts[-1]
            marks[p[3]] = (x, y)
    return pts, marks, math.degrees(h)


def _solved_plan():
    """Adjusts the two "S?" straights so the turtle ends where it started (end position is linear in them)."""
    free = [k for k, p in enumerate(PLAN) if p[0] == "S?"]
    plan = [list(p) for p in PLAN]
    def end(pl):
        return _walk([tuple(p) for p in pl])[0][-1]
    e0 = end(plan)
    J = []
    for k in free:
        pl = [list(p) for p in plan]; pl[k][1] += 1.0
        e1 = end(pl); J.append((e1[0] - e0[0], e1[1] - e0[1]))
    (a, c), (b, d) = J[0], J[1]
    det = a * d - b * c
    dx, dy = ORIGIN[0] - e0[0], ORIGIN[1] - e0[1]
    u = (dx * d - dy * b) / det; v = (a * dy - c * dx) / det
    plan[free[0]][1] += u; plan[free[1]][1] += v
    return [tuple(p) for p in plan]


def coastal_pts():
    pts, _, h = _walk(_solved_plan())
    assert abs(h - (START_HEADING - 360.0)) < 1e-6, h
    assert math.hypot(pts[-1][0] - ORIGIN[0], pts[-1][1] - ORIGIN[1]) < 1e-6
    return [(round(x, 3), round(y, 3)) for x, y in pts[:-1]]


def coastal_marks():
    return _walk(_solved_plan())[1]


def solved_lengths():
    return [round(p[1], 1) for p in _solved_plan() if p[0] == "S?"]


if __name__ == "__main__":
    P = coastal_pts()
    xs = [p[0] for p in P]; ys = [p[1] for p in P]
    print("points", len(P), "x", min(xs), max(xs), "y", min(ys), max(ys), "free straights", solved_lengths())
