'use strict';
const assert=require('node:assert/strict');
const Roam=require('../web/roam.cjs');
const {api,renderer}=require('../web/desktop.cjs');
const render=renderer();
let seed=193;
Math.random=()=>((seed=(seed*1664525+1013904223)>>>0)/4294967296);
function scene(scale=1,x=1050,y=698){
 const f={time:1200,area:[0,0,1280,720],scale,x:570,y:320,actions:[],edges:[]};
 const r=new Roam(f,api);
 function frame(extra={}){
  f.time+=1000/60;
  const p=r.advance({...f,...extra},1/60);
  assert(Number.isFinite(p.x+p.y+p.pose.head.y+p.pose.root.yaw));
  return p;
 }
 return {r,frame,blink:()=>frame({actions:['blink:'+x+':'+y]})};
}
for(const s of [.7,.9,1.15,1.45]){
 const {r,frame,blink}=scene(s);
 const seen=new Set();let prev;
 for(let k=0;k<18;k++){
  r.clock+=80;blink();
  const reaction=r.lastReaction;
  if(!k)assert.equal(reaction,'tap');
  assert.notEqual(reaction,prev);prev=reaction;
  let arrival=0,peek=false,maxY=0,closed=false;
  for(let i=1;i<1100;i++){
   const p=frame();
   if(p.state==='notify'){
    if(!arrival)arrival=i;
    maxY=Math.max(maxY,p.pose.legFL.y);
    if(p.pose.eyes.open<.1)closed=true;
    if(i===arrival+36)assert(render({...p,size:2*Math.ceil(136*s)}).some(Boolean));
   }
   if(p.state==='peek'&&Math.abs(p.pose.head.yaw)>.8)peek=true;
   if(arrival&&r.active===null&&!r.queue.length)break;
  }
  assert(arrival&&!r.active&&!r.queue.length&&Math.hypot(r.x-1050,r.y-698)>100*s);
  if(reaction==='peek')assert(peek);
  if(reaction==='nap')assert(closed);
  if(reaction==='pounce')assert(maxY>=25);
  seen.add(reaction);
  r.clear();r.wait(20);blink();assert.equal(r.active.kind,'rest');
 }
 assert.equal(seen.size,5);
 console.log('PASS',s,[...seen]);
}
for(const close of [true,false]){
 const {r,frame,blink}=scene();blink();
 for(let i=0;i<500&&r.active?.kind!=='notify';i++)frame();
 assert.equal(r.active.kind,'notify');
 frame(close?{x:1050,y:697}:{actions:['cancelBlink']});
 assert(r.active.leaving&&!r.active.alert);
}
console.log('PASS pointer approach and disabled notification release');
