"""Makes the raptor's trot out of its own run and stalk, and saves it as RaptorTrot.fbx.
Body, tail, neck and arms are half way between the two. The legs are worked out: while a foot stands
it goes back exactly as fast as the ground (0.587 model lengths in 22 frames), so nothing slides."""
import bpy, math, os
from mathutils import Matrix, Quaternion, Vector
HERE=os.path.dirname(os.path.abspath(__file__)); P=os.path.abspath(HERE+'/../../../Assets/DinoHunt/Art/Raptor')+'/'
STRIDE,FRAMES,STANCE,AHEAD,MIX=.587,22,.44,.222,.5   # MIX: 0 stalk .. 1 run
RUN_ST,STALK_ST=.36,.655
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=P+'Raptor.fbx')
arm=bpy.data.objects['RaptorRig']; sc=bpy.context.scene; sc.render.fps=30; PB=arm.pose.bones
up=lambda: bpy.context.view_layer.update()
def use(a):
    arm.animation_data.action=a; arm.animation_data.action_slot=a.slots[0]
act={k:bpy.data.actions['RaptorRig|RaptorRig|'+k] for k in('Run','Stalk')}
LEN=dict(Run=16,Stalk=40)
def sample(cl,ph):
    use(act[cl]); f=1+LEN[cl]*(ph%1); sc.frame_set(int(f),subframe=f-int(f))
    loc={b.name:(b.location.copy(),b.rotation_quaternion.copy() if b.rotation_mode=='QUATERNION' else b.rotation_euler.to_quaternion()) for b in PB}
    legs={}
    for s in 'LR':
        a,b,t=PB['foot.'+s].head,PB['toes.'+s].head,PB['toes.'+s].tail
        legs[s]=(b.copy(),math.atan2(a.z-b.z,-(a.y-b.y)),math.atan2(t.z-b.z,t.y-b.y))
    return loc,legs
mix=lambda a,b,t:a+(b-a)*t
def leg(ph,s):
    ph%=1; off=0 if s=='L' else .5; travel=STRIDE*STANCE
    if ph<STANCE: k=ph/STANCE; r,q=k*RUN_ST,k*STALK_ST
    else: k=(ph-STANCE)/(1-STANCE); r,q=RUN_ST+k*(1-RUN_ST),STALK_ST+k*(1-STALK_ST)
    R,Q=sample('Run',r+off)[1][s],sample('Stalk',q+off)[1][s]
    pitch,toe=mix(Q[1],R[1],MIX),mix(Q[2],R[2],MIX); x=mix(Q[0].x,R[0].x,MIX)
    if ph<STANCE:
        z=-.290+max(0,k-.8)/.2*.008
        return Vector((x,AHEAD-STRIDE*ph,z)),pitch,toe
    h0,h1=AHEAD-travel,AHEAD; t=-STRIDE*(1-STANCE)*.8; k2,k3=k*k,k**3
    y=(2*k3-3*k2+1)*h0+(k3-2*k2+k)*t+(-2*k3+3*k2)*h1+(k3-k2)*t
    z=-.290+.008*(1-k)+.118*math.sin(math.pi*k**.85)**1.15
    return Vector((x,y,z)),pitch,toe
def turn(b,to): # swing a bone about its head so that it points along a direction
    M=b.matrix.copy(); d=(b.tail-b.head).normalized(); q=d.rotation_difference(to.normalized())
    h=M.to_translation(); b.matrix=Matrix.Translation(h)@q.to_matrix().to_4x4()@Matrix.Translation(-h)@M; up()
new=bpy.data.actions.new('Trot'); poses=[]
for i in range(FRAMES+1):
    ph=i/FRAMES; A,B=sample('Stalk',ph)[0],sample('Run',ph)[0]; legs={s:leg(ph+(0 if s=='L' else .5),s) for s in 'LR'}
    poses.append((ph,A,B,legs))
arm.animation_data.action=None; worst=0
arm.animation_data.action=new; 
for i,(ph,A,B,legs) in enumerate(poses):
    sc.frame_set(i+1)
    for b in PB:
        b.rotation_mode='QUATERNION'; (l0,q0),(l1,q1)=A[b.name],B[b.name]
        if q0.dot(q1)<0: q1=-q1
        b.location=l0.lerp(l1,MIX); b.rotation_quaternion=q0.slerp(q1,MIX); b.scale=(1,1,1)
    up()
    h=PB['hips']; M=h.matrix.copy(); M.translation.z=.043+.013*math.cos(4*math.pi*(ph-.21)); h.matrix=M; up()
    for s in 'LR':
        ball,pitch,toe=legs[s]; th,sh,ft,to=(PB[n+'.'+s] for n in('thigh','shin','foot','toes'))
        side=(PB['foot.'+s].head-PB['toes.'+s].head).x
        ankle=ball+Vector((0,-math.cos(pitch),math.sin(pitch)))*math.sqrt(max(1e-6,ft.length**2-side**2))+Vector((side,0,0))
        H=th.head.copy(); a,b_=th.length,sh.length; d=ankle-H; D=d.length; worst=max(worst,D/(a+b_)); D=min(D,(a+b_)*.995); d.normalize()
        K=th.tail-H; bend=(K-d*K.dot(d)).normalized(); c=(a*a+D*D-b_*b_)/(2*a*D); c=max(-1,min(1,c))
        knee=H+d*a*c+bend*a*math.sqrt(1-c*c); turn(th,knee-H); turn(sh,ankle-sh.head); turn(ft,ball-ft.head)
        t=(to.tail-to.head); flat=Vector((t.x,abs(t.y),0)).normalized(); turn(to,flat*math.cos(toe)+Vector((0,0,1))*math.sin(toe))
    for b in PB:
        b.keyframe_insert('location',frame=i+1); b.rotation_quaternion.normalize(); b.keyframe_insert('rotation_quaternion',frame=i+1); b.keyframe_insert('scale',frame=i+1)
print('longest leg reach',round(worst,3))
use(new)
for i in range(FRAMES+1):
    sc.frame_set(i+1); o=[]
    for s in 'LR': b=PB['toes.'+s].head; o.append('%s y%+.3f z%+.3f'%(s,b.y,b.z))
    print('TROT',i,' | '.join(o),'hips %.3f'%PB['hips'].head.z)
for a in list(bpy.data.actions):
    if a!=new: bpy.data.actions.remove(a)
bpy.ops.object.select_all(action='DESELECT')
e=bpy.data.objects.new('Keeps the rig one level down',None); sc.collection.objects.link(e); arm.select_set(True); e.select_set(True)
sc.frame_start,sc.frame_end=1,FRAMES+1
bpy.context.scene.name = 'Trot'  # the exporter names the clip after the scene
bpy.ops.export_scene.fbx(filepath=P+'RaptorTrot.fbx',use_selection=True,object_types={'ARMATURE','EMPTY'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',add_leaf_bones=False,bake_anim=True,bake_anim_use_all_actions=False,bake_anim_use_nla_strips=False,bake_anim_force_startend_keying=True,bake_anim_simplify_factor=0,path_mode='STRIP',embed_textures=False)
