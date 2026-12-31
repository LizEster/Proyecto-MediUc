# R y G = desplazamiento en la foto entre dos gestos (0.5 = quieto, escala 2 cm); lo que no es la cara queda quieto
def flujo_mat(persona):
    sc=bpy.context.scene; sc.world.node_tree.nodes['Background'].inputs[0].default_value=(.5,.5,0,1); sc.world.node_tree.nodes['Background'].inputs[1].default_value=1
    for o in bpy.data.objects:
        if o.type=='LIGHT': o.hide_render=True
        if o.type!='MESH': continue
        if o!=persona: o.hide_render=True; continue
        for sl in o.material_slots:
            mt=sl.material=sl.material.copy(); nt=mt.node_tree; out=next(x for x in nt.nodes if x.type=='OUTPUT_MATERIAL' and x.is_active_output)
            e=nt.nodes.new('ShaderNodeEmission'); a=nt.nodes.new('ShaderNodeAttribute'); a.attribute_name='flujo'; nt.links.new(a.outputs['Color'],e.inputs[0]); pr=next((x for x in nt.nodes if x.type=='BSDF_PRINCIPLED'),None); sh=e.outputs[0]
            if pr and pr.inputs['Alpha'].is_linked:
                t=nt.nodes.new('ShaderNodeBsdfTransparent'); m=nt.nodes.new('ShaderNodeMixShader'); nt.links.new(pr.inputs['Alpha'].links[0].from_socket,m.inputs[0]); nt.links.new(t.outputs[0],m.inputs[1]); nt.links.new(sh,m.inputs[2]); sh=m.outputs[0]
            nt.links.new(sh,out.inputs[0])
ESC=float(os.environ.get('ESC','.04'))
def guardar_flujo(o,A,B,M):
    at=o.data.attributes.new('flujo','FLOAT_COLOR','POINT'); mx=0
    for i,(a,b) in enumerate(zip(A,B)):
        d=M@b-M@a; mx=max(mx,abs(d.x),abs(d.z)); at.data[i].color=(max(0,min(1,.5+d.x/ESC)),max(0,min(1,.5+d.z/ESC)),0,1)
    print('FLUJO max m',mx); flujo_mat(o)
def flujo(o,K_,ea,eb):
    ks=o.data.shape_keys.key_blocks; base=ks[0].data
    def pos(e):
        r=[v.co.copy() for v in base]
        for k,w in e.items():
            for i,v in enumerate(ks[k].data): r[i]+=(v.co-base[i].co)*w
        return r
    guardar_flujo(o,pos(ea),pos(eb),o.matrix_world.to_3x3())
