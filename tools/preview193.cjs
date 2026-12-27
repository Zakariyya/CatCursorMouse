// Local taskbar simulation. Choose each branch for demonstration, no live UI.
const {api,drawCat}=require('../web/desktop.cjs');
const Roam=require('../web/roam.cjs');
const {createCanvas}=require('../web/node_modules/@napi-rs/canvas');
const cv=createCanvas(960,570),g=cv.getContext('2d');
const cp=require('child_process').spawn('ffmpeg',['-loglevel','error','-n','-f','rawvideo','-pix_fmt','rgba','-s','960x570','-r','60','-i','-','-c:v','libx264','-preset','veryfast','-crf','15','-pix_fmt','yuv420p',process.argv[2]],{stdio:['pipe','ignore','inherit']});
cp.on('exit',code=>process.exitCode=code||0);
function box(x,y,w,h,r,c){g.fillStyle=c;g.beginPath();g.roundRect(x,y,w,h,r);g.fill()}
function label(v,x,y,size,color='#244444'){g.fillStyle=color;g.font='600 '+size+'px "Microsoft YaHei"';g.fillText(v,x,y)}
let seed=193;Math.random=()=>((seed=(seed*1664525+1013904223)>>>0)/4294967296);
const scenes=['tap','sniff','pounce','peek','nap'].map((name,i)=>{
 const f={x:22,y:30,time:1000,actions:[],area:[0,0,304,230],scale:1.04,edges:[],orange:true};
 const r=new Roam(f,api);r.x=96;r.y=108;r.yaw=r.pose.root.yaw=Math.PI/2;
 do{r.recentIcons=[];r.investigate(245,207)}while(r.lastReaction!==name);
 r.wait(40);
 return {r,f,title:['拍消息图标','低头嗅探','扑闪光','走开又偷看','图标打盹'][i]};
});
(async()=>{
 for(let i=0;i<60*13;i++){
  box(0,0,960,570,0,'#f3efe6');
  label('同一个提醒，五种反应',22,45,26);label('CAT CURSOR   /   v1.9.3      模拟任务栏',630,43,16);
  scenes.forEach(({r,f,title},j)=>{
   g.save();g.translate(16+312*(j%3)+(j>2?156:0),68+244*Math.floor(j/3));
   box(0,0,304,230,18,'#fff');g.clip();
   label('0'+(j+1)+'   '+title,18,31,16);
   box(0,184,304,46,0,'#e1e9e3');
   for(let x=45;x<=285;x+=40){
    if(x===245)box(x-19,188,38,38,9,i<70&&i%30<15?'#ffd18e':'#ffb96a');
    box(x-11,196,22,22,6,x===245?'#257860':'#b0c1b4');
   }
   f.time+=1000/60;
   const p=r.advance(f,1/60);
   drawCat(g,p.pose,{x:p.x,y:p.y,scale:f.scale,coat:'orange'});g.restore();
  });
  if(!cp.stdin.write(Buffer.from(cv.data())))await new Promise(ok=>cp.stdin.once('drain',ok));
 }
 cp.stdin.end()
})();
