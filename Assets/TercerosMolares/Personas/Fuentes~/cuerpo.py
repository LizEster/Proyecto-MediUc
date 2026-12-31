import os,sys
SP='/private/tmp/claude-501/s/631256624877/scratchpad/'; q=sys.argv[-1]; POSE=os.environ['POSE']; sentado=POSE=='sentado'
if sys.argv[-1]=='diego':
    os.environ.update(BOCA='0'); os.chdir(SP+'humano'); exec(open(SP+'rb/diego_cuerpo_base.py').read()); q='diego'
    ro=aset('clothes','male_casualsuit06','Clothes'); za=aset('clothes','shoes06','Clothes'); os.chdir(SP+'rb')
    for mt,nt,p in princ(ro): # polera celeste, la de la foto
        t_=textura(nt); hs=nt.nodes.new('ShaderNodeSeparateColor'); hs.mode='HSV'; nt.links.new(t_.outputs[0],hs.inputs[0])
        uv=nt.nodes.new('ShaderNodeTexCoord'); sp=nt.nodes.new('ShaderNodeSeparateXYZ'); nt.links.new(uv.outputs['Object'],sp.inputs[0])
        mr=nt.nodes.new('ShaderNodeMapRange'); mr.inputs[1].default_value=.40; mr.inputs[2].default_value=.60; nt.links.new(hs.outputs[2],mr.inputs[0])
        bs=nt.nodes.new('ShaderNodeMapRange'); bs.inputs[1].default_value=.10; bs.inputs[2].default_value=.22; bs.inputs[3].default_value=1; bs.inputs[4].default_value=0; nt.links.new(hs.outputs[1],bs.inputs[0]); mm=nt.nodes.new('ShaderNodeMath'); mm.operation='MULTIPLY'; nt.links.new(mr.outputs[0],mm.inputs[0]); nt.links.new(bs.outputs[0],mm.inputs[1])
        mx=nt.nodes.new('ShaderNodeMix'); mx.data_type='RGBA'; mx.blend_type='MULTIPLY'; mx.inputs['B'].default_value=(.42,.68,.76,1); nt.links.new(mm.outputs[0],mx.inputs['Factor']); nt.links.new(t_.outputs[0],mx.inputs['A']); 
        # sin el logo naranjo de la polera
        cm=nt.nodes.new('ShaderNodeMath'); cm.operation='LESS_THAN'; cm.inputs[1].default_value=.30; nt.links.new(hs.outputs[0],cm.inputs[0]); cs=nt.nodes.new('ShaderNodeMath'); cs.operation='GREATER_THAN'; cs.inputs[1].default_value=.06; nt.links.new(hs.outputs[1],cs.inputs[0]); an_=nt.nodes.new('ShaderNodeMath'); an_.operation='MULTIPLY'; nt.links.new(cm.outputs[0],an_.inputs[0]); nt.links.new(cs.outputs[0],an_.inputs[1])
        zz=nt.nodes.new('ShaderNodeNewGeometry'); zs=nt.nodes.new('ShaderNodeSeparateXYZ'); 
        m2=nt.nodes.new('ShaderNodeMix'); m2.data_type='RGBA'; nt.links.new(an_.outputs[0],m2.inputs['Factor']); nt.links.new(mx.outputs['Result'],m2.inputs['A']); m2.inputs['B'].default_value=(.36,.56,.62,1); nt.links.new(m2.outputs['Result'],p.inputs['Base Color']); p.inputs['Roughness'].default_value=.85
    for o in list(bpy.data.objects):
        if o.type in('LIGHT','CAMERA'): bpy.data.objects.remove(o)
for f_ in ('eq.py','ropa.py'): exec(open(SP+'rb/'+f_).read())
h=SP+'rb'; q=sys.argv[-1]
sc,cam=nuevo(q!='diego')
if sys.argv[-1]=='diego':
    arm=RIG; N=dict(U='upperarm01.%s',F='lowerarm01.%s',Ha='wrist.%s',D='finger3-1.%s',T='upperleg01.%s',C='lowerleg01.%s',P='foot.%s',Cab='head',Cue='neck01',Pel='root',Cin='spine03')
    cuerpo=[o for o in bpy.data.objects if o.type=='MESH' and not o.hide_render]
else:
    arm,me=persona('Female_Adult_08__Female_Adult_08_facial.fbx','f008'); N=dict(U='Bip01 %s UpperArm',F='Bip01 %s Forearm',Ha='Bip01 %s Hand',D='Bip01 %s Finger2',T='Bip01 %s Thigh',C='Bip01 %s Calf',P='Bip01 %s Foot',Cab='Bip01 Head',Cue='Bip01 Neck',Pel='Bip01 Pelvis',Cin='Bip01 Spine'); cuerpo=[me]
    os.environ['SOLO']='cuerpo'+POSE; exec(open('largo.py').read())
    for k in ('AK_44_MouthSmileLeft','AK_45_MouthSmileRight'): me.data.shape_keys.key_blocks[k].value=.2
def hu(n,l=''): return arm.matrix_world@arm.pose.bones[N[n]%l if '%' in N[n] else N[n]].head
if sentado: giro(arm,N['Pel'],'X',-24)
if sentado:
    giro(arm,N['Cue'],'X',9); giro(arm,N['Cab'],'X',8)
for l in 'LR':
    n=lambda k:N[k]%l; x=1 if hu('U',l).x>0 else -1
    if sentado:
        apunta(arm,n('U'),n('F'),(x*.30,-.12,-1)); apunta(arm,n('F'),n('Ha'),(-x*.12,-1,-.12)); apunta(arm,n('Ha'),n('D'),(-x*.15,-1,-.22))
        apunta(arm,n('T'),n('C'),(x*.10,-1,.16)); apunta(arm,n('C'),n('P'),(x*.02,-.62,-.80))
    else:
        apunta(arm,n('U'),n('F'),(x*.19,.02,-1)); apunta(arm,n('F'),n('Ha'),(x*.08,-.14,-1)); apunta(arm,n('Ha'),n('D'),(x*.02,-.10,-1)); apunta(arm,n('T'),n('C'),(x*.05,-.01,-1)); apunta(arm,n('C'),n('P'),(x*.03,.05,-1))
bpy.context.view_layer.update()
# todo fijo en una sola lista de mallas ya posadas
fijos=[]
for o in cuerpo:
    m=posada(o); f=bpy.data.objects.new('f_'+o.name,m); sc.collection.objects.link(f); f['dom']=0; fijos.append((f,dominante(o,m),o.name)); o.hide_render=True
    for p in m.polygons: p.use_smooth=True
todos=[v.co for f,_,_ in fijos for v in f.data.vertices]; suelo=min(c.z for c in todos)
B0=max(fijos,key=lambda t:len(t[0].data.vertices) if ('Human' in t[2] and 'casual' not in t[2]) or q!='diego' else 0)
print('OBJ',[(n,len(f.data.vertices)) for f,_,n in fijos],'suelo',suelo,'alto',max(c.z for c in todos))
capas={}
if sys.argv[-1]=='diego':
    def junta(ok,pares):
        os_=[parte(f.data,lambda i,c,d=d:ok(d[i],c),'j',None) for f,d,_ in pares]; os_=[o for o in os_ if len(o.data.polygons)]
        for o in os_: o.data.materials.clear(); tapa(o)
        return une(*os_) if len(os_)>1 else os_[0]
    ropa_=[t for t in fijos if 'casualsuit' in t[2]]; zap=[t for t in fijos if 'shoes' in t[2]]; pelo=[t for t in fijos if 'short' in t[2] or 'hair' in t[2].lower()]
    # cubrecalzado
    cz=[]
    for x in(1,-1):
        c=junta(lambda d,c:c.x*x>0 and (c-hu('P','L' if hu('P','L').x*x>0 else 'R')).length<.30 and (c.z<suelo+.085 if not sentado else (c-hu('P','L' if hu('P','L').x*x>0 else 'R')).dot(Vector((0,-.80,.62)))>-.14 and (c-hu('P','L' if hu('P','L').x*x>0 else 'R')).dot(Vector((0,-.62,-.80)))>-.02),zap)
        hull=bmesh.new(); hull.from_mesh(c.data); r=bmesh.ops.convex_hull(hull,input=hull.verts); bmesh.ops.delete(hull,geom=list({g for g in r['geom_interior'] if isinstance(g,bmesh.types.BMVert)}),context='VERTS'); hull.to_mesh(c.data); hull.free()
        tx=bpy.data.textures.new('n','CLOUDS'); tx.noise_scale=.03
        mods(c,('REMESH',dict(mode='VOXEL',voxel_size=.006)),('SMOOTH',dict(factor=.6,iterations=6)),('DISPLACE',dict(strength=.010,mid_level=0)),('DISPLACE',dict(strength=.008,mid_level=.5,texture=tx))); aplica(c); c.data.materials.clear(); c.data.materials.append(liso('cubre',(.22,.50,.72),.7)); [setattr(p,'use_smooth',True) for p in c.data.polygons]; cz.append(c)
    capas['cubrecalzado']=cz
    # gorro
    ojz=hu('Cab').z; pv=[v.co.copy() for f,_,_ in pelo for v in f.data.vertices]; top=max(c.z for c in pv); up=(Vector((0,.10,1)) if not sentado else Vector((0,.22,1))).normalized(); h0=top-.098
    bm=bmesh.new(); cen=sum(pv,Vector())/len(pv); [bm.verts.new(c) for c in pv if (c-Vector((0,cen.y,h0))).dot(up)+(c.y-cen.y)*-.10>0]; r=bmesh.ops.convex_hull(bm,input=bm.verts); bmesh.ops.delete(bm,geom=list({g for g in r['geom_interior'] if isinstance(g,bmesh.types.BMVert)}),context='VERTS'); k=bpy.data.meshes.new('g'); bm.to_mesh(k); bm.free(); g=bpy.data.objects.new('gorro',k); sc.collection.objects.link(g)
    tx=bpy.data.textures.new('n','CLOUDS'); tx.noise_scale=.02
    mods(g,('REMESH',dict(mode='VOXEL',voxel_size=.005)),('SMOOTH',dict(factor=.6,iterations=8)),('DISPLACE',dict(strength=.013,mid_level=0)),('DISPLACE',dict(strength=.007,mid_level=.5,texture=tx)),('SMOOTH',dict(factor=.5,iterations=1))); aplica(g); g.data.materials.clear(); g.data.materials.append(liso('gorro',(.22,.50,.72),.8,bump=.4,esc=(90,90,30))); [setattr(p,'use_smooth',True) for p in g.data.polygons]; capas['gorro']=[g]
    # bata del paciente
    no=('head','neck','wrist','finger','metacarpal','foot','toe','lowerleg','eye','oris','jaw','tongue','special','temporalis','levator','orbicularis','risorius','oculi','lowerarm02')
    t=junta(lambda d,c:not any(k in d for k in no),[B0]+ropa_)
    pel=hu('Pel')
    if sentado:
        ps=[v.co.copy() for f,d,_ in ropa_ for i,v in enumerate(f.data.vertices) if 'upperleg' in d[i] or ('lowerleg01' in d[i] and (v.co-hu('C','L' if v.co.x*hu('C','L').x>0 else 'R')).length<.20)]
        bm=bmesh.new(); [bm.verts.new(c) for c in ps]; r=bmesh.ops.convex_hull(bm,input=bm.verts); bmesh.ops.delete(bm,geom=list({g for g in r['geom_interior'] if isinstance(g,bmesh.types.BMVert)}),context='VERTS'); k=bpy.data.meshes.new('f'); bm.to_mesh(k); bm.free(); f=bpy.data.objects.new('f',k); sc.collection.objects.link(f)
    else:
        y=pel.y-.03; f=tronco([(pel.z+.34,y,.150,.135),(pel.z+.12,y,.185,.175),(pel.z-.05,y,.205,.185),(pel.z-.25,y,.225,.188),(suelo+.46,y,.235,.185)])
    b_=une(t,f); tx=bpy.data.textures.new('n','CLOUDS'); tx.noise_scale=.10
    mods(b_,('REMESH',dict(mode='VOXEL',voxel_size=.010)),('SMOOTH',dict(factor=.6,iterations=9)),('DISPLACE',dict(strength=.017,mid_level=0)),('DISPLACE',dict(strength=.016,mid_level=.5,texture=tx)),('SMOOTH',dict(factor=.5,iterations=2))); aplica(b_)
    b_.data.materials.clear(); b_.data.materials.append(liso('batap',(.30,.58,.70),.85,bump=.55,esc=(26,26,5) if not sentado else (26,12,12))); [setattr(p,'use_smooth',True) for p in b_.data.polygons]; capas['bata']=[b_]
sil=[]
if sentado:
    tap=liso('tapiz',(.02,.27,.31),.38); blanco=liso('plast',(.80,.84,.86),.35); ac=liso('acero',(.45,.5,.53),.3)
    def losa(cen,tam,ang,mat,r=.05):
        bpy.ops.mesh.primitive_cube_add(size=1,location=cen,rotation=(ang,0,0)); o=bpy.context.object; o.scale=tam; bpy.ops.object.transform_apply(location=False,rotation=False,scale=True); mods(o,('BEVEL',dict(width=r,segments=6,limit_method='NONE'))); o.data.materials.append(mat); [setattr(p,'use_smooth',True) for p in o.data.polygons]; sil.append(o); return o
    P=hu('Pel'); cu=hu('Cue'); K=(hu('C','L')+hu('C','R'))/2; Pi=(hu('P','L')+hu('P','R'))/2; cb=hu('Cab')
    d=(cu-P); an=math.atan2(d.y,d.z); at=Vector((0,math.cos(an),-math.sin(an)))
    losa(P+d*.55+at*.185,(.52,.11,d.length*1.25),-an,tap); losa(cb+at*.175+Vector((0,.02,.09)),(.27,.09,.24),-an+.1,tap,.04)
    e=K-P; a2=math.atan2(-e.z,-e.y); losa(P+e*.45+Vector((0,0,-.135)),(.54,e.length*1.25,.11),a2,tap)
    c=Pi-K; a3=math.atan2(-c.z,-c.y); losa(K+c*.55+Vector((0,.085,-.075)),(.44,c.length*1.02,.09),a3,tap)
    for x in(1,-1): h=hu('F','L' if hu('F','L').x*x>0 else 'R'); w=hu('Ha','L' if hu('Ha','L').x*x>0 else 'R'); mm=(h+w)/2; losa((x*(abs(mm.x)+.02),mm.y+.02,mm.z-.075),(.085,.36,.05),0,blanco,.02); losa((x*(abs(mm.x)+.02),mm.y+.12,mm.z-.17),(.05,.06,.18),0,blanco,.015)
    base=P.z-.60; losa((0,P.y-.15,base+.03),(.50,.80,.06),0,blanco,.028); losa((0,P.y-.12,(base+P.z-.18)/2),(.22,.30,P.z-.18-base),0,blanco,.04)
    print('SILLA',base,suelo)
GI=math.radians(float(os.environ.get('GI','28'))) if sentado else 0
tb=(P.z-.60) if sentado else suelo
piv=bpy.data.objects.new('piv',None); sc.collection.objects.link(piv); cen=Vector((0,(hu('Pel').y-.12) if sentado else 0,tb)); piv.location=cen; bpy.context.view_layer.update()
for o in [f for f,_,_ in fijos]+[o for k in capas.values() for o in k]+sil: mw=o.matrix_world.copy(); o.parent=piv; o.matrix_parent_inverse=piv.matrix_world.inverted(); o.matrix_world=mw
piv.location=(0,0,0); piv.rotation_euler=(0,0,GI)
Ht=holdout(0); mats=[(f,list(f.data.materials)) for f in [f for f,_,_ in fijos]+sil]
def ver(ks,per,arch,vacio=False):
    for k,os_ in capas.items():
        for o in os_: o.hide_render=k not in ks
    for f,ms in mats:
        f.hide_render=vacio and f not in sil
        for i in range(len(ms)): f.data.materials[i]=ms[i] if per else Ht
    foto(sc,arch)
cama(cam,sc,0,.93,2.1,500 if not sentado else 700,1000)
if os.environ.get('VER'): ver([],True,f'eqs/ver_{q}_{POSE}.png'); ver(list(capas),True,f'eqs/ver_{q}_{POSE}z.png')
else:
    ver([],True,f'eqs/{q}_{POSE}.png')
    if sentado and q=='diego': ver([],True,'eqs/sillon.png',True)
    for k in capas: ver([k],False,f'eqs/{q}_{POSE}_{k}.png')
