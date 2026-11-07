# -*- coding: utf-8 -*-
# TRAFIKTE SAKLAMBAC map 2 - "Istanbul Mahallesi": the street plan (docs/MapPlan.md 3.19.2).
#   A warped lattice on a hill that climbs from the sea (south) to the mosque (north-east). Searches jitter seeds until
#   every rule below holds, then writes the node table into TrafficIstLayout.Data.cs (the game never generates it).
# Usage: python ArtSource/Maps/_build/TrafficIstLayout.py
import math, os, random

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.abspath(os.path.join(HERE, "..", "..", "..", "Assets", "_Game", "Scripts", "Runtime", "Modes", "Party", "TrafficIstLayout.Data.cs"))

N = 9            # lattice lines, ghost ring included (0 and 8)
BORDER = 232.0   # the ghost ring: the ground's edge
AVENUE = 4       # the column of the tram avenue
ROAD, AVE = 6.5, 11.0
ROW_Y = [1.0, 5.0, 10.5, 16.5, 22.0, 27.0, 29.5]

# Streets left out of the lattice: (i, j) = the south / west node. H = along x, V = along z.
NO_H = {(2, 3), (5, 3), (1, 5), (5, 5), (3, 6), (6, 2)}
NO_V = {(2, 1), (6, 2), (3, 3), (2, 5), (6, 5), (5, 4)}

# Cells by their south-west node, south row first: B houses, M square, S police station, C mosque.
CELLS = [
    "BBBBBB",
    "BMBBSB",
    "BBBBBB",
    "BBBBMB",
    "BMBBBB",
    "BBBBCB",
]
STATION = (5, 2)
MOSQUE = (5, 6)


def streets():
    out = []
    for j in range(1, 8):
        for i in range(1, 7):
            if (i, j) not in NO_H:
                out.append(((i, j), (i + 1, j), ROAD))
    for i in range(1, 8):
        for j in range(1, 7):
            if (i, j) not in NO_V:
                out.append(((i, j), (i, j + 1), AVE if i == AVENUE else ROAD))
    return out


def build(seed):
    r = random.Random(seed)
    jx = [[0.0] * N for _ in range(N)]
    jz = [[0.0] * N for _ in range(N)]
    jy = [[0.0] * N for _ in range(N)]
    p1, p2, p3 = r.uniform(0, 6.28), r.uniform(0, 6.28), r.uniform(0, 6.28)
    for i in range(1, 8):
        for j in range(1, 8):
            jx[i][j] = 7 * math.sin(j * 1.1 + p1 + i * 0.5) + r.uniform(-5, 5)
            jz[i][j] = 7 * math.sin(i * 1.2 + p2 - j * 0.4) + r.uniform(-5, 5)
            jy[i][j] = 1.9 * math.sin(i * 1.4 + p3 + j * 0.6) + r.uniform(-0.6, 0.6)
            if i in (1, 7):
                jx[i][j] = max(-5.0, min(5.0, jx[i][j]))
            if j == 7:
                jz[i][j] = max(-5.0, min(1.0, jz[i][j]))
            if j == 1:
                jz[i][j] = 3.0 * math.sin(i * 0.9 + p2)
                jy[i][j] = 0.0
            if i == AVENUE:
                jx[i][j] = 7.0 * math.sin(j * 0.75 + p1)
                jy[i][j] = max(-0.4, min(0.4, jy[i][j]))
            if j == 4 and i in (5, 6):
                jy[i][j] = -1.5
    P = [[None] * N for _ in range(N)]
    for i in range(1, 8):
        for j in range(1, 8):
            x = -210 + 70 * (i - 1) + jx[i][j]
            z = -205 + 70 * (j - 1) + jz[i][j]
            y = ROW_Y[j - 1] + jy[i][j]
            P[i][j] = [x, z, y]
    # A level terrace for the station's yard.
    (si, sj) = STATION
    level = 7.0
    for (a, b) in ((si, sj), (si + 1, sj), (si, sj + 1), (si + 1, sj + 1)):
        P[a][b][2] = level + (2.0 if b > sj else 0.0)
    # The hill top: the mosque's court nearly level, the highest ground of the map.
    (mi, mj) = MOSQUE
    for (a, b) in ((mi, mj), (mi + 1, mj), (mi, mj + 1), (mi + 1, mj + 1)):
        P[a][b][2] = 30.0 + (0.5 if a > mi else 0.0)
    # The ghost ring: straight on the ground's edge, at the height of the node inside it.
    for k in range(1, 8):
        P[0][k] = [-BORDER, P[1][k][1], P[1][k][2]]
        P[8][k] = [BORDER, P[7][k][1], P[7][k][2]]
        P[k][0] = [P[k][1][0], -BORDER, P[k][1][2]]
        P[k][8] = [P[k][7][0], BORDER, P[k][7][2]]
    P[0][0] = [-BORDER, -BORDER, P[1][1][2]]
    P[8][0] = [BORDER, -BORDER, P[7][1][2]]
    P[0][8] = [-BORDER, BORDER, P[1][7][2]]
    P[8][8] = [BORDER, BORDER, P[7][7][2]]
    return P


def angle(a, b):
    return math.degrees(math.atan2(b[1] - a[1], b[0] - a[0]))


FAIL = {}


def bad(k):
    FAIL[k] = FAIL.get(k, 0) + 1
    return None


def check(P):
    S = streets()
    adj = {}
    worst = dict(grade=0, twist=0, minang=180, avebend=0, minlen=999, maxlen=0, cellang=(180, 0))
    for (a, b, half) in S:
        pa, pb = P[a[0]][a[1]], P[b[0]][b[1]]
        ln = math.hypot(pb[0] - pa[0], pb[1] - pa[1])
        grade = abs(pb[2] - pa[2]) / ln
        lim = 0.1 if half == AVE else 0.14
        if grade > lim:
            return bad('grade')
        if ln < 50 or ln > 94:
            return bad('len')
        worst["grade"] = max(worst["grade"], grade)
        worst["minlen"] = min(worst["minlen"], ln)
        worst["maxlen"] = max(worst["maxlen"], ln)
        adj.setdefault(a, []).append(b)
        adj.setdefault(b, []).append(a)
    for node, near in adj.items():
        if len(near) < 2:
            return None
        pn = P[node[0]][node[1]]
        angs = sorted(angle(pn, P[q[0]][q[1]]) for q in near)
        for k in range(len(angs)):
            d = (angs[(k + 1) % len(angs)] - angs[k]) % 360
            if len(angs) == 1:
                continue
            if d < 58:
                return bad('ang')
            worst["minang"] = min(worst["minang"], d)
    # all nodes reached
    seen, todo = set(), [next(iter(adj))]
    while todo:
        q = todo.pop()
        if q in seen:
            continue
        seen.add(q)
        todo.extend(adj[q])
    if len(seen) != 49 or len(adj) != 49:
        return None
    # the avenue runs nearly straight (no street-car corner limit, a tram can follow it)
    for j in range(2, 7):
        a, b, c = P[AVENUE][j - 1], P[AVENUE][j], P[AVENUE][j + 1]
        d = abs((angle(b, c) - angle(a, b) + 180) % 360 - 180)
        if d > 9:
            return bad('avebend')
        worst["avebend"] = max(worst["avebend"], d)
    # cells: convex, not too skewed, gently twisted
    for i in range(0, 8):
        for j in range(0, 8):
            q = [P[i][j], P[i + 1][j], P[i + 1][j + 1], P[i][j + 1]]
            t = q[0][2] + q[2][2] - q[1][2] - q[3][2]
            if abs(t) > 4.2:
                return bad('twist')
            worst["twist"] = max(worst["twist"], abs(t))
            for k in range(4):
                a, b, c = q[k - 1], q[k], q[(k + 1) % 4]
                d = (angle(b, a) - angle(b, c)) % 360
                if d < 62 or d > 118:
                    return bad('cell')
                worst["cellang"] = (min(worst["cellang"][0], d), max(worst["cellang"][1], d))
    return worst


def main():
    for seed in range(1, 300000):
        P = build(seed)
        w = check(P)
        if w:
            break
    else:
        raise SystemExit("no layout %r" % FAIL)
    print("seed", seed, {k: (round(v, 3) if isinstance(v, float) else v) for k, v in w.items()})
    deg = {}
    for (a, b, _) in streets():
        deg[a] = deg.get(a, 0) + 1
        deg[b] = deg.get(b, 0) + 1
    print("streets", len(streets()), "degree counts", {d: sum(1 for v in deg.values() if v == d) for d in set(deg.values())})

    def arr(idx, fmt="{:.2f}f"):
        rows = []
        for j in range(N):
            rows.append("            " + ", ".join(fmt.format(P[i][j][idx]) for i in range(N)) + ",")
        return "\n".join(rows)

    noH = ", ".join("({}, {})".format(*e) for e in sorted(NO_H))
    noV = ", ".join("({}, {})".format(*e) for e in sorted(NO_V))
    cells = "\n".join('            "{}",'.format(c) for c in CELLS)
    text = """// Written by ArtSource/Maps/_build/TrafficIstLayout.py (seed {seed}). Do not edit by hand.
namespace CarParty.Modes
{{
    public static partial class TrafficIstLayout
    {{
        /// <summary>Lattice lines, the ghost ring on the ground's edge included.</summary>
        public const int Lines = {n};
        public const float Border = {border:.1f}f;
        public const int AvenueColumn = {ave};

        // [j * Lines + i], metres from the city's centre.
        static readonly float[] LatticeX =
        {{
{xs}
        }};
        static readonly float[] LatticeZ =
        {{
{zs}
        }};
        static readonly float[] LatticeY =
        {{
{ys}
        }};

        static readonly (int i, int j)[] MissingAlongX = {{ {noh} }};
        static readonly (int i, int j)[] MissingAlongZ = {{ {nov} }};

        // By the cell's south-west node (i - 1, j - 1), the sea's row first: B houses, M square, S station, C mosque.
        static readonly string[] CellPlan =
        {{
{cells}
        }};
    }}
}}
""".format(seed=seed, n=N, border=BORDER, ave=AVENUE, xs=arr(0), zs=arr(1), ys=arr(2), noh=noH, nov=noV, cells=cells)
    with open(OUT, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)
    print("written", OUT)
    print("y range", min(P[i][j][2] for i in range(N) for j in range(N)), max(P[i][j][2] for i in range(N) for j in range(N)))


main()
