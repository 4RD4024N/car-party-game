"""
Tuning parts of porsche-992 (cartuning.py):

  blender -b --python gen_porsche_992_parts.py -- ../../Assets/_Game/Art/RealCars/porsche-992/parts [<id> ...]
"""
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import cartuning as ct
from cartuning import part, pipes
ARGS = sys.argv[sys.argv.index("--") + 1:]
OUT = os.path.abspath(ARGS[0])
C, car = ct.borrow("gen_porsche_992", OUT)


@part("exhaust-quad")
def exhaust_quad(h):
    """Two round tips in each of the rear bumper's bays (|x| .327-.523, z .276-.398), the inner ones a touch further back as the tail is."""
    pipes(h, [(s * x, y, .338, .040, .100) for s in (1, -1) for x, y in ((.381, 2.222), (.471, 2.204))])


ct.export(car, OUT, ARGS[1:])
