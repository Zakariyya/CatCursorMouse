'use strict';
const assert=require('node:assert/strict');
const {Desktop,renderer,ballRenderer}=require('../web/desktop.cjs');
const base={mode:2,x:400,y:420,width:1920,height:1080,scale:.7,area:[0,0,1920,1040],actions:[]};
const f=i=>({...base,time:1000+1000*i/60});
let d=new Desktop(),render=renderer(),draw=ballRenderer();
let pose=d.advance(f(0));
let images=[0,.2,.4,.6,.8].map(t=>Buffer.from(render({...pose,x:400+t,size:192})));
for(let i=1;i<5;i++)assert(!images[i].equals(images[i-1]));
for(let scale of [.7,.9,1.15,1.45]){
 for(let x of [180,1760]){
  d=new Desktop();
  for(let i=0;i<1500;i++){
   let p=d.advance({...f(i),play:2,x,scale});
   if(i===0)assert(!draw(p).data.some(Boolean));
   if(i===Math.ceil((d.play.travel+1.4)*60))assert(draw(p).data.some(Boolean));
   if(d.play.age>d.play.travel+1.8)assert(p.ball.x>=0&&p.ball.x<=1920);
  }
  assert(d.play.round===2 && d.play.stroll);
  assert(d.fx&3);
  assert(!d.advance({...f(1500),play:0,reset:1}).ball);
 }
}
for(let mode of [0,1,2]){
 d=new Desktop();
 for(let i=0;i<200;i++){
  const home=d.play?.home;
  const x=home?home.ex+d.play.nx*70+Math.min(90,Math.max(0,i-60))*(home.ex>960?-3:3):60;
  const y=home?home.ey+d.play.ny*70:770;
  const p=d.advance({...f(i),play:1,mode,x,y,cx:x,cy:y,actions:i===60?['left','yarn']:i===150?['release']:[]});
  if(i===130)assert(d.play.held&&Math.abs(p.ball.x-x)<90);
  if(i===165)assert(!d.play.held);
 }
}
for(const [action,mask] of [['left',1],['right',1],['both',2],['meow',4],['VolumeUp',4]]){
 d=new Desktop();
 for(let i=0;i<100;i++)d.advance({...f(i),actions:i===30?[action]:i===32?['release']:[]});
 assert(d.fx&mask,action);
}
console.log('PASS subpixel pixels, 8 autonomous runs, 3 drag modes, 5 sound events');
