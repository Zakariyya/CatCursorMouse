'use strict';
const create=require('./yarn-core.cjs');
const sin=Math.sin(22*Math.PI/180),cos=Math.cos(22*Math.PI/180);
const ease=t=>t*t*(3-2*t);
let lastWall=-1,lastIcon='';
class Play {
 constructor(f){
  this.area=f.area;this.auto=f.play===2;this.age=0;this.next=0;this.round=0;
  const [l,t,w,h]=f.area;
  this.ball=create();
  this.ball.bounds(l,w,t,t+h,Math.max(.85,f.scale),true);
  const b=this.ball.b;
  this.start=f;
  const chance=Math.random();
  const tries=this.auto?(1+Math.floor(5*chance**2.2)):1;
  if(this.auto&&f.spots?.length){
   this.planIcons(f,tries);
   this.place(0);
   for(const p of b.tail){p.x=b.x;p.z=b.z}
   return;
  }
  this.wall=(lastWall+1+Math.floor(Math.random()*(lastWall<0?4:3)))%4;
  lastWall=this.wall;
  const vertical=this.wall<2;
  this.nx=[1,-1,0,0][this.wall];this.ny=[0,0,1,-1][this.wall];
  const span=vertical?h:w,depth=vertical?w:h;
  const inset=Math.min(span*.23,Math.max(105*f.scale,span*.14));
  this.stops=[];this.index=0;
  let previous={x:f.x,y:f.y},time=0;
  // Search neighbouring patches along an edge, without revisiting a patch.
  const forward=Math.random()<.5;
  for(let i=0;i<tries;i++){
   const band=forward?i:tries-1-i;
   const fraction=(band+.15+Math.random()*.7)/tries;
   const along=inset+fraction*(span-2*inset);
   const ex=vertical?(this.nx===1?l:l+w):l+along;
   const ey=vertical?t+along:(this.ny===1?t:t+h);
   const x=ex+this.nx*20,y=ey+this.ny*20;
   const distance=Math.hypot(previous.x-x,previous.y-y);
   const duration=Math.max(i===0?1.1:.6,distance/(i===0?245:215));
   const stop={ex,ey,x,y,from:previous,begin:time,arrive:time+duration,duration};
   this.stops.push(stop);
   time=stop.arrive+.44+Math.random()*.91;previous={x,y};
  }
  this.home=this.stops.at(-1);
  this.travel=this.home.arrive;
  this.reach=Math.min(245,depth*.31);
  this.bend=(vertical?this.home.ey<t+h/2:this.home.ex<l+w/2)?52:-52;
  this.place(-b.r-36);
  for(const p of b.tail){p.x=b.x;p.z=b.z}
 }
 planIcons(f,tries){
  const [l,t,w,h]=f.area;
  const boxes=f.spots.slice();
  for(let i=boxes.length-1;i>0;i--){
   const j=Math.floor(Math.random()*(i+1));[boxes[i],boxes[j]]=[boxes[j],boxes[i]];
  }
  if(boxes.length>1&&String(boxes[0])===lastIcon)boxes.push(boxes.shift());
  const home=boxes.shift();
  lastIcon=String(home);
  this.stops=[];this.index=0;
  let previous=f,time=0;
  for(const box of boxes.slice(0,tries-1).concat([home])){
   const x=box[0]+box[2]/2,y=box[1]+box[3]/2;
   const duration=Math.max(this.stops.length ? .65 : 1.05,Math.hypot(previous.x-x,previous.y-y)/245);
   const stop={x,y,ex:x,ey:y,from:previous,begin:time,arrive:time+duration,duration};
   this.stops.push(stop);time=stop.arrive+.44+Math.random()*.91;previous={x,y};
  }
  this.home=this.stops.at(-1);this.travel=this.home.arrive;
  this.nx=this.home.x<l+w/2?1:-1;this.ny=0;
  this.reach=Math.min(180,w*.36);
  this.bend=this.home.y<t+h/2?65:-65;
  this.mask={box:home,progress:0};
  this.icon=true;
  this.home.x+=this.nx*62*f.scale;
  this.home.y+=this.bend*.6;
  this.travel+=.65;
 }
 place(distance){
  const b=this.ball.b;
  b.x=this.home.ex+this.nx*distance;
  b.z=(this.home.ey+this.ny*distance+b.r*cos)/sin;
 }
 kick(){
  const b=this.ball.b,[x,y,w,h]=this.area;
  const theta=this.icon&&!this.round?-this.nx:(b.x<x+w/2?1:-1);
  b.vx*=.08;b.vz*=.08;
  const power=Math.min(1.15,this.start.scale);
  this.ball.push(theta*(190+Math.random()*85)*power,(b.z*sin<y+h*.52?1:-1)*(50+Math.random()*80)*power,65+Math.random()*45);
  this.round++;this.next=this.age+2.7+Math.random();this.awaiting=false;
  if(this.round===1)this.quietAt=this.age+6;
  if(this.round===2)this.quietAt=this.age+2.4;
 }
 hit(e){
  const b=this.ball.b;
  if(this.auto){
   if(this.awaiting)this.kick();
  }else if(!this.held && Math.hypot(e.x-b.x,e.y-b.z*sin)<b.r+32*this.start.scale){
   const angle=this.yaw+(e.side==='left'?-.22:e.side==='right'?.22:0);
   const v=(760+160*this.start.scale)*(e.side==='both'?1.4:1);
   b.vx*=.2;b.vz*=.2;this.ball.push(Math.sin(angle)*v,Math.cos(angle)*v,210);
  }
 }
 carry(p,dt,dx,dy){
  this.heldFor=(this.heldFor||0)+dt;
  const b=this.ball.b,r=b.r,yaw=p.pose.root.yaw;
  const mx=p.hotspot.x,my=p.hotspot.y+r*cos;
  const g=p.grip,w=g?g.g:0;
  const x=g?g.x+Math.sin(yaw)*r*.85+dx:mx;
  const y=g?g.y+Math.cos(yaw)*r*.85*sin+dy:my;
  const k=Math.max(1-Math.exp(-dt/.035),Math.min(1,this.heldFor/.3));
  let targetX=mx+(x-mx)*w,targetY=my+(y-my)*w;
  if(this.mask){
    const u=Math.min(1,Math.max(0,(this.age-this.travel)/1.6));
    const progress=ease(Math.min(1,u/.68));
    const dist=(this.mask.box[2]/2+r+14)*progress+
      (this.reach-this.mask.box[2]/2-r-14)*ease(Math.max(0,(u-.42)/.58));
    targetX=this.home.ex+this.nx*dist;
    targetY=this.home.ey+r*cos+this.bend*ease(Math.max(0,(u-.42)/.58));
    this.mask.progress=progress;
    if(u<.5)for(const pt of b.tail){pt.x=this.home.ex;pt.z=this.home.ey/sin;}
  }
  this.ball.carry(b.x+(targetX-b.x)*k,b.z+(targetY/sin-b.z)*k,dt);
  this.ball.step(dt,true);
 }
 // Keep the paws on the ball while the cat backs away from the hiding place.
 gripPose(pose,x,y,scale,rig){
  const u=this.age-this.travel;
  if(!this.icon||u<-.36||u>1.99)return {pose,x,y};
  const weight=ease(Math.min(1,(u+.36)/.36,(1.99-u)/.39));
  const yaw=pose.root.yaw;
  const target=-this.nx*Math.PI/2;
  const delta=yaw-target-(this.gripAngle||0);
  this.gripAngle=(this.gripAngle||0)+Math.atan2(Math.sin(delta),Math.cos(delta));
  const facing=target+this.gripAngle*(1-weight);
  pose={...pose,root:{...pose.root,yaw:facing}};
  const bones=rig.solve(pose),a=rig.project(bones.legFL.toe),b=rig.project(bones.legFR.toe);
  const ball=this.ball.center();
  const bx=u<1.6?ball.x:this.release.x;
  const by=u<1.6?ball.y:this.release.y;
  x+=(bx+this.nx*this.ball.b.r*.30-(a.x+b.x)*scale/2-x)*weight;
  y+=(by-(a.y+b.y)*scale/2-y)*weight;
  return {pose,x,y};
 }
 // Filter the automatic controller only. A change of paw constraint or
 // chase target must not reposition the entire overlay in a single frame.
 smooth(x,y,pose,dt){
  const pos=this.motion||(this.motion={x,y,tx:x,ty:y,yaw:pose.root.yaw});
  const k=-Math.expm1(-dt/.031);
  pos.tx+=(x-pos.tx)*k;pos.ty+=(y-pos.ty)*k;
  const dx=pos.tx-pos.x,dy=pos.ty-pos.y;
  const gain=Math.min(19,330/Math.max(.001,Math.hypot(dx,dy)));
  const vx=pos.vx||0,vy=pos.vy||0;
  const ax=dx*gain-vx,ay=dy*gain-vy;
  const blend=Math.min(-Math.expm1(-dt/.027),2300*dt/Math.max(.001,Math.hypot(ax,ay)));
  pos.vx=vx+ax*blend;pos.vy=vy+ay*blend;
  pos.x+=pos.vx*dt;pos.y+=pos.vy*dt;
  const angle=pose.root.yaw-pos.yaw;
  const turn=Math.atan2(Math.sin(angle),Math.cos(angle))*(-Math.expm1(-dt/.055));
  pos.yaw+=Math.max(-9*dt,Math.min(9*dt,turn));
  return {x:pos.x,y:pos.y,pose:{...pose,root:{...pose.root,yaw:pos.yaw}}};
 }
 advance(f,c,dt){
  this.age+=dt;
  const ball=this.ball,b=ball.b,[l,t,w,h]=this.area;
  const hold=()=>c.grab({height:b.r*1.45/f.scale,dy:b.r*cos});
  if(!this.auto){
   if(this.age<.5&&!this.held&&!f.actions.includes('yarn')){
    this.place(-b.r-36+(b.r+106)*ease(this.age*2));
    ball.step(dt,true);
   }else{
    if(f.actions.includes('yarn')){this.heldFor=0;this.held=hold();}
    if(this.held&&f.actions.includes('release')){
     c.drop();this.held=false;ball.push(0,0,65);
    }
    if(!this.held)ball.step(dt,false);
   }
   return f;
  }
  let x,y;
  const u=this.age-this.travel;
  if(u<0){
   while(this.index<this.stops.length-1 && this.age>=this.stops[this.index+1].begin)this.index++;
   const stop=this.stops[this.index];
   const k=ease(Math.min(1,(this.age-stop.begin)/stop.duration));
   x=stop.from.x+(stop.x-stop.from.x)*k;
   y=stop.from.y+(stop.y-stop.from.y)*k;
   if(this.icon&&stop===this.home&&this.age>=stop.arrive){
    const turn=ease((this.age-stop.arrive)/.65);
    x+=(stop.ex-stop.x)*turn;y+=(stop.ey-stop.y)*turn;
   }else if(this.age>=stop.arrive&&!stop.tried){
    stop.tried=true;
    if(Math.random()<.78)c.press(Math.random()<.5?'right':'left',x,y,f.time);
   }
  }else if(u<1.6){
   if(!this.held)this.held=hold();
   const k=ease(u/1.6),distance=10+this.reach*k;
   x=this.home.ex+this.nx*distance+(this.ny?this.bend*k:0);
   y=this.home.ey+this.ny*distance+(this.nx?this.bend*k:0);
  }else{
   if(this.held){c.drop();this.held=false;this.release=ball.center();this.kick();this.mask=null;}
   ball.step(dt,false);
   const target=ball.center();x=target.x;y=target.y;
   if(this.round<2 && this.age>this.next && this.prev && Math.hypot(this.prev.x-x,this.prev.y-y)<b.r+44*f.scale){
    this.awaiting=true;this.next=this.age+.6;
    c.press(this.round%2?'left':'right',x,y,f.time);
   }
  }
  return {...f,x,y,mode:2,actions:[],samples:[]};
 }
}
module.exports=Play;
