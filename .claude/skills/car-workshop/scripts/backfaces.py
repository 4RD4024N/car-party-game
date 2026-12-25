"""Finds faces turned the wrong way: rays from all round the car, and what they meet first from behind (the game does not draw those).

  blender -b <car>.blend --python .claude/skills/car-workshop/scripts/backfaces.py

A BACK line: mesh, material, how many of the rays, a place, the extent. Under a hundred is edges; hundreds are a hole seen in the game."""
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree
import math
T=[];own=[];V=[]
for o in bpy.data.objects:
    if o.type!="MESH" or (o.parent and o.parent.name=="LampRig") or o.name.startswith("body_inner"): continue
    b=len(V);V+= [o.matrix_world@v.co for v in o.data.vertices]
    for p in o.data.polygons: T.append([b+i for i in p.vertices]);own.append((o.name,o.data.materials[p.material_index].name))
t=BVHTree.FromPolygons(V,T)
from collections import Counter
C=Counter();P={}
for az in range(0,360,15):
  for el in (2,12,25,45,75):
    a,e=math.radians(az),math.radians(el);d=-Vector((math.cos(a)*math.cos(e),math.sin(a)*math.cos(e),math.sin(e)))
    r=d.cross(Vector((0,0,1))).normalized();u=r.cross(d)
    for i in range(-115,116):
      for j in range(-35,36):
        q=Vector((0,0,.5))+r*i*.02+u*j*.02-d*6
        h,n,k,_=t.ray_cast(q,d)
        if h and n.dot(d)>.02: C[own[k]]+=1;P.setdefault(own[k],[]).append(h)
for k,c in C.most_common(20):
    p=P[k];m=sorted(p,key=lambda v:v.y)[len(p)//2];print("BACK",k,c,[round(x,2) for x in m], "y %.2f..%.2f z %.2f..%.2f"%(min(v.y for v in p),max(v.y for v in p),min(v.z for v in p),max(v.z for v in p)))
