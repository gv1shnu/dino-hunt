import bpy,sys,random,math
from mathutils import Vector
shotn,lo,hi,step=sys.argv[-4],int(sys.argv[-3]),int(sys.argv[-2]),int(sys.argv[-1])
bpy.ops.wm.open_mainfile(filepath='/tmp/rap/animated.blend')
arm=bpy.data.objects['RaptorRig'];sc=bpy.context.scene;random.seed(5)
FOG=(.011,.018,.024);T=.925
w=bpy.data.worlds.new('w');sc.world=w;w.use_nodes=True;b=w.node_tree.nodes['Background'];b.inputs[0].default_value=(*FOG,1);b.inputs[1].default_value=1.6
def mat(n,c,r=.9,dens=.33):
    m=bpy.data.materials.new(n);m.use_nodes=True;t=m.node_tree;N=t.nodes;p=N['Principled BSDF'];p.inputs['Roughness'].default_value=r
    ns=N.new('ShaderNodeTexNoise');ns.inputs['Scale'].default_value=9;ns.noise_dimensions='3D';ob_=N.new('ShaderNodeTexCoord')
    mx=N.new('ShaderNodeMix');mx.data_type='RGBA';mx.inputs[6].default_value=(*[x*.45 for x in c],1);mx.inputs[7].default_value=(*c,1)
    t.links.new(ns.outputs[0],mx.inputs[0]);t.links.new(mx.outputs[2],p.inputs['Base Color'])
    cd=N.new('ShaderNodeCameraData');mm=N.new('ShaderNodeMath');mm.operation='MULTIPLY';mm.inputs[1].default_value=-dens;ex=N.new('ShaderNodeMath');ex.operation='EXPONENT'
    em=N.new('ShaderNodeEmission');em.inputs[0].default_value=(*FOG,1);em.inputs[1].default_value=1.6;ms=N.new('ShaderNodeMixShader')
    t.links.new(cd.outputs['View Distance'],mm.inputs[0]);t.links.new(mm.outputs[0],ex.inputs[0]);t.links.new(ex.outputs[0],ms.inputs[0]);t.links.new(em.outputs[0],ms.inputs[1]);t.links.new(p.outputs[0],ms.inputs[2]);t.links.new(ms.outputs[0],N['Material Output'].inputs[0]);return m
Z=-.322
def mesh(n,V,F,m,par=None):
    d=bpy.data.meshes.new(n);d.from_pydata(V,[],F);d.materials.append(m);o=bpy.data.objects.new(n,d);sc.collection.objects.link(o);o.parent=par;return o
mg=mat('mud',(.075,.055,.036),.75);mgr=mat('grass',(.05,.085,.022),.7);mtr=mat('bark',(.05,.04,.03))
mesh('ground',[(-30,-30,Z),(30,-30,Z),(30,30,Z),(-30,30,Z)],[(0,1,2,3)],mg)
mv=bpy.data.objects.new('move',None);sc.collection.objects.link(mv)
# grass tufts and stones, repeating every stride so the run loops
V=[];F=[];SV=[];SF=[];run=shotn[0]=='r'
def blade(x,y,h):
    a=random.uniform(0,6.28);wd=.006;l=random.uniform(.2,.6)*h;k=len(V);c,s=math.cos(a),math.sin(a);lx,ly=random.uniform(-1,1)*l,random.uniform(-1,1)*l
    V.extend([(x-c*wd,y-s*wd,Z),(x+c*wd,y+s*wd,Z),(x+c*wd*.7+lx*.35,y+s*wd*.7+ly*.35,Z+h*.6),(x-c*wd*.7+lx*.35,y-s*wd*.7+ly*.35,Z+h*.6),(x+lx,y+ly,Z+h)]);F.extend([(k,k+1,k+2,k+3),(k+3,k+2,k+4)])
tufts=[]
for _ in range(120 if run else 900):
    x=random.choice((-1,1))*random.uniform(.32,3.2);y=random.uniform(0,T) if run else random.uniform(-6,3);tufts.append((x,y,random.uniform(.08,.26)*(1 if abs(x)>.5 else .5),random.randint(7,14)))
reps=range(-8,8) if run else [0]
st=[(random.uniform(-2,2),random.uniform(0,T) if run else random.uniform(-4,3),random.uniform(.006,.022)) for _ in range(50 if run else 300)]
for r in reps:
    random.seed(9)
    for x,y,h,n in tufts:
        for _ in range(n): blade(x+random.gauss(0,.03),y+r*T*(1 if run else 0)+random.gauss(0,.03),h*random.uniform(.6,1.1))
    for x,y,q in st:
        k=len(SV);y+=r*T if run else 0;SV.extend([(x-q,y,Z),(x,y-q,Z),(x+q,y,Z),(x,y+q,Z),(x,y,Z+q*.7)]);SF.extend([(k,k+1,k+4),(k+1,k+2,k+4),(k+2,k+3,k+4),(k+3,k,k+4)])
mesh('grass',V,F,mgr,mv);mesh('stones',SV,SF,mg,mv)
random.seed(21);tr=[(random.choice((-1,1))*random.uniform(1.3,4.5),random.uniform(0,T*2) if run else random.uniform(-7,1.2),random.uniform(.05,.13)) for _ in range(3 if run else 34)]
for r in (range(-6,6) if run else [0]):
    for x,y,q in tr:
        n=10;vs=[(x+q*(1.25-.35*k)*math.cos(6.283*a/n),y+r*T*2+q*(1.25-.35*k)*math.sin(6.283*a/n),Z+3.5*k) for k in(0,1) for a in range(n)]
        o=mesh('tree',vs,[(a,(a+1)%n,n+(a+1)%n,n+a) for a in range(n)],mtr,None if run else None)
def light(loc,tgt,e,c,s,par=None):
    l=bpy.data.lights.new('l','AREA');l.energy=e;l.color=c;l.size=s;o=bpy.data.objects.new('l',l);sc.collection.objects.link(o);o.location=loc;o.rotation_euler=(Vector(tgt)-Vector(loc)).to_track_quat('-Z','Y').to_euler();o.parent=par
foll=bpy.data.objects.new('foll',None);sc.collection.objects.link(foll)
light((-2.2,-1.6,2.2),(0,.1,.1),95,(.6,.76,1),1.2,foll);light((2.4,1.8,1.6),(0,.2,.1),62,(1,.86,.68),1.0,foll);light((.3,3.2,.5),(0,.3,.1),14 if run else 16,(1,.8,.6),.6,foll)
c=bpy.data.cameras.new('c');co=bpy.data.objects.new('c',c);sc.collection.objects.link(co);sc.camera=co
def aim(l,t): co.location=l;co.rotation_euler=(Vector(t)-Vector(l)).to_track_quat('-Z','Y').to_euler()
arm.animation_data.action=bpy.data.actions['Run' if run else 'Lunge']
sc.render.threads_mode='FIXED';sc.render.threads=2
sc.render.engine='CYCLES';sc.cycles.samples=12;sc.cycles.use_denoising=True;sc.cycles.max_bounces=3;sc.render.resolution_x=1280;sc.render.resolution_y=720;sc.view_settings.view_transform='AgX';sc.view_settings.exposure=.5
sc.render.image_settings.file_format='JPEG';sc.render.image_settings.quality=94;sc.render.use_persistent_data=True
sm=[0,0]
for f in range(lo,hi+1,step):
    sc.frame_set(f)
    if run: mv.location.y=-T*((f-1)%16)/16
    if shotn=='rs': c.lens=40;aim((2.0,.25,.06),(0,.02,-.01))
    if shotn=='rf': c.lens=38;aim((.95,1.75,-.1),(0,.12,.03))
    if shotn[0]=='l':
        hd=arm.matrix_world@arm.pose.bones['head'].tail;hy=(arm.matrix_world@arm.pose.bones['hips'].head).y;foll.location.y=hy*.75
    if shotn=='lf':
        c.lens=24;k=max(0,(f-30)/7);sh=.02*math.exp(-max(0,f-33)/5)*math.sin(f*2.4) if f>=33 else 0
        aim((-.02+sh,2.13+.1*min(1,k),.16+sh*.7-.05*min(1,k)),(hd.x*.6,hd.y-.35,.62*hd.z+.02))
    if shotn=='ls': c.lens=34;aim((2.5,.75+hy*.12,.02),(0,.32+hy*.62,.12))
    sc.render.filepath=f'/tmp/rap/f/{shotn}{f:03d}.jpg';bpy.ops.render.render(write_still=True)
