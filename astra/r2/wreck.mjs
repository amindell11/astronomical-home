import {tether,dist} from '../../petri/core.mjs';

export function retire(w,cfg,snap){
  for(const s of w.ships){
    if(!s.crew||s.alive||s.retired)continue;
    s.retired=true;
    const effect=cfg.death==='links'?({bastion:'stick',shoal:'line',veil:'magnet'})[s.crew]:cfg.death;
    const shell=50000;
    const r={...s,id:w.ships.length,side:2,rank:'salvage',crew:null,origin:s.crew,effect,
      alive:true,hull:shell,shield:0,d:{...s.d,hull:shell,shield:0,regenRate:0},seen:[],known:null,
      cmd:{thrust:0,strafe:0,yaw:0,fire:false},welded:false,
      gun:{...s.gun,charging:0},sourceId:s.id};
    w.ships.push(r);w.wrecks.push(r);
    if(effect==='line'&&w.tethers.includes(s.line)){
      s.line.a=r;s.line.reel=0;
      w.summary.inherit++;
    }
    if(effect==='magnet'){
      r.magnetic=true;
      if(dist(s,w.cargo)<cfg.field)w.summary.loaded++;
    }
    w.events.push({t:w.t,e:'drift',id:r.id,source:s.id,kind:effect});
  }
  for(const r of w.wrecks){
    if(r.effect!=='stick'||r.welded)continue;
    const L=w.collar.reach+r.d.radius;
    if(dist(r,w.cargo)>L+.025)continue;
    r.welded=true;
    r.line=tether(w,r,w.cargo,{len:L,min:L,reel:0,stiffness:50000,damping:8900,maxForce:50000,snap:Infinity,seconds:1e4});
    w.summary.latched++;
  }
}

