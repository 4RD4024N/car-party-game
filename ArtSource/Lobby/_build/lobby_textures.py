# The lobby's ground textures and decals, made from noise (numpy + Pillow; no Blender needed):
#
#   python3 ArtSource/Lobby/_build/lobby_textures.py
#
# writes Assets/_Game/Art/Lobby/Textures/:
#   Lobby<Kind>_Albedo.png / _Normal.png / _Mask.png   tileable ground sets (Mask: R metallic 0, A smoothness)
#     Asphalt     4 m a tile: dark binder, an aggregate of small stones, a slow mottle
#     AsphaltWorn 4 m: lighter, sun-bleached, more exposed stones, filled cracks
#     Concrete    4 m: one cast slab, fine grain and pores, trowel swirl, an expansion joint round its edge
#     Gravel      2 m: loose stones of mixed sizes and tones in a dusty bed
#     Grass       2 m: blades of four greens over soil, a few dry ones
#     Paving      2 m: 5 x 5 square pavers, each its own tone, sand in the joints (the sidewalks)
#     Dirt        4 m: packed soil with pebbles (the building site)
#   LobbyMacro.png        a slow grey (0.5 = no change) laid over every ground at ~40 m: the tiling never reads
#   LobbyDecal_<name>.png decals with alpha: Skid_a/b (tyre marks), Oil_a/b (stains), Crack_a/b, Patch (a repair)
# Everything tiles: the noise is shaped in frequency space (an FFT), so it wraps by construction, and stones are drawn
# with their wrap-round copies.
import os, math
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
OUT = os.path.join(BASE, "Assets", "_Game", "Art", "Lobby", "Textures")
os.makedirs(OUT, exist_ok=True)
N = 2048

def rng(seed):
    return np.random.default_rng(seed)

def band_noise(n, lo, hi, seed, power=1.0):
    """Tileable noise holding the wavelengths between n/hi and n/lo pixels (lo < hi in cycles per tile), 0..1."""
    r = rng(seed)
    f = np.fft.fftfreq(n) * n
    fx, fy = np.meshgrid(f, f)
    rad = np.sqrt(fx * fx + fy * fy)
    mask = ((rad >= lo) & (rad <= hi)).astype(np.float64)
    mask *= np.where(rad > 0, rad, 1) ** (-power)
    spec = (r.normal(size=(n, n)) + 1j * r.normal(size=(n, n))) * mask
    out = np.real(np.fft.ifft2(spec))
    out -= out.min()
    out /= max(out.max(), 1e-9)
    return out

def fbm(n, seed, octaves=((2, 6, 0.5), (6, 20, 0.3), (20, 80, 0.2))):
    acc = np.zeros((n, n))
    for i, (lo, hi, w) in enumerate(octaves):
        acc += band_noise(n, lo, hi, seed + i * 17) * w
    acc -= acc.min()
    return acc / max(acc.max(), 1e-9)

def blur(a, radius):
    im = Image.fromarray(np.clip(a * 255, 0, 255).astype(np.uint8))
    return np.asarray(im.filter(ImageFilter.GaussianBlur(radius)), dtype=np.float64) / 255.0

def wrap_draw(draw, n, box_fn, x, y, r, **kw):
    """Draws a shape and its copies across the tile's edges (it wraps)."""
    for dx in (-n, 0, n):
        for dy in (-n, 0, n):
            if -r * 2 < x + dx < n + r * 2 and -r * 2 < y + dy < n + r * 2:
                box_fn(draw, x + dx, y + dy, r, **kw)

def ellipse(draw, x, y, r, fill, aspect=1.0, angle=0.0):
    # an irregular stone: a polygon round an ellipse with a little noise
    k = 7
    pts = []
    for i in range(k):
        a = angle + 2 * math.pi * i / k
        rr = r * (0.75 + 0.25 * math.sin(i * 2.3 + x * 0.01))
        pts.append((x + math.cos(a) * rr, y + math.sin(a) * rr * aspect))
    draw.polygon(pts, fill=fill)

def stones(n, count, rmin, rmax, seed, tone_lo, tone_hi):
    """Two maps: the stones' heights (L) and their tones (L), each stone one irregular disc."""
    r = rng(seed)
    h = Image.new("L", (n, n), 0)
    t = Image.new("L", (n, n), 0)
    dh, dt = ImageDraw.Draw(h), ImageDraw.Draw(t)
    for _ in range(count):
        x, y = r.uniform(0, n), r.uniform(0, n)
        rad = rmin + (rmax - rmin) * r.random() ** 2.2
        asp = r.uniform(0.6, 1.0)
        ang = r.uniform(0, math.pi)
        hv = int(r.uniform(150, 255))
        tv = int(r.uniform(tone_lo, tone_hi))
        wrap_draw(dh, n, ellipse, x, y, rad, fill=hv, aspect=asp, angle=ang)
        wrap_draw(dt, n, ellipse, x, y, rad, fill=tv, aspect=asp, angle=ang)
    return np.asarray(h, dtype=np.float64) / 255.0, np.asarray(t, dtype=np.float64) / 255.0

def normal_from_height(hgt, strength):
    gx = (np.roll(hgt, -1, axis=1) - np.roll(hgt, 1, axis=1)) * 0.5 * strength
    gy = (np.roll(hgt, -1, axis=0) - np.roll(hgt, 1, axis=0)) * 0.5 * strength
    nz = np.ones_like(hgt)
    l = np.sqrt(gx * gx + gy * gy + nz * nz)
    nx, ny, nz = -gx / l, gy / l, nz / l   # Unity: +G up the texture (OpenGL style)
    return np.dstack([(nx + 1) * 0.5, (ny + 1) * 0.5, (nz + 1) * 0.5])

def save_rgb(name, rgb):
    Image.fromarray(np.clip(rgb * 255, 0, 255).astype(np.uint8), "RGB").save(os.path.join(OUT, name), optimize=True)

def save_rgba(name, rgba):
    Image.fromarray(np.clip(rgba * 255, 0, 255).astype(np.uint8), "RGBA").save(os.path.join(OUT, name), optimize=True)

def save_set(kind, albedo, height, smooth, nstrength):
    save_rgb("Lobby%s_Albedo.png" % kind, albedo)
    # the relief and the smoothness at half size: what the eye reads is the colour
    nrm = Image.fromarray(np.clip(normal_from_height(height, nstrength) * 255, 0, 255).astype(np.uint8), "RGB")
    nrm.resize((N // 2, N // 2), Image.LANCZOS).save(os.path.join(OUT, "Lobby%s_Normal.png" % kind), optimize=True)
    mask = np.dstack([np.zeros_like(smooth), np.ones_like(smooth), np.zeros_like(smooth), smooth])  # R metal, G occlusion, A smoothness
    Image.fromarray(np.clip(mask * 255, 0, 255).astype(np.uint8), "RGBA").resize((N // 2, N // 2), Image.LANCZOS).save(
        os.path.join(OUT, "Lobby%s_Mask.png" % kind), optimize=True)
    print("set", kind)

def tint(gray, rgb):
    return np.dstack([gray * rgb[0], gray * rgb[1], gray * rgb[2]])

# ---------------------------------------------------------------- asphalt
def asphalt(kind, seed, base, stone_lo, stone_hi, count, bleach, cracks):
    grain = band_noise(N, 300, 900, seed + 1)
    mottle = fbm(N, seed + 2)
    sh, st = stones(N, count, 2.0, 7.5, seed + 3, stone_lo, stone_hi)
    sh = blur(sh, 0.8)
    st = blur(st, 0.9)
    binder = base * (0.86 + 0.18 * grain) * (0.9 + 0.2 * mottle)
    tone = np.where(st > 0, st, 0)
    stone = tone * (0.85 + 0.3 * grain)
    cover = np.clip(sh * 1.4, 0, 1)
    val = binder * (1 - cover * 0.8) + stone * cover * 0.8
    val = val * (1 - bleach) + bleach * 0.42
    if cracks:
        crack = crack_map(N, seed + 9, 14, 0.9)
        val = val * (1 - 0.55 * crack)
        sh = sh - crack * 0.6
    albedo = tint(val, (1.0, 0.985, 0.96))
    height = sh * 0.8 + grain * 0.2
    smooth = np.where(st > 0, 0.18, 0.32) + 0.08 * (mottle - 0.5)
    save_set(kind, albedo, height, smooth, 6.0)

def crack_map(n, seed, count, width):
    r = rng(seed)
    im = Image.new("L", (n, n), 0)
    d = ImageDraw.Draw(im)
    for _ in range(count):
        x, y = r.uniform(0, n), r.uniform(0, n)
        a = r.uniform(0, 2 * math.pi)
        for _seg in range(int(r.uniform(20, 70))):
            a += r.normal(0, 0.45)
            l = r.uniform(6, 22)
            nx, ny = x + math.cos(a) * l, y + math.sin(a) * l
            w = max(1, int(r.uniform(1, 3.2) * width))
            for dx in (-n, 0, n):
                for dy in (-n, 0, n):
                    d.line([(x + dx, y + dy), (nx + dx, ny + dy)], fill=255, width=w)
            x, y = nx % n, ny % n
            if r.random() < 0.08:   # a branch
                a += r.choice([-1, 1]) * r.uniform(0.6, 1.2)
    return blur(np.asarray(im, dtype=np.float64) / 255.0, 0.7)

# ---------------------------------------------------------------- concrete slab
def concrete():
    seed = 300
    grain = band_noise(N, 250, 1000, seed)
    mottle = fbm(N, seed + 1, ((1, 4, 0.5), (4, 14, 0.3), (14, 60, 0.2)))
    swirl = band_noise(N, 10, 40, seed + 2)
    r = rng(seed + 3)
    pores = np.zeros((N, N))
    idx = r.integers(0, N, size=(26000, 2))
    pores[idx[:, 0], idx[:, 1]] = 1
    pores = blur(pores, 1.1)
    pores = np.clip(pores * 6, 0, 1)
    val = 0.6 * (0.93 + 0.1 * grain) * (0.94 + 0.1 * mottle) * (0.97 + 0.05 * swirl) - pores * 0.12
    # stains: a few soft dark patches
    stains = np.clip(band_noise(N, 3, 9, seed + 4) - 0.62, 0, 1) * 1.8
    val = val * (1 - 0.1 * stains)
    # the joint round the slab's edge (half a groove on each side, so neighbours meet in one)
    y, x = np.mgrid[0:N, 0:N]
    edge = np.minimum(np.minimum(x, N - 1 - x), np.minimum(y, N - 1 - y)).astype(np.float64)
    joint = np.clip(1 - edge / 5.0, 0, 1)
    lip = np.clip(1 - np.abs(edge - 7) / 3.0, 0, 1) * 0.35
    val = val * (1 - 0.65 * joint) + lip * 0.04
    hgt = 0.5 + 0.15 * grain - 0.4 * pores - 0.8 * joint + 0.1 * swirl
    smooth = 0.22 + 0.1 * swirl - 0.1 * pores
    save_set("Concrete", tint(val, (1.0, 0.985, 0.955)), hgt, smooth, 4.0)

# ---------------------------------------------------------------- gravel
def gravel():
    seed = 500
    bed = 0.46 * (0.85 + 0.3 * band_noise(N, 100, 600, seed))
    sh, st = stones(N, 15000, 5.0, 17.0, seed + 1, 70, 200)
    sh = blur(sh, 1.2)
    shade = blur(sh, 4.0)
    val = np.where(st > 0, st * (0.9 + 0.2 * band_noise(N, 200, 700, seed + 2)), bed) * (1 - 0.35 * np.clip(shade - sh, 0, 1))
    albedo = np.dstack([val * 1.0, val * 0.95, val * 0.86])
    smooth = np.where(st > 0, 0.22, 0.08)
    save_set("Gravel", albedo, sh, smooth, 5.0)

# ---------------------------------------------------------------- grass
def grass():
    seed = 700
    r = rng(seed)
    # Sunlit, clean stylized motorpark meadow grass (no muddy dark brown soil showing through)
    patch = fbm(N, seed + 1, ((1, 4, 0.55), (4, 12, 0.30), (12, 32, 0.15)))
    grain = band_noise(N, 80, 320, seed + 2)
    base_r = 0.27 + 0.09 * patch + 0.025 * (grain - 0.5)
    base_g = 0.48 + 0.13 * patch + 0.035 * (grain - 0.5)
    base_b = 0.17 + 0.05 * patch + 0.015 * (grain - 0.5)
    base_rgb = np.clip(np.dstack([base_r, base_g, base_b]) * 255.0, 0, 255).astype(np.uint8)
    im = Image.fromarray(base_rgb, "RGB")
    d = ImageDraw.Draw(im)
    greens = [(78, 134, 52), (94, 152, 58), (112, 168, 66), (68, 122, 46), (126, 178, 76)]
    warm = [(148, 178, 86), (138, 166, 78)]
    for _ in range(180000):
        x, y = r.uniform(0, N), r.uniform(0, N)
        p = patch[int(y) % N, int(x) % N]
        c = warm[r.integers(0, 2)] if r.random() < 0.05 + 0.06 * p else greens[r.integers(0, len(greens))]
        k = 0.88 + 0.24 * p
        c = tuple(int(min(255, ch * k * r.uniform(0.92, 1.08))) for ch in c)
        a = r.uniform(0, 2 * math.pi)
        l = r.uniform(7, 16)
        w = 2 if r.random() < 0.55 else 3
        x2, y2 = x + math.cos(a) * l, y + math.sin(a) * l
        for dx in (-N, 0, N):
            for dy in (-N, 0, N):
                if -20 < x + dx < N + 20 and -20 < y + dy < N + 20:
                    d.line([(x + dx, y + dy), (x2 + dx, y2 + dy)], fill=c, width=w)
    albedo = np.asarray(im, dtype=np.float64) / 255.0
    lum = albedo.mean(axis=2)
    save_set("Grass", albedo, blur(lum, 1.0), np.full((N, N), 0.06), 2.0)


# ---------------------------------------------------------------- paving (sidewalks) and dirt (the building site)
def paving():
    """2 m a tile: 5 x 5 square pavers of 40 cm in a grid, each its own tone, sand in the joints."""
    seed = 1500
    r = rng(seed)
    grain = band_noise(N, 250, 900, seed + 1)
    mottle = fbm(N, seed + 2, ((2, 6, 0.6), (6, 20, 0.4)))
    k = 5
    cell = N // k
    y, x = np.mgrid[0:N, 0:N]
    cx, cy = x % cell, y % cell
    edge = np.minimum(np.minimum(cx, cell - 1 - cx), np.minimum(cy, cell - 1 - cy)).astype(np.float64)
    joint = np.clip(1 - edge / 7.0, 0, 1)
    bevel = np.clip(1 - np.abs(edge - 9) / 5.0, 0, 1)
    tones = r.uniform(0.86, 1.08, size=(k, k))
    tone = tones[(y // cell) % k, (x // cell) % k]
    val = 0.56 * tone * (0.92 + 0.12 * grain) * (0.94 + 0.1 * mottle)
    sand = 0.42
    val = val * (1 - joint) + sand * joint - bevel * 0.03
    albedo = np.dstack([val * 1.0, val * 0.975, val * 0.94])
    hgt = 0.6 + 0.1 * grain - 0.7 * joint - 0.15 * bevel
    smooth = 0.2 + 0.06 * mottle - 0.1 * joint
    save_set("Paving", albedo, hgt, smooth, 4.0)

def dirt():
    seed = 1600
    soil = fbm(N, seed, ((2, 6, 0.4), (6, 24, 0.35), (24, 120, 0.25)))
    grain = band_noise(N, 300, 1000, seed + 1)
    sh, st = stones(N, 9000, 2.5, 9.0, seed + 2, 90, 170)
    sh = blur(sh, 1.0)
    base = 0.36 * (0.8 + 0.4 * soil) * (0.9 + 0.2 * grain)
    val = np.where(st > 0, st * 0.8, base)
    albedo = np.dstack([val * 1.0, val * 0.82, val * 0.62])
    hgt = soil * 0.6 + sh * 0.5 + grain * 0.1
    save_set("Dirt", albedo, hgt, np.full((N, N), 0.08) + 0.05 * (1 - soil), 5.0)

# ---------------------------------------------------------------- macro and decals
def macro():
    n = 512
    m = fbm(n, 900, ((1, 3, 0.55), (3, 9, 0.3), (9, 30, 0.15)))
    g = 0.5 + (m - 0.5) * 0.5
    Image.fromarray(np.clip(g * 255, 0, 255).astype(np.uint8), "L").convert("RGB").save(os.path.join(OUT, "LobbyMacro.png"))
    print("macro")

def decal_skid(name, seed, curve):
    """Two tyre tracks along a curve, broken and fading in and out (dark, alpha)."""
    w, h = 2048, 512
    r = rng(seed)
    a = np.zeros((h, w))
    im = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(im)
    for track in (-1, 1):
        pts = []
        for i in range(160):
            t = i / 159
            x = 60 + t * (w - 120)
            y = h / 2 + track * 70 + curve * math.sin(t * math.pi) * 120 - curve * 60
            pts.append((x, y))
        for i in range(len(pts) - 1):
            k = math.sin(math.pi * i / len(pts)) ** 0.6
            val = int(255 * k * (0.78 + 0.22 * math.sin(i * 0.11 + track)))
            d.line([pts[i], pts[i + 1]], fill=val, width=int(r.uniform(38, 50)))
    a = np.asarray(im, dtype=np.float64) / 255.0
    # streaks along the mark: a noise that changes across it (y) and hardly along it (x)
    streak = band_noise(512, 20, 200, seed + 1)
    streak = np.asarray(Image.fromarray((streak * 255).astype(np.uint8)).resize((w // 16, h), Image.BILINEAR).resize((w, h), Image.BILINEAR),
                        dtype=np.float64) / 255.0
    a = blur(a, 3) * (0.55 + 0.45 * streak)
    rgba = np.dstack([np.full((h, w), 0.03), np.full((h, w), 0.03), np.full((h, w), 0.035), np.clip(a * 0.85, 0, 1)])
    save_rgba("LobbyDecal_%s.png" % name, rgba)

def decal_blob(name, seed, color, alpha, edge_noise=0.5, size=1024):
    n = size
    y, x = np.mgrid[0:n, 0:n]
    cx = cy = n / 2
    r = np.sqrt((x - cx) ** 2 + (y - cy) ** 2) / (n * 0.42)
    nz = band_noise(n, 2, 10, seed)
    fine = band_noise(n, 20, 90, seed + 1)
    shape = np.clip(1.0 - r - (nz - 0.5) * edge_noise, 0, 1)
    a = np.clip(shape * 3.0, 0, 1) * (0.6 + 0.4 * fine) * alpha
    rgba = np.dstack([np.full((n, n), color[0]), np.full((n, n), color[1]), np.full((n, n), color[2]), a])
    save_rgba("LobbyDecal_%s.png" % name, rgba)

def decal_crack(name, seed):
    n = 1024
    c = crack_map(n, seed, 3, 1.4)
    y, x = np.mgrid[0:n, 0:n]
    fade = np.clip(1 - np.sqrt((x - n / 2) ** 2 + (y - n / 2) ** 2) / (n * 0.48), 0, 1) ** 0.5
    a = np.clip(c * 1.6, 0, 1) * fade
    rgba = np.dstack([np.full((n, n), 0.04), np.full((n, n), 0.04), np.full((n, n), 0.045), a * 0.9])
    save_rgba("LobbyDecal_%s.png" % name, rgba)

def decal_patch():
    n = 1024
    y, x = np.mgrid[0:n, 0:n]
    # a rectangle of fresher asphalt, its edges ragged and sealed with a darker bead
    ex = np.minimum(x, n - 1 - x)
    ey = np.minimum(y, n - 1 - y)
    e = np.minimum(ex, ey).astype(np.float64) + (band_noise(n, 4, 30, 1201) - 0.5) * 30
    inside = np.clip((e - 40) / 6.0, 0, 1)
    bead = np.clip(1 - np.abs(e - 40) / 7.0, 0, 1)
    grain = band_noise(n, 150, 450, 1202)
    tone = 0.09 + 0.03 * grain
    col = np.where(bead > 0.3, 0.05, tone)
    a = np.clip(inside * 0.85 + bead * 0.95, 0, 1)
    rgba = np.dstack([col, col, col * 1.04, a])
    save_rgba("LobbyDecal_Patch.png", rgba)

if __name__ == "__main__":
    import sys
    if "--only" in sys.argv:
        for name in sys.argv[sys.argv.index("--only") + 1:]:
            globals()[name]()
        raise SystemExit
    macro()
    asphalt("Asphalt", 100, 0.16, 40, 82, 52000, 0.0, False)
    asphalt("AsphaltWorn", 200, 0.22, 55, 105, 60000, 0.1, True)
    concrete()
    gravel()
    grass()
    paving()
    dirt()
    decal_skid("Skid_a", 1001, 0.0)
    decal_skid("Skid_b", 1002, 1.0)
    decal_blob("Oil_a", 1101, (0.02, 0.02, 0.025), 0.75)
    decal_blob("Oil_b", 1102, (0.05, 0.045, 0.04), 0.55, edge_noise=0.9)
    decal_crack("Crack_a", 1301)
    decal_crack("Crack_b", 1302)
    decal_patch()
    print("done", OUT)
