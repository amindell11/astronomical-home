import fs from 'node:fs';
import {trial} from './lateeye.mjs';
import {open} from './writers.mjs';

const [name,b,n,short='all',branch='base,reach,opposite']=process.argv.slice(2);
const base=+b,count=+n;
const methods=branch.split(','),hand=short==='all'?['typical','best10']:[short];
const original=JSON.parse(fs.readFileSync('finalPylon.json'));
const arms={};
for(const h of hand)for(const job of ['straight','around'])for(const method of methods){
  const c=original.arms[h+'_old_'+job];
  arms[h+'_'+job+'_'+method]={...c,reach:method==='base'?false:method};
}
const file=open(name,base,count,arms,original.config);
for(let i=0;i<count;i++){
  const status=[];
  for(const [variant,c]of Object.entries(arms)){
    const a=trial(base+i,c);
    const z={decisions:0,front:0,rear:0,push:0,pushRear:0,empty:0,atBack:0,behindAtTurn:null,
      maxRear:0,firstBody:null,firstApproach:null,raysSeen:0,nearN:0,farN:0,nearGap:0,farGap:0};
    for(let k=0;k<a.frames.length-1;k++){
      const q=a.frames[k];if(!q.health)break;
      const live=q.g.filter(Boolean);
      const behind=live.filter(s=>s[1]<-4.5).length;
      if(q.h[1]<-4.5&&z.behindAtTurn==null)z.behindAtTurn=behind;
      if(behind&&z.firstBody===null)z.firstBody=k*.02;
      z.atBack+=behind*.02;z.maxRear=Math.max(z.maxRear,behind);
      if(live.length){
        const angles=live.map(s=>Math.atan2(s[1]+4.5,s[0])).sort((a,b)=>a-b);
        const gap=Math.max(...angles.map((u,i)=>(angles[i+1]??angles[0]+2*Math.PI)-u))*180/Math.PI;
        if(Math.hypot(q.h[0],q.h[1]+4.5)<=18){z.nearGap+=gap;z.nearN++;}
        else{z.farGap+=gap;z.farN++;}
      }
      for(const s of live){
        if(!s[6])continue;
        z.decisions++;if(s[11])z.raysSeen++;
        if(s[12]==null)z.empty++;
        else if(s[14]!=null){z.push++;z.pushRear+=+(s[13]<-4.5);}
        else if(s[13]<-4.5){z.rear++;z.firstApproach??=k*.02;}
        else z.front++;
      }
    }
    if(z.decisions!==z.front+z.rear+z.push+z.empty)throw Error('Decision count');
    file.append({variant,...a.info,...z});
    status.push(a.info.out);
  }
  console.log(base+i,status.join(''));
}
file.close();
