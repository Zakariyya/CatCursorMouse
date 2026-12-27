'use strict';
const assert=require('node:assert/strict');
const {Desktop}=require('../web/desktop.cjs');
function replay(fps,path,operating=()=>false,hz=0){
 const d=new Desktop();let last=0,at=0,bite=false;
 for(let i=0;i<fps*1.6;i++){
  const t=i/fps,samples=[];
  if(hz)for(let k=Math.floor(last*hz)+1;k/hz<t;k++)samples.push([...path(k/hz),1000+k*1000/hz]);
  const [x,y]=path(t);
  const p=d.advance({time:1000+1000*t,x,y,mode:3,play:3,area:[0,0,1920,1080],width:1920,height:1080,scale:1,edges:[],actions:[],samples,operating:operating(t)});
  if(!at&&['chase','bite'].includes(d.roam.special))at=t;
  if(p.state==='bite')bite=true;
  last=t;
 }
 return {at,bite};
}
let positives=0,negatives=0;
for(const fps of [30,60,144])for(const hz of [0,125,1000]){
 const wave=t=>Math.sin(2*Math.PI*4.4*t);
 const shake=t=>[900+175*wave(t),510+9*Math.sin(20*t)];
 for(const path of [shake,t=>[900,510+150*wave(t)],t=>[900+110*wave(t),510+130*wave(t)],t=>[900+140*Math.sin(19*t),510+8*Math.cos(23*t)]]){
  const res=replay(fps,path,undefined,hz);
  assert(res.bite&&res.at<1,JSON.stringify({fps,hz,res}));positives++;
 }
 for(const path of [
  t=>[150+Math.min(t*8000,1600),420],
  t=>[900+35*Math.sin(50*t),510],
  t=>[900+220*Math.sin(12*t),510],
  t=>[900+190*wave(t),510+190*Math.cos(2*Math.PI*4.4*t)],
  t=>[900+175*wave(t),100+550*t],
  t=>[900+175*wave(Math.min(t,.42)),510],
  t=>[900+400*Math.sin(24*t),510+320*Math.sin(13*t)]
 ]){
  assert.equal(replay(fps,path,undefined,hz).at,0,String(path));negatives++;
 }
 for(const busy of [()=>true,t=>t%.31<.22,t=>t<1.38]){
  assert.equal(replay(fps,shake,busy,hz).at,0);negatives++;
 }
}
console.log('PASS',positives,'deliberate shakes and',negatives,'negative traces');
