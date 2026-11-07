# Savas yarisinin 9 yeni guclendirme simgesi (Teleport, Leader, Hook, Ghost, Smoke, FakeBox, Jump, BoostThief, Mirror)
# Kurulum + disa aktarim:  blender -b --factory-startup --python build_icons_new.py
# Kontrol + onizleme:      blender -b --factory-startup --python build_icons_new.py -- --check
# build_weapons.py ile ayni dil: tek DECO_<Anahtar> mesh, metre, Z yukari, olcek 1, yalnizca palet hucreleri.
import sys, os, math, json
import bpy, bmesh
from mathutils import Vector
BASE = r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game"
sys.path.insert(0, BASE + r"\ArtSource\Weapons\_build")
sys.path.insert(0, BASE + r"\ArtSource\Arenas\_build")
import build_weapons as W                      # __main__ korumali: import edince bir sey kurmaz
from build_weapons import Ax, lathe, annulus, hull_into, _stroke, export_one, METAL, GRAY, WHITE, BLACK, LIGHT
import arena_lib as L
from arena_lib import MB

OUT_BLEND = BASE + r"\ArtSource\Weapons\NewIcons.blend"
OUT_DIR = W.OUT_DIR
INFO_PATH = BASE + r"\ArtSource\Weapons\_build\new_icons_info.json"
REN = BASE + r"\ArtSource\Renders"

# Palet dolu (256 hucrenin hepsi kullanimda, gri bos hucre yok). Kullanici karari: Weapons.Color'a en yakin MEVCUT
# hucreler kullanilir; hicbir modelde kullanilmayan tek hucre (9,13) (#b5dfb5) FakeBox'in tam rengine gecer.
# Weapons.Color hedefi -> kullanilan palet rengi (Euclid farki, 0-255):
#   Teleport 33ffc7 -> 4aa58e (ayni ton, koyu; en yakin 22e6ff Nitro rengine cok yakin oldugu icin secilmedi)
#   Leader   ffc726 -> f2c726 (13)    Hook  bfc7d9 -> c9cdd2 (14)    Ghost bfe6ff -> bfeafa (10)
#   Smoke    8c8c94 -> 8a8d92 (3)     FakeBox ff73b3 -> ff73b3 (tam, hucre 9,13)
#   Jump     8cff4d -> 8fc35a (62)    BoostThief ff8cf2 -> ff2bd6 (ayni ton, daha doygun)    Mirror d9f2ff -> d2fcff (12)
C_TELE, C_LEADER, C_HOOK = "4aa58e", "f2c726", "c9cdd2"
C_GHOST, C_SMOKE, C_FAKE = "bfeafa", "8a8d92", "ff73b3"
C_JUMP, C_THIEF, C_MIRROR = "8fc35a", "ff2bd6", "d2fcff"
FREE_CELL = (9, 13)          # FakeBox
# acik tonlar ve ayrintilar (hepsi palette mevcut)
TELE_L, SMOKE_L, JUMP_L, THIEF_L = "bfeafa", "b6bdc4", "c8d88a", "f0b8c0"
GOLD_D, GOLD_DD = "a38d3e", "8a6a2e"
RUBY, SAPPHIRE = "e61a1a", "4d99ff"

def claim_free_cell():
    """(9,13) hucresine FakeBox rengini yazar (L.finish kaydeder). Hucre baska bir renge sahipse ve o renk bir modelde
    kullaniliyorsa calistirilmamali: _palette_usage.json taramasi bu hucreyi kullanilmayan tek hucre olarak buldu."""
    px = L._px()
    hexs = C_FAKE
    rgb = [int(hexs[i:i + 2], 16) for i in (0, 2, 4)] + [255]
    cx, cy = FREE_CELL
    for yy in range(cy * L.CP, cy * L.CP + L.CP):
        for xx in range(cx * L.CP, cx * L.CP + L.CP):
            i = (yy * L.SZ + xx) * 4
            px[i:i + 4] = rgb
    L._P["new"][hexs] = FREE_CELL
    L._P["cache"][hexs] = FREE_CELL

# ---------------------------------------------------------------- yardimcilar (XZ duzlemi, kalinlik Y)
def ccw(poly):
    a = sum(poly[i][0] * poly[(i + 1) % len(poly)][1] - poly[(i + 1) % len(poly)][0] * poly[i][1] for i in range(len(poly)))
    return poly if a > 0 else poly[::-1]

def slab(mb, poly, y0, y1, col, wall=None, front=True, back=True, walls=True):
    """(x, z) cokgenini Y'de y0 (on, -Y) .. y1 (arka, +Y) arasinda ekstrude eder."""
    poly = ccw(poly)
    m = len(poly)
    if front:
        mb.face([(x, y0, z) for x, z in poly], col, hint=(0, -1, 0))
    if back:
        mb.face([(x, y1, z) for x, z in poly], col, hint=(0, 1, 0))
    if walls:
        for i in range(m):
            j = (i + 1) % m
            dx, dz = poly[j][0] - poly[i][0], poly[j][1] - poly[i][1]
            mb.face([(poly[i][0], y0, poly[i][1]), (poly[j][0], y0, poly[j][1]), (poly[j][0], y1, poly[j][1]),
                     (poly[i][0], y1, poly[i][1])], wall or col, hint=(dz, 0, -dx))

def decal(mb, poly, T, d, col):
    """ayni cizimi on (-Y) ve arka (+Y) yuze d kalinliginda kabartir"""
    slab(mb, poly, -T - d, -T, col, back=False)
    slab(mb, poly, T, T + d, col, front=False)

def box6(mb, x0, x1, y0, y1, z0, z1, col, skip=()):
    """MB.box gibi ama gizli yuzleri atlar: skip = {"x0","x1","y0","y1","z0","z1"} (baska bir kutuya yaslanan,
    onunla es duzlemli kalip z-fighting yapan kapaklar)"""
    c = ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)
    F = {"z1": [(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], "z0": [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)],
         "x1": [(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)], "x0": [(x0, y0, z0), (x0, y1, z0), (x0, y1, z1), (x0, y0, z1)],
         "y1": [(x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)], "y0": [(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)]}
    for k, pts in F.items():
        if k not in skip:
            mb.face(pts, col, away=c)

def ellipse(cx, cz, rx, rz, n, a0=0.0):
    return [(cx + rx * math.cos(a0 + 2 * math.pi * k / n), cz + rz * math.sin(a0 + 2 * math.pi * k / n)) for k in range(n)]

def ring_xz(mb, outer, inner, y0, y1, cap, wall_out, wall_in):
    outer, inner = ccw(outer), ccw(inner)
    n = len(outer)
    for i in range(n):
        j = (i + 1) % n
        o0, o1, i0, i1 = outer[i], outer[j], inner[i], inner[j]
        mb.face([(o0[0], y0, o0[1]), (o1[0], y0, o1[1]), (i1[0], y0, i1[1]), (i0[0], y0, i0[1])], cap, hint=(0, -1, 0))
        mb.face([(o0[0], y1, o0[1]), (o1[0], y1, o1[1]), (i1[0], y1, i1[1]), (i0[0], y1, i0[1])], cap, hint=(0, 1, 0))
        dx, dz = o1[0] - o0[0], o1[1] - o0[1]
        mb.face([(o0[0], y0, o0[1]), (o1[0], y0, o1[1]), (o1[0], y1, o1[1]), (o0[0], y1, o0[1])], wall_out, hint=(dz, 0, -dx))
        dx, dz = i1[0] - i0[0], i1[1] - i0[1]
        mb.face([(i0[0], y0, i0[1]), (i1[0], y0, i1[1]), (i1[0], y1, i1[1]), (i0[0], y1, i0[1])], wall_in, hint=(-dz, 0, dx))

def rect(cx, cz, l, w, ang):
    c, s = math.cos(ang), math.sin(ang)
    pts = [(-l / 2, -w / 2), (l / 2, -w / 2), (l / 2, w / 2), (-l / 2, w / 2)]
    return [(cx + x * c - z * s, cz + x * s + z * c) for x, z in pts]

def ball(mb, c, r, col, n=6, rot=0.0, cols=None):
    ax = Ax(c, (0, 0, 1), (1, 0, 0))
    prof = [(-r, 0.0), (-r * 0.5, r * 0.866), (r * 0.5, r * 0.866), (r, 0.0)]
    lathe(mb, ax, prof, n, cols or col, rot=rot)

# ---------------------------------------------------------------- simgeler
def icon_teleport():
    """iki kalin ok, birbirinin yonune: yer degistirme"""
    mb = MB()
    T = 0.07
    for zc, d in ((0.17, 1), (-0.17, -1)):
        f = lambda q: [(x * d, z) for x, z in q]
        arrow = [(-0.30, zc - 0.065), (0.12, zc - 0.065), (0.12, zc - 0.17), (0.38, zc), (0.12, zc + 0.17), (0.12, zc + 0.065), (-0.30, zc + 0.065)]
        slab(mb, f(arrow), -T, T, C_TELE, TELE_L)
        decal(mb, f([(0.165, zc - 0.075), (0.30, zc), (0.165, zc + 0.075)]), T, 0.015, WHITE)
        x0, x1 = sorted((-0.38 * d, -0.30 * d))
        mb.box(x0, x1, -0.085, 0.085, zc - 0.09, zc + 0.09, METAL)
    return mb

def icon_leader():
    """bes uclu tac: uclarda inci, govdede tas; ustten bakmadan da her yonden 2-3 uc gorunur"""
    mb = MB()
    N, R, th = 10, 0.30, 0.045
    z0, zr, zb = -0.30, -0.25, -0.08
    top = [0.24 if i % 2 == 0 else 0.03 for i in range(N)]
    def P(i, r, z):
        a = 2 * math.pi * i / N + math.pi / 2
        return (r * math.cos(a), r * math.sin(a), z)
    for i in range(N):
        j = (i + 1) % N
        am = 2 * math.pi * (i + 0.5) / N + math.pi / 2
        out = (math.cos(am), math.sin(am), 0)
        inn = (-math.cos(am), -math.sin(am), 0)
        for (za_i, za_j, zc_i, zc_j, col) in ((z0, z0, zr, zr, GOLD_D), (zr, zr, zb, zb, C_LEADER), (zb, zb, top[i], top[j], C_LEADER)):
            mb.face([P(i, R, za_i), P(j, R, za_j), P(j, R, zc_j), P(i, R, zc_i)], col, hint=out)
            mb.face([P(i, R - th, za_i), P(j, R - th, za_j), P(j, R - th, zc_j), P(i, R - th, zc_i)], GOLD_D, hint=inn)
        mb.face([P(i, R, top[i]), P(j, R, top[j]), P(j, R - th, top[j]), P(i, R - th, top[i])], C_LEADER, hint=(0, 0, 1))
        mb.face([P(i, R, z0), P(j, R, z0), P(j, R - th, z0), P(i, R - th, z0)], GOLD_D, hint=(0, 0, -1))
    for i in range(0, N, 2):
        x, y, z = P(i, R - th / 2, top[i])
        ball(mb, (x, y, z + 0.04), 0.045, WHITE, n=6, rot=0.3)
        a = 2 * math.pi * i / N + math.pi / 2
        rad = Vector((math.cos(a), math.sin(a), 0)); tan = Vector((-math.sin(a), math.cos(a), 0)); up = Vector((0, 0, 1))
        c = rad * (R + 0.004) + up * ((zr + zb) / 2)
        pts = [c + tan * 0.05, c - tan * 0.05, c + up * 0.06, c - up * 0.06, c + rad * 0.035,
               c + rad * 0.02 + tan * 0.025 + up * 0.03, c + rad * 0.02 - tan * 0.025 - up * 0.03]
        hull_into(mb, [tuple(p) for p in pts], tuple(c - rad * 0.05), RUBY if (i // 2) % 2 == 0 else SAPPHIRE)
    return mb

def icon_hook():
    """halkali sap, kivrik uc, tirnakli kanca"""
    mb = MB()
    T, HW = 0.06, 0.05
    cx, cz, r = 0.035, -0.14, 0.165
    cen = [(-0.13, 0.225), (-0.13, 0.05)] + [(cx + r * math.cos(math.radians(a)), cz + r * math.sin(math.radians(a))) for a in range(180, 381, 20)]
    slab(mb, _stroke(cen, HW), -T, T, C_HOOK, LIGHT)
    # tirnak: uca bir sivri, disa-geri bakan bir diken
    a = math.radians(380)
    E = Vector((cx + r * math.cos(a), cz + r * math.sin(a)))
    t = Vector((-math.sin(a), math.cos(a)))           # uc yonu
    no = Vector((math.cos(a), math.sin(a)))           # kancanin disi
    A = E + t * 0.13
    B = E - no * HW - t * 0.01
    Cb = E + no * (HW + 0.085) - t * 0.06
    D = E + no * HW - t * 0.02
    # tirnak govdeden 3 mm kalin: on/arka yuzleri cizginin yuzleriyle es duzlemli olup ust uste binmesin (z-fighting)
    slab(mb, [tuple(B), tuple(D), tuple(Cb), tuple(E + no * (HW + 0.01) + t * 0.02), tuple(A)], -T - 0.003, T + 0.003, C_HOOK, LIGHT)
    annulus(mb, Ax((-0.13, 0, 0.305), (0, 1, 0), (1, 0, 0)), 0.085, 0.045, -0.05, 0.05, 12, METAL, GRAY)
    mb.box(-0.19, -0.07, -0.075, 0.075, 0.10, 0.15, METAL)
    decal(mb, [(-0.145, -0.10), (-0.115, -0.10), (-0.115, 0.07), (-0.145, 0.07)], T, 0.008, WHITE)
    return mb

def icon_ghost():
    """carsaf hayalet: yuvarlak tepe, dalgali alt kenar, iki yuzde de gozler"""
    mb = MB()
    T = 0.08
    poly = [(0.30 * math.cos(math.radians(a)), 0.06 + 0.30 * math.sin(math.radians(a))) for a in range(0, 181, 15)]
    poly += [(-0.30, -0.38), (-0.20, -0.27), (-0.10, -0.38), (0.0, -0.27), (0.10, -0.38), (0.20, -0.27), (0.30, -0.38)]
    slab(mb, poly, -T, T, C_GHOST, WHITE)
    for ex in (-0.105, 0.105):
        decal(mb, ellipse(ex, 0.10, 0.045, 0.07, 8, math.pi / 8), T, 0.014, BLACK)
    decal(mb, ellipse(0.0, -0.06, 0.04, 0.032, 8, math.pi / 8), T, 0.014, BLACK)
    # kucuk kollar: siluete hayalet hissi
    for s in (-1, 1):
        slab(mb, [(s * 0.29, -0.02), (s * 0.40, -0.10), (s * 0.29, -0.16)], -T * 0.6, T * 0.6, C_GHOST, WHITE)
    return mb

def icon_smoke():
    """bulut kumesi: koseli kureler ortak duz bir tabana oturur (bulut alti), alt yuzler acik ton"""
    mb = MB()
    zb = -0.21
    puffs = [((0.0, 0.0, 0.03), 0.25), ((-0.21, 0.02, -0.05), 0.18), ((0.21, -0.02, -0.04), 0.19),
             ((-0.08, -0.02, 0.17), 0.16), ((0.0, 0.17, -0.06), 0.16), ((0.03, -0.17, -0.07), 0.15)]
    for k, (c, r) in enumerate(puffs):
        ax = Ax(c, (0, 0, 1), (1, 0, 0))
        e0 = math.asin(max(-0.999, (zb - c[2]) / r))
        es = [e0 + (math.pi / 2 - e0) * q / 4 for q in range(5)]
        prof = [(r * math.sin(e), r * math.cos(e)) for e in es]
        cols = [SMOKE_L if (es[q] + es[q + 1]) / 2 < -0.15 else C_SMOKE for q in range(4)]
        lathe(mb, ax, prof, 8, cols, rot=0.4 * k, cap_start=SMOKE_L)
    return mb

def icon_fakebox():
    """mini kutu: dort yanda kalin '!', altta dis: '?' kutusu kiliginda tuzak"""
    mb = MB()
    S, e = 0.22, 0.032
    mb.box(-S, S, -S, S, -S, S, C_FAKE)
    # cerceve: 4 dikey kose cubugu tam boy; yatay cubuklar kose cubuklarinin ic yuzune kadar (S - e) uzanir ve
    # uc kapaklari (kose cubugunun icinde kalan) atlanir -> kose bolgelerinde es duzlemli ust uste yuz kalmaz
    for sx in (-1, 1):
        for sy in (-1, 1):
            mb.box(sx * S - e, sx * S + e, sy * S - e, sy * S + e, -S - e, S + e, METAL)
            box6(mb, -S + e, S - e, sy * S - e, sy * S + e, sx * S - e, sx * S + e, METAL, skip=("x0", "x1"))
            box6(mb, sx * S - e, sx * S + e, -S + e, S - e, sy * S - e, sy * S + e, METAL, skip=("y0", "y1"))
    d = 0.022
    for nx, ny in ((0, -1), (0, 1), (1, 0), (-1, 0)):
        for (z0, z1) in ((-0.025, 0.155), (-0.145, -0.075)):
            # '!' kabartmasi: kutu yuzune yaslanan ic yuzu gizli ve kutu yuzuyle es duzlemli -> atlanir
            if ny:
                y0, y1 = (S, S + d) if ny > 0 else (-S - d, -S)
                box6(mb, -0.042, 0.042, y0, y1, z0, z1, WHITE, skip=("y0",) if ny > 0 else ("y1",))
            else:
                x0, x1 = (S, S + d) if nx > 0 else (-S - d, -S)
                box6(mb, x0, x1, -0.042, 0.042, z0, z1, WHITE, skip=("x0",) if nx > 0 else ("x1",))
    # dis: taban eskiden alt cerceve cubugunun alt yuzuyle es duzlemliydi (z = -S - e). Piramit ayni egimle kutunun
    # icine (z = -S + 0.01) uzatildi: z = -S - e kesiti ve sivri ucu birebir ayni, ust kapak artik gorunmuyor.
    zt, za = -S + 0.01, -S - e - 0.12
    g = (zt - za) / 0.12
    for fx in (-0.11, 0.11):
        for fy in (-S + 0.05, S - 0.05):
            hx, hy = 0.035 * g, 0.03 * g
            base = [(fx - hx, fy - hy, zt), (fx + hx, fy - hy, zt), (fx + hx, fy + hy, zt), (fx - hx, fy + hy, zt)]
            hull_into(mb, base + [(fx, fy, za)], (fx, fy, (zt + za) / 2), WHITE)
    return mb

def icon_jump():
    """yay ustunde yukari bakan kalin ok"""
    mb = MB()
    T = 0.07
    arrow = [(-0.11, -0.09), (0.11, -0.09), (0.11, 0.10), (0.25, 0.10), (0.0, 0.40), (-0.25, 0.10), (-0.11, 0.10)]
    slab(mb, arrow, -T, T, C_JUMP, JUMP_L)
    decal(mb, [(-0.12, 0.15), (0.12, 0.15), (0.0, 0.30)], T, 0.015, WHITE)
    for k, z in enumerate((-0.31, -0.255, -0.20, -0.145)):
        s = 0.045 if k % 2 == 0 else -0.045
        zl, zr = (z, z + s) if s > 0 else (z - s, z)
        # capraz bantlar XZ'de ust uste biner: tek bantlar 4 mm ince ve 4 mm kisa -> on/arka ve uc yuzleri es duzlemli degil
        hy, hx = (0.05, 0.17) if k % 2 == 0 else (0.046, 0.166)
        slab(mb, [(-hx, zl), (hx, zr), (hx, zr + 0.035), (-hx, zl + 0.035)], -hy, hy, GRAY, METAL)
    mb.box(-0.24, 0.24, -0.08, 0.08, -0.40, -0.33, METAL)
    return mb

def icon_thief():
    """at nali miknatis: beyaz kutup uclari, arada kivilcim"""
    mb = MB()
    T, HW = 0.07, 0.085
    cen = [(-0.20, 0.18), (-0.20, 0.0)] + [(0.20 * math.cos(math.radians(a)), 0.20 * math.sin(math.radians(a))) for a in range(200, 341, 20)] + [(0.20, 0.0), (0.20, 0.18)]
    slab(mb, _stroke(cen, HW), -T, T, C_THIEF, THIEF_L)
    for s in (-1, 1):
        x0, x1 = sorted((s * (0.20 - HW - 0.003), s * (0.20 + HW + 0.003)))
        mb.box(x0, x1, -T - 0.004, T + 0.004, 0.185, 0.31, WHITE)
        mb.box(x0 - 0.008, x1 + 0.008, -T - 0.012, T + 0.012, 0.165, 0.19, METAL)
    star = []
    for k in range(8):
        rr = 0.095 if k % 2 == 0 else 0.03
        a = math.pi / 2 + math.pi * k / 4
        star.append((rr * math.cos(a), 0.24 + rr * math.sin(a)))
    slab(mb, star, -0.04, 0.04, WHITE, LIGHT)
    return mb

def icon_mirror():
    """el aynasi: koyu altin cerceve, acik mavi-beyaz cam, iki yuzde de capraz parlama"""
    mb = MB()
    cz = 0.10
    outer = ellipse(0.0, cz, 0.23, 0.28, 20)
    inner = ellipse(0.0, cz, 0.185, 0.235, 20)
    ring_xz(mb, outer, inner, -0.065, 0.065, GOLD_D, GOLD_DD, GOLD_DD)
    slab(mb, inner, -0.04, 0.04, C_MIRROR, walls=False)
    for (x, z, l, w) in ((-0.03, 0.14, 0.26, 0.05), (0.06, 0.04, 0.14, 0.03)):
        decal(mb, rect(x, z, l, w, math.radians(40)), 0.04, 0.008, WHITE)
    mb.box(-0.04, 0.04, -0.045, 0.045, -0.36, -0.175, GOLD_D)
    mb.box(-0.055, 0.055, -0.06, 0.06, -0.215, -0.17, GOLD_DD)
    mb.box(-0.06, 0.06, -0.06, 0.06, -0.41, -0.36, METAL)
    return mb

MODELS = [("Icon_Teleport", icon_teleport), ("Icon_Leader", icon_leader), ("Icon_Hook", icon_hook),
          ("Icon_Ghost", icon_ghost), ("Icon_Smoke", icon_smoke), ("Icon_FakeBox", icon_fakebox),
          ("Icon_Jump", icon_jump), ("Icon_BoostThief", icon_thief), ("Icon_Mirror", icon_mirror)]
OLD = ["Icon_Rocket", "Icon_Homing", "Icon_Gun", "Icon_Mine", "Icon_Oil", "Icon_Shockwave", "Icon_Nitro", "Icon_Shield", "Icon_Emp", "Icon_Mystery"]

def recentre(ob, max_len=0.8):
    vs = [v.co.copy() for v in ob.data.vertices]
    lo = [min(c[i] for c in vs) for i in range(3)]; hi = [max(c[i] for c in vs) for i in range(3)]
    mid = Vector([(lo[i] + hi[i]) / 2 for i in range(3)])
    k = min(1.0, max_len / max(hi[i] - lo[i] for i in range(3)))
    for v in ob.data.vertices:
        v.co = (v.co - mid) * k
    ob.data.update()
    return k

def mesh_info(ob, x=0.0):
    vs = [ob.matrix_world @ v.co for v in ob.data.vertices]
    bb = [(min(c[i] for c in vs), max(c[i] for c in vs)) for i in range(3)]
    tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    return {"size_xyz": [round(b - a, 4) for a, b in bb], "bbox": [[round(a - (x if i == 0 else 0), 4), round(b - (x if i == 0 else 0), 4)] for i, (a, b) in enumerate(bb)],
            "tris": tris, "bbox_centre": [round((a + b) / 2 - (x if i == 0 else 0), 4) for i, (a, b) in enumerate(bb)],
            "origin": [round(c - (x if i == 0 else 0), 4) for i, c in enumerate(ob.location)],
            "scale": [round(c, 4) for c in ob.scale], "faces": len(ob.data.polygons)}

def build():
    """ICON_KEYS="Icon_Hook,Icon_Jump" ortam degiskeni verilirse NewIcons.blend yine tam kurulur ama yalnizca bu
    anahtarlar disa aktarilir; palet hucresi zaten alinmis oldugu icin palete dokunulmaz."""
    keys = [k.strip() for k in os.environ.get("ICON_KEYS", "").split(",") if k.strip()]
    os.makedirs(OUT_DIR, exist_ok=True)
    L.new_scene()
    if keys:
        assert L.cell_of(C_FAKE) == FREE_CELL, "FakeBox palet hucresi bulunamadi; tam kurulum gerekir"
    else:
        claim_free_cell()
    objs, INFO = [], {}
    for idx, (name, fn) in enumerate(MODELS):
        x = 2.0 * idx
        ob = fn().build("DECO_" + name, loc=(x, 0, 0))
        k = recentre(ob)
        objs.append((ob, x))
        INFO[name] = {"fit_scale": round(k, 4)}
    bpy.context.view_layer.update()
    new = L.finish(OUT_BLEND)
    if keys:
        assert not new, "kismi kurulum palete yeni renk ekledi: %r" % new
    for ob, x in objs:
        if not keys or ob.name[5:] in keys:
            export_one(ob)
            print("[icons] exported", ob.name[5:], flush=True)
    if keys:
        print("[icons] fit", json.dumps({k: v for k, v in INFO.items() if k in keys}), flush=True)
        return
    json.dump({"palette_new_cells": new, "fit": INFO}, open(INFO_PATH + ".build", "w"), indent=1)
    print("[icons] built", json.dumps(new), flush=True)

# ---------------------------------------------------------------- kontrol ve onizleme
def palette_material():
    m = bpy.data.materials.get("M_PalettePreview")
    if m:
        return m
    m = bpy.data.materials.new("M_PalettePreview")
    m.use_nodes = True
    nt = m.node_tree; nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial"); b = nt.nodes.new("ShaderNodeBsdfPrincipled")
    t = nt.nodes.new("ShaderNodeTexImage")
    t.image = bpy.data.images.load(L.PAL_PATH, check_existing=True); t.interpolation = "Closest"
    nt.links.new(t.outputs["Color"], b.inputs["Base Color"]); nt.links.new(b.outputs[0], out.inputs[0])
    b.inputs["Roughness"].default_value = 0.85
    return m

def import_icon(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    meshes = [o for o in new if o.type == "MESH"]
    for o in new:
        if o.type != "MESH":
            bpy.data.objects.remove(o)
    ob = meshes[0]
    bpy.context.view_layer.update()
    me = ob.data
    me.transform(ob.matrix_world); ob.matrix_world = __import__("mathutils").Matrix.Identity(4)
    me.materials.clear(); me.materials.append(palette_material())
    return ob

def uv_check(ob):
    uv = ob.data.uv_layers.active.data
    bad, cells = 0, set()
    for p in ob.data.polygons:
        cs = set()
        for li in p.loop_indices:
            u, v = uv[li].uv
            cx, cy = int(u * 16), int(v * 16)
            fu, fv = u * 16 - cx, v * 16 - cy
            if not (0.0 < fu < 1.0 and 0.0 < fv < 1.0):
                cs.add(None)
            cs.add((cx, cy))
        if len(cs) != 1:
            bad += 1
        cells |= {c for c in cs if c}
    return bad, len(cells)

def setup_render(sc, res=512, transparent=False):
    sc.render.engine = "CYCLES"
    try:
        cp = bpy.context.preferences.addons["cycles"].preferences
        cp.compute_device_type = "OPTIX"; cp.get_devices()
        for d in cp.devices:
            d.use = d.type == "OPTIX"
        sc.cycles.device = "GPU"
    except Exception:
        pass
    sc.cycles.samples = 32; sc.cycles.use_denoising = True
    sc.render.resolution_x = res; sc.render.resolution_y = res
    sc.render.film_transparent = transparent
    sc.view_settings.view_transform = "Standard"
    sc.render.image_settings.file_format = "PNG"; sc.render.image_settings.color_mode = "RGBA"

def add_light(sc):
    ld = bpy.data.lights.new("Sun", "SUN"); ld.energy = 3.2; ld.angle = math.radians(0.5)
    lo = bpy.data.objects.new("Sun", ld); sc.collection.objects.link(lo)
    lo.rotation_euler = (math.radians(38), 0, math.radians(-35))
    w = bpy.data.worlds.new("W"); sc.world = w; w.use_nodes = True
    bg = w.node_tree.nodes["Background"]; bg.inputs[0].default_value = (0.8, 0.82, 0.86, 1); bg.inputs[1].default_value = 0.45

def camera(sc, loc, target, ortho=None, lens=50):
    cd = bpy.data.cameras.new("Cam"); cd.lens = lens
    if ortho:
        cd.type = "ORTHO"; cd.ortho_scale = ortho
    cam = bpy.data.objects.new("Cam", cd); sc.collection.objects.link(cam); sc.camera = cam
    cam.location = loc
    cam.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    return cam

def look(cam, loc, target):
    cam.location = loc
    cam.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()

def render_to(sc, path):
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)

def load_px(path):
    import numpy as np
    img = bpy.data.images.load(path, check_existing=False)
    w, h = img.size
    a = np.empty(w * h * 4, np.float32); img.pixels.foreach_get(a)
    bpy.data.images.remove(img)
    return a.reshape(h, w, 4)

def save_px(a, path):
    h, w, _ = a.shape
    img = bpy.data.images.new("tmp_out", w, h, alpha=True)
    img.pixels.foreach_set(a.ravel()); img.filepath_raw = path; img.file_format = "PNG"; img.save()
    bpy.data.images.remove(img)

def check():
    import numpy as np, tempfile
    tmp = tempfile.mkdtemp()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    build_info = json.load(open(INFO_PATH + ".build")) if os.path.exists(INFO_PATH + ".build") else {}
    INFO = {}
    for name, _ in MODELS:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        sc = bpy.context.scene
        ob = import_icon(os.path.join(OUT_DIR, name + ".fbx"))
        info = mesh_info(ob)
        bad, ncell = uv_check(ob)
        info.update(uv_faces_outside_one_cell=bad, palette_cells_used=ncell,
                    fbx_bytes=os.path.getsize(os.path.join(OUT_DIR, name + ".fbx")),
                    longest_edge=max(info["size_xyz"]))
        INFO[name] = info
        # onizleme: on, 45 derece, arka, kutu icinde
        setup_render(sc, 512); add_light(sc)
        ob.location = (0, 0, 0.9)
        me = bpy.data.meshes.new("Ground"); me.from_pydata([(-6, -6, 0), (6, -6, 0), (6, 6, 0), (-6, 6, 0)], [], [(0, 1, 2, 3)])
        g = bpy.data.objects.new("Ground", me); sc.collection.objects.link(g)
        gm = bpy.data.materials.new("G"); gm.use_nodes = True
        gm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.62, 0.63, 0.65, 1)
        me.materials.append(gm)
        cam = camera(sc, (0, -2.6, 1.25), (0, 0, 0.9), lens=55)
        frames = []
        for tag, yaw in (("front", 0), ("side45", 45), ("back", 180)):
            a = math.radians(yaw)
            look(cam, (2.6 * math.sin(a), -2.6 * math.cos(a), 1.25), (0, 0, 0.9))
            pth = os.path.join(tmp, "%s_%s.png" % (name, tag)); render_to(sc, pth); frames.append(pth)
        box = bpy.data.meshes.new("Box"); bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.4); bm.to_mesh(box); bm.free()
        bo = bpy.data.objects.new("PickupBoxGhost", box); sc.collection.objects.link(bo); bo.location = (0, 0, 0.9)
        bmat = bpy.data.materials.new("BoxGlass"); bmat.use_nodes = True
        nt = bmat.node_tree; nt.nodes.clear()
        o = nt.nodes.new("ShaderNodeOutputMaterial"); mix = nt.nodes.new("ShaderNodeMixShader")
        tr = nt.nodes.new("ShaderNodeBsdfTransparent"); pb = nt.nodes.new("ShaderNodeBsdfPrincipled")
        pb.inputs["Base Color"].default_value = (0.75, 0.85, 1.0, 1); pb.inputs["Roughness"].default_value = 0.3
        mix.inputs[0].default_value = 0.22
        nt.links.new(tr.outputs[0], mix.inputs[1]); nt.links.new(pb.outputs[0], mix.inputs[2]); nt.links.new(mix.outputs[0], o.inputs[0])
        box.materials.append(bmat)
        a = math.radians(30)
        look(cam, (3.6 * math.sin(a), -3.6 * math.cos(a), 1.9), (0, 0, 0.9))
        pth = os.path.join(tmp, "%s_box.png" % name); render_to(sc, pth); frames.append(pth)
        sheet = np.concatenate([load_px(f) for f in frames], 1)
        save_px(sheet, os.path.join(REN, "icon_%s.png" % name))
    INFO["_palette_new_cells"] = build_info.get("palette_new_cells", {})
    INFO["_fit_scale"] = build_info.get("fit", {})
    # ---- 19 simge yan yana: renkli + siluet
    tiles, masks = {}, {}
    for name in OLD + [n for n, _ in MODELS]:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        sc = bpy.context.scene
        setup_render(sc, 192, transparent=True); add_light(sc)
        ob = import_icon(os.path.join(OUT_DIR, name + ".fbx"))
        a, e, dist = math.radians(30), math.radians(10), 6.0
        camera(sc, (dist * math.sin(a) * math.cos(e), -dist * math.cos(a) * math.cos(e), dist * math.sin(e)), (0, 0, 0), ortho=1.0)
        pth = os.path.join(tmp, "all_%s.png" % name); render_to(sc, pth)
        px = load_px(pth)
        tiles[name] = px; masks[name] = px[..., 3] > 0.5
    bg = np.array([0.86, 0.87, 0.89, 1.0], np.float32)
    def comp(px):
        al = px[..., 3:4]
        return np.concatenate([px[..., :3] * al + bg[:3] * (1 - al), np.ones_like(al)], -1)
    def sil(m):
        out = np.ones(m.shape + (4,), np.float32)
        out[m, :3] = 0.08
        return out
    W_ = 192
    rows_old = [comp(tiles[n]) for n in OLD]
    rows_new = [comp(tiles[n]) for n, _ in MODELS] + [np.full((W_, W_, 4), 1.0, np.float32)]
    srow_old = [sil(masks[n]) for n in OLD]
    srow_new = [sil(masks[n]) for n, _ in MODELS] + [np.full((W_, W_, 4), 1.0, np.float32)]
    gap = np.ones((8, W_ * 10, 4), np.float32)
    rows = [np.concatenate(r, 1) for r in (rows_old, rows_new, srow_old, srow_new)]
    img = np.concatenate([rows[3], gap, rows[2], gap * 0.7, rows[1], gap, rows[0]], 0)   # Blender alttan yukari
    save_px(img, os.path.join(REN, "icons_all.png"))
    # siluet benzerligi (IoU): yeni simgelerin her birine en yakin simge
    names = OLD + [n for n, _ in MODELS]
    sim = {}
    for n, _ in MODELS:
        best = None
        for m in names:
            if m == n:
                continue
            a_, b_ = masks[n], masks[m]
            iou = float((a_ & b_).sum() / max(1, (a_ | b_).sum()))
            if best is None or iou > best[1]:
                best = (m, round(iou, 3))
        sim[n] = {"closest": best[0], "silhouette_iou": best[1]}
    INFO["_silhouette_closest"] = sim
    json.dump(INFO, open(INFO_PATH, "w"), indent=1)
    print("[icons] checked", flush=True)

if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if "--check" in argv:
        check()
    else:
        build()
