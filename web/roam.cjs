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
const wrap=a=>Math.atan2(Math.sin(a),Math.cos(a));
const looks=[
 // gaze radius, chance of exploring, recovery pace, playfulness
 {radius:245,explore:.22,pace:1.04,play:.11,curiosity:.55},
 {radius:310,explore:.37,pace:1.25,play:.19,curiosity:.85},
 {radius:170,explore:.10,pace:.85,play:.06,curiosity:.30}
];

// Keep both hind toes planted. The front paws hit before the sternum
// bottoms out. Incoming velocity at contact is deliberately non-zero.
function shadowPose(p,t){
 const ramp=(a,b)=>ease((t-a)/(b-a));
 const load=ramp(0,.14)-ramp(.14,.29);
 const drop=clamp((t-.53)/.135,0,1)**2;
 const lift=ramp(.14,.31)-drop;
 const compression=ramp(.61,.73)-ramp(.73,.88);
 const bounce=ramp(.73,.88)-ramp(.88,1.08);
 const stare=ramp(.29,.48)-ramp(.9,1.23);
 const reach=ramp(.16,.33)-ramp(.54,.665);
 p.pelvis.y-=7*load+3*lift+3*compression;
 p.pelvis.z-=4*load+5*lift;
 p.chest.y+=20*lift-8*load-14*compression+3*bounce;
 p.head.y+=19*lift-7*load-17*compression+2*bounce-4*stare;
 p.head.z+=7*stare;p.head.pitch+=-.13*lift+.77*stare;
 p.eyes.lookY=stare;p.eyes.open*=1-.88*(ramp(.63,.67)-ramp(.69,.78));
 for(const leg of [p.legFL,p.legFR]){
  leg.y=26*lift;leg.z+=15*reach;leg.curl=.67*lift;
 }
 p.tail.lift+=-.78*(ramp(.17,.37)-ramp(.58,.8))+.43*(ramp(.63,.82)-ramp(.82,1.22));
 p.earL.pitch+=.35*compression;p.earR.pitch+=.35*compression;
 p.shadow.scale+=.1*compression;
 return p;
}

// Look for repeated strokes between two small regions. Use axis extrema
// only to find candidates; evaluate the strokes in both dimensions.
function shaking(trace,now,since=-Infinity){
 for(const axis of ['x','y']){
  let sign=0,peak;
  const turns=[];
  for(const p of trace){
   if(p.t<now-820||p.t<=since)continue;
   if(!peak){peak=p;continue}
   const delta=p[axis]-peak[axis];
   if(sign*delta>0){peak=p;continue}
   if(Math.abs(delta)>=(sign?34:70)){
    turns.push(peak);sign=Math.sign(delta);peak=p;
   }
  }
  if(turns.length<5)continue;
  turns.push(peak);
  // A turn may have just started. Also check the last completed stroke.
  for(let end=turns.length-1;end>=Math.max(5,turns.length-2);end--){
   const last=turns[end],first=turns[end-5],duration=last.t-first.t;
   if(now-last.t>95||duration<255||duration>800)continue;
   let shortest=Infinity,longest=0,total=0,minMs=Infinity,maxMs=0,drift=0;
   for(let j=end-4;j<=end;j++){
    const a=turns[j-1],b=turns[j],length=dist(a,b),ms=b.t-a.t;
    shortest=Math.min(shortest,length);longest=Math.max(longest,length);
    minMs=Math.min(minMs,ms);maxMs=Math.max(maxMs,ms);total+=length;
    if(j>end-4)drift=Math.max(drift,dist(b,turns[j-2]));
   }
   if(shortest<90||longest>shortest*2.35||minMs<32||maxMs>205||maxMs>minMs*3)continue;
   if(total/duration<.95||drift>total*.095)continue;
   const startMate=turns[end-4],endMate=turns[end-1];
   const centerDrift=Math.hypot(first.x+startMate.x-last.x-endMate.x,
     first.y+startMate.y-last.y-endMate.y)/2;
   if(centerDrift>total*.075)continue;
   // Reject loops and bent paths whose extrema resemble a straight shake.
   let path=0,prev=first;
   for(const p of trace){
    if(p.t<=first.t||p.t>last.t)continue;
    path+=dist(prev,p);prev=p;
   }
   if(path<=total*1.25)return true;
  }
 }
 return false;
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
 // Rehearse on an isolated actor. No real notifications, throws, bond or toy state.
 static rehearsal(key,f,api,origin){
  const s=f.scale,area=f.play===3?f.area:[0,0,f.width,f.height];
  const r=new Roam({...f,area,x:origin?.x??f.x,y:origin?.y??f.y},api);
  r.clear();r.demo=key;r.home=r.x;r.baseY=r.y;
  if(origin?.pose){r.pose=origin.pose;r.yaw=r.pose.root.yaw}
  const d=r.dir=r.x<(r.left+r.right)/2?1:-1;
  const x=n=>r.limitX(r.home+d*n*s),y=r.y;
  const move=(n,speed)=>r.queue.push({kind:'walk',x:x(n),y,speed:speed&&speed*s});
  const hold=(kind,duration,extra)=>r.queue.push({kind,duration,...extra});
  const icon={x:x(-90),y:y+12*s};
  const listen=()=>hold('listen',.76,{target:d*1.17});
  const peek=()=>hold('peek',1.25,{icon});
  const sniff=style=>hold('notify',style==='nap'?4.4:2,{alert:{reaction:style},yawGoal:d*1.1});
  switch(key){
   case 'shadow':r.shadow();break;
   case 'look':r.wait(2.2);break;
   case 'catch':move(95,200);hold('nip',.78);break;
   case 'hunt':move(112,155);r.clip('pawLeft');break;
   case 'lift':hold('lift',1.45);break;
   case 'throw':hold('tumble',1.12);break;
   case 'bounce':hold('tumble',1.38,{bounce:true});break;
   case 'dodge':move(116,139);break;
   case 'flee':move(195,300);break;
   case 'glance':move(46);peek();break;
   case 'runningCall':move(206,184);break;
   case 'stoppedCall':move(123,195);r.clip('meow');break;
   case 'again':move(105,185);peek();move(212,224);break;
   case 'search':case 'icon':if(key==='icon')move(57);sniff('sniff');r.clip('pawBoth');break;
   case 'fetch':case 'pull':if(key==='fetch')move(108,192);hold('back',1.17);break;
   case 'bat':case 'strike':if(key==='bat')move(69,145);r.clip(key==='bat'?'pawLeft':'pawBoth');r.wait(.64);break;
   case 'toss':r.wait(1.95);break;
   case 'fade':move(100,105);hold('back',1.17);r.wait(.5);break;
   case 'lost':hold('lost',2.62,{exit:{x:x(160),y}});break;
   case 'walk':move(122);break;
   case 'run':move(160,207);break;
   case 'twitch':hold('nap',2.5,{clip:'sleep'});break;
   case 'ledge':move(148);break;
   case 'probe':move(75);sniff('sniff');break;
   case 'alarm':hold('startle',.35);move(171,245);break;
   case 'halt':move(41);r.wait(.55);break;
   case 'jump':hold('jump',0,{x:x(157),y,dir:d});break;
   case 'explore':listen();move(135,167);r.clip('pawRight');break;
   case 'listen':listen();break;
   case 'tap':case 'nap':case 'pounce':case 'sniff':sniff(key);break;
   case 'peek':move(60);peek();move(117);break;
   default:if(!Object.hasOwn(api.CatClips.clips,key))return null;r.clip(key);
  }
  r.wait(.24);
  return r;
 }
 rehearse(f,dt){
  const key=this.demo,d=this.dir,s=this.s,t=this.clock;
  const gaze=key==='look'||key==='twitch'?Math.sin(t*4.8)*82:130*d;
  const input={...f,x:this.x+gaze*s,y:this.y+(key==='look'?-44-88*Math.sin(t*3):22)*s,actions:[],samples:[],edges:[],chatter:true,operating:true};
  const frame=this.advance(input,dt),a=this.active;
  if(key==='runningCall'&&frame.state==='run'){
   this.call??={cry:{elapsed:0}};
   frame.voice=this.runningCry(this.call,frame.pose,dt,(k,u)=>this.api.CatClips.clips[k].pose(u,0));
  }
  if(['pull','fetch','bat','strike','toss','fade','search','icon'].includes(key)){
   const strike=key==='strike',tap=strike||key==='bat',back=key==='pull'||key==='fetch';
   const swing=frame.state.startsWith('paw');
   if(tap&&swing&&!this.contact&&frame.hit)this.contact=this.clock;
   const travel=this.contact?ease((this.clock-this.contact)/.65):0;
   let dx=42,alpha=1;
   if(tap)dx+=(strike?95:51)*travel+(swing||this.contact?0:Math.abs(this.home+69*d*s-this.x)/s);
   else if(back)alpha=frame.state==='run'?0:1;
   else if(key==='toss')dx=18+100*ease(t/1.26);
   else if(key==='fade'){
    dx=144-(this.x-this.home)*d/s;
    alpha=ease((148-dx)/96)*(1-ease((t-2.18)/.5));
   }
   else alpha=swing||frame.state==='idle'?1:0;
   if(key==='toss')frame.pose.head.pitch+=.38*Math.sin(Math.PI*ease(t/2));
   this.placeToy(frame.x+dx*d*s,frame.y+2*s,dt);
   frame.demoBall={...this.play.ball.b};frame.demoAlpha=alpha;
  }
  return frame;
 }
 constructor(f,api){
  const [l,t,w,h]=f.area,s=f.scale,ball=create();
  ball.bounds(l,w,t,t+h,Math.max(.85,s),true);
  super({area:f.area,start:f,ball},{x:f.x,y:f.y,pose:api.CatClips.clips.idle.pose(0,0)},api);
  this.left=l;this.right=l+w;this.top=t;this.bottom=t+h;
  this.x=this.limitX(f.x);this.y=this.limitY(f.y);
  this.queue=[];this.trace=[];this.block=0;this.avoid=0;this.tosses=[];this.threshold=Math.floor(rand(5,11));
  this.tossWeight=0;this.lastToss=f.time;
  this.traits=looks[0];this.bond=0;this.gaze=0;this.nod=0;this.nextShadow=12;
  this.alerts=[];this.visits=[];
  this.depart();this.nextVoice=this.delay();this.nextHunt=this.delay();
 }
 limitX(x){return clamp(x,this.left+49*this.s,this.right-49*this.s)}
 limitY(y){return clamp(y,this.top+82*this.s,this.bottom-24*this.s)}
 delay(){return 100-240*Math.log(1-Math.random())}
 clear(){this.queue=[];this.active=null}
 shadow(){
  this.queue.push({kind:'shadow',duration:1.26});
  this.nextShadow=this.clock+rand(42,95);
 }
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
  // Reach beyond the edge before pulling the toy into view.
  this.queue.push({kind:'walk',x:x+dir*6*this.s,y,jog:true,crop:true,pursuit:true,speed:210*this.s});
  this.queue.push({kind:'pull',nx:dir,ny:0,crop:true,duration:rand(1.55,2.1),reach:rand(130,192)*this.s});
 }
 playBall(){
  const b=this.play.ball.center(),s=this.s;
  const out=Math.random()<.12;
  let dir=b.x<(this.left+this.right)/2?-1:1;
  if(!out&&b.x>this.left+116*s&&b.x<this.right-116*s)dir=choose([-1,1]);
  const x=this.limitX(b.x-dir*44*s),y=clamp(b.y+6*s,this.top+49*s,this.bottom-16*s);
  this.queue.push({kind:'walk',x,y,jog:true,pursuit:true,speed:rand(175,305)});
  this.queue.push({kind:'bat',dir,out,duration:.52,clip:out?'pawBoth':paw()});
 }
 idleGesture(){
  // Roll once per opportunity, using the current score even after a reset.
  if(this.clock >= (this.purrAfter||0) && Math.random()<(11+9*this.bond)/60){
   this.clip('purr360');
   const spin=this.queue.at(-1);
   spin.turn=choose([-1,1]);
   this.purrAfter=this.clock+spin.duration+18;
   this.wait(rand(1.1,6.8));
   this.queue.at(-1).slowBlink=true;
   return;
  }
  if(!this.gestures?.length)this.gestures=['paw','stretch'];
  const name=this.gestures.splice(Math.floor(Math.random()*this.gestures.length),1)[0];
  this.clip(name==='paw'?paw():name);
  this.wait(rand(.38,6.8));
 }
 plan(edges){
  if(this.toyMotion){this.wait(.4);return}
  if(this.playAgain&&this.visible){this.playAgain=false;this.playBall();return}
  if(this.chatter&&this.clock>=Math.max(this.nextVoice,this.voiceAfter||0)){this.clip('meow');this.nextVoice=this.clock+this.delay();return}
  if(this.clock>=this.nextHunt&&this.clock>this.avoid){
   this.queue.push({kind:'hunt',duration:rand(4,9)});this.nextHunt=this.clock+this.delay();return;
  }
  if(this.clock>=this.nextShadow&&this.clock>this.avoid&&Math.random()<this.traits.play){
   this.shadow();return;
  }
  const p=Math.random();
  if(p<.18)this.nap();
  else if(p<.34+.09*this.bond+(this.traits.explore-.22)*.45){
   if(this.visible)this.playBall();else if(this.clock<(this.findAfter||0))this.depart();else this.findBall();
  }else if(p<.6&&edges.length){
   // Select an edge before scoring its jump neighbours to vary the route.
   this.nextBall=this.nextGesture=Infinity;
   const windows=edges.filter(edge=>edge[0]>=0);
   this.randomEdge=choose(windows.length&&Math.random()<.45?windows:edges);
   super.plan(edges);
   this.queue.pop();
  }else if(p<.68)this.depart();
  else if(p<.91)return this.idleGesture();
  else this.queue.push({kind:'walk',x:this.limitX(rand(this.left,this.right)),y:this.limitY(rand(this.top,this.bottom)),jog:true});
  this.wait(rand(.38,6.8));
 }
 start(edges){
  super.start(edges);
  const a=this.active;
  if(a.kind==='walk'&&!a.pursuit&&(a.speed||a.dist>380)){
   a.jog=true;a.duration=Math.max(.24,a.dist/(a.speed||245));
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
  this.playAgain=false;this.touch=f.time;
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
  if(m.held){
   this.touch=f.time;
   this.placeToy(clamp(f.x+m.dx,this.left,this.right),clamp(f.y+m.dy,this.top,this.bottom),dt);
   if(!f.actions.includes('release'))return;
   const v=launch(this.trace,f.time);
   if(Math.hypot(v.x,v.y)>55)this.memoryEvent|=32;
   this.trace=[];this.block=this.clock+.35;
   m.held=false;m.vx=v.x;m.vy=v.y;
  }
  const b=this.play.ball,old=b.center(),r=b.b.r;
  const drag=m.cat ? .55 : 1.85;
  const speed=Math.hypot(m.vx,m.vy),slow=Math.exp(-drag*dt);
  const x=old.x+m.vx*(1-slow)/drag,y=old.y+m.vy*(1-slow)/drag;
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
    this.visible=false;this.toyMotion=null;this.findAfter=this.clock+20;
    if(!m.cat&&Math.random()<.58)this.fetchAt=e;
    else if(!this.special&&this.active?.kind!=='jump'&&this.clock>this.avoid){
     // Lost the toy. Watch its exit, check the player, then wash a paw.
     this.clear();this.queue.push({kind:'lost',exit:e,duration:2.55});
    }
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
  let p=clip('pawBoth',.42+.035*Math.sin(u*19));
  if(a.kind==='pull'&&u<.2)p=this.api.CatPose.lerp(a.start,p,turn);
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
  if(u===1){this.wait(rand(.5,1.3));if(a.kind==='pull')this.playAgain=true;}
  return p;
 }
 startle(bounds){
  const [id,l,t,r,b]=bounds,s=this.s;
  if(!bounds.every(Number.isFinite)||r<=l||b<=t||this.special||this.toyMotion?.held||
    this.active?.kind==='jump'||this.active?.crop||this.active?.kind==='retrieve')return;
  if(l<=this.left+2&&r>=this.right-2&&t<=this.top+2&&b>=this.bottom-2)return;
  // The animation root is at the feet. Test the body, not the transparent layer.
  if(this.x+24*s<=l||this.x-24*s>=r||this.y+3*s<=t||this.y-59*s>=b)return;
  // Don't turn a skipped startle into an immediate curiosity visit.
  this.visitAfter=Math.max(this.visitAfter||0,this.clock+1);
  if(Math.random()>=.10)return;
  const candidates=[];
  // Sample all headings. Find the first point beyond the padded window
  // on each ray, and discard directions obstructed by a screen edge.
  const bias=rand(0,Math.PI/16);
  for(let i=0;i<32;i++){
   const angle=bias+i*Math.PI/16,dx=Math.cos(angle),dy=Math.sin(angle);
   const exitX=dx===0?Infinity:((dx>0?r+55*s:l-55*s)-this.x)/dx;
   const exitY=dy===0?Infinity:((dy>0?b+84*s:t-16*s)-this.y)/dy;
   const reach=Math.min(exitX,exitY)+rand(28,92)*s;
   const x=this.x+dx*reach,y=this.y+dy*reach;
   const px=this.limitX(x),py=this.limitY(y);
   const clearance=Math.max(l-px-54*s,px-r-54*s,t-py-15*s,py-b-83*s);
   const length=Math.hypot(px-this.x,py-this.y);
   if(clearance>=0&&length>1)candidates.push({x:px,y:py,length});
  }
  // A nearly maximized window may leave no physical room outside it.
  // In that case use the largest free margin without leaving the display.
  if(!candidates.length){
   const margins=[[l-this.left,this.left,this.y],[this.right-r,this.right,this.y],
    [t-this.top,this.x,this.top],[this.bottom-b,this.x,this.bottom]];
   const [,x,y]=margins.sort((a,b)=>b[0]-a[0])[0];
   const px=this.limitX(x),py=this.limitY(y);
   candidates.push({x:px,y:py,length:Math.hypot(px-this.x,py-this.y)});
  }
  const goal=choose(candidates);
  if(goal.length<2)return;
  const dx=(goal.x-this.x)/goal.length,dy=(goal.y-this.y)/goal.length;
  this.clear();this.playAgain=false;
  this.visitAfter=this.clock+12;
  this.queue.push({kind:'startle',duration:.20});
  this.queue.push({kind:'escape',fromWindow:id,dx,dy,turn:wrap(Math.atan2(dx,dy/.375)-this.yaw),
   windup:.115,velocity:0,travel:0,speed:Math.max(740*s,goal.length/1.15),
   distance:goal.length,fast:true,sprint:true});
  this.wait(rand(4,7));
 }
 noticeWindow(edges,f){
  // Use real window handles only. Negative IDs are sampled software lines.
  const active=this.active||this.queue[0];
  if(active?.visit&&!active.onEdge&&!edges.some(e=>active.edge.every((v,i)=>e[i]===v))){
   this.clear();this.wait(.24);
  }
  if(this.clock<(this.scanAfter||0))return;
  this.scanAfter=this.clock+.08;
  const windows=new Map();
  for(const e of edges){
   if(e[0]<=0)continue;
   const prior=windows.get(e[0]);
   if(!prior||e[2]-e[1]>prior[2]-prior[1])windows.set(e[0],e);
  }
  const previous=this.knownWindows;
  this.knownWindows=windows;
  if(!previous||this.clock<.5||this.clock<(this.visitAfter||0))return;
  const s=this.s,w=this.right-this.left,h=this.bottom-this.top;
  let target=null,score=0;
  for(const [id,e] of windows){
   const [,left,right,y]=e,old=previous.get(id),span=right-left;
   if(span<95*s||y<this.top+100*s||y>this.bottom-20)continue;
   if(old&&Math.max(Math.abs(left-old[1])/w,Math.abs(right-old[2])/w,Math.abs(y-old[3])/h)<.25)continue;
   if(span>score){target=e;score=span}
  }
  if(!target||this.special||this.toyMotion||this.alerts.length||this.fetchAt||f.actions.length||
     active?.alert||active?.crop||active?.visit||active?.pursuit||active?.onEdge||
     (active&&!['rest','walk','gesture'].includes(active.kind)))return;
  this.visitAfter=this.clock+3;
  if(Math.random()>=this.traits.curiosity)return;
  this.visitAfter=this.clock+24;
  const [,l,r,top]=target,y=top-6*s;
  const dir=this.x<(l+r)/2?1:-1;
  const x=dir>0?l+.19*(r-l):r-.19*(r-l);
  const along=clamp(x+dir*rand(95,200)*s,l,r);
  const visit={visit:true,edge:target};
  this.clear();
  this.queue.push({...visit,kind:'listen',duration:.39,target:Math.atan2(x-this.x,(y-this.y)/.375)});
  this.queue.push({...visit,kind:'walk',x,y,jog:true,pursuit:true,speed:370*s});
  this.queue.push({...visit,kind:'walk',x:along,y});
  const clip=choose(['pawLeft','pawRight','pawBoth','stretch']);
  this.queue.push({...visit,kind:'gesture',clip,duration:this.api.CatClips.clips[clip].duration});
  this.queue.push({...visit,kind:'rest',duration:rand(1.2,3)});
 }
 queueIcon(key){
  const [,px,py,kind]=key.split(':'),x=+px,y=+py,steady=kind==='steady';
  if(!(x>=this.left&&x<this.right&&y>=this.top&&y<this.bottom))return;
  const near=p=>Math.hypot(p.x-x,p.y-y)<=12;
  const age=p=>Math.max(this.now-p.time,1000*(this.clock-p.clock));
  this.visits=this.visits.filter(p=>age(p)<300000);
  if(this.visits.some(p=>near(p)&&age(p)<(steady?300000:60000)))return;
  const pending=this.alerts.find(near);
  if(pending&&!pending.steady)return;
  // Give an alternating icon time to complete three transitions before
  // acting on a solid background. Refreshing a lit icon never delays it.
  const item={x,y,steady,ready:steady?(pending?.ready??this.now+800):this.now,
   until:this.now+(steady?4400:60000)};
  if(pending)Object.assign(pending,item);
  else this.alerts.push(item);
 }
 nextVisit(f){
  if(!this.alerts.length)return;
  this.alerts=this.alerts.filter(p=>p.until>=f.time);
  const a=this.active||this.queue[0];
  if(a?.alert||a?.leaving||a?.kind==='jump'||a?.kind==='escape'||this.toyMotion)return;
  const ready=p=>p.ready<=f.time&&dist(f,p)>=75*this.s;
  let i=this.alerts.findIndex(p=>!p.steady&&ready(p));
  if(i<0)i=this.alerts.findIndex(ready);
  if(i<0)return;
  const [{x,y}]=this.alerts.splice(i,1);
  this.visits.push({x,y,time:f.time,clock:this.clock});
  this.investigate(x,y);
 }
 investigate(x,y){
  // First show the association with a double tap, then vary each visit.
  const choices=['tap','sniff','pounce','nap','peek'].filter(v=>v!==this.lastReaction);
  const reaction=this.lastReaction?choose(choices):'tap';
  this.lastReaction=reaction;
  const s=this.s,rig=this.api.CatRig,clips=this.api.CatClips.clips;
  const pose=reaction==='tap'?clips.pawBoth.pose(.4,0):clips.idle.pose(0,0);
  // Solve the standing point from the actual projected contact pose.
  const dir=x<(this.left+this.right)/2?-1:1;
  const yaw=dir*(y>this.bottom-100?1.06:y<this.top+100?2.12:Math.PI/2);
  pose.root.yaw=yaw;
  const b=rig.solve(pose),l=rig.project(b.legFL.toe),r=rig.project(b.legFR.toe);
  const tx=clamp(x-(reaction==='nap'?0:(l.x+r.x)*s/2),this.left+35*s,this.right-35*s);
  const ty=clamp(y-(reaction==='nap'?0:(l.y+r.y)*s/2),this.top+65*s,this.bottom-11*s);
  const duration={tap:1.75,sniff:1.96,pounce:1.66,nap:rand(5.5,8),peek:1.08}[reaction];
  this.clear();
  const alert={x,y,reaction};
  this.queue.push({kind:'listen',alert,duration:.47,target:Math.atan2(tx-this.x,(ty-this.y)/.375)});
  this.queue.push({kind:'walk',alert,x:tx,y:ty,jog:true,pursuit:true,speed:390*s});
  this.queue.push({kind:'notify',alert,duration,yawGoal:yaw});
  this.leaveIcon(alert,tx,ty);
 }
 leaveIcon(icon,x,y){
  const s=this.s,dx=icon.x<(this.left+this.right)/2?1:-1,dy=icon.y<(this.top+this.bottom)/2?1:-1;
  const goal={x:this.limitX(x+dx*rand(140,240)*s),y:this.limitY(y+dy*rand(105,165)*s)};
  if(icon.reaction==='peek'){
   const px=x+dx*62*s,py=y+dy*49*s;
   this.queue.push({kind:'walk',leaving:icon,x:this.limitX(px),y:this.limitY(py)});
   this.queue.push({kind:'peek',leaving:true,icon,duration:.93});
  }
  this.queue.push({kind:'walk',leaving:icon,jog:true,pursuit:true,speed:175*s,...goal});
 }
 reactToIcon(a,p,clip){
  const time=a.time-.32;
  this.yaw=a.yaw+wrap(a.yawGoal-a.yaw)*ease(a.time/.32);
  if(time<0)return p;
  const style=a.alert.reaction;
  if(style==='pounce')return shadowPose(p,time);
  if(style==='nap'){
   const left=a.duration-a.time;
   if(time<1.12)return clip('lieDown',time/1.12);
   if(left<1.4)return clip('wake',1-left/1.4);
   return clip('sleep',((time-1.12)/3.6)%1);
  }
  if(style==='tap'){
   const cycle=time/.67,phase=cycle%1;
   if(cycle<2)return this.api.CatPose.lerp(p,clip('pawBoth',phase),ease(Math.min(phase,1-phase)/.17));
  }else{
   const weight=ease(time/.3)*ease((a.duration-a.time)/.31);
   const sniff=style==='sniff'?Math.sin(14*time):0;
   p.chest.y-=weight*6;p.head.y-=weight*(13+2*sniff);
   p.head.pitch+=weight*(.57+.08*sniff);p.head.z+=weight*(6+sniff);
   p.tail.lift+=weight*.3;
  }
  return p;
 }
 input(f){
  this.sample(f);
  if(f.operating||f.actions.some(k=>['grab','toss','yarn','release'].includes(k))){
   // Leave the raw samples intact for throwing and approach detection.
   this.locateAfter=f.time;
   if(this.special==='chase'||this.special==='bite'){
    this.special=null;this.clear();this.wait(.35);
   }
  }
  for(const key of f.actions){
   if(key.startsWith('popup:')){
    this.startle(key.split(':').slice(1).map(Number));continue;
   }
   if(key==='cancelBlink'){
    this.alerts.length=0;
    const icon=this.active?.alert||this.queue[0]?.alert;
   if(icon||this.active?.kind==='peek'||this.active?.leaving){
    const target=icon||this.active.icon||this.active.leaving;
    this.clear();this.leaveIcon({...target,reaction:'leave'},this.x,this.y);
   }
    continue;
   }
   if(key.startsWith('blink:')){this.queueIcon(key);continue}
   if(key==='shadow'&&!this.special&&!this.toyMotion?.held){
    if(this.active?.kind==='jump'||this.active?.crop||this.active?.kind==='retrieve'){
     this.shadow();
    }else{this.clear();this.shadow()}
    continue;
   }
   if(key==='yarn'&&this.visible){this.grabToy(f);continue}
   if(key==='grab'){
    this.clear();this.grip={x:this.x-f.x,y:this.y-f.y};this.trace=this.trace.slice(-1);
    this.special='drag';this.finish=null;this.rotation=0;
   }else if(key==='toss'&&this.special==='drag'){
    this.v=launch(this.trace,f.time);this.trace=[];
    this.special='roll';
    this.block=this.clock+1;
    if(this.rotation>.06||Math.hypot(this.v.x,this.v.y)>55){
     this.memoryEvent|=64;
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
  const icon=this.active?.alert||this.queue[0]?.alert;
  if(icon&&dist(f,icon)<75*this.s){
   this.clear();this.leaveIcon({...icon,reaction:'leave'},this.x,this.y);
  }
  if(this.special||this.toyMotion?.held||this.active?.crop||this.queue[0]?.kind==='retrieve'||this.active?.kind==='retrieve')return;
  if(this.clock>this.block&&shaking(this.trace,f.time,this.locateAfter)){
   this.clear();this.special='chase';this.chaseAt=this.clock;
   this.side=f.x<(this.left+this.right)/2?-1:1;
   return;
  }
  this.nextVisit(f);
  if(this.clock>=this.avoid||this.clock<=this.block||this.active?.kind==='jump')return;
  const speed=this.approach(f);
  if(this.active?.kind==='escape'){
   // An accelerating pointer can turn an ongoing jog into a sprint.
   if(speed>0&&!this.active.fromWindow)this.pace(this.active,speed);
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
  const heat=clamp(this.recentWeight(f.time)/5.5-.16*this.bond,0,1);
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
  // Decide once per successful cursor evasion, independent of frame rate.
  if(this.chatter&&this.clock<this.avoid&&this.clock>=(this.voiceAfter||0)){
   const chance=Math.random();
   if(chance<.18)a.cry={elapsed:0};
   else if(chance<.30)a.callAfter=true;
  }
  this.clear();this.queue.push(a);
 }
 runningCry(a,p,dt,clip){
  if(!a?.cry||!this.chatter)return false;
  const c=a.cry;
  c.elapsed+=dt;
  const u=c.elapsed/.72;
  if(u>=1)return false;
  // Keep the foot cycle, torso and direction intact, even during a glance.
  const face=clip('meow',u);
  p.mouth.open=face.mouth.open;
  p.head.pitch+=face.head.pitch*.55;
  p.head.y+=face.mouth.open*2.7;
  p.fx.meow=face.fx.meow;p.fx.loud=face.fx.loud;
  if(!c.sent&&u>=.12){
   c.sent=true;this.voiceAfter=this.clock+8;return true;
  }
  return false;
 }
 runAway(a,dt,idle,clip){
  a.time+=dt;
  const turn=ease(a.time/a.windup),s=this.s;
  this.yaw=a.yaw+a.turn*turn;
  if(turn<1){
   idle.root.extension=0;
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
  const exitSpeed=a.fromWindow?0:Math.min(62*s,a.speed);
  const safe=Math.sqrt(Math.max(0,exitSpeed**2+half*half+2*brake*remaining-2*half*a.velocity))-half;
  const next=clamp(safe,0,Math.min(a.speed,a.velocity+thrust*dt));
  const step=Math.min(remaining,(a.velocity+next)*dt/2);
  a.velocity=next;a.travel+=step;
  this.x=a.ox+a.dx*a.travel;this.y=a.oy+a.dy*a.travel;
  // Lengthen the stride as speed rises so the gallop remains readable.
  const stride=74+Math.max(0,next/s-325)*.11;
  this.step+=step/(stride*s);
  const weight=ease(next/(90*s));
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
  if(remaining-step<.01){
   this.active=null;this.block=this.clock+.12;
   if(a.fromWindow)return pose;
   this.queue.push({kind:'coast',cry:a.cry,angle:Math.atan2(a.dy,a.dx),heat:a.heat,
    speed:next/s,again:a.fast&&Math.random()<.22+.58*a.heat,duration:rand(2.15,2.85)});
   if(a.callAfter&&this.chatter){
    this.queue.push({kind:'gesture',clip:'meow',avoidCall:true,duration:this.api.CatClips.clips.meow.duration});
   }
  }
  return pose;
 }
 coast(a,f,dt,idle,clip){
  const t=a.time,s=this.s;
  if(a.bend===undefined){
   // Prefer a new path with room to walk, including near corners.
   let best=-Infinity;
   for(const bend of [.49,-.49,1,-1,1.55,-1.55,2.2,-2.2,Math.PI]){
    const x=Math.cos(a.angle+bend),y=Math.sin(a.angle+bend);
    const room=Math.hypot(this.limitX(this.x+x*220*s)-this.x,this.limitY(this.y+y*220*s)-this.y);
    const score=room/s-26*Math.abs(bend)+.15*((this.x-f.x)*x+(this.y-f.y)*y)/s;
    if(score>best){a.bend=bend;best=score}
   }
   a.side=Math.sign(wrap(Math.atan2(f.x-this.x,(f.y-this.y)/.375)-a.yaw))||1;
   a.nearWall=dist(this,point(this.limitX(this.x+Math.cos(a.angle)*48*s),this.limitY(this.y+Math.sin(a.angle)*48*s)))<45*s;
  }
  if(t<.78&&dist(this,f)<195*s)a.again=true;
  const look=ease(t/.32)*(1-ease((t-.47)/.41));
  const angle=a.angle+a.bend*ease((t-(a.nearWall?0:.92))/(a.nearWall?.48:1.1));
  const forward=Math.atan2(Math.cos(angle),Math.sin(angle)/.375);
  this.yaw+=wrap(forward-this.yaw)*Math.min(1,dt*11);
  const burst=a.again?ease((t-.67)/.33)*(1-ease((t-1.08)/.65)):0;
  const speed=(a.speed+(65-a.speed)*ease(t/.3)-44*look+burst*(160+90*a.heat)*this.traits.pace)
    *ease((a.duration-t)/.55);
  const x=this.limitX(this.x+Math.cos(angle)*speed*dt*s),y=this.limitY(this.y+Math.sin(angle)*speed*dt*s);
  const d=dist(this,{x,y})/s;this.x=x;this.y=y;
  this.step+=d/(40+34*burst);
  const gait=this.api.CatPose.lerp(clip('walk',this.step%1),clip('run',this.step%1),burst);
  let p=this.api.CatPose.lerp(idle,gait,ease(d/dt/50));
  if(t<.19){p.root.extension=0;p=this.api.CatPose.lerp(a.start,p,ease(t/.19))}
  const target=wrap(Math.atan2(f.x-x,(f.y-y)/.375)-this.yaw);
  const turn=Math.abs(target)>2.35?a.side*Math.abs(target):target;
  a.glance=(a.glance||0)+(clamp(turn,-1.35,1.35)-(a.glance||0))*(1-Math.exp(-dt/.065));
  p.head.yaw+=a.glance*look;p.head.roll+=.15*a.side*look;
  p.eyes.lookX=a.side*look;p.tail.lift-=.4*look;
  return p;
 }
 attention(f,dt,a,p){
  const ball=this.visible?this.play.ball.center():null;
  const target=ball&&(this.toyMotion||dist(this,ball)<dist(this,f))?ball:f;
  const d=dist(this,target)/this.s;
  const asleep=a.kind==='nap'&&a.clip==='sleep';
  const weight=ease((this.traits.radius+50*this.bond-d)/110);
  const yaw=wrap(Math.atan2(target.x-this.x,(target.y-this.y)/.375)-this.yaw);
  const goal=asleep?0:clamp(yaw,-.72,.72)*weight;
  this.gaze+=(goal-this.gaze)*(1-Math.exp(-dt/.06));
  this.nod+=(this.gaze-this.nod)*(1-Math.exp(-dt/.15));
  p.eyes.lookX+=this.gaze;p.head.yaw+=this.nod;
  // Aim vertically from eye height. The eyes lead the heavier head.
  const elevation=asleep?0:clamp(((this.y-target.y)/this.s-44)/74,-1,1)*weight;
  this.eyeY=(this.eyeY||0)+(elevation-(this.eyeY||0))*(1-Math.exp(-dt/.055));
  this.tilt=(this.tilt||0)+(this.eyeY-(this.tilt||0))*(1-Math.exp(-dt/.155));
  p.eyes.lookY+=this.eyeY*.82;p.head.pitch-=this.tilt*.46;
  p.head.y+=this.tilt*6;p.chest.y+=this.tilt*1.6;
  p.earL.splay+=.34*this.gaze;p.earR.splay-=.34*this.gaze;
  if(asleep){
   const moved=this.trace.some(v=>v.t>=f.time-250&&dist(v,f)>7);
   this.ear=(this.ear||0)+((moved?weight:0)-(this.ear||0))*(1-Math.exp(-dt/.12));
   p.earL.pitch+=.53*this.ear;p.eyes.open+=.22*this.ear;
  }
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
 ballFrame(result){
  result.ball=this.visible?this.play.ball.b:null;
  result.ballOpacity=0;
  if(this.visible){
   const time=clamp(1-(this.now-(this.touch??this.now))/this.timeout,0,1);
   const distance=dist(this,this.play.ball.center())/this.s;
   // Ease the remaining headroom up to full opacity within paw reach.
   // Walking away closes the same gap against the still-running clock.
   const near=ease((148-distance)/96);
   result.ballOpacity=time>0?time+(1-time)*near:0;
  }
  return result;
 }
 advance(f,dt){
  this.memoryEvent=0;
  this.traits=looks[f.personality]||looks[0];this.bond=clamp((f.bond||0)/20,-1,1);
  this.now=f.time;this.timeout=(f.unused||300)*1000;this.chatter=f.chatter;
  if(!this.chatter){
   if(this.active?.avoidCall)this.active=null;
   if(this.active?.cry||this.active?.callAfter){this.active.cry=null;this.active.callAfter=false}
   if(this.queue.some(q=>q.avoidCall))this.queue=this.queue.filter(q=>!q.avoidCall);
  }
  this.input(f);
  this.moveToy(f,dt);
  // Expire even in the middle of a long nap. A held toy is still in contact.
  if(this.visible&&f.time-this.touch>=this.timeout&&!this.toyMotion?.held){
   this.visible=false;this.playAgain=false;this.toyMotion=null;this.findAfter=this.clock+20;
   if(this.active?.kind==='bat'||this.queue[0]?.kind==='bat')this.clear();
  }
  if(this.fetchAt&&!this.special&&this.active?.kind!=='jump')this.fetch();
  const edges=f.edges||[],ball=this.play.ball,b=ball.b,s=this.s;
  this.noticeWindow(edges,f);
  const clip=(name,u)=>this.api.CatClips.clips[name].pose(u,0);
  if(!this.special&&!this.active)this.start(edges);
  const a=this.active;
  if(!this.special&&['gesture','walk','rest','jump'].includes(a.kind)){
   const result=super.advance(f,dt);
   if(a.kind==='rest'||a.kind==='walk'&&!a.alert&&!a.leaving)this.attention(f,dt,a,result.pose);
   if(a.slowBlink){
    const blink=ease((a.time-.13)/.28)*ease((1-a.time)/.42);
    result.pose.eyes.open*=1-.96*blink;
    result.pose.head.pitch+=.075*blink;
   }
   if((a.leaving||a.alert)&&dist(this,a.leaving||a.alert)<120*s)result.state='passIcon';
   if(a.kind==='jump'){
    const watch=ease(a.time/.22)*(1-ease((a.time-.39)/.25));
    result.pose.head.pitch+=clamp((a.y-a.oy)/120+.19,-.45,.22)*watch;
   }

   if(a.crop)result.crop=true;
   if(a.clip==='meow'&&!a.called&&a.time>.25){result.voice=true;a.called=true;this.voiceAfter=this.clock+8}
   return this.ballFrame(result);
  }
  this.clock+=dt;
  let state=this.special||a.kind,p=clip('idle',this.clock%4/4),hit=false;
  if(!this.toyMotion&&state!=='pull'&&state!=='retrieve')ball.step(dt,false);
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
   if(state==='nip'){
    p.mouth.open=.66*Math.sin(Math.PI*u);p.head.pitch=-.32;p.head.z+=10;
    p.legFL.z=p.legFR.z=34;p.legFL.y=p.legFR.y=10;
   }else if(state==='lift'||state==='tumble'){
    const lift=state==='lift',q=ease(u),h=Math.sin(Math.PI*u);
    this.x=this.limitX(a.ox+this.dir*s*(lift?14*h:a.bounce?110*h:145*(1-(1-u)**3)));
    this.y=this.limitY(a.oy-s*(lift?44:22)*h);
    p=clip('roll',lift?.31*h:(a.bounce?h:q*2)%1);p.shadow.alpha*=1-.8*h;
   }else if(state==='back'){
    this.yaw=this.dir*1.35;
    this.x=this.limitX(a.ox-this.dir*64*s*ease(u));
    p=clip('walk',(1-ease(u))*1.6%1);p.head.pitch+=.38;
    p.legFL.z=p.legFR.z=34;p.legFL.y=p.legFR.y=8;
   }else if(state==='startle'){
    p.root.extension=0;
    const lift=Math.sin(Math.PI*u);
    p=this.api.CatPose.lerp(a.start,p,ease(u/.62));
    p.head.y+=lift*9;p.chest.y+=lift*5;p.tail.lift+=lift*.58;
    p.earL.splay+=lift*.55;p.earR.splay+=lift*.55;
    p.eyes.open=1;p.legFL.y+=lift*6;p.legFR.y+=lift*6;
   }else if(state==='listen'){
    p=this.api.CatPose.lerp(a.start,p,ease(u/.53));
    const turn=wrap(a.target-a.yaw);
    this.yaw=a.yaw+turn*ease((u-.22)/.78);
    p.head.yaw+=clamp(turn,-.78,.78)*Math.sin(Math.PI*u);
    p.earL.pitch+=.67*Math.sin(Math.PI*ease(u));
    p.earR.pitch+=.52*Math.sin(Math.PI*ease((u-.1)/.9));
    p.head.y+=5*Math.sin(Math.PI*u);
   }else if(state==='notify'){
    p=this.reactToIcon(a,p,clip);
   }else if(state==='peek'){
    const target=Math.atan2(a.icon.x-this.x,(a.icon.y-this.y)/.375);
    const look=ease(u/.35)*(1-ease((u-.59)/.41));
    p.head.yaw+=clamp(wrap(target-this.yaw),-1.42,1.42)*look;
    p.head.roll+=.17*look;p.earL.pitch+=.4*look;
   }else if(state==='coast'){
    p=this.coast(a,f,dt,p,clip);state=a.again&&a.time>.78&&a.time<1.6?'run':'walk';
   }else if(state==='shadow'){
    p=shadowPose(p,a.time);
    if(a.time<.14)p=this.api.CatPose.lerp(a.start,p,ease(a.time/.14));
   }else if(state==='lost'){
    const t=a.time,watch=ease(t/.3)*(1-ease((t-.61)/.36));
    const target=a.exit;
    this.yaw=a.yaw+wrap(Math.atan2(target.x-a.ox,(target.y-a.oy)/.375)-a.yaw)*ease(t/.42);
    p.head.pitch+=.28*watch;
    p.head.yaw+=clamp(wrap(Math.atan2(f.x-this.x,(f.y-this.y)/.375)-this.yaw),-1.15,1.15)*ease((t-.66)/.33)*(1-ease((t-1.27)/.34));
    const groom=ease((t-1.4)/.32)*(1-ease((t-2.23)/.32));
    p.legFL.y+=25*groom;p.legFL.z+=11*groom;p.legFL.curl=.8*groom;
    p.head.pitch+=.62*groom;p.head.y-=groom*(13+2*Math.sin(17*t));p.head.x+=7*groom;
    p.eyes.open*=1-.84*groom;
   }else if(state==='retrieve'||state==='pull'){
    p=this.retrieve(a,u,dt,clip);
   }else if(state==='nap'){
    state=a.clip;p=clip(state,state==='sleep'?(a.time/3.6)%1:u);
    if(state==='sleep')this.attention(f,dt,a,p);
   }else if(state==='hunt'){
    const dir=f.x>this.x?1:-1;
    const d=this.move(this.limitX(f.x-dir*46*s),this.limitY(f.y+6*s),185*s,dt);
    state=d>5?'run':'idle';if(d>5)p=clip('run',this.step%1);
    if(d<7&&dist(this,f)<62*s){
     this.yaw=dir*Math.PI/2;this.clip(paw());this.active=null;
    }
   }else if(state==='bat'){
    this.yaw=a.yaw+Math.atan2(Math.sin(a.dir*Math.PI/2-a.yaw),Math.cos(a.dir*Math.PI/2-a.yaw))*ease(u/.27);
    state=a.clip;p=clip(state,u);
    if(!a.hit&&u>=.4){
     a.hit=true;
     const bones=this.api.CatRig.solve(Object.assign({},p,{root:{...p.root,yaw:this.yaw}}));
     const contact=['legFL','legFR'].some(name=>{
      const toe=this.api.CatRig.project(bones[name].toe);
      return dist({x:this.x+toe.x*s,y:this.y+toe.y*s},ball.center())<=b.r+10*s;
     });
     if(contact){
      this.touch=f.time;hit=true;
      if(a.out){
       const gap=a.dir>0?this.right-b.x:b.x-this.left;
       this.toyMotion={cat:true,vx:a.dir*(gap+b.r+20)*1.48,vy:0};
       this.playAgain=false;
      }else{
       ball.push(a.dir*rand(150,335),rand(-100,100),rand(35,90));
       if(Math.random()<.54)this.playAgain=true;
      }
     }else this.playAgain=true;
    }
   }
   if(u===1)this.active=null;
  }
  const voice=!this.special&&(a?.kind==='coast'||a?.kind==='escape'&&a.travel>0)&&this.runningCry(a,p,dt,clip);
  p.root.yaw=this.yaw;this.pose=p;
  return this.ballFrame({x:this.x,y:this.y,pose:p,state,crop:state==='retrieve'||state==='pull',scale:s,orange:f.orange,hit,voice,area:this.play.area});
 }
}
module.exports=Roam;
