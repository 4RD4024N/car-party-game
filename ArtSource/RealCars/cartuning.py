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
  borrow(generator)      a car built on a cargrid.Skin: also whole new panels, cut from its grid (Reshaped, aero, mouth ...)
gen_parts_template.py is the first, gen_s13_parts.py the second.
"""
import bpy, math, os, sys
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
