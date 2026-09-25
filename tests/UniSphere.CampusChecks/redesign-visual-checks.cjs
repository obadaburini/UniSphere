// Run after --ui-render. Serves actual compiled Razor output; no application startup or database writes.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),http=require('node:http');
const {spawn}=require('node:child_process');
const root=path.resolve(__dirname,'../..'), renders=path.join(os.tmpdir(),'unisphere-ui-render');
const delay=ms=>new Promise(r=>setTimeout(r,ms));
(async()=>{
 const leaflet=await(await fetch('https://unpkg.com/leaflet@1.9.4/dist/leaflet.js')).text();
 const leafletCss=await(await fetch('https://unpkg.com/leaflet@1.9.4/dist/leaflet.css')).text();
 const routes={'/':'Student-Home-Index.html','/Campus/Directory':'Student-Campus-Directory.html','/Campus/Map':'Student-Campus-Map.html','/Account/Login':'Student-Account-Login.html','/Account/Register':'Student-Account-Register.html'};
 const destinations=[{key:'building-1',buildingId:1,name:'مبنى الفاروق',code:'أ / ب',services:'كلية الآداب · كلية الشريعة · كلية العلوم التربوية · كلية تكنولوجيا المعلومات',latitude:32.060526,longitude:36.156108},{key:'building-2',buildingId:2,name:'مبنى الخوارزمي',code:'د / هـ',services:'كلية التمريض · كلية الصيدلة · كلية العلوم',latitude:32.058942,longitude:36.155241}];
 const server=http.createServer((req,res)=>{
  const url=new URL(req.url,'http://localhost'),file=routes[url.pathname];
  if(url.pathname==='/Campus/Markers'||url.pathname==='/Campus/Destination'){res.setHeader('Content-Type','application/json');res.end(JSON.stringify(url.pathname.endsWith('Markers')?destinations:destinations.find(d=>d.key===url.searchParams.get('key'))));return;}
  if(file){let html=fs.readFileSync(path.join(renders,file),'utf8').replaceAll('http://127.0.0.1:5188/','http://127.0.0.1:'+server.address().port+'/').replaceAll('https://unpkg.com/leaflet@1.9.4/dist/leaflet','/fixture-leaflet').replace(/ integrity="[^"]+"/g,'');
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
  const portFile=path.join(directory,'DevToolsActivePort');for(let i=0;i<100&&!fs.existsSync(portFile);i++)await delay(100);
  const port=fs.readFileSync(portFile,'utf8').split('\n')[0],tabs=await(await fetch('http://127.0.0.1:'+port+'/json')).json();
  socket=new WebSocket(tabs.find(t=>t.type==='page').webSocketDebuggerUrl);await new Promise((r,j)=>{socket.onopen=r;socket.onerror=j;});
  let id=0;const pending=new Map();socket.onmessage=e=>{const d=JSON.parse(e.data),p=pending.get(d.id);if(p){pending.delete(d.id);d.error?p.reject(d.error):p.resolve(d.result);}};
  const call=(method,params={})=>new Promise((resolve,reject)=>{const n=++id;pending.set(n,{resolve,reject});socket.send(JSON.stringify({id:n,method,params}));});
  const evaluate=async expression=>{const r=await call('Runtime.evaluate',{expression,returnByValue:true,awaitPromise:true});if(r.exceptionDetails)throw new Error(r.exceptionDetails.exception?.description||r.exceptionDetails.text);return r.result.value;};
  for(const width of [390,768,1024,1440]) {
   await call('Emulation.setDeviceMetricsOverride',{width,height:1000,deviceScaleFactor:1,mobile:width<500});
   for(const route of Object.keys(routes)) {
    await call('Page.navigate',{url:'http://127.0.0.1:'+server.address().port+route});await delay(650);
    check(await evaluate('document.documentElement.scrollWidth <= innerWidth && document.querySelectorAll("h1").length===1'),'No overflow and one heading: '+route+' at '+width);
    check(await evaluate(`!document.querySelector('a[href*=FindRoom]') && !document.querySelector('a[href*="google.com/maps"]')`),'No old Room Finder or external handoff: '+route+' at '+width);
    if(route==='/') {
     check(await evaluate('document.querySelectorAll(".home-service").length===2 && document.querySelector(".home-hero-photo").naturalWidth>0'),'Home services and local campus photograph at '+width);
     if(width<1200){await evaluate('document.querySelector(".navbar-toggler").click()');await delay(350);check(await evaluate('document.querySelector(".navbar-collapse").classList.contains("show")'),'Responsive navigation opens at '+width);await evaluate('document.querySelector(".navbar-toggler").click()');await delay(350);}
    }
    if(route==='/Campus/Directory') {
     await evaluate('Promise.all([...document.querySelectorAll(".directory-card img")].map(async i=>{i.loading="eager";await i.decode();}))');
     check(await evaluate('document.querySelectorAll(".directory-card").length===7 && [...document.querySelectorAll(".directory-card img")].every(i=>i.naturalWidth>0) && document.querySelectorAll(".directory-card a").length===7'),'Seven grouped cards, local images and one action each at '+width);
    }
    if(route==='/Campus/Map') {
     await evaluate('document.getElementById("finder-where-to").value="building-2";document.getElementById("finder-where-to").dispatchEvent(new Event("change"));document.getElementById("navigator-room").value="205";document.getElementById("navigator-room").dispatchEvent(new Event("input"));');
     check(await evaluate('document.documentElement.scrollWidth <= innerWidth && document.getElementById("navigator-room-result").textContent.includes("Second Floor") && document.querySelector(".navigator-controls").getBoundingClientRect().bottom <= document.querySelector(".navigator-map-shell").getBoundingClientRect().top && !document.querySelector("#campus-finder-search")'),'Selected destination and room fit above map without duplicate search at '+width);
    }
    if((width===390||width===1440)&&['/','/Campus/Directory','/Campus/Map'].includes(route)) {
     const metrics=await call('Page.getLayoutMetrics');const shot=await call('Page.captureScreenshot',{format:'png',captureBeyondViewport:true,clip:{x:0,y:0,width,height:metrics.cssContentSize.height,scale:1}});
     fs.writeFileSync(path.join(directory,(route==='/'?'Home':route.split('/').at(-1))+'-'+width+'.png'),Buffer.from(shot.data,'base64'));
    }
   }
  }
  console.log(checks+' visual checks passed. Screenshots: '+directory);
 } finally {socket?.close();chrome.kill();await new Promise(r=>server.close(r));}
})().catch(e=>{console.error(e);process.exitCode=1;});
