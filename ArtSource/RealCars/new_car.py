#!/usr/bin/env python3
"""Starts a new car from the worked example (the S13 coupe): its own shell and generator, building from the first minute, to be
turned into the new car table by table.

  python3 new_car.py <file-name> [folder]          e.g. sedan-90s -> sedan_90s_shell.py, gen_sedan_90s.py

Nothing existing is overwritten. The order to work in: .claude/skills/car-workshop/SKILL.md.
"""
import os, re, sys

HERE = os.path.dirname(os.path.abspath(__file__))


def main():
    if len(sys.argv) < 2 or not re.fullmatch(r"[a-z][a-z0-9]*(-[a-z0-9]+)*", sys.argv[1]):
        sys.exit("a file name in small letters, digits and dashes: sedan-90s")
    name, out = sys.argv[1], sys.argv[2] if len(sys.argv) > 2 else HERE
    key = name.replace("-", "_")
    shell, gen = key + "_shell", "gen_" + key
    files = {}
    for src, dst, doc in (("s13_shell", shell, '"""\nThe outer skin of %s. STILL THE S13\'S MEASUREMENTS: replace the tables, then this line.\n' % name),
                          ("gen_s13_coupe", gen, '"""\n%s. STILL THE S13\'S LAMPS, INSIDES AND WHEELS: replace them, then this line.\n' % name)):
        path = os.path.join(out, dst + ".py")
        if os.path.exists(path):
            sys.exit(path + " is there already")
        text = open(os.path.join(HERE, src + ".py"), encoding="utf-8").read()
        text = doc + text.split('"""\n', 1)[1]
        for a, b in (("gen_s13_coupe", gen), ("s13_shell", shell), ("s13-coupe", name)):
            text = text.replace(a, b)
        files[path] = text
    for path, text in files.items():
        with open(path, "w", encoding="utf-8", newline="\n") as f:
            f.write(text)
        print("wrote", path)
    print("build_all.sh: add  [%s]=%s.py  to GEN and %s to NAMES" % (name, gen, name))


main()
