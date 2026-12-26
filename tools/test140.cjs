const fs=require('fs'),{Desktop,renderer,api}=require('../web/desktop.cjs');
const render=renderer();
const make=(time,x,y,actions=[])=>({time,x,y,cx:x,cy:y,scale:1,orange:true,mode:2,width:3000,height:3000,actions,wheelX:0,wheelY:0});
let check=0,err=0,frames=0;
for(let velocity of [120,900,2400]){
 let d=new Desktop(),last,y=300,t=1000;
 for(let i=-54;i<=66;i++){
 t+=1000/120;
 if(i>0&&i<=48)y+=velocity/120;
 let p=d.advance(make(t,500,y));
 let row=require('./chrome-v1.4.0.json').find(r=>r[0]===velocity&&r[1]===Math.round(i/120*1000));
 if(row){check++;if(row[2]!==Math.round((p.rootY-last)*120)||row[4]!==p.state)err++}
 last=p.rootY;
 }
}
console.log('trace',check,err);if(err)throw Error('controller mismatch');
let seen=new Set(),hits=0;
for(let n of api.CatClips.names){
 let d=new Desktop(),a=new Set();
 for(let i=0;i<420;i++){
 let f=make(1000+i*1000/100,400,400,i===30?[n]:[]);
 let p=d.advance(f);
 if(p.hit)hits++;
 if(i%20===0){let data=render({...p,size:272});if(!data.some(x=>x))throw Error('empty');frames++;}
 a.add(p.state);seen.add(p.state);
 }
 console.log(n,[...a].join(','))
}
console.log('Total',seen.size,frames,hits);if(seen.size!==16)throw Error('incomplete coverage');
for(let n of ['left','right','both','wheel','drag','volume','shake']){
 let d=new Desktop(),a=new Set(),hits=0;
 for(let i=0;i<190;i++){
 let f=make(1000+i*1000/120,500,500);
 if(n==='wheel'&&i===25)f.wheelY=120;
 if(['left','right','both'].includes(n)&&i===25)f.actions=[n];
 if(n==='volume'&&i===25)f.actions=['VolumeUp'];
 if(n==='drag'){if(i===25)f.actions=['left'];if(i>25)f.x+=Math.min(160,(i-25)*2);if(i===130)f.actions=['release']}
 if(n==='shake'&&i>25&&i<120)f.x+=Math.round(115*Math.sin((i-25)*.37));
 let p=d.advance(f);a.add(p.state);if(p.hit)hits++;
 }
 console.log(n,[...a].join(','),hits)
}


let count=0,worst=0;
for(const scale of [.7,.9,1.15,1.45])for(const mode of [0,1,2])for(const side of ['left','both','right'])for(let j=0;j<8;j++){
 const d=new Desktop();let contact=false;
 for(let i=0;i<120;i++){
   let x=1000+Math.round(Math.min(i,59)*5*Math.sin(j*Math.PI/4)),y=900+Math.round(Math.min(i,59)*5*Math.cos(j*Math.PI/4));
   const f={...make(1000+i*1000/144,x,y,i===60?[side]:i===62?['release']:[]),mode,scale};
   const p=d.advance(f);
   if(p.hit){
     const bones=api.CatRig.solve(p.pose),l=api.CatRig.project(bones.legFL.toe),r=api.CatRig.project(bones.legFR.toe);
     let toe=side==='both'?{x:(l.x+r.x)/2,y:(l.y+r.y)/2}:side==='left'?l:r;
     const error=Math.hypot(Math.round(p.x)+scale*toe.x-x,Math.round(p.y)+scale*toe.y-y);
     if(error>.71)throw Error('contact '+error);
     worst=Math.max(worst,error);contact=true;count++;break;
   }
 }
 if(!contact)throw Error('no hit '+side);
}
console.log('toe',count,'max rounding error',worst);
