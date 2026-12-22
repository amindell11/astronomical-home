import {makeShip,dist,rocksNear,rng} from '../../petri/core.mjs';

export function releaseCargo(w,c){
  const rand=rng(w.seed*127+147),y=c.scatter?(rand()-.5)*6:0;
  const s=makeShip(w,w.ships.length,0,'hero','Vanguard','Lasers',c.berth?0:17.1,c.berth?-c.berth:y,0);
  while(rocksNear(w,s,s.d.radius).length||w.ships.some(q=>q.alive&&dist(s,q)<s.d.radius+q.d.radius)){
    if(c.berth)s.y-=.5;else s.x+=.5;
    if(s.x>60||s.y< -65)throw Error('No berth');
  }
  s.start=s.x;s.startY=s.y;s.rim=0;s.vx=c.berth?0:c.scatter?-8-8*rand():-(c.entry??12);
  s.entry=s.vx;s.attachedAt=w.t;
  w.ships.push(s);w.freight=s;
}
export function payload(w,t){
  const s=w.freight;
  if(!s)return;
  const age=w.t-s.attachedAt;
  if(Math.abs(age-1)<1e-6)t.y1=s.y;
  if(Math.abs(age-2)<1e-6)t.y2=s.y;
  if(Math.abs(age-3)<1e-6)t.y3=s.y;
  t.cargoX=s.x;t.cargoY=s.y;t.startX=s.start;t.damageToIt=s.taken;
  if(w.berthMode){
    t.survived=+s.alive;t.carried=Math.hypot(s.x-s.start,s.y-s.startY);
  }
  t.startY=s.startY;t.rim=s.rim;t.entry=s.entry;t.time=s.attachedAt;
}

