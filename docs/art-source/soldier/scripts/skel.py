# The soldier's skeleton and the pose solver. Metres, z up, facing -Y, the soldier's left is +X.
import numpy as np, math
V=lambda *a: np.array(a,float)
n=lambda v: v/np.linalg.norm(v)
L=dict( # name: (head, tail, parent)
 Hips=(V(0,.02,.93),V(0,.02,1.03),None), Spine=(V(0,.02,1.03),V(0,.025,1.15),'Hips'), Chest=(V(0,.025,1.15),V(0,.035,1.29),'Spine'),
 UpperChest=(V(0,.035,1.29),V(0,.045,1.47),'Chest'), Neck=(V(0,.045,1.47),V(0,.02,1.56),'UpperChest'), Head=(V(0,.02,1.56),V(0,.0,1.79),'Neck'))
def side(pre,s):
    m=lambda x,y,z: V(s*x,y,z)
    W=m(.452,.012,1.005); K=m(.487,-.032,.888); E=m(.352,.098,1.17); S=m(.205,.055,1.425)
    b={pre+'Shoulder':(m(.03,.03,1.44),S,'UpperChest'), pre+'UpperArm':(S,E,pre+'Shoulder'), pre+'LowerArm':(E,(E+W)/2,pre+'UpperArm'), pre+'ForeTwist':((E+W)/2,W,pre+'LowerArm'), pre+'Hand':(W,K,pre+'ForeTwist'),
     pre+'ThumbProximal':(m(.436,-.028,.968),m(.424,-.05,.925),pre+'Hand'), pre+'ThumbDistal':(m(.424,-.05,.925),m(.410,-.062,.885),pre+'ThumbProximal'),
     pre+'IndexProximal':(m(.482,-.058,.895),m(.480,-.072,.862),pre+'Hand'), pre+'IndexDistal':(m(.480,-.072,.862),m(.465,-.078,.830),pre+'IndexProximal'),
     pre+'MiddleProximal':(m(.488,-.026,.888),m(.486,-.036,.855),pre+'Hand'), pre+'MiddleDistal':(m(.486,-.036,.855),m(.472,-.044,.822),pre+'MiddleProximal'),
     pre+'UpperLeg':(m(.100,.022,.90),m(.166,.020,.505),'Hips'), pre+'LowerLeg':(m(.166,.020,.505),m(.224,.080,.115),pre+'UpperLeg'), pre+'Foot':(m(.224,.080,.115),m(.262,-.045,.035),pre+'LowerLeg'), pre+'Toes':(m(.262,-.045,.035),m(.282,-.125,.03),pre+'Foot')}
    L.update(b)
side('Left',1); side('Right',-1)
def frame(a,t): # columns: a, t made square to it, and their cross
    a=n(a); t=n(t-a*np.dot(a,t)); return np.stack([a,t,np.cross(a,t)],1)
def handrest(pre):
    h,k,_=L[pre+'Hand']; i=L[pre+'IndexProximal'][0]; m=L[pre+'MiddleProximal'][0]; return frame(k-h,i-m)
# Weapon frame seen from the hand that grips it: f = muzzle, u = up. r = f x u.
def gripR(O,f,u):
    f=n(f); u=n(u-f*np.dot(u,f)); r=np.cross(f,u); pt=lambda x,y,z=0: O+x*f+y*u-z*r
    a=n(f*.93-u*.36); H=frame(a,u); pn=-r # palm looks left
    G=pt(-.058,-.050); return G-H[:,0]*.088-pn*.030, H
def gripL(O,f,u,x=.235,y=.033,turn=.75):
    f=n(f); u=n(u-f*np.dot(u,f)); r=np.cross(f,u); pt=lambda x,y,z=0: O+x*f+y*u-z*r
    a=n(r*turn+f*.55+u*.10); H=frame(a,f*turn-r*.55); return pt(x,y)-H[:,0]*.088-H[:,2]*.026, H
_h,_k,_=L['RightHand']; _H=handrest('Right')
# where the gun lies in the resting right hand: the inverse of gripR
_a=_H[:,0]; _t=_H[:,1]; _f=n(_a*.93+_t*.36)  # f = .93a + .36t because a=.93f-.36u and t is u made square to a
_u=n(_t*.93-_a*.36); _r=np.cross(_f,_u); GUNO=_h+_a*.088+(-_r)*.030+.058*_f+.050*_u
L['Gun']=(GUNO,GUNO+_f*.10,'RightHand'); L['GunMuzzle']=(GUNO+_f*.5,GUNO+_f*.55,'Gun'); L['GunUp']=(GUNO+_u*.1,GUNO+_u*.15,'Gun')
L['Mag']=(GUNO+_f*.066-_u*.03,GUNO+_f*.066-_u*.13,'Gun')
L['Sling']=(V(.02,.215,1.30),V(.02,.215,1.40),'UpperChest')
EGG=V(.205,-.225,1.175); EGGUP=n(V(-.25,-.25,1)); L['Egg']=(EGG,EGG+EGGUP*.08,'UpperChest'); L['EggUp']=(EGG+EGGUP*.12,EGG+EGGUP*.17,'Egg'); L['EggFront']=(EGG+n(np.cross(EGGUP,V(1,0,0)))*.12,EGG+n(np.cross(EGGUP,V(1,0,0)))*.17,'Egg')
ORDER=[]; 
def _o(b):
    ORDER.append(b); [ _o(c) for c in L if L[c][2]==b]
_o('Hips')
def rot(axis,deg):
    a=n(np.asarray(axis,float)); t=math.radians(deg); K=np.array([[0,-a[2],a[1]],[a[2],0,-a[0]],[-a[1],a[0],0]]); return np.eye(3)+math.sin(t)*K+(1-math.cos(t))*K@K
X,Y,Z=V(1,0,0),V(0,1,0),V(0,0,1)
def twopart(root,target,l1,l2,pole):
    d=target-root; dist=np.linalg.norm(d); far=l1+l2-1e-4; miss=max(0,dist-far); dist=min(dist,far); d=n(d); target=root+d*dist
    c=(l1*l1+dist*dist-l2*l2)/(2*l1*dist); c=max(-1,min(1,c)); p=n(pole-d*np.dot(pole,d)); return root+d*l1*c+p*l1*math.sqrt(max(0,1-c*c)),target,miss
def powr(R,k): # a share of a rotation
    ang=math.acos(max(-1,min(1,(np.trace(R)-1)/2)))
    if ang<1e-6: return np.eye(3)
    if ang>3.1: w,v=np.linalg.eigh((R+R.T)/2); ax=v[:,2]
    else: ax=V(R[2,1]-R[1,2],R[0,2]-R[2,0],R[1,0]-R[0,1])/(2*math.sin(ang))
    return rot(ax,math.degrees(ang)*k)
def leng(b): return np.linalg.norm(L[b][1]-L[b][0])
def solve(p):
    """p: hips (offset, D), spine/chest/upper/neck/head D, footL/footR (ball position, pitch, yaw), knee poles, hands (wrist, frame) or None, elbows, fingers."""
    D={}; P={}; miss={}
    def place(b): par=L[b][2]; P[b]=P[par]+D[par]@(L[b][0]-L[par][0])
    I=np.eye(3); D['Hips']=p.get('hipsD',I); P['Hips']=L['Hips'][0]+p.get('hips',V(0,0,0))
    for b,k in (('Spine','spine'),('Chest','chest'),('UpperChest','upper'),('Neck','neck'),('Head','head')): place(b); D[b]=p.get(k,D[L[b][2]])
    for pre,s in (('Left',1),('Right',-1)):
        u,l,f,t=(pre+q for q in('UpperLeg','LowerLeg','Foot','Toes')); place(u)
        ball,pitch,yaw,bend=p['foot'+pre]; FD=rot(Z,yaw)@rot(X,pitch)@p.get('footTilt'+pre,I); ank=ball+FD@(L[f][0]-L[t][0])
        pole=p.get('knee'+pre,V(s*.18,-1,0)); k,tgt,miss[pre+'Leg']=twopart(P[u],ank,leng(u),leng(l),pole)
        rp=L[l][0]-(L[u][0]+L[f][0])/2 ; rp=V(s*.18,-1,0)
        D[u]=frame(k-P[u],pole)@frame(L[l][0]-L[u][0],rp).T; P[l]=k; D[l]=frame(tgt-k,pole)@frame(L[f][0]-L[l][0],rp).T; P[f]=tgt; D[f]=FD; place(t); D[t]=rot(Z,yaw)@rot(X,pitch+bend)@p.get('footTilt'+pre,I)
        c,ua,la,tw,h=(pre+q for q in('Shoulder','UpperArm','LowerArm','ForeTwist','Hand')); place(c); D[c]=p.get('clav'+pre,I)@D['UpperChest']; place(ua)
        W,H=p['hand'+pre]; pole=p.get('elbow'+pre,V(s*.5,.35,-1)); lf=np.linalg.norm(L[h][0]-L[la][0]); e,tgt,miss[pre+'Arm']=twopart(P[ua],W,leng(ua),lf,pole)
        S0,E0,W0=L[ua][0],L[la][0],L[h][0]; rp=n(E0-(S0+W0)/2)
        D[ua]=frame(e-P[ua],pole)@frame(E0-S0,rp).T; P[la]=e; swing=frame(tgt-e,pole)@frame(W0-E0,rp).T; HD=H@handrest(pre).T
        # the forearm shares the hand's roll
        ax=n(tgt-e); rel=HD@swing.T; q=V(rel[2,1]-rel[1,2],rel[0,2]-rel[2,0],rel[1,0]-rel[0,1]); w=1+np.trace(rel); tw_=math.degrees(2*math.atan2(np.dot(q,ax),w)); tw_=(tw_+180)%360-180
        D[la]=rot(ax,tw_*.25)@swing; P[tw]=P[la]+D[la]@(L[tw][0]-L[la][0]); D[tw]=rot(ax,tw_*.65)@swing; P[h]=tgt; D[h]=HD; miss[pre+'Twist']=tw_
        g=p.get('grip'+pre,dict(index=(35,45),middle=(65,75),thumb=(15,25))); a,t_,_x=HD@handrest(pre)[:,0],HD@handrest(pre)[:,1],0; pn=np.cross(a,t_)*s; cax=np.cross(a,pn)
        for fn,(q1,q2) in (('Index',g['index']),('Middle',g['middle'])):
            b=pre+fn+'Proximal'; place(b); D[b]=rot(cax,q1)@HD; c_=pre+fn+'Distal'; place(c_); D[c_]=rot(cax,q1+q2)@HD
        q1,q2=g['thumb']; b=pre+'ThumbProximal'; place(b); D[b]=rot(cax*.6+t_*0+a*s*-.6,q1)@HD; c_=pre+'ThumbDistal'; place(c_); D[c_]=rot(cax*.6+a*s*-.6,q1+q2)@HD
    for b in ('Gun','GunMuzzle','GunUp','Mag','Sling','Egg','EggUp','EggFront'):
        if b=='Mag' and 'mag' in p: P[b],D[b]=p['mag']
        elif b=='Egg' and 'egg' in p: P[b],D[b]=p['egg']
        else: place(b); D[b]=D[L[b][2]]
    return P,D,miss
