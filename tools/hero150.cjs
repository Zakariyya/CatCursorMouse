const {Desktop,api}=require('../web/desktop.cjs');
const {createCanvas}=require('../web/node_modules/@napi-rs/canvas');
for(const orange of [false,true]){
 const d=new Desktop();let p;
 for(let i=0;i<60;i++)p=d.advance({time:1000+1000*i/60,mode:2,x:660-i*4,y:380+i*1.1,width:1920,height:1080,scale:1,orange,actions:i===54?['left']:[]});
 const cv=createCanvas(520,260),g=cv.getContext('2d');g.scale(2,2);
 const ball=require('../web/yarn-core.cjs')();ball.bounds(0,200,0,120,1,true);
 for(let i=0;i<28;i++){ball.carry(144-i*3,245,1/60);ball.step(1/60,true)}
 ball.draw(g);
 api.CatRig.draw(g,p.pose,{x:165,y:100,scale:1.05,coat:orange?'orange':'black'});
 require('fs').writeFileSync('web/'+(orange?'orange':'black')+'-play.png',cv.toBuffer('image/png'));
}
