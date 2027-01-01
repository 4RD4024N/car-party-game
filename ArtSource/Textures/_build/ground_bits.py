"""Adds the last four rows (snow, splinters, ice, road chips) to the atlas of ground bits tyres throw: T_GroundBits.png, 4 wide and 8 high.
The first four rows stay as they are. Greys only: the colour comes from the drive surface."""
import math, os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
FILE = os.path.join(os.path.dirname(__file__), '../../../Assets/_Game/Art/Surfaces/Debris/T_GroundBits.png')
S, UP = 128, 4
rng = np.random.default_rng(11)
old = Image.open(FILE).convert('RGBA').crop((0, 0, 512, 512))
out = Image.new('RGBA', (512, 1024), (255, 255, 255, 0))
out.paste(old, (0, 0))


def blank(): return Image.new('RGBA', (S * UP, S * UP), (255, 255, 255, 0))


def facet(d, pts, grey, a=255): d.polygon([(x * UP, y * UP) for x, y in pts], fill=(grey, grey, grey, a))


def put(img, row, col):
    img = img.resize((S, S), Image.LANCZOS)
    out.paste(img, (col * S, row * S))


def lump(cx, cy, r, n=22, rough=.16):
    a0 = rng.random(n) * rough
    return [(cx + math.cos(2 * math.pi * i / n) * r * (1 - a0[i]), cy + math.sin(2 * math.pi * i / n) * r * (1 - a0[i])) for i in range(n)]


def snow(col):
    img = blank()
    spots = [(64, 66, 25)] + [(64 + rng.normal(0, 24), 64 + rng.normal(0, 22), rng.uniform(5, 15)) for _ in range(5 + col * 2)]
    if col == 3: spots = spots[1:]
    for cx, cy, r in spots:
        cx, cy = np.clip(cx, 20, 108), np.clip(cy, 20, 108)
        mask = Image.new('L', img.size, 0)
        ImageDraw.Draw(mask).polygon([(x * UP, y * UP) for x, y in lump(cx, cy, r)], fill=255)
        mask = mask.filter(ImageFilter.GaussianBlur(4)).point(lambda v: 255 if v > 120 else 0)
        yy, xx = np.mgrid[0:S * UP, 0:S * UP] / UP
        g = 236 - 52 * np.clip(((xx - cx) * .5 + (yy - cy)) / r * .5 + .35, 0, 1) + rng.normal(0, 5, xx.shape)
        layer = Image.fromarray(np.clip(g, 0, 255).astype('uint8')).convert('RGB')
        img.paste(layer, (0, 0), mask)
    put(img, 4, col)


def splinter(col):
    img = blank(); d = ImageDraw.Draw(img)
    for _ in range([1, 2, 1, 3][col]):
        a = rng.uniform(-.5, .5) + math.pi / 2; l = rng.uniform(34, 50); w = rng.uniform(5, 9)
        cx, cy = 64 + rng.uniform(-16, 16) * (col % 2), 64 + rng.uniform(-6, 6)
        ux, uy, vx, vy = math.cos(a), math.sin(a), -math.sin(a), math.cos(a)
        P = lambda s, t: (cx + ux * l * s + vx * w * t, cy + uy * l * s + vy * w * t)
        facet(d, [P(-1, .1), P(-.55, 1), P(.3, .9), P(1, .35), P(.72, .1), P(.95, -.3), P(.2, -1), P(-.7, -.8)], 205)
        facet(d, [P(-1, .1), P(-.7, -.8), P(.2, -1), P(.95, -.3), P(.1, -.25)], 150)
        for k in range(5):
            t = rng.uniform(-.6, .7)
            d.line([tuple(v * UP for v in P(-.6, t)), tuple(v * UP for v in P(.6, t * .8))], fill=(128, 128, 128, 255), width=UP)
    put(img, 5, col)


def ice(col):
    img = blank(); d = ImageDraw.Draw(img)
    for _ in range([1, 1, 2, 3][col]):
        r = [46, 42, 30, 24][col]; cx, cy = (64, 64) if col < 2 else (rng.uniform(40, 88), rng.uniform(40, 88))
        ang = np.sort(rng.random(5) * 2 * math.pi)
        rim = [(cx + math.cos(a) * r * rng.uniform(.6, 1), cy + math.sin(a) * r * rng.uniform(.55, 1)) for a in ang]
        core = (cx + rng.uniform(-.25, .25) * r, cy + rng.uniform(-.25, .25) * r)
        for i in range(5):
            facet(d, [rim[i], rim[(i + 1) % 5], core], int([255, 200, 232, 170, 218][i]))
        for i in range(5):
            d.line([tuple(v * UP for v in rim[i]), tuple(v * UP for v in core)], fill=(255, 255, 255, 255), width=UP + 1)
    put(img, 6, col)


def chip(col):
    img = blank(); d = ImageDraw.Draw(img)
    for _ in range([1, 2, 3, 5][col]):
        r = [34, 24, 19, 14][col]; cx, cy = (64, 64) if col == 0 else (rng.uniform(32, 96), rng.uniform(32, 96))
        n = int(rng.integers(5, 8)); ang = np.linspace(0, 2 * math.pi, n, endpoint=False) + rng.uniform(-.25, .25, n)
        rim = [(cx + math.cos(a) * r * rng.uniform(.6, 1), cy + math.sin(a) * r * rng.uniform(.6, 1)) for a in ang]
        facet(d, rim, 150)
        facet(d, [(x * .7 + (cx - r * .1) * .3, y * .7 + (cy - r * .22) * .3) for x, y in rim], 222)
    put(img, 7, col)


for c in range(4): snow(c); splinter(c); ice(c); chip(c)
out.save(FILE)
