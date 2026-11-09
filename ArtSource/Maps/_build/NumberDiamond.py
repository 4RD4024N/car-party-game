# -*- coding: utf-8 -*-
# NumberDiamond.py - SAYI KAPMACA: Disko, the diamond layout (code arena parts, FBX). The dance floor itself reuses
# NumberDiscoCell / NumberDiscoBall / NumberDiscoSpeaker; these are the new parts round it: the DJ booth at the +z tip
# (no turntables: mixer, keyboards, a laptop, an LED wall, a neon DISKO sign under a truss arch), the DJ with a
# separate pumping arm, the light towers at the other tips, the truss cross that carries the ball, the club's far walls
# and the second, huge dance floor far below the kill line.
# Run: blender -b --factory-startup --python ArtSource/Maps/_build/NumberDiamond.py
# Out: Assets/_Game/Art/Resources/Party/NumberDiamond*.fbx, ArtSource/Maps/NumberDiamond.blend, ArtSource/Maps/_build/NumberDiamond_report.json
# dims (X, Y, Z) = the Unity box's (x, z, y). Front = Blender +Y = the box's local +Z in Unity.
# The booth and the tower have their base 9 m under the floor's top (Blender z = Unity y + 9), the deck top at y = -0.6.
import bpy, math, os, sys, json

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.abspath(os.path.join(HERE, "..", "..", "Party", "_build")))
import build_bomb_factory as F  # noqa: E402

A = F.A
b2, cyl, beam = F.b2, F.cyl, F.beam

INK = "#121214"; GRAPHITE = "#2A2A2E"; CHARCOAL = "#1F1F24"; STEEL = "#4A4E54"; ALU = "#8E949B"; LIGHTALU = "#C9CDD2"
INDIGO = "#24204F"; PURPLE = "#40335A"; LILAC = "#5A4A7A"; MIDNIGHT = "#1A2E4D"; NAVY = "#16223A"
N_PINK = "#FF2BD6"; N_CYAN = "#22E6FF"; N_VIOLET = "#7A3CFF"; N_PURPLE = "#B859FF"; N_ROSE = "#F2268C"; N_BLUE = "#4D99FF"
LAMP = "#FFE27A"; CREAM = "#FFF2BF"; GLASS = "#3B4F60"
SKIN = "#FADBBD"; DENIM = "#1E2E52"; SHIRT = "#D62828"; RUBBER = "#1A1A1C"; WHITE = "#F2F2ED"; HAIR = "#2A2A2A"


def truss(mb, axis, c0, c1, a0, a1, w, bays, col, brace=None):
    """A square box truss along `axis` ("x", "y" or "z") from a0 to a1, centred on (c0, c1) in the other two axes (in
    x-y-z order), w across between chord centres. Chords 0.16 thick, zigzag braces thinner; the braces alternate in
    thickness so two meeting at a chord do not share a plane."""
    brace = brace or col
    h = w / 2

    def P(along, u, v):
        return {"x": (along, c0 + u, c1 + v), "y": (c0 + u, along, c1 + v), "z": (c0 + u, c1 + v, along)}[axis]

    for u, v in ((-h, -h), (h, -h), (h, h), (-h, h)):
        beam(mb, P(a0, u, v), P(a1, u, v), 0.16, col)
    step = (a1 - a0) / bays
    corners = ((-h, -h), (h, -h), (h, h), (-h, h))
    for side in range(4):
        (u0, v0), (u1, v1) = corners[side], corners[(side + 1) % 4]
        for i in range(bays):
            s0, s1 = a0 + i * step, a0 + (i + 1) * step
            th = 0.07 if i % 2 == 0 else 0.055
            if i % 2 == 0:
                beam(mb, P(s0, u0, v0), P(s1, u1, v1), th, brace)
            else:
                beam(mb, P(s0, u1, v1), P(s1, u0, v0), th, brace)


def neon_band_front(mb, x0, x1, y, z0, z1, col, proud=0.05):
    b2(mb, x0, x1, y, y + proud, z0, z1, col, skip=("-y",))


def can(mb, x, y, z1, z0, r, body, lens):
    """A lamp can hanging from z1 down to z0, its lens underneath."""
    cyl(mb, x, y, z0, z1, r, r * 0.8, 8, body, bottom=True, bcol=lens)


FONT = {
    "D": ["1110", "1001", "1001", "1001", "1001", "1001", "1110"],
    "I": ["1", "1", "1", "1", "1", "1", "1"],
    "S": ["0111", "1000", "1000", "0110", "0001", "0001", "1110"],
    "K": ["1001", "1010", "1100", "1100", "1010", "1001", "1001"],
    "O": ["0110", "1001", "1001", "1001", "1001", "1001", "0110"],
}


def sign(mb, y, z0, pix):
    """The word DISKO with a Turkish dotted I, in neon pixels on the +Y face of a backing at plane y. Read from the front
    (from +Y), x runs right to left."""
    word = ["D", "I", "S", "K", "O"]
    total = sum(len(FONT[c][0]) for c in word) + len(word) - 1
    x_left = total * pix / 2  # the reader's left is +X
    col_i = 0
    for ch in word:
        rows = FONT[ch]
        for r, row in enumerate(rows):
            for c, on in enumerate(row):
                if on != "1":
                    continue
                xa = x_left - (col_i + c + 1) * pix + 0.04
                za = z0 + (6 - r) * pix + 0.04
                colour = N_CYAN if ch == "I" else N_PINK
                b2(mb, xa, xa + pix - 0.08, y, y + 0.25, za, za + pix - 0.08, colour, skip=("-y",))
        if ch == "I":  # the Turkish dot
            xa = x_left - (col_i + 1) * pix + 0.04
            za = z0 + 8 * pix + 0.04
            b2(mb, xa, xa + pix - 0.08, y, y + 0.25, za, za + pix - 0.08, N_CYAN, skip=("-y",))
        col_i += len(rows[0]) + 1


def booth(mb):
    """The DJ booth. Base z = 0 (Unity y = -9), deck top z = 8.4. Its front (+Y) faces the floor from the +z tip."""
    DY = 4.25
    # Legs down into the dark, then the deck
    for x in (-9.0, 9.0):
        for y in (-3.0, 3.0):
            truss(mb, "z", x, y, 0.0, 8.05, 1.0, 3, STEEL)
    b2(mb, -11.5, 11.5, -DY, DY - 0.06, 8.0, 8.4, CHARCOAL, top=GRAPHITE)
    neon_band_front(mb, -11.5, 11.5, DY - 0.06, 8.1, 8.3, N_CYAN, proud=0.06)
    for s in (-1, 1):
        a, b = (11.5, 11.56) if s > 0 else (-11.56, -11.5)
        b2(mb, a, b, -DY, DY - 0.1, 8.1, 8.3, N_PINK, skip=("-x" if s > 0 else "+x",))
    # The riser the DJ stands on, stepped
    b2(mb, -8.0, 8.0, -2.55, 1.0, 8.4, 9.4, PURPLE, top=INDIGO, skip=("-z",))
    b2(mb, -8.0, 8.0, 1.0, 1.04, 8.75, 8.95, N_VIOLET, skip=("-y",))
    # The desk: a long panelled front with a neon diamond chain, the kit on top (no platters: faders, knobs, keyboards)
    b2(mb, -5.6, 5.6, 1.1, 3.2, 8.4, 10.3, GRAPHITE, top=CHARCOAL, skip=("-z", "-y"))
    b2(mb, -5.75, 5.75, 0.98, 3.35, 10.3, 10.42, ALU, top=INK)
    FY = 3.2
    for i in range(-5, 6):
        cx = i * 1.0
        cz = 9.35
        col = N_PINK if i % 2 == 0 else N_CYAN
        d = 0.36
        mb.face([(cx + d, FY + 0.03, cz), (cx, FY + 0.03, cz + d), (cx - d, FY + 0.03, cz), (cx, FY + 0.03, cz - d)], col, hint=(0, 1, 0))
    b2(mb, -5.6, 5.6, FY, FY + 0.02, 8.45, 8.72, N_VIOLET, skip=("-y",))
    # Mixer in the middle
    b2(mb, -1.3, 1.3, 1.45, 2.95, 10.42, 10.58, CHARCOAL, top=STEEL, skip=("-z",))
    for i in range(6):
        x = -1.0 + i * 0.4
        b2(mb, x - 0.04, x + 0.04, 2.0, 2.75, 10.58, 10.6, INK, skip=("-z",))
        fy = 2.1 + ((i * 37) % 5) * 0.12
        b2(mb, x - 0.1, x + 0.1, fy, fy + 0.14, 10.6, 10.68, LIGHTALU, top=N_CYAN if i % 2 else N_PINK, skip=("-z",))
        for j in range(2):
            cyl(mb, x, 1.65 + j * 0.2, 10.58, 10.67, 0.075, 0.06, 6, LAMP if (i + j) % 3 == 0 else WHITE, bottom=False)
    # Keyboards to both sides
    for s in (-1, 1):
        kx0, kx1 = (1.8, 5.2) if s > 0 else (-5.2, -1.8)
        b2(mb, kx0, kx1, 1.5, 2.85, 10.42, 10.56, CHARCOAL, top=GRAPHITE, skip=("-z",))
        n = 14
        wid = (kx1 - kx0 - 0.2) / n
        for k in range(n):
            xa = kx0 + 0.1 + k * wid
            b2(mb, xa + 0.015, xa + wid - 0.015, 2.05, 2.72, 10.56, 10.6, WHITE, skip=("-z",))
            if k % 7 not in (2, 6) and k < n - 1:
                b2(mb, xa + wid - 0.06, xa + wid + 0.06, 2.35, 2.72, 10.6, 10.65, INK, skip=("-z",))
        for k in range(5):
            xa = kx0 + 0.4 + k * 0.6
            cyl(mb, xa, 1.72, 10.56, 10.64, 0.09, 0.07, 6, N_PURPLE, bottom=False)
    # A laptop on the corner of the desk
    b2(mb, 3.1, 4.1, 1.05, 1.45, 10.42, 10.47, LIGHTALU, skip=("-z",))
    mb.face([(3.1, 1.05, 10.47), (4.1, 1.05, 10.47), (4.1, 1.13, 11.1), (3.1, 1.13, 11.1)], N_BLUE, hint=(0, 1, 0))
    mb.face([(3.1, 1.03, 10.47), (4.1, 1.03, 10.47), (4.1, 1.11, 11.1), (3.1, 1.11, 11.1)], ALU, hint=(0, -1, 0))
    # Monitor speakers at the ends of the deck: plain cabinets with cones
    for s in (-1, 1):
        cx = s * 9.4
        b2(mb, cx - 1.3, cx + 1.3, 0.2, 3.1, 8.4, 12.8, INK, top=GRAPHITE, skip=("-z", "+y"))
        b2(mb, cx - 1.3, cx + 1.3, 3.1, 3.13, 8.4, 12.8, CHARCOAL, skip=("-z", "-y"))
        for cz, r, col in ((9.75, 0.95, STEEL), (11.8, 0.55, ALU)):
            F.cylY(mb, cx, cz, 3.13, 3.2, r, 12, GRAPHITE, cap=RUBBER)
            F.cylY(mb, cx, cz, 3.2, 3.26, r * 0.55, 10, col, cap=col)
        b2(mb, cx - 1.1, cx + 1.1, 3.13, 3.17, 12.45, 12.6, N_ROSE, skip=("-y",))
    # The LED wall behind the DJ: a frame, then pixels in rings of diamonds
    WX, WZ0, WZ1 = 10.0, 9.0, 21.0
    b2(mb, -WX, WX, -3.2, -2.6, WZ0, WZ1, CHARCOAL, top=GRAPHITE)
    nx, nz = 16, 10
    px, pz = 2 * (WX - 0.2) / nx, (WZ1 - WZ0 - 0.4) / nz
    palette = (N_PINK, N_VIOLET, N_CYAN, INDIGO, N_ROSE, MIDNIGHT)
    for i in range(nx):
        for j in range(nz):
            x0, z0 = -WX + 0.2 + i * px, WZ0 + 0.2 + j * pz
            ring = int(abs(i - (nx - 1) / 2) + abs(j - (nz - 1) / 2))
            mb.face([(x0 + 0.04, -2.57, z0 + 0.04), (x0 + px - 0.04, -2.57, z0 + 0.04), (x0 + px - 0.04, -2.57, z0 + pz - 0.04),
                     (x0 + 0.04, -2.57, z0 + pz - 0.04)], palette[ring % len(palette)], hint=(0, 1, 0))
    # The back of the wall: ribs (the booth sits at the far tip, this side shows only from the air)
    for i in range(5):
        x = -8.0 + i * 4.0
        b2(mb, x - 0.2, x + 0.2, -3.5, -3.2, WZ0 + 0.05, WZ1 - 0.05, STEEL, skip=("+y",))
    # The arch: two truss legs and a truss over the top, cans hanging from it
    for s in (-1, 1):
        truss(mb, "z", s * 11.0, -3.6, 8.3, 35.1, 1.0, 9, STEEL, brace=ALU)
    truss(mb, "x", -3.6, 35.9, -11.6, 11.6, 1.0, 8, STEEL, brace=ALU)
    for i in range(8):
        x = -8.75 + i * 2.5
        can(mb, x, -3.6, 35.5, 34.25, 0.38, INK, LAMP if i % 2 else CREAM)
    # The sign, on a dark board hung from the arch
    b2(mb, -10.4, 10.4, -3.74, -3.6, 22.7, 31.4, INK, top=STEEL)
    for x in (-8.0, 8.0):
        beam(mb, (x, -3.67, 31.3), (x, -3.6, 35.5), 0.12, STEEL)
    sign(mb, -3.6, 23.0, 0.9)


def dj(mb):
    """The DJ: 3.2 m tall (a cartoon among the cars), feet at z = 0, no arm on +X (that one pumps, see the arm part). Faces +Y."""
    for s in (-1, 1):
        x0, x1 = (0.08, 0.5) if s > 0 else (-0.5, -0.08)
        b2(mb, x0, x1, -0.26, 0.42, 0.0, 0.22, RUBBER, top=WHITE, skip=("-z",))
        b2(mb, x0 + 0.03, x1 - 0.03, -0.22, 0.22, 0.22, 1.35, DENIM, skip=("-z", "+z"))
    b2(mb, -0.52, 0.52, -0.25, 0.25, 1.3, 1.5, INK, top=DENIM)  # the belt
    # A tapered torso
    lo, hi = [(-0.5, -0.24), (0.5, -0.24), (0.5, 0.24), (-0.5, 0.24)], [(-0.68, -0.28), (0.68, -0.28), (0.68, 0.28), (-0.68, 0.28)]
    for i in range(4):
        j = (i + 1) % 4
        mb.face([(lo[i][0], lo[i][1], 1.5), (lo[j][0], lo[j][1], 1.5), (hi[j][0], hi[j][1], 2.42), (hi[i][0], hi[i][1], 2.42)], SHIRT, away=(0, 0, 1.95))
    mb.face([(p[0], p[1], 2.42) for p in hi], SHIRT, hint=(0, 0, 1))
    # The neon diamond on the chest
    d = 0.24
    mb.face([(d, 0.285, 2.02), (0, 0.285, 2.02 + d), (-d, 0.285, 2.02), (0, 0.285, 2.02 - d)], N_CYAN, hint=(0, 1, 0))
    # The arm on the desk (-X): upper arm, forearm forward, hand
    beam(mb, (-0.78, 0.0, 2.32), (-0.92, 0.12, 1.72), 0.26, SHIRT)
    beam(mb, (-0.92, 0.12, 1.75), (-0.78, 0.62, 1.55), 0.2, SKIN)
    b2(mb, -0.9, -0.66, 0.58, 0.78, 1.45, 1.63, SKIN)
    # Stump of the other shoulder
    cyl(mb, 0.72, 0.0, 2.2, 2.44, 0.2, 0.17, 6, SHIRT)
    # Neck and head, shades, a pink mohawk, big headphones
    b2(mb, -0.14, 0.14, -0.14, 0.14, 2.42, 2.56, SKIN, skip=("-z", "+z"))
    b2(mb, -0.32, 0.32, -0.3, 0.3, 2.56, 3.02, SKIN)
    b2(mb, -0.33, 0.33, 0.1, 0.34, 2.76, 2.87, INK, skip=("-y",))
    b2(mb, -0.08, 0.08, -0.3, 0.26, 3.02, 3.2, N_PINK, skip=("-z",))
    for s in (-1, 1):
        x0, x1 = (0.32, 0.46) if s > 0 else (-0.46, -0.32)
        b2(mb, x0, x1, -0.15, 0.15, 2.66, 2.96, INK, top=N_CYAN)
    beam(mb, (0.39, 0, 2.95), (0.21, 0, 3.08), 0.07, GRAPHITE)
    beam(mb, (-0.39, 0, 2.95), (-0.21, 0, 3.08), 0.075, GRAPHITE)
    beam(mb, (-0.22, 0.0, 3.08), (0.22, 0.0, 3.08), 0.065, GRAPHITE)


def arm(mb):
    """The pumping arm: the shoulder at z = 0, the fist at the top."""
    cyl(mb, 0, 0, 0.0, 0.62, 0.17, 0.14, 6, SHIRT)
    cyl(mb, 0, 0, 0.6, 1.2, 0.13, 0.1, 6, SKIN, bottom=False)
    b2(mb, -0.15, 0.15, -0.15, 0.15, 1.2, 1.5, SKIN, top=N_PINK)


def tower(mb):
    """A light tower at a tip of the diamond: a deck for two speaker stacks (y = -0.6), a truss mast, a moving-head lamp at
    z = 27.8 (Unity y = 18.8) looking to +Y, the floor's way. The cap takes the truss cross. Base z = 0, Unity y = -9."""
    DX, DY = 5.5, 3.0
    for x in (-4.0, 4.0):
        truss(mb, "z", x, 0.0, 0.0, 8.05, 1.0, 3, STEEL)
    b2(mb, -DX, DX, -DY, DY - 0.06, 8.0, 8.4, CHARCOAL, top=GRAPHITE)
    b2(mb, -DX, DX, DY - 0.06, DY, 8.1, 8.3, N_PINK, skip=("-y",))
    for s in (-1, 1):
        a, b = (DX, DX + 0.06) if s > 0 else (-DX - 0.06, -DX)
        b2(mb, a, b, -DY, DY - 0.1, 8.1, 8.3, N_CYAN, skip=("-x" if s > 0 else "+x",))
    truss(mb, "z", 0.0, 0.0, 8.3, 37.3, 1.9, 11, STEEL, brace=ALU)
    for z, col in ((13.0, N_CYAN), (18.0, N_PINK), (23.0, N_CYAN), (33.0, N_PINK)):
        b2(mb, -1.2, 1.2, -1.2, 1.2, z, z + 0.3, col, top=GRAPHITE, bot=GRAPHITE)
    b2(mb, -1.5, 1.5, -1.5, 1.5, 37.3, 37.7, GRAPHITE, top=STEEL)
    # The cross-arm and the three heads (the middle one is the real spot, code aims a light from here)
    b2(mb, -3.6, 3.6, 0.95, 1.25, 28.45, 28.75, ALU)
    for x, big in ((-2.9, False), (0.0, True), (2.9, False)):
        r = 0.72 if big else 0.5
        b2(mb, x - 0.1, x + 0.1, 1.25, 1.42, 28.15, 28.75, STEEL, skip=("-y",))
        F.cylY(mb, x, 27.8, 1.5, 2.25, r, 10, INK, cap=INK)
        F.cylY(mb, x, 27.8, 2.25, 2.29, r * 0.8, 10, INK, cap=LAMP if big else CREAM)
        b2(mb, x - 0.1, x + 0.1, 1.42, 1.51, 28.15, 28.32, STEEL)


def cross_truss(mb):
    """One arm of the cross over the floor, along Y."""
    truss(mb, "y", 0.0, 0.0, -52.0, 52.0, 1.04, 26, STEEL, brace=ALU)


def hall_wall(mb):
    """One side of the far ring: the club's dark wall, its balconies and neon fins. Base under the pit floor, run along X,
    its face to +Y, no end caps so the corners of the ring run into each other."""
    L, H, T = 45.6, 52.0, 0.9
    x0, x1 = -L / 2, L / 2
    b2(mb, x0, x1, -T, T, 0.0, H - 0.5, INDIGO, skip=("-z", "+z", "+x", "-x"))
    b2(mb, x0, x1, -T - 0.08, T + 0.08, H - 0.5, H, LILAC, top=PURPLE, skip=("+x", "-x"))
    n = 8
    each = L / n
    # Panels of a lighter colour between the fins, 3 cm proud
    for i in range(n):
        xa, xb = x0 + i * each + 0.5, x0 + (i + 1) * each - 0.5
        for za, zb, col in ((4.0, 20.0, MIDNIGHT), (22.4, 31.0, PURPLE), (33.4, 41.5, MIDNIGHT), (43.9, 50.8, PURPLE)):
            b2(mb, xa, xb, T, T + 0.03, za, zb, col, skip=("-y",))
    # Balconies: a ledge, a rail, a line of light under it
    for z, col in ((21.0, N_CYAN), (32.0, N_PINK), (42.5, N_VIOLET)):
        b2(mb, x0, x1, T, T + 1.3, z, z + 0.5, GRAPHITE, top=STEEL, skip=("-y", "+x", "-x"))
        b2(mb, x0, x1, T + 1.25, T + 1.33, z + 0.5, z + 1.25, ALU, top=col, skip=("-y", "+x", "-x", "-z"))
        b2(mb, x0, x1, T + 1.3, T + 1.36, z + 0.08, z + 0.42, col, skip=("-y", "+x", "-x"))
    # Fins of neon up the wall
    cols = (N_PINK, N_CYAN, N_PURPLE, N_CYAN)
    for i in range(1, n):
        xc = x0 + i * each
        b2(mb, xc - 0.22, xc + 0.22, T, T + 0.5, 22.0, 50.0, GRAPHITE, skip=("-y",))
        b2(mb, xc - 0.1, xc + 0.1, T + 0.5, T + 0.56, 22.0, 50.0, cols[i % 4], skip=("-y", "+z", "-z"))
    # Little lamps in rows behind the balconies
    for i in range(n):
        for k in range(3):
            xc = x0 + (i + 0.25 + 0.25 * k) * each
            for z in (25.0, 36.0, 46.5):
                b2(mb, xc - 0.28, xc + 0.28, T + 0.03, T + 0.06, z, z + 2.0, LAMP if (i + k) % 2 else GLASS, skip=("-y",))


def pit(mb):
    """The great dark dance floor far below the kill line: tiles at two heights (no shared plane), the lit ones in rings
    of diamonds. Faces up; a skirt down its sides gives it its thickness."""
    n, S = 15, 16.0
    hi, lo = 0.5, 0.38
    x0 = -n * S / 2
    colours = (N_PINK, INDIGO, N_CYAN, MIDNIGHT, N_VIOLET, INDIGO, NAVY)

    def h(i, j):
        return hi if (i + j) % 2 == 0 else lo

    for i in range(n):
        for j in range(n):
            ring = abs(i - n // 2) + abs(j - n // 2)
            col = colours[ring % len(colours)] if ring >= 2 else INK
            xa, ya = x0 + i * S, x0 + j * S
            z = h(i, j)
            mb.face([(xa, ya, z), (xa + S, ya, z), (xa + S, ya + S, z), (xa, ya + S, z)], col, hint=(0, 0, 1))
            if i < n - 1:
                za, zb = sorted((z, h(i + 1, j)))
                sgn = 1 if h(i, j) > h(i + 1, j) else -1
                mb.face([(xa + S, ya, za), (xa + S, ya + S, za), (xa + S, ya + S, zb), (xa + S, ya, zb)], INK, hint=(sgn, 0, 0))
            if j < n - 1:
                za, zb = sorted((z, h(i, j + 1)))
                sgn = 1 if h(i, j) > h(i, j + 1) else -1
                mb.face([(xa, ya + S, za), (xa + S, ya + S, za), (xa + S, ya + S, zb), (xa, ya + S, zb)], INK, hint=(0, sgn, 0))
    X = -x0
    for sx in (-1, 1):
        mb.face([(sx * X, -X, 0.0), (sx * X, X, 0.0), (sx * X, X, lo), (sx * X, -X, lo)], INK, hint=(sx, 0, 0))
        mb.face([(-X, sx * X, 0.0), (X, sx * X, 0.0), (X, sx * X, lo), (-X, sx * X, lo)], INK, hint=(0, sx, 0))


PARTS = [
    ("NumberDiamondDjBooth", booth, (23.22, 8.5, 36.49)),
    ("NumberDiamondDj", dj, (1.97, 1.08, 3.2)),
    ("NumberDiamondDjArm", arm, (0.34, 0.3, 1.5)),
    ("NumberDiamondTower", tower, (11.12, 6.0, 37.7)),
    ("NumberDiamondCross", cross_truss, (1.2, 104.0, 1.2)),
    ("NumberDiamondHallWall", hall_wall, (45.6, 3.24, 52.0)),
    ("NumberDiamondPit", pit, (240.0, 240.0, 0.5)),
]
TRI_MAX = {"NumberDiamondDjBooth": 9000, "NumberDiamondDj": 1500, "NumberDiamondDjArm": 300, "NumberDiamondTower": 4500,
           "NumberDiamondCross": 2500, "NumberDiamondHallWall": 2500, "NumberDiamondPit": 9000}
OUT_BLEND = os.path.join(F.BASE, "ArtSource", "Maps", "NumberDiamond.blend")
OUT_REPORT = os.path.join(HERE, "NumberDiamond_report.json")


def main():
    A.new_scene()
    objs = []
    for key, fn, dims in PARTS:
        mb = A.MB()
        fn(mb)
        ob = mb.build(key)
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
        rep.append({"key": key, "target": list(dims), "raw": [round(v, 2) for v in raw], "raw_centre": [round(v, 2) for v in rc],
                    "tris": tris, "tris_ok": tris <= TRI_MAX[key], "uv_in_cells": uv_ok})
    with open(OUT_REPORT, "w", encoding="utf-8") as f:
        json.dump({"count": len(objs), "parts": rep}, f, indent=1)
    print("REPORT_WRITTEN", OUT_REPORT)


if __name__ == "__main__":
    main()
