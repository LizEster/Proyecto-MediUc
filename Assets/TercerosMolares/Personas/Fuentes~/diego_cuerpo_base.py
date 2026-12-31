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
[tg(k_,w_) for k_,w_ in (('torso/torso-scale-horiz-decr',.55),('torso/torso-vshape-decr',.3),('torso/torso-muscle-dorsi-decr',.4)) if os.path.exists(os.path.join(TG,k_+'.target.gz')) and not print('SI',k_)]
RIG=H.add_builtin_rig(b,'default')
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