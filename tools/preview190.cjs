// Local review only. Pass a new MP4 filename. No audio or screen capture.
const {api,drawCat}=require('../web/desktop.cjs');
const Roam=require('../web/roam.cjs');
const {createCanvas}=require('../web/node_modules/@napi-rs/canvas');
const cv=createCanvas(960,480),g=cv.getContext('2d');
const out=process.argv[2],toy=createCanvas(960,480),layer=toy.getContext('2d');
const cp=require('child_process').spawn('ffmpeg',['-loglevel','error','-n','-f','rawvideo','-pix_fmt','rgba','-s','960x480','-r','60','-i','-','-c:v','libx264','-preset','veryfast','-crf','15','-pix_fmt','yuv420p',out],{stdio:['pipe','ignore','inherit']});
cp.on('exit',code=>process.exitCode=code||0);
let seed=71;Math.random=()=>((seed=(seed*1664525+1013904223)>>>0)/4294967296);
function rect(x,y,w,h,r,c){g.fillStyle=c;g.beginPath();g.roundRect(x,y,w,h,r);g.fill()}
function text(v,x,y,size,color='#244444'){g.fillStyle=color;g.font='600 '+size+'px "Microsoft YaHei"';g.fillText(v,x,y)}
(async()=>{
 for(const [index,title,seconds,scale] of [[0,'抓影子  ·  0.4 倍速',3.3,2.7],[1,'跑开，回头，再走几步',4.3,1.15],[2,'翻出毛球  ·  双爪拖回',3.2,1.45],[3,'任务栏提醒  ·  模拟图标',4.8,1.25],[4,'毛球渐隐  ·  120 秒快放',4,1.7]]){
  const f={x:480,y:325,time:1000,actions:[],area:[0,0,960,480],scale,unused:120,edges:[],orange:true};
  const r=new Roam(f,api);r.clear();r.yaw=r.pose.root.yaw=Math.PI/2;
  if(index===0)r.shadow();
  if(index===1){r.x=220;f.x=150;r.escape(f,630);r.queue[0].roll=.99}
  if(index===2){r.x=830;r.y=300;r.queue=[{kind:'walk',crop:true,x:969,y:300,jog:true},{kind:'pull',nx:1,ny:0,crop:true,duration:1.75,reach:240}]}
  if(index===3){r.x=240;r.y=242;r.investigate(755,451)}
  if(index===4){r.visible=true;r.placeToy(590,310,.02);r.touch=f.time;r.wait(200)}
  r.wait(20);
  for(let i=0;i<60*seconds;i++){
   let dt=(index===0?.4:1)/60;f.time+=index===4?500:1000*dt;
   const p=r.advance(f,dt);
   rect(0,0,960,480,0,'#f1f3eb');text('CAT CURSOR     /     v1.9.0',36,46,16,'#748377');text(title,36,89,28);
   if(index===3){
    rect(0,422,960,58,0,'#dee5dd');
    for(let x=455;x<=855;x+=50){if(x===755)rect(x-22,429,44,44,9,'#ffb160');rect(x-12,439,24,24,6,x===755?'#267258':'#b0c1b4')}
   }
   if(index===4)text(Math.round(p.ballOpacity*100)+'%',630,215,24);
   drawCat(g,p.pose,{x:p.x,y:p.y,scale,coat:'orange'});
   if(p.ball){g.save();g.globalAlpha=p.ballOpacity;layer.clearRect(0,0,960,480);r.play.ball.draw(layer);g.drawImage(toy,0,0);g.restore()}
   if(!cp.stdin.write(Buffer.from(cv.data())))await new Promise(ok=>cp.stdin.once('drain',ok));
  }
 }
 cp.stdin.end()
})();
