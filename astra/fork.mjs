import {dist,hurt} from '../petri/core.mjs';

// Each tug has two rigid tips. Only the disabled ship's rim engages them.
export function mounts(s,cfg){
  const a=cfg.offset??2, b=cfg.half??1.4, r=cfg.tip??.55;
  const x=-Math.sin(s.yaw),y=Math.cos(s.yaw);
  return [-1,1].map(sign=>({x:s.x+x*a+sign*y*b,y:s.y+y*a-sign*x*b,r}));
}
export function resolveFork(w,cfg) {
  const c=w.cargo,m=w.fork;
  if(!c.alive)return;
  const near=w.ships.filter(s=>s!==c&&s.alive&&dist(c,s)<c.d.radius+Math.hypot(cfg.offset??2,cfg.half??1.4)+(cfg.tip??.55));
  const touch=new Set();
  if(cfg.order==='reverse'||(cfg.order==='alternate'&&w.tick%2))near.reverse();
  for(let k=0;k<3;k++) {
    for(const s of near){
      if(!s.alive||!c.alive)continue;
      const tips=mounts(s,cfg);
      if((w.tick+k+s.id)%2)tips.reverse();
      for(const b of tips){
        const d=dist(b,c),gap=c.d.radius+b.r-d;
        if(gap<=0)continue;
        if(d<.0001)throw Error('deep tip penetration');
        touch.add(s.id);m.peak=Math.max(m.peak,gap);
        const nx=(b.x-c.x)/d,ny=(b.y-c.y)/d;
        const sc=1/c.d.mass,ss=1/s.d.mass,total=ss+sc;
        const arm=(b.x-s.x)*ny-(b.y-s.y)*nx;
        const vn=nx*(s.vx-c.vx)+ny*(s.vy-c.vy)+s.yawRate*arm;
        const ax=nx*gap*ss/total,ay=ny*gap*ss/total;
        c.x-=nx*gap*sc/total;c.y-=ny*gap*sc/total;
        s.x+=ax;s.y+=ay;
        for(const p of tips){p.x+=ax;p.y+=ay;}
        if(vn>=0)continue;
        const J=-(1+(cfg.bounce??.3))*vn/(total+arm*arm/s.d.inertia);
        c.vx-=sc*J*nx;c.vy-=sc*J*ny;
        s.vx+=ss*J*nx;s.vy+=ss*J*ny;
        s.yawRate+=arm*J/s.d.inertia;m.maxSpin=Math.max(m.maxSpin,Math.abs(s.yawRate));
        m.impulses++;
        if(vn< -4){
          const E=Math.min(30,.05*vn*vn);
          hurt(w,c,E*2*sc/total,s);hurt(w,s,E*2*ss/total,c);
        }
      }
    }
    near.reverse();
  }
  m.any+=+(touch.size>0);m.hero+=+touch.has(0);
  return touch;
}

