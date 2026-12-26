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
  const base={mode:2,play:2,x:370,y:350,width:1300,height:780,scale,area:[0,0,1300,780],spots:[[128,350,48,48]],actions:[],edges:[[1,70,350,398],[2,530,1220,385]]};
  for(let i=0;i<120*30;i++){
   const p=d.advance({...base,time:1000+1000*i/30});
   assert(Number.isFinite(p.x+p.y+p.pose.head.y));
   if(p.state==='jump'){
    if(last!=='jump')jumps++;
    const a=d.play.stroll.active;
    if(p.pose.root.extension>.75&&!max){
     const body=api.CatRig.ANIMALS.cat.body;
     assert(render({...p,size:2*Math.ceil(136*scale)}).some(Boolean));
     assert.equal(api.CatRig.ANIMALS.cat.body,body);
    }
    max=Math.max(max,p.pose.root.extension||0);
    assert(p.y>72*scale);
    if(a){assert(Math.abs(a.ox-a.x)<=220);assert(p.y>=Math.min(a.oy,a.y)-38.01)}
    if(a&&a.time>a.flight+.759)assert(Math.abs(p.y-a.y)<.01);
   }
   if(p.state==='walk')steps++;
   if(p.state==='run')active++;
   if(p.state==='sit'||p.state==='idle')rest++;
   last=p.state;
  }
  console.log({scale,jumps,max,runSeconds:active/30,restSeconds:rest/30,kicks:d.play.round});
  assert(jumps>=1&&jumps<=3&&steps>0&&max>.78&&d.play.round<=4&&active<30*9&&rest>30*45);
  assert(!d.advance({...base,play:0,reset:1,time:121100}).ball);
 }
 const prev={x:180,y:314,pose:api.CatClips.clips.idle.pose(.1)};
 const scene={kick(){},start:{scale:1},area:[0,0,1300,780],ball:{step(){},center(){return {x:480,y:500}},b:{}}};
 const walk=new Stroll(scene,prev,api);
 walk.queue=[];let moved=0;
 for(let i=0;i<540;i++){
  const p=walk.advance({edges:[],scale:1},1/60);
  assert.equal(p.y,314);moved+=p.state==='walk';
 }
 assert(moved>60);
 const change=new Stroll(scene,prev,api);
 change.queue=[];const edges=[[1,70,350,320],[2,530,1220,315]];
 for(let i=0;i<900;i++){
  const p=change.advance({edges:i<20?edges:[],scale:1},1/60);
  assert.notEqual(p.state,'jump');
 }
 // Check actual projected toes in both directions, including uneven ledges.
 for(const scale of [.7,1,1.45])for(const dir of [-1,1])for(const dy of [-22,0,22]){
  const pose=api.CatClips.clips.idle.pose(.05,0);pose.root.yaw=dir*Math.PI/2;
  const s=new Stroll({...scene,start:{scale}},{x:600,y:310,pose},api);
  s.queue=[{kind:'jump',x:600+dir*178,y:310+dy,dir}];s.start([]);
  const a=s.active,contact=.69+a.flight;
  let time=0;
  function sample(t){
   const p=s.advance({edges:[],scale},t-time);time=t;
   const b=api.CatRig.solve(p.pose),toe=n=>p.x+scale*api.CatRig.project(b[n].toe).x;
   return {x:p.x,front:toe('legFL'),rear:toe('legBL'),pose:p.pose};
  }
  const squat=sample(.605),push=sample(.645),lift=sample(.685);
  assert(Math.abs(push.rear-lift.rear)<.02);
  assert(Math.abs(push.x-lift.x)>Math.abs(squat.x-push.x));
  assert(lift.pose.chest.y>lift.pose.pelvis.y+12);
  const approach=sample(contact-.04),touch=sample(contact),brake=sample(contact+.034);
  const stop=sample(contact+.068),gather=sample(contact+.11),ready=sample(contact+.20);
  assert(approach.pose.chest.y<approach.pose.pelvis.y-10);
  assert(touch.pose.legFL.y<.01&&touch.pose.legBL.y>10);
  assert(Math.abs(brake.x-touch.x)>Math.abs(stop.x-brake.x));
  assert(Math.abs(touch.front-ready.front)<.02);
  assert(Math.abs(ready.x-stop.x)<.01&&Math.abs(gather.front-gather.rear)<=6.01*scale);
  assert(gather.pose.legBL.y<.01&&ready.pose.chest.y>gather.pose.chest.y+4);
 }
 console.log('PASS 18 projected takeoffs, planted toes, compression and rebound');
 const roaming=new Stroll(scene,prev,api);
 const seen=new Set();
 for(let i=0;i<60*360;i++){
  const p=roaming.advance({edges:[],scale:1},1/60);
  if(roaming.active?.kind==='gesture')seen.add(p.state);
  if(roaming.active?.jog)seen.add('jog');
  assert(Number.isFinite(p.pose.root.yaw+p.x+p.y));
 }
 assert(seen.has('stretch')&&seen.has('purr360')&&seen.has('jog')&&(seen.has('pawLeft')||seen.has('pawRight')));
 console.log('PASS occasional gestures',...seen);
 console.log('PASS horizontal path, cancelled landing, jumps and low activity');
}finally{Math.random=rng}
