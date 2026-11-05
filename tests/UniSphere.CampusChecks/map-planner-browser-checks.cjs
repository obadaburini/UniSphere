// Read-only preview: compiled Razor + shipped scripts/assets, real GET-only campus API responses.
// Does not start the application, initialize a database, or submit business mutations.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),http=require('node:http'),https=require('node:https');
const {spawn}=require('node:child_process');
const root=path.resolve(__dirname,'../..'),renders=path.join(os.tmpdir(),'unisphere-ui-render');
const output=path.join(root,'artifacts/map-planner');fs.mkdirSync(output,{recursive:true});
const delay=ms=>new Promise(resolve=>setTimeout(resolve,ms));
const upstream=new URL(process.env.UNISPHERE_MAP_API || 'https://localhost:7261');
if(!['localhost','127.0.0.1'].includes(upstream.hostname))throw Error('This preview accepts only a local, already-running API.');
const cache=new Map();
function api(route,culture='en') {
    const key=culture+':'+route;
    if(!cache.has(key))cache.set(key,new Promise((resolve,reject)=>{
        const url=new URL(route,upstream);
        // Local development certificate exception is confined to this test client.
        const transport=url.protocol==='https:'?https:http;
        const request=transport.get(url,{rejectUnauthorized:false,headers:{'Accept-Language':culture}},response=>{
            let body='';response.on('data',chunk=>body+=chunk);response.on('end',()=>resolve({status:response.statusCode,body}));
        });request.setTimeout(15000,()=>request.destroy(Error('Local API timeout')));request.on('error',reject);
    }));
    return cache.get(key);
}
(async()=>{
    const leaflet=await(await fetch('https://unpkg.com/leaflet@1.9.4/dist/leaflet.js')).text();
    const leafletCss=await(await fetch('https://unpkg.com/leaflet@1.9.4/dist/leaflet.css')).text();
    const markers=JSON.parse((await api('/Campus/Markers')).body);
    const network=JSON.parse((await api('/CampusPaths/List')).body);
    const destination=markers.find(row=>row.code.includes(' / '));
    if(!destination||!network.length)throw Error('Real saved buildings and walking paths are required.');
    const origin=network[0].start;
    const probe=await api(`/CampusRouting/Route?destination=${destination.key}&latitude=${origin.latitude}&longitude=${origin.longitude}`);
    if(probe.status!==200)throw Error('The selected saved route is unavailable: '+probe.body);
    const server=http.createServer(async(request,response)=>{
        try {
            const url=new URL(request.url,'http://localhost');
            const culture=url.searchParams.get('culture') || (/preview-culture=ar/.test(request.headers.cookie||'')?'ar':'en');
            if(request.method==='POST'&&url.pathname==='/Culture/Set'){
                let body='';for await(const chunk of request)body+=chunk;
                const next=new URLSearchParams(body).get('culture');
                if(!['ar','en'].includes(next)){response.writeHead(400).end();return;}
                response.writeHead(302,{'Set-Cookie':`preview-culture=${next}; Path=/; SameSite=Lax`,Location:'/Campus/Map'}).end();return;
            }
            if(request.method!=='GET'){response.writeHead(405).end();return;}
            if(url.pathname==='/Campus/Map'||url.pathname==='/'){
                let html=fs.readFileSync(path.join(renders,`${culture}-Student-Campus-Map.html`),'utf8');
                html=html.replaceAll('https://unpkg.com/leaflet@1.9.4/dist/leaflet','/fixture-leaflet').replace(/ integrity="[^"]+"/g,'');
                response.setHeader('Content-Type','text/html; charset=utf-8');response.end(html);return;
            }
            if(url.pathname==='/fixture-leaflet.js'||url.pathname==='/fixture-leaflet.css'){
                response.setHeader('Content-Type',url.pathname.endsWith('.js')?'text/javascript':'text/css');response.end(url.pathname.endsWith('.js')?leaflet:leafletCss);return;
            }
            if(['/Campus/Markers','/Campus/Destination','/CampusPaths/List','/CampusRouting/Starts','/CampusRouting/Route'].includes(url.pathname)){
                const result=await api(url.pathname+url.search,culture);response.writeHead(result.status,{'Content-Type':'application/json'}).end(result.body);return;
            }
            if(url.pathname==='/MaintenanceNotifications/Count'){response.setHeader('Content-Type','application/json');response.end('{"count":0}');return;}
            const assets=path.join(root,'UniSphere/wwwroot'),file=path.resolve(assets,'.'+decodeURIComponent(url.pathname));
            if(!file.startsWith(assets+path.sep)||!fs.existsSync(file)||!fs.statSync(file).isFile()){response.writeHead(404).end();return;}
            response.setHeader('Content-Type',({'.css':'text/css','.js':'text/javascript','.jpg':'image/jpeg','.png':'image/png','.woff2':'font/woff2'})[path.extname(file)]||'application/octet-stream');response.end(fs.readFileSync(file));
        } catch(error){response.writeHead(500).end(error.message);}
    });
    await new Promise(resolve=>server.listen(0,'127.0.0.1',resolve));
    const base='http://127.0.0.1:'+server.address().port;
    const profile=fs.mkdtempSync(path.join(os.tmpdir(),'unisphere-map-planner-'));
    const chrome=spawn(process.env.CHROME_PATH||'C:/Program Files/Google/Chrome/Application/chrome.exe',['--headless','--disable-gpu','--remote-debugging-port=0','--user-data-dir='+profile,'about:blank'],{windowsHide:true,stdio:'ignore'});
    let socket,checks=0;
    const check=(condition,label)=>{if(!condition)throw Error(label);checks++;console.log('PASS: '+label);};
    try {
        const portFile=path.join(profile,'DevToolsActivePort');for(let i=0;i<100&&!fs.existsSync(portFile);i++)await delay(100);
        const port=fs.readFileSync(portFile,'utf8').split('\n')[0];
        const tabs=await(await fetch('http://127.0.0.1:'+port+'/json')).json();
        socket=new WebSocket(tabs.find(tab=>tab.type==='page').webSocketDebuggerUrl);
        await new Promise((resolve,reject)=>{socket.onopen=resolve;socket.onerror=reject;});
        let sequence=0;const pending=new Map(),errors=[];
        socket.onmessage=event=>{const data=JSON.parse(event.data),handler=pending.get(data.id);if(data.method==='Runtime.exceptionThrown')errors.push(data.params.exceptionDetails.exception?.description||data.params.exceptionDetails.text);if(handler){pending.delete(data.id);data.error?handler.reject(data.error):handler.resolve(data.result);}};
        const call=(method,params={})=>new Promise((resolve,reject)=>{const id=++sequence;pending.set(id,{resolve,reject});socket.send(JSON.stringify({id,method,params}));});
        const evaluate=async expression=>{const result=await call('Runtime.evaluate',{expression,returnByValue:true,awaitPromise:true});if(result.exceptionDetails)throw Error(result.exceptionDetails.exception?.description||result.exceptionDetails.text);return result.result.value;};
        const until=async(expression,label=expression)=>{for(let i=0;i<150;i++){if(await evaluate(expression))return;await delay(100);}throw Error('Timed out: '+label+'; browser errors: '+errors.join('; '));};
        await call('Page.enable');await call('Runtime.enable');await call('Emulation.setFocusEmulationEnabled',{enabled:true});
        await call('Page.addScriptToEvaluateOnNewDocument',{source:`
            window.plannerResponses=[];window.gpsCalls=0;window.routeDelayMs=0;
            const originalFetch=window.fetch;window.fetch=async(...args)=>{const isRoute=String(args[0]).includes('/CampusRouting/Route');if(isRoute&&window.routeDelayMs)await new Promise(resolve=>setTimeout(resolve,window.routeDelayMs));const response=await originalFetch(...args);if(isRoute)window.plannerResponses.push({ok:response.ok,data:await response.clone().json()});return response;};
            Object.defineProperty(navigator,'geolocation',{configurable:true,value:{getCurrentPosition(success,failure){window.gpsCalls++;window.gpsSuccess=success;window.gpsFailure=failure;},watchPosition(){return 1;},clearWatch(){}}});
        `});
        for(const culture of ['ar','en'])for(const theme of ['light','dark'])for(const width of [390,768,1024,1440]){
            const label=`${culture}/${theme}/${width}`;
            await call('Emulation.setDeviceMetricsOverride',{width,height:1000,deviceScaleFactor:1,mobile:width<500});
            await call('Page.navigate',{url:base+'/Campus/Map?culture='+culture});
            await until(`document.documentElement.lang===${JSON.stringify(culture)}&&!!window.L&&document.querySelectorAll('#finder-where-to option').length===${markers.length+1}&&!!document.querySelector('#campus-finder-map .leaflet-control-zoom')`);
            await evaluate(`document.getElementById('finder-clear-location').click();window.actualMap=Object.values(document.getElementById('campus-finder-map')).find(x=>x instanceof L.Map);`);
            // Capture the actual map without changing the shipped initialization.
            await evaluate(`window.mapForChecks=L.Map.prototype;`);
            await evaluate(`if(document.documentElement.dataset.theme!==${JSON.stringify(theme)})document.getElementById('theme-toggle').click()`);
            await until(`document.documentElement.dataset.theme===${JSON.stringify(theme)}`);await delay(100);
            check(await evaluate(`document.documentElement.scrollWidth<=innerWidth&&document.querySelectorAll('h1').length===1`),label+' no overflow and one heading');
            const layout=await evaluate(`(()=>{const m=document.querySelector('.navigator-map-shell').getBoundingClientRect(),p=document.querySelector('.navigator-controls').getBoundingClientRect();return {m:{x:m.x,y:m.y,w:m.width,h:m.height,b:m.bottom},p:{x:p.x,y:p.y,w:p.width,b:p.bottom}};})()`);
            check(width<=900?layout.m.b<=layout.p.y+2:Math.abs(layout.m.y-layout.p.y)<2&&layout.m.w>layout.p.w&&(culture==='ar'?layout.m.x<layout.p.x:layout.p.x<layout.m.x),label+' map/planner alignment and responsive order');
            check(await evaluate(`document.getElementById('walking-route-distance').textContent==='\u2014'&&document.getElementById('walking-route-time').textContent==='\u2014'&&!document.querySelector('.campus-route-line')`),label+' no invented route metrics');
            check(await evaluate(`document.querySelector('.navigator-controls #campus-walking-route')&&document.querySelectorAll('.navigator-actions,.navigator-support').length===0&&document.querySelector('.navigator-panel-actions a').getAttribute('href')==='/Campus/Directory'`),label+' all planning/support in one panel');
            await evaluate(`document.querySelector('.navigator-guide').open=true`);await delay(50);
            check(await evaluate(`document.querySelectorAll('.navigator-guide li').length===5&&document.querySelector('.navigator-guide').open`),label+' all room guide content expands');
            await evaluate(`document.querySelector('.navigator-guide').open=false`);
            if(width<=900){
                await evaluate(`window.invalidateCount=0;const prior=L.Map.prototype.invalidateSize;L.Map.prototype.invalidateSize=function(...a){window.invalidateCount++;return prior.apply(this,a);};document.querySelector('.navigator-planner-toggle').click()`);await delay(100);
                check(await evaluate(`!document.getElementById('navigator-planner').open&&window.invalidateCount>0&&document.querySelector('.navigator-map-shell').getBoundingClientRect().height>320`),label+' mobile planner collapses without hiding map');
                await evaluate(`document.querySelector('.navigator-planner-toggle').click()`);
            }
            check(await evaluate(`document.querySelectorAll('.campus-building-marker').length===${markers.filter(m=>Number.isFinite(m.latitude)&&Number.isFinite(m.longitude)).length}`),label+' all real building markers retained');
            if(width===390||width===1440){
                await evaluate(`document.getElementById('finder-where-to').value=${JSON.stringify(destination.key)};document.getElementById('finder-where-to').dispatchEvent(new Event('change'));document.getElementById('navigator-room').value='Z205';document.getElementById('navigator-room').dispatchEvent(new Event('input'));`);
                check(await evaluate(`!document.getElementById('navigator-room').checkValidity()`),label+' section validation retained');
                const room=destination.code.split('/')[0].trim()+'205';
                await evaluate(`document.getElementById('navigator-room').value=${JSON.stringify(room)};document.getElementById('navigator-room').dispatchEvent(new Event('input'));`);
                check(await evaluate(`document.getElementById('navigator-room').checkValidity()&&document.getElementById('navigator-room-result').textContent.includes(window.uiText('Second Floor'))`),label+' valid room retains localized floor guidance');
                await evaluate(`document.getElementById('navigator-start').value='browser';document.getElementById('navigator-start').dispatchEvent(new Event('change'));gpsFailure({code:1})`);
                check(await evaluate(`gpsCalls>0&&!document.getElementById('finder-pick-location').disabled&&document.getElementById('finder-status').textContent.includes(uiText('Location permission was denied. You can set your starting point on the map instead.'))`),label+' GPS denial preserves manual fallback');
                await evaluate(`document.getElementById('finder-pick-location').click();document.getElementById('finder-pick-location').click();CampusLocation.set({latitude:${origin.latitude},longitude:${origin.longitude}},'manual');`);
                await until(`document.querySelector('.campus-route-line')&&document.getElementById('campus-walking-route').dataset.navigationState==='navigating'`,'real saved route '+label);
                check(await evaluate(`document.getElementById('navigator-start').value==='manual'&&!document.getElementById('navigator-show-route').disabled&&document.querySelector('.campus-entrance-marker')!==null`),label+' manual origin and real entrance route');
                const cardState=await evaluate(`(()=>{const card=document.querySelector('.campus-entrance-label');const selected=document.querySelector('.campus-building-marker.is-selected .campus-building-label');return {building:!!card?.querySelector('.campus-entrance-building'),entrance:!!card?.querySelector('small'),opacity:selected&&getComputedStyle(selected).opacity,focused:!!selected?.closest('.campus-building-marker')?.matches(':focus-visible'),loading:document.querySelector('.navigator-route-loading')?.hidden};})()`);
                check(cardState.building&&cardState.entrance&&(cardState.opacity==='0'||cardState.focused)&&cardState.loading,label+' one route destination card and no stale loading state '+JSON.stringify(cardState));
                const response=await evaluate(`plannerResponses.filter(r=>r.ok).at(-1).data`);
                check(response.totalDistanceMeters>0&&response.durationSeconds>0&&response.destinationEntranceId!=null&&response.roomNumber===205,label+' actual API distance/duration/room/entrance');
                check(await evaluate(`document.getElementById('walking-route-distance').textContent!== '\u2014'&&document.getElementById('walking-route-time').textContent!=='\u2014'`),label+' actual route metrics visible');
                const slowRoute=label==='ar/light/390';
                await evaluate(`window.routeDelayMs=${slowRoute?750:0};window.previousRequests=plannerResponses.length;document.getElementById('navigator-show-route').click()`);
                if(slowRoute){
                    await until(`!document.querySelector('.navigator-route-loading').hidden`,'delayed route loading');
                    check(await evaluate(`document.querySelector('.navigator-route-loading-text').textContent===uiText('Calculating route...')`),label+' delayed loading uses localized route text');
                }
                await until('plannerResponses.length>previousRequests&&!document.getElementById("navigator-show-route").disabled','explicit show route button');
                check(await evaluate(`document.querySelector('.navigator-route-loading').hidden`),label+' show-route ends without a lingering loading state');
                if(slowRoute){
                    await until(`getComputedStyle(document.querySelector('.campus-entrance-label')).opacity==='1'`,'route destination card reveal');
                    check(await evaluate(`getComputedStyle(document.querySelector('.campus-building-marker.is-selected .campus-building-label')).opacity==='0'`),label+' route card replaces the selected building pill');
                }
                await evaluate(`document.getElementById('navigator-fullscreen').click()`);await delay(120);
                check(await evaluate(`document.querySelector('.navigator-workspace').classList.contains('navigator-fullscreen')&&document.documentElement.scrollWidth<=innerWidth&&!!document.querySelector('.campus-route-line')`),label+' fullscreen preserves route');
                await call('Input.dispatchKeyEvent',{type:'keyDown',key:'Escape',code:'Escape',windowsVirtualKeyCode:27});await call('Input.dispatchKeyEvent',{type:'keyUp',key:'Escape',code:'Escape',windowsVirtualKeyCode:27});
                check(await evaluate(`!document.querySelector('.navigator-workspace').classList.contains('navigator-fullscreen')`),label+' Escape restores workspace');
                await evaluate(`document.getElementById('navigator-voice').click()`);
                check(await evaluate(`document.getElementById('navigator-voice').getAttribute('aria-pressed')==='true'`),label+' existing voice control works');
                await evaluate(`document.getElementById('navigator-voice').click();document.getElementById('navigator-planner').scrollIntoView({block:'start'});window.scrollTo(0,0)`);await delay(120);
                await until(`getComputedStyle(document.querySelector('.campus-entrance-label')).opacity==='1'`,'route label ready for screenshot');
                const shot=await call('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(output,`${culture}-${theme}-${width}.png`),Buffer.from(shot.data,'base64'));
            }
        }
        check(errors.length===0,'No browser script exceptions: '+errors.join('; '));
        console.log(`All ${checks} map planner checks passed using real read-only campus API data. GPS responses were simulated.`);
    } finally {socket?.close();chrome.kill();server.close();}
})().catch(error=>{console.error(error);process.exitCode=1;});
