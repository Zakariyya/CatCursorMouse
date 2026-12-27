'use strict';
const assert=require('node:assert/strict');
const {api}=require('../web/desktop.cjs');
const Roam=require('../web/roam.cjs');
const edge=[201,155,580,288],line=[-3,350,770,412];
let seed=191;
Math.random=()=>((seed=(seed*1664525+1013904223)>>>0)/4294967296);
function scene(scale=1,fps=60,personality=0){
 const f={time:1200,area:[0,0,1280,720],scale,x:1060,y:540,personality,actions:[]};
 const r=new Roam(f,api);r.clear();r.wait(90);r.clock=1;
 const step=(edges,actions=[])=>r.advance({...f,time:f.time+=1000/fps,edges,actions},1/fps);
 step([line]);r.scanAfter=0;
 return {r,step};
}
for(const [i,p] of [.55,.85,.30].entries()){
 let hits=0;
 for(let j=0;j<800;j++){
  const {step,r}=scene(1,60,i);
  if(step([edge,line]).state==='listen')hits++;
  assert(!r.active.visit||r.active.edge===edge);
 }
 assert(Math.abs(hits/800-p)<.05);console.log(i,hits,'/800');
}
function visit(s,fps){
 const env=scene(s,fps);const random=Math.random;
 Math.random=()=>.1;
 assert.equal(env.step([edge]).state,'listen');Math.random=random;
 return env;
}
for(const s of [.7,.9,1.15,1.45])for(const fps of [30,60,144]){
 const {step,r}=visit(s,fps);let run=false,walk=false,paw=false;
 for(let i=0;i<fps*14;i++){
  const p=step([edge]);
  if(p.state==='run')run=true;
  if(p.state==='walk')walk=true;
  if(p.state.startsWith('paw')||p.state==='stretch'){
   assert(p.x>=edge[1]&&p.x<=edge[2]&&Math.abs(p.y+6*s-edge[3])<.001);
   paw=true;break;
  }
 }
 assert(run&&walk&&paw);
 step([]);assert(!r.active?.visit&&!r.queue.length);
}
for(const change of [[],[line],[[201,205,600,340]]]){
 const {step,r}=visit(1,60);
 for(let i=0;i<45;i++)step([edge]);
 const p=step(change);
 assert(!r.active?.visit&&!r.queue.length&&p.state==='idle');
}
{
 const {step,r}=visit(1,60);
 assert.equal(step([edge],['grab']).state,'drag');assert(!r.queue.length);
}
{
 const {step,r}=scene();
 const resting=r.active;
 for(let i=0;i<450;i++){step([[-i-1,70,820,320]]);assert.equal(r.active,resting);}
 assert(!r.active.visit);
}
console.log('PASS approach, play, edge removal, moved window, user interruption and synthetic lines');
