import bpy
import bmesh
def apunta(arm,b,h,d):
    bpy.context.view_layer.update(); M=arm.matrix_world; pb=arm.pose.bones[b]; W=M@pb.matrix; q=W.translation.copy(); a=(M@arm.pose.bones[h].head-q).normalized()
    R=a.rotation_difference(Vector(d).normalized()).to_matrix().to_4x4(); pb.matrix=M.inverted()@Matrix.Translation(q)@R@Matrix.Translation(-q)@W; bpy.context.view_layer.update()
def tuerce(arm,b,h,g):
    M=arm.matrix_world; pb=arm.pose.bones[b]; W=M@pb.matrix; q=W.translation.copy(); a=(M@arm.pose.bones[h].head-q).normalized()
    pb.matrix=M.inverted()@Matrix.Translation(q)@Matrix.Rotation(math.radians(g),4,a)@Matrix.Translation(-q)@W; bpy.context.view_layer.update()
def liso(n,c,r=.7,a=1,sheen=0,bump=0,esc=(30,30,8)):
    m=bpy.data.materials.new(n); m.use_nodes=True; nt=m.node_tree; p=next(x for x in nt.nodes if x.type=='BSDF_PRINCIPLED'); p.inputs['Base Color'].default_value=(*c,1); p.inputs['Roughness'].default_value=r; p.inputs['Alpha'].default_value=a; p.inputs['Specular IOR Level'].default_value=.25
    if bump:
        tc=nt.nodes.new('ShaderNodeTexCoord'); mp=nt.nodes.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value=esc; no=nt.nodes.new('ShaderNodeTexNoise'); no.inputs['Scale'].default_value=1; no.inputs['Detail'].default_value=3; bu=nt.nodes.new('ShaderNodeBump'); bu.inputs['Strength'].default_value=bump; bu.inputs['Distance'].default_value=.02
        nt.links.new(tc.outputs['Object'],mp.inputs[0]); nt.links.new(mp.outputs[0],no.inputs[0]); nt.links.new(no.outputs[0],bu.inputs['Height']); nt.links.new(bu.outputs[0],p.inputs['Normal'])
    return m
def dominante(me,m=None):
    # solo huesos: hay grupos que no lo son
    ar=next((x.object for x in me.modifiers if x.type=='ARMATURE'),None); hs=set(ar.data.bones.keys()) if ar else None
    g={v.index:v.name for v in me.vertex_groups if hs is None or v.name in hs}; r=[]
    for v in (m or me.data).vertices:
        k=[x for x in v.groups if x.group in g]; r.append(g[max(k,key=lambda x:x.weight).group] if k else '')
    return r
def posada(me):
    e=me.evaluated_get(bpy.context.evaluated_depsgraph_get()); m=bpy.data.meshes.new_from_object(e,preserve_all_data_layers=True,depsgraph=bpy.context.evaluated_depsgraph_get()); m.transform(me.matrix_world); return m
def parte(m,ok,n,mat):
    """copia de las caras cuyos vertices cumplen ok"""
    bm=bmesh.new(); bm.from_mesh(m); bm.verts.ensure_lookup_table(); bmesh.ops.delete(bm,geom=[v for v in bm.verts if not ok(v.index,v.co)],context='VERTS'); bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=.0004)
    k=bpy.data.meshes.new(n); bm.to_mesh(k); bm.free(); o=bpy.data.objects.new(n,k); bpy.context.scene.collection.objects.link(o)
    if mat: k.materials.clear(); k.materials.append(mat); [setattr(p,'material_index',0) for p in k.polygons]
    for p in k.polygons: p.use_smooth=True
    return o
def mods(o,*ms):
    for t,kw in ms:
        x=o.modifiers.new(t,t)
        for a,b in kw.items(): setattr(x,a,b)
    return o
def aplica(o):
    m=bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); o.modifiers.clear(); o.data=m; return o
def tapa(o):
    bm=bmesh.new(); bm.from_mesh(o.data); bmesh.ops.holes_fill(bm,edges=[e for e in bm.edges if e.is_boundary],sides=0); bmesh.ops.recalc_face_normals(bm,faces=bm.faces); bm.to_mesh(o.data); bm.free()
def tronco(secs,n=40):
    """solido por secciones (z,y,rx,ry)"""
    bm=bmesh.new(); an=[]
    for z,y,rx,ry in secs: an.append([bm.verts.new((math.cos(2*math.pi*i/n)*rx,y+math.sin(2*math.pi*i/n)*ry,z)) for i in range(n)])
    for a,b in zip(an,an[1:]):
        for i in range(n): bm.faces.new((a[i],a[(i+1)%n],b[(i+1)%n],b[i]))
    bm.faces.new(an[0]); bm.faces.new(an[-1]); bmesh.ops.recalc_face_normals(bm,faces=bm.faces); k=bpy.data.meshes.new('t'); bm.to_mesh(k); bm.free(); o=bpy.data.objects.new('t',k); bpy.context.scene.collection.objects.link(o); return o
def une(*os_):
    bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in os_]; bpy.context.view_layer.objects.active=os_[0]; bpy.ops.object.join(); return os_[0]
def lentes(ojo,ax,frente):
    """ojo: centro entre los ojos; ax: medio ancho de la cara; frente: y del puente de la nariz"""
    lente=liso('lente',(.75,.93,1),.05,.17); lente.surface_render_method='BLENDED'; marco=liso('marco',(.35,.68,.85),.35)
    n=48; al=.024; L=.085; pts=[]
    for i in range(n+1):
        t=-math.pi/2+math.pi*i/n; pts.append(Vector((math.copysign(abs(math.sin(t))**.8,t)*ax,frente+L-(L)*math.cos(t)**.75 if abs(math.cos(t))>1e-6 else frente+L,ojo.z)))
    bm=bmesh.new(); fila=[]
    for i,p in enumerate(pts):
        k=al*(1-.45*(abs(i-n/2)/(n/2))**4); d=.010*math.exp(-(p.x/.014)**2); fila.append((bm.verts.new(p+Vector((0,0,-k+d))),bm.verts.new(p+Vector((0,.004,k)))))
    for a,b in zip(fila,fila[1:]): bm.faces.new((a[0],b[0],b[1],a[1]))
    bor=[f[0].co.copy() for f in fila]+[f[1].co.copy() for f in fila[::-1]]; k=bpy.data.meshes.new('lente'); bm.to_mesh(k); bm.free(); o=bpy.data.objects.new('lente',k); k.materials.append(lente); bpy.context.scene.collection.objects.link(o); [setattr(p,'use_smooth',True) for p in k.polygons]
    cu=bpy.data.curves.new('marco','CURVE'); cu.dimensions='3D'; cu.bevel_depth=.0026; s=cu.splines.new('POLY'); s.points.add(len(bor)-1); s.use_cyclic_u=True
    for q,p in zip(s.points,bor): q.co=(*p,1)
    c=bpy.data.objects.new('marco',cu); cu.materials.append(marco); bpy.context.scene.collection.objects.link(c); return [o,c]
def holdout(m):
    x=bpy.data.materials.new('H'); x.use_nodes=True; nt=x.node_tree; nt.nodes.clear(); h=nt.nodes.new('ShaderNodeHoldout'); o=nt.nodes.new('ShaderNodeOutputMaterial'); nt.links.new(h.outputs[0],o.inputs[0]); return x

def franja(m,z,al,xm,mat):
    bm=bmesh.new(); bm.from_mesh(m)
    for zz,sg in ((z-al,-1),(z+al,1)):
        bmesh.ops.bisect_plane(bm,geom=bm.verts[:]+bm.edges[:]+bm.faces[:],plane_co=(0,0,zz),plane_no=(0,0,sg),clear_outer=True)
    bmesh.ops.delete(bm,geom=[v for v in bm.verts if abs(v.co.x)>xm],context='VERTS'); k=bpy.data.meshes.new('cinto'); bm.to_mesh(k); bm.free(); k.materials.clear(); k.materials.append(mat); o=bpy.data.objects.new('cinto',k); bpy.context.scene.collection.objects.link(o)
    for p in k.polygons: p.use_smooth=True; p.material_index=0
    return o
