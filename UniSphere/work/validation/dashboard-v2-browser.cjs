// Run against --motion-browser: real controllers/Razor/SQL, never detached HTML fixtures.
const fs=require('node:fs'),os=require('node:os'),path=require('node:path'),{spawn}=require('node:child_process');
const base=process.env.UNISPHERE_MOTION_URL;if(!base||!/^http:\/\/127\.0\.0\.1:\d+$/.test(base))throw Error('A disposable loopback test server is required');
const out=path.join(__dirname,'dashboard-v2-screenshots');fs.mkdirSync(out,{recursive:true});
const delay=ms=>new Promise(r=>setTimeout(r,ms));let checks=0;const check=(v,label)=>{if(!v)throw Error(label);checks++;console.log('PASS: '+label);};
(async()=>{
 const profile=fs.mkdtempSync(path.join(os.tmpdir(),'unisphere-six-features-'));
 const chrome=spawn('C:/Program Files/Google/Chrome/Application/chrome.exe',['--headless=new','--disable-gpu','--remote-debugging-port=0','--user-data-dir='+profile,'--window-size=1672,1000','about:blank'],{windowsHide:true,stdio:'ignore'});
 let socket;try{
  const portFile=path.join(profile,'DevToolsActivePort');for(let i=0;i<100&&!fs.existsSync(portFile);i++)await delay(100);
  const port=fs.readFileSync(portFile,'utf8').split('\n')[0],tabs=await(await fetch('http://127.0.0.1:'+port+'/json')).json();
  socket=new WebSocket(tabs.find(t=>t.type==='page').webSocketDebuggerUrl);await new Promise((resolve,reject)=>{socket.onopen=resolve;socket.onerror=reject;});
  let id=0;const pending=new Map(),exceptions=[],posts=[];let screenCapture=null;
  socket.onmessage=e=>{const d=JSON.parse(e.data);if(pending.has(d.id)){const p=pending.get(d.id);pending.delete(d.id);d.error?p.reject(Error(JSON.stringify(d.error))):p.resolve(d.result);}if(d.method==='Page.screencastFrame' && screenCapture){const frame=screenCapture;frame.times.push(Date.now());fs.writeFileSync(path.join(frame.folder,String(frame.count++).padStart(3,'0')+'.png'),Buffer.from(d.params.data,'base64'));socket.send(JSON.stringify({id:++id,method:'Page.screencastFrameAck',params:{sessionId:d.params.sessionId}}));}if(d.method==='Runtime.exceptionThrown')exceptions.push(d.params.exceptionDetails.text+': '+d.params.exceptionDetails.exception?.description);if(d.method==='Network.requestWillBeSent'&&d.params.request.method==='POST')posts.push(d.params.request.url);};
  const call=(method,params={})=>new Promise((resolve,reject)=>{const key=++id;const timeout=setTimeout(()=>{pending.delete(key);reject(Error('Timed out: '+method));},20000);pending.set(key,{resolve:value=>{clearTimeout(timeout);resolve(value);},reject:error=>{clearTimeout(timeout);reject(error);}});socket.send(JSON.stringify({id:key,method,params}));});
  const evaluate=async expression=>{const r=await call('Runtime.evaluate',{expression,returnByValue:true,awaitPromise:true});if(r.exceptionDetails)throw Error(r.exceptionDetails.exception?.description||r.exceptionDetails.text);return r.result.value;};
  const until=async(expression,label)=>{for(let i=0;i<140;i++){try{if(await evaluate(expression))return;}catch{}await delay(50);}throw Error('Timeout: '+label);};
  await call('Page.enable');await call('Runtime.enable');await call('Network.enable');await call('Emulation.setDeviceMetricsOverride',{width:1672,height:1000,deviceScaleFactor:1,mobile:false});
  const headers=async(culture='ar')=>call('Network.setExtraHTTPHeaders',{headers:{'X-Fixture-Role':'SuperAdmin','X-Fixture-User':'reporter','Accept-Language':culture}});
  await call('Page.addScriptToEvaluateOnNewDocument',{source:"window.__motionTrace=[];const originalAnimate=Element.prototype.animate;Element.prototype.animate=function(frames,options){window.__motionTrace.push({className:typeof this.className==='string'?this.className:'svg',frames,options});return originalAnimate.call(this,frames,options);};"});
  await headers();await call('Page.addScriptToEvaluateOnNewDocument',{source:"localStorage.setItem('unisphere-theme','dark')"});
  const nav=async route=>{await call('Page.navigate',{url:base+route});await until("document.readyState==='complete'",route);};
  const shot=async name=>{const r=await call('Page.captureScreenshot',{format:'png',captureBeyondViewport:await evaluate('innerWidth<600')});fs.writeFileSync(path.join(out,name+'.png'),Buffer.from(r.data,'base64'));};
  const record=async(name,count=7)=>{const folder=path.join(out,'frames',name);fs.mkdirSync(folder,{recursive:true});const times=[];for(let i=0;i<count;i++){times.push(Date.now());const r=await call('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(folder,String(i).padStart(2,'0')+'.png'),Buffer.from(r.data,'base64'));await delay(65);}fs.writeFileSync(path.join(folder,'timings.json'),JSON.stringify(times));};
  await nav('/Admin');await until("document.readyState==='complete'&&!!document.querySelector('.dashboard-v2')",'real dashboard');await delay(600);
  check(await evaluate("document.querySelectorAll('.dash-kpi').length===4 && document.querySelectorAll('.site-header').length===1 && !document.querySelector('.dash-sidebar')"),'Four compact statistics cards and original top navigation, no sidebar');
  check(await evaluate("document.querySelector('.dash-action-grid a[href*=manageRoutes]').getAttribute('href').includes('manageRoutes=true')&&document.querySelector('.dash-action-grid a[href*=manageRoutes]').hash==='#campus-path-editor'"),'Featured route card points to the existing walking path editor');
  check(await evaluate("document.querySelectorAll('.dash-state').length===3&&[...document.querySelectorAll('.dash-state')].every(a=>a.href.includes('/Admin/Maintenance'))"),'Only the three actual maintenance statuses are offered');
  check(await evaluate("document.querySelectorAll('.dash-week tbody tr').length===7"),'Weekly chart has seven actual date buckets and accessible data table');
  check(await evaluate("!!document.querySelector('.dash-notifications .dash-empty')&&!document.querySelector('.dash-notification-list li')"),'No fabricated notifications when the recipient has none');
  check(await evaluate("[...document.querySelectorAll('.dash-latest li a')].every(a=>a.href.includes('/Details/'))"),'Latest reports link to actual details routes');
  check(await evaluate("!document.querySelector('a[href*=Settings]')&&!document.querySelector('.dash-hero svg')&&!document.querySelector('.dash-hero p')&&!document.querySelector('.dash-distribution,.dash-response,.dash-routes')"),'House illustration, extra copy and extra sections are removed');
  check(await evaluate("document.documentElement.scrollWidth<=innerWidth&&document.querySelector('.dashboard-v2').getBoundingClientRect().right<=innerWidth"),'Desktop content stays inside viewport');await shot('desktop-ar-dark');
  for(const culture of ['ar','en'])for(const theme of ['light','dark']){
    await headers(culture);await call('Page.addScriptToEvaluateOnNewDocument',{source:`localStorage.setItem('unisphere-theme','${theme}')`});await call('Emulation.setDeviceMetricsOverride',{width:390,height:844,deviceScaleFactor:1,mobile:true});await nav('/Admin');await until("!!document.querySelector('.dashboard-v2')&&document.readyState==='complete'",'mobile dashboard');await delay(450);
    check(await evaluate(`document.documentElement.dataset.theme==='${theme}'&&document.documentElement.dir==='${culture==='ar'?'rtl':'ltr'}'&&document.documentElement.scrollWidth<=innerWidth+1`),`Mobile layout and manual preference ${culture}/${theme}`);await shot('mobile-'+culture+'-'+theme);
  }
  await call('Emulation.setDeviceMetricsOverride',{width:1440,height:1050,deviceScaleFactor:1,mobile:false});await headers('ar');await call('Page.addScriptToEvaluateOnNewDocument',{source:"localStorage.setItem('unisphere-theme','light')"});await nav('/Admin');await delay(500);await shot('desktop-ar-light');
  await call('Emulation.setEmulatedMedia',{features:[{name:'prefers-reduced-motion',value:'reduce'}]});await nav('/Admin');await until("!!document.querySelector('.dashboard-v2')&&document.readyState==='complete'",'reduced dashboard');check(await evaluate("[...document.querySelectorAll('.dashboard-v2 *')].every(e=>e.getAnimations().length===0)"),'Reduced motion preserves static readable dashboard');
  check(exceptions.length===0,'No uncaught JavaScript exceptions: '+exceptions.join('\n'));console.log(`All ${checks} dashboard browser checks passed.`);
 }finally{socket?.close();chrome.kill();}
})().catch(error=>{console.error(error);process.exitCode=1;});
