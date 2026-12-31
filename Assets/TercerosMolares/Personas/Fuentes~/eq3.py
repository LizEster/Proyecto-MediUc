exec(open('eq.py').read()); exec(open('ropa.py').read())
q=sys.argv[-1]; hombre=q=='h'; sc,cam=nuevo()
arm,me=persona(*(('Medical_Male_04_facial.fbx','m162') if hombre else ('Medical_Female_01_facial.fbx','f152')))
for k in ('AK_44_MouthSmileLeft','AK_45_MouthSmileRight'):
    if me.data.shape_keys and k in me.data.shape_keys.key_blocks: me.data.shape_keys.key_blocks[k].value=.25
VERDE=(.035,.30,.34); AZUL=(.02,.16,.62)
if not hombre: # ropa clínica celeste en vez de blanca
    nt=me.data.materials[0].node_tree; p=next(x for x in nt.nodes if x.type=='BSDF_PRINCIPLED'); a=next(x for x in nt.nodes if x.type=='TEX_IMAGE' and 'color' in x.image.filepath)
    hs=nt.nodes.new('ShaderNodeSeparateColor'); hs.mode='HSV'; nt.links.new(a.outputs[0],hs.inputs[0]); mr=nt.nodes.new('ShaderNodeMapRange'); mr.inputs[1].default_value=.16; mr.inputs[2].default_value=.28; mr.inputs[3].default_value=1; mr.inputs[4].default_value=0; nt.links.new(hs.outputs[1],mr.inputs[0])
    uvz=nt.nodes.new('ShaderNodeTexCoord'); sp=nt.nodes.new('ShaderNodeSeparateXYZ'); nt.links.new(uvz.outputs['Object'],sp.inputs[0])
    mx=nt.nodes.new('ShaderNodeMix'); mx.data_type='RGBA'; mx.blend_type='MULTIPLY'; mx.inputs['B'].default_value=(.13,.42,.52,1); nt.links.new(mr.outputs[0],mx.inputs['Factor']); nt.links.new(a.outputs[0],mx.inputs['A']); nt.links.new(mx.outputs['Result'],p.inputs['Base Color'])
prot=None
if not hombre: # gorro y mascarilla del otro modelo, a su medida
    a2,m2=persona('Medical_Male_04_facial.fbx','m162'); prot=(a2,m2)
def brazos(arr):
    for s,l in ((1,'L'),(-1,'R')):
        x=1 if (arm.matrix_world@arm.pose.bones[f'Bip01 {l} UpperArm'].head).x>0 else -1; U,F,Ha,M3=[f'Bip01 {l} {b}' for b in ('UpperArm','Forearm','Hand','Finger2')]
        if arr:
            apunta(arm,U,F,(x*.30,-.12,-1)); apunta(arm,F,Ha,(-x*.10,-.62,.80)); apunta(arm,Ha,M3,(-x*.12,-.30,1)); 
        else:
            apunta(arm,U,F,(x*.20,.02,-1)); apunta(arm,F,Ha,(x*.10,-.12,-1)); apunta(arm,Ha,M3,(x*.02,-.10,-1))
def hueso(a,n): return a.matrix_world@a.pose.bones[n].head
capas={}
arr=os.environ['POSE']=='arriba'; brazos(arr)
m=posada(me); dom=dominante(me); z1=max(v.co.z for v in m.vertices)
ojo=(hueso(arm,'Bip01 LEye')+hueso(arm,'Bip01 REye'))/2; mat_i={}
for p in m.polygons:
    for v in p.vertices: mat_i.setdefault(v,p.material_index)
ph=(m,dom,mat_i) if hombre else None
if hombre: src,ma=m,me; mi=mat_i; T=lambda c:c
else:
    src=posada(prot[1]); mi={}
    for p in src.polygons:
        for v in p.vertices: mi.setdefault(v,p.material_index)
    o2=(hueso(prot[0],'Bip01 LEye')+hueso(prot[0],'Bip01 REye'))/2; ma=prot[1]; prot[1].hide_render=True
    ESC=float(os.environ.get('ESC','.95'))
    T=lambda c:Vector(((c.x-o2.x)*ESC*1.0+ojo.x,(c.y-o2.y)*ESC+ojo.y+float(os.environ.get('DY','0')),(c.z-o2.z)*ESC+ojo.z))
pm=ma.data.materials[2]
# separar gorro y mascarilla por islas
bm=bmesh.new(); bm.from_mesh(src); bmesh.ops.delete(bm,geom=[f for f in bm.faces if f.material_index!=2],context='FACES'); bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS'); bm.verts.ensure_lookup_table()
visto={}; islas=[]
for v in bm.verts:
    if v in visto: continue
    pila=[v]; visto[v]=1; isl=[]
    while pila:
        x=pila.pop(); isl.append(x)
        for e in x.link_edges:
            y=e.other_vert(x)
            if y not in visto: visto[y]=1; pila.append(y)
    islas.append(isl)
print('ISLAS',[(len(i),round(min(v.co.z for v in i),3),round(max(v.co.z for v in i),3)) for i in islas])
gorro=set(v.index for i in islas if max(w.co.z for w in i)>o_z for v in i) if (o_z:=(ojo.z if hombre else o2.z)+.05) else 0
for v in bm.verts: v.co=T(v.co)
base=bpy.data.meshes.new('prot'); bm.to_mesh(base); bm.free()
G=parte(base,lambda i,c:i in gorro,'gorro',pm); M=parte(base,lambda i,c:i not in gorro,'mascarilla',pm)
capas['gorro']=[G]; capas['mascarilla']=[M]
cz=[v.co for v in m.vertices if mat_i.get(v.index)==1 and abs(v.co.z-ojo.z)<.012 and v.co.y<ojo.y+.05]; ax=max(abs(c.x) for c in cz)+.006; fr=min(c.y for c in cz)-.012
print('LENTES',ojo,ax,fr); capas['lentes']=lentes(ojo+Vector((0,0,-.002)),ax,fr)
if arr:
    guante=liso('guante',AZUL,.42); capas['guantes']=[]
    for l in 'LR':
        cd=hueso(arm,f'Bip01 {l} Forearm'); mu=hueso(arm,f'Bip01 {l} Hand'); d=(mu-cd).normalized(); lar=(mu-cd).length
        o=parte(m,lambda i,c:(f'Bip01 {l} Hand'==dom[i] or f' {l} Finger' in dom[i] or f'Bip01 {l} Forearm'==dom[i]) and (c-cd).dot(d)>lar*.66,'guante',guante)
        mods(o,('SUBSURF',dict(levels=1,render_levels=1)),('DISPLACE',dict(strength=.004,mid_level=0))); capas['guantes'].append(o)
        o['puno']=1
    # bata: cuerpo sin cabeza, manos ni pantorrillas, con falda, unido en una sola tela
    no=('Head','Neck','Hand','Finger','Calf','Foot','Toe','Eye','Mouth','Lip','Jaw','Cheek','brow','Nose','Caninus','Masseter','Tongue')
    t=parte(m,lambda i,c:mat_i.get(i)==0 and not any(k in dom[i] for k in no),'bata',None); tapa(t)
    cin=hueso(arm,'Bip01 Spine'); pel=hueso(arm,'Bip01 Pelvis'); W=.19 if hombre else .175
    f=tronco([(pel.z+.30,cin.y-.02,W-.03,.125),(pel.z+.12,cin.y-.02,W-.012,.15),(pel.z,cin.y-.02,W+.012,.17),(pel.z-.25,cin.y-.02,W+.035,.18),(.42,cin.y-.02,W+.055,.19)])
    t.data.materials.clear(); bpy.context.view_layer.update(); b=une(t,f)
    tx=bpy.data.textures.new('n','CLOUDS'); tx.noise_scale=.10
    mods(b,('REMESH',dict(mode='VOXEL',voxel_size=.010)),('SMOOTH',dict(factor=.6,iterations=9)),('DISPLACE',dict(strength=.017,mid_level=0)),('DISPLACE',dict(strength=.016,mid_level=.5,texture=tx)),('SMOOTH',dict(factor=.5,iterations=2))); aplica(b)
    b.data.materials.clear(); b.data.materials.append(liso('tela',(.05,.33,.47),.85,bump=.55,esc=(26,26,5))); [setattr(p,'use_smooth',True) for p in b.data.polygons]
    # cinturón: la misma tela, a la altura de la cintura
    zc=pel.z+.13; cb=liso('cinto',(.035,.24,.35),.85); cinto=franja(b.data,zc,.02,W+.03,cb); mods(cinto,('DISPLACE',dict(strength=.004,mid_level=0)))
    capas['bata']=[b,cinto]
H=holdout(m); fijo=bpy.data.objects.new('persona',m); sc.collection.objects.link(fijo)
if hombre:
    bm=bmesh.new(); bm.from_mesh(m); bmesh.ops.delete(bm,geom=[f for f in bm.faces if f.material_index==2],context='FACES'); bm.to_mesh(m); bm.free()
me.hide_render=True; me=fijo; mats=list(me.data.materials)
def ver(quienes,persona_,arch,ocultos=()):
    for k,os_ in capas.items():
        for o in os_: o.hide_render=k not in quienes
    me.hide_render=False
    for i in range(len(mats)): me.data.materials[i]=mats[i] if persona_ else H
    foto(sc,arch)
INV=bpy.data.materials.new('INV'); INV.use_nodes=True; nt=INV.node_tree; nt.nodes.clear(); a=nt.nodes.new('ShaderNodeBsdfTransparent'); b_=nt.nodes.new('ShaderNodeOutputMaterial'); nt.links.new(a.outputs[0],b_.inputs[0])
cama(cam,sc,0,.93,2.1,500,1000)
exec(open('tarj.py').read())
for k,an,su in (('gorro',.5,.25),('mascarilla',.5,.05),('lentes',.5,.12),('bata',.25,.05)): tarjeta(capas[k],f'tarj/{k}.png',an,su)
tarjeta(capas['guantes'],'tarj/guantes.png',0,.05)
b=caja_de(capas['guantes'])
g=capas['guantes']; ob=bpy.data.objects.new('manos',None)
a,b_=caja_de(g[:1]); fijo.hide_render=False
tarjeta([fijo],'tarj/nada.png',0,0) if 0 else None
for o in bpy.data.objects:
    if o.type in('MESH','CURVE'): o.hide_render=o is not fijo
c=(a+b_)/2; cama(cam,sc,c.x,c.z,(b_-a).z*1.35,512,512); foto(sc,'tarj/lavado.png')
