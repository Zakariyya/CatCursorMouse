// Offline importer for the pinned public app.js. Only the cat sound bank is used at runtime.
const fs=require('fs'),crypto=require('crypto'),cp=require('child_process');
const s=fs.readFileSync(process.argv[2],'utf8');
if(crypto.createHash('sha256').update(s).digest('hex')!=='bc3184bbf91a544bdbc100ecf6ad12ddbe94932d9f0be573cea7cce19ef3510f')throw Error('Source changed');
const body=s.slice(s.indexOf('CA=(()=>{const A={x:0,z:0')+3,s.indexOf(',LA=[];aq.on("hit"'));
if(!body.endsWith('})()'))throw Error('ball');
fs.writeFileSync('web/yarn-core.cjs',"'use strict';\nconst B=2*Math.PI,$=Math.sin(22*Math.PI/180),z=Math.cos(22*Math.PI/180),rq=(a,l,h)=>Math.max(l,Math.min(h,a));\nmodule.exports=()=>"+body+";\n");
fs.mkdirSync('sounds',{recursive:true});
let names=[];
for(const [,name,data] of s.slice(s.indexOf('meow1:'),s.indexOf('};JV.loops')).matchAll(/(\w+):"([^"]+)"/g)){
  names.push(name);
  if(!/^(meow[1-4]|mew[12]|pats?|rub|drop|fall|roll|purr|sleep)$/.test(name))continue;
  const pcm=cp.execFileSync('ffmpeg',['-loglevel','error','-i','pipe:0','-ac','1','-ar','24000','-f','s16le','pipe:1'],{input:Buffer.from(data,'base64'),maxBuffer:4000000});
  fs.writeFileSync('sounds/'+name+'.pcm',pcm);
}
console.log(names.length,names.join(' '));
fs.writeFileSync('tools/sounds150.json',JSON.stringify(names));
