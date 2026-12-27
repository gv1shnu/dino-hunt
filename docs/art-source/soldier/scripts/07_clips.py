import sys, os; HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,HERE); from look import *; from poses import *; from clips import *
R=os.path.dirname(HERE)+'/'; bpy.ops.wm.open_mainfile(filepath=R+'work/rig.blend'); s=bpy.context.scene; ro=bpy.data.objects['Rig']; rig=Rig(ro); s.render.fps=30; far=bpy.data.objects['SoldierFar']; lo=bpy.data.objects['Soldier']
ro.animation_data_create(); worst={}
for name,(T,loop,f,h) in CLIPS.items():
    act=bpy.data.actions.new(name); act.use_fake_user=True; ro.animation_data.action=act; N=round(T*30); vals={b:[] for b in ORDER}; miss={}
    for i in range(N+1):
        P,D,m=solve(f(T*((i%N) if loop else i)/N)); 
        for k,v in m.items(): miss[k]=max(miss.get(k,0),abs(v))
        for b,M in rig.basis(P,D).items(): l,q,_=Matrix(M.tolist()).decompose(); vals[b].append((l,q))
    for b in ORDER:
        q0=None; Q=[]
        for l,q in vals[b]:
            if q0 is not None and q0.dot(q)<0: q=-q
            Q.append(q.copy()); q0=Q[-1]
        rows=[('rotation_quaternion',i,[q[i] for q in Q]) for i in range(4)]
        if b in('Hips','Mag','Egg'): rows+=[('location',i,[l[i] for l,_ in vals[b]]) for i in range(3)]
        for path,i,v in rows:
            fc=act.fcurves.new('pose.bones["%s"].%s'%(b,path),index=i,action_group=b); fc.keyframe_points.add(N+1); fc.keyframe_points.foreach_set('co',[c for k,x in enumerate(v) for c in (k,x)]); fc.keyframe_points.foreach_set('interpolation',[1]*(N+1)); fc.update()
    print('%-10s'%name,N,{k:round(v,3) for k,v in miss.items() if (v>.004 and 'Twist' not in k)})
# do planted feet stay put, between the frames too?
for name,g in (('Walk',WALK),('Jog',JOG),('Run',RUN),('RunBack',BACK),('RunLeft',SIDE(1)),('RunRight',SIDE(-1))):
    ro.animation_data.action=bpy.data.actions[name]; N=round(g['T']*30); out=[]
    for side,pre,o in ((1,'Left',0),(-1,'Right',.5)):
        pts=[]
        for k in range(0,N*4):
            ph=(k/(N*4)+o)%1
            if .06<ph/g['stance']<.94:
                s.frame_set(k//4,subframe=(k%4)/4); q=np.array(ro.pose.bones[pre+'Toes'].head); pts.append((ph,q+g['dir']*g['v']*g['T']*ph))
        pts.sort(key=lambda a:a[0]); A=np.array([p for _,p in pts]); out.append(round(float(np.linalg.norm((A-A.mean(0))[:,:2],axis=1).max()*1000),1)); out.append(round(float(np.ptp(A[:,2])*1000),1))
    print('drift mm (flat, height) left/right',name,out)
rf=prop('rf',rifle(),(.02,.022,.025,1)); ps=prop('ps',pistol(),(.02,.022,.025,1)); eg=prop('eg',egg(),(.6,.53,.4,1)); 
for o in (rf,ps,eg): o.name='prop_'+o.name
bpy.ops.wm.save_as_mainfile(filepath=R+'work/anim.blend')
import subprocess; s.cycles.samples=6; far.hide_render=True
want=sys.argv[1:] or list(CLIPS)
floor=bpy.data.meshes.new('fl'); floor.from_pydata([(-4,-4,0),(4,-4,0),(4,4,0),(-4,4,0)],[],[(0,1,2,3)]); fo=bpy.data.objects.new('fl',floor); s.collection.objects.link(fo)
for name in want:
    T,loop,f,h=CLIPS[name]; ro.animation_data.action=bpy.data.actions[name]; N=round(T*30); K=8
    for j in range(K):
        fr=round(N*j/(K if loop else K-1)); s.frame_set(fr); P={b.name:np.array(b.head) for b in ro.pose.bones}
        rf.hide_render=h!='r'; ps.hide_render=eg.hide_render=h!='e'; rf.matrix_world=ps.matrix_world=Matrix(gunframe(P,0).tolist()); eg.matrix_world=Matrix(eggframe(P,0).tolist()); 
        c=(0,0,.9) if not name.startswith('Death') else (0,0,.7)
        shoot(R+'work/c-%s-%d.png'%(name,j),c,(3,-1.1,1.6),ortho=2.3 if not name.startswith('Death') else 3.0,res=(300,330))
    print('shown',name)
