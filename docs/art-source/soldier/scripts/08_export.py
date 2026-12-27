import sys, os; HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,HERE); from look import *; from poses import *; from clips import *; import os, shutil
R=os.path.dirname(HERE)+'/'; OUT=os.path.abspath(HERE+'/../../../../Assets/DinoHunt/Art/Soldier')+'/'; os.makedirs(OUT,exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=R+'work/anim.blend'); s=bpy.context.scene; ro=bpy.data.objects['Rig']; lo=bpy.data.objects['Soldier']; far=bpy.data.objects['SoldierFar']; rig=Rig(ro)
m=bpy.data.materials.new('SoldierSkin'); old=bpy.data.materials.get('SoldierSkin'); 
if old: old.name='was'; m.name='SoldierSkin'
for o in (lo,far): o.data.materials.clear(); o.data.materials.append(m)
common=dict(use_selection=True,apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',mesh_smooth_type='OFF',use_mesh_modifiers=False,add_leaf_bones=False,path_mode='STRIP',embed_textures=False)
# arms cut out for the first person: whatever hangs on the arm bones, posed on the gun
ro.animation_data.action=None; DG=bpy.context.evaluated_depsgraph_get; arms=[]
def cut(name,pose,side,frame_,way):
    P,D,_=rig.set(pose)
    # seen from behind the gun the arm runs straight back, out of the picture
    G=gunframe(P,D)[:3,:3] if frame_ is gunframe else np.stack([V(0,-1,0),V(1,0,0),V(0,0,1)],1); w=n(G@V(*way)); W=P[side+'Hand']; ua,la,tw=(side+q for q in('UpperArm','LowerArm','ForeTwist'))
    S0,E0,W0=L[ua][0],L[la][0],L[side+'Hand'][0]; e=W+w*np.linalg.norm(W0-E0); bend=n(w+V(0,0,-.25)); sh=e+bend*np.linalg.norm(E0-S0); top=G[:,2]; rp=n(E0-(S0+W0)/2)
    pole=-top; D[ua]=frame(e-sh,pole)@frame(E0-S0,rp).T; P[ua]=sh; sw=frame(W-e,pole)@frame(W0-E0,rp).T; HD=D[side+'Hand']; rel=HD@sw.T; ax=n(W-e); q=V(rel[2,1]-rel[1,2],rel[0,2]-rel[2,0],rel[1,0]-rel[0,1]); a_=(math.degrees(2*math.atan2(np.dot(q,ax),1+np.trace(rel)))+180)%360-180
    D[la]=rot(ax,a_*.25)@sw; P[la]=e; D[tw]=rot(ax,a_*.65)@sw; P[tw]=e+D[la]@(L[tw][0]-E0); print(name,'twist',round(a_))
    for b,M in rig.basis(P,D).items(): rig.rig.pose.bones[b].matrix_basis=Matrix(M.tolist())
    bpy.context.view_layer.update()
    ev=lo.evaluated_get(DG()); me=bpy.data.meshes.new_from_object(ev,preserve_all_data_layers=True,depsgraph=DG()); 
    names=[g.name for g in lo.vertex_groups]; ok={i for i,k in enumerate(names) if k.startswith(side) and any(q in k for q in('Hand','Thumb','Index','Middle','LowerArm','ForeTwist','UpperArm'))}
    sg=1 if side=='Left' else -1; A0,B0,C0=L['LeftUpperArm'][0],L['LeftLowerArm'][0],L['LeftHand'][0]; keepv=[]
    for v in lo.data.vertices: # a clean round end half way up the upper arm, and nothing of the chest
        c=np.array(v.co)*V(sg,1,1); t=np.dot(c-A0,B0-A0)/np.dot(B0-A0,B0-A0); near=c[0]>.40 or (t>.12 and np.linalg.norm(c-(A0+(B0-A0)*min(t,1)))<.112) or t>.9
        keepv.append(near and sum(g.weight for g in v.groups if g.group in ok)>.55)
    F=np.linalg.inv(frame_(P,D))
    me.transform(Matrix(F.tolist())); bm=bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table(); bmesh.ops.delete(bm,geom=[v for v in bm.verts if not keepv[v.index]],context='VERTS'); bm.verts.ensure_lookup_table(); seen={}; big=[]
    for v in bm.verts:
        if v in seen: continue
        st=[v]; seen[v]=1; c=[]
        while st:
            q=st.pop(); c.append(q)
            for e in q.link_edges:
                w=e.other_vert(q)
                if w not in seen: seen[w]=1; st.append(w)
        big.append(c)
    big.sort(key=len); print([len(b) for b in big][-6:]); bmesh.ops.delete(bm,geom=[v for c in big[:-1] if len(c)<60 for v in c],context='VERTS'); bm.to_mesh(me); bm.free()
    o=bpy.data.objects.new(name,me); s.collection.objects.link(o); me.materials.clear(); me.materials.append(m); arms.append(o); print(name,len(me.polygons),[tuple(round(c,3) for c in q) for q in (np.min([v.co for v in me.vertices],0),np.max([v.co for v in me.vertices],0))])
a=aim(); e=eggy()
cut('RifleRight',a,'Right',gunframe,(-.24,-.09,-.17)); cut('RifleLeft',a,'Left',gunframe,(-.262,.12,-.23)); cut('PistolRight',e,'Right',gunframe,(-.24,-.07,-.17)); cut('EggLeft',e,'Left',eggframe,(-.25,.16,-.17))
bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in arms]; bpy.ops.export_scene.fbx(filepath=OUT+'SoldierArms.fbx',object_types={'MESH'},**common)
for b in ro.pose.bones: b.matrix_basis=Matrix()
bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in (ro,lo,far)]; ro.animation_data.action=bpy.data.actions['Idle']
for q in list(bpy.data.actions):
    if q.name not in CLIPS: bpy.data.actions.remove(q)
bpy.ops.export_scene.fbx(filepath=OUT+'Soldier.fbx',object_types={'MESH','ARMATURE'},bake_anim=True,bake_anim_use_all_actions=True,bake_anim_use_nla_strips=False,bake_anim_force_startend_keying=True,bake_anim_simplify_factor=0,**common)
for k in ('blue','red','normal'): shutil.copy(R+'work/soldier_%s.png'%k,OUT+'soldier_%s.png'%k)
print(os.listdir(OUT))
