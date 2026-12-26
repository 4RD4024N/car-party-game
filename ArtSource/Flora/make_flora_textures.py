"""Leaves, needles, fronds, bark and grass for every plant of the generated maps, drawn leaf by leaf.

  python3 make_flora_textures.py            -> Assets/_Game/Art/Flora/Textures/T_Flora_{Mask,Normal}.png
                                               and the terrain grass, T_TrackGen_GrassBlades.png + its grey copy

T_Flora_Mask holds no colour: R shade (deep .. light), G each leaf's own tone, B gloss, A cutout. The colours are the
material's (CarParty/Flora), so one sheet serves the meadow, the jungle and the desert.
CELLS (x, y, w, h in pixels from the top left) is read by make_flora_models.py too.
"""
import json, math, os, random
from multiprocessing import Pool
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.join(HERE, "..", "..", "Assets", "_Game")
SIZE, SS = 2048, 2
CELLS = {
    "broad": (0, 0, 1024, 1024), "bough": (1024, 0, 1024, 1024),
    "frond": (0, 1024, 512, 1024), "fern": (512, 1024, 512, 1024),
    "pile": (1024, 1024, 512, 512), "bark": (1536, 1024, 256, 512),
    "flower": (1792, 1024, 256, 256), "needlepile": (1792, 1280, 256, 256),
    "twig": (1024, 1536, 512, 512), "blades": (1536, 1536, 512, 512),
}


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def sine(t):
    return np.clip(np.sin(np.pi * t), 0, 1)


class Sheet:
    """One cell, drawn at twice its size; origin at the bottom middle, y up, in units of the cell's height."""

    def __init__(self, w, h, opaque=False):
        self.w, self.h, self.k = w * SS, h * SS, h * SS
        z = lambda v: np.full((self.h, self.w), v, np.float32)
        self.shade, self.tone, self.gloss, self.a = z(0.2), z(0.5), z(0.25), z(1.0 if opaque else 0.0)
        self.nx, self.ny = z(0), z(0)
        self.wrap = opaque

    def _box(self, pts, pad):
        xs, ys = [p[0] for p in pts], [p[1] for p in pts]
        x0 = int((min(xs) - pad) * self.k + self.w / 2); x1 = int((max(xs) + pad) * self.k + self.w / 2) + 1
        y0 = int(self.h - (max(ys) + pad) * self.k); y1 = int(self.h - (min(ys) - pad) * self.k) + 1
        x0, y0, x1, y1 = max(x0, 0), max(y0, 0), min(x1, self.w), min(y1, self.h)
        if x1 <= x0 or y1 <= y0: return None
        X, Y = np.meshgrid((np.arange(x0, x1) + .5 - self.w / 2) / self.k, (self.h - np.arange(y0, y1) - .5) / self.k)
        return (slice(y0, y1), slice(x0, x1)), X.astype(np.float32), Y.astype(np.float32)

    def leaf(self, x, y, angle, length, width, shape="oval", bend=0.0, light=0.7, tone=0.5, gloss=0.35, veins=6, crease=0.45, shadow=0.45):
        """angle: 0 up, clockwise."""
        s, c = math.sin(angle), math.cos(angle)
        tip = (x + s * length, y + c * length)
        got = self._box([(x, y), tip], width * .75 + abs(bend) * length + .004)
        if not got: return
        at, X, Y = got
        u = ((X - x) * s + (Y - y) * c) / length
        v = ((X - x) * c - (Y - y) * s) - bend * length * np.clip(u, 0, 1.2) ** 2
        t = np.clip(u, 0, 1)
        if shape == "oval": f = sine(t ** .8) ** .75 * (1 - .25 * t)
        elif shape == "round": f = sine(t ** .9) ** .55
        elif shape == "lobed": f = sine(t ** .85) ** .6 * (.86 + .14 * np.cos(t * 2 * np.pi * 3.5 + .4))
        elif shape == "blade": f = np.minimum(1, t * 14 + .55) * (1 - t ** 2.2)
        elif shape == "needle": f = np.minimum(1, t * 9 + .4) * np.sqrt(np.clip(1 - t ** 3, 0, 1))
        elif shape == "petal": f = sine(t ** 1.5) ** .6
        half = width * .5 * f
        px = 1.0 / self.k
        inside = (u > 0) & (u < 1)
        # what lies under it goes darker round its edge
        far = smooth(half + width * .30 + 2 * px, half, np.abs(v)) * smooth(-.06, .05, u) * smooth(1.10, .95, u)
        self.shade[at] *= 1 - shadow * far
        cover = np.clip((half - np.abs(v)) / px + .5, 0, 1) * inside
        side = np.clip(v / np.maximum(half, 1e-5), -1, 1)
        rib = np.exp(-(v / (width * .035 + px * .6)) ** 2)
        if veins:
            wave = (t * veins - np.abs(side) * 1.1) % 1.0
            vein = np.exp(-((wave - .5) / .10) ** 2) * (np.abs(side) < .93)
        else: vein = 0
        sh = light * (.80 + .26 * t) + .10 * side * np.sign(crease) - .10 * np.abs(side) ** 3 + .16 * rib + (.06 * vein if veins else 0)
        self.shade[at] = self.shade[at] * (1 - cover) + np.clip(sh, 0, 1) * cover
        self.tone[at] = self.tone[at] * (1 - cover) + tone * cover
        self.gloss[at] = self.gloss[at] * (1 - cover) + gloss * cover
        n = -np.sign(side) * crease * (1 - .5 * np.abs(side)) * -1
        if veins: n = n + .12 * np.cos((t * veins - np.abs(side) * 1.1) * 2 * np.pi)
        along = .25 * (t - .4)
        self.nx[at] = self.nx[at] * (1 - cover) + (n * c + along * s) * cover
        self.ny[at] = self.ny[at] * (1 - cover) + (-n * s + along * c) * cover
        self.a[at] = np.maximum(self.a[at], cover)

    def stem(self, pts, w0, w1, light=0.42, tone=0.95):
        """A twig along points; tone near 1 is read as wood by the shader."""
        n = len(pts) - 1
        for i in range(n):
            (ax, ay), (bx, by) = pts[i], pts[i + 1]
            wa, wb = w0 + (w1 - w0) * i / n, w0 + (w1 - w0) * (i + 1) / n
            got = self._box([(ax, ay), (bx, by)], max(wa, wb) + .004)
            if not got: continue
            at, X, Y = got
            dx, dy = bx - ax, by - ay
            L = math.hypot(dx, dy) + 1e-6
            t = np.clip(((X - ax) * dx + (Y - ay) * dy) / L / L, 0, 1)
            off = ((X - ax - dx * t) * dy - (Y - ay - dy * t) * dx) / L
            d = np.hypot(X - ax - dx * t, Y - ay - dy * t)
            half = (wa + (wb - wa) * t) * .5
            cover = np.clip((half - d) * self.k + .5, 0, 1)
            side = np.clip(off / half, -1, 1)
            for buf, val in ((self.shade, light + .12 * side), (self.tone, tone), (self.gloss, .15), (self.nx, side * .6 * dy / L), (self.ny, -side * .6 * dx / L)):
                buf[at] = buf[at] * (1 - cover) + val * cover
            self.a[at] = np.maximum(self.a[at], cover)

    def out(self):
        h, w = self.h // SS, self.w // SS
        box = lambda m: m.reshape(h, SS, w, SS).mean((1, 3))
        a = box(self.a)
        pre = lambda m: np.where(a > 1e-3, box(m * self.a) / np.maximum(a, 1e-3), 0)
        layers = [pre(self.shade), pre(self.tone), pre(self.gloss), pre(self.nx), pre(self.ny)]
        # colour runs out under the empty pixels, so mipmaps keep no dark edge
        have = a > 1e-3
        for _ in range(64):
            if have.all() or not have.any(): break
            acc = np.zeros((h, w), np.float32); sums = [np.zeros((h, w), np.float32) for _ in layers]
            for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
                hv = np.roll(have, (dy, dx), (0, 1)); acc += hv
                for s, l in zip(sums, layers): s += np.roll(l, (dy, dx), (0, 1)) * hv
            new = ~have & (acc > 0)
            for i, s in enumerate(sums): layers[i] = np.where(new, s / np.maximum(acc, 1), layers[i])
            have |= new
        for i, d in enumerate((.45, .5, .2, 0, 0)): layers[i] = np.where(have, layers[i], d)
        return layers + [a]


def broad(rng):
    s = Sheet(1024, 1024)
    twigs = [(0, .0, .97)] + [(sgn * a, y, l) for sgn, a, y, l in ((-1, .75, .12, .52), (1, .8, .2, .54), (-1, .62, .36, .44), (1, .6, .44, .42))]
    leaves = []
    for a, y0, L in twigs:
        p = [(math.sin(a) * L * t + .02 * math.sin(t * 5), y0 + math.cos(a) * L * t * .86) for t in np.linspace(0, 1, 8)]
        s.stem(p, .022 if a == 0 else .014, .006)
        n = int(L * 13)
        for i in range(n + 1):
            t = .18 + .82 * i / n
            x, y = math.sin(a) * L * t, y0 + math.cos(a) * L * t * .86
            for sg in ((-1, 1) if i < n else (0,)):
                leaves.append((y + rng.uniform(-.08, .08), x, y, a + sg * rng.uniform(.65, 1.15) + rng.uniform(-.15, .15), rng.uniform(.17, .225)))
    rng.shuffle(leaves)
    for i, (_, x, y, a, L) in enumerate(leaves):
        depth = i / len(leaves)
        # keep the whole leaf inside the cell
        L = min(L, *( [(.495 - abs(x)) / max(abs(math.sin(a)), .05)] if math.sin(a) * x > 0 else [L]), (.99 - y) / max(math.cos(a), .05) if math.cos(a) > 0 else L)
        if L < .09: continue
        s.leaf(x, y, a, L, L * rng.uniform(.56, .66), "oval", rng.uniform(-.12, .12), .42 + .42 * depth + rng.uniform(-.06, .06), rng.uniform(.1, .8), .4, 6)
    return s


def bough(rng):
    """A fir's bough from above: a stem with side twigs swept forward, thick needles both sides."""
    s = Sheet(1024, 1024)
    def twig(x, y, a, L, w, light, nl):
        n = max(4, int(L / .017))
        pts = [(x + math.sin(a) * L * t, y + math.cos(a) * L * t) for t in np.linspace(0, 1, 5)]
        s.stem(pts, w, w * .5, .35)
        for i in range(n + 1):
            t = i / n
            px, py = x + math.sin(a) * L * t, y + math.cos(a) * L * t
            for sg in (-1, 1) if i < n else (-1, 0, 1):
                l = nl * (1 - .35 * t) * rng.uniform(.85, 1.15)
                aa = a + sg * rng.uniform(.62, .88) * (1 - .35 * t)
                s.leaf(px, py, aa, l, .0165, "needle", 0, light + .22 * t + rng.uniform(-.09, .09), rng.uniform(.15, .75), .35, 0, .5, .3)
    side = []
    for i in range(9):
        t = .05 + i * .098
        L = (.52 * (1 - t) + .05)
        for sg in (-1, 1):
            side.append((0, t + (.03 if sg > 0 else 0), sg * rng.uniform(.88, 1.02), min(L, .455 / math.sin(.95))))
    for x, y, a, L in side: twig(x, y, a, L, .010, rng.uniform(.42, .56), .068)
    twig(0, 0, 0, .92, .02, .56, .075)
    return s


def frond(rng, fern=False):
    s = Sheet(512, 1024)
    n = 30 if not fern else 21
    todo = []
    for i in range(n):
        t = .07 + .90 * i / n
        env = (math.sin(math.pi * min(1, t * .93 + .10)) ** .55) if not fern else min(1, (t + .06) * 5) * (1 - t) ** .75 * 1.1
        for sg in (-1, 1): todo.append((t, sg, env))
    for t, sg, env in todo:
        L = .25 * env + .02
        a = sg * ((1.12 - .62 * t) if not fern else (1.32 - .35 * t)) + rng.uniform(-.05, .05)
        L = min(L, .243 / max(math.sin(abs(a)), .1), (.995 - t) / max(math.cos(a), .05))
        if fern: s.leaf(0, t, a, L, .05 * (1 - .4 * t), "lobed", sg * -.10, .5 + .25 * t + rng.uniform(-.08, .08), rng.uniform(.2, .7), .35, 7)
        else: s.leaf(0, t, a, L, .034, "blade", sg * rng.uniform(-.12, .02), .52 + .22 * t + rng.uniform(-.09, .09), rng.uniform(.2, .75), .5, 0, .55, .35)
    s.leaf(0, 0, 0, 1, .018, "blade", 0, .8, .6, .4, 0)
    return s


def pile(rng, w, h, needles=False):
    s = Sheet(w, h, True)
    ax = w / h * .5
    n = 150 if not needles else 700
    for i in range(n):
        d = i / n
        x, y, a = rng.uniform(-ax - .05, ax + .05), rng.uniform(-.05, 1.0), rng.uniform(-math.pi, math.pi)
        if needles: L, W, sh = rng.uniform(.14, .2), .035, "needle"
        else: L = rng.uniform(.2, .27); W, sh = L * .6, "oval"
        s.leaf(x, y, a, L, W, sh, 0, .22 + .42 * d + rng.uniform(-.05, .05), rng.uniform(.1, .8), .3, 0 if needles else 6)
    return s


def bark(rng):
    """Long plates parted by dark furrows; repeats up the trunk and round it."""
    w, h = 256, 512
    s = Sheet(w, h, True)
    X, Y = np.meshgrid(np.arange(s.w) / s.w, np.arange(s.h) / s.h)
    warp = .035 * np.sin(2 * np.pi * (Y * 2 + .2)) + .02 * np.sin(2 * np.pi * (Y * 5 + X))
    cols = 5
    c = (X + warp) * cols
    i, fx = np.floor(c) % cols, c % 1
    r = np.array([rng.random() for _ in range(cols)])[i.astype(int)]
    rows = np.array([rng.choice([2, 3, 3, 4]) for _ in range(cols)])[i.astype(int)]
    fy = ((Y + r + .015 * np.sin(2 * np.pi * X * 6)) * rows) % 1
    j = np.floor((Y + r) * rows)
    e = np.minimum(np.minimum(fx, 1 - fx) * 1.0, np.minimum(fy, 1 - fy) * 3.2)
    plate = smooth(.03, .2, e)
    tone = (np.sin(i * 12.9 + (j % rows) * 78.2) * 43758.5) % 1
    grain = .5 + .5 * np.sin(2 * np.pi * (X * 23 + .6 * np.sin(2 * np.pi * Y * 3) + i * .3))
    s.shade = (.44 + plate * (.18 + .2 * tone) + .08 * grain * plate).astype(np.float32)
    s.tone = np.ones_like(s.shade); s.gloss = (.12 + .1 * plate).astype(np.float32)
    gy, gx = np.gradient(np.minimum(plate + .12 * grain * plate, 2))
    s.nx = np.clip(-gx * 14, -.8, .8).astype(np.float32); s.ny = np.clip(gy * 14, -.8, .8).astype(np.float32)
    return s


def flower(rng):
    s = Sheet(256, 256)
    for cx, cy, r in ((-.24, .27, .21), (.24, .24, .2), (.02, .55, .23), (-.27, .72, .19), (.27, .74, .19)):
        for k in range(5):
            s.leaf(cx, cy, k * 2 * math.pi / 5 + r * 9, r, r * .95, "petal", 0, rng.uniform(.72, .88), rng.uniform(.3, .6), .2, 0, .25, .3)
        s.leaf(cx, cy - .035, 0, .07, .07, "round", 0, .25, .5, .2, 0)
    return s


def twig(rng):
    """A dry shrub's switches with a few small leaves."""
    s = Sheet(512, 512)
    for i in range(15):
        a = (i - 7) / 7 * .85 + rng.uniform(-.06, .06)
        L = rng.uniform(.72, .95) * (1 - .18 * abs(a))
        bend = rng.uniform(-.12, .12)
        f = lambda t: (np.clip(math.sin(a) * L * t + bend * t * t, -.48, .48), math.cos(a) * L * t)
        s.stem([f(t) for t in np.linspace(0, 1, 8)], .016, .006, rng.uniform(.4, .65))
        for t in np.arange(.35, 1.01, .11):
            x, y = f(t)
            sg = rng.choice((-1, 1))
            s.leaf(x, y, a + sg * rng.uniform(.4, .9), rng.uniform(.075, .11), .042, "oval", 0, rng.uniform(.5, .85), rng.uniform(.1, .8), .2, 0)
    return s


def blades(rng, w=512, h=512, n=26, spread=.40, width=.05):
    """A tuft: tapering blades fanned from one root, arching out at the tip; tall ones behind."""
    s = Sheet(w, h)
    ax = w / h * .5
    todo = []
    for i in range(n):
        x = (i / (n - 1) * 2 - 1)
        order = rng.random()
        L = (.97 - .42 * order) * (1 - .30 * x * x)
        todo.append((order, x, L))
    for order, x, L in sorted(todo):
        root = x * ax * .52
        a = x * spread + rng.uniform(-.09, .09)
        bend = (x * .22 + rng.uniform(-.13, .13))
        reach = root + math.sin(a) * L + bend * L
        if abs(reach) > ax * .97: bend = (math.copysign(ax * .95, reach) - root - math.sin(a) * L) / L
        s.leaf(root, -.01, a, L, width * rng.uniform(.8, 1.2), "blade", bend, .40 + .38 * order + rng.uniform(-.05, .05), rng.uniform(.1, .9), .35, 0, .5, .35)
    # the foot in shade, the tips in light
    Y = (s.h - np.arange(s.h) - .5)[:, None] / s.h
    s.shade *= .55 + .6 * smooth(0, .7, Y).astype(np.float32)
    return s


def save(img, path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    img.save(path, optimize=True)
    print(os.path.relpath(path, ROOT), img.size)


MAKERS = {
    "broad": broad, "bough": bough, "frond": frond, "fern": lambda r: frond(r, True), "pile": lambda r: pile(r, 512, 512),
    "bark": bark, "flower": flower, "needlepile": lambda r: pile(r, 256, 256, True), "twig": twig, "blades": blades,
}


def draw(i):
    return MAKERS[list(CELLS)[i]](random.Random(100 + i)).out()


def main():
    mask = np.zeros((SIZE, SIZE, 4), np.float32); nrm = np.zeros((SIZE, SIZE, 3), np.float32); nrm[..., 2] = 1
    with Pool() as pool: drawn = pool.map(draw, range(len(CELLS)))
    for i, (name, (x, y, w, h)) in enumerate(CELLS.items()):
        sh, to, gl, nx, ny, a = drawn[i]
        mask[y:y + h, x:x + w] = np.stack([sh, to, gl, a], -1)
        # bark's furrows are deep; the shader tells wood by the vertex colour
        z = np.sqrt(np.clip(1 - np.clip(nx * nx + ny * ny, 0, .8), .2, 1))
        nrm[y:y + h, x:x + w] = np.stack([nx, ny, z], -1)
        print(name, "cover %.2f" % (a > .5).mean())
    nrm /= np.linalg.norm(nrm, axis=-1, keepdims=True)
    to8 = lambda m: (np.clip(m, 0, 1) * 255 + .5).astype(np.uint8)
    out = os.path.join(ROOT, "Art", "Flora", "Textures")
    save(Image.fromarray(to8(mask), "RGBA"), os.path.join(out, "T_Flora_Mask.png"))
    save(Image.fromarray(to8(nrm * .5 + .5), "RGB"), os.path.join(out, "T_Flora_Normal.png"))

    # the terrain's own grass: the same tuft, in colour, wider than tall; the biome's healthy / dry colours tint it
    sh, to, gl, nx, ny, a = blades(random.Random(7), 512, 256, 34, .5, .052).out()
    t = np.clip(sh, 0, 1)[..., None]
    # the foot in the ground's own tone, or every tuft would stand out like a stamp
    deep, light = np.array([.60, .84, .40]), np.array([.88, 1.0, .56])
    rgb = (deep + (light - deep) * smooth(.1, .7, t)) * (.86 + .14 * smooth(.05, .5, t))
    rgb = rgb * (1 + (to[..., None] - .5) * .16)
    grass = os.path.join(ROOT, "TrackGen", "Materials", "T_TrackGen_GrassBlades.png")
    save(Image.fromarray(to8(np.concatenate([rgb, a[..., None]], -1)), "RGBA"), grass)
    # without its green (CombatThemes.GreyGrass does the same), so a desert's colours can make it straw
    grey = np.clip((rgb @ np.array([.3, .59, .11])) * 1.12, 0, 1)[..., None].repeat(3, -1)
    save(Image.fromarray(to8(np.concatenate([grey, a[..., None]], -1)), "RGBA"), os.path.join(ROOT, "CombatGen", "Themes", "Shared", "T_GrassBlades_Grey.png"))
    json.dump({"size": SIZE, "cells": CELLS}, open(os.path.join(HERE, "flora_cells.json"), "w"), indent=1)


if __name__ == "__main__":
    main()
