const fs=require('node:fs'),path=require('node:path'),vm=require('node:vm'),assert=require('node:assert/strict');
(async()=>{
 const cv=require('../../UniSphere/wwwroot/lib/opencv/opencv.js');
 await new Promise(resolve=>{if(cv.Mat)resolve();else cv.then(()=>resolve());});
 let result;
 const scope={cv,importScripts(){},self:{postMessage(value){result=value;}},Uint8ClampedArray};
 vm.createContext(scope);vm.runInContext(fs.readFileSync(path.join(__dirname,'../../UniSphere/wwwroot/js/card-processor-worker.js'),'utf8'),scope);
 async function run(operation,image,corners){result=null;await scope.self.onmessage({data:{id:1,operation,image,corners}});if(result.error)throw Error(result.error);return result.result;}
 const width=640,height=480,data=new Uint8ClampedArray(width*height*4);
 const quad=[{x:100,y:110},{x:540,y:85},{x:550,y:365},{x:85,y:395}];
 const inside=(x,y)=>quad.every((p,i)=>{const q=quad[(i+1)%4];return (q.x-p.x)*(y-p.y)-(q.y-p.y)*(x-p.x)>=0;});
 for(let y=0;y<height;y++)for(let x=0;x<width;x++){const i=(y*width+x)*4;const v=inside(x,y)?220:50;data[i]=data[i+1]=data[i+2]=v;data[i+3]=255;}
 const image={width,height,data};const detected=await run('detect',image);
 assert.ok(detected,'Angled card detected');
 detected.corners.forEach((p,i)=>assert.ok(Math.hypot(p.x*width-quad[i].x,p.y*height-quad[i].y)<8,'Four real corners located'));
 const rectified=await run('rectify',image,detected.corners);
 assert.ok(Math.abs(rectified.width/rectified.height-1.586)<.01,'Perspective output has card proportions');
 const center=((Math.floor(rectified.height/2)*rectified.width)+Math.floor(rectified.width/2))*4;
 assert.ok(rectified.data[center]>200,'Card interior preserved');
 let bright=0;for(let i=0;i<rectified.data.length;i+=4)if(rectified.data[i]>150)bright++;
 assert.ok(bright/(rectified.width*rectified.height)>.96,'Background removed by four-corner perspective transform');
 data.fill(0);for(let i=3;i<data.length;i+=4)data[i]=255;
 assert.equal(await run('detect',image),null,'Absent card cannot lock or trigger automatic capture');
 console.log('9 document detection/perspective checks passed. OpenCV '+cv.getBuildInformation().split('\n').find(x=>x.includes('OpenCV'))?.trim());
})().catch(error=>{console.error(error);process.exitCode=1;});
