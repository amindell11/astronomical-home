s=open('pilots.mjs',encoding='utf-8').read()
def rep(a,b):
    global s
    assert s.count(a)==1,(s.count(a),a); s=s.replace(a,b)
rep("  const hush=worker(J.goal,{hush:6});","  const hush=worker(J.goal,{hush:6});\n  // Going away and coming back use Opus's planner, which sees rocks.\n  const spot={x:side*(c.pilot==='spark'?45:40),y:c.pilot==='spark'?45:c.corner,stop:true},entry={x:side*c.edge,y:c.corner-3,stop:false};\n  let travel=null;const trip=worker(()=>travel,{});")
rep("      else if(away>=0)go(h,side*(c.pilot==='spark'?45:40),c.pilot==='spark'?45:c.corner,c);\n      else if(!flank)go(h,side*c.edge,c.corner-3,c);",
"      else if(away>=0){travel=spot;trip.act(v,h);}\n      else if(!flank){if(a.log.bites&&dist(h,entry)>10){travel=entry;trip.act(v,h);}else go(h,side*c.edge,c.corner-3,c);}")
open('pilots.mjs','w',encoding='utf-8').write(s)
g=open('go_spark.mjs',encoding='utf-8').read()
a="P={stay:['around'],spark20:['spark',20],spark40:['spark',40]}"; assert g.count(a)==1
g=g.replace(a,"P={stay:['around'],bites8:['bites',8],bites15:['bites',15],spark20:['spark',20],spark40:['spark',40]}")
open('go_seeing.mjs','w',encoding='utf-8').write(g)
