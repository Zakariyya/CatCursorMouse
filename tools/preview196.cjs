// Two deliberately selected branches; render locally with the existing cat SFX.
const {api,drawCat}=require('../web/desktop.cjs');
const Roam=require('../web/roam.cjs'),fs=require('fs'),path=require('path');
const {createCanvas}=require('../web/node_modules/@napi-rs/canvas');
const cv=createCanvas(1080,490),g=cv.getContext('2d');
const voice=Buffer.alloc(12*48000);
let seed=196;Math.random=()=>((seed=(seed*1664525+1013904223)>>>0)/4294967296);
function rect(x,y,w,h,r,c){g.fillStyle=c;g.beginPath();g.roundRect(x,y,w,h,r);g.fill()}
function label(v,x,y,size,color='#244444'){g.fillStyle=color;g.font='600 '+size+'px "Microsoft YaHei"';g.fillText(v,x,y)}
const frames=[];
for(const during of [true,false]){
 const f={x:170,y:277,time:1000,actions:[],area:[0,0,1080,490],scale:1.25,edges:[],orange:true,chatter:true};
 const r=new Roam(f,api);r.clear();r.x=282;r.y=300;r.avoid=0;r.chatter=true;
 r.yaw=r.pose.root.yaw=Math.PI/2;
 for(let i=0;i<360;i++){
  f.x=80+Math.min(i,30)*4;
  if(i===30){
   r.avoid=40;do{r.escape(f,500)}while(!(during?r.queue[0].cry:r.queue[0].callAfter)||Math.abs(r.queue[0].dy)>.12||r.queue[0].sprint);
   r.block=.65;
  }else if(!i)r.wait(10);
  f.time+=1000/60;
  const p=r.advance(f,1/60);
  if(!r.active&&r.queue.length===0)r.wait(10);
  if(p.voice){
   console.log('voice at',frames.length/60);
   fs.readFileSync('sounds/'+(during?'meow4':'meow1')+'.pcm').copy(voice,frames.length*800);
  }
  frames.push({p,during,x:f.x});
 }
}
const file=path.join(fs.mkdtempSync(path.join(require('os').tmpdir(),'cat196-')),'calls.pcm');
fs.writeFileSync(file,voice);
const cp=require('child_process').spawn('ffmpeg',['-loglevel','error','-n','-f','rawvideo','-pix_fmt','rgba','-s','1080x490','-r','60','-i','-','-f','s16le','-ar','24000','-ac','1','-i',file,'-af','volume=0.35','-c:a','aac','-c:v','libx264','-preset','veryfast','-crf','15','-pix_fmt','yuv420p',process.argv[2]],{stdio:['pipe','ignore','inherit']});
cp.on('exit',code=>process.exitCode=code||0);
(async()=>{
 for(const [i,{p,during,x}] of frames.entries()){
  rect(0,0,1080,490,0,'#f5f2e9');label('CAT CURSOR     /     v1.9.6      ·     动作演示',36,49,17,'#807863');
  label(during?'01    边跑边叫':'02    停稳再叫',36,99,31);
  g.save();g.translate(x,277);g.beginPath();g.moveTo(0,0);g.lineTo(3,28);g.lineTo(10,21);g.lineTo(16,33);g.lineTo(21,30);g.lineTo(15,18);g.lineTo(25,18);g.closePath();g.fillStyle='#28373c';g.fill();g.restore();
  drawCat(g,p.pose,{x:p.x,y:p.y,scale:p.scale,coat:'orange'});
  rect(36,449,1008,5,2,'#e5e0d4');rect(36,449,1008*((i%360)+1)/360,5,2,'#d7a043');
  if(!cp.stdin.write(Buffer.from(cv.data())))await new Promise(ok=>cp.stdin.once('drain',ok));
 }
 cp.stdin.end()
})();
