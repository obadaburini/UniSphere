// Run against --motion-browser: real controllers/Razor/SQL, never detached HTML fixtures.
const fs=require('node:fs'),os=require('node:os'),path=require('node:path'),{spawn}=require('node:child_process');
const base=process.env.UNISPHERE_MOTION_URL;if(!base||!/^http:\/\/127\.0\.0\.1:\d+$/.test(base))throw Error('A disposable loopback test server is required');
const out=path.join(__dirname,'back-navigation-screenshots');fs.mkdirSync(out,{recursive:true});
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
  const nav=async route=>{await call('Page.navigate',{url:base+route});await until(`location.pathname===${JSON.stringify(new URL(base+route).pathname)}&&document.readyState==='complete'`,route);};
  const shot=async name=>{const r=await call('Page.captureScreenshot',{format:'png',captureBeyondViewport:false});fs.writeFileSync(path.join(out,name+'.png'),Buffer.from(r.data,'base64'));};
  const record=async(name,count=7)=>{const folder=path.join(out,'frames',name);fs.mkdirSync(folder,{recursive:true});const times=[];for(let i=0;i<count;i++){times.push(Date.now());const r=await call('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(folder,String(i).padStart(2,'0')+'.png'),Buffer.from(r.data,'base64'));await delay(65);}fs.writeFileSync(path.join(folder,'timings.json'),JSON.stringify(times));};
  let acceptDialogs=true;const dialogs=[];const originalMessage=socket.onmessage;socket.onmessage=e=>{originalMessage(e);const d=JSON.parse(e.data);if(d.method==='Page.javascriptDialogOpening'){dialogs.push(d.params.type);call('Page.handleJavaScriptDialog',{accept:acceptDialogs});}};

  const routes=['/Campus/Directory','/Campus/Map','/Campus/Reference','/LostAndFound','/LostAndFound/Create','/Maintenance','/Maintenance/Create','/MaintenanceNotifications','/Account/Profile','/Admin/Dashboard','/Admin/Campus','/Admin/Campus/CreateBuilding','/Admin/Users','/Admin/Users/Create','/Admin/LostAndFound','/Admin/LostAndFound/Setup','/Admin/Maintenance','/Home/Privacy','/Account/AccessDenied','/Account/ForgotPassword'];
  await nav('/Admin/Campus');
  const building=await evaluate("document.querySelector('a[href*=\"BuildingDetails/\"]')?.getAttribute('href')||document.querySelector('a[href*=\"BuildingDetails?\"]')?.getAttribute('href')");
  if(building){routes.push(building);const id=new URL(base+building).searchParams.get('id')||building.split('/').at(-1);routes.push('/Campus/Building/'+id,'/Admin/Campus/EditBuilding/'+id,'/Admin/CampusDirectory?buildingId='+id);}
  await nav('/Admin/LostAndFound');
  const details=await evaluate("[...document.querySelectorAll('a[href]')].find(a=>/LostAndFound\\/Details[/?]/.test(a.getAttribute('href')))?.getAttribute('href')");
  if(details){routes.push(details);const id=new URL(base+details).searchParams.get('id')||details.split('/').at(-1);routes.push('/LostAndFound/Details/'+id,'/LostAndFound/OfficeLocation/'+id,'/Admin/LostAndFound/Edit/'+id);}
  await nav('/Maintenance/Create');
  const maintenance=await evaluate("(async()=>{const form=document.querySelector('#maintenance-create'),data=new FormData(form);data.set('Category','1');data.set('BuildingId',document.querySelector('#BuildingId option[value]:not([value=\"\"])').value);data.set('Description','Navigation regression fixture report');data.set('ConfirmSimilar','true');const r=await fetch(form.action,{method:'POST',body:data});return new URL(r.url).pathname})()");
  check(/Maintenance\/Details\/\d+/.test(maintenance),'Disposable maintenance report created');routes.push(maintenance,maintenance.replace('/Maintenance/','/Admin/Maintenance/'));
  const results=[];
  for(const language of ['en','ar'])for(const width of [1440,390]){
    await headers(language);await call('Emulation.setDeviceMetricsOverride',{width,height:900,deviceScaleFactor:1,mobile:width<600});
    for(const route of routes){
      await nav(route);
      const state=await evaluate("({title:document.title,dir:document.documentElement.dir,count:document.querySelectorAll('.back-link').length,shared:document.querySelectorAll('.site-back-link').length,arrows:[...document.querySelectorAll('.back-link i')].map(i=>getComputedStyle(i).transform),overflow:document.documentElement.scrollWidth>innerWidth+1})");
      check(state.count===1,language+' '+width+' '+route+' has exactly one back button');
      check(state.dir===(language==='ar'?'rtl':'ltr'),route+' language direction');
      check(state.arrows.every(t=>language==='ar'?t.startsWith('matrix(-1'):t==='none'),route+' arrow direction');
      results.push({language,width,route,...state});
    }
    for(const theme of ['light','dark']){
      await evaluate("document.documentElement.dataset.theme="+JSON.stringify(theme));await nav('/Campus/Directory');await evaluate("document.documentElement.dataset.theme="+JSON.stringify(theme));
      const colors=await evaluate("(()=>{const f=document.querySelector('.site-footer');return {background:getComputedStyle(f).backgroundColor,surface:getComputedStyle(document.documentElement).getPropertyValue('--surface').trim(),text:getComputedStyle(f).color}})()");
      check(colors.background===(theme==='dark'?'rgb(17, 38, 59)':'rgb(220, 227, 234)'),theme+' footer follows theme');
      await evaluate("window.scrollTo({top:document.documentElement.scrollHeight,behavior:'instant'})");await delay(250);await shot('footer-'+language+'-'+width+'-'+theme);
    }
  }
  await headers('en');
  for(const route of ['/Campus/Directory','/Campus/Map','/LostAndFound','/Maintenance','/Account/Profile','/Admin/Dashboard',...(building?[building]:[])]){
    await nav('/Home/Privacy');await evaluate("(()=>{const a=document.createElement('a');a.id='back-test-next';a.href="+JSON.stringify(route)+";a.textContent='next';document.body.append(a);a.click()})()");await until("location.pathname!== '/Home/Privacy'&&document.readyState==='complete'",'internal link');
    check(await evaluate("new URL(document.querySelector('[data-site-back]').href).pathname==='/Home/Privacy'"),'previous internal GET from '+route);
    const before=posts.length;await evaluate("document.querySelector('[data-site-back]').click()");await until("location.pathname==='/Home/Privacy'&&document.readyState==='complete'",'back click');check(posts.length===before,'back does not submit POST '+route);
  }
  fs.writeFileSync(path.join(out,'results.json'),JSON.stringify({checks,results},null,2));console.log('ALL '+checks+' CHECKS PASSED');
 }finally{if(socket)socket.close();chrome.kill();}
})().catch(error=>{console.error(error);process.exitCode=1;});
