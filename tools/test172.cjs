const {Desktop,renderer,ballRenderer}=require('../web/desktop.cjs');
const assert=require('node:assert/strict');
let seed=172;
Math.random=()=>((seed=(seed*1664525+1013904223)>>>0)/4294967296);
const cat=renderer(),yarn=ballRenderer();
function test(scale,nx,ny,power){
 const d=new Desktop();let time=1000;
 const frame=(x=700,y=450,actions=[])=>{
  const p=d.advance({time:time+=1000/60,mode:3,play:3,x,y,actions,area:[60,90,1280,720],width:1740,height:1000,scale,edges:[]});
  assert(Number.isFinite(p.x+p.y+p.pose.head.y));
  return p;
 };
 frame();
 const r=d.roam;
 r.clear();r.wait(20);r.visible=true;r.placeToy(700,450,.02);
 frame(700,450,['yarn']);
 for(let i=1;i<=9;i++){
  const x=700+i*nx*power,y=450+i*ny*power;
  const p=frame(x,y);
  const center=r.play.ball.center();
  assert(Math.hypot(center.x-x,center.y-y)<.01&&p.ball);
 }
 frame(700+10*nx*power,450+10*ny*power,['release']);
 let gone=false,run=false,back=false,off=false,peak=0;
 for(let i=0;i<60*14;i++){
  const last={x:r.x,y:r.y};
  const p=frame();
  assert(!r.tosses.length&&!r.special);
  if(!p.ball)gone=true;
  if(gone&&p.state==='run'&&p.crop){
   run=true;
   peak=Math.max(peak,Math.hypot(p.x-last.x,p.y-last.y)*60/scale);
  }
  if(p.state==='retrieve'){
   const outside=(p.x-700)*nx>640||(p.y-450)*ny>360;
   if(outside&&!off){off=true;cat({...p,size:2*Math.ceil(136*scale)})}
   if(p.ball&&!outside&&r.active===null){
    assert(yarn(p).data.some(Boolean));
    const b=r.play.ball.center();
    assert(b.x>60&&b.x<1340&&b.y>90&&b.y<810);
    assert(Math.hypot(b.x-p.x,b.y-p.y)<60*scale);
    back=true;break;
   }
  }
  if(gone&&!r.queue.length&&!run&&r.active?.kind==='rest'&&r.active.duration===20)break;
  if(!power||power===2){if(i>140)break}
 }
 assert.equal(gone,power>2);
 assert.equal(run,back);assert.equal(run,off);
 assert(peak<270);
 return back;
}
for(const [x,y] of [[1,0],[-1,0],[0,1],[0,-1],[1,.55]]){
 let retrieved=0;
 for(const s of [.7,.9,1.15,1.45]){
  test(s,x,y,0);test(s,x,y,2);
  for(let i=0;i<4;i++)retrieved+=test(s,x,y,30);
 }
 assert(retrieved&&retrieved<16);
 console.log('direction',x,y,'returned',retrieved,'of 16');
}
// Re-grab the ball just as it appears during a return, then change modes.
{
 const d=new Desktop();
 let time=1000;
 const frame=(x,y,actions=[],mode=3)=>d.advance({time:time+=1000/60,mode,play:mode===3?3:0,x,y,actions,area:[0,0,1280,720],width:1280,height:720,scale:1,edges:[]});
 frame(600,300);
 const r=d.roam;
 r.fetchAt={x:1280,y:300,nx:1,ny:0};
 for(let i=0;i<500;i++){
  const p=frame(600,300);
  if(p.ball&&p.state==='retrieve'&&r.play.ball.center().x<1278)break;
 }
 assert.equal(r.active.kind,'retrieve');
 const b=r.play.ball.center();
 frame(b.x,b.y,['yarn']);
 for(let i=0;i<85;i++)frame(800,400);
 assert(Math.abs(r.play.ball.center().x-800)<.01&&r.x<=1231);
 frame(800,400,['release']);
 assert(!r.tosses.length);
 assert(!frame(800,400,[],0).ball);
 assert(!d.roam);
 console.log('PASS interrupt return, capture, release and exit roam');
}
