// Same 49-unit policy as Neon's attack_photograph, with setup completed before targeting.
import {foes,dist,makePlanner,lead,headingOf,rocksNear,safety,aimYaw,wrap,clearLine} from '../petri/core.mjs';

export function longKite(){
  const plan=makePlanner({samples:40});
  let target,cmd;
  return {act(w,h){
    const all=foes(w);
    if(w.tick%20===0||!target?.alive)
      target=all.reduce((p,s)=>dist(s,h)<dist(p,h)?s:p);
    const T=target,g=h.gun,p=lead(h,T,g.speed),yaw=headingOf(p.x-h.x,p.y-h.y);
    if(w.tick%5===0) {
      const rocks=rocksNear(w,h,40);
      cmd=plan.solve(w,h,(q,k,t)=>{
        const d=Math.hypot(q.x-(T.x+T.vx*t),q.y-(T.y+T.vy*t));
        let c=1.6*((d-49)/8)**2;
        for(const m of all) {
          const gap=Math.hypot(q.x-m.x-m.vx*t,q.y-m.y-m.vy*t);
          c+=2.2*Math.max(0,47-gap)/47;
        }
        return c+safety(q,k,h,rocks,[]);
      },q=>headingOf(T.x-q.x,T.y-q.y));
    }
    h.cmd.thrust=cmd.thrust;h.cmd.strafe=cmd.strafe;h.cmd.yaw=aimYaw(h,yaw);
    h.cmd.fire=(g.kind!=='heat'||g.heatNow<80)&&dist(T,h)<.96*g.range&&Math.abs(wrap(yaw-h.yaw))<.09&&clearLine(w,h,T);
  }};
}

