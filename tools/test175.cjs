const {Desktop}=require('../web/desktop.cjs');
const assert=require('node:assert/strict');
let seed=175,count=0;
Math.random=()=>((seed=(seed*1664525+1013904223)>>>0)/4294967296);
for(const scale of [.7,.9,1.15,1.45])for(const fps of [30,60,144]){
 for(const length of [22,110,610])for(const out of [false,true]){
  const d=new Desktop();
  let time=1000;
  const frame=()=>d.advance({mode:3,play:3,x:500,y:470,actions:[],time:time+=1000/fps,scale,width:1600,height:900,area:[0,0,1600,900],edges:[]});
  frame();
  const r=d.roam;r.clear();
  if(out){
   r.fetchAt={x:1600,y:470,nx:1,ny:0};r.fetch();r.queue.shift();
  }else{
   r.visible=true;r.placeToy(1070,470,1/fps);r.playBall(false);
  }
  const a=r.queue[0];
  assert(a.pursuit);
  r.x=a.x-length;r.y=a.y;
  const speeds=[];
  do{
   const x=r.x,p=frame();
   assert.equal(p.state,'run');
   const v=(p.x-x)*fps;
   assert(v>=-1e-6&&v<=a.speed+.0001);
   speeds.push(v);
  }while(r.active===a&&speeds.length<fps*20);
  assert(Math.abs(r.x-a.x)<1e-6);
  const peak=Math.max(...speeds);
  assert(speeds[0]<peak*.1&&speeds.at(-1)<peak*.1);
  let falling=false;
  for(let i=1;i<speeds.length;i++){
   const dv=speeds[i]-speeds[i-1];
   if(dv<-.00001)falling=true;
   if(falling)assert(dv<.00001);
  }
  assert(falling);
  count++;
 }
}
console.log('PASS',count,'indoor and offscreen chases with smooth acceleration, braking and exact stopping');
