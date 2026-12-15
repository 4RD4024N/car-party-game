import math, random, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont
SEED=int(sys.argv[1]) if len(sys.argv)>1 else 11; OUT=sys.argv[2] if len(sys.argv)>2 else "docs/citygen/kiyi_mahallesi_plan_v3.png"
rnd=random.Random(SEED)
V=lambda *a:np.array(a,float)
def curve(pts,step=4):
    p=[V(*q) for q in pts]; p=[2*p[0]-p[1]]+p+[2*p[-1]-p[-2]]; segs=[]
    for i in range(1,len(p)-2):
        a,b,c,d=p[i-1:i+3]; t=[0]
        for x,y in((a,b),(b,c),(c,d)): t.append(t[-1]+np.linalg.norm(y-x)**.5)
        n=max(2,int(np.linalg.norm(c-b)/step)); s=[]
        for q in np.linspace(t[1],t[2],n+1):
            L=lambda A,B,i0,i1:((t[i1]-q)*A+(q-t[i0])*B)/(t[i1]-t[i0])
            A1,A2,A3=L(a,b,0,1),L(b,c,1,2),L(c,d,2,3); s.append(L(L(A1,A2,0,2),L(A2,A3,1,3),1,2))
        segs.append(s)
    return segs
# düğümler: büyük harf kavşak, küçük harf ara nokta
N=dict(n1=(62,300),n2=(60,222),A1=(28,166),A2=(-42,122),A3=(-92,66),A4=(-106,2),A5=(-92,-64),A6=(-88,-138),a7=(-96,-210),a8=(-112,-300),
 s1=(72,146),O=(118,112),e1=(190,158),e2=(310,206),n3=(128,190),n4=(158,300),
 k1=(176,82),K1=(214,34),K2=(236,-36),K3=(226,-118),K4=(204,-196),k5=(196,-300),
 C1=(104,44),B1=(88,-22),B2=(78,-96),B3=(58,-166),b4=(40,-300),
 M0=(48,66),M1=(4,8),M2=(-20,-62),M3=(-40,-142),m4=(-52,-215),m5=(-58,-300),
 f1=(44,-42),g1=(140,-128),c0=(0,86),p1=(-52,14),q1=(156,-14),t1=(12,-150),t2=(130,-190),
 H1=(-118,142),h2=(-176,150),h3=(-164,86),h4=(-142,28),
 x1=(300,20),x2=(300,-130),x3=(310,-215),w1=(-40,205),w2=(250,100))
ROADS=[("bulvar","n1 n2 A1 A2 A3 A4 A5 A6 a7 a8"),("cadde","A1 s1 O e1 e2"),("cadde","n4 n3 O C1 B1 B2 B3 b4"),
 ("bulvar","O M0 M1 M2 M3 m4 m5"),("cadde","O k1 K1 K2 K3 K4 k5"),("cadde","M1 f1 B2 g1 K3"),
 ("cadde","A2 c0 M0 C1"),("cadde","A4 p1 M1"),("cadde","B1 q1 K2"),("cadde","A6 M3 t1 B3 t2 K4"),
 ("sahil","A2 H1 h2 h3 h4 A4"),("cadde","K1 x1"),("cadde","K3 x2")]
HALF=dict(bulvar=8,cadde=6,sokak=4,dar=3,gecit=2.4,sahil=4); WALK=dict(bulvar=3,cadde=2.6,sokak=1.6,dar=1.1,gecit=0,sahil=2)
deg={}
for k,s in ROADS:
    for n in s.split(): deg[n]=deg.get(n,0)+1
roads=[]; gE=[]
for k,s in ROADS:
    ns=s.split(); cs=curve([N[n] for n in ns]); pts=[cs[0][0]]; start=ns[0]
    for a,b,c in zip(ns,ns[1:],cs):
        pts+=c[1:]
        if deg[b]>1 or b==ns[-1]: roads.append((k,list(pts))); gE.append((start,b,list(pts))); start=b; pts=[c[-1]]
# dis cerceve: kadraj disina devam eden doku
X,Y=292,252
# yuzler
HE={}
for i,(a,b,p) in enumerate(gE): HE.setdefault(a,[]).append((b,p,i)); HE.setdefault(b,[]).append((a,p[::-1],i))
frame=[("n1",),("n4",),("e2",),("x1",),("x2",),("k5",),("b4",),("m5",),("a8",)]
fr=["n1","n4","e2","x1","x2","k5","b4","m5","a8"]
for a,b in zip(fr,fr[1:]):
    p=[V(*N[a]),V(*N[b])]
    if (a,b)==("n4","e2"): p.insert(1,V(310,300))
    if (a,b)==("x2","k5"): p.insert(1,V(300,-300))
    i=len(gE); gE.append((a,b,p)); HE[a].append((b,p,i)); HE[b].append((a,p[::-1],i))
ang=lambda p:math.atan2(*(p[1]-p[0])[::-1])
faces=[]; seen=set()
for a in HE:
    for b,p,i in HE[a]:
        if (a,i) in seen: continue
        poly=[]; names=[]; u,v,q,j=a,b,p,i
        while (u,j) not in seen:
            seen.add((u,j)); poly+=q[:-1]; names.append(u)
            back=ang(q[::-1]); best=min(((back-ang(q2))%(2*math.pi) or 9,w,q2,j2) if j2!=j else (9,w,q2,j2) for w,q2,j2 in [(w,q2,j2) for w,q2,j2 in HE[v]] ) if False else None
            c=sorted((((back-ang(q2))%(2*math.pi)) if j2!=j else 7,n) for n,(w,q2,j2) in enumerate(HE[v]))
            w,q2,j2=HE[v][c[0][1]]; u,v,q,j=v,w,q2,j2
        faces.append((names,poly))
area=lambda P:sum(a[0]*b[1]-b[0]*a[1] for a,b in zip(P,P[1:]+P[:1]))/2
faces=[(n,p) for n,p in faces if area(p)>0]
def cen(P):
    A=cx=cy=0
    for a,b in zip(P,P[1:]+P[:1]): c=a[0]*b[1]-b[0]*a[1]; A+=c; cx+=(a[0]+b[0])*c; cy+=(a[1]+b[1])*c
    return V(cx/3/A,cy/3/A)
def obb(P):
    Q=np.array(P); best=None
    for i in range(0,180,3):
        u=V(math.cos(math.radians(i)),math.sin(math.radians(i))); n=V(-u[1],u[0]); a=np.ptp(Q@u); b=np.ptp(Q@n)
        if a>=b and (best is None or a*b<best[0]): best=(a*b,u,a,b)
    return best
junc=[V(*N[n]) for n in deg if deg[n]>1]+[V(*N[n]) for n in("A1","A2")]
def cut(P,c,v):
    h=[]
    for i,(a,b) in enumerate(zip(P,P[1:]+P[:1])):
        e=b-a; D=e[0]*v[1]-e[1]*v[0]
        if abs(D)<1e-9: continue
        w=c-a; s=(w[0]*v[1]-w[1]*v[0])/D
        if 0<=s<1: x=a+e*s; h.append(((x-c)@v,i,x,e/np.linalg.norm(e)))
    pos=[z for z in h if z[0]>0]; neg=[z for z in h if z[0]<0]
    if not pos or not neg: return None
    return min(pos,key=lambda z:z[0]),max(neg,key=lambda z:z[0])
blocks=[]; streets=[]
def split(P,d,lev,orient):
    A=area(P); tgt={"carsi":2100,"konut":3000,"merkez":2900,"dis":3000}[d]
    _,u,a,b=obb(P)
    if A<tgt*rnd.uniform(.85,1.35) or a<46: blocks.append((P,d)); return
    c0=cen(P)
    for tr in range(260):
        c=c0+u*a*rnd.uniform(-.13,.13)*min(2.6,1+tr/40); t=math.radians(rnd.gauss(0,5+min(tr,120)*.22)); n=V(-u[1],u[0]); v=V(n[0]*math.cos(t)-n[1]*math.sin(t),n[0]*math.sin(t)+n[1]*math.cos(t))
        r=cut(P,c,v)
        if not r: continue
        ends=[]; ok=True
        for _,i,x,e in r:
            if abs(e@v)>.78: ok=False
            near=[j for j in junc if np.linalg.norm(j-x)<20]
            if near:
                z=min(near,key=lambda j:np.linalg.norm(j-x)); hit=None
                for q,(a1,b1) in enumerate(zip(P,P[1:]+P[:1])):
                    e1=b1-a1; l1=e1@e1
                    if l1<1e-9: continue
                    g=min(1,max(0,(z-a1)@e1/l1))
                    if np.linalg.norm(a1+e1*g-z)<.6 and g<1: hit=q; break
                if tr<25 or hit is None or sum(np.linalg.norm(j-z)<20 for j in junc)>sum(np.linalg.norm(j-z)<.5 for j in junc): ok=False
                else: i,x=hit,z
            ends.append((i,x))
        if not ok or np.linalg.norm(ends[0][1]-ends[1][1])<24: continue
        (i,x),(j,y)=ends
        w=(y-x)/np.linalg.norm(y-x)
        if any(abs(w@(P[(q+1)%len(P)]-P[q]))>.8*np.linalg.norm(P[(q+1)%len(P)]-P[q]) for q in(i,j)): continue
        if i==j: continue
        if i>j: i,x,j,y=j,y,i,x
        P1=[x]+P[i+1:j+1]+[y]; P2=[y]+P[j+1:]+P[:i+1]+[x]
        if abs(area(P1)+area(P2)-A)>1: continue
        if min(area(P1),area(P2))<620 or min(obb(P1)[3],obb(P2)[3])<24: continue
        L=np.linalg.norm(x-y); k="sokak" if L>85 or (lev<2 and d!="carsi") else "dar"
        if d=="carsi" and lev>=2 and rnd.random()<.45: k="gecit"
        if d=="konut" and lev>=3 and rnd.random()<.3: k="gecit"
        streets.append((k,[x,y],d)); junc.extend([x,y]); split(P1,d,lev+1,orient); split(P2,d,lev+1,orient); return
    blocks.append((P,d))
PLAY=set("A1 A2 A3 A4 A5 A6 O K1 K2 K3 K4 C1 B1 B2 B3 M0 M1 M2 M3".split())
for nm,P in faces:
    s={n for n in nm if n in N}
    if s<=PLAY|{"H1"} and not any(n in fr for n in s):
        c=cen(P)
        if {"A2","A4"}<=s and c[0]<-85: blocks.append((P,"sahil")); continue
        d="carsi" if c[1]>28 and c[0]<110 else "merkez" if c[0]>88 and c[1]>-30 else "konut"
        split(P,d,0,0)
    else: split(P,"dis",0,0)
play=[b for b in blocks if b[1]!="dis"]
# denetim
js=[j for j in junc]; inplay=lambda p:-130<p[0]<240 and -200<p[1]<170
pj=[j for j in js if inplay(j)]; mn=min(np.linalg.norm(a-b) for i,a in enumerate(pj) for b in pj[:i] if np.linalg.norm(a-b)>1)
ar=[area(b[0]) for b in play]
print("yuz",len(faces),"blok oynanan",len(play),"dis",len(blocks)-len(play),"sokak",sum(s[2]!="dis" for s in streets),"kavsak",len({(round(j[0]),round(j[1])) for j in pj}),"en yakin kavsak",round(mn),"blok alan",round(min(ar)),round(np.median(ar)),round(max(ar)),"toplam",round(sum(ar)))
# ---- cizim
S=4; Wd,Hg=560,470; ox,oy=270,250
px=lambda p:((p[0]+ox)*S,(oy-p[1])*S)
LAND=(228,221,208); im=Image.new("RGB",(Wd*S,Hg*S),LAND); d=ImageDraw.Draw(im)
coast=[p for s in curve([(26,330),(22,255),(6,212),(-40,184),(-110,178),(-178,196),(-212,178),(-200,110),(-176,44),(-146,-20),(-124,-76),(-116,-140),(-126,-215),(-146,-330)]) for p in s]
sea=[px(p) for p in coast]+[px((-300,-330)),px((-300,330))]
PAL=dict(konut=(236,222,204),carsi=(247,226,178),merkez=(232,216,226),dis=(224,218,207),sahil=(142,196,118))
for P,k in blocks: d.polygon([px(p) for p in P],fill=PAL[k])
def stroke(dr,seg,h,f):
    for p,q in zip(seg,seg[1:]):
        m=max(1,int(np.linalg.norm(q-p)/.5))
        for i in range(m+1): x,y=px(p+(q-p)*i/m); dr.ellipse((x-h*S,y-h*S,x+h*S,y+h*S),fill=f)
allr=[(k,p,False) for k,p in roads]+[(k,p,q=="dis") for k,p,q in streets]
green=d; d.polygon([px(p) for p in coast if p[1]>-232 and p[1]<300]+[px(p) for p in[(-110,-230),(-88,-138),(-92,-64),(-106,2),(-92,66),(-42,122),(28,166),(60,222),(62,290)]],fill=PAL["sahil"])
for P,k in blocks:
    if k=="sahil": d.polygon([px(p) for p in P],fill=PAL[k])
d.polygon(sea,fill=(124,200,222)); d.line([px(p) for p in coast],fill=(243,229,190),width=5*S,joint="curve")
for k,p,x in allr:
    if x: stroke(d,p,HALF[k]+WALK[k],(208,205,198))
for k,p,x in allr:
    if x: stroke(d,p,HALF[k],(157,161,168))
creek=[p for s in curve([(262,330),(264,120),(262,30),(272,-40),(262,-120),(240,-200),(236,-330)]) for p in s]
stroke(d,creek,14,PAL["sahil"]); stroke(d,creek,8,(124,200,222))
for a,b in(((10,214),(-18,236)),((-30,186),(-52,214)),((-74,178),(-92,208))): d.line([px(a),px(b)],fill=(176,156,128),width=7*S)
busy=Image.new("L",im.size,0); bd=ImageDraw.Draw(busy)
bd.polygon(sea,fill=255); stroke(bd,creek,15,255)
R0=N["O"]
for k,p,x in allr:
    if not x: stroke(d,p,HALF[k]+WALK[k],(208,205,198))
    stroke(bd,p,HALF[k]+WALK[k]+.4,255)
for dr,r,f in((d,21,(208,205,198)),(bd,21.5,255)): dr.ellipse((*px((R0[0]-r,R0[1]+r)),*px((R0[0]+r,R0[1]-r))),fill=f)
COL=dict(bulvar=(74,82,96),cadde=(84,92,106),sokak=(104,111,123),dar=(118,124,134),gecit=(186,160,130),sahil=(150,142,130))
for o in("gecit","dar","sokak","sahil","cadde","bulvar"):
    for k,p,x in allr:
        if k==o and not x: stroke(d,p,HALF[k],COL[k])
r=18; d.ellipse((*px((R0[0]-r,R0[1]+r)),*px((R0[0]+r,R0[1]-r))),fill=COL["bulvar"]); r=9; d.ellipse((*px((R0[0]-r,R0[1]+r)),*px((R0[0]+r,R0[1]-r))),fill=(110,176,96),outline="white",width=5)
# ozel bloklar
def at(x,y,lo=600,hi=99999):
    return min((b for b in play if b[1]!="sahil" and not any(b is z for z in used) and lo<area(b[0])<hi),key=lambda b:np.linalg.norm(cen(b[0])-V(x,y)))
used=[]; spec=[]
for nm,xy,c in(("MEYDAN",(34,10),(240,212,160)),("KARAKOL",(176,10),(120,150,226)),("SIĞINAK",(-10,-120),(226,120,110)),("PARK",(150,-90),(142,196,118)),("OTOPARK",(120,-160),(160,166,178)),("PAZAR",(0,120),(246,196,120)),("OKUL",(170,-165),(214,196,170)),("PARK ",(50,20),(142,196,118))):
    b=at(*xy,*{"KARAKOL":(1700,9999),"SIĞINAK":(1700,9999),"OTOPARK":(1400,9999),"MEYDAN":(1200,9999),"OKUL":(1500,9999)}.get(nm,(600,3000))); used.append(b); spec.append((nm,b,c))
tmp=Image.new("L",im.size,0); bz=np.array(busy)>0
o=np.array(im)
for nm,b,c in spec:
    t=Image.new("L",im.size,0); ImageDraw.Draw(t).polygon([px(p) for p in b[0]],fill=255); m=(np.array(t)>0)&~bz; o[m]=c; bz|=m
im=Image.fromarray(o); d=ImageDraw.Draw(im); nb=0
def tree(x,y,r=2.6): X0,Y0=px((x,y)); r*=S*rnd.uniform(.8,1.15); d.ellipse((X0-r,Y0-r,X0+r,Y0+r),fill=(66,134,76))
def build(P,k):
    global nb
    for a,b in zip(P,P[1:]+P[:1]): pass
    # kenarlari dogrultuya gore birlestir
    Q=[P[0]]
    for i in range(1,len(P)):
        if np.linalg.norm(P[i]-Q[-1])>=11 or i==len(P)-1: Q.append(P[i])
    for a,b in zip(Q,Q[1:]+Q[:1]):
        l=np.linalg.norm(b-a)
        if l<5: continue
        t=(b-a)/l; n=V(-t[1],t[0]); s=0
        while s<l-5:
            w=rnd.uniform(8,13) if k!="merkez" else rnd.uniform(12,18); w=min(w,l-s); dep=rnd.uniform(9,12.5); placed=False
            for off in np.arange(3.5,13,.7):
                q=[a+t*(s+.15)+n*off,a+t*(s+w-.15)+n*off,a+t*(s+w-.15)+n*(off+dep),a+t*(s+.15)+n*(off+dep)]
                pp=[px(z) for z in q]; xs=[z[0] for z in pp]; ys=[z[1] for z in pp]; x0,y0,x1,y1=int(min(xs))-1,int(min(ys))-1,int(max(xs))+2,int(max(ys))+2
                if x0<0 or y0<0 or x1>=im.width or y1>=im.height: break
                t2=Image.new("L",(x1-x0,y1-y0),0); ImageDraw.Draw(t2).polygon([(z[0]-x0,z[1]-y0) for z in pp],fill=1); m=np.array(t2)>0
                if not bz[y0:y1,x0:x1][m].any():
                    bz[y0:y1,x0:x1]|=m; base={"dis":(205,196,184),"merkez":(176,158,180)}.get(k,rnd.choice([(200,124,94),(190,112,86),(208,140,106),(196,132,112),(214,176,140)])); f=rnd.uniform(.93,1.05)
                    d.polygon(pp,fill=tuple(min(255,int(c*f)) for c in base),outline=(188,178,166) if k=="dis" else (128,82,66)); nb+=k!="dis"; placed=True; break
            s+=w if placed else 3
for b in blocks:
    if not any(b is z for z in used) and b[1]!="sahil": build(*b)
def inside(P,x,y):
    r=False
    for a,b in zip(P,P[1:]+P[:1]):
        if (a[1]>y)!=(b[1]>y) and x<(b[0]-a[0])*(y-a[1])/(b[1]-a[1])+a[0]: r=not r
    return r
for nm,b,c in spec:
    if nm.strip() in("PARK","MEYDAN"):
        Q=np.array(b[0])
        for _ in range(60 if nm!="MEYDAN" else 12):
            x,y=rnd.uniform(*Q[:,0][[Q[:,0].argmin(),Q[:,0].argmax()]]),rnd.uniform(*Q[:,1][[Q[:,1].argmin(),Q[:,1].argmax()]])
            e=min(np.linalg.norm(V(x,y)-q) for q in b[0])
            if inside(b[0],x,y) and e>11: tree(x,y)
pix=np.array(im)
for _ in range(900):
    x,y=rnd.uniform(-215,-60),rnd.uniform(-215,190); X0,Y0=map(int,px((x,y)))
    if 0<=X0<im.width and 0<=Y0<im.height:
        z=pix[max(0,Y0-12):Y0+13,max(0,X0-12):X0+13]
        if (z==PAL["sahil"]).all() and rnd.random()<.45: tree(x,y)
fnt=lambda z:ImageFont.truetype("/System/Library/Fonts/Supplemental/Arial Bold.ttf",z)
def text(p,s,z=28,c=(22,30,46),a=0):
    f=fnt(z); w=int(f.getlength(s))+16; t=Image.new("RGBA",(w,z+18)); ImageDraw.Draw(t).text((8,5),s,font=f,fill=c,stroke_width=4,stroke_fill="white"); t=t.rotate(a,expand=True,resample=Image.BICUBIC); x,y=px(p); im.paste(t,(int(x-t.width/2),int(y-t.height/2)),t)
def badge(p,s,c): X0,Y0=px(p); f=fnt(26); w=f.getlength(s)/2+14; d.rounded_rectangle((X0-w,Y0-21,X0+w,Y0+21),12,fill=c,outline="white",width=4); d.text((X0,Y0),s,font=f,fill="white",anchor="mm")
text((-98,34),"SAHİL YOLU",26,a=82); text((-8,-32),"MODA CADDESİ",26,a=70); text((-5,146),"RIHTIM CADDESİ",26,a=33); text((231,-76),"DERE CADDESİ",24,a=86); text((-235,-60),"DENİZ",50,(20,90,120)); text((262,-30),"DERE",24,(20,90,120),a=90); text((-150,118),"SAHİL PARKI",26,(30,90,45))
for nm,b,c in spec:
    p=cen(b[0])
    if nm in("KARAKOL","SIĞINAK"): badge(p,nm,(40,80,190) if nm=="KARAKOL" else (190,50,45))
    else: text(p,nm.strip(),22)
x0=(Wd-70)*S; y0=(Hg-12)*S; d.rectangle((x0-20,y0-46,x0+50*S+20,y0+20),fill="white"); d.line((x0,y0,x0+50*S,y0),fill=(22,30,46),width=7); d.text((x0+25*S,y0-40),"50 m",font=fnt(26),fill=(22,30,46),anchor="ma")
big=[round(area(b[0])) for b in play if b[1]!="sahil" and area(b[0])>3600]; print("bina",nb,"buyuk kalan",big); im.save(OUT)
