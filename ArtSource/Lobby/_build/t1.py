
import sys, json
sys.path.insert(0, r"C:\Users\arda0\OneDrive\Masaüstü\car-party-game\ArtSource\Lobby\_build")
from kart import *
tr, F = make_track()
R = 1.0 / np.maximum(np.abs(tr.kappa), 1e-6)
g = np.gradient(tr.z, tr.ds); 
print("TRY", json.dumps(tr.stats()), F)
print("MAXG", round(float(np.abs(g).max()*100),2), "zmax", round(float(tr.z.max()),2), "selfd_nonCross", "bank_deg", round(float(np.degrees(np.abs(tr.bank)).max()),1))
z=tr.z.copy(); gg=np.gradient(z,tr.ds); cc=np.gradient(np.convolve(np.concatenate([gg[-9:],gg,gg[:9]]),np.ones(19)/19,"valid"),tr.ds); mask=np.abs(tr.s-118)>25; print("RV_nohump", round(float(1/np.abs(cc[mask]).max())), "RV_hump", round(float(1/np.abs(cc[~mask]).max())), "gmax_nohump", round(float(np.abs(gg[mask]).max()*100),2), "selfd", tr.self_distance(80,3))
i0 = int(np.argmin(np.hypot(tr.x-97, tr.y-35)))
print("START", round(float(tr.x[0]),1), round(float(tr.y[0]),1), "minR_at", [(round(float(tr.x[i])), round(float(tr.y[i])), round(float(R[i]),1)) for i in np.argsort(R)[:1]])
