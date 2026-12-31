# foto de juego: frente exacto, 29 cm de alto a la altura de la boca
import bpy,os,math
from mathutils import Vector
ALTO=.31
def placa(nombre,boca,ojos_z,mascara=False,ancho=2400,alto=1040):
    sc=bpy.context.scene; cam=sc.camera; cam.animation_data_clear(); cam.rotation_mode='XYZ'
    centro=Vector((0,boca.y,boca.z+.043)); dist=1.15
    cam.data.dof.use_dof=False; cam.data.shift_x=cam.data.shift_y=0; cam.data.sensor_fit='VERTICAL'; cam.data.angle_y=2*math.atan(ALTO/2/dist)
    cam.location=centro+Vector((0,-dist,0)); cam.rotation_euler=(math.pi/2,0,0)
    sc.render.resolution_x=ancho; sc.render.resolution_y=alto; sc.render.resolution_percentage=100
    if mascara: sc.view_settings.view_transform='Raw'; sc.view_settings.look='None'
    sc.render.filepath=os.path.abspath(nombre+'.png'); bpy.ops.render.render(write_still=True)
