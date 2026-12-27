import bpy,time
t0=time.time()
bpy.ops.wm.open_mainfile(filepath='/tmp/rap/rigged.blend')
sc=bpy.context.scene;hi=bpy.data.objects['Raptor'];arm=bpy.data.objects['RaptorRig']
print('hi tris',sum(len(p.vertices)-2 for p in hi.data.polygons),'det',sum(len(p.vertices)-2 for p in bpy.data.objects['RaptorDetails'].data.polygons))
for n in hi.data.materials[0].node_tree.nodes: print(n.type,n.name,getattr(getattr(n,'image',None),'size',None) and tuple(n.image.size))
lo=hi.copy();lo.data=hi.data.copy();lo.name='RaptorLow';sc.collection.objects.link(lo)
for m in list(lo.modifiers): lo.modifiers.remove(m)
bpy.ops.object.select_all(action='DESELECT');lo.select_set(True);bpy.context.view_layer.objects.active=lo
d=lo.modifiers.new('d','DECIMATE');d.ratio=20000/sum(len(p.vertices)-2 for p in lo.data.polygons);d.use_collapse_triangulate=True
bpy.ops.object.modifier_apply(modifier='d');print('low',len(lo.data.polygons),time.time()-t0)
while lo.data.uv_layers: lo.data.uv_layers.remove(lo.data.uv_layers[0])
lo.data.uv_layers.new(name='UV')
for p in lo.data.polygons: p.use_smooth=True
bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(angle_limit=1.15,island_margin=.004);bpy.ops.object.mode_set(mode='OBJECT')
m=bpy.data.materials.new('RaptorSkin');m.use_nodes=True;nt=m.node_tree;b=nt.nodes['Principled BSDF'];b.inputs['Roughness'].default_value=.62
def img(n,cs):
    i=bpy.data.images.new(n,2048,2048);i.colorspace_settings.name=cs;x=nt.nodes.new('ShaderNodeTexImage');x.image=i;return i,x
ci,cn=img('raptor_color','sRGB');ni,nn=img('raptor_normal','Non-Color')
lo.data.materials.clear();lo.data.materials.append(m)
hm=hi.data.materials[0].node_tree
hb=[n for n in hm.nodes if n.type=='BSDF_PRINCIPLED'][0]
for l in list(hb.inputs['Metallic'].links): hm.links.remove(l)
hb.inputs['Metallic'].default_value=0
sc.render.engine='CYCLES';sc.cycles.samples=4;bk=sc.render.bake;bk.use_selected_to_active=True;bk.cage_extrusion=.006;bk.max_ray_distance=.014;bk.margin=12
for h in hi.modifiers: h.show_render=False
bpy.data.objects['RaptorDetails'].hide_render=True
bpy.ops.object.select_all(action='DESELECT');hi.select_set(True);lo.select_set(True);bpy.context.view_layer.objects.active=lo
nt.nodes.active=cn;bk.use_pass_direct=False;bk.use_pass_indirect=False;bk.use_pass_color=True
bpy.ops.object.bake(type='DIFFUSE');print('col',time.time()-t0)
nt.nodes.active=nn;bpy.ops.object.bake(type='NORMAL');print('nrm',time.time()-t0)
nt.links.new(cn.outputs[0],b.inputs['Base Color']);nm=nt.nodes.new('ShaderNodeNormalMap');nt.links.new(nn.outputs[0],nm.inputs['Color']);nt.links.new(nm.outputs[0],b.inputs['Normal'])
for i in(ci,ni): i.filepath_raw=f'/tmp/rap/g/{i.name}.png';i.file_format='PNG';i.save();i.pack()
bpy.data.objects.remove(hi);lo.name='Raptor'
bpy.data.objects['RaptorDetails'].hide_render=False
x=lo.modifiers.new('Rig','ARMATURE');x.object=arm
bpy.ops.wm.save_as_mainfile(filepath='/tmp/rap/low.blend')
