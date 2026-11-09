# -*- coding: utf-8 -*-
# build_ctf_themes.py - BAYRAK KAPMA: "Orman Kampi" ve "Mars Ussu" temalari (parcalar FBX)
# Calistir: blender -b --factory-startup --python ArtSource/Party/_build/build_ctf_themes.py
#   CTF_ONLY=Key1,Key2  -> yalniz bu parcalar;  CTF_RENDERS=1 -> ArtSource/Renders/bomb_<Key>.png onizlemeleri
#   CTF_EXPORT=Key1,Key2 -> hepsi kurulur (blend ve rapor tam kalir) ama yalniz bu parcalarin FBX'i yazilir
# Cikti:
#   Assets/_Game/Art/Resources/Party/<Anahtar>.fbx
#   ArtSource/Party/CtfThemes.blend
#   ArtSource/Party/_build/ctf_themes_report.json
# Yardimcilar ve palet build_bomb_factory.py'den: renkler sehir paletinin en yakin hucresine oturur, palet degismez.
# Olculer (X, Y, Z) = Unity'de kutunun (x, z, y) boyutu; parca kutusuna birebir oturtulur.
# Saha: 140 (X) x 76 (Y); kirmizi us X=-56, mavi us X=+56; ortada 8x14 siper, dort yan siper, iki rampa.
import bpy, bmesh, math, os, sys, json, random
from mathutils import Vector, noise

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import build_bomb_factory as F  # noqa: E402

A = F.A
b2, cyl, pprism, revolve, beam, octagon = F.b2, F.cyl, F.pprism, F.revolve, F.beam, F.octagon
ext_y, stripes, lattice = F.ext_y, F.stripes, F.lattice
shade = F.shade

K = dict(F.K)
K.update({
    # forest
    "grass": "#579940", "grass_d": "#4A7838", "grass_l": "#6FA84A", "grass_dd": "#3F7A3A", "grass_ll": "#6EAD4D", "grass_m": "#5B9040",
    "dirt": "#8C7F6B", "dirt_d": "#66543D", "dirt_p": "#8A6A44",                                   # Dirt
    "stone": "#8A8A85", "stone_l": "#9E9E98", "stone_d": "#7C7F76",                                 # Stone
    "moss": "#4F7A44", "moss_l": "#6B9E5C",                                                         # Hedge
    "bark": "#6B4A2E", "bark2": "#734C2E", "bark3": "#5E4A36", "bark_h": "#7A5A30", "bark_hd": "#6A4A28",  # WoodPlanks / Hedge bark
    "log_end": "#C48D55", "log_end2": "#B07A45", "log_ring": "#997040",                              # WoodPlanks
    "plank": "#997040", "plank2": "#8A6A2E", "plank3": "#7A5A3C", "plank4": "#B07A45", "plank_d": "#5F3E22",
    "pine": "#2E5C29", "pine_l": "#3A7A3A", "pine_d": "#2F4A2B", "pine_m": "#335C29", "pine_ll": "#4A8442",  # Hedge
    "canvas": "#D8C68A", "canvas_d": "#C8B88C", "canvas_s": "#8A8458", "canvas_w": "#E8E4D4",       # Plastic
    "rope": "#C8B88C", "sheet": "#4E5E48", "dark": "#2A2A2A",
    "flame": "#FF731A", "flame_y": "#FAD940", "ember": "#FF591A", "ash": "#3A3836", "char": "#2A231F",
    "axe": "#8F979F",
    # mars
    "dust": "#C66A3D", "dust_l": "#C46A45", "dust_d": "#9C4F32", "dust_dd": "#4A4034",              # Plaster
    "mrock": "#8D8478", "mrock_d": "#7D746A", "mrock_dd": "#665C52",                               # RockCliff
    "pad": "#B9B8B0", "pad2": "#B0AFA8", "pad_l": "#D0CFC8",                                        # Concrete
    "hz_y": "#F5CC1A", "hz_k": "#1F1F24",
    "metal": "#8F979F", "metal_d": "#5A5F66", "metal_dd": "#4A4E54", "metal_l": "#B6BDC4",          # PaintedMetal
    "light": "#22E6FF", "red_light": "#F23333",
    "hab": "#E6E6EA", "hab2": "#C9CDD2", "win": "#3B4F60",
    "orange": "#D9731A", "orange_d": "#A65C2A", "mwhite": "#E6E6E6",
    "solar": "#172438", "solar_c": "#264CB2",
    "tyre": "#2E2C2A", "tyre_d": "#141417",
})

HZ = (K["hz_y"], K["hz_k"])


def J(seed):
    r = random.Random(seed)
    return lambda a, b: r.uniform(a, b)


def frame(axis):
    d = Vector(axis).normalized()
    ref = Vector((0, 0, 1)) if abs(d.z) < 0.9 else Vector((1, 0, 0))
    u = d.cross(ref).normalized()
    v = d.cross(u).normalized()
    return d, u, v


def cylax(mb, p0, p1, r, n, col, cap0=None, cap1=None, r1=None, rot=0.0, colfn=None):
    """Cylinder/cone along any axis p0 -> p1."""
    p0, p1 = Vector(p0), Vector(p1)
    d, u, v = frame(p1 - p0)
    r1 = r if r1 is None else r1
    ra = [p0 + (u * math.cos(rot + 2 * math.pi * i / n) + v * math.sin(rot + 2 * math.pi * i / n)) * r for i in range(n)]
    rb = [p1 + (u * math.cos(rot + 2 * math.pi * i / n) + v * math.sin(rot + 2 * math.pi * i / n)) * r1 for i in range(n)]
    c = (p0 + p1) / 2
    for i in range(n):
        k = (i + 1) % n
        mb.face([ra[i], ra[k], rb[k], rb[i]], colfn(i) if colfn else col, away=c)
    if cap0:
        mb.face(ra, cap0, hint=-d)
    if cap1 and r1 > 1e-6:
        mb.face(rb, cap1, hint=d)


def log(mb, p0, p1, r, bark, end=None, ring=None, n=8, rot=0.0, barkfn=None, decal=True):
    """A cut log: bark sides, light end faces with a darker growth ring and a pale heart."""
    end = end or K["log_end"]
    ring = ring or K["log_ring"]
    cylax(mb, p0, p1, r, n, bark, cap0=end, cap1=end, rot=rot, colfn=barkfn)
    if not decal:
        return
    p0, p1 = Vector(p0), Vector(p1)
    d, u, v = frame(p1 - p0)
    for p, s in ((p0, -1), (p1, 1)):
        for rr, off, col in ((0.6 * r, 0.008, ring), (0.32 * r, 0.016, end)):
            pts = [p + d * s * off + (u * math.cos(rot + 2 * math.pi * i / n) + v * math.sin(rot + 2 * math.pi * i / n)) * rr
                   for i in range(n)]
            mb.face(pts, col, hint=d * s)


def _tri_overlap(a, b):
    """Projected (XY) overlap area of two triangles (Sutherland-Hodgman), 0 when they only touch."""
    def ccw3(t):
        return t if (t[1][0] - t[0][0]) * (t[2][1] - t[0][1]) - (t[1][1] - t[0][1]) * (t[2][0] - t[0][0]) >= 0 else (t[0], t[2], t[1])
    out = list(ccw3(a))
    cl = ccw3(b)
    for i in range(3):
        p0, p1 = cl[i], cl[(i + 1) % 3]
        ex, ey = p1[0] - p0[0], p1[1] - p0[1]
        inp, out = out, []
        for k in range(len(inp)):
            p, q = inp[k], inp[(k + 1) % len(inp)]
            sp = ex * (p[1] - p0[1]) - ey * (p[0] - p0[0])
            sq = ex * (q[1] - p0[1]) - ey * (q[0] - p0[0])
            if sp >= 0:
                out.append(p)
            if (sp >= 0) != (sq >= 0):
                t = sp / (sp - sq)
                out.append((p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t))
        if len(out) < 3:
            return 0.0
    n = len(out)
    ar = 0.5 * abs(sum(out[i][0] * out[(i + 1) % n][1] - out[(i + 1) % n][0] * out[i][1] for i in range(n)))
    per = sum(math.hypot(out[(i + 1) % n][0] - out[i][0], out[(i + 1) % n][1] - out[i][1]) for i in range(n))
    return ar if per > 1e-12 and 2.0 * ar / per > 2e-4 else 0.0


class Stack:
    """Flat floor layers (patches, paths, decals, stone tops) that never share a plane.
    Each item is registered with its nominal top z and an emit(z) callback. resolve() walks them in nominal order
    (ties in call order, as before) and lifts an item STEP above every earlier item it overlaps in plan that is
    not already STEP below it: what showed on top still shows on top, but no two overlapping tops are within
    the 2 mm the z-fight scan (and the depth buffer) would treat as coplanar."""
    STEP = 0.003

    def __init__(self):
        self.items = []

    def add(self, polys, z, emit=None, fixed=False):
        tris = []
        for p in polys:
            cx = sum(q[0] for q in p) / len(p)
            cy = sum(q[1] for q in p) / len(p)
            for i in range(len(p)):
                a, b = p[i], p[(i + 1) % len(p)]
                tris.append(((cx, cy), (a[0], a[1]), (b[0], b[1])))
        xs = [q[0] for t in tris for q in t]
        ys = [q[1] for t in tris for q in t]
        self.items.append([z, len(self.items), tris, (min(xs), max(xs), min(ys), max(ys)), emit, fixed])

    @staticmethod
    def _hit(A_, B_):
        a, b = A_[3], B_[3]
        if a[1] <= b[0] or b[1] <= a[0] or a[3] <= b[2] or b[3] <= a[2]:
            return False
        for ta in A_[2]:
            for tb in B_[2]:
                if _tri_overlap(ta, tb) > 1e-5:
                    return True
        return False

    def resolve(self):
        done = []
        for it in sorted(self.items, key=lambda q: (q[0], q[1])):
            z = it[0]
            if not it[5]:
                for dz in sorted(d[0] for d in done if d[0] > z - self.STEP - 1e-9 and self._hit(it, d)):
                    if dz > z - self.STEP + 1e-9:
                        z = dz + self.STEP
            it[0] = z
            done.append(it)
            if it[4]:
                it[4](z)
        # every overlapping pair must now be STEP apart
        bad = sum(1 for i in range(len(done)) for k in range(i) if abs(done[i][0] - done[k][0]) < self.STEP - 1e-6
                  and self._hit(done[i], done[k]))
        top = max(d[0] for d in done)
        print("STACK items", len(done), "top z", round(top, 4), "close pairs", bad)
        return top


def strip(mb, P, w, z, col, closed=False, wfn=None, stack=None):
    """Flat band along a polyline (top faces only, a few mm above whatever is under it).
    With a stack every quad is a stack item, so a band crossing another (or itself) is lifted clear of it."""
    if closed:
        P = list(P) + [P[0], P[1]]
    L = A.offset_path(P, w / 2) if not wfn else None
    R = A.offset_path(P, -w / 2) if not wfn else None
    if wfn:
        L, R = [], []
        lo, ro = A.offset_path(P, 1.0), A.offset_path(P, -1.0)
        for i, p in enumerate(P):
            ww = wfn(i) * w / 2
            L.append((p[0] + (lo[i][0] - p[0]) * ww, p[1] + (lo[i][1] - p[1]) * ww))
            R.append((p[0] + (ro[i][0] - p[0]) * ww, p[1] + (ro[i][1] - p[1]) * ww))
    n = len(P) - (1 if not closed else 2)
    for i in range(n):
        c = col(i) if callable(col) else col
        q = [L[i], R[i], R[i + 1], L[i + 1]]

        def emit(zq, q=q, c=c):
            mb.face([(p[0], p[1], zq) for p in q], c, hint=(0, 0, 1))
        if stack is None:
            emit(z)
        else:
            stack.add([q], z, emit)


def slab(mb, pts, t, col, under=None, sides=None):
    """A thin plate: top polygon pts and a copy t below it, with edge faces."""
    P = [Vector(p) for p in pts]
    n = len(P)
    nrm = (P[1] - P[0]).cross(P[2] - P[0]).normalized()
    if nrm.z < 0:
        nrm = -nrm
    Q = [p - nrm * t for p in P]
    c = sum(P, Vector()) / n - nrm * t / 2
    mb.face(P, col, hint=nrm)
    mb.face(Q, under or col, hint=-nrm)
    for i in range(n):
        k = (i + 1) % n
        mb.face([P[i], P[k], Q[k], Q[i]], sides or col, away=c)


def rock(mb, cx, cy, rx, ry, rz, zc, seed, cols, sub=2, p=2.0, amp=0.18, mossy=None, moss_t=0.55, strata=None, freq=1.7):
    """Faceted rock: superellipsoid (p>2 = boxier), inward noise only (stays in its box), flat bottom at z=0."""
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1.0)
    off = Vector((seed * 1.7, seed * 3.1, seed * 0.7))
    pos = {}
    for vt in bm.verts:
        nn = vt.co.normalized()
        q = (abs(nn.x) ** p + abs(nn.y) ** p + abs(nn.z) ** p) ** (1.0 / p)
        s = nn / q
        d = 1.0 - amp * (0.5 + 0.5 * noise.noise(nn * freq + off)) - 0.4 * amp * (0.5 + 0.5 * noise.noise(nn * 4.1 + off * 2))
        pos[vt.index] = Vector((cx + s.x * rx * d, cy + s.y * ry * d, max(0.0, zc + s.z * rz * d)))
    ctr = Vector((cx, cy, max(zc, rz * 0.3)))
    for f in bm.faces:
        pts = [pos[vt.index] for vt in f.verts]
        if all(pt.z < 1e-6 for pt in pts):
            continue
        cen = sum(pts, Vector()) / len(pts)
        nr = (pts[1] - pts[0]).cross(pts[2] - pts[0])
        if nr.length < 1e-9:
            continue
        nr.normalize()
        if nr.dot(cen - ctr) < 0:
            nr = -nr
        m = noise.noise(cen * 0.6 + off)
        if mossy and nr.z > moss_t and m > -0.25:
            col = mossy[0] if m > 0.2 else mossy[1]
        elif strata:
            col = strata[int((cen.z * 1.6 + 0.6 * noise.noise(cen * 0.9 + off) + 10)) % len(strata)]
        else:
            col = cols[int((noise.noise(cen * 1.3 + off) + 1.0) * 2.2) % len(cols)]
        mb.face(pts, col, away=ctr)
    bm.free()


def wiggle(x0, x1, step, yfn):
    n = max(2, int(abs(x1 - x0) / step))
    return [(x0 + (x1 - x0) * k / n, yfn(x0 + (x1 - x0) * k / n)) for k in range(n + 1)]


def ellipse(cx, cy, rx, ry, n, a0=0.0, a1=2 * math.pi, closed=True):
    m = n if closed else n + 1
    return [(cx + rx * math.cos(a0 + (a1 - a0) * k / n), cy + ry * math.sin(a0 + (a1 - a0) * k / n)) for k in range(m)]


# ====================================================================== ORMAN KAMPI
def stack_prism(st, mb, pts, z, col, z0=0.95):
    """A flat patch (prism from the ground top z0, no bottom) whose top height the stack decides."""
    st.add([pts], z, lambda zq: pprism(mb, pts, z0, zq, col, bottom=False))


def stack_stone(st, mb, x, y, top, rs, r1, n, col, topcol=None, rot=0.0, z0=0.95):
    """A stone stub standing on the ground: no hidden bottom face, its top joins the stack."""
    pts = [(x + r1 * math.cos(rot + 2 * math.pi * i / n), y + r1 * math.sin(rot + 2 * math.pi * i / n)) for i in range(n)]
    st.add([pts], top, lambda zq: cyl(mb, x, y, z0, zq, rs, r1, n, col, top=topcol, rot=rot, bottom=False))


def forest_floor(mb):
    # 140 x 76 x 1: cimen; uslerden ortaya ve siperlerin cevresine toprak yollar, uslerde tas halkali toprak acikliklar
    j = J(101)
    b2(mb, -70, 70, -38, 38, 0, 0.95, K["dirt_d"], top=K["grass"])
    st = Stack()
    st.add([[(-70, -38), (70, -38), (70, 38), (-70, 38)]], 0.95, fixed=True)   # the ground top itself
    # grass patches: lighter, darker, varied
    gcols = [K["grass_d"], K["grass_l"], K["grass_dd"], K["grass_ll"], K["grass_m"]]
    lvl = [0]

    def zz(base, step=0.00015):
        lvl[0] += 1
        return base + step * (lvl[0] % 30)
    for k in range(46):
        x, y = j(-68, 68), j(-36, 36)
        r = j(2.0, 6.5)
        pts = [(x + r * j(0.7, 1.15) * math.cos(a), y + r * j(0.6, 1.0) * math.sin(a)) for a in [2 * math.pi * i / 9 for i in range(9)]]
        e = 0.2 + 0.003 * k   # clamped edges of different patches never share a plane
        pts = [(min(70 - e, max(e - 70, px)), min(38 - e, max(e - 38, py))) for px, py in pts]
        stack_prism(st, mb, pts, zz(0.951), gcols[k % len(gcols)])
    # worn dirt paths: base to base through the middle, a ring round the middle cover, two outer loops
    main_l = wiggle(-50, -11.5, 2.5, lambda x: 1.2 * math.sin(x * 0.13) + 0.6 * math.sin(x * 0.31 + 1))
    main_r = wiggle(11.5, 50, 2.5, lambda x: 1.2 * math.sin(x * 0.15 + 2) + 0.6 * math.sin(x * 0.27))
    ring = ellipse(0, 0, 10.5, 12.0, 36)

    def outer(s):
        P = []
        for k in range(41):
            t = k / 40
            x = -50 + 100 * t
            y = s * (4 + 20 * math.sin(math.pi * t) ** 0.7) + 0.8 * math.sin(x * 0.2)
            P.append((x, y))
        return P
    paths = [(main_l, 4.4, False), (main_r, 4.4, False), (ring, 3.6, True), (outer(1), 3.2, False), (outer(-1), 3.2, False)]
    for P, w, cl in paths:
        strip(mb, P, w, zz(0.958), K["dirt_d"], closed=cl, wfn=lambda i: 1.0 + 0.12 * math.sin(i * 1.7), stack=st)
    for P, w, cl in paths:
        strip(mb, P, w * 0.62, zz(0.963), K["dirt"], closed=cl, wfn=lambda i: 1.0 + 0.18 * math.sin(i * 2.3 + 1), stack=st)
    # tufts of grass growing in the middle of the paths
    for P, w, cl in paths[:2]:
        for i in range(0, len(P) - 1, 3):
            x, y = P[i]
            pts = octagon(x + j(-0.3, 0.3), y + j(-0.3, 0.3), j(0.25, 0.45), 6, j(0, 1))
            stack_prism(st, mb, pts, zz(0.967), K["grass_d"], z0=0.963)
    # base clearings: packed dirt ring, stone ring
    for s in (-1, 1):
        cx = s * 56
        stack_prism(st, mb, octagon(cx, 0, 7.8, 28), zz(0.969), K["dirt_d"])
        stack_prism(st, mb, octagon(cx, 0, 7.0, 28), zz(0.972), K["dirt_p"])
        stack_prism(st, mb, octagon(cx, 0, 3.0, 20, 0.2), zz(0.975), K["dirt"])
        for k in range(22):
            a = 2 * math.pi * k / 22 + j(-0.05, 0.05)
            r = 7.35 + j(-0.15, 0.15)
            rs = j(0.42, 0.62)
            top = 1.0 if k == 0 else j(0.985, 1.0)
            col = [K["stone"], K["stone_l"], K["stone_d"], K["rock1"]][k % 4]
            stack_stone(st, mb, cx + r * math.cos(a), r * math.sin(a), top, rs, rs * 0.68, 6, col, topcol=shade(col, 1.08), rot=j(0, 1))
    # scattered stones and flower specks
    for _ in range(36):
        x, y = j(-68, 68), j(-36, 36)
        if abs(abs(x) - 56) < 9 and abs(y) < 9:
            continue
        rs = j(0.25, 0.7)
        top = j(0.97, 0.995)
        col = [K["stone"], K["stone_d"], K["rock2"]][int(j(0, 2.99))]
        stack_stone(st, mb, x, y, top, rs, rs * 0.6, 5, col, rot=j(0, 1))
    for _ in range(30):
        x, y = j(-68, 68), j(-36, 36)
        col = [K["flame_y"], K["canvas_w"], "#F0B8C0"][int(j(0, 2.99))]
        for _k in range(4):
            stack_prism(st, mb, octagon(x + j(-0.8, 0.8), y + j(-0.8, 0.8), 0.09, 5), zz(0.966), col)
    st.resolve()


def forest_wall(mb):
    # 1 x 10 x 3: sivri uclu dikey kutuklerden cit; iki kat yatay kusak, toprak set; Y boyunca uc uca dizilir
    j = J(111)
    prof = [(-0.5, 0.0), (0.5, 0.0), (0.36, 0.3), (-0.36, 0.3)]
    ext_y(mb, prof, [-5.0, 5.0], lambda e, s: K["grass_d"] if e == 2 else K["dirt_d"], cap0=K["dirt_d"], cap1=K["dirt_d"])
    n = 22
    pitch = 10.0 / n
    r = 0.215
    barks = [K["bark"], K["bark2"], K["bark_h"], K["bark_hd"]]
    for i in range(n):
        y = -5 + pitch * (i + 0.5)
        h = 2.72 if i in (5, 16) else 2.42 + j(0.0, 0.26)
        x = j(-0.03, 0.03)
        col = barks[i % 4]
        rr = r * j(0.92, 1.0)
        cyl(mb, x, y, 0.0, h, rr, rr * 0.96, 7, col, rot=j(0, 1), bottom=False)   # foot hidden in the berm
        cyl(mb, x, y, h, h + 0.28, rr * 0.96, 0.0, 7, K["log_end2"] if i % 2 else K["log_end"], rot=j(0, 1))
    for z in (0.95, 2.05):
        for s in (-1, 1):
            log(mb, (s * 0.3, -5.0, z), (s * 0.3, 5.0, z), 0.1, K["bark"], n=6, decal=False)
            for y in (-3.6, -1.2, 1.2, 3.6):  # rope lashings
                b2(mb, s * 0.3 - 0.115, s * 0.3 + 0.115, y - 0.06, y + 0.06, z - 0.115, z + 0.115, K["rope"])


def forest_middle(mb):
    # 8 x 14 x 3: yosunlu buyuk kaya kumesi, ustunden caprazlama devrik kutuk
    rc = [K["rock1"], K["rock2"], K["rock3"], K["rock1"], K["stone_d"]]
    mossy = (K["moss"], K["moss_l"])
    rock(mb, 0.0, 0.0, 4.25, 7.35, 1.9, -0.3, 3, rc, sub=3, p=4.0, amp=0.1, mossy=mossy, moss_t=0.7)   # low base shelf
    rock(mb, -1.1, -3.3, 2.9, 3.6, 3.2, -0.2, 5, rc, sub=2, p=2.8, amp=0.2, mossy=mossy)
    rock(mb, 1.3, 2.2, 2.8, 4.2, 2.9, -0.2, 7, rc, sub=2, p=2.8, amp=0.2, mossy=mossy)
    rock(mb, -1.7, 4.6, 2.3, 2.5, 2.3, -0.1, 9, rc, sub=2, p=2.6, amp=0.2, mossy=mossy)
    rock(mb, 2.0, -4.9, 2.0, 2.2, 2.1, -0.1, 13, rc, sub=2, p=2.6, amp=0.2, mossy=mossy)
    # fallen log across the top
    barkfn = lambda i: [K["bark"], K["bark2"], K["moss"], K["bark_h"], K["bark"], K["bark3"], K["moss_l"], K["bark2"]][i % 8]
    log(mb, (-3.45, -2.1, 2.15), (3.45, 1.5, 2.45), 0.46, K["bark"], n=8, barkfn=barkfn)
    log(mb, (1.2, 0.3, 2.5), (1.7, 0.9, 2.95), 0.12, K["bark2"], n=6)          # broken branch stub
    # fern tufts at the foot
    j = J(17)
    for (x, y) in ((3.0, 2.5), (-3.0, 0.5), (2.9, -2.0), (0.5, 5.8), (-1.0, -5.9), (2.7, 5.0)):
        for k in range(5):
            a = 2 * math.pi * k / 5 + j(0, 1)
            L = j(0.6, 0.9)
            tip = (x + L * math.cos(a), y + L * math.sin(a), j(0.35, 0.6))
            w = 0.16
            mb.face([(x - w * math.sin(a), y + w * math.cos(a), 0.05), (x + w * math.sin(a), y - w * math.cos(a), 0.05), tip],
                    K["grass_dd"] if k % 2 else K["grass_d"], hint=(0, 0, 1))


def forest_flank_long(mb):
    # 14 x 4 x 3: X boyunca yatan kesilmis kutuk yigini; uclarda yil halkalari, kazik destekler, alt kizaklar
    j = J(121)
    for x in (-4.6, 0.0, 4.6):
        b2(mb, x - 0.2, x + 0.2, -1.85, 1.85, 0.0, 0.18, K["plank_d"], top=K["bark3"])
    pitch, r0 = 0.95, 0.47
    rows = [(4, 0.18 + r0), (3, 0.18 + r0 + 0.823), (4, 0.18 + r0 + 1.646)]
    barks = [K["bark"], K["bark2"], K["bark3"], K["bark_hd"]]
    ends = [K["log_end"], K["log_end2"]]
    k = 0
    for ri, (cnt, z) in enumerate(rows):
        for i in range(cnt):
            y = (i - (cnt - 1) / 2) * pitch
            r = r0 * j(0.9, 1.0)
            x0 = -7.0 if (ri == 0 and i == 1) else -7.0 + j(0.0, 0.45)
            x1 = 7.0 if (ri == 0 and i == 2) else 7.0 - j(0.0, 0.45)
            log(mb, (x0, y, z), (x1, y, z), r, barks[k % 4], end=ends[k % 2], n=10, rot=j(0, 1))
            k += 1
    for x in (-5.4, 0.3, 5.2):  # stakes on both long sides, pointed
        for s in (-1, 1):
            y = s * 1.93
            b2(mb, x - 0.08, x + 0.08, y - 0.07, y + 0.07, 0.0, 2.8, K["bark_h"])
            mb_tip = [(x - 0.08, y - 0.07, 2.8), (x + 0.08, y - 0.07, 2.8), (x + 0.08, y + 0.07, 2.8), (x - 0.08, y + 0.07, 2.8)]
            for q in range(4):
                mb.face([mb_tip[q], mb_tip[(q + 1) % 4], (x, y, 3.0)], K["log_end2"], away=(x, y, 2.85))
    # a rope tied round the middle
    for x in (-2.6, 2.9):
        b2(mb, x - 0.06, x + 0.06, -1.96, 1.96, 0.18, 2.78, K["rope"], skip=("-z",))


def forest_flank_short(mb):
    # 4 x 10 x 3: Y boyunca odun istifi (uclari disa bakan yarma odunlar), egik tahta sacak, kutukte balta
    j = J(131)
    y0, y1 = -4.86, 2.3
    r = 0.3
    pitch = 0.6
    rowz = 0.16 + r
    ends = [K["log_end"], K["log_end2"]]
    barks = [K["bark"], K["bark2"], K["bark_h"], K["bark3"]]
    b2(mb, -1.75, 1.75, y0, y1, 0.0, 0.16, K["plank_d"], top=K["bark3"])
    k = 0
    for row in range(5):
        z = rowz + row * 0.52
        offs = 0.0 if row % 2 == 0 else pitch / 2
        y = y0 + r + offs
        while y + r <= y1 + 1e-6:
            xs = j(-0.12, 0.12)
            log(mb, (-1.72 + xs, y, z), (1.72 + xs, y, z), r * j(0.9, 1.0), barks[k % 4], end=ends[k % 2], n=6, rot=j(0, 1))
            y += pitch
            k += 1
    for (x, y) in ((-1.85, y0 - 0.04), (1.85, y0 - 0.04), (-1.85, y1 + 0.04), (1.85, y1 + 0.04)):  # 1 cm inside the roof ends
        b2(mb, x - 0.08, x + 0.08, y - 0.08, y + 0.08, 0.0, 2.85 if x < 0 else 2.98, K["bark_h"])
    # lean-to plank roof (high on +X)
    n = 13
    for i in range(n):
        ya = y0 - 0.15 + (y1 - y0 + 0.3) * i / n + 0.02
        yb = y0 - 0.15 + (y1 - y0 + 0.3) * (i + 1) / n - 0.02
        zl = 2.86 + (0.01 if i % 2 else 0.0)
        slab(mb, [(-2.0, ya, zl), (2.0, ya, zl + 0.13), (2.0, yb, zl + 0.13), (-2.0, yb, zl)], 0.06,
             [K["plank"], K["plank2"], K["plank3"]][i % 3], under=K["plank_d"])
    # stump with an axe in it
    sx, sy = 0.3, 4.35
    cyl(mb, sx, sy, 0.0, 0.8, 0.62, 0.55, 9, K["bark"], top=K["log_end"])
    for rr, z, col in ((0.38, 0.808, K["log_ring"]), (0.18, 0.816, K["log_end"])):
        cyl(mb, sx, sy, 0.8, z, rr, rr, 9, col, bottom=False)
    for a in (0.3, 1.9, 3.6, 5.0):  # roots
        mb.face([(sx + 0.5 * math.cos(a - 0.3), sy + 0.5 * math.sin(a - 0.3), 0.0), (sx + 0.85 * math.cos(a), sy + 0.85 * math.sin(a), 0.0),
                 (sx + 0.5 * math.cos(a), sy + 0.5 * math.sin(a), 0.35)], K["bark2"], away=(sx, sy, 0.2))
        mb.face([(sx + 0.5 * math.cos(a + 0.3), sy + 0.5 * math.sin(a + 0.3), 0.0), (sx + 0.85 * math.cos(a), sy + 0.85 * math.sin(a), 0.0),
                 (sx + 0.5 * math.cos(a), sy + 0.5 * math.sin(a), 0.35)], K["bark2"], away=(sx, sy, 0.2))
    beam(mb, (sx - 0.05, sy, 0.62), (sx - 0.05, sy, 0.98), 0.36, K["axe"], h=0.06)      # blade, half buried
    beam(mb, (sx - 0.05, sy - 0.2, 0.96), (sx - 0.05, sy + 0.12, 1.0), 0.12, K["metal_d"], h=0.1)  # head back
    beam(mb, (sx - 0.05, sy - 0.02, 0.97), (sx + 0.75, sy - 0.02, 1.65), 0.07, K["log_end"])        # handle
    # split pieces lying about and a loose log out to the end
    for (x, y, a) in ((-1.0, 3.6, 0.4), (1.3, 3.3, 2.0), (-1.2, 4.6, 1.2)):
        L = 0.45
        log(mb, (x - L * math.cos(a), y - L * math.sin(a), 0.16), (x + L * math.cos(a), y + L * math.sin(a), 0.16), 0.16, K["bark2"],
            n=5, rot=0.3)
    log(mb, (-1.4, 2.65, 0.26), (-1.4, 4.97, 0.26), 0.26, K["bark"], n=8)


def forest_ramp(mb):
    # 10 x 8 x 0.5: iki kirisin ustunde X'e dik (Y boyunca) kalin tahtalar; ust yuz duz
    j = J(141)
    for y in (-2.9, 0.0, 2.9):  # joists run between the end cleats (their ends would share the cleats' faces)
        b2(mb, -4.9, 4.9, y - 0.28, y + 0.28, 0.0, 0.26, K["bark"], top=K["bark3"], skip=("-x", "+x"))
    n = 20
    for i in range(n):
        x0 = -5 + 10 * i / n + 0.012
        x1 = -5 + 10 * (i + 1) / n - 0.012
        ya = -4.0 + (0.0 if i % 5 == 0 else j(0.0, 0.08))
        yb = 4.0 - (0.0 if i % 5 == 2 else j(0.0, 0.08))
        col = [K["plank"], K["plank2"], K["plank3"], K["plank4"]][int(j(0, 3.99))]
        b2(mb, x0, x1, ya, yb, 0.26, 0.497, K["plank_d"], top=col, skip=("-z",))
        for y in (-2.9, 0.0, 2.9):  # nail heads, 3 mm proud of the planks (the ramp's top stays at 0.5)
            for dx in (0.12, 0.36):
                b2(mb, x0 + dx - 0.025, x0 + dx + 0.025, y - 0.025, y + 0.025, 0.49, 0.5, K["metal_dd"], skip=("-z",))
    for x in (-4.95, 4.95):  # end cleats (front lips), flush with the top
        b2(mb, x - 0.05, x + 0.05, -3.9, 3.9, 0.0, 0.26, K["plank_d"])


def forest_tree(mb):
    # 6 x 6 x 11: uzun koknar; kabuk govde, kok cikintilari, bes kat dişli iğne yaprak konisi
    j = J(151)
    cyl(mb, 0, 0, 0.0, 3.6, 0.42, 0.3, 8, K["bark_hd"], top=K["bark_h"])
    for a in [2 * math.pi * k / 5 + 0.3 for k in range(5)]:
        mb.face([(0.35 * math.cos(a - 0.35), 0.35 * math.sin(a - 0.35), 0.0), (0.85 * math.cos(a), 0.85 * math.sin(a), 0.0),
                 (0.33 * math.cos(a), 0.33 * math.sin(a), 0.6)], K["bark_h"], away=(0, 0, 0.3))
        mb.face([(0.35 * math.cos(a + 0.35), 0.35 * math.sin(a + 0.35), 0.0), (0.85 * math.cos(a), 0.85 * math.sin(a), 0.0),
                 (0.33 * math.cos(a), 0.33 * math.sin(a), 0.6)], K["bark_hd"], away=(0, 0, 0.3))
    tiers = [(2.2, 3.08, 5.4), (3.9, 2.55, 6.9), (5.5, 2.05, 8.3), (7.0, 1.5, 9.7), (8.4, 0.95, 11.0)]
    pal = [(K["pine"], K["pine_d"]), (K["pine_l"], K["pine"]), (K["pine"], K["pine_m"]), (K["pine_l"], K["pine"]), (K["pine_ll"], K["pine_l"])]
    for t, (z0, r, z1) in enumerate(tiers):
        m = 9
        rot = t * 0.55
        ring = []
        for i in range(2 * m):
            a = rot + math.pi * i / m
            if i % 2 == 0:
                rr = r if i == 0 else r * j(0.95, 1.0)
                ring.append(Vector((rr * math.cos(a), rr * math.sin(a), z0 - 0.25)))
            else:
                ring.append(Vector((0.78 * r * math.cos(a), 0.78 * r * math.sin(a), z0 + 0.2)))
        apex = Vector((0, 0, z1))
        c = Vector((0, 0, z0 + (z1 - z0) * 0.25))
        lite, dk = pal[t]
        for i in range(2 * m):
            k = (i + 1) % (2 * m)
            mb.face([ring[i], ring[k], apex], lite if i % 2 == 0 else dk, away=c)
        under = Vector((0, 0, z0 + 0.7))
        for i in range(2 * m):
            k = (i + 1) % (2 * m)
            mb.face([ring[i], ring[k], under], K["pine_d"], hint=(0, 0, -1))


def forest_tent(mb):
    # 4 x 4 x 3: notr kanvas sirt cadiri; cizgili kapi kanadi, gergi iplerleri ve kaziklar, direkler
    b2(mb, -1.75, 1.75, -1.75, 1.75, 0.0, 0.02, K["sheet"])
    W, L, H, E = 1.55, 1.5, 2.55, 0.35   # half width, half length, ridge, eave wall
    ov = 0.16                            # roof overhang past the end walls
    # low side walls
    for s in (-1, 1):
        mb.face([(s * W, -L, 0.02), (s * W, L, 0.02), (s * W, L, E), (s * W, -L, E)], K["canvas_d"], hint=(s, 0, 0))
    # roof slopes as thin slabs, overhanging the ends
    for s in (-1, 1):
        yo = L + ov + (0.005 if s > 0 else 0.0)   # the two slabs overlap under the ridge: keep their end faces apart
        slab(mb, [(s * (W + 0.05), -yo, E - 0.03), (0.0, -yo, H), (0.0, yo, H), (s * (W + 0.05), yo, E - 0.03)], 0.04,
             K["canvas"], under=K["canvas_d"])
    # seams on the roof: darker strips down each slope
    for s in (-1, 1):
        for y in (-0.75, 0.0, 0.75):
            p0 = Vector((s * (W + 0.05), y, E - 0.03))
            p1 = Vector((0.0, y, H))
            nrm = Vector((s * (H - E), 0, W)).normalized() * 0.006
            mb.face([p0 + nrm + Vector((0, -0.04, 0)), p1 + nrm + Vector((0, -0.04, 0)), p1 + nrm + Vector((0, 0.04, 0)),
                     p0 + nrm + Vector((0, 0.04, 0))], K["canvas_d"], hint=(s * (H - E), 0, W))
    # end walls
    for y, s in ((-L, -1), (L, 1)):
        mb.face([(-W, y, 0.02), (W, y, 0.02), (W, y, E), (0, y, H - 0.02), (-W, y, E)], K["canvas"], hint=(0, s, 0))
    # door on -Y: dark opening, the right half closed by a striped flap, the left half rolled up
    yd = -L - 0.01
    mb.face([(-0.75, yd, 0.02), (0.75, yd, 0.02), (0.0, yd, 2.15)], K["dark"], hint=(0, -1, 0))
    tri = [(0.0, 0.02), (0.75, 0.02), (0.0, 2.15)]
    nb = 6
    for b in range(nb):
        u0, u1 = 0.75 * b / nb, 0.75 * (b + 1) / nb
        poly = A.clip_poly(tri, 0, u0, True)
        if len(poly) >= 3:
            poly = A.clip_poly(poly, 0, u1, False)
        if len(poly) >= 3:
            mb.face([(p[0], yd - 0.01, p[1]) for p in poly], K["canvas_s"] if b % 2 == 0 else K["canvas_w"], hint=(0, -1, 0))
    log(mb, (-0.78, yd - 0.05, 0.12), (-0.08, yd - 0.05, 2.05), 0.08, K["canvas_s"], end=K["canvas_w"], ring=K["canvas_s"], n=6)
    for t in (0.35, 0.7):  # ties
        x = -0.78 + 0.7 * t
        z = 0.12 + 1.93 * t
        b2(mb, x - 0.1, x + 0.1, yd - 0.14, yd - 0.12, z - 0.03, z + 0.03, K["rope"])
    # poles with finials and a ridge cap
    for y in (-L - ov - 0.04, L + ov + 0.04):
        b2(mb, -0.04, 0.04, y - 0.04, y + 0.04, 0.0, 2.85, K["bark"], skip=("-z",))
        cyl(mb, 0, y, 2.85, 3.0, 0.07, 0.0, 6, K["log_end"])
    b2(mb, -0.05, 0.05, -L - ov - 0.01, L + ov + 0.01, H - 0.01, H + 0.05, K["canvas_d"])
    # guy ropes and pegs
    ropes = [((0, -L - ov - 0.04, 2.75), (0, -2.0, 0.0)), ((0, L + ov + 0.04, 2.75), (0, 2.0, 0.0))]
    for sx in (-1, 1):
        for y in (-1.2, 0.0, 1.2):
            ropes.append(((sx * (W + 0.05), y, E - 0.03), (sx * 2.0, y * 1.25, 0.0)))
    for p0, p1 in ropes:
        pp = (p1[0] * 0.97, p1[1] * 0.97, 0.12)
        beam(mb, p0, pp, 0.025, K["rope"])
        b2(mb, pp[0] - 0.035, pp[0] + 0.035, pp[1] - 0.035, pp[1] + 0.035, 0.0, 0.16, K["bark"], top=K["log_end"], skip=("-z",))
    b2(mb, -2.0, -1.95, -0.03, 0.03, 0.0, 0.05, K["bark"], skip=("-z",))
    b2(mb, 1.95, 2.0, -0.03, 0.03, 0.0, 0.05, K["bark"], skip=("-z",))


def forest_campfire(mb):
    # 2 x 2 x 1.2: tas halka, kul yatagi, capraz kutukler ve dal cadiri, alevler
    j = J(161)
    pprism(mb, octagon(0, 0, 0.66, 12), 0.0, 0.04, K["ash"], bottom=False)
    for k in range(12):
        a = 2 * math.pi * k / 12 + (j(-0.06, 0.06) if k % 3 else 0.0)
        r = 0.82
        rs = 0.18 if k % 3 == 0 else j(0.15, 0.18)
        col = [K["stone"], K["stone_l"], K["stone_d"], K["rock1"]][k % 4]
        cyl(mb, r * math.cos(a), r * math.sin(a), 0.0, j(0.2, 0.3), rs, rs * 0.65, 6, col, top=shade(col, 1.1), rot=j(0, 1))
    # two crossed logs, charred ends
    for a, z in ((0.5, 0.12), (0.5 + math.pi / 2, 0.24)):
        c, s = math.cos(a) * 0.62, math.sin(a) * 0.62
        log(mb, (-c, -s, z), (c, s, z), 0.08, K["bark"], end=K["char"], ring=K["log_end2"], n=6)
    # teepee sticks
    for k in range(4):
        a = 2 * math.pi * k / 4 + 0.3
        beam(mb, (0.5 * math.cos(a), 0.5 * math.sin(a), 0.05), (0.05 * math.cos(a), 0.05 * math.sin(a), 0.62), 0.07, K["bark2"])
    # embers
    for k in range(7):
        a = j(0, 2 * math.pi)
        r = j(0.12, 0.45)
        cyl(mb, r * math.cos(a), r * math.sin(a), 0.04, 0.08, 0.06, 0.04, 5, K["ember"], bottom=False)
    # flame: a faceted twisting tongue, with smaller tongues round it
    cylax(mb, (0, 0, 0.1), (0.04, 0.03, 1.2), 0.34, 7, K["flame"], r1=0.0, colfn=lambda i: K["flame"] if i % 2 else K["flame_y"])
    for k in range(4):
        a = 2 * math.pi * k / 4 + 0.8
        x, y = 0.2 * math.cos(a), 0.2 * math.sin(a)
        cylax(mb, (x, y, 0.1), (x * 1.6, y * 1.6, j(0.6, 0.85)), 0.15, 5, K["flame_y"] if k % 2 else K["flame"], r1=0.0, rot=a)


# ====================================================================== MARS USSU
def mars_floor(mb):
    # 140 x 76 x 1: pas kizili toz ve kaya; kucuk kraterler (hafif kabarik kenarli), gezgin izleri, uslerde yuvarlak inis pistleri
    j = J(201)
    b2(mb, -70, 70, -38, 38, 0, 0.95, K["dust_d"], top=K["dust"])
    st = Stack()
    st.add([[(-70, -38), (70, -38), (70, 38), (-70, 38)]], 0.95, fixed=True)   # the ground top itself
    lvl = [0]

    def zz(base, step=0.00015):
        lvl[0] += 1
        return base + step * (lvl[0] % 30)
    dcols = [K["dust_l"], K["dust_d"], K["dust_l"], K["dust_l"]]
    for k in range(44):
        x, y = j(-68, 68), j(-36, 36)
        r = j(2.0, 7.0)
        pts = [(x + r * j(0.7, 1.15) * math.cos(a), y + r * j(0.55, 1.0) * math.sin(a)) for a in [2 * math.pi * i / 9 for i in range(9)]]
        e = 0.2 + 0.003 * k   # clamped edges of different patches never share a plane
        pts = [(min(70 - e, max(e - 70, px)), min(38 - e, max(e - 38, py))) for px, py in pts]
        stack_prism(st, mb, pts, zz(0.951), dcols[k % 4])
    # rover tracks: twin dashed ruts
    tracks = [wiggle(-52, 52, 0.9, lambda x: 15 + 6 * math.sin(x / 18)),
              wiggle(-52, 52, 0.9, lambda x: -13 + 5 * math.sin(x / 15 + 1)),
              ellipse(0, 0, 17, 12.5, 120, 0.3, 2 * math.pi - 0.6, closed=False)]
    for P in tracks:
        for side in (-0.95, 0.95):
            Q = A.offset_path(P, side)
            strip(mb, Q, 0.42, zz(0.958), lambda i: K["dust_d"] if i % 2 == 0 else K["dust_dd"], stack=st)
    # craters: a dark bowl inside a raised rim
    placed = []
    for _ in range(80):
        if len(placed) >= 11:
            break
        x, y = j(-62, 62), j(-32, 32)
        R = j(2.0, 4.5)
        if abs(abs(x) - 56) < R + 9 or (abs(x) < R + 6 and abs(y) < R + 9) or abs(abs(y) - 38) < R + 1.5:
            continue
        if any(math.hypot(x - px, y - py) < R + pr + 3 for px, py, pr in placed):
            continue
        placed.append((x, y, R))

        def bowl(zq, x=x, y=y, R=R):
            # the rim's inner slope ends on the bowl's edge, wherever the stack put the bowl
            revolve(mb, [(R + 1.2, 0.95), (R + 0.25, 0.988), (R - 0.15, 0.988), (R - 0.7, zq)], 16,
                    [K["dust_l"], K["dust_l"], K["dust_d"]], cx=x, cy=y)
            pprism(mb, octagon(x, y, R - 0.7, 16), 0.95, zq, K["dust_d"], bottom=False)
        st.add([octagon(x, y, R - 0.7, 16)], zz(0.9545, 0.00002), bowl)
        st.add([octagon(x, y, R + 0.25, 16)], 0.988, fixed=True)               # the rim's flat crest
        stack_prism(st, mb, octagon(x, y, (R - 0.7) * 0.45, 9, j(0, 1)), 0.9562, K["dust_dd"])
    # rock patches and scattered stones
    for _ in range(26):
        x, y = j(-66, 66), j(-34, 34)
        if abs(abs(x) - 56) < 9 and abs(y) < 9:
            continue
        if any(math.hypot(x - px, y - py) < pr + 1.5 for px, py, pr in placed):
            continue
        r = j(1.0, 3.0)
        pts = [(x + r * j(0.6, 1.1) * math.cos(a), y + r * j(0.6, 1.1) * math.sin(a)) for a in [2 * math.pi * i / 7 for i in range(7)]]
        inner = [(x + (px - x) * 0.7, y + (py - y) * 0.7) for px, py in pts]
        stack_prism(st, mb, pts, zz(0.962), K["mrock_d"])
        stack_prism(st, mb, inner, j(0.97, 0.985), K["mrock"])
    for _ in range(60):
        x, y = j(-68, 68), j(-36, 36)
        if abs(abs(x) - 56) < 8 and abs(y) < 8:
            continue
        rs = j(0.2, 0.6)
        top = j(0.97, 0.995)
        col = [K["mrock"], K["mrock_d"], K["dust_d"]][int(j(0, 2.99))]
        stack_stone(st, mb, x, y, top, rs, rs * 0.55, 5, col, rot=j(0, 1))
    # landing pads at the bases
    for s in (-1, 1):
        cx = s * 56
        revolve(mb, [(7.4, 0.95), (7.0, 0.985), (6.9, 0.985)], 32, [K["pad2"], K["pad"]], cx=cx)
        st.add([octagon(cx, 0, 7.0, 32)], 0.985, fixed=True)                   # the pad's flat lip
        for q in range(8):  # concrete panels, two tones
            t0, t1 = 2 * math.pi * q / 8, 2 * math.pi * (q + 1) / 8
            pts = [(cx, 0)] + [(cx + 6.9 * math.cos(t0 + (t1 - t0) * m / 4), 6.9 * math.sin(t0 + (t1 - t0) * m / 4)) for m in range(5)]
            pprism(mb, pts, 0.95, 0.985, K["pad"] if q % 2 == 0 else K["pad2"], bottom=False)
        for q in range(24):  # hazard ring
            t0, t1 = 2 * math.pi * q / 24, 2 * math.pi * (q + 1) / 24
            ro, ri = 6.3, 5.5
            pts = [(cx + ri * math.cos(t0), ri * math.sin(t0)), (cx + ro * math.cos(t0), ro * math.sin(t0)),
                   (cx + ro * math.cos(t1), ro * math.sin(t1)), (cx + ri * math.cos(t1), ri * math.sin(t1))]
            mb.face([(p[0], p[1], 0.989) for p in pts], HZ[q % 2], hint=(0, 0, 1))
        for q in range(20):  # inner marking ring
            t0, t1 = 2 * math.pi * q / 20, 2 * math.pi * (q + 1) / 20
            ro, ri = 3.0, 2.6
            pts = [(cx + ri * math.cos(t0), ri * math.sin(t0)), (cx + ro * math.cos(t0), ro * math.sin(t0)),
                   (cx + ro * math.cos(t1), ro * math.sin(t1)), (cx + ri * math.cos(t1), ri * math.sin(t1))]
            mb.face([(p[0], p[1], 0.989) for p in pts], K["hz_k"], hint=(0, 0, 1))
        mb.face([(cx + 2.0 * math.cos(2 * math.pi * q / 16), 2.0 * math.sin(2 * math.pi * q / 16), 0.989) for q in range(16)],
                K["pad_l"], hint=(0, 0, 1))
        st.add([octagon(cx, 0, 6.3, 24)], 0.989, fixed=True)                   # pad markings (4 mm above the panels)
        for q in range(8):  # rim lights
            a = 2 * math.pi * q / 8 + math.pi / 8
            cyl(mb, cx + 6.65 * math.cos(a), 6.65 * math.sin(a), 0.985, 1.0, 0.16, 0.12, 6, K["light"], top=K["light"], bottom=False)
    st.resolve()


def mars_wall(mb):
    # 1 x 10 x 3: boyali metal bariyer paneli; ikaz seridi, panel derzleri, destek kanatlari, ust kenarda isiklar
    b2(mb, -0.5, 0.5, -5, 5, 0.0, 0.25, K["metal_dd"], top=K["metal_d"])
    b2(mb, -0.32, 0.32, -5, 5, 0.25, 2.75, K["metal"], skip=("-z", "+z", "-y", "+y"))
    for s in (-1, 1):
        O = (s * 0.335, 0.0, 0.0)
        U = (0, s, 0)
        stripes(mb, O, U, (0, 0, 1), -5.0, 5.0, 0.45, 0.85, 0.5, HZ, (s, 0, 0))
        # band between the end caps, no face against the panel (fins and caps would share those planes)
        b2(mb, min(s * 0.32, s * 0.345), max(s * 0.32, s * 0.345), -4.96, 4.96, 1.55, 1.65, K["metal_d"], skip=("-x" if s > 0 else "+x",))
    for y in (-2.5, 0.0, 2.5):  # vertical seams, proud of the band
        b2(mb, -0.34, 0.34, y - 0.04, y + 0.04, 0.25, 2.75, K["metal_d"], skip=("-z", "+z"))
    for y0, y1 in ((-5.0, -4.96), (4.96, 5.0)):
        b2(mb, -0.34, 0.34, y0, y1, 0.25, 2.75, K["metal_d"], skip=("-z", "+z"))
    b2(mb, -0.42, 0.42, -5, 5, 2.75, 3.0, K["metal_d"], top=K["metal"])
    for y in (-3.75, -1.25, 1.25, 3.75):  # small cyan lights on both faces of the cap
        for s in (-1, 1):
            b2(mb, min(s * 0.42, s * 0.47), max(s * 0.42, s * 0.47), y - 0.14, y + 0.14, 2.82, 2.93, K["light"])
    for y in (-3.75, 3.75):  # buttress fins
        for s in (-1, 1):
            prof = [(s * 0.32, 0.25), (s * 0.5, 0.25), (s * 0.36, 2.2), (s * 0.32, 2.2)]
            if s < 0:
                prof = list(reversed(prof))
            ext_y(mb, prof, [y - 0.08, y + 0.08], lambda e, k: K["metal_d"], cap0=K["metal_d"], cap1=K["metal_d"])
    for y in (-1.25, 1.25):  # bolt plates near the foot
        for s in (-1, 1):
            b2(mb, min(s * 0.32, s * 0.36), max(s * 0.32, s * 0.36), y - 0.25, y + 0.25, 0.25, 0.4, K["metal_dd"],
               skip=("-x" if s > 0 else "+x",))


def hull_ring(y, sx, sz, zc, n, p=3.0):
    pts = []
    for i in range(n):
        t = 2 * math.pi * i / n + math.pi / n
        c, s = math.cos(t), math.sin(t)
        x = math.copysign(abs(c) ** (2.0 / p), c) * sx
        z = zc + math.copysign(abs(s) ** (2.0 / p), s) * sz
        pts.append(Vector((x, y, z)))
    return pts


def mars_middle(mb):
    # 8 x 14 x 3: uzun yasam modulu; yuvarlak kapsul govde, beyaz paneller, pencere bandi, bir ucta hava kilidi
    n = 20
    SX, SZ, ZC = 3.85, 1.38, 1.6
    st = [(-6.95, 0.42, 0.45), (-6.65, 0.75, 0.78), (-6.15, 0.94, 0.95), (-5.6, 1.0, 1.0)]
    st += [(-5.6 + 1.4 * k, 1.0, 1.0) for k in range(1, 9)]
    st += [(6.15, 0.94, 0.95), (6.5, 0.8, 0.82)]
    rings = [hull_ring(y, SX * a, SZ * b, ZC, n) for (y, a, b) in st]
    winseg = {5, 6, 9, 10}
    for k in range(len(rings) - 1):
        ym = (st[k][0] + st[k + 1][0]) / 2
        for i in range(n):
            m = (i + 1) % n
            zf = (rings[k][i].z + rings[k][m].z) / 2
            if zf < ZC - 0.9:
                col = K["metal"]
            elif k in winseg and ZC - 0.1 < zf < ZC + 0.75:
                col = K["win"]
            else:
                col = K["hab"] if (k % 2 == 0) == (i % 2 == 0) else K["hab2"]
            mb.face([rings[k][i], rings[k][m], rings[k + 1][m], rings[k + 1][i]], col, away=(0, ym, ZC))
    mb.face(rings[0], K["hab2"], hint=(0, -1, 0))
    mb.face(rings[-1], K["hab2"], hint=(0, 1, 0))
    # porthole on the -Y cap
    mb.face([(0.5 * math.cos(2 * math.pi * q / 10), -6.97, ZC + 0.1 + 0.5 * math.sin(2 * math.pi * q / 10)) for q in range(10)],
            K["win"], hint=(0, -1, 0))
    # ribs: slightly proud rings at panel joints
    for y in [-5.6 + 1.4 * k for k in range(9)]:
        a = hull_ring(y - 0.07, SX * 1.02, SZ * 1.025, ZC, n)
        b = hull_ring(y + 0.07, SX * 1.02, SZ * 1.025, ZC, n)
        a0 = hull_ring(y - 0.07, SX, SZ, ZC, n)
        b0 = hull_ring(y + 0.07, SX, SZ, ZC, n)
        for i in range(n):
            m = (i + 1) % n
            mb.face([a[i], a[m], b[m], b[i]], K["metal"], away=(0, y, ZC))
            mb.face([a0[i], a0[m], a[m], a[i]], K["metal_d"], hint=(0, -1, 0))
            mb.face([b0[i], b0[m], b[m], b[i]], K["metal_d"], hint=(0, 1, 0))
    # skids and landing feet
    for x in (-2.4, 2.4):
        b2(mb, x - 0.2, x + 0.2, -5.9, 5.9, 0.0, 0.42, K["metal_d"], top=K["metal"])
    for x in (-3.75, 3.75):
        for y in (-4.6, 0.0, 4.6):
            beam(mb, (x * 0.62, y, 0.5), (x, y, 0.12), 0.16, K["metal"])
            cyl(mb, x - math.copysign(0.0, x), y, 0.0, 0.12, 0.25, 0.22, 8, K["metal_d"])
    # airlock vestibule at +Y
    b2(mb, -1.35, 1.35, 5.8, 6.82, 0.35, 2.6, K["hab"], top=K["hab2"])
    b2(mb, -1.42, 1.42, 5.8, 6.85, 2.6, 2.75, K["metal"])
    b2(mb, -0.85, 0.85, 6.82, 6.86, 0.4, 2.35, K["hz_y"], skip=("-y",))
    stripes(mb, (0.0, 6.864, 0.0), (1, 0, 0), (0, 0, 1), -0.85, 0.85, 2.2, 2.35, 0.2, HZ, (0, 1, 0))
    b2(mb, -0.65, 0.65, 6.86, 6.9, 0.45, 2.15, K["metal_d"], skip=("-y",))
    b2(mb, -0.35, 0.35, 6.9, 6.92, 1.45, 1.95, K["win"], skip=("-y",))
    b2(mb, 0.45, 0.58, 6.9, 6.93, 1.0, 1.25, K["light"], skip=("-y",))
    b2(mb, -0.9, 0.9, 6.3, 7.0, 0.0, 0.35, K["metal_dd"], top=K["metal_d"])   # step
    for x in (-0.9, 0.9):
        b2(mb, x - 0.03, x + 0.03, 6.88, 7.0, 0.35, 0.37, K["hz_y"])
    # roof gear: vent boxes and a small antenna
    b2(mb, -0.8, 0.8, -3.6, -2.4, 2.9, 3.0, K["metal"], top=K["metal_d"])
    b2(mb, -0.5, 0.5, 1.8, 3.0, 2.92, 3.0, K["metal_d"])
    b2(mb, -1.2, -1.1, 4.0, 4.1, 2.9, 3.0, K["red_light"])


def crate(mb, x0, x1, y0, y1, z0, z1, body, frm, label=None, ribs=True, t=0.1):
    """Cargo crate: corner posts and edge bars proud of a ribbed body; optional label panel on the long sides."""
    b2(mb, x0 + 0.04, x1 - 0.04, y0 + 0.04, y1 - 0.04, z0 + 0.04, z1 - 0.04, body)
    for x in (x0, x1 - t):
        for y in (y0, y1 - t):
            b2(mb, x, x + t, y, y + t, z0, z1, frm)
    for z in (z0, z1 - t):
        for y in (y0, y1 - t):
            b2(mb, x0 + t, x1 - t, y, y + t, z, z + t, frm)
        for x in (x0, x1 - t):
            b2(mb, x, x + t, y0 + t, y1 - t, z, z + t, frm)
    if ribs:
        nr = max(2, int((x1 - x0) / 0.5))
        for i in range(1, nr):
            x = x0 + (x1 - x0) * i / nr
            for y, s in ((y0 + 0.04, -1), (y1 - 0.04, 1)):
                b2(mb, x - 0.04, x + 0.04, min(y, y + s * 0.035), max(y, y + s * 0.035), z0 + t, z1 - t, shade(body, 0.85),
                   skip=("+y" if s < 0 else "-y",))
    if label:
        w = min(0.8, (x1 - x0) * 0.25)
        xm = (x0 + x1) / 2
        for y, s in ((y0 + 0.04, -1), (y1 - 0.04, 1)):
            b2(mb, xm - w, xm + w, min(y, y + s * 0.05), max(y, y + s * 0.05), (z0 + z1) / 2 - 0.3, (z0 + z1) / 2 + 0.3, label,
               skip=("+y" if s < 0 else "-y",))


def mars_flank_long(mb):
    # 14 x 4 x 3: X boyunca kargo sandiklari ve tanklar; turuncu, beyaz ve gri boyali metal
    crate(mb, -7.0, -3.6, -2.0, 2.0, 0.0, 2.25, K["orange"], K["orange_d"], label=K["mwhite"])
    crate(mb, -6.6, -4.4, -1.4, 1.1, 2.25, 3.0, K["mwhite"], K["metal"], ribs=False, t=0.08, label=K["orange"])
    # horizontal tank on cradles
    for x in (-2.0, 2.0):
        b2(mb, x - 0.25, x + 0.25, -1.75, 1.75, 0.0, 0.7, K["metal_d"], top=K["metal"])
        b2(mb, x - 0.2, x + 0.2, -1.5, 1.5, 0.7, 1.0, K["metal_d"])
    cylax(mb, (-2.9, 0, 1.6), (2.9, 0, 1.6), 1.35, 16, K["mwhite"], colfn=lambda i: K["mwhite"])
    for x0, x1 in ((-2.9, -3.45), (2.9, 3.45)):
        cylax(mb, (x0, 0, 1.6), (x1, 0, 1.6), 1.35, 16, K["mwhite"], r1=0.75, cap1=K["metal"])
    for x in (-2.0, 0.0, 2.0):  # bands
        cylax(mb, (x - 0.12, 0, 1.6), (x + 0.12, 0, 1.6), 1.38, 16, K["orange"] if x == 0 else K["metal"], cap0=K["metal_d"], cap1=K["metal_d"])
    cyl(mb, 1.0, 0.0, 2.9, 3.0, 0.3, 0.3, 8, K["metal_d"], top=K["metal"])     # hatch
    cyl(mb, -1.0, 0.0, 2.9, 2.98, 0.12, 0.12, 6, K["red_light"])
    # grey crate with a small white crate on top, and two upright orange tanks
    crate(mb, 3.6, 7.0, -2.0, 0.45, 0.0, 2.4, K["metal"], K["metal_d"], label=K["hz_y"])
    crate(mb, 4.0, 5.8, -1.6, 0.2, 2.4, 3.0, K["mwhite"], K["metal"], ribs=False, t=0.08)
    for x in (4.5, 6.15):
        cyl(mb, x, 1.3, 0.0, 0.25, 0.6, 0.6, 12, K["metal_d"])
        cyl(mb, x, 1.3, 0.25, 2.55, 0.62, 0.62, 12, K["orange"], bottom=False)
        revolve(mb, [(0.62, 2.55), (0.45, 2.85), (0.0, 2.92)], 12, [K["orange"], K["orange"]], cx=x, cy=1.3)
        cyl(mb, x, 1.3, 2.88, 3.0, 0.1, 0.1, 6, K["metal"])
        cyl(mb, x, 1.3, 1.2, 1.4, 0.64, 0.64, 12, K["mwhite"], bottom=False)


def mars_flank_short(mb):
    # 4 x 10 x 3: egik gunes paneli dizisi; zemine kadar kapali etek (siper), kafes kenar, havalandirma
    lo, hi = 1.0, 2.93
    XS = 1.93
    prof = [(-XS, 0.0), (XS, 0.0), (XS, hi), (-XS, lo)]
    ext_y(mb, prof, [-4.9, 4.9], lambda e, s: K["metal_d"] if e == 3 else K["metal"], cap0=K["metal"], cap1=K["metal"])
    th = math.atan2(hi - lo, 2 * XS)
    Lp = math.hypot(2 * XS, hi - lo)
    U = Vector((math.cos(th), 0, math.sin(th)))
    N = Vector((-math.sin(th), 0, math.cos(th)))
    O = Vector((-XS, 0, lo))

    def P(u, y, off):
        return O + U * u + Vector((0, y, 0)) + N * off
    slab(mb, [P(-0.02, -5.0, 0.05), P(Lp + 0.02, -5.0, 0.05), P(Lp + 0.02, 5.0, 0.05), P(-0.02, 5.0, 0.05)], 0.05, K["metal"],
         under=K["metal_d"])
    nu, ny = 2, 5
    gu, gy = 0.1, 0.1
    mu = (Lp - gu * (nu + 1)) / nu
    my = (10.0 - gy * (ny + 1)) / ny
    for a in range(nu):
        for b in range(ny):
            u0 = gu + a * (mu + gu)
            y0 = -5.0 + gy + b * (my + gy)
            mb.face([P(u0, y0, 0.06), P(u0 + mu, y0, 0.06), P(u0 + mu, y0 + my, 0.06), P(u0, y0 + my, 0.06)], K["solar"], hint=N)
            cu, cy = 3, 4
            for p in range(cu):
                for q in range(cy):
                    s = 0.035
                    ua = u0 + mu * p / cu + s
                    ub = u0 + mu * (p + 1) / cu - s
                    ya = y0 + my * q / cy + s
                    yb = y0 + my * (q + 1) / cy - s
                    mb.face([P(ua, ya, 0.07), P(ub, ya, 0.07), P(ub, yb, 0.07), P(ua, yb, 0.07)], K["solar_c"], hint=N)
    # frame posts at the corners and the middle, diagonal braces on the tall back face
    for s in (-1, 1):
        x = XS if s > 0 else -XS
        top = hi if s > 0 else lo
        for y in (-4.9, 0.0, 4.9):
            ya, yb = (y, y + 0.12) if y < -4 else ((y - 0.12, y) if y > 4 else (y - 0.06, y + 0.06))
            b2(mb, min(x, x + s * 0.06), max(x, x + s * 0.06), ya, yb, 0.0, top, K["metal_d"])
    for y0, y1 in ((-4.78, -0.06), (0.06, 4.78)):  # crossing braces 1 cm apart in X, both clear of the posts' faces
        beam(mb, (XS + 0.025, y0, 0.15), (XS + 0.025, y1, hi - 0.15), 0.04, K["metal_dd"], h=0.06)
        beam(mb, (XS + 0.035, y1, 0.15), (XS + 0.035, y0, hi - 0.15), 0.04, K["metal_dd"], h=0.06)
    # hazard kick plate along the low front and vent slats at the ends
    stripes(mb, (-XS - 0.003, 0.0, 0.0), (0, -1, 0), (0, 0, 1), -4.9, 4.9, 0.0, 0.3, 0.4, HZ, (-1, 0, 0))
    for y in (-4.9, 4.9):
        s = 1 if y > 0 else -1
        for k in range(4):
            z = 0.4 + k * 0.25
            b2(mb, -0.6, 0.6, min(y, y + s * 0.03), max(y, y + s * 0.03), z, z + 0.1, K["metal_dd"])
        b2(mb, 0.9, 1.3, min(y, y + s * 0.03), max(y, y + s * 0.03), 1.0, 1.15, K["light"])


def mars_ramp(mb):
    # 10 x 8 x 0.5: celik rampa; kaymaz desenli plakalar, iki yanda sari-siyah kenar seridi; ust yuz duz
    b2(mb, -5.0, 5.0, -3.6, 3.6, 0.0, 0.497, K["metal_d"], skip=("+z", "-y", "+y"))   # long sides hidden by the edge strips
    F.grid_top(mb, -5.0, 5.0, -3.6, 3.6, 0.497, (-3.0, -1.0, 1.0, 3.0, ), 0.06, K["metal"], K["metal_dd"])
    # grip studs: darker diamonds 3 mm proud of the plates (the ramp's top stays at 0.5)
    for xi in range(-4, 5):
        for yi in range(-3, 4):
            x, y = xi * 1.0 + 0.5 * (yi % 2) - 0.0, yi * 0.95
            if abs(x) > 4.75 or abs(y) > 3.35 or any(abs(x - c) < 0.15 for c in (-3, -1, 1, 3)):
                continue
            pprism(mb, [(x - 0.12, y), (x, y - 0.12), (x + 0.12, y), (x, y + 0.12)], 0.497, 0.5, K["metal_d"], bottom=False)
    for s in (-1, 1):
        y0, y1 = (3.6, 4.0) if s > 0 else (-4.0, -3.6)
        b2(mb, -5.0, 5.0, y0, y1, 0.0, 0.5, K["hz_k"], skip=("+z",))
        stripes(mb, (0.0, y0, 0.5), (1, 0, 0), (0, 1, 0), -5.0, 5.0, 0.0, 0.4, 0.45, HZ, (0, 0, 1))


def mars_dome(mb):
    # 16 x 16 x 8: jeodezik kubbe yasam alani; beyaz ve cam ucgen paneller, cerceve, halka taban, giris tuneli
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=3, radius=1.0)
    R, H, Z0 = 7.6, 7.35, 0.65
    for f in bm.faces:
        pts0 = [vt.co.copy() for vt in f.verts]
        cz = sum(p.z for p in pts0) / 3
        if cz < 0.0:
            continue
        pts = [Vector((p.x * R, p.y * R, Z0 + p.z * H)) for p in pts0]
        cen = sum(pts, Vector()) / 3
        nrm = (pts[1] - pts[0]).cross(pts[2] - pts[0]).normalized()
        if nrm.dot(cen - Vector((0, 0, Z0))) < 0:
            nrm = -nrm
            pts.reverse()
        mb.face(pts, K["metal"], hint=nrm)
        ang = math.atan2(cen.y, cen.x)
        sector = int((ang + math.pi) / (2 * math.pi) * 12) % 12
        cn = sum(pts0, Vector()) / 3
        glass = (0.18 < cn.z < 0.7 and sector % 2 == 0) or (cn.z > 0.86)
        col = K["win"] if glass else (K["hab"] if (sector + int(cn.z * 6)) % 2 else K["hab2"])
        ins = [cen + (p - cen) * 0.84 + nrm * 0.05 for p in pts]
        bot = [cen + (p - cen) * 0.84 for p in pts]
        mb.face(ins, col, hint=nrm)
        for i in range(3):
            k = (i + 1) % 3
            mb.face([ins[i], ins[k], bot[k], bot[i]], K["metal"], away=cen)
    bm.free()
    revolve(mb, [(7.5, 0.0), (8.0, 0.0), (8.0, 0.45), (7.75, 0.66), (7.5, 0.66)], 32,
            [K["metal_d"], K["metal"], K["metal_d"], K["metal_d"]])
    for q in range(8):
        a = 2 * math.pi * q / 8 + math.pi / 8
        x, y = 8.0 * math.cos(a), 8.0 * math.sin(a)
        cylax(mb, (x * 0.995, y * 0.995, 0.22), (x * 1.0, y * 1.0, 0.22), 0.1, 6, K["light"], cap1=K["light"])
    # entrance tunnel on -Y
    b2(mb, -1.3, 1.3, -7.95, -6.2, 0.0, 2.5, K["hab"], top=K["hab2"], skip=("-z",))   # its floor would lie on the base ring's
    b2(mb, -1.38, 1.38, -7.98, -6.2, 2.5, 2.66, K["metal"])
    b2(mb, -0.8, 0.8, -8.0, -7.95, 0.05, 2.15, K["hz_y"], skip=("+y",))
    b2(mb, -0.62, 0.62, -8.02, -8.0, 0.1, 2.0, K["metal_d"], skip=("+y",))
    b2(mb, -0.3, 0.3, -8.03, -8.02, 1.3, 1.8, K["win"], skip=("+y",))
    for x in (-1.3, 1.3):  # side windows
        s = 1 if x > 0 else -1
        b2(mb, min(x, x + s * 0.02), max(x, x + s * 0.02), -7.5, -6.6, 1.3, 1.9, K["win"])


def wheelX(mb, x0, x1, y, z, r, n=10):
    cylax(mb, (x0, y, z), (x1, y, z), r, n, K["tyre"], cap0=K["tyre_d"], cap1=K["tyre_d"],
          colfn=lambda i: K["tyre"] if i % 2 else K["tyre_d"])
    s = 1 if x1 > x0 else -1
    cylax(mb, (x1, y, z), (x1 + s * 0.03, y, z), r * 0.55, 8, K["metal"], cap1=K["metal_l"])


def mars_rover(mb):
    # 3 x 5 x 2.2: alti tekerlekli gezgin; kol-bogi suspansiyon, gunes paneli ust guverte, kamerali direk, anten canagi
    r = 0.42
    for s in (-1, 1):
        for y in (-1.85, 0.0, 1.85):
            x_in, x_out = s * 1.1, s * 1.47
            wheelX(mb, x_in, x_out, y, r, r)
            beam(mb, (s * 1.08, y, r), (s * 1.0, y * 0.45, 0.98), 0.1, K["metal"])
        beam(mb, (s * 1.0, -0.9, 0.98), (s * 1.0, 0.85, 0.98), 0.12, K["metal_d"])
        cylax(mb, (s * 0.95, 0.0, 0.98), (s * 1.08, 0.0, 0.98), 0.12, 8, K["metal_d"], cap1=K["metal"])
    b2(mb, -0.85, 0.85, -1.8, 1.8, 0.72, 0.86, K["metal_d"])
    b2(mb, -0.95, 0.95, -1.95, 1.95, 0.86, 1.32, K["hab"], top=K["hab2"])
    b2(mb, -0.96, 0.96, -1.6, -0.6, 0.95, 1.2, K["orange"])          # side cargo bay colour
    b2(mb, -0.97, 0.97, 0.4, 1.4, 1.0, 1.15, K["metal"])
    # solar deck with grid
    b2(mb, -1.12, 1.12, -2.1, 1.25, 1.32, 1.38, K["metal"])
    for a in range(4):
        for b in range(6):
            x0 = -1.08 + 2.16 * a / 4 + 0.025
            x1 = -1.08 + 2.16 * (a + 1) / 4 - 0.025
            y0 = -2.06 + 3.27 * b / 6 + 0.025
            y1 = -2.06 + 3.27 * (b + 1) / 6 - 0.025
            mb.face([(x0, y0, 1.384), (x1, y0, 1.384), (x1, y1, 1.384), (x0, y1, 1.384)], K["solar_c"] if (a + b) % 2 else K["solar"], hint=(0, 0, 1))
    # front arm with a tool head, rear power unit
    beam(mb, (0.45, 1.95, 1.0), (0.55, 2.3, 0.75), 0.08, K["metal"])
    b2(mb, 0.4, 0.72, 2.25, 2.5, 0.55, 0.8, K["metal_d"])
    cylax(mb, (0, -1.95, 1.1), (0, -2.45, 0.8), 0.2, 8, K["metal_l"], cap1=K["metal"])
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2
        beam(mb, (0.2 * math.cos(a), -2.2 + 0.0, 0.95 + 0.2 * math.sin(a)), (0.32 * math.cos(a), -2.2, 0.95 + 0.32 * math.sin(a)), 0.04, K["metal_d"])
    # mast with camera head
    cyl(mb, -0.6, 1.0, 1.38, 1.95, 0.06, 0.05, 6, K["metal"])
    b2(mb, -0.85, -0.35, 0.88, 1.2, 1.95, 2.2, K["hab"], top=K["hab2"])
    for x in (-0.72, -0.48):
        b2(mb, x - 0.06, x + 0.06, 1.2, 1.23, 2.02, 2.14, K["win"])
    # dish
    cyl(mb, 0.5, -0.8, 1.38, 1.6, 0.05, 0.05, 6, K["metal_d"])
    revolve(mb, [(0.0, 1.6), (0.48, 1.78), (0.46, 1.82), (0.0, 1.66)], 12, [K["metal"], K["metal_d"], K["hab"]], cx=0.5, cy=-0.8)
    beam(mb, (0.5, -0.8, 1.66), (0.5, -0.8, 1.95), 0.03, K["metal_d"])
    cyl(mb, 0.5, -0.8, 1.95, 2.02, 0.05, 0.03, 6, K["metal_d"])


def mars_rock(mb):
    # 6 x 6 x 3: kizil kaya kumesi; katmanli renkler, kucuk taslar
    strata = [K["dust_d"], K["dust_l"], K["dust"], K["dust_d"], K["mrock_d"]]
    rock(mb, -0.3, 0.3, 2.1, 1.8, 3.75, -0.1, 21, None, sub=1, p=2.2, amp=0.3, strata=strata, freq=2.2)
    rock(mb, 1.0, -0.7, 1.8, 1.7, 2.8, -0.1, 33, None, sub=1, p=2.2, amp=0.3, strata=strata, freq=2.2)
    rock(mb, -1.2, 1.3, 1.5, 1.4, 2.4, -0.1, 35, None, sub=1, p=2.2, amp=0.3, strata=strata, freq=2.2)
    rock(mb, 1.95, -1.95, 1.3, 1.3, 1.9, -0.1, 23, None, sub=1, p=2.2, amp=0.25, strata=strata, freq=2.6)
    rock(mb, -1.95, -1.95, 1.3, 1.3, 1.5, -0.1, 25, None, sub=1, p=2.2, amp=0.25, strata=strata, freq=2.6)
    rock(mb, 1.85, 1.85, 1.35, 1.35, 2.2, -0.1, 27, None, sub=1, p=2.2, amp=0.25, strata=strata, freq=2.6)
    rock(mb, -2.1, 2.1, 1.1, 1.1, 1.1, -0.1, 29, None, sub=1, p=2.2, amp=0.2, strata=strata, freq=2.6)
    j = J(31)
    for _ in range(9):
        a = j(0, 2 * math.pi)
        rr = j(2.2, 2.8)
        rs = j(0.15, 0.25)
        cyl(mb, rr * math.cos(a), rr * math.sin(a), 0.0, j(0.12, 0.25), rs, rs * 0.5, 5, [K["dust_d"], K["mrock_d"]][int(j(0, 1.99))], rot=j(0, 1))


def dish(mb, c, axis, R, depth, n, front, back, rim):
    c = Vector(c)
    d, u, v = frame(axis)
    radii = [0.0, 0.35 * R, 0.7 * R, R]

    def pt(r, t, off):
        return c + d * (depth * (r / R) ** 2 + off) + (u * math.cos(t) + v * math.sin(t)) * r
    for k in range(len(radii) - 1):
        for i in range(n):
            t0, t1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            mb.face([pt(radii[k], t0, 0), pt(radii[k], t1, 0), pt(radii[k + 1], t1, 0), pt(radii[k + 1], t0, 0)], front, hint=d)
            mb.face([pt(radii[k], t0, -0.06), pt(radii[k], t1, -0.06), pt(radii[k + 1], t1, -0.06), pt(radii[k + 1], t0, -0.06)], back, hint=-d)
    for i in range(n):
        t0, t1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        mb.face([pt(R, t0, 0), pt(R, t1, 0), pt(R, t1, -0.06), pt(R, t0, -0.06)], rim, away=c)
    beam(mb, c + d * 0.02, c + d * (depth + 0.55 * R), 0.04, K["metal_d"])
    cylax(mb, c + d * (depth + 0.55 * R), c + d * (depth + 0.68 * R), 0.07, 6, K["metal_d"], cap1=K["metal"])


def lattice_nz(mb, cx, cy, h, z0, z1, npan, chord, brace, col, gap=0.006):
    """F.lattice, but the two crossing diagonals and the ties of a face sit in planes `gap` apart
    (the first diagonal on the face plane, the second just outside it, the tie just inside; ties of neighbouring
    faces a gap apart in height), so they never z-fight."""
    for sx in (-1, 1):
        for sy in (-1, 1):
            b2(mb, cx + sx * h - chord / 2, cx + sx * h + chord / 2, cy + sy * h - chord / 2, cy + sy * h + chord / 2, z0, z1, col)
    zs = [z0 + (z1 - z0) * k / npan for k in range(npan + 1)]
    cs = [(cx + h, cy - h), (cx + h, cy + h), (cx - h, cy + h), (cx - h, cy - h)]

    def onface(f, off):
        a, b = cs[f], cs[(f + 1) % 4]
        nx, ny = (a[0] + b[0]) / 2 - cx, (a[1] + b[1]) / 2 - cy
        ln = math.hypot(nx, ny)
        return (a[0] + nx / ln * off, a[1] + ny / ln * off), (b[0] + nx / ln * off, b[1] + ny / ln * off)
    for k in range(npan):
        za, zb = zs[k], zs[k + 1]
        for f in range(4):
            a, b = onface(f, 0.0)
            beam(mb, (a[0], a[1], za), (b[0], b[1], zb), brace, col)
            a, b = onface(f, gap)
            beam(mb, (b[0], b[1], za), (a[0], a[1], zb), brace, col)
    for z in zs[1:-1]:
        for f in range(4):  # ties of neighbouring faces cross at the corners: odd faces a gap higher
            a, b = onface(f, -gap)
            zt = z + gap * (f % 2)
            beam(mb, (a[0], a[1], zt), (b[0], b[1], zt), brace, col)


def mars_antenna(mb):
    # 3 x 3 x 10: kafes anten diregi; beton kaide, yan canak anten, yagi cubuklari, tepede kirmizi isik
    b2(mb, -1.497, 1.497, -1.5, 1.5, 0.0, 0.3, K["pad2"], top=K["pad"])   # X faces 3 mm inside the hazard stripes
    stripes(mb, (1.5, 0, 0), (0, 1, 0), (0, 0, 1), -1.5, 1.5, 0.05, 0.25, 0.3, HZ, (1, 0, 0))
    stripes(mb, (-1.5, 0, 0), (0, -1, 0), (0, 0, 1), -1.5, 1.5, 0.05, 0.25, 0.3, HZ, (-1, 0, 0))
    lattice_nz(mb, 0, 0, 0.42, 0.3, 8.4, 6, 0.12, 0.05, K["metal"])
    b2(mb, -0.6, 0.6, -0.6, 0.6, 8.4, 8.52, K["metal_d"])
    cyl(mb, 0, 0, 8.52, 9.6, 0.07, 0.05, 6, K["metal"])
    cyl(mb, 0, 0, 9.6, 9.72, 0.13, 0.13, 8, K["metal_d"])
    cyl(mb, 0, 0, 9.72, 10.0, 0.13, 0.04, 8, K["red_light"])
    # equipment box at the foot
    b2(mb, -1.3, -0.7, 0.55, 1.25, 0.3, 1.3, K["mwhite"], top=K["metal"])
    b2(mb, -1.31, -1.3, 0.75, 1.05, 0.9, 1.05, K["light"])
    # dish on the +X side, tilted up
    beam(mb, (0.42, 0.0, 6.6), (0.75, 0.0, 6.7), 0.12, K["metal_d"])
    dish(mb, (0.78, 0.0, 6.72), (1.0, 0.0, 0.45), 0.85, 0.18, 12, K["hab"], K["metal"], K["metal_d"])
    # yagi rods on -X
    beam(mb, (-0.42, 0.0, 7.8), (-1.45, 0.0, 7.8), 0.05, K["metal"])
    for k in range(5):
        x = -0.65 - k * 0.2
        beam(mb, (x, -0.45 + k * 0.05, 7.8), (x, 0.45 - k * 0.05, 7.8), 0.03, K["metal_l"])
    for z in (3.0, 5.5):  # cable boxes
        b2(mb, 0.42, 0.58, -0.15, 0.15, z, z + 0.4, K["metal_d"])


PARTS = [
    ("CtfForestFloor", forest_floor, (140.0, 76.0, 1.0)),
    ("CtfForestWall", forest_wall, (1.0, 10.0, 3.0)),
    ("CtfForestMiddle", forest_middle, (8.0, 14.0, 3.0)),
    ("CtfForestFlankLong", forest_flank_long, (14.0, 4.0, 3.0)),
    ("CtfForestFlankShort", forest_flank_short, (4.0, 10.0, 3.0)),
    ("CtfForestRamp", forest_ramp, (10.0, 8.0, 0.5)),
    ("CtfForestTree", forest_tree, (6.0, 6.0, 11.0)),
    ("CtfForestTent", forest_tent, (4.0, 4.0, 3.0)),
    ("CtfForestCampfire", forest_campfire, (2.0, 2.0, 1.2)),
    ("CtfMarsFloor", mars_floor, (140.0, 76.0, 1.0)),
    ("CtfMarsWall", mars_wall, (1.0, 10.0, 3.0)),
    ("CtfMarsMiddle", mars_middle, (8.0, 14.0, 3.0)),
    ("CtfMarsFlankLong", mars_flank_long, (14.0, 4.0, 3.0)),
    ("CtfMarsFlankShort", mars_flank_short, (4.0, 10.0, 3.0)),
    ("CtfMarsRamp", mars_ramp, (10.0, 8.0, 0.5)),
    ("CtfMarsDome", mars_dome, (16.0, 16.0, 8.0)),
    ("CtfMarsRover", mars_rover, (3.0, 5.0, 2.2)),
    ("CtfMarsRock", mars_rock, (6.0, 6.0, 3.0)),
    ("CtfMarsAntenna", mars_antenna, (3.0, 3.0, 10.0)),
]
TRI_MAX = {"CtfForestFloor": 9000, "CtfMarsFloor": 9000, "CtfForestWall": 2500, "CtfMarsWall": 2500,
           "CtfForestTent": 1500, "CtfForestCampfire": 1500, "CtfMarsRover": 1500, "CtfMarsRock": 1500, "CtfForestTree": 1500,
           "CtfMarsDome": 4000}
OUT_BLEND = os.path.join(F.BASE, "ArtSource", "Party", "CtfThemes.blend")
OUT_REPORT = os.path.join(HERE, "ctf_themes_report.json")
F.CAM_DIR.update({"CtfForestFloor": (0.35, -0.55, 1.0), "CtfMarsFloor": (0.35, -0.55, 1.0),
                  "CtfForestTent": (0.7, -1.0, 0.6), "CtfMarsMiddle": (0.9, 1.0, 0.7)})


def main():
    only = os.environ.get("CTF_ONLY", "")
    A.new_scene()
    objs = []
    for key, fn, dims in PARTS:
        if only and key not in only.split(","):
            continue
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
        raw, rc = F.fit(ob, dims)
        objs.append((key, ob, dims, raw, rc))
        print("BUILT", key)
    x = 0.0
    for key, ob, dims, raw, rc in objs:
        x += dims[0] / 2
        ob.location = (x, 0, dims[2] / 2)
        x += dims[0] / 2 + 8
    A.finish(OUT_BLEND)
    exp = os.environ.get("CTF_EXPORT", "")
    F.export_all([o for o in objs if not exp or o[0] in exp.split(",")])
    rep = []
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        dev = max(abs(raw[i] - dims[i]) / dims[i] for i in range(3))
        rep.append({"key": key, "target": list(dims), "raw": [round(v, 3) for v in raw], "max_dev_pct": round(100 * dev, 2),
                    "tris": tris, "tris_ok": tris <= TRI_MAX.get(key, 3000), "uv_in_cells": uv_ok})
    if not only:
        with open(OUT_REPORT, "w", encoding="utf-8") as f:
            json.dump({"count": len(objs), "parts": rep}, f, indent=1)
    for r in rep:
        print("REP", r["key"], r["raw"], r["max_dev_pct"], r["tris"], r["tris_ok"], r["uv_in_cells"])
    print("REPORT_WRITTEN", OUT_REPORT)
    if os.environ.get("CTF_RENDERS") == "1":
        F.OUT_REN = os.path.join(F.BASE, "ArtSource", "Renders")
        F.render_all(objs)


if __name__ == "__main__":
    main()
