// Local simulated UI with the production motion controller.
const {api,drawCat}=require('../web/desktop.cjs');
const Roam=require('../web/roam.cjs');
const {createCanvas}=require('../web/node_modules/@napi-rs/canvas');
const cv=createCanvas(960,510),g=cv.getContext('2d');
const cp=require('child_process').spawn('ffmpeg',['-loglevel','error','-n','-f','rawvideo','-pix_fmt','rgba','-s','960x510','-r','60','-i','-','-c:v','libx264','-preset','veryfast','-crf','15','-pix_fmt','yuv420p',process.argv[2]],{stdio:['pipe','ignore','inherit']});
cp.on('exit',code=>process.exitCode=code||0);
function box(x,y,w,h,r,c){g.fillStyle=c;g.beginPath();g.roundRect(x,y,w,h,r);g.fill()}
function label(v,x,y,size,color='#244444'){g.fillStyle=color;g.font='600 '+size+'px "Microsoft YaHei"';g.fillText(v,x,y)}
(async()=>{
 for(const popup of [true,false]){
  const scale=1.65,edge=[-219,100,855,332];
  const f={x:65,y:95,scale,orange:true,time:1000,actions:[],area:[0,0,960,510],edges:popup?[]:[edge]};
  const r=new Roam(f,api);r.clear();r.x=popup?505:258;r.y=popup?298:332-6*scale;r.yaw=r.pose.root.yaw=Math.PI/2;
  if(!popup)r.walk(820,r.y,edge);
  r.wait(40);
  const seen=new Set();
  for(let i=0;i<(popup?260:350);i++){
   const trigger=popup?68:104;
   f.time+=1000/60;
   f.actions=popup&&i===trigger?['popup:19:180:135:642:429']:[];
   if(i===trigger)f.edges=popup?[[19,260,562,135]]:[];
   const p=r.advance(f,1/60);
   seen.add(p.state);
   box(0,0,960,510,0,'#edf2ed');label('CAT CURSOR     /     v1.9.5     ·     模拟桌面',34,42,16,'#688680');
   label(popup?'突然弹出窗口，吓了一跳':'脚下的横线消失了',34,84,29);
   if(popup&&i>=trigger){
    box(180,135,462,294,15,'#fff');box(180,135,462,52,[15,15,0,0],'#c4d9d4');
    for(let n=0;n<3;n++)box(208+21*n,155,11,11,6,['#de856c','#f3b456','#639c89'][n]);
    for(let n=0;n<6;n++)box(210,212+32*n,n%3===0?270:380,12,6,'#edf2ed');
   }
   if(!popup&&i<trigger)box(45,332,870,4,2,'#83a699');
   drawCat(g,p.pose,{x:p.x,y:p.y,scale,coat:'orange'});
   if(!cp.stdin.write(Buffer.from(cv.data())))await new Promise(ok=>cp.stdin.once('drain',ok));
  }
  console.log([...seen]);
 }
 cp.stdin.end()
})();
