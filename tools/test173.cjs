const {Desktop}=require('../web/desktop.cjs');
const assert=require('node:assert/strict');
let seed=173;
Math.random=()=>((seed=(seed*1664525+1013904223)>>>0)/4294967296);
const base={mode:3,play:3,x:620,y:340,actions:[],width:1280,height:720,area:[0,0,1280,720],scale:.9,edges:[[1,70,380,325],[-2,490,1170,326]]};
const d=new Desktop();
d.advance({...base,time:1000});
let naps=0;
for(let i=0;i<10000;i++){
 const r=d.roam;r.clear();r.plan(base.edges);
 if(r.queue[0].kind!=='nap')continue;
 naps++;
 assert.deepEqual(r.queue.slice(0,3).map(a=>a.clip),['lieDown','sleep','wake']);
 assert(r.queue[1].duration>=45&&r.queue[1].duration<=120);
}
assert(naps>1650&&naps<1950);
d.roam.clear();
let last='',sleep=0,wake=0,total=0;
const lengths=[];
for(let i=1;i<=3600*25;i++){
 const {state}=d.advance({...base,time:1000+i*40});
 if(state==='sleep'){sleep++;total++}
 if(state==='wake')wake++;
 if(last==='sleep'&&state!=='sleep'){
  assert.equal(state,'wake');
  lengths.push(sleep/25);sleep=0;
 }
 if(last==='wake'&&state!=='wake'){
  assert(Math.abs(wake/25-2.8)<.05);wake=0;
 }
 last=state;
}
assert(lengths.length>=10&&Math.min(...lengths)>=45&&Math.max(...lengths)<120.05);
console.log({naps,completed:lengths.length,min:Math.min(...lengths),max:Math.max(...lengths),sleepPercent:100*total/90000});
