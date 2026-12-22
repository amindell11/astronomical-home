export const shapes={
  box: [7.6,3.2,15.2,3.2],
  taper:[8.1,3.6,15.6,1.65],
  flare:[8.0,2.7,14.9,4.9],
  thin:[7.6,2.45,15.5,2.45],
  wide:[7.9,4.25,15,4.25]
};

const rails={
  fork:[8.1,12.4,15.4,3.75,2.4],
  open:[8.1,12.15,15.3,4,3.15],
  narrow:[8.2,12.5,15.45,3.3,1.8],
  stub:[8.5,13.0,15.4,3.8,2.2]
};
export function profile(name){
  if(rails[name]){
    const [a,x,X,b,t]=rails[name];
    const box=(u,v,p,q)=>polygon([[u,p],[v,p],[v,q],[u,q]]);
    const parts=[box(a,x,-b,b),box(x,X,t,b),box(x,X,-b,-t)];
    const sum=f=>parts.reduce((s,p)=>s+p.area*f(p),0);
    const mass=sum(()=>1);
    return {parts,mean:sum(p=>p.mean)/mass,inertia:sum(p=>p.inertia)/mass,
      far:Math.hypot(X,b),shade:w=>parts[0].shade(w)};
  }
  const [x,b,X,B]=shapes[name];
  return polygon([[x,-b],[X,-B],[X,B],[x,b]]);
}
function polygon(v){
  let S=0,M=0,I=0;
  const edges=[];
  for(let j=0;j<v.length;j++){
    const [a,u]=v[j],[h,t]=v[(j+1)%v.length],area=a*t-u*h;
    S+=area;M+=area*(a+h);
    I+=area*(a*a+a*h+h*h+u*u+u*t+t*t);
    const dx=h-a,dy=t-u,L=Math.hypot(dx,dy);
    edges.push({x:a,y:u,dx,dy,L,nx:dy/L,ny:-dx/L});
  }
  return {v,edges,area:S/2,mean:M/(3*S),inertia:I/(6*S),far:Math.max(...v.map(([x,y])=>Math.hypot(x,y))),shade(w){
    return Math.max(...v.map(([x,y])=>Math.atan2(y,x)-Math.asin(w/Math.hypot(x,y))));
  }};
}

export function build(shape,cs,sn){
  if(shape.parts){
    const parts=shape.parts.map(p=>build(p,cs,sn));
    return {parts,cs,sn,edges:parts[0].edges};
  }
  const v=shape.v.map(([x,y])=>[x*cs-y*sn,x*sn+y*cs]);
  const edges=shape.edges.map(e=>({x:e.x*cs-e.y*sn,y:e.x*sn+e.y*cs,
    dx:e.dx*cs-e.dy*sn,dy:e.dx*sn+e.dy*cs,L:e.L,nx:e.nx*cs-e.ny*sn,ny:e.nx*sn+e.ny*cs}));
  return {v,edges,cs,sn};
}

export function clip(poly,x,y,X,Y){
  if(poly.parts){
    let t=Infinity;
    for(const p of poly.parts)t=Math.min(t,clip(p,x,y,X,Y));
    return t;
  }
  let enter=0,exit=1;
  for(const e of poly.edges){
    const d=(x-e.x)*e.nx+(y-e.y)*e.ny,d2=(X-e.x)*e.nx+(Y-e.y)*e.ny;
    if(d>0&&d2>0)return Infinity;
    if(d<=0&&d2<=0)continue;
    const t=d/(d-d2);
    if(d>0)enter=Math.max(enter,t);else exit=Math.min(exit,t);
    if(enter>exit)return Infinity;
  }
  return enter;
}

// Map the end of the swept shot back into the start frame of the rotating plate.
export function sweep(p,q,x,y,X,Y){
  const c=p.cs*q.cs+p.sn*q.sn,s=p.sn*q.cs-p.cs*q.sn;
  return clip(p,x,y,c*X-s*Y,s*X+c*Y);
}

export function surface(s,poly){
  if(poly.parts){
    let q;
    for(const p of poly.parts){
      const t=surface(s,p);
      if(t&&(!q||q.depth<t.depth))q=t;
    }
    return q;
  }
  let D=Infinity,best=-Infinity,rx,ry,outward;
  const r=s.d.radius;
  for(const e of poly.edges){
    const x=s.x-e.x,y=s.y-e.y,gap=x*e.nx+y*e.ny;
    if(gap>=r)return;
    if(gap>best){best=gap;outward=e;}
    const t=Math.min(1,Math.max(0,(x*e.dx+y*e.dy)/(e.L*e.L)));
    const dx=x-t*e.dx,dy=y-t*e.dy,L2=dx*dx+dy*dy;
    if(L2<D){D=L2;rx=dx;ry=dy;}
  }
  if(best<=0)return {nx:outward.nx,ny:outward.ny,depth:r-best};
  if(D>=r*r)return;
  const L=Math.sqrt(D);
  return {nx:rx/L,ny:ry/L,depth:r-L};
}

