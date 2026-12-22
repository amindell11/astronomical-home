import {createWorld,DT,step,rng,dist,makeShip,FACTIONS,headingOf,clearLine,rocksNear,hurt} from '../../petri/core.mjs';
import old from '../../petri/brains/today.mjs';
import bastion from '../r4/shared.mjs';
import shoal from '../../neon/brains/shoal_shared.mjs';
import {light} from '../r4/rays.mjs';
import {press,apply} from '../r4/trawl.mjs';

export const standard={count:3,mode:'both',density:.4,ring:15,work:21.5,reach:10.5,shadow:-15,
  mass:800,hp:150,flare:8,skin:.45,player:false,quiet:false,freeCable:false,seconds:60};
const active=a=>a.filter(s=>s.alive);
export function sector(seed,options={}){
  const c={...standard,...options};
  const w=createWorld({seed,density:c.density,team:[],hullsStopShots:true,bump:c.bump,wrecks:c.wrecks,heals:c.heals});
  return setup(w,c);
}

export function setup(w,c){
  const R=rng(w.seed*3461+933),h=w.hero;
  const rock={x:c.shadow,y:9,r:5},pile={x:c.work,y:0,r:c.reach};
  rocksNear(w,{x:0,y:0},86);
  for(const [k,a] of w.cells)w.cells.set(k,a.filter(o=>Math.abs(o.x)>36+o.r||Math.abs(o.y)>32+o.r));
  w.cells.get(Math.floor(rock.x/14)+','+Math.floor(rock.y/14)).push(rock);
  w.hullsStopShots=true;
  w.piers=[rock];w.config=c;w.hatches=[];w.briefing={t:-1e4,x:0,y:0,vx:0,vy:0,yaw:0,yawRate:0};
  h.alive=c.player;h.cloaked=!c.player;
  h.x=c.player?(c.x??0):100;h.y=c.player?(c.y??-25):100;
  h.yaw=headingOf(-h.x,-h.y);h.gun.dmg*=c.gun??.35;
  if(c.immortal){h.hull=1e6;h.d={...h.d,hull:h.hull};}
  const p=makeShip(w,w.ships.length,2,'salvage','BulwarkRival','LightLasers',c.px??0,c.py??0,0);
  p.d={...p.d,radius:c.radius??1.6,mass:c.mass,hull:c.hp,shield:0,regenRate:0};
  p.shield=0;p.hull=c.hp;p.ward=!['neither','war','noB'].includes(c.mode);
  p.loose=true;p.fixture=true;p.heat=0;
  w.prize=p;w.boat=p;w.ships.push(p);
  w.trawl={};
  const occupied=[p,h];
  const team=(f,sign,id)=>{
    const a=[];
    for(let i=0;i<c.count;i++){
      const rank=i===0?'rival':'minion';
      const s=makeShip(w,w.ships.length,id,rank,...FACTIONS[f][rank],0,0,0);
      let n=0;
      do{
        const offset=(i-(c.count-1)*.5)*.35+(R()-.5)*(n>25?2:.55);
        const r=c.ring-3+R()*6;
        s.x=sign*r*Math.cos(offset);s.y=r*Math.sin(offset);
        if(++n>170)throw Error('No clear starting position');
      }while(rocksNear(w,s,s.d.radius+.25).length||occupied.some(q=>dist(q,s)<q.d.radius+s.d.radius+.2));
      s.yaw=headingOf(p.x-s.x,p.y-s.y);
      s.alive=c.mode!==(id===1?'shoal':'bastion');
      a.push(s);occupied.push(s);w.ships.push(s);
    }
    return a;
  };
  const B=team('bastion',-1,1),S=team('shoal',1,3);
  const war=c.mode==='war',mute=!!c.quiet;
  const state={w,c,rock,pile,B,S,teams:[B,S],seen:[null,null],both:[...B,...S],
    brains:[war?old('bastion'):bastion({brain:p.ward?'shade':'off'}),
      war?old('shoal'):shoal({pile,hulls:[p],holdFire:mute,noWant:['neither','noS'].includes(c.mode),allowBank:false})],
    initial:0,empty:{...w.briefing,id:-1,alive:false,cloaked:true,cmd:{fire:false},dealt:0},
    current:'none',last:'none',stay:0,losses:[],changes:[],history:[],flags:[],stats:{
      bT:0,sT:0,looseT:0,overlap:0,push:0,pull:0,nearB:0,nearS:0,contactB:0,contactS:0,
      first:'none',at:-1,killsAt:-1,bDeadAt:-1,sDeadAt:-1,swaps:0,attempts:0,rotations:0,
      travel:0,death:-1,harmed:0,sun:0,bShots:0,sShots:0,hShots:0,cross:0,blue:0,unclaimed:0,
      hpAt:-1,dead5:-1,dead10:-1,dead20:-1,hp10:-1,hp20:-1,hp30:-1,covered:0,screened:0,afterHeat:0,postGuns:0,
      harmB:0,harmS:0,harmH:0,dealtB:0,dealtS:0,deathCause:0},
    opts:c};
  state.initial=state.both.filter(o=>o.alive).length;
  return state;
}

function acquire(A,i){
  const {w,c,teams,empty}=A,own=active(teams[i]),h=w.hero;
  if(c.quiet)return empty;
  let old=A.seen[i];
  if(w.tick%5!==0&&old?.alive)return old;
  const them=[...active(teams[1-i]),h].filter(q=>q.alive&&!q.cloaked);
  let best=Infinity,who=empty;
  for(const q of them){
    for(const s of own){
      const d=dist(s,q);
      if(d<70&&clearLine(w,s,q)){
        const price=q===old&&c.swap!=='nearest'?-1:d;
        if(price<best){who=q;best=price;}
      }
    }
  }
  if(old!==who){
    for(const s of own){s.seen.length=0;s.known=null;s.seesFoe=false;}
    A.seen[i]=who;
  }
  return who;
}
function order(A,i,opponent){
  const {w,c,teams,brains}=A,team=active(teams[i]);
  if(!team.length)return;
  const h=w.hero;
  w.hero=opponent;
  try{
    if(i===0||c.mode==='war'){
      for(const s of team){
        s.seesFoe=opponent.alive&&dist(s,opponent)<70&&clearLine(w,s,opponent);
        if(s.seesFoe){
          const {x,y,vx,vy,yaw,yawRate}=opponent;
          s.seen.push({t:w.t,x,y,vx,vy,yaw,yawRate});
        }
      }
    }
    const tow=w.trawl.cable;
    const link=tow&&i===1&&opponent===h?{a:h,b:tow.b,pull:tow.pull}:null;
    if(link)w.tethers.push(link);
    brains[i].act(w,team);
    if(link)w.tethers=w.tethers.filter(q=>q!==link);
    if(c.quiet)for(const s of team)s.cmd.fire=false;
  }finally{w.hero=h;}
}

export function plan(A){
  const {w,c}=A;
  const targets=[acquire(A,0),acquire(A,1)];
  order(A,1,targets[1]);
  w.prize.loose=!c.unavailable&&w.trawl.cable?.b!==w.prize&&(c.freeCable||!w.tethers.some(t=>t.b===w.prize));
  order(A,0,targets[0]);
  if(w.trawl.cable||w.trawl.flight)apply(w,c);
  for(const s of A.both)if(s.stallUntil>w.t){s.cmd.thrust=0;s.cmd.strafe=0;}
  A.prior={t:w.t,n:w.events.length,flight:w.shots,seq:w.shotId,x:w.prize.x,y:w.prize.y,
    B:A.B.map(o=>[o.seen.length,o.seesFoe])};
}
export function ownership(A){
  const {w,rock,pile}=A,p=w.prize;
  if(!p.alive)return 'lost';
  if(light(w,p,[rock])<.1)return 'shade';
  if(dist(p,pile)<=pile.r-.8)return 'pile';
  return 'none';
}
export function settle(A){
  const {w,c,prior:pre,stats:z}=A,p=w.prize;
  A.B.forEach((o,i)=>{o.seen.length=pre.B[i][0];o.seesFoe=pre.B[i][1];});
  for(const shot of pre.flight)if(shot.id>=pre.seq)z[shot.by===w.hero?'hShots':shot.by.side===1?'bShots':'sShots']++;
  if(p.alive){
    p.sun=light(w,p,[A.rock,...active(A.both),...(w.hero.alive?[w.hero]:[])]);
    const dose=Math.max(0,p.sun-.1)*DT*c.flare;
    p.heat+=dose;z.sun+=dose;
    const terrain=light(w,p,[A.rock]);
    z.covered+=(terrain-p.sun)*DT;
    if(z.first!=='none')z.afterHeat+=dose;
    if(terrain>=.1&&p.sun<.1)z.screened+=DT;
    if(p.heat>=1){p.scorchedAt=w.tick;hurt(w,p,1,null);p.heat--;}
  }
  for(let j=pre.n;j<w.events.length;j++){
    const e=w.events[j],q=w.ships[e.id],a=w.ships[e.by];
    if(e.e==='kill'){
      if(q===p){z.death=w.t;z.deathCause=e.by<0?(p.scorchedAt===w.tick?6:5):a.side+1;}
      else if(q!==w.hero)A.losses.push({t:w.t,id:q.id,side:q.side,by:e.by});
    }
    if(e.e==='hit'&&q===p){
      z.harmed+=e.dmg;
      if(a&&a!==p){
        if(a.side===1)z.harmB+=e.dmg;
        if(a.side===3)z.harmS+=e.dmg;
        if(a.side===0)z.harmH+=e.dmg;
        if(z.first!=='none'&&a.gun.dmg===e.dmg)z.postGuns+=e.dmg;
      }
    }
    if(e.e==='hit'&&q===w.hero&&a?.side===1)z.dealtB+=e.dmg;
    if(e.e==='hit'&&q===w.hero&&a?.side===3)z.dealtS+=e.dmg;
    if(e.e==='hit'&&a&&q!==p&&a!==p&&a!==w.hero&&q!==w.hero&&a.side!==q.side)z.cross+=e.dmg;
    if(e.e==='hit'&&a&&q===w.hero)z.blue+=e.dmg;
  }
  c.observeDamage?.(A);
  if(w.tick===250)z.dead5=A.losses.length;
  if(w.tick===500){z.dead10=A.losses.length;z.hp10=Math.max(p.hull,0);}
  if(w.tick===1000){z.dead20=A.losses.length;z.hp20=Math.max(p.hull,0);}
  if(w.tick===1500)z.hp30=Math.max(p.hull,0);
  if(!p.alive){A.current='lost';A.stay=0;return;}
  z.travel+=Math.hypot(p.x-pre.x,p.y-pre.y);
  const side=ownership(A);
  if(A.current!==side){A.current=side;A.stay=0;if(side!=='none')z.attempts++;}
  A.stay+=DT;
  if(side==='none')z.looseT+=DT;
  if(side==='pile')z.sT+=DT;
  if(side==='shade')z.bT+=DT;
  if(side!=='none'&&A.stay>=1-1e-7&&A.last!==side){
    A.changes.push({t:w.t,side,dead:A.losses.length});
    if(A.last!=='none')z.swaps++;
    A.last=side;
    if(z.first==='none'){z.at=w.t;z.first=side;z.killsAt=A.losses.length;
      z.hpAt=p.hull;z.bDeadAt=A.losses.filter(o=>o.side===1).length;z.sDeadAt=z.killsAt-z.bDeadAt;}
  }
  const T=w.tethers.find(t=>t.b===p&&t.a.side===3&&t.pull>0);
  const G=active(A.B).filter(s=>dist(s,p)<=s.d.radius+p.d.radius+.055);
  if(T)z.pull+=DT;
  if(G.length)z.contactB+=DT;
  if(G.some(s=>s.mark?.body===p)){z.push+=DT;if(T)z.overlap+=DT;}
  if(active(A.S).some(s=>dist(s,p)<=s.d.radius+p.d.radius+.055))z.contactS+=DT;
}
export function tick(A,action){
  if(action&&A.w.hero.alive)action(A.w,A.w.hero);
  plan(A);step(A.w);settle(A);
}
export function capture(A){
  const {w}=A,p=w.prize;
  return {t:w.t,owner:A.current,s:w.ships.filter(q=>q.alive).map(q=>[q.id,q.side,q.x,q.y,q.yaw,q.d.radius,q.vx,q.vy,q.cmd.fire?1:0,q.mark?.body===p?1:0]),
    rope:[...w.tethers.map(t=>[t.a.id,t.b.id,t.pull]),...(w.trawl.cable?[[w.hero.id,w.trawl.cable.b.id,w.trawl.cable.pull]]:[])],shot:w.shots.map(b=>[b.x,b.y,b.by.side]),light:p.sun,hp:p.hull};
}
export function report(A){
  const {w,c,stats:z}=A,p=w.prize;
  const status=ownership(A);
  return {seed:w.seed,t:w.t,end:!p.alive?'lost':A.stay>=1?status:'none',last:A.last,...z,
    dead:A.losses.length,bDead:A.losses.filter(o=>o.side===1).length,sDead:A.losses.filter(o=>o.side===3).length,
    x:p.x,y:p.y,v:Math.hypot(p.vx,p.vy),hp:p.hull,start:A.initial,hurt:w.hero.taken,died:+(c.player&&!w.hero.alive)};
}
export function run(seed,c={},save=0,action){
  const A=sector(seed,c),frames=[];
  if(save)frames.push(capture(A));
  for(let i=0;i<Math.round(A.c.seconds/DT);i++){
    tick(A,action);
    if(save&&A.w.tick%save===0)frames.push(capture(A));
    if(!A.w.prize.alive&&A.c.stopOnLoss!==false)break;
  }
  const row=report(A);
  if(!save)return row;
  return {seed,c:A.c,row,rock:A.rock,pile:A.pile,frames,losses:A.losses,changes:A.changes};
}
export {press};

