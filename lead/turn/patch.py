import re
p='layout.mjs'; s=open(p,encoding='utf-8').read()
def rep(a,b):
    global s
    assert s.count(a)==1,(s.count(a),a); s=s.replace(a,b)
rep("import {wire} from '../../astra/r6/crews.mjs';","import {multiBastion} from '../../astra/r6/crews.mjs';\nimport {createSky} from '../../petri/sky.mjs';\nimport {inCone} from '../../opus/brains/veil.mjs';")
rep("  const sky=wire({w,crews,hatches:[]},'all',{singleTest:true,rockSight:true,lifetime:false});",
"""  // c.truce: Bastion never notice side 3. Everything else is Astra's wire() for these crews.
  const defs=crews.map(o=>o.name==='veil'?{...o,player:true,sight:(_w,s,q)=>inCone(s,q)}:
    {...o,brain:multiBastion({hatches:[],focusOnly:false,singleTest:true,rockSight:true,lifetime:false}),
      sight:c.truce?(_w,_s,q)=>q.side!==3:undefined});
  const sky=createSky(w,defs);""")
open(p,'w',encoding='utf-8').write(s)
p='run.mjs'; s=open(p,encoding='utf-8').read()
rep("import {DT,dist,clearLine} from","import {DT,dist,clearLine,headingOf} from")
rep("    sky.act();\n","    sky.act();\n    if(c.mute)for(const s of E)s.cmd.fire=false;\n    if(h.alive&&h.y<g.y&&g.body.alive)for(const s of B)if(s.alive){\n      z.guardT+=DT;const off=Math.abs(wrap(headingOf(h.x-s.x,h.y-s.y)-s.yaw));\n      if(off<30&&dist(s,h)<s.gun.range)z.noseOnYou+=DT;\n      if(Math.abs(wrap(headingOf(0,-1)-s.yaw))<90)z.noseBack+=DT;\n      const t=sky.target(s);if(t&&t.id!==h.id)z.onVeil+=DT;\n    }\n")
rep("    bShots:0,eShots:0,missiles:0,","    guardT:0,noseOnYou:0,noseBack:0,onVeil:0,bShots:0,eShots:0,missiles:0,")
rep("function scoreHit(a,z,k){","const wrap=a=>((a%360)+540)%360-180;\nfunction scoreHit(a,z,k){")
s=s[:s.index("if(process.argv[1]")]
open(p,'w',encoding='utf-8').write(s)
