const fs=require('fs'),z=require('zlib'),sharp=require(process.env.SHARP_MODULE || 'sharp');
(async()=>{
let fd=fs.openSync('motion-v1.bin','w'),samples=JSON.parse(fs.readFileSync('motions.json','utf8'));
for(let n of ['idle','walk','run','pawLeft','pawRight','pawBoth','sit','lieDown','sleep','wake','stretch','loading']){
 let a=new Float32Array(samples[n].samples.flat());if(a.length!==121*69)throw Error(n);fs.writeSync(fd,Buffer.from(a.buffer))
}
let edges=0;
for(let coat of ['black','orange'])for(let name of ['roll','meow']){
const n=name==='roll'?48:32,frames=name==='roll'?60:42;
for(let i=0;i<n;i++){
 let size=name==='roll'?224:208;let image=await sharp('atlas/'+coat+'_'+name+'_'+i+'.png').ensureAlpha().raw().toBuffer()
 for(let f=0;f<frames;f++){
 let frame=Buffer.alloc(size*size*4)
 for(let y=0;y<size;y++){
 let pos=((Math.floor(f/8)*size+y)*8*size+f%8*size)*4;
 for(let x=0;x<size;x++,pos+=4){
 let a=image[pos+3],j=(y*size+x)*4;
 if(a && (!x||!y||x===size-1||y===size-1))edges++;
 for(let c=0;c<3;c++)frame[j+c]=Math.round(image[pos+2-c]*a/255);
 frame[j+3]=a;
 }}
 let data=z.deflateRawSync(frame,{level:3}),head=Buffer.alloc(4);head.writeInt32LE(data.length);fs.writeSync(fd,head);fs.writeSync(fd,data)
 }
}
}
fs.closeSync(fd);console.log('edges',edges)
})();




