// The rocks are the two terminals of a passive network.
const length = (dx,dy) => Math.sqrt(dx*dx + dy*dy);
export function bottleneck(posts, ships, radius) {
  const P = [...posts, ...ships], n = P.length;
  const b = new Float64Array(n).fill(Infinity), done = new Uint8Array(n);
  b[0] = -Infinity;
  while (!done[1]) {
    let i = -1;
    for (let j=0;j<n;j++) if (!done[j] && (i<0 || b[j]<b[i])) i=j;
    done[i] = 1;
    for (let j=0;j<n;j++) if (!done[j]) {
      const a=P[i], c=P[j];
      const g=length(a.x-c.x,a.y-c.y)-(a.r??a.d.radius)-(c.r??c.d.radius)-2*radius;
      b[j]=Math.min(b[j],Math.max(b[i],g));
    }
  }
  return b[1];
}

export function bridgeField(others, ownR, heroR, scale, mode='network') {
  const n=others.length+1, N=n-1;
  const base=new Float64Array(n*n), A=new Float64Array(n*n);
  const tails=new Float64Array(N), heads=new Float64Array(N);
  for(let i=0;i<N;i++) {
    for(let j=i+1;j<N;j++){
      if((mode==='ships'||mode==='pathShips') && i===0 && j===1) continue;
      const a=others[i], b=others[j];
      const g=length(a.x-b.x,a.y-b.y)-a.r-b.r-2*heroR;
      base[i*n+j]=base[j*n+i]=Math.exp(-g/scale);
    }
  }
  if (mode==='path'||mode==='pathShips') {
    for(const [idx,cost] of [[0,heads],[1,tails]]){
      const done=new Uint8Array(N);
      cost.fill(Infinity); cost[idx]=0;
      for(let v=0;v<N;v++) {
        let l=-1;
        for(let i=0;i<N;i++) if(!done[i]&&(l<0||cost[i]<cost[l])) l=i;
        done[l]=1;
        for(let i=0;i<N;i++) if(!done[i]) cost[i]=Math.min(cost[i],cost[l]+1/base[l*n+i]);
      }
    }
    return (q)=>{
      let l=Infinity,r=Infinity;
      for(let i=0;i<N;i++) {
        const a=others[i], e=Math.exp((length(a.x-q.x,a.y-q.y)-a.r-ownR-2*heroR)/scale);
        l=Math.min(l,heads[i]+e);r=Math.min(r,tails[i]+e);
      }
      return scale*Math.log(Math.min(heads[1],l+r));
    };
  }
  return (q)=>{
    A.set(base);
    for(let i=0;i<N;i++) {
      const a=others[i],g=length(a.x-q.x,a.y-q.y)-a.r-ownR-2*heroR;
      A[i*n+N]=Math.exp(-g/scale);
    }
    // Star-mesh elimination preserves conductance between the two surviving terminals.
    for(let k=N;k>1;k--) {
      let d=0;
      for(let i=0;i<k;i++) d+=A[i*n+k];
      if(d===0) continue;
      for(let i=0;i<k-1;i++) {
        const f=A[i*n+k]/d;
        for(let j=i+1;j<k;j++) A[i*n+j]+=f*A[j*n+k];
      }
    }
    return -scale*Math.log(A[1]);
  };
}

