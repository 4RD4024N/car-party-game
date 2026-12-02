"""
Period tail lamps for the cars built with carskin.py (runs inside Blender with carparts / carskin / carheadlamps /
carheadlamps_classic / cartaillamps). Before one-piece clear covers a tail lamp was a cluster of solid pressed lenses,
red, amber and white, each in its own cell of a chromed or black housing, ribbed so that it shone from any angle.

  Unit(side, outline, lens="LensRed", lens_tag="Brake", flutes=RIBS, ...)
                                a carheadlamps_classic.Unit turned round for the tail: one cell of the cluster, a solid
                                lens (lighting up itself: its LampRig shell lies a few millimetres outside it) with its
                                ribs or flutes in the mesh. lens="GlassLampTail" (or "GlassLamp", a clear reverse cell)
                                gives a clear pane with a housing behind it, filled as cartaillamps.Unit is
  cluster(side, cells, ...)     the units of one cluster: cells [(outline, lens, tag[, flutes])], their dividers the
                                gaskets between neighbouring openings (gap_mat: "Chrome" for bright ones)
  frame(outline, ...)           a Region: a bright (or black) surround on the skin round a whole cluster; list it
                                before the cells' regions
  build(units, rig, extra=None) every unit's objects (body_taillamps, body_glass_taillamp_L / _R for clear cells) and
                                LampRig shells (Brake_L/R, TurnRear_L/R, Reverse_L/R) - cartaillamps.build
  attach(objects, body)

Neighbouring cells must stand 2 x gap apart (or more): each cell's opening has its own gasket ring, and nothing may
cross an opening's edge.

Levels are measured along the skin's normal, negative inward, as in carskin.Region.
"""
import carparts as cp
import carskin as sk
import carheadlamps_classic as hc
import cartaillamps as tl
from carskin import Region

RIBS = dict(dir="h", pitch=0.010, amp=0.0016)       # level ribs: a red or amber lens of the time
FLUTES = dict(dir="v", pitch=0.012, amp=0.0014)     # upright flutes: a white reverse lens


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
    """A surround on the skin round a whole cluster (outline: the cluster's outer edge, the cells inside it)."""
    return Region(sk.offset_poly(sk.as_poly(outline), gap + width), level=level, ramp=min(0.4 * width, 0.004), mat=mat,
                  ramp_mat=mat, name="tail_frame", step=0.2)


def build(units, rig, lift=0.004, extra=None):
    return tl.build(units, rig, lift, extra)


def attach(objs, body):
    for o in objs:
        o.parent = body
    return objs
