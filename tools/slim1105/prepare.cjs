'use strict';
const fs=require('fs'),path=require('path');
const [out,flavor,source]=process.argv.slice(2);
const slim=flavor==='System';
const read=p=>fs.readFileSync(p,'utf8').replace(/\r/g,'').replace(/^\uFEFF/,'');
const write=(p,data)=>fs.writeFileSync(path.join(out,p),data);
const between=(s,a,b)=>{let i=s.indexOf(a),j=s.indexOf(b,i);if(i<0||j<0)throw Error(a+'..'+b);return s.slice(i,j)};
const shared='tools/slim1104/';
fs.mkdirSync(path.join(out,'data/sprites'),{recursive:true});
fs.mkdirSync(path.join(out,'data/web'),{recursive:true});
const {api}=require('../../web/desktop.cjs');
const names=['idle','walk','run','pawLeft','pawRight','pawBoth','sit','lieDown','sleep','wake','stretch','loading','roll','meow'];
const packed=fs.readFileSync('sprites/motion-v1.bin');
const data=Buffer.alloc(14*121*69*2);
let cursor=0;
for(const [clip,key] of names.entries()){
 const all=[];
 for(let i=0;i<121;i++){
  const p=api.CatClips.clips[key].pose(i/120,0),b=api.CatRig.solve(p);
  const a=[...[b.pelvis,b.chest,b.head,b.legFL.paw,b.legFR.paw,b.legBL.paw,b.legBR.paw,...b.tail].flatMap(v=>[v.x,v.y,v.z]),p.head.pitch,p.head.roll,p.head.yaw,p.earL.pitch,p.earR.pitch,p.eyes.open,p.root.pitch,p.root.roll,p.root.yaw];
  if(a.length!==69)throw Error('pose');
  all.push(a);
 }
 for(let k=0;k<69;k++){
  let last=0;
  for(let i=0;i<121;i++){
   const j=(clip*121+i)*69+k;
   const val=clip<12?packed.readFloatLE(j*4):all[i][k];
   const q=Math.round(val*(k<60?256:2048));
   if(!Number.isFinite(q)||Math.abs(q)>32767)throw Error(key+' '+k+' '+val);
   data.writeUInt16LE((q-last)&65535,cursor);cursor+=2;last=q;
  }
 }
}
write("data/sprites/curves.bin",data);
let m=read("MotionBank.cs");
m=m.slice(0,m.indexOf('        const int Channels'))+
'        const int Channels=69,Samples=121;\n'+
'        readonly float[] curves=new float[14*Samples*Channels];\n'+
'        public MotionBank(){using(var r=new BinaryReader(File.OpenRead(Path.Combine(Bundle1105.Root,"sprites","curves.bin")))){\n'+
'          for(int c=0;c<14;c++)for(int k=0;k<69;k++){short v=0;for(int i=0;i<121;i++){v=unchecked((short)(v+r.ReadInt16()));curves[(c*121+i)*69+k]=v/(k<60?256f:2048f);}}\n'+
'        }}\n'+between(m,'        public void Blend','        public void Paint')+
'        public void Dispose(){}\n    }\n'+m.slice(m.indexOf('    sealed partial class CatRig'));
m=m.replace('// Blend from','if(state=="roll")bank.Blend(pose,12,RollCycle-Math.Floor(RollCycle),Tuck);\n            if(state=="meow")bank.Blend(pose,13,Math.Min(1,age/1.1),1);\n            // Blend from');
write('MotionBank.cs',m);
const rig=read('CatRig.cs');
write('CatRig.cs',rig.replace(between(rig,'            if((state=="roll"','            for(int i=0;i<5;i++)Oval'),''));
for(const name of ['CatCursor','Dashboard','ShellSpots','CursorGuard','Play','Update']){
 let s=read(name+'.cs').replaceAll('AppDomain.CurrentDomain.BaseDirectory','Bundle1105.Root').replace('static void Main(string[] args)','internal static void Main(string[] args)');
 write(name+'.cs',s);
}
write('UpdateKey.cs',read('tools/slim180/UpdateKey.cs'));
const web=read('WebEngine.cs');
if(slim){
 const ss=read(source);
 const cached=source.endsWith('engine.html');
 if(cached&&require('crypto').createHash('sha256').update(fs.readFileSync(source)).digest('hex')!=='071956a7ad68cf1b8cc02221dbf5fc85e908df1c68d0a44d30c90a260fd98fb4')throw Error('invalid cached engine');
 if(!cached&&require('crypto').createHash('sha256').update(fs.readFileSync(source)).digest('hex')!=='bc3184bbf91a544bdbc100ecf6ad12ddbe94932d9f0be573cea7cce19ef3510f')throw Error('invalid source');
 const audio=cached?JSON.parse(ss.split('const clips155=')[1].split(';')[0]):Object.fromEntries([...between(ss,'meow1:','};JV.loops').matchAll(/(\w+):"([^"]+)"/g)].slice(0,14).map(m=>[m[1],m[2]]));
 const desktop=read('web/desktop.cjs');
 let js=read('web/core-v1.4.0.js')+'\n;(()=>{\n'+
 'const makeBall=(()=>{'+read('web/yarn-core.cjs').replace('module.exports=','return ')+'})();\n'+
 'const Play=(()=>{'+read('web/play.cjs').replace("require('./yarn-core.cjs')","makeBall").replace("module.exports=Play;","return Play;")+'})();\n'+
 'const api={CatPose,CatClips,CatRig};const Stroll=(()=>{'+read('web/stroll.cjs').replace("module.exports=Stroll;","return Stroll;")+'})();\n'+
 'const Roam=(()=>{'+read('web/roam.cjs').replace("const Stroll=require('./stroll.cjs');","").replace("require('./yarn-core.cjs')","makeBall").replace("module.exports=Roam;","return Roam;")+'})();\n'+
 between(desktop,'// Solve the screen-space','function pixels(canvas)')+
 between(desktop,'function ballRenderer()', 'if(!isMainThread)')+
 'const clips155='+JSON.stringify(audio)+';\n'+
 read(shared+'browser.js').replace('/*INPUT*/',between(desktop,"    const v=line.split(' ')",'    pending={...ctl.advance(f)')).replace('const createCanvas=(width,height)=>new OffscreenCanvas(width,height);','function createCanvas(width,height){return new OffscreenCanvas(width,height)}')+
 '\n})();';
 js=js.replace("const {createCanvas}=require('@napi-rs/canvas');",'').replaceAll("require('./yarn-core.cjs')()","makeBall()").replaceAll("require('@napi-rs/canvas').createCanvas","createCanvas").replaceAll("getContext('2d')","getContext('2d',{willReadFrequently:true})");
 if(/<\/script/i.test(js))throw Error('script');
 new Function(js);
 write("data/engine.html","<!doctype html><meta charset=utf-8><meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'; script-src 'unsafe-inline'\"><script>"+js+"</script>");
 write("WebEngine.cs",read(shared+'BrowserEngine.cs').replaceAll('Bundle1104','Bundle1105').replace('/*PRESENT*/',between(web,'        public bool Present','        public void Dispose()')));
}else{
 write('WebEngine.cs',web.replace(/string node=Path.Combine\(Environment.GetFolderPath.*\n.*ProgramW6432.*\n/,'string node=Path.Combine(root,"runtime","node.exe");\n'));
}
let sound=read('Sound.cs');
if(slim)sound=sound.replace(between(sound,'   string dir=','   if(output)'),"").replace('readonly Dictionary<string,short[]> bank','static readonly Dictionary<string,short[]> bank').replace('  readonly List<Voice>', '  public static void Install(string name,short[] data){bank[name]=data;}\n  public static int Loaded{get{return bank.Count;}}\n  readonly List<Voice>');
else sound=sound.replace('  readonly List<Voice>', '  public static int Loaded;\n  readonly List<Voice>').replace('   if(output)','   Loaded=bank.Count;\n   if(output)');
write('Sound.cs',sound);
const prep=between(read('tools/Bundle154.cs'),'  public static string Root;','  public static bool Init').replaceAll('1.5.4','1.10.5').replace('zip.GetEntry(name).Open()','Unpack(zip,name)');
write("Bootstrap.cs",read("tools/slim1105/Bootstrap.cs").replace('/*PREPARE*/',prep));
for(const coat of ['black','orange']){
 const original=fs.readFileSync('sprites/'+coat+'.ico');
 const count=original.readUInt16LE(4);
 let entries=[],images=[],offset=6;
 for(let i=0;i<count;i++){
  let pos=6+16*i;if(!original[pos]||original[pos]>64)continue;
  const entry=Buffer.from(original.subarray(pos,pos+16)),start=entry.readUInt32LE(12);
  entries.push(entry);images.push(original.subarray(start,start+entry.readUInt32LE(8)));offset+=16;
 }
 const head=Buffer.from(original.subarray(0,6));head.writeUInt16LE(entries.length,4);
 entries.forEach((e,i)=>{e.writeUInt32LE(offset,12);offset+=images[i].length});
 write('data/sprites/'+coat+'.ico',Buffer.concat([head,...entries,...images]));
}
for(const name of ['blank_arrow.cur','blank_ibeam.cur'])write('data/'+name,fs.readFileSync(name));
if(slim){
 const hero=read('tools/hero150.cjs').replaceAll("require('../","require('../../").replace('520,260','260,130').replace('g.scale(2,2)','g.scale(1,1)').replace("require('fs').writeFileSync('web/'","write('data/web/'");
 new Function("require","write",hero)(require,write);
}
