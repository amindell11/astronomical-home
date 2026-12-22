import {clamp,dist,wrap,headingOf,clearLine} from '../../petri/core.mjs';

export const radius=o=>o.r??o.d.radius;
const unit=(x,y)=>{const L=Math.hypot(x,y)||1;return [x/L,y/L];};

export function targets(w,c){
  const rows=w.hatches.map(p=>({...p,weight:1}));
  for(const b of w.ships)if(b.ward&&b.alive){
    const r=b.d.radius;
    for(const i of [-1,0,1])rows.push({x:b.x+i*r*.65,y:b.y,weight:(c.area?Math.PI*r*r:2*r)/3,body:b,r:0});
  }
  return rows;
}

export function rays(w,c,p){
  const rows=targets(w,c),lines=[];
  let threat=0;
  for(const z of rows){
    if(c.sun>0)lines.push({x:z.x,y:z.y,nx:0,ny:1,L:26,weight:c.sun*z.weight,source:'sun',body:z.body,blur:c.blur,slope:c.cloud,skin:c.skin});
    if(p&&p.age<3&&c.gunWeight>0){
      const x=p.x-z.x,y=p.y-z.y,L=Math.hypot(x,y)||1e-9;
      const error=Math.abs(wrap(headingOf(-x,-y)-p.yaw));
      const can=Math.max(0,1-p.age/3)*clamp((60-L)/15,0,1)*Math.exp(-.5*(error/(c.focus??1))**2);
      if(can<.002)continue;
      threat=Math.max(threat,can);
      lines.push({x:z.x,y:z.y,nx:x/L,ny:y/L,L,weight:c.gunWeight*z.weight*can,
        source:'gun',body:z.body,blur:.42,slope:c.spread});
    }
  }
  return {lines,threat};
}

// Linear penumbra. The edge of a known occluder is uncertain by its angular blur times distance.
export function blocked(l,b,x=b.x,y=b.y,r=radius(b),dx=0,dy=0){
  const vx=x-l.x-dx,vy=y-l.y-dy,u=vx*l.nx+vy*l.ny;
  if(u<0||u>l.L)return 0;
  const d=Math.abs(vx*l.ny-vy*l.nx);
  if(l.skin){
    const a=d+l.slope*u*.25;
    return a>=r?0:1-Math.exp(-2*l.skin*Math.sqrt(r*r-a*a));
  }
  const g=l.blur+l.slope*u;
  return clamp(.5+(r-d)/(2*g),0,1)*clamp(u/(r+.25),0,1);
}
export function add(a,b,l){return l.skin?1-(1-a)*(1-b):Math.max(a,b);}
export function flux(w,c,blocks,source=null){
  const {lines}=rays(w,c,source);
  const out={deck:0,sun:0,gun:0,tow:0,captain:0,hard:0,live:0,dead:0,open:0,behind:0,n:0};
  for(const l of lines){
    let max=0,top=null;
    for(const q of blocks)if(q!==l.body){
      const cover=blocked(l,q);
      if(cover>max)top=q;
      max=add(max,cover,l);
    }
    if(l.body){
      if(l.source==='sun'){
        if(l.body===w.boat)out.tow+=(1-max)/3;
        if(l.body===w.captain)out.captain+=(1-max)/3;
      }
    }else if(l.source==='sun'){
      out.sun+=max/w.hatches.length;out.deck++;
      if(!top)out.open++;else if(!top.d||top===w.slab)out.hard++;
      else if(top.side===2)out.dead++;else out.live++;
    }else{
      out.gun+=l.weight*max;out.n+=l.weight;
      if(top?.side===1)out.behind+=l.weight*max;
    }
  }
  return out;
}

export function light(w,p,blocks){
  let covered=0;
  for(const q of [-1,0,1])for(const a of [-.055,0,.055]){
    const x=p.x+q*p.d.radius*.65;
    let open=1;
    for(const b of blocks)if(b!==p&&b.y>p.y&&b.y-p.y<26){
      const r=radius(b),h=Math.abs(b.x-x-a*(b.y-p.y))/Math.sqrt(1+a*a);
      if(h>=r)continue;
      if(!w.config.skin){open=0;break;}
      open*=Math.exp(-2*w.config.skin*Math.sqrt(r*r-h*h));
    }
    covered+=1-open;
  }
  return 1-covered/9;
}

