'use strict';
const assert=require('node:assert/strict');
const Roam=require('../web/roam.cjs');
const {api}=require('../web/desktop.cjs');
let seed=1102;
Math.random=()=>((seed=(seed*1664525+1013904223)>>>0)/4294967296);
const f={time:1000,area:[0,0,1280,720],x:640,y:360,scale:1,actions:[],edges:[]};
const actor=new Roam(f,api),sectors=Array(8).fill(0);
for(let i=0;i<20000;i++){
 actor.clear();actor.startle([1,420,230,860,490]);
 const goal=actor.queue.find(a=>a.kind==='escape');
 if(goal)sectors[Math.floor((Math.atan2(goal.dy,goal.dx)+Math.PI)*4/Math.PI)%8]++;
}
const hits=sectors.reduce((a,b)=>a+b);
assert(hits>1850&&hits<2150&&sectors.every(n=>n>170));
console.log('PASS',hits,'of 20000 popup escapes, eight directions',sectors);
for(const scale of [.7,.9,1.15,1.45]){
 const r=new Roam({...f,scale},api);
 r.clear();r.wait(180);
 r.visible=true;r.now=91000;r.touch=1000;r.timeout=120000;
 const opacity=d=>{r.placeToy(r.x+d*scale,r.y,.02);return r.ballFrame({}).ballOpacity};
 let last=0;
 for(let d=165;d>=40;d--){
  const alpha=opacity(d);
  assert(alpha>=last&&alpha<=1);
  if(last)assert(alpha-last<.02);
  last=alpha;
 }
 assert.equal(last,1);
 for(let d=40;d<=165;d++){
  r.now+=16;
  const alpha=opacity(d);
  assert(alpha<=last&&last-alpha<.02);last=alpha;
 }
 assert.equal(r.touch,1000);assert(last<.25);
 opacity(40);
 assert.equal(r.advance({...f,scale,time:121000,unused:120},1/60).ball,null);
 for(const direction of [1,-1]){
  let p;
  for(let i=0;i<60;i++){
   p=api.CatClips.clips.idle.pose(0,0);
   r.attention({x:r.x+42*scale,y:r.y-(44+direction*80)*scale},1/60,{kind:'rest'},p);
  }
  assert(p.eyes.lookY*direction>.65);
  assert(api.CatRig.solve(p).headAxes.z.y*direction>.2);
 }
}
console.log('PASS distance, continuous countdown, expiry and vertical gaze at all four scales');
