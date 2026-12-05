# all five football maps on the shared pitch (football_shell.py), or only the ones named
# run: blender -b --factory-startup --python build_football_maps.py [-- stadium beach street volcano fjord]
import sys, os, runpy

BUILD = os.path.dirname(os.path.abspath(__file__))
want = [a.lower() for a in sys.argv[sys.argv.index("--") + 1:]] if "--" in sys.argv else []
for name in ("stadium", "beach", "street", "volcano", "fjord"):
    if not want or name in want:
        runpy.run_path(os.path.join(BUILD, "football_%s.py" % name), run_name="__main__")
