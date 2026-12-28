'use strict';
const assert=require('node:assert/strict');
const Roam=require('../web/roam.cjs');
const {api}=require('../web/desktop.cjs');
let seed=1105;
Math.random=()=>((seed=(seed*1664525+1013904223)>>>0)/4294967296);
function scene(){
 const f={time:1200,area:[0,0,1920,1080],scale:1,x:870,y:400,edges:[],actions:[]};
 const r=new Roam(f,api);
 function frame(actions=[],extra={}){
  f.time+=1000/60;
  return r.advance({...f,actions,...extra},1/60);
 }
 return {r,frame};
}
const steady='blink:315:1065:steady',a='blink:1692:1065',b='blink:1716:1065';
{
 const {r,frame}=scene(),seen=[];
 for(let i=0;i<3600;i++){
  const actions=i%120===0?[steady]:[];
  if(i===29)actions.push(a,b,a);
  const p=frame(actions);
  if(p.state==='notify'&&r.active&&seen.at(-1)!==r.active.alert.x)seen.push(r.active.alert.x);
  if(seen.length===3)break;
 }
 assert.deepEqual(seen,[1692,1716,315]);
}
{
 const {r,frame}=scene();
 frame([a,b]);assert.equal(r.alerts.length,1);
 frame(['cancelBlink']);assert.equal(r.alerts.length,0);assert(r.active.leaving);
 r.clear();frame([a,steady]);assert.equal(r.alerts.length,1);
 r.clock+=61;r.clear();frame([a]);assert.equal(r.active.alert.x,1692);
 r.clear();frame([b],{x:1716,y:1065});assert(!r.active.alert);
 frame();assert.equal(r.active.alert.x,1716);
}
{
 const {r,frame}=scene();
 frame([steady]);for(let i=0;i<51;i++)frame();
 assert.equal(r.active.alert.x,315);
 r.clear();r.clock+=299;frame([steady]);assert.equal(r.alerts.length,0);
 r.clock+=2;frame([steady]);assert.equal(r.alerts.length,1);
 frame(['blink:318:1065']);assert.equal(r.active.alert.x,318);
}
console.log('PASS flash priority, serial visits, per-icon timers, cancellation, approach, promotion');
