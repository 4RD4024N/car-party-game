"""The dyno run's four halls: a tuning shop on a wet street at night, an old brick workshop under saw-tooth glass, a wind tunnel's test cell and a
paddock under sails in the desert. A hall is as wide as its players are many, so each is one map of things that stand still (floor, street, land)
and hubs that DynoHall.cs copies and sets side by side: 'baya' and 'bayb' (one bay, 4.6 m wide, its middle the origin), 'left' and 'right' (the
ends, drawn outwards from x = 0), 'rig' (the dyno), 'cradle' and 'drum' (what its wheels stand on), 'fan', 'screen'.
The cars face +z; the player's eye is behind and to the left of the car (DynoHall's table), so z > 3 is what is looked at and no column may
stand between two bays behind that. Their hard surfaces wear Hall Floor, Hall Gloss, Hall Air and Hall Screen: MATS below becomes the .mat files."""
import math, os
from SumoPlaces import At, box, loft, tube, panel, smooth, fbm, dashes, hatch
from SumoTower import beam, boom, strip, rect, bend
from SumoKit import walk
from PartyKit import *

BAY = 4.6
HERE = os.path.dirname(os.path.abspath(__file__))
GAME = os.path.normpath(os.path.join(HERE, '..', '..', '..', 'Assets', '_Game'))
WHERE = 'Art/Arenas/Party/Dyno'


# --- materials --------------------------------------------------------------------------------------------------------------------------

def gloss(colour, smooth=0.6, metal=0.0, pattern=0, size=0.2, grime=0.3, foot=0.3, light=None):
    c = dict(_BaseColor=colour)
    if light:
        c['_EmissionColor'] = light
    return 'HallGloss', dict(_Smoothness=smooth, _Metallic=metal, _Pattern=pattern, _Size=size, _Grime=grime, _Foot=foot), c


def ground(colour, second, smooth, set_, amount, oil='0c0b0a', dust='997350', dusty=0.0, **more):
    f = dict(_Smoothness=smooth, _Set=set_, _SetAmount=amount)
    f.update({'_' + k: v for k, v in more.items()})
    return 'HallFloor', f, dict(_BaseColor=colour, _Second=second, _Oil=oil, _Dust=(dust, dusty))


CONCRETE, SCREED, ASPHALT = 9, 10, 8
MATS = {
    # floors
    'HallEpoxy': ground('838a90', '757c82', 0.92, SCREED, 0.35, Seal=0.42, Joint=4.6, JointWide=0.012, Marks=0.55, Stains=0.25, Worn=0.25, Wave=0.5, Wall=9),
    'HallOld': ground('8b8378', '9a9184', 0.56, CONCRETE, 1.0, Joint=2.3, JointWide=0.022, Patches=0.5, Marks=0.8, Stains=1.0, Worn=0.7, Wave=0.5, Wall=9.3),
    'HallResin': ground('c6ccce', 'b6bec2', 0.88, SCREED, 0.25, Seal=0.25, Joint=2.3, JointWide=0.008, Marks=0.4, Stains=0.06, Worn=0.2, Wave=0.28, Wall=8.3),
    'HallTarmac': ground('5d5651', '4a4643', 0.34, ASPHALT, 1.0, Joint=0, Patches=0.35, Marks=0.85, Stains=0.5, Worn=0.1, Wave=0, dust='b98a5e', dusty=0.8, Wall=60),
    'HallStreet': ground('3b3f46', '33363c', 0.6, ASPHALT, 0.9, Joint=0, Patches=0.5, Marks=0, Stains=0.1, Worn=0, Wave=0.1, Wet=0.95, Rain=1, Wall=300),
    # steel, paint, rubber
    'HallSteel': gloss('b9bec2', 0.66, 0.9, 1, grime=0.3),
    'HallDrum': gloss('a7adb1', 0.66, 0.9, 2, 0.022, 0.35, 0),
    'HallPlate': gloss('7d858b', 0.55, 0.8, 4, 0.085, 0.45),
    'HallChrome': gloss('d5d9dc', 0.92, 1.0, grime=0.15),
    'HallIron': gloss('3d4246', 0.45, 0.6, grime=0.5),
    # a screen that is off: it must not show the room
    'HallBlank': gloss('0d0f12', 0.22, grime=0, foot=0),
    'HallDark': gloss('17191c', 0.5, 0.0, grime=0.4),
    'HallRubber': gloss('1f2022', 0.32, 0.0, grime=0.5),
    'HallBlack': gloss('1d2024', 0.72, 0.0, grime=0.25),
    'HallGrey': gloss('5d656c', 0.6, 0.2, grime=0.4),
    'HallWhite': gloss('dfe2e2', 0.66, 0.0, grime=0.2),
    'HallRed': gloss('b3261f', 0.76, 0.0, grime=0.3),
    'HallBlue': gloss('1f4f8f', 0.74, 0.0, grime=0.3),
    'HallGreen': gloss('3f6b58', 0.55, 0.0, grime=0.6),
    'HallOrange': gloss('dd6a1c', 0.7, 0.0, grime=0.3),
    'HallYellow': gloss('e3a21c', 0.62, 0.0, grime=0.45),
    'HallCopper': gloss('b0683f', 0.7, 0.85, grime=0.4),
    'HallTiles': gloss('e9e8e2', 0.9, 0.0, 3, 0.2, 0.15, 0.4),
    'HallTilesDark': gloss('2b3a40', 0.9, 0.0, 3, 0.2, 0.15, 0.4),
    'HallPegs': gloss('343a40', 0.5, 0.2, 5, 0.06, 0.2),
    'HallSound': gloss('d4d8d9', 0.4, 0.1, 5, 0.1, 0.12),
    'HallPaneNight': gloss('0c1116', 0.95, 0.0, grime=0.1, foot=0),
    # lamps, a screen's glow: linear light
    'HallTube': gloss('ffffff', 0.5, light=(7.0, 7.4, 8.0), grime=0, foot=0),
    'HallTubeBack': gloss('15171a', 0.3, grime=0, foot=0),
    'HallTubeWarm': gloss('ffffff', 0.5, light=(7.5, 5.0, 2.6), grime=0, foot=0),
    'HallWindowWarm': gloss('1a1714', 0.9, 0, 6, 3.0, light=(2.3, 1.45, 0.75), grime=0, foot=0),
    'HallWindowCool': gloss('14171a', 0.9, 0, 6, 3.4, light=(1.0, 1.5, 1.75), grime=0, foot=0),
    'HallPaneWarm': gloss('e8c890', 0.8, light=(0.9, 0.52, 0.22), grime=0, foot=0),
    'HallPaneDay': gloss('ffffff', 0.6, light=(1.55, 1.5, 1.36), grime=0, foot=0),
    'HallNeonPink': gloss('ffffff', 0.5, light=(6.5, 0.5, 2.6), grime=0, foot=0),
    'HallNeonCyan': gloss('ffffff', 0.5, light=(0.4, 4.6, 6.0), grime=0, foot=0),
    'HallNeonOrange': gloss('ffffff', 0.5, light=(7.0, 2.1, 0.35), grime=0, foot=0),
    'HallReady': gloss('ffffff', 0.5, light=(0.3, 3.2, 0.9), grime=0, foot=0),
    'HallMonitor': ('HallScreen', dict(_Brightness=1.6), {}),
    # air
    'HallRain': ('HallAir', dict(_Strength=0.3, _Rain=1, _Soft=0.5), dict(_Color='aebed2')),
    'HallBeam': ('HallAir', dict(_Strength=0.08, _Rain=0, _Wide=4.6, _Long=9.6, _Soft=1.2), dict(_Color='ffdca6')),
}


def write_materials():
    # the lamps are drawn after the solid things: screen space reflections can't follow such thin bars and would show them in shreds
    """Writes the .mat files that are not what MATS says. Unity gives each its .meta."""
    folder = os.path.join(GAME, *WHERE.split('/'))
    os.makedirs(folder, exist_ok=True)
    for name, (shader, floats, colours) in MATS.items():
        meta = open(os.path.join(GAME, 'Shaders', shader + '.shader.meta')).read()
        guid = meta.split('guid: ')[1].split()[0]

        def colour(v):
            a = 1
            if isinstance(v, tuple) and isinstance(v[0], str):
                v, a = v
            r, g, b = [int(v[i:i + 2], 16) / 255 for i in (0, 2, 4)] if isinstance(v, str) else v
            return f'{{r: {r:.5g}, g: {g:.5g}, b: {b:.5g}, a: {a:g}}}'
        air = shader == 'HallAir'
        text = f'''%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!21 &2100000
Material:
  serializedVersion: 8
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name: {name}
  m_Shader: {{fileID: 4800000, guid: {guid}, type: 3}}
  m_Parent: {{fileID: 0}}
  m_ModifiedSerializedProperties: 0
  m_ValidKeywords: []
  m_InvalidKeywords: []
  m_LightmapFlags: 4
  m_EnableInstancingVariants: 0
  m_DoubleSidedGI: 0
  m_CustomRenderQueue: {3000 if air else 2600 if name.startswith(('HallTube', 'HallNeon')) else -1}
  stringTagMap: {{}}
  disabledShaderPasses: []
  m_LockedProperties:{' '}
  m_SavedProperties:
    serializedVersion: 3
    m_TexEnvs: []
    m_Ints: []
    m_Floats:
''' + ''.join(f'    - {k}: {v:g}\n' for k, v in sorted(floats.items())) + ('    m_Colors:\n' + ''.join(f'    - {k}: {colour(v)}\n' for k, v in sorted(colours.items())) if colours else '    m_Colors: []\n') + '  m_BuildTextureStacks: []\n  m_AllowLocking: 1\n'
        path = os.path.join(folder, name + '.mat')
        if not os.path.exists(path) or open(path, encoding='utf-8').read() != text:
            open(path, 'w', encoding='utf-8', newline='\n').write(text)


# --- small things -----------------------------------------------------------------------------------------------------------------------

class In:
    """Draws into one hub: At, whose parts are named by their material alone (one mesh each)."""

    def __init__(self, b, hub, x=0.0, y=0.0, z=0.0, yaw=0.0):
        self.b, self.hub, self.at = b, hub, At(b, x, y, z, yaw)
        self.place = (x, y, z, yaw)

    def solid(self, kind, faces, middle=None):
        self.at.solid(f'HUB_{self.hub}_a__{kind}', faces, middle)

    def sheet(self, kind, rows, uvs, far=None):
        self.at.sheet(f'HUB_{self.hub}_a__{kind}', rows, uvs, far)

    def box(self, kind, x, y, z, w, h, d, yaw=0.0, taper=0.0):
        """Its foot's middle, width along x, height, depth along z. All six sides."""
        box(self, kind, x, y, z, w, h, d, yaw, taper, bottom=True)

    def rod(self, kind, p, q, r, n=8, top=None):
        """A round bar between two points."""
        from mathutils import Vector
        p, q = Vector(p), Vector(q)
        d = (q - p).normalized()
        u = d.cross(Vector((0, 1, 0)) if abs(d.y) < 0.95 else Vector((1, 0, 0))).normalized()
        v = u.cross(d)
        s = r if top is None else top
        ring = lambda c, e: [tuple(c + (u * math.cos(a) + v * math.sin(a)) * e) for a in (2 * math.pi * i / n for i in range(n))]
        A, B = ring(p, r), ring(q, s)
        self.solid(kind, [[A[i], A[(i + 1) % n], B[(i + 1) % n], B[i]] for i in range(n)] + [A, B])

    def line(self, kind, points, r, n=6):
        for p, q in zip(points, points[1:]):
            self.rod(kind, p, q, r, n)

    def turn(self, kind, x, y, z, rows, n=16, axis='y'):
        """Turned round an axis through the point: rows of (radius, way along it), from one end to the other, over its outside."""
        put = {'y': lambda a, r, h: (x + r * math.cos(a), y + h, z + r * math.sin(a)), 'z': lambda a, r, h: (x + r * math.cos(a), y + r * math.sin(a), z + h),
               'x': lambda a, r, h: (x + h, y + r * math.cos(a), z + r * math.sin(a))}[axis]
        ang = [2 * math.pi * i / n for i in range(n)]
        for (r0, h0), (r1, h1) in zip(rows, rows[1:]):
            # the way out of this band, for a face of no certain side
            dr, dh = r1 - r0, h1 - h0
            for i in range(n):
                a, c = ang[i], ang[(i + 1) % n]
                f = [put(a, r0, h0), put(a, r1, h1), put(c, r1, h1), put(c, r0, h0)]
                if r0 < 1e-4:
                    f = [f[0], f[1], f[2]]
                elif r1 < 1e-4:
                    f = [f[0], f[1], f[3]]
                m, long = (a + c) / 2 if i < n - 1 else (a + 2 * math.pi) / 2, math.hypot(dr, dh) or 1
                behind = put(m, (r0 + r1) / 2 - dh / long * 0.5, (h0 + h1) / 2 + dr / long * 0.5)
                self.solid(kind, [f], behind)

    def tyre(self, x, y, z, r=0.34, wide=0.24, axis='y', rim=None):
        """A tyre, its middle at the point; a rim of five spokes in it."""
        w = wide / 2
        self.turn('HallRubber', x, y, z, [(r * 0.62, -w), (r * 0.9, -w * 1.02), (r, -w * 0.7), (r, w * 0.7), (r * 0.9, w * 1.02), (r * 0.62, w), (r * 0.6, 0), (r * 0.62, -w)], 16, axis)
        if rim:
            put = {'y': lambda u, v, h: (x + u, y + h, z + v), 'z': lambda u, v, h: (x + u, y + v, z + h), 'x': lambda u, v, h: (x + h, y + u, z + v)}[axis]
            s = -1 if axis != 'y' else 1
            for k in range(5):
                a = 2 * math.pi * k / 5 + 0.3
                c, e = math.cos(a), math.sin(a)
                q = [put(r * 0.1 * c - j * e, r * 0.1 * e + j * c, s * w * 0.4) for j in (-0.025, 0.025)] + [put(r * 0.62 * c - j * e, r * 0.62 * e + j * c, s * w * 0.75) for j in (0.05, -0.05)]
                t = [put(r * 0.1 * c - j * e, r * 0.1 * e + j * c, s * w * 0.1) for j in (-0.025, 0.025)] + [put(r * 0.62 * c - j * e, r * 0.62 * e + j * c, s * w * 0.4) for j in (0.05, -0.05)]
                self.solid(rim, [q, t] + [[q[i], q[(i + 1) % 4], t[(i + 1) % 4], t[i]] for i in range(4)])
            self.turn(rim, x, y, z, [(0, s * w * 0.5), (r * 0.14, s * w * 0.48), (r * 0.14, 0)], 8, axis)
            self.turn(rim, x, y, z, [(r * 0.62, s * w * 0.95), (r * 0.58, s * w * 0.8), (r * 0.58, 0)], 16, axis)

    def monitor(self, x, y, z, yaw, w=0.62, h=0.38, tilt=0.0):
        o = In(self.b, self.hub, *self.world(x, y, z), self.place[3] + yaw)
        o.box('HallBlack', 0, -h / 2 - 0.02, 0.025, w + 0.04, h + 0.04, 0.045)
        q = [[(-w / 2, -h / 2, -0.002), (w / 2, -h / 2, -0.002)], [(-w / 2, h / 2, -0.002), (w / 2, h / 2, -0.002)]]
        o.sheet('HallMonitor', q, [[(0, 0), (1, 0)], [(0, 1), (1, 1)]], (0, 0, 1))

    def world(self, x, y, z):
        return self.at.p((x, y, z))


def hose(o, kind, points, r, ring=0.09):
    """A ribbed hose through points."""
    line = []
    for i in range(len(points) - 1):
        p0, p1, p2, p3 = points[max(i - 1, 0)], points[i], points[i + 1], points[min(i + 2, len(points) - 1)]
        m = max(2, int(math.dist(p1, p2) / ring))
        for k in range(m):
            t = k / m
            line.append(tuple(0.5 * (2 * p1[a] + (p2[a] - p0[a]) * t + (2 * p0[a] - 5 * p1[a] + 4 * p2[a] - p3[a]) * t * t + (3 * p1[a] - p0[a] - 3 * p2[a] + p3[a]) * t ** 3) for a in range(3)))
    line.append(points[-1])
    for i, (p, q) in enumerate(zip(line, line[1:])):
        o.rod(kind, p, q, r if i % 2 else r * 0.86, 8, r * 0.86 if i % 2 else r)


def bottle(o, x, y, z, kind, r=0.05, h=0.22):
    o.turn(kind, x, y, z, [(r, 0), (r, h * 0.72), (r * 0.35, h * 0.86), (r * 0.35, h), (0, h)], 8)


def chest(o, x, z, kind, w=1.1, h=1.0, yaw=0.0):
    """A roller cabinet: drawers with their handles, castors, a rubber top."""
    c = In(o.b, o.hub, *o.world(x, 0, z), o.place[3] + yaw)
    c.box(kind, 0, 0.12, 0, w, h - 0.15, 0.5)
    c.box('HallRubber', 0, h - 0.03, 0, w + 0.03, 0.03, 0.53)
    up, rows = 0.15, (0.26, 0.2, 0.14, 0.12, 0.1)
    for t in rows:
        t *= (h - 0.2) / sum(rows)
        c.box(kind, 0, up + 0.01, -0.262, w - 0.06, t - 0.02, 0.03)
        c.box('HallChrome', 0, up + t - 0.055, -0.285, w - 0.16, 0.022, 0.03)
        up += t
    for a in (-1, 1):
        for e in (-1, 1):
            c.turn('HallRubber', a * (w / 2 - 0.1), 0.06, e * 0.17, [(0.06, -0.025), (0.06, 0.025), (0, 0.025)], 8, 'x')


def i_beam(o, kind, p, q, h=0.3, w=0.2):
    """A rolled joist lying along x or z."""
    along_x = abs(q[0] - p[0]) > abs(q[2] - p[2])
    m, long = [(a + c) / 2 for a, c in zip(p, q)], math.dist(p, q)
    for up, wide, t in ((0, w, 0.03), (0.03, 0.025, h - 0.06), (h - 0.03, w, 0.03)):
        o.box(kind, m[0], m[1] + up, m[2], long if along_x else wide, t, wide if along_x else long)


# --- the dyno ---------------------------------------------------------------------------------------------------------------------------

def dyno(b, frame='HallGrey', edge='HallYellow', strap='HallOrange', fan=True, hose_to=(2.12, 8.7), desk='HallBlack', board=True):
    """Four drums to a car, two to an axle, on cradles that the game runs to the car's wheelbase; everything round them stands still. The deck
    is 0.5 up, its slots are where the cradles go: 0.63 to 2.02 m from the middle."""
    o = In(b, 'rig')
    for s in (-1, 1):
        o.box(frame, s * 1.62, 0, 0, 0.3, 0.47, 5.3)
        o.box('HallPlate', s * 1.6, 0.47, 0, 0.36, 0.03, 5.36)
        o.box(edge, s * 1.775, 0.30, 0, 0.02, 0.10, 5.2)
        for k in range(6):
            o.box('HallDark', s * 1.772, 0.07, -2.1 + k * 0.84, 0.02, 0.17, 0.5)
        # the rails the cradles run on
        o.box('HallSteel', s * 1.28, 0.12, 0, 0.1, 0.09, 5.0)
        o.box('HallIron', s * 1.28, 0.04, 0, 0.2, 0.08, 5.0)
    o.box('HallDark', 0, 0.005, 0, 2.94, 0.03, 5.1)
    for e in (-1, 1):
        o.box(frame, 0, 0, e * 2.58, 3.3, 0.47, 0.14)
        o.box('HallPlate', 0, 0.44, e * 2.34, 2.94, 0.055, 0.62)
        o.box('HallIron', 0, 0.3, e * 2.1, 2.94, 0.14, 0.08)
        o.box('HallIron', 0, 0.3, e * 0.55, 2.94, 0.14, 0.08)
    o.box('HallPlate', 0, 0.44, 0, 2.94, 0.055, 1.24)
    # the brake between the axles, under its cover, and its cooling on the side
    o.box('HallIron', 0, 0.08, 0, 1.5, 0.34, 0.8)
    o.box(frame, 2.0, 0.06, -0.2, 0.42, 0.46, 1.3)
    o.box(edge, 2.0, 0.52, -0.2, 0.44, 0.03, 1.32)
    for k in range(7):
        o.box('HallIron', 2.222, 0.12, -0.74 + k * 0.18, 0.03, 0.34, 0.07)
    # ramps, one for each side's wheels
    for s in (-1, 1):
        x0, x1 = s * 0.8 - 0.34, s * 0.8 + 0.34
        a, c = (0.5, -2.64), (0.02, -4.55)
        A, B = [[(x, h, z) for h, z in (a, c, (0.0, c[1]), (0.0, a[1]))] for x in (x0, x1)]
        o.solid('HallPlate', [[A[0], A[1], B[1], B[0]]], (s * 0.8, 0, -2.7))
        for f in (A, B):
            o.solid(frame, [f], (s * 0.8, 0.1, -3.2))
        for x in (x0, x1):
            q = [(x - 0.03, a[0] + 0.012, a[1]), (x + 0.03, a[0] + 0.012, a[1]), (x + 0.03, c[0] + 0.012, c[1]), (x - 0.03, c[0] + 0.012, c[1])]
            o.solid(edge, [q], (x, -3, -3.4))
    # straps: an anchor at each corner, a ratchet, the webbing going in under the car
    for s in (-1, 1):
        for e in (-1, 1):
            o.turn('HallIron', s * 1.36, 0.47, e * 2.4, [(0.1, 0), (0.1, 0.05), (0.055, 0.07), (0.05, 0.3), (0, 0.31)], 10)
            p, q = (s * 1.36, 0.72, e * 2.4), (s * 0.55, 0.78, e * 1.72)
            m = tuple(u + (v - u) * 0.3 for u, v in zip(p, q))
            panel(o, strap, [(p[0], p[1] - 0.025, p[2]), (p[0], p[1] + 0.025, p[2]), (q[0], q[1] + 0.025, q[2]), (q[0], q[1] - 0.025, q[2])], 0.012)
            o.box('HallSteel', m[0], m[1] - 0.04, m[2], 0.14, 0.08, 0.07, s * e * 40)
    if fan:
        blower(o, edge)
    # the exhaust goes into a hose, along the floor to the wall
    o.turn('HallSteel', 0.5, 0.74, -2.95, [(0.2, 0.28), (0.13, 0), (0.12, -0.1), (0, -0.1)], 12, 'z')
    o.rod('HallIron', (0.5, 0.0, -3.0), (0.5, 0.64, -3.0), 0.03, 6)
    o.turn('HallIron', 0.5, 0, -3.0, [(0.2, 0), (0.2, 0.03), (0, 0.04)], 10)
    x, z = hose_to
    hose(o, 'HallRubber', [(0.5, 0.74, -3.02), (0.62, 0.66, -3.35), (1.15, 0.2, -3.5), (1.9, 0.13, -3.05), (2.16, 0.13, -2.0), (2.34, 0.13, -0.4), (2.3, 0.13, 1.6), (x - 0.06, 0.13, 4.0), (x, 0.13, z)], 0.12)
    console(In(b, 'rig', -1.86, 0, 3.62, -38), desk)
    if board:
        # where the bay's name and power stand (the words and the bar are the game's)
        for s in (-1, 1):
            o.box('HallIron', s * 1.2, 0, 5.62, 0.12, 2.3, 0.12)
            o.box('HallIron', s * 1.2, 0, 5.62, 0.3, 0.04, 0.7)
        telemetry(o, 0, 2.74, 5.6)


def telemetry(o, x, y, z, w=3.0, h=1.12):
    o.box('HallBlack', x, y - h / 2, z + 0.06, w, h, 0.1)
    o.box('HallBlank', x, y - h / 2 + 0.06, z + 0.008, w - 0.12, h - 0.12, 0.01)
    for s in (-1, 1):
        o.box('HallSteel', x + s * (w / 2 + 0.02), y - h / 2 - 0.02, z + 0.05, 0.05, h + 0.04, 0.14)


def blower(o, colour, z=4.25, y=1.2, r=0.74):
    """The fan that stands for the road's wind: a drum on a trolley, a wire guard before it."""
    o.turn(colour, 0, y, z, [(r, 0.3), (r + 0.05, 0.3), (r + 0.06, 0.2), (r + 0.02, -0.16), (r + 0.1, -0.3), (r + 0.06, -0.33), (r, -0.2), (r - 0.01, 0.3)], 28, 'z')
    for k, q in enumerate((0.18, 0.34, 0.5, 0.66)):
        o.turn('HallChrome', 0, y, z - 0.27, [(q - 0.011, 0), (q, -0.011), (q + 0.011, 0), (q, 0.011), (q - 0.011, 0)], 24, 'z')
    for k in range(8):
        a = math.pi * k / 4
        o.rod('HallChrome', (0.05 * math.cos(a), y + 0.05 * math.sin(a), z - 0.29), ((r + 0.05) * math.cos(a), y + (r + 0.05) * math.sin(a), z - 0.27), 0.011, 5)
    o.turn('HallIron', 0, y, z + 0.1, [(0, -0.1), (0.15, -0.1), (0.17, 0.0), (0.17, 0.28), (0.1, 0.32), (0, 0.32)], 12, 'z')
    for s in (-1, 1):
        o.rod('HallIron', (s * 0.17, y, z + 0.18), (s * r, y, z + 0.18), 0.03, 6)
        o.rod('HallIron', (s * (r - 0.06), y - 0.42, z), (s * 0.78, 0.14, z - 0.38), 0.04, 8)
        o.rod('HallIron', (s * (r - 0.06), y - 0.42, z), (s * 0.78, 0.14, z + 0.38), 0.04, 8)
        o.rod('HallIron', (s * 0.78, 0.14, z - 0.5), (s * 0.78, 0.14, z + 0.5), 0.045, 8)
        for e in (-1, 1):
            o.turn('HallRubber', s * 0.78, 0.08, z + e * 0.45, [(0, -0.03), (0.08, -0.03), (0.08, 0.03), (0, 0.03)], 10, 'x')
    o.rod('HallIron', (-0.78, 0.14, z), (0.78, 0.14, z), 0.04, 8)
    hose(o, 'HallRubber', [(0.1, y - 0.1, z + 0.4), (0.3, 0.5, z + 0.7), (0.9, 0.05, z + 0.8), (1.9, 0.04, z + 0.5)], 0.028, 0.3)


def console(o, colour):
    """The operator's desk: two screens, a keyboard, the box that reads the drums, a stool."""
    o.box(colour, 0, 0.1, 0.05, 1.0, 0.78, 0.5)
    o.box('HallSteel', 0, 0.88, -0.02, 1.12, 0.035, 0.68)
    o.box('HallDark', 0, 0.2, -0.206, 0.9, 0.5, 0.02)
    for k in range(4):
        o.box('HallGrey', -0.16, 0.24 + k * 0.11, -0.222, 0.5, 0.085, 0.02)
        o.box('HallReady', 0.28, 0.27 + k * 0.11, -0.222, 0.05, 0.02, 0.02)
    o.box('HallIron', 0, 0.9, 0.2, 0.1, 0.34, 0.06)
    o.monitor(-0.02, 1.36, 0.1, 0, 0.74, 0.44)
    o.monitor(0.62, 1.3, 0.02, 32, 0.46, 0.34)
    o.rod('HallIron', (0.1, 1.2, 0.2), (0.58, 1.2, 0.1), 0.025, 6)
    o.box('HallBlack', -0.08, 0.917, -0.16, 0.46, 0.02, 0.16)
    o.box('HallBlack', 0.3, 0.917, -0.15, 0.07, 0.03, 0.11)
    bottle(o, 0.44, 0.915, 0.02, 'HallRed', 0.04, 0.14)
    for a in (-0.42, 0.42):
        for e in (-0.14, 0.24):
            o.turn('HallRubber', a, 0.05, e, [(0, -0.02), (0.05, -0.02), (0.05, 0.02), (0, 0.02)], 8, 'x')


def moving(b, fan='small'):
    # one material each: there are four drums and two cradles to a car
    o = In(b, 'drum')
    o.turn('HallDrum', 0, 0, 0, [(0, -1.2), (0.05, -1.2), (0.05, -1.14), (0.155, -1.14), (0.17, -1.12), (0.17, -0.26), (0.13, -0.24), (0.13, 0.24), (0.17, 0.26), (0.17, 1.12), (0.155, 1.14), (0.05, 1.14), (0.05, 1.2), (0, 1.2)], 20, 'x')
    c = In(b, 'cradle')
    # drums lie 0.153 over this hub's height and 0.29 before and behind it (DynoHall)
    for s in (-1, 1):
        c.box('HallIron', s * 1.28, -0.17, 0, 0.13, 0.2, 1.02)
        for e in (-1, 1):
            c.turn('HallIron', s * 1.28, 0.153, e * 0.29, [(0, -0.075), (0.075, -0.075), (0.1, -0.05), (0.1, 0.05), (0.075, 0.075), (0, 0.075)], 12, 'x')
            c.box('HallIron', s * 1.28, 0.02, e * 0.29, 0.1, 0.1, 0.2)
    c.box('HallIron', 0, -0.17, 0, 2.5, 0.09, 0.2)
    f = In(b, 'fan')
    n, r, out = (6, 0.68, 0.14) if fan == 'small' else (9, 1.93, 0.56)
    for k in range(n):
        a = 2 * math.pi * k / n
        rows = []
        for i in range(5):
            t = i / 4
            q = out + (r - out) * t
            wide, twist = (0.17 if fan == 'small' else 0.42) * (0.75 + 0.5 * t) * (1 - 0.35 * max(0, t - 0.7) / 0.3), math.radians(52 - 30 * t)
            lean = a + 0.22 * t
            row = []
            for e in (-1, 1):
                off, deep = e * wide * math.cos(twist), e * wide * math.sin(twist)
                row.append((q * math.cos(lean) - off * math.sin(lean), q * math.sin(lean) + off * math.cos(lean), deep))
            rows.append(row)
        for p, q in zip(rows, rows[1:]):
            m = [sum(v[i] for v in p + q) / 4 for i in range(3)]
            for side in (0.02, -0.02):
                f.solid('HallOrange' if fan == 'small' else 'HallGrey', [[p[0], p[1], q[1], q[0]]], (m[0], m[1], m[2] + side * 50))
        if fan != 'small':
            p = rows[-1]
            s = [tuple(v * 0.9 + 0 if i < 2 else v for i, v in enumerate(u)) for u in p]
            for side in (1, -1):
                f.solid('HallOrange', [[(u[0], u[1], u[2] - 0.01 * side) for u in (p[0], p[1], s[1], s[0])]], (p[0][0], p[0][1], side * 50))
    if fan == 'small':
        f.turn('HallBlack', 0, 0, 0, [(0, -0.1), (0.1, -0.07), (0.15, 0.0), (0.15, 0.08), (0, 0.08)], 12, 'z')
    else:
        f.turn('HallWhite', 0, 0, 0, [(0, -0.75), (0.2, -0.66), (0.4, -0.42), (0.54, -0.1), (0.58, 0.3), (0, 0.3)], 24, 'z')
        # a stripe on the nose, so its turning shows
        for s in (0, 1):
            a = math.pi * s
            f.box('HallOrange', 0.3 * math.cos(a) - 0.0, 0.3 * math.sin(a) - 0.06, -0.52, 0.12, 0.12, 0.1)


def big_screen(b, arms=2.2, body='HallBlack', back='HallIron'):
    """The player's screen: 8.5 by 2.9, its middle the origin, its picture the game's. Hung from above."""
    o = In(b, 'screen')
    o.box('HallBlank', 0, -1.45, 0.03, 8.5, 2.9, 0.06)
    for s in (-1, 1):
        o.box(body, 0, s * 1.56 - 0.11, 0.0, 9.0, 0.22, 0.26)
        o.box(body, s * 4.38, -1.5, 0.0, 0.24, 3.0, 0.26)
        o.box('HallSteel', s * 2.9, 1.6, 0.16, 0.22, arms, 0.16)
        o.box('HallSteel', s * 2.9, -1.4, 0.2, 0.26, 3.0, 0.12)
    o.box(back, 0, -1.3, 0.14, 8.2, 2.6, 0.16)
    for k in range(6):
        o.box(back, -3.4 + k * 1.36, -1.0, 0.26, 0.9, 2.0, 0.06)


def plain(b, kind):
    """The sumo maps' material of this name without the light they draw round outlines: along a long inside wall it is a white veil."""
    of = os.path.join(GAME, 'Art', 'Arenas', 'Sumo', 'Materials', f'Sumo_{kind}.mat')
    if not os.path.exists(of):
        print(f'[Party] line: {kind} has no material yet: build the map in Unity once, then here again')
        return
    text = open(of, encoding='utf-8').read().replace(f'm_Name: Sumo_{kind}', f'm_Name: Inside_{kind}').replace('- _Rim: 1\n', '- _Rim: 0\n')
    path = os.path.join(GAME, *WHERE.split('/'), f'Inside_{kind}.mat')
    if not os.path.exists(path) or open(path, encoding='utf-8').read() != text:
        open(path, 'w', encoding='utf-8', newline='\n').write(text)
    b.material(kind, f'{WHERE}/Inside_{kind}')


def finish(b, **air):
    for name in MATS:
        b.material(name, f'{WHERE}/{name}')
    for hub in ('baya', 'bayb', 'left', 'right', 'rig', 'cradle', 'drum', 'fan', 'screen'):
        b.hub(hub, 0, 0, 0)
    for kind in sorted({name.split('__')[1] for name in b.parts if name.startswith('HUB_')} - set(MATS)):
        plain(b, kind)
    b.air = air
    write_materials()


def floor(b, kind, x, z0, z1, ground='Concrete', extra=()):
    """One floor as wide as the widest hall, a grid fine enough for its lamps."""
    b.lay([dict(poly=rect(-x, z0, x, z1), y=0)])
    for i in range(int(2 * x // 8)):
        a, c = -x + i * 2 * x / int(2 * x // 8), -x + (i + 1) * 2 * x / int(2 * x // 8)
        b.face(f'FLOOR_{ground}_hall__{kind}', [(a, 0, z0), (a, 0, z1), (c, 0, z1), (c, 0, z0)])


def flat(o, kind, x0, z0, x1, z1, y=0.006):
    """Paint on the floor."""
    o.solid(kind, [[(x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1)]], ((x0 + x1) / 2, y - 1, (z0 + z1) / 2))


# --- the tuning shop ---------------------------------------------------------------------------------------------------------------------

G_WALL, G_HIGH = 9.0, 7.4


def hexagons(o, y, z0, z1, r=0.92, kind='HallTube', wide=2.0):
    """Honeycomb lamps hung under the ceiling, one tube to a side."""
    seen = set()
    dx, dz = r * math.sqrt(3), r * 1.5
    for j in range(-9, 9):
        for i in range(-4, 5):
            cx, cz = (i + 0.5 * (j % 2)) * dx, j * dz
            if abs(cx) > wide or not z0 + r <= cz <= z1 - r:
                continue
            p = [(cx + r * math.sin(a), cz + r * math.cos(a)) for a in (math.pi * k / 3 for k in range(6))]
            for a, c in zip(p, p[1:] + p[:1]):
                key = tuple(sorted(((round(a[0], 2), round(a[1], 2)), (round(c[0], 2), round(c[1], 2)))))
                if key in seen:
                    continue
                seen.add(key)
                yaw = math.degrees(math.atan2(-(c[1] - a[1]), c[0] - a[0]))
                m = ((a[0] + c[0]) / 2, (a[1] + c[1]) / 2)
                box(o, kind, m[0], y, m[1], r * 0.9, 0.045, 0.05, yaw, bottom=True)
                box(o, 'HallTubeBack', m[0], y + 0.045, m[1], r * 0.94, 0.03, 0.08, yaw, bottom=True)
    return seen


def garage_shell(o, x0=-BAY / 2, x1=BAY / 2):
    """Roof and back wall over a stretch of x."""
    m, w = (x0 + x1) / 2, x1 - x0
    o.box('Corrugated_34393f', m, G_HIGH, -1, w, 0.16, 20.4)
    o.box('Plaster_565d64', m, 0, -11.1, w, G_HIGH, 0.2)
    o.box('HallBlack', m, 0, -10.98, w, 1.1, 0.06)
    for z in (-8, -4, 0, 4, 8):
        i_beam(o, 'Metal_4b535a', (x0, G_HIGH - 0.3, z), (x1, G_HIGH - 0.3, z), 0.3, 0.18)
    # services: a duct, a pipe, a cable tray
    o.rod('HallSteel', (x0, 6.5, 5.4), (x1, 6.5, 5.4), 0.3, 14)
    o.turn('HallSteel', m, 6.5, 5.4, [(0.3, -0.05), (0.33, -0.05), (0.33, 0.05), (0.3, 0.05)], 14, 'x')
    o.rod('HallRed', (x0, 6.85, 3.0), (x1, 6.85, 3.0), 0.055, 8)
    o.box('HallIron', m, 6.4, 7.0, w, 0.04, 0.4)
    # paint on the floor: the walk along the benches
    flat(o, 'HallOrange', x0, 6.08, x1, 6.2)


def column_g(o, x):
    o.box('Concrete_8a8f92', x, 0, G_WALL - 0.02, 0.62, G_HIGH, 0.62)
    o.box('HallYellow', x, 0, G_WALL - 0.02, 0.66, 1.1, 0.66)
    o.box('HallDark', x, 0.34, G_WALL - 0.02, 0.67, 0.22, 0.67)
    o.box('HallDark', x, 0.78, G_WALL - 0.02, 0.67, 0.22, 0.67)
    i_beam(o, 'Metal_4b535a', (x, G_HIGH - 0.56, -11), (x, G_HIGH - 0.56, G_WALL), 0.34, 0.22)


def street_door(o, high=4.1):
    """Rolled up: the street stands open behind it."""
    h = BAY / 2 - 0.3
    o.box('Plaster_5d656d', 0, high + 0.5, G_WALL, 2 * h, G_HIGH - high - 0.5, 0.3)
    o.turn('HallSteel', 0, high + 0.3, G_WALL - 0.34, [(0, -h), (0.3, -h), (0.3, h), (0, h)], 16, 'x')
    o.box('HallIron', 0, high + 0.6, G_WALL - 0.3, 2 * h, 0.05, 0.7)
    o.box('Corrugated_59626a', 0, high - 0.16, G_WALL, 2 * h - 0.1, 0.5, 0.06)
    o.box('HallYellow', 0, high - 0.24, G_WALL, 2 * h - 0.1, 0.1, 0.1)
    for s in (-1, 1):
        o.box('HallSteel', s * (h - 0.04), 0, G_WALL, 0.1, high + 0.3, 0.2)
    o.box('HallIron', 0, 0.002, G_WALL + 0.05, 2 * h, 0.012, 0.3)
    for k in range(20):
        o.box('HallDark', -h + 0.1 + k * (2 * h - 0.2) / 19, 0.01, G_WALL + 0.05, 0.05, 0.012, 0.26)
    # the lamp over the door, outside, and a canopy
    o.box('HallBlack', 0, high + 0.55, G_WALL + 0.9, 2 * h + 0.5, 0.08, 1.6)
    o.box('HallTubeWarm', 0, high + 0.5, G_WALL + 1.2, 2.6, 0.05, 0.08)


def tool_wall(o):
    """Tiles, a pegboard of tools, the long bench under it, wheels on the wall above."""
    h = BAY / 2 - 0.3
    z = G_WALL - 0.15
    o.box('Plaster_5d656d', 0, 0, G_WALL, 2 * h, G_HIGH, 0.3)
    o.box('HallTilesDark', 0, 0, z - 0.01, 2 * h, 3.3, 0.02)
    o.box('HallPegs', 0, 1.22, z - 0.05, 3.5, 1.5, 0.04)
    for s in (-1, 1):
        o.box('HallTube', s * 1.0, 2.84, z - 0.3, 1.5, 0.05, 0.06)
        o.box('HallBlack', s * 1.0, 2.89, z - 0.24, 1.6, 0.05, 0.26)
    # spanners by size, screwdrivers, hammers, rings
    for k in range(11):
        x, l = -1.6 + k * 0.13, 0.2 + k * 0.03
        o.box('HallChrome', x, 2.5 - l, z - 0.09, 0.032, l, 0.02)
        o.turn('HallChrome', x, 2.52, z - 0.09, [(0.05, -0.012), (0.05, 0.012), (0, 0.012)], 8, 'z')
        o.box('HallChrome', x, 2.5 - l - 0.06, z - 0.09, 0.08, 0.07, 0.02)
    for k in range(7):
        x = 0.0 + k * 0.11
        o.rod(('HallRed', 'HallBlue', 'HallYellow')[k % 3], (x, 2.52, z - 0.1), (x, 2.36, z - 0.1), 0.02, 6)
        o.rod('HallChrome', (x, 2.36, z - 0.1), (x, 2.16, z - 0.1), 0.009, 5)
    for k in range(3):
        x = 0.98 + k * 0.27
        o.rod('Wood_9b7440', (x, 1.9, z - 0.1), (x, 2.4, z - 0.1), 0.017, 6)
        o.box('HallIron', x, 2.38, z - 0.1, 0.17, 0.07, 0.06)
    for k in range(5):
        o.turn('HallCopper' if k % 2 else 'HallSteel', -1.5 + k * 0.28, 1.55, z - 0.09, [(0.07 + k * 0.012, -0.01), (0.09 + k * 0.012, -0.01), (0.09 + k * 0.012, 0.01), (0.07 + k * 0.012, 0.01)], 12, 'z')
    for k in range(4):
        o.box(('HallRed', 'HallOrange')[k % 2], 0.35 + k * 0.36, 1.36, z - 0.13, 0.28, 0.16, 0.12)
    # the bench
    o.box('Wood_a5793f', 0, 0.9, z - 0.42, 3.7, 0.07, 0.8)
    for x, c in ((-1.3, 'HallRed'), (0.0, 'HallRed'), (1.3, 'HallRed')):
        o.box(c, x, 0.1, z - 0.4, 1.15, 0.8, 0.68)
        for k in range(4):
            o.box('HallChrome', x, 0.24 + k * 0.19, z - 0.752, 0.9, 0.022, 0.03)
            o.box('HallDark', x, 0.15 + k * 0.19, z - 0.742, 1.1, 0.008, 0.01)
    # a vice, a turbo waiting, bottles
    o.box('HallBlue', -1.45, 0.97, z - 0.6, 0.16, 0.14, 0.3)
    o.box('HallIron', -1.45, 1.06, z - 0.78, 0.2, 0.1, 0.05)
    o.rod('HallSteel', (-1.6, 1.0, z - 0.86), (-1.3, 1.0, z - 0.86), 0.012, 5)
    o.turn('HallSteel', 0.1, 1.13, z - 0.5, [(0, -0.12), (0.07, -0.12), (0.16, -0.04), (0.17, 0.04), (0.1, 0.08), (0, 0.08)], 16, 'z')
    o.turn('HallCopper', 0.1, 1.13, z - 0.36, [(0.1, -0.06), (0.15, -0.02), (0.15, 0.08), (0, 0.1)], 14, 'z')
    for k in range(6):
        bottle(o, 1.0 + k * 0.12, 0.97, z - 0.25 - 0.1 * (k % 2), ('HallYellow', 'HallBlue', 'HallBlack')[k % 3])
    # wheels to choose from
    for k, c in enumerate(('HallChrome', 'HallCopper', 'HallWhite', 'HallOrange')):
        o.tyre(-1.35 + k * 0.9, 3.95, z - 0.16, 0.36, 0.24, 'z', c)
        o.box('HallIron', -1.35 + k * 0.9, 3.5, z - 0.1, 0.5, 0.05, 0.3)


def garage(b):
    floor(b, 'HallEpoxy', 27, -11, G_WALL + 0.15)
    for hub, back in (('baya', street_door), ('bayb', tool_wall)):
        o = In(b, hub)
        garage_shell(o)
        column_g(o, -BAY / 2)
        back(o)
        hexagons(o, 4.95, -6.3, 0.9)
        for x, z in ((-1.9, -6.0), (1.9, -6.0), (-1.9, 0.2), (1.9, 0.2)):
            o.rod('HallIron', (x * 0.84, 5.0, z), (x * 0.84, G_HIGH, z), 0.012, 4)
        # the bay's own paint: a box round the dyno
        for s in (-1, 1):
            flat(o, 'HallWhite', s * 2.06 - 0.05, -5.2, s * 2.06 + 0.05, 5.1)
        flat(o, 'HallWhite', -2.11, -5.3, 2.11, -5.2)
        flat(o, 'HallWhite', -2.11, 5.1, 2.11, 5.2)
    # the office behind its glass
    o = In(b, 'left')
    garage_shell(o, -4.6, 0)
    o.box('Plaster_5d656d', -2.3, 0, G_WALL, 4.6, G_HIGH, 0.3)
    o.box('Plaster_565d64', -4.5, 0, -1, 0.2, G_HIGH, 20.2)
    o.box('HallTilesDark', -2.4, 0, 5.5, 4.0, 1.0, 0.16)
    o.box('HallWindowWarm', -2.4, 1.0, 5.62, 3.9, 1.9, 0.02)
    o.box('Plaster_5d656d', -2.4, 2.9, 5.5, 4.0, 0.5, 0.16)
    for x in (-4.3, -3.05, -1.75, -0.45):
        o.box('HallBlack', x, 1.0, 5.5, 0.07, 1.9, 0.18)
    o.box('HallBlack', -2.4, 0.97, 5.48, 4.0, 0.07, 0.24)
    o.box('HallBlack', -2.4, 2.86, 5.48, 4.0, 0.07, 0.24)
    o.box('HallDark', -3.6, 1.05, 5.58, 0.5, 0.75, 0.05)
    o.box('HallDark', -1.1, 1.05, 5.58, 0.8, 0.45, 0.05)
    # a car under its cover along the side, shelves of tyres
    covered(In(b, 'left', -3.0, 0, -0.8, 4), 'Fabric_7d2a26')
    for k in range(3):
        tyre_shelf(In(b, 'left', -4.0, 0, -4.6 - k * 1.9, 90))
    o.box('HallNeonOrange', -4.37, 3.3, -0.6, 0.05, 0.07, 4.4)
    o.box('HallNeonOrange', -4.37, 3.0, -0.6, 0.05, 0.07, 3.4)
    o = In(b, 'right')
    garage_shell(o, 0, 4.6)
    column_g(o, 0)
    o.box('Plaster_5d656d', 2.3, 0, G_WALL, 4.6, G_HIGH, 0.3)
    o.box('HallTilesDark', 2.3, 0, G_WALL - 0.16, 4.6, 3.3, 0.02)
    o.box('Plaster_565d64', 4.5, 0, -1, 0.2, G_HIGH, 20.2)
    for k in range(4):
        tyre_shelf(In(b, 'right', 4.0, 0, 4.2 - k * 1.9, -90))
    lift(In(b, 'right', 2.5, 0, -5.4, 0))
    chest(o, 1.0, 8.3, 'HallBlue', 1.3, 1.1)
    chest(o, 2.5, 8.3, 'HallRed', 1.3, 1.1)
    compressor(In(b, 'right', 3.7, 0, 8.0, 0))
    o.box('HallNeonCyan', 4.37, 3.5, 0, 0.05, 0.07, 6.4)
    dyno(b, 'HallGrey', 'HallOrange', 'HallRed', hose_to=(2.05, 8.4), desk='HallRed')
    moving(b)
    big_screen(b, 1.4)
    street(b)
    finish(b, style='Night', sun=[38, 205, 0], sunColour='7F9ACB', sunPower=0.35, fog='18212F', haze=0.006, sky='0A111D', above='59606C', side='4E535D', under='403D3C', reach=420)


def tyre_shelf(o, rows=3):
    """Racking with tyres on edge, looking along -z."""
    for a in (-0.85, 0.85):
        for e in (-0.22, 0.22):
            o.box('HallBlue', a, 0, e, 0.06, 2.9, 0.06)
    for k in range(rows):
        y = 0.16 + k * 0.92
        for e in (-0.17, 0.17):
            o.box('HallOrange', 0, y, e, 1.75, 0.08, 0.05)
        for i in range(6):
            o.tyre(-0.68 + i * 0.27, y + 0.37, 0, 0.33, 0.22, 'x')


def covered(o, cloth):
    """A car under a cover: the cloth shows its shape."""
    prof = [(-2.25, 0.55, 0.80), (-2.1, 0.78, 0.86), (-1.5, 0.92, 0.90), (-1.0, 1.22, 0.84), (-0.45, 1.38, 0.74), (0.35, 1.38, 0.72), (0.95, 1.05, 0.84), (1.5, 0.92, 0.90), (2.05, 0.78, 0.88), (2.3, 0.5, 0.78)]
    def at(z):
        k = max(i for i in range(len(prof) - 1) if prof[i][0] <= z)
        p0, p1, p2, p3 = (prof[min(max(k + i, 0), len(prof) - 1)] for i in (-1, 0, 1, 2))
        t = (z - p1[0]) / (p2[0] - p1[0])
        return [0.5 * (2 * p1[a] + (p2[a] - p0[a]) * t + (2 * p0[a] - 5 * p1[a] + 4 * p2[a] - p3[a]) * t * t + (3 * p1[a] - p0[a] - 3 * p2[a] + p3[a]) * t ** 3) for a in (1, 2)]
    rows, n, m = [], 26, 18
    for k in range(n + 1):
        z = prof[0][0] + (prof[-1][0] - prof[0][0]) * k / n * 0.9999
        top, half = at(z)
        row = []
        for i in range(m + 1):
            a = math.pi * i / m
            c, s = math.cos(a), math.sin(a)
            y = max(0.03, top * abs(s) ** 0.62)
            # it hangs in folds towards the floor
            fold = (0.05 + 0.05 * math.sin(k * 2.1 + i)) * max(0, 1 - y / 0.5)
            row.append((-math.copysign(abs(c) ** 0.55, c) * (half * (1 - 0.16 * max(0, y - 0.8)) + fold), y, z))
        rows.append(row)
    for p, q in zip(rows, rows[1:]):
        for i in range(m):
            o.solid(cloth, [[p[i], p[i + 1], q[i + 1], q[i]]], (0, 0.3, (p[0][2] + q[0][2]) / 2))
    for r in (rows[0], rows[-1]):
        o.solid(cloth, [r], (0, 0.4, 0))


def lift(o):
    """A two-post lift with its arms down."""
    for s in (-1, 1):
        o.box('HallYellow', s * 1.5, 0, 0, 0.3, 3.4, 0.4)
        o.box('HallIron', s * 1.5, 0, 0, 0.6, 0.05, 1.0)
        for e in (-1, 1):
            o.rod('HallIron', (s * 1.35, 0.22, e * 0.1), (s * 0.55, 0.22, e * 0.95), 0.06, 6)
            o.turn('HallRubber', s * 0.55, 0.22, e * 0.95, [(0.1, 0), (0.1, 0.1), (0, 0.1)], 10)
    o.box('HallYellow', 0, 3.4, 0, 3.3, 0.14, 0.3)


def compressor(o):
    o.turn('HallGreen', 0, 0.5, 0, [(0, -0.75), (0.2, -0.72), (0.3, -0.6), (0.3, 0.6), (0.2, 0.72), (0, 0.75)], 16, 'x')
    o.box('HallIron', -0.2, 0.8, 0, 0.5, 0.35, 0.4)
    o.turn('HallIron', 0.3, 1.0, 0.24, [(0, 0), (0.22, 0), (0.22, 0.06), (0, 0.06)], 14, 'z')
    for a in (-0.5, 0.5):
        for e in (-0.2, 0.2):
            o.box('HallIron', a, 0, e, 0.07, 0.3, 0.07)


def street(b):
    """The other side of the road, in the rain."""
    z0 = G_WALL + 0.15
    b.face('FLOOR_Asphalt_street__HallStreet', [(-90, -0.02, z0), (-90, -0.02, 25), (90, -0.02, 25), (90, -0.02, z0)])
    b.box('DECO_walk__Paver_6d7176_wet', 0, -0.1, 28.0, 180, 0.28, 6)
    b.box('DECO_kerb__Concrete_9a9c9c', 0, -0.1, 25.05, 180, 0.3, 0.3)
    dashes(b, 'Paint_cfcdbf', (-80, 17.6), (80, 17.6), 0.16, 2.4, 2.4, 0.0)
    strip(b, 'Paint_d1a63a', (-90, 24.4), (90, 24.4), 0.12, 0.0)
    rnd = b.random
    x, k = -84, 0
    while x < 84:
        w = rnd.choice([9, 10.2, 12, 13.6])
        shop(b, x + w / 2, 31, w, k, rnd)
        x += w
        k += 1
    # towers behind, lost in the haze
    for i in range(15):
        w, h = rnd.uniform(14, 24), rnd.uniform(34, 78)
        b.box('DECO_city__' + rnd.choice(['FacadeGlass', 'FacadeGlass', 'Facade']), -130 + i * 19 + rnd.uniform(-4, 4), 0, 66 + rnd.uniform(0, 40), w, h, w, rnd.uniform(-8, 8))
    for s in (-1, 1):
        b.box('DECO_city__FacadeBrick', s * 98, 0, 20, 16, 18, 40)
    # street lamps: a stout post, an arm over the road
    for x in (-52, -30, -9, 12, 34, 56):
        b.lathe('DECO_lamps__Metal_3a4046', x, 0.1, 25.9, [(0.2, 0), (0.2, 0.5), (0.11, 0.7), (0.09, 6.6), (0, 6.6)], 10)
        b.box('DECO_lamps__Metal_3a4046', x, 6.5, 24.6, 0.14, 0.12, 2.8, bottom=True)
        b.box('DECO_lamps__Metal_3a4046', x, 6.38, 23.4, 0.34, 0.14, 0.8, bottom=True)
        b.box('DECO_lit__HallTubeWarm', x, 6.34, 23.4, 0.26, 0.04, 0.66, bottom=True)
    for x, yaw, c in ((-22, 90, 'HallWhite'), (4.6, 90, 'HallBlue'), (23, 90, 'HallRed'), (-41, 90, 'HallGreen')):
        van(At(b, x, 0, 23.1, yaw), c)
    for x in (-14, 1, 17, 44, -36):
        b.prop('Art/Flora/StreetTree_Round', x, 0.15, 27.6, scale=1.1)
    # sheets of rain, one behind the other
    for z in (10.6, 13.2, 17.0, 21.5):
        rows = [[(-70, 0, z), (70, 0, z)], [(-70, 11, z), (70, 11, z)]]
        b.sheet('DECO_rain__HallRain', rows, [[(0, 0), (140, 0)], [(0, 11), (140, 11)]], (0, 5, 400))


def shop(b, x, z, w, k, rnd):
    """A house with a shop in its foot: lit glass, a blind, a sign without a word on it, neon."""
    d, h = 12, rnd.choice([10.8, 14.4, 18.0])
    o = At(b, x, 0, z, 0)
    b.box('DECO_city__' + rnd.choice(['FacadeBrick', 'Facade', 'FacadeHotel']), x, 4.0, z + d / 2, w, h, d)
    box(o, 'DECO_shop__Plaster_2c3138', 0, 0, d / 2, w, 4.0, d)
    glow = ('HallWindowWarm', 'HallWindowCool', 'HallWindowWarm')[k % 3]
    n = max(2, int(w / 3.2))
    for i in range(n):
        e = (i - (n - 1) / 2) * (w - 1) / n
        box(o, f'DECO_lit__{glow}', e, 0.55, -0.02, (w - 1) / n - 0.35, 2.3, 0.05)
        box(o, 'DECO_shop__HallBlack', e, 0.45, -0.06, 0.07, 2.5, 0.1)
        box(o, 'DECO_shop__HallBlack', e, 1.9, -0.06, (w - 1) / n - 0.3, 0.06, 0.1)
        # things in the window
        for j in range(3):
            box(o, 'DECO_shop__HallDark', e - 0.7 + j * 0.62, 0.55, -0.05, 0.3, 0.4 + 0.5 * rnd.random(), 0.06)
    box(o, 'DECO_shop__HallGrey', 0, 3.0, -0.12, w - 0.7, 0.85, 0.24, bottom=True)
    colour = ('HallNeonPink', 'HallNeonCyan', 'HallNeonOrange')[(k * 2) % 3]
    if k % 4 != 3:
        for up in (3.1, 3.72):
            box(o, f'DECO_lit__{colour}', 0, up, -0.26, w - 1.2, 0.05, 0.05, bottom=True)
        for s in (-1, 1):
            box(o, f'DECO_lit__{colour}', s * (w / 2 - 0.6), 3.1, -0.26, 0.05, 0.66, 0.05)
    if k % 2:
        q = ('Fabric_7e2f2b', 'Fabric_2f5a4b', 'Fabric_354d73')[k % 3]
        panel(o, 'DECO_shop__' + q, [(-w / 2 + 0.5, 2.95, -0.15), (w / 2 - 0.5, 2.95, -0.15), (w / 2 - 0.5, 2.45, -1.6), (-w / 2 + 0.5, 2.45, -1.6)], 0.05)
    if k % 3 == 1:
        # a lit box on the wall, standing out over the pavement
        box(o, 'DECO_shop__HallBlack', w / 2 - 0.9, 4.6, -0.7, 0.22, 3.2, 1.0, bottom=True)
        box(o, f'DECO_lit__{colour}', w / 2 - 0.9, 4.8, -0.7, 0.26, 2.8, 0.8)


def van(o, colour):
    """Parked by the kerb: nose at +z."""
    pre = 'DECO_cars__'
    loft(o, pre + colour, [(-2.5, 0.86, 0.72, 1.2), (-2.4, 0.95, 0.86, 1.2), (0.9, 0.95, 0.86, 1.2), (1.6, 0.9, 0.52, 0.9), (2.3, 0.84, 0.38, 0.72), (2.42, 0.7, 0.24, 0.66)])
    panel(o, pre + 'HallPaneNight', [(-0.74, 1.92, 0.98), (0.74, 1.92, 0.98), (0.82, 1.38, 1.6), (-0.82, 1.38, 1.6)], 0.04)
    for s in (-1, 1):
        box(o, pre + 'HallPaneNight', s * 0.95, 1.25, 0.3, 0.03, 0.5, 1.0)
        box(o, pre + 'HallPaneNight', s * 0.95, 1.25, -1.2, 0.03, 0.5, 1.6)
        for z in (-1.6, 1.5):
            b = o.b
            x, y, zz = o.p((s * 0.86, 0.34, z))
            c = [(0.34 * math.cos(2 * math.pi * i / 12), 0.34 * math.sin(2 * math.pi * i / 12)) for i in range(12)]
            A, B = [[(s * e, 0.34 + v, z + u) for u, v in c] for e in (0.72, 0.97)]
            o.solid(pre + 'HallRubber', [B] + [[A[i], A[(i + 1) % 12], B[(i + 1) % 12], B[i]] for i in range(12)], (s * 0.8, 0.34, z))


# --- the brick workshop -------------------------------------------------------------------------------------------------------------------

B_WALL, EAVE, RIDGE, TOOTH = 9.3, 6.0, 8.1, 5.0
BRICK, BRICK_OLD = 'Brick_9c5a42', 'Brick_7d4a38'


def sawtooth(o, x0, x1):
    """Four teeth of glass and boards: the glass looks away from the street, the boards slope down behind it."""
    m, w = (x0 + x1) / 2, x1 - x0
    for k in range(4):
        z = -10.6 + k * TOOTH
        panel(o, 'Wood_7b6347', [(x0, RIDGE, z), (x1, RIDGE, z), (x1, EAVE, z + TOOTH), (x0, EAVE, z + TOOTH)], 0.1)
        panel(o, 'Corrugated_6d5a50', [(x0, RIDGE + 0.12, z), (x1, RIDGE + 0.12, z), (x1, EAVE + 0.12, z + TOOTH), (x0, EAVE + 0.12, z + TOOTH)], 0.04)
        # glass: bright sky behind it, and the sun's way in (DynoHall lets Pane cast nothing)
        o.solid('HallPaneDay', [[(x0, EAVE + 0.25, z), (x1, EAVE + 0.25, z), (x1, RIDGE - 0.1, z), (x0, RIDGE - 0.1, z)]], (m, EAVE, z + 9))
        n = max(2, round(w / 0.92))
        for i in range(n + 1):
            o.box('Metal_4a5550', x0 + w * i / n, EAVE + 0.2, z - 0.02, 0.06 if 0 < i < n else 0.09, RIDGE - EAVE - 0.2, 0.08)
        for up in (EAVE + 0.18, EAVE + 1.05, RIDGE - 0.14):
            o.box('Metal_4a5550', m, up, z - 0.02, w, 0.09, 0.1)
        o.box('Metal_5b4a3e', m, EAVE - 0.18, z, w, 0.36, 0.3)
        # purlins under the boards
        for t in (0.28, 0.56, 0.84):
            o.box('Wood_5f4a34', m, RIDGE + (EAVE - RIDGE) * t - 0.17, z + TOOTH * t, w, 0.14, 0.09)
        # the sun through it, standing in the dust
    o.box('Metal_5b4a3e', m, EAVE - 0.18, -10.6 + 4 * TOOTH, w, 0.36, 0.3)


def sunbeams(o, x0, x1, pitch, turn):
    """One slanting sheet of lit dust to a tooth."""
    way = (math.sin(math.radians(turn)) * math.cos(math.radians(pitch)), -math.sin(math.radians(pitch)), math.cos(math.radians(turn)) * math.cos(math.radians(pitch)))
    long = 9.6
    for k in range(4):
        z = -10.6 + k * TOOTH
        for up in (EAVE + 0.75, RIDGE - 0.5):
            p, q = (x0 + 0.1, up, z + 0.1), (x1 - 0.1, up, z + 0.1)
            e, f = [tuple(a + c * long for a, c in zip(r, way)) for r in (p, q)]
            o.sheet('HallBeam', [[p, q], [e, f]], [[(0, 0), (x1 - x0 - 0.2, 0)], [(0, long), (x1 - x0 - 0.2, long)]])


def truss(o, x):
    """A lattice girder down the hall under the gutters, on an iron column at its far end."""
    y0, y1 = EAVE - 0.74, EAVE - 0.14
    for y in (y0, y1):
        o.box('Metal_5b4a3e', x, y - 0.06, -0.6, 0.14, 0.12, 20)
    n = 20
    for k in range(n):
        z = -10.6 + k * 20 / n
        a, c = (y0, y1) if k % 2 else (y1, y0)
        beam(o.b and Shim(o), 'Metal_5b4a3e', (x, a, z), (x, c, z + 20 / n), 0.06)
    o.turn('Metal_5b4a3e', x, 0, B_WALL - 0.55, [(0.24, 0), (0.24, 0.14), (0.15, 0.24), (0.13, 4.7), (0.22, 5.0), (0.22, EAVE - 0.74), (0, EAVE - 0.74)], 12)


class Shim:
    """beam() and boom() draw with b.solid(part, faces)."""

    def __init__(self, o):
        self.o = o

    def solid(self, part, faces, middle=None):
        self.o.solid(part, faces, middle)


def brick_arch(o, x, w, foot, spring, top, back, kind=BRICK, n=10):
    """What is left of a wall, full width BAY, round an arched opening."""
    z0, z1 = back, back + 0.5
    h = BAY / 2
    o.box(kind, x - (h + w / 2) / 2, 0, back + 0.25, h - w / 2, EAVE, 0.5)
    o.box(kind, x + (h + w / 2) / 2, 0, back + 0.25, h - w / 2, EAVE, 0.5)
    if foot > 0:
        o.box(kind, x, 0, back + 0.25, w, foot, 0.5)
        o.box('Stone_a59c8b', x, foot - 0.02, back + 0.18, w + 0.3, 0.14, 0.7)
    arc = [(x + w / 2 * math.cos(math.pi * i / n), spring + (top - spring) * math.sin(math.pi * i / n)) for i in range(n + 1)]
    for (a, ya), (c, yc) in zip(arc, arc[1:]):
        for z, far in ((z0, 9), (z1, -9)):
            o.solid(kind, [[(a, ya, z), (c, yc, z), (c, EAVE, z), (a, EAVE, z)]], ((a + c) / 2, 5, z + far))
        o.solid(kind, [[(a, ya, z0), (c, yc, z0), (c, yc, z1), (a, ya, z1)]], ((a + c) / 2, 99, back))
        # voussoirs stand a little proud
        r = 1.0 + 0.3 / (w / 2)
        o.solid('Brick_84442f', [[(a, ya, z0 - 0.04), (c, yc, z0 - 0.04), (x + (c - x) * r, spring + (yc - spring) * r + 0.02, z0 - 0.04), (x + (a - x) * r, spring + (ya - spring) * r + 0.02, z0 - 0.04)]], (x, spring, 99))
    return arc


def brick_base(o, x0, x1, back):
    """The dado in old oil paint, and a pipe along the wall."""
    m, w = (x0 + x1) / 2, x1 - x0
    o.box('Plaster_59705f', m, 0, back - 0.012, w, 1.35, 0.03)
    o.box('Plaster_33413a', m, 1.35, back - 0.014, w, 0.07, 0.034)


def window_bay(o):
    """An arched steel window with the yard behind it; a lathe and a bench before it."""
    brick_base(o, -BAY / 2, BAY / 2, B_WALL)
    arc = brick_arch(o, 0, 3.0, 1.35, 3.5, 4.75, B_WALL)
    z = B_WALL + 0.24
    for k in range(7):
        x = -1.5 + k * 0.5
        up = 3.5 + 1.25 * math.sqrt(max(0, 1 - (x / 1.5) ** 2))
        o.box('Metal_4a5550', x, 1.35, z, 0.05, up - 1.35, 0.07)
    for y in (1.37, 1.95, 2.5, 3.05, 3.6, 4.15):
        w = 3.0 if y < 3.5 else 3.0 * math.sqrt(max(0, 1 - ((y - 3.5) / 1.25) ** 2))
        o.box('Metal_4a5550', 0, y, z, w, 0.05, 0.07)
    lathe(In(o.b, o.hub, 0.45, 0, B_WALL - 0.75))
    drum_at(o, -1.75, B_WALL - 0.55, 'Metal_2f6d86')
    for k in range(3):
        o.tyre(1.95, 0.13 + k * 0.25, B_WALL - 0.55 - 0.02 * k, 0.34, 0.24)


def drum_at(o, x, z, kind):
    o.turn(kind, x, 0, z, [(0.3, 0), (0.31, 0.02), (0.31, 0.3), (0.335, 0.33), (0.31, 0.36), (0.31, 0.62), (0.335, 0.65), (0.31, 0.68), (0.31, 0.92), (0.28, 0.93), (0, 0.9)], 14)


def lathe(o):
    """An old engine lathe in green."""
    g = 'HallGreen'
    for s in (-1, 1):
        o.box(g, s * 0.85, 0, 0, 0.5, 0.75, 0.55, taper=0.08)
    o.box(g, 0, 0.72, 0, 2.3, 0.16, 0.42)
    o.box('HallSteel', 0.2, 0.88, 0, 1.8, 0.04, 0.3)
    o.box(g, -0.85, 0.88, 0, 0.62, 0.55, 0.46)
    o.turn('HallSteel', -0.48, 1.16, 0, [(0.06, -0.06), (0.17, -0.04), (0.17, 0.06), (0.05, 0.08), (0.05, 0.9), (0, 0.9)], 14, 'x')
    o.box(g, 0.75, 0.9, 0, 0.3, 0.34, 0.26)
    o.box('HallIron', 0.15, 0.92, -0.1, 0.36, 0.16, 0.44)
    o.turn('HallChrome', 0.15, 0.94, -0.36, [(0.08, -0.01), (0.1, -0.01), (0.1, 0.01), (0.08, 0.01)], 12, 'z')
    for k in range(3):
        o.rod('HallBlack', (-1.05 + k * 0.16, 1.32, -0.24), (-1.05 + k * 0.16, 1.4, -0.34), 0.016, 5)


def gate_bay(o):
    """Tall doors, one leaf pushed open on the yard; an engine on its stand, a bench."""
    brick_base(o, -BAY / 2, -1.6, B_WALL)
    brick_base(o, 1.6, BAY / 2, B_WALL)
    brick_arch(o, 0, 3.2, 0, 3.3, 4.55, B_WALL)
    for s, yaw in ((-1, 0), (1, 78)):
        d = In(o.b, o.hub, s * 1.55, 0, B_WALL + 0.3, yaw)
        for k in range(5):
            d.box('Wood_4f6f72', -s * (0.155 + k * 0.31), 0.06, 0, 0.3, 3.3, 0.06)
        for y in (0.4, 1.8, 3.0):
            d.box('Metal_2f3438', -s * 0.775, y, -0.04, 1.5, 0.09, 0.03)
    engine(In(o.b, o.hub, -1.6, 0, B_WALL - 1.0, 20))
    chest(o, 1.75, B_WALL - 0.45, 'HallBlue', 0.95, 1.0)


def engine(o):
    """A straight six on a stand."""
    for s in (-1, 1):
        o.rod('HallRed', (s * 0.35, 0.07, -0.45), (s * 0.35, 0.07, 0.55), 0.035, 6)
        o.rod('HallRed', (s * 0.35, 0.07, 0.5), (0, 0.75, 0.5), 0.035, 6)
    o.rod('HallRed', (-0.35, 0.07, 0.5), (0.35, 0.07, 0.5), 0.035, 6)
    o.box('HallIron', 0, 0.62, 0, 0.34, 0.4, 0.8)
    o.box('HallSteel', 0, 1.02, 0, 0.28, 0.14, 0.8)
    o.box('HallRed', 0, 1.16, 0, 0.2, 0.08, 0.74)
    for k in range(6):
        o.rod('HallCopper', (-0.14, 1.0, -0.33 + k * 0.13), (-0.3, 0.86, -0.3 + k * 0.1), 0.026, 6)
        o.turn('HallChrome', 0.2, 1.06, -0.33 + k * 0.13, [(0, 0), (0.045, 0), (0.055, 0.1), (0, 0.1)], 8, 'x')
    o.box('HallIron', 0, 0.48, 0, 0.26, 0.16, 0.7)
    o.turn('HallSteel', 0, 0.78, -0.42, [(0, -0.05), (0.13, -0.05), (0.13, 0.02), (0, 0.02)], 12, 'z')


def brick(b):
    floor(b, 'HallOld', 27, -10.8, B_WALL + 0.25)
    pitch, turn = 40, 16
    for hub, back in (('baya', window_bay), ('bayb', gate_bay)):
        o = In(b, hub)
        sawtooth(o, -BAY / 2, BAY / 2)
        sunbeams(o, -BAY / 2, BAY / 2, pitch, turn)
        truss(o, -BAY / 2)
        back(o)
        o.box(BRICK_OLD, 0, 0, -10.9, BAY, EAVE, 0.4)
        # crane rail across the hall, lamps with iron shades
        o.box('Metal_b98a2e', 0, 4.72, 6.9, BAY, 0.34, 0.16)
        o.box('Metal_b98a2e', 0, 4.68, 6.9, BAY, 0.05, 0.34)
        o.box('Metal_b98a2e', 0, 5.04, 6.9, BAY, 0.05, 0.34)
        for z in (-4.2, -0.6):
            o.rod('HallDark', (0, 4.3, z), (0, 6.6, z), 0.014, 4)
            o.turn('HallGreen', 0, 4.0, z, [(0.36, 0), (0.3, 0.1), (0.1, 0.24), (0.07, 0.38), (0, 0.38)], 16)
            o.turn('HallTubeWarm', 0, 3.98, z, [(0, -0.05), (0.09, 0.0), (0.1, 0.07), (0, 0.1)], 10)
        o.rod('HallCopper', (-BAY / 2, 5.5, B_WALL - 0.1), (BAY / 2, 5.5, B_WALL - 0.1), 0.05, 8)
        o.rod('Metal_6f5a4a', (-BAY / 2, 5.3, B_WALL - 0.12), (BAY / 2, 5.3, B_WALL - 0.12), 0.07, 8)
        flat(o, 'Paint_c9a23c', -2.11, -5.25, -2.01, 5.1)
        flat(o, 'Paint_c9a23c', 2.01, -5.25, 2.11, 5.1)
    for side, s in (('left', -1), ('right', 1)):
        o = In(b, side)
        x0, x1 = (-4.6, 0) if s < 0 else (0, 4.6)
        sawtooth(o, x0, x1)
        if s > 0:
            truss(o, 0)
        o.box(BRICK, s * 2.3, 0, B_WALL + 0.25, 4.6, EAVE, 0.5)
        brick_base(o, x0, x1, B_WALL)
        o.box(BRICK_OLD, s * 2.3, 0, -10.9, 4.6, EAVE, 0.4)
        o.box(BRICK_OLD, s * 4.5, 0, -0.8, 0.4, RIDGE, 20.6)
        o.box('Plaster_59705f', s * 4.28, 0, -0.8, 0.03, 1.35, 20.4)
        o.box('Plaster_33413a', s * 4.28, 1.35, -0.8, 0.04, 0.07, 20.4)
        o.box('Metal_b98a2e', s * 2.3, 4.72, 6.9, 4.6, 0.34, 0.16)
        for z in (-7.5, -3, 1.5):
            o.box(BRICK, s * 4.1, 0, z, 0.5, EAVE, 0.7)
    # left: the wooden gallery with the office on it, the tea corner under it
    o = In(b, 'left')
    for z in (0.4, 4.6, 8.8):
        o.box('Wood_5f4a34', -0.9, 0, z, 0.24, 2.7, 0.24)
    o.box('Wood_7b6347', -2.6, 2.7, 4.7, 3.7, 0.2, 9.0)
    o.box('Wood_6a5238', -0.85, 2.9, 4.7, 0.1, 0.9, 9.0)
    o.box('Wood_8a7252', -0.85, 3.8, 4.7, 0.18, 0.08, 9.0)
    o.box('HallPaneWarm', -2.9, 3.3, 8.9, 2.0, 1.2, 0.05)
    o.box('Wood_5f4a34', -2.9, 3.86, 8.86, 2.1, 0.07, 0.07)
    o.box('Wood_5f4a34', -2.9, 3.25, 8.86, 0.07, 1.3, 0.07)
    for k in range(10):
        o.box('Wood_7b6347', -3.2, 0.24 * k + 0.1, -2.6 + k * 0.28, 1.1, 0.07, 0.34)
    tea(In(b, 'left', -2.1, 0, 7.2))
    covered(In(b, 'left', -2.9, 0, -6.6, 6), 'Fabric_6f6a52')
    # right: tyres against the wall, exhausts hung on it, a forge's hood
    o = In(b, 'right')
    for k in range(7):
        for j in range(5 - k % 3):
            o.tyre(3.6 - 0.06 * (j % 2), 0.13 + j * 0.25, 7.6 - k * 0.78, 0.35, 0.25)
    for k in range(5):
        z = -1.0 - k * 0.55
        o.line('Metal_7d6f64', [(4.2, 4.3, z), (4.15, 2.2, z), (4.05, 1.9, z + 0.1)], 0.045)
        o.turn('HallSteel', 4.15, 2.9, z, [(0, -0.35), (0.1, -0.33), (0.11, 0.33), (0, 0.35)], 10)
    for k in range(4):
        drum_at(o, 3.7, -5.0 - k * 0.72, ('Metal_b5552f', 'Metal_2f6d86')[k % 2])
    drum_at(o, 3.0, -5.3, 'Metal_b5552f')
    lathe(In(b, 'right', 1.7, 0, B_WALL - 0.75))
    o.box('HallIron', 1.5, 3.4, 6.9, 0.7, 1.2, 0.5)
    o.rod('HallDark', (1.5, 2.2, 6.9), (1.5, 3.4, 6.9), 0.025, 6)
    o.turn('HallIron', 1.5, 2.05, 6.9, [(0.1, -0.03), (0.15, -0.03), (0.15, 0.03), (0.1, 0.03)], 12, 'z')
    dyno(b, 'HallGreen', 'HallYellow', 'HallOrange', hose_to=(2.05, 8.6), desk='HallGreen')
    moving(b)
    big_screen(b, 0.9, 'Metal_3d4347', 'HallIron')
    yard(b)
    finish(b, style='GoldenHour', sun=[pitch, turn, 0], sunColour='FFE9CC', sunPower=3.6, fog='CDBFA8', haze=0.0012, sky='6E9CC4', above='85888C', side='8A857E', under='5E564E', reach=420)


def tea(o):
    """A low table, a tray, glasses, two stools: no workshop without it."""
    o.turn('Wood_8a5f36', 0, 0, 0, [(0.2, 0), (0.06, 0.05), (0.06, 0.55), (0.42, 0.58), (0.42, 0.62), (0, 0.62)], 14)
    o.turn('HallChrome', 0, 0.62, 0, [(0.26, 0), (0.28, 0.03), (0.25, 0.012), (0, 0.012)], 16)
    for k in range(4):
        a = k * 1.6
        o.turn('HallCopper', 0.14 * math.cos(a), 0.635, 0.14 * math.sin(a), [(0.03, 0), (0.022, 0.04), (0.032, 0.09), (0, 0.085)], 8)
    o.turn('HallSteel', 0, 0.635, 0, [(0.09, 0), (0.1, 0.06), (0.06, 0.12), (0.07, 0.18), (0, 0.22)], 12)
    for s in (-1, 1):
        o.box('Wood_9b7440', s * 0.75, 0.38, 0.1, 0.36, 0.05, 0.36)
        for a in (-1, 1):
            for e in (-1, 1):
                o.box('Wood_7b5a33', s * 0.75 + a * 0.14, 0, 0.1 + e * 0.14, 0.05, 0.38, 0.05)


def yard(b):
    """Behind the windows: a cobbled yard, the next roofs, trees, the evening."""
    b.face('FLOOR_Stone_yard__Paver_8f8574', [(-60, -0.03, B_WALL + 0.25), (-60, -0.03, 40), (60, -0.03, 40), (60, -0.03, B_WALL + 0.25)])
    rnd = b.random
    for i in range(9):
        x, w, h = -52 + i * 13, rnd.uniform(10.5, 12.5), rnd.uniform(5, 8.5)
        b.box('DECO_houses__' + rnd.choice([BRICK, 'Plaster_c9b48e', 'Plaster_b98d68', BRICK_OLD]), x, 0, 33 + rnd.uniform(-1, 2), w, h, 9)
        ends = b.gable('DECO_houses__Roof_a8553a', x, h, 33.5, w, 2.6, 9, over=0.4)
        for e in ends:
            b.solid('DECO_houses__' + BRICK_OLD, [e], (x, h, 33.5))
        for k in range(3):
            b.box('DECO_houses__Metal_3f4a46', x - 3.4 + k * 3.4, 1.4, 28.4, 1.5, 1.8, 0.3)
    b.cylinder('DECO_houses__' + BRICK, 18, 0, 46, 2.0, 30, 16, 1.3)
    b.cylinder('DECO_houses__' + BRICK_OLD, -31, 0, 52, 1.8, 24, 16, 1.2)
    for x, z in ((-14, 21), (4, 24), (15, 20), (-27, 23), (27, 24)):
        b.prop('Art/Flora/StreetTree_Round', x, 0, z, scale=1.25)
    for k, x in enumerate((-7.5, 9.5, -20)):
        van(At(b, x, 0, 17.5, 70 + k * 25), ('HallWhite', 'HallBlue', 'HallRed')[k])
    for x in (-11, 1.8, 12):
        for k in range(3):
            b.lathe('DECO_tyres__HallRubber', x, k * 0.24, 13.6, [(0.2, 0.0), (0.33, 0.0), (0.35, 0.06), (0.35, 0.18), (0.33, 0.24), (0.2, 0.24)], 14)


# --- the wind tunnel ----------------------------------------------------------------------------------------------------------------------

T_WALL, T_HIGH, FAN_Y = 8.3, 10.2, 2.35


def wedges(o, x0, x1, y0, y1, z, kind='Fabric_2d5f8c', size=0.575, deep=0.55):
    """Sound-killing foam: wedges on a wall that faces -z, each turned across the next."""
    nx, ny = round((x1 - x0) / size), round((y1 - y0) / size)
    sx, sy = (x1 - x0) / nx, (y1 - y0) / ny
    for i in range(nx):
        for j in range(ny):
            a, c, e, f = x0 + i * sx, x0 + (i + 1) * sx, y0 + j * sy, y0 + (j + 1) * sy
            lo = [(a, e, z), (c, e, z), (c, f, z), (a, f, z)]
            if (i + j) % 2:
                p, q = ((a + c) / 2, e, z - deep), ((a + c) / 2, f, z - deep)
                faces = [[lo[0], lo[3], q, p], [lo[1], lo[2], q, p], [lo[0], lo[1], p], [lo[3], lo[2], q]]
            else:
                p, q = (a, (e + f) / 2, z - deep), (c, (e + f) / 2, z - deep)
                faces = [[lo[0], lo[1], q, p], [lo[3], lo[2], q, p], [lo[0], lo[3], p], [lo[1], lo[2], q]]
            o.solid(kind, faces, ((a + c) / 2, (e + f) / 2, z))


def side_wedges(o, x, z0, z1, y0, y1, s):
    """The same on a side wall; s: +1 on the left, facing +x."""
    class Turned:
        def solid(self, kind, faces, middle):
            t = lambda p: (x + s * -(p[2]), p[1], p[0])
            o.solid(kind, [[t(p) for p in f] for f in faces], t(middle))
    wedges(Turned(), z0, z1, y0, y1, 0.0, size=0.95, deep=0.7)


def tunnel_shell(o, x0, x1):
    m, w = (x0 + x1) / 2, x1 - x0
    o.box('HallSound', m, T_HIGH, -1.4, w, 0.2, 19.8)
    o.box('HallSound', m, 0, -11.2, w, T_HIGH, 0.2)
    # the lamps: broad panels between ribs
    for z in (-6.0, -1.6, 2.8):
        o.box('HallTube', m, T_HIGH - 0.34, z, w - 0.9, 0.05, 0.5)
        o.box('HallWhite', m, T_HIGH - 0.3, z, w - 0.7, 0.3, 0.8)
    for z in (-8.2, -3.8, 0.6, 5.0):
        o.box('HallWhite', m, T_HIGH - 0.6, z, w, 0.6, 0.24)
    flat(o, 'HallYellow', x0, 6.1, x1, 6.24)
    for k in range(int(w / 0.46)):
        a = x0 + k * 0.46
        o.solid('HallDark', [[(a, 0.007, 6.1), (a + 0.2, 0.007, 6.1), (a + 0.34, 0.007, 6.24), (a + 0.14, 0.007, 6.24)]], (a, -1, 6.1))


def fan_wall(o, lit='HallNeonCyan'):
    """One fan of the wall: a bell mouth set in tiles of sound board, its hub on struts, the dark behind."""
    h, r, z = BAY / 2, 2.0, T_WALL
    n = 40
    sq = []
    for i in range(n):
        a = 2 * math.pi * (i + 0.5) / n
        c, s = math.cos(a), math.sin(a)
        k = min(h / abs(c) if abs(c) > 1e-6 else 99, (h if s < 0 else h) / abs(s) if abs(s) > 1e-6 else 99)
        sq.append((c * k, max(FAN_Y + s * k, 0.0)))
    ring = lambda q, back: [(q * math.cos(2 * math.pi * (i + 0.5) / n), FAN_Y + q * math.sin(2 * math.pi * (i + 0.5) / n), z + back) for i in range(n)]
    lip = ring(r + 0.2, 0.0)
    for i in range(n):
        j = (i + 1) % n
        o.solid('HallWhite', [[(sq[i][0], sq[i][1], z), (sq[j][0], sq[j][1], z), lip[j], lip[i]]], (0, FAN_Y, z + 9))
    o.turn('HallWhite', 0, FAN_Y, z, [(r + 0.2, 0.0), (r + 0.16, -0.1), (r + 0.08, -0.12), (r + 0.02, -0.06), (r - 0.02, 0.12), (r - 0.02, 1.5)], n, 'z')
    for i in range(n):
        j = (i + 1) % n
        p, q = ring(r - 0.02, 0.1), ring(r - 0.02, 1.9)
        o.solid('HallSteel', [[p[i], p[j], q[j], q[i]]], (p[i][0] * 2, FAN_Y + (p[i][1] - FAN_Y) * 2, z + 1))
    o.solid('HallDark', [ring(r, 1.9)], (0, FAN_Y, z + 9))
    o.turn(lit, 0, FAN_Y, z, [(r + 0.235, -0.01), (r + 0.235, -0.045), (r + 0.275, -0.045), (r + 0.275, -0.01)], n, 'z')
    # straighteners behind the blades
    for k in range(7):
        a = 2 * math.pi * k / 7 + 0.2
        o.rod('HallGrey', (0.5 * math.cos(a), FAN_Y + 0.5 * math.sin(a), z + 1.35), (r * math.cos(a), FAN_Y + r * math.sin(a), z + 1.35), 0.07, 6)
    o.turn('HallGrey', 0, FAN_Y, z + 1.0, [(0, 0), (0.55, 0), (0.55, 0.85), (0, 0.85)], 16, 'z')


def tunnel(b):
    floor(b, 'HallResin', 29, -11, T_WALL + 0.1)
    for hub in ('baya', 'bayb'):
        o = In(b, hub)
        x0, x1 = -BAY / 2, BAY / 2
        tunnel_shell(o, x0, x1)
        fan_wall(o)
        top = FAN_Y + BAY / 2
        o.box('HallWhite', 0, top, T_WALL + 0.2, BAY, 0.9, 0.4)
        telemetry(o, 0, top + 0.44, T_WALL - 0.16, 3.4, 0.96)
        wedges(o, x0, x1, top + 0.9, T_HIGH - 0.35, T_WALL + 0.35)
        o.box('HallWhite', x0, 0, T_WALL - 0.12, 0.34, top + 0.9, 0.36)
        o.box('HallNeonCyan', x0, 0.3, T_WALL - 0.305, 0.05, top + 0.3, 0.02)
        # the lane: a blue field, the turntable's ring, its marks
        flat(o, 'HallBlue', -2.02, -5.4, 2.02, 5.3, 0.005)
        for s in (-1, 1):
            flat(o, 'HallWhite', s * 2.02 - 0.05, -5.4, s * 2.02 + 0.05, 5.3, 0.008)
        flat(o, 'HallWhite', -2.07, -5.5, 2.07, -5.4, 0.008)
        flat(o, 'HallWhite', -2.07, 5.3, 2.07, 5.4, 0.008)
        if hub == 'bayb':
            # a smoke wand on its traverse
            o.rod('HallSteel', (2.24, 0.0, 5.7), (2.24, 2.5, 5.7), 0.05, 8)
            o.turn('HallIron', 2.24, 0, 5.7, [(0.24, 0), (0.24, 0.04), (0, 0.05)], 12)
            o.rod('HallSteel', (2.24, 1.5, 5.7), (1.35, 1.5, 5.3), 0.03, 8)
            o.rod('HallCopper', (1.35, 1.5, 5.3), (1.3, 1.5, 4.7), 0.02, 6)
        else:
            o.box('HallWhite', 2.1, 0, 5.75, 0.5, 1.5, 0.5)
            o.monitor(2.1, 1.1, 5.48, 0, 0.34, 0.26)
            o.box('HallReady', 2.1, 0.7, 5.49, 0.3, 0.03, 0.02)
    # left: the control room behind slanted glass
    o = In(b, 'left')
    tunnel_shell(o, -5.2, 0)
    o.box('HallWhite', -2.6, 0, T_WALL + 0.2, 5.2, 5.56, 0.4)
    wedges(o, -5.2, 0, 5.56, T_HIGH - 0.35, T_WALL + 0.35)
    side_wedges(o, -5.2, -11, T_WALL, 5.2, T_HIGH - 0.35, 1)
    o.box('HallWhite', -5.3, 0, -1.4, 0.2, T_HIGH, 20)
    o.box('HallSound', -3.9, 0, 1.4, 2.6, 1.3, 13.4)
    o.box('HallWhite', -3.9, 3.6, 1.4, 2.9, 1.5, 13.6)
    for k in range(7):
        z = -5.3 + k * 2.233
        o.box('HallWhite', -2.72, 1.3, z, 0.14, 2.3, 0.14)
    o.box('HallWindowCool', -4.6, 1.3, 1.4, 0.05, 2.3, 13.2)
    o.box('HallDark', -3.5, 1.3, 1.4, 1.3, 0.04, 13.2)
    for k in range(6):
        z = -4.2 + k * 2.233
        o.monitor(-3.5, 1.72, z, 90, 0.9, 0.5)
        o.monitor(-3.6, 1.72, z + 0.95, 82, 0.6, 0.42)
    o.box('HallNeonCyan', -2.44, 3.55, 1.4, 0.05, 0.05, 13.4)
    o.box('HallBlue', -2.59, 0.5, 1.4, 0.02, 0.3, 13.4)
    # right: the great doors of the cell, a rack of wind-tunnel models' parts
    o = In(b, 'right')
    tunnel_shell(o, 0, 5.2)
    o.box('HallWhite', 0, 0, T_WALL - 0.12, 0.34, 5.56, 0.36)
    o.box('HallWhite', 2.6, 0, T_WALL + 0.2, 5.2, 5.56, 0.4)
    wedges(o, 0, 5.2, 5.56, T_HIGH - 0.35, T_WALL + 0.35)
    side_wedges(o, 5.2, -11, T_WALL, 5.2, T_HIGH - 0.35, -1)
    o.box('HallSound', 5.3, 0, -1.4, 0.2, T_HIGH, 20)
    for s in (-1, 1):
        o.box('HallGrey', 5.1, 0, -0.4 + s * 2.05, 0.24, 4.6, 4.0)
        for k in range(3):
            o.box('HallYellow', 4.96, 0.9 + k * 1.3, -0.4 + s * 2.05, 0.05, 0.16, 3.6)
        o.rod('HallChrome', (4.9, 1.0, -0.4 + s * 0.3), (4.9, 1.7, -0.4 + s * 0.3), 0.035, 8)
    o.box('HallOrange', 5.0, 4.7, -0.4, 0.3, 0.3, 8.6)
    for k in range(3):
        rack = In(b, 'right', 4.3, 0, 7.3 - k * 1.5, 90)
        rack.box('HallWhite', 0, 0, 0, 1.3, 2.1, 0.7)
        for j in range(8):
            rack.box('HallDark', 0, 0.2 + j * 0.22, -0.36, 1.1, 0.17, 0.02)
            rack.box('HallNeonCyan' if (j + k) % 3 else 'HallReady', 0.38, 0.27 + j * 0.22, -0.375, 0.2, 0.025, 0.02)
    dyno(b, 'HallWhite', 'HallOrange', 'HallOrange', fan=False, hose_to=(2.02, 5.0), desk='HallWhite', board=False)
    moving(b, 'big')
    big_screen(b, 1.9, 'HallWhite', 'HallGrey')
    finish(b, style='Indoor', sun=[62, 20, 0], sunColour='EAF2FF', sunPower=0.25, fog='C4CED6', haze=0.002, sky='AEBBC6', above='8E979E', side='8A9299', under='6B7176', reach=420)


# --- the desert paddock --------------------------------------------------------------------------------------------------------------------

def sail(o, x0, x1, cloth, n=12):
    """A tensioned roof over one bay, pulled down at its four corners, its seam lit by the low sun."""
    m, w = (x0 + x1) / 2, x1 - x0
    z0, z1, rows = -7.8, 3.4, []
    for j in range(n + 1):
        v = j / n
        z = z0 + (z1 - z0) * v
        row = []
        for i in range(n + 1):
            u = i / n
            across, along = abs(2 * u - 1), abs(2 * v - 1)
            y = 4.55 + 1.35 * (1 - across ** 1.7) * (1 - 0.35 * along ** 2) - 0.25 * along ** 2 + 0.78 * v
            pull = 0.34 * (1 - across ** 2) * (1 if v in (0, 1) else 0)
            row.append((x0 + w * u, y, z + (pull if v == 0 else -pull)))
        rows.append(row)
    for a, c in zip(rows, rows[1:]):
        for i in range(n):
            for far in (-50, 50):
                q = [a[i], a[i + 1], c[i + 1], c[i]]
                if far > 0:
                    q = [(p[0], p[1] - 0.015, p[2]) for p in q]
                o.solid(cloth, [q], (m, far, z0))
    for r in (rows[0], rows[-1]):
        o.line('HallWhite', r, 0.035, 5)


def paddock(b):
    floor(b, 'HallTarmac', 40, -24, 12.0, 'Asphalt')
    cloths = ('Fabric_e6ddca', 'Fabric_d9692e')
    for hub, cloth in (('baya', cloths[0]), ('bayb', cloths[1])):
        o = In(b, hub)
        sail(o, -BAY / 2, BAY / 2, cloth)
        posts(o, -BAY / 2)
        for s in (-1, 1):
            flat(o, 'Paint_e6e3da', s * 2.06 - 0.05, -5.3, s * 2.06 + 0.05, 5.2)
        flat(o, 'Paint_e6e3da', -2.11, -5.4, 2.11, -5.3)
        flat(o, 'Paint_e6e3da', -2.11, 5.1, 2.11, 5.2)
        # lamps along the seam, just lit
        o.rod('HallDark', (-BAY / 2, 4.7, 0.5), (BAY / 2, 4.7, 0.5), 0.02, 4)
        for k in range(5):
            o.turn('HallTubeWarm', -1.84 + k * 0.92, 4.5, 0.5, [(0, -0.07), (0.055, -0.02), (0.05, 0.05), (0, 0.08)], 8)
        if hub == 'baya':
            chest(o, -1.3, 7.6, 'HallOrange', 1.2, 1.05)
            for k in range(4):
                o.tyre(1.7, 0.14 + k * 0.27, 7.5, 0.35, 0.26)
                o.tyre(0.95, 0.14 + k * 0.27, 7.7, 0.35, 0.26)
        else:
            for k in range(3):
                jerry(o, -1.7 + k * 0.42, 7.6, ('HallRed', 'HallYellow', 'HallRed')[k])
            o.box('HallWhite', 1.2, 0, 7.6, 1.1, 0.62, 0.55)
            o.box('HallBlue', 1.2, 0.62, 7.6, 1.14, 0.09, 0.58)
    posts(In(b, 'right'), 0)
    truck(In(b, 'left', -3.4, 0, -1.2, 0))
    o = In(b, 'right')
    workshop_box(In(b, 'right', 3.3, 0, -0.6, 0))
    for k in range(4):
        for j in range(4):
            o.tyre(1.0 + k * 0.76, 0.14 + j * 0.27, 7.4, 0.36, 0.27)
    generator(In(b, 'right', 4.9, 0, 6.2, 0))
    dyno(b, 'HallBlue', 'HallOrange', 'HallOrange', hose_to=(2.05, 7.2), desk='HallBlue')
    moving(b)
    big_screen(b, 0.5, 'HallBlack', 'HallIron')
    gantry(b)
    desert(b)
    finish(b, style='GoldenHour', sun=[15, 112, 0], sunColour='FFCB98', sunPower=2.4, fog='D8B496', haze=0.0009, sky='4F86C0', above='93A0BC', side='AE9C90', under='75614F', reach=900)


def posts(o, x):
    """A sail's corners: a post behind the cars; in front it hangs from the lattice, as a post there would stand before the screen."""
    o.rod('HallWhite', (x, 0.1, -8.0), (x, 4.45, -7.9), 0.085, 10, 0.06)
    o.turn('HallIron', x, 0, -8.0, [(0.28, 0), (0.28, 0.05), (0.12, 0.12), (0.12, 0.3), (0, 0.3)], 12)
    o.turn('HallOrange', x, 4.41, -7.9, [(0.1, 0), (0.1, 0.1), (0, 0.16)], 10)
    o.rod('HallSteel', (x, 5.1, 3.4), (x, 7.1, 8.9), 0.022, 6)
    o.turn('HallOrange', x, 5.0, 3.4, [(0, 0), (0.09, 0.02), (0.09, 0.14), (0, 0.18)], 10)


def jerry(o, x, z, kind):
    o.box(kind, x, 0.03, z, 0.34, 0.46, 0.17)
    o.box(kind, x, 0.52, z, 0.2, 0.05, 0.05)
    o.rod('HallDark', (x + 0.11, 0.49, z), (x + 0.17, 0.57, z), 0.03, 6)


def truck(o):
    """The team's trailer, side open on its workshop, parked along the row."""
    o.box('HallOrange', -0.4, 1.0, 0, 2.5, 2.9, 13.0)
    o.box('HallWhite', -0.4, 2.2, 0, 2.53, 0.5, 13.03)
    o.box('HallBlack', -0.4, 0.75, 0, 2.3, 0.25, 12.6)
    o.box('HallDark', 0.86, 1.25, 1.2, 0.02, 2.2, 6.2)
    for k in range(6):
        o.box('HallPaneWarm', 0.875, 2.9, -1.2 + k * 1.0, 0.01, 0.3, 0.8)
        o.box(('HallRed', 'HallSteel')[k % 2], 0.9, 1.3, -1.2 + k * 1.0, 0.08, 0.9, 0.85)
    panel(o, 'HallOrange', [(0.86, 3.6, -2.0), (0.86, 3.6, 4.4), (2.5, 3.9, 4.4), (2.5, 3.9, -2.0)], 0.06)
    for z in (-4.6, -3.5, -2.4):
        for s in (-1, 1):
            o.tyre(-0.4 + s * 1.05, 0.5, z, 0.5, 0.34, 'x', 'HallSteel')
    o.box('HallBlack', -0.4, 0, 4.6, 1.9, 0.8, 0.2)
    # the tractor
    o.box('HallOrange', -0.4, 0.7, 8.4, 2.45, 2.6, 2.2, taper=0.02)
    o.box('HallPaneNight', -0.4, 2.0, 9.49, 2.1, 0.95, 0.05)
    for s in (-1, 1):
        o.tyre(-0.4 + s * 1.05, 0.5, 8.9, 0.5, 0.32, 'x', 'HallSteel')
        o.tyre(-0.4 + s * 1.05, 0.5, 6.6, 0.5, 0.4, 'x', 'HallSteel')
        o.rod('HallChrome', (-0.4 + s * 1.1, 0.9, 7.1), (-0.4 + s * 1.1, 3.8, 7.1), 0.09, 10)


def workshop_box(o):
    """A container made into a store: its long side open on shelves."""
    c = 'Corrugated_2f6d86'
    o.box(c, 1.1, 0.1, 0, 0.12, 2.6, 9.0)
    o.box(c, 0, 2.6, 0, 2.4, 0.14, 9.0)
    o.box('Deck_58636a', 0, 0.05, 0, 2.4, 0.14, 9.0)
    for s in (-1, 1):
        o.box(c, 0, 0.1, s * 4.45, 2.4, 2.6, 0.12)
        for e in (-1, 1):
            o.box('HallIron', e * 1.14, 0, s * 4.42, 0.16, 2.75, 0.16)
    o.box('HallTubeWarm', 0.1, 2.52, 0, 0.1, 0.05, 7.4)
    for k in range(3):
        y = 0.5 + k * 0.68
        o.box('HallSteel', 0.7, y, 0, 0.6, 0.05, 8.5)
        for j in range(9):
            if k == 1:
                o.tyre(0.7, y + 0.37, -3.8 + j * 0.95, 0.33, 0.22, 'z')
                o.tyre(0.7, y + 0.37, -3.5 + j * 0.95, 0.33, 0.22, 'z')
            else:
                o.box(('HallRed', 'HallBlue', 'HallYellow', 'HallBlack')[(j * 3 + k) % 4], 0.62, y + 0.05, -3.8 + j * 0.95, 0.42, 0.26 + 0.1 * (j % 3), 0.62)
    chest(o, -0.2, 0, 'HallRed', 1.3, 1.0, 90)


def generator(o):
    o.box('HallYellow', 0, 0.35, 0, 1.2, 1.1, 2.3)
    o.box('HallDark', -0.61, 0.5, 0.2, 0.02, 0.7, 1.4)
    for k in range(8):
        o.box('HallIron', -0.625, 0.55 + k * 0.08, 0.2, 0.03, 0.03, 1.3)
    o.rod('HallChrome', (0.3, 1.45, -0.8), (0.3, 1.9, -0.8), 0.06, 8)
    for s in (-1, 1):
        o.tyre(s * 0.6, 0.3, 0.2, 0.3, 0.2, 'x')


def gantry(b):
    """The lattice the screens hang on, over the whole row, and the pit wall behind it."""
    for y, e in ((7.05, 0.0), (7.05, 0.6), (7.6, 0.3)):
        b.box('DECO_gantry__HallSteel', 0, y, 8.9 + e, 62, 0.1, 0.1, bottom=True)
    for k in range(62):
        x = -31 + k
        beam(b, 'DECO_gantry__HallSteel', (x, 7.1, 8.9), (x + 0.5, 7.65, 9.2), 0.05)
        beam(b, 'DECO_gantry__HallSteel', (x + 0.5, 7.65, 9.2), (x + 1, 7.1, 8.9), 0.05)
        beam(b, 'DECO_gantry__HallSteel', (x, 7.1, 9.5), (x + 0.5, 7.65, 9.2), 0.05)
    for x in (-27, 27):
        b.box('DECO_gantry__Concrete_a7a49b', x, 0, 9.2, 1.4, 0.8, 1.6)
        for q in (-0.25, 0.25):
            b.box('DECO_gantry__HallSteel', x + q, 0.8, 9.2, 0.14, 6.9, 0.6)
    parapet(b, [(-60, 12.6), (60, 12.6)], high=1.0, body='Concrete_c9bfae_runs', cap='Paint_d9692e', block=4.6)


def mesa(b, x, z, r, h, seed, body='Strata_b4653f', foot='Earth_b98a5e'):
    """A table mountain: a cliff on a skirt of scree."""
    n = 22
    rim = [1 + 0.26 * fbm(math.cos(2 * math.pi * i / n) * 2, math.sin(2 * math.pi * i / n) * 2, 1.0, seed) for i in range(n)]
    ring = lambda k, y, j=0.0: [(x + r * k * rim[i] * (1 + j * math.sin(i * 2.7 + seed)) * math.cos(2 * math.pi * i / n), y, z + r * k * rim[i] * (1 + j * math.sin(i * 2.7 + seed)) * 0.8 * math.sin(2 * math.pi * i / n)) for i in range(n)]
    rows = [(ring(1.7, -6), None), (ring(1.12, h * 0.42, 0.04), foot), (ring(1.0, h * 0.5, 0.03), body), (ring(0.95, h * 0.78, 0.05), body), (ring(0.86, h * 0.8, 0.04), body), (ring(0.82, h, 0.05), body)]
    for (p, _), (q, kind) in zip(rows, rows[1:]):
        for i in range(n):
            j = (i + 1) % n
            b.solid(f'DECO_mesa__{kind}', [[p[i], p[j], q[j], q[i]]], (x, (p[i][1] + q[i][1]) / 2 - 1, z))
    b.solid(f'DECO_mesa__{foot}', [rows[-1][0]], (x, 0, z))


def desert(b):
    """A straight of the track, then sand, scrub and table mountains under the evening."""
    road, sand = 'Asphalt_4e4b49', 'Sand_c99a66'
    b.face('FLOOR_Asphalt_track__' + road, [(-400, -0.06, 15.0), (-400, -0.06, 29), (400, -0.06, 29), (400, -0.06, 15.0)])
    for z, q in ((14.6, 1), (29.4, -1)):
        for k in range(-60, 60):
            b.box('DECO_kerb__' + ('Paint_c23b2c' if k % 2 else 'Paint_e6e3da'), k * 1.5, -0.1, z, 1.5, 0.1, 0.9)
    strip(b, 'Paint_e6e3da', (-300, 15.6), (300, 15.6), 0.16, -0.04)
    strip(b, 'Paint_e6e3da', (-300, 28.4), (300, 28.4), 0.16, -0.04)
    dashes(b, 'Paint_e6e3da', (-120, 22), (120, 22), 0.16, 3, 5, -0.04)
    from SumoTower import tracks
    for k, (x0, x1, z) in enumerate(((-60, 30, 20), (-20, 80, 24.5), (-70, -10, 25.5))):
        tracks(b, bend((x0, z), (x1, z + 1.5), ((x0 + x1) / 2, z - 1.5)), 1.6, 0.26, 'Paint_3a3836')
    hide = lambda x, z: abs(x) < 40 and -24 < z < 12 or 14.0 < z < 29.8 and abs(x) < 400 or abs(x) < 60 and 11 < z < 15
    far = lambda x, z: max(0.0, math.dist((x, z), (0, 4)) - 46)

    def height(x, z):
        t = smooth(0, 90, far(x, z))
        return -0.12 + t * (3.4 * fbm(x, z, 62, 3) + 1.8 * fbm(x, z, 23, 5)) * (0 if abs(z - 22) < 12 else smooth(8, 40, abs(z - 22)))
    b.land(height, sand, 900, 5, hole=None, paint=lambda x, z, y, up: 'Earth_a8764c' if fbm(x, z, 34, 9) > 0.24 and not hide(x, z) else None)
    for x, z, r, h, s in ((-190, 330, 70, 96, 1), (-40, 420, 54, 74, 2), (120, 360, 84, 112, 3), (300, 300, 74, 84, 4), (-360, 240, 84, 104, 5), (430, 130, 80, 92, 6), (-460, 40, 90, 110, 7),
                          (40, 560, 120, 128, 8), (-250, 540, 110, 120, 9), (260, 540, 110, 134, 10), (-380, -200, 90, 100, 11), (380, -180, 90, 100, 12), (62, 250, 15, 58, 13), (-96, 260, 12, 46, 14)):
        mesa(b, x, z, r, h, s)
    rnd = b.random
    for i in range(64):
        x, z = rnd.uniform(-190, 190), rnd.uniform(34, 200)
        y = height(x, z)
        if i % 3 == 0:
            stone(b, 'DECO_rocks__Strata_a75f3d', x, y + 0.2, z, rnd.uniform(0.7, 2.6), 0.66, i * 1.3, 8)
        elif i % 3 == 1:
            cactus(b, x, y, z, rnd.uniform(0.8, 1.35), rnd.uniform(0, 180))
        else:
            for k in range(5):
                a = k * 1.25 + i
                b.solid('DECO_scrub__Turf_8d8a52', [[(x, y, z), (x + math.cos(a) * 0.9, y + 0.55, z + math.sin(a) * 0.9), (x + math.cos(a + 0.7) * 0.8, y + 0.5, z + math.sin(a + 0.7) * 0.8)]], (x, y - 5, z))
    # across the track: tyres, a marshal's post, a stand in the distance
    for k in range(34):
        x = -60 + k * 3.6
        for j in range(3):
            b.lathe('DECO_tyrewall__' + ('HallRubber' if (k // 4) % 2 else 'HallWhite'), x, -0.1 + j * 0.3, 32.2, [(0.3, 0), (0.56, 0.0), (0.6, 0.06), (0.6, 0.24), (0.56, 0.3), (0.3, 0.3)], 10)
    for s in range(3):
        o = At(b, 44 + s * 21, 0, 48, 0)
        for k in range(7):
            box(o, 'DECO_stand__' + ('Paint_d9692e' if k % 2 else 'Paint_e6ddca'), 0, 0.6 + k * 0.75, k * 1.1, 19, 0.5, 1.0, bottom=True)
        for a in (-9, 9):
            box(o, 'DECO_stand__HallSteel', a, 0, 7, 0.4, 9.5, 0.4)
        panel(o, 'DECO_stand__Fabric_e6ddca', [(-10, 9.6, 8), (10, 9.6, 8), (10, 8.6, -1), (-10, 8.6, -1)], 0.14)
    for x in (-52, -18, 16, 50):
        lamp_mast(b, x, 36, 15, 180, 'HallSteel', 'HallTubeWarm')


def cactus(b, x, y, z, s, yaw):
    o = At(b, x, y, z, yaw)
    c = 'DECO_cactus__Paint_5f7442'
    limb = lambda px, y0, y1, r: [o.solid(c, [[(px + r * m * math.cos(a), h0, r * m * math.sin(a)), (px + r * m * math.cos(e), h0, r * m * math.sin(e)), (px + r * k * math.cos(e), h1, r * k * math.sin(e)),
                                              (px + r * k * math.cos(a), h1, r * k * math.sin(a))]], (px, (h0 + h1) / 2 - 0.05, 0))
                                  for a, e in ((2 * math.pi * i / 8, 2 * math.pi * (i + 1) / 8) for i in range(8)) for (h0, m), (h1, k) in (((y0, 1), (y1, 0.9)), ((y1, 0.9), (y1 + r, 0.05)))]
    limb(0, -0.2, 3.1 * s, 0.26 * s)
    for side, lo, hi in ((-1, 1.2, 2.2), (1, 1.5, 2.7)):
        box(o, c, side * 0.42 * s, lo * s - 0.14 * s, 0, 0.7 * s, 0.3 * s, 0.3 * s, bottom=True)
        limb(side * 0.72 * s, lo * s - 0.14 * s, hi * s, 0.17 * s)


MAPS = {'dyno_garage': garage, 'dyno_brick': brick, 'dyno_tunnel': tunnel, 'dyno_desert': paddock}
