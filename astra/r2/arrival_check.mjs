import {step,foes,clearLine,dist} from '../../petri/core.mjs';
import {reinforce} from '../../petri/more.mjs';
import {player} from './pilots.mjs';
import {defaults,common,create,plan,settle} from './game.mjs';
import {writeFileSync} from 'node:fs';
const rows=[];
for(const seed of [418008,418140,418150,418160,418187,418203]){
  const opts={...defaults,...common,crew:'veil',seed,bot:seed===418008?'circle':'long'};
  const w=create(opts),more=reinforce(w,'bastion'),hero=player(opts),spawns={};
  const hits=[];
  for(let i=0;i<3000;i++){
    const n=w.ships.length;
    more();
    for(let j=n;j<w.ships.length;j++){
      const s=w.ships[j];s.crew='veil';if(!clearLine(w,s,w.hero))s.known=null;
      spawns[j]={tick:i,range:dist(s,w.cargo)};
    }
    hero(w);
    const before=plan(w,opts);
    step(w);
    const verdict=settle(w,before,opts);
    for(const id of w.rimTouches)if(id>1)hits.push({tick:i,id,spawn:spawns[id]});
    if(verdict)break;
  }
  rows.push({seed,hits});
}
writeFileSync('arrival_check.json',JSON.stringify(rows,null,2));console.log(rows.map(r=>[r.seed,r.hits[0]?.id,r.hits[0]?.tick,r.hits[0]?.spawn]));

