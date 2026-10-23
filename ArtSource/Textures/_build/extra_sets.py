# Ek setler: build_surfaces.py tarafindan exec edilir (ayni global'ler).

def s_ice():
    big = noise(2, det=2, off=211); frost = noise(60, det=3, off=212)
    e = vdist(vor(7, feature="DISTANCE_TO_EDGE", off=213, warp=warp4(3, 0.3, off=214)))
    crack = crack_mask(e, 0.002, 0.006) * smooth(0.5, 0.6, noise(2.5, off=215))
    bub = vor(140, off=216)
    bubble = (1.0 - smooth(0.05, 0.12, vdist(bub))) * smooth(0.8, 0.88, vrand(bub))
    c = ramp(big, (0.25, "#B5D9E8"), (0.75, "#C3E2EE"))
    c = cmul(c, 0.97 + 0.05 * frost + 0.06 * crack + 0.04 * bubble)
    h = 0.6 * frost + 0.3 * big - 0.5 * crack
    r = 0.2 + 0.1 * (frost - 0.5) + 0.1 * crack
    return dict(c=c, h=h, r=r, m=0.0)

def s_stone():
    T, R, Cn = 3.0, 6, 4
    row = floor(G.V * R)
    rr = fmod(row, R)
    x = G.U * Cn + wn(rr, 1.0)
    col = floor(x)
    fx = fract(x); fy = fract(G.V * R)
    d = mn(mn(fx, 1.0 - fx) * (T / Cn), mn(fy, 1.0 - fy) * (T / R))
    jw = 0.015
    joint = 1.0 - smooth(jw / 2 - 0.0015, jw / 2 + 0.0015, d)
    bev = smooth(jw / 2, jw / 2 + 0.03, d)
    bid = wn(fmod(col, Cn), rr)
    chips = noise(25, det=4, off=221)
    fine = noise(140, det=1, off=222)
    c = ramp(bid * 0.6 + chips * 0.4, (0.15, "#7F786C"), (0.5, "#8D8679"), (0.85, "#9A9385"))
    c = cmul(c, (0.94 + 0.06 * bev) * (0.95 + 0.1 * (fine - 0.5) + 0.08 * (chips - 0.5)))
    c = cmix(c, "#5E594F", joint)
    h = bev * 0.75 + 0.2 * chips + 0.05 * fine
    r = 0.8 + 0.1 * (chips - 0.5)
    return dict(c=c, h=h, r=r, m=0.0)

EXTRA_SETS = {
    "Ice":   dict(T=3.0, res=1024, m=0.0, s=0.80, depth=0.001, dir=False, fn=s_ice,
                  why="Spleef zemin bloklari (SpleefMode.SolidA/B) ve build_party ICE/ICE_FRAME; buz yuzeyi listede yoktu"),
    "Stone": dict(T=3.0, res=1024, m=0.0, s=0.20, depth=0.012, dir=True, fn=s_stone, pattern=True,
                  why="Kesme tas duvar/zemin: KingCarMode.Stone, LabyrinthMode zemini, build_four_modes ve build_hideouts stone renkleri"),
}
