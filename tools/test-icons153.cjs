const assert=require('node:assert/strict');
const {Desktop,ballRenderer}=require('../web/desktop.cjs');
const draw=ballRenderer();
for(const side of [32,48,96])for(const scale of [.7,1.45]){
 const d=new Desktop();let partial=false,full=false;
 for(let i=0;i<320;i++){
  const p=d.advance({time:1000+1000*i/60,mode:2,play:2,x:470,y:260,width:960,height:540,area:[0,0,960,540],spots:[[102,240,side,side]],scale,actions:[]});
  if(i%3)continue;
  const {x,y,data}=draw(p);
  let count=0;
  for(let n=3;n<data.length;n+=4)if(data[n]>100){
   count++;
   const px=x+((n>>2)%256),py=y+(n>>10);
   if(p.mask)assert(!(px>104&&px<100+side&&py>242&&py<238+side));
  }
  if(p.mask&&p.mask.progress===0)assert.equal(count,0);
  if(p.mask&&p.mask.progress>0&&p.mask.progress<.75&&count>5&&count<Math.PI*p.ball.r*p.ball.r*.75)partial=true;
  if(count>Math.PI*p.ball.r*p.ball.r*.95)full=true;
 }
 assert(partial&&full);assert(d.play.round>0);
}
console.log("PASS concealed, partially occluded, fully out, chase at 3 icon sizes and 2 cat scales")
