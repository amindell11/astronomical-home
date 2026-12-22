s=open('pilots.mjs',encoding='utf-8').read()
def rep(a,b):
    global s
    assert s.count(a)==1,(s.count(a),a); s=s.replace(a,b)
rep("front=false,goal=-Math.PI/2,next=0;","front=false,goal=-Math.PI/2,next=0,away=-1;")
rep("    }else if(c.pilot==='switch'||c.pilot==='orbit'){","    }else if(c.pilot==='bites'){\n"
"      // Same cue as switch. Then leave sideways, 40 out, wait 8 s, and come back in.\n"
"      const guard=foes(v).some(o=>o.guard&&o.y<g.y&&cam.sees(o));\n"
"      if(away<0&&flank&&h.y<g.y&&guard){away=w.t;a.log.switched??=w.t;a.log.bites++;}\n"
"      if(away>=0&&w.t-away>c.rested){away=-1;flank=false;}\n"
"      if(away>=0)go(h,side*40,c.corner,c);\n"
"      else if(!flank)go(h,side*c.edge,c.corner-3,c);\n"
"      else go(h,g.x,g.y-c.stop,c);\n"
"    }else if(c.pilot==='switch'||c.pilot==='orbit'){")
open('pilots.mjs','w',encoding='utf-8').write(s)
s=open('layout.mjs',encoding='utf-8').read()
rep("  const log={switched:null,","  const log={switched:null,bites:0,")
open('layout.mjs','w',encoding='utf-8').write(s)
s=open('run.mjs',encoding='utf-8').read()
rep("speed:19,stop:5,","speed:19,stop:5,rested:8,")
open('run.mjs','w',encoding='utf-8').write(s)
g=open('go.mjs',encoding='utf-8').read()
a="P={stay:'around',switch:'switch',orbit:'orbit'}"; assert g.count(a)==1
g=g.replace(a,"P={stay:'around',switch:'switch',orbit:'orbit',bites:'bites'}").replace("[480,720]","[720]").replace("orbit: keep the pylon","bites: leave when a guard shows at the back, wait 8 s out to the side, come back in. orbit: keep the pylon")
open('go.mjs','w',encoding='utf-8').write(g)
l=open('look.py').read()
a="out {s('out'):3.0f}"; assert l.count(a)==1
l=l.replace(a,"out {s('late'):3.0f} (26s {s('out'):.0f}) bites {s('bites')/n:.1f} t {s('t')/n:.0f}").replace("{k[2]:6}","{k[2]:12}")
open('look.py','w').write(l)
