"""CAR PARTY wordmark: Barlow Condensed ExtraBold Italic with a chequered strip and speed cuts, drawn at 2x.

    python ArtSource/UI/logo.py

Writes Assets/_Game/UI/Textures/logo.png (and its .meta when missing).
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

W, H = 1400, 380
SS = 2
YELLOW = (255, 199, 44, 255)
WHITE = (255, 255, 255, 255)
INK = (12, 13, 18, 255)
SHEAR = 0.12


def draw_word(size):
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
    # x += SHEAR * (y - h/2): leans the tops, keeps the middle
    w, h = img.size
    return img.transform((w, h), Image.AFFINE, (1, SHEAR, -SHEAR * h / 2, 0, 1, 0), resample=Image.BICUBIC)


def strip(d, x0, x1, y, cell):
    cols = int((x1 - x0) // cell)
    for c in range(cols):
        for row in range(2):
            fill = WHITE if (c + row) % 2 == 0 else INK
            px = x0 + c * cell
            py = y + row * cell
            d.polygon([(px, py), (px + cell, py), (px + cell, py + cell), (px, py + cell)], fill=fill)
    d.rectangle([x0, y - cell * 0.45, x0 + cols * cell, y - cell * 0.15], fill=YELLOW)
    x = x0 + cols * cell + cell * 0.8
    for k, length in enumerate((5.0, 3.4, 2.0)):
        d.rectangle([x, y + cell * (0.25 + 0.55 * k), x + cell * length, y + cell * (0.25 + 0.55 * k) + cell * 0.32], fill=YELLOW)


def main():
    word, base, left, right = draw_word(230)
    d = ImageDraw.Draw(word)
    cell = 22 * SS
    strip(d, left + 10 * SS, left + (right - left) * 0.62, base + 26 * SS, cell)
    word = shear(word)

    # hard shadow, down and right
    alpha = word.split()[3]
    shadow = Image.new('RGBA', word.size, INK[:3] + (0,))
    shadow.putalpha(alpha.point(lambda a: int(a * 0.85)))
    out = Image.new('RGBA', word.size, (0, 0, 0, 0))
    out.alpha_composite(shadow, (9 * SS, 9 * SS))
    out.alpha_composite(word)
    out = out.resize((W, H), Image.LANCZOS)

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
