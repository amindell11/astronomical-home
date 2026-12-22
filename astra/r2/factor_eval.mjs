import {readFileSync} from 'node:fs';
import {run,gridRun} from './trial.mjs';
const arg=process.argv[2];
const picks=JSON.parse(readFileSync('factor_picks.json','utf8'));
const params={bot:'factor',same:true,death:arg,seconds:60,density:.35,crew:['bastion','shoal','veil'],bits:picks.frozen};
gridRun(arg+'_factor_held',128,415101,params,o=>{
  const [outerOnly,aimNear,retarget,driveHull]=o.bits.split('').map(Number);
  return run({...o,outerOnly,aimNear,retarget,driveHull});
});
