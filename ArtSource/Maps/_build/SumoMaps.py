"""The sumo maps, each a recipe over its plan (ArtSource/Maps/SumoPlans/<id>.json).
blender -b --python ArtSource/Maps/_build/SumoMaps.py -- [id ...]   -> Assets/_Game/Art/Arenas/Sumo/<id>.fbx and SumoPlans/<id>.built.json
Then Unity's Car Party > Maps > Sumo > Rebuild All Sumo Maps.
Every map is a real place at its real size: worn dark ground, one or two colours that mean something, the rest from nature. The edge you
fall over always has a tone the floor has not."""
import json, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import SumoKit
from SumoTower import skyscraper
from SumoPlaces import carrier, volcano, viaduct, dam, launchpad
from SumoKit import Builder

HERE = os.path.dirname(os.path.abspath(__file__))
PLANS = os.path.normpath(os.path.join(HERE, '..', 'SumoPlans'))
OUT = os.path.normpath(os.path.join(HERE, '..', '..', '..', 'Assets', '_Game', 'Art', 'Arenas', 'Sumo'))

MAPS = {'skyscraper': skyscraper, 'carrier': carrier, 'volcano': volcano, 'viaduct': viaduct, 'dam': dam, 'launchpad': launchpad}


def make(name):
    plan = json.load(open(os.path.join(PLANS, name + '.json'), encoding='utf8'))
    b = Builder(plan, seed=sum(map(ord, name)))
    # edges taken off and round things round, as in the track kit (SumoKit.edge, .finish); the rock breaks where it is steeper than this
    b.bevel, b.round, b.crag, b.looks = 0.07, 40, 34, []
    MAPS[name](b, plan)
    made = b.finish()
    os.makedirs(OUT, exist_ok=True)
    SumoKit.export(made, os.path.join(OUT, name + '.fbx'))
    starts = []
    for x, z, yaw in plan['spawns']:
        starts += [x, (b.ground.at((x, z)) or (0,))[0], z, yaw]
    json.dump(dict(starts=starts, props=b.props, spin=getattr(b, 'spin', None) or {}, run=getattr(b, 'run', None) or {}, jets=getattr(b, 'jets', None) or {}, traffic=getattr(b, 'traffic', None) or {}, lights=b.lights, looks=[dict(kind=k, path=p) for k, p in b.looks]), open(os.path.join(PLANS, name + '.built.json'), 'w'), indent=0)
    tris = sum(len(p.vertices) - 2 for o in made for p in o.data.polygons)
    print(f'[Sumo] {name}: {len(made)} parts, {tris} triangles, {len(b.props)} prefabs')


if __name__ == '__main__':
    asked = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    for name in asked or MAPS:
        make(name)
