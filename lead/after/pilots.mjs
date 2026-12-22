import {dist,headingOf,aimYaw,foes} from '../../petri/core.mjs';
import {HANDS,brush} from '../../opus/r4/why.mjs';
import {late,worker} from '../../opus/r3/pilots.mjs';
import {ring26} from '../../opus/r4/hands.mjs';
import {few} from '../../opus/r3/few.mjs';
import {drive} from '../../astra/r3/aim.mjs';
import {aimHatch} from '../../astra/r6/job.mjs';

function go(h,x,y,c){
  const dx=x-h.x,dy=y-h.y,d=Math.hypot(dx,dy)||1;
  const f=Math.min(c.speed/d,c.k);
  drive(h,f*dx,f*dy);
}
function stop(h){h.cmd.thrust=0;h.cmd.strafe=0;}
export function controls(a,c){
  const {w,h,g,side}=a,hands=HANDS[c.hands],aim=aimHatch(w,g,hands);
  const fight=ring26(w,{hands});
  const exit=c.leave==='side'||c.leave==='hush'||c.leave==='quiet'?{x:side*400,y:-5,stop:false}:c.leave==='home'?{x:side*60,y:300,stop:false}:c.leave==='on'?{x:side*c.exit,y:-400,stop:false}:{x:side*c.exit,y:-52,stop:false};let fell=null;
  const dock={x:0,y:g.y+c.stop,stop:true};
  const target={x:0,y:g.y-c.stop,stop:true};
  const J={goal:()=>!g.body.alive?exit:c.pilot==='quietEnd'&&h.y<c.corner?target:dock,i:0};
  const hush=worker(J.goal,{hush:6});
  // Leaving uses Opus's planner, which sees rocks. quiet is the same planner, trying not to burn while it's watched.
  const flee=worker(()=>exit,c.leave==='quiet'?{hush:6}:{});
  let flank=false,rest=false;
  const raw={act(v,h){
    if(c.pilot==='park'){
      stop(h);h.cmd.yaw=0;h.cmd.fire=!!c.fire;return;
    }
    if(!g.body.alive){
      J.i=3;fell??=w.t;
      if(c.leave==='hush'&&w.t-fell>1.2){stop(h);h.cmd.yaw=0;h.cmd.fire=false;return;}
      if(c.leave){flee.act(v,h);h.cmd.fire=false;return;}
      if(c.coastExit||c.pilot==='coast')hush.act(v,h);
      else go(h,exit.x,exit.y,c);
      h.cmd.yaw=aimYaw(h,headingOf(exit.x-h.x,exit.y-h.y));h.cmd.fire=false;
      return;
    }
    if(c.pilot==='fight'&&foes(v).some(o=>dist(o,h)<60)){fight.act(v,h);return;}
    if(h.y<=c.corner)flank=true;
    if(c.pilot==='coast')hush.act(v,h);
    else if(c.pilot==='around'||c.pilot==='quietEnd'||c.pilot==='stick'){
      if(!flank)go(h,side*c.edge,c.corner-3,c);
      else if(c.pilot==='quietEnd')hush.act(v,h);
      else go(h,g.x,g.y-c.stop,c);
    }else if(c.pilot==='pulse'){
      if(w.t<c.push)drive(h,side*c.dx,-c.dy);
      else if(!flank)stop(h);
      else go(h,g.x,g.y-c.stop,c);
    }else go(h,g.x,g.y+c.stop,c);
    if(c.pilot==='pulse'||c.pilot==='stick'){
      if(flank&&dist(h,g)<c.rest&&Math.hypot(h.vx,h.vy)<c.slow)rest=true;
      if(rest&&dist(h,g)>c.escape)rest=false;
      if(rest)stop(h);
    }
    aim(h);
    if(c.silent||c.after&&(!flank||h.y>=g.y)||c.close&&dist(h,g)>c.close)h.cmd.fire=false;
  }};
  const bot=c.missiles?few(raw,J,{when:c.missiles}):raw;
  return brush(late(bot),5);
}
