"""Throwing up into the toilet: a choked gag, the splash into the bowl water, drips, a ragged breath."""
import wave, numpy as np
SR=44100
OUT="Assets/PinkBackrooms/Audio/Bathroom/"
def band(x, lo, hi):
    X=np.fft.rfft(x); f=np.fft.rfftfreq(len(x),1/SR)
    g=np.clip((f-lo*0.7)/(lo*0.3+1e-9),0,1) if lo>0 else np.ones_like(f)
    g*=np.clip((hi*1.3-f)/(hi*0.3),0,1); return np.fft.irfft(X*g,len(x))
def load(p):
    w=wave.open(p); n=w.getnframes(); ch=w.getnchannels(); sr=w.getframerate()
    a=np.frombuffer(w.readframes(n),dtype=np.int16).astype(float)/32768
    if ch>1: a=a.reshape(-1,ch).mean(1)
    if sr!=SR: a=np.interp(np.linspace(0,len(a)-1,int(len(a)*SR/sr)),np.arange(len(a)),a)
    return a
def place(out,x,at):
    i=int(at*SR); j=min(len(out),i+len(x)); out[i:j]+=x[:j-i]
def make(name,seed,splash_amt,gag_len):
    r=np.random.default_rng(seed)
    out=np.zeros(int(3.2*SR))
    # the gag: breath catching, a low wet clench in the throat (noise, no buzz)
    L=gag_len; n=int(L*SR); tt=np.arange(n)/SR
    clench=band(r.normal(0,1,n),90,700)*np.sin(np.pi*tt/L)**1.5
    clench*=1+0.6*np.sin(2*np.pi*r.uniform(6,9)*tt)   # the throat working
    wet=band(r.normal(0,1,n),900,3500)*(r.uniform(0,1,n)>0.985)*2.0
    place(out,(clench*0.55+wet*0.25),0.05)
    t0=0.05+L*0.8
    # the splash: a heavy pour into the water, then bubbling
    n=int(0.9*SR); tt=np.arange(n)/SR
    body=band(r.normal(0,1,n),250,5000)*np.exp(-tt/0.22)*(1-np.exp(-tt/0.006))
    low=band(r.normal(0,1,n),60,400)*np.exp(-tt/0.18)
    place(out,(body*1.0+low*0.8)*splash_amt,t0)
    for _ in range(int(60*splash_amt)):   # bubbles and droplets
        at=t0+r.uniform(0.02,0.9); f=r.uniform(600,2600); d=r.uniform(0.01,0.04)
        m=int(d*SR); k=np.arange(m)/SR
        drop=np.sin(2*np.pi*(f+f*1.2*k/d)*k)*np.exp(-k/(d*0.35))*r.uniform(0.05,0.22)
        place(out,drop,at)
    # dribble, then breath
    for _ in range(7):
        at=t0+r.uniform(0.9,1.8); f=r.uniform(900,1800); m=int(0.03*SR); k=np.arange(m)/SR
        place(out,np.sin(2*np.pi*(f+800*k/0.03)*k)*np.exp(-k/0.008)*0.12,at)
    try:
        g=load("Assets/PinkBackrooms/Audio/Kitchen/gasp_1.wav" if seed%2 else "Assets/PinkBackrooms/Audio/Kitchen/gasp_0.wav")
        place(out,g*0.5,t0+1.25)
    except Exception as e: print("no gasp",e)
    # a bit of bathroom: tiny early reflections
    for dly,amt in ((0.019,0.25),(0.031,0.18),(0.047,0.12)):
        s=np.zeros_like(out); s[int(dly*SR):]=out[:-int(dly*SR)]; out+=s*amt
    out/=np.max(np.abs(out))+1e-9; out*=0.85
    w=wave.open(OUT+name+".wav","wb"); w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
    w.writeframes((out*32767).astype(np.int16).tobytes()); w.close()
make("puke_0",11,0.8,0.35)
make("puke_1",12,1.0,0.45)
make("puke_2",13,1.2,0.3)
print("ok")
