s=open('pilots.mjs',encoding='utf-8').read()
def rep(a,b,n=1):
    global s
    assert s.count(a)==n,(s.count(a),a); s=s.replace(a,b)
rep("c.pilot==='bites'||c.pilot==='hush'){","c.pilot==='bites'||c.pilot==='hush'||c.pilot==='spark'){\n      // spark: same cue, but it goes a long way back the way it came and stays away c.rested seconds.")
rep("      else if(away>=0)go(h,side*40,c.corner,c);\n","      else if(away>=0)go(h,side*(c.pilot==='spark'?45:40),c.pilot==='spark'?45:c.corner,c);\n")
rep("{away=-1;flank=false;}\n","{away=-1;flank=false;const n=q=>q.filter(o=>o.alive).length;a.log.backB??=n(a.B);a.log.backV??=n(a.E);a.log.backHp??=g.body.hull;}\n")
rep("if(c.pilot==='hush'&&away>=0||","if((c.pilot==='hush'||c.pilot==='spark')&&away>=0||")
open('pilots.mjs','w',encoding='utf-8').write(s)
s=open('layout.mjs',encoding='utf-8').read()
rep("bites:0,","bites:0,backB:null,backV:null,backHp:null,")
open('layout.mjs','w',encoding='utf-8').write(s)
g=open('go.mjs',encoding='utf-8').read()
a="P={stay:'around',switch:'switch',bites:'bites',hush:'hush'}"; assert g.count(a)==1
g=g.replace(a,"P={stay:['around'],spark20:['spark',20],spark40:['spark',40]}").replace("pilot,layout","pilot:pilot[0],rested:pilot[1]??8,layout").replace("cap:90","cap:120").replace("truce:{truce:true}","ghost:{truce:true,mute:true}")
open('go_spark.mjs','w',encoding='utf-8').write(g)
