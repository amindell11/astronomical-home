import {dist,headingOf,aimYaw,foes} from '../../petri/core.mjs';
import {HANDS,brush} from '../../opus/r4/why.mjs';
import {late,worker} from '../../opus/r3/pilots.mjs';
import {ring26} from '../../opus/r4/hands.mjs';
import {few} from '../../opus/r3/few.mjs';
import {drive} from '../../astra/r3/aim.mjs';
import {aimHatch} from '../../astra/r6/job.mjs';
import {camera} from '../../opus/r4/screen.mjs';
const RING=7.2;
/** Does the pylon stand between a guard and a spot? */
const behindPylon=(q,x,y,g)=>{const dx=x-q.x,dy=y-q.y,L=Math.hypot(dx,dy)||1,t=Math.max(0,Math.min(1,((g.x-q.x)*dx+(g.y-q.y)*dy)/(L*L)));return Math.hypot(q.x+t*dx-g.x,q.y+t*dy-g.y)<g.r;};

function go(h,x,y,c){
  const dx=x-h.x,dy=y-h.y,d=Math.hypot(dx,dy)||1;
  const f=Math.min(c.speed/d,c.k);
  drive(h,f*dx,f*dy);
}
function stop(h){h.cmd.thrust=0;h.cmd.strafe=0;}
export function controls(a,c){
  const {w,h,g,side}=a,hands=HANDS[c.hands],aim=aimHatch(w,g,hands);
  const fight=ring26(w,{hands});
  const exit={x:side*c.exit,y:-52,stop:false};
  const dock={x:0,y:g.y+c.stop,stop:true};
  const target={x:0,y:g.y-c.stop,stop:true};
  const J={goal:()=>!g.body.alive?exit:c.pilot==='quietEnd'&&h.y<c.corner?target:dock,i:0};
  const hush=worker(J.goal,{hush:6});
  // Going away and coming back use Opus's planner, which sees rocks.
  const spot={x:side*(c.pilot==='spark'?45:40),y:c.pilot==='spark'?45:c.corner,stop:true},entry={x:side*c.edge,y:c.corner-3,stop:false};
  let travel=null;const trip=worker(()=>travel,{});
  let flank=false,rest=false,front=false,goal=-Math.PI/2,next=0,away=-1;const cam=camera(),hero=h;
  // Fly round the pylon to an angle, the short way.
  const round=(h,to)=>{const at=Math.atan2(h.y-g.y,h.x-g.x),d=Math.atan2(Math.sin(to-at),Math.cos(to-at)),a=at+Math.max(-.7,Math.min(.7,d));go(h,g.x+RING*Math.cos(a),g.y+RING*Math.sin(a),c);};
  const raw={act(v,h){
    const near=foes(v).reduce((a,o)=>!a||dist(o,h)<dist(a,h)?o:a,null);cam.look(h,foes(v),near);
    if(c.pilot==='park'){
      stop(h);h.cmd.yaw=0;h.cmd.fire=!!c.fire;return;
    }
    if(!g.body.alive){
      J.i=3;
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
    }else if(c.pilot==='bites'||c.pilot==='hush'||c.pilot==='spark'){
      // spark: same cue, but it goes a long way back the way it came and stays away c.rested seconds.
      // Same cue as switch. Then leave sideways, 40 out, wait 8 s, and come back in.
      const guard=foes(v).some(o=>o.guard&&o.y<g.y&&cam.sees(o));
      if(away<0&&flank&&h.y<g.y&&guard){away=w.t;a.log.switched??=w.t;a.log.bites++;}
      // hush also cuts the engine once it's clear, holds fire, and only comes back when no Veil is on the screen (20 s at most).
      const veil=c.pilot==='hush'&&foes(v).some(o=>!o.guard&&cam.sees(o));
      if(away>=0&&w.t-away>c.rested&&(!veil||w.t-away>20)){away=-1;flank=false;const n=q=>q.filter(o=>o.alive).length;a.log.backB??=n(a.B);a.log.backV??=n(a.E);a.log.backHp??=g.body.hull;}
      if(away>=0&&c.pilot==='hush'&&w.t-away>c.burst)stop(h);
      else if(away>=0){travel=spot;trip.act(v,h);}
      else if(!flank){if(a.log.bites&&dist(h,entry)>10){travel=entry;trip.act(v,h);}else go(h,side*c.edge,c.corner-3,c);}
      else go(h,g.x,g.y-c.stop,c);
    }else if(c.pilot==='switch'||c.pilot==='orbit'){
      const seen=foes(v).filter(o=>cam.sees(o));
      if(!flank)go(h,side*c.edge,c.corner-3,c);
      else if(c.pilot==='switch'){
        // The cue: a guard on the screen on the back side, once we're there ourselves.
        if(!front&&h.y<g.y&&seen.some(o=>o.worldSide!==3&&o.guard&&o.y<g.y)){front=true;a.log.switched=w.t;}
        round(h,front?Math.PI/2:-Math.PI/2);
      }else{
        if(w.t>=next){next=w.t+.5;let best=null,top=-Infinity;const at=Math.atan2(h.y-g.y,h.x-g.x);
          for(let i=0;i<16;i++){const u=i*Math.PI/8-Math.PI/2,x=g.x+RING*Math.cos(u),y=g.y+RING*Math.sin(u),turn=Math.abs(Math.atan2(Math.sin(u-at),Math.cos(u-at)));
            const open=seen.filter(o=>!behindPylon(o,x,y,g)).length,close=Math.min(12,...seen.map(o=>Math.hypot(o.x-x,o.y-y)));
            const v=-open+.05*close-.25*turn;if(v>top){top=v;best=u;}}
          goal=best;}
        round(h,goal);
      }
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
    if((c.pilot==='hush'||c.pilot==='spark')&&away>=0||c.silent||c.after&&(!flank||h.y>=g.y)||c.close&&dist(h,g)>c.close)h.cmd.fire=false;
  }};
  const bot=c.missiles?few(raw,J,{when:c.missiles}):raw;
  return brush(late(bot),5);
}
