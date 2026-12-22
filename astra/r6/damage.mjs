export const causes=['Gun','Rock','Wreck','Hull'];
export function cause(w,e){
  if(e.by<0)return 'Rock';
  const a=w.ships[e.by];
  if(a.fixture||a.rank==='salvage')return 'Wreck';
  return e.dmg===a.gun.dmg?'Gun':'Hull';
}
export function costs(names){
  return Object.fromEntries(names.flatMap(n=>causes.flatMap(k=>[[n+k+'Dead',0],[n+k+'Hits',0],[n+k+'Harm',0]])));
}
export function countDamage(w,j,z,side){
  const e=w.events[j];
  if(e.e!=='hit')return;
  const s=w.ships[e.id],name=side[s.side];
  if(!name||s.fixture||s.rank==='salvage')return;
  const k=cause(w,e),p=name+k;
  z[p+'Hits']++;z[p+'Harm']+=e.dmg;
  if(w.events[j+1]?.e==='kill'){
    if(w.events[j+1].id!==e.id)throw Error('Unmatched kill');
    z[p+'Dead']++;
  }
}
export function verify(z,name,count){
  const recorded=causes.reduce((v,q)=>v+z[name+q+'Dead'],0);
  if(recorded!==count)throw Error(name+' losses '+recorded+' / '+count);
}
export function physics(w,kind){
  if(!['old','game','rock'].includes(kind))throw Error('Unknown rules '+kind);
  w.bump=kind==='old'?undefined:'game';
  w.heals=kind==='old'?true:'all';
  w.wrecks=kind==='rock'?'rock':'soft';
}
