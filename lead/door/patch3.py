s=open('pilots.mjs',encoding='utf-8').read()
def rep(a,b):
    global s
    assert s.count(a)==1,(s.count(a),a); s=s.replace(a,b)
rep("    }else if(c.pilot==='bites'){","    }else if(c.pilot==='bites'||c.pilot==='hush'){")
rep("      if(away>=0&&w.t-away>c.rested){away=-1;flank=false;}\n",
"      // hush also cuts the engine once it's clear, holds fire, and only comes back when no Veil is on the screen (20 s at most).\n"
"      const veil=c.pilot==='hush'&&foes(v).some(o=>!o.guard&&cam.sees(o));\n"
"      if(away>=0&&w.t-away>c.rested&&(!veil||w.t-away>20)){away=-1;flank=false;}\n")
rep("      if(away>=0)go(h,side*40,c.corner,c);\n","      if(away>=0&&c.pilot==='hush'&&w.t-away>c.burst)stop(h);\n      else if(away>=0)go(h,side*40,c.corner,c);\n")
rep("    if(c.silent||","    if(c.pilot==='hush'&&away>=0||c.silent||")
open('pilots.mjs','w',encoding='utf-8').write(s)
s=open('run.mjs',encoding='utf-8').read()
rep("rested:8,","rested:8,burst:1.2,")
open('run.mjs','w',encoding='utf-8').write(s)
g=open('go.mjs',encoding='utf-8').read()
a="P={stay:'around',switch:'switch',orbit:'orbit',bites:'bites'}"; assert g.count(a)==1
g=g.replace(a,"P={stay:'around',switch:'switch',bites:'bites',hush:'hush'}").replace("orbit: keep the pylon between you and whoever's on screen.","hush: the same, but it burns for 1.2 s and then drifts with the engine off and the gun quiet.")
open('go.mjs','w',encoding='utf-8').write(g)
