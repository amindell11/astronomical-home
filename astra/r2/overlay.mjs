import {clamp} from '../../petri/core.mjs';
const colors={blue:'#75DBFF',bastion:'#FF9960',shoal:'#EC88C5',veil:'#93EAC1',hull:'#FFE291'};
function segment(g,x,y,u,v,color,width) {
  g.strokeStyle=color;g.lineWidth=width;
  g.beginPath();g.moveTo(x,y);g.lineTo(u,v);g.stroke();
}
function mark(g,X,Y,z,p,name,color,solid){
  const x=X(p.x),y=Y(p.y),W=g.canvas.width,H=g.canvas.height;
  const dx=x-W/2,dy=y-H/2;
  const f=Math.min(1,(W/2-58)/(Math.abs(dx)||1),(H/2-87)/(Math.abs(dy)||1));
  const a=Math.atan2(dy,dx),u=W/2+f*dx,v=H/2+f*dy;
  g.save();g.beginPath();g.fillStyle=color;g.strokeStyle=color;g.lineWidth=2;
  if(f<1){
    for(const b of [0,2.55,-2.55])g.lineTo(u+Math.cos(a+b)*10,v+Math.sin(a+b)*10);
    g.fill();
  }else{
    if(solid){
      g.arc(x,y,1.55*z,0,Math.PI*2);g.fill();
      g.beginPath();g.setLineDash([.86*z,.28*z]);g.lineWidth=Math.max(1.5,.24*z);
      g.arc(x,y,(p.r-.12)*z,-p.yaw,2*Math.PI-p.yaw);g.stroke();
    }else{
      g.setLineDash([7,4]);g.arc(x,y,p.r*z,0,2*Math.PI);
      g.globalAlpha=.12;g.fill();g.globalAlpha=1;g.stroke();
    }
  }
  g.font='bold 12px system-ui';g.textAlign='center';g.shadowColor='#081322';g.shadowBlur=5;
  g.fillText(name,u,clamp(v-(f<1?17:p.r*z+9),18,H-60));g.restore();
}
export function scene(g,w,{X,Y,s:z}) {
  if(!w.cargo)return;
  g.save();const b=w.cargo;
  const multi=w.factions.length===2;
  if(!multi)mark(g,X,Y,z,w.recovery,'YOUR DOCK',colors.blue,false);
  for(const f of w.factions)mark(g,X,Y,z,w.goals[f],multi?f.toUpperCase():'THEIR DOCK',colors[f],false);
  for(const o of w.ships)if(o.alive&&(o.origin||o.crew&&multi)) {
    const x=X(o.x),y=Y(o.y),r=o.d.radius*z;
    g.beginPath();g.arc(x,y,r,0,2*Math.PI);
    if(o.origin){g.fillStyle='#505861';g.fill();}
    g.lineWidth=1.6;g.strokeStyle=colors[o.crew??o.origin];g.stroke();
    if(o.origin){
      segment(g,x-.5*r,y-.5*r,x+.5*r,y+.5*r,'#E0D6BF',1.5);
      segment(g,x+.5*r,y-.5*r,x-.5*r,y+.5*r,'#E0D6BF',1.5);
    }
  }
  for(const a of w.emitters??[]){
    const x=X(a.s.x),y=Y(a.s.y),u=X(b.x),v=Y(b.y);
    const amount=clamp(a.force/16000,0,1);
    g.globalAlpha=.13+.28*amount;
    segment(g,x,y,u,v,colors.veil,5+z*.25);
    g.globalAlpha=.65+.35*amount;
    g.setLineDash([.65*z,.35*z]);g.lineDashOffset=-w.t*9*z;
    segment(g,x,y,u,v,colors.veil,1+2*amount);
    g.setLineDash([]);g.globalAlpha=1;
  }
  for(const r of w.tethers)if(r.pull>0&&r.a.crew==='shoal'){
    const f=clamp(r.pull/9000,0,1);
    segment(g,X(r.a.x),Y(r.a.y),X(b.x),Y(b.y),f>.84?'#FF553D':'#FFD960',1+2*f);
  }
  mark(g,X,Y,z,{...b,r:w.collar?.reach??b.d.radius},'PRIZE',colors.hull,true);
  for(let i=w.events.length-1;i>=0;i--){
    const e=w.events[i];if(w.t-e.t>.32)break;if(e.e!=='shove')continue;
    const L=Math.hypot(e.x,e.y);if(!L)continue;
    g.globalAlpha=1-(w.t-e.t)/.32;
    segment(g,X(b.x),Y(b.y),X(b.x+e.x/L*6),Y(b.y+e.y/L*6),e.by===0?colors.blue:'#FFB27C',2.8);
  }
  g.restore();
}
export function draw(g,w,{X,Y,s:z}){
  if(!w.intent)return;
  g.save();g.globalAlpha=.9;
  const b=w.cargo,d=b.d.linearDrag;
  segment(g,X(b.x),Y(b.y),X(b.x+b.vx/d),Y(b.y+b.vy/d),colors.hull,1.5);
  g.beginPath();g.arc(X(b.x+b.vx/d),Y(b.y+b.vy/d),z*.45,0,2*Math.PI);
  g.strokeStyle=colors.hull;g.stroke();
  for(const s of w.ships)if(s.alive&&s.crew){
    const a=w.intent.mem.get(s.id)?.desired;
    if(a)segment(g,X(s.x),Y(s.y),X(s.x+.42*a.vx),Y(s.y+.42*a.vy),colors[s.crew],2);
  }
  g.restore();
}

