import {clamp,dist} from '../../petri/core.mjs';
import {blockers} from './yard.mjs';
import {cast,sky} from './sky.mjs';
import {light} from './rays.mjs';

const ice='#89DCFF',mint='#69F3CC',heat='#FF835C',gold='#FFD17D';
const ui=new WeakMap();

function attach(w,g,X,Y,s){
  const cv=g.canvas,win=cv.ownerDocument.defaultView;
  let state=ui.get(cv);
  if(!state){
    state={};ui.set(cv,state);
    win.addEventListener('pointermove',e=>{state.px=e.clientX;state.py=e.clientY;});
    win.addEventListener('keydown',e=>{
      if(e.code!=='KeyE'||e.repeat||win.performance.now()-state.at>110||e.target?.tagName==='INPUT')return;
      if(state.cursor)state.target.request={...state.cursor};
    });
  }
  const rect=cv.getBoundingClientRect();
  state.target=w.input;state.at=win.performance.now();
  if(state.px!=null){
    const px=(state.px-rect.left)*cv.width/rect.width,py=(state.py-rect.top)*cv.height/rect.height;
    state.cursor={x:(px-X(0))/s,y:(Y(0)-py)/s};
    w.input.cursor=state.cursor;
  }
}

export function scene(g,w,{X,Y,s}){
  if(!w.config)return;
  const W=g.canvas.width,H=g.canvas.height,h=w.hero,b=w.boat;
  attach(w,g,X,Y,s);
  g.save();g.lineCap='round';g.lineJoin='round';
  const objects=blockers(w),rows=cast([...objects,h]);
  sky(g,w,X,Y,s,rows);
  function l(x,y,x2,y2,c,width){
    g.beginPath();g.moveTo(X(x),Y(y));g.lineTo(X(x2),Y(y2));g.strokeStyle=c;g.lineWidth=width;g.stroke();
  }
  function ring(x,y,r,c,width=1.4,fill=null,angle=0,arc=7){
    g.beginPath();g.arc(X(x),Y(y),s*r,angle,arc);
    if(fill){g.fillStyle=fill;g.fill();}
    if(c){g.strokeStyle=c;g.lineWidth=width;g.stroke();}
  }
  for(const p of rows)ring(p.x,p.y,p.r+.05,'#FFD092E0',1.25,null,3.65,5.79);
  const r=w.piers[1];
  const rest=b.alive&&b.sun<.1&&light(w,b,[r])<.1&&Math.hypot(b.vx,b.vy)<3;
  const color=rest?mint:ice;
  const gap=r.r-1.45,y=r.y-r.r-1.7;
  g.setLineDash([s*.45,s*.45]);
  for(const d of [1,-1])l(r.x+d*gap,y,r.x+d*gap,r.y-25,color+'83',1.5);
  g.setLineDash([]);
  for(const d of [1,-1]){
    l(r.x+d*(gap-.15),y,r.x+d*gap,y-1.65,color,2.5);
    l(r.x+d*gap,y,r.x+d*(gap-1.3),y,color,2.5);
    l(r.x+d*gap,r.y-25,r.x+d*gap,r.y-23.7,color,2.5);
    l(r.x+d*gap,r.y-25,r.x+d*(gap-1.25),r.y-25,color,2.5);
  }
  l(-6,0,6,0,'#344356',s*.65);
  ring(0,-.75,1.25,'#738698',1.5,'#162634');
  for(const p of w.hatches){
    const warm=light(w,{...p,d:{radius:.42}},objects);
    ring(p.x,p.y,.4,'#142338',1.2,warm>.5?'#F0A059':'#79B3BD');
  }
  const u=w.trawl,t=u.cable;
  if(t||u.flight){
    const a=t?.b??u.flight;
    const rope=t&&w.t-u.start>5.5?heat:t?ice:gold;
    l(h.x,h.y,a.x,a.y,'#081525',3.6);l(h.x,h.y,a.x,a.y,rope,1.85);
    if(t&&w.input.cursor){
      const p=w.input.cursor,L=dist(p,a)||1,x=(p.x-a.x)/L,y=(p.y-a.y)/L;
      l(a.x+x*2,a.y+y*2,a.x+x*4.3,a.y+y*4.3,gold,1.9);
      for(const j of [-1,1])l(a.x+x*4.3,a.y+y*4.3,a.x+x*3.45-j*y*.58,a.y+y*3.45+j*x*.58,gold,1.9);
    }
  }
  for(const p of w.ships)if(p.alive&&p.fixture){
    const R=p.d.radius;
    if(p.ward){
      const tone=p.sun<.1?mint:p.sun<.45?gold:heat;
      ring(p.x,p.y,R,'#D1E8EB',1.9,'#122934');
      ring(p.x,p.y,R+.35,tone,2);
      g.beginPath();
      for(const [x,y] of [[1,0],[0,1],[-1,0],[0,-1]])g.lineTo(X(p.x+R*x*.48),Y(p.y+R*y*.48));
      g.closePath();g.fillStyle=p===b?'#FFF':'#FFB774';g.fill();
    }
    if(p.rank==='wreck'){
      ring(p.x,p.y,R,'#A09183',1.5,'#463F3D');
      for(const j of [-1,1])l(p.x-.57*R,p.y+j*.57*R,p.x+.57*R,p.y-j*.57*R,'#B89880',1.7);
    }
  }
  const n=3-w.rounds.length;
  for(let j=0;j<3;j++)ring(h.x+(j-1)*.56,h.y-1.93,.14,null,0,j<n?ice:'#4A616A');
  function signal(p,c,word){
    const dx=X(p.x)-W/2,dy=Y(p.y)-H/2;
    const k=Math.min(1,(W/2-30)/(Math.abs(dx)||1),(H/2-65)/(Math.abs(dy)||1));
    if(k>=1)return;
    const a=Math.atan2(dy,dx),x=W/2+k*dx,y=H/2+k*dy;
    g.beginPath();g.fillStyle=c;
    for(const q of [0,2.5,-2.5])g.lineTo(x+10*Math.cos(a+q),y+10*Math.sin(a+q));
    g.closePath();g.fill();
    g.font='bold 11px system-ui';g.textAlign='center';
    g.fillText(word,x,clamp(y-13,18,H-56));
  }
  signal({x:r.x,y:-7},ice,'SHADE');if(b.alive)signal(b,'#FFF','POD');
  if(rest||!b.alive){
    g.font='bold 13px system-ui';g.textAlign='center';g.fillStyle=rest?mint:heat;
    g.fillText(rest?'LIFEBOAT SHELTERED':'LIFEBOAT LOST',W/2,39);
  }
  g.restore();
}
export function draw(g,w,{X,Y}){
  if(!w.config)return;
  g.save();g.setLineDash([4,4]);
  for(const s of w.ships)if(s.side===1&&s.alive&&!s.fixture&&s.mark){
    const r=s.mark;
    g.strokeStyle=r.body?'#78FFDE':'#FFCE87';g.lineWidth=1.6;
    g.beginPath();g.moveTo(X(s.x),Y(s.y));
    if(r.body)g.lineTo(X(r.body.x),Y(r.body.y));
    g.lineTo(X(r.x),Y(r.y));g.stroke();
  }
  g.restore();
}

