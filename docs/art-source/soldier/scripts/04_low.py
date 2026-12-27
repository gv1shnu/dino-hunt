import sys, os; HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,HERE); from look import *; import bmesh, numpy as np, math
R=os.path.dirname(HERE)+'/'
bpy.ops.wm.open_mainfile(filepath=R+'work/clean.blend'); s=bpy.context.scene; hi=bpy.data.objects['High']
def only(o):
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active=o
lo=hi.copy(); lo.data=hi.data.copy(); lo.name=lo.data.name='Soldier'; s.collection.objects.link(lo); only(lo)
def dec(o,n):
    only(o); m=o.modifiers.new('d','DECIMATE'); m.ratio=n/len(o.data.polygons); m.use_collapse_triangulate=True; bpy.ops.object.modifier_apply(modifier='d'); print(o.name,len(o.data.polygons))
# a watertight outer skin first: the scan has layers inside that would eat the triangles
lo.data.remesh_voxel_size=.0035; lo.data.remesh_voxel_adaptivity=0; bpy.ops.object.voxel_remesh()
bm=bmesh.new(); bm.from_mesh(lo.data); bm.verts.ensure_lookup_table(); seen=set(); parts=[]
for v in bm.verts:
    if v in seen: continue
    st=[v]; seen.add(v); c=[]
    while st:
        q=st.pop(); c.append(q)
        for e in q.link_edges:
            w=e.other_vert(q)
            if w not in seen: seen.add(w); st.append(w)
    parts.append(c)
def vol(p):
    t=0
    for f in {f for v in p for f in v.link_faces}:
        a=f.verts[0].co
        for k in range(1,len(f.verts)-1): t+=a.dot(f.verts[k].co.cross(f.verts[k+1].co))
    return t/6
parts.sort(key=len,reverse=True); vs=[vol(p) for p in parts]; print('shells',[(len(p),round(v*1e6)) for p,v in zip(parts,vs)][:16])
bmesh.ops.delete(bm,geom=[v for p,q in zip(parts,vs) if q<=0 or len(p)<150 for v in p],context='VERTS'); bm.to_mesh(lo.data); bm.free()
lo.data.materials.clear() if False else None
sm=lo.modifiers.new('s','SMOOTH'); sm.factor=.4; sm.iterations=2; bpy.ops.object.modifier_apply(modifier='s')
sw=lo.modifiers.new('w','SHRINKWRAP'); sw.target=hi; sw.wrap_method='NEAREST_SURFACEPOINT'; bpy.ops.object.modifier_apply(modifier='w')
def region(o,test,n):
    pass
dec(lo,60000)
g=lo.vertex_groups.new(name='fine')
for v in lo.data.vertices:
    c=v.co; w=.75 if abs(c.x)>.40 and c.z<1.06 else .35 if c.z>1.5 else 0
    if w: g.add([v.index],w,'REPLACE')
m=lo.modifiers.new('d','DECIMATE'); m.ratio=.2; m.vertex_group='fine'; m.invert_vertex_group=True; m.vertex_group_factor=.6; m.use_collapse_triangulate=True; bpy.ops.object.modifier_apply(modifier='d'); print('low',len(lo.data.polygons),len(lo.data.vertices))
lo.vertex_groups.clear()
while lo.data.uv_layers: lo.data.uv_layers.remove(lo.data.uv_layers[0])
lo.data.uv_layers.new(name='UV')
bpy.ops.object.shade_smooth()
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.delete_loose(); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.normals_make_consistent(inside=False); bpy.ops.uv.smart_project(angle_limit=math.radians(66),island_margin=.0018,area_weight=0.0,scale_to_bounds=False); bpy.ops.object.mode_set(mode='OBJECT')
# ---- materials: original with team cloth
ORIG=hi.data.materials[0]
def team(name,cloth,band):
    m=ORIG.copy(); m.name=name; nt=m.node_tree; N=nt.nodes; L=nt.links; b=N['Principled BSDF']
    tex=b.inputs['Base Color'].links[0].from_socket
    for i in ('Metallic',): [L.remove(l) for l in list(b.inputs[i].links)]; b.inputs[i].default_value=0
    geo=N.new('ShaderNodeNewGeometry'); xyz=N.new('ShaderNodeSeparateXYZ'); L.new(geo.outputs['Position'],xyz.inputs[0])
    hsv=N.new('ShaderNodeSeparateColor'); hsv.mode='HSV'; L.new(tex,hsv.inputs[0])
    def math_(op,a,b_=None,c=None):
        n=N.new('ShaderNodeMath'); n.operation=op
        for i,v in enumerate((a,b_,c)):
            if v is None: continue
            if isinstance(v,(int,float)): n.inputs[i].default_value=v
            else: L.new(v,n.inputs[i])
        return n.outputs[0]
    X,Y,Z=xyz.outputs; ax=math_('ABSOLUTE',X); S,V=hsv.outputs[1],hsv.outputs[2]
    def ramp(v,a,b_): # 0 at a, 1 at b
        n=N.new('ShaderNodeMapRange'); n.clamp=True; L.new(v,n.inputs[0]); n.inputs[1].default_value=a; n.inputs[2].default_value=b_; return n.outputs[0]
    AND=lambda *q: q[0] if len(q)==1 else math_('MULTIPLY',q[0],AND(*q[1:]))
    head=ramp(Z,1.545,1.55); nohead=math_('SUBTRACT',1,head)
    cloth_m=AND(ramp(V,.07,.10),ramp(S,.25,.17),nohead)
    goggles=AND(ramp(V,.35,.5),head,ramp(Y,-.06,-.075))
    # band round the upper arm: along the bone from shoulder to elbow
    sh,el=Vector((.215,.055,1.415)),Vector((.36,.10,1.16)); d=(el-sh); ln=d.length; d/=ln
    t=math_('ADD',math_('MULTIPLY',math_('SUBTRACT',ax,sh.x),d.x),math_('ADD',math_('MULTIPLY',math_('SUBTRACT',Y,sh.y),d.y),math_('MULTIPLY',math_('SUBTRACT',Z,sh.z),d.z)))
    dist=None
    for q,c0,dd in ((ax,sh.x,d.x),(Y,sh.y,d.y),(Z,sh.z,d.z)):
        e=math_('SUBTRACT',math_('SUBTRACT',q,c0),math_('MULTIPLY',t,dd)); e=math_('MULTIPLY',e,e); dist=e if dist is None else math_('ADD',dist,e)
    dist=math_('SQRT',dist)
    # helmet: a stripe over the back
    bandm=AND(ramp(t,.128,.131),ramp(t,.186,.183),ramp(dist,.100,.094),ramp(ax,.236,.242))
    helm=AND(ramp(Z,1.662,1.665),ramp(Z,1.697,1.694),ramp(Y,.045,.05))
    mix=lambda f,a,b_: (lambda n:(setattr(n,'data_type','RGBA'),L.new(f,n.inputs[0]) if not isinstance(f,float) else setattr(n.inputs[0],'default_value',f),[ (L.new(v,n.inputs[i]) if not isinstance(v,tuple) else setattr(n.inputs[i],'default_value',v)) for i,v in ((6,a),(7,b_))],n.outputs[2])[-1])(N.new('ShaderNodeMix'))
    mul=N.new('ShaderNodeMix'); mul.data_type='RGBA'; mul.blend_type='MULTIPLY'; mul.inputs[0].default_value=1; L.new(tex,mul.inputs[6]); mul.inputs[7].default_value=cloth
    c=mix(cloth_m,tex,mul.outputs[2]); c=mix(goggles,c,(.012,.016,.02,1)); c=mix(math_('MAXIMUM',bandm,helm),c,band)
    em=N.new('ShaderNodeEmission'); L.new(c,em.inputs[0]); out=[n for n in N if n.type=='OUTPUT_MATERIAL'][0]
    m['emit']=1; L.new(c,b.inputs['Base Color']); m['c']=0; return m,em,out,b
s.render.engine='CYCLES'; s.cycles.samples=1; s.cycles.use_denoising=False; s.render.bake.use_selected_to_active=True; s.render.bake.cage_extrusion=.016; s.render.bake.max_ray_distance=.045; s.render.bake.margin=12
lm=bpy.data.materials.new('SoldierSkin'); lm.use_nodes=True; lo.data.materials.clear(); lo.data.materials.append(lm)
def bake(path,kind,**k):
    im=bpy.data.images.new(path,2048,2048,alpha=False); im.colorspace_settings.name='Non-Color' if kind=='NORMAL' else 'sRGB'
    t=lm.node_tree.nodes.new('ShaderNodeTexImage'); t.image=im; lm.node_tree.nodes.active=t
    bpy.ops.object.select_all(action='DESELECT'); hi.select_set(True); lo.select_set(True); bpy.context.view_layer.objects.active=lo
    bpy.ops.object.bake(type=kind,**k); im.filepath_raw=R+'work/'+path; im.file_format='PNG'; im.save(); return t
TB={}
for name,cloth,band in (('blue',(.16,.36,.95,1),(.03,.16,1,1)),('red',(.95,.17,.13,1),(1,.03,.02,1))):
    m,em,out,b=team(name,cloth,band); hi.data.materials[0]=m; m.node_tree.links.new(em.outputs[0],out.inputs[0]); TB[name]=bake('soldier_%s.png'%name,'EMIT'); print('baked',name)
    m.node_tree.links.new(b.outputs[0],out.inputs[0])
TN=bake('soldier_normal.png','NORMAL')
nt=lm.node_tree; nm=nt.nodes.new('ShaderNodeNormalMap'); nt.links.new(TN.outputs[0],nm.inputs[1]); p=nt.nodes['Principled BSDF']; nt.links.new(nm.outputs[0],p.inputs['Normal']); p.inputs['Roughness'].default_value=.8
s.cycles.samples=24; s.cycles.use_denoising=True; hi.hide_render=True
far=lo.copy(); far.data=lo.data.copy(); far.name=far.data.name='SoldierFar'; s.collection.objects.link(far); dec(far,7000); 
for t in ('blue','red'):
    nt.links.new(TB[t].outputs[0],p.inputs['Base Color']); far.hide_render=True; lo.hide_render=False; far.hide_render=True
    for n,f in dict(front=(0,-3,.9),q=(1.8,-2.2,1.5),back=(-.9,3,1.3)).items(): shoot(R+'work/low-%s-%s.png'%(t,n),(0,0,.9),f,ortho=1.95,res=(560,800))
lo.hide_render=True; far.hide_render=False; shoot(R+'work/low-far.png',(0,0,.9),(1.8,-2.2,1.5),ortho=1.95,res=(560,800)); lo.hide_render=False; far.hide_render=True
shoot(R+'work/low-face.png',(0,0,1.5),(.5,-1,1.6),ortho=.75,res=(560,800))
bpy.ops.wm.save_as_mainfile(filepath=R+'work/low.blend')
shoot(R+'work/low-shin.png',(0,0,.35),(.9,-1.6,.6),ortho=.75,res=(560,800))
