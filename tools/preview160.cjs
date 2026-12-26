// Run from the project directory with an output path. Two illustrative
// window rectangles feed the same path planner and skeleton as the live app.
const {api,drawCat}=require('../web/desktop.cjs');
const Stroll=require('../web/stroll.cjs');
const {createCanvas}=require('../web/node_modules/@napi-rs/canvas');
const cv=createCanvas(1080,560),g=cv.getContext('2d');
const cp=require('child_process').spawn('ffmpeg',['-v','error','-y','-f','rawvideo','-pix_fmt','rgba','-s','1080x560','-r','60','-i','-','-c:v','libx264','-preset','veryfast','-crf','15','-movflags','+faststart','-pix_fmt','yuv420p',process.argv[2]],{stdio:['pipe','ignore','inherit']});
function box(x,y,w,h,r,c){g.fillStyle=c;g.beginPath();g.roundRect(x,y,w,h,r);g.fill()}
function text(str,x,y,size,color){
 g.fillStyle=color;g.font='600 '+size+'px "Microsoft YaHei UI", "Microsoft YaHei", sans-serif';g.fillText(str,x,y)
}
function windowFrame(x,y,w,orange){
 g.save();g.shadowColor='#202E411F';g.shadowBlur=24;g.shadowOffsetY=8;
 box(x,y,w,285,12,'#fcfcfc');g.restore();
 box(x,y,w,43,[12,12,0,0],orange?'#FCE6BE':'#E3EAF6');
 for(let i=0;i<3;i++)box(x+18+i*19,y+17,10,10,5,['#EA866D','#E6B759','#75BA92'][i]);
 for(let i=0;i<4;i++)box(x+24,y+73+i*25,w*(i%2?.54:.77),10,5,'#EDEFF3');
}
(async()=>{
 for(const slow of [false,true]){
 const start=api.CatClips.clips.idle.pose(.05,0);start.root.yaw=Math.PI/2;
 const s=new Stroll({start:{scale:1.12},area:[0,0,1080,560],ball:{step(){},center(){return {x:480,y:500}},b:{}}},{x:97,y:343.28,pose:start},api);
 s.queue=[];let time=0,count=0;
 while(time<7.5){
 const dt=1/(slow?150:60);
 let p=s.advance({edges:[[1,97,262,350],[2,818,990,258]],scale:1.12,orange:false},dt);
 time+=dt;
 if(slow&&p.state!=='jump'&&count===0)continue;
 if(slow&&count&&p.state!=='jump'&&count++>340)break;
 count++;
 const bg=g.createLinearGradient(0,0,0,560);bg.addColorStop(0,'#ECF4F7');bg.addColorStop(1,'#C6DAE1');g.fillStyle=bg;g.fillRect(0,0,1080,560);
 windowFrame(28,350,291,false);windowFrame(760,258,292,true);
 text('Cat Cursor   /   v1.6.0',32,44,19,'#516579');
 text(slow?'0.4×   慢动作':'1×   实时速度',32,73,16,'#516579');
 drawCat(g,p.pose,{x:p.x,y:p.y,scale:p.scale,coat:'black'});
 if(!cp.stdin.write(Buffer.from(cv.data())))await new Promise(r=>cp.stdin.once('drain',r));
 }
 }
 cp.stdin.end()
})()
