
import bpy, bmesh, math, os, random, struct, zlib, shutil
from mathutils import Vector

BASE = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
PAL_PATH = os.path.join(BASE, "Assets", "_Game", "Art", "City", "city_palette.png")
BUILD_DIR = os.path.join(BASE, "ArtSource", "Arenas", "_build")
SZ = 256
CP = 16
_P = {"img": None, "px": None, "new": {}, "cache": {}}
BOX_BEVEL = 0.02   # MB.box's "auto" chamfer (metres); 0 turns it off for a whole build

def new_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.unit_settings.system = "METRIC"
    sc.unit_settings.scale_length = 1.0
    _P.update({"img": None, "px": None, "new": {}, "cache": {}})
    return sc

def _px():
    if _P["px"] is None:
        img = bpy.data.images.load(PAL_PATH)
        _P["img"] = img
        _P["px"] = [int(round(v * 255)) for v in img.pixels[:]]
    return _P["px"]

def _cellpx(cx, cy):
    px = _px()
    i = ((cy * CP + 8) * SZ + cx * CP + 8) * 4
    return tuple(px[i:i + 4])

_FREE = [(cx, 12) for cx in range(12, 16)] + [(cx, cy) for cy in range(11, -1, -1) for cx in range(16)]

def cell_of(hexstr):
    hexstr = hexstr.lower().lstrip("#")
    c = _P["cache"].get(hexstr)
    if c:
        return c
    rgb = tuple(int(hexstr[i:i + 2], 16) for i in (0, 2, 4)) + (255,)
    px = _px()
    found = None
    for cy in range(16):
        for cx in range(16):
            if _cellpx(cx, cy) == rgb:
                found = (cx, cy)
                break
        if found:
            break
    if not found:
        for (cx, cy) in _FREE:
            if _cellpx(cx, cy) == (128, 128, 128, 255):
                for yy in range(cy * CP, cy * CP + CP):
                    for xx in range(cx * CP, cx * CP + CP):
                        i = (yy * SZ + xx) * 4
                        px[i:i + 4] = list(rgb)
                _P["new"][hexstr] = (cx, cy)
                found = (cx, cy)
                break
    if not found:
        raise RuntimeError("palette full")
    _P["cache"][hexstr] = found
    return found

def save_palette():
    if not _P["new"]:
        return {}
    bak = os.path.join(BUILD_DIR, "city_palette_original.png")
    if not os.path.exists(bak):
        shutil.copyfile(PAL_PATH, bak)
    px = _P["px"]
    rows = []
    for y in range(SZ - 1, -1, -1):
        rows.append(b"\x00" + bytes(px[y * SZ * 4:(y + 1) * SZ * 4]))
    raw = b"".join(rows)
    def ch(t, d):
        return struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d) & 0xffffffff)
    png = (b"\x89PNG\r\n\x1a\n" + ch(b"IHDR", struct.pack(">IIBBBBB", SZ, SZ, 8, 6, 0, 0, 0))
           + ch(b"IDAT", zlib.compress(raw, 9)) + ch(b"IEND", b""))
    with open(PAL_PATH, "wb") as f:
        f.write(png)
    return dict(_P["new"])

def get_material():
    m = bpy.data.materials.get("M_CityPalette")
    if m:
        return m
    _px()
    m = bpy.data.materials.new("M_CityPalette")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = _P["img"]
    tex.interpolation = "Closest"
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    bsdf.inputs["Roughness"].default_value = 1.0
    nt.nodes.active = tex
    return m

def finish(path):
    new = save_palette()
    if _P["img"] is not None:
        _P["img"].reload()
    bpy.ops.wm.save_as_mainfile(filepath=path, compress=False)
    return new

def stats():
    out = {}
    total = 0
    for o in bpy.data.objects:
        if o.type == "MESH":
            t = sum(len(p.vertices) - 2 for p in o.data.polygons)
            out[o.name] = t
            total += t
    return out, total

def arc(cx, cy, r, a0, a1, n):
    return [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * k / n)),
             cy + r * math.sin(math.radians(a0 + (a1 - a0) * k / n))) for k in range(n + 1)]

def dedupe(P, eps=1e-6):
    out = []
    for p in P:
        if not out or abs(p[0] - out[-1][0]) > eps or abs(p[1] - out[-1][1]) > eps:
            out.append(p)
    if len(out) > 1 and abs(out[0][0] - out[-1][0]) <= eps and abs(out[0][1] - out[-1][1]) <= eps:
        out.pop()
    return out

def clip_poly(poly, axis, val, keep_greater):
    out = []
    n = len(poly)
    for i in range(n):
        a = poly[i]
        b = poly[(i + 1) % n]
        ina = (a[axis] >= val - 1e-9) if keep_greater else (a[axis] <= val + 1e-9)
        inb = (b[axis] >= val - 1e-9) if keep_greater else (b[axis] <= val + 1e-9)
        if ina:
            out.append(a)
        if ina != inb:
            d = b[axis] - a[axis]
            if abs(d) > 1e-12:
                t = (val - a[axis]) / d
                out.append((a[0] + t * (b[0] - a[0]), a[1] + t * (b[1] - a[1])))
    return dedupe(out)

def offset_path(P, d):
    """Offset an open polyline to the LEFT of travel by d (miter joins)."""
    n = len(P)
    out = []
    def sn(a, b):
        dx = b[0] - a[0]
        dy = b[1] - a[1]
        l = math.hypot(dx, dy)
        return (-dy / l, dx / l)
    for i in range(n):
        if i == 0:
            m = sn(P[0], P[1])
        elif i == n - 1:
            m = sn(P[i - 1], P[i])
        else:
            n1 = sn(P[i - 1], P[i])
            n2 = sn(P[i], P[i + 1])
            s = 1 + n1[0] * n2[0] + n1[1] * n2[1]
            m = ((n1[0] + n2[0]) / s, (n1[1] + n2[1]) / s)
        out.append((P[i][0] + m[0] * d, P[i][1] + m[1] * d))
    return out

class MB:
    def __init__(self):
        self.bm = bmesh.new()
        self.uvl = self.bm.loops.layers.uv.new("UVMap")
        self.cl = self.bm.faces.layers.int.new("cellcode")
        self.vc = {}

    def vert(self, p):
        k = (round(p[0], 5), round(p[1], 5), round(p[2], 5))
        v = self.vc.get(k)
        if v is None:
            v = self.bm.verts.new(Vector((p[0], p[1], p[2])))
            self.vc[k] = v
        return v

    def face(self, pts, color, hint=None, away=None):
        P = [Vector(p) for p in pts]
        n = Vector((0, 0, 0))
        m = len(P)
        for i in range(m):
            a = P[i]
            b = P[(i + 1) % m]
            n.x += (a.y - b.y) * (a.z + b.z)
            n.y += (a.z - b.z) * (a.x + b.x)
            n.z += (a.x - b.x) * (a.y + b.y)
        if n.length < 1e-12:
            return None
        flip = False
        if hint is not None:
            flip = n.dot(Vector(hint)) < 0
        elif away is not None:
            c = sum(P, Vector()) / m
            flip = n.dot(c - Vector(away)) < 0
        if flip:
            P.reverse()
        vs = []
        for p in P:
            v = self.vert(p)
            if not vs or vs[-1] is not v:
                vs.append(v)
        if len(vs) > 1 and vs[0] is vs[-1]:
            vs.pop()
        if len(vs) < 3:
            return None
        try:
            f = self.bm.faces.new(vs)
        except ValueError:
            return None
        cx, cy = cell_of(color)
        f[self.cl] = cy * 16 + cx
        return f

    def box(self, x0, x1, y0, y1, z0, z1, color, top=None, bottom=True, bevel="auto"):
        """An axis-aligned box. Its edges are chamfered by bevel metres (a real edge catches the light; a primitive's
        knife edge reads as code-made): "auto" gives 2 cm to a box big enough to be seen as an object (every side at
        least 0.3 m, one at least 1.5 m), 0 none. Without a bottom (it stands on something) the foot is left square."""
        x0, x1 = min(x0, x1), max(x0, x1)
        y0, y1 = min(y0, y1), max(y0, y1)
        z0, z1 = min(z0, z1), max(z0, z1)
        d = (x1 - x0, y1 - y0, z1 - z0)
        if bevel == "auto":
            bevel = BOX_BEVEL if min(d) >= 0.3 and max(d) >= 1.5 else 0.0
        bevel = min(bevel or 0.0, min(d) * 0.25)
        if bevel > 1e-4:
            return self._chamfered_box(x0, x1, y0, y1, z0, z1, color, top, bottom, bevel)
        c = ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)
        self.face([(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], top or color, away=c)
        if bottom:
            self.face([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], color, away=c)
        self.face([(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)], color, away=c)
        self.face([(x0, y0, z0), (x0, y1, z0), (x0, y1, z1), (x0, y0, z1)], color, away=c)
        self.face([(x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)], color, away=c)
        self.face([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], color, away=c)

    def _chamfered_box(self, x0, x1, y0, y1, z0, z1, color, top, bottom, e):
        c = ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)
        f = lambda pts, col: self.face(pts, col, away=c)
        zb = z0 + e if bottom else z0                       # where the upright faces start
        X0, X1, Y0, Y1 = x0 + e, x1 - e, y0 + e, y1 - e      # the faces' inner rectangle
        f([(X0, Y0, z1), (X1, Y0, z1), (X1, Y1, z1), (X0, Y1, z1)], top or color)
        if bottom:
            f([(X0, Y0, z0), (X1, Y0, z0), (X1, Y1, z0), (X0, Y1, z0)], color)
        zt = z1 - e
        # the four sides, the upright edges between them, the top edges and corners (and the bottom ones)
        f([(x1, Y0, zb), (x1, Y1, zb), (x1, Y1, zt), (x1, Y0, zt)], color)
        f([(x0, Y0, zb), (x0, Y1, zb), (x0, Y1, zt), (x0, Y0, zt)], color)
        f([(X0, y1, zb), (X1, y1, zb), (X1, y1, zt), (X0, y1, zt)], color)
        f([(X0, y0, zb), (X1, y0, zb), (X1, y0, zt), (X0, y0, zt)], color)
        for (ax, ay, bx, by) in ((x1, Y1, X1, y1), (X0, y1, x0, Y1), (x0, Y0, X0, y0), (X1, y0, x1, Y0)):
            f([(ax, ay, zb), (bx, by, zb), (bx, by, zt), (ax, ay, zt)], color)
        tc = top or color
        f([(x1, Y0, zt), (x1, Y1, zt), (X1, Y1, z1), (X1, Y0, z1)], tc)
        f([(x0, Y0, zt), (x0, Y1, zt), (X0, Y1, z1), (X0, Y0, z1)], tc)
        f([(X0, y1, zt), (X1, y1, zt), (X1, Y1, z1), (X0, Y1, z1)], tc)
        f([(X0, y0, zt), (X1, y0, zt), (X1, Y0, z1), (X0, Y0, z1)], tc)
        for (sx, sy) in ((1, 1), (-1, 1), (-1, -1), (1, -1)):
            xo, xi = (x1, X1) if sx > 0 else (x0, X0)
            yo, yi = (y1, Y1) if sy > 0 else (y0, Y0)
            f([(xo, yi, zt), (xi, yo, zt), (xi, yi, z1)], tc)
        if bottom:
            f([(x1, Y0, zb), (x1, Y1, zb), (X1, Y1, z0), (X1, Y0, z0)], color)
            f([(x0, Y0, zb), (x0, Y1, zb), (X0, Y1, z0), (X0, Y0, z0)], color)
            f([(X0, y1, zb), (X1, y1, zb), (X1, Y1, z0), (X0, Y1, z0)], color)
            f([(X0, y0, zb), (X1, y0, zb), (X1, Y0, z0), (X0, Y0, z0)], color)
            for (sx, sy) in ((1, 1), (-1, 1), (-1, -1), (1, -1)):
                xo, xi = (x1, X1) if sx > 0 else (x0, X0)
                yo, yi = (y1, Y1) if sy > 0 else (y0, Y0)
                f([(xo, yi, zb), (xi, yo, zb), (xi, yi, z0)], color)

    def loft(self, rings, colors, cap_top=None, cap_bottom=None):
        for k in range(len(rings) - 1):
            r0, r1 = rings[k], rings[k + 1]
            n = len(r0)
            cx = sum(p[0] for p in r0) / n
            cy = sum(p[1] for p in r0) / n
            col = colors[k % len(colors)]
            for i in range(n):
                j = (i + 1) % n
                q = [r0[i], r0[j], r1[j], r1[i]]
                zc = sum(p[2] for p in q) / 4
                self.face(q, col, away=(cx, cy, zc))
        if cap_top:
            self.face(rings[0], cap_top, hint=(0, 0, 1))
        if cap_bottom:
            self.face(rings[-1], cap_bottom, hint=(0, 0, -1))

    def build(self, name, loc=(0, 0, 0), parent=None):
        bm = self.bm
        bm.normal_update()
        uvl = self.uvl
        cl = self.cl
        for f in bm.faces:
            code = f[cl]
            cx = code % 16
            cy = code // 16
            u0 = (cx * CP + 1) / SZ
            u1 = (cx * CP + CP - 1) / SZ
            v0 = (cy * CP + 1) / SZ
            v1 = (cy * CP + CP - 1) / SZ
            n = f.normal
            a = n.cross(Vector((0, 0, 1)))
            if a.length < 1e-6:
                a = Vector((1, 0, 0))
            a.normalize()
            b = n.cross(a)
            b.normalize()
            su = [l.vert.co.dot(a) for l in f.loops]
            sv = [l.vert.co.dot(b) for l in f.loops]
            mu, Mu, mv, Mv = min(su), max(su), min(sv), max(sv)
            for l, s, t in zip(f.loops, su, sv):
                tu = (s - mu) / (Mu - mu) if Mu - mu > 1e-9 else 0.5
                tv = (t - mv) / (Mv - mv) if Mv - mv > 1e-9 else 0.5
                l[uvl].uv = (u0 + tu * (u1 - u0), v0 + tv * (v1 - v0))
        me = bpy.data.meshes.new(name)
        bm.to_mesh(me)
        bm.free()
        me.materials.append(get_material())
        me.update()
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        ob.location = loc
        if parent is not None:
            ob.parent = parent
        return ob

def mk(name, loc=(0, 0, 0), rotz_deg=0.0, scale=(1, 1, 1), parent=None, display="ARROWS", size=1.0):
    o = bpy.data.objects.new(name, None)
    o.empty_display_type = display
    o.empty_display_size = size
    o.location = loc
    o.rotation_euler = (0, 0, math.radians(rotz_deg))
    o.scale = scale
    if parent is not None:
        o.parent = parent
    bpy.context.scene.collection.objects.link(o)
    return o

def face_dir_deg(dx, dy):
    """Z rotation (deg) so that the empty's local -Y axis points along (dx, dy)."""
    return math.degrees(math.atan2(dx, -dy))

def wall_strip(mb, P, T, bands, outer_bands, top_color, cap_color):
    Po = offset_path(P, -T)
    z0 = bands[0][0]
    z1 = bands[-1][1]
    for i in range(len(P) - 1):
        a, b = P[i], P[i + 1]
        ao, bo = Po[i], Po[i + 1]
        mx = (a[0] + b[0]) / 2
        my = (a[1] + b[1]) / 2
        inw = (-(b[1] - a[1]), (b[0] - a[0]))
        for (za, zb, cf) in bands:
            mb.face([(a[0], a[1], za), (b[0], b[1], za), (b[0], b[1], zb), (a[0], a[1], zb)], cf(mx, my), hint=(inw[0], inw[1], 0))
        for (za, zb, cf) in outer_bands:
            mb.face([(ao[0], ao[1], za), (bo[0], bo[1], za), (bo[0], bo[1], zb), (ao[0], ao[1], zb)], cf(mx, my), hint=(-inw[0], -inw[1], 0))
        mb.face([(a[0], a[1], z1), (b[0], b[1], z1), (bo[0], bo[1], z1), (ao[0], ao[1], z1)], top_color(mx, my), hint=(0, 0, 1))
    for idx, sgn in ((0, -1), (len(P) - 1, 1)):
        if idx == 0:
            d = (P[1][0] - P[0][0], P[1][1] - P[0][1])
        else:
            d = (P[-1][0] - P[-2][0], P[-1][1] - P[-2][1])
        a, ao = P[idx], Po[idx]
        mb.face([(a[0], a[1], z0), (ao[0], ao[1], z0), (ao[0], ao[1], z1), (a[0], a[1], z1)], cap_color(a[0], a[1]), hint=(sgn * d[0], sgn * d[1], 0))
