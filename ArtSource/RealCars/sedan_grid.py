"""
The outer skin of a four-door saloon with a boot, from a table of measurements: ring, top and side patches on one grid of quads, as
rally_sedan_shell.py builds them. A car's shell module holds only its numbers and one line, SHELL = Sedan(...); its generator uses SHELL
where the older cars use their shell module (cargrid.Skin asks for the same names).
Blender axes: Z up, nose -Y, the car's left +X.
"""
import math
from mathutils import Vector
from cargrid import Mono, Outline, Spline, fair, lerp, sm

ROWK = ["lo", "li", "ml", "mb", "mt", "bt", "bi", "lb", "ch"]     # sill, its fold, bumper's lower edge, middle, upper edge, shelf, lamps' foot, waist
SUB = [1, 3, 2, 1, 3, 2, 1, 3]                                    # segments between those rows
KINK = {"li", "bt", "bi", "lb", "ch"}
KEYS = ["F0", "F1", "FG", "F2", "FC", "FE", "FD", "SE", "LE", "A0", "A1", "B0", "B1", "LR", "SR", "RC", "R2", "R1", "R0"]      # the columns ROWZ and ROWA give
SEGS = dict(F0=4, F1=1, FG=2, F2=3, FC=1, FE=1, FD=1, SE=1, LE=3, A0=3, AX=3, A1=3, HR=1, WB=1, DF=2, GS=4, WT=4, BF=1, DR=1, BG=4, QM=3, GE=1, DE=2, B0=3, BX=3, B1=4,
            LR=2, SR=2, RC=3, R2=3, R1=4, R0=0)
NUP = 6                                                           # segments from "ch" up to the last row
SK = 7                                                            # rows of the side windows' patch


class Sedan:
    CREASE = 5                                                    # the bonnet's crease runs along this column
    crease, shoulder, screen_b, back_b, press = .0165, .0095, .012, (.029, .011), None

    def __init__(self, **t):
        """O outline; cols {name: (s or f(self, z), (kind, place on the last row))}; ROWZ, ROWA; ex, ez the belt / bonnet edge; the nose's and
        tail's curves; hood, roof, roof_e, deck; topy; hood_rear, foot, head, roof_rear, back; panel; full; lip."""
        self.__dict__.update(t)
        o = Outline(self.O, nose=1.02, tail=1.00, side=(.98, .95))
        self.SMAX, self.outline, self.s_y, self.s_nose, self.s_tail = o.max, o.at, o.s_y, o.s_nose, o.s_tail
        self.NAMES, self.CI, i = list(SEGS), {}, 0
        for n, k in SEGS.items():
            self.CI[n] = i
            i += k
        CI = self.CI
        self.NC, self.NX, self.SK = i + 1, CI["FC"], SK
        assert self.NX == CI["R0"] - CI["RC"]
        self.RI, i = {}, 0
        for n, k in zip(ROWK, SUB + [NUP]):
            self.RI[n] = i
            i += k
        self.NR = i + 1
        self.JS = list(range(self.NX, CI["RC"] + 1))
        self.SHOULDER = self.RI["ch"] + 2
        self._pos = [self._place(c) for c in range(self.NC)]
        kc = [self._pos[CI[k]] for k in KEYS]
        self.ZT = {r: Mono(list(zip(kc, self.ROWZ[r]))) for r in ROWK}
        self.AT = {r: Mono(list(zip(kc, self.ROWA[r]))) for r in ROWK}
        self.EX, self.EZ = Spline(*zip(*self.ex)), Spline(*zip(*self.ez))
        self.HOOD_Z, self.ROOF_Z, self.ROOF_E, self.DECK_Z = (Spline(*zip(*q)) for q in (self.hood, self.roof, self.roof_e, self.deck))
        self.PANEL = Mono(self.panel)
        self.FULL = Mono([(self._pos[CI[k]], v) for k, v in self.full])
        # axle, columns of the opening's upper corners and middle, the row it reaches up to (in front it cuts the waist line, behind not)
        self.ARCH = ((self.AXF, CI["A0"], CI["AX"], CI["A1"], "ch"), (self.AXR, CI["B0"], CI["BX"], CI["B1"], "lb"))

    # ---- columns
    def _split(self, c):
        k = max(i for i, n in enumerate(self.NAMES) if self.CI[n] <= c)
        n = self.NAMES[k]
        return k, n, (c - self.CI[n]) / SEGS[n] if SEGS[n] else 0.0

    def _col(self, name, z):
        s = self.cols[name][0]
        return s(self, z) if callable(s) else s

    def _place(self, c):
        """A representative arc length of every dense column: the tables run over it."""
        k, _n, f = self._split(c)

        def v(i):
            n = self.NAMES[i]
            if self.cols[n][0] is None:
                ax = self.AXF if n[0] == "A" else self.AXR
                return self.s_y(ax + {"0": -1, "X": 0, "1": 1}[n[1]] * .45 * self.RA)
            return self._col(n, .5)
        return lerp(v(k), v(k + 1), f) if f else v(k)

    def col_s(self, c, z):
        """Arc length of dense column c at height z on the lower rows; the columns beside an arch end on its circle."""
        k, _n, f = self._split(c)

        def v(i):
            n = self.NAMES[i]
            if self.cols[n][0] is not None:
                return self._col(n, z)
            ax = self.AXF if n[0] == "A" else self.AXR
            if n[1] == "X":
                return self.s_y(ax)
            zc = min(z, self.ZT["ch" if n[0] == "A" else "lb"](self._pos[self.CI[n]]))      # above the opening's corner the column runs straight up
            h = math.sqrt(max(0.0, self.RA ** 2 - (zc - self.ZC) ** 2))
            up = max(0.0, z - zc)
            return self.s_y({"A0": ax - h, "A1": ax + h, "B0": ax - h + .42 * up, "B1": ax + h}[n])
        return lerp(v(k), v(k + 1), f) if f else v(k)

    # ---- the ring
    def section(self, c):
        """The ring's lower rows at dense column c: [(z, a)]."""
        s = self._pos[c]
        zk, ak = [self.ZT[r](s) for r in ROWK], [self.AT[r](s) for r in ROWK]
        out, i0 = [], 0
        for i in range(1, len(ROWK)):
            if ROWK[i] in KINK or i == len(ROWK) - 1:
                idx = list(range(i0, i + 1))
                t = [0.0]
                for j in idx[1:]:
                    t.append(t[-1] + math.hypot(zk[j] - zk[j - 1], ak[j] - ak[j - 1]) + 1e-6)
                mz, ma = Mono(list(zip(t, [zk[j] for j in idx]))), Mono(list(zip(t, [ak[j] for j in idx])))
                for n, j in enumerate(idx[:-1]):
                    for q in range(SUB[j]):
                        tt = lerp(t[n], t[n + 1], q / SUB[j])
                        out.append((mz(tt), ma(tt)))
                i0 = i
        out.append((zk[-1], ak[-1]))
        return out

    def edge_point(self, c):
        """The ring's last row: bonnet edge, belt, boot edge."""
        k, n, f = self._split(c)
        kind, v = self.cols[n][1]
        if f:
            kind2, v2 = self.cols[self.NAMES[k + 1]][1]
            if kind == "n" and kind2 == "y":
                kind, v = "y", lerp(self.nose_y(v), v2, f)
            elif kind == "y" and kind2 == "t":
                v = lerp(v, self.tail_y(v2), f)
            else:
                v = lerp(v, v2, f)
        if kind == "n":
            return Vector((v, self.nose_y(v), self.nose_z(v)))
        if kind == "t":
            return Vector((v, self.tail_y(v), self.tail_z(v)))
        return Vector((self.EX(v), v, self.EZ(v)))

    def _lip(self, y, z):
        """The wing swells out to the arch's edge."""
        h, w = self.lip
        for ax in (self.AXF, self.AXR):
            d = math.hypot(y - ax, z - self.ZC) - self.RA
            if z > self.ZC - .12 and d < w:
                return h * (1 - sm(d / w)) * sm((z - self.ZC + .12) / .12)
        return 0.0

    def ring(self):
        """G[r][c]: points of the ring (None inside the arches)."""
        CI, RI = self.CI, self.RI
        G = [[None] * self.NC for _ in range(self.NR)]
        rch = RI["ch"]
        lbm, chm = self.ROWA["lb"][-1], self.ROWA["ch"][-1]
        x0 = self.panel[4][0]
        for c in range(self.NC):
            sec = self.section(c)
            ar = next((a for a in self.ARCH if a[1] <= c <= a[3]), None)
            E = self.edge_point(c)
            inside = ar and ar[1] < c < ar[3]
            for r in range(rch + 1):
                z, a = sec[r]
                if inside:
                    r0 = RI[ar[4]]
                    if r < r0:
                        continue
                    ax, c0, _cm, c1, row = ar                    # the crown between the opening's two upper corners, on the circle
                    t0 = math.pi - math.asin((self.ZT[row](self._pos[c0]) - self.ZC) / self.RA)
                    t1 = math.asin((self.ZT[row](self._pos[c1]) - self.ZC) / self.RA)
                    t = lerp(t0, t1, (c - c0) / (c1 - c0))
                    y, z0 = ax + self.RA * math.cos(t), self.ZC + self.RA * math.sin(t)
                    f = (r - r0) / (rch - r0) if rch > r0 else 0.0
                    s = lerp(self.s_y(y), self.col_s(c, sec[rch][0]), f) if f else self.s_y(y)
                    z = lerp(z0, sec[rch][0], f)
                    a = lerp(sec[r0][1], a, f) if f else sec[r0][1]
                else:
                    s = self.col_s(c, z)
                x, y, nx, ny = self.outline(s)
                o = self._lip(y, z) - a
                p = G[r][c] = Vector((x + nx * o, y + ny * o, z))
                if r >= RI["bi"] and c >= CI["SR"] - 1:          # the tail between and round the lamps, one curve seen from above
                    lean = lbm - lerp(lbm, chm, (r - RI["lb"]) / (rch - RI["lb"])) if r > RI["bi"] else .008
                    p.y = self.PANEL(p.x) + lean * (1 - sm((p.x - x0) / .18))
            P = G[rch][c]
            C = ((P + E) * .5).lerp(Vector((P.x, P.y, E.z)), self.FULL(self._pos[c]))
            for j in range(1, NUP + 1):
                t = j / NUP
                G[rch + j][c] = P * (1 - t) ** 2 + C * (2 * t * (1 - t)) + E * (t * t)
        return G

    # ---- the top
    def col_t(self, i, y):
        """Share of the half width at which column i runs at y (the bonnet's crease leans out toward the screen)."""
        yb = self.cols["B1"][1][1] + .04
        n = self.cols
        nose = [n[k][1][1] / n["FC"][1][1] for k in ("F0", "F1", "FG", "F2", "FC")]
        a = [lerp(0, nose[1], q / 4) for q in range(4)] + [nose[1], nose[2], lerp(nose[2], nose[3], .5), nose[3], lerp(nose[3], 1, 1 / 3), lerp(nose[3], 1, 2 / 3), 1.0]
        tl = [n[k][1][1] / n["RC"][1][1] for k in ("R0", "R1", "R2", "RC")]
        d = [lerp(0, tl[1], q / 4) for q in range(4)] + [lerp(tl[1], tl[2], q / 3) for q in range(3)] + [lerp(tl[2], 1, q / 3) for q in range(3)] + [1.0]
        b = [0, .124, .248, .372, .496, .620, .700, .778, .853, .927, 1.0]
        g = [0, .112, .224, .336, .448, .555, .655, .745, .835, .9165, 1.0]
        wb = self.cols["WB"][1][1]
        u = lerp(a[i], b[i], sm((y - self.nose_y(0)) / (.92 * (wb - self.nose_y(0)))))
        u = lerp(u, g[i], sm((y - wb + .06) / .10) * (1 - sm((y - yb) / .22)))
        return lerp(u, d[i], sm((y - yb) / (.94 * (self.tail_y(0) - yb))))

    def top_edge_y(self, c):
        k, n, f = self._split(c)
        return lerp(self.topy[n], self.topy[self.NAMES[k + 1]], f) if f else self.topy[n]

    def top(self, G):
        """T[j][i]: j over JS (the ring's side columns), i from the middle out."""
        CI, NX, last = self.CI, self.NX, self.NR - 1
        crown = lambda zc, ze, t, p: zc + (ze - zc) * t ** p
        c_hr, c_wb, c_wt, c_bx, c_b1, c_rc = (CI[k] for k in ("HR", "WB", "WT", "BX", "B1", "RC"))
        ywb, ywt, ybx, yb1 = self.cols["WB"][1][1], self.topy["WT"], self.topy["BX"], self.cols["B1"][1][1]
        xn, xt = self.cols["FC"][1][1], self.cols["RC"][1][1]
        zn, zt = self.nose_z, self.tail_z
        r0, r1, d0 = self.roof[0][0], self.roof[-1][0], self.deck[0][0]
        T = []
        for c in self.JS:
            E, row = G[last][c], []
            for i in range(NX + 1):
                if c <= c_hr:                                    # bonnet
                    k = max(0.0, (E.y - self.nose_y(xn)) / (self.hood_rear(1) - self.nose_y(xn)))
                    t = self.col_t(i, E.y)
                    y0 = self.nose_y(t * xn)
                    y, x = lerp(y0, self.hood_rear(t), k), E.x * t
                    z = crown(self.HOOD_Z(lerp(self.nose_y(0), self.hood_rear(0), k)), E.z, t, 2.3)
                    z += (zn(t * xn) - crown(self.HOOD_Z(self.nose_y(0)), zn(xn), t, 2.3)) * (1 - min(1, k)) ** 3
                    h = self.crease * sm(k * 1.02) ** 0.9 if k > 0 else 0.0                # the raised middle between the creases
                    if i <= self.CREASE:
                        z += h * (0.35 + 0.65 * (i / self.CREASE) ** 2) - h * 0.35
                    elif i == self.CREASE + 1:
                        z -= h * 0.15
                elif c <= c_wt:                                  # windscreen
                    k = (E.y - ywb) / (ywt - ywb)
                    t = self.col_t(i, ywb + .08 + (ywt - ywb) * .9 * k)
                    (y0, z0), y1 = self.foot(t), self.head(t)
                    z1 = crown(self.ROOF_Z(r0), self.ROOF_E(ywt)[1], t, 2.5)
                    b = 4 * k * (1 - k)
                    x = (lerp(self.EX(ywb), self.ROOF_E(ywt)[0], k) + .010 * b) * t
                    y, z = lerp(y0, y1, k) - .006 * b, lerp(z0, z1, k) + self.screen_b * b
                elif c <= c_bx:                                  # roof
                    ye = self.top_edge_y(c)
                    k = (ye - ywt) / (ybx - ywt)
                    t = self.col_t(i, ye)
                    xe, ze = self.ROOF_E(ye)
                    x, y, z = xe * t, lerp(self.head(t), self.roof_rear(t), k), crown(self.ROOF_Z(lerp(r0, r1, k)), ze, t, 2.5)
                elif c <= c_b1:                                  # rear window
                    k = (c - c_bx) / (c_b1 - c_bx)
                    t = self.col_t(i, lerp(ybx, yb1, k))
                    y0, z0 = self.roof_rear(t), crown(self.ROOF_Z(r1), self.ROOF_E(ybx)[1], t, 2.5)
                    y1, z1 = self.back(t)
                    b = 4 * k * (1 - k)
                    x = (lerp(self.ROOF_E(ybx)[0], self.EX(yb1), k) + .010 * b) * t
                    y, z = lerp(y0, y1, k) + .004 * b, lerp(z0, z1, k) + lerp(*self.back_b, t * t) * b
                else:                                            # boot deck
                    k = (E.y - yb1) / (self.tail_y(xt) - yb1)
                    t = self.col_t(i, E.y)
                    x, y = E.x * t, lerp(self.back(t)[0], self.tail_y(t * xt), k)
                    z = crown(self.DECK_Z(lerp(d0, self.tail_y(0), k)), E.z, t, 2.2)
                    z += (zt(t * xt) - crown(self.DECK_Z(self.tail_y(0)), zt(xt), t, 2.2)) * k ** 3
                row.append(Vector((x, y, z)))
            if c <= c_wb or c >= c_b1:                           # borders exactly on the ring where the two meet
                row[NX] = E.copy()
            if c == NX:
                row = [G[last][i].copy() for i in range(NX + 1)]
            if c == c_rc:
                row = [G[last][CI["R0"] - i].copy() for i in range(NX + 1)]
            T.append(row)
        for mid, w in ((c_wt, 3), (c_bx, 2)):                    # the roof's edge runs round the screens' upper corners in a curve, not a corner
            for _ in range(3):
                e = {c: T[c - NX][NX].copy() for c in range(mid - w - 1, mid + w + 2)}
                for c in range(mid - w, mid + w + 1):
                    d = ((e[c - 1] + e[c + 1]) * .5 - e[c]) * .5 * (1 - abs(c - mid) / (w + 1))
                    for i in range(NX + 1):
                        T[c - NX][i] += d * (i / NX) ** 8
        print("FAIR bonnet and wings moved up to %.1f mm, flanks up to %.1f mm" % (self._faired(G, T) * 1000, self._flanks(G) * 1000))
        return T

    def _faired(self, G, T):
        """The bonnet and the front wings' shoulders as one surface without ripples (G is changed too); only heights move."""
        CI, NX, last, lo = self.CI, self.NX, self.NR - 1, self.RI["ch"]
        cs = list(range(NX + 1, CI["HR"] + 1))
        for c in cs:
            T[c - NX][NX] = G[last][c]                           # one point for both patches
        across = [[T[c - NX][i] for i in range(NX + 1)] + [G[r][c] for r in range(last - 1, lo - 1, -1)] for c in cs]
        along = [[T[0][i]] + [T[c - NX][i] for c in cs] for i in range(NX + 1)] + [[G[r][c] for c in cs + [CI["WB"]]] for r in range(lo, last)]
        stay = list(T[0]) + list(T[CI["HR"] - NX]) + [G[lo][c] for c in cs] + [G[r][c] for r in range(lo, last) for c in (CI["HR"], CI["WB"])]
        far = fair(across + along, stay, .006, (2,))
        for c in cs:
            T[c - NX][NX] = G[last][c].copy()
        return far

    def _flanks(self, G):
        """The sides from the front wing to the rear corner, over the arches: only their width moves; the belt and the waist stay."""
        CI, last, lo = self.CI, self.NR - 1, self.RI["ch"]
        cs = list(range(CI["LE"], CI["LR"] + 1))
        along = [[G[r][c] for c in cs] for r in range(lo, last)]
        across = [[G[r][c] for r in range(lo, last + 1)] for c in cs]
        stay = [G[last][c] for c in cs] + [G[lo][c] for c in cs] + [G[r][c] for r in range(lo, last) for c in (cs[0], cs[1], cs[-2], cs[-1])]
        far = fair(along + across, stay, .006, (0,))
        for c in cs:                                             # the shoulder: one line from the lamp to the tail, the skin standing out to it
            k = sm((c - CI["LE"]) / 5) * (1 - sm((c - CI["BX"]) / (CI["LR"] - CI["BX"])))
            for r, d in ((self.SHOULDER - 1, .32), (self.SHOULDER, 1), (self.SHOULDER + 1, .21)):
                G[r][c].x += self.shoulder * d * k
        if self.press:                                           # a hollow pressed into the doors: press(y, z) -> metres inward
            for r in range(self.RI["li"] + 1, last):
                for c in range(CI["DF"], CI["B0"] + 1):
                    if G[r][c] is not None:
                        G[r][c].x -= self.press(G[r][c].y, G[r][c].z)
        return far

    # ---- the side windows
    def side(self, G, T):
        """W[k][c - c_wb]: from the belt (k 0) to the roof's edge (k SK - 1) over the columns between the screens' feet."""
        c0, c1, last = self.CI["WB"], self.CI["B1"], self.NR - 1
        W = [[None] * (c1 - c0 + 1) for _ in range(SK)]
        for c in range(c0, c1 + 1):
            A, B = G[last][c], T[c - self.NX][self.NX]
            h = (B - A).length
            lo, hi = min(.016, .12 * h), h - min(.040, .30 * h)
            ts = [0.0] + [lerp(lo, hi, j / (SK - 3)) / h if h > 1e-6 else 0.0 for j in range(SK - 2)] + [1.0]
            for k, t in enumerate(ts):
                b = 4 * t * (1 - t) * min(.014, .06 * h)
                W[k][c - c0] = A.lerp(B, t) + Vector((b * .85, 0, b * .5))
        return W


def edge(pts, d=0.0):
    """A column that follows (height, y) points on the side, d behind them."""
    m = Mono(sorted((z, y + d) for z, y in pts))
    return lambda sh, z: sh.s_y(m(z))


def side(y):
    return lambda sh, z: sh.s_y(y)


def nose(x, more=0.0):
    return lambda sh, z: sh.s_nose(x) + more


def tail(x):
    return lambda sh, z: sh.s_tail(x)
