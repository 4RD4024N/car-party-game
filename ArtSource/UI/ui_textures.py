"""The UI's small textures (Assets/_Game/UI/Textures), referenced by CarParty.uss.

    python ArtSource/UI/ui_textures.py

gloss    vertical light-to-shade overlay that makes a flat button or bar look rounded (stretched over it)
sheen    a panel's faint light at the top (stretched)
fade     the title screen's dark side, fading out to the right (stretched)
stripes  faint diagonal racing stripes (tiled)
checker  black and white chequered flag band (tiled)
burst    sun rays behind the countdown and the champion's title
vignette white screen edges: a hit's flash
strip    a HUD strip with a straight left end and a slanted right one (9-sliced; the score tower, the tables)

Each PNG gets its own .meta (no mipmaps, uncompressed, clamped unless tiled), written only when missing so Unity's
GUIDs stay put.
"""
import math
import os
import uuid

from PIL import Image

OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "_Game", "UI", "Textures")


def vertical(height, stops, width=4):
    img = Image.new("RGBA", (width, height))
    for y in range(height):
        t = y / (height - 1)
        img.paste(lerp_stops(stops, t), (0, y, width, y + 1))
    return img


def horizontal(width, stops, height=4):
    img = Image.new("RGBA", (width, height))
    for x in range(width):
        t = x / (width - 1)
        img.paste(lerp_stops(stops, t), (x, 0, x + 1, height))
    return img


def lerp_stops(stops, t):
    for (t0, c0), (t1, c1) in zip(stops, stops[1:]):
        if t <= t1:
            k = 0 if t1 == t0 else (t - t0) / (t1 - t0)
            return tuple(round(a + (b - a) * k) for a, b in zip(c0, c1))
    return stops[-1][1]


def stripes(size=64, width=10, alpha=10):
    img = Image.new("RGBA", (size, size), (255, 255, 255, 0))
    px = img.load()
    for y in range(size):
        for x in range(size):
            if (x + y) % (size // 2) < width:
                px[x, y] = (255, 255, 255, alpha)
    return img


def checker(cell=12):
    img = Image.new("RGBA", (cell * 2, cell * 2))
    px = img.load()
    for y in range(cell * 2):
        for x in range(cell * 2):
            dark = (x // cell + y // cell) % 2 == 0
            px[x, y] = (20, 20, 26, 255) if dark else (245, 245, 245, 255)
    return img


def burst(size=512, rays=18):
    img = Image.new("RGBA", (size, size))
    px = img.load()
    c = (size - 1) / 2
    for y in range(size):
        for x in range(size):
            dx, dy = x - c, y - c
            r = math.hypot(dx, dy) / c
            if r >= 1:
                px[x, y] = (255, 255, 255, 0)
                continue
            # Rays with soft edges, bright in the middle, gone at the rim.
            wave = 0.5 + 0.5 * math.cos(math.atan2(dy, dx) * rays)
            k = min(1, max(0, (wave - 0.35) / 0.3))
            ray = 0.3 + 0.7 * k * k * (3 - 2 * k)
            fall = (1 - r) ** 1.6
            px[x, y] = (255, 255, 255, round(255 * ray * fall * 0.55))
    return img


def vignette(size=256):
    """White at the screen's edges, clear in the middle: a hit's flash (tinted and faded in the UI)."""
    img = Image.new("RGBA", (size, size))
    px = img.load()
    c = (size - 1) / 2
    for y in range(size):
        for x in range(size):
            # Distance to the edge as the screen sees it (a rounded rectangle), 0 in the middle, 1 at the edge.
            dx, dy = abs(x - c) / c, abs(y - c) / c
            d = (dx ** 4 + dy ** 4) ** 0.25
            k = min(1.0, max(0.0, (d - 0.55) / 0.45))
            px[x, y] = (255, 255, 255, round(255 * k * k))
    return img


def strip(width=64, height=40, slant=18):
    """White, its right end cut at an angle; drawn 4x and scaled down for a clean edge."""
    from PIL import ImageDraw
    k = 4
    img = Image.new("RGBA", (width * k, height * k), (255, 255, 255, 0))
    ImageDraw.Draw(img).polygon([(0, 0), (width * k, 0), ((width - slant) * k, height * k), (0, height * k)], fill=(255, 255, 255, 255))
    return img.resize((width, height), Image.LANCZOS)


META = """fileFormatVersion: 2
guid: {guid}
TextureImporter:
  serializedVersion: 13
  mipmaps:
    enableMipMap: 0
    sRGBTexture: 1
  isReadable: 0
  textureFormat: 1
  maxTextureSize: 2048
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    mipBias: 0
    wrapU: {wrap}
    wrapV: {wrap}
    wrapW: {wrap}
  nPOTScale: 0
  alphaUsage: 1
  alphaIsTransparency: 1
  textureType: 0
  textureShape: 1
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def save(name, img, tiled=False):
    path = os.path.join(OUT, name + ".png")
    img.save(path)
    if not os.path.exists(path + ".meta"):
        with open(path + ".meta", "w", newline="\n") as f:
            f.write(META.format(guid=uuid.uuid4().hex, wrap=0 if tiled else 1))


def main():
    os.makedirs(OUT, exist_ok=True)
    save("gloss", vertical(64, [
        (0.0, (255, 255, 255, 60)),
        (0.08, (255, 255, 255, 36)),
        (0.48, (255, 255, 255, 10)),
        (0.52, (255, 255, 255, 0)),
        (1.0, (0, 0, 0, 40)),
    ]))
    save("sheen", vertical(128, [
        (0.0, (255, 255, 255, 18)),
        (0.35, (255, 255, 255, 4)),
        (1.0, (255, 255, 255, 0)),
    ]))
    save("fade", horizontal(256, [
        (0.0, (8, 9, 22, 235)),
        (0.55, (8, 9, 22, 190)),
        (0.8, (8, 9, 22, 90)),
        (1.0, (8, 9, 22, 0)),
    ]))
    save("stripes", stripes(), tiled=True)
    save("checker", checker(), tiled=True)
    save("burst", burst())
    save("vignette", vignette())
    save("strip", strip())


if __name__ == "__main__":
    main()
