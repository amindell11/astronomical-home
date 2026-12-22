import fs from 'node:fs';
export function open(name,base,count,arms,config={}){
  if(!Number.isInteger(count)||count<1||!Number.isInteger(base)||base<440001||base+count>450000)throw Error('Seed range');
  fs.writeFileSync(name+'.json',JSON.stringify({base,count,arms,config},null,2)+'\n',{flag:'wx'});
  const file=fs.openSync(name+'.csv','wx');
  let header;
  return {
    append(row){
      const keys=Object.keys(row).join(',');
      if(!header){fs.writeSync(file,keys+'\n');header=keys;}
      if(header!==keys)throw Error('Different columns');
      fs.writeSync(file,Object.values(row).map(v=>{
        if(typeof v==='number'&&!Number.isFinite(v))throw Error('Non-finite field');
        return typeof v==='number'?+v.toFixed(6):v??'';
      }).join(',')+'\n');
    },
    close(){fs.closeSync(file);}
  };
}
