"""Sumo maps from plans (ArtSource/Maps/SumoPlans/<id>.json): floors, ramps, edges, walls, land and simple buildings as meshes.
Plan space is Unity's: x right, z north, y up. Meshes are named <PREFIX>_<part>__<Material>, the material being Kind_rrggbb;
PrototypeBuilder.SumoPlans.cs makes the material and the collider from the name. Used by SumoMaps.py."""
import bpy, math, random
from mathutils import Vector, noise
from mathutils.geometry import delaunay_2d_cdt


# --- plan shapes ----------------------------------------------------------------------------------------------------------------

def outline(s):
    if 'poly' in s:
        p = [tuple(q) for q in s['poly']]
    elif 'circle' in s:
        x, z, r = s['circle']
        n = max(16, int(r * 3.2))
        p = [(x + r * math.cos(2 * math.pi * i / n), z + r * math.sin(2 * math.pi * i / n)) for i in range(n)]
    else:
        x, z, w, d, yaw = (list(s['box']) + [0])[:5]
        c, k = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
        p = [(x + a * c + b * k, z - a * k + b * c) for a, b in ((-w / 2, -d / 2), (w / 2, -d / 2), (w / 2, d / 2), (-w / 2, d / 2))]
    if math.dist(p[0], p[-1]) < 0.01:
        p.pop()
    return p if area(p) > 0 else p[::-1]


def ramp_outline(r):
    (ax, az), (bx, bz), w = r['a'], r['b'], r['width'] / 2
    d = math.dist(r['a'], r['b'])
    nx, nz = -(bz - az) / d * w, (bx - ax) / d * w
    p = [(ax + nx, az + nz), (bx + nx, bz + nz), (bx - nx, bz - nz), (ax - nx, az - nz)]
    return p if area(p) > 0 else p[::-1]


def area(p):
    return sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(p, p[1:] + p[:1])) / 2


def inside(p, poly):
    x, z = p
    hit = False
    for (ax, az), (bx, bz) in zip(poly, poly[1:] + poly[:1]):
        if (az > z) != (bz > z) and x < (bx - ax) * (z - az) / (bz - az) + ax:
            hit = not hit
    return hit


def off_line(p, a, b):
    dx, dz = b[0] - a[0], b[1] - a[1]
    t = max(0, min(1, ((p[0] - a[0]) * dx + (p[1] - a[1]) * dz) / max(dx * dx + dz * dz, 1e-9)))
    return math.dist(p, (a[0] + dx * t, a[1] + dz * t))


def off_loop(p, loop):
    return min(off_line(p, a, b) for a, b in zip(loop, loop[1:] + loop[:1]))


def moved(loop, by, closed=True):
    """The line moved to its left (inwards for a loop going round anticlockwise)."""
    out = []
    n = len(loop)
    for i, p in enumerate(loop):
        a = loop[i - 1] if closed or i > 0 else None
        b = loop[(i + 1) % n] if closed or i < n - 1 else None
        u = Vector((p[0] - a[0], p[1] - a[1])).normalized() if a else None
        v = Vector((b[0] - p[0], b[1] - p[1])).normalized() if b else None
        u, v = u or v, v or u
        m = Vector((-u.y - v.y, u.x + v.x))
        if m.length < 1e-4:
            m = Vector((-u.y, u.x))
        m.normalize()
        k = by / max(0.45, m.dot(Vector((-u.y, u.x))))
        out.append((p[0] + m.x * k, p[1] + m.y * k))
    return out


def walk(path, step, closed=False):
    """Points every `step` metres along a line, corners kept."""
    out = []
    pairs = list(zip(path, path[1:] + path[:1])) if closed else list(zip(path, path[1:]))
    for a, b in pairs:
        n = max(1, round(math.dist(a, b) / step))
        out += [(a[0] + (b[0] - a[0]) * i / n, a[1] + (b[1] - a[1]) * i / n) for i in range(n)]
    if not closed:
        out.append(tuple(path[-1]))
    return out


def triangles(loops, extra=()):
    """Triangles of everything between the loops, as (points, [(i, j, k)]); the caller keeps the ones it wants by their middle."""
    points, edges = [], []
    for loop in loops:
        k = len(points)
        points += [Vector(p) for p in loop]
        edges += [(k + i, k + (i + 1) % len(loop)) for i in range(len(loop))]
    points += [Vector(p) for p in extra]
    v, _, f, _, _, _ = delaunay_2d_cdt(points, edges, [], 0, 1e-4)
    v = [(p.x, p.y) for p in v]
    out = []
    for t in f:
        t = list(t)
        if area([v[i] for i in t]) < 0:
            t.reverse()
        out.append(tuple(t))
    return v, out


def sorted_cut(cut, p, q):
    """The same point from both sides of an edge."""
    return cut(p, q) if p < q else cut(q, p)


def middle(v, t):
    return (sum(v[i][0] for i in t) / len(t), sum(v[i][1] for i in t) / len(t))


# --- the ground of a plan ---------------------------------------------------------------------------------------------------------

class Ground:
    """Which floor lies where. The last one listed wins at one height; a ramp wins over the floor it stands on."""

    def __init__(self, plan):
        self.floors = [(outline(f), [outline(h) for h in f.get('holes', [])], f) for f in plan['floors']]
        self.ramps = [(ramp_outline(r), r) for r in plan.get('ramps', [])]

    def ramp_y(self, r, p):
        (ax, az), (bx, bz) = r['a'], r['b']
        t = ((p[0] - ax) * (bx - ax) + (p[1] - az) * (bz - az)) / ((bx - ax) ** 2 + (bz - az) ** 2)
        return r['y0'] + (r['y1'] - r['y0']) * max(0, min(1, t))

    def at(self, p, level=None):
        """(height, floor or ramp) on top at a point, or of one level's floors only."""
        best = None
        for o, holes, f in self.floors:
            y = f.get('y', 0)
            if level is not None and abs(y - level) > 0.01:
                continue
            if inside(p, o) and not any(inside(p, h) for h in holes) and (best is None or y >= best[0] - 0.01):
                best = (y, f)
        for o, r in self.ramps:
            if inside(p, o):
                y = self.ramp_y(r, p)
                if level is None:
                    best = (y, r)
                elif level > min(r['y0'], r['y1']) + 0.05 and y < level - 0.02:
                    return None     # cut into the deck it climbs to
        return best


# --- meshes -----------------------------------------------------------------------------------------------------------------------

class Builder:
    def __init__(self, plan, seed=7):
        self.plan, self.ground, self.parts = plan, Ground(plan), {}
        self.random = random.Random(seed)
        self.props = []     # prefabs for Unity: path, x, y, z, yaw, scale
        self.uvs = {}       # part -> a UV list per face, for what runs (water, lava, flames)
        self.lights = []    # eleven numbers each, see LightSumoPlan
        self.deadly = []    # stretches of edge with a drop behind them: ((x, z), (x, z), y)
        for o in list(bpy.data.objects):
            bpy.data.objects.remove(o)

    def face(self, part, points):
        """A face of plan points (x, y, z), anticlockwise as seen from its front."""
        verts, faces = self.parts.setdefault(part, ([], []))
        k = len(verts)
        verts += points
        faces.append(tuple(range(k, k + len(points))))

    def solid(self, part, faces, middle=None):
        """The faces of something convex, each turned to look away from its middle."""
        every = [p for f in faces for p in f]
        m = Vector(middle) if middle else sum((Vector(p) for p in every), Vector()) / len(every)
        for f in faces:
            v = [Vector(p) for p in f]
            n = sum(((v[i] - v[0]).cross(v[i + 1] - v[0]) for i in range(1, len(v) - 1)), Vector())
            c = sum(v, Vector()) / len(v)
            self.face(part, f if n.dot(c - m) > 0 else f[::-1])

    def grid(self, part, rows, closed=False):
        """Faces between lines of equally many points; shared corners, so smooth shading works."""
        verts, faces = self.parts.setdefault(part, ([], []))
        k, n = len(verts), len(rows[0])
        for row in rows:
            verts.extend(row)
        for r in range(len(rows) - 1):
            for i in range(n if closed else n - 1):
                j = (i + 1) % n
                faces.append((k + r * n + i, k + (r + 1) * n + i, k + (r + 1) * n + j, k + r * n + j))

    def sheet(self, part, rows, uvs, far=None):
        """Lines of points with their UVs. far: a point behind it; without one it faces up."""
        for r in range(len(rows) - 1):
            for i in range(len(rows[r]) - 1):
                f, t = [rows[r][i], rows[r + 1][i], rows[r + 1][i + 1], rows[r][i + 1]], [uvs[r][i], uvs[r + 1][i], uvs[r + 1][i + 1], uvs[r][i + 1]]
                v = [Vector(p) for p in f]
                n = (v[2] - v[0]).cross(v[3] - v[1])
                if n.dot(sum(v, Vector()) / 4 - Vector(far) if far else Vector((0, 1, 0))) < 0:
                    f, t = f[::-1], t[::-1]
                self.face(part, f)
                self.uvs.setdefault(part, []).append(t)

    def lamp(self, x, y, z, colour, power, reach, pitch=90, yaw=0, spot=0):
        self.lights += [x, y, z, pitch, yaw, spot, *colour, power, reach]

    def box(self, part, x, y, z, w, h, d, yaw=0, taper=0.0, bottom=False):
        c, s = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))

        def at(a, b, up, t=0.0):
            a, b = a * (1 - t), b * (1 - t)
            return (x + a * c + b * s, y + up, z - a * s + b * c)
        cut = Builder.edge(self, part, w, h, d)
        if cut:
            return Builder.bevelled(self, part, at, w, h, d, taper, bottom, cut)
        lo = [at(a, b, 0) for a, b in ((-w / 2, -d / 2), (w / 2, -d / 2), (w / 2, d / 2), (-w / 2, d / 2))]
        hi = [at(a, b, h, taper) for a, b in ((-w / 2, -d / 2), (w / 2, -d / 2), (w / 2, d / 2), (-w / 2, d / 2))]
        self.solid(part, [[lo[i], hi[i], hi[(i + 1) % 4], lo[(i + 1) % 4]] for i in range(4)] + [hi] + ([lo] if bottom else []), (x, y + h / 2, z))

    def edge(self, part, w, h, d):
        """How much a box's edges are taken off where the recipe asks for it (b.bevel, m): a line of light along every edge, as the track kit's have.
        Also called with a place of its own (SumoPlaces.At), which knows its builder as .b."""
        most = getattr(getattr(self, 'b', self), 'bevel', 0)
        if not most or not part.startswith(('SOLID_', 'DECO_', 'RUN_', 'HOOK_', 'JIB_', 'GATE_', 'SPIN_')):
            return 0
        if '__Facade' in part or '__Glow' in part or part.startswith(getattr(getattr(self, 'b', self), 'square', ())):
            return 0
        thin = min(w, h, d)
        return 0 if thin < 0.18 else min(most, thin * 0.2)

    def bevelled(self, part, at, w, h, d, taper, bottom, e):
        """A box with its edges cut at 45 degrees; an open foot keeps its four sides down to the ground."""
        ring = lambda up, t, a, c: [at(x, z, up, t) for x, z in ((-w / 2 + a, -d / 2 + c), (w / 2 - a, -d / 2 + c), (w / 2 - a, d / 2 - c), (-w / 2 + a, d / 2 - c))]
        lean = lambda up: taper * up / h
        foot = e if bottom else 0.0
        # the upright edges: each corner has a point along x and one along z
        X0, X1 = ring(foot, lean(foot), e, 0), ring(h - e, lean(h - e), e, 0)
        Z0, Z1 = ring(foot, lean(foot), 0, e), ring(h - e, lean(h - e), 0, e)
        T = ring(h, taper, e, e)
        middle = at(0, 0, h / 2)
        f = [[X0[0], X0[1], X1[1], X1[0]], [X0[3], X0[2], X1[2], X1[3]], [Z0[1], Z0[2], Z1[2], Z1[1]], [Z0[0], Z0[3], Z1[3], Z1[0]], T]
        f += [[X0[i], Z0[i], Z1[i], X1[i]] for i in range(4)] + [[X1[i], Z1[i], T[i]] for i in range(4)]
        f += [[X1[0], X1[1], T[1], T[0]], [X1[3], X1[2], T[2], T[3]], [Z1[1], Z1[2], T[2], T[1]], [Z1[0], Z1[3], T[3], T[0]]]
        if bottom:
            B = ring(0, 0, e, e)
            f += [B] + [[X0[i], Z0[i], B[i]] for i in range(4)]
            f += [[X0[0], X0[1], B[1], B[0]], [X0[3], X0[2], B[2], B[3]], [Z0[1], Z0[2], B[2], B[1]], [Z0[0], Z0[3], B[3], B[0]]]
        self.solid(part, f, middle)

    def cylinder(self, part, x, y, z, r, h, n=20, top=None):
        top = r if top is None else top
        lo = [(x + r * math.cos(2 * math.pi * i / n), y, z + r * math.sin(2 * math.pi * i / n)) for i in range(n)]
        hi = [(x + top * math.cos(2 * math.pi * i / n), y + h, z + top * math.sin(2 * math.pi * i / n)) for i in range(n)]
        self.solid(part, [[lo[i], lo[(i + 1) % n], hi[(i + 1) % n], hi[i]] for i in range(n)] + [hi], (x, y + h / 2, z))

    def gable(self, part, x, y, z, w, h, d, yaw=0, over=0.5):
        """A saddle roof along its depth, with eaves."""
        c, s = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
        at = lambda a, up, b: (x + a * c + b * s, y + up, z - a * s + b * c)
        w2, d2 = w / 2 + over, d / 2 + over
        t = 0.28
        for q in (-1, 1):
            eave, ridge = -over * h / (w / 2), h
            a0, a1, r0, r1 = at(q * w2, eave, -d2), at(q * w2, eave, d2), at(0, ridge, -d2), at(0, ridge, d2)
            up = lambda p: (p[0], p[1] + t, p[2])
            self.solid(part, [[up(a0), up(r0), up(r1), up(a1)], [a0, a1, r1, r0], [a0, up(a0), up(a1), a1], [a0, r0, up(r0), up(a0)], [a1, r1, up(r1), up(a1)]])
        return [at(-w / 2, 0, -d / 2), at(w / 2, 0, -d / 2), at(0, h, -d / 2)], [at(w / 2, 0, d / 2), at(-w / 2, 0, d / 2), at(0, h, d / 2)]

    # floors, their edges, and what holds them up

    def floors(self, materials, band=0.8, edge='Stone_8f8a7f', step=None, skirt=None, below=-8.0, bulge=0.0, rows=1, patches=()):
        """materials(floor) -> (surface, material); patches: (outline, material) laid in the floor. skirt: the sides' material, below: how far
        they go down (or a function of the outline), bulge: how far a natural side leans out by its foot."""
        g = self.ground
        box = {id(p): (min(q[0] for q in p[0]), min(q[1] for q in p[0]), max(q[0] for q in p[0]), max(q[1] for q in p[0])) for p in patches}
        over = lambda m, p: box[id(p)][0] <= m[0] <= box[id(p)][2] and box[id(p)][1] <= m[1] <= box[id(p)][3] and inside(m, p[0])
        for level in sorted({f.get('y', 0) for _, _, f in g.floors}):
            own = [(o, h, f) for o, h, f in g.floors if abs(f.get('y', 0) - level) < 0.01]
            loops = [o for o, _, _ in own] + [h for _, hs, _ in own for h in hs] + [o for o, r in g.ramps if max(r['y0'], r['y1']) > level - 0.1]
            v, t = triangles([walk(l, 6, True) for l in loops])
            kept = [q for q in t if g.at(middle(v, q), level)]
            rim = self.loops(v, kept)
            lines = [moved(l, band) for l in rim]
            # the rim is a band of its own where there is a drop behind it
            v, t = triangles([walk(l, 6, True) for l in loops] + rim + lines + [p[0] for p in patches])
            for q in t:
                m = middle(v, q)
                f = g.at(m, level)
                if not f:
                    continue
                a, b = self.behind(m, rim, level, band)
                surface, material = materials(f[1])
                if a is not None and a <= band * 0.999 and b is not None:
                    material = edge if b == 'drop' else (step or edge)
                else:
                    material = next((p[1] for p in patches if over(m, p) and (len(p) < 3 or p[2](f[1]))), material)
                self.face(f'FLOOR_{surface}_{level:g}__{material}', [(v[i][0], level, v[i][1]) for i in q][::-1])
            self.rims = getattr(self, 'rims', []) + [(level, l) for l in rim]
            for l in rim:
                self.sides(l, level, skirt or edge, below(l) if callable(below) else below, bulge, rows)
        below = below(None) if callable(below) else below
        for o, r in g.ramps:
            surface, material = materials(r)
            pts = [(p[0], g.ramp_y(r, p), p[1]) for p in o]
            self.face(f'FLOOR_{surface}_ramp__{material}', pts[::-1])
            low = min(r['y0'], r['y1'])
            for a, b in zip(o, o[1:] + o[:1]):
                ya, yb = g.ramp_y(r, a), g.ramp_y(r, b)
                m = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2)
                out = Vector((b[1] - a[1], a[0] - b[0])).normalized() * 0.5
                under = g.at((m[0] + out.x, m[1] + out.y))
                foot = low - 0.2 if under and under[0] > low - 1 else below
                if under and under[0] >= max(ya, yb) - 0.05:
                    continue
                self.side(skirt or edge, [(a[0], ya, a[1]), (b[0], yb, b[1]), (b[0], foot, b[1]), (a[0], foot, a[1])])
                if foot == below:
                    self.deadly.append((a, b, (ya + yb) / 2))

    def kerb(self, colours, width=0.9, block=1.5):
        """Painted blocks along every edge with a drop behind it, laid on the floor: seen, not felt."""
        for level, loop in self.rims:
            inner, s = moved(loop, width), 0.0
            for i, a in enumerate(loop):
                j = (i + 1) % len(loop)
                b, A, B = loop[j], inner[i], inner[j]
                long = math.dist(a, b)
                if self.kind(a, b, level) == 'drop':
                    cuts = [0.0] + [(k * block - s) / long for k in range(int(s // block) + 1, int((s + long) // block) + 1)] + [1.0]
                    for u, v in zip(cuts, cuts[1:]):
                        if v - u < 1e-4:
                            continue
                        on = lambda p, q, t, up: (p[0] + (q[0] - p[0]) * t, level + up, p[1] + (q[1] - p[1]) * t)
                        q = [on(a, b, u, 0.03), on(a, b, v, 0.03), on(A, B, v, 0.03), on(A, B, u, 0.03)]
                        colour = colours[int((s + (u + v) / 2 * long) // block) % len(colours)]
                        self.solid(f'DECO_kerb__{colour}', [q], (q[0][0], level - 50, q[0][2]))
                s += long

    def behind(self, p, rim, level, band):
        """How far the nearest edge is, and what lies behind it: a drop, a step down, or None for a seam."""
        best, what = None, None
        for loop in rim:
            for a, b in zip(loop, loop[1:] + loop[:1]):
                d = off_line(p, a, b)
                if d <= band and (best is None or d < best):
                    k = self.kind(a, b, level)
                    best, what = d, k
        return best, what

    def kind(self, a, b, level):
        key = (round(a[0], 3), round(a[1], 3), round(b[0], 3), round(b[1], 3), level)
        memo = self.__dict__.setdefault('kinds', {})
        if key not in memo:
            out = Vector((b[1] - a[1], a[0] - b[0])).normalized() * 0.4
            on = self.ground.at(((a[0] + b[0]) / 2 + out.x, (a[1] + b[1]) / 2 + out.y))
            memo[key] = 'drop' if on is None else 'step' if on[0] < level - 0.25 else None
        return memo[key]

    def loops(self, v, kept):
        """The outlines round the kept triangles, floor on the left."""
        have = {(q[i], q[(i + 1) % 3]) for q in kept for i in range(3)}
        after = {}
        for a, b in have:
            if (b, a) not in have:
                after.setdefault(a, []).append(b)
        out = []
        while after:
            start = next(iter(after))
            loop, at = [], start
            while at in after:
                loop.append(v[at])
                nxt = after[at].pop()
                if not after[at]:
                    del after[at]
                at = nxt
            if len(loop) > 2:
                out.append(loop)
        return out

    def sides(self, loop, level, material, below, bulge, rows):
        """The walls under an outline: straight and sharp, or (bulge) rock that leans out and breaks up towards its foot."""
        thin = next((f['thin'] for o, _, f in self.ground.floors if f.get('thin') and abs(f.get('y', 0) - level) < 0.001 and any(math.dist(o[0], p) < 0.01 for p in loop)), None)
        if thin:    # a bridge's deck (a floor with 'thin'): no deeper than that, open under it
            for a, b in zip(loop, loop[1:] + loop[:1]):
                if self.kind(a, b, level):
                    self.side(material, [(a[0], level, a[1]), (b[0], level, b[1]), (b[0], level - thin, b[1]), (a[0], level - thin, a[1])])
            return
        if bulge <= 0:
            for a, b in zip(loop, loop[1:] + loop[:1]):
                k = self.kind(a, b, level)
                if k is None:
                    continue
                self.side(material, [(a[0], level, a[1]), (b[0], level, b[1]), (b[0], below, b[1]), (a[0], below, a[1])])
                if k == 'drop':
                    self.deadly.append((a, b, level))
                    continue
                # a car goes over a step's broken edge without sitting on it
                out = Vector((b[1] - a[1], a[0] - b[0])).normalized()
                on = self.ground.at(((a[0] + b[0]) / 2 + out.x * 0.5, (a[1] + b[1]) / 2 + out.y * 0.5))
                if on and 'a' not in on[1]:
                    c = min(0.6, (level - on[0]) * 0.6)
                    A, B = (a[0] + out.x * c, a[1] + out.y * c), (b[0] + out.x * c, b[1] + out.y * c)
                    self.side(material, [(a[0], level, a[1]), (b[0], level, b[1]), (B[0], level - c, B[1]), (A[0], level - c, A[1])])
                    self.side(material, [(A[0], level - c, A[1]), (B[0], level - c, B[1]), (B[0], on[0] - 0.1, B[1]), (A[0], on[0] - 0.1, A[1])])
            return
        if isinstance(material, str):
            material = [(-99, material)]
        fine = walk(loop, 2.2, True)
        normal = moved(fine, -1.0)
        lines = []
        for r in range(rows + 1):
            t = r / rows
            line = []
            for p, q in zip(fine, normal):
                y = level + (below - level) * t
                n = noise.noise(Vector((p[0] * 0.16, y * 0.3, p[1] * 0.16)))
                fine_n = noise.noise(Vector((p[0] * 0.5 + 9, y * 0.8, p[1] * 0.5)))
                lean = 0 if r == 0 else bulge * (0.25 + 0.75 * t) * (0.75 + n) + 0.7 * fine_n * min(1, t * 3)
                lean = max(-0.35, lean)
                line.append((p[0] + (q[0] - p[0]) * lean, y - (0 if r in (0, rows) else 0.35 * n), p[1] + (q[1] - p[1]) * lean))
            lines.append(line)
        for r in range(rows):
            y = level + (below - level) * (r + 0.5) / rows
            self.grid(f'SOLID_sides__{next(m for foot, m in material if y >= foot)}', lines[r:r + 2], True)
        for a, b in zip(loop, loop[1:] + loop[:1]):
            if self.kind(a, b, level) == 'drop':
                self.deadly.append((a, b, level))

    def side(self, material, f):
        """One upright face (its top left, top right, foot right, foot left). material: one, or layers from the top as (foot, material)."""
        if isinstance(material, str):
            return self.face(f'SOLID_sides__{material}', f)
        a, b, c, d = f
        if math.dist((a[0], a[2]), (d[0], d[2])) > 0.01:
            return self.face(f'SOLID_sides__{next(m for foot, m in material if a[1] - 0.05 > foot)}', f)
        top = 99
        for foot, m in material:
            at = lambda p, q, y: (p[0], max(q[1], min(p[1], y)), p[2])
            q = [at(a, d, top), at(b, c, top), at(b, c, foot), at(a, d, foot)]
            if q[0][1] - q[3][1] > 0.005 or q[1][1] - q[2][1] > 0.005:
                self.face(f'SOLID_sides__{m}', q)
            top = foot

    def lathe(self, part, x, y, z, profile, n=20, arc=None):
        """Something turned on an upright axis: profile (radius, height) from the foot up."""
        a0, a1 = arc or (0, 2 * math.pi)
        m = n if arc is None else n + 1
        rows = [[(x + r * math.cos(a0 + (a1 - a0) * i / n), y + h, z + r * math.sin(a0 + (a1 - a0) * i / n)) for i in range(m)] for r, h in profile]
        for lo, hi, (r0, _), (r1, _) in zip(rows, rows[1:], profile, profile[1:]):
            for i in range(n):
                j = (i + 1) % m
                f = [lo[i], hi[i], hi[j], lo[j]]
                self.face(part, f if r0 > 0.01 and r1 > 0.01 else [lo[i], hi[i], hi[j]] if r1 > 0.01 else [lo[i], hi[i], lo[j]])

    def ball(self, part, x, y, z, r, n=20, squash=1.0):
        k = n // 2
        self.lathe(part, x, y, z, [(r * math.sin(math.pi * i / k), -r * squash * math.cos(math.pi * i / k)) for i in range(k + 1)], n)

    def slab(self, part, shape, thick, place):
        """A convex flat shape (a, up) with a thickness; place(a, up, depth) puts it in the map."""
        A, B = [[place(a, u, e) for a, u in shape] for e in (-thick / 2, thick / 2)]
        n = len(shape)
        self.solid(part, [A, B] + [[A[i], A[(i + 1) % n], B[(i + 1) % n], B[i]] for i in range(n)])

    # along the edge

    def wall(self, path, y, height, thick, material, cap=None, name='wall', step=3.0, rough=0.0, sink=0.3, inset=0.0):
        """A wall that follows a line, with a coping."""
        line = walk(path, step)
        if inset:
            line = moved(line, inset, False)
        left, right = moved(line, thick / 2, False), moved(line, -thick / 2, False)
        ys = [y(p) if callable(y) else y for p in line]
        tops = [h + height + rough * noise.noise(Vector((p[0] * 0.7, 3, p[1] * 0.7))) for h, p in zip(ys, line)]
        part = f'SOLID_{name}__{material}'
        def run(part, l, r, lo, hi):
            for i in range(len(line) - 1):
                j = i + 1
                P = lambda side, k, ys: (side[k][0], ys[k], side[k][1])
                f = [[P(q, i, lo), P(q, j, lo), P(q, j, hi), P(q, i, hi)] for q in (l, r)] + [[P(l, i, hi), P(l, j, hi), P(r, j, hi), P(r, i, hi)]]
                f += [[P(l, k, lo), P(r, k, lo), P(r, k, hi), P(l, k, hi)] for k, end in ((i, 0), (j, len(line) - 1)) if k == end]
                self.solid(part, f, tuple((P(l, i, lo)[a] + P(r, j, hi)[a] + P(l, j, lo)[a] + P(r, i, hi)[a]) / 4 for a in range(3)))
        run(part, left, right, [y - sink for y in ys], tops)
        if cap:
            wide = thick + 0.18
            run(f'DECO_{name}cap__{cap}', moved(line, wide / 2, False), moved(line, -wide / 2, False), tops, [t + 0.14 for t in tops])

    def fence(self, path, y, height, material, name='fence', post=0.22, gap=3.0, rails=2, thick=0.14):
        """Posts and boards; one plain wall behind them stops the cars."""
        line = walk(path, gap)
        at = lambda p: y(p) if callable(y) else y
        for i, p in enumerate(line):
            q = line[min(i + 1, len(line) - 1)]
            r = line[max(i - 1, 0)]
            yaw = math.degrees(math.atan2(-(q[1] - r[1]), q[0] - r[0]))
            self.box(f'DECO_{name}__{material}', p[0], at(p) - 0.2, p[1], post, height + 0.3, post, yaw)
        for a, b in zip(line, line[1:]):
            yaw = math.degrees(math.atan2(-(b[1] - a[1]), b[0] - a[0]))
            m = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2)
            w = math.dist(a, b)
            for k in range(rails):
                up = at(m) + height * (k + 1) / rails - 0.26
                self.box(f'DECO_{name}__{material}', m[0], up, m[1], w, 0.24, thick, yaw, bottom=True)
            self.box(f'COL_{name}__none', m[0], at(m) - 0.2, m[1], w + 0.1, height + 0.4, 0.3, yaw)

    # round about

    def land(self, height, material, reach=260, near=3.5, name='DECO_land', steep=None, hole=None, steep_at=0.75, paint=None, lines=(), fine=70):
        """The country round the platform: height(x, z) or None where there is none. Finer near the middle (to fine, m); lines: x's that must be an edge."""
        def steps():
            x, out = 0.0, [0.0]
            while x < reach:
                x += near if x < fine else near * (1 + (x - fine) / 45)
                out.append(x)
            return [-q for q in out[:0:-1]] + out
        xs, zs = sorted({*steps(), *lines}), steps()
        n, rows = len(xs), len(zs)
        ys = [[height(x, z) for x in xs] for z in zs]
        memo = {}

        def kind(x, z):
            """The ground at a point; the line between two of them is cut through the cells, not stepped along them."""
            key = (round(x, 3), round(z, 3))
            if key not in memo:
                e, y = 1.6, height(x, z)
                a, c = [height(x + q, z) for q in (-e, e)], [height(x, z + q) for q in (-e, e)]
                if y is None or None in a + c:
                    memo[key] = material
                else:
                    up = 1 / math.sqrt(1 + ((a[1] - a[0]) / (2 * e)) ** 2 + ((c[1] - c[0]) / (2 * e)) ** 2)
                    memo[key] = (paint(x, z, y, up) if paint else None) or (steep if steep and up < steep_at else material)
            return memo[key]

        def cut(p, q):
            a, lo, hi = kind(p[0], p[2]), 0.0, 1.0
            for _ in range(7):
                t = (lo + hi) / 2
                if kind(lerp(p[0], q[0], t), lerp(p[2], q[2], t)) == a:
                    lo = t
                else:
                    hi = t
            t = max(0.06, min(0.94, lo))
            return tuple(lerp(u, v, t) for u, v in zip(p, q))
        lerp = lambda u, v, t: u + (v - u) * t
        index = {}

        def put(mat, points):
            verts, faces = self.parts.setdefault(f'{name}__{mat}', ([], []))
            f = []
            for p in points:
                key = (mat, round(p[0], 3), round(p[1], 3), round(p[2], 3))
                if key not in index:
                    index[key] = len(verts)
                    verts.append(p)
                f.append(index[key])
            faces.append(tuple(f))
        for i in range(rows - 1):
            for j in range(n - 1):
                c = [(xs[j], ys[i][j], zs[i]), (xs[j], ys[i + 1][j], zs[i + 1]), (xs[j + 1], ys[i + 1][j + 1], zs[i + 1]), (xs[j + 1], ys[i][j + 1], zs[i])]
                if any(p[1] is None for p in c) or hole and hole((xs[j] + xs[j + 1]) / 2, (zs[i] + zs[i + 1]) / 2):
                    continue
                k = [kind(p[0], p[2]) for p in c]
                if len(set(k)) == 1:
                    put(k[0], c)
                    continue
                for t in ((0, 1, 2), (0, 2, 3)):
                    p, m = [c[e] for e in t], [k[e] for e in t]
                    if len(set(m)) == 1:
                        put(m[0], p)
                    elif len(set(m)) == 2:
                        o = next(e for e in range(3) if m.count(m[e]) == 1)
                        a, b, d = p[o], p[(o + 1) % 3], p[(o + 2) % 3]
                        ab, ad = sorted_cut(cut, a, b), sorted_cut(cut, a, d)
                        put(m[o], [a, ab, ad])
                        put(m[(o + 1) % 3], [ab, b, d, ad])
                    else:
                        e = [sorted_cut(cut, p[q], p[(q + 1) % 3]) for q in range(3)]
                        g = tuple(sum(q[a] for q in p) / 3 for a in range(3))
                        for q in range(3):
                            put(m[q], [p[q], e[q], g, e[q - 1]])

    def water(self, y, reach, x=0, z=0, name='main', poly=None):
        """One level of water: a square, or an outline."""
        if poly:
            v, t = triangles([poly])
            for q in t:
                if inside(middle(v, q), poly):
                    self.face(f'WATER_{name}__water', [(v[i][0], y, v[i][1]) for i in q][::-1])
        else:
            self.face(f'WATER_{name}__water', [(x - reach, y, z + reach), (x + reach, y, z + reach), (x + reach, y, z - reach), (x - reach, y, z - reach)])

    def prop(self, prefab, x, y, z, yaw=None, scale=1.0, solid=None):
        """A shared prefab, placed by Unity. solid: (width, height, depth) of a plain box collider round it."""
        self.props.append(dict(prefab=prefab, x=round(x, 2), y=round(y, 2), z=round(z, 2), yaw=round(self.random.uniform(0, 360) if yaw is None else yaw, 1),
                               scale=round(scale, 2), solid=list(solid) if solid else []))

    def scatter(self, prefabs, count, where, height, gap=5.0, scale=(0.85, 1.25), reach=150, clear=()):
        """Prefabs at random spots where where(x, z) holds, never closer than gap to each other."""
        spots, tries = [], 0
        while len(spots) < count and tries < count * 60:
            tries += 1
            a, r = self.random.uniform(0, 2 * math.pi), reach * math.sqrt(self.random.random())
            p = (r * math.cos(a), r * math.sin(a))
            if not where(*p) or any(math.dist(p, q) < gap for q in spots) or any(math.dist(p, c[:2]) < c[2] for c in clear):
                continue
            y = height(*p)
            if y is None:
                continue
            spots.append(p)
            self.prop(self.random.choice(prefabs), p[0], y - 0.05, p[1], scale=self.random.uniform(*scale))
        return spots

    def from_floor(self, p):
        """Metres from a point to the nearest floor's outline (0 on it)."""
        g = self.ground
        if g.at(p):
            return 0.0
        memo = self.__dict__.setdefault('outer', [walk(o, 3, True) for o, _, _ in g.floors] + [walk(o, 3, True) for o, _ in g.ramps])
        return min(math.dist(p, q) for l in memo for q in l)

    # out

    def finish(self):
        """Everything as Blender objects, y up turned to z up; one object per part."""
        made = []
        for name, (verts, faces) in self.parts.items():
            mesh = bpy.data.meshes.new(name)
            # Unity's importer turns the model half round: undone here, so plan metres are scene metres.
            # Plan axes are left handed and Blender's are not, so the faces turn over with them.
            mesh.from_pydata([(-x, -z, y) for x, y, z in verts], [], [f[::-1] for f in faces])
            if name in self.uvs:
                layer = mesh.uv_layers.new(name='UVMap')
                for f, t in zip(mesh.polygons, self.uvs[name]):
                    for l, q in zip(f.loop_indices, t[::-1]):
                        layer.data[l].uv = q
                if name in getattr(self, 'extras', {}):
                    # a second pair of numbers, one per face (the crowd cards' shirt and number)
                    second = mesh.uv_layers.new(name='Extra')
                    for f, q in zip(mesh.polygons, self.extras[name]):
                        for l in f.loop_indices:
                            second.data[l].uv = q
            else:
                mesh.validate()
            if name in getattr(self, 'tints', {}):
                # a colour per face: what CarParty/Park Wear reads (seed, kind / 4, 0, how strong)
                layer = mesh.color_attributes.new(name='Col', type='BYTE_COLOR', domain='CORNER')
                for f, q in zip(mesh.polygons, self.tints[name]):
                    for l, c in zip(f.loop_indices, (q if isinstance(q, list) else [q] * len(f.loop_indices))[::-1]):
                        layer.data[l].color_srgb = c
            smooth = name.startswith('DECO_land') or '_smooth_' in name
            if smooth:
                import bmesh
                bm = bmesh.new()
                bm.from_mesh(mesh)
                bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.002)
                bm.to_mesh(mesh)
                bm.free()
                for p in mesh.polygons:
                    p.use_smooth = True
                if getattr(self, 'crag', 0) and name.startswith('DECO_land'):
                    mesh.set_sharp_from_angle(angle=math.radians(self.crag))
            elif getattr(self, 'round', 0) and name not in self.uvs and '__Facade' not in name and not name.startswith(('FLOOR_', 'COL_', 'WATER_')):
                # pipes and drums are round, boxes stay sharp: everything flatter than b.round degrees is one surface
                import bmesh
                bm = bmesh.new()
                bm.from_mesh(mesh)
                bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0015)
                bm.to_mesh(mesh)
                bm.free()
                for p in mesh.polygons:
                    p.use_smooth = True
                mesh.set_sharp_from_angle(angle=math.radians(self.round))
            kind = name.split('__')[1]
            if kind.startswith('Facade'):
                windows(mesh, kind)
            mat = bpy.data.materials.get(kind) or bpy.data.materials.new(kind)
            if '_' in kind:
                h = kind.split('_')[1]
                lin = lambda c: (c / 12.92) if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4
                rgb = [lin(int(h[i:i + 2], 16) / 255) for i in (0, 2, 4)]
            else:
                rgb = (0.05, 0.16, 0.18)
            mat.diffuse_color = (*rgb, 1)
            mat.use_nodes = True
            mat.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (*rgb, 1)
            mesh.materials.append(mat)
            o = bpy.data.objects.new(name, mesh)
            bpy.context.scene.collection.objects.link(o)
            made.append(o)
        return made


# bay width and storey height of the city's wall materials (CarParty/Building Facade), m
WINDOWS = {'FacadeGlass': (3.25, 3.6), 'Facade': (3.0, 3.6), 'FacadeHotel': (3.0, 3.3), 'FacadeBrick': (3.4, 3.9), 'FacadeMetal': (3.0, 3.6)}


def windows(mesh, kind):
    """What the window shader reads, for walls that are upright rectangles: UV0 the wall in metres, UV1 its bays and storeys (below 0: no windows)."""
    metres, cells = mesh.uv_layers.new(name='UVMap'), mesh.uv_layers.new(name='Windows')
    bay, storey = WINDOWS[kind]
    for f in mesh.polygons:
        n = f.normal
        along = Vector((-n.y, n.x, 0))
        points = [mesh.vertices[mesh.loops[l].vertex_index].co for l in f.loop_indices]
        if abs(n.z) > 0.5:
            for l, p in zip(f.loop_indices, points):
                metres.data[l].uv, cells.data[l].uv = (p.x, p.y), (-1, -1)
            continue
        u, v = [p.dot(along) for p in points], [p.z for p in points]
        wide, high = max(u) - min(u), max(v) - min(v)
        bays, storeys = max(1, round(wide / bay)), max(1, round(high / storey))
        for l, a, c in zip(f.loop_indices, u, v):
            a, c = a - min(u), c - min(v)
            metres.data[l].uv, cells.data[l].uv = (a, c), (a / wide * bays, c / high * storeys)


def export(objects, path):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects:
        o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH'}, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                             axis_forward='-Z', axis_up='Y', bake_space_transform=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False,
                             use_mesh_modifiers=False, path_mode='AUTO')
