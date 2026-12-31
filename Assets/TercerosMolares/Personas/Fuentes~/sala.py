import os
for f_ in ('eq.py','ropa.py'): exec(open(f_).read())
sc,cam=nuevo(); sc.render.film_transparent=False
def caja(c,t,m,r=.01):
    bpy.ops.mesh.primitive_cube_add(size=1,location=c); o=bpy.context.object; o.scale=t; bpy.ops.object.transform_apply(location=False,scale=True); mods(o,('BEVEL',dict(width=r,segments=4,limit_method='NONE'))); o.data.materials.append(m); [setattr(p,'use_smooth',True) for p in o.data.polygons]; return o
muro=liso('muro',(.62,.72,.75),.9); piso=liso('piso',(.36,.46,.50),.35); mue=liso('mueble',(.72,.78,.80),.45); cub=liso('cub',(.30,.38,.42),.3); tl=liso('teal',(.03,.33,.37),.5); luz=bpy.data.materials.new('luz'); luz.use_nodes=True; luz.node_tree.nodes['Principled BSDF'].inputs['Emission Color'].default_value=(1,.97,.9,1); luz.node_tree.nodes['Principled BSDF'].inputs['Emission Strength'].default_value=4; vid=liso('vid',(.62,.85,.95),.1); vid.node_tree.nodes['Principled BSDF'].inputs['Emission Color'].default_value=(.75,.92,1,1); vid.node_tree.nodes['Principled BSDF'].inputs['Emission Strength'].default_value=.9
caja((0,2.2,1.4),(9,.1,4),muro); caja((0,0,-.05),(9,4.6,.1),piso); caja((0,2.12,.06),(9,.05,.12),tl)
for x in (-1.75,-.9,-.05): caja((x,1.9,.46),(.83,.5,.8),mue); caja((x,1.64,.72),(.22,.02,.02),cub,.006)
caja((-.9,1.88,.89),(2.62,.58,.05),cub)
for x in (-1.5,-.65): caja((x,2.0,1.78),(.83,.3,.62),mue); caja((x,1.84,1.55),(.2,.02,.02),cub,.006)
caja((1.25,2.13,1.62),(1.15,.04,.95),mue,.02); caja((1.25,2.10,1.62),(1.05,.02,.85),vid); [caja((1.25,2.08,1.27+.1*i),(1.05,.015,.05),mue,.004) for i in range(8)]
caja((.72,1.9,.98),(.16,.16,.14),tl,.03)
# lámpara de techo
bpy.ops.mesh.primitive_cylinder_add(radius=.03,depth=.5,location=(0,.6,2.15)); bpy.context.object.data.materials.append(mue)
bpy.ops.mesh.primitive_cylinder_add(radius=.30,depth=.07,location=(0,.6,1.90)); o=bpy.context.object; o.data.materials.append(mue); mods(o,('BEVEL',dict(width=.03,segments=5)))
bpy.ops.mesh.primitive_cylinder_add(radius=.24,depth=.02,location=(0,.6,1.862)); bpy.context.object.data.materials.append(luz)
for o in bpy.data.objects:
    if o.type=='LIGHT': o.data.energy*=1.5
sc.world.node_tree.nodes['Background'].inputs[1].default_value=.8
cama(cam,sc,0,.93,2.1,1300,1000); cam.data.dof.use_dof=True; cam.data.dof.focus_distance=6; cam.data.dof.aperture_fstop=.45; foto(sc,'eqs/sala.png')
