import bpy,sys,os,math
from mathutils import Vector
from bl_ext.user_default.mpfb.services.humanservice import HumanService as H
from bl_ext.user_default.mpfb.services.targetservice import TargetService as T
from bl_ext.user_default.mpfb.services.locationservice import LocationService as L
D=L.get_user_data(); TG=L.get_mpfb_data('targets')
quien=sys.argv[-1]
P=dict(
 camila=dict(g=0.0,age=0.52,skin='young_caucasian_female/young_caucasian_female',hair=os.environ.get('PELO','long01'),brow=os.environ.get('CEJA','eyebrow001'),lash='eyelashes01',eye='brown',race=(0.15,0.80,0.05),w=0.5),
 diego=dict(g=1.0,age=0.45,skin='young_caucasian_male/young_caucasian_male',hair=os.environ.get('PELO','short02'),brow='eyebrow012',lash='eyelashes01',eye='brown',race=(0.15,0.75,0.10),w=0.48))[quien]
bpy.ops.wm.read_homefile(use_empty=True)
bpy.ops.preferences.addon_enable(module='bl_ext.user_default.mpfb')
m=T.get_default_macro_info_dict(); m.update(gender=P['g'],age=P['age'],weight=P['w'],proportions=1.0); m['race']=dict(asian=P['race'][0],caucasian=P['race'][1],african=P['race'][2])
b=H.create_human(macro_detail_dict=m,scale=0.1)
def tg(r,w):
    p=os.path.join(TG,r+'.target.gz'); assert os.path.exists(p),p; T.load_target(b,p,weight=w)
BOCA=float(os.environ.get('BOCA','1'))
E='expression/units/caucasian/'
for k,w in [('mouth-open',.7*BOCA),('mouth-retraction',.35*BOCA),('mouth-corner-puller',.42-.22*BOCA),('eyebrows-left-inner-up',.45 if quien=='camila' else .85),('eyebrows-right-inner-up',.45 if quien=='camila' else .85),('eyebrows-left-up',.2),('eyebrows-right-up',.2)]: tg(E+k,w)
for x_ in filter(None,os.environ.get('EXTRA','').split(',')): tg((E if x_.split(':')[0].startswith(('eye','mouth')) else 'cheek/')+x_.split(':')[0],float(x_.split(':')[1]))
R=[('eyes/%s-eye-scale-incr',.2),('eyes/%s-eye-bag-decr',.6),('cheek/%s-cheek-bones-incr',.15),('cheek/%s-cheek-volume-incr',.1)] if quien=='camila' else [('eyes/%s-eye-scale-incr',.4),('eyes/%s-eye-bag-decr',.8),('eyes/%s-eye-corner2-up',.35),('cheek/%s-cheek-bones-incr',.45),('cheek/%s-cheek-volume-decr',.3),('cheek/%s-cheek-trans-up',.4)]
for k,w in R:
    for l in 'lr': tg(k%l,w)
# tercio inferior más corto y menos salido
F=[('mouth/mouth-trans-backward',.75),('head/head-fat-decr',.45),('mouth/mouth-trans-up',.55),('chin/chin-height-decr',.2),('chin/chin-prominent-incr',.45),('nose/nose-scale-vert-decr',.30),('nose/nose-hump-decr',.35),('mouth/mouth-philtrum-volume-decr',.3)]
if quien=='camila': F+=[('forehead/forehead-scale-vert-decr',.9),('nose/nose-scale-horiz-decr',.55),('nose/nose-width1-decr',.3),('nose/nose-width2-decr',.35),('nose/nose-point-width-decr',.5),('nose/nose-point-up',.35),('nose/nose-flaring-decr',.4),('nose/nose-scale-depth-decr',.25),('mouth/mouth-scale-horiz-incr',.15),('mouth/mouth-lowerlip-volume-incr',.5),('mouth/mouth-upperlip-volume-incr',.45),('head/head-oval',.8),('chin/chin-width-decr',.45),('head/head-scale-horiz-decr',.35),('chin/chin-triangle',.3)]
else: F+=[('nose/nose-scale-horiz-decr',.55),('nose/nose-width1-decr',.35),('nose/nose-width2-decr',.35),('nose/nose-point-width-decr',.45),('nose/nose-point-up',.2),('nose/nose-flaring-decr',.35),('nose/nose-scale-depth-decr',.2),('chin/chin-width-incr',.35),('chin/chin-bones-incr',.4),('mouth/mouth-upperlip-volume-incr',.2),('mouth/mouth-lowerlip-volume-incr',.2),('head/head-scale-horiz-decr',.2)]
V=os.environ.get('V','C')
if quien.startswith('camila'):
    base=[('mouth/mouth-trans-backward',.4),('mouth/mouth-trans-up',.2),('chin/chin-prominent-incr',.2),('nose/nose-scale-horiz-decr',.4),('nose/nose-point-width-decr',.35),('nose/nose-point-up',.25),('nose/nose-hump-decr',.4),('nose/nose-scale-vert-decr',.15),('mouth/mouth-lowerlip-volume-incr',.4),('mouth/mouth-upperlip-volume-incr',.4),('mouth/mouth-scale-horiz-incr',.25),('forehead/forehead-scale-vert-decr',1.0)]
    F=base+{'A':[('head/head-oval',.3)],
     'B':[('head/head-oval',.5),('head/head-scale-horiz-decr',.5),('forehead/forehead-temple-decr',.6)],
     'C':[('head/head-oval',.4),('head/head-scale-horiz-decr',.3),('chin/chin-width-incr',.25),('forehead/forehead-temple-decr',.5)],
     'D':[('head/head-round',.3),('head/head-scale-horiz-decr',.4),('forehead/forehead-temple-decr',.4)]}[V]
for k,w in F: tg(k,w)
H.set_character_skin(f"{D}/skins/{P['skin']}.mhmat",b,skin_type='MAKESKIN')
def aset(tipo,n,t,mat='MAKESKIN'): return H.add_mhclo_asset(f"{D}/{tipo}/{n}/{n}.mhclo",b,asset_type=t,subdiv_levels=0,material_type=mat)
eye=aset('eyes','high-poly','Eyes'); aset('eyebrows',P['brow'],'Eyebrows'); aset('eyelashes',P['lash'],'Eyelashes'); aset('teeth','teeth_base','Teeth'); aset('tongue','tongue01','Tongue'); aset('hair',P['hair'],'Hair')
img=bpy.data.images.load(f"{D}/eyes/materials/{P['eye']}_eye.png")
for s in eye.material_slots:
    print('EYE',s.material.name,[n.type for n in s.material.node_tree.nodes])
    for n in s.material.node_tree.nodes:
        if n.type=='TEX_IMAGE': n.image=img

# --- piel, ojos, pelo
def princ(o): 
    for sl in o.material_slots:
        nt=sl.material.node_tree
        for n in nt.nodes:
            if n.type=='BSDF_PRINCIPLED': yield sl.material,nt,n
def textura(nt): return next(n for n in nt.nodes if n.type=='TEX_IMAGE')
for mt,nt,p in princ(b):
    t=textura(nt); hs=nt.nodes.new('ShaderNodeHueSaturation'); hs.inputs['Saturation'].default_value=(.94 if quien=='camila' else .97); hs.inputs['Value'].default_value=.86
    nt.links.new(t.outputs[0],hs.inputs['Color'])
    mul=nt.nodes.new('ShaderNodeMix'); mul.data_type='RGBA'; mul.blend_type='MULTIPLY'; mul.inputs[0].default_value=1; mul.inputs[7].default_value=(1,.90,.84,1) if quien=='camila' else (.97,.90,.84,1)
    nt.links.new(hs.outputs[0],mul.inputs[6]); nt.links.new(mul.outputs[2],p.inputs['Base Color'])
    p.inputs['Roughness'].default_value=.54; p.inputs['Subsurface Weight'].default_value=.10; p.inputs['Subsurface Radius'].default_value=(.012,.004,.002); p.inputs['Subsurface Scale'].default_value=1; p.inputs['Specular IOR Level'].default_value=.45
    tc=nt.nodes.new('ShaderNodeTexCoord'); alt=[]
    for sc_,fz in ((900,.35),(260,.25)):
        v=nt.nodes.new('ShaderNodeTexVoronoi' if sc_==900 else 'ShaderNodeTexNoise'); v.inputs['Scale'].default_value=sc_; nt.links.new(tc.outputs['Object'],v.inputs['Vector']); alt.append(v.outputs[0])
    mm=nt.nodes.new('ShaderNodeMath'); mm.operation='ADD'; nt.links.new(alt[0],mm.inputs[0]); nt.links.new(alt[1],mm.inputs[1])
    bp=nt.nodes.new('ShaderNodeBump'); bp.inputs['Strength'].default_value=.10; bp.inputs['Distance'].default_value=.0006; nt.links.new(mm.outputs[0],bp.inputs['Height']); nt.links.new(bp.outputs[0],p.inputs['Normal'])
for mt,nt,p in princ(eye):
    t=textura(nt); g=nt.nodes.new('ShaderNodeGamma'); g.inputs[1].default_value=1.0; hs=nt.nodes.new('ShaderNodeHueSaturation'); hs.inputs['Hue'].default_value=.51; hs.inputs['Saturation'].default_value=.75; hs.inputs['Value'].default_value=1.15
    nt.links.new(t.outputs[0],hs.inputs['Color']); nt.links.new(hs.outputs[0],p.inputs['Base Color']); p.inputs['Roughness'].default_value=.06; p.inputs['Coat Weight'].default_value=1; p.inputs['Coat Roughness'].default_value=.02
for o in bpy.data.objects:
    if 'hair' in o.name or P['hair'] in o.name or P['brow'] in o.name:
        for mt,nt,p in princ(o):
            t=textura(nt); hs=nt.nodes.new('ShaderNodeHueSaturation'); hs.inputs['Value'].default_value=.55 if P['hair'] in o.name else (.9 if quien.startswith('camila') else .5); hs.inputs['Saturation'].default_value=.95
            if P['hair']=='long01':
                bw=nt.nodes.new('ShaderNodeRGBToBW'); nt.links.new(t.outputs[0],bw.inputs[0]); cr=nt.nodes.new('ShaderNodeValToRGB'); nt.links.new(bw.outputs[0],cr.inputs[0])
                cr.color_ramp.elements[0].color=(.012,.006,.004,1); cr.color_ramp.elements[1].color=(.42,.22,.13,1); cr.color_ramp.elements[1].position=.75
                nt.links.new(cr.outputs[0],p.inputs['Base Color']); p.inputs['Roughness'].default_value=.62; p.inputs['Specular IOR Level'].default_value=.12; continue
            nt.links.new(t.outputs[0],hs.inputs['Color']); nt.links.new(hs.outputs[0],p.inputs['Base Color']); p.inputs['Roughness'].default_value=.72; p.inputs['Specular IOR Level'].default_value=.25
    if 'teeth' in o.name:
        for mt,nt,p in princ(o): p.inputs['Roughness'].default_value=.18; t=textura(nt); mx=nt.nodes.new('ShaderNodeMix'); mx.data_type='RGBA'; mx.blend_type='MULTIPLY'; mx.inputs[0].default_value=1; mx.inputs[7].default_value=(1,.94,.84,1); nt.links.new(t.outputs[0],mx.inputs[6]); nt.links.new(mx.outputs[2],p.inputs['Base Color']); p.inputs['Subsurface Weight'].default_value=.15; p.inputs['Subsurface Radius'].default_value=(.004,.003,.002)
        import bmesh; bm=bmesh.new(); bm.from_mesh(o.data); vis=set(); isl=[]
        for v in bm.verts:
            if v in vis: continue
            pila=[v]; vis.add(v); g=[v]
            while pila:
                for e in pila.pop().link_edges:
                    for w in e.verts:
                        if w not in vis: vis.add(w); pila.append(w); g.append(w)
            isl.append(g)
        zz=[sum(v.co.z for v in g)/len(g) for g in isl]; me_=(max(zz)+min(zz))/2; print('DIENTES',len(isl),[(len(g),round(z,3)) for g,z in zip(isl,zz)][:12],me_)
        for g,z in zip(isl,zz):
            for v in g: v.co.z+= -.0075 if z>me_ else -.0025; v.co.y+=.0025
        mayor=max(isl,key=len); ds=[v.co.z for g in isl if g is not mayor for v in g]; zmin=min(ds); fr=min(v.co.y for g in isl if g is not mayor for v in g)
        for v in mayor:
            if v.co.z<zmin+.007: v.co.y=max(v.co.y,fr+.016)
            v.co.z=max(v.co.z,zmin-.001)
        bm.to_mesh(o.data); bm.free()
        for f in o.data.polygons: f.use_smooth=True
        sm=o.modifiers.new('s','SUBSURF'); sm.levels=1; sm.render_levels=1
    if 'tongue' in o.name:
        for mt,nt,p in princ(o): p.inputs['Roughness'].default_value=.3
        dg=bpy.context.evaluated_depsgraph_get()
        co=[v.co.copy() for v in o.data.vertices]; c0=sum(co,Vector())/len(co); at=max(v.y for v in co)
        for v in o.data.vertices: v.co=Vector((v.co.x*.9, at+(v.co.y-at)*.86, c0.z+(v.co.z-c0.z)*.6+.001))
        sm=o.modifiers.new('s','SUBSURF'); sm.levels=2; sm.render_levels=2
if quien.startswith('camila'):
    pe=next(o for o in bpy.data.objects if P['hair'] in o.name); ez=sum(v.co.z for v in eye.data.vertices)/len(eye.data.vertices); ey=sum(v.co.y for v in eye.data.vertices)/len(eye.data.vertices)
    for v in pe.data.vertices:
        k=max(0,min(1,(ey+.075-v.co.y)/.06))*max(0,min(1,(v.co.z-ez-.02)/.04)); v.co.z-=.002*k; pass
    sw=pe.modifiers.new('fuera','SHRINKWRAP'); sw.target=b; sw.wrap_mode='OUTSIDE'; sw.wrap_method='NEAREST_SURFACEPOINT'; sw.offset=.0045; ss=pe.modifiers.new('sub','SUBSURF'); ss.levels=1; ss.render_levels=1
    for f in pe.data.polygons: f.use_smooth=True
s=b.modifiers.new('sub','SUBSURF'); s.levels=1; s.render_levels=2
dgx=bpy.context.evaluated_depsgraph_get(); te=next(o for o in bpy.data.objects if 'teeth' in o.name).evaluated_get(dgx); tv=[v.co for v in te.data.vertices]
fy=min(v.y for v in tv); z0,z1=min(v.z for v in tv),max(v.z for v in tv); ax=max(abs(v.x) for v in tv)
le=next(o for o in bpy.data.objects if 'tongue' in o.name)
for v in le.data.vertices: v.co.z=max(v.co.z,z0+.004); v.co.y=max(v.co.y,fy+.018)
msk=b.modifiers[0]; msk.show_viewport=False; s.show_viewport=False; dgx=bpy.context.evaluated_depsgraph_get(); bo=b.evaluated_get(dgx).data
bk=b.data.materials[0].copy(); bk.name='Boca'; b.data.materials.append(bk); k=len(b.data.materials)-1
for n in list(bk.node_tree.nodes):
    if n.type=='BSDF_PRINCIPLED':
        for l in list(n.inputs['Base Color'].links): bk.node_tree.links.remove(l)
        n.inputs['Base Color'].default_value=(.16,.022,.02,1); n.inputs['Roughness'].default_value=.35
for f in bo.polygons:
    q=f.center
    if q.y>fy+.003 and (q.z>z0+.006 or q.y>fy+.016) and q.y<fy+.10 and z0-.001<q.z<z1+.012 and abs(q.x)<ax*.98 and f.normal.dot(q-Vector((0,fy+.035,(z0+z1)/2)))<0: b.data.polygons[f.index].material_index=k
msk.show_viewport=True; s.show_viewport=True
def material(n,col,r=.6,tel=0,met=0):
    mt=bpy.data.materials.new(n); mt.use_nodes=True; p=mt.node_tree.nodes['Principled BSDF']; p.inputs['Base Color'].default_value=(*col,1); p.inputs['Roughness'].default_value=r; p.inputs['Metallic'].default_value=met
    if tel:
        nt=mt.node_tree; tc=nt.nodes.new('ShaderNodeTexCoord'); h=None
        for esc,f in ((14,1),(420,.12)):
            nz=nt.nodes.new('ShaderNodeTexNoise'); nz.inputs['Scale'].default_value=esc; nz.inputs['Detail'].default_value=3; nt.links.new(tc.outputs['Object'],nz.inputs['Vector'])
            bp=nt.nodes.new('ShaderNodeBump'); bp.inputs['Strength'].default_value=tel*(1 if esc==14 else .3); bp.inputs['Distance'].default_value=.012 if esc==14 else .0008
            nt.links.new(nz.outputs[0],bp.inputs['Height']); 
            if h: nt.links.new(h.outputs[0],bp.inputs['Normal'])
            h=bp
        nt.links.new(h.outputs[0],p.inputs['Normal'])
    return mt
# --- ropa: una capa por fuera del cuerpo
def capa(nombre,cond,sep,mat,suave=12):
    dg=bpy.context.evaluated_depsgraph_get(); q=[(x,x.show_viewport) for x in b.modifiers]
    s.show_viewport=False; dg.update(); me=bpy.data.meshes.new_from_object(b.evaluated_get(dg)); s.show_viewport=True
    o=bpy.data.objects.new(nombre,me); bpy.context.scene.collection.objects.link(o); me.materials.clear(); me.materials.append(mat)
    import bmesh; bm=bmesh.new(); bm.from_mesh(me); bm.normal_update()
    bmesh.ops.delete(bm,geom=[v for v in bm.verts if not cond(v.co)],context='VERTS'); bm.normal_update()
    isl=[]; vis=set()
    for v in bm.verts:
        if v in vis: continue
        pila=[v]; vis.add(v); g=[v]
        while pila:
            for e in pila.pop().link_edges:
                for w in e.verts:
                    if w not in vis: vis.add(w); pila.append(w); g.append(w)
        isl.append(g)
    isl.sort(key=len); bmesh.ops.delete(bm,geom=[v for g in isl[:-1] for v in g],context='VERTS'); bm.normal_update()
    nn={v:v.normal.copy() for v in bm.verts}
    for v in bm.verts: v.co+=nn[v]*(sep(v.co) if callable(sep) else sep)
    bm.to_mesh(me); bm.free()
    for f in me.polygons: f.use_smooth=True
    x=o.modifiers.new('sm','SMOOTH'); x.iterations=suave; x.factor=.5
    x=o.modifiers.new('sol','SOLIDIFY'); x.thickness=.004; x.offset=1
    x=o.modifiers.new('sub','SUBSURF'); x.levels=1; x.render_levels=2
    return o
dg=bpy.context.evaluated_depsgraph_get(); ev=eye.evaluated_get(dg); vs=[ev.matrix_world@v.co for v in ev.data.vertices]; ojo=sum(vs,Vector())/len(vs)
ropa=material('Ropa',(.40,.26,.42) if quien=='camila' else (.30,.60,.68),.85,.35)
cuello=ojo.z-(.175 if quien=='camila' else .19)
capa('Bata',lambda c:c.z<cuello+.10*min(1,max(0,(c.y-ojo.y-.02)/.10))-.012 and c.z>ojo.z-.75 and abs(c.x)<.34,.009,ropa)
# cámara, consulta y luces
import bmesh
c=ojo; sc=bpy.context.scene
def caja(n,p,t,mat,r=.02,rot=0):
    bpy.ops.mesh.primitive_cube_add(size=1,location=p); o=bpy.context.object; o.name=n; o.scale=t; o.rotation_euler.x=rot; bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    m_=o.modifiers.new('b','BEVEL'); m_.width=r; m_.segments=6
    for f in o.data.polygons: f.use_smooth=True
    o.data.materials.append(mat); return o
tapiz=material('Tapiz',(.045,.28,.33),.38); blanco=material('Mueble',(.80,.83,.84),.35); pared=material('Pared',(.70,.76,.78),.8); gris=material('Gris',(.35,.40,.43),.3,0,.6)
at=.105
caja('Cabezal',(0,c.y+at+.10,c.z+.01),(.27,.09,.26),tapiz,.042); caja('Respaldo',(0,c.y+at+.13,c.z-.52),(.56,.12,.66),tapiz,.055)
caja('PernoA',(-.05,c.y+at+.12,c.z-.16),(.018,.02,.14),gris,.005); caja('PernoB',(.05,c.y+at+.12,c.z-.16),(.018,.02,.14),gris,.005)
caja('Pared',(0,c.y+3.0,c.z),(9,.1,5),pared,.01)
for k in range(4): 
    caja('Mueble%d'%k,(-1.75+k*.72,c.y+2.55,c.z-.75),(.70,.6,.9),blanco,.012); caja('Alto%d'%k,(-1.75+k*.72,c.y+2.7,c.z+.62),(.70,.35,.55),blanco,.012); caja('Tirador%d'%k,(-1.75+k*.72,c.y+2.22,c.z-.45),(.3,.03,.02),gris,.005)
caja('Cubierta',(-.67,c.y+2.5,c.z-.28),(2.95,.7,.05),gris,.01)
cam=bpy.data.objects.new('c',bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera=cam; cam.data.lens=98
tgt=c+Vector((0,0,-.04)); cam.location=tgt+Vector((.10,-1.02,.06)); cam.rotation_euler=(tgt-cam.location).to_track_quat('-Z','Y').to_euler()
cam.data.dof.use_dof=True; cam.data.dof.focus_distance=(cam.location-(c+Vector((0,-.02,-.03)))).length; cam.data.dof.aperture_fstop=5
def luz(p,e,t,col=(1,1,1),q=None):
    l=bpy.data.lights.new('l','AREA'); l.energy=e; l.size=t; l.color=col; o=bpy.data.objects.new('l',l); q=tgt if q is None else q; o.location=q+Vector(p); o.rotation_euler=(-Vector(p)).to_track_quat('-Z','Y').to_euler(); sc.collection.objects.link(o)
luz((-.55,-.75,.6),9,.45,(1,.95,.89)); luz((.8,-.6,.1),3.2,.8,(.88,.95,1)); luz((.35,.7,.65),7,.35,(1,.98,.95)); luz((0,-1.2,1.4),60,2.5,(1,1,1),c+Vector((0,2,0)))
w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(.72,.80,.84,1); w.node_tree.nodes['Background'].inputs[1].default_value=.45
sc.render.engine='BLENDER_EEVEE'
sc.view_settings.view_transform='AgX'; sc.view_settings.look='AgX - Medium High Contrast'; sc.render.resolution_x=1000; sc.render.resolution_y=900
if os.environ.get('PLACA'):
    exec(open('placa.py').read())
    le_=next(o for o in bpy.data.objects if 'teeth' in o.name); dg=bpy.context.evaluated_depsgraph_get(); tv=[v.co for v in le_.evaluated_get(dg).data.vertices]
    bz=ojo.z-.071; by=min(v.y for v in tv); bo_=Vector((0,by,bz)); print('BOCA',bo_,ojo)
    if os.environ.get('CERRADA'):
        for o in bpy.data.objects:
            if 'teeth' in o.name or 'tongue' in o.name: o.hide_render=True
    n_='placas/'+quien+'_'+os.environ['PLACA']
    if os.environ['PLACA']=='globo':
        for o in bpy.data.objects:
            if o.type=='MESH' and o!=eye and not o.name.startswith('Pared'): o.hide_render=True
        for mt,nt,p in princ(eye): p.inputs['Coat Weight'].default_value=0; p.inputs['Specular IOR Level'].default_value=0
    if os.environ['PLACA'] in('flujo','flujob'):
        exec(open('flujo.py').read()); ks=b.data.shape_keys.key_blocks; A=[v.co.copy() for v in b.data.shape_keys.reference_key.data]; base=[v.copy() for v in A]
        for k_ in ks[1:]:
            for i,v in enumerate(k_.data): A[i]+=(v.co-base[i])*k_.value
        antes=set(k_.name for k_ in ks); 
        for x_ in os.environ['EXTRA2'].split(','): tg((E if x_.split(':')[0].startswith(('eye','mouth')) else 'cheek/')+x_.split(':')[0],float(x_.split(':')[1]))
        ks=b.data.shape_keys.key_blocks; B=[v.copy() for v in base]
        for k_ in ks[1:]:
            for i,v in enumerate(k_.data): B[i]+=(v.co-base[i])*k_.value
        for k_ in ks[1:]:
            if k_.name not in antes: k_.value=0
        guardar_flujo(b,A,B,b.matrix_world.to_3x3()); placa(n_,bo_,ojo.z,True); sys.exit()
    if os.environ['PLACA'] in('relieve','masc25','masc50'):
        exec(open('relieve.py').read()); relieve([o for o in bpy.data.objects if o.type=='MESH' and not any(k in o.name for k in('Cabezal','Respaldo','Perno','Pared','Mueble','Alto','Tirador','Cubierta'))],by,bz,ojo.z,eye); os.environ['PLACA']='rel'
        placa(n_,bo_,ojo.z,True); sys.exit()
    if os.environ['PLACA']=='mascara':
        for o in bpy.data.objects:
            if o.type!='MESH': continue
            for sl in o.material_slots:
                nt=sl.material.node_tree if sl.material else None
                if not nt: continue
                e=nt.nodes.new('ShaderNodeEmission'); e.inputs[0].default_value=(1,1,1,1) if (o==b and sl.material.name!='Boca') else (0,0,0,1); out=next(x for x in nt.nodes if x.type=='OUTPUT_MATERIAL')
                if o!=b and not o.name.startswith(('Bata','Cabezal','Respaldo','Perno','Pared','Mueble','Alto','Tirador','Cubierta')): 
                    p=next((x for x in nt.nodes if x.type=='BSDF_PRINCIPLED'),None)
                    for x in nt.nodes:
                        if x.type=='BSDF_PRINCIPLED': x.inputs['Base Color'].default_value=(0,0,0,1); [nt.links.remove(l) for l in list(x.inputs['Base Color'].links)]; x.inputs['Specular IOR Level'].default_value=0; x.inputs['Coat Weight'].default_value=0
                else: nt.links.new(e.outputs[0],out.inputs[0])
        for o in list(bpy.data.objects):
            if o.type=='LIGHT': o.hide_render=True
        w.node_tree.nodes['Background'].inputs[1].default_value=0
        placa(n_,bo_,ojo.z,True)
    else: placa(n_,bo_,ojo.z)
    sys.exit()
camila_=quien; quien+=os.environ.get('SUF','')
suf='' if BOCA else '_c'
if not BOCA:
    for o in bpy.data.objects:
        if 'teeth' in o.name or 'tongue' in o.name: o.hide_render=True
for n_,a in (('',.1),('_l',.95)):
    cam.location=tgt+Vector((math.sin(a)*1.02,-math.cos(a)*1.02,.05)); cam.rotation_euler=(tgt-cam.location).to_track_quat('-Z','Y').to_euler(); cam.data.dof.focus_distance=.985
    sc.render.filepath=os.path.abspath(f'{quien}{suf}{n_}.png'); bpy.ops.render.render(write_still=True)
if not BOCA: sys.exit()
bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(f'{quien}.blend'))
