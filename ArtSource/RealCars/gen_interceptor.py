"""
The interceptor (interceptor), an own design after the wide pursuit saloons of today:

  blender -b --python gen_interceptor.py -- <out .blend>

interceptor_shell.py holds the outer skin, police_kit.py builds the car; here is what is its own: a dark grille from lamp to lamp, slim lamps
with a light line and two projectors, one tail lamp across the car with a loop of red, a short push bar with work lights, white doors with
stripes and a shield, a flat light bar, five double spokes. No lettering. One texture (interceptor.png beside the .blend).
"""
import math, os, sys
import numpy as np
from mathutils import Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import carparts as cp
import carwheels as cw
import carheadlamps as hl
import cargrid as cg
import carfit as fit
import police_kit as pk
from caratlas import Atlas
from cargrid import Part, glow, lerp, sm
from interceptor_shell import SHELL as S

Geo = cp.Geo
CI, RI = S.CI, S.RI
WW, RIM = .245, .2286
af = cw.flange_a(WW)
BED = .026                                                       # how far behind its pane the tail lamp's dark floor lies
ROOF, BAR_Y, BAR_Z = 1.469, .160, 1.469 + .062                   # the roof's highest place; the light bar's middle


class Mine(Atlas):
    def _lamp(self, s, t):
        """The head lamp's floor: black, a few fine ribs; the light comes from the line and the two projectors."""
        c = np.full(s.shape + (3,), .012)
        return self._mix(c, (.034, .035, .038), self._band((t * 7) % 1, .1, .4, .2) * self._band(t, .08, .92, .05))

    def _cooler(self, s, t):
        """The light bar's lenses (no intercooler here): red below, blue above; four modules a side, rows of small lights in each. s 0 the middle."""
        u, m = (t * 2) % 1, (s * 4) % 1
        dot = np.exp(-(((m * 6) % 1 - .5) / .22) ** 2) * sum(np.exp(-((u - k) / .030) ** 2) for k in (.11, .19)) * self._band(m, .07, .93, .03)
        face = .60 + .55 * self._band(u, .30, .70, .12)
        red = np.array((.40, .010, .010)) * face[..., None] + np.array((.50, .30, .26)) * dot[..., None]
        blue = np.array((.008, .045, .42)) * face[..., None] + np.array((.24, .34, .46)) * dot[..., None]
        c = np.where((t < .5)[..., None], red, blue)
        return self._mix(c, (.014, .014, .017), 1 - self._band(m, .035, .965, .015))


class Car:
    SHELL, NAME = S, "interceptor"
    OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None
    frame, strip, tail_across, black_post = "CarPaint", "grille", True, True
    plate_recess = True
    lamp_split = (.35, .80)
    handle, mirror = "Gloss", "CarPaint"
    pipes = [(s * .590, S.outline(S.s_tail(.590))[1] - .045, .250, .043) for s in (1, -1)]
    dash_z, seat_back = .945, 1.350
    tracks = (.800, .800)
    wheel = dict(W=WW, rim_R=RIM, rim_mat="Rim", barrel_mat="TrimGrey", tyre=dict(grooves=0, bulge=.005), disc=dict(r=.176, a=af - .088, th=.024), caliper=dict(mat="Caliper"),
                 face=[dict(kind="spokes", n=5, twin=.066, r0=.050, r1=RIM - .008, a0=af - .036, a1=af - .008, w0=.024, w1=.034, th=.030, mat="Rim", side_mat="RimShade", curve=.45, K=4),
                       dict(kind="ring", prof=[(af - .066, 0.0), (af - .066, .068), (af - .036, .068), (af - .036, 0.0)], mat="Rim", N=20),
                       dict(kind="cap", r=.031, a=af - .036, h=.008, mat="RimShade", shape="flat"),
                       dict(kind="lugs", n=5, r=.050, a=af - .036, mat="RimDark", size=.008, h=.010, phase=90.0 + 36)])

    # ---- paint
    def paint(self, t, r, c, _S):
        if t != "ring":
            return "CarPaint"
        if CI["DF"] <= c < CI["DE"] and r >= RI["li"] + 1:
            return "Livery"
        return "Trim" if r < RI["li"] else "CarPaint"

    def rear_glass_r(self, q, hi):
        return .040 if q[0] > .90 and q[1] > hi - .12 else .016

    # ---- front
    def lamp_radii(self, q, a1):
        if q[0] < a1 - .25:
            return .018
        return .0085 if q[0] < a1 - .085 else (.055 if q[1] < .71 else .024)

    def lamp(self, K, H, st, N):
        """A line of light round the lamp, two projectors side by side."""
        A, B = st.inset(N, .0065), st.inset(N, .0150)
        st.ring(H, [(st.inset(N, .0050), -.020), (A, -.0130), (B, -.0130), (st.inset(N, .0165), -.024)], ["LampBlack", "LampGuide", "LampBlack"])
        lit = Part()
        st.ring(lit, [(st.inset(N, .0060), -.0100), (st.inset(N, .0155), -.0100)], "LampShell")
        g, g2 = Geo(), Geo()
        for x, z in ((.545, .698), (.640, .703)):
            r, L = .034, Vector((.06, -1, .01)).normalized()
            p, _n = K.hit((x, -4, z), (0, 1, 0))
            p = p + pk.BACK * .030
            g.lathe([(-.050, r + .005), (.006, r + .005), (.009, r + .002), (.004, r - .003), (-.010, r - .005)], ["LampBlack", "LampSilver", "LampSilver", "LampBlack"], p, L, 24)
            g.dome(p - L * .012, L, r - .004, .015, "LampLens", 20, 4)
            g2.dome(p - L * .010, L, r - .003, .0165, "LampShell", 20, 4)
        g.box((.500, -2.300, .640), (.690, -2.296, .660), "LampBlack")
        H.geo(g)
        K.RIGP["Headlight"] = lit.geo(g2)

    def mouths(self, K, ZF):
        low = [fi for fi in ZF if RI["li"] <= K.cell(fi)[0] < RI["mb"] and K.cell(fi)[1] < CI["F2"] - 1]
        pods = [fi for fi in ZF if RI["ml"] <= K.cell(fi)[0] < RI["mb"] and CI["F2"] + 1 <= K.cell(fi)[1] < CI["FD"]]
        return [(low, .034, 14, True), (pods, .030, 8, False)]

    def front(self, K, P):
        pk.push_bar(K, P, .235, .290, .800, (.360, .655, .770), out=.055, arms=(.51, .58))
        g = Geo()                                                # two work lights on the upper rung
        y = S.outline(S.s_nose(.10))[1] - .055
        for s in (1, -1):
            lo, hi = sorted((s * .045, s * .185))
            g.rbox((lo, y - .016, .688), (hi, y + .022, .738), "Gloss", .006, 1)
            g.box((lo + .008, y - .0175, .697), (hi - .008, y - .012, .729), "LampGuide")
            for k in range(1, 5):
                x = lerp(lo + .008, hi - .008, k / 5)
                g.box((x - .0016, y - .0185, .697), (x + .0016, y - .012, .729), "Gloss")
        P.geo(g)

    def grille(self, K, P):
        """Dark from lamp to lamp: a honeycomb set back, two gloss blades across it."""
        ZG, F, V, skin = K.ZONES["grille"], K.F, K.V, K.skin
        skin.recess(P, ZG, .046, "GrilleDark", "Trim", pk.BACK, inset=.004)
        for fi in ZG:
            vs = F[fi][0]
            P.face([P.vert(V[v] + pk.BACK * .022) for v in vs], "LampMesh", [skin.CN[(fi, v)] for v in vs], True, K.ATLAS.mesh_uv([(V[v].x, V[v].z) for v in vs]))
        g = Geo()
        for r, f in ((RI["lb"] + 1, .0), (RI["lb"] + 2, .0)):
            path = K.both_row(lambda c, s: K.pt(r, c, f, .006, s), 0, CI["FG"])
            path[0].x += .010
            path[-1].x -= .010
            g.shade(30, g.sweep(path, [(-.014, -.0085), (.0020, -.0075), (.0050, .0), (.0010, .0070), (-.014, .0085)], "Gloss", up=(0, 0, 1)))
        P.geo(g)

    # ---- the tail lamp across the car
    def tail(self, K, B):
        Q, PANE = Part(), Part()
        st = K.seat(K.ZONES["taillamp"], K.whole)
        a1 = st.P[:, 0].max()
        z_mid = lambda a: .5 * sum(st.span(st.P, max(-a1 + .01, min(a1 - .01, a))))
        L, tags = st.rounded(1e-5, lambda q: .036 if q[1] > z_mid(q[0]) else .042)
        s_rc = S.SMAX - S.col_s(CI["RC"], .92)
        lid = lambda q: abs(q[0]) < s_rc - .004 and q[1] > z_mid(q[0])
        self.lid = (st, L, tags, lid)
        st.opening(Q, L, tags, "CarPaint", depth=.005, only=lambda q: not lid(q))
        st.bead(Q, L, .0045, .0018, "Trim")
        N = st.inset(L, .0085)
        st.ring(Q, [(st.inset(L, .0042), .0004), (N, .0012), (st.inset(N, .0012), -BED - .0006)], "Trim")
        x1 = N[:, 0].max()
        crown = lambda q, e, x, f: -.0010 + .0070 * (1 - abs(2 * f - 1) ** 2.3) * sm((x1 - abs(x)) / .04)
        st.ladder(PANE, st.inset(N, .0004), 26, [0, .08, .22, .5, .78, .92, 1], "GlassTail", crown, exact=True, stops=(0,))
        st.ladder(Q, L, 20, 2, "LampDark", lambda q, e, x, f: -BED - .0060, stops=(0,))
        st.ladder(Q, st.inset(N, .0004), 20, 2, "LampBlack", lambda q, e, x, f: -BED, close=False, exact=True, stops=(0,))
        # the loop: a raised red line that runs round, one curve
        f_ = lambda d: st.inset(N, d)
        st.ring(Q, [(f_(.0120), -BED), (f_(.0128), -.0150), (f_(.0160), -.0120), (f_(.0290), -.0120), (f_(.0322), -.0150), (f_(.0330), -BED)],
                ["LensRedDeep", "LensRed", "LensRed", "LensRed", "LensRedDeep"])
        loop = Part()
        st.ring(loop, [(f_(.0126), -.0072), (f_(.0324), -.0072)], "LampShell")
        K.RIGP["Brake"] = pk.halves(loop)["L"]
        # inside it the reversing lamp and the indicator
        def block(part, a, b, h, mat, lev, grow=0.0):
            n = 6
            row = lambda q0, up: [st.lift(np.array((lerp(a - grow, b + grow, i / n), z_mid(lerp(a, b, i / n)) + q0 * (h + grow))), up)[0] for i in range(n + 1)]
            lo, hi = row(-1, lev), row(1, lev)
            net = [row(-1, -BED), lo, hi, row(1, -BED)] if not grow else [lo, hi]
            ids = [[part.vert(p) for p in r] for r in net]
            for r0, r1 in zip(ids, ids[1:]):
                for i in range(n):
                    st.face(part, [r0[i], r0[i + 1], r1[i + 1], r1[i]], mat, None, False)
            if not grow:
                for i, flip in ((0, False), (n, True)):
                    q = [ids[0][i], ids[1][i], ids[2][i], ids[3][i]]
                    st.face(part, q if not flip else q[::-1], mat, None, False)
        for nm, a, b, mat in (("Reverse", .455, .585, "LensWhite"), ("TurnRear", .610, .775, "LensAmber")):
            K.RIGP[nm] = Part()
            half = Part()
            block(half, a, b, .0165, mat, -.0150)
            fit.absorb(Q, half)
            fit.absorb(Q, fit.mirror(Part, half))
            block(K.RIGP[nm], a, b, .0165, "LampShell", -.0125, grow=.0010)
        fit.absorb(B, Q)
        return pk.halves(PANE)

    def boot(self, K, P):
        st, L, tags, lid = self.lid
        st.opening(P, L, tags, "CarPaint", depth=.005, only=lid)

    # ---- sides
    def door(self, K, P, nm, sx):
        lo = lambda y: .505 + .040 * (y + .85)
        y0, y1 = (-.836, .278) if nm == "door" else (.298, 1.008)
        pk.band(K, P, y0, y1, lo, lambda y: lo(y) + .060, "StripeBlue", sx, n=10)
        pk.band(K, P, y0, y1, lambda y: lo(y) + .074, lambda y: lo(y) + .088, "StripeBlue", sx, n=10)
        if nm != "door":
            return
        cy, cz = -.440, .762
        half = [(0, .092), (.030, .086), (.056, .094), (.074, .078), (.070, .030), (.064, -.015), (.044, -.058), (.020, -.084), (0, -.096)]
        out = half + [(-a, b) for a, b in half[-2:0:-1]]
        shield = lambda k: [(cy + a * k, cz + b * k) for a, b in out]
        pk.decal(K, P, [shield(1.0), shield(.90), shield(.83)], ["StripeBlue", "ShieldGold", "StripeBlue"], sx)
        star = [(cy + r * math.sin(math.pi * i / 5), cz + .004 + r * math.cos(math.pi * i / 5)) for i, r in ((i, .040 if i % 2 == 0 else .0165) for i in range(10))]
        pk.decal(K, P, [star], ["ShieldGold"], sx, lift=.0030)

    def details(self, K, d):
        pk.spotlight(d, (.835, -.800, 1.140), 1, (.782, -.660, 1.095))
        zd = S.DECK_Z(2.12)
        for x, h in ((.0, .30), (.36, .20)):
            d.cyl((x, 2.120, zd - .030), (x, 2.120, zd + .016), .019, "Gloss", 10)
            d.cyl((x, 2.120, zd), (x, 2.145, zd + h), .0030, "Gloss", 6)
        for s in (1, -1):                                        # the light bar's feet, tray and middle
            lo, hi = sorted((s * .420, s * .520))
            d.rbox((lo, BAR_Y - .060, ROOF - .045), (hi, BAR_Y + .060, BAR_Z - .030), "Gloss", .008, 1)
            d.sweep([Vector((s * x, BAR_Y, a)) for x, a in ((.500, BAR_Z - .034), (.560, BAR_Z - .040), (.602, ROOF - .040), (.616, ROOF - .066))], [(-.003, -.030), (.003, -.030), (.003, .030), (-.003, .030)], "Gloss", up=(0, 1, 0))
        d.rbox((-.585, BAR_Y - .118, BAR_Z - .036), (.585, BAR_Y + .118, BAR_Z - .022), "Gloss", .005, 1)
        prof = self.bar_prof()
        rows = [[Vector((x, BAR_Y + y * 1.015, BAR_Z + a * 1.05)) for y, a in prof] for x in (-.052, .052)]
        d.grid(rows, "Gloss", lambda c: Vector((0, c.y - BAR_Y, c.z - BAR_Z + .01)))
        for s, row in ((-1, rows[0]), (1, rows[1])):
            d.poly(row, "Gloss", (s, 0, 0))

    @staticmethod
    def bar_prof():
        """The bar's section: flat, its front and rear face leaning back."""
        return [(-.128, -.024), (-.138, -.012), (-.134, .008), (-.118, .024), (-.088, .031), (.0, .034), (.088, .031), (.118, .024), (.134, .008), (.138, -.012), (.128, -.024)]

    def lightbar(self, K):
        ends = [(.054, 1), (.23, 1), (.41, 1), (.545, 1), (.585, .93), (.600, .80)]
        for nm, s, half in (("red", 1, 0), ("blue", -1, 1)):
            pk.bar_lens(K, "body_lightbar_" + nm, "cooler", [(s * x, k) for x, k in ends], self.bar_prof(), (BAR_Y, BAR_Z), half)


cp.reset()
car = Car()
car.ATLAS = Mine(car.NAME)
cg.materials(car.ATLAS, TrimGrey=((0.045, 0.047, 0.050), 0.0, 0.65), BeamSteel=((0.50, 0.52, 0.55), 0.0, 0.50), LensAmberDeep=((0.66, 0.18, 0.010), 0.0, 0.20),
             LensSmoke=((0.40, 0.41, 0.43), 0.0, 0.20), Seat=((0.055, 0.055, 0.060), 0.0, 0.70), Gloss=((0.014, 0.014, 0.016), 0.0, 0.18), Livery=((0.80, 0.80, 0.79), 0.0, 0.30),
             StripeBlue=((0.018, 0.075, 0.330), 0.0, 0.35), ShieldGold=((0.72, 0.47, 0.09), 0.0, 0.40))
hl.materials()
cp.mat("GlassTail", (.030, .032, .036), 0.0, .05, .10)             # the tail lamp's pane: clear, the colours lie behind it
pk.build(car)
