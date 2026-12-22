def edit(p,pairs):
    s=open(p,encoding='utf-8').read()
    for a,b in pairs:
        assert s.count(a)==1,(p,s.count(a),a); s=s.replace(a,b)
    open(p,'w',encoding='utf-8').write(s)
edit('pilots.mjs',[
 ("const exit={x:side*c.exit,y:-52,stop:false};","const exit=c.leave==='side'||c.leave==='hush'?{x:side*400,y:-5,stop:false}:c.leave==='home'?{x:side*60,y:300,stop:false}:c.leave==='on'?{x:side*c.exit,y:-400,stop:false}:{x:side*c.exit,y:-52,stop:false};let fell=null;"),
 ("      J.i=3;\n","      J.i=3;fell??=w.t;\n      if(c.leave==='hush'&&w.t-fell>1.2){stop(h);h.cmd.yaw=0;h.cmd.fire=false;return;}\n"),
])
edit('run.mjs',[
 ("    if(h.alive&&h.y<=-35&&!g.body.alive){","    if(c.leave){\n      if(z.done!=null&&w.t-z.done>=20-1e-7){z.a20=+h.alive;break;}\n      if(z.done!=null&&z.a10===null&&w.t-z.done>=10-1e-7){z.a10=+h.alive;z.hurt10=h.taken;}\n      if(h.alive&&h.y<=-35&&!g.body.alive)z.crossed??=w.t;\n    }else if(h.alive&&h.y<=-35&&!g.body.alive){"),
 ("    guardT:0,","    a10:null,a20:null,hurt10:null,crossed:null,guardT:0,"),
])
