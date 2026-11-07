# -*- coding: utf-8 -*-
# SAYI KAPMACA "Bataklik Nilüferleri": the fixed raft layout (docs/MapPlan.md 3.9.2). Works out and checks the table
# that NumberFloorMode.Arena.NumberBayou.cs holds, so the 100 rafts stand in the same place on every machine.
# Usage: python ArtSource/Maps/_build/NumberBayouLayout.py     (no Blender needed; prints the checks and the C# table)
# Each raft: offset from its grid point (within +-0.8 m), size (85-110 % of the 5 m cell), yaw off its quarter turn.
# Holds for all of them: no two rafts overlap (they bob apart, their tops would fight), the gap to each grid neighbour
# is at most 1.4 m and leaves a wide overlap to cross by, and no raft reaches past the floor's square (+-25 m).
import math, random

N, PITCH, HALF = 10, 5.0, 25.0
JIT, S0, S1, YAW = 0.8, 4.25, 5.5, 3.0
CLEAR, MAXGAP, MINSPAN, RIM = 0.06, 1.4, 3.0, 0.03
rng = random.Random(4117)


def grid(i):
    return (i % N + 0.5) * PITCH - HALF, (i // N + 0.5) * PITCH - HALF


def outer(c):  # half width of the turned raft's bounding square
    a = math.radians(abs(c[3]))
    return c[2] / 2 * (math.cos(a) + math.sin(a))


def inner(c):  # half width of the square sure to be inside the turned raft
    a = math.radians(abs(c[3]))
    return c[2] / 2 * (math.cos(a) - math.sin(a))


def centre(i, c):
    gx, gz = grid(i)
    return gx + c[0], gz + c[1]


NEAR = {}
for i in range(N * N):
    xi, zi = i % N, i // N
    NEAR[i] = [zz * N + xx for zz in range(max(0, zi - 2), min(N, zi + 3)) for xx in range(max(0, xi - 2), min(N, xi + 3))
               if zz * N + xx != i]


def ok(i, c, cells, CLEAR=CLEAR, MAXGAP=MAXGAP, MINSPAN=MINSPAN, RIM=RIM):
    px, pz = centre(i, c)
    r = outer(c)
    if abs(px) + r > HALF - RIM or abs(pz) + r > HALF - RIM:
        return False
    for j in NEAR[i]:
        o = cells[j]
        qx, qz = centre(j, o)
        if max(abs(px - qx), abs(pz - qz)) - r - outer(o) < CLEAR:
            return False
        same_row, same_col = j // N == i // N and abs(j - i) == 1, j % N == i % N and abs(j - i) == N
        if same_row or same_col:
            along = abs(px - qx) if same_row else abs(pz - qz)
            across = abs(pz - qz) if same_row else abs(px - qx)
            if along - inner(c) - inner(o) > MAXGAP:
                return False
            if inner(c) + inner(o) - across < MINSPAN:
                return False
    return True


# A start that holds (small, square on the grid), then a walk towards a target of its own for each raft.
cells = [[0.0, 0.0, 4.5, 0.0] for _ in range(N * N)]
assert all(ok(i, cells[i], cells) for i in range(N * N))
# Mostly small rafts, one in seven a big one: the small ones leave the room the offsets need.
target = [[rng.choice((-1, 1)) * rng.uniform(0.35, JIT), rng.choice((-1, 1)) * rng.uniform(0.35, JIT),
           rng.uniform(5.05, S1) if rng.random() < 0.14 else rng.uniform(S0, 4.6), rng.uniform(-YAW, YAW)] for _ in range(N * N)]


def cost(i, c):
    t = target[i]
    return (c[0] - t[0]) ** 2 + (c[1] - t[1]) ** 2 + (1.0 if t[2] < 5 else 2.5) * (c[2] - t[2]) ** 2 + 0.05 * (c[3] - t[3]) ** 2


for step in range(600000):
    i = rng.randrange(N * N)
    c = cells[i]
    d = 0.25 * (1 - step / 600000) + 0.02
    n = [min(JIT, max(-JIT, c[0] + rng.uniform(-d, d))), min(JIT, max(-JIT, c[1] + rng.uniform(-d, d))),
         min(S1, max(S0, c[2] + rng.uniform(-d, d))), min(YAW, max(-YAW, c[3] + rng.uniform(-d * 4, d * 4)))]
    if cost(i, n) < cost(i, c) and ok(i, n, cells, CLEAR + 0.02, MAXGAP - 0.03, MINSPAN + 0.05, RIM + 0.01):
        cells[i] = n

# Into whole centimetres and tenths of a degree (the table), then every check again on what the table says.
table = [(round(c[0] * 100), round(c[1] * 100), round(c[2] * 100), round(c[3] * 10)) for c in cells]
back = [[t[0] / 100, t[1] / 100, t[2] / 100, t[3] / 10] for t in table]
bad = [i for i in range(N * N) if not ok(i, back[i], back)]
gaps = []
clear = 9.0
for i in range(N * N):
    for j in NEAR[i]:
        if j < i:
            continue
        a, b = centre(i, back[i]), centre(j, back[j])
        clear = min(clear, max(abs(a[0] - b[0]), abs(a[1] - b[1])) - outer(back[i]) - outer(back[j]))
        if j // N == i // N and j - i == 1:
            gaps.append(abs(a[0] - b[0]) - inner(back[i]) - inner(back[j]))
        if j - i == N:
            gaps.append(abs(a[1] - b[1]) - inner(back[i]) - inner(back[j]))
sizes = [t[2] / 100 for t in table]
print("bad", bad, "| gap min/mean/max %.2f %.2f %.2f" % (min(gaps), sum(gaps) / len(gaps), max(gaps)), "| over 1 m:", sum(g > 1 for g in gaps), "of", len(gaps),
      "| clearance %.3f" % clear)
print("size min/mean/max %.2f %.2f %.2f" % (min(sizes), sum(sizes) / len(sizes), max(sizes)),
      "| |offset| mean %.2f max %.2f" % (sum(abs(t[0]) + abs(t[1]) for t in table) / 200 / 100, max(max(abs(t[0]), abs(t[1])) for t in table) / 100),
      "| reach %.2f" % max(max(abs(centre(i, back[i])[0]), abs(centre(i, back[i])[1])) + outer(back[i]) for i in range(N * N)))
for z in range(N):
    print("            " + " ".join("%d,%d,%d,%d," % table[z * N + x] for x in range(N)))
