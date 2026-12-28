'use strict';
const fs=require('fs'),vm=require('vm'),crypto=require('crypto'),path=require('path');
const {Worker,isMainThread,parentPort}=require('worker_threads');
const code=fs.readFileSync(path.join(__dirname,'core-v1.4.0.js'),'utf8');
if(crypto.createHash('sha256').update(code).digest('hex')!=='2c2d57ab591891f6a0328d32de7f229b0814efbb0c155da6fdfa8cc1cc41c836')throw Error('Unverified web core');
const api={};
const intrinsics='Math,Array,Object,Float32Array,Float64Array,Int32Array,Uint8Array,Number,String,isFinite,Set,Map';
vm.runInNewContext('(('+intrinsics+')=>{'+code+'})('+intrinsics+')',api,{codeGeneration:{strings:false,wasm:false}});
const {CatController,CatRig,CatClips}=api;

const Roam=require('./roam.cjs');
const Play=require('./play.cjs');
const Stroll=require('./stroll.cjs');
// Solve the screen-space contact on a copy of the active leg(s). Leave the
// controller's pose and its next animation sample untouched.
function shiftPaws(pose,legs,x,z){
  const copy={...pose};
  for(const name of legs){
    const leg=pose[name];
    copy[name]={...leg,x:leg.x+x,z:leg.z+z};
  }
  return copy;
}
function contact(pose,side,tx,ty){
  const legs=side==='both'?['legFL','legFR']:[side==='right'?'legFR':'legFL'];
  function point(x,z){
    const bones=CatRig.solve(shiftPaws(pose,legs,x,z));
    const a=CatRig.project(bones[legs[0]].toe);
    if(legs.length===1)return a;
    const b=CatRig.project(bones.legFR.toe);
    return {x:(a.x+b.x)/2,y:(a.y+b.y)/2};
  }
  let x=0,z=0,p=point(x,z);
  // Project two local axes to account for the current yaw, pitch and foreshortening.
  for(let n=0;n<4;n++){
    const dx=tx-p.x,dy=ty-p.y;
    if(Math.hypot(dx,dy)<.00001)break;
    const a=point(x+.1,z),b=point(x,z+.1);
    const ax=a.x-p.x,ay=a.y-p.y,bx=b.x-p.x,by=b.y-p.y,det=ax*by-ay*bx;
    if(Math.abs(det)<.00001)break;
    let u=x+.1*(dx*by-dy*bx)/det,v=z+.1*(ax*dy-ay*dx)/det;
    const k=Math.max(1,Math.hypot(u,v)/52);
    u/=k;v/=k;
    const q=point(u,v);
    if(Math.hypot(tx-q.x,ty-q.y)>=Math.hypot(dx,dy))break;
    x=u;z=v;p=q;
  }
  // Only an out-of-reach target (e.g. clicking mid-sprint) needs a root correction.
  return {legs,x,z,rx:tx-p.x,ry:ty-p.y};
}
class Desktop {
  constructor(){this.last=0;this.mode=-1;this.hitAt=-1e6;this.tick=0;}
  reset(f){
    this.demo=null;this.offset=null;this.mode=f.mode;this.last=0;this.pos=null;this.hitAt=-1e6;this.down=null;this.drag=false;
    this.c=CatController.create({x:f.x,y:f.y,scale:f.scale,reducedMotion:false});
    this.c.setBounds(f.width,f.height);
    this.roam=f.play===3?new Roam(f,api):null;
    this.play=f.play&&!this.roam?new Play(f):null;
    this.fx=0;
    this.c.on('hit',e=>{this.hitAt=this.tick;this.hit=e.side;this.fx|=e.side==='both'?2:1;if(this.play)this.play.hit(e)});
    this.c.on('meow',e=>{this.fx|=e.loud>.5?4:8});
    const listeners={};
    const target={addEventListener:(k,cb)=>{listeners[k]=cb},removeEventListener(){},scrollY:0};
    target.defaultView=target;
    this.c.attach(target);
    this.dispatch=(k,e)=>listeners[k]({...e,timeStamp:this.tick,pointerType:'mouse',preventDefault(){}});
  }
  advance(f){
    if(f.mode!==this.mode||f.time-this.last>800||f.reset)this.reset(f);
    this.tick=f.time;
    const c=this.c,dt=this.last?Math.min(.05,Math.max(.0001,(f.time-this.last)/1000)):1/144;
    this.last=f.time;
    c.setBounds(f.width,f.height);
    c.setScale(f.scale);
    CatRig.coat=f.orange?'orange':'black';
    const request=f.actions.filter(k=>k.startsWith('demo:')).pop();
    if(request){
      this.demo=Roam.rehearsal(request.slice(5),f,api,this.demo||this.roam);
      if(this.roam&&!this.roam.toyMotion?.held){
        this.roam.clear();this.roam.special=null;this.roam.trace=[];
      }
    }else if(this.demo&&f.actions.some(k=>['grab','yarn','toss','left','right','both'].includes(k))){
      this.demo=null;
    }
    if(this.demo){
      const actor=this.demo,result=actor.rehearse(f,dt);
      if(result.hit)this.fx|=1;
      if(result.voice)this.fx|=4;
      if(this.roam){
        const r=this.roam;
        r.x=actor.x;r.y=actor.y;r.pose=actor.pose;r.yaw=actor.yaw;
        r.now=f.time;
        if(r.visible&&r.now-r.touch>=r.timeout&&!r.toyMotion?.held){
          r.visible=false;r.playAgain=false;r.toyMotion=null;
        }
        if(!result.demoBall)r.ballFrame(result);
      }else if(!actor.queue.length&&actor.active){
        const u=Math.min(1,actor.active.time/.24),k=u*u*(3-2*u);
        result.x+=(f.x-result.x)*k;result.y+=(f.y-result.y)*k;
      }
      if(!actor.active&&!actor.queue.length){
        this.demo=null;
        if(this.roam)this.roam.wait(.5);
        else {result.x=f.x;result.y=f.y;if(!this.play)this.reset(f)}
      }
      return result;
    }
    if(this.roam){
      const result=this.roam.advance(f,dt);
      this.fx|=this.roam.memoryEvent;
      if(result.hit)this.fx|=1;
      if(result.voice)this.fx|=4;
      return result;
    }
    if(this.play?.auto&&this.play.age>=this.play.quietAt){
      if(!this.play.stroll)this.play.stroll=new Stroll(this.play,this.play.prev,{CatPose:api.CatPose,CatClips});
      const result=this.play.stroll.advance(f,dt);
      if(result.hit)this.fx|=1;
      // Windows retains the last ball layer. Once at rest, refresh only
      // occasionally, and resume full rate immediately on the next tap.
      const center=this.play.ball.center(),prior=this.play.lastCenter;
      if(prior&&Math.hypot(center.x-prior.x,center.y-prior.y)<.015&&!result.hit){
        this.play.still=(this.play.still||0)+dt;
        result.skipBall=this.play.still>.6 && f.time-this.play.paintTime<120;
      }else this.play.still=0;
      if(!result.skipBall)this.play.paintTime=f.time;
      this.play.lastCenter={x:center.x,y:center.y};
      return result;
    }
    if(this.play)f=this.play.advance(f,c,dt);
    if(f.samples?.length){
      if(this.pos && f.samples.length===1 && f.samples[0][0]===this.pos.x && f.samples[0][1]===this.pos.y)f.samples=[];
      for(const [x,y,t] of f.samples)c.pointerMove(x,y,t);
      if(f.samples.length){const [x,y]=f.samples.at(-1);this.pos={x,y};}
    }
    const ev={clientX:f.x,clientY:f.y};
    if(!this.pos||this.pos.x!==f.x||this.pos.y!==f.y){
      this.dispatch('pointermove',ev);
      if(this.down&&!this.drag&&!this.play?.held&&Math.hypot(f.x-this.down.x,f.y-this.down.y)>10)
        this.drag=c.grab({height:2,dy:0});
      this.pos={x:f.x,y:f.y};
    }
    for(const action of f.actions){
      if(action==='release'){
        if(this.drag)c.drop();
        this.down=null;this.drag=false;
        this.dispatch('pointerup',ev);
      }else if(action==='left'||action==='both'||action==='right'){
        if(action==='left')this.down={x:f.x,y:f.y};
        this.dispatch('pointerdown',{...ev,button:action==='left'?0:action==='right'?2:1});
      }else if(action.startsWith('Volume')){
        this.dispatch('keydown',{key:action});
      }else if(Object.hasOwn(CatClips.clips,action)){
        c.trigger(action);
      }
    }
    if(f.wheelX||f.wheelY)this.dispatch('wheel',{deltaX:f.wheelX,deltaY:f.wheelY,deltaMode:0});
    const p=c.update(dt,f.time);
    let x=p.x,y=p.y;
    const since=this.tick-this.hitAt;
    let pose=p.pose;
    if(!this.play?.auto){
      // Lock and stroll keep the planted foot anchor while legs swing.
      if(f.mode!==2){
        const h=c._.yaw,s=Math.sin(h),j=Math.cos(h);
        const down=.72+.375*j,k=5.7/Math.hypot(s,down);
        const ax=9.5*j+16*s+k*s,ay=.375*(16*j-9.5*s)-.927*5+k*down;
        x=(f.mode===1?f.cx:f.x)-ax*f.scale;
        y=(f.mode===1?f.cy:f.y)-ay*f.scale;
      }
      const tx=f.mode===1?f.cx:f.x,ty=f.mode===1?f.cy:f.y;
      if(since===0)this.offset=contact(pose,this.hit,(tx-x)/f.scale,(ty-y)/f.scale);
      if(this.offset&&since<85){
        // Release the original error smoothly. Never chase the rising foot with the window.
        const a=this.offset,t=since/85,w=1-t*t*(3-2*t);
        pose=shiftPaws(pose,a.legs,a.x*w,a.z*w);
        x+=a.rx*w*f.scale;y+=a.ry*w*f.scale;
      }
    }
    if(this.play?.held)this.play.carry(p,dt,x-p.x,y-p.y);
    if(this.play?.icon)({pose,x,y}=this.play.gripPose(pose,x,y,f.scale,CatRig));
    if(this.play?.auto)({x,y,pose}=this.play.smooth(x,y,pose,dt));
    if(this.play){this.play.prev={x,y,pose};this.play.yaw=p.pose.root.yaw}
    return {skipBall:this.play?.auto&&this.play.age<this.play.travel,mask:this.play?.mask,ball:this.play?.ball.b,area:this.play?.area,pose,state:p.state,scale:p.scale,orange:f.orange,x,y,hit:since===0,rootX:p.x,rootY:p.y};
  }
}
function drawCat(g,pose,params){
  const k=pose.root.extension;
  if(!k)return CatRig.draw(g,pose,params);
  const animal=CatRig.ANIMALS.cat,body=animal.body;
  const slim=(part,amount)=>body[part].map(v=>v*(1-k*amount));
  try{
    animal.body={...body,pelvis:slim('pelvis',.19),mid:slim('mid',.29),chest:slim('chest',.18),neck:slim('neck',.1)};
    CatRig.draw(g,pose,params);
  }finally{animal.body=body;}
}
function renderer(){
  const {createCanvas}=require('@napi-rs/canvas');
  const previewBall=require('./yarn-core.cjs')();
  let canvas,g;
  return f=>{
    const size=f.size;
    if(!canvas||canvas.width!==size){
      canvas=createCanvas(size,size);g=canvas.getContext('2d');
    }
    g.clearRect(0,0,size,size);
    CatRig.coat=f.orange?'orange':'black';
    const ax=size/2+(f.x-Math.round(f.x)),ay=Math.floor(size*.68)+(f.y-Math.round(f.y));
    if(f.crop){
      const [l,t,w,h]=f.area;
      g.save();g.beginPath();g.rect(l-f.x+ax,t-f.y+ay,w,h);g.clip();
    }
    if(f.demoBall){
      Object.assign(previewBall.b,f.demoBall);
      g.save();g.translate(ax-f.x,ay-f.y);g.globalAlpha=f.demoAlpha;previewBall.draw(g);g.restore();
    }
    drawCat(g,f.pose,{x:ax,y:ay,scale:f.scale,coat:CatRig.coat});
    if(f.crop)g.restore();
    return pixels(canvas);
  };
}
function pixels(canvas){
    const buf=canvas.data();
    // Skia supplies premultiplied RGBA. Layered Windows expects premultiplied BGRA.
    const u=new Uint32Array(buf.buffer,buf.byteOffset,buf.length/4);
    const out=new Uint32Array(u.length);
    for(let i=0;i<u.length;i++){
      const n=u[i];if(n)out[i]=(n&0xff00ff00)|((n&255)<<16)|((n>>>16)&255);
    }
    return Buffer.from(out.buffer);
}
function ballRenderer(){
 const ball=require('./yarn-core.cjs')(),canvas=require('@napi-rs/canvas').createCanvas(256,256),g=canvas.getContext('2d');
 return f=>{
   Object.assign(ball.b,f.ball);
   const p=ball.center(),x=Math.round(p.x)-128,y=Math.round(p.y)-128;
   g.clearRect(0,0,256,256);g.save();g.translate(-x,-y);
   g.beginPath();g.rect(...f.area);g.clip();
   if(f.mask){
     const {box,progress}=f.mask;
     const [left,top,w,h]=box;
     if(progress>0){
       g.beginPath();g.rect(x-1,y-1,258,258);
       g.roundRect(left,top,w,h,Math.min(w,h)*.1);g.clip('evenodd');
       const scale=Math.min(1,Math.min(w,h)/(2*ball.b.r+12));
       const k=scale+(1-scale)*progress;
       g.translate(p.x,p.y);g.scale(k,k);g.translate(-p.x,-p.y);
       ball.draw(g);
     }
   }else ball.draw(g);
   g.restore();
   const data=pixels(canvas);
   if(f.ballOpacity<1){
    // WebView returns straight RGBA, native canvas returns premultiplied BGRA.
    const straight=data instanceof Uint8ClampedArray;
    for(let i=3;i<data.length;i+=4){
     if(!data[i])continue;
     for(let j=straight?i:i-3;j<=i;j++)data[j]=Math.round(data[j]*f.ballOpacity);
    }
   }
   return {x,y,data};
 };
}
if(!isMainThread){
  const render=renderer(),drawBall=ballRenderer();
  parentPort.on('message',f=>{
    const data=render(f);
    const ball=f.ball&&!f.skipBall?drawBall(f):null;
    parentPort.postMessage({id:f.id,lineY:f.lineY,hit:f.hit,x:f.x,y:f.y,state:f.state,size:f.size,data,ball},ball?[data.buffer,ball.data.buffer]:[data.buffer]);
  });
  parentPort.postMessage({ready:true});
}else if(require.main===module){
  const ctl=new Desktop(),free=[];
  let pending=null,shown=0,blocking=false;
  const effects=[];
  function schedule(){
    if(!pending||!free.length||blocking)return;
    const w=free.pop();w.postMessage(pending);pending=null;
  }
  for(let i=0;i<2;i++){
    const w=new Worker(__filename);
    w.on('message',m=>{
      free.push(w);
      if(!m.ready&&m.id>shown&&!blocking){
        shown=m.id;
        const h=Buffer.alloc(48);
        let fx=0;
        while(effects.length&&effects[0].id<=m.id)fx|=effects.shift().bits;
        h.writeInt32LE(fx|(m.hit?16:0)|((m.lineY||0)<<8),44);
        if(m.ball){h.writeInt32LE(1,32);h.writeInt32LE(m.ball.x,36);h.writeInt32LE(m.ball.y,40)}
        h.writeInt32LE(m.id);h.writeInt32LE(m.size,4);
        h.writeInt32LE(Math.round(m.x)-m.size/2,8);
        h.writeInt32LE(Math.round(m.y)-Math.floor(m.size*.68),12);
        h.write(m.state,16,15,'ascii');
        process.stdout.cork();
        process.stdout.write(h);
        if(m.ball)process.stdout.write(m.data);
        blocking=!process.stdout.write(m.ball?m.ball.data:m.data);
        process.stdout.uncork();
      }
      schedule();
    });
  }
  process.stdout.on('drain',()=>{blocking=false;schedule()});
  process.stdout.on('error',()=>process.exit(0));
  const lines=require('readline').createInterface({input:process.stdin});
  lines.on('line',line=>{
    const v=line.split(' '),f={id:+v[0],time:+v[1],mode:+v[2],x:+v[3],y:+v[4],cx:+v[5],cy:+v[6],width:+v[7],height:+v[8],scale:+v[9],orange:+v[10],wheelX:+v[11],wheelY:+v[12],reset:+v[13],play:+v[14],area:v.slice(15,19).map(Number),spots:[],edges:[],samples:[],actions:v.slice(22)};
    const [icons,ledges]=v[20].split('|');
    const parseRows=s=>s&&s!=='-'?s.split(';').map(row=>row.split(',').map(Number)):[];
    if(f.play===3){const [seconds,voice,personality,bond,operating]=icons.split(',');f.operating=+operating===1;f.personality=+personality;f.bond=+bond;f.unused=+seconds;f.chatter=+voice===1;}
    else if(f.reset)f.spots=parseRows(icons);
    f.edges=parseRows(ledges);
    if(v[21]&&v[21]!=='-')for(const point of v[21].split(';')){
      const [x,y,stamp]=point.split(',').map(Number);
      f.samples.push([x,y,Math.max(ctl.last,f.time-Math.max(0,(+v[19]-stamp)|0))]);
    }
    pending={...ctl.advance(f),id:f.id,size:2*Math.ceil(136*f.scale)};
    if(f.reset)effects.length=0;
    if(ctl.fx){effects.push({id:f.id,bits:ctl.fx});ctl.fx=0;}
    schedule();
  });
  lines.on('close',()=>process.exit(0));
}
module.exports={Desktop,renderer,api,ballRenderer,drawCat};
