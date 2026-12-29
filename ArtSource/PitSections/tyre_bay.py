"""The lobby's tyre bay, part of the pit sections' file: the shelter, what takes the state's colour, the wheel that turns over the pad.

Driven through along y; the pad is 8.1 x 6.1 m about the origin, the shelter 11 x 8.5 m, 4.3 m to its roof.
"""
import math, bmesh
import shape_kit as kit
from shape_kit import Part, V


def wheel(p, at, r, w, face, tyre="Dark", rim="Steel", band=None, sides=18, axis="x"):
    """a tyre on its rim, its outside towards `face` along the axis"""
    f = face; h = w / 2
    p.lathe([(r * .62, -h * .9), (r * .9, -h), (r, -h * .7), (r, h * .7), (r * .9, h), (r * .62, h * .9), (r * .62, -h * .9)], tyre, sides, at, axis, 40)
    p.lathe([(0, 0), (r * .64, 0), (r * .64, f * h * .75), (r * .56, f * h * .8), (r * .5, f * h * .25), (r * .2, f * h * .35), (r * .17, f * h * .7), (0, f * h * .7)], rim, sides, at, axis, 30)
    if band: p.lathe([(r * .72, f * h * .8), (r * .72, f * h * 1.03), (r * .84, f * h * 1.05), (r * .84, f * h * .8), (r * .72, f * h * .8)], band, sides, at, axis, 30)
    turn = {"x": lambda a: V((f * h * .5, math.cos(a), math.sin(a))), "y": lambda a: V((math.cos(a), f * h * .5, math.sin(a)))}[axis]
    for k in range(5):
        d = turn(math.radians(72 * k + 90)); out = V([0 if abs(abs(c) - h * .5) < 1e-9 and i == "xy".index(axis) else c for i, c in enumerate(d)])
        off = d - out
        p.beam(V(at) + off + out * r * .15, V(at) + off + out * r * .58, r * .16, h * .4, rim, 0, (1, 0, 0) if axis == "x" else (0, 1, 0))


def bay():
    p = Part("TyreBay")
    for x in (-5.1, 5.1):
        s = 1 if x > 0 else -1
        for y in (-3.9, 3.9):
            p.box((x - .36, y - .36, -.3), (x + .36, y + .36, .42), "Concrete", .05)
            p.box((x - .17, y - .17, .4), (x + .17, y + .17, 4.05), "Navy", .025); p.box((x - .24, y - .24, .4), (x + .24, y + .24, .46), "Steel", 0)
            p.box((x - .19, y - .19, .75), (x + .19, y + .19, 1.35), "Yellow", .02)
            p.beam((x, y - math.copysign(.1, y), 3.2), (x, y - math.copysign(.95, y), 4.05), .16, .16, "Navy", .02, (1, 0, 0))
        p.box((x - .15, -4.05, 4.0), (x + .15, 4.05, 4.3), "Navy", .02)
        # the rack along the side: two shelves of wheels, their faces to the pad
        for y in (-3.3, 0, 3.3): p.box((x - .06, y - .06, 0), (x + .06, y + .06, 2.35), "Steel", 0)
        for z in (.16, 1.24):
            for q in (-.28, .2): p.box((x + q - .035, -3.35, z), (x + q + .035, 3.35, z + .07), "Steel", 0)
            for k in range(7): wheel(p, (x - s * .1, -2.79 + k * .93, z + .46), .42, .34, -s, band="Red" if s > 0 else "White", sides=16)
        p.box((x - .3, -3.38, 2.3), (x + .3, 3.38, 2.38), "Yellow", 0)
    for y in (-3.9, 0, 3.9): p.box((-5.1, y - .12, 4.02), (5.1, y + .12, 4.28), "Navy", 0)
    # the roof: a low pitched sheet with ribs, a deep painted edge round it
    for s in (-1, 1):
        n = 22
        for k in range(n):
            x0 = -5.5 + k * .5
            bm = bmesh.new(); q = [(x0, 0, 4.92), (x0 + .5, 0, 4.92), (x0 + .5, s * 4.25, 4.42), (x0, s * 4.25, 4.42)]
            a = [bm.verts.new(v) for v in q]; b = [bm.verts.new((v[0], v[1], v[2] - .06)) for v in q]
            bm.faces.new(a); bm.faces.new(b[::-1])
            for i in range(4): bm.faces.new((a[i], b[i], b[(i + 1) % 4], a[(i + 1) % 4]))
            p.take(bm, "White" if k // 2 % 2 else "Red", 0)
        p.box((-5.6, s * 4.32 - .08, 4.05), (5.6, s * 4.32 + .08, 4.6), "Navy", .03)
        p.box((-5.62, s * 4.32 - .1, 4.52), (5.62, s * 4.32 + .1, 4.64), "White", 0)
    for x in (-5.5, 5.5):
        bm = bmesh.new(); prof = [(-4.3, 4.05), (4.3, 4.05), (4.3, 4.5), (0, 5.0), (-4.3, 4.5)]
        a = [bm.verts.new((x - .06, y, z)) for y, z in prof]; b = [bm.verts.new((x + .06, y, z)) for y, z in prof]; bm.faces.new(a); bm.faces.new(b[::-1])
        for i in range(5): bm.faces.new((a[i], b[i], b[(i + 1) % 5], a[(i + 1) % 5]))
        p.take(bm, "Navy")
    # the sign on the ridge, read from both sides, a wheel at each end
    for x in (-3, 3): p.box((x - .1, -.1, 4.7), (x + .1, .1, 5.3), "Steel", 0)
    p.box((-4.1, -.12, 5.15), (4.1, .12, 6.75), "Navy", .04)
    for z in (5.13, 6.68): p.box((-4.18, -.18, z), (4.18, .18, z + .1), "White", .02)
    for x in (-5.05, 5.05):
        for f in (-1, 1): wheel(p, (x, f * .17, 5.92), .95, .34, f, band="Yellow", sides=32, axis="y")
    # wheel guns on their hoses over the pad's corners, the reels under the beams
    for x in (-3.6, 3.6):
        s = 1 if x > 0 else -1
        for y in (-3.9, 3.9):
            t = 1 if y > 0 else -1; at = y - t * .25
            p.lathe([(0, -.1), (.24, -.1), (.24, .1), (0, .1)], "Red", 16, (x, at, 3.86), "x")
            p.tube(kit.bend([(x, at - t * .2, 3.8), (x, at - t * .22, 3.0), (x + s * .12, at - t * .22, 2.62)], .2, 4), .028, "Dark", 6)
            p.box((x + s * .12 - .07, at - t * .22 - .07, 2.34), (x + s * .12 + .07, at - t * .22 + .07, 2.64), "Dark", .02)
            p.box((x + s * .12 - .06, at - t * .22 - .22, 2.5), (x + s * .12 + .06, at - t * .22 + .2, 2.68), "Yellow", .025)
    # lamps under the roof
    for y in (-2, 2): p.box((-2.4, y - .16, 3.98), (2.4, y + .16, 4.06), "White", .02)
    # the pad: steel plates let into the yard
    for i in range(4):
        for k in range(3): p.box((-3.9 + i * 1.95 + .02, -2.95 + k * 1.967 + .02, -.05), (-1.95 + i * 1.95 - .02, -.983 + k * 1.967 - .02, .018), "Steel", 0)
    return p


def state():
    """the pad's edge and a line under each eave: they show which tyres are on"""
    p = Part("TyreBayState")
    for s in (-1, 1):
        p.box((-4.2, s * 3.2 - .14, -.02), (4.2, s * 3.2 + .14, .05), "State", .02); p.box((s * 4.06 - .14, -3.06, -.02), (s * 4.06 + .14, 3.06, .05), "State", .02)
        p.box((-5.4, s * 4.32 - .11, 4.12), (5.4, s * 4.32 + .11, 4.22), "State", 0)
    return p


def turning():
    p = Part("TyreBayWheel")
    for f in (-1, 1): wheel(p, (0, f * .001, 0), .62, .44, f, rim="State", sides=32, axis="y")
    return p


PARTS = (bay, state, turning)
