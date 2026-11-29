// Bakes the RCS jet from tuner.html: per-frame band profiles for the 3D plume, plus preview sheets.
// Usage: node bake.js   (needs Playwright). Writes RcsJet_Bands.png (4x2 flipbook, 128x160 frames, R rim / G mid / B core masks with the tail fade baked in, nozzle at the top edge), profiles.json and two preview sheets.
const {chromium}=require('playwright'),fs=require('fs'),path=require('path');
(async()=>{const b=await chromium.launch(),p=await b.newPage();
 await p.addInitScript(()=>{try{localStorage.clear()}catch(e){}});
 await p.goto('file://'+path.join(__dirname,'tuner.html'));
 const out=await p.evaluate(()=>{const N=33,col='#2bd2f7',frames=[];
  for(let f=0;f<K.frames;f++){const S=setup(f,col),rows=[];
   for(let j=0;j<N;j++){const y=j/(N-1)*S.Lb,P=S.row(y);
    // radius in jet-length units: half-frame-width units * (W/H)/2
    rows.push({y:+y.toFixed(4),fade:+S.fade(y).toFixed(4),r:P.map(q=>+(q[0]*(1+(q[1]+q[2])/2)*W/H/2).toFixed(4))})}
   frames.push({length:+S.Lb.toFixed(4),rows})}
  const sheet=(draw,w,h)=>{const c=document.createElement('canvas');c.width=w*4;c.height=h*2;const x=c.getContext('2d');x.fillStyle='#0b0d16';x.fillRect(0,0,c.width,c.height);
   for(let f=0;f<8;f++)x.drawImage(draw(f),(f%4)*w,Math.floor(f/4)*h);return c.toDataURL()};
  const roll=[0,10,17.5,35].flatMap(d=>[0,1].map(f=>[d,f]));
  const c2=document.createElement('canvas');c2.width=BW*4;c2.height=BH*2;const x2=c2.getContext('2d');x2.fillStyle='#0b0d16';x2.fillRect(0,0,c2.width,c2.height);
  roll.forEach(([d,f],i)=>{x2.save();x2.translate((i>>1)*BW,(i&1)*BH);wing(x2,d);x2.drawImage(drawBank(f,col,d,1,1),0,0);x2.restore()});
  const masks=document.createElement('canvas');masks.width=W*4;masks.height=H*2;const xm=masks.getContext('2d');
  for(let f=0;f<8;f++)xm.drawImage(drawFrame(f,col,true),(f%4)*W,Math.floor(f/4)*H);
  return{bands:masks.toDataURL(),settings:K,units:'y and r are in jet lengths (1 = settings.length). r[0..2] = rim, mid, core radius. fade multiplies every band opacity.',
   colours:{rim:'base*rimShade, alpha rimAlpha',mid:'min(1, base*1.05+0.12), alpha midAlpha',core:'min(1, 0.75+0.3*base), alpha 1'},
   frames,side:sheet(f=>drawFrame(f,col),W,H),roll:c2.toDataURL()}});
 const png=(u,n)=>fs.writeFileSync(path.join(__dirname,n),Buffer.from(u.split(',')[1],'base64'));
 png(out.bands,'RcsJet_Bands.png');delete out.bands;png(out.side,'preview-side.png');png(out.roll,'preview-roll.png');delete out.side;delete out.roll;
 fs.writeFileSync(path.join(__dirname,'profiles.json'),JSON.stringify(out));
 console.log('frames',out.frames.length,'len0',out.frames[0].length);await b.close()})();
