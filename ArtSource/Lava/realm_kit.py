"""What the generated lava maps' models share; run by lava.py with its names, before ice.py, cave.py and city.py."""


def tinted(p, vs, fs, colour, heat=lambda i: 0, angle=1):
    """rock whose shades are its own: colour(middle of a face, its normal)"""
    ob = rock(p, vs, fs, heat, 1, 1, angle); layer = ob.data.color_attributes["Shade"]
    for q in ob.data.polygons:
        c = colour(V(q.center), V(q.normal))
        for l in q.loop_indices: layer.data[l].color = (c.x, c.y, c.z, layer.data[l].color[3])
    return ob


def shaft(vs, fs, foot, way, long, wide, sides, tip, r, turn=None, taper=.9):
    """one straight-sided shaft from foot along way, `tip` of its length the point (0: a slanting break)"""
    way = V(way).normalized(); x = way.orthogonal().normalized(); y = way.cross(x); turn = r.uniform(0, 6) if turn is None else turn; first = len(vs); slope = V((r.uniform(-.5, .5), r.uniform(-.5, .5), 0))
    for k, (at, w) in enumerate(((0, 1), (long * (1 - tip), taper))):
        for i in range(sides):
            a = turn + 2 * math.pi * i / sides; w_ = wide * w * r.uniform(.9, 1.08); c, s = math.cos(a) * w_, math.sin(a) * w_
            vs.append(V(foot) + x * c + y * s + way * (at + (c * slope.x + s * slope.y if k and not tip else 0)))
    for i in range(sides): j = (i + 1) % sides; fs.append((first + i, first + j, first + sides + j, first + sides + i))
    if tip:
        vs.append(V(foot) + way * long + x * wide * r.uniform(-.25, .25) + y * wide * r.uniform(-.25, .25))
        for i in range(sides): fs.append((first + sides + i, first + sides + (i + 1) % sides, first + 2 * sides))
    else: fs.append(tuple(first + sides + i for i in range(sides)))


def panes(p, some, r):
    """windows for CarParty/Lava Window: (middle, along, out, half across, half up, 0 dark .5 lit 1 on fire). The second UV map: metres from the middle; colour: which one, and what is in it"""
    if not some: return
    me = bpy.data.meshes.new(p.name); vs = []; corners = ((-1, -1), (1, -1), (1, 1), (-1, 1))
    for o, u, n, a, b, kind in some: vs += [tuple(o + u * a * x + UP * b * z) for x, z in corners]
    me.from_pydata(vs, [], [tuple(range(i * 4, i * 4 + 4)) for i in range(len(some))]); me.materials.append(kit.mat("Window"))
    me.uv_layers.new(name="Plain"); layer = me.uv_layers.new(name="Run"); shade = me.color_attributes.new("Shade", "FLOAT_COLOR", "CORNER"); me.color_attributes.active_color = shade
    for i, (o, u, n, a, b, kind) in enumerate(some):
        own = (r.random(), r.random(), kind, 1)
        for l in me.polygons[i].loop_indices: x, z = corners[me.loops[l].vertex_index % 4]; layer.data[l].uv = (x * a, z * b); shade.data[l].color = own
    bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table(); bm.normal_update()
    for i, q in enumerate(some):
        if bm.faces[i].normal.dot(q[2]) < 0: bm.faces[i].normal_flip()
    bm.to_mesh(me); bm.free(); ob = bpy.data.objects.new(p.name, me); bpy.context.collection.objects.link(ob); p.obs.append(ob)


def solid(p, vs, fs, paint, angle=1):
    """the same in a plain paint"""
    me = bpy.data.meshes.new(p.name); me.from_pydata([tuple(v) for v in vs], [], fs); bm = bmesh.new(); bm.from_mesh(me); return p.take(bm, paint, angle=angle)


def massif(foot, wide, tall, sides, rows, seed):
    """a mountain of sharp ridges"""
    vs = []; arms = 4 + seed % 3
    for k in range(rows):
        v = k / rows
        for s in range(sides):
            a = 2 * math.pi * s / sides; way = V((math.sin(a), math.cos(a), 0)); ridge = abs(math.sin(a * arms / 2 + seed + 1.3 * noise.noise(way * 1.5 + V((seed, 0, v))))) ** .8
            r = (1 - v) ** 1.15 * (.62 + .5 * ridge) + .13 * (1 - v) * noise.noise(way * 5 + V((0, seed, v * 5)))
            vs.append(V(foot) + way * r * wide + UP * tall * (v + .05 * noise.noise(way * 6 + V((seed, v * 6, 0))) * min(1, v * 4)))
    vs.append(V(foot) + UP * tall * 1.02)
    fs = [t for k in range(rows - 1) for s in range(sides) for t in ((k * sides + s, k * sides + (s + 1) % sides, (k + 1) * sides + (s + 1) % sides), (k * sides + s, (k + 1) * sides + (s + 1) % sides, (k + 1) * sides + s))]
    fs += [((rows - 1) * sides + s, (rows - 1) * sides + (s + 1) % sides, rows * sides) for s in range(sides)]
    return vs, fs
