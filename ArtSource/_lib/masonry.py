"""Laid stone as lists of faces for shape_kit.skin."""
import random
from shape_kit import UP

rng = random.Random(1)


def stones(out, o, u, v, n, cells, paints, joint, deep=.06, gap=.05, light=False):
    """blocks in the plane through o (u, v across it, n out of it): each cell a face with its edges falling back to the joint; light: a dark face behind it instead of the edges"""
    for a, b, c, d, *own in cells:
        paint = own[0] if own else rng.choice(paints)
        P = lambda s, t, k: o + u * s + v * t - n * k
        q = [P(a + gap, c + gap, 0), P(b - gap, c + gap, 0), P(b - gap, d - gap, 0), P(a + gap, d - gap, 0)]
        w = [P(a, c, deep), P(b, c, deep), P(b, d, deep), P(a, d, deep)]
        mid = P((a + b) / 2, (c + d) / 2, 1)
        out.append((q, paint, n))
        if light: out.append((w, joint, n)); continue
        out += [([q[i], q[(i + 1) % 4], w[(i + 1) % 4], w[i]], joint, n + (q[i] + q[(i + 1) % 4] - P((a + b) / 2, (c + d) / 2, 0) * 2).normalized()) for i in range(4)]


def split(a, b, size, wild=.25):
    n = max(1, round((b - a) / size)); s = (b - a) / n
    return [a] + [a + s * (i + rng.uniform(-wild, wild)) for i in range(1, n)] + [b]


def courses(a, b, rows, size):
    """rows of blocks, their joints apart from the row under them"""
    out = []
    for k, (c, d) in enumerate(rows):
        x = split(a, b, size); x = x if k % 2 else [a] + [(p + q) / 2 for p, q in zip(x, x[1:])] + [b]
        out += [(p, q, c, d) for p, q in zip(x, x[1:])]
    return out
