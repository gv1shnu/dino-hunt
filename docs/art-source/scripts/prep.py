import bpy
bpy.ops.wm.open_mainfile(filepath='/tmp/rap/low.blend')
bpy.context.scene.render.fps=30
exec(open('/tmp/rap/anim2.py').read())
bpy.ops.wm.save_as_mainfile(filepath='/tmp/rap/game.blend')
