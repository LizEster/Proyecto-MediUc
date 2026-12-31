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
for suf,an,op in (('_c',.1,0),('',.1,1),('_l',.95,0),('_p',1.57,0),('_b',2.6,0)):
    for k in me.data.shape_keys.key_blocks: k.value=0
    K('AK_25_JawOpen',op); 
    if not op: K('AK_44_MouthSmileLeft',.2); K('AK_45_MouthSmileRight',.2)
    if os.environ.get('SOLO') and suf not in os.environ['SOLO'].split(','): continue
    if suf=='_b':
        for o in bpy.data.objects:
            if o.type=='MESH' and o not in (me,ca) and not o.name.startswith('Bip'): o.hide_render=True
    cam.data.shift_x=cam.data.shift_y=0; cam.data.lens=95;  cam.location=tgt+Vector((math.sin(an)*1.08,-math.cos(an)*1.08,.05)); cam.rotation_euler=(tgt-cam.location).to_track_quat('-Z','Y').to_euler()
    
    for k in ca.data.shape_keys.key_blocks: k.value=me.data.shape_keys.key_blocks[k.name].value if k.name in me.data.shape_keys.key_blocks else 0
    cam.animation_data_clear(); cam.rotation_mode='XYZ'; cam.rotation_euler=(tgt-cam.location).to_track_quat('-Z','Y').to_euler(); cam.data.shift_x=cam.data.shift_y=0; bpy.context.view_layer.update(); print('ROT',suf,cam.matrix_world.translation,cam.matrix_world.to_euler(),sc.camera.name,sc.render.use_border)
    sc.render.filepath=f'{h}/l{n}{suf}.png'; bpy.ops.render.render(write_still=True)
