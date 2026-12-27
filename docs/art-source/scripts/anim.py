import bpy,math,numpy as np
from mathutils import Vector,Matrix,Quaternion
arm=bpy.data.objects['RaptorRig'];BN=arm.data.bones;order=[b.name for b in BN]
RH={b.name:b.head_local.copy() for b in BN};RT={b.name:b.tail_local.copy() for b in BN};RM={b.name:b.matrix_local.copy() for b in BN}
for pb in arm.pose.bones: pb.rotation_mode='QUATERNION'
def R(p=0,y=0,r=0): # degrees: pitch up(+), yaw to raptor's left(+), roll
    d=math.radians;return Matrix.Rotation(d(y),4,'Z')@Matrix.Rotation(d(p),4,'X')@Matrix.Rotation(d(r),4,'Y')
def frame(d,ref):
    y=d.normalized();x=(ref-y*ref.dot(y)).normalized();z=x.cross(y);return Matrix((x,y,z)).transposed()
def place(b,h,t,ref,refrest):
    rot=(frame(t-h,ref)@frame(RT[b]-RH[b],refrest).transposed()).to_4x4()
    return Matrix.Translation(h)@rot@Matrix.Translation(-RH[b])
X=Vector((1,0,0))
L={b:(RT[b]-RH[b]).length for b in order}
def pose(fr,rots,hip_off,hip_rot,feet):
    """rots: bone->Matrix; feet: side->(ball Vector, meta pitch deg, toe pitch deg)"""
    D={'root':Matrix.Identity(4)};c=RH['hips']+Vector((0,.05,0))
    for b in order:
        if b=='root': continue
        p=BN[b].parent.name;s=b[-2:] if b[-2:] in('.L','.R') else ''
        if b=='hips': D[b]=Matrix.Translation(Vector(hip_off)+c)@hip_rot@Matrix.Translation(-c);continue
        k=b[:-2] if s else b
        if k=='thigh':
            ball,mp,tp=feet[s[1]];ball=Vector(ball);h=D['hips']@RH[b];a=math.radians(mp)
            an=ball+L['foot'+s]*Vector((0,math.sin(a),math.cos(a)))
            v=an-h;d=v.length;l1,l2=L['thigh'+s],L['shin'+s];m=(l1+l2)*.992
            if d>m: an=h+v*(m/d);v=an-h;d=m;ball=an-L['foot'+s]*Vector((0,math.sin(a),math.cos(a)))
            d=max(d,abs(l1-l2)*1.15);u=v.normalized();ca=(l1*l1+d*d-l2*l2)/(2*l1*d);ca=max(-1,min(1,ca))
            pole=Vector((RT['thigh'+s].x*0+ (.25 if s=='.L' else -.25),1,.15));pole=(pole-u*pole.dot(u)).normalized()
            kn=h+u*l1*ca+pole*l1*math.sqrt(1-ca*ca)
            t=math.radians(tp);tip=ball+L['toes'+s]*Vector((.25*(1 if s=='.L' else -1),math.cos(t)*.95,-math.sin(t)-.12)).normalized()
            for n,q,w in(('thigh',h,kn),('shin',kn,an),('foot',an,ball),('toes',ball,tip)): D[n+s]=place(n+s,q,w,X,X)
            continue
        if k in('shin','foot','toes'): continue
        D[b]=D[p]@Matrix.Translation(RH[b])@rots.get(b,Matrix.Identity(4))@Matrix.Translation(-RH[b])
    for b in order:
        if b=='root': continue
        p=BN[b].parent.name;pb=arm.pose.bones[b]
        basis=(D[p]@RM[b]).inverted()@D[b]@RM[b]
        q=basis.to_quaternion();old=pb.rotation_quaternion
        if fr>1 and q.dot(old)<0: q.negate()
        pb.rotation_quaternion=q;pb.location=basis.to_translation()
        pb.keyframe_insert('rotation_quaternion',frame=fr);pb.keyframe_insert('location',frame=fr)
    return D
def cyc(p,ks,vs):
    p%=1;n=len(ks);K=[ks[-1]-1]+list(ks)+[ks[0]+1,ks[1]+1];Q=[vs[-1]]+list(vs)+[vs[0],vs[1]];K=[ks[-2]-1]+K;Q=[vs[-2]]+Q
    for i in range(1,len(K)-2):
        if K[i]<=p<K[i+1]:
            h=K[i+1]-K[i];t=(p-K[i])/h
            m0=(Q[i+1]-Q[i-1])/(K[i+1]-K[i-1])*h;m1=(Q[i+2]-Q[i])/(K[i+2]-K[i])*h
            return (2*t**3-3*t*t+1)*Q[i]+(t**3-2*t*t+t)*m0+(-2*t**3+3*t*t)*Q[i+1]+(t**3-t*t)*m1
K=[0,.2,.38,.5,.64,.8,.92]
BY=[.255,.07,-.0965,-.17,-.06,.17,.285];BZ=[-.288,-.288,-.272,-.19,-.115,-.13,-.22]
MP=[-22,2,38,72,72,18,-20];TP=[0,0,28,62,75,25,-12]
def new_action(n):
    arm.animation_data_create();a=bpy.data.actions.new(n);a.use_fake_user=True;arm.animation_data.action=a
    for pb in arm.pose.bones: pb.matrix_basis=Matrix.Identity(4)
    return a
N=16;STRIDE=.185/.2
S=lambda x:math.sin(2*math.pi*x);C=lambda x:math.cos(2*math.pi*x)
def runpose(p):
    feet={}
    for s,o,x in(('L',0,.072),('R',.5,-.09)):
        q=p+o;feet[s]=((x,cyc(q,K,BY),cyc(q,K,BZ)),cyc(q,K,MP),cyc(q,K,TP))
    hz=-.022+.014*C(2*(p-.68));pi=-3+2.2*C(2*(p-.05));ya=5*C(p-.05);ro=3*S(p)
    r=dict(spine=R(-1.2*C(2*(p-.05)),-3*C(p-.05),-2*S(p)),chest=R(0,-3.5*C(p-.05),-2*S(p)),
      neck1=R(-20-2*C(2*p),1.2*C(p),0),neck2=R(-10,.6*C(p),0),head=R(28+1.6*C(2*p+.1),0,1*S(p)),jaw=R(-9-3*C(2*p)))
    for i in range(6): r[f'tail{i+1}']=R((-1.5 if i<3 else 1)+(1.2+.5*i)*C(2*(p-.12-.07*i)),-(2.5+.8*i)*C(p-.08-.09*i))
    for s,o in(('L',0),('R',.5)):
        r['upperarm.'+s]=R(-18+7*C(p+o));r['forearm.'+s]=R(38+5*C(p+o+.1));r['hand.'+s]=R(-35)
    return r,(0,0,hz),R(pi,ya,ro),feet
# ---- lunge: (frame, hipy, hipz, hippitch, neck, head, jaw, ballLyz, ballRyz, metaL, metaR, toeL, toeR, arm, tail)
G=-.29
LK=np.array([
 [1 ,0  ,-.02, 0 ,-4 , 6 ,0  ,.05 ,G   ,.11 ,G   ,-8,-8,0,0,0,0],
 [12,-.05,-.10,-4 ,-34,40 ,-4 ,.05 ,G   ,.11 ,G   ,-28,-28,0,0,-15,5],
 [17,-.06,-.115,-2,-42,46 ,-10,.05 ,G   ,.11 ,G   ,-32,-32,0,0,-25,8],
 [21,.16,-.02,16 ,-26,18 ,-30,.02 ,-.27,.10 ,-.27,45,45,30,30,10,-10],
 [25,.50,.13,26 ,-10,-4 ,-44,.46 ,-.10,.58 ,-.07,30,15,20,10,55,-14],
 [29,.86,.17,22 ,4  ,-14,-46,1.10,.0,1.18,.04,-45,-55,-35,-45,75,-8],
 [33,1.18,.07,8  ,6  ,-10,-34,1.40,-.16,1.46,-.15,-40,-42,-25,-25,45,6],
 [36,1.33,-.085,-3,-14,10 ,-12,1.40,G   ,1.46,G   ,-22,-22,0,0,10,14],
 [40,1.38,-.10,-6,-26,22 ,-6 ,1.40,G   ,1.46,G   ,-30,-30,0,0,-5,6],
 [48,1.38,-.03,2 ,-6 ,2  ,-36,1.40,G   ,1.46,G   ,-12,-12,0,0,5,-3],
 [56,1.38,-.02,2 ,-2 ,0  ,-38,1.40,G   ,1.46,G   ,-10,-10,0,0,5,0]],float)
def nc(f):
    t=LK[:,0];i=min(max(np.searchsorted(t,f,side='right')-1,0),len(t)-2);h=t[i+1]-t[i];u=(f-t[i])/h
    def sl(k):
        if k<=0 or k>=len(t)-1: return np.zeros(LK.shape[1]-1)
        a=(LK[k,1:]-LK[k-1,1:])/(t[k]-t[k-1]);b=(LK[k+1,1:]-LK[k,1:])/(t[k+1]-t[k]);return np.where(a*b>0,2*a*b/(a+b+1e-9),0)
    return (2*u**3-3*u*u+1)*LK[i,1:]+(u**3-2*u*u+u)*h*sl(i)+(-2*u**3+3*u*u)*LK[i+1,1:]+(u**3-u*u)*h*sl(i+1)
def lungepose(f):
    hy,hz,hp,nk,hd,jw,ly,lz,ry,rz,ml,mr,tl_,tr,ar,ta=nc(f)
    sw=3*S(f/28)
    r=dict(spine=R(hp*.15),chest=R(hp*.1),neck1=R(nk*.6,sw*.4),neck2=R(nk*.4,sw*.3),head=R(hd-hp*.6,sw*.4,0),jaw=R(jw-(1.5*S(f/3) if f>44 else 0)))
    for i in range(6): r[f'tail{i+1}']=R(-(ta+hp*.35)*.35+.4*i,1.6*(1+.4*i)*S((f-3*i)/28))
    for s,q in(('L',1),('R',-1)):
        r['upperarm.'+s]=R(ar*.9,-q*max(ar,0)*.25);r['forearm.'+s]=R(8+ar*.35);r['hand.'+s]=R(-15+ar*.3)
    return r,(0,hy,hz),R(hp),{'L':((.10,ly,lz),ml,tl_),'R':((-.118,ry,rz),mr,tr)}
if __name__!='__main__' or True:
    ra=new_action('Run')
    for f in range(1,N+2): pose(f,*runpose((f-1)/N))
    la=new_action('Lunge')
    for f in range(1,57): pose(f,*lungepose(f))
