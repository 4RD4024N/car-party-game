# Car Party - prosedurel, dikissiz PBR yuzey dokulari.
# Kullanim:
#   blender -b --factory-startup --python build_surfaces.py -- all
#   blender -b --factory-startup --python build_surfaces.py -- Asphalt BrickWall [--no-preview]
#   blender -b --factory-startup --python build_surfaces.py -- --blend      (Surfaces.blend kaydeder)
#   blender -b --factory-startup --python build_surfaces.py -- --report     (surfaces_report.json birlestirir)
# Butun bake'ler ham (Non-Color, float) alinir; sRGB donusumu ve PNG yazimi numpy ile yapilir.
import bpy, bmesh, sys, os, math, json, time, zlib, struct, traceback
import numpy as np
from mathutils import Vector

TAU = 2.0 * math.pi
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
OUT_DIR = os.path.join(ROOT, "Assets", "_Game", "Art", "Surfaces")
REN_DIR = os.path.join(ROOT, "ArtSource", "Renders")
PART_DIR = os.path.join(HERE, "_report_parts")
BLEND_PATH = os.path.join(ROOT, "ArtSource", "Textures", "Surfaces.blend")
REPORT_PATH = os.path.join(HERE, "surfaces_report.json")

# ---------------------------------------------------------------- node ifade sistemi
NT = None
G = None

def _new(t, **props):
    n = NT.nodes.new(t)
    for k, v in props.items():
        setattr(n, k, v)
    return n

class S:
    """Skaler soket. Aritmetik operatorler Math node'u uretir."""
    __slots__ = ("o",)
    def __init__(s, o): s.o = o
    def __add__(a, b): return op("ADD", a, b)
    def __radd__(a, b): return op("ADD", b, a)
    def __sub__(a, b): return op("SUBTRACT", a, b)
    def __rsub__(a, b): return op("SUBTRACT", b, a)
    def __mul__(a, b): return op("MULTIPLY", a, b)
    def __rmul__(a, b): return op("MULTIPLY", b, a)
    def __truediv__(a, b): return op("DIVIDE", a, b)
    def __rtruediv__(a, b): return op("DIVIDE", b, a)
    def __neg__(a): return op("MULTIPLY", a, -1.0)

class C:
    """Renk soketi."""
    __slots__ = ("o",)
    def __init__(s, o): s.o = o

def _link(inp, v):
    if isinstance(v, (S, C)):
        NT.links.new(v.o, inp)
    else:
        inp.default_value = float(v)

_PY = {
    "ADD": lambda a, b: a + b, "SUBTRACT": lambda a, b: a - b,
    "MULTIPLY": lambda a, b: a * b, "DIVIDE": lambda a, b: a / b,
    "SINE": lambda a, b: math.sin(a), "COSINE": lambda a, b: math.cos(a),
    "FLOOR": lambda a, b: math.floor(a), "FRACT": lambda a, b: a - math.floor(a),
    "ABSOLUTE": lambda a, b: abs(a), "MINIMUM": min, "MAXIMUM": max,
    "SQRT": lambda a, b: math.sqrt(a), "POWER": lambda a, b: a ** b,
}

def op(name, a, b=0.0, clamp=False):
    sa, sb = isinstance(a, S), isinstance(b, S)
    if not sa and not sb and not clamp:
        return _PY[name](a, b)
    if name == "MULTIPLY" and ((not sb and b == 1.0) or (not sa and a == 1.0)) and not clamp:
        return a if sa else b
    if name == "ADD" and ((not sb and b == 0.0) or (not sa and a == 0.0)) and not clamp:
        return a if sa else b
    n = _new("ShaderNodeMath", operation=name)
    n.use_clamp = clamp
    _link(n.inputs[0], a)
    _link(n.inputs[1], b)
    return S(n.outputs[0])

def sin(x): return op("SINE", x)
def cos(x): return op("COSINE", x)
def floor(x): return op("FLOOR", x)
def fract(x): return op("FRACT", x)
def absv(x): return op("ABSOLUTE", x)
def mn(a, b): return op("MINIMUM", a, b)
def mx(a, b): return op("MAXIMUM", a, b)
def sqrt(x): return op("SQRT", x)
def sat(x): return op("ADD", x, 0.0, clamp=True)
def fmod(x, m): return x - m * floor(x / m)

def smooth(e0, e1, x):
    if not isinstance(x, S):
        t = min(1.0, max(0.0, (x - e0) / (e1 - e0)))
        return t * t * (3 - 2 * t)
    n = _new("ShaderNodeMapRange", data_type="FLOAT", interpolation_type="SMOOTHSTEP")
    n.clamp = True
    _link(n.inputs[0], x); _link(n.inputs[1], e0); _link(n.inputs[2], e1)
    _link(n.inputs[3], 0.0); _link(n.inputs[4], 1.0)
    return S(n.outputs[0])

def combine(x, y, z):
    n = _new("ShaderNodeCombineXYZ")
    _link(n.inputs[0], x); _link(n.inputs[1], y); _link(n.inputs[2], z)
    return S(n.outputs[0])

def hexlin(h):
    h = h.lstrip("#")
    def f(c):
        c = int(h[c:c + 2], 16) / 255.0
        return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4
    return (f(0), f(2), f(4), 1.0)

def _lc(inp, v):
    if isinstance(v, (S, C)):
        NT.links.new(v.o, inp)
    elif isinstance(v, str):
        inp.default_value = hexlin(v)
    elif isinstance(v, (int, float)):
        inp.default_value = (float(v), float(v), float(v), 1.0)
    else:
        inp.default_value = v

def _sock(coll, ident):
    return next(s for s in coll if s.identifier == ident)

def cmix(a, b, t, blend="MIX"):
    n = _new("ShaderNodeMix")
    n.data_type = "RGBA"; n.blend_type = blend; n.clamp_result = False
    _link(_sock(n.inputs, "Factor_Float"), t)
    _lc(_sock(n.inputs, "A_Color"), a)
    _lc(_sock(n.inputs, "B_Color"), b)
    return C(_sock(n.outputs, "Result_Color"))

def cmul(c, s):
    return cmix(c, s, 1.0, "MULTIPLY")

def ramp(fac, *stops):
    if isinstance(stops[0], str):
        stops = [(0.2, stops[0]), (0.8, stops[1])]
    stops = sorted(stops)
    n = _new("ShaderNodeValToRGB")
    els = n.color_ramp.elements
    els[0].position = stops[0][0]; els[0].color = hexlin(stops[0][1])
    els[1].position = stops[-1][0]; els[1].color = hexlin(stops[-1][1])
    for p, h in stops[1:-1]:
        e = els.new(p); e.color = hexlin(h)
    _link(n.inputs["Fac"], fac)
    return C(n.outputs["Color"])

def sepc(c):
    n = _new("ShaderNodeSeparateColor")
    NT.links.new(c.o, n.inputs[0])
    return S(n.outputs[0]), S(n.outputs[1]), S(n.outputs[2])

class Ctx:
    def __init__(self):
        tc = _new("ShaderNodeTexCoord")
        sp = _new("ShaderNodeSeparateXYZ")
        NT.links.new(tc.outputs["UV"], sp.inputs[0])
        self.U = S(sp.outputs[0]); self.V = S(sp.outputs[1])
        self.CU = cos(self.U * TAU); self.SU = sin(self.U * TAU)
        self.CV = cos(self.V * TAU); self.SV = sin(self.V * TAU)

def _offs(k):
    return ((k * 17.13) % 97.0 + 3.0, (k * 31.7) % 89.0 + 5.0, (k * 11.9) % 83.0 + 7.0, (k * 7.31) % 79.0 + 11.0)

def torus(fu, fv=None, off=0, warp=None):
    """Periyodik 4D koordinat: (cos2pi u, sin2pi u, cos2pi v)*R, W = sin2pi v * R.
    fu/fv = karo basina yaklasik ozellik sayisi."""
    fv = fu if fv is None else fv
    ru, rv = fu / TAU, fv / TAU
    o = _offs(off)
    x = G.CU * ru + o[0]; y = G.SU * ru + o[1]
    z = G.CV * rv + o[2]; w = G.SV * rv + o[3]
    if warp is not None:
        x = x + warp[0]; y = y + warp[1]; z = z + warp[2]; w = w + warp[3]
    return combine(x, y, z), w

def noise(fu, fv=None, det=2.0, rough=0.5, lac=2.0, off=0, warp=None):
    vec, w = torus(fu, fv, off, warp)
    n = _new("ShaderNodeTexNoise")
    n.noise_dimensions = "4D"
    _link(n.inputs["Vector"], vec); _link(n.inputs["W"], w)
    n.inputs["Scale"].default_value = 1.0
    n.inputs["Detail"].default_value = det
    n.inputs["Roughness"].default_value = rough
    n.inputs["Lacunarity"].default_value = lac
    return S(n.outputs["Fac"])

def vor(fu, fv=None, feature="F1", off=0, rand=1.0, warp=None):
    vec, w = torus(fu, fv, off, warp)
    n = _new("ShaderNodeTexVoronoi")
    n.voronoi_dimensions = "4D"; n.feature = feature
    _link(n.inputs["Vector"], vec); _link(n.inputs["W"], w)
    n.inputs["Scale"].default_value = 1.0
    n.inputs["Randomness"].default_value = rand
    return n

def vdist(n): return S(n.outputs["Distance"])
def vcol(n): return C(n.outputs["Color"])
def vrand(n): return sepc(vcol(n))[0]

def warp4(f, amp, off=0, det=1.0):
    return tuple((noise(f, det=det, off=off + i * 101) - 0.5) * amp for i in range(4))

def wn(x, y):
    n = _new("ShaderNodeTexWhiteNoise")
    n.noise_dimensions = "2D"
    _link(n.inputs["Vector"], combine(x, y, 0.0))
    return S(n.outputs["Value"])

def crack_mask(e, w0, w1):
    return 1.0 - smooth(w0, w1, e)

# ---------------------------------------------------------------- set tanimlari
# Her fonksiyon: c (renk), h (yukseklik ~0..1), r (roughness), m (metallic, sabit ya da maske)

def s_asphalt():
    big = noise(3, det=2, off=1); mid = noise(14, det=3, off=2)
    agg = noise(300, det=1, rough=0.4, off=3)
    v = vor(220, off=4)
    stone = (1.0 - smooth(0.18, 0.42, vdist(v))) * smooth(0.6, 0.8, vrand(v))
    e = vdist(vor(7, feature="DISTANCE_TO_EDGE", off=6, warp=warp4(4, 0.35, off=60)))
    crack = crack_mask(e, 0.0025, 0.007) * smooth(0.62, 0.68, noise(3, det=1, off=7))
    tar = smooth(0.63, 0.67, noise(2.5, det=2, off=8))
    c = ramp(big * 0.6 + mid * 0.4, (0.3, "#3B3A39"), (0.7, "#474643"))
    c = cmix(c, "#2E2E2F", tar * 0.85)
    c = cmul(c, 0.93 + 0.14 * agg + 0.08 * stone - 0.2 * crack)
    h = 0.45 + 0.4 * agg + 0.25 * stone - 0.6 * crack - 0.08 * tar
    r = 0.86 + 0.1 * (agg - 0.5) - 0.1 * tar
    return dict(c=c, h=h, r=r, m=0.0)

def s_asphalt_worn():
    big = noise(2.5, det=2, off=11); mid = noise(12, det=3, off=12)
    agg = noise(260, det=1, rough=0.4, off=13)
    patch = smooth(0.64, 0.65, noise(5, det=2.5, off=14)); patch2 = smooth(0.67, 0.68, noise(6, det=2.5, off=19))
    oil = smooth(0.66, 0.74, noise(6, det=2, off=15)) * smooth(0.52, 0.62, noise(2, off=16))
    e = vdist(vor(6, feature="DISTANCE_TO_EDGE", off=17, warp=warp4(4, 0.35, off=61)))
    crack = crack_mask(e, 0.003, 0.009) * smooth(0.58, 0.65, noise(3, det=1, off=18))
    c = ramp(big * 0.6 + mid * 0.4, (0.3, "#5B5956"), (0.7, "#67645F"))
    c = cmix(c, "#4D4C4A", patch * 0.9)
    c = cmix(c, "#716D66", patch2 * 0.7)
    c = cmix(c, "#43413F", oil * 0.7)
    c = cmul(c, 0.93 + 0.14 * agg - 0.22 * crack)
    h = 0.45 + 0.4 * agg - 0.6 * crack + 0.15 * patch - 0.05 * oil
    r = 0.81 + 0.1 * (agg - 0.5) - 0.25 * oil
    return dict(c=c, h=h, r=r, m=0.0)

def s_concrete():
    big = noise(2, det=2, off=21); mid = noise(9, det=3, off=22)
    fine = noise(180, det=1, off=23)
    pv = vor(260, off=24)
    pore = (1.0 - smooth(0.06, 0.16, vdist(pv))) * smooth(0.72, 0.82, vrand(pv))
    bands = sin(G.V * (TAU * 3.0) + (noise(3, off=25) - 0.5) * 2.0)
    c = ramp(big * 0.55 + mid * 0.45, (0.3, "#AEACA5"), (0.7, "#BCB9B1"))
    c = cmul(c, 1.0 + 0.1 * (fine - 0.5) - 0.3 * pore + 0.012 * bands)
    h = 0.5 + 0.5 * (fine - 0.5) - 0.8 * pore
    r = 0.76 + 0.12 * (mid - 0.5)
    return dict(c=c, h=h, r=r, m=0.0)

def _grid_dist(n_u, n_v, T, shift=None):
    """Metre cinsinden en yakin derze uzaklik + hucre kimlikleri (periyodik)."""
    row = floor(G.V * n_v)
    x = G.U * n_u if shift is None else G.U * n_u + shift(row)
    col = floor(x)
    fx = fract(x); fy = fract(G.V * n_v)
    dx = mn(fx, 1.0 - fx) * (T / n_u)
    dy = mn(fy, 1.0 - fy) * (T / n_v)
    return mn(dx, dy), fmod(col, n_u), fmod(row, n_v)

def s_concrete_panels():
    T = 2.0
    d, cid, rid = _grid_dist(2, 2, T)
    jw = 0.012
    joint = 1.0 - smooth(jw / 2 - 0.0015, jw / 2 + 0.0015, d)
    bev = smooth(jw / 2, jw / 2 + 0.012, d)
    pid = wn(cid, rid)
    big = noise(2, det=2, off=31); mid = noise(9, det=3, off=32)
    fine = noise(150, det=1, off=33)
    pv = vor(200, off=34)
    pore = (1.0 - smooth(0.06, 0.16, vdist(pv))) * smooth(0.74, 0.84, vrand(pv))
    c = ramp(big * 0.5 + mid * 0.5, (0.3, "#A9A7A0"), (0.7, "#B6B3AB"))
    c = cmul(c, (0.97 + 0.06 * pid) * (1.0 + 0.1 * (fine - 0.5) - 0.3 * pore) * (0.94 + 0.06 * bev))
    c = cmix(c, "#6E6C67", joint * 0.85)
    h = bev * 0.85 + 0.15 * fine - 0.2 * pore
    r = 0.76 + 0.12 * (mid - 0.5)
    return dict(c=c, h=h, r=r, m=0.0)

def s_grass():
    big = noise(3, det=2, off=41); mid = noise(10, det=3, off=42)
    fine = noise(160, det=2, off=43)
    cl = vor(45, off=44)
    clump = (1.0 - smooth(0.15, 0.42, vdist(cl))) * smooth(0.55, 0.65, noise(5, off=45)) * smooth(0.3, 0.5, vrand(cl))
    c = ramp(big * 0.6 + mid * 0.4, (0.25, "#5A813D"), (0.75, "#6A9149"))
    c = cmix(c, "#729A50", clump * 0.6)
    c = cmul(c, 0.92 + 0.16 * fine + 0.04 * clump)
    h = 0.35 + 0.5 * fine + 0.35 * clump
    r = 0.9 + 0.08 * (fine - 0.5)
    return dict(c=c, h=h, r=r, m=0.0)

def s_grass_pitch():
    big = noise(4, det=2, off=51); fine = noise(220, det=2, off=52)
    c = ramp(big, (0.25, "#4F8A3E"), (0.75, "#579042"))
    c = cmul(c, 0.96 + 0.08 * fine)
    h = fine
    r = 0.85 + 0.06 * (fine - 0.5)
    return dict(c=c, h=h, r=r, m=0.0)

def s_dirt():
    big = noise(2.5, det=3, off=61); mid = noise(12, det=3, off=62)
    fine = noise(200, det=1, off=63)
    pb = vor(90, off=64)
    pebble = (1.0 - smooth(0.15, 0.3, vdist(pb))) * smooth(0.74, 0.82, vrand(pb))
    e = vdist(vor(10, feature="DISTANCE_TO_EDGE", off=65, warp=warp4(6, 0.3, off=66)))
    crack = crack_mask(e, 0.004, 0.012) * smooth(0.6, 0.67, noise(3, off=67))
    c = ramp(big * 0.6 + mid * 0.4, (0.3, "#7F6448"), (0.7, "#8C7154"))
    c = cmix(c, "#9C8870", pebble * 0.7)
    c = cmul(c, 0.93 + 0.14 * fine - 0.22 * crack)
    h = 0.45 + 0.35 * fine + 0.5 * pebble - 0.6 * crack
    r = 0.9 + 0.06 * (fine - 0.5)
    return dict(c=c, h=h, r=r, m=0.0)

def s_sand():
    big = noise(2, det=2, off=71); fine = noise(260, det=1, off=72)
    rp = noise(7, det=1.5, off=73, warp=warp4(2, 0.3, off=74))
    ridge = 1.0 - absv(rp - 0.5) * 2.0
    ridge = ridge * ridge * ridge
    c = ramp(big, (0.25, "#CCB68A"), (0.75, "#D7C296"))
    c = cmul(c, 0.96 + 0.06 * fine + 0.04 * ridge)
    h = 0.6 * ridge + 0.2 * fine
    r = 0.9 + 0.05 * (fine - 0.5)
    return dict(c=c, h=h, r=r, m=0.0)

def s_gravel():
    f = 18
    v1 = vor(f, off=85, rand=0.85)
    e = vdist(vor(f, feature="DISTANCE_TO_EDGE", off=85, rand=0.85))
    dome = sqrt(smooth(0.01, 0.24, e))
    pc = ramp(vrand(v1), (0.0, "#8B867D"), (0.5, "#958F85"), (1.0, "#A09A8F"))
    fine = noise(120, det=1, off=82)
    c = cmix("#68635C", pc, smooth(0.015, 0.08, e))
    c = cmul(c, 0.95 + 0.08 * dome + 0.04 * (fine - 0.5))
    h = dome * 0.9 + 0.1 * fine
    r = 0.85 + 0.1 * (fine - 0.5)
    return dict(c=c, h=h, r=r, m=0.0)

def s_rock_cliff():
    K = 5.0
    wv = (noise(2, det=2, off=91) - 0.5) * 0.9 + (noise(6, det=2, off=92) - 0.5) * 0.25
    s = G.V * K + 0.5 + wv   # +0.5: katman siniri karo kenarina denk gelmesin
    lid = floor(s); f = fract(s)
    tone = wn(fmod(lid, K), 3.0)
    ledge = smooth(0.0, 0.05, f) * (0.55 + 0.45 * f)
    e = vdist(vor(12, 4, feature="DISTANCE_TO_EDGE", off=93, warp=warp4(3, 0.3, off=94)))
    vcrack = crack_mask(e, 0.003, 0.009) * smooth(0.6, 0.68, noise(3, off=96))
    big = noise(3, det=4, off=95)
    c = ramp(tone * 0.7 + big * 0.3, (0.15, "#7A7165"), (0.5, "#8C8376"), (0.85, "#9E9586"))
    c = cmul(c, 0.84 + 0.2 * ledge - 0.18 * vcrack + 0.08 * (big - 0.5))
    h = ledge * 0.7 + big * 0.3 - 0.35 * vcrack
    r = 0.8 + 0.1 * (big - 0.5)
    return dict(c=c, h=h, r=r, m=0.0)

def s_brick():
    T, R, Cn = 2.0, 16, 6
    d, bx, row = _grid_dist(Cn, R, T, shift=lambda row: 0.5 * fmod(row, 2.0))
    mw = 0.012
    mortar = 1.0 - smooth(mw / 2 - 0.001, mw / 2 + 0.001, d)
    bev = smooth(mw / 2, mw / 2 + 0.01, d)
    bid = wn(bx, row)
    bn = noise(30, det=3, off=101)
    brick = ramp(bid * 0.7 + bn * 0.3, (0.15, "#86432F"), (0.5, "#95503B"), (0.85, "#A25B44"))
    brick = cmul(brick, 0.96 + 0.08 * noise(120, det=1, off=102))
    mort = ramp(noise(20, off=103), "#BCB4A5", "#C8C0B1")
    c = cmix(brick, mort, mortar)
    c = cmul(c, 0.93 + 0.07 * bev)
    h = bev * 0.9 + 0.1 * bn
    r = 0.85 + 0.08 * (bn - 0.5) + 0.05 * mortar
    return dict(c=c, h=h, r=r, m=0.0)

def s_plaster():
    big = noise(2, det=3, off=111)
    trowel = noise(40, det=4, rough=0.6, off=112)
    fine = noise(220, det=1, off=113)
    streak = noise(18, 1.5, det=2, off=114)
    c = ramp(big, (0.25, "#D2C9BA"), (0.75, "#DBD2C3"))
    c = cmul(c, 1.0 + 0.08 * (trowel - 0.5) + 0.04 * (fine - 0.5) - 0.025 * smooth(0.5, 0.75, streak))
    h = trowel * 0.7 + fine * 0.3
    r = 0.8 + 0.08 * (trowel - 0.5)
    return dict(c=c, h=h, r=r, m=0.0)

def s_metal_corrugated():
    k = 16.0
    wu = (noise(2, det=1, off=121) - 0.5) * 0.004
    prof = 0.5 + 0.5 * cos((G.U + wu) * (TAU * k))
    rust = smooth(0.66, 0.73, noise(14, det=3, off=122)) * smooth(0.48, 0.62, noise(2, off=123))
    sc = crack_mask(absv(noise(5, det=2, off=124) - 0.5), 0.0, 0.006) * smooth(0.6, 0.7, noise(3, off=125))
    galv = noise(6, det=3, off=126)
    c = ramp(galv, (0.25, "#9A9FA2"), (0.75, "#A6ABAE"))
    c = cmul(c, 0.97 + 0.05 * prof)
    c = cmix(c, "#B9BDBF", sc * 0.6)
    c = cmix(c, "#8A5B3B", rust * 0.9)
    h = prof
    r = 0.55 + 0.12 * (galv - 0.5) + 0.3 * rust - 0.15 * sc
    m = 1.0 - rust
    return dict(c=c, h=h, r=r, m=m)

def s_metal_tread():
    N = 20.0
    cu = floor(G.U * N); cv = floor(G.V * N)
    par = fmod(cu + cv, 2.0)
    px = fract(G.U * N) - 0.5; py = fract(G.V * N) - 0.5
    a = (px + py) * 0.7071; b = (px - py) * 0.7071
    A = a + (b - a) * par; B = b + (a - b) * par
    dd = sqrt((A / 0.36) * (A / 0.36) + (B / 0.085) * (B / 0.085))
    lens = 1.0 - smooth(0.75, 1.0, dd)
    plate = noise(5, det=3, off=131); fine = noise(200, det=1, off=132)
    c = ramp(plate, (0.25, "#888D91"), (0.75, "#94999D"))
    c = cmul(c, 0.97 + 0.05 * lens + 0.04 * (fine - 0.5))
    h = lens + 0.05 * fine
    r = 0.52 + 0.1 * (plate - 0.5) - 0.08 * lens
    return dict(c=c, h=h, r=r, m=1.0)

def s_painted_metal():
    peel = noise(90, det=2, rough=0.5, off=141)
    big = noise(3, det=2, off=142)
    sc = crack_mask(absv(noise(4, det=3, off=143) - 0.5), 0.0, 0.004) * smooth(0.62, 0.7, noise(2.5, off=144))
    c = ramp(big, (0.25, "#979694"), (0.75, "#9C9B98"))
    c = cmul(c, 0.985 + 0.03 * peel)
    c = cmix(c, "#C2C4C6", sc * 0.5)
    h = peel - 0.5 * sc
    r = 0.45 + 0.06 * (peel - 0.5) + 0.2 * sc
    return dict(c=c, h=h, r=r, m=0.6)

def s_rubber():
    big = noise(3, det=2, off=151); fine = noise(90, det=3, off=152)
    c = ramp(big, (0.25, "#2D2C2B"), (0.75, "#323130"))
    c = cmul(c, 0.95 + 0.1 * fine)
    h = fine
    r = 0.7 + 0.08 * (fine - 0.5)
    return dict(c=c, h=h, r=r, m=0.0)

def s_wood_planks():
    T, Cn = 2.0, 12.0
    col = floor(G.U * Cn)
    j1 = wn(col, 5.0); j2 = wn(col, 9.0); j3 = wn(col, 13.0)
    fu = fract(G.U * Cn); du = mn(fu, 1.0 - fu) * (T / Cn)
    sv = fract(G.V + j1); dv = mn(sv, 1.0 - sv) * T
    d = mn(du, dv)
    gw = 0.006
    gap = 1.0 - smooth(gw / 2 - 0.001, gw / 2 + 0.001, d)
    bev = smooth(gw / 2, gw / 2 + 0.006, d)
    pw = (j2 * 11.0, j3 * 7.0, j2 * 5.0, j3 * 3.0)
    grain = noise(70, 3, det=3, off=161, warp=pw)
    grain2 = noise(25, 2, det=2, off=162, warp=pw)
    tone = ramp(j2 * 0.6 + grain2 * 0.4, (0.2, "#93683F"), (0.5, "#A07349"), (0.8, "#AC7F52"))
    c = cmul(tone, 0.94 + 0.12 * grain)
    c = cmix(c, "#3B2B1D", gap)
    c = cmul(c, 0.93 + 0.07 * bev)
    h = bev * 0.85 + 0.15 * grain
    r = 0.75 + 0.1 * (grain - 0.5)
    return dict(c=c, h=h, r=r, m=0.0)

def s_hay():
    f1 = noise(40, 4, det=1.5, off=171); f2 = noise(4, 40, det=1.5, off=172)
    f3 = noise(24, det=1.5, off=173); big = noise(3, det=2, off=174)
    fib = mx(f1, f2) * 0.7 + f3 * 0.3
    c = ramp(fib * 0.7 + big * 0.3, (0.25, "#B39850"), (0.5, "#C2A861"), (0.75, "#CFB671"))
    c = cmul(c, 0.88 + 0.25 * (fib - 0.4))
    h = fib
    r = 0.9 + 0.06 * (fib - 0.5)
    return dict(c=c, h=h, r=r, m=0.0)

def s_hedge():
    v = vor(22, off=181, rand=0.9)
    lump = 1.0 - smooth(0.05, 0.6, vdist(v))
    leaf = noise(90, det=2, off=182); big = noise(3, det=2, off=183)
    c = ramp(big * 0.5 + vrand(v) * 0.5, (0.2, "#3D6333"), (0.5, "#456D39"), (0.8, "#4E7640"))
    c = cmul(c, 0.86 + 0.22 * lump + 0.08 * (leaf - 0.5))
    h = lump * 0.8 + leaf * 0.2
    r = 0.9 + 0.06 * (leaf - 0.5)
    return dict(c=c, h=h, r=r, m=0.0)

def s_plastic():
    big = noise(2, det=2, off=191); micro = noise(160, det=1, off=192)
    c = ramp(big, (0.25, "#C6C3BE"), (0.75, "#CAC7C2"))
    c = cmul(c, 0.99 + 0.02 * micro)
    h = micro
    r = 0.35 + 0.04 * (micro - 0.5)
    return dict(c=c, h=h, r=r, m=0.0)

def s_tron_floor():
    brushed = noise(500, 6, det=1, off=201)
    big = noise(3, det=2, off=202)
    c = ramp(big, (0.25, "#151619"), (0.75, "#18191C"))
    c = cmul(c, 0.97 + 0.06 * brushed)
    h = brushed
    r = 0.25 + 0.08 * (brushed - 0.5)
    return dict(c=c, h=h, r=r, m=0.3)

# T karo boyu (m), depth: gercek kabartma derinligi (m), pattern: tonal sikistirma uygulanmaz
SETS = {
    "Asphalt":         dict(T=4.0, res=2048, m=0.0, s=0.15, depth=0.005, dir=False, fn=s_asphalt),
    "AsphaltWorn":     dict(T=4.0, res=2048, m=0.0, s=0.20, depth=0.005, dir=False, fn=s_asphalt_worn),
    "Concrete":        dict(T=3.0, res=2048, m=0.0, s=0.25, depth=0.0015, dir=False, fn=s_concrete),
    "ConcretePanels":  dict(T=2.0, res=2048, m=0.0, s=0.25, depth=0.008, dir=False, fn=s_concrete_panels, pattern=True),
    "Grass":           dict(T=4.0, res=2048, m=0.0, s=0.10, depth=0.006, dir=False, fn=s_grass),
    "GrassPitch":      dict(T=4.0, res=2048, m=0.0, s=0.15, depth=0.003, dir=False, fn=s_grass_pitch),
    "Dirt":            dict(T=4.0, res=2048, m=0.0, s=0.10, depth=0.006, dir=False, fn=s_dirt),
    "Sand":            dict(T=3.0, res=2048, m=0.0, s=0.10, depth=0.004, dir=False, fn=s_sand),
    "Gravel":          dict(T=2.0, res=2048, m=0.0, s=0.15, depth=0.008, dir=False, fn=s_gravel, pattern=True),
    "RockCliff":       dict(T=6.0, res=2048, m=0.0, s=0.20, depth=0.03, dir=True, fn=s_rock_cliff, pattern=True),
    "BrickWall":       dict(T=2.0, res=2048, m=0.0, s=0.15, depth=0.008, dir=True, fn=s_brick, pattern=True),
    "Plaster":         dict(T=3.0, res=2048, m=0.0, s=0.20, depth=0.0015, dir=False, fn=s_plaster),
    "MetalCorrugated": dict(T=2.0, res=2048, m=1.0, s=0.45, depth=0.015, dir=True, fn=s_metal_corrugated, pattern=True),
    "MetalTread":      dict(T=1.5, res=2048, m=1.0, s=0.50, depth=0.002, dir=False, fn=s_metal_tread, pattern=True),
    "PaintedMetal":    dict(T=2.0, res=2048, m=0.6, s=0.55, depth=0.0005, dir=False, fn=s_painted_metal, detail_amp=0.04),
    "Rubber":          dict(T=1.0, res=2048, m=0.0, s=0.30, depth=0.001, dir=False, fn=s_rubber),
    "WoodPlanks":      dict(T=2.0, res=2048, m=0.0, s=0.25, depth=0.007, dir=True, fn=s_wood_planks, pattern=True),
    "Hay":             dict(T=1.0, res=2048, m=0.0, s=0.10, depth=0.004, dir=False, fn=s_hay),
    "Hedge":           dict(T=3.0, res=2048, m=0.0, s=0.10, depth=0.03, dir=False, fn=s_hedge),
    "Plastic":         dict(T=1.0, res=2048, m=0.0, s=0.65, depth=0.0002, dir=False, fn=s_plastic, detail_amp=0.04),
    "TronFloor":       dict(T=4.0, res=2048, m=0.3, s=0.75, depth=0.0002, dir=False, fn=s_tron_floor),
}
EXTRA_SETS = {}   # ek setler asagida (extra_sets.py) eklenir
try:
    _ex = os.path.join(HERE, "extra_sets.py")
    if os.path.exists(_ex):
        exec(compile(open(_ex, encoding="utf-8").read(), _ex, "exec"), globals())
        SETS.update(EXTRA_SETS)
except Exception:
    traceback.print_exc()

# ---------------------------------------------------------------- sahne / bake
def setup_gpu(sc):
    sc.render.engine = "CYCLES"
    try:
        cp = bpy.context.preferences.addons["cycles"].preferences
        for t in ("OPTIX", "CUDA"):
            try:
                cp.compute_device_type = t
                cp.get_devices()
                ok = False
                for d in cp.devices:
                    d.use = (d.type == t)
                    ok = ok or d.use
                if ok:
                    sc.cycles.device = "GPU"
                    return t
            except Exception:
                pass
    except Exception:
        pass
    sc.cycles.device = "CPU"
    return "CPU"

def fresh_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    dev = setup_gpu(sc)
    return sc, dev

def make_plane(name, size=1.0, uv_scale=1.0, loc=(0, 0, 0)):
    me = bpy.data.meshes.new(name)
    hs = size / 2
    me.from_pydata([(-hs, -hs, 0), (hs, -hs, 0), (hs, hs, 0), (-hs, hs, 0)], [], [(0, 1, 2, 3)])
    uv = me.uv_layers.new(name="UVMap")
    for li, (u, v) in zip(range(4), [(0, 0), (1, 0), (1, 1), (0, 1)]):
        uv.data[li].uv = (u * uv_scale, v * uv_scale)
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.location = loc
    return ob

def build_material(key, spec):
    global NT, G
    mat = bpy.data.materials.new("Surf_" + key)
    try:
        mat.use_nodes = True
    except Exception:
        pass
    NT = mat.node_tree
    NT.nodes.clear()
    G = Ctx()
    res = spec["fn"]()
    out = _new("ShaderNodeOutputMaterial")
    emi = _new("ShaderNodeEmission"); emi.inputs["Strength"].default_value = 1.0
    _lc(emi.inputs["Color"], res["c"])
    bsdf = _new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = (0.5, 0.5, 0.5, 1)
    _link(bsdf.inputs["Roughness"], res["r"])
    _link(bsdf.inputs["Metallic"], res["m"] if isinstance(res["m"], S) else spec["m"])
    bump = _new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 1.0
    bump.inputs["Distance"].default_value = spec["depth"] / spec["T"]
    _link(bump.inputs["Height"], res["h"])
    NT.links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
    emiM = None
    if isinstance(res["m"], S):
        emiM = _new("ShaderNodeEmission"); emiM.inputs["Strength"].default_value = 1.0
        _lc(emiM.inputs["Color"], res["m"])
    NT.links.new(bsdf.outputs[0], out.inputs["Surface"])
    tex = _new("ShaderNodeTexImage")
    return mat, dict(out=out, emi=emi, bsdf=bsdf, emiM=emiM, tex=tex, nodes=len(NT.nodes))

def bake(ob, mat, h, surface, img, kind, samples):
    sc = bpy.context.scene
    nt = mat.node_tree
    nt.links.new(surface.outputs[0], h["out"].inputs["Surface"])
    h["tex"].image = img
    nt.nodes.active = h["tex"]
    sc.cycles.samples = samples
    sc.cycles.use_denoising = False
    sc.cycles.use_adaptive_sampling = False
    bk = sc.render.bake
    bk.margin = 0; bk.use_clear = True; bk.use_selected_to_active = False
    bk.normal_space = "TANGENT"; bk.normal_r = "POS_X"; bk.normal_g = "POS_Y"; bk.normal_b = "POS_Z"
    bk.target = "IMAGE_TEXTURES"
    for o in sc.objects:
        o.select_set(False)
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.bake(type=kind, margin=0, use_clear=True)

def new_img(name, res):
    img = bpy.data.images.new(name, res, res, alpha=True, float_buffer=True)
    img.colorspace_settings.name = "Non-Color"
    return img

def pixels(img):
    w, h = img.size
    a = np.empty(w * h * 4, np.float32)
    img.pixels.foreach_get(a)
    return a.reshape(h, w, 4)[::-1].copy()   # ust satir = v=1

# ---------------------------------------------------------------- PNG
def write_png(path, arr, bits=8):
    arr = np.ascontiguousarray(arr)
    h, w, c = arr.shape
    ctype = {1: 0, 3: 2, 4: 6}[c]
    if bits == 16:
        b = arr.astype(">u2").view(np.uint8).reshape(h, w * c * 2)
    else:
        b = arr.astype(np.uint8).reshape(h, w * c)
    f = b.copy()
    f[1:] = b[1:] - b[:-1]                      # PNG "Up" filtresi
    raw = np.concatenate([np.full((h, 1), 2, np.uint8), f], axis=1).tobytes()
    def chunk(t, d):
        return struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d) & 0xffffffff)
    png = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, bits, ctype, 0, 0, 0)) \
        + chunk(b"IDAT", zlib.compress(raw, 6)) + chunk(b"IEND", b"")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "wb") as fh:
        fh.write(png)

def lin2srgb(x):
    x = np.clip(x, 0.0, 1.0)
    return np.where(x <= 0.0031308, x * 12.92, 1.055 * np.power(x, 1 / 2.4) - 0.055)

def q8(x): return np.clip(np.rint(x * 255.0), 0, 255).astype(np.uint8)
def q16(x): return np.clip(np.rint(x * 65535.0), 0, 65535).astype(np.uint16)

def luma(rgb): return rgb[..., 0] * 0.2126 + rgb[..., 1] * 0.7152 + rgb[..., 2] * 0.0722

def seam_score(a):
    a = a.astype(np.float64)
    ih = np.abs(a[:, 1:] - a[:, :-1]).mean() + 1e-9
    iv = np.abs(a[1:] - a[:-1]).mean() + 1e-9
    bh = np.abs(a[:, 0] - a[:, -1]).mean()
    bv = np.abs(a[0] - a[-1]).mean()
    return round(float(max(bh / ih, bv / iv)), 3)

def readback(path):
    img = bpy.data.images.load(path, check_existing=False)
    img.colorspace_settings.name = "Non-Color"
    try:
        img.alpha_mode = "STRAIGHT"
    except Exception:
        pass
    a = pixels(img)
    bpy.data.images.remove(img)
    return a

# ---------------------------------------------------------------- set uretimi
def produce(key, preview=True):
    spec = SETS[key]
    t0 = time.time()
    sc, dev = fresh_scene()
    res = spec["res"]
    ob = make_plane("Bake_" + key)
    mat, h = build_material(key, spec)
    ob.data.materials.append(mat)
    i_col = new_img(key + "_col", res); i_nrm = new_img(key + "_nrm", res); i_rgh = new_img(key + "_rgh", res)
    bake(ob, mat, h, h["emi"], i_col, "EMIT", 4)
    bake(ob, mat, h, h["bsdf"], i_nrm, "NORMAL", 16)
    bake(ob, mat, h, h["bsdf"], i_rgh, "ROUGHNESS", 16)
    met = None
    if h["emiM"] is not None:
        i_met = new_img(key + "_met", res)
        bake(ob, mat, h, h["emiM"], i_met, "EMIT", 4)
        met = np.clip(pixels(i_met)[..., 0], 0, 1)
    t_bake = time.time() - t0

    col = np.clip(pixels(i_col)[..., :3], 0.0, 1.0)          # lineer
    nrm = np.clip(pixels(i_nrm)[..., :3], 0.0, 1.0)
    rgh = np.clip(pixels(i_rgh)[..., 0], 0.0, 1.0)

    # BaseColor ton sinirlamasi (desenli setler haric): sRGB parlaklik p1/p99 ~ +/-%12
    srgb = lin2srgb(col)
    y = luma(srgb); ym = y.mean()
    dev0 = float(max(1 - np.percentile(y, 1) / ym, np.percentile(y, 99) / ym - 1))
    compressed = 1.0
    if not spec.get("pattern") and dev0 > 0.15:
        mc = col.reshape(-1, 3).mean(0)
        s = 1.0
        for _ in range(4):
            s *= 0.13 / max(1e-6, dev_cur if _ else dev0) if _ else 0.13 / dev0
            c2 = np.clip(mc + (col - mc) * s, 0, 1)
            y2 = luma(lin2srgb(c2)); m2 = y2.mean()
            dev_cur = float(max(1 - np.percentile(y2, 1) / m2, np.percentile(y2, 99) / m2 - 1))
            if dev_cur <= 0.135:
                break
        col = c2; compressed = round(s, 3)
        srgb = lin2srgb(col); y = luma(srgb); ym = y.mean()
    dev_final = float(max(1 - np.percentile(y, 1) / ym, np.percentile(y, 99) / ym - 1))

    # Detail: lineer luminance'tan, goreli oynama korunur, %1-%99 en fazla +/- amp
    amp = spec.get("detail_amp", 0.06)
    l = luma(col); lm = l.mean()
    p1, p99 = np.percentile(l, 1), np.percentile(l, 99)
    maxdev = max(lm - p1, p99 - lm, 1e-6)
    k = min(0.5 / max(lm, 1e-6), amp / maxdev)
    d = np.clip(0.5 + (l - lm) * k, 0, 1)
    for _ in range(3):
        if abs(d.mean() - 0.5) <= 0.005:
            break
        d = np.clip(d + (0.5 - d.mean()), 0, 1)

    # Roughness: ortalama 1 - smoothness, oynama +/-0.08
    rt = 1.0 - spec["s"]
    rm = rgh.mean()
    rdev = max(rm - np.percentile(rgh, 1), np.percentile(rgh, 99) - rm, 1e-6)
    if rdev > 0.08:
        rgh = rm + (rgh - rm) * (0.08 / rdev)
    rgh = np.clip(rgh + (rt - rgh.mean()), 0, 1)
    rgh = np.clip(rgh + (rt - rgh.mean()), 0, 1)
    if met is None:
        met = np.full(rgh.shape, spec["m"], np.float32)

    kd = os.path.join(OUT_DIR, key)
    files = {
        "BaseColor": os.path.join(kd, key + "_BaseColor.png"),
        "Detail": os.path.join(kd, key + "_Detail.png"),
        "Normal": os.path.join(kd, key + "_Normal.png"),
        "MetallicSmoothness": os.path.join(kd, key + "_MetallicSmoothness.png"),
    }
    bc8 = q8(lin2srgb(col))
    write_png(files["BaseColor"], bc8, 8)
    d8 = q8(d); write_png(files["Detail"], np.stack([d8, d8, d8], -1), 8)
    write_png(files["Normal"], q16(nrm), 16)
    z = np.zeros_like(rgh)
    ms = q8(np.stack([met, z, z, 1.0 - rgh], -1))
    write_png(files["MetallicSmoothness"], ms, 8)

    # ---- geri okuma kontrolleri
    rb_bc = readback(files["BaseColor"])[..., :3]
    rb_d = readback(files["Detail"])[..., :3]
    rb_n = readback(files["Normal"])[..., :3]
    rb_ms = readback(files["MetallicSmoothness"])
    rep = dict(
        key=key, resolution=res, tileMeters=spec["T"], directional=spec["dir"], device=dev,
        nodes=h["nodes"],
        seam_basecolor=seam_score(rb_bc), seam_normal=seam_score(rb_n),
        detail_mean=round(float(rb_d.mean()), 4),
        detail_p1=round(float(np.percentile(rb_d[..., 0], 1)), 4),
        detail_p99=round(float(np.percentile(rb_d[..., 0], 99)), 4),
        detail_rgb_equal=bool(np.allclose(rb_d[..., 0], rb_d[..., 1]) and np.allclose(rb_d[..., 0], rb_d[..., 2])),
        basecolor_mean_srgb=[round(float(x), 3) for x in rb_bc.reshape(-1, 3).mean(0)],
        basecolor_luma_dev=round(dev_final, 3), basecolor_luma_dev_raw=round(dev0, 3), basecolor_compress=compressed,
        normal_mean=[round(float(x), 3) for x in rb_n.reshape(-1, 3).mean(0)],
        normal_16bit=True,
        metallic=spec["m"], metallic_mean=round(float(rb_ms[..., 0].mean()), 3),
        smoothness=spec["s"], smoothness_mean=round(float(rb_ms[..., 3].mean()), 3),
        alpha_saved=bool(rb_ms[..., 3].min() < 0.999),
        bump_distance=spec["depth"] / spec["T"], depth_m=spec["depth"],
        bake_seconds=round(t_bake, 1),
        files=[os.path.relpath(p, OUT_DIR).replace("\\", "/") for p in files.values()],
        why=spec.get("why"),
    )
    rep["checks"] = dict(
        seam=rep["seam_basecolor"] < 1.5 and rep["seam_normal"] < 1.5,
        detail=abs(rep["detail_mean"] - 0.5) <= 0.02 and rep["detail_p1"] >= 0.5 - amp - 0.005 and rep["detail_p99"] <= 0.5 + amp + 0.005 and rep["detail_rgb_equal"],
        smoothness=abs(rep["smoothness_mean"] - spec["s"]) <= 0.03 and rep["alpha_saved"],
        normal=abs(rep["normal_mean"][0] - 0.5) < 0.03 and abs(rep["normal_mean"][1] - 0.5) < 0.03 and rep["normal_mean"][2] > 0.9,
    )
    if preview:
        t1 = time.time()
        render_preview(key, spec, files)
        rep["preview_seconds"] = round(time.time() - t1, 1)
        rep["previews"] = ["ArtSource/Renders/surface_%s.png" % key, "ArtSource/Renders/surface_%s_close.png" % key]
    rep["seconds"] = round(time.time() - t0, 1)
    os.makedirs(PART_DIR, exist_ok=True)
    json.dump(rep, open(os.path.join(PART_DIR, key + ".json"), "w"), indent=1)
    print("[surfaces] %s OK %s" % (key, json.dumps(rep["checks"])), flush=True)
    return rep

# ---------------------------------------------------------------- onizleme
def _look(ob, target):
    d = Vector(target) - ob.location
    ob.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()

def _preview_mat(name, files, mode, T, n_tiles=1):
    m = bpy.data.materials.new(name)
    try:
        m.use_nodes = True
    except Exception:
        pass
    nt = m.node_tree; nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    b = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(b.outputs[0], out.inputs[0])
    tc = nt.nodes.new("ShaderNodeTexCoord")
    mp = nt.nodes.new("ShaderNodeMapping")
    if mode == "uv":
        nt.links.new(tc.outputs["UV"], mp.inputs[0])
    else:
        nt.links.new(tc.outputs["Object"], mp.inputs[0])
        mp.inputs["Scale"].default_value = (1 / T, 1 / T, 1 / T)
    def tex(path, cs):
        t = nt.nodes.new("ShaderNodeTexImage")
        img = bpy.data.images.load(path, check_existing=True)
        img.colorspace_settings.name = cs
        try:
            img.alpha_mode = "CHANNEL_PACKED"
        except Exception:
            pass
        t.image = img
        if mode != "uv":
            t.projection = "BOX"; t.projection_blend = 0.2
        nt.links.new(mp.outputs[0], t.inputs[0])
        return t
    bc = tex(files["BaseColor"], "sRGB")
    nt.links.new(bc.outputs["Color"], b.inputs["Base Color"])
    ms = tex(files["MetallicSmoothness"], "Non-Color")
    sp = nt.nodes.new("ShaderNodeSeparateColor")
    nt.links.new(ms.outputs["Color"], sp.inputs[0])
    nt.links.new(sp.outputs[0], b.inputs["Metallic"])
    inv = nt.nodes.new("ShaderNodeMath"); inv.operation = "SUBTRACT"; inv.inputs[0].default_value = 1.0
    nt.links.new(ms.outputs["Alpha"], inv.inputs[1])
    nt.links.new(inv.outputs[0], b.inputs["Roughness"])
    if mode == "uv":
        nm = tex(files["Normal"], "Non-Color")
        nmap = nt.nodes.new("ShaderNodeNormalMap")
        nt.links.new(nm.outputs["Color"], nmap.inputs["Color"])
        nt.links.new(nmap.outputs[0], b.inputs["Normal"])
    return m

def render_preview(key, spec, files):
    sc, dev = fresh_scene()
    T = spec["T"]
    n = 3 if T >= 4 else int(math.ceil(12.0 / T))
    sc.cycles.samples = 48; sc.cycles.use_denoising = True
    sc.render.resolution_x = 1280; sc.render.resolution_y = 720
    sc.render.image_settings.file_format = "PNG"
    sc.view_settings.view_transform = "Standard"
    try:
        sc.view_settings.look = "None"
    except Exception:
        pass
    w = bpy.data.worlds.new("W"); sc.world = w
    try:
        w.use_nodes = True
    except Exception:
        pass
    bg = w.node_tree.nodes.get("Background")
    bg.inputs[0].default_value = (0.55, 0.63, 0.75, 1); bg.inputs[1].default_value = 0.35
    ld = bpy.data.lights.new("Sun", "SUN"); ld.energy = 2.6; ld.angle = math.radians(0.6)
    lo = bpy.data.objects.new("Sun", ld); sc.collection.objects.link(lo)
    lo.rotation_euler = (math.radians(32), 0, math.radians(35))
    g = make_plane("Ground", size=n * T, uv_scale=n)
    g.data.materials.append(_preview_mat("G", files, "uv", T, n))
    mo = _preview_mat("O", files, "box", T)
    me = bpy.data.meshes.new("Cube"); bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.6); bm.to_mesh(me); bm.free()
    cu = bpy.data.objects.new("Cube", me); sc.collection.objects.link(cu); cu.location = (2.2, 1.4, 0.8)
    cu.rotation_euler = (0, 0, math.radians(20)); me.materials.append(mo)
    me2 = bpy.data.meshes.new("Sphere"); bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=64, v_segments=32, radius=0.8); bm.to_mesh(me2); bm.free()
    for p in me2.polygons:
        p.use_smooth = True
    sp = bpy.data.objects.new("Sphere", me2); sc.collection.objects.link(sp); sp.location = (-2.2, 1.4, 0.8)
    me2.materials.append(mo)
    cd = bpy.data.cameras.new("Cam"); cd.lens = 35
    cam = bpy.data.objects.new("Cam", cd); sc.collection.objects.link(cam); sc.camera = cam
    os.makedirs(REN_DIR, exist_ok=True)
    a = math.radians(30)
    cam.location = (0.0, -10 * math.cos(a), 10 * math.sin(a)); _look(cam, (0, 0.9, 0.3))
    sc.render.filepath = os.path.join(REN_DIR, "surface_%s.png" % key)
    bpy.ops.render.render(write_still=True)
    cam.location = (0.5, -2 * math.cos(a), 2 * math.sin(a)); _look(cam, (0.5, 0.0, 0.0))
    sc.render.filepath = os.path.join(REN_DIR, "surface_%s_close.png" % key)
    bpy.ops.render.render(write_still=True)

# ---------------------------------------------------------------- .blend ve rapor
def save_blend():
    fresh_scene()
    keys = list(SETS)
    for i, k in enumerate(keys):
        ob = make_plane("Surf_" + k, loc=((i % 6) * 1.3, (i // 6) * 1.3, 0))
        mat, h = build_material(k, SETS[k])
        mat.node_tree.links.new(h["bsdf"].outputs[0], h["out"].inputs["Surface"])
        ob.data.materials.append(mat)
        ob["tileMeters"] = SETS[k]["T"]
    txt = bpy.data.texts.new("build_surfaces.py")
    txt.write(open(os.path.abspath(__file__), encoding="utf-8").read())
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
    print("[surfaces] blend saved", flush=True)

def merge_report():
    parts = {}
    if os.path.isdir(PART_DIR):
        for f in sorted(os.listdir(PART_DIR)):
            if f.endswith(".json"):
                parts[f[:-5]] = json.load(open(os.path.join(PART_DIR, f)))
    order = [k for k in SETS if k in parts]
    json.dump({"generated": time.strftime("%Y-%m-%d %H:%M"), "sets": [parts[k] for k in order]},
              open(REPORT_PATH, "w"), indent=1)
    print("[surfaces] report", len(order), flush=True)

if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    preview = "--no-preview" not in argv
    keys = [a for a in argv if not a.startswith("--")]
    if "--blend" in argv:
        save_blend()
    if "--report" in argv:
        merge_report()
    if keys == ["all"]:
        keys = list(SETS)
    for k in keys:
        try:
            produce(k, preview)
        except Exception:
            print("[surfaces] %s FAILED" % k, flush=True)
            traceback.print_exc()
            sys.stdout.flush()
    if keys:
        merge_report()
