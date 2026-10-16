"""Draws the mini games' logos for the room's mode list (GameUI): one 256 px PNG per GameMode class, a rounded
tile in the mode's colour with a white symbol. Drawn four times larger and scaled down, for smooth edges.

    python ArtSource/UI/mode_icons.py            (from the project folder)

Writes Assets/_Game/UI/Resources/ModeIcons/<ModeClass>.png (GameUI loads them by the mode's class name).
"""
import math
import os

from PIL import Image, ImageDraw, ImageFont

SIZE = 256
SS = 4                      # supersampling
S = SIZE * SS               # drawing canvas
OUT = os.path.join(os.path.dirname(__file__), '..', '..', 'Assets', '_Game', 'UI', 'Resources', 'ModeIcons')
FONT = 'C:/Windows/Fonts/arialbd.ttf'

WHITE = (255, 255, 255, 255)
INK = (24, 26, 36, 255)
RED = (232, 64, 52, 255)
BLUE = (48, 120, 240, 255)
YELLOW = (255, 200, 46, 255)
GREEN = (70, 190, 90, 255)
ORANGE = (255, 140, 40, 255)


def u(v):
    """Units of a 100-wide icon to canvas pixels."""
    return v * S / 100.0


def P(*xy):
    return [u(v) for v in xy]


def tile(color, light):
    img = Image.new('RGBA', (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle(P(2, 2, 98, 98), radius=u(20), fill=color)
    # A lighter top half: a hint of depth.
    glow = Image.new('RGBA', (S, S), (0, 0, 0, 0))
    ImageDraw.Draw(glow).rounded_rectangle(P(2, 2, 98, 52), radius=u(20), fill=light)
    mask = Image.new('L', (S, S), 0)
    ImageDraw.Draw(mask).rounded_rectangle(P(2, 2, 98, 98), radius=u(20), fill=70)
    img.paste(glow, (0, 0), Image.composite(mask, Image.new('L', (S, S), 0), glow.split()[3]))
    return img, ImageDraw.Draw(img)


def soft(img, draw):
    """Semi-transparent shapes, blended over the icon (ImageDraw alone would replace the pixels under them)."""
    layer = Image.new('RGBA', (S, S), (0, 0, 0, 0))
    draw(ImageDraw.Draw(layer))
    img.alpha_composite(layer)


def save(img, name):
    os.makedirs(OUT, exist_ok=True)
    img.resize((SIZE, SIZE), Image.LANCZOS).save(os.path.join(OUT, name + '.png'))


def car(d, cx, cy, angle, length, color=WHITE, window=INK):
    """A car seen from above, nose toward angle (degrees, 0 = up)."""
    a = math.radians(angle)
    fx, fy = math.sin(a), -math.cos(a)        # forward
    rx, ry = -fy, fx                          # right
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


# ---------------------------------------------------------------- the logos

def race():
    img, d = tile((40, 150, 80, 255), (120, 220, 140, 255))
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
    img, d = tile((200, 50, 40, 255), (255, 130, 90, 255))
    # A rocket climbing to the right, its flame behind.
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
    img, d = tile((210, 120, 40, 255), (255, 190, 100, 255))
    d.ellipse(P(12, 12, 88, 88), outline=WHITE, width=int(u(6)))
    soft(img, lambda o: o.ellipse(P(22, 22, 78, 78), fill=(255, 255, 255, 60)))
    car(d, 36, 54, 90, 26, WHITE)
    car(d, 64, 46, 270, 26, INK, WHITE)
    for k in range(3):     # the shove between them
        d.line(P(47 + k * 3, 40, 53 + k * 3, 60), fill=YELLOW, width=int(u(2.5)))
    save(img, 'SumoMode')


def bomb():
    img, d = tile((90, 50, 150, 255), (160, 120, 220, 255))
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
    img, d = tile((40, 80, 170, 255), (110, 150, 240, 255))
    d.polygon(P(16, 70, 12, 30, 32, 48, 50, 18, 68, 48, 88, 30, 84, 70), fill=YELLOW)
    d.rectangle(P(16, 72, 84, 84), fill=YELLOW)
    for x in (12, 50, 88):
        d.ellipse(P(x - 6, 24 if x != 50 else 12, x + 6, 36 if x != 50 else 24), fill=YELLOW)
    d.ellipse(P(44, 54, 56, 66), fill=RED)
    d.ellipse(P(24, 58, 32, 66), fill=BLUE)
    d.ellipse(P(68, 58, 76, 66), fill=BLUE)
    save(img, 'KingOfTheHillMode')


def football():
    img, d = tile((40, 140, 70, 255), (110, 210, 120, 255))
    d.ellipse(P(16, 16, 84, 84), fill=WHITE)
    cx, cy = 50, 50

    def pent(x, y, r, rot):
        return [(u(x + r * math.cos(rot + k * 2 * math.pi / 5)), u(y + r * math.sin(rot + k * 2 * math.pi / 5))) for k in range(5)]
    d.polygon(pent(cx, cy, 12, -math.pi / 2), fill=INK)
    for k in range(5):
        a = -math.pi / 2 + k * 2 * math.pi / 5
        x, y = cx + math.cos(a) * 29, cy + math.sin(a) * 29
        d.polygon(pent(x, y, 9, a + math.pi), fill=INK)
        d.line(P(cx + math.cos(a) * 12, cy + math.sin(a) * 12, x - math.cos(a) * 6, y - math.sin(a) * 6), fill=INK, width=int(u(2.5)))
    # Cut the patches at the ball's edge.
    mask = Image.new('L', (S, S), 0)
    ImageDraw.Draw(mask).ellipse(P(16, 16, 84, 84), fill=255)
    base, _ = tile((40, 140, 70, 255), (110, 210, 120, 255))
    base.paste(img, (0, 0), mask)
    ImageDraw.Draw(base).ellipse(P(16, 16, 84, 84), outline=INK, width=int(u(2)))
    save(base, 'FootballMode')


def cops():
    img, d = tile((30, 40, 80, 255), (80, 100, 160, 255))
    # A siren: red and blue halves, rays out of it.
    d.pieslice(P(26, 22, 74, 70), 180, 270, fill=RED)
    d.pieslice(P(26, 22, 74, 70), 270, 360, fill=BLUE)
    d.rectangle(P(26, 46, 74, 50), fill=WHITE)
    d.rounded_rectangle(P(20, 50, 80, 64), radius=u(3), fill=WHITE)
    for k, color in ((-1, RED), (1, BLUE)):
        for a in (20, 45, 70):
            r = math.radians(a)
            x0, y0 = 50 + k * math.cos(r) * 30, 46 - math.sin(r) * 30
            x1, y1 = 50 + k * math.cos(r) * 42, 46 - math.sin(r) * 42
            d.line(P(x0, y0, x1, y1), fill=color, width=int(u(4)))
    # A money bag beside it.
    d.ellipse(P(58, 68, 82, 92), fill=YELLOW)
    d.polygon(P(64, 70, 76, 70, 72, 64, 68, 64), fill=YELLOW)
    text(d, (70, 81), '$', 16, INK)
    save(img, 'CopsAndRobbersMode')


def flags():
    img, d = tile((30, 130, 130, 255), (100, 200, 200, 255))
    # Two flags crossed: Kırmızı's leaning right, Mavi's left.
    soft(img, lambda o: o.ellipse(P(18, 82, 82, 94), fill=(0, 0, 0, 60)))
    d.line(P(24, 88, 64, 16), fill=WHITE, width=int(u(5)))
    d.polygon(P(63, 17, 92, 26, 57, 38), fill=RED)
    d.line(P(76, 88, 36, 16), fill=WHITE, width=int(u(5)))
    d.polygon(P(37, 17, 8, 26, 43, 38), fill=BLUE)
    for x in (64, 36):
        d.ellipse(P(x - 3.5, 12, x + 3.5, 19), fill=YELLOW)
    save(img, 'CaptureTheFlagMode')


def dyno():
    img, d = tile((60, 62, 74, 255), (120, 124, 140, 255))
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
    img, d = tile((110, 80, 50, 255), (180, 140, 100, 255))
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
    d.polygon(P(74, 92, 84, 77, 94, 92), fill=GREEN)     # the way out
    d.ellipse(P(47, 47, 53, 53), fill=YELLOW)           # you
    save(img, 'LabyrinthMode')


def number_floor():
    img, d = tile((70, 60, 160, 255), (140, 130, 230, 255))
    colors = [(255, 90, 80, 255), (70, 170, 255, 255), (90, 210, 110, 255), (255, 200, 50, 255)]
    for i in range(4):
        x, y = 14 + (i % 2) * 38, 14 + (i // 2) * 38
        d.rounded_rectangle(P(x, y, x + 34, y + 34), radius=u(5), fill=colors[i])
        text(d, (x + 17, y + 18), str(i + 1), 26, WHITE)
    save(img, 'NumberFloorMode')


def spleef():
    img, d = tile((40, 120, 180, 255), (110, 190, 240, 255))
    for r in range(3):
        for c in range(3):
            x, y = 14 + c * 25, 14 + r * 25
            if (r, c) == (2, 1):
                continue
            if (r, c) == (1, 2):      # cracked
                soft(img, lambda o, x=x, y=y: o.rounded_rectangle(P(x, y, x + 22, y + 22), radius=u(3), fill=(255, 255, 255, 150)))
                d.line(P(x + 4, y + 3, x + 11, y + 12, x + 8, y + 19), fill=INK, width=int(u(1.8)))
                continue
            d.rounded_rectangle(P(x, y, x + 22, y + 22), radius=u(3), fill=WHITE)
    # The missing tile, falling (tilted, smaller, lower).
    soft(img, lambda o: o.polygon(P(43, 80, 58, 76, 62, 90, 47, 95), fill=(255, 255, 255, 130)))
    for k in range(3):
        d.line(P(42 + k * 8, 66, 42 + k * 8, 72), fill=WHITE, width=int(u(2)))
    save(img, 'SpleefMode')


def stunt():
    img, d = tile((240, 120, 30, 255), (255, 190, 100, 255))
    d.ellipse(P(26, 12, 74, 60), outline=WHITE, width=int(u(7)))
    d.line(P(8, 72, 50, 60), fill=WHITE, width=int(u(7)))
    d.line(P(50, 60, 92, 72), fill=WHITE, width=int(u(7)))
    d.rectangle(P(38, 54, 62, 66), fill=(240, 120, 30, 255))
    d.line(P(30, 64, 70, 64), fill=WHITE, width=int(u(7)))
    car(d, 72, 26, 160, 18, INK, WHITE)
    for k in range(3):
        d.line(P(16 + k * 7, 86, 22 + k * 7, 80), fill=YELLOW, width=int(u(3)))
    save(img, 'StuntRaceMode')


def night_hunt():
    img, d = tile((14, 16, 26, 255), (40, 44, 64, 255))
    # A headlight cone from the lower left, fog bands across, two red eyes in the dark beyond.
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


if __name__ == '__main__':
    for draw in (race, combat_race, sumo, bomb, king, football, cops, flags, dyno, labyrinth, number_floor, spleef, stunt, night_hunt):
        draw()
    print('mode icons in', os.path.normpath(OUT))
