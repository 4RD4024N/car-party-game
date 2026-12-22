"""Draws the cars' tyre textures (CarParty/Car Tyre): a tread and a sidewall for each kind.

  python ArtSource/Tyres/gen_tyres.py            writes Assets/_Game/Resources/Tyres/{Tread,Wall}_<kind>.png

The shader wraps them round the axle, so no model needs UVs for them. Tread: u round the tyre (one of REPEATS tiles, see
CarVisuals.Tyres.cs), v from the inner to the outer edge. Wall: u round the tyre (a quarter), v from the bead to the tread.
Channels, all linear: R, G the relief's slope along u and v (0.5 flat), B brightness / 2, A height (1 the rubber's face,
0 the bottom of a groove: mud settles there). No lettering on purpose. Everything tiles in u.
The main grooves stand where the car models have theirs cut (carwheels.tyre_profile): three at 0 and +-0.38, four at
+-0.15 and +-0.46 of the half width.
"""
import os
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "_Game", "Resources", "Tyres")
SS = 2                                      # drawn at twice the size


def grid(w, h):
    u = (np.arange(w * SS) + 0.5) / (w * SS)
    v = (np.arange(h * SS) + 0.5) / (h * SS)
    return np.meshgrid(u, v)


def line(d, half, soft):
    """1 on a line, d the distance from its middle."""
    return np.clip((half + soft - np.abs(d)) / (2 * soft), 0, 1)


def wrap(d, period):
    return (d + period / 2) % period - period / 2


def noise(shape, sigma, seed):
    n = gaussian_filter(np.random.default_rng(seed).standard_normal(shape), sigma, mode=("nearest", "wrap"))
    return n / (np.abs(n).max() + 1e-9)


def save(name, height, bright, metres, depth, blur=1.0):
    """height 0..1, metres (across u, across v) of the whole picture, depth of a full groove in metres."""
    height = gaussian_filter(height, blur * SS, mode=("nearest", "wrap"))
    H, W = height.shape
    du = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * depth / (2 * metres[0] / W)
    dv = np.gradient(height, axis=0) * depth / (metres[1] / H)
    k = 1.0 / 2.0                           # a slope of 2 fills the channel
    img = np.stack([0.5 - 0.5 * np.clip(du * k, -1, 1), 0.5 - 0.5 * np.clip(dv * k, -1, 1), np.clip(bright / 2, 0, 1), np.clip(height, 0, 1)], -1)
    img = img.reshape(H // SS, SS, W // SS, SS, 4).mean((1, 3))
    img = img[::-1]                         # v runs up in the game
    Image.fromarray((img * 255 + 0.5).astype(np.uint8)).save(os.path.join(OUT, name + ".png"), optimize=True)
    print(name, img.shape)


def shade(height, seed, worn=0.10):
    """Brightness from the relief: grooves dark, faces dusty, their edges rubbed paler."""
    edge = np.clip(gaussian_filter(1 - height, 5 * SS, mode=("nearest", "wrap")) * 2, 0, 1) * height
    mottled = 0.6 * noise(height.shape, 14 * SS, seed) + 0.4 * noise(height.shape, 2 * SS, seed + 1)
    return np.where(height > 0.5, 1, 1) * (0.30 + height * 0.95) * (1 + worn * mottled) + 0.38 * edge


TW, TH = 512, 512
T_SIZE = (0.296, 0.23)


def tread(name, cut, seed, worn=0.10, depth=0.006):
    h = 1 - np.clip(cut, 0, 1)
    save("Tread_" + name, h, shade(h, seed, worn), T_SIZE, depth)


def treads():
    u, v = grid(TW, TH)
    x = v * 2 - 1
    ax = np.abs(x)
    s = 0.006

    def cuts(at, half):
        return np.max([line(x - a, half, s) for a in at], 0)

    # road: a summer tyre, arrows sweeping back from the middle
    p = 1 / 4
    main = cuts((-0.38, 0.0, 0.38), 0.034)
    sweep = 0.34 * ax ** 0.8
    wide = line(wrap(u - sweep, p), 0.017 + 0.010 * ax, s * 0.6) * (ax > 0.10)
    thin = line(wrap(u - sweep - p / 2, p), 0.006, s * 0.5) * (ax > 0.46) * 0.75
    sipe = line(wrap(u - sweep - p / 2, p), 0.005, s * 0.5) * (ax > 0.06) * (ax < 0.26) * 0.7
    tread("road", np.max([main, wide, thin, sipe], 0), 1)

    # sport: four grooves, big calm shoulders, slanted slots
    p = 1 / 3
    main = cuts((-0.46, -0.15, 0.15, 0.46), 0.038)
    slot = line(wrap(u - 0.32 * x, p), 0.013, s * 0.6) * (ax > 0.19) * (ax < 0.40)
    outer = line(wrap(u - 0.14 * ax - 0.08, p), 0.013, s * 0.6) * (ax > 0.62)
    hook = line(wrap(u - 0.30 - 0.9 * (ax - 0.46), p), 0.008, s * 0.6) * (ax > 0.50) * (ax < 0.68) * 0.8
    rib = line(ax - 0.80, 0.008, s) * 0.5
    tread("sport", np.max([main, slot, outer, hook, rib], 0), 11, 0.08)

    # touring: four straight grooves, rows of blocks with fine cuts
    p = 1 / 6
    main = cuts((-0.46, -0.15, 0.15, 0.46), 0.030)
    row = np.digitize(x, (-0.46, -0.15, 0.15, 0.46))
    lean = np.choose(row, (0.10, 0.25, -0.25, 0.25, -0.10)) * (x - np.choose(row, (-0.73, -0.30, 0.0, 0.30, 0.73)))
    off = np.choose(row, (0.0, 0.5, 0.0, 0.5, 0.0)) * p
    block = line(wrap(u - lean - off, p), 0.010, s * 0.6) * (ax > 0.17)
    zig = 0.010 * (np.abs((x * 14) % 2 - 1) * 2 - 1)
    fine = line(wrap(u - lean - off - p / 2 - zig, p), 0.0035, s * 0.45) * 0.65
    tread("touring", np.max([main, block, fine], 0), 21)

    # classic: ribs with zigzag edges, as on the cars of the sixties and seventies
    p = 1 / 10
    zig = 0.030 * (np.abs(((u / p) % 1) * 2 - 1) * 2 - 1)
    main = np.max([line(x - a - zig * (1 if a >= 0 else -1), 0.030, s) for a in (-0.38, 0.0, 0.38)], 0)
    fine = np.max([line(x - a - zig, 0.012, s) * 0.8 for a in (-0.20, 0.20)], 0)
    nick = line(wrap(u, p), 0.007, s * 0.6) * (ax > 0.60)
    tread("classic", np.max([main, fine, nick], 0), 31)

    # terrain: chunky lugs, staggered side to side
    p = 1 / 2
    q = 0.0 + (x > 0) * p / 2
    sweep = 0.10 * ax
    row = np.digitize(ax, (0.22, 0.62))
    centre = np.max([line(wrap(u - 0.55 * x, p), 0.040, s), line(ax - 0.235 - 0.030 * np.sign(wrap(u - q, p)), 0.045, s)], 0)
    middle = np.max([line(wrap(u - q - sweep - 0.12, p), 0.052, s), line(ax - 0.62 - 0.035 * np.sign(wrap(u - q - 0.2, p)), 0.042, s)], 0)
    side = line(wrap(u - q, p), 0.060, s)
    side = np.maximum(side, line(wrap(u - q - p / 2, p), 0.022, s) * (ax > 0.80))
    cut = np.where(row == 0, centre, np.where(row == 1, middle, np.maximum(side, middle * (ax < 0.68))))
    slit = line(wrap(u - q - sweep - 0.12 - p / 2, p), 0.007, s * 0.6) * (ax > 0.30) * (ax < 0.55) * 0.6
    tread("terrain", np.maximum(cut, slit), 41, 0.14, 0.010)

    # slick: no pattern, the rubber torn into fine waves by the corners, two rows of wear holes
    wave = noise(u.shape, (3 * SS, 16 * SS), 51)
    grain = noise(u.shape, 1.6 * SS, 52)
    hole = np.max([line(np.hypot(wrap(u - a, 0.5) * T_SIZE[0], (x - b) * T_SIZE[1] / 2), 0.0022, 0.0006)
                   for a, b in ((0.1, -0.5), (0.35, 0.0), (0.1, 0.5))], 0)
    h = np.clip(0.88 + 0.10 * wave + 0.05 * grain, 0, 1) * (1 - hole)
    save("Tread_slick", h, (0.95 + 0.16 * wave + 0.08 * grain) * (1 - 0.6 * hole), T_SIZE, 0.005)


WW, WH = 1024, 256
W_SIZE = (0.44, 0.11)


def wall(name, relief, seed, tint=None, depth=0.0042):
    """relief: metres-free height around 0.5; tint: extra brightness."""
    h = np.clip(relief, 0, 1)
    low = np.clip(gaussian_filter(h, 4 * SS, mode=("nearest", "wrap")) - h, 0, 1)
    b = 0.86 + 1.0 * (h - 0.5) - 1.6 * low + 0.07 * noise(h.shape, 18 * SS, seed) + 0.03 * noise(h.shape, 1.5 * SS, seed + 1)
    save("Wall_" + name, h, b if tint is None else b + tint, W_SIZE, depth, 0.8)


def walls():
    u, v = grid(WW, WH)
    s = 0.008

    def band(a, b, soft=s):
        return np.clip((v - a) / soft + 0.5, 0, 1) * np.clip((b - v) / soft + 0.5, 0, 1)

    def ribs(a, b, n):
        return band(a, b) * (0.5 + 0.5 * np.sin((v - a) / (b - a) * n * 2 * np.pi - np.pi / 2))

    def arc(a, b, soft=0.004):
        return np.clip((u - a) / soft + 0.5, 0, 1) * np.clip((b - u) / soft + 0.5, 0, 1)

    # the bead's guard ring and the fine rings over it are on all of them
    base = 0.45 + 0.35 * band(0.06, 0.15, 0.03) + 0.16 * ribs(0.17, 0.26, 3)

    # road: knurled fields between plain ones, short lugs under the tread
    knurl = 0.5 + 0.5 * np.sin(2 * np.pi * u * 96)
    field = band(0.36, 0.66) * arc(0.06, 0.60)
    r = base + field * (0.10 + 0.26 * knurl) + 0.28 * (band(0.33, 0.36) + band(0.66, 0.69)) * arc(0.055, 0.605)
    r += 0.16 * ribs(0.36, 0.66, 5) * arc(0.70, 0.96)
    lug = line(wrap(u, 1 / 7), 0.012, 0.004)
    r += band(0.80, 1.1) * (0.24 - 0.42 * lug)
    wall("road", r, 61)

    # sport: a low wall, long slanted knurl that thins out, a rim guard
    slant = 0.5 + 0.5 * np.sin(2 * np.pi * (u * 72 + v * 7))
    fade = np.clip(1.15 - u * 1.3, 0, 1) * arc(0.04, 0.90)
    r = base + 0.20 * band(0.02, 0.13, 0.02) + band(0.32, 0.72) * fade * (0.08 + 0.30 * slant) + 0.30 * band(0.735, 0.76)
    r += 0.12 * band(0.83, 1.1)
    wall("sport", r, 71)

    # classic: plain rings and a ribbed belt
    pleat = 0.5 + 0.5 * np.sin(2 * np.pi * u * 60)
    r = base + 0.22 * ribs(0.33, 0.46, 3) + 0.10 * band(0.47, 0.68, 0.03) + 0.24 * (band(0.70, 0.72) + band(0.80, 0.82)) + band(0.725, 0.795) * 0.26 * pleat
    r += 0.10 * band(0.86, 1.1)
    wall("classic", r, 81)

    # terrain: the shoulder blocks (carwheels.py) reaching down the wall, their slit with them
    n = 1 / 5
    lug = line(wrap(u - n / 2, n), 0.38 * n, 0.005) * band(0.68, 1.1, 0.02) * (1 - line(wrap(u - n / 2, n), 0.009, 0.004) * band(0.80, 1.1, 0.02))
    r = base * 0.8 + 0.55 * lug + 0.22 * band(0.34, 0.37) + 0.22 * band(0.50, 0.53) + 0.20 * band(0.38, 0.49) * knurl
    wall("terrain", r, 91, 0.10 * lug, 0.006)


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    treads()
    walls()
