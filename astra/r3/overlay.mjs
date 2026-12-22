import {mouth} from './port.mjs';

const gold='#FFE174',sky='#75D6FF',iron='#B1C4CC',amber='#FF995B';
export function scene(g,w,{X,Y,s}){
  if(!w.drum)return;
  const d=w.drum,u=mouth(w),W=g.canvas.width,H=g.canvas.height;
  const cx=X(0),cy=Y(0),arm=d.R*s;
  function line(x,y,u,v,color,width){
    g.beginPath();g.moveTo(x,y);g.lineTo(u,v);g.strokeStyle=color;g.lineWidth=width;g.stroke();
  }
  function ring(x,y,r,color,width,fill){
    g.beginPath();g.arc(x,y,r,0,Math.PI*2);
    if(fill){g.fillStyle=fill;g.fill();}
    if(width){g.strokeStyle=color;g.lineWidth=width;g.stroke();}
  }
  function path(v,color,fill){
    g.beginPath();
    for(const [x,y] of v)g.lineTo(X(x),Y(y));
    g.closePath();g.fillStyle=fill;g.fill();g.strokeStyle=color;g.lineWidth=1.6;g.stroke();
  }
  g.save();g.lineJoin='round';g.lineCap='round';
  const q=w.config.phi,cos=Math.cos(q),sin=Math.sin(q);
  const aligned=Math.abs(Math.atan2(Math.sin(4*(d.a-q)),Math.cos(4*(d.a-q)))/4)<(d.limit??Math.asin((d.r-1.2)/d.R));
  if(w.config.law==='any'&&!w.config.mix){
    const tone=aligned?'#65E7BF':'#FF7362';
    g.setLineDash([s*.6,s*.5]);
    for(const i of [-1,1])line(X(1.4*cos-i*sin*1.2),Y(1.4*sin+i*cos*1.2),X(20*cos-i*sin*1.2),Y(20*sin+i*cos*1.2),tone+'88',1.45);
    g.setLineDash([]);
    line(X(19*cos-1.2*sin),Y(19*sin+1.2*cos),X(19*cos+1.2*sin),Y(19*sin-1.2*cos),tone,2);
  }
  ring(cx,cy,arm*.59,'#647D935C',1.7);
  for(const p of d.p){
    const x=X(p.x),y=Y(p.y);
    line(cx,cy,x,y,'#6D89A05C',s*.9);
    line(cx,cy,x,y,'#1D2A39AB',s*.55);
    if(p.v||p.parts){
      for(const part of p.parts??[p])path(part.v,iron,'#344B61');
    }else{
      ring(x,y,p.r*s,iron,2,'#344B61');ring(x,y,p.r*s*.81,'#587184',1.5,'#2D4154');
    }
    ring(x,y,s*1.08,'#7290A8',1.3,'#142536');
    line(x,y,x+(x-cx)*.19,y+(y-cy)*.19,'#849BAE',1.8);
  }
  if(w.config.mix)for(const p of w.ships)if(p.alive&&p.badge){
    ring(X(p.x),Y(p.y),1.44*p.d.radius*s,p.badge==='power'?'#FF8DDE':'#67EAC6',2.55);
  }
  const P=(i,j)=>[X(i*u.x-j*u.y),Y(i*u.y+j*u.x)];
  for(const j of [-1,1]){
    line(...P(2.4,1.8*j),...P(10.3,1.8*j),'#171F29',4.2);
    line(...P(2.4,1.8*j),...P(10.3,1.8*j),gold,1.75);
  }
  for(const i of [4,7,10]){
    for(const j of [-1,1])line(...P(i-1.3,j*1.05),...P(i,0),gold,2.3);
  }
  ring(cx,cy,1.75*s,'#B7CCDA',1.8,'#1A2D3D');
  ring(cx,cy,.8*s,gold,1.2,'#473E29');
  for(let i=w.events.length-1;i>=0;i--){
    const e=w.events[i],age=w.t-e.t;
    if(age>.8)break;
    if(e.e==='rim'&&age<.3){
      g.globalAlpha=1-age/.3;
      ring(X(e.x),Y(e.y),(.25+age*4)*s,e.by===0?sky:amber,2);
    }
    if(e.e==='sortie'){
      g.globalAlpha=1-age/.8;
      for(const j of [-1,1])line(X(6*e.x-2*j*e.y),Y(6*e.y+2*j*e.x),X(18*e.x-2*j*e.y),Y(18*e.y+2*j*e.x),gold,1.8);
    }
  }
  g.globalAlpha=1;
  if(w.freight){
    const p=w.freight,green='#78ECC8';
    if(w.berthMode){
      g.setLineDash([4,3]);ring(X(p.start),Y(p.startY),2.6*s,green,1.2);
      line(X(p.start),Y(p.startY),X(p.x),Y(p.y),green+'88',1.5);
      g.setLineDash([]);
    }
    if(p.alive){
      ring(X(p.x),Y(p.y),1.8*s,green,1.9,'#153B39');
      g.fillStyle=green;g.beginPath();
      for(const [i,j] of [[1,0],[0,1],[-1,0],[0,-1]])g.lineTo(X(p.x+i),Y(p.y+j));
      g.closePath();g.fill();
    }
  }
  if(cx<0||cx>W||cy<0||cy>H){
    const x=cx-W/2,y=cy-H/2,r=Math.min((W/2-40)/(Math.abs(x)||1),(H/2-72)/(Math.abs(y)||1));
    const a=W/2+x*r,b=H/2+y*r;
    ring(a,b,14,iron,1.3,'#122335');
    line(a,b,a+u.x*13,b-u.y*13,gold,3);
  }
  g.restore();
}

export function draw(g,w,{X,Y}){
  if(!w.drum)return;
  g.save();g.setLineDash([4,4]);
  for(const s of w.ships)if(s.alive&&s.focus){
    g.beginPath();g.moveTo(X(s.x),Y(s.y));g.lineTo(X(s.focus.x),Y(s.focus.y));
    g.lineWidth=1.4;g.strokeStyle='#FFA262BB';g.stroke();
  }
  g.restore();
}

