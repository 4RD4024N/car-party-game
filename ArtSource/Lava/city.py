"""The burning city, run by lava.py: towers beside a highway on stilts. A tower's front looks along -y at the road, its foot stands in the lava at -26;
nobody sees its back, so it has none. z 0 is the road's height."""
FOOT, FLOOR = -26, 3.7
SIDES = {"front": (V((1, 0, 0)), V((0, -1, 0))), "left": (V((0, -1, 0)), V((-1, 0, 0))), "right": (V((0, 1, 0)), V((1, 0, 0))), "back": (V((-1, 0, 0)), V((0, 1, 0)))}


class Tower:
    def __init__(self, name, seed): self.p, self.f, self.w, self.r = Part(name), [], [], random.Random(seed)

    def wall(self, c, side, half, off, a, b, z0, z1, paint, out=0.):
        """a pane on a face: c the block's middle, half the face's half width, off from the middle to it"""
        u, n = SIDES[side]; o = V((c[0], c[1], 0)) + n * (off + out); self.f.append(([o + u * a + UP * z0, o + u * b + UP * z0, o + u * b + UP * z1, o + u * a + UP * z1], paint, n))

    def pane(self, c, side, off, a, b, z0, z1, kind, out=.03):
        """a window, as wall(); kind: 0 dark, .5 lit, 1 on fire"""
        u, n = SIDES[side]; self.w.append((V((c[0], c[1], 0)) + n * (off + out) + u * (a + b) / 2 + UP * (z0 + z1) / 2, u, n, (b - a) / 2, (z1 - z0) / 2, kind))

    def top(self, x0, x1, y0, y1, z, paint, up=1): self.f.append(([V((x0, y0, z)), V((x1, y0, z)), V((x1, y1, z)), V((x0, y1, z))], paint, UP * up))

    def slab(self, x0, x1, y0, y1, z0, z1, paint, under=True, back=False):
        """a box of plain faces"""
        c = ((x0 + x1) / 2, (y0 + y1) / 2); w, d = (x1 - x0) / 2, (y1 - y0) / 2
        for side, h, off in (("front", w, d), ("left", d, w), ("right", d, w)) + ((("back", w, d),) if back else ()): self.wall(c, side, h, off, -h, h, z0, z1, paint)
        self.top(x0, x1, y0, y1, z1, paint)
        if under: self.top(x0, x1, y0, y1, z0, paint, -1)

    def block(self, w, d, z0, z1, body, cols, y0=0., pier=None, band=None, fire=(), back=False, share=.76, lit=.24):
        """a storeyed block w x d: windows, piers standing out between them, bands every few floors; fire: floors that burn"""
        c = (0, y0 + d / 2); self.slab(-w / 2, w / 2, y0, y0 + d, z0, z1, body, False, back); floors = int((z1 - z0) / FLOOR); step = (z1 - z0) / floors
        for side, half, off in (("front", w / 2, d / 2), ("left", d / 2, w / 2), ("right", d / 2, w / 2)) + ((("back", w / 2, d / 2),) if back else ()):
            n = cols if side in ("front", "back") else max(2, round(cols * d / w)); each = 2 * half / n
            for i in range(floors):
                z = z0 + i * step
                if z < -12: continue                                                                           # below the street's glow nobody looks
                for k in range(n):
                    x = -half + (k + .5) * each; burning = i in fire and self.r.random() < .8; kind = 1 if burning else .5 if self.r.random() < lit else 0; h = each * share / 2
                    self.pane(c, side, off, x - h, x + h, z + step * .2, z + step * .84, kind)
                    if burning and side != "back" and self.r.random() < .5: self.flame(c, side, off, x, z + step * .25, h * 1.5, step * self.r.uniform(1.3, 2.3))
                    elif (i - 1 in fire or i - 2 in fire): self.wall(c, side, half, off, x - each * .5, x + each * .5, z - step * .16, z + step * .2, "Iron", .035)
            if pier:
                wide, out = pier
                for k in range(n + 1):
                    x = max(-half + wide / 2, min(half - wide / 2, -half + k * each)); u, nn = SIDES[side]; o = V((c[0], c[1], 0)) + nn * off
                    for a, b, look in ((x - wide / 2, x + wide / 2, nn),): self.wall(c, side, half, off, a, b, z0, z1 + .4, body, out)
                    for s in (-1, 1): e = o + u * (x + s * wide / 2); self.f.append(([e + UP * z0, e + nn * out + UP * z0, e + nn * out + UP * (z1 + .4), e + UP * (z1 + .4)], body, u * s))
            if band:
                every, high, out, paint = band
                for i in range(0, floors + 1, every):
                    z = z0 + i * step
                    if z < -14: continue
                    self.wall(c, side, half, off, -half - out, half + out, z - high / 2, z + high / 2, paint, out); u, nn = SIDES[side]; o = V((c[0], c[1], 0)) + nn * off
                    for s in (-1, 1): e = [o + u * a + nn * b + UP * (z + s * high / 2) for a, b in ((-half - out, 0), (half + out, 0), (half + out, out), (-half - out, out))]; self.f.append((e, paint, UP * s))

    def flame(self, c, side, off, x, z, w, h):
        """sheets out of a window, up the wall; CarParty/Lava Fire cuts the tongues out of them (across -1..1, foot to tip 0..1)"""
        u, n = SIDES[side]; o = V((c[0], c[1], 0)) + n * off + u * x + UP * z
        for j, (dx, k, tall) in enumerate(((-.35, .8, .72), (.3, .85, 1), (0, .6, .6))):
            rows, uv = [], []
            for i in range(5):
                t = i / 4; half = w * k * (.72 - .3 * t); m = o + u * (w * dx * (1 - t * .4) + .25 * math.sin(t * 5 + j * 2 + x)) + n * (.1 + .75 * math.sin(t * 2.2 + .2) + j * .12) + UP * h * tall * t
                rows.append([m + u * half * s + n * (.25 * (1 - s * s)) for s in (-1, 0, 1)]); uv.append([(s, t) for s in (-1, 0, 1)])
            ob = lava_mesh(self.p, rows, uv, "Flame"); turned_out(ob, lambda q: n)

    def done(self): skin(self.p, self.f); panes(self.p, self.w, self.r); return self.p.done()


def office():
    t = Tower("Tower0", 1); t.block(18, 15, FOOT, 58, "Concrete", 5, pier=(.9, .55), band=(6, .9, .7, "ConcreteDark"), fire=(13, 14)); t.slab(-8, 8, 2, 13, 58, 59.4, "ConcreteDark", False)
    for x in (-4, 1.5): t.slab(x, x + 3.6, 4, 8, 59.4, 62, "Steel", False)
    t.p.lathe([(1.7, 60.4), (1.7, 63.6), (0, 64.6)], "Brick", 12, (5.8, 9, 0), "z"); [t.p.beam((5.8 + a, 9 + b, 59), (5.8 + a, 9 + b, 60.5), .25, .25, "Steel", 0) for a in (-1.1, 1.1) for b in (-1.1, 1.1)]; t.done()


def brick():
    t = Tower("Tower1", 2); t.block(17, 14, FOOT, 34, "Brick", 4, band=(4, .7, .35, "Sandstone"), fire=(15,), share=.56, lit=.34); t.slab(-8.9, 8.9, -.4, 14, 34, 35.2, "Sandstone", True)
    for i in range(3, 16, 2):
        z = FOOT + i * (34 - FOOT) / 16
        for x in (-6.4, 2.1): t.slab(x, x + 4.3, -1.5, 0, z - .1, z + .18, "Sandstone"); t.slab(x, x + 4.3, -1.5, -1.36, z + .18, z + 1.1, "Steel", False)
    t.slab(-3, 2, 5, 10, 35.2, 38.6, "Brick", False); t.done()


def glass():
    t = Tower("Tower2", 3); t.block(17, 14, FOOT, 66, "GlassWall", 6, pier=(.28, .5), band=(8, 1.5, .25, "Steel"), fire=(17, 18, 19), share=.9, lit=.3); t.block(12, 9, 66, 76, "GlassWall", 4, 2, share=.9, lit=.6); t.slab(-6.3, 6.3, 1.7, 11.3, 76, 77, "Steel", False)
    t.slab(-8.8, 8.8, -.3, 14.3, 65.6, 66.6, "Steel", True); t.p.lathe([(.5, 77), (.36, 88), (0, 88.4)], "Steel", 8, (0, 6, 0), "z"); t.p.lathe([(0, 88), (.6, 88.4), (.6, 89.2), (0, 89.6)], "Lamp", 8, (0, 6, 0), "z"); t.done()


def frame():
    """not finished, and now it never will be: slabs, columns, netting and its crane"""
    t = Tower("Tower3", 4); high = 47; n = 13; step = (high + 11) / n
    for i in range(n + 1): z = -11 + i * step; t.slab(-8.6, 8.6, 0, 14, z - .3, z + .2, "Concrete")
    t.slab(-8.6, 8.6, 0, 14, FOOT, -11.3, "Concrete", False); t.slab(-3, 3, 5, 11, -11, high + 3, "ConcreteDark", False)
    for x in (-8, -2.8, 2.8, 8):
        for y in (.6, 13.4):
            if y < 1 or abs(x) > 5: t.slab(x - .45, x + .45, y - .45, y + .45, -11, high - .3, "Concrete", False)
    for i, a, b in ((2, -8.6, -2), (3, -8.6, -2), (4, -8.6, 2), (8, 1, 8.6), (9, 1, 8.6)): z = -11 + i * step; t.wall((0, 7), "front", 8.6, 7, a, b, z + .2, z + step - .3, "Net", .08); t.wall((0, 7), "right" if a > 0 else "left", 7, 8.6, -7, 7, z + .2, z + step - .3, "Net", .08)
    for i in (5, 6, 7):
        z = -11 + i * step; [t.pane((0, 7), "front", 1.5, x - 2.6, x + 2.6, z + .2, z + step - .3, 1) for x in (-5.3, 0, 5.3)]; [t.flame((0, 7), "front", 6.6, x, z + .3, 3.6, step * 1.7) for x in ((-6, -1) if i % 2 else (2, 6))]
    p = t.p; m = (5.5, 12)
    for a in (-.8, .8):
        for b in (-.8, .8): p.beam((m[0] + a, m[1] + b, high), (m[0] + a, m[1] + b, high + 21), .28, .28, "Yellow", 0)
    for i in range(7): z = high + i * 3; s = 1 if i % 2 else -1; p.beam((m[0] - .8 * s, m[1] - .85, z), (m[0] + .8 * s, m[1] - .85, z + 3), .2, .2, "Yellow", 0); p.beam((m[0] - .85, m[1] - .8 * s, z), (m[0] - .85, m[1] + .8 * s, z + 3), .2, .2, "Yellow", 0)
    p.box((m[0] - 24, m[1] - .55, high + 21), (m[0] + 9, m[1] + .55, high + 22.1), "Yellow", 0); p.box((m[0] + 6, m[1] - 1, high + 18.8), (m[0] + 9, m[1] + 1, high + 21), "ConcreteDark", .05, seg=1); p.box((m[0] - 1.3, m[1] - 2.4, high + 18.6), (m[0] + .9, m[1] - .8, high + 20.9), "ConcreteDark", .05, seg=1)
    p.beam((m[0], m[1], high + 27), (m[0] - 17, m[1], high + 22), .16, .16, "Steel", 0); p.beam((m[0], m[1], high + 27), (m[0] + 8, m[1], high + 22), .16, .16, "Steel", 0); p.beam((m[0], m[1], high + 21), (m[0], m[1], high + 27), .5, .5, "Yellow", 0); p.beam((m[0] - 18, m[1], high + 21), (m[0] - 18, m[1], high + 9), .12, .12, "Steel", 0); p.box((m[0] - 20.5, m[1] - .3, high + 8.4), (m[0] - 15.5, m[1] + .3, high + 9), "Steel", 0)
    t.done()


def deco():
    t = Tower("Tower4", 5); t.block(19, 15, FOOT, 26, "Sandstone", 5, pier=(1.1, .5), share=.6, lit=.3, fire=(11,)); t.block(14, 11, 26, 48, "Sandstone", 4, 2, pier=(.9, .45), share=.6, lit=.36); t.block(9, 7.5, 48, 62, "Sandstone", 3, 3.6, pier=(.8, .4), share=.6, lit=.6, fire=(1, 2))
    for w, d, y, z in ((19.6, 15, -.3, 26), (14.6, 11, 1.7, 48), (9.8, 7.8, 3.2, 62)): t.slab(-w / 2, w / 2, y, y + d + .6, z, z + .9, "Sandstone")
    p = t.p; p.lathe([(3.4, 62.9), (3, 66), (1.9, 70), (.8, 75), (.45, 84), (0, 84.6)], "Copper", 8, (0, 7.2, 0), "z", 10); p.lathe([(3.5, 64), (3.7, 64.2), (3.7, 64.9), (3.4, 65.1)], "Lamp", 8, (0, 7.2, 0), "z", 10); t.done()


def gate():
    """the block the highway goes through, 24 m of it: 15 m clear and 10.5 high"""
    t = Tower("Gate", 6); w, high, z0 = 17, 44, 10.5; y0, y1 = -12, 12
    for s in (-1, 1):
        a, b = sorted((s * 7.6, s * w)); c = ((a + b) / 2, 0); half = (b - a) / 2
        for side in ("front", "back"): t.wall(c, side, half, 12, -half, half, FOOT, z0, "Concrete"); [t.pane(c, side, 12, -half + 1 + k * 2.6, -half + 3.2 + k * 2.6, z, z + 2.9, .5 if (k + z > 3) == (s > 0) else 0) for k in range(3) for z in (1.6, 5.4)]
        t.wall((0, 0), "right" if s > 0 else "left", 12, w, -12, 12, FOOT, z0, "Concrete")
        t.f.append(([V((s * 7.6, y0, FOOT)), V((s * 7.6, y1, FOOT)), V((s * 7.6, y1, z0)), V((s * 7.6, y0, z0))], "ConcreteDark", V((-s, 0, 0))))
        for y in (-9, -3, 3, 9): t.slab(min(s * 7.6, s * 7.1), max(s * 7.6, s * 7.1), y - .5, y + .5, -4, z0, "Concrete", False, True)
        for y in (-6, 0, 6): t.f.append(([V((s * 7.56, y - 1.7, 3.6)), V((s * 7.56, y + 1.7, 3.6)), V((s * 7.56, y + 1.7, 4.3)), V((s * 7.56, y - 1.7, 4.3))], "Lamp", V((-s, 0, 0))))
        for y in (y0 - .25, y1 + .25): t.slab(min(s * 7.6, s * 6.9), max(s * 7.6, s * 6.9), y - .3, y + .3, -4, z0 + .9, "Yellow", False, True)
    t.top(-7.6, 7.6, y0, y1, z0, "ConcreteDark", -1)
    for y in (-9, -3, 3, 9): t.slab(-7.6, 7.6, y - .5, y + .5, z0 - .8, z0, "Concrete", True, True)
    for y in (y0 - .25, y1 + .25): t.slab(-7.6, 7.6, y - .3, y + .3, z0 - .2, z0 + .9, "Yellow", True, True)
    t.block(2 * w, 24, z0, high, "Concrete", 9, y0, pier=(.8, .5), band=(4, .9, .6, "ConcreteDark"), fire=(5, 6), back=True); t.slab(-14, 14, -9, 9, high, high + 2, "ConcreteDark", False, True); t.done()


def lamp():
    """over the road from its edge: out along -y"""
    p = Part("CityLamp"); p.box((-.35, -.3, -.6), (.35, .3, .9), "Concrete", .05, seg=1); p.lathe([(.2, .8), (.15, 8.2), (0, 8.3)], "Steel", 8, (0, 0, 0), "z"); p.beam((0, .1, 8), (0, -2.9, 8.7), .22, .22, "Steel", 0); p.box((-.34, -4.2, 8.55), (.34, -2.6, 8.82), "Steel", .05, seg=1); p.box((-.26, -4.1, 8.48), (.26, -2.75, 8.56), "Lamp", 0); return p


def nose():
    """over the end of the wall that parts the road: a crash cushion striped yellow and black, a striped board and two lamps over it; its front to -y"""
    p = Part("CityNose"); high, at = 1.32, (-1.3, -.7, .2, 1.6); f = []; wide = lambda y: .78 * math.sqrt(y + 1.9) + .03; a = wide(-1.3)
    # as wide as the wall it covers (LavaTrack.Island)
    q = lambda y, s, z, out=0.: V((s * (next(wide(u) + (wide(v) - wide(u)) * (y - u) / (v - u) for u, v in zip(at, at[1:]) if y <= v + 1e-6) + out), y, z))
    f.append(([V((-a, -1.3, -.1)), V((a, -1.3, -.1)), V((a, -1.3, high)), V((-a, -1.3, high))], "Yellow", V((0, -1, 0)))); f.extend(([q(u, -1, high), q(u, 1, high), q(v, 1, high), q(v, -1, high)], "Yellow", UP) for u, v in zip(at, at[1:])); f.append(([q(1.6, -1, .9), q(1.6, 1, .9), q(1.6, 1, high), q(1.6, -1, high)], "Yellow", V((0, 1, 0))))
    for s in (-1, 1):
        f.extend(([q(u, s, -.1), q(v, s, -.1), q(v, s, high), q(u, s, high)], "Yellow", V((s, 0, 0))) for u, v in zip(at, at[1:]))
        for i in range(3): y = -1.05 + i * .95; f.append(([q(y, s, .05, .04), q(y + .4, s, .05, .04), q(y + .75, s, high - .12, .04), q(y + .35, s, high - .12, .04)], "Iron", V((s, 0, 0))))
        for i in range(2): z = .12 + i * .55; f.append(([V((0, -1.315, z + .32)), V((s * a * .92, -1.315, z)), V((s * a * .92, -1.315, z + .26)), V((0, -1.315, z + .58))], "Iron", V((0, -1, 0))))
        p.box((s * .62 - .09, -.1, high - .05), (s * .62 + .09, .08, 2.75), "Iron", 0); p.lathe([(.2, 2.72), (.24, 2.8), (.24, 3.02), (.12, 3.14), (0, 3.16)], "Lamp", 10, (s * .62, 0, 0), "z", 30)
    p.box((-.95, -.2, 1.6), (.95, -.1, 2.62), "Yellow", .03, seg=1)
    for i in range(-2, 3):
        x = [max(-.93, min(.93, i * .5 + d)) for d in (-.1, .15, .55, .3)]
        if x[1] - x[0] > .05 or x[2] - x[3] > .05: f.append(([V((x[0], -.215, 1.63)), V((x[1], -.215, 1.63)), V((x[2], -.215, 2.59)), V((x[3], -.215, 2.59))], "Iron", V((0, -1, 0))))
    skin(p, f); p.done()


def pier():
    p = Part("CityTrestle"); p.plate([(-3.2, -.5), (3.2, -.5), (3.2, -1.3), (1.3, -2.9), (-1.3, -2.9), (-3.2, -1.3)], -.9, .9, "Concrete", .06); p.lathe([(1.25, -2.8), (1.25, -25), (0, -25)], "Concrete", 12, (0, 0, 0), "z"); p.lathe([(1.3, -14), (1.32, -14), (1.32, -12.8), (1.3, -12.8)], "Yellow", 12, (0, 0, 0), "z")
    for x in (-2.1, 2.1): p.box((x - .22, -5.6, -.5), (x + .22, 5.6, -.06), "Steel", 0)
    return p


def skyline():
    """the rest of the city, all round and mostly dark"""
    t = Tower("Skyline", 7); r = t.r
    for i in range(84):
        a = 2 * math.pi * (i + r.uniform(-.3, .3)) / 84; away = r.uniform(760, 960); w = r.uniform(26, 46); high = r.uniform(90, 230) * (1.7 if i % 7 == 0 else 1); u, n = V((math.cos(a), -math.sin(a), 0)), V((-math.sin(a), -math.cos(a), 0)); o = -n * away; body = "Far0" if i % 3 else "Far1"
        q = lambda x, z, out=0.: o + u * x + n * out + UP * z
        t.f.append(([q(-w / 2, -60), q(w / 2, -60), q(w / 2, high), q(-w / 2, high)], body, n))
        for s in (-1, 1): t.f.append(([q(s * w / 2, -60), q(s * w / 2, -60, -w), q(s * w / 2, high, -w), q(s * w / 2, high)], body, u * s))
        if i % 4 == 0: t.f.append(([q(-w / 4, high), q(w / 4, high), q(w / 4, high + 26), q(-w / 4, high + 26)], body, n))
        hot = r.uniform(.2, .8) * high if i % 5 == 1 else -99; rows = int(high / 13)
        for k in range(rows):
            for j in range(4):
                z = 6 + k * 13; x = (j - 1.5) * w / 4.4; burning = abs(z - hot) < 20
                if burning or r.random() < .3: t.w.append((q(x, z + 3, .6), u, n, w * .085, 3, 1 if burning else .5))
    t.done()


office(); brick(); glass(); frame(); deco(); gate(); lamp().done(); pier().done(); nose(); plates("CityDeck", "DeckCity", "Yellow").done(); skyline()
