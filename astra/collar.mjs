import {clamp,dist,hurt,rocksNear} from '../petri/core.mjs';

function profile(cfg) {
  const {shape='disk',depth=3,width=4,beads=6,lug=1}=cfg;
  switch(shape){
    case 'disk':return {reach:depth,I:depth*depth/2};
    case 'flat':return {reach:Math.hypot(depth,width),I:(depth*depth+width*width)/3};
    case 'lugs':return {reach:depth+lug,I:depth*depth+lug*lug/2};
    default:throw Error(shape);
  }
}

// The ordinary hull still takes shots. This extension bears contact loads only.
export function install(w,cfg) {
  const c=w.cargo,p=profile(cfg);
  c.d={...c.d,inertia:p.I*c.d.mass};
  w.collar={...p,double:0,impulses:0,peakSpin:0,peakPen:0};
}
function surface(c,b,cfg) {
  const {shape='disk',depth=3,width=4,beads=6,lug=1,angle=0}=cfg;
  const a=c.yaw+Math.PI/2+angle,cos=Math.cos(a),sin=Math.sin(a);
  const dx=b.x-c.x,dy=b.y-c.y;
  const x=cos*dx+sin*dy,y=-sin*dx+cos*dy;
  let rx=0,ry=0,cap=depth;
  if(shape==='flat'){
    cap=.3;
    rx=clamp(x,-depth+cap,depth-cap);ry=clamp(y,-width+cap,width-cap);
  }
  if(shape==='lugs'){
    const step=Math.PI*2/beads,bearing=Math.round(Math.atan2(y,x)/step)*step;
    rx=depth*Math.cos(bearing);ry=depth*Math.sin(bearing);cap=lug;
  }
  const vx=cos*rx-sin*ry,vy=sin*rx+cos*ry;
  const d=Math.hypot(dx-vx,dy-vy),r=b.r??b.d.radius;
  const pen=cap+r-d;
  if(pen<=0)return;
  if(d<1e-6)throw Error('deep penetration');
  const nx=(dx-vx)/d,ny=(dy-vy)/d;
  return {nx,ny,pen,px:vx+nx*cap,py:vy+ny*cap,r};
}
function collide(w,c,b,cfg,rock=false) {
  const hit=surface(c,b,cfg);
  if(!hit)return;
  if(!rock)w.rimTouches.add(b.id);
  const {nx,ny,pen,px,py,r}=hit;
  const ca=1/c.d.mass,cb=rock?0:1/b.d.mass,ia=1/c.d.inertia,ib=rock?0:1/b.d.inertia;
  const arm=px*ny-py*nx,along=px*nx+py*ny;
  const m=ca+cb;
  w.collar.peakPen=Math.max(w.collar.peakPen,pen);
  c.x-=nx*pen*ca/m;c.y-=ny*pen*ca/m;
  if(!rock){b.x+=nx*pen*cb/m;b.y+=ny*pen*cb/m;}
  const vn=((b.vx??0)-c.vx)*nx+((b.vy??0)-c.vy)*ny-c.yawRate*arm;
  if(vn>=0)return;
  const j=-(rock?1.4:1.3)*vn/(m+ia*arm*arm);
  c.vx-=j*ca*nx;c.vy-=j*ca*ny;c.yawRate-=ia*arm*j;
  if(!rock){b.vx+=j*cb*nx;b.vy+=j*cb*ny;}
  const vt=-ny*((b.vx??0)-c.vx)+nx*((b.vy??0)-c.vy)-c.yawRate*along-(b.yawRate??0)*r;
  const friction=(cfg.mu??0)*j;
  const jt=clamp(-vt/(m+ia*along*along+ib*r*r),-friction,friction);
  c.vx+=ny*jt*ca;c.vy-=nx*jt*ca;c.yawRate-=ia*along*jt;
  if(!rock){b.vx-=ny*jt*cb;b.vy+=nx*jt*cb;b.yawRate-=ib*r*jt;}
  w.collar.impulses++;
  w.collar.peakSpin=Math.max(w.collar.peakSpin,Math.abs(c.yawRate));
  if(vn>=-4)return;
  if(rock){hurt(w,c,Math.min(30,.06*vn*vn),null);return;}
  const E=Math.min(30,.05*vn*vn);
  hurt(w,c,E*2*ca/m,b);hurt(w,b,E*2*cb/m,c);
}

export function resolve(w,cfg) {
  const c=w.cargo;
  w.rimTouches=new Set();
  if(!c.alive)return w.rimTouches;
  const contacts=w.ships.filter(b=>b!==c&&b.alive&&dist(b,c)<w.collar.reach+b.d.radius);
  for(const b of contacts)if(dist(b,c)<=b.d.radius+c.d.radius+1e-5)w.collar.double++;
  const rocks=rocksNear(w,c,w.collar.reach+1);
  if(cfg.order==='reverse'||(cfg.order==='alternate'&&w.tick%2===0))contacts.reverse();
  // Symmetric sweeps reduce overlap when two pushers squeeze a third body.
  for(let i=0;i<(cfg.sweeps??2);i++) {
    for(const b of contacts)collide(w,c,b,cfg);
    for(const b of rocks)collide(w,c,b,cfg,true);
    contacts.reverse();
  }
  return w.rimTouches;
}

