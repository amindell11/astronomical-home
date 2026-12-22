"""Shots to sound. shots: list of (t, who, pan -1..1). who 0 is the player. Every enemy gets its own pitch."""
import numpy as np, wave
SR=32000; NOTES=[220.0,261.63,329.63,392.0,493.88,587.33]
def pluck(f,dur=.34,noise=.25,rng=np.random.default_rng(1)):
    t=np.arange(int(SR*dur))/SR; env=np.exp(-t*13)
    return (np.sin(2*np.pi*f*t)+.4*np.sin(4*np.pi*f*t)*np.exp(-t*20)+noise*rng.standard_normal(len(t))*np.exp(-t*90))*env
def tick(dur=.06): 
    t=np.arange(int(SR*dur))/SR; return .9*np.sin(2*np.pi*1500*t)*np.exp(-t*70)
def render(shots,dur,path):
    out=np.zeros((int(SR*(dur+.6)),2))
    for t,who,pan in shots:
        s=tick() if who==0 else pluck(NOTES[(who-1)%len(NOTES)])*.5
        i=int(t*SR); s=s[:max(0,len(out)-i)]; out[i:i+len(s),0]+=s*np.sqrt((1-pan)/2); out[i:i+len(s),1]+=s*np.sqrt((1+pan)/2)
    out*=.85/np.abs(out).max(); w=wave.open(path,'wb'); w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR); w.writeframes((out*32767).astype('<i2').tobytes()); w.close()
