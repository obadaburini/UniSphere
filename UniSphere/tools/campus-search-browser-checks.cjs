// Run the existing --ui-campus-search fixture first and keep the local app running.
// CAMPUS_ROUTE_ORIGIN may override the development HTTPS endpoint. Database access is read-only.
const fs = require('node:fs'), path = require('node:path'), os = require('node:os'), http = require('node:http');
const { spawn } = require('node:child_process');
const root = path.resolve(__dirname, '..'), renders = path.join(os.tmpdir(), 'unisphere-ui-render');
const delay = ms => new Promise(resolve => setTimeout(resolve, ms));
const stats={directory:0,markers:0};
let checks = 0;
const check = (value, label) => { if (!value) throw Error(label); checks++; };
const server = http.createServer((req, res) => {
    const url = new URL(req.url, 'http://localhost');
    const culture = (url.searchParams.get('culture') || req.headers['accept-language'] || 'en').startsWith('ar') ? 'ar' : 'en';
    if(url.pathname==='/CampusRouting/Route') {
        const endpoint = new URL(url.pathname + url.search, process.env.CAMPUS_ROUTE_ORIGIN || 'https://127.0.0.1:7261');
        const transport = endpoint.protocol === 'https:' ? require('https') : http;
        transport.get(endpoint, { rejectUnauthorized: false }, upstream => {
            res.writeHead(upstream.statusCode, { 'Content-Type': 'application/json' });
            upstream.pipe(res);
        }).on('error', error => {
            res.writeHead(502).end(JSON.stringify({ message: error.message }));
        });
        return;
    }
    if(url.pathname==='/Campus/Markers') {stats.markers++;res.setHeader('Content-Type','application/json');res.end(fs.readFileSync(path.join(renders,culture+'-campus-markers.json')));return;}
    if(url.pathname==='/Campus/Directory'||url.pathname==='/Campus/Map') {
        if(url.pathname.endsWith('Directory'))stats.directory++;
        const page=url.pathname.endsWith('Map')?'Map':url.searchParams.get('search')?'DirectoryPartial':url.searchParams.has('category')?'DirectoryCategory':'Directory';
        res.setHeader('Content-Type','text/html; charset=utf-8');
        res.end(fs.readFileSync(path.join(renders,culture+'-Student-Campus-'+page+'.html'),'utf8').replaceAll('http://127.0.0.1:5188/','/').replaceAll('https://unpkg.com/leaflet@1.9.4/dist/','/test-assets/'));return;
    }
    if(url.pathname.startsWith('/test-assets/')) {const name=path.basename(url.pathname);res.setHeader('Content-Type',name.endsWith('.js')?'text/javascript':'text/css');res.end(fs.readFileSync(path.join(root,'artifacts/campus-search',name)));return;}    const file = path.resolve(root, 'wwwroot', '.' + url.pathname);
    if (!file.startsWith(path.join(root, 'wwwroot') + path.sep) || !fs.existsSync(file)) { res.writeHead(404).end(); return; }
    const ext = path.extname(file);
    res.setHeader('Content-Type', ({'.css':'text/css','.js':'text/javascript','.svg':'image/svg+xml','.jpg':'image/jpeg','.png':'image/png','.woff2':'font/woff2'})[ext] || 'application/octet-stream');
    res.end(fs.readFileSync(file));
});
(async () => {
    await new Promise(resolve => server.listen(0, '127.0.0.1', resolve));
    const profile = fs.mkdtempSync(path.join(os.tmpdir(), 'unisphere-header-'));
    const chrome = spawn('C:/Program Files/Google/Chrome/Application/chrome.exe', ['--headless=new', '--disable-extensions', '--no-proxy-server', '--remote-allow-origins=*', '--disable-gpu', '--no-first-run', '--remote-debugging-port=0', '--user-data-dir=' + profile, 'about:blank'], { windowsHide: true, stdio: 'ignore' });
    let socket;
    try {
        const portFile = path.join(profile, 'DevToolsActivePort');
        for (let i = 0; i < 100 && !fs.existsSync(portFile); i++) await delay(100);
        const port = fs.readFileSync(portFile, 'utf8').split('\n')[0];
        const tabs = await (await fetch('http://127.0.0.1:' + port + '/json')).json();
        socket = new WebSocket(tabs.find(tab => tab.type === 'page').webSocketDebuggerUrl);
        await new Promise((resolve, reject) => { socket.onopen = resolve; socket.onerror = reject; });
        let id = 0; const pending = new Map(), errors = [];
        socket.onclose = () => { for (const waiter of pending.values()) waiter.reject(Error('Chrome debugging connection closed')); pending.clear(); };
        socket.onmessage = event => {
            const data = JSON.parse(event.data), waiter = pending.get(data.id);
            if (data.method === 'Runtime.exceptionThrown') errors.push(data.params.exceptionDetails.text);
            if (waiter) { pending.delete(data.id); data.error ? waiter.reject(data.error) : waiter.resolve(data.result); }
        };
        const call = (method, params = {}) => new Promise((resolve, reject) => { const n = ++id; pending.set(n, { resolve, reject }); socket.send(JSON.stringify({ id: n, method, params })); });
        const evaluate = async expression => {
            const result = await call('Runtime.evaluate', { expression, returnByValue: true, awaitPromise: true });
            if (result.exceptionDetails) throw Error(result.exceptionDetails.exception?.description || result.exceptionDetails.text);
            return result.result.value;
        };
        await call('Runtime.enable');
        await call('Emulation.setFocusEmulationEnabled', { enabled: true });
        const settleTheme = () => evaluate(`(async()=>{for(let i=0;i<150&&document.documentElement.dataset.themeTransition;i++)await new Promise(resolve=>setTimeout(resolve,20));await Promise.all(document.querySelector('#theme-toggle').getAnimations({subtree:true}).map(animation=>animation.finished.catch(()=>{})));})()`);
        const base = 'http://127.0.0.1:' + server.address().port;
        const expected=JSON.parse(fs.readFileSync(path.join(renders,'campus-search-expected.json'),'utf8'));
        const out=path.join(root,'artifacts/campus-search');
        await call('Network.enable');
        const waitFor=async expression=>{for(let i=0;i<150;i++){if(await evaluate(expression))return;await delay(30);}throw Error('Timed out: '+expression);};
        const type=async(selector,value)=>{await evaluate(`(()=>{const el=document.querySelector(${JSON.stringify(selector)});el.focus();el.value=${JSON.stringify(value)};el.dispatchEvent(new Event('input',{bubbles:true}));})()`);};
        const keys=async navigation=>await evaluate(navigation?'[...document.querySelectorAll(".finder-search-result")].map(b=>b.dataset.destinationKey)':'[...document.querySelectorAll("[data-directory-search]:not([hidden])")].map(c=>c.querySelector("[data-morph-details]").href.match(/Building\\/(\\d+)/)?.[1]).map(id=>"building-"+id)');
        for(const culture of ['ar','en']) for(const width of [1440,390]) {
            await call('Emulation.setDeviceMetricsOverride',{width,height:1000,deviceScaleFactor:1,mobile:false});
            await call('Network.setExtraHTTPHeaders',{headers:{'Accept-Language':culture}});
            const label=culture+'/'+width;
            await call('Page.navigate',{url:base+'/Campus/Directory?culture='+culture});
            await waitFor('document.readyState==="complete" && !!window.CampusSearch && !!document.querySelector("[data-directory-search]")');
            const count=stats.directory;
            for(const [query,wanted] of Object.entries(expected.expected)) {
                await type('#directory-search',query);
                const actual=await keys(false);
                check(JSON.stringify(actual)===JSON.stringify(wanted),'Directory '+label+' '+JSON.stringify(query));
                if(query==='__no_match__')check(await evaluate('!document.querySelector("[data-directory-empty]").hidden'),'Directory empty message '+label);
            }
            check(stats.directory===count,'No server requests while typing in Directory '+label);
            await evaluate('(()=>{const input=document.querySelector("#directory-search");for(const q of ["خ","خوار","صيد","__no_match__","خو"]){input.value=q;input.dispatchEvent(new Event("input",{bubbles:true}));}})()');
            check((await keys(false)).includes(expected.khwarizmiKey),'Latest rapid input wins '+label);
            check(await evaluate('document.documentElement.scrollWidth<=innerWidth'),'Directory mobile/desktop fit '+label);
            const shot=await call('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(out,`directory-${culture}-${width}.png`),Buffer.from(shot.data,'base64'));
            await call('Page.navigate',{url:base+'/Campus/Directory?culture='+culture+'&search='+encodeURIComponent('صيد')});
            await waitFor('document.querySelector("#directory-results")?.getAttribute("aria-busy")==="false" && !!window.CampusSearch');
            await type('#directory-search','');
            check((await keys(false)).length===expected.expected[''].length,'Clearing bookmarked partial search restores all '+label);
            await call('Page.navigate',{url:base+'/Campus/Directory?culture='+culture+'&category='+encodeURIComponent(expected.category)});
            await waitFor('document.readyState==="complete" && !!window.CampusSearch');
            await type('#directory-search','صيد');await type('#directory-search','');
            check(JSON.stringify(await keys(false))===JSON.stringify(expected.filteredKeys),'Category preserved after searching/clearing '+label);
            check(await evaluate('new URL(location.href).searchParams.has("category")'),'Category stays in URL '+label);
            await call('Page.navigate',{url:base+'/Campus/Map?culture='+culture});
            await waitFor('!!window.L && !!document.querySelector("#finder-search") && !document.querySelector("#finder-search").disabled');
            check(await evaluate('!!document.querySelector(".leaflet-map-pane")'),'Real Leaflet map initializes '+label);
            const markerCount=await evaluate('document.querySelectorAll(".campus-building-marker").length'),requests=stats.markers;
            await evaluate('window.searchSelection=null;document.querySelector("#campus-finder-map").addEventListener("campus:destination",e=>window.searchSelection=e.detail);');
            for(const [query,wanted] of Object.entries(expected.expected)) {
                await type('#finder-search',query);
                check(JSON.stringify(await keys(true))===JSON.stringify(wanted),'Navigation '+label+' '+JSON.stringify(query));
                if(query==='__no_match__')check(await evaluate('!!document.querySelector(".finder-search-empty")'),'Navigation empty message '+label);
            }
            check(stats.markers===requests,'No destination requests while typing '+label);
            check(await evaluate('document.querySelectorAll(".campus-building-marker").length')===markerCount,'Search never removes Leaflet markers '+label);
            await type('#finder-search','صيد');
            await evaluate('document.querySelector(".finder-search-result").click()');
            check(await evaluate(`window.searchSelection?.key===${JSON.stringify(expected.khwarizmiKey)} && document.querySelector('#finder-where-to').value===${JSON.stringify(expected.khwarizmiKey)}`),'Choosing a search result uses existing destination selection '+label);
            check(await evaluate(`!!document.querySelector('.campus-building-marker.is-selected[data-building-key="${expected.khwarizmiKey}"]')`),'Selected building marker stays active '+label);
            const raw=JSON.parse(fs.readFileSync(path.join(renders,culture+'-campus-markers.json'),'utf8')).find(b=>b.key===expected.khwarizmiKey);
            check(await evaluate(`searchSelection.latitude===${raw.latitude} && searchSelection.longitude===${raw.longitude}`),'Selection retains original coordinates '+label);
            await type('#finder-search','خوار');await call('Input.dispatchKeyEvent',{type:'keyDown',key:'ArrowDown',code:'ArrowDown',windowsVirtualKeyCode:40});
            check(await evaluate('document.activeElement.classList.contains("finder-search-result")'),'Search supports keyboard selection '+label);
            await type('#finder-search','خوار');
            check(await evaluate('document.querySelector("#finder-where-to").hidden'),'Single visible destination field '+label);
            await evaluate('document.querySelector("#finder-search").blur();document.querySelector("#finder-search-toggle").click()');
            check((await keys(true)).length===expected.expected[''].length,'Dropdown offers all locations after selection '+label);
            await type('#finder-search','khwarizmi');
            check(await evaluate('!document.querySelector("#finder-where-to").value && document.querySelector("#navigator-show-route").disabled'),'Editing clears stale navigation target '+label);
            await evaluate('document.querySelector(".finder-search-result").click()');
            await evaluate('window.CampusLocation.set({latitude:32.0584976580676,longitude:36.153208851765164},"manual")');
            await waitFor('document.querySelector("#campus-finder-map").classList.contains("has-route")');
            check(await evaluate('!document.querySelector("#navigator-show-route").disabled'),'Route button ready with distinct start '+label);
            await evaluate('document.querySelector("#navigator-show-route").click()');
            await waitFor('document.querySelector("#campus-finder-map").classList.contains("has-route")');
            check(await evaluate('document.querySelectorAll(".leaflet-overlay-pane path").length>0 && !document.querySelector("#campus-walking-route").hidden'),'Real route response displayed on Leaflet '+label);
            await evaluate('window.CampusLocation.set({latitude:searchSelection.latitude,longitude:searchSelection.longitude},"manual")');
            check(await evaluate('document.querySelector("#navigator-show-route").disabled && !document.querySelector("#campus-finder-map").classList.contains("has-route") && document.querySelector("#finder-route-status").textContent===document.querySelector("#campus-finder-map").dataset.sameLocation'),'Identical start and destination rejected clearly '+label);
            await evaluate('window.CampusLocation.clear()');
            await type('#finder-search','khwarizmi');
            check(await evaluate('document.documentElement.scrollWidth<=innerWidth'),'Navigation fits viewport '+label);
            await type('#finder-search','');
            await evaluate('document.querySelector("#navigator-planner").scrollTop=0;document.querySelector("#navigator-planner").scrollIntoView({block:"start"});document.documentElement.dataset.theme="dark"');
            await delay(500);
            const darkShot=await call('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(out,`navigation-dark-${culture}-${width}.png`),Buffer.from(darkShot.data,'base64'));
            await evaluate('document.documentElement.dataset.theme="light"');
            const mapShot=await call('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(out,`navigation-${culture}-${width}.png`),Buffer.from(mapShot.data,'base64'));
        }
        check(errors.length===0,'No browser JavaScript exceptions: '+errors.join(','));
        console.log(`${checks} live search browser checks passed using current campus data and real Leaflet. Screenshots: ${out}`);
    } finally {socket?.close();chrome.kill();server.close();}
})().catch(error=>{console.error(error);process.exitCode=1;server.close();});
