# Z-fighting fix for the two sets of environment meshes that do not come from an FBX:
#   Assets/_Game/Art/Parking/Meshes + Decals  (MallParking_144, source ArtSource/Parking/UnityExport/*.json)
#   Assets/_Game/Art/Workshop/Meshes          (WarmWorkshop modules, source ArtSource/Workshop/UnityExport/*.json)
#
# Runs without Unity or Blender (python + numpy): the text Mesh assets are read, the fix is applied to their vertex and
# index buffers, and the same edit is written to the JSON the importers build from, so re-importing keeps it.
#
# usage: python zfix_unity_meshes.py parking|workshop [--dry]
#
# Method: same as ArtSource/ZFix3/_build/zscan_fbx.py (2 mm plane tolerance, 0.2 cm^2 min overlap). For every pair:
#   hidden - a triangle completely covered by faces of the same material, same facing, in the same plane is deleted
#            (never from a Collision_* mesh, those are the MeshColliders).
#   island - otherwise the smaller loose piece moves along its own normal so it sits EPS clear of the other plane.
#   face   - a piece too big to move (a whole wall run): only that triangle's own corners move, neighbours tilt by mm.
# Repeats until nothing is left. Parking materials are two-sided (_Cull Off), so there opposite-facing pairs of different
# materials count too. Workshop opaque materials are culled, so only same-facing pairs count there.
import sys, os, re, json, time, types
from collections import defaultdict
import numpy as np

BASE = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", ".."))
SCANNER = os.path.join(BASE, "ArtSource", "ZFix3", "_build", "zscan_fbx.py")
EPS = 0.004
ISLAND_MAX_FACES = 200
ISLAND_MAX_SIZE = 10.0
ROUNDS = 40

def load_scanner():
    sys.modules.setdefault("bpy", types.ModuleType("bpy"))
    src = open(SCANNER, encoding="utf-8").read()
    src = src[:src.rfind("main()")]
    ns = {}
    exec(compile(src, SCANNER, "exec"), ns)
    return ns
Z = load_scanner()

def key(p):
    return (round(float(p[0]) * 2e4), round(float(p[1]) * 2e4), round(float(p[2]) * 2e4))

class MeshAsset:
    """A Unity text Mesh asset with one submesh; only positions and indices are touched."""
    def __init__(self, path):
        self.path = path
        self.raw = open(path, "rb").read()
        self.vcount = int(re.search(rb"m_VertexCount: (\d+)", self.raw).group(1))
        self.fmt = int(re.search(rb"m_IndexFormat: (\d)", self.raw).group(1))
        self.nsub = len(re.findall(rb"firstByte:", self.raw))
        if self.nsub != 1:
            raise RuntimeError(path + ": expected one submesh")
        ib = re.search(rb"m_IndexBuffer: ([0-9a-f]*)", self.raw)
        vb = re.search(rb"_typelessdata: ([0-9a-f]*)", self.raw)
        self.idx = np.frombuffer(bytes.fromhex(ib.group(1).decode()), dtype="<u2" if self.fmt == 0 else "<u4").copy()
        self.vb = np.frombuffer(bytes.fromhex(vb.group(1).decode()), dtype=np.uint8).copy()
        self.stride = len(self.vb) // self.vcount if self.vcount else 0
        ch0 = re.search(rb"m_Channels:\s*- stream: (\d+)\s*offset: (\d+)\s*format: (\d+)\s*dimension: (\d+)", self.raw)
        if tuple(int(x) for x in ch0.groups()) != (0, 0, 0, 3):
            raise RuntimeError(path + ": positions are not float3 at offset 0")
        st = np.ndarray((self.vcount, 3), dtype="<f4", buffer=self.vb.tobytes(), strides=(self.stride, 4))
        self.pos = np.array(st, dtype=np.float64)

    def tris(self):
        return self.idx.reshape(-1, 3).astype(np.int64)

    def save(self, moves, deleted):
        """moves: {key(old position): new position}; deleted: multiset of sorted corner keys."""
        vb = self.vb.tobytes()
        buf = np.frombuffer(bytearray(vb), dtype=np.uint8)
        changed = 0
        for i in range(self.vcount):
            k = key(self.pos[i])
            if k in moves:
                buf[i * self.stride:i * self.stride + 12] = np.frombuffer(np.array(moves[k], dtype="<f4").tobytes(), dtype=np.uint8)
                changed += 1
        T = self.tris()
        keep = []
        left = dict(deleted)
        for t in T:
            kk = tuple(sorted(key(self.pos[i]) for i in t))
            if left.get(kk, 0) > 0:
                left[kk] -= 1
                continue
            keep.append(t)
        idx = np.array(keep, dtype=self.idx.dtype).reshape(-1) if keep else np.empty(0, dtype=self.idx.dtype)
        raw = self.raw
        raw = re.sub(rb"_typelessdata: [0-9a-f]*", b"_typelessdata: " + buf.tobytes().hex().encode(), raw, count=1)
        raw = re.sub(rb"m_IndexBuffer: [0-9a-f]*", b"m_IndexBuffer: " + idx.tobytes().hex().encode(), raw, count=1)
        raw = re.sub(rb"indexCount: \d+", b"indexCount: %d" % len(idx), raw, count=1)
        P = np.ndarray((self.vcount, 3), dtype="<f4", buffer=buf.tobytes(), strides=(self.stride, 4)).astype(np.float64)
        if len(P):
            c, e = (P.min(0) + P.max(0)) / 2, (P.max(0) - P.min(0)) / 2
            aabb = lambda m: b"m_Center: {x: %.7g, y: %.7g, z: %.7g}" % tuple(c) + m.group(1) + b"m_Extent: {x: %.7g, y: %.7g, z: %.7g}" % tuple(e)
            raw = re.sub(rb"m_Center: \{[^}]*\}(\s*)m_Extent: \{[^}]*\}", aabb, raw)
        open(self.path, "wb").write(raw)
        return changed, len(T) - len(keep)

class Unit:
    def __init__(self, name, asset, material, deletable, invisible=False):
        self.name, self.asset, self.material, self.deletable = name, asset, material, deletable
        self.V = asset.pos.copy(); self.V0 = asset.pos.copy()
        self.T = asset.tris(); self.alive = np.ones(len(self.T), dtype=bool)
        self.K = [key(p) for p in self.V]
        groups = defaultdict(list)
        for i, k in enumerate(self.K):
            groups[k].append(i)
        self.weld = groups
        # islands over welded positions
        par = {k: k for k in groups}
        def find(a):
            while par[a] != a:
                par[a] = par[par[a]]; a = par[a]
            return a
        for t in self.T:
            a = find(self.K[t[0]])
            for i in t[1:]:
                b = find(self.K[i])
                if a != b:
                    par[b] = a
        self.island = {k: find(k) for k in groups}
        self.isl_faces = defaultdict(int)
        for t in self.T:
            self.isl_faces[self.island[self.K[t[0]]]] += 1
        members = defaultdict(list)
        for k in groups:
            members[self.island[k]].append(k)
        self.isl_keys = members

    def move_keys(self, keys, delta):
        for k in keys:
            for i in self.weld[k]:
                self.V[i] += delta

    def isl_size(self, isl):
        pts = np.array([self.V[self.weld[k][0]] for k in self.isl_keys[isl]])
        return float((pts.max(0) - pts.min(0)).max())

def find_pairs(units_inst, want_opp):
    """units_inst: list of (unit, x offset, instance id). Returns list of (ua, ti, ia, ub, tj, ib, area, same_facing)."""
    Vs, Ts, UI, TI = [], [], [], []
    off = 0
    for n, (u, dx, inst) in enumerate(units_inst):
        live = np.nonzero(u.alive)[0]
        if len(live) == 0:
            continue
        W = u.V + np.array([dx, 0, 0])
        Vs.append(W); Ts.append(u.T[live] + off)
        UI.append(np.full(len(live), n)); TI.append(live)
        off += len(W)
    if not Vs:
        return []
    V = np.vstack(Vs); T = np.vstack(Ts); UI = np.concatenate(UI); TI = np.concatenate(TI)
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
    db = np.floor(D / Z["PLANE_TOL"]).astype(np.int64)
    vkey = np.round(V * 1e4).astype(np.int64)
    _, vid = np.unique(vkey, axis=0, return_inverse=True)
    TV = vid.reshape(-1)[T]
    buckets = {}
    idx = np.nonzero(ok)[0]
    for i, a, b, c, d in zip(idx.tolist(), qn[idx, 0].tolist(), qn[idx, 1].tolist(), qn[idx, 2].tolist(), db[idx].tolist()):
        buckets.setdefault((a, b, c, d), []).append(i)
    keep = {0: (1, 2), 1: (0, 2), 2: (0, 1)}
    out = []
    for (a, b, c, d), L in buckets.items():
        nb = buckets.get((a, b, c, d + 1), [])
        groups = [(L, L, True)]
        if nb:
            groups.append((L, nb, False))
        for GA, GB, same in groups:
            ia = np.array(GA); ib = np.array(GB)
            if len(ia) * len(ib) <= 1 and same:
                continue
            dax = int(dom[ia[0]]); k0, k1 = keep[dax]
            def bbox(ii):
                xs = np.stack([P0[ii, k0], P1[ii, k0], P2[ii, k0]], 1); ys = np.stack([P0[ii, k1], P1[ii, k1], P2[ii, k1]], 1)
                return xs.min(1), xs.max(1), ys.min(1), ys.max(1)
            ax0, ax1, ay0, ay1 = bbox(ia); bx0, bx1, by0, by1 = bbox(ib)
            order = np.argsort(bx0); sbx0 = bx0[order]
            for p in range(len(ia)):
                hi = np.searchsorted(sbx0, ax1[p], side="right")
                cand = order[:hi]
                if len(cand) == 0:
                    continue
                cand = cand[(bx1[cand] > ax0[p]) & (by0[cand] < ay1[p]) & (by1[cand] > ay0[p])]
                if same:
                    cand = cand[ib[cand] > ia[p]]
                i = int(ia[p])
                for j in ib[cand].tolist():
                    dot = float(N[i] @ N[j])
                    if abs(dot) < Z["DOT_MIN"]:
                        continue
                    if not want_opp and dot < 0:
                        continue
                    if max(abs(float(N[i] @ (Q - P0[i]))) for Q in (P0[j], P1[j], P2[j])) > Z["PLANE_TOL"]:
                        continue
                    if len(set(TV[i].tolist()) & set(TV[j].tolist())) >= 2:
                        continue
                    ta = [(P0[i][k0], P0[i][k1]), (P1[i][k0], P1[i][k1]), (P2[i][k0], P2[i][k1])]
                    tb = [(P0[j][k0], P0[j][k1]), (P1[j][k0], P1[j][k1]), (P2[j][k0], P2[j][k1])]
                    ar = Z["overlap2d"](ta, tb) / max(abs(C[i][dax]), 1e-6)
                    if ar < Z["MIN_AREA"]:
                        continue
                    out.append((int(UI[i]), int(TI[i]), int(UI[j]), int(TI[j]), ar, dot > 0))
    return out

def tri_geom(u, t):
    a, b, c = u.V[u.T[t]]
    n = np.cross(b - a, c - a)
    l = np.linalg.norm(n)
    return a, (n / l if l > 1e-12 else n), l / 2

def fix_round(insts, want_opp, log):
    pairs = find_pairs(insts, want_opp)
    if want_opp:
        pairs = [p for p in pairs if p[5] or insts[p[0]][0].material != insts[p[2]][0].material]
    if not pairs:
        return 0, 0, 0
    # hidden: covered by the same material, same facing, same instance
    cover = defaultdict(float); partners = defaultdict(list)
    for ua, ti, ub, tj, ar, same in pairs:
        A, B = insts[ua], insts[ub]
        if not same or A[0].material != B[0].material or A[2] != B[2]:
            continue
        partners[(ua, ti)].append(((ub, tj), ar)); partners[(ub, tj)].append(((ua, ti), ar))
    todo = sorted(partners, key=lambda q: tri_geom(insts[q[0]][0], q[1])[2])
    gone = set(); deleted = 0
    for q in todo:
        u = insts[q[0]][0]
        if not u.deletable or (q[0], q[1]) in gone:
            continue
        area = tri_geom(u, q[1])[2]
        cov = sum(ar for r, ar in partners[q] if r not in gone)
        if area > 0 and cov >= 0.985 * area:
            gone.add(q); u.alive[q[1]] = False; deleted += 1
    # moves
    moved_isl = set(); moved = 0; stuck = 0
    for ua, ti, ub, tj, ar, same in sorted(pairs, key=lambda r: -r[4]):
        if (ua, ti) in gone or (ub, tj) in gone:
            continue
        UA, UB = insts[ua][0], insts[ub][0]
        if UA is UB and ti == tj:
            stuck += 1  # a slice overlapping its own next copy: moving cannot separate this
            continue
        ca = UA.island[UA.K[UA.T[ti][0]]]; cb = UB.island[UB.K[UB.T[tj][0]]]
        def small(u, c):
            return u.isl_faces[c] <= ISLAND_MAX_FACES and u.isl_size(c) <= ISLAND_MAX_SIZE
        def cost(u, t, c):
            return (0 if small(u, c) else 1, 1 if u.name.startswith("Collision") else 0, u.isl_faces[c] if small(u, c) else tri_geom(u, t)[2])
        def tag(u, t, c):
            return (id(u), "i", c) if small(u, c) else (id(u), "t", int(t))
        if tag(UA, ti, ca) in moved_isl or tag(UB, tj, cb) in moved_isl:
            continue
        if cost(UA, ti, ca) <= cost(UB, tj, cb):
            M, tm, cm, im, O, to, io = UA, ti, ca, ua, UB, tj, ub
        else:
            M, tm, cm, im, O, to, io = UB, tj, cb, ub, UA, ti, ua
        pm, nm, _ = tri_geom(M, tm); po, _, _ = tri_geom(O, to)
        wm = pm + np.array([insts[im][1], 0, 0]); wo = po + np.array([insts[io][1], 0, 0])
        delta = (EPS - float(nm @ (wm - wo))) * nm
        if small(M, cm):
            M.move_keys(M.isl_keys[cm], delta)
        else:
            other = {O.K[i] for i in O.T[to]} if M is O else set()
            M.move_keys({M.K[i] for i in M.T[tm] if M.K[i] not in other}, delta)
        moved_isl.add(tag(M, tm, cm)); moved += 1
    return len(pairs), deleted, moved

def verify(insts):
    """The real scanner over the assembled meshes."""
    def collect():
        V, T, OID, PID, MAT, UV, names, mats = [], [], [], [], [], [], [], []
        off = 0
        for n, (u, dx, inst) in enumerate(insts):
            live = np.nonzero(u.alive)[0]
            if not len(live):
                continue
            V.append(u.V + np.array([dx, 0, 0])); T.append(u.T[live] + off)
            OID.append(np.full(len(live), len(names), dtype=np.int64)); PID.append(live); MAT.append(np.zeros(len(live), dtype=np.int64))
            UV.append(np.full((len(live), 2), -1.0)); names.append(u.name + "#" + str(n)); mats.append([u.material])
            off += len(u.V)
        return np.vstack(V), np.vstack(T), np.concatenate(OID), np.concatenate(PID), np.concatenate(MAT), np.vstack(UV), names, mats
    Z["collect"] = collect
    return Z["scan"]()

def run(sets, want_opp):
    total_del = total_mov = 0
    for label, insts in sets:
        for r in range(ROUNDS):
            t0 = time.time()
            n, d, m = fix_round(insts, want_opp, print)
            total_del += d; total_mov += m
            print(f"{label} round {r}: pairs {n} deleted {d} moved {m} ({time.time() - t0:.0f}s)", flush=True)
            if n == 0 or (d == 0 and m == 0):
                break
    return total_del, total_mov

def write_json(path, units_by_material, deleted_by_material, submeshes):
    d = json.load(open(path, encoding="utf-8"))
    verts = d["vertices"]
    if submeshes:
        extra = {k: d[k] for k in ("normals", "uv", "colors") if k in d}
        width = {"normals": 3, "uv": 2, "colors": 4}
        for part in d["submeshes"]:
            moves = units_by_material.get(part["material"]); dele = dict(deleted_by_material.get(part["material"], {}))
            if moves is None:
                continue
            tri = part["triangles"]; new = []; cache = {}
            for t in range(0, len(tri), 3):
                c = tri[t:t + 3]
                ks = [key(verts[i * 3:i * 3 + 3]) for i in c]
                kk = tuple(sorted(ks))
                if dele.get(kk, 0) > 0:
                    dele[kk] -= 1
                    continue
                for i, k in zip(c, ks):
                    if k in moves:
                        if i not in cache:
                            cache[i] = len(verts) // 3
                            verts.extend(float(x) for x in moves[k])
                            for nm, arr in extra.items():
                                w = width[nm]
                                arr.extend(arr[i * w:i * w + w])
                        new.append(cache[i])
                    else:
                        new.append(i)
            part["triangles"] = new
    else:
        moves = units_by_material; dele = dict(deleted_by_material)
        tri = d["triangles"]; new = []
        old = [key(verts[i:i + 3]) for i in range(0, len(verts), 3)]
        for t in range(0, len(tri), 3):
            c = tri[t:t + 3]
            kk = tuple(sorted(old[i] for i in c))
            if dele.get(kk, 0) > 0:
                dele[kk] -= 1
                continue
            new.extend(c)
        d["triangles"] = new
        for i, k in enumerate(old):
            if k in moves:
                verts[i * 3:i * 3 + 3] = [float(x) for x in moves[k]]
    json.dump(d, open(path, "w", encoding="utf-8"), separators=(",", ":"))

def edits(u):
    moves = {}
    for i, k in enumerate(u.K):
        if np.abs(u.V[i] - u.V0[i]).max() > 1e-7:
            moves[k] = u.V[i].copy()
    dele = defaultdict(int)
    for t in np.nonzero(~u.alive)[0]:
        dele[tuple(sorted(u.K[i] for i in u.T[t]))] += 1
    return moves, dict(dele)

def parking(dry):
    src = os.path.join(BASE, "ArtSource", "Parking", "UnityExport")
    art = os.path.join(BASE, "Assets", "_Game", "Art", "Parking")
    man = json.load(open(os.path.join(src, "manifest.json"), encoding="utf-8"))
    units = []
    for g in man["groups"]:
        name = g["name"]
        info = json.load(open(os.path.join(src, name + ".json"), encoding="utf-8"))
        path = os.path.join(art, "Meshes", name + ".asset")
        alt = os.path.join(art, "Decals", name + "_WithoutFloor.asset")
        rendered = alt if os.path.exists(alt) else path
        u = Unit(name, MeshAsset(rendered), info["material"], not g["collision"] and g["bayId"] < 0 and not name.startswith("Indicator"))
        u.full = path if rendered != path else None
        units.append(u)
    insts = [(u, 0.0, 0) for u in units]
    print("parking units", len(units), "tris", sum(len(u.T) for u in units), flush=True)
    d, m = run([("parking", insts)], True)
    res = verify(insts)
    print("VERIFY same", res["same_pairs"], res["same_area_m2"], "opp", res["opp_pairs"], res["opp_area_m2"], "deleted", d, "moved", m)
    for g in res["same"][:12]:
        print("  left", g["objA"], g["objB"], g["polygon_pairs"], g["area_m2"], g["examples"][0]["at"] if "at" in g["examples"][0] else "")
    if dry:
        return
    for u in units:
        mv, de = edits(u)
        if not mv and not de:
            continue
        u.asset.save(mv, de)
        if u.full:
            MeshAsset(u.full).save(mv, de)
        write_json(os.path.join(src, u.name + ".json"), mv, de, False)
    print("written")

def workshop(dry):
    src = os.path.join(BASE, "ArtSource", "Workshop", "UnityExport")
    art = os.path.join(BASE, "Assets", "_Game", "Art", "Workshop", "Meshes")
    man = json.load(open(os.path.join(src, "manifest.json"), encoding="utf-8"))
    safe = lambda s: "".join(c if c.isalnum() or c in "_-" else "_" for c in s)
    mods = {}
    for mod in man["modules"]:
        if mod.get("shadowOnly"):
            continue
        data = json.load(open(os.path.join(src, mod["name"] + ".json"), encoding="utf-8"))
        us = []
        for part in data["submeshes"]:
            p = os.path.join(art, safe(mod["name"] + "_" + part["material"]) + ".asset")
            u = Unit(mod["name"] + "/" + part["material"], MeshAsset(p), part["material"], True)
            u.module = mod["name"]; u.submat = part["material"]
            us.append(u)
        mods[mod["name"]] = us
    print("workshop modules", len(mods), "tris", sum(len(u.T) for us in mods.values() for u in us), flush=True)
    sets = [("self " + n, [(u, 0.0, 0) for u in us]) for n, us in mods.items()]
    def hall(c):
        w = man["bayWidth"]; e = man["endWidth"]; L = []; inst = 0
        def add(name, x):
            nonlocal inst
            inst += 1
            L.extend((u, x, inst) for u in mods[name])
        for i in range(c):
            x = (i - (c - 1) * .5) * w
            add(f"Structure_{i % 4 + 1:02d}", x); add("Conduit", x); add(f"Station_{i % 4 + 1:02d}", x)
        for j in range(c + 1):
            add("BoundaryRear", (j - c * .5) * w)
        for j in (0, c):
            add("BoundaryFront", (j - c * .5) * w)
        add("Office_End", -(c * w + e) * .5); add("Storage_End", (c * w + e) * .5)
        return L
    d1, m1 = run(sets, False)
    d2, m2 = 0, 0
    # the hall layouts: 5 to 8 bays cover every neighbour pair of the four slice variants and the two ends
    for again in range(3):
        hs = [(f"hall{c}", hall(c)) for c in (8, 7, 6, 5)]
        dd, mm = run(hs, False)
        d2 += dd; m2 += mm
        if dd == 0 and mm == 0:
            break
    left = {c: verify(hall(c)) for c in (8, 7, 6, 5)}
    print("VERIFY", {c: (r["same_pairs"], r["same_area_m2"]) for c, r in left.items()}, "deleted", d1 + d2, "moved", m1 + m2)
    for g in left[8]["same"][:12]:
        print("  left", g["objA"], g["objB"], g["polygon_pairs"], g["area_m2"])
    if dry:
        return
    for name, us in mods.items():
        mv, de = {}, {}
        for u in us:
            a, b = edits(u)
            if a or b:
                u.asset.save(a, b)
            mv[u.submat] = a; de[u.submat] = b
        if any(mv.values()) or any(de.values()):
            write_json(os.path.join(src, name + ".json"), mv, de, True)
    print("written")

if __name__ == "__main__":
    what = sys.argv[1]; dry = "--dry" in sys.argv
    (parking if what == "parking" else workshop)(dry)
