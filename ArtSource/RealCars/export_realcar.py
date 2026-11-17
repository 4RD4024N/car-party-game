"""
Exports a realistic car for Unity from its .blend (the .blend itself is not saved):

  blender -b <car>.blend --python export_realcar.py -- <root object name> <out .fbx>

e.g. blender -b ArtSource/RealCars/sedan-sports.blend --python export_realcar.py --
sedan-sports Assets/_Game/Art/RealCars/sedan-sports/sedan-sports.fbx (textures beside it). The model: a root
empty named like the file, under it body (CarPaint for the paint), the four wheel-* nodes and a LampRig empty with
Headlight_L/R, Brake_L/R, TurnFront_L/R, TurnRear_L/R; Z up, front toward -Y, ground at Z 0.
Blender's FBX export does not turn meshes under an empty that is itself under an empty (root > LampRig > lamps) when
baking the axes, so the LampRig empty becomes a mesh object with one zero-area triangle first; its lamps keep their
place. The nodes below the root's children come with a stray quarter turn, which RealCarPostprocessor (Unity) removes;
a node under a wheel (a brake caliper, modelled about the wheel's centre) also comes with a stray offset made of the
wheel's own place, which it removes too.

Before exporting, zfix() removes z-fighting (docs/audit/model_zfight.json, same method as
ArtSource/ZFix3/_build/zscan_fbx.py): faces that lie in the same plane, face the same way and overlap (a grille or a
lens flush with the trim box around it, a flare strip on the wheel arch, crossing seat bars) are separated. In each
group of overlapping faces the largest stays and every smaller one is raised along its own normal by an increasing
step of ZFIX_STEP (decal on top: grille over trim, lens over housing); when that would push the model past its
original bounds the group is sunk instead (the top face stays, the others go inward), so the dimensions never change.
Repeats until nothing overlaps. REALCAR_ZFIX=0 turns it off.
"""
import bpy, bmesh, sys, os, math
import numpy as np
from mathutils import Vector
args = sys.argv[sys.argv.index("--") + 1:]
root_name, out = args[0], args[1]

ZFIX_STEP = 0.003   # m: above the audit's 2 mm coplanar tolerance
PLANE_TOL, DOT_MIN, MIN_AREA, MIN_WIDTH = 0.002, 0.995, 2e-5, 0.0005   # as zscan_fbx.py

def _clip(subject, clipp):
    outp = subject
    for i in range(len(clipp)):
        a, b = clipp[i], clipp[(i + 1) % len(clipp)]
        ex, ey = b[0] - a[0], b[1] - a[1]
        inp, outp = outp, []
        if not inp:
            break
        for k in range(len(inp)):
            p, q = inp[k], inp[(k + 1) % len(inp)]
            sp = ex * (p[1] - a[1]) - ey * (p[0] - a[0])
            sq = ex * (q[1] - a[1]) - ey * (q[0] - a[0])
            if sp >= 0:
                outp.append(p)
            if (sp >= 0) != (sq >= 0):
                t = sp / (sp - sq)
                outp.append((p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t))
    return outp

def _ccw(T):
    if (T[1][0] - T[0][0]) * (T[2][1] - T[0][1]) - (T[1][1] - T[0][1]) * (T[2][0] - T[0][0]) < 0:
        return [T[0], T[2], T[1]]
    return T

def _overlap(A, B):
    poly = _clip(_ccw(A), _ccw(B))
    n = len(poly)
    if n < 3:
        return 0.0
    ar = 0.5 * abs(sum(poly[i][0] * poly[(i + 1) % n][1] - poly[(i + 1) % n][0] * poly[i][1] for i in range(n)))
    per = sum(math.hypot(poly[(i + 1) % n][0] - poly[i][0], poly[(i + 1) % n][1] - poly[i][1]) for i in range(n))
    return 0.0 if per < 1e-12 or 2.0 * ar / per < MIN_WIDTH else ar

def _coplanar_pairs(objs):
    """Same-facing coplanar overlapping polygon pairs [((obj, poly), (obj, poly), area)], world space."""
    V, T, OID, PID, off = [], [], [], [], 0
    for oi, o in enumerate(objs):
        me = o.data
        me.calc_loop_triangles()
        nv, nt = len(me.vertices), len(me.loop_triangles)
        if nv == 0 or nt == 0:
            continue
        co = np.empty(nv * 3); me.vertices.foreach_get("co", co)
        mw = np.array(o.matrix_world, dtype=np.float64)
        V.append(co.reshape(-1, 3) @ mw[:3, :3].T + mw[:3, 3])
        tv = np.empty(nt * 3, dtype=np.int64); me.loop_triangles.foreach_get("vertices", tv)
        tp = np.empty(nt, dtype=np.int64); me.loop_triangles.foreach_get("polygon_index", tp)
        T.append(tv.reshape(-1, 3) + off); OID.append(np.full(nt, oi)); PID.append(tp)
        off += nv
    if not V:
        return []
    V, T, OID, PID = np.vstack(V), np.vstack(T), np.concatenate(OID), np.concatenate(PID)
    P0, P1, P2 = V[T[:, 0]], V[T[:, 1]], V[T[:, 2]]
    N = np.cross(P1 - P0, P2 - P0)
    A2 = np.linalg.norm(N, axis=1)
    ok = A2 > 1e-9
    N[ok] /= A2[ok][:, None]
    dom = np.argmax(np.abs(N), axis=1)
    sgn = np.sign(N[np.arange(len(N)), dom]); sgn[sgn == 0] = 1
    C = N * sgn[:, None]
    D = np.einsum("ij,ij->i", C, P0)
    qn = np.round(C * 20).astype(np.int64)
    db = np.floor(D / PLANE_TOL).astype(np.int64)
    _, vid = np.unique(np.round(V * 1e4).astype(np.int64), axis=0, return_inverse=True)
    TV = vid.reshape(-1)[T]
    buckets = {}
    for i in np.nonzero(ok)[0].tolist():
        buckets.setdefault((int(qn[i, 0]), int(qn[i, 1]), int(qn[i, 2]), int(db[i])), []).append(i)
    keep = {0: (1, 2), 1: (0, 2), 2: (0, 1)}
    found = {}
    for (a, b, c, d), L in buckets.items():
        for GB, same in ((L, True), (buckets.get((a, b, c, d + 1), []), False)):
            if not GB or (same and len(L) < 2):
                continue
            ia, ib = np.array(L), np.array(GB)
            k0, k1 = keep[int(dom[ia[0]])]
            def bb(ii):
                xs = np.stack([P0[ii, k0], P1[ii, k0], P2[ii, k0]], 1); ys = np.stack([P0[ii, k1], P1[ii, k1], P2[ii, k1]], 1)
                return xs.min(1), xs.max(1), ys.min(1), ys.max(1)
            ax0, ax1, ay0, ay1 = bb(ia); bx0, bx1, by0, by1 = bb(ib)
            for p in range(len(ia)):
                m = (bx0 < ax1[p]) & (bx1 > ax0[p]) & (by0 < ay1[p]) & (by1 > ay0[p])
                if same:
                    m &= ib > ia[p]
                i = int(ia[p])
                for j in ib[m].tolist():
                    if OID[i] == OID[j] and PID[i] == PID[j]:
                        continue
                    if float(N[i] @ N[j]) < DOT_MIN:   # same-facing only (back-to-back cards are not z-fighting)
                        continue
                    if max(abs(float(N[i] @ (P - P0[i]))) for P in (P0[j], P1[j], P2[j])) > PLANE_TOL:
                        continue
                    if len(set(TV[i].tolist()) & set(TV[j].tolist())) >= 2:
                        continue
                    ar = _overlap([(P[i][k0], P[i][k1]) for P in (P0, P1, P2)], [(P[j][k0], P[j][k1]) for P in (P0, P1, P2)])
                    ar /= max(abs(float(C[i][dom[i]])), 1e-6)
                    if ar < MIN_AREA:
                        continue
                    ka, kb = (int(OID[i]), int(PID[i])), (int(OID[j]), int(PID[j]))
                    k = (min(ka, kb), max(ka, kb))
                    found[k] = found.get(k, 0.0) + ar
    return [(k[0], k[1], ar) for k, ar in found.items()]

def zfix(root, max_rounds=6):
    objs = [o for o in [root] + list(root.children_recursive) if o.type == "MESH"]
    for o in objs:
        if o.data.users > 1:
            o.data = o.data.copy()
    def world(o):
        mw = np.array(o.matrix_world, dtype=np.float64)
        co = np.empty(len(o.data.vertices) * 3); o.data.vertices.foreach_get("co", co)
        return co.reshape(-1, 3) @ mw[:3, :3].T + mw[:3, 3]
    allw = np.vstack([world(o) for o in objs if len(o.data.vertices)])
    lo, hi = allw.min(0), allw.max(0)
    total = 0
    for rnd in range(max_rounds):
        pairs = _coplanar_pairs(objs)
        print("ZFIX round", rnd, "overlapping pairs", len(pairs), "area m2", round(sum(p[2] for p in pairs), 5))
        if not pairs:
            break
        adj = {}
        for a, b, _ in pairs:
            adj.setdefault(a, set()).add(b); adj.setdefault(b, set()).add(a)
        seen = set()
        for start in sorted(adj):
            if start in seen:
                continue
            comp, stack = [], [start]
            seen.add(start)
            while stack:
                n = stack.pop(); comp.append(n)
                for m in adj[n]:
                    if m not in seen:
                        seen.add(m); stack.append(m)
            # world area + normal of each face; the largest stays, smaller ones stack on top of it in order
            info = {}
            for (oi, pi) in comp:
                o = objs[oi]; poly = o.data.polygons[pi]
                nw = (o.matrix_world.to_3x3().inverted_safe().transposed() @ poly.normal).normalized()
                vs = [o.matrix_world @ o.data.vertices[v].co for v in poly.vertices]
                ar = sum(((vs[0] - vs[k]).cross(vs[0] - vs[k + 1])).length * 0.5 for k in range(1, len(vs) - 1))
                info[(oi, pi)] = (ar, nw)
            order = sorted(comp, key=lambda n: (-round(info[n][0], 7), n))
            level = {}
            for n in order:
                level[n] = 1 + max((level[m] for m in adj[n] if m in level), default=-1)
            top = max(level.values())
            def plan(shift):
                disp = {}
                for n in comp:
                    lv = level[n] + shift
                    if lv == 0:
                        continue
                    oi, pi = n
                    dvec = info[n][1] * (ZFIX_STEP * lv)
                    for v in objs[oi].data.polygons[pi].vertices:
                        disp.setdefault((oi, v), {})[tuple(round(c, 6) for c in dvec)] = dvec
                return {k: sum(d.values(), Vector((0.0, 0.0, 0.0))) for k, d in disp.items()}
            disp = plan(0)
            moved = np.array([list(objs[oi].matrix_world @ objs[oi].data.vertices[v].co + dv) for (oi, v), dv in disp.items()])
            if len(moved) and ((moved < lo - 1e-6).any() or (moved > hi + 1e-6).any()):
                disp = plan(-top)   # sink the others under the top face instead of growing past the bounds
            for (oi, v), dv in disp.items():
                o = objs[oi]
                o.data.vertices[v].co += o.matrix_world.to_3x3().inverted_safe() @ dv
            for o in {objs[oi] for oi, _ in disp}:
                o.data.update()
            total += len(comp)
            print("ZFIX", [(objs[oi].name, pi, (objs[oi].material_slots[objs[oi].data.polygons[pi].material_index].material.name
                            if objs[oi].material_slots else ""), level[(oi, pi)]) for (oi, pi) in order])
    else:
        print("ZFIX WARNING overlaps left after", max_rounds, "rounds")
    allw = np.vstack([world(o) for o in objs if len(o.data.vertices)])
    print("ZFIX done, faces moved", total, "bounds kept",
          bool(np.allclose(allw.min(0), lo, atol=1e-6) and np.allclose(allw.max(0), hi, atol=1e-6)))

root = bpy.data.objects[root_name]
if os.environ.get("REALCAR_ZFIX", "1") != "0":
    zfix(root)
old = bpy.data.objects["LampRig"]
lamps = list(old.children)
mesh = bpy.data.meshes.new("LampRig")
bm = bmesh.new()
verts = [bm.verts.new((0.0, 0.0, 0.0)) for _ in range(3)]
verts[1].co.x = 1e-5
verts[2].co.y = 1e-5
bm.faces.new(verts)
bm.to_mesh(mesh)
bm.free()
rig = bpy.data.objects.new("LampRig_new", mesh)
bpy.context.scene.collection.objects.link(rig)
rig.parent = root
rig.matrix_world = old.matrix_world.copy()
for lamp in lamps:
    world = lamp.matrix_world.copy()
    lamp.parent = rig
    lamp.matrix_world = world
bpy.data.objects.remove(old)
rig.name = "LampRig"

bpy.ops.object.select_all(action="DESELECT")
keep = [root] + list(root.children_recursive)
for o in keep:
    o.hide_set(False)
    o.select_set(True)
bpy.context.view_layer.objects.active = root
bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={'EMPTY', 'MESH'}, apply_unit_scale=True,
    apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
    use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='STRIP')
print("EXPORTED", out, os.path.getsize(out), len(keep), [o.name for o in rig.children])
