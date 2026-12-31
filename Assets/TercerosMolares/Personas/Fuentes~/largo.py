import numpy as np
for o in bpy.data.objects:
    if o.type in('ARMATURE','MESH') and o.animation_data: o.animation_data_clear()
im=next(i for i in bpy.data.images if 'head_color' in i.filepath); w,hh=im.size; px=np.array(im.pixels[:],dtype=np.float32).reshape(hh,w,-1)
yy,xx=np.mgrid[0:hh,0:w]; r=np.hypot(xx/w-.2625,yy/hh-.0675); m=np.clip((.0195-r)/.003,0,1)[...,None]
px[...,:3]=px[...,:3]*(1-m)+np.clip(px[...,:3].mean(-1,keepdims=True)*.8,0,1)*np.array([1.05,.60,.38],dtype=np.float32)*m
j=bpy.data.images.new('cab',w,hh); j.pixels[:]=px.ravel(); j.filepath_raw=f'{h}/largo_cabeza{os.environ.get("SOLO","").strip(",")}.png'; j.file_format='PNG'; j.save(); ic=bpy.data.images.load(j.filepath_raw)
for nd in me.data.materials[1].node_tree.nodes:
    if nd.type=='TEX_IMAGE' and 'color' in nd.image.filepath: nd.image=ic
ca=me
