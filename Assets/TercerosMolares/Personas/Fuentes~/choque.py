bpy.context.view_layer.update(); dg=bpy.context.evaluated_depsgraph_get()
def pts(o):
    e=o.evaluated_get(dg); m=e.to_mesh(); r=[e.matrix_world@v.co for v in m.vertices]; e.to_mesh_clear(); return r
sill=[o for o in bpy.data.objects if o.type=='MESH' and o not in (me,ca)]
from mathutils.bvhtree import BVHTree as BT
for o in sill:
    q=pts(o); b=[(min(p[i] for p in q),max(p[i] for p in q)) for i in range(3)]
    if b[1][0]<.6 and b[1][1]-b[1][0]<1.2 and b[2][1]>1.0: print('S',o.name,[[round(x,3) for x in y] for y in b])
    t=BT.FromObject(o,dg); mi=o.matrix_world.inverted(); 
    for c,nm in ((ca,'cabeza'),(me,'cuerpo')):
        cn=0; prof=0
        for p in pts(c):
            if not all(b[i][0]<p[i]<b[i][1] for i in range(3)): continue
            r=t.find_nearest(mi@p)
            if r[0] is not None and (mi@p-r[0]).dot(r[1])<0: cn+=1; prof=max(prof,((o.matrix_world@r[0])-p).length)
        if cn: print("CHOQUE",o.name,nm,cn,round(prof,3))
q=pts(ca); print('CAB',[(round(min(p[i] for p in q),3),round(max(p[i] for p in q),3)) for i in range(3)])
import collections; h_=collections.defaultdict(lambda:-9)
for p in q: h_[round(p.z,2)]=max(h_[round(p.z,2)],p.y)
print('ATRAS',{k:round(v,3) for k,v in sorted(h_.items())[::2]})
