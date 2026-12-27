import bpy,sys,math
from mathutils import Vector
def scene(engine='CYCLES'):
    bpy.ops.wm.read_factory_settings(use_empty=True); s=bpy.context.scene; s.render.engine=engine
    if engine=='CYCLES':
        s.cycles.samples=24; s.cycles.use_denoising=True; s.cycles.device='CPU'
    w=bpy.data.worlds.new('w'); s.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(.55,.6,.7,1); w.node_tree.nodes['Background'].inputs[1].default_value=.8
    l=bpy.data.objects.new('sun',bpy.data.lights.new('sun','SUN')); l.data.energy=3; l.rotation_euler=(math.radians(50),0,math.radians(30)); s.collection.objects.link(l); s.view_settings.view_transform='Standard'; return s
def shoot(path,at,frm,res=(700,1000),ortho=None,lens=60):
    s=bpy.context.scene; c=bpy.data.objects.new('cam',bpy.data.cameras.new('cam')); s.collection.objects.link(c); c.location=frm; c.rotation_euler=(Vector(at)-Vector(frm)).to_track_quat('-Z','Y').to_euler(); c.data.lens=lens; c.data.clip_start=.01
    if ortho: c.data.type='ORTHO'; c.data.ortho_scale=ortho
    s.camera=c; s.render.resolution_x,s.render.resolution_y=res; s.render.filepath=path; bpy.ops.render.render(write_still=True); bpy.data.objects.remove(c)
