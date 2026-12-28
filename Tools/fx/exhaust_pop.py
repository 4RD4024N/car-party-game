"""The exhaust bang's flipbook: a small gas simulation of one burst out of a pipe, seen from the side and from behind.
Usage: python Tools/fx/exhaust_pop.py Assets/_Game/Resources/Fx/T_ExhaustPop.png [preview.png]
Data, not colour (CarParty/Fx Exhaust Pop paints it): R how much light, G how hot, B the same as R for a second burst from behind.
1024x1024, frame 0 top-left: rows 0-3 (of 128 px) 16 frames from the side, 256x128, gas going right from the left edge's middle;
rows 4-7 16 frames from behind, 256x256 squeezed to 256x128."""
import sys
import numpy as np
from scipy.fft import rfftn, irfftn, fftfreq, rfftfreq
from scipy.ndimage import map_coordinates, gaussian_filter, zoom
from PIL import Image

NX, NY = 144, 72          # cells along the pipe and across it (a domain 2 : 1 : 1)
FRAMES, STEPS = 16, 4     # steps of the simulation per frame
CELL = 1.0 / NY
MARGIN = 0.17             # of the domain's width, left out of the picture on each side


def simulate(seed):
    rng = np.random.default_rng(seed)
    shape = (NX, NY, NY)
    grid = np.indices(shape, dtype=np.float32)
    x, y, z = grid[0] * CELL, (grid[1] + 0.5) * CELL - 0.5, (grid[2] + 0.5) * CELL - 0.5
    r = np.hypot(y, z)
    v = [np.zeros(shape, np.float32) for _ in range(3)]
    fuel, heat = np.zeros(shape, np.float32), np.zeros(shape, np.float32)
    k = [2 * np.pi * fftfreq(NX, CELL)[:, None, None], 2 * np.pi * fftfreq(NY, CELL)[None, :, None], 2 * np.pi * rfftfreq(NY, CELL)[None, None, :]]
    k2 = sum(a * a for a in k)
    k2[0, 0, 0] = 1
    # the finest ripples are the grid's own, not the gas's
    calm = np.exp(-(np.sqrt(k2) / (0.42 * np.pi / CELL)) ** 6)
    # still air is never quite still: this is what tears the flame
    for a in range(3):
        for wide, hard in ((4.5, 3.0), (2.2, 2.2)):
            n = gaussian_filter(rng.standard_normal(shape).astype(np.float32), wide)
            v[a] += n / n.std() * hard
    # the way ahead is already moving: a burst into dead air rolls up into a mushroom
    v[0] += 30 * np.exp(-(r / (0.07 + 0.09 * x)) ** 2) * np.exp(-x * 1.1)
    dt = 0.0056
    nozzle = np.clip((0.062 - r) / 0.02, 0, 1) * (x < 0.05)
    swirl = rng.uniform(-1, 1, 6)
    out = []
    for step in range(FRAMES * STEPS):
        t = step / (FRAMES * STEPS)
        # a hard spit that stutters and stops
        push = np.exp(-(t / 0.27) ** 4) * (0.75 + 0.25 * np.cos(t * 55))
        if push > 0.02:
            wob = 1 + 0.22 * np.sin(step * 1.1 + swirl[0] * 6)
            v[0] += nozzle * (46 * push * wob - v[0]) * min(1.0, push * 1.5)
            v[1] += nozzle * (3.2 * np.sin(step * 0.45 + swirl[2] * 6)) * push
            v[2] += nozzle * (3.2 * np.cos(step * 0.6 + swirl[4] * 6)) * push
            fuel = np.maximum(fuel, nozzle * push)
            heat = np.maximum(heat, nozzle * push)
        # curls the grid would smear out, put back
        w = [np.gradient(v[2], axis=1) - np.gradient(v[1], axis=2), np.gradient(v[0], axis=2) - np.gradient(v[2], axis=0),
             np.gradient(v[1], axis=0) - np.gradient(v[0], axis=1)]
        mag = np.sqrt(sum(a * a for a in w))
        g = np.gradient(mag)
        gl = np.sqrt(sum(a * a for a in g)) + 1e-4
        g = [a / gl for a in g]
        hot = np.clip(heat * 4, 0, 1)
        v[0] += dt * 14 * hot * (g[1] * w[2] - g[2] * w[1])
        v[1] += dt * 14 * hot * (g[2] * w[0] - g[0] * w[2])
        v[2] += dt * 14 * hot * (g[0] * w[1] - g[1] * w[0])
        # no drift of the whole
        v[1] -= (v[1] * hot).sum() / (hot.sum() + 1) * hot * 0.5
        v[2] -= (v[2] * hot).sum() / (hot.sum() + 1) * hot * 0.5
        # burning gas swells
        burn = fuel * np.clip(heat * 2, 0, 1)
        swell = burn * 16
        vh = [rfftn(a, workers=-1) for a in v]
        div = sum(1j * k[a] * vh[a] for a in range(3)) - rfftn(swell, workers=-1)
        div[0, 0, 0] = 0
        p = -div / k2
        v = [irfftn((vh[a] - 1j * k[a] * p) * calm, s=shape, workers=-1).astype(np.float32) for a in range(3)]
        # carried along
        back = [np.clip(grid[a] - v[a] * dt / CELL, 0, shape[a] - 1) for a in range(3)]
        edge = np.clip((NX - 1 - grid[0]) / 10, 0, 1) * np.clip((0.5 - np.maximum(abs(y), abs(z))) / 0.06, 0, 1)
        v = [map_coordinates(a, back, order=1) * (0.99 * edge) for a in v]
        fuel = map_coordinates(fuel, back, order=1) * edge
        heat = map_coordinates(heat, back, order=1) * edge
        heat = np.clip(heat + burn * dt * 14, 0, 1.3)
        fuel *= np.exp(-dt * 5)
        # hot gas loses its light fast, the wisps last a little
        heat = np.maximum(heat - dt * (0.7 + 2.0 * heat ** 3) * (0.5 + 1.9 * t), 0)
        if step % STEPS == STEPS - 1:
            out.append(gaussian_filter(heat, 0.8))
    return out


def light(heat, axis):
    """what an eye along this axis sees: summed light, and the heat it comes from"""
    m = int(NY * MARGIN)
    heat = heat[:int(NY * (1 - 2 * MARGIN) * 2), m:-m, m:-m]
    glow = np.clip(heat - 0.1, 0, None) ** 1.7
    total = glow.sum(axis) * CELL
    mean = (glow * heat).sum(axis) * CELL / (total + 1e-5)
    return total, mean


def fit(img, size, crop=None):
    out = zoom(img, (size[0] / img.shape[0], size[1] / img.shape[1]), order=3)
    return np.clip(out, 0, None)


def fade(h, w, left):
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    v = np.clip((1 - np.abs((yy + 0.5) / h * 2 - 1)) / 0.1, 0, 1)
    u = (xx + 0.5) / w
    return v * np.clip((1 - u) / (0.22 if left else 0.08), 0, 1) * (np.clip((u - 0.008) / 0.012, 0, 1) if left else np.clip(u / 0.05, 0, 1))


a, b = simulate(5), simulate(21)
sheet = np.zeros((1024, 1024, 3), np.float32)
side, rear, rear2 = [], [], []
for heat, other in zip(a, b):
    s, sm = light(heat, 2)                     # x, y
    side.append((s.T[::-1], sm.T[::-1]))
    q, qm = light(heat, 0)                     # y, z
    rear.append((q[::-1], qm[::-1]))
    q, _ = light(other, 0)
    rear2.append((q[::-1], None))
top = np.percentile(np.concatenate([s.ravel() for s, _ in side[1:6]]), 99.7)
rtop = np.percentile(np.concatenate([s.ravel() for s, _ in rear[1:6]]), 99.5)
tone = lambda v, m: 1 - np.exp(-2.2 * v / m)
for i in range(FRAMES):
    r, c = divmod(i, 4)
    cell = (slice(r * 128, r * 128 + 128), slice(c * 256, c * 256 + 256))
    f = fade(128, 256, True)
    sheet[cell + (0,)] = tone(fit(side[i][0], (128, 256)), top) * f
    sheet[cell + (1,)] = np.clip(fit(side[i][1], (128, 256)), 0, 1)
    cell = (slice(512 + r * 128, 512 + r * 128 + 128), slice(c * 256, c * 256 + 256))
    f = fade(128, 256, False)
    sheet[cell + (0,)] = tone(fit(rear[i][0], (128, 256)), rtop) * f
    sheet[cell + (1,)] = np.clip(fit(rear[i][1], (128, 256)), 0, 1)
    sheet[cell + (2,)] = tone(fit(rear2[i][0], (128, 256)), rtop) * f
Image.fromarray((np.clip(sheet, 0, 1) * 255 + 0.5).astype(np.uint8)).save(sys.argv[1])

if len(sys.argv) > 2:
    R, G = sheet[..., 0:1], sheet[..., 1:2]
    ramp = lambda h: np.stack([np.interp(h, [0, .3, .6, 1], [.5, 1.6, 2.2, 2.6]), np.interp(h, [0, .3, .6, 1], [.03, .3, .95, 2.0]),
                               np.interp(h, [0, .3, .6, 1], [.01, .03, .2, 1.3])], -1)
    pic = R * ramp(np.clip(G[..., 0], 0, 1))
    Image.fromarray((np.clip(pic / (1 + pic * 0.35), 0, 1) ** (1 / 2.2) * 255).astype(np.uint8)).save(sys.argv[2])
