from moves import *
S=lambda t: (lambda t: t*t*(3-2*t))(min(1,max(0,t)))
W=lambda t,a,b: S((t-a)/(b-a))
sin=lambda x: math.sin(2*math.pi*x); cos=lambda x: math.cos(2*math.pi*x)
FPS=30
def foot(ph,side,g):
    """Where one foot is at a moment of the stride. While it stands it goes back exactly as fast as the ground."""
    v,T,st,a=g['v'],g['T'],g['stance'],g['ahead']; trav=v*T*st; d=g['dir']; base=V(side*g['wide'],g.get('stag',0)*side,.035); yaw=g['yaw']+side*g.get('splay',8)
    ph%=1; back=g.get('back',0)
    if ph<st:
        k=ph/st; q=base+d*(a-trav*k); off=S((k-g['heel'])/(1-g['heel'])); land=1-S(k/.22); pitch=g['off']*off+g['land']*land
        return q,pitch,yaw,-pitch if pitch>0 else 0
    k=(ph-st)/(1-st); m=trav/((1-st)*T*v) # leaves and lands at the speed of the ground
    h0,h1=a-trav,a; t0=-v*T*(1-st)*g.get('soft',.55); k2,k3=k*k,k**3
    along=(2*k3-3*k2+1)*h0+(k3-2*k2+k)*t0+(-2*k3+3*k2)*h1+(k3-k2)*t0
    up=g['lift']*math.sin(math.pi*k**g.get('early',.8))**1.3; pitch=(1-S(k/.35))*g['off']+S(k/.35)*(1-S((k-.35)/.65))*g['swing']+S((k-.35)/.65)*g['land']
    return base+d*along+V(0,0,up),pitch,yaw,-g['off']*(1-S(k/.3)) if g['off']>0 else 0
def gait(ph,g,upper):
    p=dict(footLeft=foot(ph,1,g),footRight=foot(ph+.5,-1,g)); s1=sin(ph+g.get('lag',.0)); two=cos(2*(ph-g['stance']/2))
    d=g['dir']; hips=V(g.get('sway',.018)*sin(ph+.02),g.get('fore',0),g['low']-g['bob']*two); turn=g['turn']*cos(ph)
    p.update(body(hips,hy=g['yaw']*.6+turn,twist=-g['yaw']*.6-turn*2.0,lean=g['lean']+g.get('nod',1.5)*two,side=g.get('tilt',0)))
    if g.get('tiltd') is not None: p['hipsD']=p['hipsD']
    return upper(p,ph,g)
def up_ready(p,ph,g): return ready(base=p,down=g.get('down',26),yaw=g.get('gyaw',34),sway=g['turn']*.7*cos(ph+.06),breath=.012*cos(2*ph+.1))
def up_egg(p,ph,g):
    q=eggy(base=p,breath=.012*cos(2*ph+.1)); return q
F=V(0,-1,0); X1=V(1,0,0)
RUN=dict(v=5.5,T=20/30,stance=.215,ahead=.30,dir=F,wide=.085,yaw=0,splay=5,heel=.35,off=52,land=-6,swing=74,lift=.34,early=.72,low=-.075,bob=.030,lean=15,turn=7,soft=.5,nod=2)
WALK=dict(v=2.2,T=22/30,stance=.53,ahead=.40,dir=F,wide=.085,yaw=0,splay=7,heel=.6,off=36,land=-13,swing=30,lift=.10,early=.8,low=-.10,bob=.010,lean=10,turn=5,soft=.75,nod=.5)
JOG=dict(v=4.0,T=20/30,stance=.30,ahead=.36,dir=F,wide=.085,yaw=0,splay=6,heel=.45,off=46,land=-8,swing=56,lift=.22,early=.75,low=-.085,bob=.022,lean=12,turn=6,soft=.55,nod=1.5)
BACK=dict(v=4.0,T=18/30,stance=.33,ahead=.36,dir=-F,wide=.10,yaw=0,splay=8,heel=1.1,off=0,land=22,swing=26,lift=.15,early=.9,low=-.085,bob=.022,lean=4,turn=5,soft=.6)
def SIDE(s): return dict(v=4.0,T=18/30,stance=.32,ahead=.40,dir=X1*s,wide=.10,stag=0,yaw=32*s,splay=8,heel=.6,off=30,land=0,swing=34,lift=.15,early=.85,low=-.095,bob=.018,lean=7,turn=4,soft=.55,tilt=0)
def mixp(p,q,t):
    out={}
    for k in set(p)|set(q):
        a,b=p.get(k),q.get(k)
        if a is None or b is None: out[k]=a if b is None else b; continue
        out[k]=mixv(a,b,t)
    return out
def mixv(a,b,t):
    if isinstance(a,dict): return {k:mixv(a[k],b[k],t) for k in a}
    if isinstance(a,tuple): return tuple(mixv(x,y,t) for x,y in zip(a,b))
    if isinstance(a,np.ndarray) and a.shape==(3,3): return powr(b@a.T,t)@a
    return a+(b-a)*t
def full(p): # say everything aloud, so that two poses can be mixed
    q=dict(p); f=lambda k,d: q.setdefault(k,d); f('hips',V(0,0,0)); f('hipsD',I)
    for k,d in (('spine','hipsD'),('chest','spine'),('upper','chest'),('neck','upper'),('head','neck')): f(k,q[d])
    for pre,s in (('Left',1),('Right',-1)): f('knee'+pre,V(s*.18,-1,0)); f('footTilt'+pre,I); f('clav'+pre,I); f('elbow'+pre,V(s*.5,.35,-1)); f('grip'+pre,dict(index=(35,45),middle=(65,75),thumb=(15,25)))
    q.pop('gun',None); return q
def keys(ks): # [(time, pose)] with eased ways between
    def at(t):
        for (a,p),(b,q) in zip(ks,ks[1:]):
            if t<=b: return mixp(p,q,S((t-a)/(b-a)))
        return ks[-1][1]
    return at
def carried(p0,p1,what): # a thing the left hand took hold of in pose p0, now that the hand is as in p1
    P,D,_=solve(p0); W0,H0=p0['handLeft']; W1,H1=p1['handLeft']; R_=H1@H0.T; return W1+R_@(P[what]-W0),R_@D[what]
def reload(t): # t 0..1
    tip=W(t,0,.13)*(1-W(t,.85,1)); p=aim(); q=ready(down=-6,yaw=12); q['footLeft'],q['footRight']=p['footLeft'],p['footRight']; b=mixp(p,q,tip); b['head']=rot(X,14*tip)@b['head']
    def grab(g,reach=0):
        O,f,u=g; r=np.cross(f,u); a=n(f*.55+u*.62-r*.1); H=frame(a,n(u*.6-f*.6)); return O+f*.066-u*(.115+reach)-H[:,0]*.088-H[:,2]*.032,H
    O=mixv(p['gun'],q['gun'],tip); f=n(O[1]); u=n(O[2]-f*np.dot(f,O[2])); g=(O[0],f,u); b['handRight']=gripR(*g); on=gripL(*g); mg=grab(g); full_=dict(index=(35,40),middle=(40,45),thumb=(20,25))
    pouch=(chestpoint(b,V(.17,-.155,1.00)),frame(n(V(-.6,-.35,-.6)),n(V(-.2,-.6,.5))))
    go=W(t,.08,.24); down=W(t,.28,.44); up=W(t,.52,.70); home=W(t,.78,.92)
    h=mixv(on,mg,go); h=mixv(h,pouch,down); h=mixv(h,mg,up); h=mixv(h,on,home); b['handLeft']=h; b['gripLeft']=mixv(p['gripLeft'],full_,go*(1-home)); b['elbowLeft']=V(.7,.2,-1)
    if .28<t<.72: b0=dict(b); b0['handLeft']=mg; b0.pop('mag',None); b['mag']=carried(b0,b,'Mag')
    return b
def pickup(t):
    e=full(eggy()); r=full(ready()); low=full(eggy(base={**feet(yl=8),**body(V(.02,-.12,-.46),hy=-4,twist=-20,lean=66,look=-22)})); 
    for q in (r,low): q['footLeft'],q['footRight']=e['footLeft'],e['footRight']
    low['footRight']=(e['footRight'][0],38,e['footRight'][2],-38)
    gl=V(.15,-.46,.125); H=frame(n(V(-.35,-.75,-.55)),n(V(-.8,.45,-.1))); low['handLeft']=(gl-H[:,0]*.085-H[:,2]*.085,H); low['elbowLeft']=V(1,.2,.2)
    if np.dot(H[:,2],V(0,0,-1))<0: pass
    b=mixp(r,low,W(t,0,.40)) if t<.48 else mixp(low,e,W(t,.48,1)); 
    P,D,_=solve({k:v for k,v in low.items() if k!='egg'}); held=V(.15,-.46,.10)
    if t<.45: b['egg']=(held,rot(X,60)@I)
    else: k=W(t,.45,.9); P,D,_=solve({k_:v for k_,v in b.items() if k_!='egg'}); b['egg']=mixv((held,rot(X,60)@I),(P['Egg'],D['Egg']),k)
    return b
def fire(t,base,k1,k2): # a sharp push into the shoulder and a slower return
    k=S(t/.03) if t<.03 else (1-S((t-.03)/.17)); 
    if base=='rifle': b=aim(up=k1*k,kick=.022*k); b['upper']=rot(X,-2.2*k)@b['upper']; return b
    return eggy(up=k1*k,kick=.02*k)
def hurt(t):
    b=aim(); k=S(t/.07) if t<.07 else (1-S((t-.07)/.33)); b=dict(b); lean=rot(Z,14*k)@rot(X,-10*k)@rot(Y,-8*k)
    c=chestpoint(b,V(0,.045,1.47)); b['upper']=lean@b['upper']; b['chest']=powr(lean,.6)@b['chest']; b['spine']=powr(lean,.3)@b['spine']; b['head']=rot(X,14*k)@rot(Y,10*k)@b['head']; b['neck']=powr(lean,.8)@b['neck']
    O,f,u=b['gun']; c2=chestpoint(b,V(0,.045,1.47)); b=hold(b,lean@(O-c)+c2,lean@f,lean@u); b['hips']=b['hips']+V(0,.0,-.03*k); return b
def lay(hips,HD,spine,chest,upper,neck,head,fl,fr,hl,hr,**k):
    d=dict(hips=hips-L['Hips'][0],hipsD=HD,spine=spine,chest=chest,upper=upper,neck=neck,head=head,footLeft=fl,footRight=fr,handLeft=hl,handRight=hr); d.update(k); return full(d)
def death_back():
    a=full(aim()); f0l,f0r=a['footLeft'],a['footRight']
    hit=mixp(a,a,0); k=rot(Z,16)@rot(X,-20)@rot(Y,-6); hit['hips']=a['hips']+V(.02,.10,-.06); 
    for b,w in (('hipsD',.35),('spine',.6),('chest',.85),('upper',1),('neck',1),('head',.7)): hit[b]=powr(k,w)@a[b]
    c=V(0,.1,-.03); W1,H1=a['handRight']; hit['handRight']=(V(-.36,-.42,1.42),rot(X,-35)@rot(Z,-25)@H1); W1,H1=a['handLeft']; hit['handLeft']=(V(.42,-.34,1.40),rot(X,-30)@rot(Z,35)@H1); hit['gripLeft']=dict(index=(15,20),middle=(22,28),thumb=(0,5))
    step=mixp(hit,hit,0); step['footRight']=(V(-.18,.42,.05),30,-32,-30); step['hips']=hit['hips']+V(0,.24,-.12); 
    sit=mixp(step,step,0); B=rot(Z,8)@rot(X,-48); sit['hips']=V(.0,.50,.20)-L['Hips'][0]; sit['footLeft']=(V(.20,-.16,.05),-14,18,0); sit['footRight']=(V(-.20,.10,.05),4,-34,0); sit['kneeLeft']=V(.25,-.6,1); sit['kneeRight']=V(-.3,-.5,1)
    for b,w in (('hipsD',1),('spine',.95),('chest',.85),('upper',.75),('neck',.4),('head',.25)): sit[b]=powr(B,w)
    sit['handRight']=(V(-.50,.42,.55),frame(n(V(-.6,-.6,-.4)),n(V(.2,-.5,.7)))); sit['handLeft']=(V(.52,.50,.45),frame(n(V(.5,-.5,-.6)),n(V(-.1,-.8,.4)))); 
    B=rot(Z,10)@rot(X,-88); end=lay(V(.0,.56,.135),B,B,rot(Z,11)@rot(X,-90),rot(Z,13)@rot(X,-91),rot(Z,20)@rot(X,-82),rot(Z,34)@rot(X,-80),
        (V(.33,-.22,.075),-38,40,0),(V(-.24,.02,.055),-6,-38,0),(V(.62,.93,.055),frame(n(V(.75,-.62,-.06)),n(V(.62,.75,.1)))),(V(-.60,.80,.075),frame(n(V(-.55,-.83,-.02)),n(V(-.80,.53,.15)))),
        kneeLeft=V(.35,-.2,1),kneeRight=V(-.45,-.2,1),elbowLeft=V(.3,.6,.05),elbowRight=V(-.3,.6,.05),gripLeft=dict(index=(18,22),middle=(26,32),thumb=(5,8)))
    settle=mixp(end,end,0); settle['hips']=end['hips']+V(0,-.0,.025)
    return keys([(0,a),(.10,hit),(.34,step),(.72,sit),(.98,end),(1.08,settle),(1.22,end),(1.5,end)])
def death_front():
    a=full(aim()); hit=mixp(a,a,0); K=rot(X,16)@rot(Z,-10)
    for b,w in (('hipsD',.4),('spine',.8),('chest',1.1),('upper',1.4),('neck',1.6),('head',1.7)): hit[b]=powr(K,w)@a[b]
    hit['hips']=a['hips']+V(0,-.02,-.12); W1,H1=a['handRight']; hit['handRight']=(V(-.26,-.46,1.10),rot(X,35)@H1); W1,H1=a['handLeft']; hit['handLeft']=(V(.14,-.52,1.02),rot(X,30)@H1)
    kn=mixp(hit,hit,0); K=rot(X,14)@rot(Z,-6); kn['hips']=V(0,-.10,.52)-L['Hips'][0]; kn['footLeft']=(V(.17,.24,.05),78,12,-60); kn['footRight']=(V(-.17,.26,.05),78,-14,-60); kn['kneeLeft']=V(.2,-1,-.3); kn['kneeRight']=V(-.2,-1,-.3)
    for b,w in (('hipsD',.6),('spine',1),('chest',1.3),('upper',1.7),('neck',2.4),('head',2.8)): kn[b]=powr(K,w)
    kn['handRight']=(V(-.34,-.46,.60),frame(n(V(.1,-.8,-.55)),n(V(.3,-.5,.8)))); kn['handLeft']=(V(.26,-.44,.72),frame(n(V(-.2,-.6,-.8)),n(V(-.6,-.6,.4)))); kn['gripLeft']=dict(index=(20,25),middle=(25,30),thumb=(5,5))
    B=rot(Z,-8)@rot(X,87); end=lay(V(.0,-.52,.150),B,B,rot(Z,-9)@rot(X,88),rot(Z,-11)@rot(X,88),rot(Z,-20)@rot(X,82),rot(Z,-34)@rot(X,78)@rot(Y,28),
        (V(.27,.36,.06),118,14,-10),(V(-.20,.40,.06),112,-22,-10),(V(.50,-1.02,.06),frame(n(V(-.1,-1,-.03)),n(V(-1,.1,.1)))),(V(-.44,-.98,.085),frame(n(V(.25,-.97,-.02)),n(V(.97,.25,.10)))),
        kneeLeft=V(.35,-.1,-1),kneeRight=V(-.35,-.1,-1),elbowLeft=V(1,.2,.1),elbowRight=V(-1,.2,.1),gripLeft=dict(index=(12,14),middle=(16,18),thumb=(0,5)))
    bump=mixp(end,end,0); bump['hips']=end['hips']+V(0,0,.02)
    return keys([(0,a),(.14,hit),(.55,kn),(.66,kn),(1.06,end),(1.16,bump),(1.3,end),(1.5,end)])
def idle(t): # 4 s
    b=math.sin(2*math.pi*t/4); c=math.sin(2*math.pi*t/4+1); p=dict(feet()); p.update(body(V(.006*c,0,-.03+.003*b),hy=-8+1.0*c,twist=-14+.8*b,lean=5+.5*b)); p['head']=rot(Z,9*math.sin(2*math.pi*t/4)*(.6+.4*math.cos(2*math.pi*t/4)))@rot(X,4); q=ready(base=p,breath=.005*b,down=32,yaw=24); return q
def breath(t,f): return f(.0035*math.sin(2*math.pi*t/3))
_db,_df=death_back(),death_front(); d=1/FPS
CLIPS={ # name: (seconds, loops, pose at a time, thing in hand)
 'Idle':(4,1,idle,'r'),'Walk':(WALK['T'],1,lambda t:gait(t/WALK['T'],WALK,up_ready),'r'),'Jog':(JOG['T'],1,lambda t:gait(t/JOG['T'],JOG,up_ready),'r'),'Run':(RUN['T'],1,lambda t:gait(t/RUN['T'],RUN,up_ready),'r'),'RunBack':(BACK['T'],1,lambda t:gait(t/BACK['T'],BACK,up_ready),'r'),
 'RunLeft':(.6,1,lambda t:gait(t/.6,SIDE(1),up_ready),'r'),'RunRight':(.6,1,lambda t:gait(t/.6,SIDE(-1),up_ready),'r'),
 'Aim':(3,1,lambda t:breath(t,lambda b:aim(breath=b)),'r'),'AimUp':(2*d,0,lambda t:aim(35),'r'),'AimDown':(2*d,0,lambda t:aim(-35),'r'),'Fire':(6*d,0,lambda t:fire(t,'rifle',1.6,0),'r'),'Reload':(2.0,0,lambda t:reload(t/2),'r'),
 'EggIdle':(3,1,lambda t:breath(t,lambda b:eggy(breath=b)),'e'),'EggRun':(RUN['T'],1,lambda t:gait(t/RUN['T'],RUN,up_egg),'e'),'EggFire':(6*d,0,lambda t:fire(t,'egg',9,0),'e'),'PickUp':(.9,0,lambda t:pickup(t/.9),'e'),
 'Hurt':(.4,0,hurt,'r'),'DeathBack':(1.5,0,_db,'r'),'DeathFront':(1.5,0,_df,'r')}
