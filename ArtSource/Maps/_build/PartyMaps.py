"""The party modes' maps, each a recipe over its own plan: floors, things, light and the points the game needs, all in one function.
blender -b --factory-startup --python ArtSource/Maps/_build/PartyMaps.py -- [id ...]   -> Assets/_Game/Art/Arenas/Party/<id>.fbx and PartyPlans/<id>.built.json
Unity's upkeep (PrototypeBuilder.PartyMaps.cs, or Car Party > Maps > Party > Update) turns both into Resources/PartyMaps/<id>.prefab, which a mode
puts up with PartyMap.Load. How it all goes together: docs/PARTY_MAPS.md.
A recipe module is a file Party<Something>.py beside this one with MAPS = {'id': function}."""
import glob, importlib, json, math, os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import SumoKit
from SumoKit import Builder, Ground

PLANS = os.path.normpath(os.path.join(HERE, '..', 'PartyPlans'))
OUT = os.path.normpath(os.path.join(HERE, '..', '..', '..', 'Assets', '_Game', 'Art', 'Arenas', 'Party'))


class Party(Builder):
    """The sumo's builder, and what the game asks a party map for."""

    def __init__(self, plan, seed):
        super().__init__(plan, seed)
        self.points, self.hubs, self.materials, self.water_look = [], [], {}, {}
        self.air = {}
        self.spin = self.run = self.jets = self.traffic = None

    def point(self, name, x, y, z, yaw=0.0):
        """A place the game asks for by name (PartyMap.Points); several may share one."""
        self.points.append(dict(name=name, x=round(x, 3), y=round(y, 3), z=round(z, 3), yaw=round(yaw, 2)))

    def hub(self, name, x, y, z, yaw=0.0, axis=None, speed=0.0, body=False):
        """Something that moves: parts named HUB_<name>_<part>__<material>, drawn round their own origin, hang on it. axis and speed (degrees
        a second): it turns by itself. body: a kinematic body, its HUB_<name>_solid parts push cars."""
        self.hubs.append(dict(name=name, x=x, y=y, z=z, yaw=yaw, axis=list(axis or []), speed=speed, body=body))

    def lay(self, floors, ramps=()):
        """The plan: floors (poly, circle or box; y; holes) and ramps (a, b, width, y0, y1). Before floors() and anything that asks for the ground."""
        self.plan = dict(floors=list(floors), ramps=list(ramps))
        self.ground = Ground(self.plan)

    def blocks(self, low=0.45, high=3.5, under=('SOLID_', 'COL_', 'HUB_')):
        """Points on everything that stands in a car's way, a metre apart, in a grid of 4 m cells. Sides of floors aside."""
        cells = {}
        for part, (verts, faces) in self.parts.items():
            if not part.startswith(under) or part.startswith('SOLID_sides'):
                continue
            for f in faces:
                p = [verts[i] for i in f]
                for a, c in zip(p, p[1:] + p[:1]):
                    n = max(1, int(math.dist(a, c)))
                    for k in range(n):
                        q = [a[i] + (c[i] - a[i]) * k / n for i in range(3)]
                        on = self.ground.at((q[0], q[2]))
                        y = on[0] if on else 0
                        if min(v[1] for v in p) < y + high and max(v[1] for v in p) > y + low:
                            cells.setdefault((int(q[0] // 4), int(q[2] // 4)), []).append((q[0], q[2]))
        return cells

    def clear(self, x, z, r, cells):
        i, j, n = int(x // 4), int(z // 4), int(r // 4) + 1
        return all(math.dist(q, (x, z)) > r for a in range(i - n, i + n + 1) for c in range(j - n, j + n + 1) for q in cells.get((a, c), ()))

    def roads(self, step=9.0, room=2.6, name='nav', reach=150, edge=2.5, without=()):
        """Road points over every floor and ramp, where a car has room; corners no road leads to are left out, and those the game finds no way to (without). After everything solid is drawn."""
        cells, n, spots = self.blocks(), int(reach / step), []
        for i in range(-n, n + 1):
            for j in range(-n, n + 1):
                x, z = (i + 0.5 * (j % 2)) * step, j * step
                on = None if any(math.dist((x, z), w) < 1.5 for w in without) else self.ground.at((x, z))
                if on and self.clear(x, z, room, cells) and all(self.ground.at((x + edge * math.cos(a), z + edge * math.sin(a))) for a in (0, 1.57, 3.14, 4.71)):
                    spots.append((x, on[0], z))

        def way(p, q):
            last, n = p[1], int(math.dist(p, q) / 1.2) + 1
            for k in range(1, n + 1):
                x, z = p[0] + (q[0] - p[0]) * k / n, p[2] + (q[2] - p[2]) * k / n
                on = self.ground.at((x, z))
                if not on or abs(on[0] - last) > 0.8 or not self.clear(x, z, 2.3, cells):
                    return False
                last = on[0]
            return True
        left, groups = set(range(len(spots))), []
        while left:
            group = [left.pop()]
            for i in group:
                near = [j for j in left if math.dist(spots[i], spots[j]) < 14.9 and way(spots[i], spots[j])]
                left.difference_update(near)
                group += near
            groups.append(group)
        groups.sort(key=len, reverse=True)
        for i in sorted(groups[0] if groups else ()):
            self.point(name, spots[i][0], spots[i][1] + 0.5, spots[i][2])
        for g in groups[1:]:
            print(f'[Party]   no road to {[tuple(round(c) for c in spots[i]) for i in g][:6]}')

    def check(self, name='start'):
        """Says which starts stand in something, on nothing or on each other."""
        cells, seen = self.blocks(0.3, 3.0), []
        for p in self.points:
            if p['name'] != name:
                continue
            a = math.radians(p['yaw'])
            at = lambda s, f: (p['x'] + s * math.cos(a) + f * math.sin(a), p['z'] - s * math.sin(a) + f * math.cos(a))
            bad = [q for q in (at(s, f) for s in (-1.2, 0, 1.2) for f in (-2.6, -1.3, 0, 1.3, 2.6)) if not self.ground.at(q) or not self.clear(*q, 0.75, cells)]
            close = [q for q in seen if math.dist(q, (p['x'], p['z'])) < 4.2]
            if bad or close:
                print(f"[Party]   {name} {p['x'], p['z']}: {'blocked' if bad else 'too near another'}")
            seen.append((p['x'], p['z']))

    def material(self, kind, path):
        """Parts of this kind wear a material of the project (path under Assets/_Game, without .mat)."""
        self.materials[kind] = path


def recipes():
    found = {}
    for f in sorted(glob.glob(os.path.join(HERE, 'Party*.py'))):
        name = os.path.basename(f)[:-3]
        if name != 'PartyMaps':
            found.update({k: (name, v) for k, v in getattr(importlib.import_module(name), 'MAPS', {}).items()})
    return found


def make(name, recipe):
    b = Party(dict(floors=[]), seed=sum(map(ord, name)))
    recipe(b)
    if b.plan['floors']:
        b.check()
    made = b.finish()
    os.makedirs(OUT, exist_ok=True)
    os.makedirs(PLANS, exist_ok=True)
    SumoKit.export(made, os.path.join(OUT, name + '.fbx'))
    json.dump(dict(points=b.points, hubs=b.hubs, materials=[dict(kind=k, path=v) for k, v in b.materials.items()], air=b.air, water=b.water_look, props=b.props,
                   spin=b.spin or {}, run=b.run or {}, jets=b.jets or {}, traffic=b.traffic or {}, lights=b.lights), open(os.path.join(PLANS, name + '.built.json'), 'w'), indent=0)
    tris = sum(len(p.vertices) - 2 for o in made for p in o.data.polygons)
    print(f'[Party] {name}: {len(made)} parts, {tris} triangles, {len(b.props)} prefabs, {len(b.points)} points')


if __name__ == '__main__':
    asked = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    have = recipes()
    for name in asked or have:
        make(name, have[name][1])
