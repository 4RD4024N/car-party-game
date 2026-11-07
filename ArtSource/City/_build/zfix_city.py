# Z-fighting fix pass for ArtSource/City/City.blend (the hand/gen city scene; no generator script).
#
# usage (standalone, fixes and saves the .blend in place):
#   blender -b ArtSource/City/City.blend --python ArtSource/City/_build/zfix_city.py -- --save
# usage (in the export chain, in memory only; see ArtSource/ZFix/_build/export_city.py):
#   blender -b City.blend --python zfix_city.py --python ../../Lobby/_build/export_fbx.py -- <out.fbx>
#
# Finds same-facing coplanar overlapping polygons with exactly the method of
# ArtSource/ZFix3/_build/zscan_fbx.py (2 mm plane tolerance, 0.2 cm^2 min overlap), on the visible
# meshes (COL_/MK_ have no renderer in game), and resolves each pair at the source:
#   R0 underground  - downward faces entirely below the ground (z < -0.5, e.g. DECO_skyline box
#                     bottoms at z=-2 that overlap where skyline boxes intersect) are deleted.
#   R1 hidden       - a face whose whole area is covered by other faces of the same mesh in its plane,
#                     either same-facing with the same palette colour (looks identical without it)
#                     or opposite-facing (sits flat on/against another surface: never visible),
#                     is deleted (column feet under a slab, rooftop units' bottoms on the roof,
#                     duplicated crosswalk stripes).
#   R2 decal/island - otherwise, if the smaller (else the other) face belongs to a small loose island (road marking
#                     quad, awning cone, ...), the whole island is moved along the face normal so it
#                     sits EPS outside the other face's plane (the up() rule: decals stack by an
#                     increasing epsilon; a second round lifts anything that now meets the next one).
#   R3 lift face    - both faces are part of one big connected surface (a marking strip whose end
#                     folds over its start, a sliver skirt): only the smaller face's own vertices (not
#                     those shared with the partner) move EPS in front; neighbours tilt by a few mm.
# Repeats scan+fix until no pair remains. Idempotent: on an already fixed scene it changes nothing.
import bpy, bmesh, sys, os, math
import numpy as np
from collections import defaultdict

HERE = os.path.dirname(os.path.abspath(__file__))
SCANNER = os.path.normpath(os.path.join(HERE, "..", "..", "ZFix3", "_build", "zscan_fbx.py"))
EPS = 0.004            # final plane gap (> 2 mm scanner tolerance, invisible at city scale)
ISLAND_MAX_FACES = 200
ISLAND_MAX_SIZE = 30.0
INVIS = ("COL_", "MK_")
ON_TOP = ("DECO_lines_cw",)   # decals that must end up above the marking they overlap

def load_scanner():
    src = open(SCANNER, encoding="utf-8").read()
    src = src[:src.rfind("main()")]
    a = "    for o in bpy.data.objects:\n        if o.type != \"MESH\":"
    b = "    # aggregate by object pair + facing"
    assert a in src and b in src, "zscan_fbx.py changed; update zfix_city.py"
    src = src.replace(a, "    for o in TARGETS():\n        if o.type != \"MESH\":")
    src = src.replace(b, "    global FOUND; FOUND = (found, names)\n" + b)
    g = {"__name__": "zscan", "TARGETS": lambda: [o for o in bpy.data.objects if o.type == "MESH" and not o.name.startswith(INVIS)]}
    exec(compile(src, SCANNER, "exec"), g)
    return g

def scan_pairs(g):
    res = g["scan"]()
    found, names = g["FOUND"]
    out = []
    for (pa, pb, facing), rec in found.items():
        if facing == "same":
            out.append((names[pa[0]], pa[1], names[pb[0]], pb[1], rec[0]))
    return out, res

class MeshInfo:
    """numpy view of one mesh (identity transforms are asserted, so local == world)."""
    def __init__(self, o):
        me = o.data
        self.o = o
        nP = len(me.polygons)
        self.normal = np.empty(nP * 3); me.polygons.foreach_get("normal", self.normal); self.normal = self.normal.reshape(-1, 3)
        self.center = np.empty(nP * 3); me.polygons.foreach_get("center", self.center); self.center = self.center.reshape(-1, 3)
        self.area = np.empty(nP); me.polygons.foreach_get("area", self.area)
        self.mat = np.empty(nP, dtype=np.int64); me.polygons.foreach_get("material_index", self.mat)
        co = np.empty(len(me.vertices) * 3); me.vertices.foreach_get("co", co); self.co = co.reshape(-1, 3)
        me.calc_loop_triangles()
        nt = len(me.loop_triangles)
        tv = np.empty(nt * 3, dtype=np.int64); me.loop_triangles.foreach_get("vertices", tv); self.tv = tv.reshape(-1, 3)
        tp = np.empty(nt, dtype=np.int64); me.loop_triangles.foreach_get("polygon_index", tp); self.tp = tp
        self.tris_of = defaultdict(list)
        for t, p in enumerate(tp.tolist()):
            self.tris_of[p].append(t)
        cell = np.full((nP, 2), -1, dtype=np.int64)
        if me.uv_layers.active is not None:
            uv = np.empty(len(me.loops) * 2); me.uv_layers.active.data.foreach_get("uv", uv); uv = uv.reshape(-1, 2)
            ls = np.empty(nP, dtype=np.int64); me.polygons.foreach_get("loop_start", ls)
            lt = np.empty(nP, dtype=np.int64); me.polygons.foreach_get("loop_total", lt)
            sums = np.add.reduceat(uv, ls, axis=0) if nP else uv[:0]
            cell = np.floor(sums / lt[:, None] * 16).astype(np.int64)
        self.cell = cell

    def poly_tris(self, p):
        return [self.co[self.tv[t]] for t in self.tris_of[p]]

def samples(T, n=10):
    a, b, c = T
    pts = []
    for i in range(n + 1):
        for j in range(n + 1 - i):
            u, v = i / n, j / n
            w = 1.0 - u - v
            # pull towards the centroid so points sit just inside the triangle
            u2, v2, w2 = 0.995 * u + 0.005 / 3, 0.995 * v + 0.005 / 3, 0.995 * w + 0.005 / 3
            pts.append(a * u2 + b * v2 + c * w2)
    return np.array(pts)

def inside(P, T, k0, k1, tol=1e-5):
    """points P (N,3) inside triangle T, projected on axes k0,k1."""
    a, b, c = T
    def cr(p, q, r):
        return (q[k0] - p[k0]) * (r[:, k1] - p[k1]) - (q[k1] - p[k1]) * (r[:, k0] - p[k0])
    d1, d2, d3 = cr(a, b, P), cr(b, c, P), cr(c, a, P)
    # scale tolerance by edge length so it is a distance
    def L(p, q):
        return max(math.hypot(q[k0] - p[k0], q[k1] - p[k1]), 1e-9)
    e1, e2, e3 = d1 / L(a, b), d2 / L(b, c), d3 / L(c, a)
    pos = (e1 >= -tol) & (e2 >= -tol) & (e3 >= -tol)
    neg = (e1 <= tol) & (e2 <= tol) & (e3 <= tol)
    return pos | neg

def covered(mi, p, dead):
    """True when polygon p is entirely covered by other live polygons of the same mesh lying in its plane
    that are either same-facing with the same palette cell, or opposite-facing (face pressed on a surface)."""
    n0 = mi.normal[p]
    pts = np.vstack([samples(T) for T in mi.poly_tris(p)])
    dots = mi.normal @ n0
    dist = np.abs((mi.center - mi.center[p]) @ n0)
    cand = np.nonzero((np.abs(dots) > 0.995) & (dist < 0.002))[0]
    ok = []
    for q in cand.tolist():
        if q == p or q in dead:
            continue
        if dots[q] > 0:
            if mi.mat[q] != mi.mat[p] or not (mi.cell[q] == mi.cell[p]).all():
                continue
        ok.append(q)
    if not ok:
        return False
    k = int(np.argmax(np.abs(n0)))
    k0, k1 = [x for x in range(3) if x != k]
    left = np.ones(len(pts), dtype=bool)
    lo, hi = pts.min(0), pts.max(0)
    for q in ok:
        for T in mi.poly_tris(q):
            tmin, tmax = T.min(0), T.max(0)
            if tmax[k0] < lo[k0] - 1e-4 or tmin[k0] > hi[k0] + 1e-4 or tmax[k1] < lo[k1] - 1e-4 or tmin[k1] > hi[k1] + 1e-4:
                continue
            idx = np.nonzero(left)[0]
            hit = inside(pts[idx], T, k0, k1)
            left[idx[hit]] = False
            if not left.any():
                return True
    return not left.any()

def island_of(bm, f):
    seen = {f}; st = [f]
    while st:
        g = st.pop()
        for v in g.verts:
            for h in v.link_faces:
                if h not in seen:
                    seen.add(h); st.append(h)
                    if len(seen) > ISLAND_MAX_FACES:
                        return None
    return seen

def fix_round(pairs, log):
    by_obj = defaultdict(list)
    for a, pa, b, pb, ar in pairs:
        by_obj[a].append((a, pa, b, pb, ar))
    infos = {}
    def info(name):
        if name not in infos:
            if not bpy.data.objects[name].matrix_world.is_identity:
                raise SystemExit("zfix_city: %s has a non-identity transform; MeshInfo assumes local == world" % name)
            infos[name] = MeshInfo(bpy.data.objects[name])
        return infos[name]
    dead = defaultdict(set)            # obj -> polygon indices to delete
    moves = defaultdict(dict)          # obj -> {vert index: offset vector}
    moved_islands = defaultdict(set)
    for a, pa, b, pb, ar in sorted(pairs, key=lambda r: (r[0], r[1], r[2], r[3])):
        ma, mb = info(a), info(b)
        if pa in dead[a] or pb in dead[b]:
            continue
        # order: (small face first)
        cand = sorted([(ma.area[pa], a, pa, b, pb), (mb.area[pb], b, pb, a, pa)], key=lambda r: (r[0], -r[2]))
        done = False
        # R0 underground bottoms
        for _, o, p, o2, p2 in cand:
            mi = info(o)
            zs = np.vstack(mi.poly_tris(p))[:, 2]
            if mi.normal[p][2] < -0.9 and zs.max() < -0.5:
                dead[o].add(p); log.append("R0 delete underground %s:%d" % (o, p)); done = True; break
        if done:
            continue
        # R1 hidden (covered) faces
        for _, o, p, o2, p2 in cand:
            if covered(info(o), p, dead[o]):
                dead[o].add(p); log.append("R1 delete covered %s:%d (by its plane mates; pair %s:%d)" % (o, p, o2, p2)); done = True; break
        if done:
            continue
        # R2: move a small loose island (prefer the smaller face's, else the partner's) so the moved face
        #     sits EPS in front of the other face's plane (decals stack upwards by an increasing epsilon).
        # R3: both faces belong to one big connected surface (a marking strip folding over its own start,
        #     a sliver skirt): move only the smaller face's own vertices (not the ones it shares with the
        #     partner) EPS in front; the neighbouring triangles tilt by a few mm.
        acted = False
        order = cand
        if (a.startswith(ON_TOP) or b.startswith(ON_TOP)) and not (a.startswith(ON_TOP) and b.startswith(ON_TOP)):
            order = sorted(cand, key=lambda r: not r[1].startswith(ON_TOP))   # crosswalk stripes stay on top of lane lines
        for _, o, p, o2, p2 in order:
            mi, mo = info(o), info(o2)
            n = mi.normal[p]
            s = float(((np.vstack(mi.poly_tris(p)) - mo.center[p2]) @ n).mean())   # signed offset from partner plane
            obj = bpy.data.objects[o]
            bm = bmesh.new(); bm.from_mesh(obj.data); bm.faces.ensure_lookup_table(); bm.verts.ensure_lookup_table()
            isl = island_of(bm, bm.faces[p])
            if isl is not None and (o != o2 or bm.faces[p2] not in isl):
                vs = {v.index for g in isl for v in g.verts}
                cos = np.array([bm.verts[i].co[:] for i in vs])
                size = float(np.linalg.norm(cos.max(0) - cos.min(0)))
                if size <= ISLAND_MAX_SIZE:
                    if not (vs & set(moves[o])):
                        d = EPS - s
                        for i in vs:
                            moves[o][i] = n * d
                        log.append("R2 move island %s:%d (%d faces, %.2fm) by %.1f mm along n=(%.2f,%.2f,%.2f); pair %s:%d gap was %.2f mm"
                                   % (o, p, len(isl), size, d * 1000, n[0], n[1], n[2], o2, p2, s * 1000))
                    acted = True        # (or already being moved this round: the rescan decides)
            bm.free()
            if acted:
                break
        if acted:
            continue
        _, o, p, o2, p2 = cand[0]
        mi, mo = info(o), info(o2)
        n = mi.normal[p]
        s = float(((np.vstack(mi.poly_tris(p)) - mo.center[p2]) @ n).mean())
        me = bpy.data.objects[o].data
        shared = set(me.polygons[p2].vertices) if o == o2 else set()
        vs = [v for v in me.polygons[p].vertices if v not in shared]
        if vs and not (set(vs) & set(moves[o])):
            d = EPS - s
            for i in vs:
                moves[o][i] = n * d
            log.append("R3 lift face %s:%d (%d own verts) by %.1f mm along n=(%.2f,%.2f,%.2f); pair %s:%d gap was %.2f mm"
                       % (o, p, len(vs), d * 1000, n[0], n[1], n[2], o2, p2, s * 1000))
    # apply
    for o in set(list(dead) + list(moves)):
        obj = bpy.data.objects[o]
        bm = bmesh.new(); bm.from_mesh(obj.data)
        bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table()
        for i, vec in moves[o].items():
            bm.verts[i].co += type(bm.verts[i].co)(vec)
        if dead[o]:
            bmesh.ops.delete(bm, geom=[bm.faces[i] for i in sorted(dead[o])], context="FACES")
        bm.to_mesh(obj.data); obj.data.update(); bm.free()
    return sum(len(x) for x in dead.values()), sum(len(x) for x in moves.values())

def bbox(objs):
    lo = np.full(3, 1e9); hi = np.full(3, -1e9)
    for o in objs:
        if o.type == "MESH" and len(o.data.vertices):
            co = np.empty(len(o.data.vertices) * 3); o.data.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
            lo = np.minimum(lo, co.min(0)); hi = np.maximum(hi, co.max(0))
    return lo, hi

def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    save = "--save" in argv
    g = load_scanner()
    vis = [o for o in bpy.data.objects if o.type == "MESH" and not o.name.startswith(INVIS)]
    lo0, hi0 = bbox(vis)
    log = []
    for rnd in range(8):
        pairs, res = scan_pairs(g)
        print("ZFIX_CITY round %d: %d visible same-facing pairs, %.4f m2" % (rnd, len(pairs), sum(p[4] for p in pairs)), flush=True)
        if not pairs:
            break
        nd, nm = fix_round(pairs, log)
        print("ZFIX_CITY   deleted %d faces, moved %d verts" % (nd, nm), flush=True)
    else:
        pairs, res = scan_pairs(g)
        print("ZFIX_CITY final: %d pairs left" % len(pairs), flush=True)
    for line in log:
        print("ZFIX_CITY  ", line)
    lo1, hi1 = bbox(vis)
    print("ZFIX_CITY bbox before", np.round(lo0, 4).tolist(), np.round(hi0, 4).tolist(), "after", np.round(lo1, 4).tolist(), np.round(hi1, 4).tolist())
    if save and log:
        bpy.context.preferences.filepaths.save_version = 0
        bpy.ops.wm.save_mainfile()
        print("ZFIX_CITY saved", bpy.data.filepath)

main()
