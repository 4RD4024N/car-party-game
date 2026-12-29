"""
Tuning parts of muscle-66 (cartuning.py says how a part works):

  blender -b --python gen_muscle_66_parts.py -- ../../Assets/_Game/Art/RealCars/muscle-66/parts [<id> ...]

What such a car was given in its day and on the strip since: four bonnets (smooth, domed, one big forward scoop, a blower standing through it),
chrome bumpers painted or smoothed into the body, a black chin under the nose, a lip or a wing on the boot, slats over the rear window, pipes out of the side.
"""
import math, os, sys
import numpy as np
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import cartuning as ct
from cartuning import Geo, Part, lerp, part, pipes, sm, stations
ARGS = sys.argv[sys.argv.index("--") + 1:]
OUT = os.path.abspath(ARGS[0])
C, car = ct.borrow("gen_muscle_66", OUT)
from gen_muscle_66 import CI, NX, PX, PZ, S, T, front_bumper, rear_bumper
K = ct.Kit(C, car)
height = car.height
DOWN = Vector((0, 0, -1))
ELL = lambda x, n: max(0.0, 1 - abs(x) ** n) ** (1 / n)


# ---- bonnets ----------------------------------------------------------------------------------------------------------------
smooth_bonnet = C.bonnet                                         # the bonnet without its low scoop


@part("bonnet-plain")
def bonnet_plain(h):
    smooth_bonnet().build("body_panel_bonnet", h)


@part("bonnet-bulge")
def bonnet_bulge(h):
    """A long power dome down the middle. The border stays where it is, so the gap round it stays even."""
    P = smooth_bonnet()

    def move(p):
        y = sm((p.y + 2.14) / .36) * (1 - sm((p.y + 1.12) / .22))
        up = (1 - sm((abs(p.x) - .16) / .13)) * y
        return p + Vector((0, 0, .052 * up)) if up > 0 else None
    P.bend(move).build("body_panel_bonnet", h)


@part("bonnet-scoop")
def bonnet_scoop(h):
    """One wide scoop on the middle, its mouth open toward the nose, running out flat before the windscreen."""
    P = smooth_bonnet()
    g = Geo()
    y0, y1 = -1.800, -1.030
    ys = [y0 + (y1 - y0) * k for k in (0, .06, .14, .24, .36, .50, .64, .78, .90, 1)]
    us = [math.sin(math.pi / 2 * u) for u in np.linspace(-1, 1, 17)]

    def section(y, shrink=0.0, sink=0.0):
        k = (y - y0) / (y1 - y0)
        w = lerp(.235, .185, k) - shrink
        up = lerp(.098, .0, sm((k - .12) / .88)) - shrink
        return [Vector((u * w, y - .030 * ELL(u, 3.2) * (1 - k), height(u * w, y) - .004 + max(up, 0) * ELL(u, 3.2) - sink)) for u in us]
    g.grid([section(y) for y in ys], "CarPaint", lambda c: Vector((c.x * 2, -.1, .5)))
    lip, inner = section(y0), section(y0 + .004, .013)
    g.grid([lip, inner], "CarPaint", (0, -1, .2), smooth=False)
    g.grid([inner, section(y0 + .10, .013), section(y0 + .22, .016)], "LampDark", lambda c: Vector((-c.x, 0, -1)))
    g.poly(section(y0 + .215, .016), "LampDark", (0, -1, 0))
    g.grid([[Vector((p.x, p.y, height(p.x, p.y) + .0025)) for p in section(y)] for y in (y0 + .002, y0 + .10, y0 + .22)], "LampDark", (0, 0, 1))
    g.shade(45)
    P.geo(g)
    P.build("body_panel_bonnet", h)


@part("bonnet-blower")
def bonnet_blower(h):
    """A blower standing through the bonnet: its ribbed case, the belt's wheel before it, a scoop with three flaps on top."""
    P = smooth_bonnet()
    g = Geo()
    ya, yb = -1.690, -1.310                                       # the hole's plate; its top clears the bonnet camera's sight line
    z = height(0, (ya + yb) / 2)
    ring = [(sx * .178, y) for sx, y in ((-1, ya), (1, ya), (1, yb), (-1, yb))]
    lay = lambda q, o: Vector((q[0], q[1], height(*q) + o))
    big = [(x * 1.07, y + (-.012 if y == ya else .012)) for x, y in ring]
    dense = lambda r: [(lerp(a[0], b[0], k / 5), lerp(a[1], b[1], k / 5)) for a, b in zip(r, r[1:] + r[:1]) for k in range(5)]
    B_, R_ = dense(big), dense(ring)
    g.grid([[lay(q, -.003) for q in B_], [lay(q, .009) for q in B_], [lay(q, .009) for q in R_]], "Gloss", lambda c: Vector((c.x, c.y + 1.5, .5)), closed=True, smooth=False)
    g.poly([lay(q, .004) for q in R_], "LampDark", (0, 0, 1))
    w, top = .122, z + .088
    n = 11                                                       # the case: ribs round it
    for i in range(n):
        y0_ = lerp(ya + .050, yb - .020, i / n)
        y1_ = lerp(ya + .050, yb - .020, (i + .55) / n)
        for y_, y2, o in ((y0_, y1_, .0), (y1_, lerp(ya + .050, yb - .020, (i + 1) / n), -.007)):
            prof = [(-w - o, z - .01), (w + o, z - .01), (w + o, z + .050), (w * .72 + o, top + o), (-w * .72 - o, top + o), (-w - o, z + .050)]
            a, b = [Vector((x, y_, q)) for x, q in prof], [Vector((x, y2, q)) for x, q in prof]
            g.grid([a, b], "Silver", lambda c: Vector((c.x, 0, c.z - z - .02)), closed=True, smooth=False)
            g.poly(a, "Silver", (0, -1, 0))
            g.poly(b, "Silver", (0, 1, 0))
    g.rbox((-w * .86, ya + .034, z - .01), (w * .86, ya + .052, top + .004), "EngineMetal", .008, 1)      # its front plate
    g.cyl((0, ya + .036, z + .040), (0, ya - .014, z + .040), .030, "Silver", 16)
    g.cyl((0, ya + .014, z + .040), (0, ya - .022, z + .040), .054, "Gloss", 20)                          # belt and wheel
    g.cyl((0, ya - .020, z + .040), (0, ya - .026, z + .040), .040, "Chrome", 18)
    # the scoop: a wedge open toward the nose
    s0, s1, z0, zt = ya + .075, yb - .030, top + .002, top + .064
    hw = .128
    arc = [math.sin(math.pi / 2 * u) for u in np.linspace(-1, 1, 11)]
    row = lambda y, up, d=0.0: [Vector((u * (hw - d), y, z0 + d + (up - z0 - 2 * d) * ELL(u, 4))) for u in arc]
    outer = [row(s0, zt), row(lerp(s0, s1, .45), zt - .002), row(lerp(s0, s1, .80), zt - .016), row(s1, z0 + .020)]
    g.grid(outer, "Chrome", lambda c: Vector((c.x, .1, .12)))
    g.poly(outer[-1], "Chrome", (0, 1, 0))
    g.poly([Vector((x, y, z0)) for x, y in ((-hw, s0), (hw, s0), (hw, s1), (-hw, s1))], "EngineMetal", (0, 0, -1))
    g.grid([row(s0, zt), row(s0 + .001, zt, .007)], "Chrome", (0, -1, 0), smooth=False)
    g.grid([row(s0, zt, .007), row(s0 + .060, zt, .007)], "LampDark", lambda c: Vector((-c.x, 0, -.1)))
    g.poly([Vector((x, y, z0 + .007)) for x, y in ((-hw, s0), (hw, s0), (hw, s0 + .06), (-hw, s0 + .06))], "LampDark", (0, 0, 1))
    g.poly(row(s0 + .058, zt, .007), "LampDark", (0, -1, 0))
    for x in (-.076, 0, .076):                                   # its three flaps
        g.cyl((x, s0 + .056, (z0 + zt) / 2), (x, s0 + .040, (z0 + zt) / 2), .0245, "Silver", 16)
        g.cyl((x - .024, s0 + .039, (z0 + zt) / 2), (x + .024, s0 + .039, (z0 + zt) / 2), .0025, "Gloss", 6)
    g.shade(38)
    P.geo(g)
    P.build("body_panel_bonnet", h)


# ---- bumpers ----------------------------------------------------------------------------------------------------------------
@part("bumper_front-bare")
def bumper_front_bare(h):
    front_bumper("CarPaint", 0.0).build("body_panel_bumper_front", h)


@part("bumper_front-painted")
def bumper_front_painted(h):
    front_bumper("CarPaint").build("body_panel_bumper_front", h)


@part("bumper_rear-bare")
def bumper_rear_bare(h):
    rear_bumper("CarPaint", 0.0).build("body_panel_bumper_rear", h)


@part("bumper_rear-painted")
def bumper_rear_painted(h):
    rear_bumper("CarPaint").build("body_panel_bumper_rear", h)


@part("lip-street")
def lip_street(h):
    """A black chin under the valance, leaning forward; it ends where the nose turns to the side (round that corner it would fold)."""
    end = CI["FL"]
    cols = list(range(end, 0, -1))
    ring = [[S_ROW[c] for S_ROW in C.G] for c in range(end + 1)]

    def at(c, z, o, sx):
        """The valance itself at column c and height z, o further out: it stands far behind the car's outline here."""
        p = ring[c]
        k = next((i for i in range(len(p) - 1) if p[i].z <= z <= p[i + 1].z), 0)
        q = p[k].lerp(p[k + 1], min(1, max(0, (z - p[k].z) / (p[k + 1].z - p[k].z))))
        a, b = ring[max(c - 1, 0)][k], ring[min(c + 1, end)][k]
        n = Vector((b.y - a.y, a.x - b.x, 0)).normalized()
        q = q + (n if n.y < 0 or n.x > 0 else -n) * o
        return Vector((sx * q.x, q.y, q.z))
    out = lambda c: 1 - .55 * sm((c - CI["FG"]) / (end - CI["FG"]))
    row = lambda z, o, dz=0.0: [at(c, z, o(c), sx) + Vector((0, 0, dz * out(c) if dz < -.05 else dz)) for sx, cc in ((-1, cols), (1, [0] + cols[::-1])) for c in cc]
    base = C.PROUD + .003                                        # it clears the bumper that stands out of the skin; the first row closes it to a flush one
    A0, A = row(.330, lambda c: -.002), row(.322, lambda c: base)
    M, F_ = row(.296, lambda c: base + .008 * out(c)), row(.296, lambda c: base + .050 * out(c), -.088)
    F2, IN = row(.296, lambda c: base + .050 * out(c) - .012, -.092), row(.296, lambda c: -.030, -.010)
    g = Geo()
    look = lambda c: Vector((c.x * .5, -1, .2))
    g.grid([A0, A], "Gloss", (0, 0, 1), smooth=False)
    g.grid([A, M, F_], "Gloss", look)
    g.grid([F_, F2], "Gloss", DOWN, smooth=False)
    g.grid([F2, IN], "LampDark", (0, 1, -.4), smooth=False)
    for e, d in ((0, -1), (-1, 1)):
        g.poly([r[e] for r in (A0, A, M, F_, F2, IN)], "Gloss", (d, .6, 0))
    g.shade(40)
    Part().geo(g).build("body_panel_bumper_front_lip", h)


# ---- rear -------------------------------------------------------------------------------------------------------------------
@part("spoiler-ducktail")
def spoiler_ducktail(h):
    """The boot lid's edge drawn up into a black tail."""
    g = Geo()
    half, rows = .680, []
    for x in [half * math.sin(math.pi / 2 * t) for t in np.linspace(-1, 1, 23)]:
        up = (1 - (abs(x) / half) ** 3.2) ** .8                  # it runs out softly at its ends
        yt = S.TAIL_Y(abs(x))
        line = [Vector((x, y + .012 * k * up, height(x, min(y, yt - .006)) - .002 + (.066 * k ** 2.2 + .004) * up)) for k, y in ((k, yt - .190 * (.35 + .65 * up) * (1 - k)) for k in (0, .30, .60, .85, 1))]
        rows.append(line + [line[-1] + Vector((0, .005 * up, -.007 * up)), Vector((x, yt + .010 * up, S.TAIL_Z(abs(x)) - .002 - .016 * up))])
    g.grid([r[:5] for r in rows], "Gloss", (0, -.2, 1))
    g.grid([r[4:6] for r in rows], "Gloss", (0, 1, .6), smooth=False)
    g.grid([r[5:] for r in rows], "Gloss", (0, 1, 0))
    g.shade(40)
    Part().geo(g).build("body_panel_boot_spoiler", h)


@part("spoiler-wing")
def spoiler_wing(h):
    """A broad flat wing on two feet, as they were bolted on in the showroom."""
    g = Geo()
    foil = [(0, .000), (.008, .011), (.050, .020), (.120, .020), (.215, .012), (.222, .006), (.120, -.004), (.035, -.010)]
    x1, y0, z0 = .760, 2.475, 1.060
    at = lambda x: [Vector((x, y0 + a + .020 * (abs(x) / x1) ** 3, z0 + b + .10 * a - .020 * (abs(x) / x1) ** 4)) for a, b in foil]
    secs = [at(x) for x in np.linspace(-x1, x1, 15)]
    g.grid([s[:6] for s in secs], "Gloss", (0, -.1, 1))
    g.grid([s[5:] + s[:1] for s in secs], "Gloss", (0, .2, -1))
    g.poly(secs[0], "Gloss", (-1, 0, 0))
    g.poly(secs[-1], "Gloss", (1, 0, 0))
    for s in (1, -1):                                            # the feet: upright, wider at the deck
        x = s * .520
        rows = []
        for k in (0, .12, .5, .9, 1):
            z = lerp(height(x, 2.57) - .012, z0 + .010, k)
            hw, y_a, y_b = lerp(.026, .016, sm(k * 1.6)), lerp(2.450, 2.505, k), lerp(2.685, 2.655, k)
            rows.append([Vector((x + a * hw, lerp(y_a, y_b, b), z)) for a, b in ((0, 0), (.8, .12), (1, .45), (.6, .88), (0, 1), (-.6, .88), (-1, .45), (-.8, .12))])
        g.grid(rows, "Gloss", lambda c, x=x: Vector((c.x - x, (c.y - 2.57) * .2, 0)), closed=True)
    g.shade(40)
    Part().geo(g).build("body_panel_boot_spoiler", h)


@part("roof-louvres")
def roof_louvres(h):
    """Black slats over the rear window, on a frame hinged at the roof."""
    j0, j1 = CI["BX"] - C.NX, CI["BX"] + C.SILL - C.NX
    NX = 7                                                       # the window lies between the sails: the grid's first columns only
    ii = [(-1, i) for i in range(NX - 1, 0, -1)] + [(1, i) for i in range(NX)]
    a0, a1 = T[j0][0], T[j1][0]
    n = Vector((0, -(a1.z - a0.z), a1.y - a0.y)).normalized()

    def at(f, s, i, up):
        k = f * (j1 - j0)
        j = min(int(k), j1 - j0 - 1)
        p = T[j0 + j][i].lerp(T[j0 + j + 1][i], k - j)
        return Vector((s * p.x, p.y, p.z)) + n * up
    g = Geo()
    m = 6
    for k in range(m):
        f0, f1 = lerp(-.02, .97, k / m), lerp(-.02, .97, (k + .84) / m)
        f0 = max(f0, 0)
        rows = [[at(f, s, i, up) for s, i in ii] for f, up in ((f0, .016), (f1, .050), (f1, .043), (f0, .010))]
        g.grid(rows[:2], "Trim", n)
        g.grid(rows[1:3], "Trim", C.BACK, smooth=False)
        g.grid(rows[2:], "LampDark", n * -1)
        for e, d in ((0, -1), (-1, 1)):
            g.poly([r[e] for r in rows], "Trim", (d, 0, 0))
    fs = [0, .08, .16, .4, .65, .93, .97]
    for s in (1, -1):                                            # the side plates they are held by
        side = lambda o, up: [at(f, s, NX - 1, up if up < .01 or .15 < f < .97 else .014 + (.036 * f / .16 if f < .5 else 0)) + Vector((s * o, 0, 0)) for f in fs]
        g.grid([side(.006, .004), side(.006, .053)], "Trim", (s, 0, 0))
        g.grid([side(.006, .053), side(-.002, .053)], "Trim", n, smooth=False)
        g.grid([side(-.002, .053), side(-.002, .004)], "Trim", (-s, 0, 0), smooth=False)
    g.shade(40)
    Part().geo(g).build("body_roof_louvres", h)


@part("exhaust-side")
def exhaust_side(h):
    """A pipe along each sill, from behind the front wheel to a cut end before the rear one."""
    g = Geo()
    way = Vector((.77, .64, 0)).normalized()                       # (over .7 sideways: the game takes it for a pipe out of the sill)
    for n, s in enumerate((1, -1)):
        x, z = s * .905, .166
        w = Vector((s * way.x, way.y, 0))
        g.tube([Vector((s * .70, -.980, .185)), Vector((s * .84, -.900, .172)), Vector((x, -.800, z)), Vector((x, .780, z)), Vector((x + s * .012, .880, z)), Vector((x, .880, z)) + w * .085], .040, "Chrome", 14)
        for y in (-.700, .030, .740):                            # its clamps
            g.cyl((x, y - .012, z), (x, y + .012, z), .0445, "EngineMetal", 14)
            lo, hi = sorted((s * .820, x))
            g.box((lo, y - .010, z + .030), (hi, y + .010, z + .046), "Trim")
        g.shade(40)
        m = Vector((x, .880, z)) + w * .100
        C.cp.exhaust_tip(g, tuple(m), r=.043, length=.05, N=16, facing=tuple(w))
        C.cp.exhaust_mouth(n + 1, tuple(m), .043, h, tuple(w))
    Part().geo(g).build("body_exhaust", h)


@part("exhaust-cannon")
def exhaust_cannon(h):
    """One wide round pipe a side."""
    pipes(h, [(s * PX, C.YP + .030, PZ - .012, .048, .16) for s in (1, -1)])


ct.export(car, OUT, ARGS[1:])
