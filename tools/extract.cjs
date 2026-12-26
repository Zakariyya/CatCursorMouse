const fs=require('fs'),pw=require(process.env.PW_MODULE || 'playwright');
(async()=>{
const browser=await pw.chromium.launch({channel:'chrome',headless:true,args:['--disable-background-networking']});
try {
const page=await browser.newPage({offline:true});
await page.route('**/*',r=>r.abort());
const s=fs.readFileSync('current.js','utf8'), end=s.indexOf(',function(UA)',s.indexOf('UA.CatClips='));
if(require('crypto').createHash('sha256').update(s).digest('hex')!=='3305bf0f2995f1d3fee572dc7f1dfe07731255032ff63a42fe1a642073837dcf')throw Error('Different app.js revision, verify clip format first');
await page.addScriptTag({content:s.slice(0,end)+'})();'});
const data=await page.evaluate(()=>{
let out={};
for(const name of CatClips.names){
let c=CatClips.clips[name], samples=[];
for(let i=0;i<=120;i++){
const p=c.pose(i/120,0),b=CatRig.solve(p);
samples.push([...[b.pelvis,b.chest,b.head,b.legFL.paw,b.legFR.paw,b.legBL.paw,b.legBR.paw,...b.tail].flatMap(v=>[v.x,v.y,v.z]),p.head.pitch,p.head.roll,p.head.yaw,p.earL.pitch,p.earR.pitch,p.eyes.open,p.root.pitch,p.root.roll,p.root.yaw]);
}
out[name]={duration:c.duration,frames:c.frames,samples};
}
return out;
});
fs.writeFileSync('motions.json',JSON.stringify(data));
console.log(await page.evaluate(()=>[CatClips.strideLength,CatClips.clips.pawBoth.hit]));
fs.mkdirSync('atlas',{recursive:true});
for(let name of ['roll','meow'])for(let coat of ['orange','black']){
const n=name==='roll'?48:32,frames=name==='roll'?60:42;
for(let d=0;d<n;d++){
let url=await page.evaluate(({name,coat,d,n,frames})=>{
let can=document.createElement('canvas'),size=name==='roll'?224:208;can.width=size*8;can.height=size*Math.ceil(frames/8);
let g=can.getContext('2d'),yaw=d*Math.PI*2/n;
CatRig.coat=coat;
for(let i=0;i<frames;i++){
let p;
if(name==='roll' && i>=48){
 const u=(i-48)/11;
 p=CatPose.lerp(CatClips.clips.idle.pose(0,yaw),CatClips.clips.roll.pose(.9,yaw),u*u*(3-2*u));
}else p=CatClips.clips[name].pose(i/(name==='roll'?48:frames-1),yaw);
p.root.yaw+=yaw;
g.save();g.translate(i%8*size,Math.floor(i/8)*size);g.beginPath();g.rect(0,0,size,size);g.clip();
CatRig.draw(g,p,{x:size/2,y:name==='roll'?165:177,scale:1,coat});g.restore();
}
return can.toDataURL().split(',')[1];
},{name,coat,d,n,frames});
fs.writeFileSync('atlas/'+coat+'_'+name+'_'+d+'.png',Buffer.from(url,'base64'));
}
console.log(name,coat)
}
}finally{await browser.close()}
})().catch(e=>{console.error(e.message.slice(0,600));process.exitCode=1});



