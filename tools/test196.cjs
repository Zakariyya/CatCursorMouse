'use strict';
const assert=require('node:assert/strict');
const {Desktop,renderer}=require('../web/desktop.cjs');
const render=renderer();
let seed=196;
Math.random=()=>((seed=(seed*1664525+1013904223)>>>0)/4294967296);
function scene(fps=60,scale=1){
 const d=new Desktop();
 const f={time:1200,area:[0,0,1800,920],width:1800,height:920,scale,x:540,y:360,actions:[],edges:[],chatter:true,play:3,mode:3};
 function tick(extra={}){
  f.time+=1000/fps;d.fx=0;
  const p=d.advance({...f,...extra});assert.equal(!!(d.fx&4),!!p.voice);return p;
 }
 tick();const r=d.roam;r.clear();r.x=660;r.y=360;r.avoid=42;
 return {tick,r,f};
}
function force(r,f,kind){
 for(let i=0;i<200;i++){
  r.escape(f,700);
  if(kind==='during'?r.queue[0].cry:r.queue[0].callAfter)return;
 }
 throw Error('missing '+kind);
}
for(const fps of [30,60,144])for(const scale of [.7,.9,1.15,1.45])for(const kind of ['during','after']){
 const {tick,r,f}=scene(fps,scale);
 force(r,f,kind);
 let calls=0,last=r.x,open=0;
 for(let i=0;i<6*fps;i++){
  const p=tick();
  if(p.voice){
   calls++;
   assert(p.pose.mouth.open>.2);
   if(kind==='during'){assert.equal(p.state,'run');assert(Math.abs(last-p.x)>.01)}
   else {assert.equal(p.state,'meow');assert.equal(last,p.x)}
   assert(render({...p,size:2*Math.ceil(136*scale)}).some(Boolean));
  }
  if(p.pose.mouth.open>.4)open++;
  last=p.x;
 }
 assert.equal(calls,1);assert(open>fps*.2);
 r.escape(f,700);assert(!r.queue[0].cry&&!r.queue[0].callAfter);
}
for(const kind of ['during','after']){
 const {tick,r,f}=scene();force(r,f,kind);
 for(let i=0;i<350;i++)assert(!tick({chatter:false}).voice);
}
{
 const {r,f}=scene();let during=0,after=0;
 for(let i=0;i<10000;i++){
  r.escape(f,700);
  const a=r.queue[0];assert(!(a.cry&&a.callAfter));
  if(a.cry)during++;if(a.callAfter)after++;
 }
 assert(Math.abs(during-1800)<150&&Math.abs(after-1200)<150);
 console.log('10000 eligible escapes', {during,after,quiet:10000-during-after});
 r.avoid=0;
 for(let i=0;i<300;i++){r.escape(f,700);assert(!r.queue[0].cry&&!r.queue[0].callAfter)}
}
console.log('PASS 24 gait/stop cases, audio event sync, cooldown, off switch and non-avoidance');
