# -*- coding: utf-8 -*-
# DynoLab.py - DYNO: "Ar-Ge Laboratuvari". A clean white OEM test lab: eight dyno stations in a semicircle round a central
# screen drum, a glass control room on top of the drum, robot arms between the bays, a wind tunnel on the far wall.
# Run: blender -b --factory-startup --python ArtSource/Maps/_build/DynoLab.py
# Writes Assets/_Game/Art/Resources/Party/DynoLab*.fbx, ArtSource/Maps/DynoLab.blend, ArtSource/Maps/_build/DynoLab_report.json
#
# Blender (x, y, z) arrives in Unity as (x, z, height) through ArenaKit's half turn. A model's front (what faces the car at
# yaw 0) is Blender -Y (Unity -Z). The numbers the C# depends on are the PARTS dims: they are repeated in DynoLabHall.cs.
import bpy, bmesh, math, os, sys, json

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(BASE, "ArtSource", "Party", "_build"))
import build_bomb_factory as F  # noqa: E402

A = F.A
OUT_BLEND = os.path.join(BASE, "ArtSource", "Maps", "DynoLab.blend")
OUT_REPORT = os.path.join(HERE, "DynoLab_report.json")

UP, DOWN = (0, 0, 1), (0, 0, -1)
WHITE, WHITE2, TILE, TILE2 = "#F2F2F7", "#E6E6EA", "#E6E6EB", "#D9D9D3"
APRON, APRON2, CONC = "#A6ADB8", "#B0AFA8", "#C8C7C0"
BLUE, BLUE2, NAVY, DARK, BLACK = "#264CB2", "#24579A", "#172438", "#1F1F24", "#18181A"
SILVER, STEEL, STEEL_D = "#C9CDD2", "#8F979F", "#3A3C41"
LED, LAMP, GLASS, ORANGE, YEL, GREEN, RED = "#22E6FF", "#FFF2BF", "#A8D0FF", "#FF731A", "#F5CC1A", "#3E8A48", "#F23333"
COAT, TROUS, SKIN, SKIN2, RUBBER = "#F2F2ED", "#16223A", "#FADBBD", "#C48D55", "#1A1A1C"


def pol(r, t, z=0.0):
    return (r * math.cos(t), r * math.sin(t), z)


def konst(c):
    return lambda i: c


def ring_flat(mb, r0, r1, z, n, colfn, normal=UP):
    """A flat ring cut in n sectors; every sector its own colour (one plane, no overlap)."""
    for i in range(n):
        t0, t1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        col = colfn(i)
        if r0 < 1e-6:
            mb.face([(0, 0, z), pol(r1, t0, z), pol(r1, t1, z)], col, hint=normal)
        else:
            mb.face([pol(r0, t0, z), pol(r1, t0, z), pol(r1, t1, z), pol(r0, t1, z)], col, hint=normal)


def ring_wall(mb, r, z0, z1, n, colfn, inward=False, r1=None):
    """Faces round a circle from z0 to z1 (a cone when r1 is given), looking out, or in."""
    r1 = r if r1 is None else r1
    s = -1 if inward else 1
    for i in range(n):
        t0, t1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        tm = (t0 + t1) / 2
        mb.face([pol(r, t0, z0), pol(r, t1, z0), pol(r1, t1, z1), pol(r1, t0, z1)], colfn(i),
                hint=(s * math.cos(tm) * (z1 - z0), s * math.sin(tm) * (z1 - z0), s * (r - r1)))


def rbox(mb, t, r0, r1, w, z0, z1, col, top=None, skip=()):
    """A box along the radius at angle t, w wide across it."""
    ux, uy = math.cos(t), math.sin(t)
    vx, vy = -uy, ux

    def p(r, s, z):
        return (ux * r + vx * s, uy * r + vy * s, z)
    h = w / 2
    c = p((r0 + r1) / 2, 0, (z0 + z1) / 2)
    if "+z" not in skip:
        mb.face([p(r0, -h, z1), p(r1, -h, z1), p(r1, h, z1), p(r0, h, z1)], top or col, away=c)
    if "-z" not in skip:
        mb.face([p(r0, -h, z0), p(r1, -h, z0), p(r1, h, z0), p(r0, h, z0)], col, away=c)
    if "out" not in skip:
        mb.face([p(r1, -h, z0), p(r1, h, z0), p(r1, h, z1), p(r1, -h, z1)], col, away=c)
    if "in" not in skip:
        mb.face([p(r0, -h, z0), p(r0, h, z0), p(r0, h, z1), p(r0, -h, z1)], col, away=c)
    mb.face([p(r0, h, z0), p(r1, h, z0), p(r1, h, z1), p(r0, h, z1)], col, away=c)
    mb.face([p(r0, -h, z0), p(r1, -h, z0), p(r1, -h, z1), p(r0, -h, z1)], col, away=c)


# ---------------------------------------------------------------- floor and shell
def floor(mb):
    n = 72

    def south(i):
        return abs((i + 0.5) * 5.0 - 270.0) < 88.0

    def apron(i):
        if south(i):
            return APRON if (i // 2) % 2 == 0 else APRON2
        return TILE if (i // 2) % 2 == 0 else TILE2

    def tile(k):
        return lambda i: TILE if (i // 2 + k) % 2 == 0 else TILE2

    ring_flat(mb, 0.0, 6.6, 0.0, n, konst(CONC))
    ring_flat(mb, 6.6, 7.0, 0.0, n, konst(LED))
    ring_flat(mb, 7.0, 9.4, 0.0, n, tile(0))
    ring_flat(mb, 9.4, 11.8, 0.0, n, tile(1))
    ring_flat(mb, 11.8, 12.1, 0.0, n, konst(BLUE))
    ring_flat(mb, 12.1, 20.2, 0.0, n, apron)
    ring_flat(mb, 20.2, 20.5, 0.0, n, konst(BLUE))
    ring_flat(mb, 20.5, 24.0, 0.0, n, tile(0))
    ring_flat(mb, 24.0, 27.4, 0.0, n, tile(1))
    ring_flat(mb, 27.4, 30.8, 0.0, n, tile(0))
    ring_flat(mb, 30.8, 31.1, 0.0, n, konst(YEL))
    ring_flat(mb, 31.1, 33.2, 0.0, n, konst(TILE2))
    ring_wall(mb, 33.2, -1.0, 0.0, n, konst(CONC))


def shell(mb):
    """Seen from inside only: walls and ceiling look in, there is no outside."""
    R, n = 33.0, 48

    def alt(i):
        return WHITE if i % 2 == 0 else WHITE2
    for z0, z1, fn in ((0.0, 0.5, konst(BLUE2)), (0.5, 3.6, alt), (3.6, 3.8, konst(LED)), (3.8, 8.4, alt),
                       (8.4, 8.6, konst(BLUE)), (8.6, 11.6, konst(GLASS)), (11.6, 11.8, konst(BLUE)), (11.8, 15.0, alt)):
        ring_wall(mb, R, z0, z1, n, fn, inward=True)
    for r0, r1, c in ((0.0, 8.0, WHITE), (8.0, 9.0, LAMP), (9.0, 18.0, WHITE), (18.0, 19.2, LAMP), (19.2, 28.0, WHITE), (28.0, 29.0, LAMP), (29.0, 33.0, WHITE)):
        ring_flat(mb, r0, r1, 15.0, n, konst(c), normal=DOWN)
    apothem = R * math.cos(math.pi / n)
    for i in range(0, n, 4):
        t = 2 * math.pi * (i + 0.5) / n
        rbox(mb, t, apothem - 0.35, apothem + 0.2, 0.7, 0.0, 14.95, SILVER, skip=("-z", "out", "+z"))
        rbox(mb, t, 7.0, apothem - 0.1, 0.34, 14.2, 14.97, STEEL)
    for i in range(n):
        if i % 4:
            rbox(mb, 2 * math.pi * (i + 0.5) / n, apothem - 0.07, apothem + 0.1, 0.12, 8.6, 11.6, SILVER, skip=("-z", "+z", "out"))


# ---------------------------------------------------------------- the hub: screen drum, control room, glass, dish
def screen(mb):
    n = 24

    def alt(i):
        return WHITE if i % 2 == 0 else WHITE2
    ring_wall(mb, 6.0, 0.0, 0.46, n, konst(BLUE2))
    ring_wall(mb, 6.0, 0.46, 0.7, n, konst(WHITE), r1=5.6)
    ring_wall(mb, 5.6, 0.7, 1.15, n, alt)
    ring_wall(mb, 5.6, 1.15, 1.32, n, konst(LED))
    ring_wall(mb, 5.6, 1.32, 1.86, n, alt)
    ring_wall(mb, 5.6, 1.86, 2.0, n, konst(SILVER), r1=5.2)
    ring_wall(mb, 5.2, 2.0, 7.7, n, konst(DARK))
    # fins round the lower cladding
    for i in range(0, n, 2):
        if i == 6:
            continue  # the service door is there
        t = 2 * math.pi * (i + 0.5) / n
        rbox(mb, t, 5.4, 5.72, 0.16, 0.74, 1.84, SILVER, skip=("in",))
    # the service door on the far side, on the plinth's step (the model stays round, its middle the hub's)
    t = math.pi / 2 + 2 * math.pi * 0.5 / n
    rbox(mb, t, 5.3, 5.66, 1.3, 0.7, 2.55, BLUE2, top=WHITE, skip=("in", "-z"))
    rbox(mb, t, 5.3, 5.72, 0.9, 0.74, 2.4, STEEL, skip=("in", "-z"))


def engineer(mb, x, y, face, skin):
    ct, st = math.cos(face), math.sin(face)
    F.cyl(mb, x, y, 0.3, 1.02, 0.15, 0.17, 6, TROUS, bottom=False)
    F.cyl(mb, x, y, 1.02, 1.58, 0.23, 0.2, 6, COAT, bottom=True)
    F.cyl(mb, x, y, 1.58, 1.66, 0.09, 0.09, 6, skin, bottom=False, top=skin)
    F.cyl(mb, x, y, 1.66, 1.9, 0.14, 0.11, 6, skin, bottom=True)
    F.beam(mb, (x + st * 0.25, y - ct * 0.25, 1.5), (x + st * 0.27 + ct * 0.1, y - ct * 0.27 + st * 0.1, 1.1), 0.09, COAT)
    F.beam(mb, (x - st * 0.25, y + ct * 0.25, 1.5), (x - st * 0.27 + ct * 0.1, y + ct * 0.27 + st * 0.1, 1.1), 0.09, COAT)


def control(mb):
    """z = 0 is the top of the screen drum. Floor at 0.3, sill to 0.75, glass to 3.0, roof, dome, mast at 5.6."""
    n = 32
    ring_wall(mb, 6.2, 0.0, 0.3, n, konst(WHITE))
    ring_flat(mb, 5.1, 6.2, 0.0, n, konst(SILVER), normal=DOWN)
    ring_flat(mb, 5.9, 6.2, 0.3, n, konst(WHITE))
    ring_flat(mb, 0.0, 5.75, 0.3, n, lambda i: "#D0CFC8" if i % 2 == 0 else "#B8B5AD")
    ring_wall(mb, 5.9, 0.3, 0.75, n, konst(WHITE))
    ring_wall(mb, 5.75, 0.3, 0.75, n, konst(SILVER), inward=True)
    ring_flat(mb, 5.75, 5.9, 0.75, n, konst(BLUE))
    ring_wall(mb, 1.5, 0.3, 3.0, 12, konst(WHITE))  # the core with the stairs
    for i in range(16):
        rbox(mb, 2 * math.pi * i / 16, 5.74, 5.92, 0.14, 0.76, 2.98, SILVER, skip=("-z", "+z"))
    # desks and engineers
    for i in range(8):
        t = 2 * math.pi * (i + 0.5) / 8
        rbox(mb, t, 3.1, 3.8, 1.8, 0.3, 1.08, WHITE2, top=STEEL_D, skip=("-z",))
        rbox(mb, t, 3.15, 3.28, 1.5, 1.09, 1.72, DARK)
        rbox(mb, t, 3.28, 3.3, 1.36, 1.14, 1.66, LED if i % 2 == 0 else "#4D99FF", skip=("in", "-z", "+z"))
        ex, ey = 4.55 * math.cos(t + 0.18), 4.55 * math.sin(t + 0.18)
        engineer(mb, ex, ey, t, SKIN if i % 3 else SKIN2)
    # the roof: a lit ceiling, an overhang with a blue band, the dome
    ring_flat(mb, 0.0, 6.4, 3.0, n, lambda i: LAMP if i % 2 == 0 else WHITE, normal=DOWN)
    ring_wall(mb, 6.4, 3.0, 3.16, n, konst(BLUE))
    ring_wall(mb, 6.4, 3.16, 3.4, n, konst(WHITE))
    ring_wall(mb, 6.4, 3.4, 4.0, n, konst(WHITE2), r1=3.0)
    ring_wall(mb, 3.0, 4.0, 4.4, n, konst(SILVER), r1=2.2)
    ring_flat(mb, 0.0, 2.2, 4.4, n, konst(WHITE))
    F.cyl(mb, 0, 0, 4.39, 5.6, 0.14, 0.1, 6, STEEL, bottom=False, top=RED)
    for s in (-1, 1):
        F.cyl(mb, s * 1.5, 0.5, 4.39, 4.72, 0.28, 0.24, 8, DARK, bottom=False, top=STEEL)


def glass(mb):
    """One ring of panes round the room; the C# gives it a see-through material."""
    ring_wall(mb, 5.82, 0.0, 2.25, 16, konst(GLASS))


def dish(mb):
    """A radar bar on the control room's roof: it turns about its own middle."""
    F.cyl(mb, 0, 0, 0.0, 0.4, 0.09, 0.08, 6, STEEL, bottom=False, top=STEEL)
    F.b2(mb, -0.1, 0.1, -1.0, 1.0, 0.4, 0.62, WHITE)
    F.b2(mb, -0.06, 0.06, -0.3, 0.3, 0.62, 0.72, BLUE, skip=("-z",))


def column(mb):
    """A bay's scoreboard on the drum: the C# hangs its name, bar and HP on it. Front -Y, no back."""
    W, H, T = 0.9, 3.0, 0.1
    y = -T / 2

    def q(x0, x1, z0, z1, c):
        mb.face([(x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1)], c, hint=(0, -1, 0))
    q(-W, W, 0.0, 0.08, WHITE)
    q(-W, W, H - 0.08, H, WHITE)
    q(-W, -W + 0.08, 0.08, H - 0.08, WHITE)
    q(W - 0.08, W, 0.08, H - 0.08, WHITE)
    x0, x1 = -W + 0.08, W - 0.08
    q(x0, x1, 0.08, 0.72, NAVY)          # the name
    q(x0, x1, 0.72, 0.76, BLUE)
    q(x0, x1, 0.76, 2.34, "#121214")     # the bar's well
    q(x0, x1, 2.34, 2.38, BLUE)
    q(x0, x1, 2.38, H - 0.08, NAVY)      # the HP
    for s in (-1, 1):
        mb.face([(s * W, -T / 2, 0), (s * W, T / 2, 0), (s * W, T / 2, H), (s * W, -T / 2, H)], SILVER, hint=(s, 0, 0))
    for z in (0.0, H):
        mb.face([(-W, -T / 2, z), (W, -T / 2, z), (W, T / 2, z), (-W, T / 2, z)], SILVER, hint=(0, 0, 1 if z else -1))


def qte_panel(mb):
    """The big key panel, front at y = -0.8, struts back to the drum."""
    W, H = 4.6, 1.2
    y0, y1 = -0.8, -0.66

    def q(x0, x1, z0, z1, c):
        mb.face([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], c, hint=(0, -1, 0))
    q(-W, W, -H, -H + 0.08, WHITE)
    q(-W, W, H - 0.14, H, WHITE)
    q(-W, W, H - 0.2, H - 0.14, LED)
    q(-W, -W + 0.1, -H + 0.08, H - 0.2, WHITE)
    q(W - 0.1, W, -H + 0.08, H - 0.2, WHITE)
    q(-W + 0.1, W - 0.1, -H + 0.08, H - 0.2, "#121214")
    for s in (-1, 1):
        mb.face([(s * W, y0, -H), (s * W, y1, -H), (s * W, y1, H), (s * W, y0, H)], SILVER, hint=(s, 0, 0))
    for z in (-H, H):
        mb.face([(-W, y0, z), (W, y0, z), (W, y1, z), (-W, y1, z)], SILVER, hint=(0, 0, 1 if z > 0 else -1))
    mb.face([(-W, y1, -H), (W, y1, -H), (W, y1, H), (-W, y1, H)], STEEL_D, hint=(0, 1, 0))
    for sx in (-2.4, 2.4):
        for z in (-0.6, 0.6):
            F.b2(mb, sx - 0.09, sx + 0.09, y1, 0.8, z - 0.09, z + 0.09, STEEL, skip=("-y",))


# ---------------------------------------------------------------- a station
def bay(mb):
    """7.8 long, 3.3 wide, 0.34 high (no bottom): side rails, a dark tray for the drums, a hazard ramp behind, a pad for the fan."""
    X, Y, Z = 1.65, 3.9, 0.34
    Xi, Yr, Yf = 1.25, -3.5, 3.0
    Zt = 0.26
    for k in range(10):
        y0 = Yr + (Yf - Yr) * k / 10
        y1 = Yr + (Yf - Yr) * (k + 1) / 10
        mb.face([(-Xi, y0, Zt), (Xi, y0, Zt), (Xi, y1, Zt), (-Xi, y1, Zt)], STEEL_D if k % 2 == 0 else "#2B2D33", hint=UP)
    for s in (-1, 1):
        mb.face([(s * Xi, Yr, Zt), (s * Xi, Yf, Zt), (s * Xi, Yf, Z), (s * Xi, Yr, Z)], SILVER, hint=(-s, 0, 0))
        # the rail's top, blue on its inner part, white outside (the status strip sits over the join)
        mb.face([(s * Xi, Yr, Z), (s * 1.45, Yr, Z), (s * 1.45, Yf, Z), (s * Xi, Yf, Z)], BLUE, hint=UP)
        mb.face([(s * 1.45, -Y, Z), (s * X, -Y, Z), (s * X, Y, Z), (s * 1.45, Y, Z)], WHITE, hint=UP)
        mb.face([(s * Xi, Yf, Z), (s * 1.45, Yf, Z), (s * 1.45, Y, Z), (s * Xi, Y, Z)], WHITE, hint=UP)
        # its outside: white with a blue band
        mb.face([(s * X, -Y, 0.0), (s * X, Y, 0.0), (s * X, Y, 0.12), (s * X, -Y, 0.12)], BLUE2, hint=(s, 0, 0))
        mb.face([(s * X, -Y, 0.12), (s * X, Y, 0.12), (s * X, Y, Z), (s * X, -Y, Z)], WHITE2, hint=(s, 0, 0))
    mb.face([(-Xi, Yr, Zt), (Xi, Yr, Zt), (Xi, Yr, Z), (-Xi, Yr, Z)], SILVER, hint=(0, 1, 0))
    mb.face([(-Xi, Yf, Zt), (Xi, Yf, Zt), (Xi, Yf, Z), (-Xi, Yf, Z)], SILVER, hint=(0, -1, 0))
    # the pad for the fan, ahead of the tray
    mb.face([(-Xi, Yf, Z), (Xi, Yf, Z), (Xi, Y, Z), (-Xi, Y, Z)], STEEL, hint=UP)
    mb.face([(-X, Y, 0.0), (X, Y, 0.0), (X, Y, Z), (-X, Y, Z)], WHITE2, hint=(0, 1, 0))
    # the hazard ramp behind: stripes across, sloping to the floor
    nst = 12
    for k in range(nst):
        x0, x1 = -Xi + 2 * Xi * k / nst, -Xi + 2 * Xi * (k + 1) / nst
        mb.face([(x0, -Y, 0.03), (x1, -Y, 0.03), (x1, Yr, Z), (x0, Yr, Z)], YEL if k % 2 == 0 else BLACK, hint=UP)
    for s in (-1, 1):
        mb.face([(s * 1.45, -Y, Z), (s * Xi, -Y, Z), (s * Xi, Yr, Z), (s * 1.45, Yr, Z)], WHITE, hint=UP)
        mb.face([(s * Xi, -Y, 0.03), (s * Xi, -Y, Z), (s * Xi, Yr, Z)], SILVER, hint=(-s, 0, 0))
    mb.face([(-Xi, -Y, 0.0), (Xi, -Y, 0.0), (Xi, -Y, 0.03), (-Xi, -Y, 0.03)], SILVER, hint=(0, -1, 0))
    for s in (-1, 1):
        mb.face([(s * Xi, -Y, 0.0), (s * X, -Y, 0.0), (s * X, -Y, Z), (s * Xi, -Y, Z)], WHITE2, hint=(0, -1, 0))


def drum(mb):
    """A roller along X: light and dark bands round it, so its turning shows."""
    st = [(-1.15, 0.2), (-1.08, 0.23), (1.08, 0.23), (1.15, 0.2)]
    F.loftX(mb, st, 0.0, 0.0, 12, lambda i, k: (SILVER if i % 2 == 0 else STEEL_D) if k == 1 else STEEL, rot=0.0, cap0=STEEL_D, cap1=STEEL_D)


def fan(mb):
    """The cooling fan's housing, 1.9 square and 0.8 deep, the rotor's hole at z = 0.95, a little instrument head above."""
    n, r, h, d = 16, 0.74, 0.95, 0.4
    cz = 0.95

    def inner(i):
        t = 2 * math.pi * i / n
        return r * math.cos(t), cz + r * math.sin(t)

    def outer(i):
        t = 2 * math.pi * i / n
        c, s = math.cos(t), math.sin(t)
        k = h / max(abs(c), abs(s))
        return k * c, cz + k * s
    for y, nn, cf in ((-d, (0, -1, 0), lambda i: WHITE if (i // 4) % 2 == 0 else WHITE2), (d, (0, 1, 0), konst(SILVER))):
        for i in range(n):
            a, b, c, e = inner(i), inner(i + 1), outer(i + 1), outer(i)
            mb.face([(a[0], y, a[1]), (b[0], y, b[1]), (c[0], y, c[1]), (e[0], y, e[1])], cf(i), hint=nn)
    for i in range(n):
        a, b = inner(i), inner(i + 1)
        mb.face([(a[0], -d, a[1]), (b[0], -d, b[1]), (b[0], d, b[1]), (a[0], d, a[1])], LED if i % 2 == 0 else STEEL_D,
                hint=(-(a[0] + b[0]), 0, cz * 2 - (a[1] + b[1])))
    for s in (-1, 1):
        mb.face([(s * h, -d, 0), (s * h, d, 0), (s * h, d, 2 * h), (s * h, -d, 2 * h)], BLUE2, hint=(s, 0, 0))
    mb.face([(-h, -d, 2 * h), (-0.5, -d, 2 * h), (-0.5, d, 2 * h), (-h, d, 2 * h)], WHITE2, hint=UP)
    mb.face([(0.5, -d, 2 * h), (h, -d, 2 * h), (h, d, 2 * h), (0.5, d, 2 * h)], WHITE2, hint=UP)
    mb.face([(-0.5, -d, 2 * h), (0.5, -d, 2 * h), (0.5, -0.24, 2 * h), (-0.5, -0.24, 2 * h)], WHITE2, hint=UP)
    mb.face([(-0.5, 0.24, 2 * h), (0.5, 0.24, 2 * h), (0.5, d, 2 * h), (-0.5, d, 2 * h)], WHITE2, hint=UP)
    # the cross arms behind the rotor
    F.b2(mb, -0.72, 0.72, 0.24, 0.34, cz - 0.05, cz + 0.05, STEEL_D)
    F.b2(mb, -0.05, 0.05, 0.22, 0.36, cz - 0.72, cz - 0.051, STEEL_D)
    F.b2(mb, -0.05, 0.05, 0.22, 0.36, cz + 0.051, cz + 0.72, STEEL_D)
    # the instrument head
    F.b2(mb, -0.5, 0.5, -0.24, 0.24, 2 * h, 2.15, DARK, top=STEEL_D, skip=("-z",))
    mb.face([(-0.42, -0.245, 1.94), (0.42, -0.245, 1.94), (0.42, -0.245, 2.1), (-0.42, -0.245, 2.1)], LED, hint=(0, -1, 0))


def fan_rotor(mb):
    """Six blades, a hub and a rim, in the XZ plane; turns about Blender Y (Unity Z)."""
    F.cylY(mb, 0, 0, -0.07, 0.07, 0.16, 8, ORANGE, cap=DARK)
    R = 0.68
    for i in range(6):
        t = 2 * math.pi * i / 6 + 0.26
        a0 = (0.15 * math.cos(t - 0.3), 0.15 * math.sin(t - 0.3))
        a1 = (0.15 * math.cos(t + 0.3), 0.15 * math.sin(t + 0.3))
        b1 = (0.62 * math.cos(t + 0.26), 0.62 * math.sin(t + 0.26))
        b0 = (0.62 * math.cos(t - 0.26), 0.62 * math.sin(t - 0.26))
        for sgn, c in ((-1, WHITE), (1, SILVER)):
            mb.face([(a0[0], sgn * 0.035, a0[1]), (b0[0], sgn * 0.035, b0[1]), (b1[0], sgn * 0.035, b1[1]), (a1[0], sgn * 0.035, a1[1])], c, hint=(0, sgn, 0))
    n = 12
    for i in range(n):
        t0, t1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        tm = (t0 + t1) / 2
        for y in (-0.05, 0.05):
            mb.face([(0.61 * math.cos(t0), y, 0.61 * math.sin(t0)), (R * math.cos(t0), y, R * math.sin(t0)),
                     (R * math.cos(t1), y, R * math.sin(t1)), (0.61 * math.cos(t1), y, 0.61 * math.sin(t1))], BLUE, hint=(0, 1 if y > 0 else -1, 0))
        mb.face([(R * math.cos(t0), -0.05, R * math.sin(t0)), (R * math.cos(t1), -0.05, R * math.sin(t1)),
                 (R * math.cos(t1), 0.05, R * math.sin(t1)), (R * math.cos(t0), 0.05, R * math.sin(t0))], SILVER, hint=(math.cos(tm), 0, math.sin(tm)))


# ---------------------------------------------------------------- the robot arm (five pieces, each turns in the C#)
def robot_base(mb):
    F.cyl(mb, 0, 0, 0.0, 0.12, 0.55, 0.55, 8, BLUE2, top=STEEL_D, bottom=False)
    F.cyl(mb, 0, 0, 0.12, 0.62, 0.38, 0.34, 8, WHITE, bottom=False)
    F.cyl(mb, 0, 0, 0.62, 0.7, 0.36, 0.36, 8, STEEL_D, bottom=False, top=SILVER)
    for i in range(4):
        t = math.pi / 4 + i * math.pi / 2
        F.cyl(mb, 0.46 * math.cos(t), 0.46 * math.sin(t), 0.12, 0.15, 0.04, 0.03, 5, YEL, bottom=False)


def robot_turret(mb):
    """0..0.62 high, the shoulder hinge at 0.45 between its cheeks. Turns about its own middle."""
    F.cyl(mb, 0, 0, 0.0, 0.2, 0.34, 0.34, 8, WHITE2, bottom=False, top=WHITE)
    F.b2(mb, -0.3, -0.16, -0.2, 0.2, 0.2, 0.62, WHITE, skip=("-z",))
    F.b2(mb, 0.16, 0.3, -0.2, 0.2, 0.2, 0.62, WHITE, skip=("-z",))


def _joint(mb, z, r, half, col):
    n = 8
    rings = []
    for x in (-half, half):
        rings.append([(x, r * math.cos(2 * math.pi * i / n), z + r * math.sin(2 * math.pi * i / n)) for i in range(n)])
    for i in range(n):
        j = (i + 1) % n
        mb.face([rings[0][i], rings[0][j], rings[1][j], rings[1][i]], col, away=(0, 0, z))
    mb.face(rings[0], STEEL_D, hint=(-1, 0, 0))
    mb.face(rings[1], STEEL_D, hint=(1, 0, 0))


def robot_arm(mb):
    """1.5 between its hinges: spans -0.06 .. 1.56, so its box's middle is the hinges' middle."""
    _joint(mb, 0.1, 0.16, 0.13, ORANGE)
    _joint(mb, 1.4, 0.13, 0.15, ORANGE)
    F.b2(mb, -0.09, 0.09, -0.11, 0.11, 0.2, 1.3, WHITE)
    F.b2(mb, -0.095, 0.095, 0.11, 0.125, 0.5, 1.0, BLUE, skip=("-y",))
    # two small end plates give the piece its full size
    F.b2(mb, -0.23, 0.23, -0.23, -0.2, -0.06, -0.04, STEEL_D)
    F.b2(mb, -0.23, 0.23, 0.2, 0.23, 1.54, 1.56, STEEL_D)


def robot_fore(mb):
    """1.2 between its hinges: spans -0.06 .. 1.26."""
    F.b2(mb, -0.07, 0.07, -0.08, 0.08, 0.05, 1.04, WHITE2)
    _joint(mb, 1.12, 0.1, 0.11, ORANGE)
    F.b2(mb, -0.1, 0.1, -0.1, 0.1, 0.3, 0.42, BLUE)
    F.b2(mb, -0.18, 0.18, -0.18, -0.15, -0.06, -0.04, STEEL_D)
    F.b2(mb, -0.18, 0.18, 0.15, 0.18, 1.24, 1.26, STEEL_D)


def robot_head(mb):
    """The test probe: spans -0.01 .. 0.49."""
    F.cyl(mb, 0, 0, -0.01, 0.14, 0.1, 0.13, 8, STEEL_D, bottom=True, top=WHITE)
    F.cyl(mb, 0, 0, 0.145, 0.34, 0.13, 0.17, 8, WHITE, bottom=False, top=ORANGE)
    F.cyl(mb, 0, 0, 0.345, 0.49, 0.06, 0.03, 6, DARK, bottom=False, top=LED)


# ---------------------------------------------------------------- the far side of the hall
def tunnel(mb):
    """A wind tunnel's mouth on the far wall: 16 wide, 13 high, 5 deep (rear at y = +2.5), the rotor in the C# at its middle."""
    n = 32
    Cz = 6.5

    def ring(r, y):
        return [(r * math.cos(2 * math.pi * i / n), y, Cz + r * math.sin(2 * math.pi * i / n)) for i in range(n)]
    stations = [(5.1, 2.5), (5.1, 0.2), (5.4, -1.2), (6.2, -2.2), (6.5, -2.5)]
    cols = [konst(STEEL_D), konst(WHITE2), konst(WHITE), konst(LED)]
    for k in range(len(stations) - 1):
        a, b = ring(*stations[k]), ring(*stations[k + 1])
        for i in range(n):
            j = (i + 1) % n
            t = 2 * math.pi * (i + 0.5) / n
            mb.face([a[i], a[j], b[j], b[i]], cols[k](i), hint=(-math.cos(t), -0.2, -math.sin(t)))
    # the outside of the bell
    o0, o1 = ring(6.5, -2.5), ring(6.5, 2.5)
    for i in range(n):
        j = (i + 1) % n
        t = 2 * math.pi * (i + 0.5) / n
        mb.face([o0[i], o0[j], o1[j], o1[i]], WHITE if i % 2 == 0 else WHITE2, hint=(math.cos(t), 0, math.sin(t)))
    # the back of the tube, dark: the rotor turns in front of it
    mb.face(ring(5.1, 2.5), DARK, hint=(0, -1, 0))
    # pylons either side, to the full width
    for s in (-1, 1):
        x0, x1 = min(s * 6.7, s * 8.0), max(s * 6.7, s * 8.0)
        F.b2(mb, x0, x1, -1.6, 2.5, 0.0, 9.0, WHITE, top=BLUE, skip=("-z", "+y"))
        xa, xb = min(s * 6.85, s * 7.85), max(s * 6.85, s * 7.85)
        F.b2(mb, xa, xb, -1.62, -1.59, 5.8, 8.2, NAVY, skip=("+y",))
        xa, xb = min(s * 6.95, s * 7.75), max(s * 6.95, s * 7.75)
        for k in range(3):
            z = 6.2 + k * 0.7
            F.b2(mb, xa, xb, -1.64, -1.615, z, z + 0.22, LED if k else ORANGE, skip=("+y",))
    # a plinth under the bell's foot, so that it does not float
    F.b2(mb, -8.0, -6.7, -2.5, -1.61, 0.0, 0.6, BLUE2, skip=("-z", "+y"))
    F.b2(mb, 6.7, 8.0, -2.5, -1.61, 0.0, 0.6, BLUE2, skip=("-z", "+y"))


def tunnel_rotor(mb):
    """9.6 across, eight broad blades and a nose; turns about Blender Y (Unity Z)."""
    R, n = 4.8, 8
    F.cylY(mb, 0, 0, -0.3, 0.3, 1.1, 12, WHITE, cap=BLUE)
    for i in range(n):
        t = 2 * math.pi * i / n + 0.2
        a0 = (1.0 * math.cos(t - 0.3), 1.0 * math.sin(t - 0.3))
        a1 = (1.0 * math.cos(t + 0.3), 1.0 * math.sin(t + 0.3))
        b1 = (4.45 * math.cos(t + 0.14), 4.45 * math.sin(t + 0.14))
        b0 = (4.45 * math.cos(t - 0.14), 4.45 * math.sin(t - 0.14))
        for sgn, c in ((-1, SILVER if i % 2 else WHITE2), (1, STEEL)):
            mb.face([(a0[0], sgn * 0.1, a0[1]), (b0[0], sgn * 0.1, b0[1]), (b1[0], sgn * 0.1, b1[1]), (a1[0], sgn * 0.1, a1[1])], c, hint=(0, sgn, 0))
    m = 16
    for i in range(m):
        t0, t1 = 2 * math.pi * i / m, 2 * math.pi * (i + 1) / m
        tm = (t0 + t1) / 2
        for y in (-0.15, 0.15):
            mb.face([(4.45 * math.cos(t0), y, 4.45 * math.sin(t0)), (R * math.cos(t0), y, R * math.sin(t0)),
                     (R * math.cos(t1), y, R * math.sin(t1)), (4.45 * math.cos(t1), y, 4.45 * math.sin(t1))], WHITE, hint=(0, 1 if y > 0 else -1, 0))
        mb.face([(R * math.cos(t0), -0.15, R * math.sin(t0)), (R * math.cos(t1), -0.15, R * math.sin(t1)),
                 (R * math.cos(t1), 0.15, R * math.sin(t1)), (R * math.cos(t0), 0.15, R * math.sin(t0))], SILVER, hint=(math.cos(tm), 0, math.sin(tm)))


def rack(mb):
    """An instrument cabinet: white body, a dark front with screens and lamps. Front -Y, no bottom."""
    X, Y, Z = 1.2, 0.55, 3.4
    F.b2(mb, -X, X, -Y, Y, 0.0, Z, WHITE, top=SILVER, skip=("-z", "-y"))
    mb.face([(-X, -Y, 0.0), (X, -Y, 0.0), (X, -Y, 0.3), (-X, -Y, 0.3)], BLUE2, hint=(0, -1, 0))
    mb.face([(-X, -Y, 0.3), (-X + 0.1, -Y, 0.3), (-X + 0.1, -Y, Z), (-X, -Y, Z)], WHITE, hint=(0, -1, 0))
    mb.face([(X - 0.1, -Y, 0.3), (X, -Y, 0.3), (X, -Y, Z), (X - 0.1, -Y, Z)], WHITE, hint=(0, -1, 0))
    mb.face([(-X + 0.1, -Y, Z - 0.12), (X - 0.1, -Y, Z - 0.12), (X - 0.1, -Y, Z), (-X + 0.1, -Y, Z)], WHITE, hint=(0, -1, 0))
    mb.face([(-X + 0.1, -Y, 0.3), (X - 0.1, -Y, 0.3), (X - 0.1, -Y, Z - 0.12), (-X + 0.1, -Y, Z - 0.12)], DARK, hint=(0, -1, 0))
    y = -Y - 0.015
    F.b2(mb, -0.9, 0.9, y, -Y, 2.1, 3.1, NAVY, skip=("+y",))
    F.b2(mb, -0.8, -0.1, y - 0.015, y + 0.005, 2.2, 3.0, LED, skip=("+y",))
    F.b2(mb, 0.05, 0.8, y - 0.015, y + 0.005, 2.55, 3.0, "#4D99FF", skip=("+y",))
    F.b2(mb, 0.05, 0.8, y - 0.015, y + 0.005, 2.2, 2.45, GREEN, skip=("+y",))
    for r in range(4):
        z = 0.62 + r * 0.34
        for c in range(10):
            x = -0.9 + c * 0.2
            col = (LED, GREEN, ORANGE, LAMP)[(r * 3 + c * 7) % 4]
            F.b2(mb, x, x + 0.1, y - 0.015, -Y + 0.005, z, z + 0.12, col, skip=("+y",))


def proto(mb):
    """A prototype on the turntable in zebra camouflage: 2.0 wide, 4.6 long, 1.4 high, on its wheels."""
    side = [(-2.3, 0.3), (2.3, 0.3), (2.3, 0.72), (1.2, 0.86), (0.55, 1.36), (-0.9, 1.4), (-1.75, 0.98), (-2.3, 0.9)]
    n = len(side)
    xs = [-1.0 + 2.0 * i / 8 for i in range(9)]
    for e in range(n):
        a, b = side[e], side[(e + 1) % n]
        for k in range(8):
            c = BLACK if (k + e) % 2 == 0 else WHITE
            if e == 0:
                c = DARK
            if e == 3:
                c = "#3B4F60" if k not in (0, 7) else BLACK
            mb.face([(xs[k], a[0], a[1]), (xs[k + 1], a[0], a[1]), (xs[k + 1], b[0], b[1]), (xs[k], b[0], b[1])], c,
                    hint=(0, a[1] - b[1], b[0] - a[0]))
    # the flanks: slanted zebra strips across the outline

    def top_at(y):
        for e in range(1, n - 1):
            a, b = side[e], side[e + 1]
            lo, hi = min(a[0], b[0]), max(a[0], b[0])
            if lo <= y <= hi and hi > lo:
                return a[1] + (b[1] - a[1]) * (y - a[0]) / (b[0] - a[0])
        return side[-1][1]
    cuts = sorted(set([-2.3 + 4.6 * k / 10 for k in range(11)] + [p[0] for p in side]))
    cuts = [c for i, c in enumerate(cuts) if i == 0 or c - cuts[i - 1] > 1e-4]
    for s in (-1, 1):
        for k in range(len(cuts) - 1):
            y0, y1 = cuts[k], cuts[k + 1]
            stripe = int((y0 + y1) / 2 / 0.46 + 100) % 2 == 0
            mb.face([(s * 1.0, y0, 0.3), (s * 1.0, y1, 0.3), (s * 1.0, y1, top_at(y1)), (s * 1.0, y0, top_at(y0))],
                    BLACK if stripe else WHITE, hint=(s, 0, 0))
    for wy in (-1.45, 1.45):
        for s in (-1, 1):
            cx = s * 0.9
            F.loftX(mb, [(cx - 0.11, 0.3), (cx + 0.11, 0.3)], wy, 0.3, 10, lambda i, k: RUBBER, rot=0.0, cap0=STEEL, cap1=STEEL)


def turntable(mb):
    """6 across, 0.18 high, no bottom."""
    n = 32
    ring_wall(mb, 3.0, 0.0, 0.18, n, konst(SILVER))
    ring_flat(mb, 2.8, 3.0, 0.18, n, konst(LED))
    ring_flat(mb, 0.0, 2.8, 0.18, n, lambda i: TILE if (i // 2) % 2 == 0 else CONC)


PARTS = [
    ("DynoLabFloor", floor, (66.4, 66.4, 1.0)),
    ("DynoLabShell", shell, (66.0, 66.0, 15.0)),
    ("DynoLabScreen", screen, (12.0, 12.0, 7.7)),
    ("DynoLabControl", control, (12.8, 12.8, 5.6)),
    ("DynoLabGlass", glass, (11.64, 11.64, 2.25)),
    ("DynoLabDish", dish, (0.2, 2.0, 0.72)),
    ("DynoLabColumn", column, (1.8, 0.1, 3.0)),
    ("DynoLabQtePanel", qte_panel, (9.2, 1.6, 2.4)),
    ("DynoLabBay", bay, (3.3, 7.8, 0.34)),
    ("DynoLabDrum", drum, (2.3, 0.46, 0.46)),
    ("DynoLabFan", fan, (1.9, 0.8, 2.15)),
    ("DynoLabFanRotor", fan_rotor, (1.36, 0.14, 1.36)),
    ("DynoLabRobotBase", robot_base, (1.1, 1.1, 0.7)),
    ("DynoLabRobotTurret", robot_turret, (0.68, 0.68, 0.62)),
    ("DynoLabRobotArm", robot_arm, (0.46, 0.46, 1.62)),
    ("DynoLabRobotFore", robot_fore, (0.36, 0.36, 1.32)),
    ("DynoLabRobotHead", robot_head, (0.34, 0.34, 0.5)),
    ("DynoLabTunnel", tunnel, (16.0, 5.0, 13.0)),
    ("DynoLabTunnelRotor", tunnel_rotor, (9.6, 0.6, 9.6)),
    ("DynoLabRack", rack, (2.4, 1.13, 3.4)),
    ("DynoLabProto", proto, (2.0, 4.6, 1.4)),
    ("DynoLabTurntable", turntable, (6.0, 6.0, 0.18)),
]


def triangulate(ob):
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bmesh.ops.triangulate(bm, faces=bm.faces[:], quad_method="BEAUTY", ngon_method="EAR_CLIP")
    bm.to_mesh(ob.data)
    bm.free()


def main():
    A.new_scene()
    objs = []
    for key, fn, dims in PARTS:
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
        triangulate(ob)
        raw, rc = F.fit(ob, dims)
        objs.append((key, ob, dims, raw, rc))
    x = 0.0
    for key, ob, dims, raw, rc in objs:
        x += dims[0] / 2
        ob.location = (x, 0, dims[2] / 2)
        x += dims[0] / 2 + 8
    A.finish(OUT_BLEND)
    F.export_all(objs)
    rep = []
    for key, ob, dims, raw, rc in objs:
        tris, uv_ok = F.check_mesh(ob)
        rep.append({"key": key, "dims": [round(v, 3) for v in dims], "raw": [round(v, 3) for v in raw], "centre": [round(v, 3) for v in rc], "tris": tris, "uv_in_cells": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)
    print("REPORT_WRITTEN", OUT_REPORT)


if __name__ == "__main__":
    main()
