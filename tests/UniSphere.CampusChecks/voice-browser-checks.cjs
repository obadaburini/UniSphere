// Real DOM at desktop/mobile sizes; speech boundary mocked because installed voices vary.
const {spawn}=require('node:child_process');
const fs=require('node:fs'),os=require('node:os'),path=require('node:path'),assert=require('node:assert/strict');
const delay=ms=>new Promise(resolve=>setTimeout(resolve,ms));
const root=path.resolve(__dirname,'../..');
const xml=fs.readFileSync(path.join(root,'UniSphere/Resources/SharedResource.ar.resx'),'utf8');
const ar=Object.fromEntries([...xml.matchAll(/<data name="([^"]+)"[^>]*>\s*<value>([\s\S]*?)<\/value>/g)].map(m=>[m[1],m[2]]));
(async()=>{
 const directory=fs.mkdtempSync(path.join(os.tmpdir(),'unisphere-voice-'));
 const chrome=spawn(process.env.CHROME_PATH||'C:/Program Files/Google/Chrome/Application/chrome.exe',
  ['--headless','--disable-gpu','--no-first-run','--remote-debugging-port=0','--user-data-dir='+directory,'about:blank'],{windowsHide:true,stdio:'ignore'});
 let socket;
 try{
  const portFile=path.join(directory,'DevToolsActivePort');
  for(let i=0;i<100&&!fs.existsSync(portFile);i++)await delay(100);
  const port=fs.readFileSync(portFile,'utf8').split('\n')[0];
  const tabs=await(await fetch('http://127.0.0.1:'+port+'/json')).json();
  socket=new WebSocket(tabs.find(t=>t.type==='page').webSocketDebuggerUrl);
  await new Promise((resolve,reject)=>{socket.onopen=resolve;socket.onerror=reject});
  let id=0;const pending=new Map();
  socket.onmessage=e=>{const d=JSON.parse(e.data),p=pending.get(d.id);if(p){pending.delete(d.id);d.error?p.reject(d.error):p.resolve(d.result)}};
  const call=(method,params={})=>new Promise((resolve,reject)=>{pending.set(++id,{resolve,reject});socket.send(JSON.stringify({id,method,params}))});
  const evaluate=async expression=>{const r=await call('Runtime.evaluate',{expression,returnByValue:true});if(r.exceptionDetails)throw Error(r.exceptionDetails.exception?.description);return r.result.value};
  for(const width of [1440,390]){
   await call('Emulation.setDeviceMetricsOverride',{width,height:900,deviceScaleFactor:1,mobile:width===390});
   await evaluate(`document.body.innerHTML='<button id="voice"><i></i><span></span></button><p id="status" role="status"></p><script id="campus-voice-translations" type="application/json"></script>';
    document.getElementById('campus-voice-translations').textContent=${JSON.stringify(JSON.stringify({en:{},ar}))};
    window.nativeUtterance=window.nativeUtterance||window.SpeechSynthesisUtterance;window.SpeechSynthesisUtterance=window.nativeUtterance;
    document.documentElement.lang='ar';window.uiText=k=>k;window.spoken=[];window.voices=[];
    Object.defineProperty(window,'speechSynthesis',{configurable:true,value:{cancel(){},getVoices(){return voices},speak(u){spoken.push(u)}}});void 0;`);
   await evaluate(fs.readFileSync(path.join(root,'UniSphere/wwwroot/js/campus-voice.js'),'utf8')+';void 0;');
   await evaluate(`CampusVoice.initialize(document.getElementById('voice'),document.getElementById('status'));
    if(document.getElementById('voice').getAttribute('aria-pressed')==='true')document.getElementById('voice').click();
    document.getElementById('voice').click();`);
   assert.equal(await evaluate(`spoken.at(-1).text==='الصوت مفعّل' && spoken.at(-1).lang==='ar-JO' && spoken.at(-1).voice===null && !!document.getElementById('status').textContent`),true);
   await evaluate(`voices=[{lang:'en-US'},{lang:'ar-SA'}];
    // Native utterances only accept real SpeechSynthesisVoice objects. Use actual
    // utterances for the missing-voice case above, then mock for selection checks.
    window.SpeechSynthesisUtterance=function(text){this.text=text};CampusVoice.offRoute();`);
   assert.equal(await evaluate(`spoken.at(-1).voice.lang==='ar-SA' && spoken.at(-1).lang==='ar-SA' && spoken.at(-1).text===${JSON.stringify(ar['You are off route. Recalculating route.'])}`),true);
   await evaluate(`document.documentElement.lang='en';CampusVoice.begin([[0,0],[0.001,0]],[0,110],true);CampusVoice.update(110,true)`);
   assert.equal(await evaluate(`spoken.at(-1).lang==='en-US' && spoken.at(-1).text==='You have arrived at your destination'`),true);
   console.log('PASS browser speech, language switching and delayed voices at '+width+'px');
  }
 }finally{socket?.close();chrome.kill();}
})().catch(error=>{console.error(error);process.exitCode=1});
