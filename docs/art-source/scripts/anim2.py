PX=[1.];exec(open('/tmp/rap/anim.py').read().replace("(.25 if s=='.L' else -.25)","PX[0]*(.25 if s=='.L' else -.25)").replace(',55,-14]',',38,-14]').replace(',75,-8]',',44,-8]').replace(',45,6],',',30,6],'))
def tails(r,f): 
    for i in range(6): r[f'tail{i+1}']=f(i)
def armsr(r,a=-12,b=30,c=-28):
    for s in'LR': r['upperarm.'+s]=R(a);r['forearm.'+s]=R(b);r['hand.'+s]=R(c)
REST={'L':((.10,.05,-.29),-8,0),'R':((-.118,.11,-.29),-8,0)}
bump=lambda x,a,b:max(0,math.sin(math.pi*min(1,max(0,(x-a)/(b-a)))))**2
ia=new_action('Idle')
for f in range(1,98):
    p=(f-1)/96;br=S(4*p);look=16*S(p)*(1 if 1 else 0);tw=bump(p,.55,.68)
    r=dict(spine=R(.8*br),chest=R(1.0*br),neck1=R(-6-1.2*br,look*.35),neck2=R(-4,look*.35),head=R(9+.6*br,look*.4,9*tw),jaw=R(-3-1.5*br-4*bump(p,.2,.3)))
    armsr(r,-10+2*br,30+6*tw,-28);tails(r,lambda i:R(.8*S(2*p-.08*i),(2+.7*i)*S(p*2-.1*i)))
    pose(f,r,(0,0,-.014+.004*br),R(.5*br,1.2*S(p)),REST)
sa=new_action('Stalk');SN=40;ST=.30  # ground covered per cycle, body lengths
def leg(q):
    q%=1
    if q<.66:
        u=q/.66;return .5-u,0,-10+26*u*u,0
    u=(q-.66)/.34;e=u*u*(3-2*u);return -.5+e,math.sin(math.pi*u)**1.2,16+34*math.sin(math.pi*min(1,u*1.25))*(1-u)-26*e,30*math.sin(math.pi*u)
for f in range(1,SN+2):
    p=(f-1)/SN;feet={}
    for s,o,x,yc in(('L',0,.088,.075),('R',.5,-.105,.075)):
        a,h,mp,tp=leg(p+o);feet[s]=((x,yc+a*ST*.66,-.29+.075*h),mp,tp)
    r=dict(spine=R(-1),chest=R(-2,-2*C(p)),neck1=R(-30+1.2*C(2*p),1.5*C(p)),neck2=R(-14,1*C(p)),head=R(42-1.2*C(2*p),0),jaw=R(-4))
    armsr(r,-22+3*C(p),44,-34);tails(r,lambda i:R(2 if i<3 else -1,-(2+.8*i)*C(p-.09*i)))
    pose(f,r,(.006*S(p),0,-.075+.006*C(2*p)),R(-3,2.5*C(p),1.5*S(p)),feet)
ta=new_action('Trot');TN=22;TS=.8*TN/30;DU=.42  # 0.8 body lengths a second
def tleg(q):
    q%=1
    if q<DU:
        u=q/DU;return .5-u,0,-14+46*u*u,22*max(0,u-.6)/.4
    u=(q-DU)/(1-DU);e=u*u*(3-2*u);b=max(0,1-u/.45)
    return -.5+e,math.sin(math.pi*u**.85)**1.1,32+40*math.sin(math.pi*min(1,u*1.2))*(1-u)-46*e,22*b+50*math.sin(math.pi*u)
for f in range(1,TN+2):
    p=(f-1)/TN;feet={}
    for s,o,x in(('L',0,.080),('R',.5,-.097)):
        a,h,mp,tp=tleg(p+o);feet[s]=((x,.075+a*TS*DU,-.29+.105*h),mp,tp)
    r=dict(spine=R(-1,-2*C(p)),chest=R(-1.5,-2.5*C(p)),neck1=R(-27+1.8*C(2*p),1.4*C(p)),neck2=R(-12,.8*C(p)),head=R(37-1.6*C(2*p),0),jaw=R(-6))
    armsr(r,-20+5*C(p),42,-34);tails(r,lambda i:R((1 if i<3 else 0)+.8*C(2*(p-.08*i)),-(2.2+.8*i)*C(p-.09*i)))
    pose(f,r,(.004*S(p),0,-.050+.010*C(2*(p-.45))),R(-3+1.2*C(2*p),3.5*C(p),2*S(p)),feet)
ba=new_action('Bite')
BK=np.array([[1,0,-.014,0,-8,9,-4,-10],[6,-.035,-.03,4,16,-6,-34,6],[10,.09,-.045,-7,-44,34,-42,26],[12,.10,-.05,-9,-46,34,-2,30],[17,.05,-.04,-5,-34,24,-1,10],[24,0,-.014,0,-8,9,-4,-10]],float)
for f in range(1,25):
    hy,hz,hp,nk,hd,jw,ar=[float(np.interp(f,BK[:,0],BK[:,i])) for i in range(1,8)]
    sh=9*math.sin((f-12)*1.3)*bump(f,12,21)
    r=dict(spine=R(hp*.3),chest=R(hp*.4,sh*.3),neck1=R(nk*.6,sh*.4),neck2=R(nk*.4,sh*.4),head=R(hd,sh*.4,sh),jaw=R(jw));armsr(r,ar,30-ar*.4,-24)
    tails(r,lambda i:R(-hp*.5,-sh*.3+(1+.3*i)*S(f/23-.08*i)));pose(f,r,(0,hy,hz),R(hp),REST)
da=new_action('Death');sc=bpy.context.scene;rp=arm.pose.bones['root'];me_=bpy.data.objects['Raptor']
DK=np.array([[1,0,-.014,0,-8,9,-4,0,0],[6,-.04,-.03,7,18,4,-40,-3,.0],[13,.02,-.10,-6,-24,20,-24,8,.15],[21,.05,-.13,-6,-10,14,-34,50,.5],[28,.05,-.12,0,8,0,-24,88,.8],[33,.05,-.12,0,2,2,-30,82,.9],[38,.05,-.12,0,-6,4,-18,86,1],[55,.05,-.12,0,-9,5,-14,86,1]],float)
for f in range(1,56):
    hy,hz,hp,nk,hd,jw,ro,sp=[float(np.interp(f,DK[:,0],DK[:,i])) for i in range(1,9)]
    r=dict(spine=R(hp*.3,-2*sp),chest=R(hp*.4,-3*sp),neck1=R(nk*.6,-6*sp),neck2=R(nk*.4,-6*sp),head=R(hd,-3*sp),jaw=R(jw));armsr(r,-10+30*sp,30-10*sp,-28)
    tails(r,lambda i:R(-hp*.4-1.5*sp,2.2*sp+(2*(1-sp))*S(f/30-.1*i)))
    ft={'L':((.10-.085*sp,.05+.12*sp,-.29+.03*sp),-8+30*sp,20*sp),'R':((-.118+.06*sp,.11-.13*sp,-.29+.0*sp),-8+40*sp,34*sp)}
    PX[0]=1-1.6*sp;pose(f,r,(0,hy,hz),R(hp),ft)
    rp.location=(0,0,0);rp.rotation_quaternion=(RM['root'].inverted()@Matrix.Rotation(math.radians(ro),4,'Y')@RM['root']).to_quaternion()
    rp.keyframe_insert('rotation_quaternion',frame=f)
    if ro>9:
        rp.keyframe_insert('location',frame=f);sc.frame_set(f);dg=bpy.context.evaluated_depsgraph_get();ev=me_.evaluated_get(dg);mz=min((ev.matrix_world@v.co).z for v in ev.data.vertices)
        rp.location=RM['root'].to_3x3().inverted()@Vector((0,0,-.324-mz))
    rp.keyframe_insert('location',frame=f)
for a in bpy.data.actions:
    if a.name!='Death':
        arm.animation_data.action=a
        rp.location=(0,0,0);rp.rotation_quaternion=(1,0,0,0)
        for f in (1,int(a.frame_range[1])): rp.keyframe_insert('location',frame=f);rp.keyframe_insert('rotation_quaternion',frame=f)
for a in bpy.data.actions: print(a.name,tuple(a.frame_range))
