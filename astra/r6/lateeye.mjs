import fs from 'node:fs';
import {gzipSync} from 'node:zlib';
import {pathToFileURL} from 'node:url';
import {DT,dist,clearLine} from '../../petri/core.mjs';
import {settings} from '../r4/shared.mjs';
import {job} from './job.mjs';
import {open} from './writers.mjs';

function pose(s){return [s.x,s.y,s.vx,s.vy,s.yaw,s.yawRate];}
export function trial(seed,c){
  const frames=[],hits=[],shots=[],arrival=[];
  const z={friendlyHits:0,friendlyDamage:0,friendlyDeath:0,stopped:0,playerGuard:0,playerRock:0,
    liveClarity:0,spot:0,possible:0,sight:0,ready:0,guardShots:0,through:0};
  function onImpact(w,b,t){
    const k=Math.round((b.by.gun.range/b.by.gun.speed-b.left)/DT);
    const a={impact:w.tick+1,launch:w.tick+2-k,
      start:[b.x-(k-1)*DT*b.vx,b.y-(k-1)*DT*b.vy],
      end:[b.x+t*DT*b.vx,b.y+t*DT*b.vy],v:[b.vx,b.vy],by:b.by.id};
    if(b.by===w.hero)hits.push(a);else{z.stopped++;arrival.push(a);}
  }
  function watch(A,g,sky){
    const {w,B}=A,h=w.hero;
    if(!w.tick){
      if(w.friends!=='game'||w.heals!=='all'||w.wrecks!=='soft'||w.bump!=='game'||h.gun.dmg!==24)throw Error('Switches');
      g.onImpact=onImpact;
    }
    const guards=B.map(s=>{
      if(!s.alive)return null;
      const p=sky.contacts(s).find(v=>v.id===0),q=s.mark;
      const turn=(w.tick+s.id*2)%settings.step===0;
      if(g.body.alive&&h.y<g.y){
        z.possible+=DT;
        if(clearLine(w,s,h)&&dist(s,h)<70)z.liveClarity+=DT;
        if(s.seesFoe)z.sight+=DT;
        if(p?.visible)z.spot+=DT;
        if(s.cmd.fire)z.ready+=DT;
      }
      return [...pose(s),+turn,+s.seesFoe,+!!p?.visible,
        p?.sample.y??null,p?.y??null,+!!s.gunSources?.includes(0),q?.x??null,q?.y??null,q?.body?.id??null,
        +s.cmd.fire,s.threat??0,s.hull+s.shield];
    });
    frames.push({h:pose(h),p:pose(w.prize),g:guards,health:g.body.hull,trigger:+h.cmd.fire});
    if(seed===446201)shots.push(w.shots.map(s=>[s.x,s.y,s.by.id]));
  }
  function finish(A,g){
    const {w,B}=A;
    frames.push({h:pose(w.hero),p:pose(w.prize),g:B.map(q=>q.alive?pose(q):null),health:g.body.hull});
    if(seed===446201)shots.push([]);
    for(let j=0;j<w.events.length;j++){
      const e=w.events[j],s=w.ships[e.id],a=w.ships[e.by];
      if(e.e!=='hit')continue;
      if(s===g.body&&a!==w.hero)throw Error('Friendly damage to pylon');
      if(s===w.hero&&a?.side===1)z.playerGuard++;
      if(s===w.hero&&!a)z.playerRock++;
      if(s.side===1&&a?.side===1){
        z.friendlyHits++;z.friendlyDamage+=e.dmg;
        if(w.events[j+1]?.e==='kill')z.friendlyDeath++;
      }
    }
    z.guardShots=w.shotId;
    if(g.friendly!==z.stopped)throw Error('Different numbers of stops');
  }
  const old=job(seed,{...c,pylon:true,lifetime:false,cap:90,rockSight:true,friends:'game',watch,finish});
  z.guardShots-=old.shots;
  if(hits.length!==old.hits||old.bGunDead!==z.friendlyDeath+old.guardKills)throw Error('Death or hit count');
  for(const a of hits)if(frames[a.launch].h[1]<-4.5)z.through++;
  const info={...old,...z};
  return {frames,hits,shots,arrival,info,ships:[2,3,4,5]};
}

if(process.argv[1]&&import.meta.url===pathToFileURL(process.argv[1]).href){
  const m=JSON.parse(fs.readFileSync('pylon.json'));
  const arms=Object.fromEntries(Object.entries(m.arms).filter(([k])=>k.endsWith('_old_straight')||k.endsWith('_old_around')));
  const [name='finalPylon']=process.argv.slice(2);
  const file=open(name,m.base,m.count,arms,{pylon:true,friends:'game',rockSight:true,bump:'game',heals:'all',cap:90});
  const tape=fs.openSync(name+'-frames.jsonl.gz','wx');
  for(let i=0;i<m.count;i++){
    for(const [variant,c]of Object.entries(arms)){
      const seed=m.base+i,r=trial(seed,c);
      file.append({variant,...r.info});
      fs.writeSync(tape,gzipSync(JSON.stringify({variant,seed,...r})+'\n',{level:2}));
    }
    if(i%8===7)console.log(m.base+i);
  }
  fs.closeSync(tape);file.close();
}
