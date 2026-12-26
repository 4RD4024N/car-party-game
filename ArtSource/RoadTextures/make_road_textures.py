# Seamless road surfaces for the generated maps (Race Asphalt, Worn Road, Combat Dirt, Map Track Palette; RoadTexture.hlsl reads them).
# Two kinds of map, both tiling:
#   T_Road_<Set>_Albedo (rgb sRGB, smoothness in A) + T_Road_<Set>_Normal: the stones themselves, TILE metres a tile. The shader
#     divides the albedo by its mean, so a material keeps its own colour and the set only gives the pattern.
#   T_Road_<Wear>_Wear (linear; R tone 0.5 = none, G height, B smoothness shift 0.5 = none, A crack): what is seen far down the
#     road, WEAR metres a tile, u across the road and v along it: paver lanes and seams, drag streaks, blotches, cracks, patches.
#     Long shapes along the road outlive the mips at a glancing angle, fine stones do not.
# usage: python3 make_road_textures.py <out dir> [set ...]     writes roads.json with each set's mean albedo and smoothness
import json, os, sys
import numpy as np
from PIL import Image
from scipy.spatial import cKDTree

N = 2048
TILE = 3.0
WEAR = 24.0
OUT = sys.argv[1]
ONLY = set(sys.argv[2:])
os.makedirs(OUT, exist_ok=True)
V, U = (np.mgrid[0:N, 0:N] + 0.5) / N


def noise(cycles, seed, stretch=1.0, lo=0.0):
    """Tiling noise, about unit spread; cycles a tile, stretch > 1 draws it out along v."""
    r = np.random.default_rng(seed)
    f = np.fft.fft2(r.standard_normal((N, N)))
    ky = np.fft.fftfreq(N)[:, None] * N * stretch
    kx = np.fft.fftfreq(N)[None, :] * N
    k = np.sqrt(kx * kx + ky * ky)
    band = np.exp(-((k / cycles) ** 2)) - (np.exp(-((k / lo) ** 2)) if lo > 0 else 0)
    n = np.real(np.fft.ifft2(f * band))
    n -= n.mean()
    return n / (n.std() + 1e-9)


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def stones(size, seed, warp=0.12):
    """Voronoi chips of `size` metres: distance in from the chip's edge (m), and three random numbers a chip."""
    r = np.random.default_rng(seed)
    c = int(round(TILE / size))
    g = np.stack(np.meshgrid(np.arange(c), np.arange(c)), -1).reshape(-1, 2)
    pts = ((g + 0.08 + 0.84 * r.random(g.shape)) / c) % 1.0
    wu = noise(c * 1.6, seed + 1) * warp * 0.5 / c
    wv = noise(c * 1.6, seed + 2) * warp * 0.5 / c
    q = np.stack([(U + wu) % 1.0, (V + wv) % 1.0], -1).reshape(-1, 2)
    d, i = cKDTree(pts, boxsize=1.0).query(q, k=2, workers=-1)
    edge = ((d[:, 1] - d[:, 0]) * 0.5 * TILE).reshape(N, N)
    return edge, r.random((len(pts), 3))[i[:, 0]].reshape(N, N, 3)


def srgb(x):
    x = np.clip(x, 0, 1)
    return np.where(x <= 0.0031308, x * 12.92, 1.055 * np.power(x, 1 / 2.4) - 0.055)


def normal(height, metres):
    px = metres / N
    dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) / (2 * px)
    # image rows run down, v runs up: rows are flipped on saving, so along v is along the rows here
    dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) / (2 * px)
    n = np.stack([-dx, -dy, np.ones_like(dx)], -1)
    return n / np.linalg.norm(n, axis=-1, keepdims=True)


def save(a, name):
    Image.fromarray((np.clip(a, 0, 1)[::-1] * 255 + 0.5).astype(np.uint8)).save(os.path.join(OUT, name + ".png"))


means_path = os.path.join(OUT, "roads.json")
means = json.load(open(means_path)) if os.path.exists(means_path) else {}


def aggregate(name, seed, fine, big, share, depth, binder, tones, spread, pale, warm, worn, pores, sand=None, sand_colour=None):
    """Stone in binder. fine, big: chip sizes (m); share: big chips' share; depth: how proud (m); tones: stone albedo from-to (linear);
    pale: share of pale stones; worn: 0 sharp crowns .. 1 polished flat; pores: share of holes; sand: how much of the gaps it fills."""
    e1, r1 = stones(fine, seed)
    e2, r2 = stones(big, seed + 10)
    # rounded shoulder up to a crown, flattened by traffic
    def crown(e, size):
        t = np.clip(e / (size * 0.32), 0, 1)
        return np.minimum(np.sqrt(1 - (1 - t) ** 2), 1 - 0.35 * worn) / (1 - 0.35 * worn)
    here1 = r1[..., 2] > spread
    h1 = crown(e1 - fine * 0.05, fine) * (0.55 + 0.45 * r1[..., 1]) * here1
    here2 = r2[..., 2] < share
    h2 = crown(e2 - big * 0.06, big) * (0.75 + 0.35 * r2[..., 1]) * here2
    top = h2 > h1 * 0.9
    h = np.where(top, np.maximum(h2, h1 * 0.9), h1)
    shade = np.where(top, r2[..., 0], r1[..., 0])
    tint = np.where(top, r2[..., 1], r1[..., 1])
    cover = smooth(0.12, 0.45, h)
    grit = noise(700, seed + 20)
    hole = smooth(1.0, 1.7, noise(150, seed + 21) + 0.3 * grit) * pores * (1 - 0.6 * top)
    stone = tones[0] + (tones[1] - tones[0]) * shade ** 1.4
    stone = np.where(shade > 1 - pale, tones[1] * 1.35, stone)
    stone = stone * (1 + 0.05 * grit)
    base = binder * (1 + 0.10 * grit)
    grey = base + (stone - base) * cover
    grey *= 1 - 0.55 * hole
    # the gap round each stone lies in its own shadow
    grey *= 0.78 + 0.22 * smooth(0.0, 0.35, h)
    rgb = np.repeat(grey[..., None], 3, -1)
    lean = (tint - 0.5)[..., None] * cover[..., None] * warm
    rgb = rgb * (1 + lean * np.array([1.0, 0.15, -0.9]))
    height = h * (1 - hole) - hole * 0.6
    gloss = 0.16 + 0.16 * cover * (0.5 + worn) - 0.10 * hole + 0.02 * grit
    if sand is not None:
        fill = smooth(0.62, 0.25, h + 0.16 * noise(30, seed + 30) + 0.08 * grit - (sand - 0.5) * 0.6)
        rgb = rgb * (1 - fill[..., None]) + np.array(sand_colour) * (1 + 0.07 * grit)[..., None] * fill[..., None]
        height = np.maximum(height, 0.42 * fill)
        gloss = gloss * (1 - fill) + 0.06 * fill
    write(name, rgb, gloss, height * depth)


def write(name, rgb, gloss, height):
    n = normal(height, TILE)
    save(np.dstack([srgb(rgb), np.clip(gloss, 0, 1)]), f"T_Road_{name}_Albedo")
    save(n * 0.5 + 0.5, f"T_Road_{name}_Normal")
    means[name] = {"mean": float(rgb.mean()), "smooth": float(np.clip(gloss, 0, 1).mean()), "contrast": float(rgb.mean(-1).std() / rgb.mean())}
    print(name, means[name], flush=True)


def earth(name, seed, clods, pebble, share, depth, tone, warm):
    """Packed ground: clods and crumbs, pebbles pressed into it."""
    grit = noise(650, seed)
    crumb = noise(170, seed + 1, lo=40)
    clod = noise(34, seed + 2, lo=6)
    e, r = stones(pebble, seed + 3, 0.2)
    peb = np.clip((e - pebble * 0.10) / (pebble * 0.3), 0, 1) * (r[..., 2] < share)
    dome = np.sqrt(1 - (1 - peb) ** 2)
    e2, r2 = stones(pebble * 0.45, seed + 4, 0.2)
    peb2 = np.clip((e2 - pebble * 0.05) / (pebble * 0.14), 0, 1) * (r2[..., 2] < share * 1.4)
    dome2 = np.sqrt(1 - (1 - peb2) ** 2)
    ground = 0.7 * clods * clod + 0.22 * crumb + 0.03 * grit
    grey = tone * (1 + 0.13 * clods * clod + 0.10 * crumb + 0.06 * grit)
    grey *= 1 - 0.25 * smooth(0.6, 1.8, -crumb)
    for d, q in ((dome2, r2), (dome, r)):
        k = smooth(0.1, 0.5, d)
        grey = grey * (1 - k) + tone * (0.75 + 0.75 * q[..., 0]) * k
    rgb = np.repeat(grey[..., None], 3, -1)
    lean = ((r[..., 1] - 0.5) * smooth(0.1, 0.5, dome) - 0.2 * smooth(0.1, 0.5, np.maximum(dome, dome2)))[..., None] * warm
    rgb = rgb * (1 + lean * np.array([0.8, 0.0, -1.0]))
    height = ground * depth + np.maximum(dome * 0.35, dome2 * 0.16) * pebble
    write(name, rgb, 0.12 + 0.12 * smooth(0.2, 0.8, np.maximum(dome, dome2)) + 0.02 * crumb, height)


# ---- wear, WEAR metres a tile

def wander(t, seed, amp, harmonics=(1, 2, 3, 5)):
    r = np.random.default_rng(seed)
    return sum(amp / (i + 1) * np.sin(2 * np.pi * (k * t + r.random())) for i, k in enumerate(harmonics))


def wrap(a):
    return (a + 0.5) % 1.0 - 0.5


class Wear:
    def __init__(self, seed):
        self.seed = seed
        self.tone, self.gloss = np.zeros((N, N)), np.zeros((N, N))
        self.height, self.crack = np.ones((N, N)), np.zeros((N, N))
        self.rough = noise(500, seed + 77)

    def blotches(self, cm, amount, seed, stretch=1.0, gloss=0.0):
        n = noise(WEAR * 100 / cm, self.seed + seed, stretch, lo=WEAR * 100 / cm * 0.25)
        n = np.tanh(n * 0.8)
        self.tone += n * amount
        self.gloss -= n * gloss

    def lane(self, x, width, amount, seed):
        """A stretch of the road laid in its own pass: a shade of its own, x and width in metres from the middle."""
        d = np.abs(wrap(U - x / WEAR)) * WEAR
        self.tone += amount * smooth(width * 0.5 + 0.03, width * 0.5 - 0.03, d + wander(V, self.seed + seed, 0.03))

    def line(self, x, seed, width, keep=-9.0, amp=0.02, across=False, tar=False, hair=False):
        a, b = (V, U) if across else (U, V)
        c = x / WEAR + wander(b, self.seed + seed, amp)
        fray = noise(160, self.seed + seed + 5) * 0.012 / WEAR
        d = np.abs(wrap(a - c + fray)) * WEAR
        s = wander(b, self.seed + seed + 9, 1.0, (1, 2, 3))
        w = width * smooth(keep - 0.3, keep + 0.3, s)
        on = np.clip(w / (width * 0.4), 0, 1)
        if tar:
            m = smooth(0.012, -0.012, d - w * 0.5) * on
            self.tone = self.tone * (1 - m) - 0.17 * m
            self.gloss = self.gloss * (1 - m) + 0.2 * m
            self.crack *= 1 - m
            return
        px = WEAR / N
        m = smooth(px, -px * 0.5, d - np.maximum(w, px) * 0.5) * on
        self.crack = np.maximum(self.crack, m * (0.6 if hair else 1.0))
        self.height = np.minimum(self.height, 1 - m)
        self.tone += 0.05 * smooth(0.10, 0.0, d) * on * (1 - m)

    def patch(self, x, y, w, h, tone, seed):
        """A repair cut square and filled with newer asphalt, sealed round its edge."""
        du = np.abs(wrap(U - x / WEAR)) * WEAR + wander(V * 3, self.seed + seed, 0.01, (1, 2))
        dv = np.abs(wrap(V - y / WEAR)) * WEAR + wander(U * 3, self.seed + seed + 1, 0.01, (1, 2))
        q = np.maximum(du - w * 0.5, dv - h * 0.5)
        m = smooth(0.012, -0.012, q)
        rim = smooth(0.045, 0.02, np.abs(q))
        self.tone = self.tone * (1 - 0.6 * m) + tone * m
        self.crack *= 1 - m
        self.height = np.maximum(self.height, m)
        self.tone = self.tone * (1 - 0.8 * rim) - 0.13 * rim
        self.gloss = self.gloss * (1 - rim) + 0.16 * rim

    def save(self, name):
        tone = 0.5 + self.tone + self.rough * 0.012 - 0.27 * self.crack
        # the tile's own mean is no shade: a road keeps its material's colour
        tone += 0.5 - tone.mean()
        gloss = 0.5 + self.gloss - 0.15 * self.crack
        save(np.dstack([tone, self.height, gloss, self.crack]), f"T_Road_{name}_Wear")
        print(name, "wear spread", float(tone.std()), flush=True)


def circuit():
    # a kept circuit: three clean paver passes, fine drag lines, hardly a crack
    w = Wear(100)
    w.blotches(14, 0.030, 1, gloss=0.02)
    w.blotches(55, 0.030, 2, 2.0, gloss=0.03)
    w.blotches(9, 0.035, 3, 40.0)
    w.blotches(40, 0.040, 4, 30.0, gloss=0.03)
    w.lane(0.0, 4.6, 0.035, 5)
    w.lane(9.0, 3.6, -0.02, 6)
    w.line(2.3, 7, 0.022, -0.4, 0.0012, tar=True)
    w.line(-2.3, 8, 0.02, 0.1, 0.0012, tar=True)
    w.line(9.0, 9, 0.03, -9, 0.0004, across=True, tar=True)
    w.line(-5.1, 10, 0.012, 0.7, 0.004, hair=True)
    w.save("Circuit")


def mountain():
    # a mountain or country road: frost cracks across, open lane joints, tar bands, repairs
    w = Wear(200)
    w.blotches(18, 0.045, 1, gloss=0.03)
    w.blotches(80, 0.050, 2, 1.6, gloss=0.04)
    w.blotches(12, 0.035, 3, 30.0)
    w.blotches(60, 0.045, 4, 22.0, gloss=0.03)
    w.lane(-2.9, 5.6, 0.035, 5)
    w.line(0.1, 11, 0.030, -0.5, 0.004)
    w.line(3.9, 13, 0.022, 0.0, 0.010)
    w.line(-4.3, 15, 0.020, 0.2, 0.012)
    w.line(4.0, 17, 0.022, -0.2, 0.012, across=True)
    w.line(-7.0, 19, 0.016, 0.3, 0.015, across=True, hair=True)
    w.line(9.5, 21, 0.016, 0.5, 0.012, across=True, hair=True)
    w.line(-1.6, 23, 0.085, 0.2, 0.010, tar=True)
    w.line(-2.4, 25, 0.075, 0.0, 0.010, across=True, tar=True)
    w.patch(-2.6, 7.5, 2.3, 3.4, -0.075, 27)
    w.patch(2.9, -8.6, 1.6, 2.2, 0.055, 29)
    w.save("Mountain")


def desert():
    # baked by the sun: pale, wide thermal cracks across, sand combed along by the wind and the cars
    w = Wear(300)
    w.blotches(22, 0.035, 1, gloss=0.02)
    w.blotches(120, 0.055, 2, 2.5, gloss=0.04)
    w.blotches(10, 0.040, 3, 36.0)
    w.blotches(75, 0.055, 4, 14.0, gloss=0.05)
    w.lane(1.6, 6.0, 0.03, 5)
    w.line(6.0, 31, 0.026, -0.5, 0.008, across=True)
    w.line(-5.5, 33, 0.022, 0.0, 0.010, across=True)
    w.line(-1.4, 35, 0.020, 0.2, 0.007)
    w.line(4.6, 37, 0.014, 0.5, 0.012, hair=True)
    w.line(0.3, 39, 0.07, 0.4, 0.008, across=True, tar=True)
    w.save("Desert")


def street():
    # a town's streets, read in world metres, so nothing may run one way only: repairs, trenches, blotches
    w = Wear(400)
    w.blotches(16, 0.040, 1, gloss=0.02)
    w.blotches(70, 0.050, 2, gloss=0.04)
    w.blotches(260, 0.045, 3, gloss=0.03)
    w.patch(-6.5, 5.5, 2.6, 1.9, -0.07, 41)
    w.patch(5.2, -3.0, 1.5, 4.2, -0.055, 43)
    w.patch(1.0, 9.6, 3.0, 1.2, 0.05, 45)
    w.line(8.6, 47, 0.020, 0.0, 0.016)
    w.line(-3.4, 49, 0.018, 0.2, 0.016, across=True)
    w.line(-9.6, 51, 0.065, 0.3, 0.012, tar=True)
    w.line(10.0, 53, 0.060, 0.4, 0.012, across=True, tar=True)
    w.save("Street")


def track():
    # a dirt road: tyre lines along, trodden and loose ground, no cracks
    w = Wear(500)
    w.blotches(20, 0.055, 1)
    w.blotches(70, 0.060, 2, 1.8, gloss=0.03)
    w.blotches(11, 0.045, 3, 26.0)
    w.blotches(45, 0.060, 4, 16.0, gloss=0.03)
    w.height = np.clip(0.6 + 0.14 * noise(WEAR * 100 / 30, 507, 1.3) + 0.12 * noise(WEAR * 100 / 26, 509, 14.0), 0, 1)
    w.save("Track")


SETS = {
    # dense, dark, tight stone: circuits, marina, stunt, airport
    "Circuit": lambda: aggregate("Circuit", 11, 0.0095, 0.015, 0.22, 0.0016, 0.10, (0.12, 0.30), 0.06, 0.05, 0.10, 0.6, 0.5),
    # coarse, open, frost-picked: mountain and country roads
    "Mountain": lambda: aggregate("Mountain", 23, 0.012, 0.021, 0.36, 0.0030, 0.085, (0.13, 0.40), 0.14, 0.10, 0.16, 0.2, 0.9),
    # worn flat by sand, and sand in every gap
    "Desert": lambda: aggregate("Desert", 37, 0.011, 0.019, 0.30, 0.0018, 0.12, (0.15, 0.34), 0.10, 0.06, 0.22, 0.9, 0.3, 0.42, (0.36, 0.27, 0.175)),
    # a town's: middling stone, polished by traffic
    "Street": lambda: aggregate("Street", 41, 0.0105, 0.017, 0.26, 0.0019, 0.11, (0.13, 0.33), 0.09, 0.07, 0.10, 0.75, 0.6),
    "Earth": lambda: earth("Earth", 53, 1.0, 0.040, 0.16, 0.0035, 0.25, 0.25),
    "Sand": lambda: earth("Sand", 67, 0.6, 0.026, 0.10, 0.0022, 0.30, 0.15),
    "CircuitWear": circuit, "MountainWear": mountain, "DesertWear": desert, "StreetWear": street, "TrackWear": track,
}
if __name__ == "__main__":  # make_ground_textures.py borrows the tools above
    for key, make in SETS.items():
        if not ONLY or key in ONLY:
            make()
    json.dump(means, open(means_path, "w"), indent=1)
