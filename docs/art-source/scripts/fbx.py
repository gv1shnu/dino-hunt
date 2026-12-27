import bpy,os
bpy.ops.wm.open_mainfile(filepath='/tmp/rap/game.blend')
D='/tmp/rap/pack2/NewRaptor';os.makedirs(D,exist_ok=True)
bpy.data.objects['RaptorRig'].animation_data.action=bpy.data.actions['Idle']
bpy.ops.export_scene.fbx(filepath=D+'/Raptor.fbx',object_types={'ARMATURE','MESH'},add_leaf_bones=False,bake_anim=True,bake_anim_use_all_actions=True,bake_anim_use_nla_strips=False,bake_anim_simplify_factor=.2,axis_forward='Z',axis_up='Y',apply_scale_options='FBX_SCALE_ALL',mesh_smooth_type='FACE',use_tspace=True,path_mode='STRIP')
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=D+'/Raptor.fbx',use_custom_normals=True)
for a in bpy.data.actions: print('ACT',a.name,tuple(a.frame_range))
for o in bpy.data.objects: print('OBJ',o.name,o.type,tuple(round(x,3) for x in o.dimensions),len(getattr(o.data,'polygons',[])),[m.name for m in getattr(o.data,'materials',[])], len(getattr(o.data,'bones',[])))
