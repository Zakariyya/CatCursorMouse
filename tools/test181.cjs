const {Desktop,renderer,ballRenderer,api}=require('../web/desktop.cjs');
const assert=require('node:assert/strict');
let seed=170;
Math.random=()=>((seed=(seed*1664525+1013904223)>>>0)/4294967296);
const render=renderer(),yarn=ballRenderer();
function scene(scale=1){
 const d=new Desktop();
 let time=1000;
 const frame=(x=620,y=340,actions=[],extra={})=>{
  const p=d.advance({mode:3,play:3,x,y,actions,time:time+=1000/60,scale,width:1280,height:720,area:[0,0,1280,720],
   edges:[[1,70,380,325],[-2,490,1170,326]],unused:10,chatter:true,...extra});
  assert(Number.isFinite(p.x+p.y+p.pose.head.y+p.pose.root.yaw),p.state);
  return p;
 };
 frame();
 return {d,frame,r:d.roam};
}
for(const scale of [.7,.9,1.15,1.45]){
 const {frame,r}=scene(scale);
 for(let i=0;i<60;i++)frame(100+i*17);
 for(let i=0;i<60;i++)frame(1100+24*Math.sin(i));
 assert(!r.special);
 let p;
 for(let i=0;i<100;i++)p=frame(600+170*Math.sin(i*.48));
 assert.equal(p.state,'bite');
 assert(render({...p,size:2*Math.ceil(136*scale)}).some(Boolean));
 const seen=new Set();
 for(let i=0;i<380;i++)seen.add(frame().state);
 assert(seen.has('spinFall')&&(seen.has('walk')||seen.has('run')));
 const limit=r.threshold;assert(limit>=5&&limit<=10);
 for(let j=0;j<limit;j++){
  frame(r.x,r.y,['grab']);
  for(let i=0;i<15;i++)frame(670+34*i,350+6*i);
  p=frame(1180,440,['toss']);assert.equal(p.state,'roll');
  let bounced=false;
  for(let i=0;i<185;i++){
   const {x,y}=r.v;p=frame(1180,440);
   if(x>0&&r.v.x<0){assert(Math.abs(x/y+r.v.x/r.v.y)<1e-6);bounced=true}
  }
  assert.equal(r.avoid>r.clock,j===limit-1);assert(bounced);assert.notEqual(p.state,'roll');
 }
 assert(r.avoid>r.clock);
 for(let i=0;i<=10;i++)frame(r.x+(220-i*18)*scale,r.y);
 assert.equal(r.active.kind,'escape');
 console.log('shake, bite, recovery, toss, reflection, avoidance',scale);
}
const {frame,r}=scene();
let shown=false,cleared=0,voice=0;
const seen=new Set();
for(let i=0;i<60*1200;i++){
 const p=frame();
 if(!seen.has(p.state)){
  assert(render({...p,size:272}).some(Boolean),p.state);
  if(p.ball)yarn(p);
 }
 if(p.voice)voice++;
 if(p.ball)shown=true;else if(shown){shown=false;cleared++}
 seen.add(p.state);
}
console.log(seen,{voice,cleared});
for(const k of ['pull','jump','purr360','stretch','sleep','wake','meow'])assert(seen.has(k),k);
assert(voice&&cleared);
function speed(accelerate){
 const {r,frame}=scene();
 frame(620,340,['grab']);
 for(let i=1;i<=9;i++)frame(620+(accelerate?i*i:9*i),340,i===9?['toss']:[]);
 return r.v.x;
}
assert(speed(true)>speed(false));
{
 const {r,frame}=scene();
 r.clear();r.nextHunt=0;r.nextVoice=0;
 let tap=false;
 for(let i=0;i<220;i++){
  const p=frame(630,340,[],{chatter:false});
  assert(!p.voice);
  if(p.hit&&Math.hypot(p.x-630,p.y-340)<62)tap=true;
 }
 assert(tap);
 r.clear();r.visible=true;r.touch=r.now;r.wait(310);
 r.queue[0].duration=299.5;
 for(let i=0;i<60*299;i++)assert(frame(630,340,[],{unused:300}).ball);
 r.clear();r.wait(1.2);
 for(let i=0;i<60*9;i++)frame(630,340,[],{unused:300});
 assert(!r.visible);
 console.log('accelerated flick, cursor tap, disabled voice and 300 second timeout OK');
}
function probe(speed,scale,edge=false,accelerate=false){
 const {r,frame}=scene(scale);
 r.clear();r.wait(10);r.avoid=10;r.trace=[];
 const x=r.x=edge?49*scale:620,y=r.y=340;
 for(let i=0;i<10;i++)frame(x+240*scale,y);
 for(let i=0;i<360&&r.active?.kind!=='escape';i++)frame(x+240*scale-i*speed/60,y);
 const a=r.active;assert.equal(a.kind,'escape');
 assert.equal(a.fast,speed>=380);
 const legs=new Set();
 let prev={x,y},peak=0,total=0;
 for(let i=0;i<200&&r.active===a;i++){
  const p=frame(x+(accelerate?Math.max(0,110-i*19):240)*scale,y);
  const delta=Math.hypot(p.x-prev.x,p.y-prev.y);
  assert.equal(p.state,'run');
  assert(delta<=1123*scale/60+.001);
  assert(p.x>=49*scale-.01&&p.y>=82*scale-.01&&p.y<=720-24*scale+.01);
  if(i<2)assert(delta<.001);
  if(delta>1*scale)legs.add(p.pose.legFL.z.toFixed(2));
  peak=Math.max(peak,delta*60/scale);total+=delta/scale;prev=p;
 }
 assert.notEqual(r.active,a);
 assert(legs.size>=10);
 assert(Math.abs(total-a.distance/scale)<.02);
 assert.equal(a.fast,accelerate||speed>=380);
 return [peak,total];
}
for(const scale of [.7,.9,1.15,1.45]){
 const slow=[],fast=[];
 for(let i=0;i<12;i++){
  slow.push(probe(50,scale));fast.push(probe(1250,scale));
  probe(1250,scale,true);
 }
 const range=(runs,index)=>[Math.min(...runs.map(r=>r[index])),Math.max(...runs.map(r=>r[index]))];
 for(let i=0;i<2;i++){
  const [a,b]=range(slow,i),[c,d]=range(fast,i);
  assert(b>a&&d>c&&b<c);
 }
 console.log('scale',scale,'normalized speed / distance ranges',...[slow,fast].map(runs=>[0,1].map(i=>range(runs,i).map(Math.round))));
}
probe(50,1,false,true);
const limits=new Set();
for(let i=0;i<80;i++)limits.add(scene().r.threshold);
assert.deepEqual([...limits].sort((a,b)=>a-b),[5,6,7,8,9,10]);
{
 const {r,frame}=scene();
 frame(620,340,['grab']);frame(620,340,['toss']);
 assert.equal(r.tosses.length,0);
 r.tosses=Array(9).fill(-46000);
 frame(620,340,['grab']);frame(672,340);frame(700,340,['toss']);
 assert.equal(r.tosses.length,1);assert.equal(r.avoid,0);
}
console.log('PASS 5-10 thresholds, expiry, no click counting, run gait, walls and acceleration');


function series(spacing,delay,count){
 const {r}=scene(1);
 r.threshold=count;
 let time=2000;
 for(let i=0;i<count;i++){
  time+=spacing;
  const event=(t,x,key)=>r.input({x,y:350,time:t,actions:key?[key]:[]});
  event(time-120,620,'grab');event(time-60,660);event(time,730,'toss');
 }
 assert(r.avoid>0&&r.tosses.length===0);
 r.special=null;r.clear();r.x=640;r.y=350;
 const mouse={x:780,y:350,time:time+delay};
 const rates=[];
 let hits=0;
 for(let i=0;i<1000;i++){
  r.escape(mouse,1250);
  const a=r.queue[0];
  assert(a.fast);
  if(a.sprint)hits++;
  rates.push(a.speed);
 }
 const avg=rates.reduce((x,y)=>x+y)/rates.length;
 console.log({spacing,delay,count,percent:hits/10,meanSpeed:Math.round(avg)});
 return {avg,hits};
}
const cold=series(1500,30000,6),rare=series(8000,2000,6),often=series(1500,2000,6),rapid=series(900,2000,10);
for(const key of ['avg','hits'])assert(cold[key]<rare[key]&&rare[key]<often[key]&&often[key]<rapid[key]);

for(const fps of [30,60,144]){
 const {r}=scene(1);
 r.tossWeight=8;r.lastToss=r.now;r.avoid=100;
 for(const [x,y] of [[640,360],[49,82],[1231,696]]){
  r.clear();r.x=x;r.y=y;
  const mouse={x:x+100,y,time:r.now};
  do{r.escape(mouse,1600)}while(!r.queue[0].sprint);
  const a=r.queue[0];
  let peak=0,extended=0;
  for(let i=0;i<fps*3;i++){
   const prev={x:r.x,y:r.y};
   const p=r.advance({x:1000,y:100,time:r.now+1000/fps,scale:1,actions:[],edges:[]},1/fps);
   const v=fps*Math.hypot(p.x-prev.x,p.y-prev.y);
   peak=Math.max(peak,v);
   assert(v<=a.speed+.01&&p.x>=49-.01&&p.x<=1231.01&&p.y>=82-.01&&p.y<=696.01);
   if(p.pose.root.extension>.35&&!extended++){
    assert(render({...p,size:272}).some(Boolean));
   }
   if(!r.active)break;
  }
  assert(!r.active&&peak>800&&extended>0);
 }
}
console.log('PASS frequency response, decay, full gallop and corner braking at 30/60/144 fps');
