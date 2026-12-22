import { dist, foes, clamp } from '../../petri/core.mjs';
import { scatter, flow, installGoal } from '../dipole.mjs';
import { install, resolve } from '../collar.mjs';
import { prepare, payload } from '../narrows.mjs';

const team={faction:'bastion',rivals:1,minions:4};
export const variants=[
  {arg:'haul',label:'Bastion · Bring it back',note:'Push the gold ship into the blue dock before they reach orange. Keep it intact.',team},
  {arg:'rim',label:'Bastion · Rescue collar',note:'The same rescue with a grippy outer rim. Push gently. Shots still hit only the ship inside.',team,density:0},
  {arg:'passes',label:'Bastion · The melt yard',note:'Fly north to touch the green relic before it reaches the furnace. Tab shows the spans.',team,density:0},
];

const blue='#79DCFF',orange='#FF9F5A',green='#61F7BE',gold='#FFE492';
function marker(g,{X,Y,s},q,label,col,r) {
  const w=g.canvas.width,h=g.canvas.height,cx=w*.5,cy=h*.5;
  const dx=X(q.x)-cx,dy=Y(q.y)-cy;
  const t=Math.min(1,(cx-70)/Math.abs(dx||1),(cy-80)/Math.abs(dy||1));
  const x=cx+dx*t,y=cy+dy*t;
  g.save();g.lineWidth=2.2;g.strokeStyle=col;g.fillStyle=col;g.beginPath();
  if(t<1){
    const a=Math.atan2(dy,dx);
    g.moveTo(x+Math.cos(a)*10,y+Math.sin(a)*10);
    for(const side of [-1,1])g.lineTo(x+Math.cos(a+side*2.5)*10,y+Math.sin(a+side*2.5)*10);
    g.closePath();g.fill();
  }else{
    g.arc(x,y,r*s,0,Math.PI*2);g.stroke();g.globalAlpha=.08;g.fill();g.globalAlpha=1;
  }
  g.font='bold 13px system-ui';g.textAlign='center';g.shadowColor='#06101c';g.shadowBlur=4;
  g.fillText(label,x,clamp(y-(t<1?18:r*s+12),20,h-60));g.restore();
}
function segment(g,v,a,b,color,width=1.5) {
  g.strokeStyle=color;g.lineWidth=width;g.beginPath();
  g.moveTo(v.X(a.x),v.Y(a.y));g.lineTo(v.X(b.x),v.Y(b.y));g.stroke();
}
function haul(opts,rim){
  const collar={shape:'disk',depth:3,mu:opts.mu??.25};
  const brain=flow({strict:true,speed:9,face:'thrust',method:opts.method??'bounded'});
  return {name:'Bastion · Bring it back',
    act(w,team) {
      if(!w.cargo) {
        scatter(w,opts);
        w.recovery=installGoal(w,-50);
        if(rim)install(w,collar);
      } else if(rim&&!w.verdict) resolve(w,collar);
      if(!w.verdict && w.hero.alive){
        if(!w.cargo.alive)w.verdict='The disabled ship broke apart';
        else if(dist(w.cargo,w.home)<=w.home.r)w.verdict='Bastion took it home';
        else if(dist(w.cargo,w.recovery)<=w.recovery.r)w.verdict='Recovered intact';
      }
      brain.act(w,team);
    },
    scene(g,w,v){
      if(!w.cargo)return;
      marker(g,v,w.recovery,'YOUR DOCK',blue,5);
      marker(g,v,w.home,'BASTION',orange,5);
      if(rim){
        const c=w.cargo;
        g.save();g.strokeStyle=gold;g.lineWidth=Math.max(1,v.s*.28);
        for(let i=0;i<16;i++){
          const a=-c.yaw+i*Math.PI/8;
          g.beginPath();g.arc(v.X(c.x),v.Y(c.y),v.s*2.87,a,a+.27);g.stroke();
        }
        g.restore();
      }
      marker(g,v,w.cargo,'DISABLED',gold,rim?3:w.cargo.d.radius+1);
    },
    draw(g,w,v) {
      for(const a of foes(w)) {
        const d=brain.memory.get(a.id)?.direction;if(!d)continue;
        segment(g,v,a,{x:a.x+6*d.vx,y:a.y+6*d.vy},orange,2);
      }
    }
  };
}

function stages(w,o){
  const h=w.hero;
  const {w:scene,brain}=prepare({seed:w.seed,mode:o.mode??'mouth',graph:'ships',dry:!!o.dry,
    expiry:o.expiry??12,prune:true,strict:true});
  const tick=scene.tick,dt=scene.t;
  for(const s of foes(scene)){
    const m=brain.minds.get(s.id);
    for(const z of new Set([s.known,...s.seen,m.prev,m.last]))if(z)z.t-=dt;
    m.sentAt-=tick;m.updated-=tick;
  }
  scene.t=0;scene.tick=0;scene.go=0;scene.events=[];
  Object.assign(scene.hero,{gun:h.gun,cmd:h.cmd,dash:h.dash,surge:h.surge,vx:h.vx,vy:h.vy});
  Object.assign(w,scene);
  return brain;
}
function passes(o){
  let brain;
  return {name:'Bastion · The melt yard',
    act(w) {
      brain??=stages(w,o);
      const p=payload(w);
      if(w.hero.alive&&!w.verdict){
        if(dist(w.hero,p)<=p.pick)w.verdict='You got the relic';
        else if(w.t>=w.expiry)w.verdict='The furnace took the relic';
      }
      brain.act(w,foes(w));
    },
    scene(g,w,v){
      if(!w.posts)return;
      const p=payload(w);
      const furnace={x:w.mid.x+6,y:w.dropY};
      segment(g,v,p,furnace,'#67BAA9',2);
      marker(g,v,p,'RELIC',green,p.pick);
      if(v.Y(furnace.y)>20)marker(g,v,furnace,'MELT',orange,.95);
      const W=g.canvas.width,H=g.canvas.height;
      const t=clamp(w.t/w.expiry,0,1);
      g.save();g.fillStyle='#183C3F';g.fillRect(W/2-102,H-78,204,4);
      g.fillStyle=green;g.fillRect(W/2-102+204*t,H-78,204*(1-t),4);
      g.fillStyle=orange;g.fillRect(W/2+102,H-81,4,10);g.restore();
    },
    draw(g,w,v){
      if(!brain)return;
      const a=foes(w);
      for(const pair of w.cuts){
        const count=a.filter(s=>brain.minds.get(s.id)?.options?.includes(pair[0].y)).length;
        segment(g,v,pair[0],pair[1],count?'#8796ac':'#344157',count?2:1);
      }
      for(const s of a){
        const m=brain.minds.get(s.id),y=m.options?.[0];
        const p=y?{x:w.mid.x,y}:payload(w);
        segment(g,v,s,p,'#F7C28485');
      }
    }};
}
export default function make(arg='haul',opts={}) {
  return arg==='passes'?passes(opts):haul(opts,arg==='rim');
}

