import fs from 'node:fs';

export function batch(simulate,summary){
  const [name,start,n,raw,extra='{}']=process.argv.slice(2);
  const plan=JSON.parse(raw),common=JSON.parse(extra),base=+start,count=+n;
  if(base<431001||base+count>440000||!count)throw Error('Range');
  fs.writeFileSync(name+'.json',JSON.stringify({base,count,plan,common},null,2)+'\n',{flag:'wx'});
  const file=fs.openSync(name+'.csv','wx');let head;
  for(const [variant,c] of Object.entries(plan)){
    const rows=[];
    for(let i=0;i<count;i++){
      const r={variant,...simulate(base+i,{...common,...c})},keys=Object.keys(r).join(',');
      if(!head){fs.writeSync(file,keys+'\n');head=keys;}
      if(keys!==head)throw Error('Fields');
      fs.writeSync(file,Object.values(r).map(v=>typeof v==='number'?+v.toFixed(6):v??'').join(',')+'\n');rows.push(r);
    }
    const avg=k=>+(rows.reduce((s,v)=>s+(v[k]??0),0)/count).toFixed(3);
    console.log(variant,...summary.map(k=>k+'='+avg(k)));
  }
  fs.closeSync(file);
}
