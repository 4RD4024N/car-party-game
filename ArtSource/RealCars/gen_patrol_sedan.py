"""
The patrol sedan (patrol-sedan), an own design after the big American patrol saloons of around 2000:

  blender -b --python gen_patrol_sedan.py -- <out .blend>

patrol_sedan_shell.py holds the outer skin, police_kit.py builds the car; here is what is its own: a chrome-framed grille with blades, wide
two-part lamps with an amber corner, a push bar, white doors and roof with a star, a round light bar, black steel wheels, two search lights.
No lettering. One texture (patrol-sedan.png beside the .blend).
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
from patrol_sedan_shell import SHELL as S

Geo = cp.Geo
CI, RI = S.CI, S.RI
WW, RIM = .235, .2159
af = cw.flange_a(WW)
BED = .024                                                       # how deep the tail lamps' red lies


class Mine(Atlas):
    def _lamp(self, s, t):
        """The head lamp: a wide bright reflector in upright steps, one bowl about the bulb; s 0 at the grille."""
        k = (s * 26) % 1
        v = .34 + .20 * k + .16 * np.sin(np.pi * np.clip(t, 0, 1)) - .10 * self._band(t, .80, 1.0, .1)
        v = v * (1 - .85 * self._band(s, .640, .652, .004))
        edge = self._band(s, .012, .99, .015) * self._band(t, .05, .95, .05)
        return (v * (.25 + .75 * edge))[..., None] * np.array((.97, 1.0, 1.03))

    def _amber(self, s, t):
        """The lamp's corner: clear steps, the amber indicator let into them. Only s .655 (at the main lamp) to 1 shows."""
        s = np.clip((s - .655) / .345, 0, 1)
        k = (s * 8) % 1
        c = (.30 + .16 * k + .10 * np.sin(np.pi * t))[..., None] * np.array((.97, 1.0, 1.03))
        d = np.maximum(np.abs(s - .42) / .30, np.abs(t - .52) / .27)
        c = self._mix(c, (.05, .05, .055), 1 - self._step(d, 1.05, .025))
        c = self._mix(c, np.array((.80, .25, .015)) * self._prisms(s * 1.9, t, 9)[..., None], 1 - self._step(d, .98, .02))
        return c

    def _tail(self, s, t):
        """s 0 the outer end, 1 the inner: pressed red all over, the reversing lamp low at the inner end."""
        rib = self._prisms(s * 3.2, t, 12)
        c = np.array((.50, .014, .012)) * rib[..., None]
        for k in (.30, .62):
            c += np.array((.30, .03, .02)) * np.exp(-((s - k) / .10) ** 2 - ((t - .62) / .16) ** 2)[..., None]
        clear = self._band(s, .60, 1.1, .006) * self._band(t, -.1, .315, .012)
        c = self._mix(c, np.array((.56, .57, .58)) * (.80 + .20 * (np.sin(s * np.pi * 2 * 50) > 0))[..., None], clear)
        line = self._band(t, .310, .335, .006) + self._band(t, .655, .680, .006) + self._band(s, .594, .604, .003) * (t < .32)
        edge = 1 - self._band(s, .010, .990, .006) * self._band(t, .03, .97, .02)
        return self._mix(c, (.060, .004, .004), np.clip(line + edge, 0, 1))

    def _cooler(self, s, t):
        """The light bar's lenses (no intercooler here): red below, blue above; fluted, the lamps' mirrors shining through. s 0 the middle."""
        u = (t * 2) % 1
        flute = .82 + .18 * np.sin(s * np.pi * 2 * 44)
        top = .55 + .75 * np.sin(np.pi * u) ** 1.5
        glow_ = sum(np.exp(-((s - k) / .085) ** 2 - ((u - .30) / .20) ** 2) for k in (.20, .52, .82))
        red = np.array((.42, .010, .010)) * (flute * top)[..., None] + np.array((.42, .10, .08)) * glow_[..., None]
        blue = np.array((.008, .050, .42)) * (flute * top)[..., None] + np.array((.05, .16, .42)) * glow_[..., None]
        c = np.where((t < .5)[..., None], red, blue)
        seam = self._band(s, .352, .366, .003) + self._band(s, .664, .678, .003)
        return self._mix(c, (.02, .02, .025), np.clip(seam, 0, 1) * .75)


class Car:
    SHELL, NAME = S, "patrol-sedan"
    OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else None
    frame, strip, tail_across, black_post = "Livery", "bumper_front", False, False
    plate_recess = False
    lamp_split = (.0, .655)
    handle = mirror = "Gloss"
    pipes = [(s * .55, S.outline(S.s_tail(.55))[1] - .060, .252, .027) for s in (1, -1)]
    dash_z, seat_back = .905, 1.150
    tracks = (.805, .815)
    wheel = dict(W=WW, rim_R=RIM, rim_mat="RimShade", barrel_mat="RimShade", tyre=dict(grooves=3, bulge=.008), disc=dict(r=.150, a=af - .088, th=.022), caliper=dict(mat="TrimGrey"),
                 face=[dict(kind="disc", prof=[(af - .020, 0.0), (af - .020, .062), (af - .030, .078), (af - .030, .092), (af - .018, .112), (af - .020, .140), (af - .040, .166), (af - .046, RIM - .010)],
                            th=.007, mat="RimShade", wall="RimShade", back_mat="RimShade", N=40, holes=dict(n=15, r=.158, d=.021, seg=8)),
                       dict(kind="cap", r=.052, a=af - .012, h=.020, mat="Chrome", N=20),
                       dict(kind="ring", prof=[(af - .020, .070), (af - .012, .068), (af - .006, .060), (af - .012, .052)], mat="Chrome", N=24),
                       dict(kind="lugs", n=5, r=.085, a=af - .030, mat="Chrome", size=.0095, h=.016)])

    # ---- paint
    def paint(self, t, r, c, _S):
        if t == "side":
            return "Livery"
        if t == "top":
            return "Livery" if CI["WB"] <= r + S.NX < CI["B1"] else "CarPaint"
        if CI["DF"] <= c < CI["DE"] and r >= RI["li"] + 1:
            return "Livery"
        return "Trim" if r < RI["li"] else "CarPaint"

    def rear_glass_r(self, q, hi):
        return .034 if q[0] > .70 and q[1] > hi - .10 else .016

    # ---- front
    def lamp_radii(self, q, a1):
        if q[0] < a1 - .25:
            return .026
        return .0085 if q[0] < a1 - .085 else (.040 if q[1] < .66 else .030)

    def lamp(self, K, H, st, N):
        g, g2 = Geo(), Geo()
        x, z, r = .535, .656, .066
        L = Vector((.05, -1, .01)).normalized()
        p, _n = K.hit((x, -4, z), (0, 1, 0))
        p = p + pk.BACK * .036
        g.lathe([(-.026, r + .004), (.004, r + .004), (.006, r), (.002, r - .004), (-.012, r * .80), (-.024, r * .46)], ["LampBezel", "LampSilver", "LampSilver", "LampSilver", "LampSilver"], p, L, 28)
        g.dome(p - L * .024, L, r * .46, .020, "LampLens", 18, 4)
        g2.dome(p + L * .0045, L, r - .0035, .0050, "LampShell", 24, 2)                    # lit: the whole bowl one bright face
        H.geo(g)
        K.RIGP["Headlight"] = Part().geo(g2)

    def mouths(self, K, ZF):
        low = [fi for fi in ZF if RI["li"] + 2 <= K.cell(fi)[0] < RI["ml"] + 1 and K.cell(fi)[1] < CI["F2"]]
        return [(low, .026, 14, True)]

    def front(self, K, P):
        pk.push_bar(K, P, .300, .290, .805, (.385, .560, .765))

    def grille(self, K, P):
        """A chrome frame standing out of the nose, blades across a dark opening."""
        st = K.seat(K.ZONES["grille"], K.whole)
        L, tags = st.rounded(.0030, lambda q: .034 if q[1] > .67 else .046)
        st.opening(P, L, tags, "CarPaint", depth=.008)
        f = lambda d: st.inset(L, d)
        st.ring(P, [(f(.0008), -.004), (f(.0012), .0045), (f(.0045), .0085), (f(.0130), .0085), (f(.0170), .0040), (f(.0175), -.010)], "Chrome")
        st.ring(P, [(f(.0175), -.010), (f(.0175), -.046)], "LampDark", smooth=False)
        I = f(.0172)
        st.ladder(P, I, 12, 4, "slats", lambda q, e, x, v: -.040, close=False, exact=True, uv=lambda a, v: K.ATLAS.uv("slats", a, v))
        z0, z1 = I[:, 1].min(), I[:, 1].max()
        g = Geo()
        for i in range(1, 6):
            z = lerp(z0, z1, i / 6)
            lo, hi = st.span(np.stack([I[:, 1], I[:, 0]], 1), z)
            path = [st.lift(np.array((lerp(lo - .004, hi + .004, k / 10), z)), -.012)[0] for k in range(11)]
            g.sweep(path, [(-.010, -.0035), (.004, -.0070), (.006, -.0030), (.004, .0045), (-.010, .0065)], "TrimGrey", up=(0, 0, 1))
        g.shade(30)
        P.geo(g)

    def boot(self, K, P):
        pass

    # ---- tail lamps
    def tail(self, K, B):
        Q, PANE = Part(), Part()
        ZONES = K.ZONES
        st = K.seat(K.left(ZONES["taillamp_L"]), K.along)
        a0, a1 = st.P[:, 0].min(), st.P[:, 0].max()
        zm = .5 * (st.P[:, 1].min() + st.P[:, 1].max())
        z_lid = S.ZT["ch"](S._pos[CI["RC"]]) - .100
        L, tags = st.rounded(1e-5, lambda q: (.050 if q[1] > zm else .030) if q[0] > .5 * (a0 + a1) else (.060 if q[1] > zm else .030))
        lid = lambda q: q[0] > S.col_s(CI["RC"], q[1]) - .002 and q[1] > z_lid
        st.opening(Q, L, tags, "CarPaint", depth=.005, only=lambda q: not lid(q))
        st.opening(K.LID, L, tags, "CarPaint", depth=.005, only=lid)
        st.bead(Q, L, .0045, .0018, "Trim")
        N = st.inset(L, .0070)
        st.ring(Q, [(st.inset(L, .0042), .0004), (N, .0012), (st.inset(N, .0012), -BED - .0006)], "Trim")
        x0, x1 = N[:, 0].min(), N[:, 0].max()
        crown = lambda q, e, x, f: -.0010 + .0085 * (1 - abs(2 * f - 1) ** 2.3) * sm(min(x - x0, x1 - x) / .035)
        st.ladder(PANE, st.inset(N, .0004), 10, [0, .07, .18, .34, .5, .66, .82, .93, 1], "GlassTail", crown, exact=True)
        st.ladder(Q, L, 9, 2, "LampDark", lambda q, e, x, f: -BED - .0060)
        rows = [0, .305, .322, .340, .650, .667, .685, 1]            # three storeys, a groove between them
        deep = lambda f: -BED if min(abs(f - .322), abs(f - .667)) < .004 or f in (0, 1) else -BED + .012
        M = st.inset(N, .0010)
        st.ladder(Q, M, 9, rows, "tail", lambda q, e, x, f: deep(f), close=False, exact=True, uv=lambda a, f: K.ATLAS.uv("tail", a, f))
        cut = x0 + .60 * (x1 - x0)
        W = st.inset(N, .0050)
        lit = lambda q, e, x, f: -BED + .0165
        for nm, keep in (("Brake", lambda x, f: not (x > cut and f < .322)), ("Reverse", lambda x, f: x > cut and f < .322)):
            K.RIGP[nm] = Part()
            st.ladder(K.RIGP[nm], W, 9, [0, .322, .667, 1], "LampShell", lit, close=False, exact=True, stops=(cut,), keep=keep)
        fit.absorb(B, Q)
        fit.absorb(B, fit.mirror(Part, Q))
        return {"L": PANE, "R": fit.mirror(Part, PANE)}

    # ---- sides
    def door(self, K, P, nm, sx):
        if nm != "door":
            return
        cy, cz = -.470, .705
        star = lambda r0, r1: [(cy + (r0 if i % 2 == 0 else r1) * math.sin(math.pi * i / 7), cz + (r0 if i % 2 == 0 else r1) * math.cos(math.pi * i / 7)) for i in range(14)]
        pk.decal(K, P, [star(.112, .067), star(.102, .061), star(.050, .050), star(.043, .043), star(.016, .008)], ["StarEdge", "StarGold", "StarEdge", "StarGold", "StarEdge"], sx)

    def details(self, K, d):
        for s in (1, -1):
            pk.spotlight(d, (.850, -.875, 1.095), s, (.800, -.735, 1.050))
        d.cyl((-.330, 2.080, S.DECK_Z(2.08) - .022), (-.330, 2.080, S.DECK_Z(2.08) + .012), .020, "Gloss", 10)
        d.cyl((-.330, 2.080, S.DECK_Z(2.08)), (-.330, 2.130, S.DECK_Z(2.08) + .430), .0032, "Gloss", 6)
        # the light bar's feet, tray and middle
        z = 1.441
        for s in (1, -1):
            d.sweep([Vector((s * x, .060, a)) for x, a in ((.400, z + .050), (.540, z + .046), (.615, z - .012), (.640, z - .050))], [(-.004, -.055), (.004, -.055), (.004, .055), (-.004, .055)], "Gloss", up=(0, 1, 0))
            lo, hi = sorted((s * .400, s * .470))
            d.rbox((lo, -.030, z - .010), (hi, .150, z + .050), "Gloss", .010, 1)
        d.rbox((-.600, -.045, z + .040), (.600, .165, z + .060), "Gloss", .008, 1)
        prof = self.bar_prof()
        rows = [[Vector((x, .060 + y * 1.02, z + .128 + a * 1.02)) for y, a in prof] for x in (-.062, .062)]
        d.grid(rows, "LampSilver", lambda c: Vector((0, c.y - .060, c.z - z - .11)))
        for s, row in ((-1, rows[0]), (1, rows[1])):
            d.poly(row, "LampSilver", (s, 0, 0))

    @staticmethod
    def bar_prof():
        """The bar's section: a flat-footed oval, front foot over the top to the rear foot."""
        return [(-.098, -.068), (-.104, -.036), (-.100, .000), (-.084, .032), (-.055, .056), (-.018, .066), (.018, .066), (.055, .056), (.084, .032), (.100, .000), (.104, -.036), (.098, -.068)]

    def lightbar(self, K):
        ends = [(.064, 1), (.20, 1), (.34, 1), (.48, 1), (.545, 1), (.580, .95), (.602, .82), (.612, .60)]
        for nm, s, half in (("red", 1, 0), ("blue", -1, 1)):
            pk.bar_lens(K, "body_lightbar_" + nm, "cooler", [(s * x, k) for x, k in ends], self.bar_prof(), (.060, 1.441 + .128), half)


cp.reset()
car = Car()
car.ATLAS = Mine(car.NAME)
cg.materials(car.ATLAS, TrimGrey=((0.045, 0.047, 0.050), 0.0, 0.65), BeamSteel=((0.50, 0.52, 0.55), 0.0, 0.50), LensAmberDeep=((0.66, 0.18, 0.010), 0.0, 0.20),
             LensSmoke=((0.40, 0.41, 0.43), 0.0, 0.20), Seat=((0.055, 0.055, 0.060), 0.0, 0.70), Gloss=((0.014, 0.014, 0.016), 0.0, 0.18), Livery=((0.80, 0.80, 0.78), 0.0, 0.30), StarGold=((0.72, 0.47, 0.09), 0.0, 0.40),
             StarEdge=((0.030, 0.045, 0.110), 0.0, 0.40), RimShade=((0.022, 0.022, 0.024), 0.20, 0.45, 1.0))
hl.materials()
cp.mat("GlassTail", (.030, .032, .036), 0.0, .05, .10)             # the tail lamps' pane: clear, the red lies behind it
pk.build(car)
