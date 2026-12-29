"""Draws the combat race items' HUD icons (white on clear, 128 px) into Assets/_Game/UI/Resources/Icons.
Run from the project root: python Tools/ui/make_item_icons.py"""
import math, os, uuid
from PIL import Image, ImageChops, ImageDraw, ImageFont

OUT = "Assets/_Game/UI/Resources/Icons"
FONT = "Assets/_Game/UI/Fonts/BarlowCondensed-Bold.ttf"
S = 512
W = (255, 255, 255, 255)
CLEAR = (255, 255, 255, 0)


def canvas():
    im = Image.new("RGBA", (S, S), CLEAR)
    return im, ImageDraw.Draw(im)


def ring(d, c, r, w, start=0, end=360):
    box = [c[0] - r - w / 2, c[1] - r - w / 2, c[0] + r + w / 2, c[1] + r + w / 2]
    d.arc(box, start, end, fill=W, width=int(w))


def disc(d, c, r, fill=W):
    d.ellipse([c[0] - r, c[1] - r, c[0] + r, c[1] + r], fill=fill)


def line(d, pts, w):
    d.line(pts, fill=W, width=int(w), joint="curve")
    for p in (pts[0], pts[-1]):
        disc(d, p, w / 2)


def head(d, tip, direction, size):
    a = math.atan2(direction[1], direction[0])
    back = (tip[0] - math.cos(a) * size, tip[1] - math.sin(a) * size)
    side = (-math.sin(a) * size * 0.62, math.cos(a) * size * 0.62)
    d.polygon([tip, (back[0] + side[0], back[1] + side[1]), (back[0] - side[0], back[1] - side[1])], fill=W)


def on(c, r, deg):
    a = math.radians(deg)
    return (c[0] + math.cos(a) * r, c[1] + math.sin(a) * r)


def bolt(d, at, scale, fill=W):
    shape = [(44, -196), (-86, 24), (-6, 24), (-51, 196), (94, -36), (12, -36)]
    d.polygon([(at[0] + x * scale, at[1] + y * scale) for x, y in shape], fill=fill)


def homing():
    im, d = canvas()
    c = (256, 256)
    ring(d, c, 178, 34)
    for deg in (0, 90, 180, 270):
        line(d, [on(c, 150, deg), on(c, 236, deg)], 34)
    rocket = Image.open(os.path.join(OUT, "rocket.png")).convert("RGBA").resize((232, 232), Image.LANCZOS)
    im.alpha_composite(rocket, (140, 140))
    return im


def gun():
    im, d = canvas()
    for x in (116, 256, 396):
        d.ellipse([x - 46, 60, x + 46, 250], fill=W)
        d.rectangle([x - 46, 160, x + 46, 250], fill=W)
        d.rectangle([x - 54, 272, x + 54, 420], fill=W)
        d.rounded_rectangle([x - 62, 436, x + 62, 470], 10, fill=W)
    return im


def oil():
    im, d = canvas()
    disc(d, (256, 262), 112)
    d.polygon([(256, 34), (160, 206), (352, 206)], fill=W)
    d.arc([186, 196, 300, 330], 100, 170, fill=CLEAR, width=22)
    d.ellipse([52, 404, 460, 484], fill=W)
    d.ellipse([150, 424, 300, 452], fill=CLEAR)
    return im


def shockwave():
    im, d = canvas()
    c = (256, 256)
    disc(d, c, 52)
    ring(d, c, 118, 30)
    for deg in (0, 90, 180, 270):
        ring(d, c, 204, 30, deg - 32, deg + 32)
    return im


def nitro():
    im, d = canvas()
    d.rounded_rectangle([214, 150, 414, 480], 66, fill=W)
    d.rectangle([278, 96, 350, 170], fill=W)
    d.rounded_rectangle([250, 52, 378, 108], 16, fill=W)
    bolt(d, (314, 318), 0.62, CLEAR)
    for y, x in ((220, 60), (300, 28), (380, 76)):
        line(d, [(x, y), (164, y)], 26)
    return im


def emp():
    im, d = canvas()
    c = (256, 256)
    ring(d, c, 204, 30, 24, 156)
    ring(d, c, 204, 30, 204, 336)
    bolt(d, c, 1.0)
    return im


def teleport():
    im, d = canvas()
    c = (256, 256)
    r, w = 152, 46
    for start, end in ((196, 316), (16, 136)):
        ring(d, c, r, w, start, end)
        tip_at = math.radians(end + 30)
        tangent = (-math.sin(tip_at), math.cos(tip_at))
        head(d, on(c, r, end + 30), tangent, 104)
    disc(d, c, 40)
    return im


def hook():
    im, d = canvas()
    ring(d, (256, 76), 34, 26)
    line(d, [(256, 122), (256, 372)], 36)
    for side in (-1, 1):
        cx = 256 + side * 86
        ring(d, (cx, 356), 86, 36, 0 if side > 0 else 0, 180)
        tip = (256 + side * 172, 356)
        d.polygon([(tip[0] - 44, tip[1]), (tip[0] + 44, tip[1]), (tip[0], tip[1] - 96)], fill=W)
    return im


def smoke():
    im, d = canvas()
    for c, r in (((168, 276), 92), ((262, 206), 112), ((360, 268), 96), ((256, 300), 100)):
        disc(d, c, r)
    d.rounded_rectangle([104, 276, 424, 366], 44, fill=W)
    disc(d, (160, 430), 36)
    disc(d, (250, 462), 26)
    disc(d, (326, 428), 18)
    return im


def fake_box():
    im, d = canvas()
    d.rounded_rectangle([84, 168, 404, 478], 34, fill=W)
    font = ImageFont.truetype(FONT, 400)
    box = d.textbbox((0, 0), "?", font=font)
    d.text((244 - (box[0] + box[2]) / 2, 323 - (box[1] + box[3]) / 2), "?", font=font, fill=CLEAR)
    line(d, [(372, 168), (392, 112), (438, 92)], 22)       # the fuse it hides
    c = (452, 78)
    for deg in range(0, 360, 45):
        line(d, [on(c, 22, deg), on(c, 54 if deg % 90 == 0 else 40, deg)], 14)
    return im


def jump():
    im, d = canvas()
    d.polygon([(256, 24), (150, 150), (362, 150)], fill=W)
    d.rectangle([222, 150, 290, 206], fill=W)
    d.rounded_rectangle([118, 232, 394, 268], 12, fill=W)
    pts, y, left = [], 268, True
    while y <= 456:
        pts.append((150 if left else 362, y))
        left = not left
        y += 47
    line(d, pts, 30)
    d.rounded_rectangle([118, 456, 394, 492], 12, fill=W)
    return im


def boost_thief():
    im, d = canvas()
    c = (256, 214)
    ring(d, c, 126, 84, 180, 360)
    for x in (88, 340):
        d.rectangle([x, 214, x + 84, 360], fill=W)
        d.rectangle([x, 296, x + 84, 314], fill=CLEAR)
    bolt(d, (256, 398), 0.5)
    return im


def mirror():
    im, d = canvas()
    d.rounded_rectangle([372, 52, 414, 460], 12, fill=W)
    for y in range(92, 440, 62):
        line(d, [(414, y), (462, y + 34)], 16)
    line(d, [(60, 132), (350, 256), (118, 356)], 34)
    head(d, (48, 386), (-290, 124), 112)
    return im


def seen():
    # a plain eye: the wheel-like eye.png does not read as one when small
    im, d = canvas()
    half, r = 226, 290
    drop = math.sqrt(r * r - half * half)
    top, low = Image.new("L", (S, S), 0), Image.new("L", (S, S), 0)
    ImageDraw.Draw(top).ellipse([256 - r, 256 + drop - r, 256 + r, 256 + drop + r], fill=255)
    ImageDraw.Draw(low).ellipse([256 - r, 256 - drop - r, 256 + r, 256 - drop + r], fill=255)
    im.paste(Image.new("RGBA", (S, S), W), (0, 0), ImageChops.multiply(top, low))
    disc(d, (256, 256), 86, CLEAR)
    disc(d, (256, 256), 50)
    return im


ICONS = {"homing": homing, "gun": gun, "oil": oil, "shockwave": shockwave, "nitro": nitro, "emp": emp, "teleport": teleport,
         "hook": hook, "smoke": smoke, "fakeBox": fake_box, "jump": jump, "boostThief": boost_thief, "mirror": mirror, "seen": seen}


def main():
    meta = open(os.path.join(OUT, "boost.png.meta"), encoding="utf-8").read()
    old = meta.split("guid: ")[1].split("\n")[0].strip()
    sheet = Image.new("RGBA", (128 * len(ICONS), 128), (30, 32, 38, 255))
    for i, (name, draw) in enumerate(ICONS.items()):
        icon = draw().resize((128, 128), Image.LANCZOS)
        path = os.path.join(OUT, name + ".png")
        icon.save(path)
        if not os.path.exists(path + ".meta"):
            open(path + ".meta", "w", encoding="utf-8", newline="\n").write(meta.replace(old, uuid.uuid4().hex))
        sheet.alpha_composite(icon, (128 * i, 0))
    return sheet


if __name__ == "__main__":
    import sys
    sheet = main()
    if len(sys.argv) > 1:
        sheet.save(sys.argv[1])
