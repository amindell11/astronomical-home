s=open('pilots.mjs',encoding='utf-8').read()
def rep(a,b):
    global s
    assert s.count(a)==1,(s.count(a),a); s=s.replace(a,b)
rep("import {aimHatch} from '../../astra/r6/job.mjs';","import {aimHatch} from '../../astra/r6/job.mjs';\nimport {camera} from '../../opus/r4/screen.mjs';\n"
"const RING=7.2;\n"
"/** Does the pylon stand between a guard and a spot? */\n"
"const behindPylon=(q,x,y,g)=>{const dx=x-q.x,dy=y-q.y,L=Math.hypot(dx,dy)||1,t=Math.max(0,Math.min(1,((g.x-q.x)*dx+(g.y-q.y)*dy)/(L*L)));return Math.hypot(q.x+t*dx-g.x,q.y+t*dy-g.y)<g.r;};")
rep("  let flank=false,rest=false;","  let flank=false,rest=false,front=false,goal=-Math.PI/2,next=0;const cam=camera(),hero=h;\n"
"  // Fly round the pylon to an angle, the short way.\n"
"  const round=(h,to)=>{const at=Math.atan2(h.y-g.y,h.x-g.x),d=Math.atan2(Math.sin(to-at),Math.cos(to-at)),a=at+Math.max(-.7,Math.min(.7,d));go(h,g.x+RING*Math.cos(a),g.y+RING*Math.sin(a),c);};")
rep("    if(c.pilot==='park'){","    const near=foes(v).reduce((a,o)=>!a||dist(o,h)<dist(a,h)?o:a,null);cam.look(h,foes(v),near);\n    if(c.pilot==='park'){")
rep("    }else if(c.pilot==='pulse'){","    }else if(c.pilot==='switch'||c.pilot==='orbit'){\n"
"      const seen=foes(v).filter(o=>cam.sees(o));\n"
"      if(!flank)go(h,side*c.edge,c.corner-3,c);\n"
"      else if(c.pilot==='switch'){\n"
"        // The cue: a guard on the screen on the back side, once we're there ourselves.\n"
"        if(!front&&h.y<g.y&&seen.some(o=>o.worldSide!==3&&o.guard&&o.y<g.y)){front=true;a.log.switched=w.t;}\n"
"        round(h,front?Math.PI/2:-Math.PI/2);\n"
"      }else{\n"
"        if(w.t>=next){next=w.t+.5;let best=null,top=-Infinity;const at=Math.atan2(h.y-g.y,h.x-g.x);\n"
"          for(let i=0;i<16;i++){const u=i*Math.PI/8-Math.PI/2,x=g.x+RING*Math.cos(u),y=g.y+RING*Math.sin(u),turn=Math.abs(Math.atan2(Math.sin(u-at),Math.cos(u-at)));\n"
"            const open=seen.filter(o=>!behindPylon(o,x,y,g)).length,close=Math.min(12,...seen.map(o=>Math.hypot(o.x-x,o.y-y)));\n"
"            const v=-open+.05*close-.25*turn;if(v>top){top=v;best=u;}}\n"
"          goal=best;}\n"
"        round(h,goal);\n"
"      }\n"
"    }else if(c.pilot==='pulse'){")
open('pilots.mjs','w',encoding='utf-8').write(s)
s=open('layout.mjs',encoding='utf-8').read()
rep("  const log={","  const log={switched:null,")
rep("  const pilot=Object.create(w);","  for(const s of B)s.guard=true;\n  const pilot=Object.create(w);")
open('layout.mjs','w',encoding='utf-8').write(s)
