'use strict';
const assert=require('node:assert/strict');
const {Desktop}=require('../web/desktop.cjs');
const box=[300,160,965,510];
let checks=0;
function scene(x,y,scale,fps){
 const d=new Desktop();
 let time=1000;
 const step=(actions=[],edges=[])=>d.advance({x,y,scale,mode:3,play:3,edges,area:[0,0,1280,720],width:1280,height:720,time:time+=1000/fps,actions});
 step();const r=d.roam;r.clear();r.x=x;r.y=y;r.wait(60);
 return {r,step};
}
for(const s of [.7,.9,1.15,1.45])for(const fps of [30,60,144]){
 for(const [x,y] of [[315,315],[955,310],[635,174],[640,504],[655,350]]){
  const {step,r}=scene(x,y,s,fps);
  const event='popup:42:'+box.join(':');
  let started=false;
  for(let n=0;n<300&&!started;n++)started=step([event],[[42,352,913,160]]).state==='startle';
  assert(started);
  let ran=false;
  for(let i=0;i<fps*3;i++){
   const p=step([],[[42,352,913,160]]);
   if(p.state==='run')ran=true;
   assert(p.x>=48*s&&p.x<=1280-48*s&&p.y>=80*s&&p.y<=720-23*s);
  }
  assert(ran&&r.active.kind==='rest');
  assert(r.x+54*s<=300||r.x-54*s>=965||r.y+15*s<=160||r.y-83*s>=510);
  assert(!r.tosses.length&&!r.avoid&&!r.queue.length);
  checks++;
 }
 const {step}=scene(100,300,s,fps);
 assert.equal(step(['popup:1:0:0:1280:720']).state,'idle');
 assert.equal(step(['popup:2:300:160:965:510']).state,'idle');
 assert.equal(step(['grab','popup:3:0:80:480:600']).state,'drag');
}
console.log('PASS',checks,'escape routes, non-overlap, full-screen and drag');
