"""
The turbo and the supercharger of every car: engine-turbo.fbx and engine-supercharger.fbx. Both sit in the engine bay, all of them under
the shut lid (bonnet, or the engine lid of a rear or mid engine): seen when the garage opens it or a crash takes it off. Looks and sound only.

  blender -b --python gen_induction_parts.py -- <car .blend> <folder for the .fbx files> [<id> ...]

One model of each. fit() finds its place: as high as the lid lets it, where most of it shows with the lid off, nothing through the car's
skin or a wheel. CARS only says which lid and which way round.
Nodes: body_inner_front_turbo / body_inner_front_blower (.._rear_.. behind the seats): the game draws body_inner_* with the lid open or off.
Plain materials, not the car's atlas: the import joins them into the part's own Trim_Palette (CarTrimPalette).
Unit space: x across, -y toward the car's nose, z up.
"""
import math, os, sys
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import carparts as cp
import cartuning as ct
from cartuning import Geo, Part, lerp, part
ARGS = sys.argv[sys.argv.index("--") + 1:]
NAME = os.path.splitext(os.path.basename(ARGS[0]))[0]
car = ct.from_blend(ARGS[0])

MATS = ("Chrome", "ChromeDark", "EngineBlock", "EngineBright", "EngineMetal", "EngineIron", "EngineHeader", "Exhaust", "Rubber", "GrilleDark", "Trim",
        "CapRed", "CapBlue", "Hose")
for m in MATS:
    if m not in cp.M:
        cp.mat(m, *cp.PALETTE[m])
car.mats |= set(MATS)

# lid: the node over the engine. belt: the end the blower's belt is on (-1 nose, 1 tail). b, t: the most the blower and the turbo may be sized
BONNET, BOOT = "body_panel_bonnet", "body_panel_boot"
BASE = dict(lid=BONNET, b=.85, t=.92, belt=-1)
REAR = dict(lid=BOOT, belt=1)
CARS = {n: REAR for n in ("fiat-126p-mavi", "porsche-911", "porsche-992", "lamborghini-countach", "rally-wedge", "race", "race-future", "hyper-v12")}
CARS["fiat-126p-mavi"] = dict(REAR, turn=90)                      # shallow bays: the unit lies across the car
CARS["mitsubishi-l300"] = dict(turn=90)
C = dict(BASE, turn=0)
C.update(CARS.get(NAME, {}))
NODE = "body_inner_rear_" if C["lid"] == BOOT else "body_inner_front_"
UNDER = .022                                                      # clear of the lid


def tree(objects):
    vs, fs = [], []
    for o in objects:
        base = len(vs)
        vs += [o.matrix_world @ v.co for v in o.data.vertices]
        fs += [[base + i for i in p.vertices] for p in o.data.polygons]
    return BVHTree.FromPolygons(vs, fs)


MESHES = [o for o in car.root.children_recursive if o.type == 'MESH' and not any(p.name == "LampRig" for p in ct._parents(o))]
LID = tree([o for o in MESHES if o.name.startswith(C["lid"]) and "spoiler" not in o.name])
REST = tree([o for o in MESHES if not o.name.startswith(C["lid"])])
WHEELS = []
for o in MESHES:
    if o.name.startswith("wheel"):
        b = [o.matrix_world @ Vector(c) for c in o.bound_box]
        WHEELS.append([(min(p[i] for p in b) - .03, max(p[i] for p in b) + .03) for i in range(3)])
UP, DOWN = Vector((0, 0, 1)), Vector((0, 0, -1))


def ceiling(x, y):
    """The underside of the lid at (x, y), or of whatever covers the car there."""
    for t, thick in ((LID, 0), (REST, .03)):
        hit = t.ray_cast(Vector((x, y, 4)), DOWN)[0]
        if hit is None:
            continue
        top = low = hit.z
        while True:
            hit = t.ray_cast(Vector((x, y, low - .001)), DOWN)[0]
            if hit is None or top - hit.z > .06:
                return low - thick
            low = hit.z
    return None


def fit(g, most, sides):
    """The unit (a Geo in its own space) put in the bay, no larger than 'most'. sides: whether it may stand beside the engine."""
    if C["turn"]:
        t = Geo()
        t.stamp(g, Matrix.Rotation(math.radians(C["turn"]), 4, 'Z'))
        g.bm.free()
        g = t
    V = [v.co.copy() for v in g.bm.verts]
    tops = [v for v in V if v.z > .02][::max(1, len(V) // 260)] + [max(V, key=lambda v: v.z)]
    P = [car.objects[C["lid"]].matrix_world @ v.co for v in car.objects[C["lid"]].data.vertices]
    x1, y0, y1 = max(p.x for p in P), min(p.y for p in P), max(p.y for p in P)
    best = None
    for k in range(8):
        s = most * (1 - .08 * k)
        for i in range(13 if sides else 5):
            x = lerp(-.7, .7, i / 12) * x1 if sides else lerp(-.08, .08, i / 4)
            for j in range(12):
                y = lerp(y0 - .05, y1 + .05, j / 11)
                drop, spots = -9, []
                for v in tops:
                    q = Vector((x + v.x * s, y + v.y * s, v.z * s))
                    c = ceiling(q.x, q.y)
                    if c is None:
                        break
                    drop = max(drop, q.z - c + UNDER)
                    spots.append(q)
                else:
                    seen = 0
                    for q in spots:
                        q.z -= drop
                        if any(all(a <= u <= b for u, (a, b) in zip(q, w)) for w in WHEELS):
                            break
                        if any(REST.ray_cast(q, Vector(w))[0] is None and LID.ray_cast(q, Vector(w))[0] is None for w in ((1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0))):
                            break                                 # out through the car's side or its nose
                        seen += REST.ray_cast(q, UP)[0] is None
                    else:
                        over = sum(LID.ray_cast(Vector((q.x, q.y, 4)), DOWN)[0] is not None for q in spots) / len(spots)
                        score = 2 * seen / len(spots) * over + (.5 if sides else 1.6) * s / most - .1 * abs(j / 11 - .5) - (0 if sides else abs(x))
                        if best is None or score > best[0]:
                            best = score, s, Vector((x, y, -drop)), seen / len(spots), over
    if best is None:
        raise SystemExit("PART ERROR %s: no room under %s" % (NAME, C["lid"]))
    _, s, at, seen, over = best
    print("FIT %-22s size %.2f of %.2f at (%.2f %.2f %.2f) seen %.0f%% under the lid %.0f%%" % (NAME, s, most, *at, seen * 100, over * 100))
    out = Geo()
    out.stamp(g, Matrix.Translation(at) @ Matrix.Scale(s, 4))
    g.bm.free()
    for v in out.bm.verts:                                        # its pipes end inside the car's floor, not under it
        hit = REST.ray_cast(Vector((v.co.x, v.co.y, -1)), UP)[0]
        v.co.z = max(v.co.z, .14, hit.z + .012 if hit and hit.z < v.co.z + .4 else 0)
    return out


def bolts(g, places, way, r=.0065, mat="Chrome"):
    way = Vector(way).normalized()
    for p in places:
        g.cyl(p, Vector(p) + way * .007, r, mat, 6, smooth=False)


# ---- the supercharger: a two-rotor blower with its toothed belt under a low plenum -----------------------------------------
def blower():
    g = Geo()
    L, W = .185, .118                                             # half length and half width of the case
    f = C["belt"]
    # the manifold it stands on, down to the engine
    g.rbox((-.085, -.150, -.20), (.085, .150, .012), "EngineBlock", .012, 1)
    g.rbox((-.112, -.176, .008), (.112, .176, .024), "EngineMetal", .005, 1)
    # the case: two round rotor halves side by side under a flat deck
    zc, rr = .088, .066
    sec = []
    for a in range(-90, 91, 18):
        sec.append((W - rr + rr * math.cos(math.radians(a)), rr * math.sin(math.radians(a))))
    sec = [(u, max(v, -.062)) for u, v in sec]
    sec = sec + [(-u, v) for u, v in reversed(sec)]
    g.sweep([(0, -L, zc), (0, L, zc)], sec, "EngineBright", up=(0, 0, 1))
    # the ribs along it
    for sx in (1, -1):
        for a in (-52, -26, 0, 26, 52):
            t = math.radians(a)
            c = Vector((sx * (W - rr + (rr + .004) * math.cos(t)), 0, zc + (rr + .004) * math.sin(t)))
            g.slab(c, (0, 1, 0), (sx * math.cos(t), 0, math.sin(t)), (L - .012, .007, .0035), "EngineBright")
    # end plates and the gear cover on the belt's end
    for e in (-1, 1):
        g.rbox((-W - .010, min(e * L, e * (L + .016)), zc - .072), (W + .010, max(e * L, e * (L + .016)), zc + .074), "EngineBlock", .006, 1)
        bolts(g, [(sx * u, e * (L + .016), zc + v) for sx in (1, -1) for u, v in ((.112, .055), (.112, 0), (.112, -.055), (.045, .062), (.045, -.060))], (0, e, 0))
    e0 = f * (L + .016)
    for sx in (1, -1):
        g.lathe([(0, .056), (.022, .054), (.032, .044), (.034, 0)], "Chrome", (sx * .050, e0, zc), (0, f, 0), 18)
    g.lathe([(0, .036), (.052, .030), (.052, .020), (.075, .020)], "EngineBlock", (0, e0, zc), (0, f, 0), 16)
    # the toothed pulley and the belt down to the crank
    yp0, yp1, rp = e0 + f * .060, e0 + f * .118, .062
    teeth = 18
    g.lathe([(0, 0), (0, rp), (.058, rp), (.058, .046), (.046, .042), (.046, .018), (.062, .016), (.062, 0)],
            ["EngineMetal", "ChromeDark", "Chrome", "Chrome", "EngineMetal", "Chrome", "Chrome"], (0, yp0, zc), (0, f, 0), teeth * 2,
            smooth=False, radial=lambda i, k, a, r: r - (.004 if i in (1, 2) and k % 2 else 0))
    for w, r in ((.0, .071), (.055, .071)):
        g.lathe([(0, .050), (0, r), (.003, r), (.003, .050)], "Chrome", (0, yp0 + f * w, zc), (0, f, 0), 24)
    y0, y1 = yp0 + f * .005, yp0 + f * .053
    ro, ri = rp + .0085, rp + .0015
    arc = [(math.cos(math.radians(a)), math.sin(math.radians(a))) for a in range(180, -1, -12)]
    out = [(-ro * .92, -.24)] + [(ro * c, zc + ro * s) for c, s in arc] + [(ro * .92, -.24)]
    inn = [(-ri * .92, -.24)] + [(ri * c, zc + ri * s) for c, s in arc] + [(ri * .92, -.24)]
    rows = [[Vector((x, y, z)) for x, z in line] for line, y in ((inn, y0), (out, y0), (out, y1), (inn, y1), (inn, y0))]
    g.solid(g.grid(rows, "Rubber", smooth=False))
    g.cyl((.092, y0, -.012), (.092, y1, -.012), .024, "EngineMetal", 14)                 # the tensioner, against the belt's slack side
    g.cyl((.092, y1, -.012), (.092, y1 + f * .006, -.012), .010, "Chrome", 8)
    # the plenum on it: low, ribbed, the charge pipe out of its tail
    zt = zc + .066
    g.rbox((-.108, -.160, zt - .004), (.108, .160, zt + .010), "EngineMetal", .004, 1)
    bolts(g, [(sx * .099, y, zt + .010) for sx in (1, -1) for y in (-.145, -.05, .05, .145)], (0, 0, 1), .006)
    zb = zt + .010
    g.rbox((-.086, -.142, zb - .002), (.086, .142, zb + .026), "CapRed", .010, 2)
    for x in (-.060, -.036, -.012, .012, .036, .060):
        g.slab((x, 0, zb + .027), (0, 1, 0), (0, 0, 1), (.118, .003, .0045), "EngineBright")
    g.tube([(0, f * -.13, zb + .004), (0, f * -.19, zb + .000), (.02, f * -.225, zb - .040), (.05, f * -.235, zb - .110), (.06, f * -.235, -.12)], .036, "Chrome", 14)
    for q, w in (((0, f * -.165, zb + .003), (0, f * -1, -.1)), ((.05, f * -.235, zb - .105), (.1, 0, -1))):
        g.torus(q, w, .037, .0032, "ChromeDark", 16, 4)
    # fuel: a rail each side of the deck, braided lines with blue ends
    for sx in (1, -1):
        g.cyl((sx * .126, -.095, zt + .006), (sx * .126, .125, zt + .006), .009, "CapBlue", 10)
        for y in (-.095, .125):
            g.cyl((sx * .126, y, zt + .006), (sx * .126, y + math.copysign(.012, y), zt + .006), .0115, "Chrome", 6, smooth=False)
        path = [(sx * .126, .137, zt + .006), (sx * .132, .175, zt - .004), (sx * .135, .200, zt - .050), (sx * .118, .205, .030), (sx * .110, .19, -.10)]
        g.tube(path, .0075, "Hose", 7)
        for y in (-.055, .015, .085):
            g.tube([(sx * .126, y, zt + .010), (sx * .120, y, zt + .024), (sx * .104, y, zt + .030)], .004, "Chrome", 6)
    return g


# ---- the turbo: a big single, its open mouth to the nose ------------------------------------------------------------------------
def snail(g, y, r0, r1, core, way, mat, tail, N=11, steps=22):
    """A volute about the y axis at y: its tube grows from r0 to r1 round the core, then leaves straight down for 'tail'.
    way: 1 the outlet on the left (+x), -1 on the right."""
    path, size = [], []
    for k in range(steps + 1):
        a = math.radians(lerp(25, 360, k / steps))                # from the outlet's side over the top and round
        r = lerp(r0, r1, k / steps)
        R = core + r * .80
        path.append(Vector((way * R * math.cos(a), y, ZT + R * math.sin(a))))
        size.append(r)
    end = path[-1]
    # round once and out: at 360 the tube is on the outlet's side, moving up; so it is run the other way, down and out
    path = [Vector((p.x, p.y, 2 * ZT - p.z)) for p in path]
    end = path[-1]
    for d in tail:
        path.append(end + Vector((0, 0, -d)))
        size.append(r1)
    g.tube(path, 1.0, mat, N, scale=lambda i, t: (size[i], size[i]))
    return end


ZT = .118


def turbo():
    g = Geo()
    A = (0, -1, 0)
    # the compressor's side: snail, back plate, mouth, wheel
    out = snail(g, -.105, .022, .046, .062, 1, "EngineBright", (.05, .10), 11, 20)
    g.lathe([(-.050, 0), (-.050, .088), (-.030, .092), (.036, .084), (.060, .066), (.085, .062), (.098, .066), (.112, .078), (.118, .080), (.121, .077),
             (.112, .067), (.080, .056), (.040, .054), (.030, 0)],
            ["EngineMetal", "EngineBlock", "EngineBright", "EngineBright", "EngineBright", "EngineBright", "Chrome", "Chrome", "Chrome", "Chrome", "EngineBright", "EngineMetal", "GrilleDark"],
            (0, -.105, ZT), A, 26)
    wheel = -.105 - .064
    g.lathe([(-.034, .040), (-.018, .020), (0, .013), (.008, .012), (.014, .007), (.016, 0)], "Chrome", (0, wheel, ZT), A, 14)
    n = 14
    for k in range(n):                                            # the blades: leaning, every other one cut back
        a0, a1 = 2 * math.pi * k / n, 2 * math.pi * (k + .95) / n
        front = 0 if k % 2 == 0 else -.010
        def at(a, r, d):
            return Vector((r * math.cos(a), wheel - d, ZT + r * math.sin(a)))
        for flip in (1, -1):
            g.poly([at(a0, .011, front), at(a0 + .10, .051, front - .001), at(a1, .052, -.026), at(a1, .016, -.026)], "EngineBright", tuple(at(a0 + flip * 1.57, 1, 0) - at(0, 0, 0)))
    bolts(g, [(.080 * math.cos(a), -.142, ZT + .080 * math.sin(a)) for a in [math.radians(d) for d in range(0, 360, 60)]], A, .005)
    # the charge pipe: blue sleeve between two clamps, then down into the bay
    p = out + Vector((0, 0, -.045))
    g.cyl(p, p + Vector((0, 0, -.060)), .051, "CapBlue", 18)
    for d in (-.010, -.048):
        g.torus(p + Vector((0, 0, d)), (0, 0, 1), .0515, .0032, "Chrome", 16, 4)
    g.tube([p + Vector((0, 0, -.05)), p + Vector((0, 0, -.13)), p + Vector((-.03, 0, -.22))], .046, "Chrome", 12)
    # the middle: bearing housing, oil line in and out
    g.lathe([(-.075, .052), (-.060, .050), (-.052, .040), (-.012, .040), (-.004, .058), (.006, .058)], "EngineIron", (0, -.050, ZT), A, 20)
    g.rbox((-.020, -.032, ZT + .030), (.020, .008, ZT + .050), "EngineIron", .004, 1)
    g.cyl((0, -.012, ZT + .050), (0, -.012, ZT + .066), .010, "CapBlue", 6, smooth=False)
    g.tube([(0, -.012, ZT + .064), (0, -.010, ZT + .082), (-.03, .0, ZT + .092), (-.085, .01, ZT + .070), (-.120, .02, ZT - .01), (-.120, .02, -.16)], .0070, "Hose", 7)
    g.cyl((0, -.012, ZT - .035), (0, -.012, -.12), .014, "EngineMetal", 10)
    # the exhaust's side: a rougher, redder snail with its flange to the manifold
    hot = snail(g, .082, .026, .044, .056, -1, "EngineHeader", (.05, .09), 10, 18)
    g.lathe([(-.052, 0), (-.052, .062), (-.040, .076), (.030, .078), (.046, .058), (.046, 0)], ["EngineHeader"] * 5, (0, .082, ZT), A, 24)
    f = hot + Vector((0, 0, -.085))
    g.rbox((f.x - .062, f.y - .050, f.z - .016), (f.x + .062, f.y + .050, f.z), "EngineIron", .006, 1)
    bolts(g, [(f.x + sx * .050, f.y + sy * .038, f.z) for sx in (1, -1) for sy in (1, -1)], (0, 0, 1), .007, "EngineMetal")
    g.tube([f, f + Vector((0, 0, -.06)), f + Vector((.03, .03, -.16))], .042, "EngineHeader", 10)
    # clamps where the housings meet
    for y, r in ((-.052, .060), (.030, .066), (.138, .058)):
        g.torus((0, y, ZT), (0, 1, 0), r, .0055, "Chrome", 20, 4)
        g.slab((0, y, ZT + r + .008), (1, 0, 0), (0, 1, 0), (.012, .005, .006), "ChromeDark")
    # the downpipe: out of the back and down
    bend = [Vector((0, .130, ZT)), Vector((0, .165, ZT - .002)), Vector((0, .195, ZT - .016)), Vector((0, .216, ZT - .044)), Vector((0, .224, ZT - .080)), Vector((0, .226, -.18))]
    g.tube(bend, .052, "EngineHeader", 16)
    for i in (1, 3):
        g.torus(bend[i], (bend[i + 1] - bend[i - 1]).normalized(), .0525, .0025, "EngineIron", 16, 4)      # weld beads
    # the wastegate on its own little pipe, a red cap on top
    w = Vector((-.118, .150, ZT + .012))
    g.tube([Vector((-.060, .095, ZT - .035)), Vector((-.095, .125, ZT - .040)), w + Vector((0, 0, -.045)), w + Vector((0, 0, -.02))], .019, "EngineHeader", 9)
    g.lathe([(-.022, .024), (.004, .026), (.004, .034), (.012, .034), (.012, .030), (.034, .030), (.040, .024), (.042, 0)],
            ["EngineMetal", "EngineMetal", "Chrome", "Chrome", "CapRed", "CapRed", "CapRed"], w, (0, 0, 1), 18)
    bolts(g, [w + Vector((.030 * math.cos(a), .030 * math.sin(a), .012)) for a in [math.radians(k * 60) for k in range(6)]], (0, 0, 1), .004)
    g.tube([w + Vector((0, 0, .040)), w + Vector((.01, -.02, .056)), w + Vector((.03, -.09, .050)), Vector((-.055, -.110, ZT + .080))], .0045, "CapBlue", 6)
    return g


@part("engine-supercharger")
def supercharger(h):
    Part().geo(fit(blower(), C["b"], False)).build(NODE + "blower", h)


@part("engine-turbo")
def turbocharger(h):
    Part().geo(fit(turbo(), C["t"], True)).build(NODE + "turbo", h)


ct.export(car, os.path.abspath(ARGS[1]), ARGS[2:], ground=0.05)
