# cada prenda sola, de cerca, para las tarjetas de la preparación
def caja_de(os_):
    dg=bpy.context.evaluated_depsgraph_get(); ps=[o.matrix_world@v.co for o in os_ for v in o.evaluated_get(dg).to_mesh().vertices]
    a=Vector([min(p[i] for p in ps) for i in range(3)]); b=Vector([max(p[i] for p in ps) for i in range(3)]); return a,b
def tarjeta(os_,arch,ang=.45,sube=.12,holgura=1.12):
    for o in bpy.data.objects:
        if o.type in('MESH','CURVE'): o.hide_render=o not in os_
    a,b=caja_de(os_); c=(a+b)/2; d=b-a; an=abs(d.x*math.cos(ang))+abs(d.y*math.sin(ang)); al=max(d.z+abs(sube)*max(d.x,d.y),an)*holgura; dist=6
    cam.data.sensor_fit='VERTICAL'; cam.data.angle_y=2*math.atan(al/2/dist); dr=Vector((math.sin(ang)*math.cos(sube),-math.cos(ang)*math.cos(sube),math.sin(sube)))
    cam.location=c+dr*dist; cam.rotation_euler=(-dr).to_track_quat('-Z','Y').to_euler(); sc.render.resolution_x=sc.render.resolution_y=512; foto(sc,arch)
