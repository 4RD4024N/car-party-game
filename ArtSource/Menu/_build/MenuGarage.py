# -*- coding: utf-8 -*-
# MenuGarage.py: the main menu's set, a home garage at night with a scissor lift in the middle
# Run: blender -b --factory-startup --python ArtSource/Menu/_build/MenuGarage.py [-- render <outdir> [shot,shot,...]]
# Writes Assets/_Game/Art/MenuGarage/MenuGarage.fbx (+ T_*.png next to it), ArtSource/Menu/MenuGarage.blend,
# ArtSource/Menu/_build/MenuGarage_report.json.
# This file holds the mesh builder, the contract (cameras, labels, slots, lamps) and the export; the set itself is in
# garage_tex.py (textures), garage_room.py (building, doors, lights), garage_stations.py (the menu's stations) and
# garage_props.py (bench and clutter).
# Everything is written in UNITY space (x right, y up, z forward = the roller door) and turned into Blender space by B():
# Blender (x, y, z) = Unity (x, z, y). That holds for the FBX export below (forward -Z, up Y, baked space) imported with
# bakeAxisConversion on, as MenuGarageLinker sets it; an empty's Unity forward is its Blender +Y, its Unity up its Blender +Z.
# Nodes stay at most root -> X -> child: Unity's bakeAxisConversion swaps y/z on anything deeper.
import bpy, math, os, sys, json, random
import numpy as np
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
# run as a script this module is "__main__": the part modules import it by name and must get this very module
sys.dont_write_bytecode = True      # no __pycache__ beside the build scripts
sys.modules.setdefault("MenuGarage", sys.modules[__name__])

BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
OUT_DIR = os.path.join(BASE, "Assets", "_Game", "Art", "MenuGarage")
OUT_FBX = os.path.join(OUT_DIR, "MenuGarage.fbx")
OUT_BLEND = os.path.join(BASE, "ArtSource", "Menu", "MenuGarage.blend")
OUT_REPORT = os.path.join(HERE, "MenuGarage_report.json")

ARGV = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
RENDER_DIR = ARGV[1] if len(ARGV) > 1 and ARGV[0] == "render" else None
RENDER_SHOTS = ARGV[2].split(",") if len(ARGV) > 2 and ARGV[0] == "render" else None

FOV_V = 55.0          # vertical field of view the camera poses are framed for
ROOM_X, ROOM_Z0, ROOM_Z1, ROOM_H = 7.0, -5.0, 6.0, 4.5
LOGO_ASPECT = 970.0 / 264.0  # Assets/_Game/UI/Textures/logo.png

ROLL = (-1.7, 1.7, 0.0, 2.9)
EXIT = (4.7, 5.7, 0.0, 2.1)
WALL_T = 0.25                 # outer walls: the exterior faces sit this far out from the room's
WALL_TOP, ROOF_SLOPE, EAVE = 4.72, math.tan(math.radians(6)), 0.35
RIDGE_Z = (ROOM_Z0 + ROOM_Z1) / 2
EXIT_BOX = (4.45, 5.95, 2.5, ROOM_Z1 + WALL_T + 2.5)   # x0, x1, height, far z of the white light box
DOOR_SWING = 90.0
TRUSS_X = (-4.0, 0.0, 4.0)    # the roof trusses; the strip lights hang under them
CHORD_Y = 4.4                 # underside of the trusses' bottom chords

# the red roll cab by the roller door: carcass x, back z, front z, bottom, top of the lid
CAB_X0, CAB_X1 = 2.25, 3.55
CAB_ZB = ROOM_Z1 - 0.04
CAB_ZF = CAB_ZB - 0.62
CAB_Y0, CAB_TOP = 0.12, 1.12
# the four drawers that open (top to bottom), (bottom, top) of each front; a deep fixed one below them
DRAWERS = [(0.965, 1.09), (0.825, 0.955), (0.665, 0.815), (0.485, 0.655)]
DRAWER_TRAVEL = 0.44
TRAY_W, TRAY_D = 0.624, 0.39   # 16:10

rng = random.Random(7)


def B(p):
    return Vector((p[0], p[2], p[1]))


def U(v):
    return (v[0], v[2], v[1])


def roof_under(z):
    """Height of the roof's underside over z (outer wall lines at WALL_TOP, ridge along x at RIDGE_Z)."""
    half = (ROOM_Z1 - ROOM_Z0) / 2 + WALL_T
    return WALL_TOP + (half - abs(z - RIDGE_Z)) * ROOF_SLOPE


# ---------------------------------------------------------------- materials
MATS = {}
# name: (srgb hex, roughness, metallic, emission hex or None, emission strength, texture, alpha[, normal texture])
# Unity's FBX material import keeps colour, smoothness (1 - roughness), emission and both textures, and drops metallic to 0:
# MenuGarageLinker puts metallic back from the table the report lists under "metallic_materials".
MAT_SPECS = {
    # building
    "M_Concrete_Floor": ("#FFFFFF", 0.5, 0.0, None, 0, "T_GarageFloor", 1, "T_GarageFloor_N"),
    "M_Concrete_Raw": ("#77736C", 0.9, 0.0, None, 0, None, 1),
    "M_Wall_Blockwork": ("#FFFFFF", 0.8, 0.0, None, 0, "T_GarageWall", 1, "T_GarageWall_N"),
    "M_Cladding_Corrugated": ("#FFFFFF", 0.55, 0.0, None, 0, "T_Cladding", 1, "T_Corrugated_N"),
    "M_Roof_Corrugated": ("#FFFFFF", 0.5, 0.0, None, 0, "T_RoofSheet", 1, "T_Corrugated_N"),
    "M_Roof_Underside": ("#FFFFFF", 0.55, 0.0, None, 0, "T_RoofUnderside", 1, "T_Corrugated_N"),
    "M_Steel_Structure": ("#3B4046", 0.6, 0.0, None, 0, None, 1),
    "M_Galvanised": ("#9BA1A6", 0.45, 0.85, None, 0, None, 1),
    "M_Asphalt": ("#2A2A2D", 0.92, 0.0, None, 0, None, 1),
    "M_NightSky": ("#0B1328", 1.0, 0.0, "#132044", 1.0, None, 1),
    "M_Hedge": ("#1C2B1E", 0.95, 0.0, None, 0, None, 1),
    # metals
    "M_Steel": ("#A9AEB4", 0.3, 1.0, None, 0, None, 1),
    "M_Steel_Dark": ("#4A4D52", 0.48, 0.85, None, 0, None, 1),
    "M_Steel_TreadPlate": ("#8E9398", 0.42, 0.9, None, 0, None, 1, "T_TreadPlate_N"),
    "M_Aluminium": ("#BFC3C7", 0.38, 1.0, None, 0, None, 1),
    "M_Chrome": ("#D8DBDE", 0.12, 1.0, None, 0, None, 1),
    "M_Brass": ("#B8923E", 0.35, 1.0, None, 0, None, 1),
    "M_RollerDoor": ("#9AA0A5", 0.42, 0.85, None, 0, None, 1),
    # painted metal (smooth paint, no metal showing)
    "M_PaintedMetal_Red": ("#A3241C", 0.36, 0.0, None, 0, None, 1),
    "M_PaintedMetal_Grey": ("#5A5F66", 0.5, 0.0, None, 0, None, 1),
    "M_PaintedMetal_Charcoal": ("#2B2E33", 0.55, 0.0, None, 0, None, 1),
    "M_PaintedMetal_Orange": ("#D8701E", 0.42, 0.0, None, 0, None, 1),
    "M_PaintedMetal_Orange_Tread": ("#D8701E", 0.45, 0.0, None, 0, None, 1, "T_TreadPlate_N"),
    "M_PaintedMetal_Yellow": ("#D9A514", 0.45, 0.0, None, 0, None, 1),
    "M_PaintedMetal_Cream": ("#D6C9A8", 0.4, 0.0, None, 0, None, 1),
    "M_PaintedMetal_Green": ("#3B5B48", 0.5, 0.0, None, 0, None, 1),
    "M_PaintedMetal_Blue": ("#3A5A7A", 0.42, 0.0, None, 0, None, 1),
    "M_PaintedMetal_Black": ("#1E1F22", 0.45, 0.0, None, 0, None, 1),
    "M_PaintedMetal_White": ("#D9D9D4", 0.45, 0.0, None, 0, None, 1),
    # rubber, plastic, glass
    "M_Rubber": ("#1B1B1D", 0.88, 0.0, None, 0, None, 1),
    "M_Rubber_Tread": ("#19191B", 0.92, 0.0, None, 0, None, 1, "T_TyreTread_N"),
    "M_Plastic_Black": ("#18181A", 0.42, 0.0, None, 0, None, 1),
    "M_Plastic_Grey": ("#7C8085", 0.5, 0.0, None, 0, None, 1),
    "M_Plastic_White": ("#E2E1DB", 0.45, 0.0, None, 0, None, 1),
    "M_Plastic_Red": ("#C02A22", 0.38, 0.0, None, 0, None, 1),
    "M_Plastic_Yellow": ("#E3B21C", 0.42, 0.0, None, 0, None, 1),
    "M_Plastic_Orange": ("#E2641C", 0.42, 0.0, None, 0, None, 1),
    "M_Plastic_Blue": ("#2C5E9C", 0.42, 0.0, None, 0, None, 1),
    "M_Plastic_Green": ("#3F8A55", 0.45, 0.0, None, 0, None, 1),
    "M_Glass_Dark": ("#101418", 0.08, 0.0, None, 0, None, 1),
    "M_Oil": ("#0B0907", 0.06, 0.0, None, 0, None, 1),
    "M_Cable": ("#151517", 0.6, 0.0, None, 0, None, 1),
    "M_Foam": ("#25272B", 0.98, 0.0, None, 0, None, 1),
    # wood, paper, cloth
    "M_Wood_Planks": ("#FFFFFF", 0.62, 0.0, None, 0, "T_WoodPlanks", 1),
    "M_Wood_Dark": ("#FFFFFF", 0.58, 0.0, None, 0, "T_WoodDark", 1),
    "M_Wood_Handle": ("#B98A52", 0.5, 0.0, None, 0, None, 1),
    "M_Pegboard": ("#FFFFFF", 0.85, 0.0, None, 0, "T_Pegboard", 1, "T_Pegboard_N"),
    "M_Whiteboard": ("#FFFFFF", 0.22, 0.0, None, 0, "T_RaceBoard", 1),
    "M_Poster": ("#FFFFFF", 0.75, 0.0, None, 0, "T_Posters", 1),
    "M_Paper": ("#E4E0D4", 0.8, 0.0, None, 0, None, 1),
    "M_Cardboard": ("#A47F52", 0.92, 0.0, None, 0, None, 1),
    "M_Cardboard_Tape": ("#C9B48A", 0.45, 0.0, None, 0, None, 1),
    "M_Leather_Sofa": ("#5E3A2A", 0.52, 0.0, None, 0, None, 1),
    "M_Leather_Black": ("#1A1A1C", 0.5, 0.0, None, 0, None, 1),
    "M_Fabric_Blanket": ("#A9822B", 0.97, 0.0, None, 0, None, 1),
    "M_Fabric_Cushion": ("#2E6260", 0.96, 0.0, None, 0, None, 1),
    "M_Fabric_Rag": ("#A8322A", 0.97, 0.0, None, 0, None, 1),
    "M_Fabric_Rag_Blue": ("#3F5F86", 0.97, 0.0, None, 0, None, 1),
    "M_Fabric_Rug": ("#FFFFFF", 0.98, 0.0, None, 0, "T_Rug", 1),
    "M_Plant": ("#3E6B3A", 0.7, 0.0, None, 0, None, 1),
    "M_Terracotta": ("#A65A3A", 0.85, 0.0, None, 0, None, 1),
    # light
    "M_Emissive_Strip": ("#FFF1DC", 0.4, 0.0, "#FFE4C0", 8.0, None, 1),
    "M_Emissive_Bulb": ("#FFE2B0", 0.4, 0.0, "#FFC878", 10.0, None, 1),
    "M_Emissive_ExitSign": ("#2FCF6A", 0.4, 0.0, "#2FE070", 4.0, None, 1),
    "M_Emissive_SignWhite": ("#F2FFF6", 0.4, 0.0, "#E8FFF0", 4.0, None, 1),
    "M_Emissive_SignHalo": ("#FF9A44", 0.6, 0.0, "#FF8A30", 3.0, None, 1),
    "M_Emissive_StreetLamp": ("#FFC070", 0.4, 0.0, "#FFB060", 12.0, None, 1),
    "M_Emissive_Radio": ("#FFB648", 0.4, 0.0, "#FFA030", 3.0, None, 1),
    "M_Emissive_Led_Green": ("#3CFF7A", 0.4, 0.0, "#30FF70", 4.0, None, 1),
    "M_Emissive_Window": ("#FFD9A0", 0.4, 0.0, "#FFC070", 2.5, None, 1),
    # what the game takes over by name
    "M_Screen_Online": ("#0A0F14", 0.15, 0.0, "#183452", 1.0, None, 1),
    "M_Screen_Settings": ("#0A0F14", 0.15, 0.0, "#183452", 1.0, None, 1),
    "M_Screen_Stats": ("#0A0F14", 0.15, 0.0, "#183452", 1.0, None, 1),
    "M_Logo": ("#FFFFFF", 0.5, 0.0, "#FFFFFF", 1.0, None, 1),
    "M_Hotspot_Hidden": ("#000000", 1.0, 0.0, None, 0, None, 0),
    "M_DrawerTray_1": ("#303236", 0.95, 0.0, None, 0, None, 1),
    "M_DrawerTray_2": ("#303236", 0.95, 0.0, None, 0, None, 1),
    "M_DrawerTray_3": ("#303236", 0.95, 0.0, None, 0, None, 1),
    "M_DrawerTray_4": ("#303236", 0.95, 0.0, None, 0, None, 1),
    "M_TV_Led": ("#FF3A2A", 0.4, 0.0, "#FF2A1A", 3.0, None, 1),
    "M_ExitLight": ("#FFFFFF", 1.0, 0.0, "#FFFFFF", 25.0, None, 1),
}
# faces without their own UVs are mapped by their metres in the wall/floor plane, times this (1 / the texture's size in metres)
UVSCALE = {"M_Wood_Planks": 1 / 1.2, "M_Wood_Dark": 1 / 1.2, "M_Steel_TreadPlate": 1 / 0.16, "M_PaintedMetal_Orange_Tread": 1 / 0.16}
# base maps whose alpha is smoothness (the linker switches Lit to read it)
ALPHA_SMOOTHNESS = {"M_Concrete_Floor": "T_GarageFloor"}


def srgb(h):
    h = h.lstrip("#")
    c = [int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)]
    return [x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c]


def make_materials(images):
    for name, spec in MAT_SPECS.items():
        col, rough, metal, emi, emi_s, tex, alpha = spec[:7]
        ntex = spec[7] if len(spec) > 7 else None
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        nt = m.node_tree
        p = nt.nodes.get("Principled BSDF")
        p.inputs["Base Color"].default_value = (*srgb(col), 1.0)
        p.inputs["Roughness"].default_value = rough
        p.inputs["Metallic"].default_value = metal
        if emi:
            p.inputs["Emission Color"].default_value = (*srgb(emi), 1.0)
            p.inputs["Emission Strength"].default_value = emi_s
        if alpha < 1:
            p.inputs["Alpha"].default_value = alpha
        if tex:
            n = nt.nodes.new("ShaderNodeTexImage")
            n.image = images[tex]
            nt.links.new(n.outputs["Color"], p.inputs["Base Color"])
            if name in ALPHA_SMOOTHNESS:
                inv = nt.nodes.new("ShaderNodeInvert")
                nt.links.new(n.outputs["Alpha"], inv.inputs["Color"])
                nt.links.new(inv.outputs["Color"], p.inputs["Roughness"])
        if ntex:
            ni = nt.nodes.new("ShaderNodeTexImage")
            ni.image = images[ntex]
            nm = nt.nodes.new("ShaderNodeNormalMap")
            nt.links.new(ni.outputs["Color"], nm.inputs["Color"])
            nt.links.new(nm.outputs["Normal"], p.inputs["Normal"])
        m.diffuse_color = (*srgb(col), 1.0)
        MATS[name] = m


# ---------------------------------------------------------------- mesh builder (inputs in Unity space)
def newell(pts):
    n = Vector((0, 0, 0))
    for i in range(len(pts)):
        a, b = pts[i], pts[(i + 1) % len(pts)]
        n.x += (a.y - b.y) * (a.z + b.z)
        n.y += (a.z - b.z) * (a.x + b.x)
        n.z += (a.x - b.x) * (a.y + b.y)
    return n


class MB:
    def __init__(self, name):
        self.name, self.v, self.f = name, [], []
        self.soft = set()           # vertices the weighted normals leave alone (cushions: plain smooth shading)

    def vert(self, p):
        self.v.append(B(p))
        return len(self.v) - 1

    def fi(self, idx, mat, out=None, uv=None, smooth=False):
        """uv: None = mapped by position, "r" = the same turned a quarter, or one (u, v) per corner."""
        pairs = isinstance(uv, (list, tuple))
        clean, cuv = [], []
        for k, i in enumerate(idx):
            if not clean or clean[-1] != i:
                clean.append(i)
                if pairs:
                    cuv.append(uv[k])
        if len(clean) > 1 and clean[0] == clean[-1]:
            clean.pop()
            if pairs:
                cuv.pop()
        if len(clean) < 3:
            return
        if out is not None and newell([self.v[i] for i in clean]).dot(B(out)) < 0:
            clean.reverse()
            cuv.reverse()
        self.f.append((clean, mat, smooth, cuv if pairs else uv))

    def face(self, pts, mat, out=None, uv=None, smooth=False):
        self.fi([self.vert(p) for p in pts], mat, out, uv, smooth)


def V(*a):
    return Vector(a)


def frame(axis):
    a = Vector(axis).normalized()
    t = Vector((0, 1, 0)) if abs(a.y) < 0.9 else Vector((1, 0, 0))
    u = a.cross(t).normalized()
    return a, u, a.cross(u).normalized()


def obox(mb, c, ax, ay, az, hx, hy, hz, mat, skip=(), fm=None, uv=None):
    c, ax, ay, az = Vector(c), Vector(ax), Vector(ay), Vector(az)
    fm = fm or {}

    def p(sx, sy, sz):
        return c + ax * (sx * hx) + ay * (sy * hy) + az * (sz * hz)
    faces = {
        "+x": ([p(1, -1, -1), p(1, 1, -1), p(1, 1, 1), p(1, -1, 1)], ax),
        "-x": ([p(-1, -1, -1), p(-1, 1, -1), p(-1, 1, 1), p(-1, -1, 1)], -ax),
        "+y": ([p(-1, 1, -1), p(1, 1, -1), p(1, 1, 1), p(-1, 1, 1)], ay),
        "-y": ([p(-1, -1, -1), p(1, -1, -1), p(1, -1, 1), p(-1, -1, 1)], -ay),
        "+z": ([p(-1, -1, 1), p(1, -1, 1), p(1, 1, 1), p(-1, 1, 1)], az),
        "-z": ([p(-1, -1, -1), p(1, -1, -1), p(1, 1, -1), p(-1, 1, -1)], -az),
    }
    for k, (pts, n) in faces.items():
        if k not in skip:
            mb.face(pts, fm.get(k, mat), out=n, uv=uv)


def box(mb, x0, x1, y0, y1, z0, z1, mat, skip=(), fm=None, uv=None):
    obox(mb, ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), (1, 0, 0), (0, 1, 0), (0, 0, 1),
         (x1 - x0) / 2, (y1 - y0) / 2, (z1 - z0) / 2, mat, skip, fm, uv)


def floorbox(mb, x0, x1, y0, y1, z0, z1, mat, skip=(), fm=None):
    """A box standing on something: no bottom face."""
    box(mb, x0, x1, y0, y1, z0, z1, mat, tuple(skip) + ("-y",), fm)


_FACE_KEYS = {(0, 1): "+x", (0, -1): "-x", (1, 1): "+y", (1, -1): "-y", (2, 1): "+z", (2, -1): "-z"}


def robox(mb, c, ax, ay, az, hx, hy, hz, mat, r=0.006, skip=(), fm=None, uv=None):
    """A box with chamfered edges, one welded piece shaded smooth: the weighted normals keep its faces flat and put the
    whole turn in the chamfers. An edge against a skipped face stays square (the neighbours run to that plane)."""
    c = Vector(c)
    A = [Vector(ax).normalized(), Vector(ay).normalized(), Vector(az).normalized()]
    if r <= 0:
        return obox(mb, c, A[0], A[1], A[2], hx, hy, hz, mat, skip, fm, uv)
    H = [hx, hy, hz]
    r = min(r, 0.8 * min(H))
    fm = fm or {}
    has = {k: _FACE_KEYS[k] not in skip for k in _FACE_KEYS}
    vid = {}

    def fv(a, s, corner):
        key = (a, s, corner)
        if key not in vid:
            p = c.copy()
            for t in range(3):
                if t == a:
                    p += A[t] * (s * H[t])
                else:
                    p += A[t] * (corner[t] * (H[t] - (r if has[(t, corner[t])] else 0.0)))
            vid[key] = mb.vert(p)
        return vid[key]

    def corner(a, sa, b, sb, d, sd):
        k = [0, 0, 0]
        k[a], k[b], k[d] = sa, sb, sd
        return tuple(k)

    for a in range(3):
        b, d = (a + 1) % 3, (a + 2) % 3
        for s in (-1, 1):
            if has[(a, s)]:
                idx = [fv(a, s, corner(a, s, b, sb, d, sd)) for sb, sd in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
                mb.fi(idx, fm.get(_FACE_KEYS[(a, s)], mat), out=A[a] * s, smooth=True, uv=uv)
        for sa in (-1, 1):
            for sb in (-1, 1):
                if has[(a, sa)] and has[(b, sb)]:
                    c1, c2 = corner(a, sa, b, sb, d, -1), corner(a, sa, b, sb, d, 1)
                    mb.fi([fv(a, sa, c1), fv(a, sa, c2), fv(b, sb, c2), fv(b, sb, c1)], fm.get(_FACE_KEYS[(a, sa)], mat),
                          out=A[a] * sa + A[b] * sb, smooth=True, uv=uv)
    for sx in (-1, 1):
        for sy in (-1, 1):
            for sz in (-1, 1):
                if has[(0, sx)] and has[(1, sy)] and has[(2, sz)]:
                    k = (sx, sy, sz)
                    mb.fi([fv(0, sx, k), fv(1, sy, k), fv(2, sz, k)], fm.get(_FACE_KEYS[(1, sy)], mat),
                          out=A[0] * sx + A[1] * sy + A[2] * sz, smooth=True, uv=uv)


def rbox(mb, x0, x1, y0, y1, z0, z1, mat, r=0.006, skip=(), fm=None, uv=None):
    robox(mb, ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), (1, 0, 0), (0, 1, 0), (0, 0, 1),
          (x1 - x0) / 2, (y1 - y0) / 2, (z1 - z0) / 2, mat, r, skip, fm, uv)


def pillow(mb, c, ax, ay, az, hx, hy, hz, mat, r=0.03, k=2, skip=(), bulge=0.0, sub=1, fm=None):
    """A box with round edges (k steps per quarter turn), smooth all over. bulge swells the faces (cushions), with sub
    divisions across each flat."""
    c = Vector(c)
    A = [Vector(ax).normalized(), Vector(ay).normalized(), Vector(az).normalized()]
    H = [hx, hy, hz]
    r = min(r, min(H))
    fm = fm or {}
    first = len(mb.v)

    def coords(h):
        inner = h - r
        outs = [inner + r * math.tan(math.radians(45.0) * j / k) for j in range(1, k + 1)]
        mid = [-inner + 2 * inner * j / sub for j in range(sub + 1)] if inner > 1e-6 else [0.0]
        return [-o for o in reversed(outs)] + mid + outs
    G = [coords(h) for h in H]
    cache = {}

    def pv(p):
        key = (round(p[0], 6), round(p[1], 6), round(p[2], 6))
        if key not in cache:
            q = [max(-(H[i] - r), min(H[i] - r, p[i])) for i in range(3)]
            d = Vector([p[i] - q[i] for i in range(3)])
            if d.length > 1e-9:
                d = d.normalized() * r
            l = Vector(q) + d
            if bulge:
                for i in range(3):
                    j, m = (i + 1) % 3, (i + 2) % 3
                    if abs(abs(p[i]) - H[i]) < 1e-9:
                        w = (1 - (q[j] / max(H[j], 1e-6)) ** 2) * (1 - (q[m] / max(H[m], 1e-6)) ** 2)
                        l[i] += math.copysign(bulge * max(w, 0.0), p[i])
            cache[key] = mb.vert(c + A[0] * l[0] + A[1] * l[1] + A[2] * l[2])
        return cache[key]

    for a in range(3):
        b, d = (a + 1) % 3, (a + 2) % 3
        for s in (-1, 1):
            key = _FACE_KEYS[(a, s)]
            if key in skip:
                continue
            gb, gd = G[b], G[d]
            for i in range(len(gb) - 1):
                for j in range(len(gd) - 1):
                    idx, cen = [], Vector((0, 0, 0))
                    for (ib, jd) in ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)):
                        p = [0.0, 0.0, 0.0]
                        p[a], p[b], p[d] = s * H[a], gb[ib], gd[jd]
                        idx.append(pv(p))
                        cen += Vector(U(mb.v[idx[-1]]))
                    mb.fi(idx, fm.get(key, mat), out=cen / 4 - c, smooth=True)
    if bulge:
        mb.soft.update(range(first, len(mb.v)))


def tube(mb, pts, r, sides, mat, caps=False, smooth=True):
    pts = [Vector(p) for p in pts]
    t0 = (pts[1] - pts[0]).normalized()
    _, u, _ = frame(t0)
    rings, frames = [], []
    for i, p in enumerate(pts):
        if i == 0:
            t = t0
        elif i == len(pts) - 1:
            t = (pts[i] - pts[i - 1]).normalized()
        else:
            t = ((pts[i] - pts[i - 1]).normalized() + (pts[i + 1] - pts[i]).normalized()).normalized()
        u = (u - t * u.dot(t)).normalized()
        w = t.cross(u)
        rings.append([mb.vert(p + (u * math.cos(2 * math.pi * k / sides) + w * math.sin(2 * math.pi * k / sides)) * r)
                      for k in range(sides)])
        frames.append(t)
    for i in range(len(pts) - 1):
        mid = (pts[i] + pts[i + 1]) / 2
        for k in range(sides):
            j = (k + 1) % sides
            idx = [rings[i][k], rings[i][j], rings[i + 1][j], rings[i + 1][k]]
            c = Vector((0, 0, 0))
            for q in idx:
                c += Vector(U(mb.v[q]))
            mb.fi(idx, mat, out=c / 4 - mid, smooth=smooth)
    if caps:
        mb.fi(rings[0][::-1], mat, out=-frames[0])
        mb.fi(rings[-1], mat, out=frames[-1])


def cyl(mb, p0, p1, r, sides, mat, caps=True, smooth=True):
    tube(mb, [p0, p1], r, sides, mat, caps, smooth)


def fillet(pts, rad=0.04, n=3):
    """The polyline with its corners rounded (for conduit, handles, hoses)."""
    pts = [Vector(p) for p in pts]
    out = [pts[0]]
    for i in range(1, len(pts) - 1):
        a, p, b = pts[i - 1], pts[i], pts[i + 1]
        d1, d2 = (p - a), (b - p)
        rr = min(rad, d1.length * 0.45, d2.length * 0.45)
        s, e = p - d1.normalized() * rr, p + d2.normalized() * rr
        for k in range(n + 1):
            t = k / n
            out.append(s * (1 - t) ** 2 + p * (2 * t * (1 - t)) + e * t ** 2)
    out.append(pts[-1])
    return out


def revolve(mb, base, axis, prof, seg, mat, smooth=True, arc=None, ref=None, uv=None, mats=None):
    """prof: (radius, height[, "s"]) from the start; the surface looks to the right of the walking direction (dh, -dr), so
    a solid goes centre, out along the bottom, up the side, back in along the top. "s" makes a hard crease at that ring.
    arc: (from, to) degrees for a part turn, measured from ref (a direction) towards axis x ref. uv: (repeats round,
    [v at each profile point]). mats: one material per profile step."""
    a = Vector(axis).normalized()
    if ref is not None:
        u = Vector(ref)
        u = (u - a * u.dot(a)).normalized()
        w = a.cross(u)
    else:
        a, u, w = frame(axis)
    base = Vector(base)
    full = arc is None
    a0, a1 = (0.0, 2 * math.pi) if full else (math.radians(arc[0]), math.radians(arc[1]))
    n = seg if full else seg + 1
    ang = [a0 + (a1 - a0) * i / seg for i in range(n)]

    def ring(r, h):
        if r < 1e-6:
            q = mb.vert(base + a * h)
            return [q] * n
        return [mb.vert(base + a * h + (u * math.cos(t) + w * math.sin(t)) * r) for t in ang]

    rings = []
    for p in prof:
        r1 = ring(p[0], p[1])
        rings.append((r1, ring(p[0], p[1]) if len(p) > 2 else r1))
    for k in range(len(prof) - 1):
        dr, dh = prof[k + 1][0] - prof[k][0], prof[k + 1][1] - prof[k][1]
        if abs(dr) < 1e-9 and abs(dh) < 1e-9:
            continue
        ra, rb = rings[k][1], rings[k + 1][0]
        m = mats[k] if mats else mat
        for i in range(seg):
            j = (i + 1) % n
            tm = a0 + (a1 - a0) * (i + 0.5) / seg
            out = (u * math.cos(tm) + w * math.sin(tm)) * dh + a * (-dr)
            uvs = None
            if uv:
                ua, ub = uv[0] * i / seg, uv[0] * (i + 1) / seg
                uvs = [(ua, uv[1][k]), (ub, uv[1][k]), (ub, uv[1][k + 1]), (ua, uv[1][k + 1])]
            mb.fi([ra[i], ra[j], rb[j], rb[i]], m, out=out, smooth=smooth, uv=uvs)


def rcyl(mb, p0, p1, r, sides, mat, bev=0.003, caps=(True, True), capmat=None):
    """A cylinder with chamfered rims (bev 0: hard rims), caps optional per end."""
    p0, p1 = Vector(p0), Vector(p1)
    L = (p1 - p0).length
    b = min(bev, r * 0.45, L * 0.45)
    cm = capmat or mat
    prof, mats = [], []
    if b > 0:
        if caps[0]:
            prof += [(0, 0), (r - b, 0)]
            mats += [cm, mat]
        prof += [(r, b if caps[0] else 0), (r, L - b if caps[1] else L)]
        mats += [mat]
        if caps[1]:
            prof += [(r - b, L), (0, L)]
            mats += [mat, cm]
    else:
        if caps[0]:
            prof += [(0, 0)]
            mats += [cm]
        prof += [(r, 0, "s"), (r, L, "s")]
        mats += [mat]
        if caps[1]:
            prof += [(0, L)]
            mats += [cm]
    revolve(mb, p0, p1 - p0, prof, sides, mat, mats=mats[:len(prof) - 1])


def loft(mb, rows, mat, smooth=True, out=None, away=None, closed=False, uv=None, soft=False):
    """Quads between successive polylines (lists of points, equal length), welded. Winding from out (a direction) or away
    (a point the surface turns its back on); closed joins each row's end to its start."""
    ids = [[mb.vert(p) for p in row] for row in rows]
    if soft:
        mb.soft.update(i for row in ids for i in row)
    n = len(rows[0])
    for a in range(len(rows) - 1):
        for i in range(n if closed else n - 1):
            j = (i + 1) % n
            idx = [ids[a][i], ids[a][j], ids[a + 1][j], ids[a + 1][i]]
            o = out
            if away is not None:
                cen = Vector((0, 0, 0))
                for q in idx:
                    cen += Vector(U(mb.v[q]))
                o = cen / 4 - Vector(away)
            mb.fi(idx, mat, out=o, smooth=smooth, uv=uv)
    return ids


def prism(mb, poly, ext, mat, caps=(True, True), capmat=None, smooth=False, uv=None, skip=()):
    """A flat polygon (any winding, may be concave) pushed along ext. skip: the sides to leave out, by the index of the
    point each starts at."""
    poly = [Vector(p) for p in poly]
    ext = Vector(ext)
    order = list(range(len(poly)))
    n = newell(poly)
    rev = n.dot(ext) < 0
    if rev:
        poly.reverse()
        order.reverse()
        n = -n
    a = [mb.vert(p) for p in poly]
    b = [mb.vert(p + ext) for p in poly]
    cm = capmat or mat
    if caps[0]:
        mb.fi(a, cm, out=-ext, uv=uv)
    if caps[1]:
        mb.fi(b, cm, out=ext, uv=uv)
    for i in range(len(poly)):
        j = (i + 1) % len(poly)
        if (order[j] if rev else order[i]) in skip:
            continue
        mb.fi([a[i], a[j], b[j], b[i]], mat, out=(poly[j] - poly[i]).cross(n), smooth=smooth, uv=uv)


def quad(mb, c, n, up, w, h, mat, uv="unit"):
    """A rectangle looking along n. uv: 'unit' = 0..1 as seen from the front, 'tile' = metres, a (u0,v0,u1,v1) rect, None = auto."""
    c, n, up = Vector(c), Vector(n).normalized(), Vector(up).normalized()
    right = up.cross(-n).normalized()
    up = (-n).cross(right).normalized()
    pts = [c - right * w / 2 - up * h / 2, c + right * w / 2 - up * h / 2, c + right * w / 2 + up * h / 2, c - right * w / 2 + up * h / 2]
    if uv == "unit":
        uvs = [(0, 0), (1, 0), (1, 1), (0, 1)]
    elif uv == "tile":
        uvs = [(0, 0), (w, 0), (w, h), (0, h)]
    elif uv is None:
        uvs = None
    else:
        u0, v0, u1, v1 = uv
        uvs = [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]
    mb.face(pts, mat, out=n, uv=uvs)
    return right, up


def rotY(v, deg):
    a = math.radians(deg)
    return Vector((v[0] * math.cos(a) + v[2] * math.sin(a), v[1], -v[0] * math.sin(a) + v[2] * math.cos(a)))


COLL = None
OBJS = {}


def frame_matrix(pos, fwd=(0, 0, 1), up=(0, 1, 0)):
    """Blender world matrix whose Unity forward/up are fwd/up (Unity space) and origin pos."""
    Y = B(Vector(fwd).normalized())
    ub = B(Vector(up))
    Z = (ub - Y * ub.dot(Y)).normalized()
    X = Y.cross(Z)
    M = Matrix((X, Y, Z)).transposed().to_4x4()
    M.translation = B(pos)
    return M


def build(mb, pivot=None, fwd=None, up=(0, 1, 0), parent=None, weighted=True):
    """pivot: object origin (Unity space); fwd: the object's Unity forward (rotates the object); parent: an object (at the origin
    or anywhere) the new one hangs under, keeping its world placement. weighted: face-area weighted normals (chamfers)."""
    me = bpy.data.meshes.new(mb.name)
    if fwd is not None:
        M = frame_matrix(pivot, fwd, up)
    else:
        M = Matrix.Translation(B(pivot) if pivot is not None else Vector((0, 0, 0)))
    Mi = M.inverted()
    me.from_pydata([tuple(Mi @ v) for v in mb.v], [], [f[0] for f in mb.f])
    names = []
    for f in mb.f:
        if f[1] not in names:
            names.append(f[1])
    for nm in names:
        me.materials.append(MATS[nm])
    me.polygons.foreach_set("material_index", [names.index(f[1]) for f in mb.f])
    me.polygons.foreach_set("use_smooth", [bool(f[2]) for f in mb.f])     # (from_pydata leaves its own sharp_face attribute)
    uvl = me.uv_layers.new(name="UVMap")
    flat = []
    for f in mb.f:
        idx, mat, _, uvs = f
        if uvs is None or uvs == "r":
            n = newell([mb.v[i] for i in idx])
            ax = max(range(3), key=lambda k: abs(n[k]))
            s = 1 if n[ax] > 0 else -1
            sc = UVSCALE.get(mat, 1.0)
            for i in idx:
                x, y, z = mb.v[i]
                if ax == 2:
                    uv = (s * x, y)
                elif ax == 0:
                    uv = (s * y, z)
                else:
                    uv = (-s * x, z)
                if uvs == "r":
                    uv = (uv[1], -uv[0])
                flat += [uv[0] * sc, uv[1] * sc]
        else:
            for k in range(len(idx)):
                flat += [uvs[k][0], uvs[k][1]]
    uvl.data.foreach_set("uv", flat)
    me.validate()
    me.update()
    ob = bpy.data.objects.new(mb.name, me)
    COLL.objects.link(ob)
    if weighted:
        wn = ob.modifiers.new("WeightedNormal", "WEIGHTED_NORMAL")
        wn.keep_sharp = True
        wn.mode = "FACE_AREA"
        wn.weight = 60
        soft = [i for i in getattr(mb, "soft", ()) if i < len(me.vertices)]
        if soft:
            vg = ob.vertex_groups.new(name="soft")
            vg.add(soft, 1.0, "REPLACE")
            wn.vertex_group = "soft"
            wn.invert_vertex_group = True
    place(ob, M, parent)
    OBJS[mb.name] = ob
    return ob


def place(ob, M, parent=None):
    if parent is not None:
        ob.parent = parent
        ob.matrix_parent_inverse = Matrix.Identity(4)
        ob.matrix_basis = parent.matrix_world.inverted() @ M
    else:
        ob.matrix_world = M
    bpy.context.view_layer.update()


EMPTIES = {}


def empty(name, pos, fwd=(0, 0, 1), up=(0, 1, 0), info=None, parent=None):
    ob = bpy.data.objects.new(name, None)
    ob.empty_display_type = "ARROWS"
    ob.empty_display_size = 0.3
    COLL.objects.link(ob)
    place(ob, frame_matrix(pos, fwd, up), parent)
    EMPTIES[name] = (ob, info or {})
    return ob


def tablet_frame():
    tilt = math.radians(24)
    n = Vector((0, math.sin(tilt), -math.cos(tilt)))
    up = Vector((0, math.cos(tilt), math.sin(tilt)))
    bottom = Vector(((CAB_X0 + CAB_X1) / 2, CAB_TOP + 0.045, ROOM_Z1 - 0.36))
    c = bottom + up * 0.11
    return c, n, up


# ---------------------------------------------------------------- the set
def main():
    global COLL
    import garage_tex as T
    import garage_room as R
    import garage_stations as S
    import garage_props as P
    bpy.ops.wm.read_factory_settings(use_empty=True)
    COLL = bpy.data.collections.new("MenuGarage")
    bpy.context.scene.collection.children.link(COLL)
    os.makedirs(OUT_DIR, exist_ok=True)
    images = T.make_textures(OUT_DIR)
    make_materials(images)

    R.shell()
    R.structure()
    street = R.exterior()
    wall_lamp, footprint = R.building_exterior()
    R.exit_light()
    lamps = R.strip_lights()
    S.lift()
    roller = R.door_roller()
    R.hot_freedrive()
    exit_sign = R.hot_quit()
    S.hot_garage()
    tab_c, tab_n, tab_up, drawers = S.hot_settings()
    lbl_solo = S.hot_solo()
    mon_c, lbl_online = S.hot_online()
    stats_c, lbl_stats, slots = S.hot_stats()
    logo_lamp, lbl_logo = S.logo_sign()
    desk = P.workbench()
    P.props()

    # ---- contract empties
    empty("Car_Lift", (0, 0, 0), (0, 0, 1), info={"car_box": [2.0, 4.8]})
    tanf = math.tan(math.radians(FOV_V) / 2)

    def framed(name, centre, normal, w, h):
        # distance so the larger of width/height fills 70 % of a 16:9 frame at FOV_V
        dv = h / (0.7 * 2 * tanf)
        dh = w / (0.7 * 2 * tanf * 16 / 9)
        d = max(dv, dh)
        c = Vector(centre)
        p = c + Vector(normal).normalized() * d
        empty("Cam_" + name, p, c - p, info={"fov_v": FOV_V, "distance": round(d, 3)})
        empty("CamTarget_" + name, c, c - p)

    cams = {
        "Title": ((-3.6, 2.9, -4.5), (1.8, 0.9, 2.2)),
        "Garage": ((-2.4, 1.35, 4.4), (0.3, 0.6, 0.6)),
        "Exit": ((2.4, 1.65, 2.3), (5.2, 1.25, 6.0)),
        # detail shots round the car on the lift (car ~2.0 x 4.6 x 1.3 m, wheels r 0.35, front = +Z)
        "CarWheel": ((-1.83, 0.51, 2.09), (-0.95, 0.35, 1.45)),
        "CarRoof": ((-2.0, 2.75, 2.3), (0.0, 1.2, -0.15)),
        "CarSide": ((4.1, 0.85, 0.0), (0.0, 0.6, 0.0)),
        "CarFront": ((3.2, 1.3, 4.4), (0.0, 0.55, 0.3)),
        # the whole trophy wall; the trophy slots face this camera
        "StatsWall": ((ROOM_X - 3.4, 1.55, -1.45), (ROOM_X - 0.1, 1.35, -1.45)),
        # past the exit door, inside the white light
        "ExitThrough": ((5.2, 1.55, ROOM_Z1 + WALL_T + 1.6), (5.2, 1.45, EXIT_BOX[3])),
    }
    for nm, (p, t) in cams.items():
        d = Vector(t) - Vector(p)
        empty("Cam_" + nm, p, d, info={"fov_v": FOV_V})
        empty("CamTarget_" + nm, t, d)
    framed("Online", mon_c, (-1, 0, 0), 1.2, 0.75)
    framed("Settings", tab_c, tab_n, 0.26, 0.195)
    framed("Stats", stats_c, (-1, 0, 0), 0.7, 0.4375)

    # straight down into each open drawer, the tray filling 75 % of the frame; screen up = towards the cab (+Z)
    for i, dr in enumerate(drawers, 1):
        t = Vector(dr["tray_centre_closed"]) + Vector((0, 0, -DRAWER_TRAVEL))
        d = max(TRAY_D / (0.75 * 2 * tanf), TRAY_W / (0.75 * 2 * tanf * 16 / 9))
        empty("Cam_Drawer_%d" % i, t + Vector((0, d, 0)), (0, -1, 0), (0, 0, 1), info={"fov_v": FOV_V, "distance": round(d, 3),
              "drawer_open": True})
        empty("CamTarget_Drawer_%d" % i, t, (0, -1, 0), (0, 0, 1))

    title_cam = Vector(cams["Title"][0])
    labels = {
        "Solo": lbl_solo, "Online": lbl_online, "FreeDrive": (0.0, 3.2, ROOM_Z1 - 0.85), "Garage": (0.0, 2.15, 0.0),
        "Stats": lbl_stats, "Settings": ((CAB_X0 + CAB_X1) / 2, CAB_TOP + 0.55, ROOM_Z1 - 0.45), "Quit": (exit_sign[0], 2.82, ROOM_Z1 - 0.3),
    }
    for nm, p in labels.items():
        empty("Label_" + nm, p, title_cam - Vector(p))

    wall_cam = Vector(cams["StatsWall"][0])
    for i, (p, where, head) in enumerate(slots, 1):
        f = wall_cam - Vector(p)
        f.y = 0
        empty("TrophySlot_%02d" % i, p, f, info={"on": where, "headroom": head, "max_footprint": [0.3, 0.2] if where == "shelf" else [0.3, 0.22]})

    lamps.append(desk)
    lamps.append({"pos": tuple(mon_c + Vector((-0.45, 0, 0))), "kind": "monitor_glow", "fixture": "M_Screen_Online", "dir": (-1, 0, 0)})
    lamps.append({"pos": (exit_sign[0], exit_sign[1], ROOM_Z1 - 0.3), "kind": "exit_sign", "fixture": "M_Emissive_ExitSign"})
    lamps.append({"pos": logo_lamp, "kind": "logo_backlight", "fixture": "M_Emissive_SignHalo"})
    lamps.append({"pos": street, "kind": "street_lamp_outside", "fixture": "M_Emissive_StreetLamp", "dir": (0, -1, 0)})
    lamps.append({"pos": tuple(Vector(tab_c) + Vector(tab_n) * 0.15), "kind": "tablet_glow", "fixture": "M_Screen_Settings"})
    lamps.append(wall_lamp)
    for i, L in enumerate(lamps, 1):
        fwd = L.get("dir", (0, -1, 0))
        up = (0, 0, 1) if abs(fwd[1]) > 0.9 else (0, 1, 0)
        empty("Lamp_%d" % i, L["pos"], fwd, up, info={k: v for k, v in L.items() if k not in ("pos",)})

    # everything outside that is not the building: one node the game can hide
    outside = empty("Outside_Set", (0, 0, 0), info={"children": ["Set_Exterior", "Lamp_11"]})
    for ob in (OBJS["Set_Exterior"], EMPTIES["Lamp_11"][0]):
        place(ob, ob.matrix_world.copy(), outside)

    # ---- save, export, report
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
    bpy.ops.object.select_all(action="DESELECT")
    for o in COLL.objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = OBJS["Set_Shell"]
    bpy.ops.export_scene.fbx(filepath=OUT_FBX, use_selection=True, object_types={"EMPTY", "MESH"}, apply_unit_scale=True,
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             use_mesh_modifiers=True, mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False,
                             path_mode="STRIP", embed_textures=False)
    report(roller, drawers, footprint, T.TEXTURE_FILES)
    if RENDER_DIR:
        render(RENDER_DIR)


def r3(v):
    return [round(float(x), 4) for x in v]


def axes(ob):
    m = ob.matrix_world
    f = Vector((m[0][1], m[1][1], m[2][1]))
    u = Vector((m[0][2], m[1][2], m[2][2]))
    return {"pos": r3(U(m.translation)), "forward": r3(U(f)), "up": r3(U(u))}


def report(roller, drawers, footprint, textures):
    bpy.context.view_layer.update()
    deps = bpy.context.evaluated_depsgraph_get()
    tris_total, meshes = 0, {}
    for name, ob in OBJS.items():
        me = ob.evaluated_get(deps).to_mesh()
        me.calc_loop_triangles()
        t = len(me.loop_triangles)
        tris_total += t
        ws = [ob.matrix_world @ v.co for v in me.vertices]
        us = np.array([U(w) for w in ws])
        a = axes(ob)
        meshes[name] = {"tris": t, "pivot": a["pos"], "bounds_min": r3(us.min(0)), "bounds_max": r3(us.max(0)),
                        "materials": [s.material.name for s in ob.material_slots]}
        if a["forward"] != [0.0, 0.0, 1.0]:
            meshes[name]["forward"], meshes[name]["up"] = a["forward"], a["up"]
        if ob.parent:
            meshes[name]["parent"] = ob.parent.name
        ob.evaluated_get(deps).to_mesh_clear()
    nodes = {}
    for name, (ob, info) in EMPTIES.items():
        e = axes(ob)
        if ob.parent:
            e["parent"] = ob.parent.name
        e.update(info)
        nodes[name] = e
    used = sorted({m for v in meshes.values() for m in v["materials"]})
    # whole building incl. apron and roof, without Outside_Set and ExitLight (the game hides those in the lobby)
    bmin = np.min([meshes[n]["bounds_min"] for n in meshes if n not in ("Set_Exterior", "ExitLight")], axis=0)
    bmax = np.max([meshes[n]["bounds_max"] for n in meshes if n not in ("Set_Exterior", "ExitLight")], axis=0)
    rep = {
        "fbx": os.path.relpath(OUT_FBX, BASE).replace("\\", "/"),
        "space": "Unity world space of the FBX root at the origin with identity rotation; metres; +Z = roller door (front)",
        "room": {"x": [-ROOM_X, ROOM_X], "y": [0, ROOM_H], "z": [ROOM_Z0, ROOM_Z1]},
        "camera_fov_vertical_deg": FOV_V,
        "tris_total": tris_total,
        "door_roller": {k: (r3(v) if isinstance(v, tuple) else v) for k, v in roller.items()},
        "drawers": {
            "nodes": ["Drawer_%d" % (i + 1) for i in range(len(drawers))],
            "parent": "root (kept top-level: nodes three levels deep import misplaced with bakeAxisConversion); part of the Settings hotspot like Door_Roller is of FreeDrive",
            "slide": "translate along the drawer's local +Z (= world -Z, into the room) by travel; closed = as imported",
            "travel": DRAWER_TRAVEL,
            "world_axis": [0.0, 0.0, -1.0],
            "tray": {"nodes": ["DrawerTray_%d" % (i + 1) for i in range(len(drawers))], "material": "M_DrawerTray_<n>",
                     "size": [TRAY_W, TRAY_D], "uv": "0..1; u to world +X, v to world +Z (the cab's back); reads upright from the room "
                     "and in Cam_Drawer_<n>", "height_above_floor": 0.003, "parent": "Drawer_<n>"},
            "each": {"Drawer_%d" % (i + 1): {"pivot_closed": r3(d["pivot"]), "pivot_open": r3(Vector(d["pivot"]) + Vector((0, 0, -DRAWER_TRAVEL))),
                                              "front_y": r3(d["front"]), "tray_centre_closed": r3(d["tray_centre_closed"])}
                     for i, d in enumerate(drawers)},
        },
        "door_exit": {
            "node": "Door_Exit", "parent": "Hot_Quit", "pivot": "bottom of the hinge edge (x = %.3f)" % (EXIT[1] - 0.005),
            "hinge_axis": "local +Y (world up)", "open": "localRotation = Euler(0, +%g, 0) swings the free edge out (+Z, away from the room)" % DOOR_SWING,
            "max_angle": DOOR_SWING, "light": "ExitLight (M_ExitLight, emissive white) behind it; hide ExitLight when not quitting if wanted",
        },
        "exterior": {
            "outside_set": "Outside_Set holds Set_Exterior (road, pavement, fence, street lamp, neighbours, night backdrop) and Lamp_11",
            "building_mesh": "Set_BuildingExterior (walls, roof, apron: solid to cars) + Set_ExteriorDetail (gutters, trims, lamp: looks only)",
            "footprint": {k: (r3(v) if isinstance(v, (list, tuple)) else round(v, 4)) for k, v in footprint.items()},
            "bounds_without_outside_and_exitlight": {"min": r3(bmin), "max": r3(bmax)},
            "exit_light_box": {"x": [EXIT_BOX[0] - 0.15, EXIT_BOX[1] + 0.15], "z": [ROOM_Z1 + WALL_T, EXIT_BOX[3] + 0.15], "y": [-0.1, EXIT_BOX[2] + 0.15]},
            "roller_opening": {"x": [ROLL[0], ROLL[1]], "y": [0, ROLL[3]], "z_outer_face": ROOM_Z1 + WALL_T},
        },
        "lift_column": {"x": [-2.58, -2.25], "z": [-0.2, 0.25], "top_y": 1.07, "note": "part of Set_Lift; MenuGarage.PathVias steers round it"},
        "label_forward": "each Label_* +Z points at Cam_Title (a TextMeshPro text reads correctly when rotated 180 deg about Y)",
        "trophy_slot_forward": "each TrophySlot_* sits on the surface, +Y up, +Z (horizontal) towards Cam_StatsWall; trophies from Trophies.fbx face +Z",
        "nodes": nodes,
        "meshes": meshes,
        "materials": used,
        "metallic_materials": {m: MAT_SPECS[m][2] for m in used if MAT_SPECS[m][2] > 0},
        "smoothness": {m: round(1 - MAT_SPECS[m][1], 3) for m in used},
        "material_maps": {
            "normal": {m: MAT_SPECS[m][7] + ".png" for m in used if len(MAT_SPECS[m]) > 7},
            "smoothness_in_base_alpha": {m: t + ".png" for m, t in ALPHA_SMOOTHNESS.items() if m in used},
            "note": "T_*_N.png are tangent-space normal maps (OpenGL, +Y up): import as Normal map. Metallic comes in as 0 from the "
                    "FBX: MenuGarageLinker (OnPostprocessModel) sets metallic_materials and the floor's smoothness-from-alpha.",
        },
        "textures": textures,
    }
    with open(OUT_REPORT, "w") as fh:
        json.dump(rep, fh, indent=1)
    print("MENUGARAGE tris=%d meshes=%d empties=%d" % (tris_total, len(OBJS), len(EMPTIES)))
    for name in sorted(meshes, key=lambda k: -meshes[k]["tris"])[:12]:
        print("  %-22s %6d" % (name, meshes[name]["tris"]))


def render(outdir):
    os.makedirs(outdir, exist_ok=True)
    sc = bpy.context.scene
    # placeholder car so the framing can be judged
    mb = MB("_PreviewCar")
    pillow(mb, (0, 0.5, 0), (1, 0, 0), (0, 1, 0), (0, 0, 1), 1.0, 0.33, 2.3, "M_PaintedMetal_Blue", r=0.12, k=3)
    pillow(mb, (0, 1.06, -0.15), (1, 0, 0), (0, 1, 0), (0, 0, 1), 0.82, 0.25, 1.1, "M_Glass_Dark", r=0.15, k=3)
    for sx in (-1, 1):
        for sz in (-1, 1):
            rcyl(mb, (sx * 0.75, 0.35, sz * 1.45), (sx * 1.0, 0.35, sz * 1.45), 0.35, 20, "M_Rubber", bev=0.03)
    build(mb)
    for name, (ob, info) in EMPTIES.items():
        if name.startswith("Lamp_"):
            ld = bpy.data.lights.new(name + "_L", "POINT")
            ld.energy = 700 if info.get("kind") == "strip" else 50
            ld.color = (1.0, 0.84, 0.66)
            ld.shadow_soft_size = 0.3
            lo = bpy.data.objects.new(name + "_L", ld)
            lo.location = ob.matrix_world.translation
            sc.collection.objects.link(lo)
    w = bpy.data.worlds.new("W")
    w.use_nodes = True
    bg = w.node_tree.nodes.get("Background")
    bg.inputs[0].default_value = (0.02, 0.022, 0.03, 1)
    sc.world = w
    cd = bpy.data.cameras.new("C")
    cd.sensor_fit = "VERTICAL"
    cd.angle_y = math.radians(FOV_V)
    cd.clip_start = 0.05
    co = bpy.data.objects.new("C", cd)
    sc.collection.objects.link(co)
    sc.camera = co
    sc.render.resolution_x, sc.render.resolution_y = 1280, 720
    try:
        sc.render.engine = "BLENDER_EEVEE"
    except Exception:
        sc.render.engine = "CYCLES"
    try:
        sc.eevee.taa_render_samples = 24
        sc.eevee.use_raytracing = True
    except Exception:
        pass
    sc.view_settings.view_transform = "AgX" if "AgX" in [i.name for i in bpy.types.ColorManagedViewSettings.bl_rna.properties["view_transform"].enum_items] else "Filmic"
    # preview poses: drawer 2 out, exit door at 60 degrees
    dr = OBJS["Drawer_2"]
    dr.matrix_world = Matrix.Translation(B((0, 0, -DRAWER_TRAVEL))) @ dr.matrix_world
    de = OBJS["Door_Exit"]
    piv = de.matrix_world.translation.copy()
    de.matrix_world = Matrix.Translation(piv) @ Matrix.Rotation(math.radians(-60), 4, "Z") @ Matrix.Translation(-piv) @ de.matrix_world
    bpy.context.view_layer.update()

    def shot(fname, cam, tgt):
        d = (Vector(tgt) - Vector(cam)).normalized()
        co.matrix_world = Matrix.Translation(Vector(cam)) @ d.to_track_quat("-Z", "Y").to_matrix().to_4x4()
        sc.render.filepath = os.path.join(outdir, fname)
        bpy.ops.render.render(write_still=True)

    def node_shot(nm):
        cam = EMPTIES["Cam_" + nm][0].matrix_world
        tgt = EMPTIES["CamTarget_" + nm][0].matrix_world.translation
        if nm.startswith("Drawer"):
            co.matrix_world = Matrix.Translation(cam.translation) @ cam.to_3x3().to_4x4() @ Matrix.Rotation(math.radians(90), 4, "X")
            sc.render.filepath = os.path.join(outdir, "menu_%s.png" % nm)
            bpy.ops.render.render(write_still=True)
        else:
            shot("menu_%s.png" % nm, cam.translation, tgt)

    # free views of what no contract camera frames (Unity space: from, at)
    free = {
        "Bench": ((-3.6, 1.7, 0.6), (-6.9, 1.2, -0.2)),
        "BackLeft": ((-2.2, 1.7, -1.2), (-5.2, 0.7, -4.8)),
        "Sofa": ((2.2, 1.6, -1.6), (4.4, 0.6, -4.6)),
        "FrontLeft": ((-2.6, 1.6, 2.6), (-4.6, 0.7, 5.9)),
        "Cab": ((1.9, 1.5, 4.1), (2.95, 0.75, 5.5)),
        "Door": ((0.4, 1.6, 2.6), (0.9, 1.6, 6.0)),
        "Roof": ((-5.5, 1.2, -3.5), (2.0, 5.0, 3.0)),
        "Lift": ((-3.6, 1.2, 1.6), (-1.6, 0.4, 0.0)),
        "RightWall": ((3.0, 1.7, 2.4), (7.0, 1.5, 2.4)),
    }
    names = RENDER_SHOTS or ["Title", "Garage", "CarSide", "Exit", "Drawer_2", "StatsWall", "Bench", "Sofa", "Exterior"]
    for nm in names:
        if nm in free:
            shot("menu_%s.png" % nm, B(free[nm][0]), B(free[nm][1]))
        elif nm != "Exterior":
            node_shot(nm)
    if "Exterior" in names:
        # from the lobby, with the outside set hidden
        for ob in OBJS["Set_Exterior"], EMPTIES["Outside_Set"][0]:
            ob.hide_render = True
        OBJS["ExitLight"].hide_render = True
        sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
        sun.data.energy = 3.0
        sun.rotation_euler = (math.radians(50), 0, math.radians(30))
        sc.collection.objects.link(sun)
        bg.inputs[0].default_value = (0.35, 0.4, 0.5, 1)
        shot("menu_Exterior.png", B((9.0, 3.2, 17.0)), B((0.0, 2.0, 4.0)))


if __name__ == "__main__":
    main()
