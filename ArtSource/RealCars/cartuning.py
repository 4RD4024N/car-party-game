"""
Tuning parts for any car, one FBX each. A parts script holds functions marked @part("<slot>-<variant>") (slots: CarPartSlots in
CarParts.cs) and ends with export(). A part puts its nodes under the holder it is given, in the car's own place:
  a node named like one of the car's replaces it (body_panel_bonnet), the rest are added
  a node whose name starts with a panel's comes off with that panel (body_panel_bumper_front_lip)
  an empty named like a node of the car takes that node away
  an empty named ExhaustMouth* is where flame and smoke come out
  an empty named Without_<slot> keeps that slot's parts off while this one is on (a bumper with a lip of its own)
Only the car's materials, and the colours its atlas already has: a part brings no texture.

Two ways to the car:
  from_blend(path)       any car, from its .blend: its panels can be bent or added to (Car.panel, Car.side, Car.height ...)
  borrow(generator)      a car built on a cargrid.Skin: also whole new panels, cut from its grid (Reshaped, aero, mouth, Kit ...)
gen_parts_template.py is the first, gen_s13_parts.py the second.
"""
import bmesh, bpy, math, os, sys
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
import carparts as cp
import carfit
import cargrid as cg
from cargrid import Geo, Part, lerp, sm

PARTS = {}


def part(name):
    def keep(fn):
        PARTS[name] = fn
        return fn
    return keep


def empty(name, at, holder):
    e = bpy.data.objects.new(name, None)
    cp.scene.collection.objects.link(e)
    e.parent = holder
    e.location = at
    return e


def stations(half, n, bend=2.2):
    """x across the car, closer together toward the ends."""
    t = np.linspace(-1, 1, n)
    return [half * math.copysign(1 - (1 - abs(a)) ** (bend / 2), a) for a in t]


# ---- the car ----------------------------------------------------------------------------------------------------------------
class Car:
    """The stock car the parts are made on. Its outside can be asked for places (wheels, mirrors, lamps' shells left out)."""
    LEAVE = ("wheel", "body_inner", "body_interior", "body_under", "body_details", "body_panel_mirror", "body_panel_boot_spoiler")

    def __init__(self, root):
        self.root = root
        self.names = {o.name for o in root.children_recursive}
        self.mats = {m.name for o in root.children_recursive if o.type == 'MESH' for m in o.data.materials if m}
        self.objects = {o.name: o for o in root.children_recursive}
        bpy.context.view_layer.update()
        vs, fs = [], []
        for o in root.children_recursive:
            rig = any(p.name == "LampRig" for p in _parents(o))
            if o.type != 'MESH' or rig or o.name.startswith(self.LEAVE):
                continue
            base = len(vs)
            vs += [tuple(o.matrix_world @ v.co) for v in o.data.vertices]
            fs += [[base + i for i in p.vertices] for p in o.data.polygons]
        self.tree = BVHTree.FromPolygons(vs, fs)

    def _ray(self, at, way):
        return self.tree.ray_cast(Vector(at), Vector(way))[0]

    def height(self, x, y):
        """The skin's top at (x, y)."""
        hit = self._ray((x, y, 3.0), (0, 0, -1))
        return hit and hit.z

    def side(self, y, z, out=0.0, sx=1):
        """The car's side at (y, z), 'out' metres off it; None where there is nothing (a wheel arch)."""
        hit = self._ray((sx * 2.0, y, z), (-sx, 0, 0))
        return hit and Vector((hit.x + sx * out, y, z))

    def front(self, x, z, out=0.0):
        hit = self._ray((x, -5.0, z), (0, 1, 0))
        return hit and Vector((x, hit.y - out, z))

    def rear(self, x, z, out=0.0):
        hit = self._ray((x, 5.0, z), (0, -1, 0))
        return hit and Vector((x, hit.y + out, z))

    def panel(self, name):
        """The stock panel's mesh as a Part: bend() it, add to it, build() it under the same name."""
        return Part.of(self.objects[name])

    def wheels(self):
        """(front axle y, rear axle y, tyre radius), from the wheels themselves."""
        at = {}
        for end in ("front", "back"):
            o = self.objects["wheel-%s-left" % end]
            b = [o.matrix_world @ Vector(c) for c in o.bound_box]
            at[end] = sum(p.y for p in b) / 8
            r = (max(p.z for p in b) - min(p.z for p in b)) / 2
        return at["front"], at["back"], r


def _parents(o):
    while o.parent:
        o = o.parent
        yield o


def from_blend(path):
    """Opens the car's .blend (it is not saved). Parts then use the car's own material names; see Car.mats."""
    bpy.ops.wm.open_mainfile(filepath=os.path.abspath(path))
    cp.scene = bpy.context.scene
    cp.M.clear()
    cp.M.update({m.name: m for m in bpy.data.materials})
    Part.atlas, Part.made = None, []
    name = os.path.splitext(os.path.basename(path))[0]
    return Car(bpy.data.objects[name])


def borrow(generator, out):
    """Runs a car's generator (a module name) for its shell, without saving the car. -> (its module, Car)."""
    os.environ["CAR_PARTS"] = "1"
    os.makedirs(out, exist_ok=True)
    argv, sys.argv = sys.argv, [sys.argv[0], "--", os.path.join(out, "_car.blend")]      # (its atlas lands beside this)
    C = __import__(generator)
    sys.argv = argv
    png = os.path.join(out, C.NAME + ".png")
    if os.path.exists(png):
        os.remove(png)
    Part.made = []
    car = Car(C.root)                                            # places on the unbroken skin, without the gaps between panels
    car.tree = BVHTree.FromPolygons([tuple(p) for p in C.skin.V], [f[0] for f in C.skin.F])
    return C, car


# ---- cut from the grid ------------------------------------------------------------------------------------------------------
# The shell's rows these go by: "li" the lower opening's foot, "ml" its top, "mb" and "mt" the rub strip's (RI in the shell).
class Reshaped:
    """The car's skin with some of its points moved, for a panel of another form: with Reshaped(skin, move): skin.skin_part(...) as ever.
    move(row, column, point on the left side) -> the new point, or None to leave it. The ring's points only. The normals are worked
    out again for the whole skin, so the panel still shades on into its neighbours."""

    def __init__(self, skin, move, creases=()):
        """creases: [(row, first column, last)...] lines to be sharp that are not on the stock car."""
        self.skin, self.move, self.creases = skin, move, creases

    def __enter__(self):
        k = self.skin
        self.old = k.V, k.CN, k.FN
        NV = [p.copy() for p in k.V]
        seen = set()
        sharp = set(k.sharp)
        for o, r, c, sx in ring_cells(k):
            for v, (dr, dc) in zip(o, CORNERS):
                if v in seen:
                    continue
                seen.add(v)
                p = k.V[v]
                q = self.move(r + dr, c + dc, Vector((abs(p.x), p.y, p.z)))
                if q is not None:
                    NV[v] = Vector((math.copysign(q.x, p.x) if abs(p.x) > 1e-6 else 0.0, q.y, q.z))
            for row, c0, c1 in self.creases:
                if r == row and c0 <= c < c1:
                    sharp.add((min(o[0], o[1]), max(o[0], o[1])))
        k.V = NV
        k.CN, k.FN = k.normals(NV, sharp)
        return self

    def __exit__(self, *_):
        self.skin.V, self.skin.CN, self.skin.FN = self.old


CORNERS = ((0, 0), (0, 1), (1, 1), (1, 0))                       # of a cell: (row, column) steps, in ring_cells' order


def ring_cells(skin):
    """The ring's four-cornered cells: (corners as on the left side, row, column, side)."""
    for vs, tag, r, c, sx in skin.F:
        if tag == "ring" and len(vs) == 4:
            yield (vs if sx > 0 else list(reversed(vs))), r, c, sx


def punched(skin, P, sel, holes, mat="CarPaint", **kw):
    """A panel without some of its cells (an opening each), no gap round them."""
    with skin.holes(holes):
        skin.skin_part(P, [fi for fi in sel if fi not in holes], mat, back="PanelCavity", **kw)


def mouth(skin, P, cells, radius, depth, flat, go, mesh=None, lip=.010, strips=12, over=.014):
    """A rounded opening over a run of cells: body-coloured edge, dark walls going 'depth' in along 'go', a dark floor. mesh: how far in
    a honeycomb stands across it, with a radiator's core on the floor to be seen through the holes."""
    st = skin.seat(cells, flat)
    L, tags = st.rounded(.002, radius)
    st.opening(P, L, tags, "CarPaint", depth=lip)
    st.wall(P, L, go, [(-.004, lip * .7), (.004, depth)], "LampDark")        # from behind the skin, so nothing shows between
    uv = (lambda a, f: Part.atlas.uv("core", .2 + .3 * a, f)) if mesh else None
    # (wider than the opening: few strips cut its round corners, and nothing may show through there)
    st.ladder(P, st.inset(L, -over), strips, 1, "LampDark", lambda q, e, x, f: depth - .0005, go=go, close=False, uv=uv)
    if mesh:
        high = L[:, 1].max() - L[:, 1].min() + 2 * over
        st.ladder(P, st.inset(L, -min(over, .006)), strips, max(1, math.ceil(high / .09)), "LampMesh", lambda q, e, x, f: mesh, go=go, close=False,
                  face_uv=Part.atlas.mesh_uv)
    return st, L


# An aftermarket bumper does not end at the stock seam. Above, it does (the wing or quarter panel is there); below, it goes on over
# the wing as far as the WHEEL ARCH, a few millimetres proud of it, and all along its foot runs one level, flared lip.
LIP_Z, CREASE_Z = .168, .208                                      # the foot, and the crease the flare starts from (the skirts' height)


def off_outline(skin, c, p):
    """How far a point stands outside the car's outline at its column, and the way out there."""
    x, y, nx, ny = skin.shell.outline(skin.shell.col_s(c, p.z))
    return (p.x - x) * nx + (p.y - y) * ny, Vector((nx, ny, 0))


def on_outline(skin, c, z, out=0.0, sx=1):
    """A point on the car's outline at dense column c and height z, 'out' metres off it."""
    x, y, nx, ny = skin.shell.outline(skin.shell.col_s(c, z))
    return Vector((sx * (x + nx * out), y + ny * out, z))


def aero(skin, seam, arch, inner, centre, side_prof, foot_z=lambda c: LIP_Z, flare=CREASE_Z - LIP_Z, proud=.010):
    """move() for an aero bumper. seam: the column of the stock bumper's end; arch: the wheel arch's column; inner: the column
    (toward the car's middle) from where it is all bumper. centre, side_prof: [(z, out)...] its section before the car and over
    the wing. The wing's own section must stay inside side_prof. z counts as if the foot were at LIP_Z.
    foot_z(column): how low it really goes; flare: the height of the flared band; proud: how far the top stands off the wing."""
    RI, G = skin.shell.RI, skin.ring

    def move(r, c, p):
        ramp = sm((c - inner) / (seam - inner)) if inner != seam else 1.0
        if (c - arch) * (arch - seam) > 0 or r > RI["mt"]:
            return None
        if r >= RI["mb"]:                                        # the upper part: stock before the car, proud of the wing
            if ramp <= 0:
                return None
            _o, n = off_outline(skin, c, p)
            return p + n * (proud * ramp)
        lo, li, ml = G[0][c].z, G[RI["li"]][c].z, G[RI["ml"]][c].z
        top = G[RI["mb"]][c].z
        z = float(np.interp(p.z, [lo, li, ml, top], [foot_z(c), foot_z(c) + flare, lerp(foot_z(c) + flare, top, .84), top]))
        t = LIP_Z + (z - foot_z(c)) * (top - LIP_Z) / (top - foot_z(c))
        f = lambda prof: float(np.interp(t, [a for a, _ in prof], [b for _, b in prof]))
        return on_outline(skin, c, z, lerp(f(centre), f(side_prof), ramp))
    return move


def over_wing(skin, seam, arch):
    """The wing's cells such a bumper covers."""
    a, b = min(seam, arch), max(seam, arch)
    return [fi for fi in skin.zones["body"] if skin.F[fi][1] == "ring" and a <= skin.F[fi][3] < b and skin.F[fi][2] < skin.shell.RI["mt"]]


def foot(skin, P, seam, arch):
    """The underside of the lip turned in, and the edge along the wheel arch: nobody looks into the hollow bumper."""
    front = seam < arch
    cols = range(0, arch + 1) if front else range(arch, skin.shell.NC)
    at = {}
    for o, r, c, sx in ring_cells(skin):
        for v, (dr, dc) in zip(o, CORNERS):
            at[(r + dr, c + dc, sx)] = skin.V[v]
    g = Geo()
    for sx in (1, -1):
        line = [at[(0, c, sx)] for c in cols]
        inn = []
        for c, p in zip(cols, line):
            _o, n = off_outline(skin, c, Vector((0, 0, LIP_Z)))
            inn.append(p + Vector((-n.x * sx * .060, -n.y * .060, .006)))
        g.grid([line, inn], "LampDark", (0, 0, -1), smooth=False)
        edge = [at[(r, arch, sx)] for r in range(0, skin.shell.RI["mt"] + 1)]
        g.grid([edge, [q + Vector((-sx * .055, 0, 0)) for q in edge]], "LampDark", (0, 1 if front else -1, 0), smooth=False)
    P.geo(g)


# ---- shapes -----------------------------------------------------------------------------------------------------------------
def box_picture(P, tile, x0, x1, z0, z1, y, look):
    """An upright picture across the car at y, seen from the front (look -1) or the rear (1)."""
    a, b = (x0, x1) if look < 0 else (x1, x0)
    cg.picture(P, tile, [(a, y, z0), (b, y, z0), (b, y, z1), (a, y, z1)])


def pipes(h, tips):
    """Exhaust tips [(x, y, z, radius, length[, way out])] as body_exhaust, each with its mark for the flame and the smoke
    (carparts.exhaust_mouth). The stock tip must be a node of that name."""
    g = Geo()
    for i, (x, y, z, r, length, *out) in enumerate(tips):
        out = out[0] if out else (0, 1, 0)
        cp.exhaust_tip(g, (x, y, z), r=r, length=length, N=14, facing=out)
        cp.exhaust_mouth(i + 1, (x, y, z), r, h, out)
    Part().geo(g).build("body_exhaust", h)


BACK = Vector((0, 1, 0))


# ---- what more than one car's kit is made of --------------------------------------------------------------------------------
class Kit:
    """Shapes for the parts of a car built on a grid (borrow): K = Kit(C, car)."""

    def __init__(self, C, car):
        self.C, self.car, self.skin, self.S, self.CI, self.T = C, car, C.skin, C.skin.shell, C.skin.shell.CI, C.T

    def side(self, c, z, out=0.0, sx=1):
        return on_outline(self.skin, c, z, out, sx)

    def flat_x(self, v, fi):
        return self.skin.V[v].x, self.skin.V[v].z

    def both(self, P, make):
        Q = Part()
        make(Q)
        carfit.absorb(P, Q)
        carfit.absorb(P, carfit.mirror(Part, Q))

    def intake(self, P, cells, radius, depth, flat, bars=(), thick=.10, core=True, strips=12, go=BACK, mesh=None, mesh_uv=None):
        """A rounded opening, its dark walls, at its end a radiator, across it 'bars' (their places from foot to head, 0..1).
        mesh: how far in a honeycomb stands (cars with LampMesh), mesh_uv: its places if not the atlas' own."""
        st = self.skin.seat(cells, flat)
        L, tags = st.rounded(.002, radius)
        st.opening(P, L, tags, "CarPaint", depth=.014)
        st.wall(P, L, go, [(-.004, .009), (.004, depth)], "LampDark")
        st.ladder(P, st.inset(L, -.012), strips, 1, "LampDark", lambda q, e, x, f: depth - .0005, go=go, close=False,
                  uv=(lambda a, f: Part.atlas.uv("core", a, .1 + .8 * f)) if core else None)
        x0, z0, x1, z1 = L[:, 0].min() + .001, L[:, 1].min(), L[:, 0].max() - .001, L[:, 1].max()
        box = np.array([(x0, z0), (x1, z0), (x1, z1), (x0, z1)])     # square, so the bars stay level to their ends in the walls
        for b in bars:
            h = thick * .5
            st.ladder(P, box, strips, [b - h * 1.3, b - h, b + h, b + h * 1.3], "Trim", lambda q, e, x, f, b=b: .013 if abs(f - b) < h * 1.1 else .030, go=go, close=False)
        if mesh:
            high = L[:, 1].max() - L[:, 1].min()
            st.ladder(P, st.inset(L, -.004), strips, max(1, math.ceil(high / .09)), "LampMesh", lambda q, e, x, f: mesh, go=go, close=False, face_uv=mesh_uv or Part.atlas.mesh_uv)
        return st, L

    def cavity(self, P, cells, d, way):
        back = Part()                                                # the openings from behind
        for fi in cells:
            back.face([back.vert(self.skin.V[v] + way * d) for v in reversed(self.skin.F[fi][0])], "PanelCavity")
        carfit.absorb(P, back.coarse(.2) if len(cells) > 8 else back)

    def blade(self, P, cols, reach, z0, z1, root):
        """A black splitter: a flat blade under the bumper; reach(column): how far it stands out of the car's outline, root(column): where it begins."""
        row = [(c, -1) for c in cols[:0:-1]] + [(c, 1) for c in cols]
        g = Geo()

        def at(c, sx, out, z):
            p = self.side(c, .44, out, sx)
            return Vector((p.x, p.y, z))
        rows = [[at(c, s, root(c), z1 + .002) for c, s in row], [at(c, s, reach(c) - .004, z1) for c, s in row], [at(c, s, reach(c), .5 * (z0 + z1)) for c, s in row],
                [at(c, s, reach(c) - .003, z0) for c, s in row], [at(c, s, root(c), z0) for c, s in row]]
        g.grid(rows[:2], "LampDark", (0, 0, 1), smooth=False)
        g.grid(rows[1:4], "Trim", lambda c: Vector((c.x * .6, -1, 0)), smooth=False)
        g.grid(rows[3:], "LampDark", (0, 0, -1), smooth=False)
        for e, d in ((0, -1), (-1, 1)):
            g.poly([r[e] for r in rows], "Trim", (d, 1, 0))
        P.geo(g)

    def repaint(self, name, old="TrimGrey", new=None, keep=lambda c: False):
        """A stock panel with one of its atlas colours in another (None: in the car's paint). keep(face's middle): what stays."""
        P = self.car.panel(name)
        was = Part.swatch(old)
        for i, uv in enumerate(P.keep_uv):
            c = sum((P.v[k] for k in P.f[i]), Vector()) / len(P.f[i])
            if P.mat[i] == "Trim_Atlas" and uv and all(abs(a - b) < 1e-4 for q in uv for a, b in zip(q, was)) and not keep(c):
                if new:
                    P.keep_uv[i] = [Part.swatch(new)] * len(uv)
                else:
                    P.mat[i], P.keep_uv[i] = "CarPaint", None
        return P

    def vented_bonnet(self, h, R0, R1, I0, I1, blades):
        """The stock bonnet with a louvred opening each side: the top patch's rows R0..R1 and columns I0..I1."""
        cells = self.skin.zones["bonnet"]
        vent = {fi for fi in cells if self.skin.F[fi][1] == "top" and R0 <= self.skin.F[fi][2] < R1 and I0 <= self.skin.F[fi][3] < I1}
        P = Part()
        with self.skin.holes(vent):
            self.skin.skin_part(P, [fi for fi in cells if fi not in vent], self.C.paint, back="PanelCavity")
        for sx in (1, -1):
            self.skin.recess(P, [fi for fi in vent if self.skin.F[fi][4] == sx], .030, "LampDark", "LampDark", Vector((0, 0, -1)))
        g = Geo()
        for sx in (1, -1):
            for k in range(blades):
                path = []
                for i in range(I0, I1 + 1):
                    y = lerp(self.T[R0][i].y, self.T[R1][i].y, (k + .50) / blades)
                    a = next(r for r in range(R0, R1) if y <= self.T[r + 1][i].y)
                    path.append(self.T[a][i].lerp(self.T[a + 1][i], (y - self.T[a][i].y) / (self.T[a + 1][i].y - self.T[a][i].y)))
                path = [Vector((sx * p.x, p.y, p.z)) for p in path][::sx]
                g.sweep(path, [(.017, -.0130), (.017, -.0165), (-.017, .0020), (-.017, .0065)], "Trim", up=(0, 0, 1))
        g.shade(40)
        P.geo(g)
        P.build("body_panel_bonnet", h)

    def skirts(self, h, prof, black, swell):
        """prof: [(z, out)...] of the painted skirt from the door's foot down, black: of the blade under it; swell: how much more toward the rear wheel."""
        c0, c1 = self.CI["A1"], self.CI["B0"]
        cols = list(range(c0, c1 + 1))

        def line(z, out):
            r = []
            for c in cols:
                t = (c - c0) / (c1 - c0)
                r.append(self.side(c, z, out if out < 0 else out * (.55 + .45 * sm(t / .10)) + swell * sm(t) * sm((.298 - z) / .06)))
            return r
        A, K = [line(*q) for q in prof], [line(*q) for q in black]
        g = Geo()
        g.grid(A, "CarPaint", lambda c: Vector((1, 0, .2)))
        K = [A[-1]] + K
        g.grid(K[:-1], "Trim", (1, 0, 0), smooth=False)
        g.grid(K[-2:], "LampDark", (0, 0, -1), smooth=False)
        for e, d in ((0, -1), (-1, 1)):
            g.poly([r[e] for r in A] + [K[-1][e]], "CarPaint", (0, d, 0))
            g.poly([r[e] for r in K], "Trim", (0, d, 0))
        g.shade(35)
        P = Part().geo(g)
        P.build("body_skirt_L", h)
        carfit.mirror(Part, P).build("body_skirt_R", h)

    def flares(self, h, arches, outs=(.0235, .0260, .0250, .0180, .0015)):
        """Flared arches: a flat band round the opening, a crease, a slope running out on the wing.
        arches: [(name, axle y, first angle, last angle from the nose over the top to the tail, wide(angle))]; it runs out at the bumper's end:
        the front one's first angle, the rear one's last. outs: how far the band stands off, from the opening outward."""
        for name, ax, t0, t1, wide in arches:
            # the angle runs from the car's nose over the top to its tail
            front = ax < 0
            n = 26
            ts = [0, .10, .42, .55, 1.0]
            net = []
            for i in range(n + 1):
                a = lerp(t0, t1, i / n)
                ca, sa = -math.cos(math.radians(a)), math.sin(math.radians(a))
                w = wide(a)
                ends = .12 + .88 * sm(((a - t0) if front else (t1 - a)) / 16)                     # it runs out at the bumper
                row = []
                for t, o in zip(ts, outs):
                    r = self.S.RA - .008 + w * t
                    y, z = ax + r * ca, max(.172, self.S.ZC + r * sa)
                    p = None
                    for dr in (0, .006, .012, .02):                  # at the opening's very edge the ray may slip past the skin
                        q = self.car.side(ax + (r + dr) * ca, max(.190, self.S.ZC + (r + dr) * sa))
                        if q and q.x > .6:
                            p = Vector((q.x + o * ends, y, z))
                            break
                    row.append(p)
                net.append(row)
            for i, row in enumerate(net):                            # a point that found nothing takes its neighbour's width
                for k, p in enumerate(row):
                    if p is None:
                        near = next(q for q in row[k:] + row[:k][::-1] if q)
                        row[k] = Vector((near.x, near.y, near.z))
            inner = [Vector((row[0].x - .050, row[0].y, row[0].z)) for row in net]
            g = Geo()
            mid = Vector((0, ax, self.S.ZC))
            for i in range(n):
                for k in range(len(ts) - 1):
                    q = [[net[i][k], net[i][k + 1]], [net[i + 1][k], net[i + 1][k + 1]]]
                    g.grid(q, "CarPaint", (1, 0, .1))
                g.grid([[inner[i], net[i][0]], [inner[i + 1], net[i + 1][0]]], "LampDark", lambda c, m=mid: Vector((0, m.y - c.y, m.z - c.z)), smooth=False)
            for i, d in ((0, 1), (n, 1)):                            # its ends
                row = net[i]
                e = net[i][1] - net[1 if i == 0 else n - 1][1]
                g.poly([row[k] for k in range(len(ts))] + [Vector((row[-1].x - .02, row[-1].y, row[-1].z)), Vector((row[0].x - .05, row[0].y, row[0].z))], "CarPaint", e)
            bmesh.ops.remove_doubles(g.bm, verts=g.bm.verts, dist=1e-5)
            g.shade(24)
            P = Part().geo(g)
            for sd, m in (("L", P), ("R", carfit.mirror(Part, P))):
                m.build("body_fender_%s_%s" % (name, sd), h)

    def lid_lip(self, g, edge, rise, half=.585, depth=.170, mat="CarPaint"):
        """A lip along the boot lid's edge, running out at its ends. edge(x) -> (y, z): the lid's."""
        rows = []
        for x in stations(half, 17):
            up = 1 - (abs(x) / half) ** 8
            yt = edge(x)[0]
            line = []
            for k in (0, .30, .60, .85, 1):
                y = yt - depth * (1 - k)
                line.append(Vector((x, y + .010 * k * up, self.car.height(x, min(y, yt - .006)) - .003 + (rise * k ** 2.2 + .004) * up)))
            line.append(line[-1] + Vector((0, .005 * up, -.007 * up)))
            line.append(Vector((x, yt + .010 * up, edge(x)[1] - .022)))
            rows.append(line)
        g.grid([r[:5] for r in rows], mat, (0, -.2, 1))
        g.grid([r[4:6] for r in rows], mat, (0, 1, .6), smooth=False)
        g.grid([r[5:] for r in rows], mat, (0, 1, 0))

    def lowered(self, seam, inner, top, centre, sides, foot_z, flare):
        """move() for a bumper that already runs from arch to arch: its foot at foot_z with a flared band 'flare' high, its lower rows further
        out. top: the row above which nothing moves; centre, sides: [(share of the way from the foot to that row, metres further out)...]
        before the car and at column 'seam' (the wheel arch), changing over from column 'inner' on; both must end on 0."""
        G, RI = self.skin.ring, self.S.RI

        def move(r, c, p):
            if r >= top or (c - seam) * (seam - inner) > 0:
                return None
            ramp = sm((c - inner) / (seam - inner))
            if ramp <= 0 and (c - inner) * (seam - inner) < 0:
                ramp = 0.0
            z0, z1, z2 = G[0][c].z, G[RI["li"]][c].z, G[top][c].z
            z = float(np.interp(p.z, [z0, z1, z2], [foot_z, foot_z + flare, z2]))
            t = (z - foot_z) / (z2 - foot_z)
            f = lambda prof: float(np.interp(t, [a for a, _ in prof], [b for _, b in prof]))
            out, _n = off_outline(self.skin, c, p)
            return on_outline(self.skin, c, z, out + lerp(f(centre), f(sides), ramp))
        return move


# ---- build and export -------------------------------------------------------------------------------------------------------
def _holder(name, root):
    """A node with one zero-area triangle: the FBX export does not bake axes for meshes under an empty inside an empty."""
    me = bpy.data.meshes.new(name)
    me.from_pydata([(0, 0, 0), (1e-5, 0, 0), (0, 1e-5, 0)], [], [(0, 1, 2)])
    ob = bpy.data.objects.new(name, me)
    cp.scene.collection.objects.link(ob)
    ob.parent = root
    return ob


def export(car, out, only=(), ground=.08):
    """Makes every @part, checks it and writes <out>/<id>.fbx. The log ends with PARTS OK, or PART ERROR lines."""
    os.makedirs(out, exist_ok=True)
    swatches = set(Part.atlas.cells) if Part.atlas else set()
    mats = car.mats | {"Trim_Atlas"} if Part.atlas else car.mats
    car.root.name = "_car"
    for o in list(car.root.children_recursive):
        o.name = "_car_" + o.name
    bad = 0

    def error(name, what):
        nonlocal bad
        bad += 1
        print("PART ERROR %s: %s" % (name, what))
    for name in only:
        if name not in PARTS:
            error(name, "no such part here")
    for name, make in PARTS.items():
        if only and name not in only:
            continue
        root = bpy.data.objects.new(name, None)
        cp.scene.collection.objects.link(root)
        h = _holder("body", root)
        Part.made = []
        make(h)
        Part.shade()
        nodes = [o for o in h.children if o.type == 'MESH']
        if Part.atlas and set(Part.atlas.cells) - swatches:
            error(name, "colours the car's atlas lacks: %s" % sorted(set(Part.atlas.cells) - swatches))
        other = {m.name for o in nodes for m in o.data.materials} - mats
        if other:
            error(name, "materials the car lacks: %s" % sorted(other))
        tris = 0
        for o in nodes:
            tris += sum(len(p.vertices) - 2 for p in o.data.polygons)
            cg.flat_paint(o)
        mouths = [o.name for o in h.children if o.name.startswith("ExhaustMouth")]
        if name.startswith("exhaust-") and not mouths:
            error(name, "no ExhaustMouth1: the flame and the smoke would come from the stock pipe")
        if any(m + "_aim" not in mouths for m in mouths if not m.endswith("_aim")):
            error(name, "a mouth without its _aim (make them with carparts.exhaust_mouth)")
        lows = [min((o.matrix_world @ Vector(c)).z for c in o.bound_box) for o in nodes]
        if lows and min(lows) < ground:
            error(name, "%.3f m over the ground" % min(lows))
        bpy.ops.object.select_all(action="DESELECT")
        for o in [root] + list(root.children_recursive):
            o.select_set(True)
        bpy.context.view_layer.objects.active = root
        marks = [o for o in h.children if o.type == 'EMPTY']      # the export turns the axes of meshes, not of empties under them
        for o in marks:
            o.location = (o.location.x, o.location.z, -o.location.y)
        bpy.ops.export_scene.fbx(filepath=os.path.join(out, name + ".fbx"), use_selection=True, object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
            apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True, use_mesh_modifiers=True,
            mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='STRIP')
        for o in marks:
            o.location = (o.location.x, -o.location.z, o.location.y)
        print("PART %-18s %5d tris  %s" % (name, tris, ", ".join(("= " if o.name in car.names else "+ ") + o.name for o in h.children)))
        for o in [root] + list(root.children_recursive):         # their names are free for the next part
            o.name = "_done_" + o.name
    if os.environ.get("PARTS_BLEND"):                            # to look at them in Blender: the FBX comes back into it lying down
        bpy.ops.wm.save_as_mainfile(filepath=os.environ["PARTS_BLEND"])
    print("PARTS", "OK" if not bad else "%d ERRORS" % bad)
