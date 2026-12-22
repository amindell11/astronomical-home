import {rng,DT,clamp,dist,headingOf,aimYaw,clearLine} from '../../petri/core.mjs';
import {drive} from '../r3/aim.mjs';
import {press} from './sector.mjs';

export function helm(seed,c){
  const rand=rng(seed*701+19),lag=Math.round((c.delay??.3)/DT),period=5,orders=[];
  let held={head:0,thrust:0,strafe:0},issued=false;
  const origin={x:c.x??0,y:c.y??-15};
  const shoot=Math.round((c.when??0)/.1)*period;
  const aimAt=Math.round((c.throwAt??.9)/.1)*period;
  return (w,h)=>{
    if(w.tick%period===0){
      const p=w.prize,retreat=w.t>=(c.exit??7.1);
      const destination=retreat?{x:0,y:-56}:{x:c.tx??origin.x,y:c.ty??origin.y};
      const vx=clamp(1.2*(destination.x-h.x),-18,18),vy=clamp(1.2*(destination.y-h.y),-18,18);
      const angle=rand.gauss()*(c.error??5)*Math.PI/180;
      let head=headingOf(vx,vy),cursor=null;
      if(Math.hypot(vx,vy)<.1)head=headingOf(h.x,h.y);
      if(w.tick<=shoot){
        const target=c.tug?w.ships.filter(s=>s.side===3&&s.alive&&clearLine(w,h,s)).sort((a,b)=>dist(a,p)-dist(b,p))[0]:null;
        const q=target??p;
        head=headingOf(q.x-h.x,q.y-h.y);
        if(w.tick===shoot){cursor=q;issued=true;}
      }else if(c.toss&&w.tick===aimAt&&issued){
        cursor={x:c.toss[0],y:c.toss[1]};
        head=headingOf(cursor.x-h.x,cursor.y-h.y);
      }
      if(cursor){
        const x=cursor.x-h.x,y=cursor.y-h.y;
        cursor={x:h.x+x*Math.cos(angle)-y*Math.sin(angle),y:h.y+x*Math.sin(angle)+y*Math.cos(angle)};
      }
      drive(h,vx,vy);
      orders.push({tick:w.tick+lag,thrust:Math.round(h.cmd.thrust),strafe:Math.round(h.cmd.strafe),head:head+angle,cursor});
    }
    if(orders.length&&orders[0].tick<=w.tick){
      held=orders.shift();
      if(!c.fake&&held.cursor)press(w,held.cursor);
    }
    h.cmd={thrust:held.thrust,strafe:held.strafe,yaw:aimYaw(h,held.head),fire:false};
  };
}

