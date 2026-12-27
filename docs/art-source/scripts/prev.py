import bpy,sys
bpy.ops.wm.open_mainfile(filepath='/tmp/rap/rigged.blend')
exec(open('/tmp/rap/anim.py').read())
bpy.ops.wm.save_as_mainfile(filepath='/tmp/rap/animated.blend')
sc=bpy.context.scene;w=bpy.data.worlds.new('w');sc.world=w;w.use_nodes=True;b=w.node_tree.nodes['Background'];b.inputs[0].default_value=(1,1,1,1);b.inputs[1].default_value=1.1
sc.render.engine='CYCLES';sc.cycles.samples=6;sc.cycles.use_denoising=True;sc.cycles.max_bounces=2
c=bpy.data.cameras.new('c');c.type='ORTHO';co=bpy.data.objects.new('c',c);sc.collection.objects.link(co);sc.camera=co
def shot(act,fs,loc,rot,scale,wh,tag):
    arm.animation_data.action=act;c.ortho_scale=scale;co.location=loc;co.rotation_euler=rot;sc.render.resolution_x,sc.render.resolution_y=wh
    for f in fs: sc.frame_set(f);sc.render.filepath=f'/tmp/rap/p/{tag}{f:02d}.png';bpy.ops.render.render(write_still=True)
H=math.pi/2
if 0: pass
shot(ra,range(1,17,2),(3,0,0),(H,0,H),1.15,(480,340),'r')
shot(la,[1,12,17,21,25,29,33,36,40,48],(3,.65,.05),(H,0,H),2.2,(640,300),'l')
