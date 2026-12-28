"""A car modelled in an open Blender the way one does it by hand, from the default cube: scale, loop cuts, points pulled into a
block-out, then each part extruded over it in Edit Mode with a Mirror modifier, wheels copied round, paint last.
blender --factory-startup --no-window-focus --python modelle.py -- <car .blend> <out folder> <pace> <r,g,b linear> <drawings' folder>
hwnd.txt / go / done: cek.sh starts and stops the recorder by them. The finished parts are the .blend's; the .blend is only read."""
import bpy, bmesh, sys, os, math, random, time, traceback, ctypes
import numpy as np
from ctypes import wintypes
from mathutils import Matrix, Vector, Euler
from mathutils.bvhtree import BVHTree
CAR, OUT, PACE, RGB, REF = sys.argv[sys.argv.index("--") + 1:][:5]; PACE = float(PACE)
os.makedirs(OUT, exist_ok=True); R = random.Random(7); A = {}
P = bpy.context.preferences; P.view.show_splash = False; UI = 1.0; P.view.ui_scale = UI; P.view.show_developer_ui = False
def win(): return bpy.context.window_manager.windows[0]
def ov(a=None):
    a = a or A["view"]; return bpy.context.temp_override(window=win(), area=a, region=next(r for r in a.regions if r.type == "WINDOW"))
def window():
    found = []
    @ctypes.WINFUNCTYPE(wintypes.BOOL, wintypes.HWND, wintypes.LPARAM)
    def each(h, _):
        pid = wintypes.DWORD(); ctypes.windll.user32.GetWindowThreadProcessId(h, ctypes.byref(pid)); r = wintypes.RECT()
        if pid.value == os.getpid() and ctypes.windll.user32.IsWindowVisible(h):
            ctypes.windll.user32.GetWindowRect(h, ctypes.byref(r))
            if r.bottom - r.top > 300: found.append((h, r.right - r.left, r.bottom - r.top))
        return True
    ctypes.windll.user32.EnumWindows(each, 0); return found[0]

def behind():
    """under the other windows, where nobody bumps into it; Windows only records what is on a monitor, so it stays on one"""
    ctypes.windll.user32.SetWindowPos(wintypes.HWND(window()[0]), wintypes.HWND(1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010)
T0 = [0.0]; MARKS = []
def mark(name): MARKS.append("%.2f %s" % (time.perf_counter() - T0[0], name)); open(os.path.join(OUT, "izler.txt"), "w").write("\n".join(MARKS))
def lay_out():
    scr = win().screen
    def big(): return max((a for a in scr.areas if a.type == "VIEW_3D"), key=lambda a: a.width * a.height)
    while len(scr.areas) > 1:
        with bpy.context.temp_override(window=win(), area=next(a for a in scr.areas if a != big())): bpy.ops.screen.area_close()
        yield 0.2
    with ov(scr.areas[0]): bpy.ops.screen.area_split(direction="HORIZONTAL", factor=0.24)
    yield 0.2
    with ov(min(scr.areas, key=lambda a: a.y)): bpy.ops.screen.area_split(direction="VERTICAL", factor=0.46)
    yield 0.2
    view = max(scr.areas, key=lambda a: a.y); a, b = sorted((x for x in scr.areas if x != view), key=lambda x: x.x)
    a.type, b.type = "OUTLINER", "PROPERTIES"; A.update(view=view, tree=a, prop=b)
    v = view.spaces[0]; v.lens = 50; v.clip_start = .01; v.show_region_ui = False; v.overlay.show_stats = True; v.overlay.show_cursor = False
    v.shading.color_type = "SINGLE"; v.shading.single_color = (.62, .62, .63); v.shading.show_cavity = True; v.region_3d.view_perspective = "PERSP"
    yield 0.2
def tab(name):
    try: A["prop"].spaces[0].context = name
    except TypeError: pass

# ---- hands ----
FR = 1 / 60
def frames(sec):
    t0 = time.perf_counter(); n = sec * PACE
    while True:
        k = min(1, (time.perf_counter() - t0) / max(n, 1e-3)); yield k
        if k >= 1: return
def ease(k): return k * k * (3 - 2 * k)
def hand(k, lag=.6): return ease(k ** lag)
# the pointer, in window pixels; drawn over whichever region it is in
import gpu
from gpu_extras.batch import batch_for_shader
from bpy_extras.view3d_utils import location_3d_to_region_2d
CUR = [420.0, 700.0]
def arrow():
    g = bpy.context.region; x, y = CUR[0] - g.x, CUR[1] - g.y
    if not (-30 < x < g.width + 30 and -30 < y < g.height + 30): return
    sh = gpu.shader.from_builtin("UNIFORM_COLOR"); gpu.state.blend_set("ALPHA")
    out = [(0, 0), (0, -23), (5.4, -18.2), (9.2, -26.6), (13, -25), (9.2, -16.8), (16.2, -16.2)]
    tri = [(0, 1, 2), (0, 2, 5), (0, 5, 6), (2, 3, 4), (2, 4, 5)]
    for grow, col in ((1.8, (0, 0, 0, 1)), (0, (1, 1, 1, 1))):
        for dx, dy in (((-1, 0), (1, 0), (0, 1), (0, -1), (-1, -1), (1, 1), (1, -1), (-1, 1)) if grow else ((0, 0),)):
            sh.uniform_float("color", col); batch_for_shader(sh, "TRIS", {"pos": [(x + a * UI + dx * grow, y + b * UI + dy * grow) for a, b in out]}, indices=tri).draw(sh)
for kind in ("WINDOW", "TOOLS", "HEADER", "TOOL_HEADER"): bpy.types.SpaceView3D.draw_handler_add(arrow, (), kind, "POST_PIXEL")
for space in (bpy.types.SpaceProperties, bpy.types.SpaceOutliner): space.draw_handler_add(arrow, (), "WINDOW", "POST_PIXEL")
def region(): return next(g for g in A["view"].regions if g.type == "WINDOW")
def on_screen(p):
    g = region(); q = location_3d_to_region_2d(g, A["view"].spaces[0].region_3d, p)
    if q is None: return tuple(CUR)
    return min(g.x + g.width - 60, max(g.x + 70, g.x + q.x)), min(g.y + g.height - 90, max(g.y + 40, g.y + q.y))
def redraw():
    for a in A.values():
        for g in a.regions: g.tag_redraw()
def hop(to, sec=None):
    a = tuple(CUR); d = math.dist(a, to); bow = R.uniform(-.12, .12) * d
    for k in frames(sec or .07 + d / 3600):
        e = ease(k); b = math.sin(math.pi * e) * bow; CUR[0] = a[0] + (to[0] - a[0]) * e + b * .5; CUR[1] = a[1] + (to[1] - a[1]) * e + b; redraw(); yield FR
ICON = {"select_box": 129, "move": 218, "scale": 304, "extrude_region": 535, "loop_cut": 668}   # px under the window's top
def reach(name):
    """now and then the tool is taken from the bar with the mouse, mostly by its key"""
    if name in ICON and R.random() < .45: yield from hop((38 * UI + R.uniform(-5, 5), win().height - ICON[name] * UI + R.uniform(-6, 6))); yield from wait(.05)
    tool(name); redraw(); yield FR
def wait(sec):
    for _ in frames(sec * R.uniform(.7, 1.35)): yield FR
POSE = [Vector((0, 0, .3)), 9.0, 45.0, 24.0]
def pose():
    r = A["view"].spaces[0].region_3d; r.view_location, r.view_distance = POSE[0], POSE[1]
    r.view_rotation = Euler((math.radians(90 - POSE[3]), 0, math.radians(POSE[2]))).to_quaternion()
FLAT = [False]
def xray(on): A["view"].spaces[0].shading.show_xray = on
def look(at, far, az, el, sec=.55, flat=False):
    r3 = A["view"].spaces[0].region_3d
    if FLAT[0] and not flat: r3.view_perspective = "PERSP"; xray(False)
    a = [POSE[0].copy(), *POSE[1:]]; b = [Vector(at), far, az, el]
    g = region(); c0 = (g.x + g.width * R.uniform(.42, .58), g.y + g.height * R.uniform(.35, .6)); yield from hop(c0, .09)
    way = (max(-260, min(260, (a[2] - az) * 5.5)), max(-200, min(200, (a[3] - el) * 6 + (a[1] - far) * 14)))
    lag = R.uniform(.62, 1.0)
    for k in frames(sec):
        e, l = hand(k), hand(k, lag); POSE[0] = a[0].lerp(b[0], e); CUR[0], CUR[1] = c0[0] + way[0] * e, c0[1] + way[1] * l
        for i in (1, 2, 3): POSE[i] = a[i] + (b[i] - a[i]) * (l if i == 3 else e)
        pose(); yield FR
    if flat:
        r3.view_perspective = "ORTHO"
        try: r3.is_orthographic_side_view = True
        except Exception: pass
    FLAT[0] = flat
def zoom(at, k, sec=.4): return look(at, POSE[1] * k, POSE[2], POSE[3], sec, FLAT[0])
def glance():
    if FLAT[0]: return look(POSE[0], POSE[1] * R.uniform(.9, 1.1), POSE[2], POSE[3], .3, True)
    return look(POSE[0], POSE[1] * R.uniform(.92, 1.08), POSE[2] + R.choice((-1, 1)) * R.uniform(8, 20), min(40, max(8, POSE[3] + R.uniform(-7, 7))), .4)
def tool(name):
    with ov(): bpy.ops.wm.tool_set_by_id(name="builtin." + name)
def mode(m):
    if bpy.context.view_layer.objects.active.mode != m:
        with ov(): bpy.ops.object.mode_set(mode=m)
def pick(o):
    bpy.context.view_layer.update()
    for x in bpy.context.view_layer.objects:
        if x: x.select_set(False)
    o.select_set(True); bpy.context.view_layer.objects.active = o
def by(kind): bpy.context.scene.tool_settings.mesh_select_mode = [k == kind for k in ("V", "E", "F")]
def chosen(bm, vs):
    s = set(vs)
    for f in bm.faces: f.select = False
    for e in bm.edges: e.select = False
    for v in bm.verts: v.select = v in s
    bm.select_flush(True)
def link(o):
    if "part" in o: o.name = o["part"]
    bpy.context.scene.collection.objects.link(o)
def pull(ob, vs, to, sec):
    bm = bmesh.from_edit_mesh(ob.data); a = [v.co.copy() for v in vs]; chosen(bm, vs); n = len(vs)
    p0, p1 = sum(a, Vector()) / n, sum(to, Vector()) / n; q0, q1 = on_screen(ob.matrix_world @ p0), on_screen(ob.matrix_world @ p1)
    q0 = q0[0] + R.uniform(-9, 9), q0[1] + R.uniform(-9, 9); yield from hop(q0)
    for k in frames(sec):
        e = ease(k); CUR[0], CUR[1] = q0[0] + (q1[0] - q0[0]) * e, q0[1] + (q1[1] - q0[1]) * e
        for v, p, q in zip(vs, a, to): v.co = p.lerp(q, e)
        bm.normal_update(); bmesh.update_edit_mesh(ob.data, loop_triangles=True, destructive=False); redraw(); yield FR
def move(ob, vs, to, sec):
    """the chosen points go from where they are to 'to'; one stroke in seven lands a little off and is put right"""
    if R.random() < .14 and len(vs) > 1:
        off = Vector((R.uniform(-.02, .05), R.uniform(-.06, .06), R.uniform(-.04, .06)))
        yield from pull(ob, vs, [q + off for q in to], sec); yield from wait(.22); yield from pull(ob, vs, to, sec * .8)
    else: yield from pull(ob, vs, to, sec)

# ---- the finished car, read only ----
def load():
    with bpy.data.libraries.load(CAR) as (src, dst): dst.objects = list(src.objects)
    return {o.name.split(".")[0]: o for o in dst.objects if o}
def world(o):
    m = o.matrix_basis.copy(); p = o.parent
    while p: m = p.matrix_basis @ m; p = p.parent
    return m
def welded(o):
    m = world(o); co = np.array([m @ v.co for v in o.data.vertices], np.float32)
    _, first, ids = np.unique(np.round(co, 4), axis=0, return_index=True, return_inverse=True); ids = ids.reshape(-1); seen, faces = set(), []
    for f in o.data.polygons:
        q = list(dict.fromkeys(int(ids[i]) for i in f.vertices))
        if len(q) > 2 and frozenset(q) not in seen: seen.add(frozenset(q)); faces.append(q)
    return co[first], faces
def half(co, faces):
    keep = co[:, 0] > -.0015; ix = -np.ones(len(co), int); ix[keep] = np.arange(keep.sum())
    return co[keep], [[int(ix[i]) for i in f] for f in faces if all(keep[i] for i in f)]
def islands(n, faces):
    near = [set() for _ in range(n)]
    for f in faces:
        for a, b in zip(f, f[1:] + f[:1]): near[a].add(b); near[b].add(a)
    left, out = set(i for i in range(n) if near[i]), []
    while left:
        s = left.pop(); got, todo = [s], [s]
        while todo:
            for w in near[todo.pop()]:
                if w in left: left.discard(w); got.append(w); todo.append(w)
        out.append(got)
    return sorted(out, key=len, reverse=True), near

BLOCK = [None]; SKIN = [None]
def surface(o):
    bpy.context.view_layer.update(); d = bpy.context.evaluated_depsgraph_get(); e = o.evaluated_get(d); me = e.to_mesh()
    t = BVHTree.FromPolygons([o.matrix_world @ v.co for v in me.vertices], [list(p.vertices) for p in me.polygons]); e.to_mesh_clear(); return t
def onto(tree, p, far=.3):
    hit = tree.find_nearest(p); q = hit[0] if hit[0] is not None and hit[3] < far else p; return Vector((max(0, q.x) if p.x >= 0 else q.x, q.y, q.z))
def cage(ob, bm, P3, faces, ax, nu, nv, mirrored):
    """a few big faces laid over the panel, put right by hand, then Subdivision; gives the smooth surface the real mesh starts from"""
    tree = BVHTree.FromPolygons(P3, faces); lo, hi = [min(p[a] for p in P3) for a in range(3)], [max(p[a] for p in P3) for a in range(3)]
    u, v = sorted((a for a in range(3) if a != ax), key=lambda a: lo[a] - hi[a]); sign = 1 if ax != 1 or (lo[1] + hi[1]) > 0 else -1; way = Vector([-sign * float(a == ax) for a in range(3)])
    def laid(fu, fv):
        p = Vector((0, 0, 0)); p[u] = lo[u] + (hi[u] - lo[u]) * fu; p[v] = lo[v] + (hi[v] - lo[v]) * fv; p[ax] = (hi[ax] if sign > 0 else lo[ax]) + sign * .5
        hit = tree.ray_cast(p, way)[0]; p[ax] -= sign * .5; q = hit or tree.find_nearest(p)[0]
        if mirrored and ((u == 0 and fu == 0) or (v == 0 and fv == 0)): q = Vector((0, q.y, q.z))
        return q, hit is not None
    goal = [[laid(.015 + .97 * i / nu if not (mirrored and u == 0) else .985 * i / nu, .02 + .96 * j / nv if not (mirrored and v == 0) else .98 * j / nv)[0] for j in range(nv + 1)] for i in range(nu + 1)]
    def off(p): d = Vector([R.uniform(-.03, .03) for _ in range(3)]); d.x = 0 if p.x < .002 else d.x; return p + d
    grid = [[bm.verts.new(seed(goal[0][0], {}) or goal[0][0]) for _ in goal[0]]]
    for a, b in zip(grid[0], grid[0][1:]): bm.edges.new((a, b))
    yield from pull(ob, grid[0], goal[0], .3)
    for i in range(1, nu + 1):
        col = [bm.verts.new(w.co.copy()) for w in grid[-1]]
        for j in range(nv): bm.faces.new((grid[-1][j], col[j], col[j + 1], grid[-1][j + 1]))
        grid.append(col); yield from pull(ob, col, [off(p) for p in goal[i]], .34)
    by("V"); yield from reach("move")
    for i in range(nu + 1):
        for g in ([range(nv + 1)] if i % 2 else [[j] for j in range(nv + 1)]): yield from pull(ob, [grid[i][j] for j in g], [goal[i][j] for j in g], .19)
    holes = [f for f in bm.faces if all(tree.ray_cast(f.calc_center_median() - way * .5 + d, way)[0] is None for d in (Vector(), Vector((0, .04, .04)), Vector((0, -.04, -.04))))]
    if holes and len(holes) < len(bm.faces) - 1:
        by("F"); chosen(bm, []); [f.select_set(True) for f in holes]; bmesh.update_edit_mesh(ob.data); yield from hop(on_screen(holes[0].calc_center_median())); yield from wait(.25)
        bmesh.ops.delete(bm, geom=holes, context="FACES"); bmesh.update_edit_mesh(ob.data); yield from wait(.2)
    tab("MODIFIER"); m = ob.modifiers.new("Subdivision", "SUBSURF"); m.levels = 1; yield from wait(.3); m.levels = 2; yield from wait(.35)
    me = bpy.data.meshes.new("t"); bm.to_mesh(me); t = bpy.data.objects.new("t", me); t.modifiers.new("s", "SUBSURF").levels = 3; bpy.context.scene.collection.objects.link(t); soft = surface(t)
    bpy.data.objects.remove(t, do_unlink=True); bpy.data.meshes.remove(me); ob.modifiers.remove(m); bm.clear(); return soft
BUILT = []
def seed(c, made):
    """where a new piece is drawn out of: the nearest point there already is, in this mesh or else on the car"""
    pts = [v.co for v in made.values()] or BUILT
    if not pts: return None
    q = min(pts, key=lambda p: (p - c).length_squared); return q.copy() if (q - c).length < .4 else None
def add(o):
    link(o); mw = o.matrix_world; vs = o.data.vertices; BUILT.extend(mw @ vs[i].co for i in range(0, len(vs), max(1, len(vs) // 400)))
def across(o):
    """the other side's: a copy of this side's, drawn over the middle"""
    link(o); base = o.matrix_basis.copy(); c = base @ (sum((Vector(p) for p in o.bound_box), Vector()) / 8); side = Vector((-c.x, c.y, c.z)); pick(o); yield from hop(on_screen(side))
    for k in frames(.6):
        x = -1 + 2 * ease(k); x = x if abs(x) > .02 else .02; o.matrix_basis = Matrix.Scale(x, 4, (1, 0, 0)) @ base; CUR[:] = on_screen(Vector((c.x * x, c.y, c.z))); redraw(); yield FR
    o.matrix_basis = base; yield from wait(.12)
def fit(ob, vs, P, axis, n):
    """the dense mesh drawn to its shape one stretch after another"""
    ids = sorted(vs, key=lambda i: P[i][axis]); lots = [ids[len(ids) * k // n:len(ids) * (k + 1) // n] for k in range(n)]; home = POSE[0].copy(), POSE[1]; near = False
    for k, g in enumerate(lots):
        g = [i for i in g if (vs[i].co - P[i]).length > .0015]
        if not g: continue
        if k == n // 3 and home[1] > 2.6: near = True; yield from zoom(sum((P[i] for i in g), Vector()) / len(g), .52, .3)
        if near and k == n // 3 + 3: near = False; yield from look(home[0], home[1], POSE[2] + R.uniform(-14, 14), POSE[3], .35)
        yield from move(ob, [vs[i] for i in g], [P[i] for i in g], .36)
    if near: yield from look(home[0], home[1], POSE[2], POSE[3], .3)
def model(name, src, objs, strokes=1.0, mirror=True, grid=None):
    """one part: a new object, Edit Mode, its strips pulled out of one another, small pieces placed, back to Object Mode"""
    co, faces = welded(src); two = mirror and co[:, 0].min() < -.05 and co[:, 0].max() > .05
    if two: co, faces = half(co, faces)
    lo, hi = Vector(co.min(0).tolist()), Vector(co.max(0).tolist()); mid, r = (lo + hi) / 2, max(.16, (hi - lo).length / 2)
    az = 45 if r > 1.5 else 36 if mid.y < -1.1 else 140 if mid.y > 1.5 else 74
    if name == "wheel": az = 82
    if hi.x < 0: az = -az     # a part that is only on the other side is watched from there
    yield from look(mid.lerp(Vector((0, 0, .8)), min(.8, r / 2.6)), min(6.3, 1.4 + 3.0 * r), az + R.uniform(-7, 7), (-12 if hi.z < .72 and r > .8 else 20) + R.uniform(-4, 6), .5)
    me = bpy.data.meshes.new(name); ob = bpy.data.objects.new(name, me); link(ob); pick(ob); ob.show_in_front = False
    if two: tab("MODIFIER"); m = ob.modifiers.new("Mirror", "MIRROR"); m.use_clip = True; m.merge_threshold = .002
    mode("EDIT"); by(R.choice("VE")); yield from reach("extrude_region")
    bm = bmesh.from_edit_mesh(me); made = {}; done = set(); at_ = {}
    for k, f in enumerate(faces):
        for i in f: at_.setdefault(i, []).append(k)
    def bring(ids, start):
        for i in ids: made[i] = bm.verts.new(start(i))
        for k in {k for i in ids for k in at_.get(i, ())} - done:
            if all(i in made for i in faces[k]):
                done.add(k)
                try: bm.faces.new([made[i] for i in faces[k]])
                except ValueError: pass
        return [made[i] for i in ids]
    parts, near = islands(len(co), faces); P3 = [Vector(p) for p in co.tolist()]
    big = [p for p in parts if len(p) >= 45][:7]; rest = [p for p in parts if p not in big]; count = 0
    over = SKIN[0] if name == "body" else None; long_ = int(np.ptp(co, axis=0).argmax()); land = [onto(over, p) for p in P3] if over else P3
    if grid:
        soft = yield from cage(ob, bm, P3, faces, *grid, two); ids = [i for p in big for i in p] or list(range(len(P3)))
        if not big: rest = []
        bring(ids, lambda i: onto(soft, P3[i])); bm.normal_update(); bmesh.update_edit_mesh(me); yield from wait(.3); yield from fit(ob, {i: made[i] for i in ids}, P3, long_, 6); big = []
    for isl in big:
        axis = int(np.ptp(co[isl], axis=0).argmax()); front = min(co[i][axis] for i in isl); s = min(isl, key=lambda i: co[i][axis] + .2 * co[i][2])
        # rings of points round the first edge; a stroke takes a few of them at once
        depth, ring, from_ = {s: 0}, [s], {s: s}
        while ring:
            nxt = []
            for v in ring:
                for w in near[v]:
                    if w not in depth: depth[w] = depth[v] + 1; from_[w] = v; nxt.append(w)
            ring = nxt
        deep = max(depth.values()); n = max(2, min(deep, int(round((len(isl) ** .5) * .21 * strokes)))); step = deep / n; prev = {}
        for q in range(n + 1):
            ids = [i for i in isl if (q == 0 and depth[i] <= .5 + (step if deep < 3 else 0)) or q * step - step + .5 < depth[i] <= q * step + .5]
            ids = [i for i in ids if i not in made]
            if not ids: continue
            def start(i):
                while from_[i] not in made and from_[i] != i: i = from_[i]
                return made[from_[i]].co.copy() if from_[i] in made else land[i].copy()
            c = sum((land[i] for i in ids), Vector()) / len(ids); root = (seed(c, made) or land[s]).copy() if q == 0 else None
            starts = {i: root if q == 0 else start(i) for i in ids}; vs = bring(ids, starts.get)
            yield from move(ob, vs, [land[i] for i in ids], .42 * R.uniform(.8, 1.35)); count += 1
            if R.random() < .3: yield from wait(.1)
            if count % R.choice((5, 6, 7)) == 0: yield from glance()
            if count % 9 == 4: by(R.choice("VEF"))
    if over:
        yield from wait(.2); BLOCK[0].hide_set(True); yield from wait(.3); by("V"); mark("govde_oturt"); yield from fit(ob, dict(made), P3, 1, 9)
    # bolts, slots and bars: a handful of pieces at a time, each scaled up in its place
    if rest:
        # the first ones one at a time, the rest a handful at a time
        yield from reach("scale"); by("F"); rest.sort(key=len, reverse=True); solo = rest[:5]; more = rest[5:]; lots = max(1, min(6, len(more) // 8 + 1)); go = [[p] for p in solo] + [more[q::lots] for q in range(lots) if more]
        for q, group in enumerate(go):
            ids = [i for p in group for i in p]; c = {}
            for p in group:
                m = sum((P3[i] for i in p), Vector()) / len(p)
                m = seed(m, made) or m
                for i in p: c[i] = m
            yield from move(ob, bring(ids, lambda i: c[i].copy()), [P3[i] for i in ids], .45 if q == 0 else .36)
    yield from wait(.12); mode("OBJECT"); tool("select_box"); yield from wait(.06)
    bpy.data.objects.remove(ob, do_unlink=True)
    add(objs[0]); pick(objs[0]); yield from wait(.08)
    for o in objs[1:]: yield from across(o)

def blockout(shell):
    """the default cube made into the rough truck"""
    cube = bpy.data.objects["Cube"]; cube.name = "blockout"; yield from wait(.6)
    for file, name, turn, view in (("yan", "side", (90, 0, 90), (90, 0)), ("on", "front", (90, 0, 0), (0, 0)), ("ust", "top", (0, 0, 90), (0, 90))):
        yield from look((0, 0, .8), 9.4, *view, .4, True); im = bpy.data.images.load(os.path.join(REF, file + ".png")); im.name = "ref_" + name; im.pack()
        e = bpy.data.objects.new("ref_" + name, None); e.empty_display_type = "IMAGE"; e.data = im; e.empty_display_size = 5.4; e.location = (0, 0, 0 if name == "top" else .8); e.rotation_euler = [math.radians(a) for a in turn]
        e.show_empty_image_perspective = False; e.empty_image_depth = "BACK"; e.use_empty_image_alpha = True; e.color[3] = .55; link(e); pick(e); yield from hop(on_screen(e.location), .12)
        for k in frames(.35): e.empty_display_size = 1.2 + 4.2 * ease(k); yield FR
        e.hide_select = True; yield from wait(.3)
    yield from look((0, 0, .8), 8.6, 90, 0, .4, True); pick(cube); xray(True); yield from wait(.3)
    pts = np.concatenate([welded(o)[0] for o in shell]); lo, hi = pts.min(0), pts.max(0); vs, fs = [], []
    for o in shell: c, f = welded(o); k = len(vs); vs += [Vector(p) for p in c.tolist()]; fs += [[i + k for i in q] for q in f]
    skin = BVHTree.FromPolygons(vs, fs); size = hi - lo; mid = (hi + lo) / 2
    for i, axis in enumerate((1, 2, 0)):   # one axis after another, as one types it
        a = cube.scale.copy(), cube.location.copy()
        for k in frames(.4):
            e = ease(k); s = a[0].copy(); s[axis] += (size[axis] / 2 - s[axis]) * e; cube.scale = s
            l = a[1].copy(); l[axis] += (mid[axis] - l[axis]) * e; cube.location = l; yield FR
        yield from wait(.12)
    with ov(): bpy.ops.object.transform_apply(location=True, rotation=False, scale=True)
    mode("EDIT"); yield from reach("loop_cut"); by("E"); yield from wait(.25); me = cube.data
    def cut(axis, at):
        bm = bmesh.from_edit_mesh(me); n = Vector([float(i == axis) for i in range(3)]); c = Vector(mid.tolist()); c[axis] = at
        got = bmesh.ops.bisect_plane(bm, geom=list(bm.verts) + list(bm.edges) + list(bm.faces), plane_co=c, plane_no=n, dist=1e-4)["geom_cut"]
        chosen(bm, [g for g in got if isinstance(g, bmesh.types.BMVert)]); bmesh.update_edit_mesh(me); return c
    for axis, n in ((1, 11), (2, 5), (0, 6)):
        for i in range(1, n): c = cut(axis, lo[axis] + size[axis] * i / n); yield from hop(on_screen(c), .1); yield from wait(.05)
        yield from wait(.15)
        if axis == 1: yield from look((0, 0, .8), 7.4, 0, 0, .4, True); xray(True)
    # half of it goes, the mirror gives it back
    by("F"); tool("select_box"); bm = bmesh.from_edit_mesh(me); gone = [v for v in bm.verts if v.co.x < -.002]; chosen(bm, gone); bmesh.update_edit_mesh(me); yield from wait(.3)
    bmesh.ops.delete(bm, geom=gone, context="VERTS"); bmesh.update_edit_mesh(me); yield from wait(.25)
    tab("MODIFIER"); m = cube.modifiers.new("Mirror", "MIRROR"); m.use_clip = True; yield from wait(.35)
    by("V"); yield from reach("move"); bm = bmesh.from_edit_mesh(me); box = {v.index: v.co.copy() for v in bm.verts}; bm.verts.ensure_lookup_table(); to = {}
    for i, p in box.items():
        inner = Vector((p.x * .55, mid[1] + (p.y - mid[1]) * .93, mid[2] + (p.z - mid[2]) * .1 - size[2] * .12)); way = inner - p
        hit = skin.ray_cast(p - way * .02, way.normalized(), way.length * 1.02)[0] or skin.find_nearest(p)[0]; to[i] = hit
    beside = {v.index: [e.other_vert(v).index for e in v.link_edges] for v in bm.verts}
    for _ in range(2):
        pull = {i: to[i] - box[i] for i in box}
        to = {i: box[i] + pull[i] * .55 + sum((pull[j] for j in beside[i]), Vector()) * (.45 / len(beside[i])) for i in box}
    for i in box:
        if box[i].x < .002: to[i].x = 0
    rows = sorted({round(p.y, 3) for p in box.values()})
    # side view first, along the drawing: height and length only; close at the nose and at the cab
    yield from look((0, 0, .8), 8.2, 90, 0, .4, True); xray(True); now = {i: p.copy() for i, p in box.items()}
    def stroke(ids, goal, sec=.18):
        for i in ids: now[i] = goal(i)
        return move(cube, [bm.verts[i] for i in ids], [now[i].copy() for i in ids], sec)
    mark("blok_yan")
    for q, y in enumerate(rows):
        ids = [i for i, p in box.items() if abs(p.y - y) < .002]
        if q == 0: yield from zoom((0, y + .9, .8), .5)
        if q == 4: yield from zoom((0, y, 1.1), 1.15, .3)
        if q == 7: yield from zoom((0, y + .8, .8), 1.1, .3)
        for g in ([i for i in ids if box[i].z > mid[2]], [i for i in ids if box[i].z <= mid[2]]): yield from stroke(g, lambda i: Vector((box[i].x, to[i].y, to[i].z)))
    mark("blok_ust"); yield from look((0, 0, .8), 8.8, 0, 90, .45, True); xray(True)
    for y in rows:
        ids = [i for i, p in box.items() if abs(p.y - y) < .002]; k = max(to[i].x for i in ids) / max(box[i].x for i in ids); yield from stroke(ids, lambda i: Vector((box[i].x * k, now[i].y, now[i].z)), .13)
    mark("blok_on"); yield from look((0, 0, .8), 5.6, 0, 0, .45, True); xray(True)
    for front in (True, False):
        for z in sorted({round(p.z, 3) for p in box.values()}, reverse=True):
            ids = [i for i, p in box.items() if abs(p.z - z) < .002 and (p.y < mid[1]) == front]
            if ids: yield from stroke(ids, lambda i: to[i].copy(), .16)
    yield from look((0, 0, .7), 6.9, 44, 18); yield from wait(.2); yield from look((0, 0, .7), 6.6, 128, 22, .6)
    yield from wait(.3); mode("OBJECT"); tool("select_box"); BLOCK[0] = cube
    m = cube.modifiers.new("Subdivision", "SUBSURF"); m.levels = 1; yield from wait(.35); m.levels = 2
    for f in cube.data.polygons: f.use_smooth = True
    cube.data.update(); yield from wait(.4); SKIN[0] = surface(cube)

KEEP = {}
def dent(o, at, r, by_):
    """left a little wrong on purpose; mend() comes back for it"""
    mw = o.matrix_world.copy(); co = [mw @ v.co for v in o.data.vertices]; c = min(co, key=lambda p: (p - Vector(at)).length); KEEP[o["part"]] = (o.data, c, r); o.data = o.data.copy(); d = mw.inverted().to_3x3() @ Vector(by_)
    for v, p in zip(o.data.vertices, co):
        k = 1 - (p - c).length / r
        if k > 0: v.co += d * ease(k)
def mend(o, far, az, el):
    good, c, r = KEEP.pop(o["part"]); yield from look(c, far * 1.5, az, el, .5); pick(o); yield from wait(.35); mode("EDIT"); by("V"); chosen(bmesh.from_edit_mesh(o.data), []); bmesh.update_edit_mesh(o.data); yield from zoom(c, .67); yield from reach("move")
    bm = bmesh.from_edit_mesh(o.data); bm.verts.ensure_lookup_table(); mw = o.matrix_world; ids = [v.index for v in good.vertices if (v.co - bm.verts[v.index].co).length > 1e-5]
    ids.sort(key=lambda i: good.vertices[i].co.y); n = 3
    for q in range(n): g = ids[len(ids) * q // n:len(ids) * (q + 1) // n]; yield from pull(o, [bm.verts[i] for i in g], [good.vertices[i].co.copy() for i in g], .28); yield from wait(.1)
    mode("OBJECT"); tool("select_box"); old = o.data; o.data = good; bpy.data.meshes.remove(old); yield from wait(.15); yield from look(c, far * 1.3, az + 24, el + 5, .5)

def main():
    car = load(); clay = bpy.data.materials.new("clay"); clay.use_nodes = True; b = clay.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = (.4, .4, .41, 1); b.inputs["Roughness"].default_value = .6
    paint = next(s.material for s in car["body"].material_slots if s.material and s.material.name.startswith("CarPaint"))
    b = paint.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = (*map(float, RGB.split(",")), 1); b.inputs["Roughness"].default_value = .28
    car = {n: o for n, o in car.items() if o.type == "MESH" and not (o.parent and o.parent.name.startswith("LampRig"))}; coat = {}
    for n, o in car.items():
        o["part"] = n; o.name = "_" + n; o.matrix_world = world(o); mw = world(o); o.parent = None; o.matrix_basis = mw; coat[n] = [s.material for s in o.material_slots]
    # the material view's shaders are made ready before the recording starts
    sh = A["view"].spaces[0].shading; put = bpy.context.scene.collection.objects; sh.type = "MATERIAL"
    for o in car.values(): put.link(o)
    pose(); t0 = time.perf_counter()
    while time.perf_counter() - t0 < 14: yield 0.05
    kept = {n: coat[n] for n in car}
    for o in car.values():
        for s in o.material_slots: s.material = clay
    t0 = time.perf_counter()
    while time.perf_counter() - t0 < 4: yield 0.05
    for n, o in car.items():
        for s, m in zip(o.material_slots, kept[n]): s.material = m
        put.unlink(o)
    sh.type = "SOLID"; yield 0.3
    open(os.path.join(OUT, "hwnd.txt"), "w").write("%d %d %d\n" % window())
    while not os.path.exists(os.path.join(OUT, "go")): yield 0.1
    T0[0] = time.perf_counter(); yield 0.8
    for o in list(bpy.data.objects):
        if o.name in ("Camera", "Light"): bpy.data.objects.remove(o, do_unlink=True)
    pose(); yield from wait(.5)
    yield from blockout([o for n, o in car.items() if n.startswith("body") and not any(w in n for w in ("mirror", "exhaust", "under"))])
    left = set(car); dent(car["body"], (.95, 1.35, .75), .34, (.045, 0, .03)); bonnet, bumper = car.get("body_panel_bonnet"), car.get("body_panel_bumper_front")
    if bonnet: dent(bonnet, (.6, -1.9, 1.0), .36, (.0, -.03, .05))
    if bumper: bumper.location.y -= .07
    GRID = {"body_panel_bonnet": (2, 4, 3), "body_panel_door_L": (0, 4, 4), "body_panel_boot": (1, 3, 2), "body_panel_bumper_front": (1, 4, 2), "body_panel_bumper_rear": (1, 4, 2), "body_glass_front": (1, 3, 2)}
    CLOSE = ("body_panel_grille", "body_panel_headlamp_L_glass", "body_panel_mirror_L", "body_glass_tail_L")
    def part(n, strokes=1.0, mirror=True):
        mark(n)
        ns = [n] + ([n.replace("_L", "_R")] if "_L" in n else []); objs = [car[x] for x in ns if x in car]; left.difference_update(ns)
        yield from model(n, car[n], objs, strokes, mirror, GRID.get(n))
        if n in CLOSE: yield from look(POSE[0], POSE[1] * .62, POSE[2] + 22, POSE[3] - 4, .5); yield from wait(.15)
    def drop_block():
        if BLOCK[0]: pick(BLOCK[0]); yield from wait(.25); bpy.data.objects.remove(BLOCK[0], do_unlink=True); BLOCK[0] = None; yield from wait(.2)
    yield from part("body", 1.0); yield from drop_block()
    ORDER = [("body_inner_front", .5), ("body_under", .5), ("body_bed", .8), ("body_fender", .8), ("body_engine", .6), ("body_panel_bonnet", 1), ("body_panel_bumper_front", 1), ("body_panel_grille", .9), ("body_panel_headlamp", 1),
             ("body_interior", .9), ("SteeringWheel", .6), ("body_panel_door", 1.1), ("body_panel_rdoor", 1), ("body_glass_front", .7), ("body_panel_mirror", .8), ("body_glass_quarter", .7), ("body_glass_L", .7), ("body_glass_R", .7),
             ("body_inner_rear", .6), ("body_panel_boot", 1), ("body_panel_bumper_rear", 1), ("body_glass_rear", .6), ("body_taillamps", .6), ("body_glass_tail", .6), ("body_exhaust", .6), ("", .7), ("body_details", .7)]
    def place(n): return max((len(k), i) for i, (k, _) in enumerate(ORDER) if n.startswith(k))[1]
    todo = sorted((n for n in car if n != "body" and not n.startswith(("wheel", "caliper"))), key=lambda n: (place(n), "glass" in n and "body_glass" not in n, n))
    todo = [n for n in todo if not ("_R" in n and n.replace("_R", "_L") in car)]; lamp = [n for n in todo if "headlamp" in n][-1:]; mirror_ = [n for n in todo if "mirror" in n][-1:]; rear = [n for n in todo if "bumper_rear" in n][-1:]
    for n in todo:
        s, m = ORDER[place(n)][1], n not in ("body_interior", "SteeringWheel", "body_exhaust")
        if n in left: yield from part(n, s, m)
        if [n] == lamp and bumper:     # the bumper sits too far out against the drawing
            mark("don_tampon"); o = car["body_panel_bumper_front"]; yield from look((0, -1.7, .7), 3.2, 90, 0, .5, True); xray(True); pick(o); yield from reach("move"); yield from wait(.3); a = o.location.copy(); q0 = on_screen(Vector((0, -2.1, .5))); yield from hop(q0)
            for goal in (.09, .07):
                b = o.location.y
                for k in frames(.35): o.location.y = b + (a.y + goal - b) * ease(k); q = on_screen(Vector((0, -2.1 + o.location.y - a.y, .5))); CUR[:] = q; redraw(); yield FR
                yield from wait(.2)
            tool("select_box")
        if [n] == mirror_ and bonnet: mark("don_kaput"); yield from mend(bonnet, 1.9, 38, 26)
        if [n] == rear: mark("don_camurluk"); yield from mend(car["body"], 2.0, 112, 16)
    # a wheel, then its copies carried to their places
    mark("wheel"); w = car["wheel-front-left"]; left -= {n for n in car if n.startswith(("wheel", "caliper"))}
    if "caliper-front-left" in car: yield from model("caliper", car["caliper-front-left"], [car["caliper-front-left"]], .6, False)
    yield from model("wheel", w, [w], .8, False); yield from look(w.location, 1.7, 66, 6, .5); yield from wait(.2); mark("wheel_kopya"); yield from look((0, 0, .6), 7.2, 58, 20); tool("move")
    for n in ("wheel-back-left", "wheel-front-right", "wheel-back-right"):
        o = car[n]; to = o.location.copy(); o.location = w.location; link(o); pick(o); c = car.get(n.replace("wheel", "caliper")); c_to = c and c.location.copy()
        if c: c.location = c_to + w.location - to; link(c); c.select_set(True)
        yield from hop(on_screen(w.location), .1)
        for k in frames(.45): o.location = w.location.lerp(to, ease(k)); c and setattr(c, "location", c_to + o.location - to); CUR[:] = on_screen(o.location); yield FR
        yield from wait(.12)
    tool("select_box")
    for n in sorted(left): print("POPPED", n); link(car[n])
    # materials: part after part gets its own
    for o in car.values():
        for s in o.material_slots: s.material = clay
    mark("malzeme"); yield from look((0, 0, .7), 6.8, 40, 14); A["view"].spaces[0].shading.type = "MATERIAL"; tab("MATERIAL"); yield from wait(.9)
    def middle(o): return o.matrix_world @ (sum((Vector(c) for c in o.bound_box), Vector()) / 8)
    lots = [["body"], ["body_panel_bonnet", "body_panel_door_L", "body_panel_boot", "body_panel_door_R", "body_bed", "body_inner_front", "body_inner_rear"], ["body_panel_grille", "body_panel_bumper_front", "body_panel_bumper_rear", "body_panel_mirror_L", "body_panel_mirror_R"],
            [n for n in sorted(car) if "glass" in n], ["wheel-front-left", "wheel-back-left", "wheel-front-right", "wheel-back-right"]]
    lots.append([n for n in sorted(car) if not any(n in l for l in lots)]); slot = A["prop"]
    for lot in lots:
        lot = [n for n in lot if n in car]; shown = lot[:4] if len(lot) > 1 else lot
        for k, n in enumerate(shown):
            yield from hop(on_screen(middle(car[n])), .2)
            if k == 0: pick(car[n])
            else: car[n].select_set(True); bpy.context.view_layer.objects.active = car[n]
            yield from wait(.12)
        for n in lot: car[n].select_set(True)
        yield from hop((slot.x + slot.width * R.uniform(.35, .6), slot.y + slot.height * R.uniform(.5, .66)), .3); yield from wait(.18)
        for n in lot:
            for s, m in zip(car[n].material_slots, coat[n]): s.material = m
        yield from wait(.35)
    yield from hop((region().x + region().width * .8, region().y + region().height * .3), .3)
    for o in bpy.context.view_layer.objects: o.select_set(False)
    # done: a step nearer, one look along its side, and that is it
    mark("son"); yield from wait(.45); yield from look((0, -.1, .7), 5.6, 40, 13, .35); yield from wait(.4); yield from look((0, -.05, .72), 5.5, 63, 11, .95); yield from wait(.3)
    t0 = time.perf_counter()
    while time.perf_counter() - t0 < 1.6: yield FR

def job():
    behind(); yield .5; yield from lay_out(); pose(); yield 0.2
    try: yield from main(); open(os.path.join(OUT, "adimlar.txt"), "w").write("END ok\n")
    except BaseException: open(os.path.join(OUT, "adimlar.txt"), "w").write(traceback.format_exc())
    mark("bitti"); open(os.path.join(OUT, "done"), "w").close(); yield 1.0; os._exit(0)
J = job()
def tick():
    if J.gi_running: return 0.05   # moving the window lets Blender call the timer from inside itself
    try: return next(J)
    except StopIteration: return None
bpy.app.timers.register(tick, first_interval=1.0)
