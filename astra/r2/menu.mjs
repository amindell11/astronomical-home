import {createWorld,step,foes,over,dist} from '../../petri/core.mjs';
import make,{variants} from '../brains/prize.mjs';
import {player} from './pilots.mjs';
import {writeFileSync} from 'node:fs';
import {defaults,common} from './game.mjs';
const g=new Proxy({canvas:{width:800,height:620}},{get:(a,k)=>a[k]??(()=>{})});
const viewport={X:x=>400+10*x,Y:y=>300-10*y,s:10};
const reports=[];
const first=Number(process.argv[2]??410801);
for(const v of variants){
  const variants=[];
  for(const death of ['vanish','links']){
    for(const style of ['watch','brush','lean','kill']){
      for(let i=0;i<3;i++){
        const seed=first+i,w=createWorld({seed,team:v.team,density:.35}),opts={...v,death,seed};
        const control=make(v.arg,opts);
        control.init(w);
        const user=player({...defaults,...common,bot:style,seed});
        while(!over(w)&&w.t<60){
          user(w);control.act(w,foes(w));step(w);
          if(w.tick%12===0){control.scene(g,w,viewport);control.draw(g,w,viewport);}
          if(!w.ships.every(s=>Number.isFinite(s.x+s.y+s.vx+s.vy+s.yaw)))throw Error('bad state');
        }
        const row={crew:v.arg,seed,death,style,t:w.t,result:w.verdict??(w.hero.alive?'timeout':'death')};
        reports.push(row);variants.push(row.result);
      }
    }
  }
  console.log(v.arg,variants.length,new Set(variants));
}
writeFileSync('menu_'+first+'.json',JSON.stringify(reports));

