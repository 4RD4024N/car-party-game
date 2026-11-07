# fbxraw.py - lossless binary FBX read/write (Blender-written files).
# Reads every node with its properties kept as raw bytes, so a file can be written back
# byte-identical except for the arrays that were replaced (e.g. Geometry Vertices).
# Writing reuses Blender's own io_scene_fbx.encode_bin (same block/footer rules as the exporter).
import struct, zlib, sys, os
import numpy as np

_BLENDER_FBX = r"D:\Steam\steamapps\common\Blender\5.2\scripts\addons_core"
if _BLENDER_FBX not in sys.path:
    sys.path.append(_BLENDER_FBX)
from io_scene_fbx import encode_bin as E

_ARR = {ord("f"): 4, ord("d"): 8, ord("l"): 8, ord("i"): 4, ord("b"): 1}
_FIX = {ord("Y"): 2, ord("C"): 1, ord("I"): 4, ord("F"): 4, ord("D"): 8, ord("L"): 8}

def read(fn):
    data = open(fn, "rb").read()
    assert data[:23] == b"Kaydara FBX Binary\x20\x20\x00\x1a\x00"[:23]
    version = struct.unpack_from("<I", data, 23)[0]
    big = version >= 7500
    fmt, msz = ("<3Q", 24) if big else ("<3I", 12)
    pos = 27

    def node(pos):
        end, nprops, plen = struct.unpack_from(fmt, data, pos); pos += msz
        nlen = data[pos]; pos += 1
        if end == 0:
            return None, pos + nlen
        el = E.FBXElem(data[pos:pos + nlen]); pos += nlen
        for _ in range(nprops):
            t = data[pos]; pos += 1
            if t in _FIX:
                n = _FIX[t]
            elif t in _ARR:
                ln, enc, cl = struct.unpack_from("<3I", data, pos); n = 12 + cl
            elif t in (ord("S"), ord("R")):
                n = 4 + struct.unpack_from("<I", data, pos)[0]
            else:
                raise ValueError("prop type %r at %d" % (chr(t), pos))
            el.props_type.append(t); el.props.append(data[pos:pos + n]); pos += n
        while pos < end:
            ch, pos = node(pos)
            if ch is None:
                break
            el.elems.append(ch)
        assert pos == end, (el.id, pos, end)
        return el, pos

    root = E.FBXElem(b"")
    while True:
        ch, pos = node(pos)
        if ch is None:
            break
        root.elems.append(ch)
    return version, root

def write(fn, version, root):
    E.write(fn, root, version)

def get_array(el, k=0):
    raw = el.props[k]; t = el.props_type[k]
    ln, enc, cl = struct.unpack_from("<3I", raw, 0)
    body = raw[12:12 + cl]
    if enc == 1:
        body = zlib.decompress(body)
    dt = {ord("d"): "<f8", ord("f"): "<f4", ord("l"): "<i8", ord("i"): "<i4", ord("b"): "u1"}[t]
    return np.frombuffer(body, dtype=dt).copy()

def set_f64_array(el, arr, k=0):
    assert el.props_type[k] == ord("d")
    body = np.ascontiguousarray(arr, dtype="<f8").tobytes()
    if len(body) <= 128:
        el.props[k] = struct.pack("<3I", arr.size, 0, len(body)) + body
    else:
        c = zlib.compress(body, 1)
        el.props[k] = struct.pack("<3I", arr.size, 1, len(c)) + c

def child(el, name):
    for c in el.elems:
        if c.id == name:
            return c
    return None

def geometries(root):
    """{geometry name (str, without the ::Geometry class suffix): (Vertices elem)}"""
    out = {}
    objs = child(root, b"Objects")
    for g in objs.elems:
        if g.id != b"Geometry":
            continue
        nm = g.props[1][4:].split(b"\x00\x01")[0].decode("utf-8")
        v = child(g, b"Vertices")
        if v is not None:
            assert nm not in out, "duplicate geometry name " + nm
            out[nm] = v
    return out

if __name__ == "__main__":
    # self test: round trip must be byte identical
    for fn in (sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]):
        v, r = read(fn)
        tmp = fn + ".rt"
        write(tmp, v, r)
        same = open(tmp, "rb").read() == open(fn, "rb").read()
        os.remove(tmp)
        print("ROUNDTRIP", os.path.basename(fn), v, "identical" if same else "DIFFERENT")
