import bpy,sys,math
from mathutils import Vector
w0=int(sys.argv[-1]);bpy.ops.wm.open_mainfile(filepath='/tmp/rap/game.blend');sc=bpy.context.scene;arm=bpy.data.objects['RaptorRig']
w=bpy.data.worlds.new('w');sc.world=w;w.use_nodes=True;b=w.node_tree.nodes['Background'];b.inputs[0].default_value=(1,1,1,1);b.inputs[1].default_value=.7
bpy.ops.object.light_add(type='SUN',rotation=(.7,.5,0));bpy.context.object.data.energy=2.5
bpy.ops.mesh.primitive_plane_add(size=6,location=(0,0,-.32))
sc.render.engine='CYCLES';sc.cycles.samples=6;sc.cycles.use_denoising=True;sc.cycles.max_bounces=2;sc.render.threads_mode='FIXED';sc.render.threads=1
c=bpy.data.cameras.new('c');co=bpy.data.objects.new('c',c);sc.collection.objects.link(co);sc.camera=co;sc.render.resolution_x,sc.render.resolution_y=420,270
J=[(n,f) for n,fs in(('Idle',(1,30,60,80)),('Stalk',(1,9,17,25,33)),('Run',(1,5,9,13)),('Lunge',(17,21,25,29,33,40)),('Bite',(1,6,10,12,17)),('Death',(6,13,18,24,28,55))) for f in fs]
for k,(n,f) in enumerate(J):
    if k%4!=w0: continue
    arm.animation_data.action=bpy.data.actions[n]
    if hasattr(arm.animation_data,'action_slot'): arm.animation_data.action_slot=bpy.data.actions[n].slots[0]
    sc.frame_set(f);y=arm.pose.bones['hips'].head.y-.03 if n=='Lunge' else 0
    p=Vector((1.9,y+.95,.45));co.location=p;co.rotation_euler=(Vector((0,y,-.05))-p).to_track_quat('-Z','Y').to_euler();c.lens=52
    sc.render.filepath=f'/tmp/rap/g/s{k:02d}_{n}{f}.png';bpy.ops.render.render(write_still=True)
