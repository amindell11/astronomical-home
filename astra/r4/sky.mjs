const clamp01=x=>Math.max(0,Math.min(1,x));
export function sunlight(rows,x0,y0,z,W,H,time,skin=.45,fade=false){
  const n=W*H;
  const channels=new Float32Array(3*n).fill(1);
  const interior=new Uint8Array(n);
  for(const b of rows){
    const r=b.r*z,cx=(b.x-x0)*z,cy=(y0-b.y)*z;
    const top=Math.max(0,Math.floor(cy-r)),bottom=Math.min(H,Math.ceil(cy+r));
    const edge=Math.max(0,Math.floor(cx-r)),far=Math.min(W,Math.ceil(cx+r));
    for(let y=top;y<bottom;y++)for(let x=edge;x<far;x++)if((x+.5-cx)**2+(y+.5-cy)**2<r*r)interior[y*W+x]=1;
    if(b.transparent)continue;
    for(let k=0;k<3;k++){
      const a=(k-1)*.055;
      const end=Math.min(H,Math.ceil(cy+26*z));
      for(let y=Math.max(0,Math.floor(cy));y<end;y++){
        const u=cx-a*(y+.5-cy),off=k*n+y*W;
        for(let x=Math.max(0,Math.floor(u-r-1));x<Math.min(W,u+r+1);x++){
          const h=(x+.5-u)**2/(1+a*a);
          if(h<r*r)channels[off+x]*=Math.exp(-2*skin*Math.sqrt(r*r-h)/z);
        }
      }
    }
  }
  const px=new Uint8ClampedArray(4*n);
  for(let x=0;x<W;x++){
    const wx=x0+(x+.5)/z;
    const lane=.86+.07*Math.sin(wx*4.8)+.05*Math.sin(wx*9.05)+.04*Math.cos(wx*1.3);
    const glint=(Math.cos(wx*8.3)>.982);
    for(let y=0;y<H;y++){
      const j=y*W+x;
      if(interior[j])continue;
      const wy=y0-(y+.5)/z;
      const t=(channels[j]+channels[n+j]+channels[n*2+j])/3;
      const glow=clamp01(t*2.05-.14),cold=1-clamp01(t*4.3);
      const spark=glint?Math.max(0,Math.sin(wy*.75+time*6+wx*141.2))**9:0;
      const al=fade?clamp01((30-Math.abs(wx))/7)*clamp01((24-Math.abs(wy))/5):1;
      px[4*j]=28+glow*166+38*t+35*spark;
      px[4*j+1]=96+glow*27+24*t+30*spark;
      px[4*j+2]=124-72*glow+9*t+18*spark;
      px[4*j+3]=(cold*47+glow*49+38*t+14+spark*(50*t+10))*al*lane;
    }
  }
  return px;
}

export function cast(rows){
  return rows.map(o=>({x:o.x,y:o.y,r:o.r??o.d.radius,kind:o.rank??'rock',a:o.yaw??0,id:o.id??-1}));
}

export function sky(g,w,X,Y,s,rows){
  const size=3,W=180,H=144;
  if(!w.glare){
    const layer=g.canvas.ownerDocument.createElement('canvas');layer.width=W;layer.height=H;
    const ctx=layer.getContext('2d');
    w.glare={layer,ctx,data:ctx.createImageData(W,H),time:-1};
  }
  const r=w.glare;
  if(w.tick-r.time>=3||r.time<0){
    r.data.data.set(sunlight(rows,-30,24,size,W,H,w.t,w.config.skin,true));
    r.ctx.putImageData(r.data,0,0);r.time=w.tick;
  }
  g.drawImage(r.layer,X(-30),Y(24),60*s,48*s);
}

