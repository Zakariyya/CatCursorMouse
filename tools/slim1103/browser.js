// The original controller runs on the browser's JS thread. Frames are handed to
// Windows through three slots. Only small notifications cross the message pipe.
const host=chrome.webview;
const notify=s=>host.postMessage(s);
window.onerror=(msg,url,line)=>notify("error "+line+" "+msg);
const ctl=new Desktop(),catCanvas=renderer(),yarnCanvas=ballRenderer();
let slots;
const createCanvas=(width,height)=>new OffscreenCanvas(width,height);
function pixels(canvas){
 const {width:w,height:h}=canvas;
 return canvas.getContext("2d").getImageData(0,0,w,h).data;
}
function storePixels(dst,source){
 for(let i=0;i<source.length;i+=4){
  const a=source[i+3];
  dst[i]=(source[i+2]*a+127)/255;
  dst[i+1]=(source[i+1]*a+127)/255;
  dst[i+2]=(source[i]*a+127)/255;
  dst[i+3]=a;
 }
}
host.addEventListener("sharedbufferreceived",async event=>{
 const memory=event.getBuffer();
 slots=[0,1,2].map(i=>new Uint8Array(memory,i*1048576,1048576));
 try{
  const ctx=new OfflineAudioContext(1,1,24000);
  for(const [name,b64] of Object.entries(clips155)){
   const raw=Uint8Array.from(atob(b64),c=>c.charCodeAt(0));
   const pcm=(await ctx.decodeAudioData(raw.buffer)).getChannelData(0);
   const sound=new Int16Array(memory,0,pcm.length);
   for(let i=0;i<pcm.length;i++)sound[i]=Math.max(-32768,Math.min(32767,pcm[i]*32768));
   notify("sound "+name+" "+sound.length);
   await new Promise(resolve=>audioAck=resolve);
  }
  notify('ready');
 }catch(e){notify("error "+e.message)}
});
let audioAck;
host.addEventListener("message",e=>{
 const line=e.data;
 if(line==="ack"){audioAck();return}
 /*INPUT*/
 const pose=ctl.advance(f),size=2*Math.ceil(136*f.scale);
 const dst=slots[f.id%3],ball=pose.ball&&!pose.skipBall?yarnCanvas(pose):null;
 storePixels(dst,catCanvas({...pose,size}));
 if(ball)storePixels(dst.subarray(655360),ball.data);
 const fx=ctl.fx|(pose.hit?16:0)|((pose.lineY||0)<<8);ctl.fx=0;
 notify([f.id,size,Math.round(pose.x)-size/2,Math.round(pose.y)-Math.floor(size*.68),
  pose.state,fx,ball?1:0,ball?.x||0,ball?.y||0].join(" "));
});
notify("init");
