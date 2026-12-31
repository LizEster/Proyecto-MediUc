import bpy,sys,os,math
from mathutils import Vector
n=sys.argv[-1]; h=os.path.abspath('.')
bpy.ops.wm.open_mainfile(filepath=os.path.abspath('../humano/diego.blend'))
for o in list(bpy.data.objects):
    if o.name.startswith('Human') or o.name=='Bata': bpy.data.objects.remove(o)
c0=None
bpy.ops.import_scene.fbx(filepath=f'm/Female_Adult_{n}__Female_Adult_{n}_facial.fbx')
arm=next(o for o in bpy.data.objects if o.type=='ARMATURE'); me=next(o for o in bpy.data.objects if o.type=='MESH' and 'hipoly' in o.name)
def K(k,v): me.data.shape_keys.key_blocks[k].value=v
for m in me.data.materials:
    t=m.name.split('_')[1].split('.')[0]; nt=m.node_tree; nt.nodes.clear(); out=nt.nodes.new('ShaderNodeOutputMaterial'); p=nt.nodes.new('ShaderNodeBsdfPrincipled'); nt.links.new(p.outputs[0],out.inputs[0])
    a=nt.nodes.new('ShaderNodeTexImage'); a.image=bpy.data.images.load(f'{h}/m/f0{n}_{t}_color.tga'); nt.links.new(a.outputs[0],p.inputs['Base Color'])
    p.inputs['Roughness'].default_value=dict(head=.5,body=.75,opacity=.8)[t]; p.inputs['Specular IOR Level'].default_value=dict(head=.35,body=.15,opacity=.05)[t]
    if t=='head':
        bw=nt.nodes.new('ShaderNodeRGBToBW'); nt.links.new(a.outputs[0],bw.inputs[0]); mr=nt.nodes.new('ShaderNodeMapRange'); mr.inputs[1].default_value=.05; mr.inputs[2].default_value=.2; mr.inputs[3].default_value=.03; mr.inputs[4].default_value=.35; nt.links.new(bw.outputs[0],mr.inputs[0]); nt.links.new(mr.outputs[0],p.inputs['Specular IOR Level'])
        p.inputs['Subsurface Weight'].default_value=.12; p.inputs['Subsurface Radius'].default_value=(.012,.004,.002); p.inputs['Subsurface Scale'].default_value=1
        b=nt.nodes.new('ShaderNodeTexImage'); b.image=bpy.data.images.load(f'{h}/m/f0{n}_head_normal.tga'); b.image.colorspace_settings.name='Non-Color'; nm=nt.nodes.new('ShaderNodeNormalMap'); nm.inputs[0].default_value=.8; nt.links.new(b.outputs[0],nm.inputs[1]); nt.links.new(nm.outputs[0],p.inputs['Normal'])
    if t=='opacity': nt.links.new(a.outputs[1],p.inputs['Alpha'])
from mathutils import Matrix
for b,sg in (('Bip01 L UpperArm',1),('Bip01 R UpperArm',-1)):
    pb=arm.pose.bones[b]; W=arm.matrix_world@pb.matrix; q=W.translation.copy(); x=1 if q.x>0 else -1
    pb.matrix=arm.matrix_world.inverted()@Matrix.Translation(q)@Matrix.Rotation(x*math.radians(38),4,'Y')@Matrix.Translation(-q)@W; bpy.context.view_layer.update()
pass
bpy.context.view_layer.update()
exec(open('largo.py').read())
eye=(arm.matrix_world@arm.pose.bones['Bip01 LEye'].head+arm.matrix_world@arm.pose.bones['Bip01 REye'].head)/2
print('OJO',eye, 'frente', (arm.matrix_world@arm.pose.bones['Bip01 MNose'].head)-eye)
cam=bpy.context.scene.camera; sc=bpy.context.scene
# llevar el sillón y las luces a la altura de ella
g=Vector((0,-.113,0)); ref=next(o for o in bpy.data.objects if o.name=='Cabezal').location; d=Vector((ref.x,ref.y-.205,ref.z-.01))
arm.location+=d-eye+Vector((0,-.03,0)); bpy.context.view_layer.update(); eye=d+Vector((0,-.03,0))
tgt=eye+Vector((0,0,-.02)); cam.data.lens=88; cam.data.dof.use_dof=False; sc.render.resolution_x=820; sc.render.resolution_y=760
sc.render.resolution_x=600; sc.render.resolution_y=620
print('CAM',cam.parent,[k.type for k in cam.constraints],tgt,[o.matrix_world.translation[:] for o in (arm,)],d); from mathutils import Euler; print('BB',sum((ca.matrix_world@v.co for v in ca.data.vertices),Vector())/len(ca.data.vertices), arm.matrix_world@arm.pose.bones['Bip01 LEye'].head)
exec(open('aplasta2.py').read())
exec(open('choque.py').read())
exec(open('../humano/placa.py').read())
PL=os.environ['PLACA']
for k in me.data.shape_keys.key_blocks: k.value=0
EST=dict(cerrada={'AK_44_MouthSmileLeft':.2,'AK_45_MouthSmileRight':.2},abierta={'AK_25_JawOpen':.75},inflada={'AK_06_CheekPuff':.9,'AK_38_MouthPucker':.25},parpadeo={'AK_44_MouthSmileLeft':.2,'AK_45_MouthSmileRight':.2,'AK_09_EyeBlinkLeft':1,'AK_10_EyeBlinkRight':1},mascara={'AK_44_MouthSmileLeft':.2,'AK_45_MouthSmileRight':.2})
if PL.startswith('ojo'): EST[PL]={'AK_44_MouthSmileLeft':.2,'AK_45_MouthSmileRight':.2,'AK_09_EyeBlinkLeft':int(PL[3:])/100,'AK_10_EyeBlinkRight':int(PL[3:])/100}
if PL.startswith('masc') and PL!='mascara': EST[PL]=dict(EST['cerrada']); EST[PL].update({'AK_09_EyeBlinkLeft':int(PL[4:])/100,'AK_10_EyeBlinkRight':int(PL[4:])/100})
if PL in('relieve','globo','flujo','flujob'): EST[PL]=EST['cerrada']
for k,v in EST[PL].items(): K(k,v)
q=[arm.matrix_world@arm.pose.bones[b].head for b in ('Bip01 LMouthCorner','Bip01 RMouthCorner','Bip01 MUpperLip')]; bz=(q[0].z+q[1].z)/2; by=q[2].y; print('BOCA',q,eye)
if PL=='abierta':
    nt=me.data.materials[1].node_tree; tx=next(x for x in nt.nodes if x.type=='TEX_IMAGE' and 'cabeza' in x.image.filepath); p=next(x for x in nt.nodes if x.type=='BSDF_PRINCIPLED')
    uv=nt.nodes.new('ShaderNodeUVMap'); sp=nt.nodes.new('ShaderNodeSeparateXYZ'); nt.links.new(uv.outputs[0],sp.inputs[0])
    m1=nt.nodes.new('ShaderNodeMath'); m1.operation='LESS_THAN'; m1.inputs[1].default_value=.18; nt.links.new(sp.outputs[0],m1.inputs[0]); m2=nt.nodes.new('ShaderNodeMath'); m2.operation='LESS_THAN'; m2.inputs[1].default_value=.40; nt.links.new(sp.outputs[1],m2.inputs[0])
    m3=nt.nodes.new('ShaderNodeMath'); m3.operation='MULTIPLY'; nt.links.new(m1.outputs[0],m3.inputs[0]); nt.links.new(m2.outputs[0],m3.inputs[1]); m4=nt.nodes.new('ShaderNodeMath'); m4.operation='MULTIPLY'; m4.inputs[1].default_value=.9; nt.links.new(m3.outputs[0],m4.inputs[0])
    nt.links.new(tx.outputs[0],p.inputs['Emission Color']); nt.links.new(m4.outputs[0],p.inputs['Emission Strength'])
if PL=='mascara':
    for o in bpy.data.objects:
        if o.type=='LIGHT': o.hide_render=True
        if o.type!='MESH': continue
        for sl in o.material_slots:
            nt=sl.material.node_tree if sl.material else None
            if not nt: continue
            out=next(x for x in nt.nodes if x.type=='OUTPUT_MATERIAL'); e=nt.nodes.new('ShaderNodeEmission'); e.inputs[0].default_value=(0,0,0,1)
            if o==me and sl.material==me.data.materials[1]:
                tx=next(x for x in nt.nodes if x.type=='TEX_IMAGE' and 'cabeza' in x.image.filepath); bw=nt.nodes.new('ShaderNodeRGBToBW'); mr=nt.nodes.new('ShaderNodeMapRange'); mr.inputs[1].default_value=.10; mr.inputs[2].default_value=.24; nt.links.new(tx.outputs[0],bw.inputs[0]); nt.links.new(bw.outputs[0],mr.inputs[0]); nt.links.new(mr.outputs[0],e.inputs[0])
            if o==me and sl.material==me.data.materials[2]:
                p=next(x for x in nt.nodes if x.type=='BSDF_PRINCIPLED'); [nt.links.remove(l) for l in list(p.inputs['Base Color'].links)]; p.inputs['Base Color'].default_value=(0,0,0,1); p.inputs['Specular IOR Level'].default_value=0
            else: nt.links.new(e.outputs[0],out.inputs[0])
    bpy.context.scene.world.node_tree.nodes['Background'].inputs[1].default_value=0
if PL=='relieve' or PL in('masc25','masc50'):
    gi={g.index for g in me.vertex_groups if g.name in('Bip01 LEye','Bip01 REye')}; at=me.data.attributes.new('ojo','FLOAT','POINT')
    for v in me.data.vertices: at.data[v.index].value=1. if v.groups and max(v.groups,key=lambda g:g.weight).group in gi else 0.
    exec(open('../humano/relieve.py').read()); relieve([me],by,bz,eye.z,None)
if PL=='globo':
    gi={g.index for g in me.vertex_groups if g.name in('Bip01 LEye','Bip01 REye')}
    import bmesh; bm=bmesh.new(); bm.from_mesh(me.data); dl=bm.verts.layers.deform.active
    bmesh.ops.delete(bm,geom=[v for v in bm.verts if not(len(v[dl]) and max(v[dl].items(),key=lambda t:t[1])[0] in gi)],context='VERTS'); print('GLOBO',len(bm.verts))
    me.shape_key_clear(); bm.to_mesh(me.data); bm.free()
    for o in bpy.data.objects:
        if o.type=='MESH' and o!=me and not o.name.startswith('Pared'): o.hide_render=True
    for m in me.data.materials:
        p=next(x for x in m.node_tree.nodes if x.type=='BSDF_PRINCIPLED'); [m.node_tree.links.remove(l) for l in list(p.inputs['Specular IOR Level'].links)+list(p.inputs['Normal'].links)]; p.inputs['Specular IOR Level'].default_value=0
if PL in('flujo','flujob'):
    exec(open('../humano/flujo.py').read()); flujo(me,lambda k:me.data.shape_keys.key_blocks[k],EST['cerrada'],EST['abierta' if PL=='flujob' else 'inflada'])
placa('../humano/placas/camila_'+PL,Vector((0,by,bz)),eye.z,PL in('mascara','relieve','masc25','masc50','flujo','flujob'))
