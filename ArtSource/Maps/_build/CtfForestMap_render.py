# preview stills of CtfForestMap.blend, lit as PrototypeBuilder.CtfForest.cs lights the scene (sun 38 up, travelling toward -y and a little -x, onto the falls)
#   blender -b ArtSource/Maps/CtfForestMap.blend -t 4 --python ArtSource/Maps/_build/CtfForestMap_render.py -- [view ...] [res=1600x900] [samples=20]
# writes ArtSource/Renders/ctfforest_<view>.png
import sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import CtfLandRender

VIEWS = {
    # name: (camera, target, lens mm); Blender +x is red's half, the falls are at -y, the cave at +y
    "overview": ((26.0, 112.0, 70.0), (0.0, -4.0, 0.0), 23),
    "top": ((0.0, 0.5, 190.0), (0.0, 0.0, 0.0), 30),
    "red": ((64.0, 5.0, 4.8), (0.0, 0.0, 1.0), 20),
    "blue": ((-64.0, -5.0, 4.8), (0.0, 0.0, 1.0), 20),
    "bridge": ((20.0, 5.0, 2.4), (0.0, -1.0, 1.4), 24),
    "gully": ((-1.2, -8.5, -1.7), (-4.4, -30.0, 1.2), 20),
    "falls": ((13.0, -13.0, 2.4), (-4.4, -30.5, 2.6), 22),
    "cave": ((-12.0, 13.0, 2.4), (4.4, 30.5, 0.6), 22),
    "camp": ((38.0, 16.0, 3.0), (62.0, 4.0, 2.6), 22),
    "slip": ((23.0, 15.5, 2.3), (2.0, 13.5, -2.2), 22),
    "narrow": ((22.0, 23.5, 2.3), (4.5, 26.0, 1.0), 24),
    "cover": ((40.0, 2.0, 2.6), (24.0, 4.0, 1.6), 22),
    "high": ((-70.0, 190.0, 110.0), (0.0, -10.0, 0.0), 24),
}

CtfLandRender.run("ctfforest", VIEWS, math.radians(38.0), math.radians(205.0), sun_colour=(1.0, 0.9, 0.72), sun_energy=3.6, sky_strength=0.7,
                  fog=(0.74, 0.83, 0.82), density=0.0022, low=(0.6, 0.76, 0.9), zenith=(0.26, 0.48, 0.8), glow=2.4)
