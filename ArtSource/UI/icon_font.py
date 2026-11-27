"""The UI's symbol font: the few signs the Barlow fonts do not have (team marks, arrows, pad face buttons, the menu's
chevrons), drawn as plain geometric shapes on Barlow's grid (1000 units, cap height 700) so they sit in a line of
Barlow text like its own letters. GameUI hangs it behind every font as the text fallback (UiIconFont), so a "▲" in a
language file or a "◀" on a button comes out in this one style instead of a system font's or as a box.

    python ArtSource/UI/icon_font.py            (from the project folder)

Writes Assets/_Game/UI/Resources/Fonts/CarPartyIcons.ttf. Needs fontTools (pip install fonttools).
"""
import math
import os

from fontTools.fontBuilder import FontBuilder
from fontTools.pens.ttGlyphPen import TTGlyphPen

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '..', '..', 'Assets', '_Game', 'UI', 'Resources', 'Fonts', 'CarPartyIcons.ttf')

UPM = 1000
CAP = 700          # Barlow's cap height: shapes centre on half of it
MID = CAP / 2
STROKE = 104       # Barlow Condensed Bold's stem, near enough
ADV = 760          # a square-ish sign with side bearings


def poly(pen, pts):
    """One closed contour; TrueType wants outer contours clockwise (y up), holes counter-clockwise."""
    pen.moveTo(pts[0])
    for p in pts[1:]:
        pen.lineTo(p)
    pen.closePath()


def clockwise(pts):
    area = sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(pts, pts[1:] + pts[:1]))
    return pts if area < 0 else pts[::-1]


def ccw(pts):
    return clockwise(pts)[::-1]


def r(pts):
    return [(round(x), round(y)) for x, y in pts]


def circle(cx, cy, rad, n=64):
    return [(cx + rad * math.cos(2 * math.pi * k / n), cy + rad * math.sin(2 * math.pi * k / n)) for k in range(n)]


def ngon(cx, cy, rad, n, start):
    return [(cx + rad * math.cos(math.radians(start + 360 * k / n)), cy + rad * math.sin(math.radians(start + 360 * k / n)))
            for k in range(n)]


def shape(*outers, holes=()):
    def draw(pen):
        for o in outers:
            poly(pen, r(clockwise(list(o))))
        for h in holes:
            poly(pen, r(ccw(list(h))))
    return draw


def inset(pts, d):
    """A convex polygon moved inwards by d along each edge's normal (for outlined signs)."""
    pts = clockwise(list(pts))
    n = len(pts)
    lines = []
    for i in range(n):
        (x0, y0), (x1, y1) = pts[i], pts[(i + 1) % n]
        ex, ey = x1 - x0, y1 - y0
        length = math.hypot(ex, ey)
        nx, ny = ey / length, -ex / length      # right normal: inwards for a clockwise contour (y up)
        lines.append(((x0 + nx * d, y0 + ny * d), (ex, ey)))
    out = []
    for i in range(n):
        (p, e), (q, f) = lines[i - 1], lines[i]
        den = e[0] * f[1] - e[1] * f[0]
        t = ((q[0] - p[0]) * f[1] - (q[1] - p[1]) * f[0]) / den
        out.append((p[0] + e[0] * t, p[1] + e[1] * t))
    return out


def tri(direction, size=560):
    h = size
    w = size * 1.06
    cx, cy = ADV / 2, MID
    if direction == 'up':
        return [(cx - w / 2, cy - h / 2), (cx, cy + h / 2), (cx + w / 2, cy - h / 2)]
    if direction == 'down':
        return [(cx - w / 2, cy + h / 2), (cx + w / 2, cy + h / 2), (cx, cy - h / 2)]
    if direction == 'left':
        return [(cx + h / 2, cy - w / 2), (cx - h / 2, cy), (cx + h / 2, cy + w / 2)]
    return [(cx - h / 2, cy - w / 2), (cx - h / 2, cy + w / 2), (cx + h / 2, cy)]


def arrow(direction):
    """A shaft with a solid head, pointing right, turned to the direction."""
    L, head, hw, s = 600, 250, 230, STROKE
    pts = [(-L / 2, -s / 2), (L / 2 - head, -s / 2), (L / 2 - head, -hw), (L / 2, 0), (L / 2 - head, hw), (L / 2 - head, s / 2),
           (-L / 2, s / 2)]
    a = {'right': 0, 'up': 90, 'left': 180, 'down': 270}[direction]
    c, sn = math.cos(math.radians(a)), math.sin(math.radians(a))
    return [(ADV / 2 + x * c - y * sn, MID + x * sn + y * c) for x, y in pts]


def bar(x0, y0, x1, y1, w):
    """A straight bar of width w from one point to another."""
    dx, dy = x1 - x0, y1 - y0
    length = math.hypot(dx, dy)
    nx, ny = -dy / length * w / 2, dx / length * w / 2
    return [(x0 + nx, y0 + ny), (x1 + nx, y1 + ny), (x1 - nx, y1 - ny), (x0 - nx, y0 - ny)]


def star():
    pts = []
    for k in range(10):
        rad = 320 if k % 2 == 0 else 132
        a = math.radians(90 + 36 * k)
        pts.append((ADV / 2 + rad * math.cos(a), MID + 20 + rad * math.sin(a)))
    return pts


GLYPHS = {}


def add(code, draw, advance=ADV):
    GLYPHS[code] = (draw, advance)


c = ADV / 2
add(0x25B2, shape(tri('up')))                                                    # ▲ team red
add(0x25BC, shape(tri('down')))                                                  # ▼ falling
add(0x25C0, shape(tri('left', 500)))                                             # ◀
add(0x25B6, shape(tri('right', 500)))                                            # ▶
add(0x25B3, shape(tri('up'), holes=[inset(tri('up'), STROKE * 0.8)]))            # △
add(0x25CF, shape(circle(c, MID, 270)))                                          # ● team blue
add(0x25CB, shape(circle(c, MID, 280), holes=[circle(c, MID, 280 - STROKE * 0.8)]))  # ○
sq = [(c - 250, MID - 250), (c - 250, MID + 250), (c + 250, MID + 250), (c + 250, MID - 250)]
add(0x25A1, shape(sq, holes=[inset(sq, STROKE * 0.8)]))                          # □
add(0x25A0, shape(sq))                                                           # ■
add(0x2605, shape(star()))                                                       # ★
add(0x2190, shape(arrow('left')))                                                # ←
add(0x2192, shape(arrow('right')))                                               # →
add(0x2191, shape(arrow('up')))                                                  # ↑
add(0x2193, shape(arrow('down')))                                                # ↓
add(0x2715, shape(bar(c - 240, MID - 240, c + 240, MID + 240, STROKE), bar(c - 240, MID + 240, c + 240, MID - 240, STROKE)))  # ✕
add(0x271A, shape(bar(c - 290, MID, c + 290, MID, STROKE * 1.25), bar(c, MID - 290, c, MID + 290, STROKE * 1.25)))          # ✚
add(0x2630, shape(*[bar(c - 260, MID + dy, c + 260, MID + dy, STROKE * 0.85) for dy in (-190, 0, 190)]))                   # ☰
small = [(c - 270, MID - 230), (c - 270, MID + 90), (c + 50, MID + 90), (c + 50, MID - 230)]
big = [(c - 110, MID - 70), (c - 110, MID + 250), (c + 270, MID + 250), (c + 270, MID - 70)]
add(0x29C9, shape(big, small, holes=[inset(big, STROKE * 0.7), inset(small, STROKE * 0.7)]))                               # ⧉


def build():
    order = ['.notdef', 'space'] + ['uni%04X' % code for code in sorted(GLYPHS)]
    fb = FontBuilder(UPM, isTTF=True)
    fb.setupGlyphOrder(order)
    cmap = {0x20: 'space'}
    cmap.update({code: 'uni%04X' % code for code in GLYPHS})
    fb.setupCharacterMap(cmap)
    glyphs, metrics = {}, {}
    pen = TTGlyphPen(None)
    poly(pen, [(80, 0), (80, CAP), (420, CAP), (420, 0)])
    glyphs['.notdef'] = pen.glyph()
    metrics['.notdef'] = (500, 80)
    glyphs['space'] = TTGlyphPen(None).glyph()
    metrics['space'] = (223, 0)
    for code, (draw, advance) in GLYPHS.items():
        pen = TTGlyphPen(None)
        draw(pen)
        g = pen.glyph()
        glyphs['uni%04X' % code] = g
        g.recalcBounds(None)
        metrics['uni%04X' % code] = (advance, getattr(g, 'xMin', 0))
    fb.setupGlyf(glyphs)
    fb.setupHorizontalMetrics(metrics)
    # Barlow's line metrics, so a fallback sign changes no line's height.
    fb.setupHorizontalHeader(ascent=1000, descent=-200)
    fb.setupNameTable({'familyName': 'CarPartyIcons', 'styleName': 'Regular'})
    fb.setupOS2(sTypoAscender=1000, sTypoDescender=-200, sTypoLineGap=0, usWinAscent=1075, usWinDescent=274,
                sCapHeight=CAP, sxHeight=514)
    fb.setupPost()
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    fb.save(OUT)
    print('icon font:', os.path.normpath(OUT), len(GLYPHS), 'signs')


if __name__ == '__main__':
    build()
