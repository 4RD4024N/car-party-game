"""Period tail lamps for carskin cars (runs inside Blender): clusters of solid pressed lenses, one per cell.

Neighbouring cells must stand 2 x gap apart, since each opening has its own gasket ring.
"""
import carparts as cp
import carskin as sk
import carheadlamps_classic as hc
import cartaillamps as tl
from carskin import Region

RIBS = dict(dir="h", pitch=0.010, amp=0.0016)
FLUTES = dict(dir="v", pitch=0.012, amp=0.0014)


def materials():
    tl.materials()
    hc.materials()


class Unit(hc.Unit):
    """One cell of a period tail lamp (the car's left). See carheadlamps_classic.Unit for flutes, margin, dome, base
    and carheadlamps.Unit for the rest. A clear cell (lens = this class's LENS or "GlassLamp") keeps a housing for
    the sources of cartaillamps.Unit (bar, block, dots, bulb, louvres)."""
    FORWARD = tl.BACK
    KIND = "TAILLAMP"
    OBJ = tl.Unit.OBJ
    LENS = "GlassLampTail"

    def __init__(self, side, outline, lens="LensRed", lens_tag="Brake", flutes=RIBS, margin=0.007, depth=0.040, floor="LensRedDeep",
                 name="tail", **kw):
        materials()
        if lens in ("GlassLampTail", "GlassLampSmoke", "GlassLamp"):
            self.LENS = lens
        super().__init__(side, outline, flutes=flutes, margin=margin, lens=lens, lens_tag=lens_tag, depth=depth, floor=floor, name=name, **kw)

    bar, ring, block, dots, bulb, louvres = (tl.Unit.bar, tl.Unit.ring, tl.Unit.block, tl.Unit.dots, tl.Unit.bulb, tl.Unit.louvres)


def cluster(side, cells, gap=0.005, gap_mat="Trim", base=0.0, name="tail", **kw):
    """The units of one cluster. cells: [(outline, lens, tag)] or [(outline, lens, tag, flutes)]; lens "LensRed",
    "LensAmber", "LensWhite" (solid) or a clear pane. Returns the units, in the order given."""
    units = []
    for k, c in enumerate(cells):
        outline, lens, tag = c[0], c[1], c[2]
        fl = c[3] if len(c) > 3 else (FLUTES if lens == "LensWhite" else RIBS)
        units.append(Unit(side, outline, lens=lens, lens_tag=tag, flutes=fl, gap=gap, gap_mat=gap_mat, base=base,
                          name="%s%d" % (name, k + 1), **kw))
    return units


def frame(outline, width=0.012, level=0.003, mat="Chrome", gap=0.005):
    return Region(sk.offset_poly(sk.as_poly(outline), gap + width), level=level, ramp=min(0.4 * width, 0.004), mat=mat,
                  ramp_mat=mat, name="tail_frame", step=0.2)


def build(units, rig, lift=0.004, extra=None):
    return tl.build(units, rig, lift, extra)


def attach(objs, body):
    for o in objs:
        o.parent = body
    return objs
