'use strict';
const assert=require('node:assert/strict');
const {api}=require('../web/desktop.cjs');
const Roam=require('../web/roam.cjs');
const Stroll=require('../web/stroll.cjs');
function scenario(id,scale,fps,auto=false,approach=false){
 const f={time:1200,area:[0,0,1280,720],scale,x:230,y:306-6*scale+(approach?150:0),actions:[],edges:[]};
 const root=new Roam(f,api);
 const r=auto?new Stroll(root.play,root,api):root;
 r.queue=[];r.active=null;
 const edge=[id,180,960,306];
 r.queue.push({kind:'walk',x:560,y:306-6*scale,edge,visit:!auto});
 r.queue.push({kind:'walk',x:300,y:306-6*scale,edge});
 const tick=(edges=[edge])=>r.advance({...f,time:f.time+=1000/fps,edges},1/fps);
 let p;for(let i=0;i<fps;i++)p=tick();
 assert.equal(p.state,'walk');
 assert.equal(p.lineY,id<0&&!approach?306:0);
 return {r,p,tick};
}
let cases=0;
for(const id of [11,-78])for(const s of [.7,.9,1.15,1.45])for(const fps of [30,60,144])for(const auto of [false,true]){
 const {r,p,tick}=scenario(id,s,fps,auto);
 const remaining=id>0?[[id,180,960,416]]:[];
 for(let i=0;i<Math.floor(.46*fps);i++)assert.equal(tick(remaining).state,'idle');
 assert.equal(tick().state,'walk');
 const anchor=r.x;
 for(let i=0;i<Math.ceil(.48*fps)-1;i++)assert.equal(tick(remaining).state,'idle');
 for(let i=0;i<fps*.45;i++){
  const q=tick(remaining);
  assert.equal(q.state,'idle');
  assert.equal(q.x,anchor);assert.equal(q.y,p.y);
 }
 assert(!r.queue.length);
 const early=scenario(id,s,fps,auto,true);
 assert.equal(early.tick([]).state,'idle');
 const partial=scenario(id,s,fps,auto);
 assert.equal(partial.tick([[id,170,480,306]]).state,'idle');
 const stable=scenario(id,s,fps,auto);
 assert.equal(stable.tick([[id<0?-199:id,170,990,308]]).state,'walk');
 cases++;
}
console.log('PASS',cases,'loss of support, stop without falling, recovery, approach, clipping and small shifts');
