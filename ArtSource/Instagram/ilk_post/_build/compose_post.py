"""Compose the 3-slide launch carousel (1080x1350) following the Fender Bender style sheet."""
import sys
from PIL import Image, ImageDraw, ImageFont, ImageFilter

FONT, DIR = sys.argv[1], sys.argv[2]
YELLOW = (246, 185, 38); RED = (230, 57, 70); WHITE = (255, 255, 255)
NAVY = (22, 30, 46); ORANGE = (249, 115, 22)
W, H = 2160, 2700  # drawn at 2x


def font(size):
    return ImageFont.truetype(FONT, size)


def solid(size, col):
    return Image.new('RGBA', size, col + (255,))


def grow(mask, px):
    m = mask
    while px > 0:
        step = min(px, 20)
        m = m.filter(ImageFilter.MaxFilter(step * 2 + 1))
        px -= step
    return m.filter(ImageFilter.GaussianBlur(2)).point(lambda v: 255 if v > 110 else 0)


def sticker(face, contour=26, depth=26, tilt=4):
    """face: RGBA letters/shapes. Wraps them in one navy contour block with depth and an orange edge line."""
    pad = contour + depth + 40
    big = Image.new('RGBA', (face.width + pad * 2, face.height + pad * 2), (0, 0, 0, 0))
    big.alpha_composite(face, (pad, pad))
    big = big.rotate(tilt, resample=Image.BICUBIC, expand=True)
    a = big.split()[3].point(lambda v: 255 if v > 60 else 0)
    block = grow(a, contour)
    out = Image.new('RGBA', big.size, (0, 0, 0, 0))
    for k in range(depth, 0, -1):
        out.paste(solid(big.size, NAVY), (int(k * 0.45), k), block)
    out.paste(solid(big.size, ORANGE), (6, 9), block)
    out.paste(solid(big.size, NAVY), (0, 0), block)
    out.alpha_composite(big)
    return out.crop(out.getbbox())


def lockup(lines, gap=-30, align='center'):
    """lines: [(text, size, colour, x_shift)] stacked tightly."""
    imgs = []
    for text, size, col, shift in lines:
        f = font(size)
        l, t, r, b = f.getbbox(text)
        im = Image.new('RGBA', (r - l + 20, b - t + 20), (0, 0, 0, 0))
        ImageDraw.Draw(im).text((-l + 10, -t + 10), text, font=f, fill=col)
        imgs.append((im, shift))
    w = max(im.width + abs(s) for im, s in imgs) + 40
    h = sum(im.height for im, _ in imgs) + gap * (len(imgs) - 1)
    face = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    y = 0
    for im, s in imgs:
        x = (w - im.width) // 2 + s if align == 'center' else s
        face.alpha_composite(im, (x, y))
        y += im.height + gap
    return face


def pill(text, size, fill, ink, padx=46, pady=26):
    f = font(size)
    l, t, r, b = f.getbbox(text)
    tw, th = r - l, b - t
    face = Image.new('RGBA', (tw + padx * 2, th + pady * 2), (0, 0, 0, 0))
    d = ImageDraw.Draw(face)
    d.rounded_rectangle((0, 0, face.width - 1, face.height - 1), radius=18, fill=fill)
    d.text((padx - l, pady - t), text, font=f, fill=ink)
    return sticker(face, contour=12, depth=14, tilt=3)


def car(name, width):
    im = Image.open(f"{DIR}/{name}.png").convert('RGBA')
    a = im.split()[3].point(lambda v: 255 if v > 40 else 0)
    l, t, r, b = a.getbbox()
    p = int((r - l) * 0.08)  # room for the soft shadow to fade out
    content_w = r - l
    im = im.crop((max(0, l - p), max(0, t - p), min(im.width, r + p), min(im.height, b + p)))
    s = width / content_w
    return im.resize((int(im.width * s), int(im.height * s)), Image.LANCZOS)


def place(canvas, im, cx, top):
    canvas.alpha_composite(im, (int(cx - im.width / 2), int(top)))
    return top + im.height


def save(canvas, name):
    canvas.convert('RGB').resize((1080, 1350), Image.LANCZOS).save(f"{DIR}/{name}", quality=95)


# 1 - reveal: lockup with the hero car cutting its lower edge
c = Image.new('RGBA', (W, H), YELLOW + (255,))
lk = sticker(lockup([("FENDER", 560, RED, -40), ("BENDER", 560, WHITE, 40)], gap=-70), contour=30, depth=30)
s = 1660 / lk.width
lk = lk.resize((int(lk.width * s), int(lk.height * s)), Image.LANCZOS)
bottom = place(c, lk, W / 2, 330)
hero = car("hero", 1700)
end = place(c, hero, W / 2 + 40, bottom - 250)
tag = pill("ARCADE ARABA PARTİ OYUNU", 92, WHITE, NAVY)
place(c, tag, W / 2, min(end + 40, H - tag.height - 150))
save(c, "post_1.jpg")

# 2 - what it is: headline, three badges, the car line-up
c = Image.new('RGBA', (W, H), YELLOW + (255,))
lk = sticker(lockup([("ARKADAŞLARINI", 300, WHITE, 0), ("TOPLA", 380, RED, 0)], gap=-30), contour=22, depth=22)
s = min(1640 / lk.width, 1)
lk = lk.resize((int(lk.width * s), int(lk.height * s)), Image.LANCZOS)
y = place(c, lk, W / 2, 230)
badges = [pill(t, 104, WHITE, NAVY) for t in ("8 OYUNCU", "ONLINE", "23 MİNİ OYUN")]
total = sum(b.width for b in badges) + 40 * (len(badges) - 1)
x = (W - total) / 2
for b in badges:
    c.alpha_composite(b, (int(x), int(y + 90)))
    x += b.width + 40
line = car("lineup", 1960)
top = y + 90 + badges[0].height
place(c, line, W / 2, top + (H - 120 - top - line.height) / 2)
save(c, "post_2.jpg")

# 3 - the name, acted out: a small bump, then the call to action
c = Image.new('RGBA', (W, H), YELLOW + (255,))
lk = sticker(lockup([("YAKINDA", 380, WHITE, -30), ("STEAM'DE", 430, RED, 30)], gap=-50), contour=24, depth=24)
s = min(1500 / lk.width, 1)
lk = lk.resize((int(lk.width * s), int(lk.height * s)), Image.LANCZOS)
y = place(c, lk, W / 2, 240)
bump = car("bump", 1640)
cta = pill("TAKİPTE KAL", 130, RED, WHITE, padx=70, pady=34)
room = H - 170 - cta.height - y
top = y + (room - bump.height - 90) / 2
end = place(c, bump, W / 2, top)
place(c, cta, W / 2, end + 90)
save(c, "post_3.jpg")
print("ok")
