import bpy,bmesh,numpy as np,math,random
from mathutils import Vector,Matrix,kdtree
random.seed(3)
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath='/tmp/rap/r.glb')
ob=[o for o in bpy.data.objects if o.type=='MESH'][0]
for o in list(bpy.data.objects):
    if o!=ob: bpy.data.objects.remove(o)
ob.parent=None;ob.name='Raptor';sc=bpy.context.scene
def lip(y): return float(np.interp(y,[.36,.385,.413,.4555,.4916,.51],[.233,.240,.247,.238,.2335,.232]))
HY=.388
# --- clean + cut mouth
bm=bmesh.new();bm.from_mesh(ob.data)
bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=1e-6)
seen=set();kill=[]
for v in bm.verts:
    if v in seen: continue
    st=[v];comp=[];seen.add(v)
    while st:
        a=st.pop();comp.append(a)
        for e in a.link_edges:
            b=e.other_vert(a)
            if b not in seen: seen.add(b);st.append(b)
    if len(comp)<400: kill+=comp
print('specks removed',len(kill))
bmesh.ops.delete(bm,geom=kill,context='VERTS')
hv=[v for v in bm.verts if v.co.y>.35 and v.co.z>.15]
for v in hv: v.co.z-=lip(v.co.y)
fs=[f for f in bm.faces if all(v.co.y>HY for v in f.verts) and all(v.co.z<.1 and v.co.z>-.1 for v in f.verts)]
g=set(fs)|{e for f in fs for e in f.edges}|{v for f in fs for v in f.verts}
r=bmesh.ops.bisect_plane(bm,geom=list(g),plane_co=(0,0,0),plane_no=(0,0,1),dist=1e-6)
cut=[e for e in r['geom_cut'] if isinstance(e,bmesh.types.BMEdge)]
jaw=bm.verts.layers.float.new('jawside')
new=bmesh.ops.split_edges(bm,edges=cut)
for v in bm.verts:
    v[jaw]=0
for v in [v for v in bm.verts if v.co.y>.35 and -.1<v.co.z<.1 and v.link_faces]:
    zc=sum(f.calc_center_median().z for f in v.link_faces)/len(v.link_faces)
    v[jaw]=1 if zc<0 else -1
hs=[v for v in bm.verts if v[jaw]!=0]
for v in hs: v.co.z+=lip(v.co.y)
bm.to_mesh(ob.data);bm.free()
me=ob.data
co=np.empty(len(me.vertices)*3);me.vertices.foreach_get('co',co);co=co.reshape(-1,3)
js=np.empty(len(co));me.attributes['jawside'].data.foreach_get('value',js)
print('cut',len(cut),'jaw verts',(js>0).sum())
# --- skeleton
P=dict(
 hips=((-.012,.03,.09),(-.012,.10,.10),None),
 spine=((-.012,.10,.10),(-.014,.18,.11),'hips'),
 chest=((-.014,.18,.11),(-.017,.275,.125),'spine'),
 neck1=((-.017,.275,.125),(-.016,.315,.195),'chest'),
 neck2=((-.016,.315,.195),(-.017,.355,.262),'neck1'),
 head=((-.017,.355,.262),(-.055,.495,.262),'neck2'),
 jaw=((-.024,.376,.238),(-.052,.49,.222),'head'))
tl=[(-.012,.02,.085),(-.002,-.08,.07),(.010,-.17,.08),(.023,-.26,.095),(.040,-.34,.108),(.062,-.42,.108),(.088,-.498,.086)]
for i in range(6): P[f'tail{i+1}']=(tl[i],tl[i+1],'hips' if i==0 else f'tail{i}')
for s,L in(('L',[(.062,.075,.06),(.100,.118,-.072),(.085,.014,-.168),(.097,.045,-.288),(.150,.145,-.312)]),
           ('R',[(-.075,.075,.06),(-.118,.105,-.07),(-.114,.036,-.188),(-.112,.105,-.288),(-.122,.215,-.312)])):
    for i,n in enumerate(('thigh','shin','foot','toes')): P[f'{n}.{s}']=(L[i],L[i+1],'hips' if i==0 else f"{('thigh','shin','foot')[i-1]}.{s}")
for s,L in(('L',[(.045,.225,.065),(.049,.238,.008),(.046,.278,-.022),(.042,.262,-.08)]),('R',[(-.065,.225,.065),(-.085,.232,.010),(-.080,.274,-.018),(-.076,.255,-.08)])):
    for i,n in enumerate(('upperarm','forearm','hand')): P[f'{n}.{s}']=(L[i],L[i+1],'chest' if i==0 else f"{('upperarm','forearm')[i-1]}.{s}")
ad=bpy.data.armatures.new('RaptorRig');arm=bpy.data.objects.new('RaptorRig',ad);sc.collection.objects.link(arm)
bpy.context.view_layer.objects.active=arm;bpy.ops.object.mode_set(mode='EDIT')
rt=ad.edit_bones.new('root');rt.head=(0,0,-.32);rt.tail=(0,.1,-.32);rt.use_deform=False
for n,(h,t,p) in P.items():
    b=ad.edit_bones.new(n);b.head=h;b.tail=t;b.parent=ad.edit_bones[p] if p else rt
bpy.ops.object.mode_set(mode='OBJECT')
# --- heat weights on a watertight proxy
px=ob.copy();px.data=ob.data.copy();sc.collection.objects.link(px);px.data.materials.clear()
bpy.ops.object.select_all(action='DESELECT');px.select_set(True);bpy.context.view_layer.objects.active=px
px.data.remesh_voxel_size=.0055;bpy.ops.object.voxel_remesh()
ad.bones['jaw'].use_deform=False
arm.select_set(True);bpy.context.view_layer.objects.active=arm
print('heat',bpy.ops.object.parent_set(type='ARMATURE_AUTO'),len(px.data.vertices))
names=[g.name for g in px.vertex_groups];W=np.zeros((len(px.data.vertices),len(names)))
for v in px.data.vertices:
    for g_ in v.groups: W[v.index,g_.group]=g_.weight
print('unweighted',(W.sum(1)<1e-3).sum())
pc=np.array([v.co[:] for v in px.data.vertices]);good=np.where(W.sum(1)>1e-3)[0]
kd=kdtree.KDTree(len(good))
for i in good: kd.insert(pc[i],int(i))
kd.balance()
OW=np.zeros((len(co),len(names)))
for i,c in enumerate(co):
    for _,j,d in kd.find_n(c,5): OW[i]+=W[j]/(d+.0008)
OW/=OW.sum(1,keepdims=True)
bpy.data.objects.remove(px);ad.bones['jaw'].use_deform=True
# head is rigid; jaw below the lips
hi,ni=names.index('head'),names.index('neck2')
t=np.clip((co[:,1]-.345)/.035,0,1)*(co[:,2]>.19);t=t*t*(3-2*t)
OW*=(1-t)[:,None];OW[:,hi]+=t
low=(js>0)&(co[:,1]>HY)
f=np.zeros(len(co));f[low]=1
z0=np.array([lip(y) for y in co[:,1]])
fb=np.clip((co[:,1]-.358)/(HY-.358),0,1)*np.clip((z0-co[:,2])/.012+.3,0,1)*(co[:,1]<=HY)*(co[:,2]>.19)
f=np.maximum(f,fb);JW=OW[:,hi]*f;OW[:,hi]-=JW
names.append('jaw');OW=np.c_[OW,JW]
def setw(o,W_,nm):
    k=np.argsort(-W_,1)[:,:4]
    for n in nm: o.vertex_groups.new(name=n)
    for i in range(len(W_)):
        s=W_[i,k[i]].sum()
        for j in k[i]:
            if W_[i,j]>.004: o.vertex_groups[int(j)].add([i],float(W_[i,j]/s),'REPLACE')
q=np.clip((abs(co[:,0]+.012)-.028)/.035,0,1);q=q*q*(3-2*q);q=np.where(co[:,2]>-.07,q,1)
for n in('thigh.L','thigh.R','shin.L','shin.R'):
    j=names.index(n);side=np.where((co[:,0]+.012)*(1 if n[-1]=='L' else -1)>0,q,0) if n[:5]=='thigh' else np.where(co[:,1]>.17,np.where(co[:,2]>-.03,0,1),1)
    lost=OW[:,j]*(1-side);OW[:,j]*=side;u=np.clip((co[:,1]-.08)/.06,0,1);OW[:,names.index('hips')]+=lost*(1-u);OW[:,names.index('spine')]+=lost*u
setw(ob,OW,names)
# --- mouth lining, teeth, claws
def mat(n,c,r,s=.5):
    m=bpy.data.materials.new(n);m.use_nodes=True;b=m.node_tree.nodes['Principled BSDF'];b.inputs['Base Color'].default_value=(*c,1);b.inputs['Roughness'].default_value=r;return m
mm=mat('Mouth',(.16,.018,.016),.35);mt=mat('Teeth',(.72,.62,.42),.3);mc=mat('Claw',(.018,.016,.015),.28)
V=[];F=[];M=[];B=[]
def add(vs,fs,m,b):
    k=len(V);V.extend(vs);B.extend(b if isinstance(b,list) else [b]*len(vs));F.extend([[i+k for i in f] for f in fs]);M.extend([m]*len(fs))
def horn(base,d,bend,L,r,m,bone,n=8,seg=7,flat=.6):
    d=Vector(d).normalized();bend=Vector(bend);p=Vector(base);vs=[];side=d.cross(bend).normalized()
    for i in range(seg):
        u=i/seg;rr=r*(1-u)**.75;up=side.cross(d).normalized()
        for a in range(n):
            q=2*math.pi*a/n;vs.append(p+side*math.cos(q)*rr*flat+up*math.sin(q)*rr)
        p=p+d*(L/seg);d=(d+bend/seg).normalized()
    vs.append(p);fs=[[i*n+a,i*n+(a+1)%n,(i+1)*n+(a+1)%n,(i+1)*n+a] for i in range(seg-1) for a in range(n)]
    fs+=[[(seg-1)*n+a,(seg-1)*n+(a+1)%n,seg*n] for a in range(n)]
    add(vs,fs,m,bone)
def edge(y,lo):
    q=co[(abs(co[:,1]-y)<.0035)&(abs(co[:,2]-lip(y))<.004)&((js>0) if lo else (js<0))]
    return q[:,0].min(),q[:,0].max()
ys=np.linspace(.391,.489,15)
for lo in(0,1):
    vs=[];ny=len(ys);nx=9;E_=[edge(y,lo) for y in ys]
    for y,(a,b) in zip(ys,E_):
        for i in range(nx):
            u=i/(nx-1);x=a+(b-a)*(.04+.92*u);arch=math.sin(math.pi*u)
            vs.append((x,y,lip(y)+(-.012*arch if lo else .014*arch)))
    add(vs,[[r*nx+i,r*nx+i+1,(r+1)*nx+i+1,(r+1)*nx+i] for r in range(ny-1) for i in range(nx-1)],0,'jaw' if lo else 'head')
    for si in(0,1):
        for k,y in enumerate(np.linspace(.402,.486,10 if not lo else 9)):
            y+=random.uniform(-.001,.001);a,b=edge(y,lo);x=(a+.0035) if si==0 else (b-.0035)
            L=(.0125 if not lo else .0095)*(1+.45*math.sin(k*1.9))*(0.75+.5*math.sin((y-.40)/.09*math.pi))
            horn((x,y,lip(y)+(.003 if not lo else -.003)),(0,-.05,-1 if not lo else 1),(0,-.45,0),L+.004,.0038,1,'jaw' if lo else 'head',6,5,.7)
    # front teeth
    a,b=edge(.489,lo)
    for x in np.linspace(a+.004,b-.004,5): horn((x,.4895,lip(.489)+(.003 if not lo else -.003)),(0,0,-1 if not lo else 1),(0,-.4,0),.011,.0026,1,'jaw' if lo else 'head',6,5,.7)
# tongue
vs=[];n=10
for i in range(12):
    u=i/11;y=.392+.075*u;a,b=edge(y,1);cx=(a+b)/2;w=(b-a)*.27*math.sqrt(max(0.02,1-u**4))
    for k in range(n):
        q=2*math.pi*k/n;vs.append((cx+w*math.cos(q),y,lip(y)-.007+.004*math.sin(q)+.004*u))
add(vs,[[i*n+k,i*n+(k+1)%n,(i+1)*n+(k+1)%n,(i+1)*n+k] for i in range(11) for k in range(n)]+[list(range(11*n,12*n))],0,'jaw')
# sickle claws on the inner toe
horn((.095,.064,-.297),(-.04,.55,.85),(0,.6,-2.2),.068,.0125,2,'toes.L',10,12)
horn((-.100,.122,-.297),(.04,.55,.85),(0,.6,-2.2),.068,.0125,2,'toes.R',10,12)
em=bpy.data.meshes.new('RaptorDetails');em.from_pydata(V,[],F);eo=bpy.data.objects.new('RaptorDetails',em);sc.collection.objects.link(eo)
for m in(mm,mt,mc): em.materials.append(m)
em.polygons.foreach_set('material_index',M);em.polygons.foreach_set('use_smooth',[True]*len(M))
bm=bmesh.new();bm.from_mesh(em);bmesh.ops.recalc_face_normals(bm,faces=[f for f in bm.faces if f.material_index]);bm.to_mesh(em);bm.free()
for n in sorted(set(B)): eo.vertex_groups.new(name=n).add([i for i,b in enumerate(B) if b==n],1,'REPLACE')
for o in(ob,eo):
    o.parent=arm;m=o.modifiers.new('Rig','ARMATURE') if not any(x.type=='ARMATURE' for x in o.modifiers) else None
    if m: m.object=arm
bpy.ops.file.pack_all();bpy.ops.wm.save_as_mainfile(filepath='/tmp/rap/rigged.blend')
