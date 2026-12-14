# -*- coding: utf-8 -*-
# garage_kit.py: small things the menu garage uses in many places: hand tools, cans, cartons, casters, cloth.
# Unity space (see MenuGarage.py). Nothing here carries a label, a logo or lettering.
from MenuGarage import *            # noqa: F401,F403


def spanner(mb, c, d, n, L, mat="M_Steel", t=0.005):
    """A combination spanner lying flat: centre c, along d (ring end at +d), n its flat's normal."""
    c, d, n = Vector(c), Vector(d).normalized(), Vector(n).normalized()
    w = n.cross(d).normalized()
    hw = 0.005 + L * 0.014
    R = 0.011 + L * 0.036
    robox(mb, c, w, n, d, hw, t / 2, L / 2 - R * 0.6, mat, 0.0015, skip=("+z", "-z"))
    revolve(mb, c + d * (L / 2) - n * (t * 0.7), n, [(R * 0.56, 0.0, "s"), (R, 0.0, "s"), (R, t * 1.4, "s"), (R * 0.56, t * 1.4, "s"),
                                                      (R * 0.56, 0.0)], 10, mat)
    jaw = [(-0.2, -0.75), (0.8, -1.0), (1.55, -0.78), (1.55, -0.36), (0.65, -0.36), (0.65, 0.36), (1.55, 0.36), (1.55, 0.78), (0.8, 1.0), (-0.2, 0.75)]
    base = c - d * (L / 2 - R * 0.4) - n * (t * 0.6)
    prism(mb, [base - d * (a * R) + w * (b * R) for a, b in jaw], n * (t * 1.2), mat)


def screwdriver(mb, butt, d, L, mat, r=0.014):
    """Handle from butt along d (about 10 cm), then the blade: L overall."""
    butt, d = Vector(butt), Vector(d).normalized()
    k = r / 0.014
    revolve(mb, butt, d, [(0.0, 0.0), (0.009 * k, 0.003), (0.014 * k, 0.02), (0.012 * k, 0.05), (0.0145 * k, 0.078), (0.011 * k, 0.094),
                          (0.006 * k, 0.1), (0.0, 0.1)], 8, mat)
    cyl(mb, butt + d * 0.1, butt + d * (L - 0.012), 0.0032, 5, "M_Steel", caps=False)
    _, u, w = frame(d)
    robox(mb, butt + d * (L - 0.008), u, w, d, 0.004, 0.0012, 0.008, "M_Steel", 0)


def socket(mb, base, n, r, h, mat="M_Steel"):
    revolve(mb, base, n, [(0.0, 0.0), (r - 0.002, 0.0), (r, 0.002), (r, h - 0.002), (r - 0.002, h), (r * 0.62, h, "s"), (r * 0.62, h * 0.45, "s"),
                          (0.0, h * 0.45)], 10, mat)


def pliers(mb, c, n, grip, size=1.0):
    """Hanging by the jaws: c the pivot, handles down, n the wall's normal."""
    c, n = Vector(c), Vector(n).normalized()
    up = Vector((0, 1, 0))
    side = n.cross(up).normalized()
    for s in (-1, 1):
        a = c + up * (0.055 * size) + side * (s * 0.004)
        b = c - up * (0.03 * size) + side * (s * 0.012 * size)
        e = c - up * (0.15 * size) + side * (s * 0.032 * size)
        prism(mb, [c - side * (s * 0.012 * size) + n * 0.002, a + n * 0.002, a + side * (s * 0.008 * size) + n * 0.002, c + side * (s * 0.014 * size) + n * 0.002],
              n * 0.007, "M_Steel")
        tube(mb, [c + n * 0.006, b + n * 0.006, e + n * 0.006], 0.0055 * size, 6, "M_Steel")
        tube(mb, [b + n * 0.006 - up * 0.01, e + n * 0.006], 0.0085 * size, 6, grip, caps=True)
    rcyl(mb, c, c + n * 0.012, 0.008 * size, 8, "M_Steel_Dark", 0.002, caps=(False, True))


def hammer(mb, top, n, head_mat="M_Steel", L=0.32, mallet=False):
    """Hanging head-up against a wall with normal n: top is the head's centre."""
    top, n = Vector(top), Vector(n).normalized()
    up = Vector((0, 1, 0))
    side = n.cross(up).normalized()
    revolve(mb, top + n * 0.018 - up * L, up, [(0.0, 0.0), (0.013, 0.004), (0.016, 0.05), (0.012, 0.16), (0.0105, L - 0.03), (0.0105, L + 0.016),
                                               (0.0, L + 0.016)], 8, "M_Wood_Handle")
    c = top + n * 0.018
    if mallet:
        rcyl(mb, c - side * 0.06, c + side * 0.06, 0.033, 12, head_mat, 0.006)
    else:
        rcyl(mb, c - side * 0.012, c + side * 0.05, 0.016, 10, head_mat, 0.003)
        rcyl(mb, c + side * 0.05, c + side * 0.058, 0.019, 10, head_mat, 0.003)
        revolve(mb, c - side * 0.012, -side, [(0.016, 0.0), (0.012, 0.012), (0.014, 0.022), (0.015, 0.034), (0.008, 0.045), (0.0, 0.047)], 10, head_mat)


def spray_can(mb, base, mat, r=0.032, h=0.19):
    revolve(mb, base, (0, 1, 0), [(0.0, 0.0), (r - 0.004, 0.0), (r, 0.004), (r, h * 0.8), (r - 0.003, h * 0.84), (r * 0.55, h * 0.9),
                                  (r * 0.55, h * 0.915)], 12, mat, mats=["M_Steel"] * 2 + [mat] + ["M_Steel"] * 3)
    revolve(mb, Vector(base) + Vector((0, h * 0.9, 0)), (0, 1, 0), [(r * 0.62, 0.0), (r * 0.62, h * 0.09), (r * 0.5, h * 0.1), (0.0, h * 0.1)], 10, "M_Plastic_Black")


def oil_tin(mb, base, mat, r=0.05, h=0.17):
    """A round litre tin with a cone top and a screw cap: plain painted, no label."""
    revolve(mb, base, (0, 1, 0), [(0.0, 0.0), (r - 0.003, 0.0), (r, 0.003), (r, h * 0.72), (r + 0.002, h * 0.74), (r * 0.3, h * 0.93),
                                  (r * 0.3, h * 0.96), (0.0, h * 0.96)], 14, mat, mats=["M_Steel"] * 2 + [mat] * 2 + ["M_Steel"] * 3)
    rcyl(mb, Vector(base) + Vector((0, h * 0.94, 0)), Vector(base) + Vector((0, h, 0)), r * 0.36, 10, "M_Plastic_Black", 0.003, caps=(False, True))


def jug(mb, base, w, d, h, mat, cap="M_Plastic_Black", yaw=0.0):
    """A plastic jug: body, neck and cap at one end, a grip handle along the top."""
    base = Vector(base)
    ax, az = rotY((1, 0, 0), yaw), rotY((0, 0, 1), yaw)
    pillow(mb, base + Vector((0, h * 0.42, 0)), ax, (0, 1, 0), az, w / 2, h * 0.42, d / 2, mat, r=min(w, d) * 0.22, k=2, skip=("-y",))
    nk = base + az * (d * 0.26) + Vector((0, h * 0.84, 0))
    rcyl(mb, nk - Vector((0, 0.02, 0)), nk + Vector((0, h * 0.1, 0)), w * 0.2, 10, mat, 0.003, caps=(False, True))
    rcyl(mb, nk + Vector((0, h * 0.08, 0)), nk + Vector((0, h * 0.16, 0)), w * 0.24, 10, cap, 0.004)
    tube(mb, fillet([base + az * (d * 0.1) + Vector((0, h * 0.8, 0)), base + az * (d * 0.06) + Vector((0, h * 0.97, 0)),
                     base - az * (d * 0.3) + Vector((0, h * 0.97, 0)), base - az * (d * 0.34) + Vector((0, h * 0.8, 0))], 0.03, 2), w * 0.11, 6, mat)


def paint_can(mb, base, mat, r=0.085, h=0.19):
    revolve(mb, base, (0, 1, 0), [(0.0, 0.0), (r - 0.003, 0.0), (r, 0.003), (r, h - 0.006), (r + 0.004, h - 0.003), (r + 0.004, h, "s"),
                                  (r - 0.01, h, "s"), (r - 0.012, h - 0.006), (0.0, h - 0.006)], 14, mat,
            mats=["M_Steel"] * 2 + [mat] + ["M_Steel"] * 5)
    b = Vector(base)
    pts = [b + Vector((r * math.cos(a), h * 0.8 - 0.07 * math.sin(a), 0.02 + 0.03 * math.sin(a))) for a in [math.pi * k / 8 for k in range(9)]]
    tube(mb, pts, 0.0025, 4, "M_Steel")


def mug(mb, base, mat, yaw=0.0):
    b = Vector(base)
    revolve(mb, b, (0, 1, 0), [(0.0, 0.0), (0.036, 0.0), (0.04, 0.004), (0.042, 0.1), (0.04, 0.102), (0.037, 0.1, "s"), (0.035, 0.012), (0.0, 0.01)], 12, mat)
    d = rotY((1, 0, 0), yaw)
    tube(mb, [b + d * (0.04 + 0.028 * math.sin(t)) + Vector((0, 0.052 + 0.03 * math.cos(t), 0)) for t in np.linspace(0.15, math.pi - 0.15, 7)], 0.006, 6, mat)
    revolve(mb, b + Vector((0, 0.085, 0)), (0, 1, 0), [(0.0365, 0.0), (0.0, 0.0)], 12, "M_Oil")


def carton(mb, x0, x1, y0, y1, z0, z1, open_top=False, yaw=0.0, tape=True):
    """A cardboard box standing on y0; yaw turns it about its centre."""
    c = Vector(((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2))
    ax, az = rotY((1, 0, 0), yaw), rotY((0, 0, 1), yaw)
    hx, hy, hz = (x1 - x0) / 2, (y1 - y0) / 2, (z1 - z0) / 2
    skip = ("-y", "+y") if open_top else ("-y",)
    robox(mb, c, ax, (0, 1, 0), az, hx, hy, hz, "M_Cardboard", 0.004, skip=skip)
    if open_top:
        # the inside, and four flaps standing open
        robox(mb, c + Vector((0, 0.006, 0)), ax, (0, 1, 0), az, hx - 0.004, hy - 0.006, hz - 0.004, "M_Cardboard", 0, skip=("+y",))
        for a, h1, h2, s in ((ax, hx, hz, 1), (ax, hx, hz, -1), (az, hz, hx, 1), (az, hz, hx, -1)):
            other = az if a is ax else ax
            lean = (a * s * 0.75 + Vector((0, 0.66, 0))).normalized()
            fl = min(h1, 0.16)
            robox(mb, c + Vector((0, hy, 0)) + a * (s * h1) + lean * fl * 0.5, other, lean, lean.cross(other), h2 - 0.003, fl * 0.5, 0.002, "M_Cardboard", 0)
    elif tape:
        long_x = hx >= hz
        a, hl, hs = (ax, hx, hz) if long_x else (az, hz, hx)
        o = az if long_x else ax
        robox(mb, c + Vector((0, hy + 0.0015, 0)), a, (0, 1, 0), o, hl + 0.003, 0.0015, 0.028, "M_Cardboard_Tape", 0, skip=("-y", "+x", "-x"))
        for s in (-1, 1):
            robox(mb, c + a * (s * (hl + 0.0015)) + Vector((0, hy - 0.042, 0)), o, (0, 1, 0), a, 0.028, 0.045, 0.0015, "M_Cardboard_Tape", 0,
                  skip=("-z" if s > 0 else "+z", "+y"))


def caster(mb, top, r=0.045, yaw=0.0, brake=False, simple=False):
    """A swivel caster hanging under `top` (the middle of its top plate), its wheel standing on y = 0."""
    top = Vector(top)
    d, ax = rotY((0, 0, 1), yaw), rotY((1, 0, 0), yaw)
    lo = top - Vector((0, 0.024, 0))
    robox(mb, top - Vector((0, 0.004, 0)), ax, (0, 1, 0), d, 0.036, 0.004, 0.036, "M_Steel", 0.002, skip=("+y",))
    rcyl(mb, lo, top - Vector((0, 0.008, 0)), 0.024, 8 if simple else 10, "M_Steel_Dark", 0.003, caps=(True, False))
    wc = Vector((top.x, r, top.z)) - d * 0.022
    hy = (lo.y - (wc.y - 0.012)) / 2
    for s in (-1, 1):
        robox(mb, Vector((top.x, wc.y - 0.012 + hy, top.z)) - d * 0.011 + ax * (s * 0.02), ax, (0, 1, 0), d, 0.002, hy, 0.03, "M_Steel", 0)
    rcyl(mb, wc - ax * 0.015, wc + ax * 0.015, r, 10 if simple else 14, "M_Rubber", 0.006)
    if not simple:
        rcyl(mb, wc - ax * 0.0185, wc + ax * 0.0185, r * 0.55, 10, "M_Plastic_Grey", 0.002)
    if brake:
        robox(mb, wc - d * (r + 0.004) + Vector((0, r * 0.75, 0)), ax, (0, 0.8, -0.6) if abs(d.z) > 0.5 else (0, 1, 0), d, 0.014, 0.003, 0.02, "M_Plastic_Red", 0.002)


def drape(mb, c, sx, sz, mat, seed, amp=0.012, n=6, yaw=0.0, lift=0.004):
    """A rag lying on a surface at c: a rumpled sheet, seen from above."""
    r = random.Random(seed)
    ph = [(r.uniform(1.5, 4.0), r.uniform(1.5, 4.0), r.uniform(0, 6.28)) for _ in range(4)]
    ax, az = rotY((1, 0, 0), yaw), rotY((0, 0, 1), yaw)
    c = Vector(c)
    rows = []
    for i in range(n + 1):
        row = []
        for j in range(n + 1):
            u, v = i / n * 2 - 1, j / n * 2 - 1
            edge = (1 - u * u) * (1 - v * v)
            h = sum(math.sin(a * u * 2 + b * v * 2 + p) for a, b, p in ph) / 4
            wob = 1 + 0.08 * math.sin(3 * v + ph[0][2])
            row.append(c + ax * (u * sx / 2 * wob) + az * (v * sz / 2 * (1 + 0.07 * math.sin(4 * u + ph[1][2])))
                       + Vector((0, lift + amp * (0.6 + 0.5 * h) * (0.25 + 0.75 * edge), 0)))
        rows.append(row)
    loft(mb, rows, mat, out=(0, 1, 0), soft=True)


def bolt(mb, p, n, r=0.008, h=0.006, mat="M_Steel"):
    p, n = Vector(p), Vector(n).normalized()
    rcyl(mb, p, p + n * h, r, 6, mat, 0.0015, caps=(False, True))


def frame_rect(mb, c, n, up, w, h, bar, depth, mat, r=0.003):
    """A picture frame round a w x h rectangle centred at c on a wall (n out of the wall): four bars standing `depth` proud."""
    c, n, up = Vector(c), Vector(n).normalized(), Vector(up).normalized()
    right = up.cross(n).normalized()
    for s in (-1, 1):
        robox(mb, c + right * (s * (w / 2 + bar / 2)) + n * (depth / 2), right, up, n, bar / 2, h / 2 + bar, depth / 2, mat, r, skip=("-z",))
        robox(mb, c + up * (s * (h / 2 + bar / 2)) + n * (depth / 2), right, up, n, w / 2, bar / 2, depth / 2, mat, r, skip=("-z", "+x", "-x"))
