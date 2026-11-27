# The one shared spectator: every crowd in the game (the club's dancers, the stands of the football pitches, the
# colosseum, the floating market's boat people, the old islands) is drawn by spectator() here, so they all have the
# same build - a rounded low-poly body, legs, arms, a head with hair - in a handful of poses, at three levels of
# detail, coloured from palette cells the caller passes (or the defaults below, all existing cells).
#
#   import crowd_lib as CL
#   CL.spectator(mb, x, y, z, yaw, rnd, pose="cheer", lod=1, look=CL.look(rnd))
#
# mb is an arena_lib MB; yaw is the way the person faces (degrees, 0 = +Y, anticlockwise), or pass look_at=(x, y).
# Nothing of a person lies on the ground plane (the feet are open underneath), so a crowd on a floor never z-fights
# with it; heights and turns are jittered so neighbours never share a coplanar face.
#
# Detail (triangles a person, about): lod 0 ~290 (seen up close: the front rows, a figure on a stage), lod 1 ~125 (the
# body of a crowd), lod 2 ~50 (far stands, the back of a gallery). A crowd of 400 at lod 1 is ~50k triangles.
#
# dj() draws the club's DJ: the same build, big, with real hands - fingers spread on the raised one, the other on the
# mixer - headphones and a cap.
import math

SKINS = ("c46a45", "f6c9a8", "9c4f32", "c66a3d")
HAIRS = ("1c1c1e", "2a231f", "5e3419", "221e19", "1c1c1e")
SHIRTS = ("2a2a2e", "16223a", "1e2e52", "9e402e", "4a4d55", "24204f", "40335a", "18181a", "2f4468", "f2f2ed", "d62828", "f5cc1a")
PANTS = ("16223a", "1e2e52", "2a2a2e", "4a4d55", "221e19", "3a3a40")
SHOES = ("1f1f24", "2a2a2e", "f2f2ed")
POSES = ("stand", "cheer", "wave", "clap", "stand", "cheer")


def look(rnd, shirts=SHIRTS, skins=SKINS, pants=PANTS, hairs=HAIRS, shoes=SHOES, hat=None, scarf=None):
    """A person's colours, picked from the lists (palette hexes). hat / scarf: a colour or a list to pick from."""
    pick = lambda v: (rnd.choice(v) if isinstance(v, (list, tuple)) else v)
    return dict(shirt=rnd.choice(shirts), skin=rnd.choice(skins), pants=rnd.choice(pants), hair=rnd.choice(hairs),
                shoes=rnd.choice(shoes), hat=pick(hat) if hat else None, scarf=pick(scarf) if scarf else None)


class _Frame:
    """Local person space (x right, y front, z up) to the world."""

    def __init__(self, x, y, z, yaw, s):
        a = math.radians(yaw)
        self.o, self.c, self.sn, self.s = (x, y, z), math.cos(a), math.sin(a), s

    def __call__(self, lx, ly, lz):
        lx, ly, lz = lx * self.s, ly * self.s, lz * self.s
        return (self.o[0] + self.c * lx - self.sn * ly, self.o[1] + self.sn * lx + self.c * ly, self.o[2] + lz)


def _sub(a, b):
    return (a[0] - b[0], a[1] - b[1], a[2] - b[2])


def _norm(v):
    l = math.sqrt(v[0] * v[0] + v[1] * v[1] + v[2] * v[2])
    return (v[0] / l, v[1] / l, v[2] / l) if l > 1e-9 else (0.0, 0.0, 1.0)


def _cross(a, b):
    return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])


def _basis(d):
    up = (0.0, 0.0, 1.0) if abs(d[2]) < 0.9 else (1.0, 0.0, 0.0)
    u = _norm(_cross(d, up))
    return u, _cross(d, u)


def _ring_at(c, d, r, n, a0=0.0, flat=1.0):
    u, v = _basis(d)
    out = []
    for i in range(n):
        a = a0 + 2 * math.pi * i / n
        ca, sa = math.cos(a) * r, math.sin(a) * r * flat
        out.append((c[0] + u[0] * ca + v[0] * sa, c[1] + u[1] * ca + v[1] * sa, c[2] + u[2] * ca + v[2] * sa))
    return out


def _limb(mb, pts, radii, n, col, cap_end=None, cap_start=None):
    """A bent tube through pts (world), its radius per point: an arm, a leg."""
    rings = []
    for i, p in enumerate(pts):
        if i == 0:
            d = _norm(_sub(pts[1], pts[0]))
        elif i == len(pts) - 1:
            d = _norm(_sub(pts[-1], pts[-2]))
        else:
            d = _norm(_sub(pts[i + 1], pts[i - 1]))
        rings.append(_ring_at(p, d, radii[i], n))
    for k in range(len(rings) - 1):
        a, b = rings[k], rings[k + 1]
        cen = tuple((pts[k][j] + pts[k + 1][j]) / 2 for j in range(3))
        c_ = col[k] if isinstance(col, (list, tuple)) else col
        for i in range(n):
            j = (i + 1) % n
            mb.face([a[i], a[j], b[j], b[i]], c_, away=cen)
    if cap_end:
        mb.face(rings[-1], cap_end, hint=_sub(pts[-1], pts[-2]))
    if cap_start:
        mb.face(rings[0], cap_start, hint=_sub(pts[0], pts[1]))


def _ball(mb, c, r, nseg, nring, cols, stretch=1.0):
    """A low-poly sphere; cols(i_ring) gives each band its colour (ring 0 at the top: hair)."""
    rings = []
    for k in range(1, nring):
        t = math.pi * k / nring
        z = c[2] + math.cos(t) * r * stretch
        rr = math.sin(t) * r
        rings.append([(c[0] + rr * math.cos(2 * math.pi * i / nseg + 0.3), c[1] + rr * math.sin(2 * math.pi * i / nseg + 0.3), z) for i in range(nseg)])
    top, bot = (c[0], c[1], c[2] + r * stretch), (c[0], c[1], c[2] - r * stretch)
    for i in range(nseg):
        j = (i + 1) % nseg
        mb.face([rings[0][i], rings[0][j], top], cols(0), away=c)
        mb.face([rings[-1][j], rings[-1][i], bot], cols(nring - 1), away=c)
    for k in range(len(rings) - 1):
        for i in range(nseg):
            j = (i + 1) % nseg
            mb.face([rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]], cols(k + 1), away=c)


def _torso(mb, F, rings, cols, n, cap_top=None):
    """Stacked rings (z, half width, half depth) of the body in person space, lofted."""
    W = []
    for (z, hw, hd) in rings:
        W.append([F(hw * math.cos(2 * math.pi * i / n + math.pi / n), hd * math.sin(2 * math.pi * i / n + math.pi / n), z) for i in range(n)])
    for k in range(len(W) - 1):
        cen = F(0.0, 0.0, (rings[k][0] + rings[k + 1][0]) / 2)
        for i in range(n):
            j = (i + 1) % n
            mb.face([W[k][i], W[k][j], W[k + 1][j], W[k + 1][i]], cols[k % len(cols)], away=cen)
    if cap_top:
        mb.face(W[-1], cap_top, hint=(0, 0, 1))


# Arms by pose, in person space (shoulder, elbow, hand) for the right arm (+x); the left mirrors it unless given.
_ARMS = {
    "stand": (((0.21, 0.0, 1.40), (0.27, 0.02, 1.12), (0.29, 0.08, 0.86)), None),
    "cheer": (((0.21, 0.0, 1.40), (0.36, 0.04, 1.66), (0.42, 0.10, 1.95)), None),
    "wave": (((0.21, 0.0, 1.40), (0.40, 0.02, 1.62), (0.47, 0.06, 1.90)), ((-0.21, 0.0, 1.40), (-0.27, 0.03, 1.12), (-0.28, 0.10, 0.87))),
    "clap": (((0.21, 0.0, 1.40), (0.25, 0.20, 1.20), (0.05, 0.36, 1.30)), None),
    "point": (((0.21, 0.0, 1.40), (0.30, 0.28, 1.50), (0.34, 0.58, 1.60)), ((-0.21, 0.0, 1.40), (-0.27, 0.02, 1.12), (-0.29, 0.07, 0.86))),
}


def spectator(mb, x, y, z, yaw=0.0, rnd=None, pose=None, lod=1, look=None, height=None, look_at=None, glow=None,
              glow_col=None, sit=False):
    """One person standing (or sitting, sit=True: on the surface at z, legs forward) at (x, y, z). Returns the world
    points of the hands (right, left) and the top of the head, for a caller's props."""
    import random as _r
    rnd = rnd or _r.Random(0)
    lk = look or globals()["look"](rnd)
    if look_at is not None:
        yaw = math.degrees(math.atan2(-(look_at[0] - x), look_at[1] - y))
    yaw += rnd.uniform(-14.0, 14.0)
    s = (height or rnd.uniform(1.62, 1.86)) / 1.75
    pose = pose or rnd.choice(POSES)
    lod = max(0, min(2, lod))
    seat = 0.0
    if sit:
        seat = -0.80                                    # everything above the hips drops by the legs' standing length
    F = _Frame(x, y, z, yaw, s)
    lift = lambda p: (p[0], p[1], p[2] + seat)

    # Legs (or, sitting, thighs forward on the seat).
    nl = (6, 5, 4)[lod]
    if sit:
        for sx in (-0.09, 0.09):
            _limb(mb, [F(sx, -0.02, 0.10), F(sx * 1.1, 0.40, 0.08), F(sx * 1.1, 0.50, 0.06)], [0.085 * s, 0.075 * s, 0.07 * s],
                  max(4, nl - 1), [lk["pants"], lk["shoes"]], cap_end=lk["shoes"])
    elif lod < 2:
        for sx in (-0.095, 0.095):
            pts = [F(sx * 0.9, 0.01, 0.02), F(sx * 0.92, 0.01, 0.11), F(sx, 0.03, 0.46), F(sx * 1.05, 0.0, 0.92)]
            rad = [0.062 * s, 0.06 * s, 0.075 * s, 0.10 * s]
            cl = [lk["shoes"], lk["pants"], lk["pants"]]
            if lod == 1:
                pts, rad, cl = [pts[0], pts[3]], [rad[0], rad[3]], lk["pants"]
            _limb(mb, pts, rad, nl, cl)
            if lod == 0:                                 # the shoe's toe, forward of the ankle
                _limb(mb, [F(sx * 0.9, -0.03, 0.05), F(sx * 0.92, 0.14, 0.04)], [0.05 * s, 0.045 * s], 4, lk["shoes"], cap_end=lk["shoes"])
    # The body: hips, waist, chest, shoulders, neck.
    n = (8, 6, 4)[lod]
    hip = 0.92 + seat
    H = (hip, 0.18, 0.115)                               # hips
    W_ = (1.08 + seat, 0.16, 0.10)                       # waist
    C_ = (1.30 + seat, 0.205, 0.12)                      # chest
    S_ = (1.42 + seat, 0.19, 0.10)                       # shoulders
    N_ = (1.47 + seat, 0.07, 0.06)                       # neck
    if lod == 0:
        rings, cols = [H, W_, C_, S_, N_], [lk["pants"], lk["shirt"], lk["shirt"], lk["shirt"]]
    elif lod == 1:
        rings, cols = [H, C_, S_, N_], [lk["shirt"], lk["shirt"], lk["shirt"]]
    elif sit:
        rings, cols = [H, S_, N_], [lk["shirt"], lk["shirt"]]
    else:                                                # far away: one body from the ground up, no legs
        rings, cols = [(0.0, 0.15, 0.10), H, S_, N_], [lk["pants"], lk["shirt"], lk["shirt"]]
    if lk.get("scarf"):
        cols[-1] = lk["scarf"]
    _torso(mb, F, rings, cols, n)
    # The head (hair on top), a hat if any.
    hc = F(0.0, 0.01, 1.61 + seat)
    hr = 0.112 * s
    if lod == 2:
        _ball(mb, hc, hr, 4, 2, lambda k: lk["hair"] if k == 0 else lk["skin"], stretch=1.15)
    else:
        seg, rng = ((8, 5), (6, 3))[lod]
        _ball(mb, hc, hr, seg, rng, lambda k: lk["hair"] if k <= (1 if lod == 0 else 0) else lk["skin"], stretch=1.12)
    head_top = (hc[0], hc[1], hc[2] + hr * 1.12)
    if lk.get("hat"):
        brim = _ring_at((hc[0], hc[1], hc[2] + hr * 0.62), (0, 0, 1), hr * 1.55, (8, 6, 4)[lod])
        crown = _ring_at((hc[0], hc[1], hc[2] + hr * 0.62), (0, 0, 1), hr * 0.98, (8, 6, 4)[lod])
        mb.face(brim, lk["hat"], hint=(0, 0, 1))
        mb.face(list(reversed(brim)), lk["hat"], hint=(0, 0, -1))
        _limb(mb, [(hc[0], hc[1], hc[2] + hr * 0.63), (hc[0], hc[1], hc[2] + hr * 1.35)], [hr * 0.98, hr * 0.85], (8, 6, 4)[lod], lk["hat"],
              cap_end=lk["hat"])
        head_top = (hc[0], hc[1], hc[2] + hr * 1.35)
    # Arms.
    right, left = _ARMS.get(pose, _ARMS["stand"])
    if left is None:
        left = tuple((-p[0], p[1], p[2]) for p in right)
    hands = []
    na = (5, 3, 3)[lod]
    for arm in (right, left):
        pts = [F(*lift(p)) for p in arm]
        if lod == 2:
            pts = [pts[0], pts[2]]
            _limb(mb, pts, [0.06 * s, 0.045 * s], na, lk["shirt"], cap_end=lk["skin"])
        else:
            _limb(mb, pts, [0.06 * s, 0.05 * s, 0.04 * s], na, [lk["shirt"], lk["skin"] if lod == 1 else lk["shirt"]], cap_end=lk["skin"])
            if lod == 0:                                 # the hand
                d = _norm(_sub(pts[2], pts[1]))
                tip = (pts[2][0] + d[0] * 0.14 * s, pts[2][1] + d[1] * 0.14 * s, pts[2][2] + d[2] * 0.14 * s)
                _limb(mb, [pts[2], tip], [0.042 * s, 0.03 * s], 4, lk["skin"], cap_end=lk["skin"])
        hands.append(pts[-1])
    if glow is not None and glow_col and pose in ("cheer", "wave"):
        h = hands[0]
        _limb(glow, [(h[0], h[1], h[2] - 0.02), (h[0] + 0.02, h[1], h[2] + 0.34 * s)], [0.022 * s, 0.022 * s], 4, glow_col, cap_end=glow_col)
    return hands, head_top


def crowd_rows(mb, rows, rnd, lod=1, look_fn=None, pose_weights=None, glow=None, glow_cols=None, sit=False, fill=0.8):
    """A crowd along rows: rows is [((x0, y0, z), (x1, y1, z), spacing, yaw)], one person every spacing metres (some
    gaps) along each, all looking the yaw's way. Returns how many were drawn."""
    count = 0
    for (a, b, step, yaw) in rows:
        L = math.hypot(b[0] - a[0], b[1] - a[1])
        k = max(1, int(L / step))
        for i in range(k + 1):
            if rnd.random() > fill:
                continue
            t = i / k
            px = a[0] + (b[0] - a[0]) * t + rnd.uniform(-0.12, 0.12)
            py = a[1] + (b[1] - a[1]) * t + rnd.uniform(-0.12, 0.12)
            pz = a[2] + (b[2] - a[2]) * t
            pose = None
            if pose_weights:
                r = rnd.random() * sum(pose_weights.values())
                for p_, w in pose_weights.items():
                    r -= w
                    if r <= 0:
                        pose = p_
                        break
            spectator(mb, px, py, pz, yaw, rnd, pose=pose, lod=lod, look=(look_fn(rnd) if look_fn else None), glow=glow,
                      glow_col=(rnd.choice(glow_cols) if glow_cols else None), sit=sit)
            count += 1
    return count


def dj(mb, glow, rnd, hoodie, jeans, skin, cap, cup_glow, phones="2a2a2e", trim="f2f2ed"):
    """The club's DJ at the origin, 4 m tall, facing +Y: a hoodie with its hood down and a front pocket, jeans, a cap
    turned back, headphones with lit cups (into glow), the right hand up with its fingers spread, the left on the
    mixer in front of him (at y 0.9..1.7, z 2.2). Scale it with the caller's own grow()."""
    s = 4.0 / 1.75
    F = _Frame(0.0, 0.0, 0.0, 0.0, s)
    lk = dict(shirt=hoodie, pants=jeans, skin=skin, hair="1c1c1e", shoes="f2f2ed")
    for sx in (-0.1, 0.1):                               # legs, trainers
        _limb(mb, [F(sx * 0.95, 0.0, 0.02), F(sx * 0.96, 0.0, 0.12), F(sx, 0.03, 0.46), F(sx * 1.05, 0.0, 0.92)],
              [0.075 * s, 0.07 * s, 0.085 * s, 0.11 * s], 7, [lk["shoes"], jeans, jeans])
        _limb(mb, [F(sx * 0.95, -0.05, 0.06), F(sx * 0.97, 0.17, 0.05)], [0.065 * s, 0.055 * s], 6, lk["shoes"], cap_end=lk["shoes"])
    _torso(mb, F, [(0.90, 0.19, 0.12), (0.97, 0.20, 0.125), (1.10, 0.19, 0.12), (1.30, 0.225, 0.135), (1.42, 0.215, 0.12), (1.47, 0.08, 0.07)],
           [jeans, hoodie, hoodie, hoodie, hoodie], 10)
    # The hood fallen on the shoulders, the pocket and the drawstrings.
    _limb(mb, [F(-0.15, -0.05, 1.47), F(0.0, -0.11, 1.5), F(0.15, -0.05, 1.47)], [0.05 * s, 0.06 * s, 0.05 * s], 6, hoodie)
    mb.face([F(-0.11, 0.128, 1.02), F(0.11, 0.128, 1.02), F(0.09, 0.132, 1.16), F(-0.09, 0.132, 1.16)], "5a4a7a", hint=F(0, 1, 0))
    for sx in (-0.035, 0.035):
        _limb(mb, [F(sx, 0.13, 1.42), F(sx * 1.2, 0.14, 1.27)], [0.008 * s, 0.008 * s], 3, trim)
    hc = F(0.0, 0.01, 1.61)
    hr = 0.118 * s
    _ball(mb, hc, hr, 10, 6, lambda k: skin, stretch=1.1)
    # Shades and a grin on the face.
    mb.face([F(-0.075, 0.123, 1.635), F(0.075, 0.123, 1.635), F(0.07, 0.121, 1.665), F(-0.07, 0.121, 1.665)], "1c1c1e", hint=F(0, 1, 0))
    mb.face([F(-0.035, 0.114, 1.56), F(0.035, 0.114, 1.56), F(0.03, 0.114, 1.572), F(-0.03, 0.114, 1.572)], trim, hint=F(0, 1, 0))
    # The cap, turned back: crown and the peak over the neck.
    _limb(mb, [F(0.0, 0.0, 1.66), F(0.0, -0.005, 1.75)], [0.122 * s, 0.10 * s], 10, cap, cap_end=cap)
    mb.face([F(-0.08, -0.10, 1.665), F(0.08, -0.10, 1.665), F(0.07, -0.21, 1.655), F(-0.07, -0.21, 1.655)], cap, hint=(0, 0, 1))
    mb.face([F(-0.07, -0.21, 1.65), F(0.07, -0.21, 1.65), F(0.08, -0.10, 1.66), F(-0.08, -0.10, 1.66)], cap, hint=(0, 0, -1))
    # Headphones: the band over the cap, the cups, their lit faces.
    _limb(mb, [F(-0.135, 0.0, 1.6), F(-0.12, 0.0, 1.77), F(0.0, 0.0, 1.82), F(0.12, 0.0, 1.77), F(0.135, 0.0, 1.6)],
          [0.016 * s] * 5, 4, phones)
    for sx in (-1.0, 1.0):
        c0, c1 = F(sx * 0.115, 0.0, 1.61), F(sx * 0.165, 0.0, 1.61)
        _limb(mb, [c0, c1], [0.06 * s, 0.06 * s], 10, phones, cap_end=phones)
        _limb(glow, [F(sx * 0.166, 0.0, 1.61), F(sx * 0.169, 0.0, 1.61)], [0.042 * s, 0.042 * s], 10, cup_glow, cap_end=cup_glow)
    # The right arm up, its hand open: palm, four fingers spread, the thumb.
    sh, el, wr = F(0.22, 0.0, 1.41), F(0.36, 0.04, 1.66), F(0.40, 0.08, 1.92)
    _limb(mb, [sh, el, wr], [0.07 * s, 0.06 * s, 0.045 * s], 8, [hoodie, hoodie], cap_end=hoodie)
    palm = [F(0.40, 0.08, 1.92), F(0.41, 0.09, 2.0)]
    _limb(mb, palm, [0.04 * s, 0.045 * s], 6, skin)
    for i, (dx, dz, ln) in enumerate(((-0.03, 0.0, 0.075), (-0.01, 0.005, 0.085), (0.012, 0.004, 0.08), (0.032, -0.002, 0.065))):
        root = F(0.41 + dx, 0.09, 2.0 + dz)
        a = math.radians(-12.0 + 8.0 * i)
        tip = F(0.41 + dx + math.sin(a) * ln, 0.09, 2.0 + dz + math.cos(a) * ln)
        _limb(mb, [root, tip], [0.011 * s, 0.009 * s], 4, skin, cap_end=skin)
    _limb(mb, [F(0.375, 0.09, 1.97), F(0.345, 0.10, 2.02)], [0.012 * s, 0.01 * s], 4, skin, cap_end=skin)
    # The left arm down and forward to the mixer, its hand flat on it, fingers on a fader.
    sh, el, wr = F(-0.22, 0.0, 1.41), F(-0.30, 0.10, 1.17), F(-0.26, 0.34, 1.04)
    _limb(mb, [sh, el, wr], [0.07 * s, 0.06 * s, 0.045 * s], 8, [hoodie, hoodie], cap_end=hoodie)
    _limb(mb, [F(-0.26, 0.34, 1.04), F(-0.25, 0.42, 1.0)], [0.04 * s, 0.035 * s], 6, skin)
    for i in range(4):
        _limb(mb, [F(-0.28 + 0.015 * i, 0.42, 1.0), F(-0.285 + 0.017 * i, 0.47, 0.985)], [0.009 * s, 0.008 * s], 4, skin, cap_end=skin)
