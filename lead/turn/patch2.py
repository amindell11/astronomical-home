import re
def edit(p,pairs,sub=()):
    s=open(p,encoding='utf-8').read()
    for a,b in sub: s=s.replace(a,b)
    for a,b in pairs:
        assert s.count(a)==1,(p,s.count(a),a); s=s.replace(a,b)
    open(p,'w',encoding='utf-8').write(s)
fix=[("from './life.mjs'","from '../../astra/r6/life.mjs'"),("from './reach.mjs'","from '../../astra/r6/reach.mjs'"),("from '../r","from '../../astra/r"),("from '../dipole.mjs'","from '../../astra/dipole.mjs'"),("from '../sight.mjs'","from '../../astra/sight.mjs'")]
edit('cover.mjs',[
 ("    out.threat=Math.max(out.threat,v.threat);","    if(track===seen[0])s.aimThreat=v.threat;\n    out.threat=Math.max(out.threat,v.threat);"),
 ("  const seen=w.contacts(s);\n","  const seen=w.contacts(s);s.aimThreat=0;\n"),
 ("      const can=s.threat>.02&&c.brain!=='cold';\n      gunner(w,s,{hold:!can||s.threat<(c.fireRisk??.02)});",
  "      // c.own: only the enemy this guard is aiming at can make it raise its gun.\n      const reason=c.own?s.aimThreat??0:s.threat,can=reason>.02&&c.brain!=='cold';\n      gunner(w,s,{hold:!can||reason<(c.fireRisk??.02)});")],fix)
edit('crews.mjs',[],fix)
edit('layout.mjs',[("from '../../astra/r6/crews.mjs'","from './crews.mjs'"),("rockSight:true,lifetime:false}),\n","rockSight:true,lifetime:false,own:!!c.own}),\n")])
