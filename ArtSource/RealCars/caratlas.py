"""
A car's one texture: flat colour swatches for every plain part, and drawn tiles for what need not be modelled (radiator core,
fans, lamp reflectors, tail lamps, grille slats and mesh, intercooler, dials, brake disc, carbon weave, tyres, cam cover).
1024 x 1024, albedo only: the game's trim, tyre and wheel shaders read _BaseMap and nothing else.

  A = Atlas("my-car"); A.swatch("Trim", (r, g, b)) -> uv; A.uv("rad", s, t) -> uv; A.save(path)
Colours are linear (as in the materials); the file is sRGB.

Another car's lamps look different: subclass it and draw the tile anew, its place in the picture stays:
  class Mine(Atlas):
      def _tail(self, s, t): ...      s along, t up, both 0..1 arrays -> colours (..., 3)
"""
import math
import bpy
import numpy as np

N = 1024
#        x, y (from below), width, height
TILES = {"tread": (0, 960, 1024, 64), "wall": (0, 896, 1024, 64),
         "tail": (0, 768, 512, 128), "turn": (512, 768, 256, 64), "slats": (512, 832, 512, 64), "amber": (768, 768, 256, 64),
         "lamp": (0, 640, 512, 128), "corner": (512, 640, 256, 128), "disc": (768, 640, 256, 64), "plate": (768, 704, 256, 64),
         "rad": (0, 384, 256, 256), "fan": (256, 384, 256, 256), "cover": (512, 384, 128, 256), "speedo": (640, 384, 128, 128), "tacho": (640, 512, 128, 128),
         "carbon": (768, 384, 256, 256), "mesh": (0, 0, 512, 176), "core": (0, 176, 512, 64), "cooler": (512, 0, 512, 176)}
MESH_W, MESH_H = .40, .1375                                       # metres the mesh tile covers
MESH_CELL = .017                                                # across a cell's flats
CARBON = .50                                                    # metres the carbon tile covers
CELL = 48
# polished metal: how much of a colour square is chrome, kept in the alpha (1 - chrome); Car Trim draws the reflection. As CarVisuals.SetSurface
CHROME = {"Chrome": 1.0, "ChromeDark": .6, "Exhaust": .4, "Silver": .8, "Bright": 1.0}
# plastics, also in the alpha: the levels Car Trim tells apart (1 plain; under .65 chrome)
GRAINED, GLOSS, RUBBER = .90, .80, .70
KIND = {"Trim": GRAINED, "TrimGrey": GRAINED, "Dash": GRAINED, "Gloss": GLOSS, "Blade": GLOSS, "Livery": GLOSS, "Rubber": RUBBER, "Hose": RUBBER}


def srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= 0.0031308, 12.92 * c, 1.055 * c ** (1 / 2.4) - 0.055)


class Atlas:
    def __init__(self, name):
        self.name = name
        self.px = np.zeros((N, N, 3))
        self.px[:] = (0.02, 0.02, 0.022)
        self.alpha = np.ones((N, N))                             # 0 in the mesh's holes (material LampMesh cuts them out); on the colour squares: chrome and plastics
        self.cells = {}
        for name in TILES:
            x, y, w, h = TILES[name]
            s, t = np.meshgrid((np.arange(w) + .5) / w, (np.arange(h) + .5) / h)
            self.px[y:y + h, x:x + w] = getattr(self, "_" + name)(s, t)

    def uv(self, name, s, t, pad=2.0):
        """A place in a tile, s and t 0..1; kept 'pad' pixels off the neighbours."""
        x, y, w, h = TILES[name]
        return (x + pad + s * (w - 2 * pad)) / N, (y + pad + t * (h - 2 * pad)) / N

    @staticmethod
    def mesh_uv(qs):
        """A face's places in the mesh tile from its corners laid flat (metres), true to size. The pattern repeats, so each face
        starts over by whole cells and neighbours still meet: a face may be up to .38 x .105 m."""
        px, py = MESH_CELL, MESH_CELL * math.sqrt(3)
        bx = math.floor(min(q[0] for q in qs) / px + 1e-6) * px
        by = math.floor(min(q[1] for q in qs) / py + 1e-6) * py
        x, y, w, h = TILES["mesh"]
        out = [((q[0] - bx) / MESH_W, (q[1] - by) / MESH_H) for q in qs]
        assert all(-1e-4 <= a <= 1 and -1e-4 <= b <= 1 for a, b in out), ("a mesh face is too big", qs)
        return [((x + a * w) / N, (y + b * h) / N) for a, b in out]

    def swatch(self, name, rgb):
        if name not in self.cells:
            i = len(self.cells)
            x, y = (i % (N // CELL)) * CELL, 384 - CELL * (i // (N // CELL) + 1)
            assert y >= 240, "atlas full"
            self.px[y:y + CELL, x:x + CELL] = rgb
            self.alpha[y:y + CELL, x:x + CELL] = 1 - CHROME[name] if name in CHROME else KIND.get(name, 1.0)
            self.cells[name] = ((x + CELL / 2) / N, (y + CELL / 2) / N)
        return self.cells[name]

    def save(self, path):
        im = bpy.data.images.new(self.name, N, N, alpha=True)
        im.alpha_mode = 'CHANNEL_PACKED'
        out = np.ones((N, N, 4), np.float32)
        out[:, :, :3] = srgb(self.px)
        out[:, :, 3] = self.alpha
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

    def _prisms(self, u, t, n=10):
        """The inside of a lens pressed in small pyramids: each facet its own light."""
        x, y = (u * n) % 1 - .5, (t * n) % 1 - .5
        up, side = np.abs(y) > np.abs(x), x > 0
        v = np.where(up, np.where(y > 0, 1.16, .80), np.where(side, 1.04, .92))
        return np.where(np.maximum(np.abs(x), np.abs(y)) > .455, .70, v)

    def _tail(self, s, t):
        """s 0 the lamp's outer end, 1 its inner end."""
        rib = self._prisms(s * 3.9, t)
        soft = .78 + .30 * np.sin(np.pi * np.clip(s, 0, 1)) ** .5
        red = np.array((.46, .014, .012)) * (rib * soft)[..., None]
        deep = np.array((.20, .007, .007)) * rib[..., None]
        amber = np.array((.70, .20, .012)) * (rib * soft)[..., None]
        smoke = np.array((.42, .43, .45)) * rib[..., None]
        inner = self._step(s, .655, .004)
        smoke = np.array((.42, .43, .45)) * (.86 + .22 * (np.sin(s * np.pi * 2 * 64) > 0))[..., None]     # the reversing lamp: upright flutes
        low = self._mix(red, deep, np.maximum(inner, 1 - self._step(t, .17, .02)))
        c = self._mix(low, self._mix(amber, smoke, inner), self._step(t, .51, .01))
        for k in (.20, .42):                                     # the bulbs' hot spots behind the red
            c += np.array((.28, .02, .015)) * np.exp(-((s - k) / .07) ** 2 - ((t - .32) / .12) ** 2)[..., None]
        line = np.maximum(self._band(t, .495, .525, .01), self._band(s, .652, .659, .003))
        edge = 1 - self._band(s, .006, .994, .004) * self._band(t, .03, .97, .02)
        return self._mix(c, (.012, .012, .014), np.maximum(line, edge))

    def _amber(self, s, t):
        return np.array((.70, .20, .012)) * self._prisms(s * 3.0, t, 8)[..., None]

    def _turn(self, s, t):
        c = self._amber(s, t * .8)
        c += np.array((.25, .10, .01)) * np.exp(-((s - .5) / .2) ** 2 - ((t - .5) / .3) ** 2)[..., None]
        return c

    def _slats(self, s, t):
        a = (t * 4) % 1                                          # a blade: lit upper edge, face falling into shade, black gap
        c = self._mix(np.full(s.shape + (3,), .003), np.array((.030, .031, .034)), self._band(a, .30, .90, .04))
        c = self._mix(c, (.120, .124, .130), self._band(a, .78, .90, .04))
        post = self._band((s * 8 + .5) % 1, .485, .515, .006)    # (the uprights that hold the blades)
        return self._mix(c, (.016, .016, .018), post * .8)

    def _mesh(self, s, t):
        """Honeycomb wire; the holes are cut by the alpha. The wire's colour runs on under the holes, so no edge darkens."""
        x, y, a = s * MESH_W, t * MESH_H, MESH_CELL
        px, py = x / a, y / a
        rx, ry = 1.0, math.sqrt(3)
        ax, ay = px % rx - rx / 2, py % ry - ry / 2
        bx, by = (px - rx / 2) % rx - rx / 2, (py - ry / 2) % ry - ry / 2
        near = ax ** 2 + ay ** 2 < bx ** 2 + by ** 2
        gx, gy = np.where(near, ax, bx), np.where(near, ay, by)
        d = .5 - np.maximum(np.abs(gx), np.abs(gx) * .5 + np.abs(gy) * .866)        # 0 on a wire's middle .. .5 in a cell's
        tx, ty, w, h = TILES["mesh"]
        self.alpha[ty:ty + h, tx:tx + w] = 1 - self._step(d, .100, .07)
        lit = np.where(gy > 0, .075, .170)                                           # a cell's lower wire catches the light
        return np.repeat(lit[..., None], 3, 2) * np.array((.97, 1.0, 1.04))

    def _core(self, s, t):
        """A radiator in the dark behind a mesh: rows of fins, deeper in shade at the top."""
        row = (t * 7) % 1
        c = np.repeat((.010 + .016 * (.5 + .5 * np.sin(s * np.pi * 2 * 120)))[..., None], 3, 2)
        c = self._mix(c, (.070, .073, .077), 1 - self._band(row, .20, .80, .08))
        return c * (.95 - .65 * t)[..., None]

    def _cooler(self, s, t):
        """An intercooler's core: flat tubes with folded fins between them, a tank's weld at each end."""
        row = (t * 9) % 1
        fold = np.abs(((s * 92 + np.where((t * 9).astype(int) % 2 == 0, .5, 0)) % 1) * 2 - 1)
        c = np.repeat((.050 + .115 * fold * (1 - .5 * np.abs(row - .5) * 2))[..., None], 3, 2)
        tube = 1 - self._band(row, .17, .83, .05)
        c = self._mix(c, (.40, .41, .42), tube * (.80 + .20 * np.sin(s * 40)))
        c = self._mix(c, (.30, .31, .32), 1 - self._band(s, .022, .978, .004))
        c = self._mix(c, (.12, .12, .125), self._band(s, .022, .028, .003) + self._band(s, .972, .978, .003))
        return c * (.55 + .45 * t)[..., None]

    def _disc(self, s, t):
        """Two eighths of a brake disc: s round it, t from the hat out. Turned face, drilled, a dark cooling rim."""
        a = (s * 2) % 1
        v = .30 + .030 * np.sin(t * 160) + .018 * np.sin(t * 71 + 1) + .05 * np.sin(s * 4 * np.pi)
        c = np.repeat(v[..., None], 3, 2) * np.array((1.0, .99, .97))
        for k, r in ((.18, .34), (.50, .55), (.82, .76)):
            d = np.hypot((a - k) * 1.25, t - r)
            c = self._mix(c, (.46, .46, .46), 1 - self._step(d, .098, .02))
            c = self._mix(c, (.018, .018, .018), 1 - self._step(d, .074, .02))
        c = self._mix(c, (.10, .10, .105), 1 - self._step(t, .12, .02))
        return self._mix(c, (.12, .115, .11), self._step(t, .95, .02))

    def _dial(self, s, t, value, red):
        x, y = s - .5, t - .5
        r, a = np.hypot(x, y), np.degrees(np.arctan2(y, x))
        turn = (225 - a) % 360                                   # 0 at lower left, 270 at lower right
        c = np.full(s.shape + (3,), .006)
        on = (turn <= 271)
        major = self._band((turn / 27 + .5) % 1, .44, .56, .03) * on * self._band(r, .33, .44, .01)
        minor = self._band((turn / 6.75 + .5) % 1, .40, .60, .05) * on * self._band(r, .39, .44, .01)
        c = self._mix(c, (.75, .75, .72), np.maximum(major, minor * .7))
        if red:
            c = self._mix(c, (.60, .02, .015), self._band(turn, 205, 270, 2) * self._band(r, .445, .47, .008))
        h = np.radians(225 - value)
        along, off = x * np.cos(h) + y * np.sin(h), np.abs(-x * np.sin(h) + y * np.cos(h))
        c = self._mix(c, (.95, .16, .02), self._band(along, -.05, .36, .01) * (1 - self._step(off, .014, .01)))
        c = self._mix(c, (.03, .03, .032), 1 - self._step(r, .065, .01))
        return self._mix(c, (.11, .11, .115), self._step(r, .478, .01))

    def _speedo(self, s, t):
        return self._dial(s, t, 0, False)

    def _tacho(self, s, t):
        return self._dial(s, t, 30, True)

    def _carbon(self, s, t):
        """2 x 2 twill, 25 mm the repeat."""
        n = 40
        i, j = np.floor(s * n), np.floor(t * n)
        fs, ft = (s * n) % 1, (t * n) % 1
        over = ((i + j) % 4) < 2
        v = np.where(over, .020 + .030 * np.sin(np.pi * fs) ** .7, .010 + .014 * np.sin(np.pi * ft) ** .7)
        return np.repeat(v[..., None], 3, 2) * np.array((.97, 1.0, 1.05))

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
