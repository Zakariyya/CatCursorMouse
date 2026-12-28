'use strict';
const assert=require('node:assert/strict');
const {Desktop,renderer}=require('../web/desktop.cjs');
const source=require('fs').readFileSync(__dirname+'/../Dashboard.cs','utf8');
const keys=[...source.matchAll(/new Act\("[^"]+","([^"/]+)/g)].map(m=>m[1]);
assert.equal(new Set(keys).size,50);
const render=renderer();
for(const play of [0,3])for(const scale of [.7,1.45]){
 const d=new Desktop();
 const f={x:521,y:336,mode:play,play,scale,area:[0,0,1280,720],width:1280,height:720,time:1000,actions:[]};
 const tick=(actions=[])=>d.advance({...f,time:f.time+=1000/60,actions});
 tick();
 for(const key of keys){
  let p=tick(['demo:'+key]),n=0,voice=0,toy=false;
  assert(d.demo,key);
  while(d.demo&&n++<480){
   p=tick();
   if(p.voice)voice++;
   if(p.demoBall&&p.demoAlpha>.2)toy=true;
   assert(Number.isFinite(p.x+p.y+p.pose.head.y+p.pose.root.yaw),key);
   if(n%18===0)assert(render({...p,size:2*Math.ceil(136*scale)}).some(Boolean),key);
  }
  assert(n>=20&&n<480,key+' '+n);
  if(['meow','runningCall','stoppedCall'].includes(key))assert.equal(voice,1,key);
  if(['fade','pull','fetch','bat','strike','toss','icon','search'].includes(key))assert(toy,key);
  tick();
 }
 for(const key of keys)tick(['demo:'+key]);
 if(play===3){assert.equal(tick(['grab']).state,'drag');assert(!d.demo)}
 console.log('PASS',keys.length,'rehearsals, rapid switching',play,scale);
}
