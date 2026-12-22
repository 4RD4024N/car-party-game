"""The creature's one texture: raw flesh, old bone, teeth, claws and rust, drawn; every plain colour is a square (caratlas.Atlas).

Flesh and rust repeat: a face takes its place from where it stands on the body (box_uv), its own copy of the pattern with a rim to
spare, so neighbours meet without a seam. Horns, bones and teeth take theirs from the sweep: s round them, t from root to tip.
Albedo only. In the alpha the dark insides are matt (caratlas.RUBBER): the game's sky rim turns a glossy hollow grey.
"""
import math
import numpy as np
import caratlas

#                x, y (from below), width, height
caratlas.TILES = {"tread": (0, 960, 1024, 64), "wall": (0, 896, 1024, 64), "flesh": (0, 384, 512, 512), "fleshdark": (512, 384, 512, 512),
                  "bone": (0, 0, 384, 240), "teeth": (384, 0, 256, 240), "claw": (640, 0, 144, 240), "rust": (784, 0, 240, 240)}
REPEAT = {"flesh": (64, 0.62), "fleshdark": (64, 0.62), "rust": (30, 0.42)}        # rim in pixels, metres one repeat covers
ROUND = 1.25                                                                     # turns a horn's tile covers
caratlas.KIND.update(Throat=caratlas.RUBBER, Pupil=caratlas.RUBBER, Underbody=caratlas.RUBBER)


def noise(h, w, size, seed, stretch=(1.0, 1.0), power=1.6):
    """Smooth noise 0..1 that repeats over h x w pixels; size: its coarsest lumps in pixels, stretch: (up, along)."""
    rnd = np.random.default_rng(seed)
    f = np.fft.fft2(rnd.standard_normal((h, w)))
    fy, fx = np.fft.fftfreq(h)[:, None] * stretch[0], np.fft.fftfreq(w)[None, :] * stretch[1]
    k = np.hypot(fx, fy) * size
    v = np.real(np.fft.ifft2(f * np.where(k > 0, 1.0 / (1.0 + k ** 2) ** power, 0)))
    r = np.argsort(np.argsort(v.ravel())).reshape(v.shape) / v.size              # even spread, whatever the size
    return r


def ridge(n, w):
    """Thin lines where the noise passes its middle: 1 on the line."""
    return np.clip(1 - np.abs(n - .5) / w, 0, 1)


class CreatureAtlas(caratlas.Atlas):
    def _wrap(self, name, img, matt=False):
        x, y, w, h = caratlas.TILES[name]
        pad = REPEAT[name][0]
        if matt:
            self.alpha[y:y + h, x:x + w] = caratlas.RUBBER
        return np.pad(img, ((pad, pad), (pad, pad), (0, 0)), mode="wrap")

    def _meat(self, name, seed, deep, mid, pale, cord):
        n = caratlas.TILES[name][2] - 2 * REPEAT[name][0]
        big, lump = noise(n, n, 90, seed), noise(n, n, 26, seed + 1)
        fibre = noise(n, n, 34, seed + 2, (1.0, 7.0), 1.3)
        c = self._mix(deep, mid, np.clip(.15 + .55 * big + .45 * (fibre - .5) + .25 * (lump - .5), 0, 1))
        c = self._mix(c, pale, .75 * np.clip((fibre - .80) / .15, 0, 1) * np.clip((big - .35) / .3, 0, 1))        # sinew
        c = self._mix(c, np.asarray(deep) * .35, np.clip((.16 - fibre) / .10, 0, 1) * .85)                         # splits between the strands
        c = self._mix(c, cord, .80 * ridge(noise(n, n, 60, seed + 3), .022))                                       # veins, one net over another
        c = self._mix(c, cord, .55 * ridge(noise(n, n, 30, seed + 4), .020))
        c = self._mix(c, np.asarray(deep) * .22, np.clip((noise(n, n, 44, seed + 5) - .84) / .06, 0, 1))           # clotted hollows
        return self._wrap(name, c, name == "fleshdark")

    def _flesh(self, s, t):
        return self._meat("flesh", 11, (.060, .008, .009), (.250, .030, .026), (.35, .145, .095), (.050, .004, .022))

    def _fleshdark(self, s, t):
        return self._meat("fleshdark", 31, (.020, .004, .006), (.095, .013, .015), (.21, .085, .065), (.016, .002, .010))

    def _horned(self, w, h, seed, root, mid, tip, crack, cracks, rough=.50, blots=.55):
        core = int(round(w / ROUND))
        grain = noise(h, core, 30, seed, (1.0, .45), 1.1)
        split = ridge(noise(h, core, 44, seed + 1, (.55, 1.6)), .020) * (noise(h, core, 60, seed + 2) > 1 - cracks)
        blot = noise(h, core, 34, seed + 3)
        wrap = lambda a: np.concatenate([a, a[:, :w - core]], 1)
        grain, split, blot = wrap(grain), wrap(split), wrap(blot)
        t = np.linspace(0, 1, h)[:, None] + (blot - .5) * .22
        c = self._mix(np.broadcast_to(root, (h, w, 3)), mid, np.clip((t - .06) / .30, 0, 1))
        c = self._mix(c, tip, np.clip((t - .60) / .40, 0, 1))
        c = c * (1.0 - .5 * rough + rough * grain[..., None])
        c = self._mix(c, np.asarray(root) * .8, blots * np.clip((blot - .55) / .45, 0, 1))
        return self._mix(c, crack, .9 * split)

    def _bone(self, s, t):
        return self._horned(384, 240, 51, (.085, .030, .018), (.40, .335, .225), (.50, .44, .33), (.045, .022, .014), .45, .30, .75)

    def _teeth(self, s, t):
        return self._horned(256, 240, 61, (.110, .012, .010), (.46, .35, .15), (.70, .62, .42), (.10, .045, .018), .40, .30, .45)

    def _claw(self, s, t):
        return self._horned(144, 240, 71, (.20, .12, .075), (.045, .032, .026), (.012, .009, .009), (.10, .07, .05), .35)

    def _rust(self, s, t):
        n = caratlas.TILES["rust"][2] - 2 * REPEAT["rust"][0]
        a, b = noise(n, n, 50, 81), noise(n, n, 9, 82, power=1.0)
        c = self._mix((.030, .016, .012), (.150, .055, .022), np.clip(1.3 * a - .2 + .5 * (b - .5), 0, 1))
        return self._wrap("rust", self._mix(c, (.30, .12, .040), np.clip((b - .80) / .12, 0, 1) * a), True)

    def box_uv(self, tile, pts, normal):
        """A face's places in a repeating tile, seen along the axis it faces most; None when it is too big for one copy."""
        x, y, w, h = caratlas.TILES[tile]
        pad, metres = REPEAT[tile]
        core = w - 2 * pad
        k = max(range(3), key=lambda i: abs(normal[i]))
        q = [((p.y, p.z) if k == 0 else (p.x, p.z) if k == 1 else (p.y, p.x)) for p in pts]         # strands run along the car
        q = [(a / metres, b / metres) for a, b in q]
        ca, cb = (math.floor(sum(p[i] for p in q) / len(q)) for i in (0, 1))
        rim = (pad - 3) / core
        out = [(a - ca, b - cb) for a, b in q]
        if any(not -rim <= v <= 1 + rim for p in out for v in p):
            return None
        return [((x + pad + a * core) / caratlas.N, (y + pad + b * core) / caratlas.N) for a, b in out]

    def horn_uv(self, tile, st):
        """st: (turn 0..1, along 0..1) of each corner."""
        s = [p[0] for p in st]
        s = [a + (1 if max(s) - a > .5 else 0) for a in s]
        return [self.uv(tile, min(a / ROUND, 1.0), p[1]) for a, p in zip(s, st)]
