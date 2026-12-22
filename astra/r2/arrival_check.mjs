import {step,foes,clearLine,dist,headingOf,rocksNear} from '../../petri/core.mjs';
import {reinforce} from '../../petri/more.mjs';
import {player} from './pilots.mjs';
import {defaults,common,create,plan,settle} from './game.mjs';
import {writeFileSync} from 'node:fs';
const rows=[];
for(const clearBirth of [false,true])for(const seed of [418008,418140,418150,418160,418187,418203,419006,419020]){
  const opts={...defaults,...common,crew:'veil',seed,bot:seed>=419001?'factor':seed===418008?'circle':'long',driveHull:false,factorPace:8};
  const w=create(opts),more=reinforce(w,'bastion'),hero=player(opts),spawns={};
  const hits=[];
  for(let i=0;i<(seed>=419001?4500:3000);i++){
    const n=w.ships.length;
    more();
    for(let j=n;j<w.ships.length;j++){
      const s=w.ships[j];s.crew='veil';
      if(clearBirth&&dist(s,w.cargo)<w.collar.reach+s.d.radius+.5) {
        const a=Math.atan2(s.y-w.hero.y,s.x-w.hero.x);
        for(let k=1;k<42;k++){
          const q=a+Math.ceil(k/2)*(k%2?1:-1)*8/55;
          const p={x:w.hero.x+55*Math.cos(q),y:w.hero.y+55*Math.sin(q)};
          if(dist(p,w.cargo)<w.collar.reach+s.d.radius+.5||rocksNear(w,p,s.d.radius+.5).length||
            w.ships.some(t=>t!==s&&t.alive&&dist(p,t)<t.d.radius+s.d.radius+.5))continue;
          Object.assign(s,p);s.yaw=headingOf(w.hero.x-s.x,w.hero.y-s.y);break;
        }
      }
      if(!clearLine(w,s,w.hero))s.known=null;
      spawns[j]={tick:i,range:dist(s,w.cargo)};
    }
    hero(w);
    const before=plan(w,opts);
    step(w);
    const verdict=settle(w,before,opts);
    for(const id of w.rimTouches)if(id>1)hits.push({tick:i,id,spawn:spawns[id]});
    if(verdict)break;
  }
  rows.push({seed,clearBirth,hits});
}
writeFileSync('arrival_check.json',JSON.stringify(rows,null,2));console.log(rows.map(r=>[r.seed,r.hits[0]?.id,r.hits[0]?.tick,r.hits[0]?.spawn]));

