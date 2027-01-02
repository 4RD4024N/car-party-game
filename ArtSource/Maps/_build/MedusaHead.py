"""The gorgon's head and the people and cars she has turned to stone: shapes blended out of round masses, meshed and thinned down to what a game can
carry. Everything is in Unity's axes (x right, y up, z ahead: her face looks along +z); PartyRedLight.py sets them down.
blender -b --factory-startup --python ArtSource/Maps/_build/MedusaHead.py -- <picture.png>   draws them for a look."""
import bpy, math, os, sys
import numpy as np
from mathutils import Vector

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..'))


# --- soft shapes ------------------------------------------------------------------------------------------------------------------

def near(a, c, k):
    """Two shapes run into each other over k."""
    h = np.maximum(k - np.abs(a - c), 0) / k
    return np.minimum(a, c) - h * h * k * 0.25


def cut(a, c, k):
    """The second taken out of the first."""
    return -near(-a, c, k)


def egg(P, at, r):
    q = [(P[i] - at[i]) / r[i] for i in range(3)]
    k0 = np.sqrt(q[0] ** 2 + q[1] ** 2 + q[2] ** 2)
    k1 = np.sqrt(sum((q[i] / r[i]) ** 2 for i in range(3)))
    return k0 * (k0 - 1) / np.maximum(k1, 1e-6)


def rod(P, a, c, ra, rb=None):
    """A limb from a to c, its thickness running from ra to rb."""
    rb = ra if rb is None else rb
    d = [c[i] - a[i] for i in range(3)]
    t = np.clip(sum((P[i] - a[i]) * d[i] for i in range(3)) / max(1e-9, sum(e * e for e in d)), 0, 1)
    return np.sqrt(sum((P[i] - a[i] - d[i] * t) ** 2 for i in range(3))) - (ra + (rb - ra) * t)


def arc(P, points, r):
    """A bent limb: r one thickness or one a point."""
    r = r if isinstance(r, (list, tuple)) else [r] * len(points)
    out = None
    for a, c, ra, rb in zip(points, points[1:], r, r[1:]):
        d = rod(P, a, c, ra, rb)
        out = d if out is None else near(out, d, 0.5 * min(ra, rb))
    return out


def mesh_of(shape, lo, hi, step, faces, trim=None):
    """A shape's skin: one point in every cell it runs through, then thinned to so many triangles. Gives points and triangles seen from outside."""
    ax = [np.arange(lo[i], hi[i] + step, step) for i in range(3)]
    P = np.meshgrid(*ax, indexing='ij')
    f = shape(P).astype(np.float32)
    n = f.shape
    ins = f < 0
    corners = [(i, j, k) for i in (0, 1) for j in (0, 1) for k in (0, 1)]
    cell = lambda a, o: a[o[0]:n[0] - 1 + o[0], o[1]:n[1] - 1 + o[1], o[2]:n[2] - 1 + o[2]]
    count = sum(cell(ins, o).astype(np.int8) for o in corners)
    live = (count > 0) & (count < 8)
    index = np.full(live.shape, -1, np.int64)
    index[live] = np.arange(live.sum())
    total, hits = np.zeros((live.sum(), 3)), np.zeros(live.sum())
    for a in corners:
        for e in range(3):
            if a[e]:
                continue
            c = tuple(1 if i == e else a[i] for i in range(3))
            fa, fc = cell(f, a)[live], cell(f, c)[live]
            over = (fa < 0) != (fc < 0)
            t = np.where(over, fa / np.where(over, fa - fc, 1), 0)
            at = np.array(a, float)[None].repeat(len(t), 0)
            at[:, e] += t
            total[over] += at[over]
            hits[over] += 1
    base = np.argwhere(live)
    v = (base + total / hits[:, None]) * step + np.array(lo)
    quads = []
    for e in range(3):
        u, w = [(1, 2), (2, 0), (0, 1)][e]
        s = [slice(1, -1)] * 3
        s[e] = slice(0, -1)
        a = ins[tuple(s)]
        s2 = list(s)
        s2[e] = slice(1, None)
        c = ins[tuple(s2)]
        for sign, where in ((1, a & ~c), (-1, ~a & c)):
            p = np.argwhere(where)
            p[:, u] += 1
            p[:, w] += 1
            ring = []
            for du, dw in ((-1, -1), (0, -1), (0, 0), (-1, 0)):
                q = p.copy()
                q[:, u] += du
                q[:, w] += dw
                ring.append(index[q[:, 0], q[:, 1], q[:, 2]])
            quads.append(np.stack(ring if sign > 0 else ring[::-1], 1))
    m = bpy.data.meshes.new('shape')
    m.from_pydata(v.tolist(), [], np.concatenate(quads).tolist())
    return thin(trim(m, step) if trim else m, faces)


def outside(m, step):
    """A mesh without what nobody can see: a hollow thing's inner skin."""
    from mathutils.bvhtree import BVHTree
    V, F = [p.co.copy() for p in m.vertices], [tuple(p.vertices) for p in m.polygons]
    tree = BVHTree.FromPolygons(V, F)
    ways = [Vector((math.sin(a) * math.cos(e), math.cos(a) * math.cos(e), math.sin(e))) for a in [i * math.pi / 6 for i in range(12)] for e in (0.02, 0.5, 1.1)] + [Vector((0, 0, 1))]
    use, where, out = {}, [], []
    for p in m.polygons:
        if not any(p.normal.dot(w) > 0.05 and tree.ray_cast(p.center + (p.normal + w) * step * 0.3, w)[0] is None for w in ways):
            continue
        g = []
        for i in p.vertices:
            if i not in use:
                use[i] = len(where)
                where.append(tuple(V[i]))
            g.append(use[i])
        out.append(tuple(g))
    bpy.data.meshes.remove(m)
    m = bpy.data.meshes.new('seen')
    m.from_pydata(where, [], out)
    return m


def steps(shape, *args):
    """figure() or stone_car() as it is drawn from close by, from some way off and from far."""
    full, near, far = (2400, 1250, 420) if shape is figure else (2800, 1500, 450)
    return [thinned(shape, n, *args) for n in (full, near, far)]


def thinned(shape, faces, *args):
    key = f'{shape.__name__} {args} {faces}'
    if key not in _made:
        v, f = shape(*args)
        if len(f) > faces:
            m = bpy.data.meshes.new('thinner')
            m.from_pydata([tuple(p) for p in v], [], [tuple(g) for g in f])
            v, f = thin(m, faces)
        _made[key] = (v, f)
    return _made[key]


def thin(m, faces):
    o = bpy.data.objects.new('shape', m)
    bpy.context.scene.collection.objects.link(o)
    have = sum(len(p.vertices) - 2 for p in m.polygons)
    if have > faces:
        d = o.modifiers.new('thin', 'DECIMATE')
        d.ratio = faces / have
        d.use_collapse_triangulate = True
    done = o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    v, f = [tuple(p.co) for p in done.vertices], [tuple(p.vertices) for p in done.polygons]
    bpy.data.objects.remove(o)
    bpy.data.meshes.remove(m)
    return v, f


# --- her ----------------------------------------------------------------------------------------------------------------------------

EYE = (0.29, 0.05, 0.585)       # the right one; r below
EYE_R = 0.235


def face(P):
    X = np.abs(P[0])
    S = [X, P[1], P[2]]
    d = egg(P, (0, 0.32, -0.12), (0.76, 0.84, 0.90))
    d = near(d, egg(P, (0, -0.16, 0.16), (0.60, 0.84, 0.66)), 0.2)
    d = near(d, egg(P, (0, -0.84, 0.42), (0.25, 0.19, 0.25)), 0.26)                               # chin
    d = near(d, rod(S, (0.50, -0.32, 0.12), (0.20, -0.84, 0.36), 0.15, 0.13), 0.2)                # jaw
    d = near(d, egg(S, (0.40, -0.17, 0.50), (0.21, 0.13, 0.19)), 0.18)                            # cheekbones
    d = cut(d, egg(S, (0.45, -0.49, 0.74), (0.13, 0.15, 0.13)), 0.24)                              # hollow under them
    d = cut(d, egg(S, (0.285, 0.055, 0.86), (0.25, 0.175, 0.24)), 0.09)                           # sockets
    d = near(d, arc(S, [(0.0, 0.14, 0.83), (0.13, 0.155, 0.87), (0.32, 0.32, 0.79), (0.54, 0.345, 0.57), (0.61, 0.25, 0.45)], [0.07, 0.085, 0.085, 0.065, 0.04]), 0.07)   # an angry brow
    d = near(d, arc(P, [(0, 0.24, 0.79), (0, 0.06, 0.88), (0, -0.12, 0.975), (0, -0.235, 1.005)], [0.078, 0.082, 0.095, 0.112]), 0.1)    # nose
    d = near(d, egg(S, (0.118, -0.262, 0.895), (0.082, 0.07, 0.10)), 0.05)
    d = cut(d, egg(S, (0.066, -0.325, 0.94), (0.032, 0.024, 0.045)), 0.02)
    d = cut(d, rod(P, (0, -0.345, 0.94), (0, -0.405, 0.945), 0.018, 0.022), 0.05)                  # under it
    d = near(d, egg(P, (0, -0.52, 0.66), (0.30, 0.20, 0.22)), 0.12)                               # round the mouth
    d = near(d, arc(S, [(0, -0.415, 0.90), (0.06, -0.395, 0.90), (0.18, -0.44, 0.83), (0.29, -0.535, 0.69)], [0.05, 0.056, 0.046, 0.02]), 0.045)
    d = near(d, arc(S, [(0, -0.635, 0.87), (0.10, -0.63, 0.85), (0.20, -0.595, 0.78), (0.285, -0.545, 0.69)], [0.066, 0.062, 0.044, 0.02]), 0.045)
    d = cut(d, egg(P, (0, -0.515, 0.86), (0.215, 0.066, 0.24)), 0.03)                             # open
    for x, low, w in ((0.032, -0.497, 0.030), (0.088, -0.497, 0.028), (0.190, -0.505, 0.022)):      # a row of teeth, four fangs in it
        d = np.minimum(d, rod(S, (x, -0.44, 0.835 - x * 0.35), (x, low, 0.845 - x * 0.35), w, w * 0.8))
    d = np.minimum(d, rod(S, (0.140, -0.44, 0.815), (0.138, -0.585, 0.845), 0.036, 0.008))
    d = np.minimum(d, rod(S, (0.105, -0.61, 0.80), (0.103, -0.50, 0.82), 0.026, 0.008))
    d = near(d, arc(S, [(0.10, 0.03, 0.80), (0.20, 0.150, 0.835), (0.33, 0.190, 0.805), (0.465, 0.125, 0.69), (0.525, 0.03, 0.58)], [0.02, 0.036, 0.04, 0.034, 0.02]), 0.03)     # lids
    d = near(d, arc(S, [(0.10, 0.02, 0.80), (0.20, -0.08, 0.815), (0.33, -0.105, 0.785), (0.46, -0.055, 0.68), (0.525, 0.02, 0.58)], [0.018, 0.028, 0.032, 0.026, 0.018]), 0.03)
    d = cut(d, rod(P, (0, 0.34, 0.90), (0, 0.50, 0.86), 0.012, 0.01), 0.07)                       # a frown
    d = near(d, rod(P, (0, -0.62, -0.16), (0, -1.62, -0.24), 0.40, 0.45), 0.16)                   # neck
    d = near(d, rod(S, (0.44, -0.42, -0.02), (0.10, -1.52, 0.16), 0.085, 0.07), 0.1)
    d = near(d, egg(P, (0, -1.98, -0.22), (1.02, 0.44, 0.62)), 0.22)                              # shoulders
    return np.maximum(d, -2.0 - P[1])


def hollow(shape, points, normals):
    """How open each point lies, 0 deep in a fold, 1 free: read from the shape itself."""
    p, n = np.array(points).T, np.array(normals).T
    out = 0
    for h in (0.05, 0.13, 0.30):
        out = out + np.clip(shape([p[i] + n[i] * h for i in range(3)]) / h, 0, 1)
    return out / 3


def normals_of(v, f):
    v = np.array(v)
    t = np.array(f)
    n = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])
    out = np.zeros_like(v)
    for i in range(3):
        np.add.at(out, t[:, i], n)
    return out / np.maximum(np.linalg.norm(out, axis=1, keepdims=True), 1e-9)


def snake(path, r, seed, sides=7, head=True):
    """One serpent along a path: points, faces, and how far along itself each point is (0 in the scalp)."""
    path = [Vector(p) for p in path]
    fine = []
    for i in range(len(path) - 1):                                                                # a smooth line through the points
        p = [path[max(i - 1, 0)], path[i], path[i + 1], path[min(i + 2, len(path) - 1)]]
        for k in range(3):
            t = k / 3
            fine.append(0.5 * (2 * p[1] + (p[2] - p[0]) * t + (2 * p[0] - 5 * p[1] + 4 * p[2] - p[3]) * t * t + (3 * p[1] - p[0] - 3 * p[2] + p[3]) * t ** 3))
    fine.append(path[-1])
    v, f, along = [], [], []
    up = Vector((0.13, 1, 0.21)).normalized()
    n = len(fine)
    rows = []
    for i, c in enumerate(fine):
        d = (fine[min(i + 1, n - 1)] - fine[max(i - 1, 0)]).normalized()
        a = d.cross(up).normalized() if abs(d.dot(up)) < 0.97 else d.cross(Vector((1, 0, 0))).normalized()
        up = a.cross(d).normalized()
        t = i / (n - 1)
        rows.append((c, a, up, d, r * (1.0 - 0.45 * t ** 2), r * (1.0 - 0.45 * t ** 2), t))
    if head:
        c, a, u, d, w, _, _ = rows[-1]
        for s, wide, high, sink in ((0.9, 1.15, 0.95, 0), (2.0, 2.0, 1.25, 0.05), (3.0, 1.85, 1.15, 0.0), (4.2, 1.2, 0.8, -0.1), (5.2, 0.75, 0.5, -0.2)):
            rows.append((c + d * w * s + u * w * sink, a, u, d, w * wide, w * high, 1.0))
    for c, a, u, d, w, h, t in rows:
        for k in range(sides):
            q = 2 * math.pi * (k + 0.5) / sides
            v.append(tuple(c + a * math.cos(q) * w + u * math.sin(q) * h))
            along.append(t)
    for i in range(len(rows) - 1):
        for k in range(sides):
            j = (k + 1) % sides
            f.append((i * sides + k, i * sides + j, (i + 1) * sides + j, (i + 1) * sides + k))
    last = (len(rows) - 1) * sides
    f.append(tuple(last + k for k in range(sides)))
    if head:                                                                                       # brows over its eyes
        c, a, u, d, w, _, _ = rows[-3]
        for q in (-1, 1):
            k = len(v)
            m = c + a * w * 0.55 * q + u * w * 0.5
            s = w * 0.3
            v += [tuple(m + a * s * x + u * s * y + d * s * z * 1.5) for x, y, z in ((1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, 0, 1), (0, 0, -1))]
            along += [1.0] * 5
            f += [(k + 2, k + 0, k + 3), (k + 2, k + 3, k + 1), (k + 2, k + 1, k + 4), (k + 2, k + 4, k + 0)]
    at = np.array(v)
    out = []
    for g in f:                                                                                    # looking away from the line they go round
        p = at[list(g)]
        m = p.mean(0)
        c = min((q[0] for q in rows), key=lambda q: (q - Vector(m)).length)
        nrm = np.cross(p[1] - p[0], p[2] - p[0])
        out.append(g if nrm.dot(m - np.array(c)) >= 0 else g[::-1])
    return v, out, along


def serpents():
    """Her hair: a mane of them out from the scalp, more lying along it, two knotted under the chin."""
    import random
    rnd = random.Random(11)
    out = []
    skull = lambda a, e: Vector((0.72 * math.sin(a) * math.cos(e), 0.32 + 0.80 * math.sin(e), -0.12 + 0.84 * math.cos(a) * math.cos(e)))

    def strand(a, e, long, curl, r, drop=0.0, turn=0.0, head=True):
        p = skull(a, e)
        d = (p - Vector((0, 0.24, -0.16))).normalized()
        side = d.cross(Vector((0, 0, 1)) if abs(d.z) < 0.8 else Vector((0, 1, 0))).normalized()
        q, path = p - d * 0.12, []
        n = 6
        for k in range(n + 1):
            t = k / n
            s = math.sin(t * math.pi * 1.9 + turn) * curl * (0.25 + t)
            path.append(tuple(q + d * long * t + side * s + Vector((0, -drop * t * t, 0.16 * t * t * long))))
        # the head comes round to look where she looks
        e1 = Vector(path[-1])
        path.append(tuple(e1 + d * long * 0.07 + Vector((0, 0, 0.13))))
        out.append(snake(path, r, rnd.random(), head=head))
    # the crown, from ear to ear over the brow, then two more rows behind it
    for i in range(11):
        a = -1.0 + 2.0 * i / 10
        strand(a * 1.35, 0.80 - 0.42 * abs(a) ** 1.5, rnd.uniform(0.60, 0.88), rnd.uniform(0.11, 0.18), 0.105, 0.1 * abs(a), rnd.choice((0, math.pi)) + rnd.uniform(-0.4, 0.4))
    for i in range(10):
        a = -1.0 + 2.0 * i / 9
        strand(a * 2.1, 0.75 - 0.75 * abs(a) ** 1.5, rnd.uniform(0.75, 1.08), rnd.uniform(0.13, 0.22), 0.112, 0.32 * abs(a), rnd.choice((0, math.pi)))
    for i in range(7):
        a = math.pi + (-1.0 + 2.0 * i / 6) * 1.5
        strand(a, 0.35 + 0.3 * (i % 2), rnd.uniform(0.6, 0.85), rnd.uniform(0.1, 0.18), 0.112, 0.35, rnd.choice((0, math.pi)))
    # down beside the neck
    for q in (-1, 1):
        for k, (x, z, low) in enumerate(((0.62, 0.20, -1.05), (0.70, -0.06, -1.35), (0.60, -0.34, -1.2))):
            path = [(q * 0.56, 0.16, z - 0.05), (q * (x + 0.12), -0.16, z + 0.02), (q * (x - 0.06), -0.50, z + 0.10), (q * (x + 0.12), -0.82, z + 0.06), (q * (x + 0.02), low, z + 0.2), (q * (x + 0.2), low - 0.1, z + 0.42)]
            out.append(snake(path, 0.105, k))
    # lying on the skull, no heads: the mass the others rise from
    for i in range(15):
        a = math.pi * 2 * i / 15 + 0.2
        front = math.cos(a) > 0.35
        lo = 0.58 if front else -0.35
        path = [tuple(skull(a + 0.34 * math.sin(k * 1.7 + i), lo + (1.5 - lo) * k / 6) * 1.03) for k in range(7)]
        out.append(snake(path, 0.115, i, head=False))
    return out


_made = {}


def head():
    """(stone: points, faces, (openness, sway) a point), once a run."""
    if 'head' not in _made:
        v, f = mesh_of(face, (-1.1, -2.04, -1.15), (1.1, 1.25, 1.2), 0.0205, 6400)
        n = normals_of(v, f)
        uv = [(float(a), 0.0) for a in hollow(face, v, n)]
        for sv, sf, along in serpents():
            k = len(v)
            o = np.clip(face(list(np.array(sv).T)) / 0.22, 0, 1)
            v, uv = v + sv, uv + [(0.35 + 0.65 * float(a), t * t) for a, t in zip(o, along)]
            f = f + [tuple(k + i for i in g) for g in sf]
        _made['head'] = (v, f, uv)
    return _made['head']


def eyes():
    """Both balls' fronts: points, faces, where on the eye each point is (-1..1)."""
    v, f, uv = [], [], []
    for q in (-1, 1):
        k, R, N, M = len(v), EYE_R, 14, 6
        for i in range(M + 1):
            a = 1.25 * i / M
            for j in range(N):
                t = 2 * math.pi * j / N
                x, y = math.sin(a) * math.cos(t), math.sin(a) * math.sin(t)
                v.append((q * EYE[0] + x * R, EYE[1] + y * R, EYE[2] + math.cos(a) * R))
                uv.append((x, y))
        for i in range(M):
            for j in range(N):
                n = (j + 1) % N
                f.append((k + i * N + j, k + (i + 1) * N + j, k + (i + 1) * N + n, k + i * N + n))
    return v, f, uv


# --- those who looked ---------------------------------------------------------------------------------------------------------------

def person(pose):
    """A warrior a unit and eight tenths tall, as the look found them: 0 behind a round shield, 1 arm over the eyes, 2 on a knee."""
    def shape(P):
        low = 0.42 if pose == 2 else 0.0
        up = lambda p: (p[0], p[1] - low, p[2])
        d = egg(P, up((0, 1.27, 0)), (0.20, 0.26, 0.14))
        d = near(d, egg(P, up((0, 1.0, 0)), (0.16, 0.18, 0.13)), 0.08)
        # a skirt of straps
        skirt = np.maximum(rod(P, up((0, 1.0, 0)), up((0, 0.66, 0.02)), 0.15, 0.27), up((0, 0.64, 0))[1] - P[1])
        d = near(d, skirt, 0.04)
        d = near(d, rod(P, up((0, 1.45, 0)), up((0, 1.56, 0.02)), 0.065), 0.04)
        d = near(d, egg(P, up((0, 1.68, 0.02)), (0.105, 0.135, 0.12)), 0.03)
        crest = np.maximum(np.maximum(egg(P, up((0, 1.74, -0.06)), (0.5, 0.20, 0.22)), np.abs(P[0]) - 0.02), -egg(P, up((0, 1.68, 0.02)), (0.1, 0.12, 0.11)))
        d = np.minimum(d, np.maximum(crest, up((0, 1.56, 0))[1] - P[1]))
        if pose == 2:
            legs = [[(0.12, 0.40, 0), (0.16, 0.42, 0.42), (0.16, 0.05, 0.40), (0.16, 0.04, 0.54)], [(-0.12, 0.40, 0), (-0.14, 0.09, 0.05), (-0.14, 0.08, -0.40)]]
        else:
            legs = [[(0.11, 0.80, 0), (0.15, 0.45, 0.16), (0.16, 0.05, 0.10), (0.17, 0.04, 0.26)], [(-0.11, 0.80, 0), (-0.15, 0.44, -0.08), (-0.17, 0.05, -0.24), (-0.18, 0.04, -0.08)]]
        for l in legs:
            d = near(d, arc(P, l, [0.10, 0.075, 0.055, 0.05][:len(l)]), 0.04)
        L, R = up((0.22, 1.42, 0)), up((-0.22, 1.42, 0))
        if pose == 0:
            d = near(d, arc(P, [L, up((0.34, 1.18, 0.12)), up((0.16, 1.16, 0.36))], [0.075, 0.06, 0.05]), 0.03)
            d = near(d, arc(P, [R, up((-0.42, 1.24, -0.12)), up((-0.44, 1.30, 0.14))], [0.075, 0.06, 0.05]), 0.03)
            s = up((0.10, 1.14, 0.0))
            bowl = np.maximum(np.maximum(np.sqrt((P[0] - s[0]) ** 2 + (P[1] - s[1]) ** 2 + (P[2] + 0.30) ** 2) - 0.78, 0.38 - P[2]), -(np.sqrt((P[0] - s[0]) ** 2 + (P[1] - s[1]) ** 2 + (P[2] + 0.30) ** 2) - 0.72))
            d = np.minimum(d, bowl)
            d = np.minimum(d, rod(P, (-0.44, 0.0, 0.14), (-0.44, 2.15, 0.14), 0.045))
        elif pose == 1:
            d = near(d, arc(P, [L, up((0.42, 1.52, 0.20)), up((0.06, 1.70, 0.24))], [0.075, 0.062, 0.055]), 0.03)
            d = near(d, arc(P, [R, up((-0.46, 1.30, 0.10)), up((-0.60, 1.46, 0.34))], [0.075, 0.06, 0.06]), 0.03)
        else:
            d = near(d, arc(P, [L, up((0.40, 1.56, 0.16)), up((0.14, 1.80, 0.20))], [0.075, 0.062, 0.055]), 0.03)
            d = near(d, arc(P, [R, up((-0.38, 1.16, 0.06)), up((-0.32, 0.88, 0.24))], [0.075, 0.06, 0.055]), 0.03)
        # the block they stand on
        block = np.maximum(np.maximum(np.abs(P[0]) - 0.36, np.abs(P[2] - 0.04) - (0.56 if pose == 2 else 0.42)), np.abs(P[1]) - 0.05)
        return np.minimum(d, block)
    key = f'person{pose}'
    if key not in _made:
        _made[key] = mesh_of(shape, (-0.72, -0.08, -0.62), (0.72, 2.2, 0.72), 0.024, 1500)
    return _made[key]


def car(name, faces=1700):
    """One of the game's own cars gone to stone: its model closed over into one skin and thinned, its wheels on the ground and nose along +z."""
    key = 'car ' + name
    if key in _made:
        return _made[key]
    before = set(bpy.data.objects)
    folder = os.path.join(ROOT, 'Assets', '_Game', 'Art', 'RealCars', name)
    bpy.ops.import_scene.fbx(filepath=os.path.join(folder, name + '.fbx'))
    new = [o for o in bpy.data.objects if o not in before]
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    v, f = [], []
    for o in new:
        if o.type != 'MESH' or any(w in o.name.lower() for w in ('glow', 'beam', 'plate', 'shadow')):
            continue
        m = o.evaluated_get(dg).to_mesh()
        k = len(v)
        # what hangs on another mesh comes in lying on its back (the game's export turns only the top of the tree)
        deep = o.parent is not None and o.parent.parent is not None
        put = lambda q: (q.x, q.z, -q.y) if deep else tuple(q)
        v += [put(o.matrix_world @ p.co) for p in m.vertices]
        f += [tuple(k + i for i in p.vertices) for p in m.polygons]
    for o in new:
        bpy.data.objects.remove(o)
    m = bpy.data.meshes.new('car')
    m.from_pydata(v, [], f)
    o = bpy.data.objects.new('car', m)
    bpy.context.scene.collection.objects.link(o)
    a = np.array(v)
    size = a.max(0) - a.min(0)
    r = o.modifiers.new('skin', 'REMESH')
    r.mode, r.voxel_size, r.adaptivity = 'VOXEL', max(size) / 62, 0.0
    done = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(o)
    v, f = thin(done, faces)
    a = np.array(v)
    lo, hi = a.min(0), a.max(0)
    a = (a - np.array([(lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, lo[2]])) * (4.5 / max(hi[0] - lo[0], hi[1] - lo[1]))
    long_x = hi[0] - lo[0] > hi[1] - lo[1]
    # Blender's z is up; the nose looks along -y there. Two axes change places, so the faces turn over
    at = [(float(p[1]), float(p[2]), float(p[0])) if long_x else (float(p[0]), float(p[2]), float(-p[1])) for p in a]
    w = np.array(at)
    turn = sum(np.dot(w[g[0]], np.cross(w[g[1]], w[g[2]])) for g in f) < 0                        # the volume tells which way they look
    _made[key] = (at, [g[::-1] for g in f] if turn else f)
    print(f'[Medusa] {name}: {len(f)} triangles, {np.ptp(w, 0).round(2)}')
    return _made[key]


def figure(pose, faces=2600):
    """What person() stands for, as it is seen: a hoplite in helmet, cuirass and cloak. The same stance to the centimetre: person() is what a car hits."""
    def shape(P):
        low = 0.42 if pose == 2 else 0.0
        up = lambda p: (p[0], p[1] - low, p[2])
        X = np.abs(P[0])
        S = [X, P[1], P[2]]
        y = P[1] + low
        d = egg(P, up((0, 1.31, 0)), (0.205, 0.20, 0.14))
        d = near(d, egg(P, up((0, 1.07, 0)), (0.158, 0.17, 0.118)), 0.07)
        d = near(d, egg(S, up((0.088, 1.355, 0.088)), (0.092, 0.07, 0.062)), 0.03)                 # the cuirass is beaten like a chest
        d = cut(d, rod(P, up((0, 1.37, 0.155)), up((0, 1.06, 0.13)), 0.007), 0.03)
        for u in (1.235, 1.165, 1.095):
            d = cut(d, rod(S, up((0, u, 0.14)), up((0.095, u + 0.012, 0.115)), 0.006), 0.022)
        d = near(d, egg(S, up((0.232, 1.445, 0)), (0.098, 0.072, 0.098)), 0.025)                    # shoulder guards
        turn = np.arctan2(P[0], P[2])
        for top, foot, r0, r1, n in ((1.02, 0.80, 0.168, 0.235, 18), (0.98, 0.62, 0.15, 0.255, 14)):   # two rows of straps
            rows = rod(P, up((0, top, 0)), up((0, foot + 0.02, 0.02)), r0, r1) - 0.011 * np.cos(n * turn)
            d = np.minimum(d, np.maximum(rows, foot + 0.012 * np.cos(n * turn) - y))
        ring = np.sqrt(P[0] ** 2 + (P[2] * 1.25) ** 2)
        d = near(d, np.maximum(np.abs(y - 1.005) - 0.026, ring - 0.182), 0.015)                     # belt
        d = near(d, rod(P, up((0, 1.45, 0)), up((0, 1.56, 0.02)), 0.066), 0.04)
        # a face inside a helmet: slits for the eyes, open down the middle
        h = (0, 1.68, 0.02)
        d = np.minimum(d, egg(P, up(h), (0.092, 0.125, 0.108)))
        d = near(d, rod(P, up((0, 1.70, 0.122)), up((0, 1.655, 0.140)), 0.013, 0.018), 0.02)
        shell = np.maximum(egg(P, up((0, 1.695, 0.012)), (0.124, 0.152, 0.142)), up((0, 1.545, 0))[1] - P[1])
        shell = np.maximum(shell, -np.maximum(np.maximum(X - 0.026, y - 1.675), 0.03 - P[2]))
        shell = np.maximum(shell, -np.maximum(np.maximum(np.abs(X - 0.045) - 0.032, np.abs(y - 1.69) - 0.017), 0.03 - P[2]))
        d = np.minimum(d, shell)
        far = np.sqrt((y - 1.69) ** 2 + (P[2] + 0.02) ** 2)                                        # the crest, from the brow down the nape
        angle = np.arctan2(y - 1.69, P[2] + 0.02)
        crest = np.maximum(np.maximum(far - 0.262 - 0.007 * np.cos(angle * 30), 0.13 - far), X - 0.027)
        crest = np.maximum(crest, -np.minimum(y - 1.69 + 0.9 * np.maximum(-P[2], 0), P[2] * 0 + 1))
        crest = np.maximum(crest, P[2] - 0.13)
        d = np.minimum(d, crest)
        if pose == 2:
            legs = [[(0.12, 0.40, 0), (0.16, 0.42, 0.42), (0.16, 0.25, 0.385), (0.16, 0.06, 0.40), (0.16, 0.035, 0.55)], [(-0.12, 0.40, 0), (-0.14, 0.10, 0.05), (-0.14, 0.11, -0.18), (-0.14, 0.07, -0.38), (-0.14, 0.03, -0.44)]]
        else:
            legs = [[(0.11, 0.80, 0), (0.15, 0.45, 0.16), (0.157, 0.28, 0.125), (0.16, 0.06, 0.10), (0.17, 0.035, 0.27)], [(-0.11, 0.80, 0), (-0.15, 0.44, -0.08), (-0.16, 0.28, -0.165), (-0.17, 0.06, -0.24), (-0.18, 0.035, -0.07)]]
        for l in legs:
            d = near(d, arc(P, l, [0.105, 0.074, 0.070, 0.044, 0.042]), 0.035)
            d = near(d, egg(P, (l[1][0], l[1][1] + 0.015, l[1][2] + 0.02), (0.07, 0.07, 0.075)), 0.02)   # the greave's knee
        L, R = up((0.22, 1.42, 0)), up((-0.22, 1.42, 0))
        arms = {0: ([up((0.34, 1.18, 0.12)), up((0.16, 1.16, 0.36))], [up((-0.42, 1.24, -0.12)), up((-0.44, 1.30, 0.12))]),
                1: ([up((0.42, 1.52, 0.20)), up((0.08, 1.71, 0.22))], [up((-0.46, 1.30, 0.10)), up((-0.60, 1.46, 0.34))]),
                2: ([up((0.40, 1.56, 0.16)), up((0.14, 1.80, 0.20))], [up((-0.38, 1.16, 0.06)), up((-0.32, 0.90, 0.24))])}[pose]
        for a, (elbow, hand) in zip((L, R), arms):
            mid = tuple((elbow[i] * 0.6 + hand[i] * 0.4) for i in range(3))
            d = near(d, arc(P, [a, elbow, mid, hand], [0.072, 0.056, 0.060, 0.042]), 0.03)
            d = near(d, egg(P, hand, (0.056, 0.056, 0.056)), 0.025)
        # the cloak: hung from the shoulders, its folds wider towards the hem
        hem = 0.50 if pose == 2 else 0.30
        t = np.clip((1.47 - y) / (1.47 - hem), 0, 1)
        fold = 0.034 * t * np.sin(P[0] * (30 - 8 * t) + 2.0 * t + pose) + 0.012 * np.sin(P[0] * 55 + 4 * t)
        back = -0.135 - 0.17 * t ** 1.3 + 0.9 * P[0] ** 2 * (1 - t)
        cloak = np.maximum(np.abs(P[2] - back - fold) - 0.017, np.maximum(X - 0.20 - 0.13 * t - 0.02 * np.sin(y * 9), np.maximum(y - 1.47, hem + 0.03 * np.cos(P[0] * 24) - y)))
        d = near(d, cloak * 0.8, 0.015)
        d = near(d, rod(S, up((0.19, 1.47, -0.10)), up((0.05, 1.47, 0.10)), 0.03, 0.02), 0.02)
        if pose == 0:
            s = up((0.10, 1.14, 0.0))
            r = np.sqrt((P[0] - s[0]) ** 2 + (P[1] - s[1]) ** 2)
            b = np.sqrt(r ** 2 + (P[2] + 0.30) ** 2)
            bowl = np.maximum(np.maximum(b - 0.78, 0.38 - P[2]), 0.735 - b)
            bowl = cut(bowl, np.sqrt((r - 0.275) ** 2 + (P[2] - 0.43) ** 2) - 0.011, 0.02)
            bowl = np.minimum(bowl, np.sqrt((r - 0.372) ** 2 + (P[2] - 0.388) ** 2) - 0.024)        # its rim, and the boss
            bowl = near(bowl, egg(P, (s[0], s[1], 0.475), (0.075, 0.075, 0.05)), 0.02)
            star = np.arctan2(P[1] - s[1], P[0] - s[0])
            bowl = np.minimum(bowl, np.maximum(b - 0.795, np.maximum(r - 0.235 * np.abs(np.cos(star * 4)) ** 0.7, 0.4 - P[2])))
            d = np.minimum(d, bowl)
            d = np.minimum(d, rod(P, (-0.44, 0.0, 0.14), (-0.44, 2.02, 0.14), 0.036))
            d = np.minimum(d, egg(P, (-0.44, 2.07, 0.14), (0.062, 0.16, 0.03)))
        elif pose == 2:                                                                            # leaning on a sword
            d = np.minimum(d, np.maximum(np.maximum(np.abs(P[0] + 0.32) - 0.034 - 0.02 * np.clip(P[1], 0, 0.5), np.abs(P[2] - 0.245) - 0.014), np.maximum(P[1] - 0.50, 0.03 - P[1])))
            d = np.minimum(d, rod(P, (-0.42, 0.435, 0.245), (-0.22, 0.435, 0.245), 0.024))
            d = np.minimum(d, egg(P, (-0.32, 0.585, 0.245), (0.036, 0.036, 0.036)))
        deep = 0.56 if pose == 2 else 0.42
        block = np.maximum(np.maximum(X - 0.345, np.abs(P[2] - 0.04) - deep + 0.015), np.abs(P[1]) - 0.055)
        foot = np.maximum(np.maximum(X - 0.375, np.abs(P[2] - 0.04) - deep - 0.015), np.abs(P[1] + 0.02) - 0.038)
        return np.minimum(d, np.minimum(block, foot))
    key = f'figure{pose} {faces}'
    if key not in _made:
        _made[key] = mesh_of(shape, (-0.72, -0.08, -0.62), (0.72, 2.26, 0.72), 0.0155, faces)
    return _made[key]


def stone_car(name, faces=3600):
    """car() as it is seen: its windows sunk in their frames, its lamps and lines still to be read; nothing kept of its inside."""
    key = f'stone {name} {faces}'
    if key in _made:
        return _made[key]
    from mathutils.bvhtree import BVHTree
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(ROOT, 'Assets', '_Game', 'Art', 'RealCars', name, name + '.fbx'))
    new = [o for o in bpy.data.objects if o not in before]
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    v, f = [], []
    for o in new:
        if o.type != 'MESH' or any(w in o.name.lower() for w in ('glow', 'beam', 'plate', 'shadow', 'interior', 'inner', 'steering', 'caliper', 'lamprig', 'headlight_', 'brake_', 'reverse_', 'turnfront', 'turnrear')):
            continue
        m = o.evaluated_get(dg).to_mesh()
        deep = o.parent is not None and o.parent.parent is not None
        put = lambda q: (q.x, q.z, -q.y) if deep else tuple(q)
        at = np.array([put(o.matrix_world @ p.co) for p in m.vertices])
        names = [(s.material.name if s.material else '').lower() for s in o.material_slots] or ['']
        # panes go back into their frames, a lamp a little way into its housing
        sink = lambda p: 0.07 if any(w in names[min(p.material_index, len(names) - 1)] for w in ('glass', 'window', 'cam')) or 'glass' in o.name.lower() else 0.0
        k = len(v)
        for p in m.polygons:
            by = sink(p)
            ids = list(p.vertices)
            if by:
                n = np.cross(at[ids[1]] - at[ids[0]], at[ids[2]] - at[ids[0]])
                size = np.linalg.norm(n)
                n = n / size if size > 1e-12 else n
                n[2] = abs(n[2]) * (1 if at[ids[0]][2] > 0.5 else -1)                              # a roof's pane sinks down, never up
                mid = at[ids].mean(0)
                n = n if n[0] * mid[0] + n[1] * mid[1] > 0 or n[2] > 0.9 else -n
                f.append(tuple(len(v) + i for i in range(len(ids))))
                v += [tuple(at[i] - n * by) for i in ids]
            else:
                f.append(tuple(len(v) + i for i in range(len(ids))))
                v += [tuple(at[i]) for i in ids]
    for o in new:
        bpy.data.objects.remove(o)
    a = np.array(v)
    step = float(max(a.max(0) - a.min(0))) / 122
    tree = BVHTree.FromPolygons(v, f)
    def crust(P):
        """How far off the nearest sheet of it, less the thickness of the crust."""
        out = np.full(P[0].size, step * 2, np.float32)
        at = np.stack([q.ravel() for q in P], 1)
        for k, q in enumerate(at):
            hit = tree.find_nearest(q, step * 2)
            if hit[3] is not None:
                out[k] = hit[3]
        return out.reshape(P[0].shape) - step * 0.62
    v, f = mesh_of(crust, a.min(0) - step * 2, a.max(0) + step * 2, step, faces, outside)
    a = np.array(v)
    lo, hi = a.min(0), a.max(0)
    a = (a - np.array([(lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, lo[2]])) * (4.5 / max(hi[0] - lo[0], hi[1] - lo[1]))
    long_x = hi[0] - lo[0] > hi[1] - lo[1]
    at = [(float(p[1]), float(p[2]), float(p[0])) if long_x else (float(p[0]), float(p[2]), float(-p[1])) for p in a]
    w = np.array(at)
    mid = (w.min(0) + w.max(0)) / 2
    turn = sum(np.dot(w[g[0]] - mid, np.cross(w[g[1]] - w[g[0]], w[g[2]] - w[g[0]])) for g in f) < 0
    _made[key] = (at, [g[::-1] for g in f] if turn else f)
    print(f'[Medusa] stone {name}: {len(f)} triangles, {np.ptp(w, 0).round(2)}')
    return _made[key]


# --- a look at them -----------------------------------------------------------------------------------------------------------------

if __name__ == '__main__':
    out = sys.argv[sys.argv.index('--') + 1]
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    sets = [(*head()[:2], 0, 1.0), (*head()[:2], 3.2, 1.0), (*figure(0), 6, 1.1), (*figure(1), 7.6, 1.1), (*figure(2), 9.2, 1.1), (*stone_car('muscle-70'), 11.4, 0.5), (*stone_car('hatch-80s'), 14.0, 0.5), (*stone_car('porsche-992'), 16.6, 0.5), (*stone_car('pickup-c10'), 19.2, 0.5)]
    for n, (v, f, x, s) in enumerate(sets):
        m = bpy.data.meshes.new('look')
        y = 2.0 if n < 2 else 0
        k = {0: 0, 1: 0.9}.get(n, 0.5)
        turn = lambda p: (p[0] * math.cos(k) + p[2] * math.sin(k), p[1], -p[0] * math.sin(k) + p[2] * math.cos(k))
        m.from_pydata([(x + q[0] * s, -q[2] * s, y + q[1] * s) for q in map(turn, v)], [], [g for g in f])
        m.shade_smooth()
        m.set_sharp_from_angle(angle=math.radians(40)) if n > 1 else None
        o = bpy.data.objects.new('look', m)
        bpy.context.scene.collection.objects.link(o)
    ev, ef, _ = eyes()
    m = bpy.data.meshes.new('eyes')
    m.from_pydata([(q[0], -q[2], 2 + q[1]) for q in ev], [], ef)
    o = bpy.data.objects.new('eyes', m)
    o.color = (0.7, 0.2, 1, 1)
    bpy.context.scene.collection.objects.link(o)
    sc = bpy.context.scene
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
    sc.collection.objects.link(cam)
    sc.camera = cam
    cam.data.type, cam.data.ortho_scale = 'ORTHO', 23
    cam.location, cam.rotation_euler = (9.4, -20, 1.9), (math.radians(90), 0, 0)
    sc.render.engine = 'BLENDER_WORKBENCH'
    sh = sc.display.shading
    sh.light, sh.color_type, sh.show_cavity, sh.cavity_type = 'STUDIO', 'OBJECT', True, 'BOTH'
    sh.studio_light = 'rim.sl' if False else sh.studio_light
    sc.render.resolution_x, sc.render.resolution_y = 2600, 620
    sc.render.filepath = os.path.abspath(out)
    print('[Medusa]', [len(s[1]) for s in sets])
    bpy.ops.render.render(write_still=True)
