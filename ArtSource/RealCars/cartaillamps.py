"""Tail lamp units with real depth for carskin cars (runs inside Blender).

Mirror of carheadlamps for the tail: opening in the skin, outer lens, housing, sources looking rearward, and LampRig
shells (Brake, TurnRear, Reverse) just before the lit faces. Levels are measured along the skin normal, negative inward.
A lamp crossed by a shut line (boot lid) needs two units a side, one per opening.
"""
import math
import numpy as np
from mathutils import Vector
import carparts as cp
import carskin as sk
import carheadlamps as hl
import carheadlamps_classic as hc

# name: (rgb, metallic, roughness, alpha); "Glass" with alpha < 1 is drawn clear and cracks (ARABA_MODELI_TEKNIK.md 5)
PALETTE = {
    "GlassLampTail":  ((0.62, 0.05, 0.05), 0.0, 0.05, 0.42),
    "GlassLampSmoke": ((0.10, 0.03, 0.03), 0.0, 0.05, 0.62),
    "TailChrome":     ((0.70, 0.72, 0.74), 0.0, 0.30, 1.0),
}
BACK = Vector((0.0, 1.0, 0.0))


def materials():
    for name, v in PALETTE.items():
        if name not in cp.M:
            cp.mat(name, v[0], v[1], v[2], v[3])
    hl.materials()


class Unit(hl.Unit):
    """One tail lamp unit (the car's left). See carheadlamps.Unit for outline, depth, seat, crown, gap, frame, wall,
    floor, gasket. lens: the outer lens's material."""
    FORWARD = BACK
    KIND = "TAILLAMP"
    OBJ = ("body_taillamps", "body_glass_taillamp")
    LENS = "GlassLampTail"

    def __init__(self, side, outline, lens="GlassLampTail", depth=0.045, floor="LensRedDeep", name="tail", **kw):
        materials()
        self.LENS = lens
        super().__init__(side, outline, depth=depth, floor=floor, name=name, **kw)

    def bar(self, path, width=0.014, depth=0.014, mat="LensRed", tag="Brake", taper=None, step=0.03):
        """A light guide along a path [(u, z)] (carheadlamps.Unit.guide): the red bar of a modern tail lamp."""
        return self.guide(path, width=width, depth=depth, mat=mat, tag=tag, taper=taper, step=step)

    def ring(self, outline, width=0.012, depth=0.014, mat="LensRed", tag="Brake", step=0.025):
        P = sk.as_poly(sk.dense(sk.as_poly(outline), step))
        path = [(float(p[0]), float(p[1])) for p in P] + [(float(P[0][0]), float(P[0][1])), (float(P[1][0]), float(P[1][1]))]
        return self.guide(path, width=width, depth=depth, mat=mat, tag=tag, step=step)

    def block(self, outline, mat="LensRed", tag="Brake", depth=0.016, crown=0.002, side_mat=None, thick=0.006):
        """A lit block with the outline [(u, z)] (carheadlamps.Unit.pad): its face crowned, its sides of the same
        lens for 'thick', then the dark carrier to the floor."""
        return self.pad(outline, depth=depth, mat=mat, side_mat=side_mat, tag=tag, crown=crown, thick=thick)

    def dots(self, u0, z0, u1, z1, pitch=0.016, r=0.0045, depth=0.016, mat="LensRed", tag="Brake", carrier="LampBlack", N=8):
        """A grid of LED dots between (u0, z0) and (u1, z1), 'pitch' apart, on a dark carrier plate: each dot a low
        dome of radius r looking rearward."""
        g, s = self.g, self.side
        self.pad(sk.rrect(u0 - 0.6 * pitch, z0 - 0.6 * pitch, u1 + 0.6 * pitch, z1 + 0.6 * pitch, 0.004), depth=depth + 0.004,
                 mat=carrier, tag=None, thick=0)
        nu = max(1, int(round((u1 - u0) / pitch)) + 1)
        nz = max(1, int(round((z1 - z0) / pitch)) + 1)
        lit = []
        for i in range(nu):
            for j in range(nz):
                u = u0 + (u1 - u0) * (i / (nu - 1) if nu > 1 else 0.5)
                z = z0 + (z1 - z0) * (j / (nz - 1) if nz > 1 else 0.5)
                n, A, H, W = self._axis(u, z, 0.6)
                C = s.P(u, z, -depth)
                prof = [(-0.003, r), (0.0, r), (0.45 * r, 0.80 * r), (0.70 * r, 0.0)]
                fs = g.lathe(prof, [mat, mat, mat], C, A, N, u=H, w=W)
                g.shade(50, fs)
                self.inside += fs
                lit += fs
        self._tag(tag, lit)
        print("%s %s dots: %d x %d, %.0f mm apart" % (self.KIND, self.name, nu, nz, 1000 * pitch))
        return lit

    def bulb(self, u, z, w=0.050, h=None, mat="LensWhite", tag="Reverse", depth=0.030, aim=0.7, clear=0.010):
        """A reflector cup with its bulb at (u, z) (carheadlamps.Unit.reflector): the cup TailChrome, the bulb 'mat'.
        Both light up."""
        return self.reflector(u, z, w=w, h=h, depth=depth, aim=aim, bowl="TailChrome", bulb=0.008, bulb_mat=mat, clear=clear, tag=tag)

    def louvres(self, outline, pitch=0.010, bar=0.0035, depth=0.012, mat="LensRed", tag="Brake"):
        """Level bars across the outline [(u, z)], 'pitch' apart and 'bar' high: the ribbed optic of a red field.
        They light up with it."""
        Q = sk.as_poly(outline)
        z0, z1 = Q[:, 1].min(), Q[:, 1].max()
        u0, u1 = Q[:, 0].min(), Q[:, 0].max()
        lit = []
        z = z0 + 0.5 * pitch
        while z + 0.5 * bar < z1:
            us = np.linspace(u0, u1, 60)
            inside = sk.pip(np.array([(x, z) for x in us]), Q)
            run = us[inside]
            if len(run) >= 2:
                lit += self.pad(sk.rrect(float(run[0]) + 0.002, z - 0.5 * bar, float(run[-1]) - 0.002, z + 0.5 * bar, 0.0012),
                                depth=depth, mat=mat, tag=None, crown=0.0008, thick=0.004, grid=0.0, step=0.012)
            z += pitch
        self._tag(tag, lit)
        return lit


def build(units, rig, lift=0.004, extra=None):
    return hc.build(units, rig, lift, extra)


def attach(objs, body):
    for o in objs:
        o.parent = body
    return objs
