import sys, os; HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,HERE); from look import *; from skel import *; from mathutils import Matrix; from mathutils.kdtree import KDTree
R=os.path.dirname(HERE)+'/'
bpy.ops.wm.open_mainfile(filepath=R+'work/low.blend'); s=bpy.context.scene; lo=bpy.data.objects['Soldier']; far=bpy.data.objects['SoldierFar']
ar=bpy.data.armatures.new('Rig'); rig=bpy.data.objects.new('Rig',ar); s.collection.objects.link(rig)
bpy.ops.object.select_all(action='DESELECT'); rig.select_set(True); bpy.context.view_layer.objects.active=rig; bpy.ops.object.mode_set(mode='EDIT')
for b in ORDER:
    h,t,p=L[b]; e=ar.edit_bones.new(b); e.head=h; e.tail=t
    if p: e.parent=ar.edit_bones[p]
    e.align_roll(Vector((0,-1,0)) if abs((t-h)[1])<.9*np.linalg.norm(t-h) else Vector((0,0,1)))
    e.use_deform=not b.startswith(('Gun','Egg','Mag','Sling')); 
bpy.ops.object.mode_set(mode='OBJECT')
for o in (lo,far): o.vertex_groups.clear(); o.parent=None
bpy.ops.object.select_all(action='DESELECT'); lo.select_set(True); rig.select_set(True); bpy.context.view_layer.objects.active=rig; bpy.ops.object.parent_set(type='ARMATURE_AUTO')
names=[g.name for g in lo.vertex_groups]; ix={k:i for i,k in enumerate(names)}
Wt=np.zeros((len(lo.data.vertices),len(names)))
for v in lo.data.vertices:
    for g in v.groups: Wt[v.index,g.group]=g.weight
print('without weights',int((Wt.sum(1)<.01).sum()),'of',len(Wt))
C=np.array([v.co for v in lo.data.vertices]); 
# the colour under every vertex, from the blue picture: cloth is blue, gear is not
im=bpy.data.images['soldier_blue.png']; px=np.array(im.pixels[:]).reshape(2048,2048,4); uv=np.zeros((len(C),2))
for l in lo.data.loops: uv[l.vertex_index]=lo.data.uv_layers[0].data[l.index].uv
col=px[np.clip((uv[:,1]*2047).astype(int),0,2047),np.clip((uv[:,0]*2047).astype(int),0,2047),:3]; cloth=(col[:,2]>col[:,0]*1.6)
x,y,z=C.T; ax=abs(x); st=lambda v,a,b: np.clip((v-a)/(b-a),0,1)**2*(3-2*np.clip((v-a)/(b-a),0,1))
def rigid(mask,mix):
    k=np.zeros((mask.sum(),len(names)))
    for b,w in mix.items(): k[:,ix[b]]=w[mask] if isinstance(w,np.ndarray) else w
    Wt[mask]=k
arm=(ax>.215+.0*z)&((ax-.215)*.87+(1.425-z)*.0>-.0)&(z>.8)&(ax+0>.20+(z<1.28)*.06)
gear=~cloth
# head: helmet, goggles and mask in one piece; the neck cloth bends
h=st(z,1.50,1.56); m=(z>1.50)&(ax<.16); rigid(m,dict(Head=h,Neck=1-h))
m=(z>1.44)&(z<=1.50)&(ax<.09)&gear; h=st(z,1.44,1.50); rigid(m,dict(Neck=h,UpperChest=1-h))
# plate carrier with its pouches
m=gear&(z>1.03)&(z<1.50)&(ax<.235)&~((ax>.17)&(z>1.44))&((ax<.15)|(z<1.33))&~((z>1.44)&(ax<.09)); h=st(z,1.22,1.40); rigid(m,dict(Chest=1-h,UpperChest=h)); vest=m
# belt and what hangs on it
m=gear&(z>.90)&(z<=1.03)&(ax<.24); rigid(m,dict(Hips=1.0))
for pre,s_ in (('Left',1),('Right',-1)):
    on=x*s_>0
    m=gear&on&(z>.58)&(z<=.90)&(ax>.02); w=st(z,.80,.90)*(ax<.12); rigid(m,{pre+'UpperLeg':1-w,'Hips':w})
    if s_<0: m=on&(ax>.185)&(z>.55)&(z<1.03)&gear&(ax<.36)&(abs(y)<.09)&~((ax>.40)); rigid(m,{pre+'UpperLeg':1.0})
    m=gear&on&(z>.38)&(z<=.62)&(y<.02); w=st(z,.47,.56); rigid(m,{pre+'UpperLeg':w,pre+'LowerLeg':1-w})
    m=on&(z<.30)&gear; w=st(z,.10,.16); t=st(-y,.02,.055)*(z<.09); rigid(m,{pre+'LowerLeg':w,pre+'Foot':(1-w)*(1-t),pre+'Toes':(1-w)*t})
    # hands: fingers by where they start, so neighbours do not drag each other
    H=handrest(pre); w0=L[pre+'Hand'][0]; q=(C-w0)@H; al,th=q[:,0],q[:,1]; hand=(ax>.39)&(z<1.045)&on&(al>-.02)
    wr=st(al,-.02,.02); ip=(L[pre+'IndexProximal'][0]-w0)@H; mp=(L[pre+'MiddleProximal'][0]-w0)@H; split=(ip[1]+mp[1])/2-.004
    tp=L[pre+'ThumbProximal'][0]; td=n(L[pre+'ThumbDistal'][1]-tp); dt=C-tp; along=dt@td; off=np.linalg.norm(dt-np.outer(along,td),axis=1)
    fd=n(L[pre+'IndexProximal'][1]-L[pre+'IndexProximal'][0]); 
    thumb=hand&(along>-.005)&(off<.026)&(x*s_<.452)&(z>.87); fing=hand&~thumb&(al>.105)
    W0=np.zeros((len(C),len(names))); W0[:,ix[pre+'Hand']]=wr; W0[:,ix[pre+'ForeTwist']]=1-wr
    a1=st(al,.110,.135); a2=st(al,.150,.168); I_=th>split
    for nm,sel in (('Index',I_),('Middle',~I_)):
        k=fing&sel; W0[k]=0; W0[k,ix[pre+'Hand']]=(1-a1)[k]; W0[k,ix[pre+nm+'Proximal']]=(a1*(1-a2))[k]; W0[k,ix[pre+nm+'Distal']]=(a1*a2)[k]
    b1=st(along,-.005,.02); b2=st(along,.040,.058); k=thumb; W0[k]=0; W0[k,ix[pre+'Hand']]=(1-b1)[k]; W0[k,ix[pre+'ThumbProximal']]=(b1*(1-b2))[k]; W0[k,ix[pre+'ThumbDistal']]=(b1*b2)[k]
    Wt[hand]=W0[hand]
# cloth listens only to the bones of its own part
def keep(mask,ok):
    drop=[i for k,i in ix.items() if not ok(k)]; q=Wt[mask]; q[:,drop]=0; Wt[mask]=q
S0=L['LeftUpperArm'][0]; E0=L['LeftLowerArm'][0]; W0_=L['LeftHand'][0]; CA=np.stack([ax,y,z],1)
def seg(a,b): t=np.clip(((CA-a)@(b-a))/((b-a)@(b-a)),0,1); return np.linalg.norm(CA-(a+t[:,None]*(b-a)),axis=1),t
d1,t1=seg(S0,E0); d2,t2=seg(E0,W0_); sleeve=(np.minimum(d1,d2)<.105)&(z>.95)&(ax>.17+.06*np.clip((1.36-z)/.2,0,1.2)); armb=('Shoulder','UpperArm','LowerArm','ForeTwist'); legb=('UpperLeg','LowerLeg','Foot','Toes','Hips')
legs=(z<1.0)&(ax<.36)&~((ax>.39)); keep(legs&cloth,lambda k:k.endswith(legb) or k=='Spine')
keep(sleeve&cloth&~legs,lambda k:k.endswith(armb) or k in('UpperChest','Chest')); far_=sleeve&cloth&(t1>.45); keep(far_,lambda k:k.endswith(armb[1:]))
keep(cloth&~sleeve&~legs&(z<1.5)&(ax<.30),lambda k:k in('Hips','Spine','Chest','UpperChest') or k.endswith(('Shoulder','UpperArm')) and True)
low=cloth&~sleeve&~legs&(z<1.30)&(ax<.30); keep(low,lambda k:k in('Hips','Spine','Chest','UpperChest'))
print('sleeve',sleeve.sum(),'legs',legs.sum(),'emptied',int((Wt.sum(1)<=.01).sum()))
# whoever got nothing takes the nearest neighbour's
kd=KDTree(len(C)); [kd.insert(c,i) for i,c in enumerate(C) if Wt[i].sum()>.01]; kd.balance()
for i in np.where(Wt.sum(1)<=.01)[0]: Wt[i]=Wt[kd.find(C[i])[1]]
# sleeves and trousers: one smoothing pass over cloth so folds do not tear, gear stays rigid
nb=[[] for _ in C]; 
for e in lo.data.edges: a,b=e.vertices; nb[a].append(b); nb[b].append(a)
for _ in range(3):
    N=Wt.copy()
    for i in np.where(cloth)[0]: N[i]=.5*Wt[i]+.5*Wt[nb[i]].mean(0) if nb[i] else Wt[i]
    Wt=N
o4=np.argsort(-Wt,1)[:,4:]; np.put_along_axis(Wt,o4,0,1); Wt/=Wt.sum(1,keepdims=True)
def write(o,W):
    o.vertex_groups.clear(); gs=[o.vertex_groups.new(name=k) for k in names]
    for i in range(len(W)):
        for g in np.nonzero(W[i]>.002)[0]: gs[g].add([i],float(W[i,g]),'REPLACE')
    for m in list(o.modifiers): o.modifiers.remove(m)
    m=o.modifiers.new('a','ARMATURE'); m.object=rig; o.parent=rig
write(lo,Wt); kd=KDTree(len(C)); [kd.insert(c,i) for i,c in enumerate(C)]; kd.balance(); write(far,np.array([sum(Wt[i]*(1/(d+1e-4)) for _,i,d in kd.find_n(v.co,3))/sum(1/(d+1e-4) for _,i,d in kd.find_n(v.co,3)) for v in far.data.vertices]))
bpy.data.objects['High'].hide_render=True; bpy.ops.wm.save_as_mainfile(filepath=R+'work/rig.blend')
