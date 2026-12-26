const {Desktop,api}=require('../web/desktop.cjs');
const assert=require('node:assert/strict');
for(const mode of [0,1,2]){
 let peak=0,error=0,steps=0,hits=0,residual=0,worst;
 for(let j=0;j<8;j++)for(const side of ['left','right','both','alternate'])for(const scale of [.7,1.45]){
  const d=new Desktop();
  let last;
  for(let i=0;i<190;i++){
   const a=j*Math.PI/4,x=500+Math.sin(a)*Math.min(i,40)*4,y=500+Math.cos(a)*Math.min(i,40)*4;
   const press=side==='alternate'?(i%24===8?'left':'right'):side;
   const p=d.advance({time:1000+1000*i/120,mode,x,y,cx:x,cy:y,width:1920,height:1080,scale,actions:i>=80&&i%12===8?[press]:i>=80&&i%12===10?['release']:[]});
   if(i>80){
    const dist=Math.hypot(p.x-last.x,p.y-last.y);
    if(dist>peak){peak=dist;worst={j,side,scale,i}}
    steps++;
   }
   if(p.hit){
    const bones=api.CatRig.solve(p.pose),l=api.CatRig.project(bones.legFL.toe),r=api.CatRig.project(bones.legFR.toe);
    const toe=d.hit==='both'?{x:(l.x+r.x)/2,y:(l.y+r.y)/2}:d.hit==='left'?l:r;
    error=Math.max(error,Math.hypot(p.x+scale*toe.x-x,p.y+scale*toe.y-y));
    if(d.offset)residual=Math.max(residual,Math.hypot(d.offset.rx,d.offset.ry)*scale);
    hits++;
   }
   last=p;
  }
 }
 console.log({mode,steps,hits,peak,error,residual,worst});
 assert(peak<.001&&error<.001&&hits>400);
}
