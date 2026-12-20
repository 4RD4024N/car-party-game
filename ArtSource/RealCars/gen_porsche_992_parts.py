"""
Tuning parts of porsche-992 (cartuning.py):

  blender -b --python gen_porsche_992_parts.py -- ../../Assets/_Game/Art/RealCars/porsche-992/parts [<id> ...]
"""
import os, sys
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import cartuning as ct
from cartuning import part, pipes
ARGS = sys.argv[sys.argv.index("--") + 1:]
OUT = os.path.abspath(ARGS[0])
C, car = ct.borrow("gen_porsche_992", OUT)


@part("exhaust-quad")
def exhaust_quad(h):
    """Two round tips in each of the rear bumper's oval collars, as far out as the skin is there."""
    def at(s, x):
        return C.st.lift(np.array((s * C.TU(x), C.Z_PIPE)))[0].y + .016
    pipes(h, [(s * x, at(s, x), C.Z_PIPE, .0375, .070) for s in (1, -1) for x in (C.X_PIPE - .043, C.X_PIPE + .043)])


ct.export(car, OUT, ARGS[1:])
