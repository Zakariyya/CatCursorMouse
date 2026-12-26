const fs=require('fs'),pw=require('playwright');
(async()=>{
let chrome=await pw.chromium.launch({channel:'chrome',headless:true});try{
let page=await chrome.newPage({offline:true});
const s=fs.readFileSync('web/core-v1.4.0.js','utf8');
await page.addScriptTag({content:s});
const results=await page.evaluate(()=>{
let arr=[];
for(let velocity of [120,900,2400]){
let c=CatController.create({x:500,y:300,scale:1,reducedMotion:false});c.setBounds(3000,3000);
let t=1000,y=300,last;
for(let i=-54;i<=66;i++){
 t+=1000/120;
 if(i>0&&i<=48)y+=velocity/120;
 if(i===-54||i>0&&i<=48)c.pointerMove(500,y,t);
 let p=c.update(1/120,t);
 if([0,1,2,3,4,6,8,10,12,16,24,36,48,49,51,54,60,66].includes(i))arr.push([velocity,Math.round(i/120*1000),Math.round((p.y-last)*120),Math.round(p.away*10)/10,p.state,Math.round(c._.speed)]);
 last=p.y;
}
}
return arr;
});fs.writeFileSync('tools/chrome-v1.4.0.json',JSON.stringify(results));console.log(results.map(r=>r.join(' ')).join('\n'));
}finally{await chrome.close()}
})()


