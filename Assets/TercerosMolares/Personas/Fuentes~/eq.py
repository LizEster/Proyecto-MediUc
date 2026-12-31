import bpy,sys,os,math,numpy as np
from mathutils import Vector,Matrix
H=os.path.abspath('.')
def nuevo(limpia=True):
    if limpia: bpy.ops.wm.read_factory_settings(use_empty=True)
    sc=bpy.context.scene
    try: sc.render.engine='BLENDER_EEVEE'
    except: sc.render.engine='BLENDER_EEVEE_NEXT'
    sc.render.film_transparent=True; sc.view_settings.view_transform='AgX'; sc.view_settings.look='AgX - Medium High Contrast'; sc.eevee.taa_render_samples=48
    w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(.85,.93,1,1); w.node_tree.nodes['Background'].inputs[1].default_value=.55
    for p,e,s,c in (((-1.6,-3,3.0),150,1.6,(1,.97,.92)),((2.4,-2.4,1.9),60,2,(.88,.95,1)),((0,2.2,2.8),90,1.2,(1,1,1))):
        l=bpy.data.lights.new('l','AREA'); l.energy=e; l.size=s; l.color=c; o=bpy.data.objects.new('luz',l); o.location=p; o.rotation_euler=(Vector((0,0,1.1))-Vector(p)).to_track_quat('-Z','Y').to_euler(); sc.collection.objects.link(o)
    c=bpy.data.cameras.new('c'); cam=bpy.data.objects.new('cam',c); sc.collection.objects.link(cam); sc.camera=cam
    return sc,cam
TINTE={}
def persona(fbx,pre):
    a0=set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=f'm/{fbx}'); nu=[o for o in bpy.data.objects if o not in a0]
    arm=next(o for o in nu if o.type=='ARMATURE'); ms=[o for o in nu if o.type=='MESH']
    for o in nu: o.animation_data_clear()
    print('MALLAS',[(o.name,len(o.data.vertices),[m.name for m in o.data.materials]) for o in ms])
    me=max(ms,key=lambda o:len(o.data.vertices) if 'hipoly' in o.name else 0)
    for o in ms:
        if o!=me: o.hide_render=True
    for m in me.data.materials:
        t=m.name.split('_')[1].split('.')[0]; nt=m.node_tree; nt.nodes.clear(); out=nt.nodes.new('ShaderNodeOutputMaterial'); p=nt.nodes.new('ShaderNodeBsdfPrincipled'); nt.links.new(p.outputs[0],out.inputs[0])
        a=nt.nodes.new('ShaderNodeTexImage'); a.image=bpy.data.images.load(f'{H}/m/{pre}_{t}_color.tga'); nt.links.new(a.outputs[0],p.inputs['Base Color'])
        p.inputs['Roughness'].default_value=.6 if t=='head' else .8; p.inputs['Specular IOR Level'].default_value=.25 if t=='head' else .12
        nf=f'{H}/m/{pre}_{t}_normal.tga'
        if os.path.exists(nf):
            b=nt.nodes.new('ShaderNodeTexImage'); b.image=bpy.data.images.load(nf); b.image.colorspace_settings.name='Non-Color'; nm=nt.nodes.new('ShaderNodeNormalMap'); nm.inputs[0].default_value=.8; nt.links.new(b.outputs[0],nm.inputs[1]); nt.links.new(nm.outputs[0],p.inputs['Normal'])
        if t=='opacity': nt.links.new(a.outputs[1],p.inputs['Alpha'])
    return arm,me
def giro(arm,b,eje,g):
    pb=arm.pose.bones[b]; W=arm.matrix_world@pb.matrix; q=W.translation.copy(); pb.matrix=arm.matrix_world.inverted()@Matrix.Translation(q)@Matrix.Rotation(math.radians(g),4,eje)@Matrix.Translation(-q)@W; bpy.context.view_layer.update()
def cama(cam,sc,x,z,alto,an,al,ang=0,dist=6):
    cam.data.sensor_fit='VERTICAL'; cam.data.angle_y=2*math.atan(alto/2/dist); c=Vector((x,0,z)); cam.location=c+Vector((math.sin(ang)*dist,-math.cos(ang)*dist,0)); cam.rotation_euler=(math.pi/2,0,ang)
    sc.render.resolution_x=an; sc.render.resolution_y=al
def foto(sc,f): sc.render.filepath=os.path.abspath(f); bpy.ops.render.render(write_still=True)
