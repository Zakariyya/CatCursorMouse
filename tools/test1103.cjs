'use strict';
const assert=require('node:assert/strict');
const Roam=require('../web/roam.cjs');
const {api}=require('../web/desktop.cjs');
const f={time:1000,area:[0,0,1280,720],x:30,y:30,scale:1,actions:[],edges:[]};
let seed=1103;
const random=()=>((seed=(seed*1664525+1013904223)>>>0)/4294967296);
Math.random=random;
const cat=new Roam(f,api);
for(let score=-20;score<=20;score++){
 cat.advance({...f,bond:score},.01);
 let spins=0,paws=0,stretches=0;
 for(let i=0;i<1200;i++){
  cat.clear();cat.clock+=30;
  Math.random=()=>{Math.random=random;return (i+.5)/1200};
  cat.idleGesture();
  const clip=cat.queue[0].clip;
  if(clip==='purr360')spins++;
  else if(clip==='stretch')stretches++;
  else if(clip.startsWith('paw'))paws++;
 }
 assert.equal(spins,220+9*score);
 assert(Math.abs(paws-stretches)<=2 && paws+stretches+spins===1200);
}
for(const dir of [-1,1]){
 const actor=new Roam(f,api);
 actor.clear();
 Math.random=()=>{Math.random=()=>dir===1?.51:.01;return .01};
 actor.bond=1;actor.idleGesture();Math.random=random;
 const spin=actor.queue[0],yaw=actor.yaw;
 assert.equal(spin.turn,dir);
 const step=()=>actor.advance({...f,time:f.time+=10,bond:20},.01);
 for(let i=0;i<Math.ceil(spin.duration*100)+1;i++)step();
 assert(Math.abs(actor.yaw-yaw-dir*2*Math.PI)<1e-6);
 let frame;
 for(let i=0;i<48;i++)frame=step();
 assert(frame.pose.eyes.open<.06);
 for(let i=0;i<55;i++)frame=step();
 assert(frame.pose.eyes.open>.9);
 actor.clear();actor.clock=spin.duration+17.99;
 Math.random=()=>0;actor.idleGesture();
 assert.notEqual(actor.queue[0].clip,'purr360');
 actor.clear();actor.clock=spin.duration+18;actor.idleGesture();
 assert.equal(actor.queue[0].clip,'purr360');
 Math.random=random;
}
console.log('PASS 41 bond scores, both spin directions, blink, cooldown');
