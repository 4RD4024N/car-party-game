# preview stills of CtfGolfMap.blend, lit as PrototypeBuilder.CtfGolf.cs lights the scene (sun 40 up, travelling toward +y and a little +x)
#   blender -b ArtSource/Maps/CtfGolfMap.blend -t 4 --python ArtSource/Maps/_build/CtfGolfMap_render.py -- [view ...] [res=1600x900] [samples=20]
# writes ArtSource/Renders/ctfgolf_<view>.png
import sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import CtfLandRender

VIEWS = {
    # name: (camera, target, lens mm); Blender +x is red's half
    "overview": ((30.0, -118.0, 62.0), (0.0, 2.0, 0.0), 22),
    "top": ((0.0, -0.5, 190.0), (0.0, 0.0, 0.0), 30),
    "red": ((62.0, -7.0, 4.6), (0.0, 2.0, 1.0), 20),
    "blue": ((-62.0, 7.0, 4.6), (0.0, -2.0, 1.0), 20),
    "bridge": ((17.0, -10.0, 2.6), (0.0, 1.0, 0.9), 24),
    "burn": ((24.0, -18.0, 2.4), (6.0, -30.0, 0.6), 22),
    "hut": ((14.0, 16.0, 2.6), (30.0, 31.0, 1.8), 24),
    "club": ((2.0, 22.0, 3.2), (26.0, 70.0, 5.0), 22),
    "ball": ((0.0, -20.0, 3.0), (-27.0, -71.0, 9.0), 22),
    "green": ((38.0, 6.0, 3.0), (56.0, -6.0, 1.6), 22),
    "pier": ((14.5, -6.5, 1.6), (9.6, -3.2, 0.5), 28),
    "high": ((-70.0, -190.0, 110.0), (0.0, 10.0, 0.0), 24),
}

CtfLandRender.run("ctfgolf", VIEWS, math.radians(40.0), math.radians(18.0), sun_colour=(1.0, 0.94, 0.82), sun_energy=3.4, sky_strength=0.75,
                  fog=(0.76, 0.87, 0.96), density=0.0015, low=(0.52, 0.72, 0.95), zenith=(0.22, 0.46, 0.86))
