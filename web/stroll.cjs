'use strict';
const clamp=(v,l,h)=>Math.max(l,Math.min(h,v));
const ease=t=>(t=clamp(t,0,1),t*t*(3-2*t));
const facing=(a,b,t)=>a+Math.atan2(Math.sin(b-a),Math.cos(b-a))*ease(t);
const distance=(a,b)=>Math.hypot(a.x-b.x,a.y-b.y);
const mix=(a,b,t)=>a+(b-a)*t;
const pick=(l,h)=>l+Math.random()*(h-l);

// Offsets in local model space. Hips and chest shift over planted paws before
// takeoff. The hind feet stay loaded after the front feet leave the surface.
// pelvis(z,y), chest(z,y), head(z,y,pitch), front(z,y), rear(z,y), tail lift.
const neutral=[0,0,0,0,0,0,0,0,0,0,0,0];
const rock=[-7,-3,-5,-2,-4,-1,.12,0,0,0,0,.24];
const crouch=[-6,-15,-5,-12,1,-11,.12,0,0,0,0,-.55];
const push=[1,-7,4,0,7,1,.22,6,6,0,0,-.58];
const launch=[-4,-2,4,19,7,18,.28,20,22,-12,0,-.78];
const reach=[-3,0,5,17,8,15,.20,26,21,-21,3,-.85];
const tuck=[1,6,2,1,7,-4,-.14,6,15,12,16,-.54];
const extend=[-3,17,3,-3,8,-9,-.24,16,2,-8,24,.03];
const touch=[-3,15,2,-5,6,-10,-.22,10,0,5,20,.21];
const absorb=[6,1,3,-14,6,-18,-.16,0,0,18,8,.49];
const settle=[10,-10,3,-9,5,-11,-.04,0,0,28,0,.32];
const rebound=[7,-3,2,-2,3,-2,.04,0,0,28,0,.12];
function leapPose(p,t,flight,span){
 const keys=[[0,neutral],[.21,rock],[.47,crouch],[.54,crouch],[.61,push],[.69,launch],
   [.69+flight*.21,reach],[.69+flight*.51,tuck],[.69+flight*.8,extend],[.69+flight,touch],
   [.75+flight,absorb],[.80+flight,settle],[.89+flight,rebound]];
 let i=1;while(i<keys.length-1&&t>keys[i][0])i++;
 const [a,start]=keys[i-1],[b,end]=keys[i],k=ease((t-a)/(b-a));
 const v=start.map((n,j)=>mix(n,end[j],k));
 for(const [part,j] of [['pelvis',0],['chest',2],['head',4],['legFL',7],['legFR',7],['legBL',9],['legBR',9]]){
  p[part].z+=v[j];p[part].y+=v[j+1];
 }
 p.head.pitch+=v[6];p.tail.lift+=v[11];p.tail.curlUp-=.56*ease((t-.36)/.3)*(1-ease((t-flight-.76)/.36));
 for(const leg of ['legFL','legFR','legBL','legBR'])p[leg].curl=clamp(p[leg].y/30,0,.55);
 p.earL.pitch+=v[6]*.7;p.earR.pitch+=v[6]*.7;
 const air=clamp((t-.69)/flight,0,1);
 // A long leap holds extension through the apex. Shift the two ends of the
 // spine apart; keep the skull, eyes, paws and tail cross-sections unchanged.
 const elongate=ease(air/.23)*ease((.88-air)/.24)*(.38+.62*span);
 p.pelvis.z-=10*elongate;p.chest.z+=10*elongate;
 p.head.z+=7*elongate;p.head.y-=3*elongate;
 for(const leg of ['legFL','legFR','legBL','legBR']){
   const front=leg[3]==='F';
   const leading=leg[4]==='L';
   p[leg].z=mix(p[leg].z,front?(leading?64:58):(leading?-50:-56),elongate);
   p[leg].y=mix(p[leg].y,front?(leading?17:13)+(0.48-air)*39:(leading?18:24)+(air-.48)*39,elongate);
   p[leg].curl*=1-elongate;
 }
 p.tail.lift-=.12*elongate;
 p.root.extension=elongate;
 p.shadow.alpha=1-Math.min(1,Math.sin(air*Math.PI)*4);
 return air;
}

// Integrate a smoothstep velocity ramp. Short chases use a lower peak
// speed so there is always room for the cat to slow down before contact.
function planPursuit(a){
 const cruise=a.dist/a.speed;
 const scale=Math.min(1,Math.sqrt(cruise/.7));
 const ramps=Math.max(.42,1.4*scale);
 a.rise=ramps*.54;
 a.fall=ramps-a.rise;
 a.duration=Math.max(ramps,cruise+ramps/2);
 a.peak=a.dist/(a.duration-ramps/2);
}
function pursuitProgress(a,t){
 const integral=u=>u*u*u*(1-u*.5);
 const left=a.duration-t;
 if(t<a.rise)return a.peak*a.rise*integral(t/a.rise)/a.dist;
 if(left<a.fall)return 1-a.peak*a.fall*integral(left/a.fall)/a.dist;
 return a.peak*(t-a.rise/2)/a.dist;
}

class Stroll {
 constructor(play,prev,api){
  this.play=play;this.api=api;this.s=play.start.scale;
  this.x=prev.x;this.y=prev.y;this.yaw=prev.pose.root.yaw;
  this.pose=prev.pose;this.clock=0;this.queue=[];this.step=0;this.nextBall=pick(55,85);
  this.wait(pick(4,7));
 }
 wait(duration){this.queue.push({kind:'rest',duration})}
 walk(x,y,edge){this.queue.push({kind:'walk',x,y,edge})}
 // The window finder has already trimmed hidden sections and left headroom.
 plan(edges){
  const [left,top,w,h]=this.play.area,s=this.s;
  const ball=this.play.ball.center();
  if(this.clock>=this.nextBall){
   const dir=ball.x>this.x?1:-1;
   this.queue.push({kind:'walk',x:ball.x-dir*25*s,y:ball.y+6*s,jog:true,pursuit:true,speed:165*s});
   this.queue.push({kind:'tap',duration:.52,dir});this.wait(pick(12,21));
   this.nextBall=this.clock+pick(65,105);return;
  }
  // Keep the first outing for ledges. Between outings shuffle a small
  // repertoire so one gesture cannot dominate a quiet desktop.
  if(this.clock>15 && this.clock>=(this.nextGesture||0)){
   if(!this.gestures?.length)this.gestures=['stretch','purr360','explore'];
   const name=this.gestures.splice(Math.floor(Math.random()*this.gestures.length),1)[0];
   this.nextGesture=this.clock+pick(40,64);
   const gesture=clip=>this.queue.push({kind:'gesture',clip,duration:this.api.CatClips.clips[clip].duration});
   if(name==='explore'){
    const dir=this.x<left+w/2?1:-1;
    const goal=clamp(this.x+dir*pick(105,195)*s,left+65*s,left+w-65*s);
    const y=clamp(this.y+pick(-38,38)*s,top+105*s,top+h-32*s);
    this.queue.push({kind:'walk',x:goal,y,jog:true});
    this.wait(.35);gesture(dir>0?'pawRight':'pawLeft');
    if(Math.random()<.45){
     this.walk(goal-dir*62*s,y);this.wait(.3);gesture(dir>0?'pawLeft':'pawRight');
    }
   }else gesture(name);
   this.wait(pick(16,28));return;
  }
  let pair=null,single=null,lowest=Infinity,best=Infinity;
  for(const a of edges){
   const [,l,r,y]=a,near=clamp(this.x,l,r);
   if(this.randomEdge&&a!==this.randomEdge)continue;
   const cost=this.randomEdge?0:Math.hypot(near-this.x,y-this.y);
   if(cost<lowest){lowest=cost;single=a}
   for(const b of edges){
    if(a[0]===b[0])continue;
    const dir=(b[1]+b[2])>(l+r)?1:-1;
    let from=dir>0?r:l,to=dir>0?b[1]:b[2];
    const dy=b[3]-y,limit=Math.min(w*.35,140+102*s);
    const gap=(to-from)*dir;
    if(gap< -Math.min(190*s,(r-l)*.45)||gap>limit||Math.abs(dy)>Math.min(36,40*s))continue;
    // Leave room for a walk-up and walk-out even on adjacent windows.
    const extra=Math.max(0,Math.min(limit,205,112+94*s)-gap);
    from-=dir*Math.min(extra*.46,Math.max(0,r-l-95*s));
    to+=dir*Math.min(extra*.54,Math.max(0,b[2]-b[1]-85*s));
    if((to-from)*dir<65*s||Math.min(y,b[3])-top<135*s)continue;
    const approach=clamp(from-dir*155*s,l,r);
    const score=this.randomEdge?Math.random():Math.hypot(approach-this.x,y-this.y)+.12*Math.abs((to-from)*dir-(112+94*s));
    if(score<best){best=score;pair={a,b,dir,from,to,approach}}
   }
  }
  if(pair&&best<Math.max(700*s,w*.68)&&this.clock>=(this.jumpAfter||0)){
   const {a,b,dir,from,to,approach}=pair;
   this.walk(approach,a[3]-6*s,a);
   this.walk(from,a[3]-6*s,a);
   this.queue.push({kind:'jump',x:to,y:b[3]-6*s,edge:b,takeoff:a,dir});
   this.walk(clamp(to+dir*122*s,b[1],b[2]),b[3]-6*s,b);
   this.jumpAfter=this.clock+pick(55,85);
  }else if(single&&lowest<Math.max(410*s,h*.48)){
   const [,l,r,topY]=single;
   const near=clamp(this.x,l,r),dir=near>(l+r)/2?-1:1;
   this.walk(near,topY-6*s,single);
   this.walk(clamp(near+dir*pick(125,245)*s,l,r),topY-6*s,single);
  }else{
   const margin=Math.min(w*.2,72*s),dir=this.x<left+w/2?1:-1;
   const y=clamp(this.y,top+105*s,top+h-32*s);
   this.walk(clamp(this.x+dir*pick(120,260)*s,left+margin,left+w-margin),y);
  }
  this.wait(pick(16,30));
 }
 start(edges){
  if(!this.queue.length)this.plan(edges);
  let a=this.queue.shift();
  if(a.kind==='walk'&&distance(this,a)<2&&this.queue.length)a=this.queue.shift();
  this.active=a;
  a.time=0;a.start=this.pose;a.ox=this.x;a.oy=this.y;a.yaw=this.yaw;
  if(a.kind==='walk'){
   // Only the horizontal leg of the route is supported by this ledge.
   a.onEdge=!!a.edge&&Math.abs(a.oy-(a.edge[3]-6*this.s))<3&&
     a.ox>=a.edge[1]-2&&a.ox<=a.edge[2]+2;
   a.dist=distance(this,a);a.duration=Math.max(.35,a.dist/((a.jog?138:65)*this.s));
   a.target=Math.atan2(a.x-this.x,(a.y-this.y)/.375);
   if(a.pursuit&&a.dist>0)planPursuit(a);
  }else if(a.kind==='jump'){
   // Constant gravity. Solve ascent and descent separately for unequal heights.
   const dx=Math.abs(a.x-this.x);
   a.span=ease((dx-70)/(115+25*this.s));
   const room=Math.min(this.y,a.y)-this.play.area[1]-88*this.s;
   const h=Math.min(room,clamp(dx*.18,22,38));
   a.gravity=Math.min(1680*this.s,8*h/(.39+dx/1250)**2);
   a.v=Math.sqrt(2*a.gravity*(h+Math.max(0,this.y-a.y)));
   a.flight=a.v/a.gravity+Math.sqrt(2*(h+Math.max(0,a.y-this.y))/a.gravity);
   // Quadratic push and braking join constant in-flight speed tangentially.
   a.push=.085;a.brake=.068;
   a.speed=dx/(a.flight+(a.push+a.brake)/2);
   a.duration=.69+a.flight+.2;
  }
 }
 advance(f,dt){
  this.clock+=dt;if(!this.exiting&&!this.toyMotion)this.play.ball.step(dt,false);
  const edges=f.edges||[],{CatPose,CatClips}=this.api;
  if(!this.active)this.start(edges);
  let a=this.active;
  const valid=edge=>!edge||edges.some(e=>e.every((n,i)=>n===edge[i]));
  if(a.onEdge&&valid(a.edge))a.missing=0;
  if(a.onEdge&&!valid(a.edge)){
   const base=a.edge;
   const support=edges.find(e=>(base[0]<0?e[0]<0:e[0]===base[0])&&
    Math.abs(e[3]-base[3])<=3&&this.x>=e[1]-3&&this.x<=e[2]+3);
   if(!support){
    // Freeze the feet until the 350 ms scanner has had time to recheck.
    a.missing=(a.missing||0)+dt;
    if(a.missing<.48)return {x:this.x,y:this.y,rootX:this.x,rootY:this.y,pose:this.pose,
      state:'idle',scale:f.scale,orange:f.orange,lineY:base[0]<0?base[3]:0,ball:this.play.ball.b,area:this.play.area};
    this.queue=[];
    this.wait(.55);this.start(edges);a=this.active;
   }else if(a.x<support[1]||a.x>support[2]){
    // The path ahead was cut short but the cat still has a foothold.
    this.queue=[];this.wait(.55);this.start(edges);a=this.active;
   }
   else a.missing=0;
  }else if((!valid(a.edge)||!valid(a.takeoff))&&(a.kind!=='jump'||a.time<.69)){
   this.queue=[];this.wait(2.5);this.start(edges);a=this.active;
  }
  a.time=Math.min(a.duration,a.time+dt);
  const t=a.time,u=t/a.duration;
  const clip=(name,phase)=>CatClips.clips[name].pose(phase,0);
  let pose=clip('idle',(this.clock%4)/4),state='idle',hit=false;
  if(a.kind==='walk'){
   // Trapezoidal velocity, with the walk cycle driven by distance travelled.
   const q=Math.min(.22,.32/a.duration);
   const progress=v=>v<q?v*v/(2*q*(1-q)):v>1-q?1-(1-v)**2/(2*q*(1-q)):(v-q/2)/(1-q);
   const k=a.rise?pursuitProgress(a,t):progress(u),x=mix(a.ox,a.x,k),y=mix(a.oy,a.y,k);
   this.step+=Math.hypot(x-this.x,(y-this.y)*1.25)/((a.jog?74:40)*this.s);
   this.x=x;this.y=y;this.yaw=facing(a.yaw,a.target,t/.4);
   const weight=a.rise?ease(Math.min(t/a.rise,(a.duration-t)/a.fall)):ease(Math.min(u,1-u)/q);
   state=a.jog?'run':'walk';
   pose=CatPose.lerp(pose,clip(state,this.step%1),weight);
  }else if(a.kind==='gesture'){
   state=a.clip;
   const move=clip(state,u);
   const weight=ease(Math.min(t,a.duration-t)/Math.min(.18,a.duration*.18));
   const rotate=state==='purr360'?(a.turn||1)*2*Math.PI*ease(u):move.root.yaw*weight;
   this.yaw=a.yaw+rotate;
   pose=CatPose.lerp(pose,move,weight);
   if(state.startsWith('paw')&&!a.hit&&u>=.4){a.hit=true;hit=true}
  }else if(a.kind==='jump'){
   const air=leapPose(pose,t,a.flight,a.span);
   this.yaw=facing(a.yaw,a.dir*Math.PI/2,t/.25);
   const lift=t-.69,land=lift-a.flight;
   const push=clamp(1+lift/a.push,0,1),brake=clamp(1-land/a.brake,0,1);
   const runup=.5*a.speed*a.push*push*push;
   const remaining=.5*a.speed*a.brake*brake*brake;
   this.x=land>=0?a.x-a.dir*remaining:a.ox+a.dir*(runup+a.speed*air*a.flight);
   // Keep the loaded feet planted as the torso passes over them.
   if(lift<.09){
    for(const leg of [pose.legBL,pose.legBR])
     leg.z=mix(-17-runup/this.s,leg.z,ease(lift/.09));
   }
   if(land>-.11){
    for(const leg of [pose.legFL,pose.legFR])
     leg.z=mix(leg.z,17+remaining/this.s,ease(1+land/.11));
   }
   const secs=air*a.flight;
   this.y=a.oy-a.v*secs+.5*a.gravity*secs*secs;
   state='jump';
  }else if(a.kind==='tap'){
   this.yaw=facing(a.yaw,a.dir*Math.PI/2,t/.14);
   pose=clip('pawLeft',u);state='pawLeft';
   if(!a.hit&&u>=.4){a.hit=true;hit=true;this.play.kick()}
  }else if(a.duration>8){
   const sit=ease((t-1.6)/.7)*ease((a.duration-t)/.8);
   pose=CatPose.lerp(pose,clip('sit',(t%4)/4),sit);if(sit>.5)state='sit';
  }
  pose.root.yaw=this.yaw;
  if(!pose.root.extension)pose.root.extension=0;
  if(t<.2){
   pose=CatPose.lerp(a.start,pose,ease(t/.2));
   // Unfold the gathered hind legs into the first step without sliding them.
   if(a.kind==='walk' && a.start.legBL.z>8 && a.start.legBR.z>8){
    pose.legBL.y+=8*Math.sin(Math.PI*clamp(t/.155,0,1))**2;
    pose.legBR.y+=8*Math.sin(Math.PI*clamp((t-.045)/.155,0,1))**2;
   }
  }
  this.pose=pose;
  if(t>=a.duration)this.active=null;
  return {x:this.x,y:this.y,rootX:this.x,rootY:this.y,scale:f.scale,orange:f.orange,state,pose,hit,
   lineY:a.onEdge&&a.edge[0]<0?a.edge[3]:0,
   ball:this.play.ball.b,area:this.play.area};
 }
}
module.exports=Stroll;
