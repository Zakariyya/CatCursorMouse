const assert=require('node:assert/strict');
const {Desktop,ballRenderer}=require('../web/desktop.cjs');
const draw=ballRenderer(),walls=new Set(),counts=new Set();
let skipped=false,pat=false,last=-1,seed=15460;
const random=Math.random;
Math.random=()=>((seed=(seed*1664525+1013904223)>>>0)/4294967296);
try{
 for(let run=0;run<24;run++){
  const d=new Desktop(),scale=[.7,.9,1.15,1.45][run%4];
  let taps=0,visible=false;
  for(let i=0;i<1650;i++){
   const p=d.advance({time:1000+1000*i/60,mode:2,play:2,x:470,y:260,width:960,height:540,area:[0,0,960,540],scale,actions:[]});
   const scene=d.play;
   if(i===0){
    assert.notEqual(scene.wall,last);last=scene.wall;walls.add(last);counts.add(scene.stops.length);
    assert.equal(new Set(scene.stops.map(s=>[s.x,s.y].join())).size,scene.stops.length);
   }
   if(scene.age<scene.travel){
    if(p.hit)taps++;
    if(i%20===0)assert(!draw(p).data.some(Boolean));
   }else if(!visible&&scene.age>scene.travel+1.4){
    visible=draw(p).data.some(Boolean);
    assert(visible);
   }
  }
  assert(taps<=d.play.stops.length-1);
  skipped ||= taps<d.play.stops.length-1;pat ||= taps>0;
  assert(visible&&d.play.round===2);
 }
 assert.equal(walls.size,4);assert(counts.size>=4&&skipped&&pat);
 console.log('PASS 24 sessions, all 4 edges, varied attempts and skipped taps, hidden until found, rolling chase');
}finally{Math.random=random}
