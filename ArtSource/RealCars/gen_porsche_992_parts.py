"""
Tuning parts of porsche-992 (cartuning.py):

  blender -b --python gen_porsche_992_parts.py -- ../../Assets/_Game/Art/RealCars/porsche-992/parts [<id> ...]

"circuit": the track model's look, a dark one-piece mouth with a splitter, upright blades at the arches, louvres over the front wheels, an
intake in each hip, two pipes in the middle over a finned diffuser, a big wing on swan necks. The turn signals' bars stay where they are.
"""
import math, os, sys
import numpy as np
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import carfit as fit
import cartuning as ct
from cartuning import BACK, Geo, Part, empty, lerp, part, pipes, punched, sm
ARGS = sys.argv[sys.argv.index("--") + 1:]
OUT = os.path.abspath(ARGS[0])
C, car = ct.borrow("gen_porsche_992", OUT)
from gen_porsche_992 import ATLAS, CI, F, G, LAST, S, T, skin
K = ct.Kit(C, car)
_e = [T[-1][i] for i in range(len(T[-1]))]


def lid_edge(x):
    """The engine lid's rear edge: (y, z)."""
    xs = [p.x for p in _e]
    return float(np.interp(abs(x), xs, [p.y for p in _e])), float(np.interp(abs(x), xs, [p.z for p in _e]))


def upright(g, c, reach, way):
    """A thin dark blade standing out of the body at column c along a wheel arch: reach [(height, metres out)...]; way: -1 its face looks forward."""
    for s in (1, -1):
        a = [K.side(c, z, -.012, s) for z, _o in reach]
        b = [K.side(c, z, o, s) for z, o in reach]
        t = Vector((0, .007, 0))
        g.grid([a, b], "Trim", (0, -1, 0), smooth=False)
        g.grid([[p + t for p in a], [p + t for p in b]], "Trim", (0, 1, 0), smooth=False)
        g.grid([b, [p + t for p in b]], "Trim", (s, 0, 0), smooth=False)
        for i in (0, -1):
            g.poly([a[i], b[i], b[i] + t, a[i] + t], "Trim", (0, 0, -1 if i == 0 else 1))


# ---- front ------------------------------------------------------------------------------------------------------------------
@part("bumper_front-circuit")
def bumper_front_circuit(h):
    """The stock bumper with another insert in its opening: one wide trapezoid mouth in a dark frame."""
    st = skin.seat(C.mouth, C.whole)
    U1 = st.P[:, 0].max()
    L, _t = st.rounded(.002, lambda q: .050 if q[1] > .33 else .034)
    sz, rect, bar = S.s_nose, C.rect, C.bar
    P = Part()
    st.ring(P, [(st.inset(L, .0005), -.010), (st.inset(L, .012), -.008), (st.inset(L, .013), -.030)], "LampDark", smooth=False)
    st.ladder(P, st.inset(L, -.004), 18, 2, "LampDark", lambda q, e, x, f: -.062, close=False)      # behind it all: the bumper's own floor is thinned out and leaks
    a, b, z0, z1 = sz(.500), sz(.405), .246, .380                 # the mouth: wider at its foot
    m = np.array([(-a, z0), (a, z0), (b, z1), (-b, z1)])
    st.ladder(P, m, 14, 2, "LampMesh", lambda q, e, x, f: -.040, close=False, exact=True, face_uv=lambda qs: ATLAS.mesh_uv([(q[0], q[1]) for q in qs]))
    out = [m + np.array(d) for d in ([(-.0, -.0), (.0, -.0), (.0, .0), (-.0, .0)], [(-.016, -.012), (.016, -.012), (.016, .012), (-.016, .012)])]

    def fine(q, k=10):
        return np.array([q[i] + (q[(i + 1) % 4] - q[i]) * j / k for i in range(4) for j in range(k)])
    # its frame, from behind the outer edge over the face and in past the mesh (in this order it looks out)
    st.ring(P, [(fine(out[1]), -.030), (fine(out[1]), -.009), (fine(out[0]), -.012), (fine(out[0]), -.064)], ["TrimGrey", "TrimGrey", "LampDark"], smooth=False)
    bar(st, P, rect(-sz(.395), sz(.395), .402, .440), lambda f: -.010 - .004 * f, "TrimGrey", 12)
    bar(st, P, rect(-sz(.395), sz(.395), .392, .402), lambda f: -.050 + .040 * f, "LampDark", 12, (0, 1))
    for s in (1, -1):                                            # the outer ends: a duct with two upright vanes, the light bar over it
        u0, u1 = sz(.395), U1 - .020
        bar(st, P, rect(s * u0, s * u1, .424, .436), lambda f: -.010 - .006 * abs(f - .5), "LampDark", 7)
        for x in (.600, .690):
            u = sz(x)
            q = np.array([(u, .236), (u + .012, .236), (u + .012 - .030, .384), (u - .030, .384)]) * (s, 1)
            st.ladder(P, q if s > 0 else q[[1, 0, 3, 2]], 1, 2, "Blade", lambda q_, e, x_, f: -.014, close=False, exact=True)
    Q = Part()
    bar(st, Q, C.BARL, lambda f: -.009 + .004 * math.sin(math.pi * f), "Trim", 9, (0, .25, .5, .75, 1), "corner")
    bar(st, Q, rect(sz(.415), U1 - .020, .386, .393), lambda f: -.030 + .021 * f, "LampDark", 7, (0, 1))
    fit.absorb(P, Q)
    fit.absorb(P, fit.mirror(Part, Q))
    P.build("body_panel_grille", h)
    B = Part()
    end = CI["F6"]
    K.blade(B, list(range(0, end + 1)), lambda c: lerp(.056, .020, sm(c / end)), .170, .185, lambda c: -.040)
    g = Geo()
    upright(g, CI["A0"], [(.180, .030), (.26, .036), (.36, .032), (.46, .016), (.50, -.004)], -1)
    B.geo(g)
    B.build("body_panel_bumper_front_splitter", h)
    empty("Without_lip", (0, 0, 0), h)


@part("lip-sport")
def lip_sport(h):
    P = Part()
    end = CI["F6"]
    K.blade(P, list(range(0, end + 1)), lambda c: lerp(.028, .008, sm(c / end)), .174, .186, lambda c: -.040)
    P.build("body_panel_bumper_front_lip", h)


@part("bonnet-vented")
def bonnet_vented(h):
    K.vented_bonnet(h, 9, 14, 2, 5, 4)


# ---- sides ------------------------------------------------------------------------------------------------------------------
@part("skirts-sport")
def skirts_sport(h):
    K.skirts(h, [(.240, -.044), (.234, -.004), (.214, .004), (.184, .010), (.164, .008)], [(.158, .014), (.148, .014), (.146, -.080)], .004)


@part("skirts-circuit")
def skirts_circuit(h):
    K.skirts(h, [(.240, -.044), (.234, .000), (.214, .010), (.186, .016), (.164, .020)], [(.156, .042), (.144, .042), (.142, -.080)], .008)
    g = Geo()
    upright(g, CI["A1"], [(.150, .044), (.24, .036), (.36, .030), (.46, .016), (.50, -.004)], 1)
    Part().geo(g).build("body_skirt_blades", h)


@part("fenders-circuit")
def fenders_circuit(h):
    """Louvres in the top of the front wings, a tall intake in each hip."""
    P = Part()
    rows = [17, 18, 19, 20, 21]
    c0, c1 = CI["AX"] - 2.4, CI["AX"] + 2.6

    def at(r, c, up=0.0):
        a, b = int(math.floor(c)), int(math.floor(c)) + 1
        p = G[r][a].lerp(G[r][b], c - a)
        n = (G[r][b] - G[r][a]).cross(G[r + 1][a] - G[r - 1][a]).normalized()
        return p + (n if n.x + n.z > 0 else -n) * up
    g = Geo()
    n = 9
    g.grid([[at(r, lerp(c0, c1, i / n), .0025) for i in range(n + 1)] for r in rows], "LampDark", (.6, 0, 1))
    for k in range(5):                                           # the blades: their rear edge up
        a = lerp(c0, c1, (k + .10) / 5)
        b = lerp(c0, c1, (k + .86) / 5)
        g.grid([[at(r, a, .004) for r in rows], [at(r, b, .020) for r in rows]], "Trim", (.6, 0, 1), smooth=False)
        g.grid([[at(r, b, .020) for r in rows], [at(r, b + .02, .003) for r in rows]], "LampDark", (0, 1, .2), smooth=False)
        for r, d in ((rows[0], (1, 0, -.5)), (rows[-1], (-1, 0, .5))):
            g.poly([at(r, a, .004), at(r, b, .020), at(r, b, .002)], "Trim", d)
    P.geo(g)
    for sd, m in (("L", P), ("R", fit.mirror(Part, P))):
        m.build("body_fender_front_" + sd, h)
    g = Geo()
    cy, cz, w, t = .770, .700, .036, .100
    loops = []
    for k, up in ((1.28, .0008), (1.14, .0105), (1.00, .0095), (.90, .0022)):
        lp = []
        for i in range(24):
            a = 2 * math.pi * i / 24
            z = cz + t * math.copysign(abs(math.sin(a)) ** .85, math.sin(a)) * (1 + (k - 1) * .45)
            y = cy + w * math.copysign(abs(math.cos(a)) ** .85, math.cos(a)) * k + .28 * (z - cz)
            lp.append(car.side(y, z, up))
        loops.append(lp + lp[:1])
    g.grid(loops[:3], "CarPaint", (1, 0, 0))
    g.grid(loops[2:], "LampDark", (1, 0, 0))
    g.poly(loops[3][:-1], "LampDark", (1, 0, 0))
    g.shade(40)
    P = Part().geo(g)
    for sd, m in (("L", P), ("R", fit.mirror(Part, P))):
        m.build("body_fender_rear_" + sd, h)


# ---- rear -------------------------------------------------------------------------------------------------------------------
@part("bumper_rear-circuit")
def bumper_rear_circuit(h):
    """The black panel closed, two pipes side by side in its middle under the number plate, slots at its ends, a finned diffuser."""
    ZR = skin.zones["bumper_rear"]
    P = Part()
    punched(skin, P, ZR, set(C.blk), mat="CarPaint", wall_mat="LampDark")
    st = skin.seat(C.blk, C.whole)
    U1 = st.P[:, 0].max()
    L, tags = st.rounded(.002, lambda q: .016 if q[1] > .36 else .030)
    st.opening(P, L, tags, "CarPaint", depth=.014)
    st.ring(P, [(L, -.010), (st.inset(L, .002), -.012)], "LampDark")
    st.ladder(P, st.inset(L, .002), 18, 3, "TrimGrey", lambda q, e, x, f: -.011, exact=True)
    for s in (1, -1):
        u0, u1 = C.TU(.300), U1 - .075
        for z in (.392, .344, .296):
            C.bar(st, P, C.rect(s * u0, s * u1, z - .016, z + .014), lambda f: -.0080, "LampDark", 8, (0, 1))
            C.bar(st, P, C.rect(s * u0, s * u1, z + .014, z + .022), lambda f: -.0070 + .006 * f, "Blade", 8, (0, 1))
        C.bar(st, P, C.rect(s * u0, s * u1, .424, .442), lambda f: -.0065, "DeepRed", 8, (0, 1))
    y = st.lift(np.array((0.0, .29)))[0].y
    g = Geo()
    g.rbox((-.112, y - .060, .232), (.112, y - .0045, .330), "LampDark", .010, 1)                 # the pipes' dark field
    yp = max(st.lift(np.array((u, z)), -.011)[0].y for u in (0, .1, .2) for z in (.345, .395, .445)) + .004
    g.box((-.212, yp - .040, .338), (.212, yp, .450), "LampDark")
    zd = .206
    row = [(-.62, 1.955), (-.42, 2.030), (0, 2.075), (.42, 2.030), (.62, 1.955)]                   # the diffuser: a floor rising to the bumper's foot, fins
    g.grid([[(x, yy - .30, .150) for x, yy in row], [(x, yy, zd) for x, yy in row]], "LampDark", (0, .2, -1), smooth=False)
    g.grid([[(x, yy + .030, .212) for x, yy in row], [(x, yy + .042, .178) for x, yy in row]], "TrimGrey", (0, 1, 0), smooth=False)       # the bar the fins stand in
    g.grid([[(x, yy + .042, .178) for x, yy in row], [(x, yy - .06, .172) for x, yy in row]], "LampDark", (0, 0, -1), smooth=False)
    for x in (-.46, -.31, -.16, .16, .31, .46):
        yy = float(np.interp(abs(x), [0, .42, .62], [2.075, 2.030, 1.955])) + .030
        out = [(yy - .30, .150), (yy - .26, .112), (yy + .002, .122), (yy + .016, .190), (yy - .03, .208)]
        for dx, d in ((-.004, -1), (.004, 1)):
            g.poly([(x + dx, a, b) for a, b in out], "Trim", (d, 0, 0))
        ring = out + out[:1]
        g.grid([[(x + dx, a, b) for a, b in ring] for dx in (-.004, .004)], "Trim", lambda c, yy=yy: Vector((0, c.y - yy + .14, (c.z - .16) * 3)), smooth=False)
    P.geo(g)
    ct.cg.picture(P, "plate", [(.198, yp + .0012, .344), (-.198, yp + .0012, .344), (-.198, yp + .0012, .444), (.198, yp + .0012, .444)])
    K.cavity(P, C.blk, .060, -BACK)
    P.build("body_panel_bumper_rear", h)
    pipes(h, [(s * .052, y + .022, .280, .041, .090) for s in (1, -1)])
    empty("Without_exhaust", (0, 0, 0), h)


@part("exhaust-quad")
def exhaust_quad(h):
    """Two round tips in each of the rear bumper's oval collars, as far out as the skin is there."""
    def at(s, x):
        return C.st.lift(np.array((s * C.TU(x), C.Z_PIPE)))[0].y + .016
    pipes(h, [(s * x, at(s, x), C.Z_PIPE, .0375, .070) for s in (1, -1) for x in (C.X_PIPE - .043, C.X_PIPE + .043)])


@part("spoiler-ducktail")
def spoiler_ducktail(h):
    g = Geo()
    K.lid_lip(g, lid_edge, .100, half=.600, depth=.330)
    g.shade(45)
    Part().geo(g).build("body_panel_boot_spoiler", h)


@part("spoiler-circuit")
def spoiler_circuit(h):
    """A wide wing hung from two swan necks, a flap behind it, plates at its ends."""
    g = Geo()
    foil = [(-.50, .000), (-.46, .042), (-.28, .078), (0, .075), (.30, .046), (.50, .010), (.50, -.006), (.20, -.020), (-.20, -.032), (-.44, -.026)]
    half = .780

    def plane(cy, cz, chord, tilt, mat):
        sec = [(a * chord * math.cos(tilt) - b * chord * math.sin(tilt), a * chord * math.sin(tilt) + b * chord * math.cos(tilt)) for a, b in foil]
        rows = [[Vector((x, cy + a, cz + b - .012 * (abs(x) / half) ** 2)) for a, b in sec + sec[:1]] for x in np.linspace(-half, half, 9)]
        for a, b in zip(rows, rows[1:]):
            g.grid([a, b], mat, lambda c: Vector((0, c.y - cy, (c.z - cz) * 3)))
    plane(2.080, 1.235, .250, math.radians(6), "CarPaint")
    plane(2.245, 1.272, .105, math.radians(20), "Trim")
    for s in (1, -1):
        x0, x1 = sorted((s * half, s * (half + .010)))
        plate = [(1.940, 1.170), (1.925, 1.262), (1.965, 1.305), (2.300, 1.345), (2.325, 1.310), (2.310, 1.165), (2.250, 1.140)]
        for x, d in ((x0, -1), (x1, 1)):
            g.poly([(x, a, b) for a, b in plate], "Trim", (d, 0, 0))
        ring = plate + plate[:1]
        g.grid([[(x, a, b) for a, b in ring] for x in (x0, x1)], "Trim", lambda c: Vector((0, c.y - 2.12, (c.z - 1.22) * 2)), smooth=False)
        u = s * .330                                             # the neck: up from the lid before the wing, over and down onto its upper side
        zf = lambda yy: car.height(abs(u), yy) - .006
        mid = [(1.815, zf(1.815)), (1.850, 1.060), (1.905, 1.215), (1.975, 1.305), (2.060, 1.318), (2.130, 1.262)]
        wide = [.075, .058, .046, .036, .030, .022]
        A, B = [], []
        for i, ((yy, z), w) in enumerate(zip(mid, wide)):
            p, q = mid[max(0, i - 1)], mid[min(len(mid) - 1, i + 1)]
            t = Vector((0, q[0] - p[0], q[1] - p[1])).normalized()
            nn = Vector((0, -t.z, t.y))
            o = Vector((0, yy, z))
            if i == 0:
                A.append(Vector((0, yy - w, zf(yy - w))))
                B.append(Vector((0, yy + w, zf(yy + w))))
            else:
                A.append(o + nn * w)
                B.append(o - nn * w)
        dx = Vector((.008, 0, 0))
        X = Vector((u, 0, 0))
        for d in (-1, 1):
            g.grid([[X + p + dx * d for p in A], [X + p + dx * d for p in B]], "Trim", (d, 0, 0), smooth=False)
        g.grid([[X + p - dx for p in A], [X + p + dx for p in A]], "Trim", (0, -1, .4), smooth=False)
        g.grid([[X + p - dx for p in B], [X + p + dx for p in B]], "Trim", (0, 1, -.4), smooth=False)
    g.shade(40)
    Part().geo(g).build("body_panel_boot_spoiler", h)


ct.export(car, OUT, ARGS[1:])
