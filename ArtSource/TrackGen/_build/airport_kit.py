"""The airport's models for the venue kit (gulf_venue.py builds and exports them with the rest: `-- airport` for these alone).

Same conventions: metres, Z up, the side that faces the apron or the road is -Y, the foot at z 0; GV_* material slots.
"""
import math

import bmesh
import bpy

AIRPORT = ("GV_AirlinerA", "GV_AirlinerB", "GV_AirlinerC", "GV_TerminalHall", "GV_TerminalWing", "GV_JetBridge", "GV_ControlTower",
           "GV_HangarOpen", "GV_HangarShut", "GV_FuelTruck", "GV_AirStairs", "GV_BagTrain", "GV_ApronBus", "GV_PushTug")


def solid(m, corners, mat):
    """A hexahedron from its 8 corners (bottom 4 round, top 4 round)."""
    c = [m.v(p) for p in corners]
    return [m.face([c[k] for k in q], mat) for q in ((3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7))]


def outward(m, faces):
    bmesh.ops.recalc_face_normals(m.bm, faces=[f for f in faces if f])


def wheel(m, x, y, z, r, w):
    m.tube([(x - w / 2, y, z), (x + w / 2, y, z)], [r, r], 10, "GV_Tyre")
    m.tube([(x - w / 2 - 0.02, y, z), (x + w / 2 + 0.02, y, z)], [r * 0.5, r * 0.5], 8, "GV_Steel")


def text(m, body, x, y, z, height, mat, depth=0.12):
    """Raised lettering on a wall that faces -Y, centred on x, its foot at z."""
    bpy.ops.object.text_add()
    obj = bpy.context.object
    obj.data.body = body
    obj.data.align_x = "CENTER"
    obj.data.size = height / 0.72
    obj.data.extrude = depth / 2
    obj.data.resolution_u = 2
    bpy.ops.object.convert(target="MESH")
    obj = bpy.context.object
    verts = [m.v((x + p.co.x, y - p.co.z, z + p.co.y)) for p in obj.data.vertices]
    faces = [m.face([verts[i] for i in f.vertices], mat) for f in obj.data.polygons]
    outward(m, faces)
    bpy.data.objects.remove(obj, do_unlink=True)


def airliner(name, team):
    """A twin-jet, 37 m long and 36 m across, its nose to -Y, cabin lit."""
    m = __import__("__main__").Model(name)
    before = set(m.bm.faces)
    rings = [(-18.3, 0.12, 3.0), (-17.9, 0.62, 3.05), (-17.0, 1.16, 3.2), (-15.5, 1.64, 3.38), (-13.6, 1.92, 3.48), (-11.5, 1.98, 3.5),
             (7.5, 1.98, 3.5), (11.0, 1.8, 3.68), (14.6, 1.25, 4.15), (17.8, 0.6, 4.65), (18.9, 0.28, 4.8)]
    m.tube([(0, y, z) for y, _, z in rings], [r for _, r, _ in rings], 16, "GV_Hull")
    hull = set(m.bm.faces) - before
    outward(m, hull)
    m.bm.normal_update()
    tail, belly, dark = m.mat(team), m.mat("GV_TeamSilver"), m.mat("GV_WindowDark")
    for f in hull:
        c = f.calc_center_median()
        if c.y > 9.0:
            f.material_index = tail
        elif f.normal.z < -0.45:
            f.material_index = belly
        elif -17.0 < c.y < -15.5 and 0.3 < f.normal.z < 0.8:
            f.material_index = dark
    for s in (-1, 1):
        for k in range(21):  # cabin windows
            y = -11.2 + k * 0.92
            m.box(s * 1.72, s * 1.925, y - 0.17, y + 0.17, 3.72, 4.16, "GV_Window")
        for y in (-13.0, 7.3):  # doors
            m.box(s * 1.5, s * 1.95, y - 0.5, y + 0.5, 2.65, 4.5, "GV_TeamSilver")
        m.box(s * 1.8, s * 1.99, -12.0, 7.4, 3.0, 3.3, team)
        # wing, winglet, engine
        outward(m, solid(m, [(s * 1.2, -4.4, 2.0), (s * 1.2, 3.4, 2.1), (s * 17.2, 6.4, 3.45), (s * 17.2, 4.6, 3.45),
                             (s * 1.2, -4.0, 2.75), (s * 1.2, 3.4, 2.3), (s * 17.2, 6.4, 3.55), (s * 17.2, 4.7, 3.7)], "GV_Hull"))
        outward(m, solid(m, [(s * 17.1, 4.7, 3.45), (s * 17.1, 6.4, 3.45), (s * 17.35, 6.4, 3.5), (s * 17.35, 4.7, 3.5),
                             (s * 17.9, 6.3, 5.5), (s * 17.9, 7.1, 5.5), (s * 18.02, 7.1, 5.5), (s * 18.02, 6.3, 5.5)], team))
        ex, ez = s * 5.7, 1.7
        m.tube([(ex, -6.4, ez), (ex, -6.0, ez), (ex, -4.2, ez), (ex, -2.2, ez + 0.05)], [1.0, 1.12, 1.1, 0.72], 14, team)
        m.tube([(ex, -6.55, ez), (ex, -6.3, ez)], [0.98, 1.06], 14, "GV_Steel")
        m.tube([(ex, -6.6, ez), (ex, -6.5, ez)], [0.84, 0.84], 14, "GV_Dark")
        m.tube([(ex, -6.95, ez), (ex, -6.55, ez)], [0.04, 0.3], 8, "GV_Steel")
        m.tube([(ex, -2.3, ez + 0.05), (ex, -1.4, ez + 0.05)], [0.5, 0.2], 10, "GV_Dark")
        outward(m, solid(m, [(ex - 0.14, -4.6, 2.5), (ex - 0.14, 0.0, 2.5), (ex + 0.14, 0.0, 2.5), (ex + 0.14, -4.6, 2.5),
                             (ex - 0.14, -2.8, 2.85), (ex - 0.14, 0.4, 2.9), (ex + 0.14, 0.4, 2.9), (ex + 0.14, -2.8, 2.85)], "GV_Hull"))
        # tailplane
        outward(m, solid(m, [(s * 0.4, 14.6, 4.6), (s * 0.4, 17.9, 4.6), (s * 6.4, 18.8, 5.2), (s * 6.4, 17.5, 5.2),
                             (s * 0.4, 14.8, 4.95), (s * 0.4, 17.9, 4.8), (s * 6.4, 18.8, 5.28), (s * 6.4, 17.6, 5.34)], "GV_Hull"))
        # main gear
        m.box(s * 2.55, s * 2.85, 1.45, 1.75, 0.5, 2.4, "GV_Steel")
        for w in (-0.42, 0.42):
            wheel(m, s * 2.7 + w, 1.6, 0.55, 0.55, 0.36)
    outward(m, solid(m, [(-0.2, 11.6, 5.0), (0.2, 11.6, 5.0), (0.2, 17.8, 5.0), (-0.2, 17.8, 5.0),
                         (-0.1, 17.2, 12.0), (0.1, 17.2, 12.0), (0.1, 19.4, 12.0), (-0.1, 19.4, 12.0)], team))
    m.box(-0.14, 0.14, -13.2, -12.9, 0.4, 2.0, "GV_Steel")
    for w in (-0.25, 0.25):
        wheel(m, w, -13.05, 0.4, 0.4, 0.24)
    m.blob((-17.4, 4.6, 3.6), 0.16, "GV_Green", 1.0, 1)
    m.blob((17.4, 4.6, 3.6), 0.16, "GV_Red", 1.0, 1)
    m.blob((0, 19.0, 4.8), 0.16, "GV_Lamp", 1.0, 1)
    return m


def curve(points, steps=4):
    """Catmull-Rom through (y, z) points."""
    out = []
    for i in range(len(points) - 1):
        p0, p1 = points[max(0, i - 1)], points[i]
        p2, p3 = points[i + 1], points[min(len(points) - 1, i + 2)]
        for k in range(steps):
            t = k / steps
            out.append(tuple(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3)
                             for a, b, c, d in zip(p0, p1, p2, p3)))
    return out + [points[-1]]


def terminal(name, hx, depth, base, top, roof, sign=None):
    """A glass hall over its service floor, under one swept roof that shades the apron."""
    m = __import__("__main__").Model(name)
    hy = depth / 2
    m.box(-hx, hx, -hy - 1.5, hy, -2.0, base, "GV_Concrete")
    m.box(-hx, hx, -hy - 1.75, -hy - 1.5, base - 0.9, base + 1.0, "GV_Structure")
    for k in range(int(hx // 6) * 2):  # service doors, some open and lit
        x = -hx + 3.4 + k * (2 * hx - 6.8) / max(1, int(hx // 6) * 2 - 1)
        m.box(x - 1.7, x + 1.7, -hy - 1.62, -hy - 1.5, 0.0, 3.2, "GV_Warm" if k % 4 == 1 else "GV_Housing")
    m.wall(-hx + 0.6, hx - 0.6, -hy, hy - 0.6, base, top, "GV_FacadeTerminal", 3.0, 5.2)
    under = curve(roof)
    m.prism_x([(-hy, top - 0.1)] + [p for p in under if -hy < p[0] < hy - 0.6] + [(hy - 0.6, top - 0.1)], -hx + 0.6, hx - 0.6, "GV_Glass")
    n = len(under)
    over = [(y, z + 0.35 + 0.75 * math.sin(math.pi * (0.12 + 0.76 * i / (n - 1)))) for i, (y, z) in enumerate(under)]
    m.prism_x(under + list(reversed(over)), -hx - 0.02, hx + 0.02, "GV_Structure")
    y0, z0 = under[0]
    m.box(-hx, hx, y0 - 0.12, y0, z0 + 0.08, z0 + 0.34, "GV_Lamp")  # a line of light along the eaves
    bays = max(2, round(hx / 6))
    for k in range(bays + 1):
        x = -hx + 1.0 + k * (2 * hx - 2.0) / bays
        m.tube([(x, -hy - 1.2, base), (x, y0 + 1.4, z0 + 0.35)], [0.26, 0.2], 8, "GV_Structure")
    if sign:
        # hung under the eaves, before the columns
        m.box(-15.5, 15.5, y0 + 0.1, y0 + 0.5, z0 - 3.4, z0 + 0.2, "GV_Sign")
        text(m, sign, 0, y0 + 0.08, z0 - 2.7, 2.0, "GV_Lamp")
    return m


def terminal_hall():
    return terminal("GV_TerminalHall", 42.0, 34.0, 4.6, 15.0, [(-24.5, 15.4), (-17.0, 16.4), (-5.0, 20.5), (6.0, 21.5), (17.0, 18.0), (21.5, 16.6)], "TERMINAL 1")


def terminal_wing():
    return terminal("GV_TerminalWing", 30.0, 18.0, 4.4, 9.6, [(-14.0, 9.9), (-9.0, 10.3), (-2.0, 11.8), (5.0, 11.8), (11.0, 10.2)])


def jet_bridge():
    """From the terminal's wall (y 0) out to an aircraft's door, 26 m along -Y and down a little."""
    m = __import__("__main__").Model("GV_JetBridge")

    def length(y0, z0, y1, z1, w, h, mat):
        outward(m, solid(m, [(-w, y0, z0), (w, y0, z0), (w, y1, z1), (-w, y1, z1), (-w, y0, z0 + h), (w, y0, z0 + h), (w, y1, z1 + h), (-w, y1, z1 + h)], mat))

    m.cyl(0, -2.2, 0.0, 7.6, 1.9, 1.9, 12, "GV_Structure")
    length(0.0, 4.4, -14.0, 3.6, 1.55, 2.9, "GV_Structure")
    length(-12.5, 3.75, -24.0, 3.1, 1.3, 2.6, "GV_TeamSilver")
    for s in (-1, 1):
        for a, b, w in ((-4.6, -13.4, 1.57), (-14.6, -23.4, 1.32)):
            za, zb = 4.4 + (a + 0) * 0.0571, 4.4 + b * 0.0571
            outward(m, solid(m, [(s * (w - 0.1), a, za + 0.9), (s * w, a, za + 0.9), (s * w, b, zb + 0.9), (s * (w - 0.1), b, zb + 0.9),
                                 (s * (w - 0.1), a, za + 2.1), (s * w, a, za + 2.1), (s * w, b, zb + 2.1), (s * (w - 0.1), b, zb + 2.1)], "GV_Window"))
    m.cyl(0, -24.4, 2.9, 5.9, 2.0, 2.0, 10, "GV_Structure")
    m.box(-1.7, 1.7, -27.0, -25.0, 2.95, 5.5, "GV_Housing")
    for x in (-1.9, 1.9):  # the drive column
        m.box(x - 0.22, x + 0.22, -20.2, -19.8, 0.6, 3.6, "GV_Steel")
        wheel(m, x, -20.0, 0.6, 0.6, 0.5)
    m.box(-2.1, 2.1, -20.3, -19.7, 1.4, 1.9, "GV_Accent")
    m.box(-1.62, 1.62, -6.4, -5.8, 7.0, 7.25, "GV_Red")
    return m


def control_tower():
    m = __import__("__main__").Model("GV_ControlTower")
    m.box(-13, 13, -11, 11, -2.0, 0.15, "GV_Paving")
    m.wall(-9, 9, -7, 7, 0.0, 7.0, "GV_FacadeHotel", 3.0, 3.5)
    m.box(-9.4, 9.4, -7.4, 7.4, 7.0, 7.6, "GV_Structure")
    m.cyl(0, 0, 7.0, 33.0, 3.4, 2.7, 12, "GV_Structure")
    for z in (14.0, 21.0, 28.0):
        m.cyl(0, 0, z, z + 0.9, 3.4 - (z - 7) * 0.027 + 0.08, 3.4 - (z - 6) * 0.027 + 0.08, 12, "GV_TeamTeal")
    m.cyl(0, 0, 32.4, 35.2, 2.8, 5.6, 12, "GV_Structure")
    m.cyl(0, 0, 35.2, 35.9, 6.4, 6.4, 12, "GV_Steel")
    m.cyl(0, 0, 35.9, 37.0, 5.3, 5.5, 12, "GV_Structure")
    m.cyl(0, 0, 37.0, 40.4, 5.5, 6.5, 12, "GV_WindowDark")
    m.cyl(0, 0, 39.7, 40.0, 6.36, 6.46, 12, "GV_Warm")
    for k in range(12):
        a = 2 * math.pi * (k + 0.0) / 12
        m.tube([(5.56 * math.cos(a), 5.56 * math.sin(a), 37.0), (6.56 * math.cos(a), 6.56 * math.sin(a), 40.4)], [0.1, 0.1], 6, "GV_Structure")
    m.cyl(0, 0, 40.4, 41.3, 7.1, 6.2, 12, "GV_Structure")
    m.cyl(0, 0, 41.3, 42.6, 2.0, 2.0, 10, "GV_Steel")
    m.blob((0, 0, 43.8), 1.7, "GV_Hull", 1.0, 2)
    for x, y, h in ((3.4, 2.2, 7.0), (-3.6, 1.6, 5.0), (-1.5, -3.8, 4.0)):
        m.cyl(x, y, 41.0, 41.3 + h, 0.1, 0.05, 6, "GV_Steel")
    m.blob((3.4, 2.2, 48.5), 0.4, "GV_Red")
    return m


def hangar(name, hx, hy, eave, crown, opened):
    """An arched hall along y, its doors on -Y: slid to the sides (a road runs in), or shut but for a lit gap."""
    m = __import__("__main__").Model(name)
    n = 14
    arc = []
    for i in range(n + 1):
        a = math.pi * i / n
        arc.append((-hx * math.cos(a), eave + (crown - eave) * math.sin(a) ** 0.85))

    def shell(grow, y0, y1, thick, mat):
        new = []
        for i in range(n):
            (xa, za), (xb, zb) = arc[i], arc[i + 1]
            ka, kb = (hx + grow) / hx, (hx + grow) / hx
            la, lb = (hx + grow - thick) / hx, (hx + grow - thick) / hx
            up, low = grow, grow - thick
            new += solid(m, [(xa * la, y0, za + low), (xb * lb, y0, zb + low), (xb * kb, y0, zb + up), (xa * ka, y0, za + up),
                             (xa * la, y1, za + low), (xb * lb, y1, zb + low), (xb * kb, y1, zb + up), (xa * ka, y1, za + up)], mat)
        outward(m, new)

    shell(0.5, -hy - 1.2, hy + 0.4, 0.4, "GV_Structure")
    shell(0.12, -hy, hy, 0.1, "GV_TeamSilver")
    ribs = max(3, round(hy / 5.5))
    for k in range(ribs + 1):
        y = -hy + 0.4 + k * (2 * hy - 0.8) / ribs
        shell(0.05, y - 0.22, y + 0.22, 0.75, "GV_Steel")
        for s in (-1, 1):
            m.box(s * (hx - 0.75), s * (hx - 0.05), y - 0.25, y + 0.25, 0.0, eave + 0.2, "GV_Steel")
    for s in (-1, 1):
        m.wall(min(s * hx, s * (hx + 0.45)), max(s * hx, s * (hx + 0.45)), -hy, hy, -1.0, eave + 0.2, "GV_FacadeMetal", 4.8, 5.6)

    def gable(y0, y1, low, mat):
        pts = [(x, z) for x, z in arc if z >= low]
        a = [m.v((x, y0, z)) for x, z in pts]
        b = [m.v((x, y1, z)) for x, z in pts]
        new = [m.face(a, mat), m.face(list(reversed(b)), mat)]
        for i in range(len(pts)):
            j = (i + 1) % len(pts)
            new.append(m.face([a[i], b[i], b[j], a[j]], mat))
        outward(m, new)

    gable(hy - 0.2, hy + 0.3, eave, "GV_Structure")
    m.wall(-hx, hx, hy - 0.2, hy + 0.25, -1.0, eave + 0.05, "GV_FacadeMetal", 4.8, 5.6)
    gable(-hy - 0.9, -hy - 0.4, eave, "GV_Structure")
    m.box(-hx, hx, -hy - 1.05, -hy - 0.3, eave - 0.5, eave + 0.3, "GV_Accent")
    wide = 2.0 * hx / 12
    for k in range(12):
        x0 = -hx + k * wide
        if opened:  # leaves slid behind one another at the sides
            if k > 2:
                continue
            for s in (-1, 1):
                xa = s * (hx - 0.2)
                m.box(xa, xa - s * 3.2, -hy - 0.95 + k * 0.28, -hy - 0.75 + k * 0.28, 0.0, eave - 0.4, "GV_TeamTeal" if k == 0 else "GV_TeamSilver")
        else:
            shift = 0.0 if abs(k - 5.5) > 1 else (-1.4 if k == 5 else 1.4)
            m.box(x0 + 0.05 + shift, x0 + wide - 0.05 + shift, -hy - 0.85 + (k % 2) * 0.22, -hy - 0.68 + (k % 2) * 0.22, 0.0, eave - 0.4,
                  "GV_TeamTeal" if k % 4 == 0 else "GV_TeamSilver")
    if not opened:
        m.box(-1.5, 1.5, -hy - 0.3, -hy - 0.2, 0.0, eave - 0.6, "GV_Warm")
    else:
        for k in range(ribs):
            y = -hy + 0.4 + (k + 0.5) * (2 * hy - 0.8) / ribs
            for x in (-hx * 0.55, 0.0, hx * 0.55):
                top = eave + (crown - eave) * (1 - (x / hx) ** 2) ** 0.42
                m.box(x - 1.5, x + 1.5, y - 0.35, y + 0.35, top - 1.15, top - 0.9, "GV_Lamp")
                m.box(x - 0.04, x + 0.04, y - 0.04, y + 0.04, top - 0.9, top, "GV_Steel")
    text(m, "HANGAR 3" if opened else "HANGAR", 0, -hy - 0.95, eave + 1.2, 2.4 if opened else 1.7, "GV_TeamNavy", 0.16)
    return m


def fuel_truck():
    m = __import__("__main__").Model("GV_FuelTruck")
    m.box(-1.2, 1.2, -4.8, 4.6, 0.75, 1.1, "GV_Dark")
    m.box(-1.25, 1.25, -5.2, -3.1, 0.8, 2.9, "GV_Accent")
    m.box(-1.1, 1.1, -5.26, -5.2, 1.9, 2.7, "GV_WindowDark")
    for s in (-1, 1):
        m.box(s * 1.22, s * 1.29, -4.9, -3.6, 1.9, 2.7, "GV_WindowDark")
        m.box(s * 0.6, s * 1.0, -5.28, -5.2, 1.1, 1.35, "GV_Lamp")
    m.tube([(0, -2.8, 2.3), (0, -2.6, 2.3), (0, 4.3, 2.3), (0, 4.5, 2.3)], [1.0, 1.22, 1.22, 1.0], 14, "GV_Hull")
    m.tube([(0, 0.2, 2.3), (0, 1.4, 2.3)], [1.25, 1.25], 14, "GV_TeamRed")
    m.box(-0.35, 0.35, -2.2, 3.8, 3.5, 3.62, "GV_Steel")
    m.box(-0.5, 0.5, -4.5, -3.8, 2.9, 3.05, "GV_Red")
    for y in (-4.1, 1.9, 3.3):
        for s in (-1, 1):
            wheel(m, s * 1.05, y, 0.5, 0.5, 0.4)
    return m


def air_stairs():
    m = __import__("__main__").Model("GV_AirStairs")
    m.box(-1.1, 1.1, -3.6, 3.8, 0.55, 0.9, "GV_Dark")
    m.box(-1.1, 1.1, 2.0, 3.9, 0.9, 2.3, "GV_TeamTeal")
    m.box(-0.95, 0.95, 3.9, 3.95, 1.5, 2.2, "GV_WindowDark")
    steps = 12
    for k in range(steps):
        y = 2.2 - k * 0.42
        z = 0.95 + k * 0.17
        m.box(-0.8, 0.8, y - 0.42, y, z, z + 0.12, "GV_Steel")
    top_y, top_z = 2.2 - steps * 0.42, 0.95 + steps * 0.17
    m.box(-0.95, 0.95, top_y - 1.5, top_y, top_z - 0.1, top_z + 0.05, "GV_Steel")
    for s in (-1, 1):
        outward(m, solid(m, [(s * 0.82, 2.2, 0.7), (s * 0.95, 2.2, 0.7), (s * 0.95, top_y, top_z - 0.3), (s * 0.82, top_y, top_z - 0.3),
                             (s * 0.82, 2.2, 1.95), (s * 0.95, 2.2, 1.95), (s * 0.95, top_y, top_z + 1.0), (s * 0.82, top_y, top_z + 1.0)], "GV_Structure"))
        m.box(s * 0.82, s * 0.95, top_y - 1.5, top_y, top_z - 0.3, top_z + 1.0, "GV_Structure")
        m.box(s * 0.7, s * 0.9, top_y - 1.2, top_y - 1.0, 0.8, top_z, "GV_Steel")
        for y in (-2.8, 2.8):
            wheel(m, s * 0.95, y, 0.42, 0.42, 0.32)
    return m


def bag_train():
    m = __import__("__main__").Model("GV_BagTrain")
    m.box(-0.75, 0.75, -6.6, -4.4, 0.35, 1.0, "GV_Accent")
    m.box(-0.7, 0.7, -5.2, -4.5, 1.0, 1.9, "GV_Dark")
    m.box(-0.72, 0.72, -5.9, -4.4, 1.95, 2.05, "GV_Accent")
    for s in (-1, 1):
        m.box(s * 0.62, s * 0.7, -5.85, -5.77, 1.0, 1.95, "GV_Steel")
        m.box(s * 0.35, s * 0.6, -6.66, -6.6, 0.65, 0.85, "GV_Lamp")
        for y in (-6.1, -4.9):
            wheel(m, s * 0.7, y, 0.33, 0.33, 0.25)
    bags = ("GV_TeamRed", "GV_TeamNavy", "GV_TeamTeal", "GV_TeamOrange", "GV_Dark", "GV_CrowdD")
    for c in range(3):
        y = -2.6 + c * 3.4
        m.box(-0.8, 0.8, y - 1.3, y + 1.3, 0.45, 0.6, "GV_Steel")
        m.box(-0.05, 0.05, y - 2.1, y - 1.3, 0.45, 0.55, "GV_Steel")
        m.box(-0.85, 0.85, y - 1.35, y + 1.35, 2.0, 2.1, "GV_TeamNavy")
        for x in (-0.78, 0.78):
            for dy in (-1.25, 1.25):
                m.box(x - 0.04, x + 0.04, y + dy - 0.04, y + dy + 0.04, 0.6, 2.0, "GV_Steel")
            for dy in (-0.9, 0.9):
                wheel(m, x * 0.85, y + dy, 0.26, 0.26, 0.2)
        for k in range(6):
            bx, by = (-0.4 if k % 2 else 0.4), y - 0.85 + (k // 2) * 0.82
            h = 0.5 + 0.22 * ((k * 7 + c * 3) % 4)
            m.box(bx - 0.32, bx + 0.32, by - 0.34, by + 0.34, 0.6, 0.6 + h, bags[(k + c * 2) % 6])
    return m


def apron_bus():
    m = __import__("__main__").Model("GV_ApronBus")
    m.box(-1.45, 1.45, -6.6, 6.6, 0.3, 1.25, "GV_TeamNavy")
    m.box(-1.45, 1.45, -6.6, 6.6, 1.25, 2.75, "GV_Window")
    m.box(-1.5, 1.5, -6.65, 6.65, 2.75, 3.1, "GV_Hull")
    for k in range(8):
        y = -6.6 + k * 13.2 / 7
        for s in (-1, 1):
            m.box(s * 1.4, s * 1.5, y - 0.12, y + 0.12, 1.25, 2.75, "GV_Hull")
    for s in (-1, 1):
        m.box(s * 0.8, s * 1.25, -6.66, -6.6, 0.6, 0.85, "GV_Lamp")
        for y in (-4.4, 4.4):
            wheel(m, s * 1.25, y, 0.48, 0.48, 0.35)
    return m


def push_tug():
    m = __import__("__main__").Model("GV_PushTug")
    m.box(-1.5, 1.5, -3.3, 3.3, 0.35, 1.15, "GV_Accent")
    m.box(-1.5, 1.5, 1.6, 3.3, 1.15, 1.45, "GV_Accent")
    m.box(-1.0, 1.0, -0.6, 1.4, 1.15, 2.3, "GV_WindowDark")
    m.box(-1.1, 1.1, -0.7, 1.5, 2.3, 2.45, "GV_Accent")
    m.box(-0.25, 0.25, 0.2, 0.7, 2.45, 2.65, "GV_Red")
    m.box(-0.08, 0.08, -6.4, -3.3, 0.5, 0.65, "GV_TeamRed")
    for s in (-1, 1):
        for y in (-2.1, 2.1):
            wheel(m, s * 1.3, y, 0.6, 0.6, 0.45)
        m.box(s * 0.7, s * 1.2, -3.36, -3.3, 0.75, 0.95, "GV_Lamp")
    return m


def builders():
    return [airliner("GV_AirlinerA", "GV_TeamNavy"), airliner("GV_AirlinerB", "GV_TeamRed"), airliner("GV_AirlinerC", "GV_TeamTeal"),
            terminal_hall(), terminal_wing(), jet_bridge(), control_tower(), hangar("GV_HangarOpen", 33.0, 30.0, 11.0, 19.5, True),
            hangar("GV_HangarShut", 21.0, 19.0, 9.0, 15.0, False), fuel_truck(), air_stairs(), bag_train(), apron_bus(), push_tug()]
