
# R = cuanto sobresale (0 a 22 cm hacia el fondo), G = cuanto sigue a la cabeza, B = globo ocular; el fondo queda en negro
def relieve(persona,by,bz,oz,ojos):
    sc=bpy.context.scene; sc.world.node_tree.nodes['Background'].inputs[1].default_value=0
    for o in bpy.data.objects:
        if o.type=='LIGHT': o.hide_render=True
    hecho=set()
    for o in bpy.data.objects:
        if o.type!='MESH': continue
        for i,sl in enumerate(o.material_slots):
            if not sl.material: continue
            mt=sl.material=sl.material.copy(); nt=mt.node_tree
            out=next(x for x in nt.nodes if x.type=='OUTPUT_MATERIAL' and x.is_active_output); e=nt.nodes.new('ShaderNodeEmission'); e.inputs[0].default_value=(0,0,0,1)
            pr=next((x for x in nt.nodes if x.type=='BSDF_PRINCIPLED'),None)
            if o in persona:
                g=nt.nodes.new('ShaderNodeNewGeometry'); s=nt.nodes.new('ShaderNodeSeparateXYZ'); nt.links.new(g.outputs['Position'],s.inputs[0]); c=nt.nodes.new('ShaderNodeCombineColor')
                def mr(sal,a,b,suave=False):
                    m=nt.nodes.new('ShaderNodeMapRange'); m.inputs[1].default_value=a; m.inputs[2].default_value=b
                    if suave: m.interpolation_type='SMOOTHSTEP'
                    nt.links.new(sal,m.inputs[0]); return m.outputs[0]
                nt.links.new(mr(s.outputs[1],by+.19,by-.03),c.inputs[0]); nt.links.new(mr(s.outputs[2],bz-.125,bz-.04,True),c.inputs[1])
                if ojos is o: c.inputs[2].default_value=1
                elif ojos is None: at=nt.nodes.new('ShaderNodeAttribute'); at.attribute_name='ojo'; nt.links.new(at.outputs['Fac'],c.inputs[2])
                nt.links.new(c.outputs[0],e.inputs[0])
            sh=e.outputs[0]
            if pr and pr.inputs['Alpha'].is_linked:
                t=nt.nodes.new('ShaderNodeBsdfTransparent'); m=nt.nodes.new('ShaderNodeMixShader'); nt.links.new(pr.inputs['Alpha'].links[0].from_socket,m.inputs[0]); nt.links.new(t.outputs[0],m.inputs[1]); nt.links.new(sh,m.inputs[2]); sh=m.outputs[0]
            nt.links.new(sh,out.inputs[0])
    sc.render.image_settings.color_depth='16'
