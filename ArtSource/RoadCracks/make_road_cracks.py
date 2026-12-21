# stylized cracks for the race asphalt (CarParty/Race Asphalt, _CrackMap): one tile of road, `SIZE` metres square,
# laid on the track's own UVs (u across, v along the road), so the long fissures follow the spline.
# R: tone (0.5 keeps the asphalt), G: height (1 the road's face, lower in a crack, the shader bends the normal by it),
# B: smoothness shift (0.5 none; tar sealant glossier, the broken edges rougher), A: crack (1 in a crack: water lies there when wet)
# per docs/ART_DIRECTION.md "Yüzey detayı": few, bold, real-sized cracks with rounded shoulders, in the asphalt's own tone;
# long ones where a road splits along its lanes, a few across, one patch of fatigue cells, two sealed with tar
# usage: python make_road_cracks.py <out png>
import sys

import numpy as np
from PIL import Image

N = 2048
SIZE = 12.0  # metres the tile covers (the material's _CrackSize must match)
PX = SIZE / N  # metres a pixel
v, u = np.mgrid[0:N, 0:N] / N  # u across (x), v along (y), 0..1


def noise(scale, seed):
    # tiling noise: white noise filtered in the frequency domain; scale in cycles per tile
    r = np.random.default_rng(seed)
    f = np.fft.fft2(r.standard_normal((N, N)))
    ky = np.fft.fftfreq(N)[:, None] * N
    kx = np.fft.fftfreq(N)[None, :] * N
    band = np.exp(-((np.sqrt(kx * kx + ky * ky) / scale) ** 2))
    n = np.real(np.fft.ifft2(f * band))
    return n / (np.abs(n).max() + 1e-9)


def wave(t, seed, amp, harmonics=(1, 2, 3)):
    # a periodic wander (tiles), integer harmonics so it repeats with the tile
    r = np.random.default_rng(seed)
    out = np.zeros_like(t)
    a = amp
    for k in harmonics:
        out += a * np.sin(2 * np.pi * (k * t + r.random()))
        a *= 0.55
    return out


def wrap(a):
    return (a + 0.5) % 1.0 - 0.5


def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def line(across, along, at, seed, amp, keep, width):
    # one wandering crack running along `along` (0..1), centred at `at` across: distance in metres and its width here
    centre = at + wave(along, seed, amp)
    slope = np.gradient(wave(np.linspace(0, 1, N, endpoint=False), seed, amp)) * N
    slope = np.interp(along, np.linspace(0, 1, N, endpoint=False), slope)
    d = np.abs(wrap(across - centre)) / np.sqrt(1 + slope * slope) * SIZE
    # where it is open: a periodic noise along it, tapering to nothing at both ends
    r = np.random.default_rng(seed + 99)
    s = np.zeros_like(along)
    for k in (1, 2):
        s += np.sin(2 * np.pi * (k * along + r.random())) / k
    open_ = smooth(keep - 0.25, keep + 0.25, s)
    w = width * open_ * (0.8 + 0.2 * np.sin(2 * np.pi * (5 * along + r.random())))
    return d, w


def voronoi_edges(cells, seed):
    # distance (metres) to the nearest edge of a jittered grid of cells (tiles), wrapping
    r = np.random.default_rng(seed)
    jitter = r.random((cells, cells, 2)) * 0.8 + 0.1
    gx, gy = u * cells, v * cells
    ix, iy = np.floor(gx).astype(int), np.floor(gy).astype(int)
    best = np.full((N, N), 9.0)
    second = np.full((N, N), 9.0)
    for oy in (-1, 0, 1):
        for ox in (-1, 0, 1):
            cx, cy = ix + ox, iy + oy
            j = jitter[cy % cells, cx % cells]
            dx = cx + j[..., 0] - gx
            dy = cy + j[..., 1] - gy
            d = np.sqrt(dx * dx + dy * dy)
            closer = d < best
            second = np.where(closer, best, np.minimum(second, d))
            best = np.minimum(best, d)
    return (second - best) * 0.5 * SIZE / cells


def profile(d, w, shoulder):
    # height across a crack: 0 at the bottom, rounded shoulder up to the face (1)
    inside = smooth(0.0, 1.0, (d - w * 0.5) / shoulder + 0.5)
    depth = np.clip(w / 0.03, 0.0, 1.0)  # a hairline is shallow, a wide fissure deep
    return 1.0 - depth * (1.0 - inside), (1.0 - inside) * np.clip(w / 0.004, 0.0, 1.0)


height = np.ones((N, N))
crack = np.zeros((N, N))
seal = np.zeros((N, N))
edge = np.zeros((N, N))


def add(d, w, shoulder=0.006):
    global height, crack, edge
    h, c = profile(d, w, shoulder)
    height = np.minimum(height, h)
    crack = np.maximum(crack, c)
    # the broken edge either side: a little paler and rougher, a hand's width
    edge = np.maximum(edge, smooth(0.08, 0.0, d - w * 0.5) * np.clip(w / 0.02, 0.0, 1.0))


# long fissures along the road (lane joints that opened), wide and few
add(*line(u, v, 0.18, 11, 0.02, -0.6, 0.04))
add(*line(u, v, 0.63, 23, 0.025, -0.2, 0.032))
# across: a few, shorter
add(*line(v, u, 0.41, 37, 0.015, 0.4, 0.02))
add(*line(v, u, 0.88, 41, 0.02, 0.7, 0.014))
# hairline branches off the fissures
add(*line(u, v, 0.27, 53, 0.06, 0.9, 0.007), shoulder=0.003)
add(*line(v, u, 0.12, 61, 0.05, 1.0, 0.006), shoulder=0.003)

# one patch of fatigue cells (alligator cracking), 30-40 cm cells, fading out at its rim
patch = smooth(0.55, 0.75, noise(2.0, 7) * 0.25 + 0.5 + 0.22 * np.cos(2 * np.pi * (u - 0.8)) + 0.22 * np.cos(2 * np.pi * (v - 0.3)))
cells_d = voronoi_edges(32, 5)
add(cells_d, 0.013 * patch * (0.7 + 0.3 * (noise(30, 9) * 0.5 + 0.5)), shoulder=0.004)

# two cracks sealed with tar: a dark, wide, slightly glossy band laid over a crack, flush with the road
for at, seed, keep in ((0.45, 71, -0.3), (0.05, 83, 0.4)):
    d, w = line(u, v, at, seed, 0.02, keep, 0.11)
    band = smooth(0.006, -0.006, d - w * 0.5) * np.clip(w / 0.02, 0.0, 1.0)
    seal = np.maximum(seal, band)
height = np.maximum(height, seal * 0.97)  # the tar fills the crack under it
crack *= 1.0 - seal

grain = noise(180, 3) * 0.5 + 0.5
tone = 0.5 - 0.30 * crack + 0.06 * edge * (1.0 - crack) - 0.16 * seal + 0.03 * (grain - 0.5) * seal
smoothness = 0.5 - 0.12 * edge * (1.0 - seal) - 0.15 * crack + 0.22 * seal

rgba = np.stack([tone, height, smoothness, crack], axis=-1)
Image.fromarray((np.clip(rgba, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(sys.argv[1])
print("ok", sys.argv[1], "crack px", int((crack > 0.5).sum()), "seal px", int((seal > 0.5).sum()))
