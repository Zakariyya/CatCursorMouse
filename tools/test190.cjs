'use strict';
const assert=require('node:assert/strict');
const {api,ballRenderer,renderer}=require('../web/desktop.cjs');
const Roam=require('../web/roam.cjs');
let seed=190;
Math.random=()=>((seed=(seed*1664525+1013904223)>>>0)/4294967296);
const render=renderer(),yarn=ballRenderer();
function scene(scale=1,fps=60){
 const f={x:640,y:360,time:1000,actions:[],area:[0,0,1280,720],scale,unused:120,edges:[]};
 const r=new Roam(f,api);r.clear();r.now=f.time;
 const tick=(extra={})=>{
  f.time+=1000/fps;
  const p=r.advance({...f,...extra},1/fps);
  for(const [name,part] of Object.entries(p.pose))for(const [k,v] of Object.entries(part))
   if(typeof v==='number')assert(Number.isFinite(v),p.state+' '+name+'.'+k);
  return p;
 };
 return {f,r,tick};
}
function midpoint(p){
 const rig=api.CatRig,b=rig.solve(p.pose);
 const l=rig.project(b.legFL.toe),r=rig.project(b.legFR.toe);
 return {x:p.x+(l.x+r.x)*p.scale/2,y:p.y+(l.y+r.y)*p.scale/2};
}
let worst=0;
for(const s of [.7,.9,1.15,1.45])for(const fps of [30,60,144])for(const dir of [-1,1]){
 const {r,tick}=scene(s,fps);
 r.findBall();
 const a=r.queue.at(-1);
 a.nx=dir;r.x=dir>0?1280+6*s:-6*s;r.y=300;r.queue=[a];
 let seen=false;
 for(let i=0;i<fps*3;i++){
  const p=tick();
  if(p.ball){
   const b=r.play.ball.center(),m=midpoint(p);
   if(!seen)assert(dir>0?b.x>1280:b.x<0);
   seen=true;worst=Math.max(worst,Math.hypot(m.x-b.x,m.y-b.y));
   assert.equal(p.ballOpacity,1);
  }else assert(a.time<a.duration*.2);
  if(!r.active)break;
 }
 assert(seen&&r.play.ball.center().x>0&&r.play.ball.center().x<1280);
}
assert(worst<.001);console.log('24 pull trials: max paw midpoint error',worst);
for(const seconds of [1,120,300,86400]){
 const {r,tick,f}=scene();r.visible=true;r.placeToy(500,400,.02);r.wait(1e6);r.touch=f.time;
 for(const n of [0,.25,.5,.75,1]){
  const p=tick({time:r.touch+seconds*1000*n,unused:seconds});
  assert.equal(p.ballOpacity,1-n);
  if(n===1){assert(!p.ball&&!r.visible);continue}
  const pixels=yarn(p).data;let max=0;
  for(let i=3;i<pixels.length;i+=4)max=Math.max(max,pixels[i]);
  assert(Math.abs(max-255*(1-n))<=1.1,'alpha '+max);
 }
}
{
 const {r,f,tick}=scene();r.visible=true;r.placeToy(r.x+44,r.y,.02);
 r.touch=f.time-60000;r.queue=[{kind:'bat',dir:1,duration:.52,clip:'pawBoth'}];
 let p;for(let i=0;i<14;i++){p=tick();if(p.hit)break}
 assert(p.hit&&p.ballOpacity===1);
 r.touch-=60000;p=tick({actions:['yarn']});assert.equal(p.ballOpacity,1);
 tick({x:720});tick({x:800,actions:['release']});assert.equal(r.memoryEvent,32);
}
console.log('linear composite alpha, timeout during rest, paw and manual reset OK');
for(const fps of [30,60,144]){
 const {r,tick,f}=scene(1,fps);
 r.yaw=Math.PI/2;r.shadow();
 let high=0,low=100,contact=false;
 for(let i=0;i<1.24*fps;i++){
  const p=tick(),pose=p.pose;
  high=Math.max(high,pose.legFL.y);low=Math.min(low,pose.chest.y);
  if(i/fps>.67&&i/fps<.76&&pose.legFL.y===0)contact=true;
  if(i/fps>.48&&i/fps<.54)assert(api.CatRig.solve(pose).headAxes.z.y<-.3);
  assert.equal(pose.legBL.y,0);
 }
 assert(high>24&&low<17&&contact);
 r.clear();r.x=640;r.y=360;f.x=550;
 r.escape(f,720);
 let after=0,look=0,moved=0,prev;
 for(let i=0;i<6*fps;i++){
  const p=tick();
  if(r.active?.kind==='coast'){
   after++;look=Math.max(look,Math.abs(p.pose.head.yaw));
   moved+=Math.hypot(p.x-prev.x,p.y-prev.y);
  }else if(after)break;
  prev=p;
 }
 assert(look>.7&&after>fps*2&&moved>65);
}
console.log('shadow contact and follow-through after escape OK');
for(const x of [180,1170]){
 const {r,tick}=scene();let taps=0,last=false,heard=false;
 for(let i=0;i<500;i++){
  const p=tick({actions:i?[]:['blink:'+x+':696']});
  if(p.state==='listen')heard=true;
  if(p.state==='notify'){
   const m=midpoint(p),near=Math.hypot(m.x-x,m.y-696)<2;
   if(near&&!last)taps++;
   last=near;
   if(!r.active)break;
  }
 }
 assert(heard&&taps===2,'taps '+taps);
 tick({actions:['blink:250:690']});tick({actions:['cancelBlink']});assert(!r.active.alert);
}
console.log('taskbar ear reaction, two projected contacts per target and cancellation OK');
for(const scale of [.7,.9,1.15,1.45])for(const x of [330,890]){
 const {r,tick,f}=scene(scale);
 r.visible=true;r.placeToy(x,350,.02);r.touch=f.time;
 let count=0;
 for(let i=0;i<1000;i++){
  r.clear();r.playBall();if(r.queue[1].out)count++;
 }
 assert(count>80&&count<160);
 do{r.clear();r.playBall()}while(!r.queue[1].out);
 let hit=false,acted=false;
 for(let i=0;i<600;i++){
  const p=tick();
  if(p.hit)hit=true;
  if(r.toyMotion?.cat){assert(hit);acted=true;}
  if(!p.ball){
   assert(!r.fetchAt&&r.active.kind==='lost');
   break;
  }
 }
 assert(hit&&acted&&!r.visible);
}
console.log('8 left/right exits after paw contact and 8000 random choices OK');
{
 const {r,tick}=scene();r.wait(20);
 tick({personality:1,bond:20});const active=r.traits;
 assert.equal(r.bond,1);
 tick({personality:2,bond:-20});
 assert.equal(r.bond,-1);assert(active.play>r.traits.play&&active.radius>r.traits.radius);
 tick({actions:['grab']});tick({x:810});tick({x:920,actions:['toss']});
 assert.equal(r.memoryEvent,64);
}
