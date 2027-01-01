"""The king maps' walls: cut stone laid in courses (Ashlar) and the Romans' stone with bands of brick (Mixtum), as detail maps for CarParty/Map Painted
(R tone, G height, B smoothness, and the normal map of the same heights), and a material for every such kind named in PartyKing.py.
python ArtSource/Maps/_build/KingSkins.py   (needs numpy and Pillow, not Blender)"""
import hashlib, os, re
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
GAME = os.path.normpath(os.path.join(HERE, '..', '..', '..', 'Assets', '_Game'))
OUT = os.path.join(GAME, 'Art', 'Arenas', 'Party')
LIKE = os.path.join(GAME, 'Art', 'MapPaint', 'Resources', 'MapPaint', 'MapPaint_Stone')
N, DEPTH = 1024, 0.006      # DEPTH: MapDetail.hlsl
TILES = {'Ashlar': 4.2, 'Mixtum': 4.0}


def cloud(rng, cells, octaves=4):
    """Noise that repeats, 0..1."""
    out, amp = np.zeros((N, N)), 1.0
    for k in range(octaves):
        c = cells * 2 ** k
        if c > N // 2:
            break
        g = rng.random((c, c))
        t = np.arange(N) * c / N
        i, f = t.astype(int) % c, t % 1
        f = f * f * (3 - 2 * f)
        a = g[i][:, i] * (1 - f) + g[i][:, (i + 1) % c] * f
        d = g[(i + 1) % c][:, i] * (1 - f) + g[(i + 1) % c][:, (i + 1) % c] * f
        out += amp * (a * (1 - f[:, None]) + d * f[:, None])
        amp *= 0.5
    return (out - out.min()) / (out.max() - out.min())


def courses(rng, rows):
    """rows: (height share, mean block length share, brick). Distance to the nearest joint (px), a number per block, where it is brick."""
    y = np.arange(N)
    wob = (cloud(rng, 6, 3) - 0.5) * 7
    near, block, brick = np.full((N, N), 1e9), np.zeros((N, N)), np.zeros((N, N))
    top, k = 0, 0
    total = sum(r[0] for r in rows)
    yy, xx = np.mgrid[0:N, 0:N]
    yy, xx = (yy + wob) % N, (xx + np.roll(wob, 300, 0)) % N
    for h, long, is_brick in rows:
        h = h / total * N
        inside = (yy >= top) & (yy < top + h)
        cuts, at = [], rng.uniform(0, long * N)
        while at < N:
            cuts.append(at)
            at += long * N * (rng.uniform(0.94, 1.06) if is_brick else rng.uniform(0.6, 1.5))
        if len(cuts) > 2 and N - cuts[-1] + cuts[0] < long * N * 0.45:
            cuts.pop()
        cuts = np.array(cuts)
        i = np.searchsorted(cuts, xx) % len(cuts)
        right, left = cuts[i], cuts[i - 1]
        dx = np.minimum((right - xx) % N, (xx - left) % N)
        d = np.minimum(np.minimum(yy - top, top + h - yy), dx)
        near = np.where(inside, d, near)
        tones = rng.random(len(cuts) + 1)
        block = np.where(inside, tones[i], block)
        brick = np.where(inside, float(is_brick), brick)
        top += h
        k += 1
    return near, block, brick


def skin(name, rng, rows, joint, rough):
    near, block, brick = courses(rng, rows)
    fine, mid, big = cloud(rng, 64, 4), cloud(rng, 16, 5), cloud(rng, 4, 4)
    chip = near + (mid - 0.5) * 9 * rough + (fine - 0.5) * 4
    face = np.clip((chip - joint * 0.5) / joint, 0, 1)
    face = face * face * (3 - 2 * face)
    pits = np.clip((cloud(rng, 48, 3) - 0.72) * 8, 0, 1) * (1 - brick)
    height = face * (0.72 + 0.2 * block + 0.16 * (mid - 0.5) + 0.08 * (fine - 0.5)) - 0.22 * pits * face
    height = np.clip(height + 0.06 + (1 - face) * 0.05 * fine, 0, 1)
    tone = 0.5 + face * ((block - 0.5) * 0.34 + (mid - 0.5) * 0.22 + (fine - 0.5) * 0.16 - 0.12 * pits - 0.2 * brick) + (1 - face) * (-0.1 + 0.16 * (fine - 0.5)) + (big - 0.5) * 0.14
    edge = np.clip(1 - np.abs(chip - joint * 1.9) / (joint * 0.9), 0, 1)
    tone = np.clip(tone + edge * 0.05, 0.12, 0.88)
    smooth = np.clip(0.47 + 0.06 * (fine - 0.5) + 0.04 * face, 0, 1)
    save(np.stack([tone, height, smooth], -1), f'T_King{name}.png', LIKE + '.png.meta')
    gx, gy = [(np.roll(height, -1, a) - np.roll(height, 1, a)) * 0.5 * N * DEPTH for a in (1, 0)]
    n = np.stack([-gx, gy, np.ones_like(gx)], -1)
    save(n / np.linalg.norm(n, axis=-1, keepdims=True) * 0.5 + 0.5, f'T_King{name}_N.png', LIKE + '_N.png.meta')


def guid(name):
    return hashlib.md5(('king' + name).encode()).hexdigest()


def save(a, name, like):
    folder = os.path.join(OUT, 'Textures')
    os.makedirs(folder, exist_ok=True)
    Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)).save(os.path.join(folder, name))
    meta = open(like, encoding='utf-8').read()
    open(os.path.join(folder, name + '.meta'), 'w', encoding='utf-8', newline='\n').write(re.sub(r'guid: \w+', 'guid: ' + guid(name), meta, count=1))


def materials():
    shader = re.search(r'guid: (\w+)', open(os.path.join(GAME, 'Shaders', 'MapPainted.shader.meta')).read()).group(1)
    folder = os.path.join(OUT, 'Materials')
    os.makedirs(folder, exist_ok=True)
    for kind in sorted(set(re.findall(r'(?:Ashlar|Mixtum)_[0-9a-f]{6}(?:_(?:runs|damp|cap[0-9a-f]{6}))?', open(os.path.join(HERE, 'PartyKing.py'), encoding='utf-8').read()))):
        sort, colour, *extra = kind.split('_')
        extra = extra[0] if extra else ''
        hue = lambda h: '{r: %.4f, g: %.4f, b: %.4f' % tuple(int(h[i:i + 2], 16) / 255 for i in (0, 2, 4))
        tex = lambda slot, name: f'    - {slot}:\n        m_Texture: {{fileID: 2800000, guid: {guid(name)}, type: 3}}\n        m_Scale: {{x: 1, y: 1}}\n        m_Offset: {{x: 0, y: 0}}\n'
        numbers = dict(_DetailBump=0.03, _DetailFar=110, _DetailStrength=0.95, _DetailTile=TILES[sort], _DetailUV=0, _FloorStrength=0.8, _Ground=0, _GroundAmount=1, _GroundDrift=0.7, _Metallic=0,
                       _Mottle=0.09, _Rim=0.35, _Runs=0.6 if extra == 'runs' else 0, _Smoothness=0.2, _Wet=0.4 if extra == 'damp' else 0)
        cap = f'{hue(extra[3:])}, a: 0.85}}' if extra.startswith('cap') else '{r: 0, g: 0, b: 0, a: 0}'
        open(os.path.join(folder, f'M_King_{kind}.mat'), 'w', newline='\n').write(
            '%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!21 &2100000\nMaterial:\n  serializedVersion: 8\n  m_ObjectHideFlags: 0\n  m_CorrespondingSourceObject: {fileID: 0}\n'
            f'  m_PrefabInstance: {{fileID: 0}}\n  m_PrefabAsset: {{fileID: 0}}\n  m_Name: M_King_{kind}\n  m_Shader: {{fileID: 4800000, guid: {shader}, type: 3}}\n'
            '  m_EnableInstancingVariants: 1\n  m_CustomRenderQueue: -1\n  m_SavedProperties:\n    serializedVersion: 3\n    m_TexEnvs:\n'
            + tex('_DetailMap', f'T_King{sort}.png') + tex('_DetailNormal', f'T_King{sort}_N.png') + '    m_Ints: []\n    m_Floats:\n'
            + ''.join(f'    - {k}: {v}\n' for k, v in numbers.items()) + f'    m_Colors:\n    - _BaseColor: {hue(colour)}, a: 1}}\n    - _Cap: {cap}\n')
        print('[KingSkins]', kind)


if __name__ == '__main__':
    rng = np.random.default_rng(11)
    skin('Ashlar', rng, [(h, l, 0) for h, l in ((1.1, .17), (0.9, .2), (1.25, .22), (0.85, .15), (1.0, .19), (1.2, .2), (0.8, .16), (1.15, .21), (0.95, .18), (1.05, .2))], 5.0, 1.0)
    stones = [(0.62, .085, 0), (0.58, .08, 0), (0.66, .09, 0), (0.6, .08, 0), (0.64, .085, 0)]
    bricks = [(0.24, .1, 1)] * 4
    skin('Mixtum', rng, stones + bricks + stones[::-1] + bricks, 4.0, 0.8)
    materials()
