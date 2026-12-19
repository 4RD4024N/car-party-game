"""
The S13's one texture: flat colour swatches for every plain part, and drawn tiles for what used to be modelled (radiator
core, fans, lamp reflectors, tail lamps, grille slats, tyre tread, cam cover). 1024 x 1024, albedo only: the game's trim,
tyre and wheel shaders read _BaseMap and nothing else.

  A = Atlas(); A.swatch("Trim", (r, g, b)) -> uv; A.uv("rad", s, t) -> uv; A.save(path)
Colours are linear (as in the materials); the file is sRGB.
"""
import bpy
import numpy as np

N = 1024
#        x, y (from below), width, height
TILES = {"tread": (0, 960, 1024, 64), "wall": (0, 896, 1024, 64),
         "tail": (0, 768, 512, 128), "turn": (512, 768, 256, 64), "slats": (512, 832, 512, 64), "amber": (768, 768, 256, 64),
         "lamp": (0, 640, 512, 128), "corner": (512, 640, 256, 128), "intake": (768, 640, 256, 64), "plate": (768, 704, 256, 64),
         "rad": (0, 384, 256, 256), "fan": (256, 384, 256, 256), "cover": (512, 384, 128, 256), "seat": (640, 384, 128, 256)}
CELL = 48


def srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= 0.0031308, 12.92 * c, 1.055 * c ** (1 / 2.4) - 0.055)


class Atlas:
    def __init__(self):
        self.px = np.zeros((N, N, 3))
        self.px[:] = (0.02, 0.02, 0.022)
        self.cells = {}
        for name in TILES:
            x, y, w, h = TILES[name]
            s, t = np.meshgrid((np.arange(w) + .5) / w, (np.arange(h) + .5) / h)
            self.px[y:y + h, x:x + w] = getattr(self, "_" + name)(s, t)

    def uv(self, name, s, t, pad=2.0):
        """A place in a tile, s and t 0..1; kept 'pad' pixels off the neighbours."""
        x, y, w, h = TILES[name]
        return (x + pad + s * (w - 2 * pad)) / N, (y + pad + t * (h - 2 * pad)) / N

    def swatch(self, name, rgb):
        if name not in self.cells:
            i = len(self.cells)
            x, y = (i % (N // CELL)) * CELL, 384 - CELL * (i // (N // CELL) + 1)
            assert y >= 0, "atlas full"
            self.px[y:y + CELL, x:x + CELL] = rgb
            self.cells[name] = ((x + CELL / 2) / N, (y + CELL / 2) / N)
        return self.cells[name]

    def save(self, path):
        im = bpy.data.images.new("s13-coupe", N, N, alpha=False)
        out = np.ones((N, N, 4), np.float32)
        out[:, :, :3] = srgb(self.px)
        im.pixels.foreach_set(out.ravel())
        im.filepath_raw = path
        im.file_format = 'PNG'
        im.save()
        return im

    # ---- tiles: s along, t up -----------------------------------------------------------------------------------------
    @staticmethod
    def _mix(a, b, k):
        return np.asarray(a) * (1 - k[..., None]) + np.asarray(b) * k[..., None]

    @staticmethod
    def _step(x, e, w=.01):
        return np.clip((x - e) / w + .5, 0, 1)

    def _band(self, x, a, b, w=.01):
        return self._step(x, a, w) * (1 - self._step(x, b, w))

    def _tread(self, s, t):
        c = np.full(s.shape + (3,), .020)
        for g in (.26, .42, .58, .74):
            c = self._mix(c, (.006,) * 3, self._band(t, g - .025, g + .025, .02))
        a = (s * 64 + np.abs(t - .5) * 3) % 1
        return self._mix(c, (.007,) * 3, self._band(a, .0, .16, .05) * (1 - self._band(t, .40, .60, .02)))

    def _wall(self, s, t):                                       # t 0 bead .. 1 shoulder
        c = np.full(s.shape + (3,), .019)
        for g, k in ((.14, .010), (.20, .030), (.80, .010), (.86, .028)):
            c = self._mix(c, (k,) * 3, self._band(t, g - .02, g + .02, .02))
        return c

    def _tail(self, s, t):
        """s 0 the lamp's outer end, 1 its inner end."""
        rib = .90 + .16 * (np.sin(t * np.pi * 2 * 15) > 0)
        soft = .78 + .30 * np.sin(np.pi * np.clip(s, 0, 1)) ** .5
        red = np.array((.46, .014, .012)) * (rib * soft)[..., None]
        deep = np.array((.20, .007, .007)) * rib[..., None]
        amber = np.array((.70, .20, .012)) * (rib * soft)[..., None]
        smoke = np.array((.42, .43, .45)) * rib[..., None]
        inner = self._step(s, .655, .004)
        low = self._mix(red, deep, np.maximum(inner, 1 - self._step(t, .17, .02)))
        c = self._mix(low, self._mix(amber, smoke, inner), self._step(t, .51, .01))
        for k in (.20, .42):                                     # the bulbs' hot spots behind the red
            c += np.array((.28, .02, .015)) * np.exp(-((s - k) / .07) ** 2 - ((t - .32) / .12) ** 2)[..., None]
        line = np.maximum(self._band(t, .495, .525, .01), self._band(s, .652, .659, .003))
        edge = 1 - self._band(s, .006, .994, .004) * self._band(t, .03, .97, .02)
        return self._mix(c, (.012, .012, .014), np.maximum(line, edge))

    def _amber(self, s, t):
        rib = .88 + .20 * (np.sin(t * np.pi * 2 * 10) > 0)
        return np.array((.70, .20, .012)) * rib[..., None]

    def _turn(self, s, t):
        c = self._amber(s, t * .8)
        c += np.array((.25, .10, .01)) * np.exp(-((s - .5) / .2) ** 2 - ((t - .5) / .3) ** 2)[..., None]
        return c

    def _slats(self, s, t):
        a = (t * 4) % 1
        return self._mix(np.full(s.shape + (3,), .006), np.array((.052, .054, .058)), self._band(a, .24, .80, .10) * (.7 + .3 * a))

    def _intake(self, s, t):
        c = np.full(s.shape + (3,), .005)
        for g in (.22, .50, .78):
            c = self._mix(c, (.045, .047, .050), self._band(t, g - .05, g + .05, .03))
        return c * (.5 + .5 * t)[..., None]

    def _plate(self, s, t):
        c = np.full(s.shape + (3,), .74)
        edge = 1 - self._band(s, .025, .975, .01) * self._band(t, .07, .93, .04)
        return self._mix(c, (.10, .10, .11), edge)

    def _flutes(self, s, t, n):
        k = .5 + .5 * np.sin(s * np.pi * 2 * n)
        bowl = np.sin(np.pi * np.clip(t, 0, 1))
        return .030 + .20 * k * bowl ** 1.5 + .05 * self._band(t, .18, .34, .1)

    def _lamp(self, s, t):
        """The main unit's reflector: fine flutes, three dark bowls the projectors stand in."""
        v = self._flutes(s, t, 46)
        for k in (.200, .463, .750):
            d = np.hypot((s - k) * 4.15, t - .5)
            v = v * self._step(d, .47, .05) + .012 * (1 - self._step(d, .47, .05))
        edge = self._band(s, .02, .98, .03) * self._band(t, .06, .94, .08)
        return (v * (.25 + .75 * edge))[..., None] * np.array((.96, 1.0, 1.04))

    def _corner(self, s, t):
        v = self._flutes(s, t, 22)
        v += .34 * self._band(s, .30, .50, .06) * np.sin(np.pi * t) ** 2 * (.6 + .4 * np.sin(s * np.pi * 2 * 22))
        return np.clip(v, .012, 1)[..., None] * np.array((.97, 1.0, 1.03))

    def _rad(self, s, t):
        c = np.full(s.shape + (3,), .035)
        c = self._mix(c, (.12, .125, .13), self._band((s * 46) % 1, .2, .7, .2))
        return self._mix(c, (.36, .37, .38), self._band((t * 15) % 1, .30, .70, .12))

    def _fan(self, s, t):
        """One fan in its shroud."""
        x, y = s - .5, t - .5
        r, a = np.hypot(x, y), np.arctan2(y, x)
        c = np.full(s.shape + (3,), .045)
        c = self._mix(c, (.004,) * 3, 1 - self._step(r, .44, .01))
        blade = self._band(((a / (2 * np.pi) * 7) + r * .9) % 1, .12, .62, .04)
        c = self._mix(c, (.070,) * 3, blade * (1 - self._step(r, .41, .01)))
        c = self._mix(c, (.20, .20, .21), self._band(r, .435, .462, .008))
        return self._mix(c, (.13,) * 3, 1 - self._step(r, .11, .01))

    def _cover(self, s, t):
        """The red cam cover from above: four coils in a black valley, ribs, the filler cap."""
        red = np.array((.50, .040, .032))
        c = np.ones(s.shape + (3,)) * red * (.82 + .25 * self._band((t * 18) % 1, .2, .7, .2))[..., None]
        c = self._mix(c, (.030, .030, .032), self._band(s, .34, .66, .02) * self._band(t, .06, .94, .01))
        for k in (.17, .39, .61, .83):
            d = np.hypot(s - .5, (t - k) * 2)
            c = self._mix(c, (.22, .22, .23), 1 - self._step(d, .12, .02))
            c = self._mix(c, (.05, .05, .055), 1 - self._step(d, .07, .02))
        d = np.hypot(s - .17, (t - .12) * 2)
        return self._mix(c, (.02, .02, .022), 1 - self._step(d, .12, .02))

    def _seat(self, s, t):
        c = np.full(s.shape + (3,), .050)
        return self._mix(c, (.085, .085, .092), self._band((t * 12) % 1, .10, .90, .1) * self._band(s, .18, .82, .03))
