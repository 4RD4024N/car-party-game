"""
The turbo and the supercharger of every car: engine-turbo.fbx and engine-supercharger.fbx. Both stand on the engine and come up through
a cut in the lid over it (bonnet, or the engine lid of a rear or mid engine), so they are seen with the lid shut. Looks and sound only.

  blender -b --python gen_induction_parts.py -- <car .blend> <folder for the .fbx files> [<id> ...]

One model of each, sized and placed by CARS. Nodes: body_turbo / body_blower stay with the engine when the lid comes off;
<lid>_cut (the dark cut and its rubber edge, laid on the lid's own surface) goes with the lid.
Plain materials, not the car's atlas: the import joins them into the part's own Trim_Palette (CarTrimPalette).
Unit space: x across, -y toward the car's nose, z up, the origin on the lid.
"""
import math, os, sys
from mathutils import Matrix, Vector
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

# lid: the node over the engine. y: how far back the unit stands on it (0 its nose end .. 1 its tail end). x: the turbo's place across (+ left).
# b, t: the blower's and the turbo's size. up: metres higher than the lid says. belt: the end the belt is on (-1 nose, 1 tail)
# tilt: degrees it leans toward the nose (- the tail), for a lid that stands steep. cut: False on a lid narrower than the cut
BONNET, BOOT = "body_panel_bonnet", "body_panel_boot"
BASE = dict(lid=BONNET, y=.50, x=-.20, b=.85, t=.92, up=0.0, belt=-1, tilt=0, cut=True)
CARS = {
    "fiat-126p-mavi": dict(lid=BOOT, y=.45, x=0, b=.55, t=.60, belt=1, tilt=-48),
    "porsche-911": dict(lid=BOOT, y=.45, x=0, b=.72, t=.80, belt=1),
    "porsche-992": dict(lid=BOOT, y=.45, belt=1),
    "lamborghini-countach": dict(lid=BOOT, y=.45, x=0, b=.75, t=.80, belt=1),
    "rally-wedge": dict(lid=BOOT, y=.45, x=0, b=.75, t=.80, belt=1),
    "race": dict(lid=BOOT, y=.42, x=0, b=.60, t=.62, belt=1, up=-.06, cut=False),
    "race-future": dict(lid=BOOT, y=.4, x=0, b=.72, t=.80, belt=1),
    "mitsubishi-l300": dict(b=.55, t=.62, tilt=40),
    "rally-sedan": dict(y=.30),
    "van": dict(b=.7, t=.75),
}
C = dict(BASE, **CARS.get(NAME, {}))


def lid_box():
    P = [car.objects[C["lid"]].matrix_world @ v.co for v in car.objects[C["lid"]].data.vertices]
    return min(p.y for p in P), max(p.y for p in P)


Y0, Y1 = lid_box()
YC = lerp(Y0, Y1, C["y"])


def seat(x):
    """The unit's own space on the car: on the lid at (x, YC), leaning by tilt."""
    return Matrix.Translation((x, YC, car.height(x, YC) + C["up"])) @ Matrix.Rotation(math.radians(C["tilt"]), 4, 'X')


def place(g, x, s):
    """The unit (a Geo in its own space) on the car, s its size."""
    out = Geo()
    out.stamp(g, seat(x) @ Matrix.Scale(s, 4))
    g.bm.free()
    return out


def cut(h, x, hx, y0, y1):
    """The cut in the lid: a dark floor laid on its surface and a rubber edge round it. hx, y0, y1 in car metres about the unit."""
    if not C["cut"]:
        return
    M = seat(x)
    I, up = M.inverted(), (M.to_3x3() @ Vector((0, 0, 1))).normalized()

    def top(px, py):                                              # the lid under a place of the unit's plane, in the unit's space
        hit = car._ray(M @ Vector((px, py, .5)), -up)
        z = (I @ hit).z if hit else 0
        return Vector((px, py, z if abs(z) < .15 else 0))
    n, r = 5, min(.035, hx * .4)
    ring = []
    for cx, cy, a in ((hx - r, y1 - r, 0), (-hx + r, y1 - r, 90), (-hx + r, y0 + r, 180), (hx - r, y0 + r, 270)):
        for k in range(n):
            t = math.radians(a + 90 * k / (n - 1))
            ring.append((cx + r * math.cos(t), cy + r * math.sin(t)))
    pts = []
    for i, a in enumerate(ring):                                  # the long sides follow the lid's curve
        b = ring[(i + 1) % len(ring)]
        m = max(1, round(math.dist(a, b) / .05))
        pts += [(lerp(a[0], b[0], k / m), lerp(a[1], b[1], k / m)) for k in range(m)]
    mid = (0, (y0 + y1) / 2)
    g = Geo()
    rows = [[top(lerp(mid[0], p[0], f), lerp(mid[1], p[1], f)) + Vector((0, 0, .006)) for p in pts] for f in (.02, .35, .7, 1)]
    g.grid(rows, "GrilleDark", (0, 0, 1), closed=True)
    # the edge's section: out over the lid, up, and down into the cut
    def off(p, d):
        v = Vector((p[0] - mid[0], p[1] - mid[1]))
        v = Vector((v.x / hx, v.y / ((y1 - y0) / 2))).normalized() * d
        return p[0] + v.x, p[1] + v.y
    rows = []
    for d, z in ((.013, -.004), (.012, .008), (.004, .014), (-.006, .013), (-.008, .002)):
        rows.append([top(*off(p, d)) + Vector((0, 0, z)) for p in pts])
    g.grid(rows, "Rubber", (0, 0, 1), closed=True)
    out = Geo()
    out.stamp(g, M)
    g.bm.free()
    Part().geo(out).build(C["lid"] + "_cut", h)


def bolts(g, places, way, r=.0065, mat="Chrome"):
    way = Vector(way).normalized()
    for p in places:
        g.cyl(p, Vector(p) + way * .007, r, mat, 6, smooth=False)


# ---- the supercharger: a two-rotor blower with its toothed belt and a three-mouth scoop -----------------------------------------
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
    # the scoop: a deck, then a body rising to its three mouths at the nose end
    zt = zc + .074
    g.rbox((-.105, -.150, zt - .006), (.105, .160, zt + .012), "EngineMetal", .004, 1)
    bolts(g, [(sx * .096, y, zt + .012) for sx in (1, -1) for y in (-.12, 0, .13)], (0, 0, 1), .006)
    zb = zt + .012
    rows = []
    for y, hw, ht in ((.150, .070, .012), (.135, .086, .034), (.080, .100, .064), (-.010, .122, .098), (-.110, .142, .116), (-.165, .148, .118)):
        r = min(.024, ht * .45)
        line = [(hw * .93, 0), (hw, ht * .12)]
        line += [(hw - r + r * math.cos(math.radians(a)), ht - r + r * math.sin(math.radians(a))) for a in (0, 30, 60, 90)]
        line += [(-u, v) for u, v in reversed(line)]
        rows.append([Vector((u, y - .10 * (.118 - v) * (y < -.1), zb + v)) for u, v in line])
    g.grid(rows, "Chrome", smooth=True)
    g.poly(rows[0], "Chrome", (0, 1, .3))
    face = rows[-1]
    g.poly(face, "EngineBright", (0, -1, 0))
    g.poly([rows[k][j] for k, j in [(i, 0) for i in range(len(rows))] + [(i, -1) for i in reversed(range(len(rows)))]], "EngineMetal", (0, 0, -1))
    mz, my = zb + .060, -.170
    for x in (-.092, 0, .092):
        o = (x, my, mz)
        g.lathe([(-.004, .043), (.018, .044), (.022, .041), (.018, .038), (-.002, .036)], ["Chrome"] * 4, o, (0, -1, 0), 22)
        g.disc((x, my - .003, mz), (0, -1, 0), .038, "GrilleDark", 22)
        # the butterfly: a red plate, a little open, on its shaft
        t = math.radians(14)
        g.lathe([(0, 0), (0, .033), (.003, .033), (.003, 0)], "CapRed", (x, my - .009, mz), (0, -math.cos(t), math.sin(t)), 20)
        g.cyl((x - .034, my - .013, mz), (x + .034, my - .013, mz), .0035, "Chrome", 6)
    # the throttle's cross shaft and arm
    g.cyl((-.158, -.150, zb + .060), (.158, -.150, zb + .060), .006, "EngineMetal", 8)
    for sx in (1, -1):
        g.bar((sx * .154, -.150, zb + .060), (sx * .154, -.105, zb + .020), .013, .005, "Chrome", (1, 0, 0))
    g.tube([(.154, -.108, zb + .022), (.150, .02, zb + .012), (.125, .150, zt - .02), (.10, .19, .02), (.09, .19, -.10)], .0045, "EngineMetal", 6)
    # fuel: a rail each side of the deck, braided lines with blue ends
    for sx in (1, -1):
        g.cyl((sx * .126, -.095, zt + .006), (sx * .126, .125, zt + .006), .009, "CapBlue", 10)
        for y in (-.095, .125):
            g.cyl((sx * .126, y, zt + .006), (sx * .126, y + math.copysign(.012, y), zt + .006), .0115, "Chrome", 6, smooth=False)
        path = [(sx * .126, .137, zt + .006), (sx * .132, .175, zt - .004), (sx * .135, .200, zt - .050), (sx * .110, .205, .030), (sx * .090, .19, -.10)]
        g.tube(path, .0075, "Hose", 7)
        for y in (-.055, .015, .085):
            g.tube([(sx * .126, y, zt + .010), (sx * .120, y, zt + .024), (sx * .104, y, zt + .030)], .004, "Chrome", 6)
    # the pop-off valve's cap at the back of the case
    g.lathe([(0, .020), (.018, .020), (.024, .014), (.024, 0)], "CapRed", (0, .165, zb + .006), (0, .55, .83), 14)
    return g


# ---- the turbo: a big single, its open mouth to the wind ------------------------------------------------------------------------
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
    # the dump: out of the back, up and cut open to the sky
    bend = [Vector((0, .130, ZT)), Vector((0, .165, ZT + .004)), Vector((0, .195, ZT + .020)), Vector((0, .215, ZT + .048)), Vector((0, .226, ZT + .082)), Vector((0, .232, ZT + .118))]
    g.tube(bend[:4], .052, "EngineHeader", 16, caps=False)
    g.tube(bend[3:], .052, "Exhaust", 16, caps=False)
    d = (bend[-1] - bend[-2]).normalized()
    g.lathe([(0, .0525), (.004, .052), (.004, .046), (-.050, .044), (-.055, 0)], ["Exhaust", "Chrome", "GrilleDark", "GrilleDark"], bend[-1], d, 16)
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
    s = C["b"]
    g = place(blower(), 0, s)
    Part().geo(g).build("body_blower", h)
    a, b = -.215, .225
    if C["belt"] < 0:
        a = -.350
    else:
        b = .350
    cut(h, 0, .165 * s, a * s, b * s)


@part("engine-turbo")
def turbocharger(h):
    s = C["t"]
    x = C["x"]
    g = place(turbo(), x, s)
    Part().geo(g).build("body_turbo", h)
    cut(h, x, .175 * s, -.205 * s, .215 * s)


ct.export(car, os.path.abspath(ARGS[1]), ARGS[2:], ground=0.05)
