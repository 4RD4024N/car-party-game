"""
Headlamp units with real depth for the cars built with carskin.py (runs inside Blender with carparts / carskin).

A unit is designed in the side patch's own (u, z) domain, for the car's LEFT half (the right one is its mirror image):

  Unit(side, outline, ...)      the opening: an outline drawn on the nose / round the corner into the wing
    .regions()                  what the skin gets: a real hole with a turned-in gasket (and a bright frame, if wanted)
    .projector(u, z, ...)       a projector: a glass lens in a bright ring on a barrel
    .reflector(u, z, ...)       a reflector bowl (round, or squared off) with its bulb
    .guide(path, ...)           a light guide along a path (the DRL signature), or a bright trim bar
    .pad(outline, ...)          a block with a drawn outline: the amber turn lamp, a trim plate
    .build(rig, ...)            the LampRig shells (Headlight_L/R, TurnFront_L/R) and the objects
    .attach(body)               ... hung under the body once that exists

What is built, from the outside in:

  - the outer lens: clear glass ("GlassLamp": a material with Glass in its name and alpha < 1, so the game draws it
    clear and cracks it, ARABA_MODELI_TEKNIK.md section 5), a solid shell 4 mm thick with UVs. Its rim stands on the
    very vertices of the skin's opening, 'seat' below the skin; its middle is crowned to just proud of the skin. An
    object of its own on each side (body_glass_lamp_L / _R), so each cracks by itself.
  - the housing: a wall down from the opening's edge (a black gasket first) to a floor 'depth' behind the skin. Wall
    and floor are one closed cup: nothing of the car's inside shows through the lens.
  - the light sources, standing on the floor and looking forward rather than along the skin's normal. Each is set
    back by itself until it clears the lens.

The LampRig shells are copies of the faces that light up (projector lenses, bowls and bulbs, light guides, the amber
block), a few millimetres before them and still behind the outer lens.

Every level here is measured along the skin's normal, negative inward, as in carskin.Region.
"""
import math
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import delaunay_2d_cdt
import carparts as cp
import carskin as sk
from carparts import Geo, clamp
from carskin import Region

# name: (rgb, metallic, roughness, alpha). In the game every surface but the paint is matt, and a metallic one without
# reflections turns dark: the bright parts of a lamp are therefore plain light tones, not metals.
PALETTE = {
    "GlassLamp":  ((0.62, 0.70, 0.76), 0.0, 0.05, 0.16),       # the outer lens
    "LampBlack":  ((0.014, 0.014, 0.016), 0.0, 0.60, 1.0),     # gasket, the housing's floor
    "LampBezel":  ((0.085, 0.088, 0.095), 0.0, 0.45, 1.0),     # the housing's wall, barrels, carriers: dark satin
    "LampSilver": ((0.74, 0.75, 0.77), 0.0, 0.30, 1.0),        # reflector bowls, projector rings, bright bezels
    "LampGuide":  ((0.93, 0.95, 0.97), 0.0, 0.25, 1.0),        # light guides, bulbs
    "LampLens":   ((0.36, 0.46, 0.56), 0.0, 0.10, 1.0),        # a projector's glass
}
FORWARD = Vector((0.0, -1.0, 0.0))


def materials():
    """Adds the lamp materials to the palette of carparts (those not there yet)."""
    for name, v in PALETTE.items():
        if name not in cp.M:
            cp.mat(name, v[0], v[1], v[2], v[3])


def band(u0, u1, bottom, top, n=24):
    """An outline between two edges z = bottom(u) and z = top(u) from u0 to u1 (counter-clockwise)."""
    uu = np.linspace(u0, u1, n)
    return [(float(u), float(bottom(u))) for u in uu] + [(float(u), float(top(u))) for u in uu[::-1]]


def _smooth(t):
    t = np.clip(t, 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def _mesh2d(P, grid):
    """Triangles over the inside of the outline P ((n, 2), counter-clockwise) with points about 'grid' apart between.
    Returns (V (m, 2), triangles, ring): ring[i] is the vertex standing on P[i]."""
    n = len(P)
    pts = [(float(p[0]), float(p[1])) for p in P]
    if grid:
        lo, hi = P.min(0), P.max(0)
        G = []
        z, j = lo[1] + 0.5 * grid, 0
        while z < hi[1]:
            u = lo[0] + (0.5 if j % 2 else 1.0) * grid
            while u < hi[0]:
                G.append((u, z))
                u += grid
            z += 0.87 * grid
            j += 1
        G = np.array(G, float).reshape(-1, 2)
        if len(G):
            G = G[sk.pip(G, P)]
        if len(G):
            G = G[sk.dist_poly(G, P) >= 0.5 * grid]
        pts += [(float(p[0]), float(p[1])) for p in G]
    v2, e2, f2, ov, oe, _of = delaunay_2d_cdt([Vector(p) for p in pts], [(i, (i + 1) % n) for i in range(n)], [], 0, 1e-6)
    V = np.array([(p.x, p.y) for p in v2], float)
    inv = {}
    for o, ivs in enumerate(ov):
        for iv in ivs:
            inv[iv] = o
    T = []
    for f in f2:
        for k in range(1, len(f) - 1):
            T.append((f[0], f[k], f[k + 1]))
    T = np.array(T, int).reshape(-1, 3)
    C = (V[T[:, 0]] + V[T[:, 1]] + V[T[:, 2]]) / 3.0
    T = T[sk.pip(C, P)]
    a, b, c = V[T[:, 0]], V[T[:, 1]], V[T[:, 2]]
    cross = (b[:, 0] - a[:, 0]) * (c[:, 1] - a[:, 1]) - (b[:, 1] - a[:, 1]) * (c[:, 0] - a[:, 0])
    T = T[np.abs(cross) > 1e-10]
    cross = cross[np.abs(cross) > 1e-10]
    T[cross < 0] = T[cross < 0][:, ::-1]
    return V, [tuple(int(i) for i in t) for t in T], [inv[i] for i in range(n)]


class Unit:
    """One headlamp unit (the car's left one). outline: [(u, z)] on the side patch. depth: how far the housing's floor
    lies behind the skin - a number or f(u, z) (shallower toward a pointed tip). seat: how far the lens's rim sits
    below the skin, crown: how far its middle stands proud of it. gap: the gasket's width round the opening. frame:
    (material, width, level) - a bright frame on the skin round the gasket. wall / floor: the housing's materials."""
    # What a subclass for another kind of lamp changes (cartaillamps.py): which way the light sources look, the
    # word in the log, the objects' names (body_lamps, body_glass_lamp_L / _R) and the outer lens's material.
    FORWARD = FORWARD
    KIND = "HEADLAMP"
    OBJ = ("body_lamps", "body_glass_lamp")
    LENS = "GlassLamp"

    def __init__(self, side, outline, depth=0.060, seat=0.003, crown=0.0015, gap=0.006, gap_mat="Trim", frame=None,
                 wall="LampBezel", floor="LampBlack", gasket=0.010, step=0.032, grid=0.046, thick=0.004, name="lamp"):
        materials()
        self.side, self.name = side, name
        P = sk.as_poly(sk.dense(sk.as_poly(outline), step))
        self.P = sk.as_poly(P.astype(np.float32).astype(np.float64))        # as the skin's mesher will hold them
        self.seat, self.crown, self.gap, self.gap_mat, self.frame = seat, crown, gap, gap_mat, frame
        self.wall, self.floor, self.gasket, self.grid, self.thick = wall, floor, gasket, grid, thick
        dmin = seat + gasket + 0.004
        self.D = (lambda u, z: max(dmin, float(depth(u, z)))) if callable(depth) else (lambda u, z, d=max(dmin, float(depth)): d)
        self.g = Geo()                  # the left unit: housing and what stands in it
        self.tags = {}                  # LampRig name ("Headlight", "TurnFront") -> the faces of self.g that light up
        self.inside = []                # the faces of the light sources (for the clearance check)
        self.objects = []
        self._lens()
        self._bucket()

    # ------------------------------------------------------------------ the skin's part
    def regions(self):
        """The regions for the side patch: list them after whatever they lie in (a dark band across the nose).
        Nothing else may cross the opening's edge: the lens stands on its vertices."""
        R = []
        if self.frame:
            mat, w, lvl = self.frame
            R.append(Region(sk.offset_poly(self.P, self.gap + w), level=lvl, ramp=min(0.4 * w, 0.004), mat=mat, ramp_mat=mat,
                            name=self.name + "_frame", step=0.2))
        R.append(Region(sk.offset_poly(self.P, self.gap), inner=self.P, level=-self.seat, hole=True, ramp_mat=self.gap_mat,
                        name=self.name + "_opening", step=0.2))
        return R

    # ------------------------------------------------------------------ lens and housing
    def _lens(self):
        s = self.side
        V, T, ring = _mesh2d(self.P, self.grid)
        d = sk.dist_poly(V, self.P)
        d[ring] = 0.0
        lv = -self.seat + (self.crown + self.seat) * _smooth(d / 0.016)
        lv[ring] = -self.seat
        co = [s.P(float(u), float(z), float(l)) for (u, z), l in zip(V, lv)]
        a, b, c = T[0]
        m = (V[a] + V[b] + V[c]) / 3.0
        if (co[b] - co[a]).cross(co[c] - co[a]).dot(s.nrm(float(m[0]), float(m[1]))) < 0:
            T = [(i, k, j) for i, j, k in T]
        self.lens = (V, T, ring, lv, co)
        self.bvh = BVHTree.FromPolygons([tuple(p) for p in co], T)
        mn = Vector((min(p.x for p in co), min(p.y for p in co), min(p.z for p in co)))
        mx = Vector((max(p.x for p in co), max(p.y for p in co), max(p.z for p in co)))
        self.size = mx - mn
        self.span = max((co[i] - co[j]).length for i in ring[::3] for j in ring[::3])
        self.centre = 0.5 * (mn + mx)

    def _inward(self, i):
        """The direction into the opening from the middle of its edge i (in space)."""
        P, n = self.P, len(self.P)
        a, b = P[i], P[(i + 1) % n]
        m = 0.5 * (a + b)
        e = b - a
        e = e / max(np.linalg.norm(e), 1e-12)
        return self.side.P(float(m[0] - e[1] * 0.004), float(m[1] + e[0] * 0.004)) - self.side.P(float(m[0]), float(m[1]))

    def _bucket(self):
        g, s, P, n = self.g, self.side, self.P, len(self.P)
        top = [g.bm.verts.new(s.P(float(u), float(z), -self.seat)) for u, z in P]
        mid = [g.bm.verts.new(s.P(float(u), float(z), -(self.seat + self.gasket))) for u, z in P]
        V, T, ring = _mesh2d(P, 1.25 * self.grid)
        fv = [g.bm.verts.new(s.P(float(u), float(z), -self.D(float(u), float(z)))) for u, z in V]
        bot = [fv[i] for i in ring]
        fs = []
        for i in range(n):
            j = (i + 1) % n
            inw = self._inward(i)
            for quad, mat in (((top[i], top[j], mid[j], mid[i]), "LampBlack"), ((mid[i], mid[j], bot[j], bot[i]), self.wall)):
                f = g._face(quad, mat, True)
                if f:
                    g._orient(f, inw)
                    fs.append(f)
        for a, b, c in T:
            f = g._face((fv[a], fv[b], fv[c]), self.floor, True)
            if f:
                m = (V[a] + V[b] + V[c]) / 3.0
                g._orient(f, s.nrm(float(m[0]), float(m[1])))
                fs.append(f)
        g.shade(40, fs)
        self.housing = set(fs)

    # ------------------------------------------------------------------ placing a light source
    def _axis(self, u, z, aim):
        """(skin normal, the source's axis: between the normal and straight ahead by 'aim', across, up)."""
        n = self.side.nrm(u, z)
        A = (n * (1.0 - aim) + self.FORWARD * aim).normalized()
        up = Vector((0.0, 0.0, 1.0))
        W = (up - A * up.dot(A)).normalized()
        return n, A, W.cross(A).normalized(), W

    def _seat(self, u, z, A, H, W, samples, clear):
        """Where a source's front plane comes to lie: back along its axis from the skin at (u, z) until every sample
        (a along the axis, x across, y up) is 'clear' behind the lens. Returns (the plane's centre, how far back)."""
        C0 = self.side.P(u, z)
        dc = clear
        while dc < 0.25:
            C = C0 - A * dc
            ok = True
            for a, x, y in samples:
                q = C + A * a + H * x + W * y
                loc, nrm, _i, dist = self.bvh.find_nearest(q)
                if loc is None or dist < clear or (q - loc).dot(nrm) > 0.0:
                    ok = False
                    break
            if ok:
                return C, dc
            dc += 0.0015
        raise RuntimeError("lamp %s: no room behind the lens at u %.3f z %.3f" % (self.name, u, z))

    def _reach(self, u, z, A, n, dc, R):
        """How far back along the axis a barrel of radius R must run to end under the floor."""
        cs = max(0.35, A.dot(n))
        dmax = max(self.D(u + du, z + dz) for du in (-R, 0.0, R) for dz in (-R, 0.0, R))
        return max(0.012, (dmax + 0.008) / cs - dc + R * math.sqrt(max(0.0, 1.0 - cs * cs)) / cs)

    def _tag(self, tag, faces):
        faces = [f for f in faces if f is not None and f.is_valid]
        if tag:
            self.tags.setdefault(tag, []).extend(faces)
        return faces

    def projector(self, u, z, r=0.032, ring=0.010, aim=0.75, lens="LampLens", ring_mat="LampSilver", barrel="LampBezel", N=14,
                  clear=0.013, tag="Headlight"):
        """A projector at (u, z): a glass lens of radius r in a ring 'ring' wide, on a barrel down to the floor."""
        g = self.g
        n, A, H, W = self._axis(u, z, aim)
        R, hd = r + ring, 0.40 * r
        circ = [(math.cos(2 * math.pi * k / 12), math.sin(2 * math.pi * k / 12)) for k in range(12)]
        samples = [(0.0, 0.0, 0.0)] + [(-0.28 * hd, (r + 0.62 * ring) * c, (r + 0.62 * ring) * s_) for c, s_ in circ] \
            + [(-0.62 * hd, R * c, R * s_) for c, s_ in circ]
        C, dc = self._seat(u, z, A, H, W, samples, clear)
        L = self._reach(u, z, A, n, dc, R) + 0.62 * hd
        nd = 3
        dome = [(-hd * (1.0 - math.sin(0.5 * math.pi * k / nd)), r * math.cos(0.5 * math.pi * k / nd)) for k in range(1, nd)] + [(0.0, 0.0)]
        prof = [(-L, R), (-0.62 * hd, R), (-0.28 * hd, r + 0.62 * ring), (-0.55 * hd, r + 0.10 * ring), (-hd, r)] + dome
        fs = g.lathe(prof, [barrel, ring_mat, ring_mat, ring_mat] + [lens] * nd, C, A, N, u=H, w=W)
        g.shade(42, fs)
        li = g.mi(lens)
        self.inside += fs
        self._tag(tag, [f for f in fs if f.material_index == li])
        print("%s %s projector u %.3f z %.3f: %.0f mm lens, %.0f mm over the ring, %.0f mm behind the skin (floor %.0f)" % (
            self.KIND, self.name, u, z, 2000 * r, 2000 * R, 1000 * dc * A.dot(n), 1000 * self.D(u, z)))
        return fs

    def reflector(self, u, z, w=0.110, h=None, depth=0.042, flange=0.006, power=4.5, aim=0.75, bowl="LampSilver", skirt="LampBezel",
                  bulb=0.011, bulb_mat="LampGuide", N=16, clear=0.013, tag="Headlight"):
        """A reflector bowl at (u, z), w wide: round (h None) or squared off (w x h, corners by 'power'), a bulb in
        its middle, a flange round its mouth, its outside a skirt down to the floor."""
        g = self.g
        n, A, H, W = self._axis(u, z, aim)
        hx, hz = 0.5 * w, 0.5 * (w if h is None else h)
        p = 2.0 if h is None else power

        def shape(t):
            return 1.0 / ((abs(math.cos(t)) / hx) ** p + (abs(math.sin(t)) / hz) ** p) ** (1.0 / p)
        fl = 1.0 + flange / min(hx, hz)
        Rm = max(shape(2 * math.pi * k / N) for k in range(N)) * fl
        samples = [(0.0, shape(t) * fl * math.cos(t), shape(t) * fl * math.sin(t)) for t in [2 * math.pi * k / 16 for k in range(16)]]
        C, dc = self._seat(u, z, A, H, W, samples, clear)
        cs = max(0.35, A.dot(n))
        hb = min(depth, (self.D(u, z) - 0.004) / cs - dc)
        if hb < 0.012:
            print("WARN lamp %s: the reflector at u %.3f z %.3f has only %.0f mm for its bowl - deepen the housing" % (self.name, u, z, 1000 * hb))
            hb = 0.012
        L = self._reach(u, z, A, n, dc, Rm)
        prof = [(-L, fl), (0.0, fl), (0.0, 1.0)] + [(-hb * (1.0 - q * q), q) for q in (0.84, 0.62, 0.36)] + [(-hb, 0.0)]
        fs = g.lathe(prof, [skirt, bowl, bowl, bowl, bowl, bowl], C, A, N, u=H, w=W, radial=lambda i, k, a, q: q * shape(2 * math.pi * k / N))
        g.shade(42, fs)
        lit = [f for f in fs if f.material_index == g.mi(bowl)] if bowl != skirt else fs[N:]
        if bulb:
            bl = min(0.60 * hb, 2.4 * bulb)
            O = C - A * hb
            bs = g.lathe([(-0.004, bulb), (bl, bulb), (bl + 0.45 * bulb, 0.62 * bulb), (bl + 0.60 * bulb, 0.0)], [bulb_mat, bulb_mat, "LampSilver"], O, A, 8, u=H, w=W)
            g.shade(50, bs)
            lit += bs
            fs += bs
        self.inside += fs
        self._tag(tag, lit)
        print("%s %s reflector u %.3f z %.3f: %.0f x %.0f mm, bowl %.0f mm deep, %.0f mm behind the skin (floor %.0f)" % (
            self.KIND, self.name, u, z, 2000 * hx, 2000 * hz, 1000 * hb, 1000 * dc * cs, 1000 * self.D(u, z)))
        return fs

    # ------------------------------------------------------------------ drawn parts: they follow the skin
    def guide(self, path, width=0.018, depth=0.016, thick=0.008, mat="LampGuide", base="LampBezel", tag="Headlight", step=0.04,
              taper=None):
        """A light guide along a path [(u, z)]: a bar 'width' wide whose face lies 'depth' behind the skin, bright for
        'thick', on a carrier down to the floor. taper(t) -> a factor on the width along it (t 0..1). With another
        material and no tag: a trim bar."""
        g, s = self.g, self.side
        C = np.array([(p.x, p.y) for p in cp.resample([(float(p[0]), float(p[1])) for p in path], step, False)], float)
        nn = sk.offset_line(C, 1.0) - C
        L = np.concatenate(([0.0], np.cumsum(np.linalg.norm(np.diff(C, axis=0), axis=1))))
        wd = np.array([0.5 * width * (taper(t) if taper else 1.0) for t in L / max(L[-1], 1e-9)])
        E = [C + nn * wd[:, None], C - nn * wd[:, None]]
        m = len(C)
        rows = []
        for e in E:
            rows.append([[g.bm.verts.new(s.P(float(u), float(z), -lv(float(u), float(z)))) for u, z in e]
                         for lv in (lambda u, z: depth, lambda u, z: depth + thick, lambda u, z: self.D(u, z) + 0.004)])
        (a0, a1, a2), (b0, b1, b2) = rows
        front, fs = [], []
        for i in range(m - 1):
            mid = 0.5 * (C[i] + C[i + 1])
            pm = s.P(float(mid[0]), float(mid[1]))
            f = g._face((a0[i], a0[i + 1], b0[i + 1], b0[i]), mat, True)
            if f:
                g._orient(f, s.nrm(float(mid[0]), float(mid[1])))
                front.append(f)
            for (r0, r1, r2), e in ((rows[0], E[0]), (rows[1], E[1])):
                out = s.P(float(0.5 * (e[i][0] + e[i + 1][0])), float(0.5 * (e[i][1] + e[i + 1][1]))) - pm
                for q, mt in (((r0[i], r0[i + 1], r1[i + 1], r1[i]), mat), ((r1[i], r1[i + 1], r2[i + 1], r2[i]), base)):
                    f = g._face(q, mt, True)
                    if f:
                        g._orient(f, out)
                        fs.append(f)
        for i, j in ((0, 1), (m - 1, m - 2)):
            out = s.P(float(C[i][0]), float(C[i][1])) - s.P(float(C[j][0]), float(C[j][1]))
            for q, mt in (((a0[i], b0[i], b1[i], a1[i]), mat), ((a1[i], b1[i], b2[i], a2[i]), base)):
                f = g._face(q, mt, False)
                if f:
                    g._orient(f, out)
                    fs.append(f)
        g.shade(40, front + fs)
        self.inside += front + fs
        self._tag(tag, front)
        return front

    def pad(self, outline, depth=0.016, mat="LensAmber", side_mat=None, base="LampBezel", thick=0.008, tag="TurnFront", crown=0.0,
            grid=0.034, step=0.026):
        """A block with the outline [(u, z)]: its face 'depth' behind the skin (crowned by 'crown'), its sides of
        side_mat (the face's when None) for 'thick', then a carrier down to the floor (thick 0: sides of one piece, of
        side_mat or the carrier's material)."""
        g, s = self.g, self.side
        Q = sk.as_poly(sk.dense(sk.as_poly(outline), step))
        V, T, ring = _mesh2d(Q, grid)
        d = sk.dist_poly(V, Q)
        d[ring] = 0.0
        lv = depth - crown * _smooth(d / 0.012)
        tv = [g.bm.verts.new(s.P(float(u), float(z), -float(l))) for (u, z), l in zip(V, lv)]
        top = []
        for a, b, c in T:
            f = g._face((tv[a], tv[b], tv[c]), mat, True)
            if f:
                m = (V[a] + V[b] + V[c]) / 3.0
                g._orient(f, s.nrm(float(m[0]), float(m[1])))
                top.append(f)
        n = len(Q)
        r0 = [tv[i] for i in ring]
        r2 = [g.bm.verts.new(s.P(float(u), float(z), -(self.D(float(u), float(z)) + 0.004))) for u, z in Q]
        r1 = [g.bm.verts.new(s.P(float(u), float(z), -(depth + thick))) for u, z in Q] if thick else r2
        fs = []
        for i in range(n):
            j = (i + 1) % n
            mid = 0.5 * (Q[i] + Q[j])
            e = Q[j] - Q[i]
            e = e / max(np.linalg.norm(e), 1e-12)
            out = s.P(float(mid[0] + e[1] * 0.004), float(mid[1] - e[0] * 0.004)) - s.P(float(mid[0]), float(mid[1]))
            for q, mt in ((((r0[i], r0[j], r1[j], r1[i]), side_mat or mat), ((r1[i], r1[j], r2[j], r2[i]), base)) if thick else
                          (((r0[i], r0[j], r2[j], r2[i]), side_mat or base),)):
                f = g._face(q, mt, True)
                if f:
                    g._orient(f, out)
                    fs.append(f)
        g.shade(40, top + fs)
        self.inside += top + fs
        self._tag(tag, top)
        return top

    # ------------------------------------------------------------------ objects, LampRig shells
    def check(self):
        """How near the light sources come to the lens (they must all lie behind it). Returns (clearance, in front)."""
        near, front = 1e9, 0
        seen = set()
        for f in self.inside:
            if not f.is_valid:
                continue
            for v in f.verts:
                if v in seen:
                    continue
                seen.add(v)
                loc, nrm, _i, dist = self.bvh.find_nearest(v.co)
                if loc is None:
                    continue
                if (v.co - loc).dot(nrm) > 1e-5 and dist > 1e-5:
                    side_ = (v.co - loc)
                    # beside the opening (under the skin) a point is not "before the lens"
                    if side_.normalized().dot(nrm) > 0.5:
                        front += 1
                        continue
                near = min(near, dist)
        return near, front

    def _lens_object(self, name, mirror):
        V, T, ring, lv, co = self.lens
        s = self.side
        g = Geo()
        mi = g.mi(self.LENS)
        uvl = g.bm.loops.layers.uv.new("UVMap")
        u0, z0 = self.P.min(0)
        sx = -1.0 if mirror else 1.0

        def vert(p):
            return g.bm.verts.new((sx * p.x, p.y, p.z))
        outer = [vert(p) for p in co]
        uv = {outer[k]: (float(u - u0), float(z - z0)) for k, (u, z) in enumerate(V)}
        n = len(ring)
        Vi, Ti, ri = _mesh2d(self.P, 0.0)           # the inner side: the rim's points only (it is never seen)
        inner = [vert(s.P(float(u), float(z), -(self.seat + self.thick))) for u, z in Vi]
        for k, (u, z) in enumerate(Vi):
            uv[inner[k]] = (float(u - u0), float(z - z0))
        faces = [(outer[a], outer[b], outer[c]) for a, b, c in T]
        a, b, c = Ti[0]
        flip = (inner[b].co - inner[a].co).cross(inner[c].co - inner[a].co).dot((outer[T[0][1]].co - outer[T[0][0]].co).cross(outer[T[0][2]].co - outer[T[0][0]].co)) > 0
        faces += [(inner[a], inner[c], inner[b]) if flip else (inner[a], inner[b], inner[c]) for a, b, c in Ti]
        for i in range(n):                          # the rim: looks away from the lens's middle
            j = (i + 1) % n
            faces.append((outer[ring[j]], outer[ring[i]], inner[ri[i]], inner[ri[j]]))
        for vs in faces:
            vs = list(reversed(vs)) if mirror else list(vs)
            try:
                f = g.bm.faces.new(vs)
            except ValueError:
                continue
            f.material_index = mi
            f.smooth = True
            for lp in f.loops:
                lp[uvl].uv = uv[lp.vert]
        g.shade(50)
        return g.to_object(name, None)

    def build(self, rig, extra=None, lift=0.004):
        """The LampRig shells and the objects (body_lamps, body_glass_lamp_L / _R). extra: {"Headlight": {"L": faces,
        "R": faces}} - faces of other meshes (a light bar drawn on the skin) that light up with a unit."""
        near, front = self.check()
        g = self.g
        g.bm.normal_update()
        both = Geo()
        maps = []
        for mirror in (False, True):
            vmap, fmap = {}, {}
            for v in g.bm.verts:
                vmap[v] = both.bm.verts.new((-v.co.x, v.co.y, v.co.z) if mirror else v.co)
            for f in g.bm.faces:
                vs = [vmap[v] for v in f.verts]
                if mirror:
                    vs.reverse()
                try:
                    nf = both.bm.faces.new(vs)
                except ValueError:
                    continue
                nf.material_index = both.mi(g.slots[f.material_index])
                nf.smooth = f.smooth
                fmap[f] = nf
            for e in g.bm.edges:
                if not e.smooth:
                    ne = both.bm.edges.get((vmap[e.verts[0]], vmap[e.verts[1]]))
                    if ne:
                        ne.smooth = False
            maps.append(fmap)
        both.bm.normal_update()
        for tag, faces in self.tags.items():
            for s_, fmap in zip("LR", maps):
                fs = [fmap[f] for f in faces if f in fmap] + list((extra or {}).get(tag, {}).get(s_, []))
                cp.lamp_shell("%s_%s" % (tag, s_), fs, rig, None, lift)
        tris = both.tris()
        self.objects = [both.to_object(self.OBJ[0], None), self._lens_object(self.OBJ[1] + "_L", False),
                        self._lens_object(self.OBJ[1] + "_R", True)]
        g.bm.free()
        print("%s %s unit: %.0f mm across, %.0f mm high (box %.0f x %.0f x %.0f mm), u %.3f..%.3f z %.3f..%.3f; lens %d tris each, "
              "housing and sources %d tris (both); sources clear the lens by %.1f mm, %d vertices before it" % (
                  self.KIND, self.name, 1000 * self.span, 1000 * self.size.z, 1000 * self.size.x, 1000 * self.size.y, 1000 * self.size.z,
                  self.P[:, 0].min(), self.P[:, 0].max(), self.P[:, 1].min(), self.P[:, 1].max(),
                  len(self.objects[1].data.polygons) + len(self.lens[2]), tris, 1000 * near, front))
        if front:
            print("WARN lamp %s: %d vertices of its light sources stand before the lens" % (self.name, front))
        return self.objects

    def attach(self, body):
        for o in self.objects:
            o.parent = body
        return self.objects
