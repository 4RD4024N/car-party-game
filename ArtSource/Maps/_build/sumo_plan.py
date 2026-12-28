"""Sumo plan checker and drawer:  python -X utf8 sumo_plan.py ../SumoPlans/<id>.json [more.json]  -> <id>.png beside it and a line of measures each."""

import sys, json, glob, os, math
import numpy as np
from PIL import Image, ImageDraw, ImageFont
S = 0.5; R = 75.0; N = int(2 * R / S)          # m per cell, half size, cells
HERE = os.path.dirname(os.path.abspath(__file__))
def pts(s):
    if 'poly' in s: return [tuple(p) for p in s['poly']]
    if 'circle' in s:
        x, z, r = s['circle']; return [(x + r*math.cos(a), z + r*math.sin(a)) for a in np.linspace(0, 2*math.pi, 72, endpoint=False)]
    if 'box' in s:                              # cx, cz, width(x), depth(z), yaw deg (clockwise from above, like Unity)
        x, z, w, d, yaw = (list(s['box']) + [0])[:5]; c, n = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
        return [(x + a*c + b*n, z - a*n + b*c) for a, b in ((-w/2,-d/2),(w/2,-d/2),(w/2,d/2),(-w/2,d/2))]
    if 'ring' in s: raise SystemExit("ring: use circle + holes")
    raise SystemExit(f"shape without poly/circle/box: {s}")
def ramp_pts(r):
    (ax, az), (bx, bz), w = r['a'], r['b'], r['width']
    d = math.hypot(bx-ax, bz-az); nx, nz = -(bz-az)/d*w/2, (bx-ax)/d*w/2
    return [(ax+nx, az+nz), (bx+nx, bz+nz), (bx-nx, bz-nz), (ax-nx, az-nz)]
def px(p): return [((x + R)/S, (R - z)/S) for x, z in p]
def mask(shapes):
    im = Image.new('1', (N, N)); d = ImageDraw.Draw(im)
    for s in shapes: d.polygon(px(pts(s)), fill=1)
    return np.array(im)
def erode(m, metres):
    n = int(round(metres/S)); o = m.copy()
    for _ in range(n):
        e = o.copy(); e[1:] &= o[:-1]; e[:-1] &= o[1:]; e[:,1:] &= o[:,:-1]; e[:,:-1] &= o[:,1:]
        if _ % 2: e[1:,1:] &= o[:-1,:-1]; e[:-1,:-1] &= o[1:,1:]; e[1:,:-1] &= o[:-1,1:]; e[:-1,1:] &= o[1:,:-1]
        o = e
    return o
def grow(m):
    e = m.copy(); e[1:] |= m[:-1]; e[:-1] |= m[1:]; e[:,1:] |= m[:,:-1]; e[:,:-1] |= m[:,1:]; return e
def dist(m, top=40):                             # metres to the nearest cell outside m
    out = np.zeros(m.shape); cur = m.copy(); i = 0
    while cur.any() and i < top/S: out[cur] += S; cur = erode(cur, S); i += 1
    return out
def pieces(m):
    left = m.copy(); n = 0; big = 0
    while left.any():
        i = np.argwhere(left)[0]; f = np.zeros_like(m); f[tuple(i)] = True
        while True:
            g = grow(f) & left
            if g.sum() == f.sum(): break
            f = g
        a = f.sum()*S*S
        if a > 30: n += 1
        big = max(big, a); left &= ~f
    return n, big
def height(p):
    h = np.full((N, N), np.nan)
    for f in p['floors']:
        m = mask([f])
        if f.get('holes'): m &= ~mask(f['holes'])
        h[m] = f.get('y', 0)
    zs, xs = np.mgrid[0:N, 0:N]; X = xs*S - R; Z = R - zs*S
    for r in p.get('ramps', []):
        (ax, az), (bx, bz) = r['a'], r['b']; L2 = (bx-ax)**2 + (bz-az)**2
        t = np.clip(((X-ax)*(bx-ax) + (Z-az)*(bz-az))/L2, 0, 1); m = mask([{'poly': ramp_pts(r)}])
        h[m] = (r['y0'] + (r['y1']-r['y0'])*t)[m]
    return h
def measure(p):
    h = height(p); floor = ~np.isnan(h); solid = mask(p.get('solids', [])) if p.get('solids') else np.zeros_like(floor)
    free = floor & ~solid; d = dist(floor); w = []
    ys, xs = np.nonzero(floor); ext = ((xs.max()-xs.min())*S, (ys.max()-ys.min())*S)
    edge = floor & ~erode(floor, S)
    n4, _ = pieces(erode(free, 2.5)); n7, _ = pieces(erode(free, 3.5))
    sp = p['spawns']
    if len(sp) != 8: w.append(f"{len(sp)} spawns, need 8")
    sd = []
    for i, (x, z, yaw) in enumerate(sp):
        c, r = int((x+R)/S), int((R-z)/S)
        if not free[r, c]: w.append(f"spawn {i+1} not on free floor"); sd.append(0); continue
        sd.append(d[r, c])
        fx, fz = math.sin(math.radians(yaw)), math.cos(math.radians(yaw))
        for k in range(4, 13, 2):
            cc, rr = int((x+fx*k+R)/S), int((R-z-fz*k)/S)
            if not free[rr, cc]: w.append(f"spawn {i+1} faces a drop or a solid {k} m ahead"); break
    gap = min((math.hypot(a[0]-b[0], a[1]-b[1]) for i, a in enumerate(sp) for b in sp[:i]), default=0)
    area = floor.sum()*S*S; high = np.nanmax(h) - np.nanmin(h)
    level0 = np.abs(np.nan_to_num(h, nan=99)) < 0.6
    # sudden-death ball: share of random straight lines, edge to edge through the middle part, that are level, unbroken and clear
    rng = np.random.default_rng(1); far = max(12, max(math.hypot(s[0], s[1]) for s in sp) + 4); ok = 0
    for _ in range(400):
        a = rng.uniform(0, 2*math.pi); o = rng.uniform(-.35, .35)*far; dx, dz = math.sin(a), math.cos(a); good = True
        for t in np.linspace(-far, far, 60)[1:-1]:
            x, z = dx*t + dz*o, dz*t - dx*o; c, r = int((x+R)/S), int((R-z)/S)
            if not (0 <= c < N and 0 <= r < N) or not level0[r, c] or solid[r, c]: good = False; break
        ok += good
    if area < 2600: w.append("floor under 2600 m2")
    if area > 5200: w.append("floor over 5200 m2")
    if max(ext) > 100: w.append("longer than 100 m")
    if min(sd) < 6: w.append(f"a spawn only {min(sd):.1f} m from a drop")
    if gap < 9: w.append(f"spawns {gap:.1f} m apart")
    if n4 > 1: w.append(f"{n4} separate pieces for a car (passage under 5 m)")
    if np.nanmin(h) < -1: w.append("floor lower than -1 m")
    for r in p.get('ramps', []):
        g = abs(r['y1']-r['y0'])/math.hypot(r['b'][0]-r['a'][0], r['b'][1]-r['a'][1])
        if g > .22: w.append(f"ramp grade {g*100:.0f}%")
    return dict(area=round(area), extent=[round(e) for e in ext], edge_m=round(edge.sum()*S*1.1), within6m_of_drop=round(float((d[floor] < 6).mean()), 2),
                deepest_from_edge=round(float(d.max()), 1), pieces_at_7m=n7, rise=round(float(high), 1), spawn_edge=[round(float(x), 1) for x in sd],
                spawn_gap=round(gap, 1), ball_lines=round(ok/400, 2), warnings=w), floor
def draw(p, path):
    K = 9; W = int(2*R*K); im = Image.new('RGB', (W, W + 170), '#22262b'); d = ImageDraw.Draw(im)
    P = lambda q: [((x+R)*K, (R-z)*K) for x, z in q]
    tint = lambda c, y: tuple(int(max(0, min(255, int(c[i:i+2], 16)*(1 + .09*y)))) for i in (1, 3, 5))
    try: F = ImageFont.truetype('arial.ttf', 26); G = ImageFont.truetype('arial.ttf', 20)
    except OSError: F = G = None
    for f in sorted(p['floors'], key=lambda f: f.get('y', 0)):
        layer = Image.new('L', (W, W + 170)); l = ImageDraw.Draw(layer); l.polygon(P(pts(f)), fill=255)
        for h in f.get('holes', []): l.polygon(P(pts(h)), fill=0)
        im.paste(tint(f.get('color', '#8a8a86'), f.get('y', 0)), (0, 0), layer)
        for q in [f] + f.get('holes', []): o = P(pts(q)); d.line(o + [o[0]], fill='#f2f2ee', width=4)
    for r in p.get('ramps', []):
        o = P(ramp_pts(r)); d.polygon(o, fill=tint(r.get('color', '#b0a890'), max(r['y0'], r['y1'])/2), outline='#ffffff')
        lo, hi = (r['a'], r['b']) if r['y0'] < r['y1'] else (r['b'], r['a']); a, b = P([lo, hi]); d.line([a, b], fill='#222222', width=4); d.ellipse([b[0]-7, b[1]-7, b[0]+7, b[1]+7], fill='#222222')
    for s in p.get('patches', []): d.polygon(P(pts(s)), fill=s.get('color', '#777777'))
    for s in p.get('solids', []): d.polygon(P(pts(s)), fill=s.get('color', '#4a4038'), outline='#111111')
    for s in p.get('rails', []): d.line(P(s['path']), fill='#ffd23c', width=9)
    for s in p.get('movers', []): o = P(pts(s)); d.line(o + [o[0]], fill='#ff4030', width=6)
    for i, (x, z, yaw) in enumerate(p['spawns']):
        car = P(pts({'box': [x, z, 1.9, 4.5, yaw]})); d.polygon(car, fill='#2f7de0', outline='#ffffff')
        fx, fz = math.sin(math.radians(yaw)), math.cos(math.radians(yaw)); a, b = P([(x+fx*2.4, z+fz*2.4), (x+fx*7, z+fz*7)]); d.line([a, b], fill='#9ec7ff', width=4); d.text((car[1][0]+8, car[1][1]), str(i+1), fill='#ffffff', font=G)
    for f in p['floors']:
        q = pts(f); c = P([(sum(a for a, _ in q)/len(q), sum(b for _, b in q)/len(q))])[0]
        if f.get('y', 0): d.text(c, f"{f['y']:+.1f} m", fill='#ffffff', font=F)
    d.line([(30, W-30), (30+20*K, W-30)], fill='#ffffff', width=5); d.text((36, W-64), '20 m', fill='#ffffff', font=G)
    m, _ = measure(p)
    d.text((20, W+8), f"{p['id']}  {p.get('name_tr','')}", fill='#ffffff', font=F)
    d.text((20, W+44), f"{m['area']} m2  {m['extent'][0]}x{m['extent'][1]} m  drop within 6 m: {m['within6m_of_drop']}  rise {m['rise']} m  ball lines {m['ball_lines']}", fill='#cfd6dc', font=G)
    d.text((20, W+74), '; '.join(m['warnings'])[:150] or 'no warnings', fill='#ff9a6a' if m['warnings'] else '#8fd98f', font=G)
    for i, c in enumerate(p.get('palette', [])): d.rectangle([20+i*150, W+110, 160+i*150, W+158], fill=c)
    im.save(path); return m
if __name__ == '__main__':
    if sys.argv[1:] == ['--similar']:
        ms = {}
        for f in sorted(glob.glob(HERE + '/plans/*.json')):
            _, ms[os.path.basename(f)[:-5]] = measure(json.load(open(f, encoding='utf8')))
        names = list(ms)
        out = []
        for i, a in enumerate(names):
            for b in names[:i]:
                best = max((np.logical_and(ms[a], np.rot90(ms[b], k)).sum()/np.logical_or(ms[a], np.rot90(ms[b], k)).sum()) for k in range(4)); out.append((best, a, b))
        for s, a, b in sorted(out, reverse=True)[:20]: print(f"{s:.2f} {a} ~ {b}")
    else:
        for f in sys.argv[1:]:
            p = json.load(open(f, encoding='utf8')); print(p['id'], json.dumps(draw(p, f[:-5] + '.png'), ensure_ascii=False))
