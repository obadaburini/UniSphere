// Run after --ui-render. Serves actual compiled Razor output; no application startup or database writes.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),http=require('node:http');
const {spawn}=require('node:child_process');
const root=path.resolve(__dirname,'../..'), renders=path.join(os.tmpdir(),'unisphere-ui-render');
const delay=ms=>new Promise(r=>setTimeout(r,ms));
(async()=>{
 const leaflet=await(await fetch('https://unpkg.com/leaflet@1.9.4/dist/leaflet.js')).text();
 const leafletCss=await(await fetch('https://unpkg.com/leaflet@1.9.4/dist/leaflet.css')).text();
 const routes={'/':'Student-Home-Index.html','/Campus/Directory':'Student-Campus-Directory.html','/Campus/Map':'Student-Campus-Map.html','/Account/Login':'Student-Account-Login.html','/Account/Register':'Student-Account-Register.html','/LostAndFound':'Student-LostAndFound-Index.html','/LostAndFound/Edit/1':'Student-LostAndFound-Form.html'};
 const destinations=[{key:'building-1',buildingId:1,name:'مبنى الفاروق',code:'أ / ب',services:'كلية الآداب · كلية الشريعة · كلية العلوم التربوية · كلية تكنولوجيا المعلومات',latitude:32.060526,longitude:36.156108},{key:'building-2',buildingId:2,name:'مبنى الخوارزمي',code:'د / هـ',services:'كلية التمريض · كلية الصيدلة · كلية العلوم',latitude:32.058942,longitude:36.155241}];
 const places=[...fs.readFileSync(path.join(root,'UniSphere/Data/CampusPlaceSeeds.cs'),'utf8').matchAll(/new\("([^"]+)", "([^"]+)", "([^"]+)", "([^"]+)", "([^"]+)", ([\d.]+), ([\d.]+)\)/g)];
 for(const [i,p] of places.entries())destinations.push({key:'building-'+(i+10),buildingId:i+10,name:p[3],code:p[1],latitude:+p[6],longitude:+p[7]});
 const server=http.createServer((req,res)=>{
  const url=new URL(req.url,'http://localhost'),file=routes[url.pathname];
  if(url.pathname==='/Campus/Markers'||url.pathname==='/Campus/Destination'){res.setHeader('Content-Type','application/json');res.end(JSON.stringify(url.pathname.endsWith('Markers')?destinations:destinations.find(d=>d.key===url.searchParams.get('key'))));return;}
  if(url.pathname==='/CampusRouting/Route'){res.setHeader('Content-Type','application/json');res.end(JSON.stringify({destinationName:'Test destination',totalDistanceMeters:100,segmentDistancesMeters:[100],durationSeconds:100/1.4,stepFreeAvailable:true,points:[{latitude:32.059,longitude:36.1559},{latitude:32.058942,longitude:36.155241}]}));return;}
  if(file){let html=fs.readFileSync(path.join(renders,(url.searchParams.get('culture')||'en')+'-'+file),'utf8').replaceAll('http://127.0.0.1:5188/','http://127.0.0.1:'+server.address().port+'/').replaceAll('https://unpkg.com/leaflet@1.9.4/dist/leaflet','/fixture-leaflet').replace(/ integrity="[^"]+"/g,'');
   if(url.searchParams.has('buildingId'))html=html.replace('data-destination=""','data-destination="building-'+Number(url.searchParams.get('buildingId'))+'"');
   res.setHeader('Content-Type','text/html; charset=utf-8');res.end(html);return;}
  if(url.pathname==='/fixture-leaflet.js'){res.setHeader('Content-Type','text/javascript');res.end(leaflet);return;}
  if(url.pathname==='/fixture-leaflet.css'){res.setHeader('Content-Type','text/css');res.end(leafletCss);return;}
  const target=path.resolve(root,'UniSphere/wwwroot','.'+url.pathname);
  if(!target.startsWith(path.join(root,'UniSphere/wwwroot')+path.sep)||!fs.existsSync(target)||!fs.statSync(target).isFile()){res.writeHead(404);res.end();return;}
  res.setHeader('Content-Type',({'.css':'text/css','.js':'text/javascript','.jpg':'image/jpeg','.png':'image/png'})[path.extname(target)]||'application/octet-stream');res.end(fs.readFileSync(target));
 });await new Promise(r=>server.listen(0,'127.0.0.1',r));
 const directory=fs.mkdtempSync(path.join(os.tmpdir(),'unisphere-redesign-review-'));
 const chrome=spawn(process.env.CHROME_PATH||'C:/Program Files/Google/Chrome/Application/chrome.exe',['--headless','--disable-gpu','--no-first-run','--remote-debugging-port=0','--user-data-dir='+directory,'about:blank'],{windowsHide:true,stdio:'ignore'});
 let socket,checks=0;const check=(v,label)=>{if(!v)throw new Error(label);console.log('PASS '+label);checks++;};
 try {
  const portFile=path.join(directory,'DevToolsActivePort');let port;
  for(let i=0;i<100&&!port;i++){
   try{if(fs.existsSync(portFile))port=fs.readFileSync(portFile,'utf8').split('\n')[0];}catch(error){if(error.code!=='EBUSY')throw error;}
   if(!port)await delay(100);
  }
  if(!port)throw Error('Chrome DevTools did not become ready');
  const tabs=await(await fetch('http://127.0.0.1:'+port+'/json')).json();
  socket=new WebSocket(tabs.find(t=>t.type==='page').webSocketDebuggerUrl);await new Promise((r,j)=>{socket.onopen=r;socket.onerror=j;});
  const pageErrors=[];
  let id=0;const pending=new Map();socket.onmessage=e=>{const d=JSON.parse(e.data),p=pending.get(d.id);if(d.method==="Runtime.exceptionThrown")pageErrors.push(d.params.exceptionDetails.exception?.description || d.params.exceptionDetails.text);if(p){pending.delete(d.id);d.error?p.reject(d.error):p.resolve(d.result);}};
  const call=(method,params={})=>new Promise((resolve,reject)=>{const n=++id;pending.set(n,{resolve,reject});socket.send(JSON.stringify({id:n,method,params}));});
  const evaluate=async expression=>{const r=await call('Runtime.evaluate',{expression,returnByValue:true,awaitPromise:true});if(r.exceptionDetails)throw new Error(r.exceptionDetails.exception?.description||r.exceptionDetails.text);return r.result.value;};
  await call('Runtime.enable');
  await call('Emulation.setFocusEmulationEnabled',{enabled:true});
  const focused = process.argv.includes('--motion-markers');
  for(const culture of ['en','ar']) for(const theme of ['light','dark']) for(const width of (focused ? [390,1440] : [390,768,1024,1280,1440,1920])) {
   await call('Emulation.setDeviceMetricsOverride',{width,height:1000,deviceScaleFactor:1,mobile:width<500});
   for(const route of Object.keys(routes)) {
    if(focused && !['/','/Campus/Map','/Account/Login'].includes(route)) continue;
    pageErrors.length=0; await call('Page.navigate',{url:'http://127.0.0.1:'+server.address().port+route+'?culture='+culture});
    // Wait for the requested document and its scripts, not a fixed rendering time.
    let ready=false;
    for(let attempt=0;attempt<100;attempt++) {
     ready=await evaluate(`location.pathname===${JSON.stringify(route)} && document.readyState==='complete' && !!document.getElementById('theme-toggle') && typeof window.uiText==='function' && !!document.querySelector(${JSON.stringify(route==='/'?'.home-page':route.startsWith('/Account/')?'.auth-brand':route==='/Campus/Map'?'#campus-finder-map':'h1')})`);
     if(ready)break;await delay(100);
    }
    check(ready,'Page ready: '+route);
    await evaluate(`if(document.documentElement.dataset.theme!==${JSON.stringify(theme)})document.getElementById('theme-toggle').click()`);
    if(focused) await evaluate(`(async()=>{for(let i=0;i<100&&document.documentElement.dataset.theme!==${JSON.stringify(theme)};i++)await new Promise(resolve=>setTimeout(resolve,20));})()`);
    check(await evaluate(`document.documentElement.lang===${JSON.stringify(culture)} && document.documentElement.dir===${JSON.stringify(culture==='ar'?'rtl':'ltr')} && document.documentElement.dataset.theme===${JSON.stringify(theme)}`),'Culture and theme '+culture+' '+theme);
    check(await evaluate(`localStorage.getItem('unisphere-theme')===${JSON.stringify(theme)} || document.documentElement.dataset.theme===${JSON.stringify(theme)}`),'Theme applied');
    check(await evaluate('document.documentElement.scrollWidth <= innerWidth && document.querySelectorAll("h1").length===1'),'No overflow and one heading: '+route+' at '+width);
    check(await evaluate(`!document.querySelector('a[href*=FindRoom]') && !document.querySelector('a[href*="google.com/maps"]')`),'No old Room Finder or external handoff: '+route+' at '+width);
    if(route==='/') {
     check(await evaluate('document.querySelectorAll(".home-service").length===2 && document.querySelector(".home-hero-photo").naturalWidth>0'),'Home services and local campus photograph at '+width);
     if(focused) {
      check(await evaluate('!!window.gsap && getComputedStyle(document.querySelector(".home-hero-photo")).animationName==="none"'),'Local GSAP replaces the previous CSS entrance');
      await evaluate('gsap.globalTimeline.getChildren(false).forEach(animation=>animation.progress(1))');
      await evaluate('(()=>{'+fs.readFileSync(path.join(root,'UniSphere/wwwroot/js/home-motion.js'),'utf8')+'})()');
      check(await evaluate('(()=>{const tween=gsap.getTweensOf(document.querySelector(".home-hero-photo")).at(-1);if(!tween)return false;tween.parent.pause(.1);return parseFloat(getComputedStyle(document.querySelector(".home-actions .btn")).opacity)<1})()'),'Home entrance coordinates image and actions in real browser frames');
      await evaluate('document.querySelector(".home-actions .btn").focus()');
      const focusState=await evaluate('[...document.querySelectorAll(".home-hero h1,.home-hero h2,.home-hero-copy>p,.home-actions .btn")].map(node=>({tag:node.tagName,opacity:getComputedStyle(node).opacity,style:node.getAttribute("style")}))');
      check(focusState.every(node=>node.opacity==='1'),'Keyboard focus immediately reveals home content and actions: '+JSON.stringify(focusState));
      await call('Emulation.setEmulatedMedia',{features:[{name:'prefers-reduced-motion',value:'reduce'}]});
      await delay(100);
      check(await evaluate('gsap.getTweensOf(document.querySelector(".home-hero-photo")).length===0 && getComputedStyle(document.querySelector(".home-actions .btn")).opacity==="1"'),'Reduced motion keeps home content visible without GSAP animation');
      await call('Emulation.setEmulatedMedia',{features:[]});
      await evaluate('gsap.globalTimeline.getChildren(false).forEach(animation=>animation.progress(1));document.activeElement?.blur()');
     }
     if(width<1200){await evaluate('document.querySelector(".navbar-toggler").click()');await delay(550);check(await evaluate('document.querySelector(".navbar-collapse").classList.contains("show")'),'Responsive navigation opens at '+width);await evaluate('document.querySelector(".navbar-toggler").click()');await delay(350);}
    }
    if(route==='/Account/Login') {
     const loginState=await evaluate('({back:[...document.querySelectorAll(".back-link")].map(node=>node.outerHTML),brand:document.querySelector(".auth-brand")?.getAttribute("href")})');
     check(loginState.back.length===0 && loginState.brand==='/','Login removes the redundant Back button and retains the brand home link: '+JSON.stringify(loginState));
    }
    if(route==='/Campus/Directory') {
     await evaluate('Promise.all([...document.querySelectorAll(".directory-card img")].map(async i=>{i.loading="eager";await i.decode();}))');
     check(await evaluate('document.querySelectorAll(".directory-card").length===7 && [...document.querySelectorAll(".directory-card img")].every(i=>i.naturalWidth>0) && document.querySelectorAll(".directory-card .directory-details").length===7 && document.querySelectorAll(".directory-card a[href*=Map]").length===7'),'Seven grouped cards, local images and existing details/navigation actions at '+width);
    }
    if(route==='/Campus/Map') {
     check(pageErrors.length===0,'No map JavaScript exceptions: '+pageErrors.join('; '));
     check(await evaluate('!!window.CampusRouting && document.getElementById("campus-walking-route").hidden'),'Route panel stays quiet until navigation starts');
     for(let attempt=0;attempt<100;attempt++) { if(await evaluate('!!document.querySelector("#finder-where-to option[value=building-2]")'))break;await delay(100); }
     await evaluate('document.getElementById("finder-where-to").value="building-2";document.getElementById("finder-where-to").dispatchEvent(new Event("change"));document.getElementById("navigator-room").value="د205";document.getElementById("navigator-room").dispatchEvent(new Event("input"));');
     check(await evaluate('document.documentElement.scrollWidth <= innerWidth && document.getElementById("navigator-room-result").textContent.includes(window.uiText("Second Floor")) && (innerWidth <= 767 ? document.querySelector(".navigator-map-shell").getBoundingClientRect().bottom <= document.querySelector(".navigator-controls").getBoundingClientRect().top : innerWidth <= 900 ? document.querySelector(".navigator-controls").getBoundingClientRect().bottom <= document.querySelector(".navigator-map-shell").getBoundingClientRect().top : Math.abs(document.querySelector(".navigator-controls").getBoundingClientRect().top - document.querySelector(".navigator-map-shell").getBoundingClientRect().top) < 5) && !document.querySelector("#campus-finder-search")'),'Selected destination, localized floor and responsive map layout at '+width);
     check(await evaluate('!document.getElementById("navigator-details").hidden && document.getElementById("navigator-building-code").textContent !== "—" && document.getElementById("navigator-floor").textContent === window.uiText("Second Floor")'),'Selected building and localized floor tiles');
     await evaluate('CampusLocation.set({latitude:32.059,longitude:36.1559},"manual");');await delay(300);
     check(await evaluate('!document.getElementById("campus-walking-route").hidden && document.getElementById("campus-walking-route").dataset.navigationState==="navigating" && document.querySelector(".campus-route-line")!==null'),'Embedded route and localized walking metrics');

     if(focused) {
      await require('./map-marker-browser-checks.cjs')({evaluate,call,check,delay,width,culture});
      await evaluate('document.getElementById("finder-where-to").value="building-2";document.getElementById("finder-where-to").dispatchEvent(new Event("change"));');
      await delay(250);
     }
     check(await evaluate('!document.getElementById("navigator-start")'),'No Start Navigation button');
     await evaluate('window.invalidateCalls=0;window.originalInvalidate=L.Map.prototype.invalidateSize;L.Map.prototype.invalidateSize=function(...args){invalidateCalls++;return originalInvalidate.apply(this,args)};window.savedRoute=document.querySelector(".campus-route-line");window.savedMarker=document.querySelector(".finder-user-marker");document.getElementById("navigator-fullscreen").click()');await delay(120);
     check(await evaluate('document.querySelector(".navigator-fullscreen").getBoundingClientRect().height===innerHeight && document.querySelector(".campus-route-line")===savedRoute && document.querySelector(".finder-user-marker")===savedMarker && document.getElementById("navigator-fullscreen").getAttribute("aria-pressed")==="true"'),'Fullscreen preserves route and marker at '+width);
     check(await evaluate('document.documentElement.scrollWidth<=innerWidth && document.getElementById("campus-finder-map").getBoundingClientRect().height>=180 && document.getElementById("navigator-voice").getBoundingClientRect().right<=innerWidth'),'Fullscreen map and voice fit viewport at '+width);
     check(await evaluate('(()=>{const b=document.getElementById("navigator-fullscreen"),r=b.getBoundingClientRect();return b.contains(document.elementFromPoint(r.x+r.width/2,r.y+r.height/2));})()'),'Exit fullscreen control is reachable');
     if(theme==='light' && [390,768,1440].includes(width)){const shot=await call('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(directory,'Fullscreen-'+culture+'-'+width+'.png'),Buffer.from(shot.data,'base64'));}
     await evaluate('document.dispatchEvent(new KeyboardEvent("keydown",{key:"Escape",bubbles:true}))');await delay(120);
     check(await evaluate('!document.querySelector(".navigator-fullscreen") && document.querySelector(".campus-route-line")===savedRoute'),'Escape preserves route while leaving fullscreen');
     check(await evaluate('invalidateCalls>=2'),'Leaflet invalidated after entering and exiting');
     await evaluate('document.getElementById("navigator-fullscreen").click();document.getElementById("navigator-fullscreen").click()');
     check(await evaluate('!document.querySelector(".navigator-fullscreen") && document.querySelector(".campus-route-line")===savedRoute'),'Exit button preserves route');
     await evaluate('document.getElementById("finder-where-to").dispatchEvent(new PointerEvent("pointerdown",{bubbles:true,cancelable:true}))');
     check(await evaluate('innerWidth<=600 ? document.getElementById("finder-where-to").size>1 && getComputedStyle(document.getElementById("finder-where-to")).overflowY==="auto" : document.getElementById("finder-where-to").size<=1'),'Compact native mobile list; normal desktop select');
     if(width<600)check(await evaluate('document.getElementById("finder-where-to").scrollHeight>document.getElementById("finder-where-to").clientHeight && document.getElementById("finder-where-to").getBoundingClientRect().height<=innerHeight*.28'),'Full destination list scrolls within a bounded mobile height');
     await evaluate('document.getElementById("finder-where-to").dispatchEvent(new Event("change"))');
     check(await evaluate('document.getElementById("finder-where-to").value==="building-2" && document.getElementById("finder-where-to").size<=1'),'Dropdown retains selected destination');

    }
    if((width===390||width===1440)&&['/','/Campus/Directory','/Campus/Map','/Account/Login'].includes(route)) {
     const metrics=await call('Page.getLayoutMetrics');const shot=await call('Page.captureScreenshot',{format:'png',captureBeyondViewport:true,clip:{x:0,y:0,width,height:metrics.cssContentSize.height,scale:1}});
     fs.writeFileSync(path.join(directory,(route==='/'?'Home':route.split('/').at(-1))+'-'+culture+'-'+theme+'-'+width+'.png'),Buffer.from(shot.data,'base64'));
    }
   }
  }
  // Persistence survives a full reload, and directory preselection keeps the building.
  await evaluate("document.getElementById('theme-toggle').click()");
  await evaluate('(async()=>{for(let i=0;i<150&&document.documentElement.dataset.themeTransition;i++)await new Promise(resolve=>setTimeout(resolve,20));})()');
  const savedTheme=await evaluate("document.documentElement.dataset.theme");
  await call('Page.reload');await delay(600);
  check(await evaluate('document.documentElement.dataset.theme')===savedTheme,'Theme persists after reload');
  await call('Page.navigate',{url:'http://127.0.0.1:'+server.address().port+'/Campus/Map?buildingId=2&culture=ar'});
  for(let attempt=0;attempt<100;attempt++) {
   if(await evaluate('document.readyState==="complete" && document.getElementById("finder-where-to")?.value==="building-2"'))break;
   await delay(100);
  }
  check(await evaluate('document.getElementById("finder-where-to").value==="building-2"'),'Directory destination preselected');
  await evaluate('document.getElementById("navigator-room").value="د٣١٥";document.getElementById("navigator-room").dispatchEvent(new Event("input"));');
  check(await evaluate('document.getElementById("navigator-room-result").textContent.includes(window.uiText("Third Floor"))'),'Arabic numerals give third floor');
  await evaluate('document.getElementById("finder-clear-selection").click()');
  check(await evaluate('document.getElementById("finder-where-to").value==="" && document.getElementById("navigator-room-result").hidden && document.getElementById("navigator-details").hidden && document.getElementById("navigator-floor").textContent === "—"'),'Clear selection resets result and detail tiles');
  console.log(checks+' visual checks passed. Screenshots: '+directory);
 } finally {socket?.close();chrome.kill();await new Promise(r=>server.close(r));}
})().catch(e=>{console.error(e);process.exitCode=1;});
