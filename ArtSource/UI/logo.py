"""The CAR PARTY wordmark (title screen, intro): the name in Barlow Condensed ExtraBold Italic, leaned a little further
like a livery decal, CAR in white and PARTY in the game's yellow, a chequered strip under it that runs out into three
speed cuts. A hard ink shadow keeps it readable over the 3D lobby. Drawn twice as large and scaled down.

    python ArtSource/UI/logo.py            (from the project folder)

Writes Assets/_Game/UI/Textures/logo.png (CarParty.uss .logo-mark) with its .meta (made only when missing).
"""
import os
import sys
import uuid

from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from ui_textures import META  # noqa: E402  (the same texture import settings as the UI's other textures)

FONT = os.path.join(HERE, '..', '..', 'Assets', '_Game', 'UI', 'Fonts', 'BarlowCondensed-ExtraBoldItalic.ttf')
OUT = os.path.join(HERE, '..', '..', 'Assets', '_Game', 'UI', 'Textures', 'logo.png')

W, H = 1400, 380            # final size (px)
SS = 2
YELLOW = (255, 199, 44, 255)
WHITE = (255, 255, 255, 255)
INK = (12, 13, 18, 255)
SHEAR = 0.12                # extra lean on top of the italic


def draw_word(size):
    """The two words on their own layer, at SS scale; returns the layer and the baseline."""
    font = ImageFont.truetype(FONT, size * SS)
    layer = Image.new('RGBA', (W * SS, H * SS), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    car, party = 'CAR', 'PARTY'
    gap = int(size * SS * 0.18)
    w_car = d.textlength(car, font=font)
    w_party = d.textlength(party, font=font)
    total = w_car + gap + w_party
    x = (W * SS - total) / 2 + 40 * SS
    base = int(H * SS * 0.66)
    d.text((x, base), car, font=font, fill=WHITE, anchor='ls')
    d.text((x + w_car + gap, base), party, font=font, fill=YELLOW, anchor='ls')
    return layer, base, x, x + total


def shear(img):
    # x' = x + SHEAR * (y - h/2): leans the tops right without moving the middle.
    w, h = img.size
    return img.transform((w, h), Image.AFFINE, (1, SHEAR, -SHEAR * h / 2, 0, 1, 0), resample=Image.BICUBIC)


def strip(d, x0, x1, y, cell):
    """Two rows of chequers between x0 and x1 (top edge at y), then three speed cuts trailing right."""
    cols = int((x1 - x0) // cell)
    for c in range(cols):
        for row in range(2):
            fill = WHITE if (c + row) % 2 == 0 else INK
            px = x0 + c * cell
            py = y + row * cell
            d.polygon([(px, py), (px + cell, py), (px + cell, py + cell), (px, py + cell)], fill=fill)
    # A yellow rule along the top of the chequers.
    d.rectangle([x0, y - cell * 0.45, x0 + cols * cell, y - cell * 0.15], fill=YELLOW)
    # Speed cuts: thinning bars after the strip.
    x = x0 + cols * cell + cell * 0.8
    for k, length in enumerate((5.0, 3.4, 2.0)):
        d.rectangle([x, y + cell * (0.25 + 0.55 * k), x + cell * length, y + cell * (0.25 + 0.55 * k) + cell * 0.32], fill=YELLOW)


def main():
    word, base, left, right = draw_word(230)
    d = ImageDraw.Draw(word)
    cell = 22 * SS
    strip(d, left + 10 * SS, left + (right - left) * 0.62, base + 26 * SS, cell)
    word = shear(word)

    # The hard shadow: the whole mark in ink, a little down and right.
    alpha = word.split()[3]
    shadow = Image.new('RGBA', word.size, INK[:3] + (0,))
    shadow.putalpha(alpha.point(lambda a: int(a * 0.85)))
    out = Image.new('RGBA', word.size, (0, 0, 0, 0))
    out.alpha_composite(shadow, (9 * SS, 9 * SS))
    out.alpha_composite(word)
    out = out.resize((W, H), Image.LANCZOS)

    # Trim the empty margins (a few pixels kept), so the USS box is the mark.
    box = out.getbbox()
    pad = 8
    out = out.crop((max(0, box[0] - pad), max(0, box[1] - pad), min(W, box[2] + pad), min(H, box[3] + pad)))
    out.save(OUT)
    if not os.path.exists(OUT + '.meta'):
        with open(OUT + '.meta', 'w', newline='\n') as f:
            f.write(META.format(guid=uuid.uuid4().hex, wrap=1))
    print('logo:', os.path.normpath(OUT), out.size)


if __name__ == '__main__':
    main()
