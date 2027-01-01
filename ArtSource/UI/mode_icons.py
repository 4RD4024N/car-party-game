"""Draws one 256 px logo per GameMode class: a flat slanted plate in the mode colour with a flat symbol on it. Drawn at 4x.

    python ArtSource/UI/mode_icons.py

Writes Assets/_Game/UI/Resources/ModeIcons/<ModeClass>.png.
"""
import math
import os

from PIL import Image, ImageDraw, ImageFont

SIZE = 256
SS = 4
S = SIZE * SS
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '..', '..', 'Assets', '_Game', 'UI', 'Resources', 'ModeIcons')
FONT = os.path.join(HERE, '..', '..', 'Assets', '_Game', 'UI', 'Fonts', 'BarlowCondensed-ExtraBoldItalic.ttf')

# keep in step with ModeCard.LookOf
ACCENTS = {
    'RaceMode': 'FFC72C', 'StuntRaceMode': 'FF8A1F', 'CombatRaceMode': 'E63B2E', 'DerbyMode': 'A65A2E',
    'SumoMode': 'D94F70', 'KingCarMode': 'B5179E', 'DriftMode': 'FF7BC5', 'BombMode': '8E5BD9',
    'KingOfTheHillMode': '4B56D2', 'NightHuntMode': '9AA6C8', 'CopsAndRobbersMode': '2F7BEA',
    'TrafficHuntMode': '4F6D8A', 'SpleefMode': '9ADCFF', 'TronMode': '00E5FF', 'PaintMode': '00A896',
    'FootballMode': '3DBE5A', 'RedLightMode': '3F7F6E', 'MineRaceMode': 'B9A44C', 'LabyrinthMode': 'C9A27E',
    'NumberFloorMode': 'FFB4A2', 'DynoMode': 'C3CBD3', 'CaptureTheFlagMode': 'F6F1E3', 'ParkingMode': '1E9BD7',
    'ValetMode': '2B3A67', 'CurlingMode': 'C8102E', 'BowlingMode': 'E0218A', 'LavaMode': 'FF5A00',
}
DARK_PLATE = {'NightHuntMode', 'TronMode'}

PAPER = (255, 255, 255, 255)
CHARCOAL = (24, 26, 36, 255)
RED = (226, 58, 46, 255)
BLUE = (47, 123, 234, 255)
YELLOW = (255, 199, 44, 255)
GREEN = (61, 190, 90, 255)
ORANGE = (255, 138, 31, 255)
NAVY = (18, 34, 92, 255)

# set per logo in draw_all
ACC = CHARCOAL
WHITE = PAPER
INK = CHARCOAL


def rgb(hexstr, a=255):
    return tuple(int(hexstr[i:i + 2], 16) for i in (0, 2, 4)) + (a,)


def luminance(c):
    def lin(v):
        v /= 255.0
        return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4
    return 0.2126 * lin(c[0]) + 0.7152 * lin(c[1]) + 0.0722 * lin(c[2])


def u(v):
    return v * S / 100.0


def P(*xy):
    return [u(v) for v in xy]


PLATE = (14, 4, 98, 4, 86, 96, 2, 96)


def tile(_color=None, _light=None):
    img = Image.new('RGBA', (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.polygon(P(*PLATE), fill=ACC)
    # darker foot: weight, not gloss
    foot = tuple(int(v * 0.72) for v in ACC[:3]) + (255,)
    d.polygon(P(3.04, 91, 86.65, 91, 86, 96, 2, 96), fill=foot)
    return img, d


def plate_mask():
    mask = Image.new('L', (S, S), 0)
    ImageDraw.Draw(mask).polygon(P(*PLATE), fill=255)
    return mask


def soft(img, draw):
    """Semi-transparent shapes blended over the icon (ImageDraw alone replaces pixels)."""
    layer = Image.new('RGBA', (S, S), (0, 0, 0, 0))
    draw(ImageDraw.Draw(layer))
    img.alpha_composite(layer)


def save(img, name):
    os.makedirs(OUT, exist_ok=True)
    alpha = Image.composite(img.split()[3], Image.new('L', (S, S), 0), plate_mask())
    img.putalpha(alpha)
    img.resize((SIZE, SIZE), Image.LANCZOS).save(os.path.join(OUT, name + '.png'))


def car(d, cx, cy, angle, length, color=None, window=None):
    color = WHITE if color is None else color
    window = INK if window is None else window
    a = math.radians(angle)
    fx, fy = math.sin(a), -math.cos(a)
    rx, ry = -fy, fx
    w = length * 0.55

    def at(f, r):
        return (u(cx + fx * f + rx * r), u(cy + fy * f + ry * r))

    body = [at(length / 2, -w / 2 * 0.8), at(length / 2, w / 2 * 0.8), at(length / 2 * 0.8, w / 2),
            at(-length / 2, w / 2), at(-length / 2, -w / 2), at(length / 2 * 0.8, -w / 2)]
    d.polygon(body, fill=color)
    d.polygon([at(length * 0.22, -w * 0.36), at(length * 0.22, w * 0.36), at(length * 0.02, w * 0.4), at(length * 0.02, -w * 0.4)], fill=window)
    d.polygon([at(-length * 0.28, -w * 0.34), at(-length * 0.28, w * 0.34), at(-length * 0.4, w * 0.34), at(-length * 0.4, -w * 0.34)], fill=window)


def text(d, xy, value, size, fill, anchor='mm'):
    d.text((u(xy[0]), u(xy[1])), value, font=ImageFont.truetype(FONT, int(u(size))), fill=fill, anchor=anchor)



def race():
    img, d = tile()
    d.line(P(26, 86, 26, 16), fill=WHITE, width=int(u(6)))
    cols, rows, x0, y0, cw, ch = 5, 4, 29, 16, 11, 9
    for r in range(rows):
        for c in range(cols):
            wave = math.sin(c * 0.9) * 2.5
            color = WHITE if (r + c) % 2 == 0 else INK
            x, y = x0 + c * cw, y0 + r * ch + wave
            d.polygon(P(x, y, x + cw, y + math.sin((c + 1) * 0.9) * 2.5 - wave, x + cw, y + ch + math.sin((c + 1) * 0.9) * 2.5 - wave, x, y + ch), fill=color)
    save(img, 'RaceMode')


def combat_race():
    img, d = tile()
    d.polygon(P(18, 82, 30, 60, 40, 70), fill=YELLOW)
    d.polygon(P(22, 78, 31, 66, 36, 71), fill=ORANGE)
    body = P(34, 66, 64, 36, 76, 24, 84, 16, 80, 30, 70, 46, 40, 72)
    d.polygon(body, fill=WHITE)
    d.polygon(P(84, 16, 76, 24, 80, 30), fill=RED)
    d.polygon(P(44, 56, 34, 50, 28, 60, 38, 62), fill=WHITE)
    d.polygon(P(52, 64, 58, 74, 48, 80, 46, 70), fill=WHITE)
    d.ellipse(P(60, 32, 70, 42), fill=BLUE)
    save(img, 'CombatRaceMode')


def sumo():
    img, d = tile()
    d.ellipse(P(12, 12, 88, 88), outline=WHITE, width=int(u(6)))
    soft(img, lambda o: o.ellipse(P(22, 22, 78, 78), fill=(255, 255, 255, 60)))
    car(d, 36, 54, 90, 26, WHITE)
    car(d, 64, 46, 270, 26, INK, WHITE)
    for k in range(3):
        d.line(P(47 + k * 3, 40, 53 + k * 3, 60), fill=YELLOW, width=int(u(2.5)))
    save(img, 'SumoMode')


def bomb():
    img, d = tile()
    d.ellipse(P(18, 30, 74, 86), fill=INK)
    d.ellipse(P(28, 40, 40, 52), fill=(90, 92, 110, 255))
    d.rectangle(P(48, 24, 60, 34), fill=INK)
    d.arc(P(54, 6, 84, 36), start=180, end=280, fill=WHITE, width=int(u(3.5)))
    cx, cy = 78, 14
    for k in range(8):
        a = k * math.pi / 4
        d.line(P(cx + math.cos(a) * 3, cy + math.sin(a) * 3, cx + math.cos(a) * 10, cy + math.sin(a) * 10), fill=YELLOW, width=int(u(3)))
    d.ellipse(P(cx - 4, cy - 4, cx + 4, cy + 4), fill=ORANGE)
    save(img, 'BombMode')


def king():
    img, d = tile()
    d.polygon(P(16, 70, 12, 30, 32, 48, 50, 18, 68, 48, 88, 30, 84, 70), fill=YELLOW)
    d.rectangle(P(16, 72, 84, 84), fill=YELLOW)
    for x in (12, 50, 88):
        d.ellipse(P(x - 6, 24 if x != 50 else 12, x + 6, 36 if x != 50 else 24), fill=YELLOW)
    d.ellipse(P(44, 54, 56, 66), fill=RED)
    d.ellipse(P(24, 58, 32, 66), fill=BLUE)
    d.ellipse(P(68, 58, 76, 66), fill=BLUE)
    save(img, 'KingOfTheHillMode')


def football():
    img, d = tile()
    d.ellipse(P(16, 16, 84, 84), fill=PAPER)
    cx, cy = 50, 50

    def pent(x, y, r, rot):
        return [(u(x + r * math.cos(rot + k * 2 * math.pi / 5)), u(y + r * math.sin(rot + k * 2 * math.pi / 5))) for k in range(5)]
    d.polygon(pent(cx, cy, 12, -math.pi / 2), fill=CHARCOAL)
    for k in range(5):
        a = -math.pi / 2 + k * 2 * math.pi / 5
        x, y = cx + math.cos(a) * 29, cy + math.sin(a) * 29
        d.polygon(pent(x, y, 9, a + math.pi), fill=CHARCOAL)
        d.line(P(cx + math.cos(a) * 12, cy + math.sin(a) * 12, x - math.cos(a) * 6, y - math.sin(a) * 6), fill=CHARCOAL, width=int(u(2.5)))
    mask = Image.new('L', (S, S), 0)
    ImageDraw.Draw(mask).ellipse(P(16, 16, 84, 84), fill=255)
    base, _ = tile()
    base.paste(img, (0, 0), mask)
    ImageDraw.Draw(base).ellipse(P(16, 16, 84, 84), outline=CHARCOAL, width=int(u(2)))
    save(base, 'FootballMode')


def cops():
    img, d = tile()
    d.pieslice(P(26, 22, 74, 70), 180, 270, fill=RED)
    d.pieslice(P(26, 22, 74, 70), 270, 360, fill=NAVY)
    d.rectangle(P(26, 46, 74, 50), fill=WHITE)
    d.rounded_rectangle(P(20, 50, 80, 64), radius=u(3), fill=WHITE)
    for k, color in ((-1, RED), (1, NAVY)):
        for a in (20, 45, 70):
            r = math.radians(a)
            x0, y0 = 50 + k * math.cos(r) * 30, 46 - math.sin(r) * 30
            x1, y1 = 50 + k * math.cos(r) * 42, 46 - math.sin(r) * 42
            d.line(P(x0, y0, x1, y1), fill=color, width=int(u(4)))
    d.ellipse(P(58, 68, 82, 92), fill=YELLOW)
    d.polygon(P(64, 70, 76, 70, 72, 64, 68, 64), fill=YELLOW)
    text(d, (70, 81), '$', 16, INK)
    save(img, 'CopsAndRobbersMode')


def flags():
    img, d = tile()
    soft(img, lambda o: o.ellipse(P(18, 82, 82, 94), fill=(0, 0, 0, 60)))
    d.line(P(24, 88, 64, 16), fill=WHITE, width=int(u(5)))
    d.polygon(P(63, 17, 92, 26, 57, 38), fill=RED)
    d.line(P(76, 88, 36, 16), fill=WHITE, width=int(u(5)))
    d.polygon(P(37, 17, 8, 26, 43, 38), fill=BLUE)
    for x in (64, 36):
        d.ellipse(P(x - 3.5, 12, x + 3.5, 19), fill=YELLOW)
    save(img, 'CaptureTheFlagMode')


def dyno():
    img, d = tile()
    d.pieslice(P(12, 20, 88, 96), 180, 360, fill=WHITE)
    d.pieslice(P(20, 28, 80, 88), 180, 360, fill=INK)
    for k in range(9):
        a = math.radians(180 + k * 22.5)
        d.line(P(50 + math.cos(a) * 24, 58 + math.sin(a) * 24, 50 + math.cos(a) * 29, 58 + math.sin(a) * 29),
               fill=RED if k >= 7 else WHITE, width=int(u(2.5)))
    a = math.radians(305)
    d.line(P(50, 58, 50 + math.cos(a) * 26, 58 + math.sin(a) * 26), fill=ORANGE, width=int(u(4)))
    d.ellipse(P(45, 53, 55, 63), fill=ORANGE)
    d.rounded_rectangle(P(30, 70, 70, 86), radius=u(4), fill=ORANGE)
    text(d, (50, 78.5), 'RPM', 10, INK)
    save(img, 'DynoMode')


def labyrinth():
    img, d = tile()
    w = int(u(5))
    lines = [
        (16, 16, 84, 16), (16, 16, 16, 84), (16, 84, 70, 84), (84, 16, 84, 70),
        (30, 30, 70, 30), (30, 30, 30, 70), (30, 70, 56, 70), (70, 30, 70, 56),
        (44, 44, 56, 44), (44, 44, 44, 56), (56, 56, 70, 56), (56, 70, 56, 84),
        (16, 50, 22, 50), (70, 70, 84, 70),
    ]
    for x0, y0, x1, y1 in lines:
        d.line(P(x0, y0, x1, y1), fill=WHITE, width=w)
        for x, y in ((x0, y0), (x1, y1)):
            d.ellipse(P(x - 2.5, y - 2.5, x + 2.5, y + 2.5), fill=WHITE)
    d.polygon(P(74, 92, 84, 77, 94, 92), fill=GREEN)
    d.ellipse(P(47, 47, 53, 53), fill=YELLOW)
    save(img, 'LabyrinthMode')


def number_floor():
    img, d = tile()
    colors = [(255, 90, 80, 255), (70, 170, 255, 255), (90, 210, 110, 255), (255, 200, 50, 255)]
    for i in range(4):
        x, y = 14 + (i % 2) * 38, 14 + (i // 2) * 38
        d.rounded_rectangle(P(x, y, x + 34, y + 34), radius=u(5), fill=colors[i])
        text(d, (x + 17, y + 18), str(i + 1), 26, WHITE)
    save(img, 'NumberFloorMode')


def spleef():
    img, d = tile()
    for r in range(3):
        for c in range(3):
            x, y = 14 + c * 25, 14 + r * 25
            if (r, c) == (2, 1):
                continue
            if (r, c) == (1, 2):
                soft(img, lambda o, x=x, y=y: o.rounded_rectangle(P(x, y, x + 22, y + 22), radius=u(3), fill=WHITE[:3] + (120,)))
                d.line(P(x + 4, y + 3, x + 11, y + 12, x + 8, y + 19), fill=INK, width=int(u(1.8)))
                continue
            d.rounded_rectangle(P(x, y, x + 22, y + 22), radius=u(3), fill=WHITE)
    soft(img, lambda o: o.polygon(P(43, 80, 58, 76, 62, 90, 47, 95), fill=WHITE[:3] + (120,)))
    for k in range(3):
        d.line(P(42 + k * 8, 66, 42 + k * 8, 72), fill=WHITE, width=int(u(2)))
    save(img, 'SpleefMode')


def stunt():
    img, d = tile()
    d.ellipse(P(26, 12, 74, 60), outline=WHITE, width=int(u(7)))
    d.line(P(8, 72, 50, 60), fill=WHITE, width=int(u(7)))
    d.line(P(50, 60, 92, 72), fill=WHITE, width=int(u(7)))
    d.rectangle(P(38, 54, 62, 66), fill=ACC)
    d.line(P(30, 64, 70, 64), fill=WHITE, width=int(u(7)))
    car(d, 72, 26, 160, 18, INK, WHITE)
    for k in range(3):
        d.line(P(16 + k * 7, 86, 22 + k * 7, 80), fill=YELLOW, width=int(u(3)))
    save(img, 'StuntRaceMode')


def night_hunt():
    img, d = tile()
    soft(img, lambda o: o.polygon(P(16, 84, 74, 30, 94, 62), fill=(255, 245, 200, 60)))
    soft(img, lambda o: o.polygon(P(16, 84, 70, 40, 86, 60), fill=(255, 245, 200, 50)))
    for y, a in ((34, 40), (52, 55), (70, 40)):
        soft(img, lambda o, y=y, a=a: o.rounded_rectangle(P(4, y, 96, y + 7), radius=u(3.5), fill=(170, 180, 200, a)))
    for x in (60, 76):
        soft(img, lambda o, x=x: o.ellipse(P(x - 9, 25, x + 9, 41), fill=(255, 40, 30, 70)))
        d.polygon(P(x - 6, 33, x, 29, x + 6, 33, x, 36), fill=(255, 60, 40, 255))
        d.ellipse(P(x - 1.5, 31.5, x + 1.5, 34.5), fill=(255, 220, 160, 255))
    d.rounded_rectangle(P(8, 80, 20, 90), radius=u(2), fill=(255, 236, 170, 255))
    save(img, 'NightHuntMode')


def paint():
    img, d = tile()
    for (x, y, r, c) in ((30, 30, 17, RED), (72, 28, 14, BLUE), (26, 74, 13, YELLOW), (74, 72, 18, GREEN)):
        d.ellipse(P(x - r, y - r, x + r, y + r), fill=c)
        for k in range(6):
            a = k * math.pi / 3 + r
            d.ellipse(P(x + math.cos(a) * (r + 4) - 3, y + math.sin(a) * (r + 4) - 3, x + math.cos(a) * (r + 4) + 3, y + math.sin(a) * (r + 4) + 3), fill=c)
    d.line(P(12, 52, 64, 52), fill=WHITE, width=int(u(12)))
    car(d, 70, 52, 90, 24, INK, WHITE)
    save(img, 'PaintMode')


def red_light():
    """Medusa: a pale face, snakes for hair, eyes alight."""
    img, d = tile()
    stone, shade, snake = (226, 219, 200, 255), (186, 178, 158, 255), (24, 52, 46, 255)
    def worm(points, r):
        for (x0, y0), (x1, y1) in zip(points, points[1:]):
            for k in range(9):
                x, y = x0 + (x1 - x0) * k / 8, y0 + (y1 - y0) * k / 8
                d.ellipse(P(x - r, y - r, x + r, y + r), fill=snake)
        x, y = points[-1]
        d.ellipse(P(x - r * 1.5, y - r * 1.5, x + r * 1.5, y + r * 1.5), fill=snake)
        d.ellipse(P(x - 1.1, y - 1.1, x + 1.1, y + 1.1), fill=(200, 130, 255, 255))
    for a, long, bend in ((-172, 30, 9), (-150, 33, -8), (-127, 33, 8), (-103, 34, -7), (-77, 34, 7), (-53, 33, -8), (-30, 33, 8), (-8, 30, -9)):
        t = math.radians(a)
        long *= 0.84
        ux, uy = math.cos(t), math.sin(t)
        worm([(50 + ux * (14 + long * k / 10) - uy * bend * 0.55 * math.sin(k * 0.63), 50 + uy * (14 + long * k / 10) + ux * bend * 0.55 * math.sin(k * 0.63)) for k in range(11)], 3.4)
    d.polygon([v for k in range(48) for v in P(50 + 21 * math.cos(k * math.pi / 24) * (1 if k > 24 else 1 - 0.3 * math.sin(k * math.pi / 24) ** 2),
                                               56 + (31 if k <= 24 else 27) * math.sin(k * math.pi / 24))], fill=stone)
    d.polygon(P(50, 50, 54, 67, 46, 67), fill=shade)
    d.polygon(P(41, 76, 46, 73.5, 50, 75, 54, 73.5, 59, 76, 50, 79.5), fill=(120, 74, 92, 255))
    violet = (168, 84, 255, 255)
    for q in (-1, 1):
        x = 50 + q * 10
        soft(img, lambda o, x=x: o.ellipse(P(x - 9.5, 43, x + 9.5, 61), fill=(178, 84, 255, 90)))
        d.polygon(P(x - 7.5, 52 - q * 2.6, x - q * 1, 47.5, x + 7.5, 52 + q * -2.6, x, 57), fill=violet)
        d.line(P(x - q * 8.5, 48.5, x + q * 8, 41), fill=snake, width=int(u(2.6)))
        d.ellipse(P(x - 1.6, 47.5, x + 1.6, 54.5), fill=CHARCOAL)
    save(img, 'RedLightMode')


def drift():
    img, d = tile()
    for k, (x, y, r) in enumerate(((22, 70, 14), (34, 80, 11), (14, 54, 9))):
        soft(img, lambda o, x=x, y=y, r=r: o.ellipse(P(x - r, y - r, x + r, y + r), fill=(255, 255, 255, 150)))
    d.arc(P(18, 18, 98, 98), start=150, end=260, fill=INK, width=int(u(4)))
    d.arc(P(28, 28, 88, 88), start=150, end=260, fill=INK, width=int(u(4)))
    car(d, 56, 40, 125, 30, WHITE, INK)
    text(d, (74, 80), 'x5', 20, WHITE)
    save(img, 'DriftMode')


def tron():
    img, d = tile()
    for t in range(14, 90, 12):
        d.line(P(t, 6, t, 94), fill=(30, 80, 120, 255), width=int(u(0.8)))
        d.line(P(6, t, 94, t), fill=(30, 80, 120, 255), width=int(u(0.8)))
    cyan, pink = (60, 230, 255, 255), (255, 70, 200, 255)
    d.line(P(12, 80, 12, 30, 50, 30, 50, 60, 70, 60), fill=cyan, width=int(u(5)), joint='curve')
    d.line(P(90, 20, 90, 44, 64, 44, 64, 16, 30, 16), fill=pink, width=int(u(5)), joint='curve')
    car(d, 76, 60, 90, 16, cyan, INK)
    car(d, 24, 16, 270, 16, pink, INK)
    save(img, 'TronMode')


def traffic_hunt():
    img, d = tile()
    for (x, y, a, c) in ((22, 30, 90, WHITE), (78, 30, 270, (255, 220, 120, 255)), (22, 70, 90, (190, 220, 255, 255)), (78, 70, 270, WHITE)):
        car(d, x, y, a, 22, c)
    d.ellipse(P(32, 32, 68, 68), outline=WHITE, width=int(u(6)))
    d.line(P(62, 62, 84, 84), fill=WHITE, width=int(u(8)))
    text(d, (50, 50), '?', 22, WHITE)
    save(img, 'TrafficHuntMode')


def parking():
    img, d = tile()
    d.rounded_rectangle(P(16, 14, 84, 86), radius=u(12), outline=WHITE, width=int(u(6)))
    text(d, (50, 50), 'P', 64, WHITE)
    save(img, 'ParkingMode')


def derby():
    img, d = tile()
    car(d, 32, 56, 60, 30, WHITE)
    car(d, 68, 44, 240, 30, INK, WHITE)
    for k in range(8):
        a = k * math.pi / 4
        d.line(P(50 + math.cos(a) * 6, 50 + math.sin(a) * 6, 50 + math.cos(a) * 16, 50 + math.sin(a) * 16), fill=YELLOW, width=int(u(3.5)))
    d.ellipse(P(45, 45, 55, 55), fill=ORANGE)
    save(img, 'DerbyMode')


def king_car():
    img, d = tile()
    d.polygon(P(26, 44, 22, 18, 38, 30, 50, 12, 62, 30, 78, 18, 74, 44), fill=YELLOW)
    car(d, 50, 68, 0, 34, WHITE)
    save(img, 'KingCarMode')


def mine_race():
    img, d = tile()
    for r in range(4):
        for c in range(4):
            x, y = 12 + c * 20, 12 + r * 20
            d.rectangle(P(x, y, x + 18, y + 18), outline=(80, 64, 40, 255), width=int(u(1.5)))
    d.ellipse(P(30, 34, 70, 74), fill=CHARCOAL)
    d.rectangle(P(46, 26, 54, 36), fill=CHARCOAL)
    for k in range(8):
        a = k * math.pi / 4
        d.line(P(50 + math.cos(a) * 20, 54 + math.sin(a) * 20, 50 + math.cos(a) * 26, 54 + math.sin(a) * 26), fill=CHARCOAL, width=int(u(4)))
    d.ellipse(P(40, 42, 48, 50), fill=RED)
    save(img, 'MineRaceMode')


def valet():
    img, d = tile()
    # headlights cutting the dark toward a green bay
    soft(img, lambda s: s.polygon(P(40, 66, 60, 66, 84, 14, 16, 14), fill=(255, 236, 160, 90)))
    d.line(P(30, 16, 30, 42), fill=GREEN, width=int(u(5)))
    d.line(P(70, 16, 70, 42), fill=GREEN, width=int(u(5)))
    d.line(P(30, 16, 70, 16), fill=GREEN, width=int(u(5)))
    car(d, 50, 74, 0, 30, WHITE)
    save(img, 'ValetMode')


def curling():
    img, d = tile()
    # house rings from above, stone in front
    for r, c in ((34, WHITE), (24, BLUE), (14, WHITE), (6, INK)):
        d.ellipse(P(50 - r, 40 - r * 0.55, 50 + r, 40 + r * 0.55), fill=c)
    d.ellipse(P(26, 50, 74, 86), fill=(70, 74, 86, 255))
    d.rectangle(P(26, 64, 74, 72), fill=YELLOW)
    d.rounded_rectangle(P(40, 46, 60, 54), radius=u(3), fill=INK)
    save(img, 'CurlingMode')


def pin(d, cx, top, h, body, stripe):
    w = h * 0.36
    d.ellipse(P(cx - w * 0.5, top + h * 0.38, cx + w * 0.5, top + h), fill=body)
    d.rounded_rectangle(P(cx - w * 0.22, top + h * 0.18, cx + w * 0.22, top + h * 0.5), radius=u(w * 0.1), fill=body)
    d.ellipse(P(cx - w * 0.3, top, cx + w * 0.3, top + h * 0.26), fill=body)
    d.rectangle(P(cx - w * 0.23, top + h * 0.3, cx + w * 0.23, top + h * 0.35), fill=stripe)


def bowling():
    img, d = tile()
    # three giant pins at the back, a car rolling in at them
    for cx, top in ((32, 12), (68, 12), (50, 16)):
        pin(d, cx, top, 42, PAPER, RED)
    car(d, 50, 76, 0, 28, YELLOW)
    save(img, 'BowlingMode')


def lava():
    img, d = tile()
    # a stepped mound, lava rising up it, a car on top
    stone = (92, 78, 70, 255)
    lip = (236, 222, 200, 255)
    for half, top in ((40, 66), (28, 52), (16, 38)):
        d.rectangle(P(50 - half, top, 50 + half, 92), fill=stone)
        d.rectangle(P(50 - half, top, 50 + half, top + 2), fill=lip)
    d.polygon(P(4, 74, 20, 70, 36, 75, 52, 70, 68, 75, 84, 70, 98, 73, 98, 96, 2, 96), fill=YELLOW)
    d.polygon(P(4, 80, 22, 76, 40, 81, 58, 76, 76, 81, 98, 77, 98, 96, 2, 96), fill=(200, 40, 16, 255))
    car(d, 50, 28, 90, 22, WHITE)
    save(img, 'LavaMode')


NAMES = {
    'race': 'RaceMode', 'combat_race': 'CombatRaceMode', 'sumo': 'SumoMode', 'bomb': 'BombMode', 'king': 'KingOfTheHillMode',
    'football': 'FootballMode', 'cops': 'CopsAndRobbersMode', 'flags': 'CaptureTheFlagMode', 'dyno': 'DynoMode',
    'labyrinth': 'LabyrinthMode', 'number_floor': 'NumberFloorMode', 'spleef': 'SpleefMode', 'stunt': 'StuntRaceMode',
    'night_hunt': 'NightHuntMode', 'paint': 'PaintMode', 'red_light': 'RedLightMode', 'drift': 'DriftMode', 'tron': 'TronMode',
    'traffic_hunt': 'TrafficHuntMode', 'parking': 'ParkingMode', 'derby': 'DerbyMode', 'king_car': 'KingCarMode',
    'mine_race': 'MineRaceMode', 'valet': 'ValetMode', 'curling': 'CurlingMode', 'bowling': 'BowlingMode', 'lava': 'LavaMode',
}


def draw_all():
    global ACC, WHITE, INK
    for draw in (race, combat_race, sumo, bomb, king, football, cops, flags, dyno, labyrinth, number_floor, spleef, stunt, night_hunt,
                 paint, red_light, drift, tron, traffic_hunt, parking, derby, king_car, mine_race, valet, curling, bowling, lava):
        name = NAMES[draw.__name__]
        accent = rgb(ACCENTS[name])
        ACC = tuple(int(v * 0.22) for v in accent[:3]) + (255,) if name in DARK_PLATE else accent
        # white unless ink reads clearly better
        lum = luminance(ACC)
        on_white = 1.05 / (lum + 0.05)
        on_ink = (lum + 0.05) / (luminance(CHARCOAL) + 0.05)
        WHITE, INK = (PAPER, CHARCOAL) if on_white >= on_ink * 0.75 else (CHARCOAL, PAPER)
        draw()


if __name__ == '__main__':
    draw_all()
    print('mode icons in', os.path.normpath(OUT))
