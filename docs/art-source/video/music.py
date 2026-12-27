# all sound made here from scratch: a low drone, a heartbeat that quickens, hits on the cuts, a rise into the raptor half
import numpy as np, sys, wave
R=48000; T=float(sys.argv[2]); hits=[float(x) for x in sys.argv[3].split(',')]; turn=float(sys.argv[4]); end=float(sys.argv[5]); act=float(sys.argv[6])
n=int(T*R); t=np.arange(n)/R; rng=np.random.default_rng(7); L=np.zeros(n); Q=np.zeros(n)
def lp(x,a):
    X=np.fft.rfft(x); f=np.fft.rfftfreq(len(x),1/R); return np.fft.irfft(X/(1+(f/a)**4)**.5,len(x))
def env(pts): return np.interp(t,[p[0] for p in pts],[p[1] for p in pts])
# drone in D: stacked detuned saw-like tones, filtered, slowly breathing
for f,g,p in [(36.7,.5,0),(36.9,.5,1),(73.4,.28,2),(73.9,.28,3),(110,.12,4),(87.3,.10,5)]:
    w=sum(np.sin(2*np.pi*f*k*t+p*k)/k for k in range(1,7))
    b=.75+.25*np.sin(2*np.pi*t/(7+p)+p); L+=g*w*b*(1 if p%2 else .7); Q+=g*w*b*(.7 if p%2 else 1)
e=env([(0,0),(4,.35),(act-1,.55),(act,.8),(turn-1.2,1),(turn-.9,.05),(turn+.1,.1),(turn+1,.9),(end,1.0),(end+.05,.6),(T-.2,0),(T,0)])
L=lp(L,420)*e*.11; Q=lp(Q,420)*e*.11
def add(at,x,g,pan=.5):
    i=int(at*R); 
    if i<0 or i>=n: return
    x=x[:n-i]; L[i:i+len(x)]+=x*g*(1-pan)*2**.5; Q[i:i+len(x)]+=x*g*pan*2**.5
def thump(d=.45,f0=95,f1=38):
    s=np.arange(int(d*R))/R; f=f1+(f0-f1)*np.exp(-s*28); return np.sin(2*np.pi*np.cumsum(f)/R)*np.exp(-s*9)
def boom():
    s=np.arange(int(2.6*R))/R; f=30+60*np.exp(-s*9); x=np.sin(2*np.pi*np.cumsum(f)/R)*np.exp(-s*1.9); return x+lp(rng.normal(size=len(s)),900)*np.exp(-s*6)*1.2
def tick(): s=np.arange(int(.06*R))/R; x=rng.normal(size=len(s))*np.exp(-s*90); return x-lp(x,3000)
# heartbeat, then a pulse of drums
at=5.0
while at<act-.3: add(at,thump(),.34); add(at+.27,thump(.35,80),.22); at+=1.35
beat=60/112; k=0; at=act
while at<end-.05:
    if not (turn-1.0<at<turn+.05):
        st=k%8
        if st in (0,3,6): add(at,thump(.4,120,42),.5)
        if k%2==1: add(at,tick(),.10,.3+.4*(k%4==1))
        if k%16==12: add(at,lp(rng.normal(size=int(.25*R)),1800)*np.exp(-np.arange(int(.25*R))/R*18),.5)
        if at>turn: # a low growling figure for the raptor half
            m=[36.7,36.7,43.65,36.7,34.65,36.7,49,43.65][k//2%8]
            if k%2==0:
                s=np.arange(int(beat*.9*R))/R; w=np.tanh(2.5*np.sin(2*np.pi*m*2*s))*np.exp(-s*5); add(at,lp(w,600),.22)
    at+=beat/2; k+=1
for h in hits: add(h,boom(),.5)
def rise(at,d,g):
    s=np.arange(int(d*R))/R; x=rng.normal(size=len(s)); x=x-lp(x,700); add(at-d,x*(s/d)**3,g,.5)
rise(act,2.2,.10); rise(turn-1,1.8,.12); rise(end,2.0,.14)
m=np.stack([L,Q],1); m=np.tanh(m*1.1); m=m/np.abs(m).max()*.8
with wave.open(sys.argv[1],'wb') as w: w.setnchannels(2); w.setsampwidth(2); w.setframerate(R); w.writeframes((m*32767).astype('<i2').tobytes())
