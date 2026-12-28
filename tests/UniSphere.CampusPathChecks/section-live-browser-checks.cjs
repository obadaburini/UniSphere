// Start first: dotnet run --project tests/UniSphere.CampusPathChecks -- --isolated-localdb --serve-section-preview
// Exercises real Razor, production JS, HTTP endpoints and the disposable SQL graph; no mocked route responses.
const {spawn}=require('node:child_process');
const fs=require('node:fs'),os=require('node:os'),path=require('node:path');
const base='http://127.0.0.1:5198',delay=ms=>new Promise(r=>setTimeout(r,ms));
(async()=>{
    const fixtures=await(await fetch(base+'/section-preview-fixtures')).json();
    const output=fs.mkdtempSync(path.join(os.tmpdir(),'unisphere-section-live-'));
    const chrome=spawn(process.env.CHROME_PATH||'C:/Program Files/Google/Chrome/Application/chrome.exe',['--headless','--disable-gpu','--no-first-run','--remote-debugging-port=0','--user-data-dir='+path.join(output,'profile'),'about:blank'],{windowsHide:true,stdio:'ignore'});
    let socket,checks=0;
    try {
        const portFile=path.join(output,'profile/DevToolsActivePort');
        for(let i=0;i<100&&!fs.existsSync(portFile);i++)await delay(100);
        const port=fs.readFileSync(portFile,'utf8').split('\n')[0];
        const tabs=await(await fetch('http://127.0.0.1:'+port+'/json')).json();
        socket=new WebSocket(tabs.find(t=>t.type==='page').webSocketDebuggerUrl);
        await new Promise((r,j)=>{socket.onopen=r;socket.onerror=j;});
        let id=0;const pending=new Map();
        socket.onmessage=e=>{const d=JSON.parse(e.data),p=pending.get(d.id);if(p){pending.delete(d.id);d.error?p.reject(d.error):p.resolve(d.result);}};
        const call=(method,params={})=>new Promise((resolve,reject)=>{const key=++id;pending.set(key,{resolve,reject});socket.send(JSON.stringify({id:key,method,params}));});
        const evaluate=async expression=>{const result=await call('Runtime.evaluate',{expression,returnByValue:true,awaitPromise:true});if(result.exceptionDetails)throw Error(result.exceptionDetails.exception?.description||result.exceptionDetails.text);return result.result.value;};
        const check=(ok,label)=>{if(!ok)throw Error(label);console.log('PASS '+label);checks++;};
        const until=async expression=>{for(let i=0;i<120;i++){if(await evaluate(expression))return;await delay(100);}throw Error('Timed out: '+expression);};
        await call('Network.enable');
        for(const width of [390,1440])for(const culture of ['ar','en']) {
            await call('Emulation.setDeviceMetricsOverride',{width,height:1000,deviceScaleFactor:1,mobile:width<500});
            await call('Network.setExtraHTTPHeaders',{headers:{'Accept-Language':culture,'X-Test-Role':'CampusAdmin'}});
            await call('Page.navigate',{url:base+'/Campus/Map'});
            await until('!!window.CampusRoomInput && !!window.CampusLocation && document.querySelectorAll("#finder-where-to option").length===3 && !!window.L');
            await evaluate(`window.routeResponses=[];window.actualFetch=window.fetch;window.fetch=async(...args)=>{const response=await actualFetch(...args);if(String(args[0]).includes('/CampusRouting/Route'))routeResponses.push({ok:response.ok,data:await response.clone().json()});return response;};`);
            await require('../UniSphere.CampusChecks/map-marker-browser-checks.cjs')({evaluate,call,check,delay,width,culture});
            for(const scenario of fixtures) {
                await evaluate(`document.getElementById('navigator-room').value='';document.getElementById('finder-where-to').value='building-${scenario.buildingId}';document.getElementById('finder-where-to').dispatchEvent(new Event('change'));window.routeResponses=[];document.getElementById('navigator-room').value=${JSON.stringify(scenario.section+'٢٠٥')};document.getElementById('navigator-room').dispatchEvent(new Event('input'));CampusLocation.set({latitude:${scenario.originLatitude},longitude:${scenario.originLongitude}},'manual');`);
                const section=scenario.section.replace(/ـ/g,'');
                await until(`routeResponses.some(r=>r.ok&&r.data.requestedSectionCode===${JSON.stringify(section)}) && document.querySelector('.campus-route-line')!==null`);
                const result=await evaluate(`routeResponses.filter(r=>r.ok&&r.data.requestedSectionCode===${JSON.stringify(section)}).at(-1).data`);
                check(result.destinationNodeId===scenario.targetNodeId&&result.destinationEntranceId===scenario.targetEntranceId&&result.roomNumber===205,'Real route '+scenario.section+' ignores closer opposite entrance at '+width+' '+culture);
                check(Math.abs(result.steps.reduce((total,s)=>total+s.distanceMeters,0)-result.totalDistanceMeters)<.001,'Voice steps use exact section route '+scenario.section);
                check(await evaluate('document.documentElement.scrollWidth<=innerWidth'),'No horizontal overflow '+width+' '+culture);
                check(await evaluate(`document.querySelector('.campus-entrance-marker')!==null && document.querySelector('.campus-entrance-label').textContent.includes(${JSON.stringify(section)})`),'Saved route endpoint is distinguished from building marker');
                await evaluate(`document.getElementById('campus-finder-map').scrollIntoView({block:'center'})`);
                const shot=await call('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(output,`${scenario.buildingId}-${section}-${width}-${culture}.png`),Buffer.from(shot.data,'base64'));
            }
            await evaluate(`document.getElementById('navigator-room').value='أ205';document.getElementById('navigator-room').dispatchEvent(new Event('input'));`);
            check(await evaluate(`!document.getElementById('navigator-room').checkValidity()&&!document.querySelector('.campus-route-line')`),'Mismatched building/code clears stale route '+culture);
            await evaluate(`window.routeResponses=[];document.getElementById('navigator-room').value='';document.getElementById('navigator-room').dispatchEvent(new Event('input'));`);
            await until('routeResponses.some(r=>r.ok&&r.data.requestedSectionCode===null)');
            check(true,'Empty field restores general routing '+culture);
            await call('Page.navigate',{url:base+'/Admin/Campus/BuildingDetails/'+fixtures[0].buildingId});
            await until('document.readyState==="complete" && document.querySelectorAll(".entrance-section").length===2');
            await evaluate('document.querySelector(".entrance-edit").click()');
            check(await evaluate('document.querySelectorAll(".entrance-section:checked").length===1'),'Actual Admin editor restores assigned section '+width+' '+culture);
        }
        fs.writeFileSync(path.join(output,'fixtures.json'),JSON.stringify(fixtures,null,2));
        console.log(checks+' live section browser checks passed. Screenshots: '+output);
    }finally{socket?.close();chrome.kill();}
})().catch(error=>{console.error(error);process.exitCode=1;});
