const fs = require('node:fs'), vm = require('node:vm'), assert = require('node:assert/strict'), path = require('node:path');
const context = vm.createContext({ window: {} });
vm.runInContext(fs.readFileSync(path.join(__dirname, '../../UniSphere/wwwroot/js/card-readiness.js'), 'utf8'), context);
const detector = context.window.CardReadiness.create();
const corners=[{x:.1,y:.2},{x:.8,y:.2},{x:.8,y:.7},{x:.1,y:.7}];
const analyze=image=>detector.analyze(image,corners);
function pixels(value) { const width=240,height=151,data=new Uint8ClampedArray(width*height*4);for(let y=0;y<height;y++)for(let x=0;x<width;x++){const i=(y*width+x)*4,v=typeof value==='function'?value(x,y):value;data[i]=data[i+1]=data[i+2]=v;data[i+3]=255;}return {data,width,height}; }
assert.match(analyze(pixels(15)).message, /lighting/);
assert.match(analyze(pixels(255)).message, /lighting/);
assert.equal(analyze(pixels(128)).ready, false);
assert.match(analyze(pixels(128)).message, /blurry/);
const texture=pixels((x,y)=>80+((x*13+y*17)%100));
detector.reset();assert.match(analyze(texture).message,/steady/);
for(let i=0;i<3;i++)analyze(texture);
assert.equal(analyze(texture).ready,true);
assert.match(analyze(pixels((x,y)=>150+((x*13+y*17)%80))).message,/steady/);
detector.reset();assert.equal(analyze(texture).ready,false);
console.log('8 advisory readiness checks passed. Synthetic texture tests heuristics, not real card detection.');
