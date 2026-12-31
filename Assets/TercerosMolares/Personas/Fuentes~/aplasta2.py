bpy.context.view_layer.update(); W=me.matrix_world.copy(); I=W.inverted(); hv={v for p in me.data.polygons if p.material_index in(1,2) for v in p.vertices}
y0=-.035; mx_=max((W@me.data.vertices[v].co).y for v in hv); f=(.017-y0)/(mx_-y0); print('F',f,mx_)
for i in hv:
    v=me.data.vertices[i]; p=W@v.co
    if p.y>y0:
        dl=I@Vector((p.x,y0+(p.y-y0)*f,p.z))-v.co
        for kb in me.data.shape_keys.key_blocks: kb.data[i].co+=dl
        v.co+=dl
