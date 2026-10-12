
import sys, math
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Lobby\_build")
from track_lib2 import *

SX, SY, CX, CY = 1.28, 1.29, 88.8, 24.6
W = 13.0
BRIDGE_Z = 9.0

def raw_pts():
    # figure of eight: crossing at (CX,CY); strand A (bridge) heads NE, strand B heads SE
    base = [(122, 12), (136, -15), (127, -44), (100, -60), (80, -54), (70, -34), (62, -16), (66, 2), (76, 16), (120, 58), (134, 78), (139, 100), (125, 118),
            (97, 128), (70, 115), (60, 85), (74, 58)]
    out = [(CX + (x - 97.0) * SX, CY + (y - 35.0) * SY) for x, y in base]
    return out

def zprofile(s, sa, L):
    d = (s - sa + L / 2) % L - L / 2          # signed distance to the bridge crossing along strand A
    ramp = 125.0; flat = 14.0
    ad = abs(d)
    if ad <= flat: return BRIDGE_Z
    if ad >= flat + ramp: return 0.06
    t = (ad - flat) / ramp
    return 0.06 + (BRIDGE_Z - 0.06) * (1 - t * t * (3 - 2 * t))

def make_track():
    pts = raw_pts()
    t0 = TrackXY(pts, [(0, 0)], [(0, W)])
    P = np.stack([t0.x, t0.y], 1)[::2]; ss = t0.s[::2]
    d = np.hypot(P[:, None, 0] - P[None, :, 0], P[:, None, 1] - P[None, :, 1]); sd = np.abs(ss[:, None] - ss[None, :]); sd = np.minimum(sd, t0.L - sd); d[sd < 80] = 1e9
    i, j = np.unravel_index(np.argmin(d), d.shape)
    sa, sb = float(ss[i]), float(ss[j])
    if sa > sb: sa, sb = sb, sa
    L = t0.L
    # strand A = the first one met after the start (start point is on strand B side); choose the one nearer to s=0 along path
    zc = [(k * 6.0 / L, zprofile(k * 6.0, sa, L)) for k in range(int(L // 6.0))]
    tr = TrackXY(pts, zc, [(0, W)], bank_max=12.0, bank_gain=0.0, bank_zones=[], zsig=14.0)
    # hump (jump) on the first straight after the start, hump length 28 m, height 1.0
    s_h = 58.0
    hump = np.where(np.abs(tr.s - s_h) < 14.0, 1.0 * np.cos(np.pi * (tr.s - s_h) / 28.0) ** 2, 0.0)
    tr.z = tr.z + hump
    # banking only in the tight bottom bend (hairpin) and gently in the lobes
    kap = tr.kappa
    gain = np.full(tr.N, 300.0)
    tr.bank = np.radians(gsmooth(-np.clip(kap * gain, -12.0, 12.0), 18.0, tr.ds))
    k = int(round(60.0 / tr.ds))
    for nm in ("x", "y", "z", "tx", "ty", "nx", "ny", "kappa", "w", "bank"):
        setattr(tr, nm, np.roll(getattr(tr, nm), k))
    Lr = tr.L
    return tr, dict(sa=(sa + 60.0) % Lr, sb=(sb + 60.0) % Lr, s_hump=s_h + 60.0)
