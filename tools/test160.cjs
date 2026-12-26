const assert=require('node:assert/strict');
const {api,Desktop,renderer}=require('../web/desktop.cjs');
const Stroll=require('../web/stroll.cjs');
const render=renderer();
const rng=Math.random;
let seed=160;
Math.random=()=>((seed=(seed*1664525+1013904223)>>>0)/4294967296);
try{
 for(const scale of [.7,.9,1.15,1.45]){
  const d=new Desktop();
  let active=0,steps=0,jumps=0,last='',max=0,rest=0;
  const base={mode:2,play:2,x:370,y:350,width:1300,height:780,scale,area:[0,0,1300,780],spots:[[128,350,48,48]],actions:[],edges:[[1,70,350,398],[2,906,1220,310]]};
  for(let i=0;i<120*30;i++){
   const p=d.advance({...base,time:1000+1000*i/30});
   assert(Number.isFinite(p.x+p.y+p.pose.head.y));
   if(p.state==='jump'){
    if(last!=='jump')jumps++;
    const a=d.play.stroll.active;
    if(p.pose.root.extension>.8&&!max){
     const body=api.CatRig.ANIMALS.cat.body;
     assert(render({...p,size:2*Math.ceil(136*scale)}).some(Boolean));
     assert.equal(api.CatRig.ANIMALS.cat.body,body);
    }
    max=Math.max(max,p.pose.root.extension||0);
    assert(p.y>72*scale);
    if(a&&a.time>a.flight+.69)assert(Math.abs(p.y-a.y)<.01);
   }
   if(p.state==='walk')steps++;
   if(p.state==='run')active++;
   if(p.state==='sit'||p.state==='idle')rest++;
   last=p.state;
  }
  console.log({scale,jumps,max,runSeconds:active/30,restSeconds:rest/30,kicks:d.play.round});
  assert(jumps>=1&&jumps<=3&&steps>0&&max>.9&&d.play.round<=4&&active<30*9&&rest>30*45);
  assert(!d.advance({...base,play:0,reset:1,time:121100}).ball);
 }
 const prev={x:180,y:314,pose:api.CatClips.clips.idle.pose(.1)};
 const scene={start:{scale:1},area:[0,0,1300,780],ball:{step(){},center(){return {x:480,y:500}},b:{}}};
 const walk=new Stroll(scene,prev,api);
 walk.queue=[];let moved=0;
 for(let i=0;i<540;i++){
  const p=walk.advance({edges:[],scale:1},1/60);
  assert.equal(p.y,314);moved+=p.state==='walk';
 }
 assert(moved>60);
 const change=new Stroll(scene,prev,api);
 change.queue=[];const edges=[[1,70,350,320],[2,906,1220,245]];
 for(let i=0;i<900;i++){
  const p=change.advance({edges:i<20?edges:[],scale:1},1/60);
  assert.notEqual(p.state,'jump');
 }
 console.log('PASS horizontal path, cancelled landing, jumps and low activity');
}finally{Math.random=rng}
