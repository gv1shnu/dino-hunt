import bpy
bpy.ops.wm.open_mainfile(filepath='/tmp/rap/animated.blend')
for o in list(bpy.data.objects):
    if o.name not in('Raptor','RaptorDetails','RaptorRig'): bpy.data.objects.remove(o)
a=bpy.data.objects['RaptorRig'];print([x.name for x in bpy.data.actions],len(a.data.bones))
bpy.ops.export_scene.gltf(filepath='/mnt/project-files/raptor/raptor-animated-test.glb',export_animation_mode='ACTIONS')
