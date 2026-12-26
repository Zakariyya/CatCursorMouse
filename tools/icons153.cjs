// Build the executable and tray icon resources, including small Windows sizes.
const fs=require('fs'),{createCanvas,Path2D}=require('../web/node_modules/@napi-rs/canvas');
const {COATS}=require('../web/desktop.cjs').api.CatRig;
const sizes=[16,20,24,28,32,40,48,64,96,128,256];
function face(n,coat){
 const c=createCanvas(n*4,n*4),g=c.getContext('2d'),k=n*4/64;
 g.scale(k,k);
 const outline=new Path2D('M 3 35 Q 2 21 5 6 Q 6 1 11 5 L 23 16 Q 32 14 41 16 L 53 5 Q 58 1 59 6 Q 62 21 61 35 C 61 52 50 61 32 61 C 14 61 3 52 3 35 Z');
 g.strokeStyle='#fffaf1';g.lineJoin='round';g.lineWidth=n<=24?5.7:4.7;g.stroke(outline);
 g.fillStyle=coat.fur;g.fill(outline);
 if(coat.stripe){
  g.save();g.clip(outline);g.fillStyle=coat.stripe;
  for(let i of [-1,0,1]){g.beginPath();g.ellipse(32+i*9,14,2.4,i?10:14,-i*.17,0,2*Math.PI);g.fill()}g.restore();
 }
 for(const x of [20,44]){
  g.fillStyle=coat.eye;g.beginPath();g.arc(x,38,9,0,Math.PI*2);g.fill();
  g.fillStyle=coat.pupil||coat.fur;g.beginPath();g.arc(x,38,n<24?4.7:5.7,0,Math.PI*2);g.fill();
 }
 const pixels=c.data(),stride=Math.ceil(n/32)*4;
 const b=Buffer.alloc(40+n*n*4+n*stride);
 b.writeUInt32LE(40);b.writeUInt32LE(n,4);b.writeUInt32LE(n*2,8);
 b.writeUInt16LE(1,12);b.writeUInt16LE(32,14);b.writeUInt32LE(n*n*4,20);
 for(let y=0;y<n;y++)for(let x=0;x<n;x++){
  const dst=40+((n-1-y)*n+x)*4;
  let r=0,g=0,blue=0,a=0;
  for(let j=0;j<4;j++)for(let i=0;i<4;i++){
   let p=((y*4+j)*n*4+x*4+i)*4;
   r+=pixels[p];g+=pixels[p+1];blue+=pixels[p+2];a+=pixels[p+3];
  }
  if(a){
   b[dst]=Math.min(255,Math.round(blue*255/a));b[dst+1]=Math.min(255,Math.round(g*255/a));b[dst+2]=Math.min(255,Math.round(r*255/a));b[dst+3]=Math.round(a/16);
  }else b[40+n*n*4+(n-1-y)*stride+(x>>3)]|=128>>(x%8);
 }
 return b;
}
for(const name of ['black','orange']){
 const head=Buffer.alloc(6+16*sizes.length),parts=[head];
 head.writeUInt16LE(1,2);head.writeUInt16LE(sizes.length,4);
 let off=head.length;
 sizes.forEach((n,i)=>{
  const data=face(n,COATS[name]),pos=6+i*16;
  head[pos]=head[pos+1]=n%256;head.writeUInt16LE(1,pos+4);head.writeUInt16LE(32,pos+6);
  head.writeUInt32LE(data.length,pos+8);head.writeUInt32LE(off,pos+12);
  parts.push(data);off+=data.length;
 });
 fs.writeFileSync('sprites/'+name+'.ico',Buffer.concat(parts));
}
