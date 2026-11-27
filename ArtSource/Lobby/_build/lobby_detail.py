# The lobby's ground made to look lived in, applied to the shipped Lobby.blend in place (its ground was cut and
# imprinted by ArtSource/ZFix after the build, so it is never built again from scratch):
#
#   blender -b --factory-startup --python ArtSource/Lobby/_build/lobby_detail.py
#   blender -b ArtSource/Lobby/Lobby.blend --python ArtSource/Lobby/_build/export_fbx.py -- Assets/_Game/Art/Lobby/Lobby.fbx
#
# 1. The ground grid's checkerboards go: the grass is one grass (its texture, the shared weathering and the darker
#    patches below give it its mottle), the pitch one pitch green, the plaza one light stone.
# 2. The plaza gets a real paving: slabs in running bond (thin joints), a border course and a ring round the start.
# 3. Worn wheel ruts across the grass where everyone drives (plaza to the pool, to the park, to the sumo ring),
#    darker patches of grass, tyre marks, oil stains and cracks on the roads and the park's lot.
#
# Everything new is flat, 1-3 cm over the ground, in no collider, and goes into objects the lobby scene already
# has (the scene holds the model's objects by name, so no new object is made): the marks on paving and asphalt into
# DECO_kart_startline (the road paint), the ones on grass into DECO_hills (the ground's dressing). Running it twice
# does nothing the second time (the scene remembers it).
import bpy, bmesh, math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, HERE)
sys.path.insert(1, os.path.join(BASE, "ArtSource", "Arenas", "_build"))
import arena_lib as L
import decor_lib as D

BLEND = os.path.join(BASE, "ArtSource", "Lobby", "Lobby.blend")
STAMP = "lobby_detail_v1"

GRASS, GRASS_D, GRASS_L, PITCH = "6ead4d", "5e9b4f", "78b35e", "579940"
STONE, STONE_D, STONE_J = "d8d1be", "b5ad98", "9e9e98"
DIRT = "8c7f6b"
TYRE, OIL, CRACK = "29292e", "1f1d1c", "2d2b29"

PLAZA = 30.0
FIELD = (67.0, 123.0, -140.0, -110.0)
KEEP_OUT = [(-25.3, -18.7, 6.2, 25.8), (-28.3, 28.3, 20.7, 26.3)]   # the podium, the sign's base


def hexof(cell):
    return "%02x%02x%02x" % tuple(L._cellpx(*cell)[:3])


def recolour_ground():
    """The ground grid's faces moved to their new palette cells (their UVs shifted cell to cell)."""
    changed = 0
    for o in bpy.data.objects:
        if o.type != "MESH" or not (o.name.startswith("ROAD_0") and o.name[5:].isdigit()):
            continue
        me = o.data
        uv = me.uv_layers.active.data
        mw = o.matrix_world
        for p in me.polygons:
            us = [uv[i].uv for i in p.loop_indices]
            cu, cv = sum(u.x for u in us) / len(us), sum(u.y for u in us) / len(us)
            cell = (int(cu * 16), int(cv * 16))
            h = hexof(cell)
            c = mw @ p.center
            want = None
            if h in ("d9c79e", "eae6dc") and abs(c.x) < PLAZA and abs(c.y) < PLAZA:
                want = STONE
            elif FIELD[0] <= c.x <= FIELD[1] and FIELD[2] <= c.y <= FIELD[3] and h in (PITCH, GRASS):
                want = PITCH
            elif h in ("8fc35a", GRASS):
                want = GRASS
            if not want or want == h:
                continue
            nc = L.cell_of(want)
            du, dv = (nc[0] - cell[0]) / 16.0, (nc[1] - cell[1]) / 16.0
            for i in p.loop_indices:
                uv[i].uv = (uv[i].uv.x + du, uv[i].uv.y + dv)
            changed += 1
    return changed


def kept_out(x0, x1, y0, y1):
    return any(x0 < b and x1 > a and y0 < d and y1 > c for a, b, c, d in KEEP_OUT)


def paving(mb):
    """Slabs 3 x 1.5 m in running bond: the joints (5 cm), a 1.2 m border course, a ring about the start grid."""
    E, J = PLAZA - 1.2, 0.05
    z = 0.013
    rows = int(2 * E / 1.5)
    ys = [-E + 1.5 * k for k in range(rows + 1)]
    for k, y in enumerate(ys[1:-1], 1):                  # the long joints between the rows
        xs = [-E, E]
        segs = [(-E, E)]
        for a, b, c, d in KEEP_OUT:
            if c <= y <= d:
                segs = [s for seg in segs for s in ((seg[0], min(seg[1], a)), (max(seg[0], b), seg[1])) if s[1] - s[0] > 0.1]
        for x0, x1 in segs:
            mb.face([(x0, y - J / 2, z), (x1, y - J / 2, z), (x1, y + J / 2, z), (x0, y + J / 2, z)], STONE_J, hint=(0, 0, 1))
    for k in range(rows):                                # the short joints in each row, every other row half a slab on
        y0, y1 = ys[k] + J / 2, ys[k + 1] - J / 2
        x = -E + (1.5 if k % 2 else 3.0)
        while x < E - 0.3:
            if not kept_out(x - J, x + J, y0, y1):
                mb.face([(x - J / 2, y0, z), (x + J / 2, y0, z), (x + J / 2, y1, z), (x - J / 2, y1, z)], STONE_J, hint=(0, 0, 1))
            x += 3.0
    zb = 0.015                                           # the border: four mitred bands, no corner laid twice
    o, i = PLAZA, E
    for (a, b, c, d) in (((-o, -o), (o, -o), (i, -i), (-i, -i)), ((o, -o), (o, o), (i, i), (i, -i)),
                         ((o, o), (-o, o), (-i, i), (i, i)), ((-o, o), (-o, -o), (-i, -i), (-i, i))):
        mb.face([(a[0], a[1], zb), (b[0], b[1], zb), (c[0], c[1], zb), (d[0], d[1], zb)], STONE_D, hint=(0, 0, 1))
    n = 64                                               # the ring round the start grid
    for k in range(n):
        a0, a1 = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n
        r0, r1 = 7.6, 8.4
        mb.face([(r0 * math.cos(a0), 2.5 + r0 * math.sin(a0), 0.017), (r1 * math.cos(a0), 2.5 + r1 * math.sin(a0), 0.017),
                 (r1 * math.cos(a1), 2.5 + r1 * math.sin(a1), 0.017), (r0 * math.cos(a1), 2.5 + r0 * math.sin(a1), 0.017)], STONE_D, hint=(0, 0, 1))


def road_marks(mb, rnd):
    """Tyre marks where cars brake and turn, a donut on the park's lot, oil and cracks."""
    z = 0.021
    for i, path in enumerate(([(-34, -3), (-44, -1.5), (-55, 1.5), (-68, 2.5)],
                              [(4, 60), (3, 48), (1.5, 38), (-2, 31.2)],
                              [(-3, -31.2), (-1.5, -40), (2, -50), (3.5, -58)],
                              [(-50, -61), (-58, -66), (-64, -72), (-66, -86)])):
        D.skid_pair(mb, rnd, path, z + 0.0025 * i, TYRE)
    D.donut(mb, rnd, -78.0, -84.0, z + 0.011, 3.0, TYRE)
    for (x, y, r) in ((-48, 4.5, 0.7), (2.5, 44, 0.55), (-90, -2.5, 0.85), (-65, -95, 0.8), (-88, -68, 0.6), (-58, -78, 0.5)):
        D.oil_stain(mb, rnd, x, y, 0.026, r, OIL)
    for (x, y, l) in ((-75, -4.5, 3.0), (-110, 3.5, 2.5), (4.5, 95, 3.5), (-4, 120, 2.8), (-130, -1, 2.2), (-95, -88, 3.0), (-52, -102, 2.4), (5, -110, 3.2)):
        D.crack(mb, rnd, x, y, 0.029, l, CRACK)


def grass_marks(mb, rnd):
    """Worn ruts where everyone drives across the grass, and patches of darker and lighter grass."""
    for i, path in enumerate(([(-31, 18), (-45, 30), (-62, 45), (-80, 58), (-95, 69)],
                              [(-29.5, -29.5), (-38, -40), (-47, -50), (-52, -57)],
                              [(-8.2, -33), (-15, -45), (-24, -58), (-27, -68), (-22.5, -75)],
                              [(-31, -12), (-44, -16), (-60, -14)])):
        D.ruts(mb, rnd, path, 0.019 + 0.0025 * i, DIRT)

    def free(x, y, r):
        if abs(x) < PLAZA + r + 1 and abs(y) < PLAZA + r + 1:
            return False
        if abs(x) < 8 + r or abs(y) < 8 + r:              # the roads
            return False
        for (a, b, c, d) in ((-118, -62, 69, 101), (-128, -37, -128, -52), (-23, 23, -91, -59), (-200, 200, -200, -148), (-200, 200, 148, 200)):
            if a - r < x < b + r and c - r < y < d + r:
                return False
        return x < 26 - r and x > -148 + r
    placed = []
    tries = 0
    while len(placed) < 22 and tries < 4000:
        tries += 1
        x, y, r = rnd.uniform(-150, 26), rnd.uniform(-150, 150), rnd.uniform(3.0, 9.0)
        if not free(x, y, r) or any(math.hypot(x - px, y - py) < r + pr + 1.5 for px, py, pr in placed):
            continue
        placed.append((x, y, r))
        D.blob(mb, rnd, x, y, 0.011, r, GRASS_D if len(placed) % 3 else GRASS_L, n=16, rough=0.45)
    return len(placed)


def join_into(target_name, ob):
    target = bpy.data.objects[target_name]
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    target.select_set(True)
    bpy.context.view_layer.objects.active = target
    bpy.ops.object.join()


def main():
    bpy.ops.wm.open_mainfile(filepath=BLEND)
    sc = bpy.context.scene
    n = recolour_ground()
    print("LOBBY_DETAIL recoloured faces:", n)
    if sc.get(STAMP):
        print("LOBBY_DETAIL marks already laid; ground recolour only")
    else:
        rnd = random.Random(2026)
        paved = L.MB()
        paving(paved)
        road_marks(paved, rnd)
        grass = L.MB()
        blobs = grass_marks(grass, rnd)
        a = paved.build("_tmp_paved")
        b = grass.build("_tmp_grass")
        print("LOBBY_DETAIL paved tris", len(a.data.polygons), "grass tris", len(b.data.polygons), "patches", blobs)
        join_into("DECO_kart_startline", a)
        join_into("DECO_hills", b)
        sc[STAMP] = 1
    assert not L._P["new"], "palette untouched: %s" % L._P["new"]
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=BLEND, compress=False)
    print("LOBBY_DETAIL saved", BLEND)


main()
