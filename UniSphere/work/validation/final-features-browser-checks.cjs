// Run against --motion-browser: real controllers/Razor/SQL, never detached HTML fixtures.
const fs=require('node:fs'),os=require('node:os'),path=require('node:path'),{spawn}=require('node:child_process');
const base=process.env.UNISPHERE_MOTION_URL;if(!base||!/^http:\/\/127\.0\.0\.1:\d+$/.test(base))throw Error('A disposable loopback test server is required');
const out=path.join(__dirname,'screenshots');fs.mkdirSync(out,{recursive:true});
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
  const shot=async name=>{const r=await call('Page.captureScreenshot',{format:'png',captureBeyondViewport:true});fs.writeFileSync(path.join(out,name+'.png'),Buffer.from(r.data,'base64'));};
  const record=async(name,count=7)=>{const folder=path.join(out,'frames',name);fs.mkdirSync(folder,{recursive:true});const times=[];for(let i=0;i<count;i++){times.push(Date.now());const r=await call('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(folder,String(i).padStart(2,'0')+'.png'),Buffer.from(r.data,'base64'));await delay(65);}fs.writeFileSync(path.join(folder,'timings.json'),JSON.stringify(times));};
  await nav('/Admin');await until("!!document.querySelector('.dashboard-reference')",'dashboard');await delay(750);
  check(await evaluate("document.querySelectorAll('.us-dashboard-tile').length===3 && document.querySelectorAll('svg.dashboard-service-art').length===3 && [...document.querySelectorAll('svg.dashboard-service-art')].every(i=>i.querySelector('path'))"),'Dashboard uses all three real service routes and matching Home line illustrations');
  check(await evaluate("(()=>{const total=Number(document.querySelector('.dashboard-metrics dd').textContent),parts=[...document.querySelectorAll('.dashboard-bar-column>span:first-child')].map(e=>Number(e.textContent)),percent=[...document.querySelectorAll('.dashboard-chart-legend b')].map(e=>parseInt(e.textContent));return parts.reduce((a,b)=>a+b,0)===total&&percent.reduce((a,b)=>a+b,0)===100;})()"),'Dashboard totals and displayed percentages agree');
  check(await evaluate("document.fonts.check('16px bootstrap-icons')"),'Pinned local Bootstrap icon font is loaded');
  await shot('dashboard-ar-dark');
  await nav('/');await until("document.querySelectorAll('.home-title-word').length>1",'word entrance');
  check(await evaluate("(()=>{const spans=[...document.querySelectorAll('.home-title-word')],a=spans.map(s=>s.getAnimations()[0]?.effect.getTiming().delay);return a.length>1&&a.every((v,i)=>i===0||v>a[i-1]);})()"),'Home headline words have distinct ordered animation delays');
  await record('home-entrance',10);await delay(1400);check(await evaluate("[...document.querySelectorAll('.home-title-word,.home-hero-copy>p,.home-service-actions a')].every(e=>getComputedStyle(e).opacity==='1')"),'Home title, description and existing actions finish fully visible');await shot('home-ar-dark');
  const morph=async(route,selector,label)=>{
   await nav(route);await until(`!!document.querySelector('${selector}')`,label+' source');await evaluate(`document.querySelector('${selector}').click()`);await until("!!document.querySelector('.card-morph-dialog[open]')",label+' dialog');
   check(await evaluate("document.body.style.overflow==='hidden' && document.querySelector('.card-morph-dialog').getAnimations().some(a=>a.effect.getKeyframes().some(f=>(f.transform||'').includes('scale')))"),label+' morphs from source geometry and locks background scrolling');
   await record(label+'-morph',6);await delay(150);check(await evaluate("document.activeElement===document.querySelector('.card-morph-toolbar button')"),label+' dialog receives keyboard focus');await shot(label+'-dialog');
   await call('Input.dispatchKeyEvent',{type:'keyDown',key:'Escape',code:'Escape',windowsVirtualKeyCode:27});await call('Input.dispatchKeyEvent',{type:'keyUp',key:'Escape',code:'Escape',windowsVirtualKeyCode:27});
   await until("!document.querySelector('.card-morph-dialog')",label+' close');check(await evaluate("document.body.style.overflow!=='hidden'"),label+' Escape restores the page');
  };
  await morph('/Campus/Directory','.directory-details','campus');
  await morph('/LostAndFound','[data-morph-details]','lost-found');
  {const folder=path.join(out,'frames','administrator-briefcase');fs.mkdirSync(folder,{recursive:true});for(const name of fs.readdirSync(folder))if(/\.png$/.test(name))fs.unlinkSync(path.join(folder,name));screenCapture={folder,times:[],count:0};await call('Page.startScreencast',{format:'png',maxWidth:1200,maxHeight:750,everyNthFrame:1});}
  await nav('/Admin/Users');await until("!!document.querySelector('.admin-briefcase-stage')",'briefcase');
  check(await evaluate("window.__motionTrace.some(t=>t.className==='admin-briefcase-lid' && t.frames.some(f=>(f.transform||'').includes('rotateX')))"),'Administrator briefcase opens its lid');await delay(700);await call('Page.stopScreencast');fs.writeFileSync(path.join(screenCapture.folder,'timings.json'),JSON.stringify(screenCapture.times));screenCapture=null;
  check(await evaluate("document.querySelectorAll('[data-admin-account]').length>0 && !document.querySelector('.admin-briefcase-stage').classList.contains('is-opening')"),'Real administrator accounts remain visible after briefcase reveal');await shot('administrators-ar-dark');
  await nav('/Account/Profile');await until("!!document.querySelector('.profile-avatar')",'profile');
  check(await evaluate("document.querySelector('.profile-initials').textContent.trim().length>0 && getComputedStyle(document.querySelector('.profile-avatar')).borderTopWidth==='4px'"),'Profile has gradient frame and initials fallback');await shot('profile-ar-dark');
  async function fillReport(){
   await nav('/LostAndFound/Create');await until("!!document.querySelector('[data-report-create=\"true\"]')",'report form');
   await evaluate("document.getElementById('card-no').click();document.querySelector('[name=FoundLocation]').value='Disposable browser motion check';const office=document.querySelector('[name=SecurityOfficeId]');office.value=[...office.options].find(o=>o.value).value;office.dispatchEvent(new Event('change',{bubbles:true}));");
   const doc=await call('DOM.getDocument'),input=await call('DOM.querySelector',{nodeId:doc.root.nodeId,selector:'[data-image-input]'});
   await call('DOM.setFileInputFiles',{nodeId:input.nodeId,files:[path.resolve(__dirname,'../../wwwroot/images/campus/zarqa-university-gate.jpg')]});
  }
  await fillReport();const before=posts.filter(p=>p.endsWith('/LostAndFound/Create')).length;
  await evaluate("const f=document.querySelector('[data-report-create=\"true\"]');f.requestSubmit();f.requestSubmit();");
  await until("!!document.querySelector('.report-submit-success') || !!document.querySelector('[data-created-report=\"true\"]')",'real saved success');
  check(await evaluate("!!document.querySelector('.report-submit-success svg path')"),'Saved report button visibly becomes an SVG green check');await shot('report-success-check');
  await until("!!document.querySelector('[data-created-report=\"true\"]')",'new report card');
  check(posts.filter(p=>p.endsWith('/LostAndFound/Create')).length===before+1,'Duplicate submit events send exactly one verification POST');
  check(await evaluate("document.querySelector('[data-created-report=\"true\"]').getAnimations().some(a=>a.effect.getKeyframes().some(f=>(f.transform||'').includes('scale')))"),'Server-confirmed new report card performs slide and scale entrance');await shot('report-new-card');
  await nav('/LostAndFound/Create');await evaluate("document.querySelector('[data-report-create=\"true\"]').requestSubmit()");check(await evaluate("!document.querySelector('.report-submit-success') && !document.querySelector('[aria-busy=\"true\"]')"),'Incomplete form does not show loading or fake success');
  await fillReport();await call('Network.emulateNetworkConditions',{offline:true,latency:0,downloadThroughput:-1,uploadThroughput:-1});await evaluate("document.querySelector('[data-report-create=\"true\"]').requestSubmit()");await delay(250);
  check(await evaluate("!document.querySelector('.report-submit-success') && !document.querySelector('button[type=submit]').disabled"),'Network failure restores submit control without success');await call('Network.emulateNetworkConditions',{offline:false,latency:0,downloadThroughput:-1,uploadThroughput:-1});
  for(const culture of ['ar','en'])for(const theme of ['dark','light']){
   await headers(culture);await call('Page.addScriptToEvaluateOnNewDocument',{source:`localStorage.setItem('unisphere-theme','${theme}')`});
   await call('Emulation.setDeviceMetricsOverride',{width:390,height:844,deviceScaleFactor:1,mobile:true});
   for(const route of ['/Admin','/Campus/Directory','/LostAndFound','/Admin/Users','/Account/Profile','/']){
    await nav(route);await delay(800);check(await evaluate("document.documentElement.scrollWidth<=innerWidth+1"),`No mobile horizontal overflow ${culture}/${theme} ${route}`);
   }
   await shot('mobile-'+culture+'-'+theme);
  }
  await call('Emulation.setEmulatedMedia',{features:[{name:'prefers-reduced-motion',value:'reduce'}]});await nav('/');
  check(await evaluate("document.querySelector('h1').textContent.trim().length>0 && document.querySelectorAll('.home-title-word').length===0"),'Reduced-motion home preserves visible original heading without choreography');
  await nav('/Admin/Users');check(await evaluate("!document.querySelector('.is-opening')"),'Reduced-motion briefcase exposes accounts immediately');
  await nav('/Campus/Directory');await evaluate("document.querySelector('.directory-details').click()");await until("!!document.querySelector('.card-morph-dialog[open]')",'reduced-motion dialog');check(await evaluate("document.querySelector('.card-morph-dialog').getAnimations().length===0"),'Reduced-motion dialog opens immediately without spatial animation');await evaluate("document.querySelector('.card-morph-toolbar button').click()");await until("!document.querySelector('.card-morph-dialog')",'reduced-motion close');
  await call('Emulation.setScriptExecutionDisabled',{value:true});await nav('/');await call('Emulation.setScriptExecutionDisabled',{value:false});check(await evaluate("document.querySelector('h1').textContent.trim().length>0 && getComputedStyle(document.querySelector('.home-hero-copy')).visibility!=='hidden'"),'Home content remains readable when scripts do not run');
  check(exceptions.length===0,'No uncaught JavaScript exceptions: '+exceptions.join('\n'));
  console.log(`All ${checks} real MVC browser checks passed. Screenshots: ${out}`);
 }finally{socket?.close();chrome.kill();}
})().catch(error=>{console.error(error);process.exitCode=1;});
