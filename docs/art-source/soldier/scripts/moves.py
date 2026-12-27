from skel import *
I=np.eye(3)
def feet(sep=.16,front=0.0,pitch=0,left=0.0,right=0.0,yl=12,yr=-28):
    zb=.035; return dict(footLeft=(V(sep,-.10+left,zb),0,yl,0),footRight=(V(-sep,.06+right,zb),0,yr,0))
def body(hips=V(0,0,0),hy=0,lean=0,twist=0,side=0,head=None,hp=0,look=0):
    """hy: hips turn, twist: chest turn further, lean: forward bend. The head keeps looking straight ahead."""
    f=lambda a,b,c: rot(Z,a)@rot(X,b)@rot(Y,c) if True else I
    H=f(hy,hp,0); return dict(hips=hips,hipsD=H,spine=f(hy+twist*.3,hp+lean*.35,side*.3),chest=f(hy+twist*.65,hp+lean*.7,side*.7),upper=f(hy+twist,hp+lean,side),neck=f((hy+twist)*.4,lean*.55+look*.5,side*.3),head=f(0,lean*.12+look,0) if head is None else head)
def hold(p,O,f,u,left=True,**k):
    p['gun']=(O,n(f),n(u-n(f)*np.dot(u,n(f)))); p['handRight']=gripR(O,f,u); 
    if left: p['handLeft']=gripL(O,f,u,**k); p['gripLeft']=dict(index=(48,50),middle=(52,55),thumb=(10,15))
    p['gripRight']=dict(index=(28,40),middle=(62,78),thumb=(18,28)); return p
def fwd(pitch=0,yaw=0): R=rot(Z,yaw)@rot(X,pitch); return R@V(0,-1,0),R@V(0,0,1)   # pitch > 0 looks down
def chestpoint(p,q): # a point given on the resting body, carried along by the chest
    P,D,_=solve({**dict(handLeft=(V(.4,-.1,1.1),handrest('Left')),handRight=(V(-.4,-.1,1.1),handrest('Right'))),**p}); return P['UpperChest']+D['UpperChest']@(q-L['UpperChest'][0])
def aim(up=0,kick=0,breath=0,base=None):
    p=dict(feet()) if base is None else dict(base); lean=9-up*.35
    p.update(body(V(0,.0,-.055),hy=-14,twist=-20,lean=lean,look=-up*.75+4)); 
    p['head']=rot(X,-up*.85+5)@rot(Y,-9)@rot(Z,-3); p['neck']=rot(X,-up*.5+14)@rot(Y,-6)@rot(Z,-8)
    f,u=fwd(-up); butt=chestpoint(p,V(-.130,-.085,1.435+breath)); O=butt+f*.366-u*.030+V(0,kick,0); 
    p['clavRight']=rot(Z,10)@rot(Y,8); p['clavLeft']=rot(Z,-22)@rot(Y,-4)
    p['elbowRight']=V(-.75,.35,-1); p['elbowLeft']=V(.35,.1,-1); return hold(p,O,f,u)
def ready(breath=0,sway=0,base=None,lean=5,tw=-14,down=32,yaw=24,hy=-8):
    """Rifle low across the body."""
    p=dict(feet()) if base is None else dict(base)
    if base is None: p.update(body(V(0,0,-.03),hy=hy,twist=tw,lean=lean))
    f=rot(Z,sway)@V(math.sin(math.radians(yaw)),-math.cos(math.radians(yaw)),0); f=n(f*math.cos(math.radians(down))+V(0,0,-math.sin(math.radians(down)))); u=V(0,0,1)
    U=solve({**p,'handLeft':(V(.4,-.1,1.1),handrest('Left')),'handRight':(V(-.4,-.1,1.1),handrest('Right'))})[1]['UpperChest'] if base is not None else I
    f=U@f; u=U@u; O=chestpoint(p,V(-.10,-.27,1.245+breath)); p['elbowRight']=V(-.9,.35,-.8); p['elbowLeft']=V(.8,.0,-1); return hold(p,O,f,u)
def eggy(up=0,breath=0,base=None,kick=0):
    p=dict(feet()) if base is None else dict(base)
    if base is None: p.update(body(V(0,0,-.04),hy=8,twist=10,lean=5,look=0)); p['head']=rot(X,-up*.8+3); p['neck']=rot(X,4)
    f,u=fwd(-up); O=chestpoint(p,V(-.13,-.50,1.46+breath)); O=O+V(0,kick,0); p=hold(p,O,f,u,left=False); p['gripRight']=dict(index=(28,40),middle=(62,78),thumb=(10,10))
    q={**p,'handLeft':(V(.4,-.1,1.1),handrest('Left'))}; P,D,_=solve(q); E=P['Egg']; U=D['UpperChest']; eu=n(P['EggUp']-E); out=U@n(V(.45,-1,-.25)); a=n(np.cross(eu,out))*1; a=U@n(V(-.92,-.25,-.05)); a=n(a-out*np.dot(a,out)); H=frame(a,np.cross(-out,a)); # palm looks at the egg
    if np.dot(H[:,2],-out)<0: H=frame(a,-np.cross(-out,a))
    p['handLeft']=(E+out*.130-U@V(0,0,.040)-H[:,0]*.085,H); p['gripLeft']=dict(index=(18,20),middle=(20,24),thumb=(-15,5)); p['elbowLeft']=V(.8,.5,-.8); return p
