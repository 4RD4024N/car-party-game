"""Draws the wall scuff strip (Impact.ScuffDecals): 4 rows, each a 4 m stroke that tiles end to end (u along the
scrape, v across it). Channels are data, not colour: R how much paint is rubbed on, G scratch and grit, A coverage.
The game tints it per car paint. Usage: scuff_strokes.py out.png [preview.png]"""
import sys
import numpy as np
from PIL import Image

W, H, ROWS = 1024, 64, 4
rng = np.random.default_rng(41)
u = (np.arange(W) + 0.5) / W
v = (np.arange(H) + 0.5) / H
U, V = np.meshgrid(u, v)


def periodic(k_max, falloff=1.0):
    """A smooth random curve along u in -1..1 that repeats exactly every strip (sum of whole-number sines)."""
    out = np.zeros(W)
    for k in range(1, k_max + 1):
        out += rng.normal() / k ** falloff * np.sin(2 * np.pi * k * u + rng.uniform(0, 2 * np.pi))
    return out / (np.abs(out).max() + 1e-6)


def blur_wrap(a, ru, rv):
    """Box blur, wrapping along u (so it tiles), clamped across v; three passes ~ gaussian."""
    for _ in range(3):
        if ru > 0:
            acc = np.zeros_like(a)
            for d in range(-ru, ru + 1):
                acc += np.roll(a, d, axis=1)
            a = acc / (2 * ru + 1)
        if rv > 0:
            pad = np.pad(a, ((rv, rv), (0, 0)), mode='edge')
            acc = np.zeros_like(a)
            for d in range(2 * rv + 1):
                acc += pad[d:d + H]
            a = acc / (2 * rv + 1)
    return a


def field(ru, rv):
    f = blur_wrap(rng.random((H, W)), ru, rv)
    return (f - f.min()) / (f.max() - f.min() + 1e-6)


def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)


def stroke_row(style):
    centre = 0.5 + 0.17 * periodic(10)
    # Thickness: thin to fat along the way, a fraction of the decal's width.
    fat = (periodic(8) + 1) / 2
    thick = 0.05 + (0.34 if style != 2 else 0.22) * fat ** 1.4
    # Breaks: the stroke lifts off the wall now and then.
    present = smooth(-0.8, -0.05, periodic(6)) if style != 1 else smooth(-1.0, -0.35, periodic(5))
    ragged = (field(3, 2) - 0.5) * 0.9
    d = np.abs(V - centre[None, :]) / thick[None, :] + ragged
    core = smooth(1.0, 0.25, d) * present[None, :]
    # Patchy: blotches where the paint took and holes where it didn't.
    mottle = smooth(0.3, 0.62, field(6, 3)) * 0.8 + 0.2 * smooth(0.45, 0.7, field(2, 1))
    # Dry-brush streaks along the scrape.
    streak = 0.55 + 0.45 * smooth(0.25, 0.75, field(14, 0))
    paint = np.clip(core * mottle * streak, 0, 1)

    # Rub lines: thin and broken, near the stroke.
    scratch = np.zeros((H, W))
    for _ in range(rng.integers(3, 7)):
        c = centre + rng.uniform(-0.28, 0.28) + 0.04 * periodic(14)
        w = rng.uniform(0.008, 0.022)
        on = smooth(0.1, 0.4, periodic(9))
        line = smooth(1.0, 0.0, np.abs(V - c[None, :]) / w) * on[None, :] * rng.uniform(0.5, 1.0)
        scratch = np.maximum(scratch, line)
    # Flecks of grit and paint around it.
    fleck = (field(1, 1) > 0.86) * smooth(1.8, 0.8, d) * rng.uniform(0.4, 0.7)
    scratch = np.clip(np.maximum(scratch * smooth(2.5, 1.0, d), fleck), 0, 1)

    # Faint overall: a scuff, not paint from a can.
    alpha = np.clip(np.maximum(paint * 1.5, scratch * 0.85), 0, 1) ** 0.7 * 0.92
    # Soft along the decal's long edges, so nothing is ever cut straight.
    alpha *= smooth(0.0, 0.12, V) * smooth(0.0, 0.12, 1 - V)
    return paint, scratch, alpha


def main():
    rows = [stroke_row(s) for s in range(ROWS)]
    img = np.zeros((H * ROWS, W, 4))
    for r, (p, s, a) in enumerate(rows):
        # Row 0 at the bottom of the image: Unity's uv origin is bottom-left.
        sl = slice((ROWS - 1 - r) * H, (ROWS - r) * H)
        img[sl, :, 0] = p
        img[sl, :, 1] = s
        img[sl, :, 3] = a
    Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8), 'RGBA').save(sys.argv[1])
    if len(sys.argv) > 2:
        # Preview: tinted red on a pale wall, two tiles side by side (the seam must not show).
        paint = np.array([0.85, 0.12, 0.1]) * 0.85
        scratch = np.array([0.3, 0.12, 0.1])
        wall = np.full((H * ROWS, W * 2, 3), 0.82)
        tile = np.concatenate([img, img], axis=1)
        share = tile[..., 0:1] / np.maximum(tile[..., 0:1] + tile[..., 1:2], 1e-3)
        col = scratch * (1 - share) + paint * share
        a = tile[..., 3:4]
        out = wall * (1 - a) + col * a
        Image.fromarray((out * 255).astype(np.uint8)).resize((W * 2, H * ROWS * 2), Image.BILINEAR).save(sys.argv[2])


main()
