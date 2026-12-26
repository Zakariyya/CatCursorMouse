'use strict';
const Stroll=require('./stroll.cjs');
const create=require('./yarn-core.cjs');
const rand=(a,b)=>a+(b-a)*Math.random(),choose=list=>list[Math.floor(rand(0,list.length))];
const clamp=(v,l,h)=>Math.max(l,Math.min(v,h));
const ease=t=>(t=clamp(t,0,1),t*t*(3-2*t));
const dist=(a,b)=>Math.hypot(a.x-b.x,a.y-b.y);
const sine=Math.sin(22*Math.PI/180),cosine=Math.cos(22*Math.PI/180);
const paw=()=>choose(['pawLeft','pawRight','pawBoth']);
const point=(x,y)=>({x,y});

// Use excursions, not instantaneous speed. A single sweep or small jitter
// can't summon the cat, regardless of the mouse polling rate.
function shaking(trace,now){
 return ['x','y'].some(axis=>{
  let sign=0,peak,first,turns=0,last;
  for(const p of trace){
   if(p.t<now-900)continue;
   const v=p[axis];
   if(peak===undefined){peak=v;continue}
   if(sign*(v-peak)>0)peak=v;
   if(Math.abs(v-peak)>=90){if(!turns)first=p.t;sign=Math.sign(v-peak);peak=v;last=p.t;turns++}
  }
  return turns>=4&&last-first>=260&&now-last<125;
 });
}
function launch(trace,now){
 const at=age=>trace.find(p=>p.t>=now-age)||trace.at(-1);
 const a=at(140),b=at(65),c=trace.at(-1);
 const velocity=(p,q,k)=>(q[k]-p[k])*1000/Math.max(12,q.t-p.t);
 const v=point(velocity(b,c,'x'),velocity(b,c,'y'));
 const speed=Math.hypot(v.x,v.y);
 if(speed<55)return point(0,0);
 const accel=(speed-Math.hypot(velocity(a,b,'x'),velocity(a,b,'y')))/Math.max(.02,(c.t-a.t)/2000);
 const gain=Math.min(3400/speed,.82+clamp(accel/35000,-.26,.68));
 return point(v.x*gain,v.y*gain);
}
class Roam extends Stroll{
 constructor(f,api){
  const [l,t,w,h]=f.area,s=f.scale,ball=create();
  ball.bounds(l,w,t,t+h,Math.max(.85,s),true);
  super({area:f.area,start:f,ball},{x:f.x,y:f.y,pose:api.CatClips.clips.idle.pose(0,0)},api);
  this.left=l;this.right=l+w;this.top=t;this.bottom=t+h;
  this.x=this.limitX(f.x);this.y=this.limitY(f.y);
  this.queue=[];this.trace=[];this.block=0;this.avoid=0;this.tosses=[];this.threshold=Math.floor(rand(5,11));
  this.tossWeight=0;this.lastToss=f.time;
  this.depart();this.nextVoice=this.delay();this.nextHunt=this.delay();
 }
 limitX(x){return clamp(x,this.left+49*this.s,this.right-49*this.s)}
 limitY(y){return clamp(y,this.top+82*this.s,this.bottom-24*this.s)}
 delay(){return 100-240*Math.log(1-Math.random())}
 clear(){this.queue=[];this.active=null}
 depart(){
  let x,y;
  for(let i=0;i<16;i++){
   const a=rand(0,Math.PI*2),r=rand(170,510)*this.s;
   x=this.limitX(this.x+r*Math.cos(a));y=this.limitY(this.y+r*Math.sin(a));
   if(dist(this,{x,y})>110*this.s)break;
  }
  this.queue.push({kind:'walk',x,y,jog:Math.random()<.35});
 }
 clip(clip){this.queue.push({kind:'gesture',clip,duration:this.api.CatClips.clips[clip].duration})}
 nap(){
  for(const clip of ['lieDown','sleep','wake'])
   this.queue.push({kind:'nap',clip,duration:clip==='sleep'?rand(45,120):this.api.CatClips.clips[clip].duration});
 }
 findBall(){
  const dir=Math.random()<.5?1:-1;
  let y=rand(this.top+95*this.s,this.bottom-45*this.s);
  const x=dir>0?this.right:this.left;
  // Sometimes go straight to it, sometimes investigate several false leads.
  for(let n=Math.floor(5*Math.random()**2);n>0;n--){
   y=this.limitY(y+rand(-250,250));
   this.walk(this.limitX(x-dir*rand(35,180)*this.s),y);
   if(Math.random()<.72)this.clip(paw());
   this.wait(rand(.15,1.45));
  }
  y=rand(this.top+100*this.s,this.bottom-50*this.s);
  this.queue.push({kind:'walk',x:this.limitX(x),y,jog:true});
  this.queue.push({kind:'pull',dir,x,y,duration:rand(1.05,1.85),reach:rand(102,184)*this.s});
 }
 playBall(out){
  const b=this.play.ball.center(),s=this.s;
  let dir=b.x<(this.left+this.right)/2?-1:1;
  if(!out&&b.x>this.left+116*s&&b.x<this.right-116*s)dir=choose([-1,1]);
  const x=this.limitX(b.x-dir*44*s),y=clamp(b.y+6*s,this.top+49*s,this.bottom-16*s);
  this.queue.push({kind:'walk',x,y,jog:true,pursuit:true,speed:rand(175,305)});
  this.queue.push({kind:'bat',dir,out,duration:.52,clip:paw()});
 }
 plan(edges){
  if(this.exiting||this.toyMotion){this.wait(.4);return}
  if(this.visible&&this.now-this.touch>=this.timeout){this.playBall(true);return}
  if(this.playAgain&&this.visible&&!this.exiting){this.playAgain=false;this.playBall(false);return}
  if(this.chatter&&this.clock>=this.nextVoice){this.clip('meow');this.nextVoice=this.clock+this.delay();return}
  if(this.clock>=this.nextHunt&&this.clock>this.avoid){
   this.queue.push({kind:'hunt',duration:rand(4,9)});this.nextHunt=this.clock+this.delay();return;
  }
  const p=Math.random();
  if(p<.18)this.nap();
  else if(p<.34){
   if(this.visible)this.playBall(false);else this.findBall();
  }else if(p<.6&&edges.length){
   // Select an edge before scoring its jump neighbours to vary the route.
   this.nextBall=this.nextGesture=Infinity;
   const windows=edges.filter(edge=>edge[0]>=0);
   this.randomEdge=choose(windows.length&&Math.random()<.45?windows:edges);
   super.plan(edges);
   this.queue.pop();
  }else if(p<.68)this.depart();
  else if(p<.77)this.clip(paw());
  else if(p<.84)this.clip('stretch');
  else if(p<.91)this.clip('purr360');
  else this.queue.push({kind:'walk',x:this.limitX(rand(this.left,this.right)),y:this.limitY(rand(this.top,this.bottom)),jog:true});
  this.wait(rand(.38,6.8));
 }
 start(edges){
  super.start(edges);
  const a=this.active;
  if(a.kind==='walk'&&!a.pursuit&&(a.speed||a.dist>380)){
   a.jog=true;a.duration=Math.max(.24,a.dist/(a.speed||245));
  }
  if(a.kind==='pull'){
   const ball=this.play.ball,b=ball.b;
   ball.carry(a.x+a.dir*(b.r+6),(a.y-6*this.s+b.r*cosine)/sine,.02);
   for(const p of b.tail){p.x=b.x;p.z=b.z}
   this.visible=true;
  }
 }
 sample(f){
  const trace=this.trace;
  for(const [x,y,t] of f.samples||[])if(!trace.length||t>trace.at(-1).t)trace.push({x,y,t});
  trace.push({x:f.x,y:f.y,t:f.time});
  while(trace.length>1&&trace[0].t<f.time-920)trace.shift();
 }
 // Yarn movement is independent of the cat's drag/throw history. Work in
 // screen pixels here, converting to the yarn rig's ground plane on carry.
 placeToy(x,y,dt){
  const ball=this.play.ball,b=ball.b;
  ball.carry(x,(y+b.r*cosine)/sine,dt);
  ball.step(dt,true);b.vx=b.vz=0;
 }
 grabToy(f){
  const center=this.play.ball.center();
  const near=dist(f,center)<=this.play.ball.b.r+5;
  this.toyMotion={held:true,dx:near?center.x-f.x:0,dy:near?center.y-f.y:0};
  this.trace=this.trace.slice(-1);
  this.exiting=null;this.playAgain=false;this.touch=f.time;
  if(this.active?.kind==='jump')this.queue=[];
  else if(!this.special){
   this.clear();
   const x=this.limitX(this.x),y=this.limitY(this.y);
   if(Math.hypot(x-this.x,y-this.y)>2)this.queue.push({kind:'walk',x,y,crop:true});
   this.wait(.3);
  }
 }
 moveToy(f,dt){
  const m=this.toyMotion;
  if(!m)return;
  this.touch=f.time;
  if(m.held){
   this.placeToy(clamp(f.x+m.dx,this.left,this.right),clamp(f.y+m.dy,this.top,this.bottom),dt);
   if(!f.actions.includes('release'))return;
   const v=launch(this.trace,f.time);
   this.trace=[];this.block=this.clock+.35;
   m.held=false;m.vx=v.x;m.vy=v.y;
  }
  const b=this.play.ball,old=b.center(),r=b.b.r;
  const speed=Math.hypot(m.vx,m.vy),slow=Math.exp(-1.85*dt);
  const x=old.x+m.vx*(1-slow)/1.85,y=old.y+m.vy*(1-slow)/1.85;
  m.vx*=slow;m.vy*=slow;
  if(!m.exit){
   // Find the first side crossed, including diagonal throws near corners.
   let first=Infinity;
   for(const [nx,ny,gap] of [[1,0,this.right-old.x],[-1,0,old.x-this.left],[0,1,this.bottom-old.y],[0,-1,old.y-this.top]]){
    const toward=(x-old.x)*nx+(y-old.y)*ny;
    if(toward<=0||gap>toward||gap/toward>=first)continue;
    first=gap/toward;
    m.exit={nx,ny,x:old.x+first*(x-old.x),y:old.y+first*(y-old.y)};
   }
  }
  this.placeToy(x,y,dt);
  if(m.exit){
   const e=m.exit;
   if((x-e.x)*e.nx+(y-e.y)*e.ny>=r+6||speed<80){
    this.visible=false;this.toyMotion=null;
    if(Math.random()<.58)this.fetchAt=e;
   }
  }else if(speed<36)this.toyMotion=null;
 }
 fetch(){
  const {x,y,nx,ny}=this.fetchAt,s=this.s;
  this.fetchAt=null;
  const bx=nx?x:this.limitX(x),by=ny?y:this.limitY(y);
  this.clear();
  this.wait(rand(.12,.45));
  this.queue.push({kind:'walk',jog:true,pursuit:true,speed:rand(162,206)*s,
   x:bx+nx*34*s,y:by+ny*34*s,crop:true});
  this.queue.push({kind:'retrieve',nx,ny,duration:rand(1.7,2.25),reach:rand(185,238)*s});
 }
 retrieve(a,u,dt,clip){
  const s=this.s,turn=ease(u/.2),k=ease((u-.22)/.78);
  const angle=Math.atan2(a.nx,a.ny)-a.yaw;
  this.yaw=a.yaw+Math.atan2(Math.sin(angle),Math.cos(angle))*turn;
  this.x=a.ox-a.nx*a.reach*k;this.y=a.oy-a.ny*a.reach*k;
  const p=clip('pawBoth',.42+.035*Math.sin(u*19));
  const legs=clip('walk',1-(k*a.reach/(42*s))%1);
  p.legBL=legs.legBL;p.legBR=legs.legBR;p.root.yaw=this.yaw;
  // Keep the ball between the projected forepaws on all four sides.
  const rig=this.api.CatRig,bones=rig.solve(p);
  const l=rig.project(bones.legFL.toe),r=rig.project(bones.legFR.toe);
  const x=this.x+(l.x+r.x)*s/2,y=this.y+(l.y+r.y)*s/2;
  if(!this.visible){
   if(u<.2)return p;
   this.visible=true;
   for(const pt of this.play.ball.b.tail){pt.x=x;pt.z=y/sine}
  }
  this.placeToy(x,y,dt);this.touch=this.now;
  if(u===1)this.wait(rand(.5,1.3));
  return p;
 }
 input(f){
  this.sample(f);
  for(const key of f.actions){
   if(key==='yarn'&&this.visible){this.grabToy(f);continue}
   if(key==='grab'){
    this.clear();this.grip={x:this.x-f.x,y:this.y-f.y};this.trace=this.trace.slice(-1);
    this.special='drag';this.finish=null;this.rotation=0;
   }else if(key==='toss'&&this.special==='drag'){
    this.v=launch(this.trace,f.time);this.trace=[];
    this.special='roll';
    this.block=this.clock+1;
    if(this.rotation>.06||Math.hypot(this.v.x,this.v.y)>55){
     // The threshold counter resets per round. Recent intensity survives it,
     // and decays in real time even when rendering is briefly delayed.
     this.tossWeight=Math.min(8,1+this.recentWeight(f.time));
     this.lastToss=f.time;
     this.tosses=this.tosses.filter(t=>f.time-t<=45000);
     this.tosses.push(f.time);
     if(this.clock<this.avoid)this.avoid=Math.max(this.avoid,this.clock+22);
     if(this.tosses.length>=this.threshold){
      this.avoid=this.clock+rand(22,42);
      this.tosses=[];this.threshold=Math.floor(rand(5,11));
     }
    }
   }else if(this.api.CatClips.clips[key]&&this.special!=='drag'){
    this.special=null;this.clear();
    if(key==='sleep')this.nap();else this.clip(key);
   }
  }
  if(this.special||this.toyMotion?.held||this.active?.crop||this.queue[0]?.kind==='retrieve'||this.active?.kind==='retrieve')return;
  if(this.clock>this.block&&shaking(this.trace,f.time)){
   this.clear();this.special='chase';this.chaseAt=this.clock;
   this.side=f.x<(this.left+this.right)/2?-1:1;
   return;
  }
  if(this.clock>=this.avoid||this.clock<=this.block||this.active?.kind==='jump')return;
  const speed=this.approach(f);
  if(this.active?.kind==='escape'){
   // An accelerating pointer can turn an ongoing jog into a sprint.
   if(speed>0)this.pace(this.active,speed);
  }else if(speed>0)this.escape(f,speed);
 }
 recentWeight(now){
  return this.tossWeight*Math.exp(-Math.max(0,now-this.lastToss)/14000);
 }
 approach(f){
  // Measure only cursor motion toward the current cat position. The cat
  // walking past a stationary pointer must never trigger a flight response.
  const d=dist(f,this);
  if(d>225*this.s)return 0;
  const rate=ms=>{
   const old=this.trace.find(p=>p.t>=f.time-ms);
   return !old||f.time-old.t<24?0:(dist(old,this)-d)*1000/(f.time-old.t);
  };
  // Catch a sudden flick after a pause without amplifying slow hand jitter.
  const sustained=rate(100),burst=rate(52);
  const closing=burst>=380?Math.max(sustained,burst):sustained;
  return closing>=14&&d<=this.s*(115+Math.min(110,closing*.12))?closing:0;
 }
 pace(a,speed){
  a.peak=Math.max(a.peak,speed);
  const fast=a.peak>=380;
  const u=fast?clamp((a.peak-380)/1150,0,1):clamp(a.peak/380,0,1);
  // One draw per escape, not per frame. A jog can upgrade mid-stride.
  a.sprint=fast&&a.roll<a.chance;
  const run=a.sprint?660+150*u+210*a.heat:(420+140*u)*(1+.28*a.heat);
  a.speed=(fast?run:108+55*u)*a.variation*this.s;
  const reach=a.sprint?410+140*u+110*a.heat:275+106*u+65*a.heat;
  const length=(fast?reach:92+58*u)*a.range*this.s;
  a.distance=Math.min(a.room,length);
  a.fast=fast;
 }
 escape(f,speed){
  // Prefer paths away from the mouse. At a wall, try both tangents before
  // considering an inward route, keeping the whole stride on the monitor.
  const bearing=Math.atan2(this.y-f.y,this.x-f.x)+rand(-.55,.55);
  const heat=clamp(this.recentWeight(f.time)/5.5,0,1);
  const a={kind:'escape',heat,roll:Math.random(),chance:.14+.72*heat,
   variation:rand(.9,1.1),range:rand(.84,1.2),peak:0,
   velocity:0,travel:0,room:Infinity};
  this.pace(a,speed);
  let best=-Infinity;
  for(let i=0;i<24;i++){
   const angle=bearing+i*Math.PI/12,dx=Math.cos(angle),dy=Math.sin(angle);
   const room=Math.min(
    ((dx>0?this.right-49*this.s:this.left+49*this.s)-this.x)/(dx||1e-8),
    ((dy>0?this.bottom-24*this.s:this.top+82*this.s)-this.y)/(dy||1e-8));
   if(room<40*this.s)continue;
   const score=2*Math.min(1,room/a.distance)+Math.cos(angle-bearing);
   if(score>best){best=score;Object.assign(a,{dx,dy,room})}
  }
  if(best===-Infinity)return;
  this.pace(a,speed);
  const angle=Math.atan2(a.dx,a.dy/.375)-this.yaw;
  a.turn=Math.atan2(Math.sin(angle),Math.cos(angle));
  a.windup=a.fast?.055+.025*Math.abs(a.turn):.075+.045*Math.abs(a.turn);
  this.clear();this.queue.push(a);
 }
 runAway(a,dt,idle,clip){
  a.time+=dt;
  const turn=ease(a.time/a.windup),s=this.s;
  this.yaw=a.yaw+a.turn*turn;
  if(turn<1){
   const p=this.api.CatPose.lerp(a.start,idle,turn);
   const crouch=Math.sin(Math.PI*turn);
   p.chest.y-=5*crouch;p.pelvis.y-=4*crouch;p.head.y-=5*crouch;
   return p;
  }
  const remaining=a.distance-a.travel;
  const brake=(a.sprint?5200:a.fast?3400:1550)*s;
  const thrust=(a.sprint?6400:a.fast?3700:850)*s;
  // Allow for travel during this frame as well as the stopping distance.
  const half=brake*dt/2;
  const safe=Math.sqrt(Math.max(0,half*half+2*brake*remaining-2*half*a.velocity))-half;
  const next=clamp(safe,0,Math.min(a.speed,a.velocity+thrust*dt));
  const step=Math.min(remaining,(a.velocity+next)*dt/2);
  a.velocity=next;a.travel+=step;
  this.x=a.ox+a.dx*a.travel;this.y=a.oy+a.dy*a.travel;
  // Lengthen the stride as speed rises so the gallop remains readable.
  const stride=74+Math.max(0,next/s-325)*.11;
  this.step+=step/(stride*s);
  const weight=ease(Math.min(next/(90*s),remaining/(10*s)));
  const pose=this.api.CatPose.lerp(idle,clip('run',this.step%1),weight);
  const gallop=ease((next/s-330)/570);
  const stretch=gallop*ease((pose.legFL.z-pose.legBL.z-12)/57);
  pose.root.extension=stretch*.65;
  pose.pelvis.z-=6*stretch;pose.chest.z+=6*stretch;
  pose.head.z+=7*stretch;pose.head.y-=5*gallop;
  pose.tail.lift-=.45*gallop;
  for(const name of ['legFL','legFR','legBL','legBR']){
   pose[name].z+=(name[3]==='F'?13:-13)*stretch;
  }
  if(remaining-step<.01){this.active=null;this.block=this.clock+rand(.12,.32);this.wait(rand(.6,1.7))}
  return pose;
 }
 move(x,y,speed,dt){
  const dx=x-this.x,dy=y-this.y,d=Math.hypot(dx,dy),k=Math.min(1,speed*dt/Math.max(.01,d));
  if(d>2)this.yaw=Math.atan2(dx,dy/.375);
  this.x+=dx*k;this.y+=dy*k;this.step+=d*k/(74*this.s);
  return d*(1-k);
 }
 roll(dt){
  const v=this.v,s=this.s;

  const speed=Math.hypot(v.x,v.y),decay=Math.exp(-2.45*dt);
  const travel=speed*(1-decay)/2.45;
  this.rotation+=travel/(124*s);
  this.yaw=speed?Math.atan2(v.x,v.y):this.yaw;
  for(const [axis,lo,hi] of [['x',this.left+43*s,this.right-43*s],['y',this.top+57*s,this.bottom-20*s]]){
   this[axis]+=v[axis]*(1-decay)/2.45;
   const wall=clamp(this[axis],lo,hi);
   if(this[axis]!==wall){
    if((this[axis]-wall)*v[axis]>0)v[axis]*=-1;
    this[axis]=clamp(2*wall-this[axis],lo,hi);
   }
   v[axis]*=decay;
  }
  if(speed<44){
   if(!this.finish)this.finish={from:this.rotation,t:0};
   const end=this.finish;end.t+=dt;
   this.rotation=end.from+(Math.ceil(end.from)-end.from)*ease(end.t/.24);
   if(end.t>=.24){this.special=null;this.finish=null;this.depart()}
  }
  return this.rotation%1;
 }
 bite(p,f){
  const dir=this.side;
  p.head.y=34;p.head.z=32;p.head.pitch=-.24;p.head.yaw=-dir*.42;
  p.chest.y=20;p.mouth.open=.42;p.eyes.open=.74;
  p.legFL.z=p.legFR.z=34;p.legFL.y=p.legFR.y=10;
  p.root.yaw=this.yaw=dir*1.12;
  const rig=this.api.CatRig,b=rig.solve(p),mouth={};
  for(const k of ['x','y','z'])mouth[k]=b.head[k]+19*b.headAxes.z[k]-8*b.headAxes.y[k];
  const m=rig.project(mouth);
  this.x=f.x-m.x*this.s;this.y=f.y-m.y*this.s;
 }
 advance(f,dt){
  this.now=f.time;this.timeout=(f.unused||300)*1000;this.chatter=f.chatter;
  this.input(f);
  this.moveToy(f,dt);
  if(this.fetchAt&&!this.special&&this.active?.kind!=='jump')this.fetch();
  const edges=f.edges||[],ball=this.play.ball,b=ball.b,s=this.s;
  const clip=(name,u)=>this.api.CatClips.clips[name].pose(u,0);
  if(this.exiting){
   const {dir,x,t}=this.exiting;
   const elapsed=(f.time-t)/1000;
   ball.carry(x+dir*elapsed*720,b.z,dt);
   if(elapsed>1.8||b.x<this.left-120||b.x>this.right+120){
    this.visible=false;this.exiting=null;
   }
  }
  if(!this.special&&!this.active)this.start(edges);
  const a=this.active;
  if(!this.special&&['gesture','walk','rest','jump'].includes(a.kind)){
   const result=super.advance(f,dt);
   if(!this.visible)result.ball=null;
   if(a.crop)result.crop=true;
   if(a.clip==='meow'&&!a.called&&a.time>.25){result.voice=true;a.called=true}
   return result;
  }
  this.clock+=dt;
  let state=this.special||a.kind,p=clip('idle',this.clock%4/4),hit=false;
  if(!this.exiting&&!this.toyMotion&&state!=='pull'&&state!=='retrieve')ball.step(dt,false);
  if(state==='escape'){
   state='run';p=this.runAway(a,dt,p,clip);
  }else if(state==='drag'){
   const x=this.limitX(f.x+this.grip.x),y=this.limitY(f.y+this.grip.y);
   const length=Math.hypot(x-this.x,y-this.y);
   if(length>1)this.yaw=Math.atan2(x-this.x,y-this.y);
   this.rotation+=length/(124*s);
   this.x=x;this.y=y;
   p=clip('roll',this.rotation%1);p.shadow.alpha=0;
  }else if(state==='roll'){
   p=clip('roll',this.roll(dt));
  }else if(state==='chase'||state==='bite'){
   if(state==='chase'){
    const d=this.move(f.x-this.side*32*s,f.y+24*s,Math.max(1450,2.1*(this.right-this.left)),dt);
    state='run';p=clip('run',this.step%1);
    if(d<48*s||this.clock-this.chaseAt>.85){
     this.special=state='bite';this.lastShake=this.clock;
    }
   }
   if(state==='bite'){
    p=clip('idle',this.clock%1);this.bite(p,f);
    if(shaking(this.trace,f.time))this.lastShake=this.clock;
    if(this.clock-this.lastShake>.24){
     this.x=this.limitX(this.x);this.y=this.limitY(this.y);
     this.special=null;this.clear();this.clip('spinFall');this.depart();
     this.block=this.clock+4.4;this.trace=[];
    }
   }
  }else{
   a.time+=dt;
   const u=clamp(a.time/a.duration,0,1);
   if(state==='retrieve'){
    p=this.retrieve(a,u,dt,clip);
   }else if(state==='nap'){
    state=a.clip;p=clip(state,state==='sleep'?(a.time/3.6)%1:u);
   }else if(state==='hunt'){
    const dir=f.x>this.x?1:-1;
    const d=this.move(this.limitX(f.x-dir*46*s),this.limitY(f.y+6*s),185*s,dt);
    state=d>5?'run':'idle';if(d>5)p=clip('run',this.step%1);
    if(d<7&&dist(this,f)<62*s){
     this.yaw=dir*Math.PI/2;this.clip(paw());this.active=null;
    }
   }else if(state==='pull'){
    const k=ease((u-.24)/.76);
    this.yaw=a.yaw+Math.atan2(Math.sin(a.dir*Math.PI/2-a.yaw),Math.cos(a.dir*Math.PI/2-a.yaw))*ease(u/.22);
    this.x=a.ox-a.dir*a.reach*k;
    p=clip('pawBoth',.4*ease(u/.22)+.04*Math.sin(10*u));
    const bx=a.x+a.dir*((b.r+6)*(1-ease(u/.24))-a.reach*k);
    ball.carry(bx,b.z,dt);ball.step(dt,true);this.touch=f.time;
    b.vx=b.vz=0;
    if(u===1){b.vx=-a.dir*rand(35,105);this.queue.unshift({kind:'rest',duration:.35});}
   }else if(state==='bat'){
    this.yaw=a.yaw+Math.atan2(Math.sin(a.dir*Math.PI/2-a.yaw),Math.cos(a.dir*Math.PI/2-a.yaw))*ease(u/.27);
    state=a.clip;p=clip(state,u);
    if(!a.hit&&u>=.4){
     a.hit=true;
     if(dist(this,ball.center())<70*s){
      this.touch=f.time;hit=true;
      if(a.out)this.exiting={dir:a.dir,x:b.x,t:f.time};
      else {ball.push(a.dir*rand(150,335),rand(-100,100),rand(35,90));if(Math.random()<.54)this.playAgain=true}
     }else this.playAgain=true;
    }
   }
   if(u===1)this.active=null;
  }
  p.root.yaw=this.yaw;this.pose=p;
  return {x:this.x,y:this.y,pose:p,state,crop:state==='retrieve',scale:s,orange:f.orange,hit,ball:this.visible?b:null,area:this.play.area};
 }
}
module.exports=Roam;
