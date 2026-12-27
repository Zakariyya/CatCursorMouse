// Simulated window and toy. Run from repository root with a new MP4 output path.
const {api,drawCat}=require('../web/desktop.cjs');
const Roam=require('../web/roam.cjs');
const {createCanvas}=require('../web/node_modules/@napi-rs/canvas');
const cv=createCanvas(960,510),g=cv.getContext('2d');
const cp=require('child_process').spawn('ffmpeg',['-loglevel','error','-n','-f','rawvideo','-pix_fmt','rgba','-s','960x510','-r','60','-i','-','-c:v','libx264','-preset','veryfast','-crf','15','-pix_fmt','yuv420p',process.argv[2]],{stdio:['pipe','ignore','inherit']});
cp.on('exit',code=>process.exitCode=code||0);
function box(x,y,w,h,r,c){g.fillStyle=c;g.beginPath();g.roundRect(x,y,w,h,r);g.fill()}
function label(v,x,y,size,color='#244444'){g.fillStyle=color;g.font='600 '+size+'px "Microsoft YaHei"';g.fillText(v,x,y)}
let seed=17;Math.random=()=>((seed=(seed*1664525+1013904223)>>>0)/4294967296);
(async()=>{
 for(const win of [true,false]){
  const f={x:170,y:365,time:1000,actions:[],area:[0,0,960,510],scale:1.55,unused:120,edges:[],orange:true,personality:1};
  const r=new Roam(f,api);r.clear();r.yaw=r.pose.root.yaw=Math.PI/2;r.wait(40);
  if(!win){r.visible=true;r.placeToy(625,355,.02);r.touch=f.time;do{r.clear();r.playBall()}while(!r.queue[1].out)}
  const seen=new Set();
  for(let i=0;i<60*(win?6.6:6);i++){
   f.time+=1000/60;
   if(win&&i===60){f.edges=[[41,462,826,242]];seed=1;}
   const p=r.advance(f,1/60);
   seen.add(p.state);
   box(0,0,960,510,0,'#edf2ed');label('CAT CURSOR     /     v1.9.1',34,42,16,'#688680');
   label(win?'新窗口出现了':'一爪子把球拍出屏幕',34,84,29);
   label(win?'模拟桌面  ·  活泼':'模拟桌面  ·  出屏分支',35,115,15,'#688680');
   if(f.edges.length){
    box(385,242,518,320,15,'#fff');box(385,242,518,52,[15,15,0,0],'#c4d9d4');
    for(let n=0;n<3;n++)box(411+21*n,263,11,11,6,['#de856c','#f3b456','#639c89'][n]);
    for(let n=0;n<6;n++)box(414,320+32*n,n%3===0?295:412,12,6,'#edf2ed');
   }
   drawCat(g,p.pose,{x:p.x,y:p.y,scale:f.scale,coat:'orange'});
   if(p.ball)r.play.ball.draw(g);
   if(!cp.stdin.write(Buffer.from(cv.data())))await new Promise(ok=>cp.stdin.once('drain',ok));
  }
  console.log([...seen]);
 }
 cp.stdin.end()
})();
