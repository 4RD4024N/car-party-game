# TAÇ KAPMA map 1 - "Sirk Çadırı": inside a big top at night (docs/MapPlan.md 3.3.1).
#   A round sawdust floor 46 m across with a 0.4 m curb; the circus ring in the middle is a drum 14 m across and 1.2 m
#   high with four ramps (the King-of-the-Hill ring is on top of it); four elephant pedestals halfway out at 45 deg as
#   cover; a clown cannon at the edge (+X) that fires a big ball across the ring; a trapeze bar hanging from a swivel
#   under the lighting truss that swings low over the ring; follow spots and colour washes on the truss; bunting from
#   the truss to the canvas; a safety-net pit round the floor, padded pit wall, the audience in silhouette on seven
#   tiers, four king poles and the striped tent (120 m dome, no collider).
# Usage: blender -b --factory-startup --python ArtSource/Maps/_build/HillCircus.py
# Out:   Assets/_Game/Art/Arenas/HillCircus.fbx, ArtSource/Maps/HillCircus.blend, ArtSource/Maps/_build/HillCircus_report.json
#
# Object prefixes (PrototypeBuilder.SetupPrefixedObjects + HillCircusMapBuilder):
#   ROAD_/SOLID_  mesh collider, static        COL_   collider only (no renderer)
#   DECO_/BLD_    static look                  ANIM_  moved by HillCircusRig at runtime (not static)
#   GLOW_         lit by itself (emissive palette); children of ANIM_ objects move with them
#   MK_           markers (empties)
# Colours snap to the nearest cell already on the city palette (the palette is never added to).
import sys, os, math, random, json
import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import arena_lib as L
from arena_lib import MB, mk, face_dir_deg

OUT_FBX = os.path.join(BASE, "Assets", "_Game", "Art", "Arenas", "HillCircus.fbx")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "HillCircus.blend")
OUT_REPORT = os.path.join(HERE, "HillCircus_report.json")

# ---------------------------------------------------------------- palette: nearest existing cell, never a new one
_orig = L.cell_of
_snap, _pal = {}, []


def near(h):
    h = h.lower().lstrip("#")
    if h in _snap:
        return _snap[h]
    if not _pal:
        for cy in range(16):
            for cx in range(16):
                r, g, b, a = L._cellpx(cx, cy)
                _pal.append(("%02x%02x%02x" % (r, g, b), (r, g, b)))
    rgb = tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))
    best = min(_pal, key=lambda e: sum((e[1][k] - rgb[k]) ** 2 for k in range(3)))
    _snap[h] = best[0]
    return best[0]


L.cell_of = lambda h: _orig(near(h))
L.new_scene()

# ---------------------------------------------------------------- colours (cells of the palette)
SAW_A, SAW_B = "e6d3a8", "b5a784"           # sawdust (both on the Sand surface; d8c68a was Plastic: a sheen)
# Map revision (ART_BIBLE §3, colour = surface): the ring's painted floor bands matte (Plaster), not Plastic.
RING_RED, RING_CREAM, RING_NAVY = "c46a45", "ebddbe", "2f4468"
# Crowd cards in three muted tones of the tent (ART_BIBLE §7.5), not five near-black boxes.
CROWD = ["7a2024", "2f4468", "8d8770"]
RED, RED_D, RED_DD = "d62828", "a82a22", "7a2024"
CREAM, WHITE = "efefea", "f2f2ed"
GOLD, GOLD_M = "fad940", "e0b030"
NAVY, BLUE, BLUE_L = "1e2e52", "2a5fa8", "3a66c8"
WOOD_A, WOOD_B, WOOD_D, WOOD_DD = "b07a45", "9e7a4c", "4b3524", "45331f"
GREY_E, GREY_E2, PINK = "9aa1a9", "7c828a", "f0b8c0"
DARK, DARK2, DARK3, DARK4 = "121214", "18181a", "1f1f24", "26262e"
METAL, METAL_L = "3a3c41", "8e949b"
ROPE = "c8b88c"
LAMP, LENS = "ffe27a", "fff2bf"
GREEN, ORANGE = "3e8a48", "f28c26"

# ---------------------------------------------------------------- layout (metres, Blender: Z up, floor top z = 0)
R_FLOOR, R_CURB = 23.0, 23.5
DRUM_R, DRUM_H, CHORD = 7.0, 1.2, 6.55            # drum circle clipped to |x|,|y| <= CHORD: flat ramp seats
CHORD_HW = math.sqrt(DRUM_R ** 2 - CHORD ** 2)     # 2.47: half the ramp width
RAMP_LEN = 6.0
HILL_R = 6.0
PED_R, PED_DIST = 1.5, 15.0
PIT_WALL_R, PIT_TOP, PIT_FLOOR, NET_Z = 36.0, 2.0, -9.0, -6.0
SHELL_R, SHELL_TOP = 35.8, 26.0
CANNON_PIVOT = (20.0, 0.0, 0.5)
TRAPEZE_PIVOT = (0.0, 0.0, 21.0)
TRAPEZE_PARK = 9.0                                  # rope length (m) while parked high
TRUSS_R, TRUSS_Z = 20.0, 21.4
TENT_R = 60.0
TIERS, TIER_D, TIER_H, TIER_R0 = 7, 2.4, 1.6, 37.0
GAP_A0, GAP_A1 = 170.0, 190.0
LIFT0 = 0.02                                        # the first step / runway over the pit wall's ledge                      # artists' entrance in the stands (degrees)

ROOT = mk("ARENA_01_circus", (0, 0, 0), display="PLAIN_AXES", size=3.0)
INFO = {"objects": {}}
UP = Vector((0, 0, 1))


def V(*p):
    return Vector(p if len(p) == 3 else p[0])


def build(mb, name, loc=(0, 0, 0), parent=None):
    ob = mb.build(name, loc=loc, parent=parent if parent is not None else ROOT)
    return ob


# ---------------------------------------------------------------- frames and primitives
class Frame:
    """A local frame: origin and axes X (forward), Y (left), Z (up), in world space."""

    def __init__(self, o=(0, 0, 0), yaw_deg=0.0, X=None, Y=None, Z=None):
        self.o = Vector(o)
        if X is not None:
            self.X, self.Y, self.Z = Vector(X).normalized(), Vector(Y).normalized(), Vector(Z).normalized()
        else:
            a = math.radians(yaw_deg)
            self.X = Vector((math.cos(a), math.sin(a), 0))
            self.Y = Vector((-math.sin(a), math.cos(a), 0))
            self.Z = Vector((0, 0, 1))

    def p(self, x, y, z):
        return self.o + self.X * x + self.Y * y + self.Z * z

    def d(self, x, y, z):
        return self.X * x + self.Y * y + self.Z * z


W0 = Frame()


def fbox(mb, F, x0, x1, y0, y1, z0, z1, col, top=None, skip=()):
    c = F.p((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)
    P = lambda x, y, z: tuple(F.p(x, y, z))
    if "+z" not in skip:
        mb.face([P(x0, y0, z1), P(x1, y0, z1), P(x1, y1, z1), P(x0, y1, z1)], top or col, away=tuple(c))
    if "-z" not in skip:
        mb.face([P(x0, y0, z0), P(x1, y0, z0), P(x1, y1, z0), P(x0, y1, z0)], col, away=tuple(c))
    if "+x" not in skip:
        mb.face([P(x1, y0, z0), P(x1, y1, z0), P(x1, y1, z1), P(x1, y0, z1)], col, away=tuple(c))
    if "-x" not in skip:
        mb.face([P(x0, y0, z0), P(x0, y1, z0), P(x0, y1, z1), P(x0, y0, z1)], col, away=tuple(c))
    if "+y" not in skip:
        mb.face([P(x0, y1, z0), P(x1, y1, z0), P(x1, y1, z1), P(x0, y1, z1)], col, away=tuple(c))
    if "-y" not in skip:
        mb.face([P(x0, y0, z0), P(x1, y0, z0), P(x1, y0, z1), P(x0, y0, z1)], col, away=tuple(c))


def octa(hy, z0, z1, k=0.3):
    c = k * min(hy, (z1 - z0) / 2)
    return [(hy, z0 + c), (hy, z1 - c), (hy - c, z1), (-hy + c, z1), (-hy, z1 - c), (-hy, z0 + c), (-hy + c, z0), (hy - c, z0)]


def xloft(mb, F, secs, col, cap0=True, cap1=True, colfn=None, k=0.3):
    """Octagonal sections (x, half width, z0, z1) lofted along the frame's X axis."""
    rings = [[F.p(x, y, z) for (y, z) in octa(hy, z0, z1, k)] for (x, hy, z0, z1) in secs]
    for s in range(len(rings) - 1):
        a, b = rings[s], rings[s + 1]
        ctr = (F.p(secs[s][0], 0, (secs[s][2] + secs[s][3]) / 2) + F.p(secs[s + 1][0], 0, (secs[s + 1][2] + secs[s + 1][3]) / 2)) / 2
        for i in range(8):
            j = (i + 1) % 8
            c = colfn(s, i) if colfn else col
            mb.face([tuple(a[i]), tuple(a[j]), tuple(b[j]), tuple(b[i])], c, away=tuple(ctr))
    if cap0:
        mb.face([tuple(p) for p in rings[0]], col, hint=tuple(-F.X))
    if cap1:
        mb.face([tuple(p) for p in rings[-1]], col, hint=tuple(F.X))


def lathe(mb, F, prof, n, colfn, a0=0.0):
    """Revolve a (t, r) profile about the frame's Z axis (t along Z). Profile order: from the axis at the start,
    out, along and back in at the end - the outward normal of each segment is (-dr, dt)."""
    for s in range(len(prof) - 1):
        (t0, r0), (t1, r1) = prof[s], prof[s + 1]
        nt, nr = -(r1 - r0), (t1 - t0)
        for i in range(n):
            a, b = a0 + 2 * math.pi * i / n, a0 + 2 * math.pi * (i + 1) / n
            am = (a + b) / 2
            ra = F.X * math.cos(a) + F.Y * math.sin(a)
            rb = F.X * math.cos(b) + F.Y * math.sin(b)
            rm = F.X * math.cos(am) + F.Y * math.sin(am)
            pts = [F.o + F.Z * t0 + ra * r0, F.o + F.Z * t0 + rb * r0, F.o + F.Z * t1 + rb * r1, F.o + F.Z * t1 + ra * r1]
            hint = F.Z * nt + rm * nr
            mb.face([tuple(p) for p in pts], colfn(s, i), hint=tuple(hint))


def axis_frame(o, d):
    """A frame whose Z axis runs along d (for lathes along any direction)."""
    d = Vector(d).normalized()
    ref = Vector((0, 0, 1)) if abs(d.z) < 0.9 else Vector((1, 0, 0))
    x = ref.cross(d).normalized()
    y = d.cross(x).normalized()
    return Frame(o, X=x, Y=y, Z=d)


def tube(mb, pts, w, col, side=None, cap0=False, cap1=False, colfn=None):
    """A square-section tube along a polyline (continuous: no overlapping segments). side: a fixed side axis
    (for curves in one plane), else from the tangent and up."""
    pts = [Vector(p) for p in pts]
    n = len(pts)
    secs = []
    for i in range(n):
        if i == 0:
            t = pts[1] - pts[0]
        elif i == n - 1:
            t = pts[-1] - pts[-2]
        else:
            t = (pts[i + 1] - pts[i - 1])
        t.normalize()
        s = Vector(side) if side is not None else t.cross(UP)
        if s.length < 1e-6:
            s = t.cross(Vector((1, 0, 0)))
        s.normalize()
        u = s.cross(t).normalized()
        ww = w(i) if callable(w) else w
        h = ww / 2
        secs.append([pts[i] + s * h + u * h, pts[i] - s * h + u * h, pts[i] - s * h - u * h, pts[i] + s * h - u * h])
    for i in range(n - 1):
        a, b = secs[i], secs[i + 1]
        ctr = (pts[i] + pts[i + 1]) / 2
        for k in range(4):
            j = (k + 1) % 4
            mb.face([tuple(a[k]), tuple(a[j]), tuple(b[j]), tuple(b[k])], colfn(i, k) if colfn else col, away=tuple(ctr))
    if cap0:
        mb.face([tuple(p) for p in secs[0]], col, hint=tuple(pts[0] - pts[1]))
    if cap1:
        mb.face([tuple(p) for p in secs[-1]], col, hint=tuple(pts[-1] - pts[-2]))


def star(mb, c, u, v, n, R, r, col, rot=0.0):
    c, u, v = Vector(c), Vector(u).normalized(), Vector(v).normalized()
    pts = []
    for k in range(10):
        a = rot + math.pi / 2 + k * math.pi / 5
        rr = R if k % 2 == 0 else r
        pts.append(c + u * (rr * math.cos(a)) + v * (rr * math.sin(a)))
    for k in range(10):
        mb.face([tuple(c), tuple(pts[k]), tuple(pts[(k + 1) % 10])], col, hint=tuple(n))


def octahedron(mb, c, s, col):
    c = Vector(c)
    P = [c + Vector((s, 0, 0)), c + Vector((0, s, 0)), c + Vector((-s, 0, 0)), c + Vector((0, -s, 0))]
    top, bot = c + Vector((0, 0, s * 1.3)), c - Vector((0, 0, s * 1.3))
    for k in range(4):
        a, b = P[k], P[(k + 1) % 4]
        mb.face([tuple(a), tuple(b), tuple(top)], col, away=tuple(c))
        mb.face([tuple(b), tuple(a), tuple(bot)], col, away=tuple(c))


def band(mb, r0, r1, z, angles, colfn, down=False):
    for i in range(len(angles) - 1):
        a, b = angles[i], angles[i + 1]
        pts = [(r0 * math.cos(a), r0 * math.sin(a), z), (r1 * math.cos(a), r1 * math.sin(a), z),
               (r1 * math.cos(b), r1 * math.sin(b), z), (r0 * math.cos(b), r0 * math.sin(b), z)]
        if r0 <= 1e-9:
            pts = [(0, 0, z), pts[1], pts[2]]
        mb.face(pts, colfn(i), hint=(0, 0, -1 if down else 1))


def wall(mb, r, z0, z1, angles, colfn, inward=False):
    for i in range(len(angles) - 1):
        a, b = angles[i], angles[i + 1]
        am = (a + b) / 2
        mb.face([(r * math.cos(a), r * math.sin(a), z0), (r * math.cos(b), r * math.sin(b), z0),
                 (r * math.cos(b), r * math.sin(b), z1), (r * math.cos(a), r * math.sin(a), z1)], colfn(i),
                hint=((-1 if inward else 1) * math.cos(am), (-1 if inward else 1) * math.sin(am), 0))


def ring_tube(mb, R, z, w, h, n, col, a0=0.0):
    """A closed rope / pipe ring: a rectangular section swept round a circle (continuous)."""
    A = [a0 + 2 * math.pi * i / n for i in range(n + 1)]
    band(mb, R - w / 2, R + w / 2, z + h, A, lambda i: col)
    band(mb, R - w / 2, R + w / 2, z, A, lambda i: col, down=True)
    wall(mb, R + w / 2, z, z + h, A, lambda i: col)
    wall(mb, R - w / 2, z, z + h, A, lambda i: col, inward=True)


def uniform(n, a0=0.0, a1=2 * math.pi):
    return [a0 + (a1 - a0) * i / n for i in range(n + 1)]


# ================================================================ FLOOR, CURB, PIT
def floor():
    A = uniform(64)
    mb = MB()
    band(mb, 0.0, DRUM_R, 0.0, A, lambda i: SAW_A)
    band(mb, DRUM_R, 15.0, 0.0, A, lambda i: SAW_A if (i // 2) % 2 == 0 else SAW_B)
    band(mb, 15.0, 15.4, 0.0, A, lambda i: RING_CREAM)
    band(mb, 15.4, 21.4, 0.0, A, lambda i: RING_RED if (i // 2) % 2 == 0 else RING_CREAM)
    band(mb, 21.4, 21.6, 0.0, A, lambda i: GOLD)
    band(mb, 21.6, R_FLOOR, 0.0, A, lambda i: RING_NAVY)
    build(mb, "ROAD_HillCircusFloor")

    # Gold stars on the navy band (decals, +3 cm).
    mb = MB()
    for k in range(24):
        a = 2 * math.pi * (k + 0.5) / 24
        c = (22.3 * math.cos(a), 22.3 * math.sin(a), 0.03)
        star(mb, c, (math.cos(a), math.sin(a), 0), (-math.sin(a), math.cos(a), 0), (0, 0, 1), 0.55, 0.23, GOLD, rot=-math.pi / 2)
    build(mb, "DECO_HillCircusFloorStars")

    # The curb: 0.4 m, red / white blocks, gold top; its outer face runs down into the slab skirt.
    mb = MB()
    prof_rz = [(R_CURB, -1.2), (R_CURB, 0.3), (R_CURB - 0.1, 0.4), (R_FLOOR + 0.1, 0.4), (R_FLOOR, 0.3), (R_FLOOR, 0.0)]
    A = uniform(96)
    for s in range(len(prof_rz) - 1):
        (r0, z0), (r1, z1) = prof_rz[s], prof_rz[s + 1]
        nr, nz = (z1 - z0), -(r1 - r0)
        for i in range(96):
            a, b = A[i], A[i + 1]
            am = (a + b) / 2
            col = GOLD if s in (1, 2, 3) else (RED if (i // 2) % 2 == 0 else WHITE)
            mb.face([(r0 * math.cos(a), r0 * math.sin(a), z0), (r0 * math.cos(b), r0 * math.sin(b), z0),
                     (r1 * math.cos(b), r1 * math.sin(b), z1), (r1 * math.cos(a), r1 * math.sin(a), z1)], col,
                    hint=(nr * math.cos(am), nr * math.sin(am), nz))
    build(mb, "SOLID_HillCircusCurb")

    # Under the floor: the slab's skirt and the ring's support down to the pit floor (seen from the pit).
    mb = MB()
    A = uniform(48)
    for (r0, z0), (r1, z1), col in (((R_CURB, -1.2), (21.0, -2.2), RED_DD), ((21.0, -2.2), (21.0, PIT_FLOOR), DARK4)):
        for i in range(48):
            a, b = A[i], A[i + 1]
            am = (a + b) / 2
            nr, nz = (z1 - z0), -(r1 - r0)
            # this profile runs outer -> inner going down: the visible side faces down / out
            mb.face([(r0 * math.cos(a), r0 * math.sin(a), z0), (r0 * math.cos(b), r0 * math.sin(b), z0),
                     (r1 * math.cos(b), r1 * math.sin(b), z1), (r1 * math.cos(a), r1 * math.sin(a), z1)], col,
                    hint=(-nr * math.cos(am), -nr * math.sin(am), -nz))
    band(mb, 21.0, PIT_WALL_R, PIT_FLOOR, A, lambda i: DARK2 if i % 2 else DARK)
    build(mb, "DECO_HillCircusPit")

    # The safety net: radial ropes over ring ropes (different heights: never a shared plane).
    mb = MB()
    for k in range(72):
        a = 2 * math.pi * k / 72
        F = Frame((0, 0, 0), math.degrees(a))
        fbox(mb, F, 22.3, 35.5, -0.04, 0.04, NET_Z + 0.02, NET_Z + 0.1, ROPE, skip=("-x", "+x"))
    for rr in (22.6, 24.0, 25.4, 26.8, 28.2, 29.6, 31.0, 32.4, 33.8, 35.2):
        ring_tube(mb, rr, NET_Z - 0.03, 0.08, 0.08, 48, CREAM)
    build(mb, "DECO_HillCircusNet")
    mb = MB()
    band(mb, 21.0, SHELL_R - 0.05, NET_Z - 0.15, uniform(48), lambda i: DARK)
    build(mb, "COL_HillCircusNet")

    # Padded pit wall: navy / blue cushions, gold top band, the top ledge meeting the first tier.
    mb = MB()
    A = uniform(96)
    wall(mb, PIT_WALL_R, PIT_FLOOR, -0.4, A, lambda i: DARK3, inward=True)
    wall(mb, PIT_WALL_R, -0.4, 1.6, A, lambda i: NAVY if i % 2 else BLUE, inward=True)
    wall(mb, PIT_WALL_R, 1.6, PIT_TOP, A, lambda i: GOLD_M, inward=True)
    band(mb, PIT_WALL_R, TIER_R0 + 0.1, PIT_TOP, A, lambda i: RED_DD)   # runs 10 cm under the stands' first step
    build(mb, "SOLID_HillCircusPitWall")

    # Containment shell: invisible, in front of the pit wall up to a lid over the whole tent's play space.
    mb = MB()
    A = uniform(64)
    wall(mb, SHELL_R, PIT_FLOOR - 1.0, SHELL_TOP, A, lambda i: DARK, inward=True)
    band(mb, 0.0, SHELL_R, SHELL_TOP, A, lambda i: DARK, down=True)
    build(mb, "COL_HillCircusShell")

    # Little bulbs along the pit wall's top (glow).
    mb = MB()
    for k in range(150):
        a = 2 * math.pi * (k + 0.5) / 150
        octahedron(mb, (35.82 * math.cos(a), 35.82 * math.sin(a), 1.8), 0.09, LAMP)
    build(mb, "GLOW_HillCircusWallBulbs")


# ================================================================ THE RING (drum + ramps)
def drum_angles():
    base = uniform(64)[:-1]
    e = math.atan2(CHORD_HW, CHORD)
    extra = []
    for k in range(4):
        c = k * math.pi / 2
        extra += [(c - e) % (2 * math.pi), (c + e) % (2 * math.pi)]
    allA = sorted(set([round(a, 9) for a in base + extra]))
    out = []
    for a in allA:
        if not out or a - out[-1] > 1e-4:
            out.append(a)
    out.append(out[0] + 2 * math.pi)
    return out


def drum_r(a):
    c, s = abs(math.cos(a)), abs(math.sin(a))
    r = DRUM_R
    if c > 1e-9:
        r = min(r, CHORD / c)
    if s > 1e-9:
        r = min(r, CHORD / s)
    return r


def ring():
    A = drum_angles()
    mb = MB()
    n = len(A) - 1
    H = DRUM_H
    for i in range(n):
        a, b = A[i], A[i + 1]
        ra, rb = drum_r(a), drum_r(b)
        P = lambda r, ang: (r * math.cos(ang), r * math.sin(ang), H)
        rings = [(0.0, 2.6, RED_D if (i // 2) % 2 else RED), (2.6, 5.75, RED), (5.75, 6.25, GOLD)]
        for r0, r1, col in rings:
            if r0 <= 0:
                mb.face([(0, 0, H), P(r1, a), P(r1, b)], col, hint=UP)
            else:
                mb.face([P(r0, a), P(r1, a), P(r1, b), P(r0, b)], col, hint=UP)
        mb.face([P(6.25, a), P(ra, a), P(rb, b), P(6.25, b)], CREAM if (i // 2) % 2 == 0 else "e8e4d4", hint=UP)
        # walls (not on the ramp seats: hidden inside the ramps)
        mid = (a + b) / 2
        if drum_r(mid) < DRUM_R - 1e-6:
            continue
        pa0, pb0 = (ra * math.cos(a), ra * math.sin(a)), (rb * math.cos(b), rb * math.sin(b))
        nrm = (math.cos(mid), math.sin(mid), 0)
        panel = RED if (i // 2) % 2 == 0 else WHITE
        for z0, z1, col in ((0.0, 0.22, GOLD_M), (0.22, 1.0, panel), (1.0, H, GOLD_M)):
            mb.face([(pa0[0], pa0[1], z0), (pb0[0], pb0[1], z0), (pb0[0], pb0[1], z1), (pa0[0], pa0[1], z1)], col, hint=nrm)
    build(mb, "ROAD_HillCircusRing")

    # Decals: the gold star in the middle of the ring (+3 cm) and stars on the drum's red panels (+3 cm out).
    mb = MB()
    star(mb, (0, 0, H + 0.03), (1, 0, 0), (0, 1, 0), (0, 0, 1), 2.1, 0.85, GOLD)
    star(mb, (0, 0, H + 0.06), (1, 0, 0), (0, 1, 0), (0, 0, 1), 0.9, 0.36, WHITE)
    for i in range(n):
        a, b = A[i], A[i + 1]
        if (i // 2) % 2 or abs(drum_r(a) - DRUM_R) > 1e-6 or abs(drum_r(b) - DRUM_R) > 1e-6 or i % 2:
            continue
        pa = Vector((DRUM_R * math.cos(a), DRUM_R * math.sin(a), 0.61))
        pb = Vector((DRUM_R * math.cos(b), DRUM_R * math.sin(b), 0.61))
        c = (pa + pb) / 2
        u = (pb - pa).normalized()
        nrm = Vector((c.x, c.y, 0)).normalized()
        star(mb, c + nrm * 0.03, u, (0, 0, 1), nrm, 0.3, 0.13, GOLD)
    build(mb, "DECO_HillCircusRingStars")

    # Four ramps, from the floor up onto the flat seats of the drum; plank stripes, red sides, yellow chevrons.
    mb = MB()
    mbd = MB()
    for k in range(4):
        F = Frame((0, 0, 0), 90.0 * k)
        u0, u1, hw = CHORD, CHORD + RAMP_LEN, CHORD_HW
        steps = 8
        for s in range(steps):
            ua, ub = u0 + RAMP_LEN * s / steps, u0 + RAMP_LEN * (s + 1) / steps
            za, zb = DRUM_H * (1 - s / steps), DRUM_H * (1 - (s + 1) / steps)
            pts = [F.p(ua, -hw, za), F.p(ub, -hw, zb), F.p(ub, hw, zb), F.p(ua, hw, za)]
            mb.face([tuple(p) for p in pts], WOOD_A if s % 2 == 0 else WOOD_B, hint=(0, 0, 1))
        for sy in (-1, 1):
            mb.face([tuple(F.p(u0, sy * hw, 0)), tuple(F.p(u1, sy * hw, 0)), tuple(F.p(u0, sy * hw, DRUM_H))], RED_D,
                    hint=tuple(F.Y * sy))
        # chevrons pointing up the ramp, on its slope (+3 cm along the slope's normal)
        slope_n = (F.X * (DRUM_H / RAMP_LEN) + F.Z).normalized()
        along = (F.X * -RAMP_LEN + F.Z * DRUM_H).normalized()   # up the ramp
        side = F.Y
        for uc in (CHORD + 1.8, CHORD + 4.0):
            zc = DRUM_H * (1 - (uc - CHORD) / RAMP_LEN)
            c = F.p(uc, 0, zc) + slope_n * 0.03
            for sgn in (-1, 1):
                p0 = c + side * (sgn * 1.6) - along * 0.55
                p1 = c + side * (sgn * 1.6) - along * 0.05
                p2 = c + along * 0.45
                p3 = c - along * 0.05
                mbd.face([tuple(p0), tuple(p1), tuple(p2), tuple(p3)], GOLD, hint=tuple(slope_n))
    build(mb, "ROAD_HillCircusRamps")
    build(mbd, "DECO_HillCircusRampMarks")


# ================================================================ ELEPHANT PEDESTALS
def elephant(mb, F):
    G = GREY_E
    # legs (no bottom faces: they stand on the tub), inset from the body's sides
    for lx in (0.72, -0.72):
        for ly in (0.4, -0.4):
            fbox(mb, F, lx - 0.21, lx + 0.21, ly - 0.21, ly + 0.21, 0.0, 1.15, G, skip=("-z",))
            fbox(mb, F, lx + 0.12, lx + 0.24, ly - 0.14, ly + 0.14, 0.0, 0.12, WHITE, skip=("-z",))
    xloft(mb, F, [(-1.25, 0.55, 1.1, 2.1), (-0.9, 0.72, 0.95, 2.35), (0.6, 0.74, 0.95, 2.4), (1.05, 0.6, 1.1, 2.3)], G)
    # blanket and its gold fringe
    xloft(mb, F, [(-0.7, 0.8, 1.75, 2.47), (0.7, 0.8, 1.75, 2.47)], RED)
    xloft(mb, F, [(-0.72, 0.82, 1.62, 1.78), (0.72, 0.82, 1.62, 1.78)], GOLD)
    # head
    xloft(mb, F, [(1.0, 0.5, 1.6, 2.65), (1.6, 0.45, 1.55, 2.55), (1.85, 0.3, 1.6, 2.3)], G)
    # headdress: a gold band and a red plume
    xloft(mb, F, [(1.15, 0.36, 2.58, 2.78), (1.55, 0.3, 2.5, 2.7)], GOLD)
    tube(mb, [F.p(1.35, 0, 2.7), F.p(1.25, 0, 3.15), F.p(1.05, 0, 3.4)], lambda i: [0.2, 0.16, 0.08][i], RED, side=F.Y, cap1=True)
    # ears: grey outside, pink inside (two faces 6 cm apart)
    for sy in (1, -1):
        base = [F.p(0.95, sy * 0.48, 2.55), F.p(1.35, sy * 0.48, 2.6), F.p(1.25, sy * 1.0, 1.65), F.p(0.75, sy * 0.95, 1.85),
                F.p(0.62, sy * 0.85, 2.3)]
        out = [p + F.Y * (sy * 0.0) for p in base]
        nrm = (F.Y * sy + F.X * -0.25).normalized()
        mb.face([tuple(p + nrm * 0.03) for p in out], G, hint=tuple(nrm))
        mb.face([tuple(p - nrm * 0.03) for p in out], PINK, hint=tuple(-nrm))
    # trunk raised (trumpeting), tusks, eyes, tail
    tube(mb, [F.p(1.8, 0, 2.05), F.p(2.15, 0, 1.75), F.p(2.45, 0, 1.8), F.p(2.65, 0, 2.2), F.p(2.72, 0, 2.7), F.p(2.65, 0, 3.0)],
         lambda i: [0.42, 0.36, 0.3, 0.26, 0.22, 0.2][i], G, side=F.Y, cap1=True)
    for sy in (1, -1):
        tube(mb, [F.p(1.72, sy * 0.24, 1.82), F.p(1.98, sy * 0.27, 1.58), F.p(2.16, sy * 0.27, 1.7)],
             lambda i: [0.12, 0.1, 0.06][i], WHITE, cap1=True)
        fbox(mb, F, 1.5, 1.62, sy * 0.42 - 0.06, sy * 0.42 + 0.06, 2.2, 2.32, DARK, skip=())
    tube(mb, [F.p(-1.24, 0, 1.9), F.p(-1.5, 0, 1.4), F.p(-1.55, 0, 1.0)], lambda i: [0.1, 0.08, 0.06][i], G, side=F.Y, cap1=True)


def pedestals():
    for k in range(4):
        ang = math.radians(45.0 + 90.0 * k)
        cx, cy = PED_DIST * math.cos(ang), PED_DIST * math.sin(ang)
        mb = MB()
        F = Frame((0, 0, 0), 0.0)
        prof = [(0.0, PED_R), (0.18, PED_R), (0.24, 1.38), (1.26, 1.38), (1.32, PED_R), (1.5, PED_R), (1.5, 1.3), (1.5, 0.0)]
        def col(s, i):
            if s in (0, 3, 4):
                return GOLD
            if s == 1 or s == 2 and False:
                return GOLD_M
            if s == 2:
                return BLUE if i % 2 == 0 else WHITE
            if s == 5:
                return GOLD_M
            return RED
        lathe(mb, F, prof, 16, col)
        # stars on the body facets between the blue stripes (+3 cm out of the facet)
        for i in range(16):
            if i % 4:
                continue
            a0, a1 = 2 * math.pi * i / 16, 2 * math.pi * (i + 1) / 16
            am = (a0 + a1) / 2
            fd = 1.38 * math.cos(math.pi / 16)
            c = Vector((fd * math.cos(am), fd * math.sin(am), 0.75))
            nrm = Vector((math.cos(am), math.sin(am), 0))
            u = Vector((-math.sin(am), math.cos(am), 0))
            star(mb, c + nrm * 0.03, u, (0, 0, 1), nrm, 0.24, 0.1, RED)
        # the elephant on top, walking round the ring (counter-clockwise)
        elephant(mb, Frame((0, 0, 1.5), math.degrees(ang) + 90.0))
        ob = build(mb, "SOLID_HillCircusPedestal_%d" % (k + 1), loc=(cx, cy, 0.0))
        INFO["objects"]["pedestal_%d" % (k + 1)] = [cx, cy]


# ================================================================ CLOWN CANNON
BALL_R = 1.12
BARREL_ELEV = 8.0
BARREL_BREECH = (-2.65, 0.0, 1.0)   # gun-local (x toward the ring)


def cannon():
    px, py, pz = CANNON_PIVOT
    # the turntable plinth (static)
    mb = MB()
    F = Frame((0, 0, 0), 0.0)
    lathe(mb, F, [(0.0, 1.62), (0.38, 1.62), (0.44, 1.52), (0.5, 1.52), (0.5, 0.0)], 8,
          lambda s, i: (RED if i % 2 == 0 else GOLD) if s == 0 else GOLD_M if s == 1 else METAL, a0=math.pi / 8)
    build(mb, "SOLID_HillCircusCannonBase", loc=(px, py, 0.0))

    # the gun (turns on the plinth): origin at the pivot, firing toward -X world (the ring)
    mb = MB()
    G = Frame((0, 0, 0), 180.0)          # gun-local X points at the ring
    # carriage: a red trail box with gold trim
    xloft(mb, G, [(-2.5, 0.75, 0.03, 0.75), (-1.2, 0.95, 0.03, 1.15), (0.6, 0.95, 0.03, 1.15), (1.3, 0.7, 0.03, 0.8)], RED,
          colfn=lambda s, i: GOLD if i in (2, 3) else RED)
    # wheels: yellow spoke sectors, red hub, dark rims; on both sides
    for sy in (1, -1):
        W = axis_frame(G.p(-0.55, sy * 1.35, 1.0), G.Y * sy)
        prof = [(-0.11, 0.0), (-0.11, 0.22), (-0.11, 0.78), (-0.11, 0.98), (0.11, 0.98), (0.11, 0.78), (0.11, 0.22), (0.11, 0.0)]
        def wc(s, i):
            if s in (2, 3, 4):
                return "2e2c2a"
            if s in (1, 5):
                return "f5cc1a" if i % 2 == 0 else RED
            return RED
        lathe(mb, W, prof, 16, wc)
        lathe(mb, axis_frame(G.p(-0.55, sy * 1.46, 1.0), G.Y * sy), [(0.0, 0.2), (0.18, 0.2), (0.18, 0.0)], 8,
              lambda s, i: GOLD)
    # barrel: blue with light stripes, gold rings, a flared bell (the ball sits in it)
    d = (G.X * math.cos(math.radians(BARREL_ELEV)) + G.Z * math.sin(math.radians(BARREL_ELEV))).normalized()
    B = G.p(*BARREL_BREECH)
    BF = axis_frame(B, d)
    prof = [(-0.45, 0.0), (-0.45, 0.18), (-0.25, 0.26), (-0.2, 0.62), (0.0, 0.86), (0.4, 0.9), (0.45, 0.97), (0.62, 0.97),
            (0.67, 0.88), (2.6, 0.78), (2.65, 0.87), (2.85, 0.87), (2.9, 0.77), (4.15, 0.8), (4.75, 1.02), (5.15, 1.25),
            (5.3, 1.3), (5.3, 1.19), (4.9, 0.97), (4.9, 0.0)]
    def bc(s, i):
        if s in (5, 6, 7, 10, 11, 12, 15, 16, 17):
            return GOLD
        if s in (0, 1, 2, 3):
            return GOLD_M
        if s == 18:
            return DARK
        if s in (8, 9, 13, 14, 4):
            return BLUE if i % 2 == 0 else BLUE_L
        return BLUE
    lathe(mb, BF, prof, 16, bc, a0=math.pi / 16)
    # red stars on the barrel's side (+3 cm out of the facet)
    for sy in (1, -1):
        c = B + d * 1.7 + G.Y * (sy * 0.87)
        star(mb, c, d, G.Z, G.Y * sy, 0.32, 0.13, RED)
    # fuse on the breech: its tip glows (child object)
    tube(mb, [B + d * -0.3 + G.Z * 0.2, B + d * -0.35 + G.Z * 0.75, B + d * -0.5 + G.Z * 1.0], 0.07, "2e2c2a", cap1=True)
    gun = build(mb, "ANIM_HillCircusCannon", loc=(px, py, pz))
    mbg = MB()
    tip = B + d * -0.5 + G.Z * 1.0
    octahedron(mbg, (0, 0, 0), 0.09, ORANGE)
    L.MB.build(mbg, "GLOW_HillCircusFuse", loc=tuple(tip), parent=gun)
    muzzle = B + d * 5.3
    mk("MK_CANNON_MUZZLE", tuple(muzzle), parent=gun)
    mk("MK_CANNON_FUSE", tuple(tip), parent=gun)
    mk("MK_CANNON", (px, py, pz), face_dir_deg(-1.0, 0.0))

    # the ball (moved by the rig; at rest it sits in the bell, loaded): six gores, gold caps
    ball_c_local = B + d * 5.25
    ball_c = Vector((px, py, pz)) + ball_c_local
    mb = MB()
    nlat, nlon = 8, 12
    gores = [RED, WHITE, BLUE, WHITE, GOLD, WHITE]
    for j in range(nlat):
        t0, t1 = math.pi * j / nlat, math.pi * (j + 1) / nlat
        for i in range(nlon):
            a0, a1 = 2 * math.pi * i / nlon, 2 * math.pi * (i + 1) / nlon
            P = lambda t, a: (BALL_R * math.sin(t) * math.cos(a), BALL_R * math.sin(t) * math.sin(a), BALL_R * math.cos(t))
            col = GOLD_M if j in (0, nlat - 1) else gores[(i // 2) % 6]
            mb.face([P(t0, a0), P(t1, a0), P(t1, a1), P(t0, a1)], col, away=(0, 0, 0))
    build(mb, "ANIM_HillCircusBall", loc=tuple(ball_c))
    INFO["cannon"] = {"pivot": CANNON_PIVOT, "muzzle": list(Vector((px, py, pz)) + muzzle), "ball_rest": list(ball_c), "ball_r": BALL_R}


# ================================================================ TRUSS, TRAPEZE, SPOTS
def truss_and_trapeze():
    mb = MB()
    # a box truss ring: two pipe rings and zig-zag braces (ends buried in the pipes)
    ring_tube(mb, TRUSS_R, TRUSS_Z, 0.16, 0.16, 64, METAL)
    ring_tube(mb, TRUSS_R, TRUSS_Z + 0.75, 0.16, 0.16, 64, METAL)
    for k in range(64):
        a, b = 2 * math.pi * k / 64, 2 * math.pi * (k + 1) / 64
        p0 = Vector((TRUSS_R * math.cos(a), TRUSS_R * math.sin(a), TRUSS_Z + 0.1))
        p1 = Vector((TRUSS_R * math.cos(b), TRUSS_R * math.sin(b), TRUSS_Z + 0.81))
        tube(mb, [p0, p1], 0.07, METAL_L)
    # four spokes to the hub (45 deg), the hub drum
    for k in range(4):
        a = math.radians(45 + 90 * k)
        tube(mb, [(1.1 * math.cos(a), 1.1 * math.sin(a), TRUSS_Z + 0.42), (TRUSS_R * math.cos(a), TRUSS_R * math.sin(a), TRUSS_Z + 0.42)],
             0.26, METAL)
    lathe(mb, Frame((0, 0, TRUSS_Z + 0.05)), [(0.0, 0.0), (0.0, 1.25), (0.85, 1.25), (0.85, 0.0)], 12,
          lambda s, i: GOLD_M if s == 1 else METAL)
    # clamps for the eight spot cans (their lower ends sit inside the cans' tops)
    for k in range(8):
        a = math.radians(22.5 + 45 * k)
        F = Frame((TRUSS_R * math.cos(a), TRUSS_R * math.sin(a), 0), math.degrees(a))
        fbox(mb, F, -0.09, 0.09, -0.09, 0.09, TRUSS_Z - 0.35, TRUSS_Z + 0.05, METAL_L, skip=("+z",))
    # the king poles' rigging cables from the truss up to the canvas
    for k in range(4):
        a = math.radians(45 + 90 * k)
        tube(mb, [(TRUSS_R * math.cos(a), TRUSS_R * math.sin(a), TRUSS_Z + 0.85), (38.5 * math.cos(a), 38.5 * math.sin(a), 23.0)], 0.06, METAL_L)
        tube(mb, [(0.4 * math.cos(a), 0.4 * math.sin(a), TRUSS_Z + 0.9), (0.4 * math.cos(a) * 3, 0.4 * math.sin(a) * 3, 36.0)], 0.08, METAL_L)
    build(mb, "DECO_HillCircusTruss")

    # The swivel under the hub (turns the trapeze's swing plane): a beam with the rope eyes, a spindle into the hub.
    px, py, pz = TRAPEZE_PIVOT
    mb = MB()
    F = Frame((0, 0, 0))
    fbox(mb, F, -0.2, 0.2, -7.6, 7.6, -0.15, 0.15, "e8502a", top=GOLD_M)
    lathe(mb, Frame((0, 0, 0.15)), [(0.0, 0.25), (TRUSS_Z + 0.25 - pz, 0.25), (TRUSS_Z + 0.25 - pz, 0.0)], 8,
          lambda s, i: METAL_L)
    for sy in (-1, 1):
        fbox(mb, F, -0.12, 0.12, sy * 7.0 - 0.12, sy * 7.0 + 0.12, -0.3, -0.1, GOLD, skip=("+z",))
    build(mb, "ANIM_HillCircusTrapezeSwivel", loc=(px, py, pz))
    mk("MK_TRAPEZE", (px, py, pz))

    # The bar: 16 x 1 x 1, red / white stripes, gold ends, rope hooks on top. Parked high at rest.
    mb = MB()
    BF = axis_frame((0, -8.0, 0), (0, 1, 0))
    prof = [(0.0, 0.0), (0.0, 0.4), (0.1, 0.5), (0.45, 0.5)]
    for k in range(14):
        prof.append((1.45 + k, 0.5))
    prof += [(15.55, 0.5), (15.9, 0.5), (16.0, 0.4), (16.0, 0.0)]
    def tc(s, i):
        if s < 3 or s >= len(prof) - 3:
            return GOLD
        return RED if s % 2 == 0 else WHITE
    lathe(mb, BF, prof, 8, tc, a0=math.pi / 8)
    for sy in (-1, 1):
        fbox(mb, Frame((0, sy * 7.0, 0)), -0.1, 0.1, -0.2, 0.2, 0.3, 0.65, GOLD_M, skip=("-z",))
    build(mb, "ANIM_HillCircusTrapeze", loc=(px, py, pz - TRAPEZE_PARK))
    # Ropes: unit length (1 m) hanging down from their tops; the rig stretches them.
    for k, sy in enumerate((-1, 1)):
        mb = MB()
        fbox(mb, Frame((0, 0, 0)), -0.06, 0.06, -0.06, 0.06, -1.0, 0.0, ROPE)
        build(mb, "ANIM_HillCircusTrapezeRope_%d" % (k + 1), loc=(px, py + sy * 7.0, pz - 0.2))

    # Spot cans: 4 follow spots (warm white) and 4 colour washes, hanging on the truss.
    for k in range(8):
        a = math.radians(22.5 + 45 * k)
        follow = k % 2 == 0
        name = ("ANIM_HillCircusFollowSpot_%d" % (k // 2 + 1)) if follow else ("ANIM_HillCircusWashSpot_%d" % (k // 2 + 1))
        mb = MB()
        F = Frame((0, 0, 0), math.degrees(a))
        CF = Frame((0, 0, 0), X=F.X, Y=F.Y * -1, Z=(0, 0, -1))
        body = DARK3 if follow else METAL
        prof = [(0.0, 0.0), (0.0, 0.26), (0.16, 0.42), (1.0, 0.45), (1.05, 0.5), (1.25, 0.5), (1.25, 0.41), (1.15, 0.41),
                (1.15, 0.0)]
        lathe(mb, CF, prof, 12, lambda s, i: GOLD_M if s in (3, 4) else (DARK if s >= 5 else body))
        # yoke: two side plates and a top bar
        for sy in (-1, 1):
            fbox(mb, F, -0.08, 0.08, sy * 0.52, sy * 0.6, -0.65, 0.12, METAL_L)
        fbox(mb, F, -0.08, 0.08, -0.52, 0.52, 0.04, 0.12, METAL_L, skip=("+y", "-y"))
        can = build(mb, name, loc=(TRUSS_R * math.cos(a), TRUSS_R * math.sin(a), TRUSS_Z - 0.3))
        mbl = MB()
        band(mbl, 0.0, 0.39, 0.0, uniform(12), lambda i: LENS, down=True)
        L.MB.build(mbl, name.replace("ANIM_", "GLOW_") + "Lens", loc=(0, 0, -1.2), parent=can)
        mk("MK_LENS_" + name[5:], (0, 0, -1.3), parent=can)


# ================================================================ STANDS, AUDIENCE, ENTRANCE
def in_gap(a_deg):
    a = a_deg % 360
    return GAP_A0 <= a <= GAP_A1


def stands(rnd):
    a0, a1 = math.radians(GAP_A1), math.radians(GAP_A0 + 360)
    A = uniform(88, a0, a1)
    mb = MB()
    # the first step stands 2 cm proud of the pit wall's ledge (which runs on under it): a 2 cm front riser
    wall(mb, TIER_R0, PIT_TOP, PIT_TOP + LIFT0, A, lambda k: GOLD_M, inward=True)
    for i in range(TIERS):
        r0, r1 = TIER_R0 + TIER_D * i, TIER_R0 + TIER_D * (i + 1)
        z = PIT_TOP + TIER_H * i + (LIFT0 if i == 0 else 0.0)
        band(mb, r0, r1, z, A, lambda k, i=i: WOOD_DD if (k + i) % 6 else WOOD_D)
        # riser at r1 up to the next tier (inward); the last one a parapet
        ztop = z + TIER_H if i < TIERS - 1 else z + 1.4
        wall(mb, r1, z, ztop, A, lambda k: RED_DD if k % 2 else "5a1618", inward=True)
        if i == TIERS - 1:
            band(mb, r1, r1 + 0.5, ztop, A, lambda k: GOLD_M)
    # the stand ends at the entrance gap (stepped sides facing into the gap)
    for ang, sgn in ((a0, 1), (a1, -1)):
        nrm = (-math.sin(ang) * -sgn, math.cos(ang) * -sgn, 0)
        for i in range(1, TIERS + 1):
            r0 = TIER_R0 + TIER_D * i if i < TIERS else TIER_R0 + TIER_D * TIERS
            r1 = TIER_R0 + TIER_D * (i + 1) if i < TIERS else TIER_R0 + TIER_D * TIERS + 0.5
            ztop = PIT_TOP + TIER_H * i if i < TIERS else PIT_TOP + TIER_H * (TIERS - 1) + 1.4
            zb = PIT_TOP
            c, s = math.cos(ang), math.sin(ang)
            mb.face([(r0 * c, r0 * s, zb), (r1 * c, r1 * s, zb), (r1 * c, r1 * s, ztop), (r0 * c, r0 * s, ztop)], RED_DD, hint=nrm)
    build(mb, "DECO_HillCircusStands")

    # The audience in silhouette: three groups that bob out of step; some seats empty.
    groups = [MB(), MB(), MB()]
    heads = []
    count = 0
    shades = CROWD
    for i in range(TIERS):
        r = TIER_R0 + TIER_D * i + 1.25
        z = PIT_TOP + TIER_H * i
        n = int((a1 - a0) * r / 1.3)
        for k in range(n):
            if rnd.random() < 0.18:
                continue
            a = a0 + (a1 - a0) * (k + 0.5) / n + rnd.uniform(-0.004, 0.004)
            F = Frame((r * math.cos(a), r * math.sin(a), z), math.degrees(a))
            dh = rnd.uniform(-0.08, 0.12) + 0.004 * (k % 5)
            sh = rnd.choice(shades)
            g = groups[(k + i) % 3]
            # facing the ring (-X); back (+X) and bottom unseen
            fbox(g, F, -0.2, 0.2, -0.27, 0.27, -0.1, 0.72 + dh, sh, skip=("-z", "+x"))
            fbox(g, F, -0.15, 0.13, -0.15, 0.15, 0.76 + dh, 1.05 + dh, sh, skip=("-z", "+x"))
            if rnd.random() < 0.12:   # an arm up, cheering
                sy = rnd.choice((-1, 1))
                fbox(g, F, -0.07, 0.07, sy * 0.3 - 0.06, sy * 0.3 + 0.06, 0.5 + dh, 1.45 + dh, sh, skip=("-z",))
            heads.append((F, dh))
            count += 1
    for gi, g in enumerate(groups):
        build(g, "ANIM_HillCircusCrowd_%d" % (gi + 1))
    INFO["audience"] = count

    # Camera flashes: tiny white squares in front of faces, three sets the rig flickers.
    fl = [MB(), MB(), MB()]
    for k, h in enumerate(rnd.sample(range(len(heads)), 75)):
        F, dh = heads[h]
        c = F.p(-0.3, rnd.uniform(-0.1, 0.1), 0.95 + dh)
        u, v = F.Y, Vector((0, 0, 1))
        s = 0.11
        fl[k % 3].face([tuple(c - u * s - v * s), tuple(c + u * s - v * s), tuple(c + u * s + v * s), tuple(c - u * s + v * s)], WHITE,
                       hint=tuple(-F.X))
    for k in range(3):
        build(fl[k], "GLOW_HillCircusFlash_%d" % (k + 1))

    # The artists' entrance: runway, pillars, header with a glowing star, velvet curtains, the band's balcony above.
    mb = MB()
    g0, g1 = math.radians(GAP_A0), math.radians(GAP_A1)
    AG = uniform(8, g0, g1)
    band(mb, TIER_R0, 55.0, PIT_TOP + LIFT0, AG, lambda i: RED_D if i % 2 else RED)
    wall(mb, TIER_R0, PIT_TOP, PIT_TOP + LIFT0, AG, lambda i: GOLD_M, inward=True)
    wall(mb, 55.0, PIT_TOP, 14.0, AG, lambda i: DARK, inward=True)
    for ang in (g0 + math.radians(1.2), g1 - math.radians(1.2)):
        F = Frame((47.5 * math.cos(ang), 47.5 * math.sin(ang), PIT_TOP), math.degrees(ang))
        xloft(mb, Frame(F.p(0, 0, 0), X=(0, 0, 1), Y=F.Y, Z=-F.X), [(0.0, 0.55, -0.55, 0.55), (10.4, 0.55, -0.55, 0.55)], GOLD_M,
              cap0=False, colfn=lambda s, i: GOLD_M if i % 2 else RED)
    mid = (g0 + g1) / 2
    F = Frame((47.5 * math.cos(mid), 47.5 * math.sin(mid), 0), math.degrees(mid))
    half = 47.5 * math.sin((g1 - g0) / 2) + 0.4
    fbox(mb, F, -0.7, 0.7, -half, half, PIT_TOP + 10.2, PIT_TOP + 11.6, RED, top=GOLD_M)
    fbox(mb, F, -0.75, 0.75, -half - 0.05, half + 0.05, PIT_TOP + 9.9, PIT_TOP + 10.25, GOLD, skip=())
    # curtains: zig-zag folds, drawn aside to both sides
    for sy in (-1, 1):
        pts = []
        for f in range(9):
            y = sy * (half - 0.4 - f * 0.55)
            x = 2.2 + (0.25 if f % 2 else -0.25)
            pts.append((x, y))
        for f in range(8):
            (xa, ya), (xb, yb) = pts[f], pts[f + 1]
            pa, pb = F.p(xa, ya, PIT_TOP), F.p(xb, yb, PIT_TOP)
            qa, qb = F.p(xa, ya, PIT_TOP + 9.9), F.p(xb, yb, PIT_TOP + 9.9)
            mb.face([tuple(pa), tuple(pb), tuple(qb), tuple(qa)], RED_DD if f % 2 else "5a1618", hint=tuple(-F.X))
    # band balcony on top of the header: a rail, a big drum, four musicians
    fbox(mb, F, -1.8, 1.2, -half + 1.0, half - 1.0, PIT_TOP + 11.6, PIT_TOP + 11.9, GOLD_M, skip=("-z",))
    lathe(mb, axis_frame(F.p(-0.4, 0.0, PIT_TOP + 12.75), F.Y), [(-0.45, 0.0), (-0.45, 0.85), (0.45, 0.85), (0.45, 0.0)], 12,
          lambda s, i: WHITE if s != 1 else (RED if i % 2 else GOLD))
    for m, y in enumerate((-4.2, -2.4, 2.4, 4.2)):
        fbox(mb, F, -0.2, 0.2, y - 0.27, y + 0.27, PIT_TOP + 11.85, PIT_TOP + 12.9, DARK, skip=("-z",))
        fbox(mb, F, -0.15, 0.13, y - 0.15, y + 0.15, PIT_TOP + 12.94, PIT_TOP + 13.24, DARK, skip=("-z",))
        tube(mb, [F.p(-0.3, y + 0.1, PIT_TOP + 12.4), F.p(-0.9, y + 0.3, PIT_TOP + 12.7), F.p(-1.2, y + 0.35, PIT_TOP + 13.0)],
             0.12, GOLD, cap1=True)
    build(mb, "DECO_HillCircusEntrance")
    mb = MB()
    star(mb, F.p(-0.73, 0, PIT_TOP + 16.0), -F.Y, F.Z, -F.X, 1.4, 0.58, GOLD)
    build(mb, "GLOW_HillCircusEntranceStar")
    mb = MB()
    for sy in (-1, 1):
        tube(mb, [F.p(-0.7, sy * 0.9, PIT_TOP + 16.9), F.p(-0.7, sy * 1.6, tent_z(47.5) - 0.2)], 0.04, METAL_L)
    build(mb, "DECO_HillCircusStarCables")
    mk("MK_LAMP_1", tuple(F.p(-4.0, 0.0, PIT_TOP + 6.0)))
    mk("MK_LAMP_2", tuple(F.p(-3.0, 0.0, PIT_TOP + 14.0)))


# ================================================================ KING POLES, TENT, BUNTING
def tent_z(r):
    prof = [(0.0, 37.0), (3.0, 37.0), (14.0, 33.5), (30.0, 27.5), (44.0, 21.5), (56.0, 16.8), (60.0, 14.5)]
    for (r0, z0), (r1, z1) in zip(prof, prof[1:]):
        if r0 <= r <= r1:
            return z0 + (z1 - z0) * (r - r0) / (r1 - r0)
    return 14.5


def tent_and_poles():
    # King poles: red / white bands, through the first tier up into the canvas.
    mb = MB()
    for k in range(4):
        a = math.radians(45 + 90 * k)
        c = (38.5 * math.cos(a), 38.5 * math.sin(a), 0)
        ztop = tent_z(38.5) + 0.6
        prof = [(PIT_TOP, 0.55)]
        z = PIT_TOP
        while z < ztop - 1.5:
            z += 1.5
            prof.append((z, 0.55))
        prof.append((ztop, 0.55))
        lathe(mb, Frame(c), prof, 8, lambda s, i: RED if s % 2 else WHITE, a0=math.pi / 8)
        # an aerialist's platform on each pole
        F = Frame((c[0], c[1], 0), math.degrees(a))
        fbox(mb, F, -1.3, 1.3, -1.3, 1.3, 16.8, 17.0, WOOD_A, skip=())
        for sx, sy in ((1.25, 1.25), (1.25, -1.25), (-1.25, 1.25), (-1.25, -1.25)):
            fbox(mb, F, sx - 0.05, sx + 0.05, sy - 0.05, sy + 0.05, 17.0, 18.0, METAL_L, skip=("-z",))
        for sx in (-1.25, 1.25):
            fbox(mb, F, sx - 0.04, sx + 0.04, -1.32, 1.32, 17.94, 18.04, GOLD_M)
        # rope ladder down to the first tier (two rails and rungs)
        L0 = F.p(-1.1, 0.0, 16.8)
        for sy in (-0.35, 0.35):
            tube(mb, [F.p(-1.1, sy, 16.8), F.p(-1.3, sy, PIT_TOP + 0.1)], 0.05, ROPE)
        for rz in range(4, 16, 1):
            tube(mb, [F.p(-1.1 - 0.2 * (16.8 - rz) / 14.7, -0.33, rz + 0.02 * k), F.p(-1.1 - 0.2 * (16.8 - rz) / 14.7, 0.33, rz + 0.02 * k)],
                 0.05, WOOD_B)
    build(mb, "DECO_HillCircusPoles")

    # The canvas, seen from inside: 32 gores of red and cream from the cupola down to the eave, the side wall,
    # a scalloped valance inside the eave. Single sided, facing in. No collider.
    mb = MB()
    N = 64
    A = uniform(N)
    prof = [(3.0, 37.0), (14.0, 33.5), (30.0, 27.5), (44.0, 21.5), (56.0, 16.8), (TENT_R, 14.5), (TENT_R, -10.0)]
    for s in range(len(prof) - 1):
        (r0, z0), (r1, z1) = prof[s], prof[s + 1]
        for i in range(N):
            a, b = A[i], A[i + 1]
            am = (a + b) / 2
            col = RED_D if (i // 2) % 2 == 0 else CREAM
            pts = [(r0 * math.cos(a), r0 * math.sin(a), z0), (r0 * math.cos(b), r0 * math.sin(b), z0),
                   (r1 * math.cos(b), r1 * math.sin(b), z1), (r1 * math.cos(a), r1 * math.sin(a), z1)]
            # inward: toward the axis and down
            nr, nz = (z1 - z0), -(r1 - r0)
            mb.face(pts, col, hint=(nr * math.cos(am), nr * math.sin(am), nz))
    band(mb, 0.0, 3.0, 37.0, uniform(16), lambda i: GOLD_M, down=True)
    build(mb, "DECO_HillCircusTent")
    mb = MB()
    for i in range(N * 2):
        a, b = 2 * math.pi * i / (N * 2), 2 * math.pi * (i + 1) / (N * 2)
        am = (a + b) / 2
        r = TENT_R - 0.5
        p0 = (r * math.cos(a), r * math.sin(a), 14.4)
        p1 = (r * math.cos(b), r * math.sin(b), 14.4)
        p2 = (r * math.cos(am), r * math.sin(am), 13.2)
        mb.face([p0, p1, p2], GOLD if i % 2 else BLUE, hint=(-math.cos(am), -math.sin(am), 0))
    build(mb, "DECO_HillCircusValance")


def bunting(rnd):
    cols = [RED, GOLD, BLUE, GREEN, ORANGE, WHITE]
    for k in range(16):
        a = math.radians(11.25 + 22.5 * k)
        ca, sa = math.cos(a), math.sin(a)
        A_ = Vector((20.3 * ca, 20.3 * sa, TRUSS_Z + 0.3))
        B_ = Vector((55.6 * ca, 55.6 * sa, tent_z(55.6) - 0.5))
        sag = 2.2
        n = 24
        pts = [A_.lerp(B_, t / n) - UP * (sag * 4 * (t / n) * (1 - t / n)) for t in range(n + 1)]
        side = Vector((-sa, ca, 0))
        loc = A_
        rel = [p - loc for p in pts]
        mb = MB()
        tube(mb, rel, 0.05, ROPE, side=side)
        bulbs = MB()
        for t in range(1, n):
            p = rel[t]
            tan = (rel[t + 1] - rel[t - 1]).normalized()
            down = tan.cross(side).normalized()
            if down.z > 0:
                down = -down
            if t % 2 == 1:
                col = cols[(t // 2 + k) % len(cols)]
                q0 = p - tan * 0.38 + down * 0.03
                q1 = p + tan * 0.38 + down * 0.03
                q2 = p + down * 0.95
                for off, sgn in ((0.006, 1), (-0.006, -1)):
                    mb.face([tuple(q + side * off) for q in (q0, q1, q2)], col, hint=tuple(side * sgn))
            else:
                octahedron(bulbs, p + down * 0.2, 0.07, LAMP)
        ob = build(mb, "ANIM_HillCircusBunting_%d" % (k + 1), loc=tuple(loc))
        L.MB.build(bulbs, "GLOW_HillCircusBuntingBulbs_%d" % (k + 1), loc=(0, 0, 0), parent=ob)
        mk("MK_BUNT_END_%d" % (k + 1), tuple(B_ - loc), parent=ob)


# ================================================================ MARKERS
def markers():
    mk("MK_ARENA_CENTER", (0, 0, 0))
    mk("MK_HILL", (0, 0, DRUM_H), 0.0, (HILL_R, 1, 1))
    TAB = [0, 180, 90, 270, 45, 225, 135, 315]   # 1-2, 1-4 and 1-8 symmetric (sumo_lib.SPAWN_TAB)
    spawns = []
    for i, d in enumerate(TAB):
        a = math.radians(22.5 + d)
        x, y = 18.5 * math.cos(a), 18.5 * math.sin(a)
        mk("MK_SPAWN_%d" % (i + 1), (x, y, 0.3), face_dir_deg(-x, -y))
        spawns.append([round(x, 2), round(y, 2)])
    for k in range(4):
        a = math.radians(90 * k)
        mk("MK_RAMP_%d" % (k + 1), ((CHORD + RAMP_LEN) * math.cos(a), (CHORD + RAMP_LEN) * math.sin(a), 0.0))
    INFO["spawns"] = spawns


def main():
    rnd = random.Random(1907)
    floor()
    ring()
    pedestals()
    cannon()
    truss_and_trapeze()
    stands(rnd)
    tent_and_poles()
    bunting(rnd)
    markers()

    new = L.finish(OUT_BLEND)
    per, total = L.stats()
    INFO["new_palette_cells"] = new
    INFO["tris_total"] = total
    INFO["tris"] = per
    INFO["snapped"] = {k: v for k, v in _snap.items() if k != v}
    # raw sizes of the plan's parts
    def dims(name):
        ob = bpy.data.objects.get(name)
        if not ob:
            return None
        xs = [v.co for v in ob.data.vertices]
        return [round(max(p[i] for p in xs) - min(p[i] for p in xs), 3) for i in range(3)]
    INFO["dims"] = {n: dims(n) for n in ("ROAD_HillCircusFloor", "ROAD_HillCircusRing", "SOLID_HillCircusPedestal_1",
                                          "ANIM_HillCircusCannon", "ANIM_HillCircusTrapeze", "DECO_HillCircusTent", "ANIM_HillCircusBall")}

    bpy.ops.object.select_all(action="DESELECT")
    for o in bpy.data.objects:
        o.select_set(True)
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.export_scene.fbx(filepath=OUT_FBX, use_selection=True, object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                             use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='AUTO')
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump(INFO, f, indent=1, default=str)
    print("BUILD_INFO tris=%d new_cells=%s" % (total, new))
    print("EXPORTED", OUT_FBX, os.path.getsize(OUT_FBX))


main()
