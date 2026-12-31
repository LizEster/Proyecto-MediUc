import os
for f_ in ('eq.py','ropa.py'): exec(open(f_).read())
AG=sys.argv[-1]; sc,cam=nuevo(); arm,me=persona('Medical_Male_04_facial.fbx','m162'); V=lambda n: np.array(arm.matrix_world@arm.pose.bones['Bip01 R '+n].head)
def rot(k,a):
    k=k/np.linalg.norm(k); K=np.array([[0,-k[2],k[1]],[k[2],0,-k[0]],[-k[1],k[0],0]]); return np.eye(3)+math.sin(a)*K+(1-math.cos(a))*K@K
m=posada(me); dom=dominante(me,m); co=np.array([v.co for v in m.vertices]); dm=np.array(dom)
W=V('Hand'); J=[[V(f'Finger{i}'),V(f'Finger{i}1'),V(f'Finger{i}2')] for i in range(5)]
for i in range(5):
    c=co[dm==f'Bip01 R Finger{i}2']; d=J[i][2]-J[i][1]; J[i].append(c[np.argmax((c-J[i][2])@d)])
f=J[2][0]-W; f/=np.linalg.norm(f); ac=J[1][0]-J[4][0]; ac-=f*(ac@f); ac/=np.linalg.norm(ac)  # hacia el índice
n=np.cross(f,ac); 
if n@(J[0][3]-W)<0: n=-n   # hacia la palma: el pulgar cae de ese lado
curl=np.cross(f,n)         # eje que cierra los dedos hacia la palma
def fk(i,an,sep=0,opo=0):
    """posiciones y rotaciones acumuladas de un dedo"""
    if i==0:
        d=J[0][3]-J[0][0]; ej=np.cross(d,f); R=rot(f,opo)@rot(n,sep); e2=np.cross(J[0][3]-J[0][1],ac+n*.2)
        e2=np.cross(d,-n*.3+ac*-1.0+0*f)
        e2=e2/np.linalg.norm(e2)
    else: R=rot(n,sep); e2=curl
    p=[J[i][0]]; Rs=[]
    for k in range(3):
        R=R@rot(e2,an[k]); Rs.append(R); p.append(p[-1]+R@(J[i][k+1]-J[i][k]))
    return p,Rs
rad=dict(lapiz=.0045,puno=.011,vaso=.0185,gasa=.0065)[AG]; LA=AG in('lapiz','gasa')
rng=np.random.default_rng(3)
def dl(q,A,u): w=q-A; s=w@u; return np.linalg.norm(w-u*s),s,(w-u*s)
def dec(x):
    ps=[fk(0,x[0:3],x[3],x[4]),fk(1,x[5:8],x[8]),fk(2,x[9:12],x[12]),fk(3,x[13:16],0),fk(4,x[16:19],-.02)]; return ps
B=J[1][0]*.62+J[0][1]*.38+(-n)*.004+ac*.012
def costo(x):
    ps=dec(x); A=x[19:22]*.1+W+f*.12+n*.05; u=(B-A) if LA else (A-(W+f*.075+n*.035-ac*.03)); u=u/np.linalg.norm(u); c=0
    pad=lambda i,t: ps[i][0][2]*(1-t)+ps[i][0][3]*t
    q=[]; 
    for i in ((0,1,2) if LA else (0,1,2,3,4)):
        d,s,w=dl(pad(i,.6),A,u); c+=((d-(rad+.0085))*300)**2; q.append((s,w))
        if LA: c+=((s-(0,0,-.006)[i])*120)**2
        else: d2,_,_=dl(ps[i][0][2],A,u); c+=((d2-(rad+.012))*120)**2 if i else 0
    w0,w1=q[0][1]/np.linalg.norm(q[0][1]),q[1][1]/np.linalg.norm(q[1][1]); w2=q[2][1]/np.linalg.norm(q[2][1])
    c+=(w0@w1+.75)**2*6+((w1@w2-.1)**2*4 if LA else 0)
    for i,o in ((0,5),(5,9)): pass
    lim=[(0,.7),(0,.9),(0,.9),(-.5,.5),(-1.1,1.1),(.1,1.4),(.2,1.5),(0,.8),(-.15,.2),(.3,1.5),(.4,1.6),(0,.9),(-.1,.1),(.6,1.5),(.7,1.7),(.2,1.0),(.7,1.55),(.7,1.7),(.2,1.0)]
    for v,(a,b) in zip(x,lim): c+=(max(0,a-v)+max(0,v-b))**2*60
    ref=[.2,.3,.3,0,0,.75,.8,.25,0,.95,1.0,.4,0,1.1,1.2,.5,1.2,1.25,.5]
    c+=sum((v-r)**2 for v,r in zip(x,ref))*.12
    for i in range(3): # las puntas no se cruzan
        a,b=ps[i+1][0][3],ps[i+2][0][3]; c+=(max(0,.015-np.linalg.norm(a-b))*300)**2
    return c
mejor=None
for intento in range(6):
    x=np.array([.2,.3,.3,0,.2*(intento-2.5),.75,.8,.25,0,.95,1.0,.4,0,1.1,1.2,.5,1.2,1.25,.5,0,0,0],float)+rng.normal(0,.08,22); c=costo(x); s=.15
    for k in range(3500):
        y=x+rng.normal(0,s,22)*(rng.random(22)<.25); d=costo(y)
        if d<c: x,c=y,d; s=min(.25,s*1.1)
        else: s=max(.002,s*.995)
    if mejor is None or c<mejor[1]: mejor=(x,c)
x,c=mejor; print('COSTO',round(c,3),np.round(x,2))
ps=dec(x); A=x[19:22]*.1+W+f*.12+n*.05; u=(B-A) if LA else (A-(W+f*.075+n*.035-ac*.03)); u/=np.linalg.norm(u)
# aplicar a la malla con los pesos del modelo
g={v.index:v.name for v in me.vertex_groups}; Tn={}
for i in range(5):
    for k,s in enumerate(('','1','2')): Tn[f'Bip01 R Finger{i}{s}']=(ps[i][1][k],ps[i][0][k],J[i][k])
nu=co.copy()
for v in m.vertices:
    q=np.zeros(3); t=0
    for z in v.groups:
        if z.weight<=0: continue
        r=Tn.get(g[z.group]); q+=z.weight*((r[0]@(co[v.index]-r[2])+r[1]) if r else co[v.index]); t+=z.weight
    if t: nu[v.index]=q/t
# eje de la herramienta = Y; la muñeca queda hacia +Y; dorso hacia la cámara
Ay=A; y=u if LA else u; 
if y@(W-A)<0: y=-y
z=-n-y*(-n@y); z/=np.linalg.norm(z); xx=np.cross(y,z); M=np.array([xx,y,z])
P=(nu-Ay)@M.T
for v,p in zip(m.vertices,P): v.co=p
cd=V('Forearm'); d=(W-cd); lar=np.linalg.norm(d); d/=lar; s_=(co-cd)@d/lar
es=lambda i: dom[i].startswith('Bip01 R Hand') or dom[i].startswith('Bip01 R Finger')
G=parte(m,lambda i,c:es(i) or (dom[i]=='Bip01 R Forearm' and s_[i]>.66),'guante',liso('g',(.02,.16,.62),.42)); mods(G,('SUBSURF',dict(levels=1,render_levels=1)),('DISPLACE',dict(strength=.0012,mid_level=0))); aplica(G)
F_=parte(m,lambda i,c:(dom[i]=='Bip01 R Forearm' and s_[i]<.86),'manga',liso('t',(.05,.33,.47),.85)); mods(F_,('SUBSURF',dict(levels=1,render_levels=1)),('DISPLACE',dict(strength=.010,mid_level=0))); aplica(F_)
print('TRI',len(G.data.polygons),len(F_.data.polygons))
bpy.ops.mesh.primitive_cylinder_add(radius=rad,depth=.16,location=(0,.03,0),rotation=(math.pi/2,0,0)); T=bpy.context.object; T.data.materials.append(liso('ac',(.6,.62,.65),.3))
me.hide_render=True; bpy.context.view_layer.update()
np.save(f'mano_{AG}.npy',P)
for k,(dr,up) in enumerate((((0,0,1),(0,1,0)),((1,0,.2),(0,1,0)),((-1,0,.2),(0,1,0)),((0,0,-1),(0,1,0)))):
    cam.data.lens=70; cam.data.sensor_fit='AUTO'; sc.render.resolution_x=sc.render.resolution_y=500; ce=Vector((0,.05,0)); D_=Vector(dr).normalized(); cam.location=ce+D_*.6; cam.rotation_mode='QUATERNION'; zz=D_; xx_=Vector(up).cross(zz).normalized(); yy=zz.cross(xx_); cam.rotation_quaternion=Matrix((xx_,yy,zz)).transposed().to_quaternion(); foto(sc,f'mano_{AG}{k}.png')
T.hide_render=True
# exportar: 1 unidad del juego = 1 cm; Unity invierte X al importar OBJ
for nom,o in (('Mano',G),('Manga',F_)):
    me_=o.data; me_.calc_loop_triangles(); L=[f'o {nom}']; L+=[f'v {v.co.x*100:.4f} {v.co.y*100:.4f} {v.co.z*100:.4f}' for v in me_.vertices]; L+=[f'vn {v.normal.x:.4f} {v.normal.y:.4f} {v.normal.z:.4f}' for v in me_.vertices]; L+=['f '+' '.join(f'{i+1}//{i+1}' for i in t.vertices) for t in me_.loop_triangles]; open(f'{nom}_{AG}.obj','w').write('\n'.join(L))
