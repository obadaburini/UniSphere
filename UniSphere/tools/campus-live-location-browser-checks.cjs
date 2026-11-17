// Uses compiled --ui-render views, real Leaflet, and Chrome's native geolocation override.
// Route responses are fixtures. No application database or real GPS position is used.
const assert = require('node:assert/strict');
const fs = require('node:fs');
const http = require('node:http');
const os = require('node:os');
const path = require('node:path');
const { spawn } = require('node:child_process');

const root = path.resolve(__dirname, '..');
const renders = path.join(os.tmpdir(), 'unisphere-ui-render');
const output = path.join(os.tmpdir(), 'unisphere-live-location');
fs.mkdirSync(output, { recursive: true });
const delay = milliseconds => new Promise(resolve => setTimeout(resolve, milliseconds));
const origin = { latitude: 32.059, longitude: 36.154 };
const destination = { key: 'building-9001', buildingId: 9001, name: 'GPS fixture', code: 'A', latitude: 32.059, longitude: 36.156 };
const points = [origin, { latitude: 32.059, longitude: 36.155 }, destination];
const radians = degrees => degrees * Math.PI / 180;
function distance(a, b) {
    const value = Math.sin(radians(b.latitude - a.latitude) / 2) ** 2 +
        Math.cos(radians(a.latitude)) * Math.cos(radians(b.latitude)) * Math.sin(radians(b.longitude - a.longitude) / 2) ** 2;
    return 6371000 * 2 * Math.atan2(Math.sqrt(value), Math.sqrt(1 - value));
}
const segments = [distance(points[0], points[1]), distance(points[1], points[2])];
const total = segments[0] + segments[1];
let routeRequests = 0, checks = 0;
function check(value, message) {
    assert.ok(value, message);
    checks++;
}
function json(response, value) {
    response.setHeader('Content-Type', 'application/json');
    response.end(JSON.stringify(value));
}
const server = http.createServer((request, response) => {
    const url = new URL(request.url, 'http://localhost');
    if (url.pathname === '/Campus/Markers') return json(response, [destination]);
    if (url.pathname === '/CampusPaths/List') return json(response, []);
    if (url.pathname === '/CampusRouting/Route') {
        routeRequests++;
        return json(response, {
            destinationKey: destination.key, destinationName: destination.name, destinationEntranceId: 1,
            points, segmentDistancesMeters: segments, totalDistanceMeters: total, durationSeconds: total / 1.4,
            startOffsetMeters: 0, steps: [], includesStairs: false, stepFreeAvailable: true
        });
    }
    if (url.pathname === '/') {
        const culture = url.searchParams.get('culture') === 'ar' ? 'ar' : 'en';
        let html = fs.readFileSync(path.join(renders, culture + '-Student-Campus-Map.html'), 'utf8');
        html = html.replaceAll('http://127.0.0.1:5188/', '/')
            .replaceAll('https://unpkg.com/leaflet@1.9.4/dist/', '/test-leaflet/')
            .replace('<script src="/js/campus-finder.js', '<script>const originalMap=L.map;L.map=(...args)=>(window.testMap=originalMap(...args));</script><script src="/js/campus-finder.js');
        response.setHeader('Content-Type', 'text/html; charset=utf-8');
        response.end(html);
        return;
    }
    if (url.pathname === '/building') {
        response.setHeader('Content-Type', 'text/html; charset=utf-8');
        response.end(`<!doctype html><html><body>
            <button id="campus-locate">Use My Location</button><p id="campus-map-status"></p>
            <div id="campus-map" style="height:500px"></div>
            <script id="campus-map-data" type="application/json">${JSON.stringify([{ Name: 'Fixture', Code: 'A', Latitude: origin.latitude, Longitude: origin.longitude, buildingUrl: '#' }])}</script>
            <script src="/test-leaflet/leaflet.js"></script><script>const originalMap=L.map;L.map=(...args)=>(window.testMap=originalMap(...args));</script>
            <script src="/js/campus-location.js"></script><script src="/js/campus-map-layers.js"></script><script src="/js/campus-map.js"></script>
            </body></html>`);
        return;
    }
    const file = url.pathname.startsWith('/test-leaflet/')
        ? path.join(root, 'artifacts/campus-search', path.basename(url.pathname))
        : path.resolve(root, 'wwwroot', '.' + url.pathname);
    const allowed = file.startsWith(path.join(root, 'wwwroot') + path.sep) || file.startsWith(path.join(root, 'artifacts/campus-search') + path.sep);
    if (!allowed || !fs.existsSync(file) || !fs.statSync(file).isFile()) return response.writeHead(404).end();
    const types = { '.js': 'text/javascript', '.css': 'text/css', '.svg': 'image/svg+xml', '.jpg': 'image/jpeg', '.jpeg': 'image/jpeg', '.png': 'image/png', '.woff2': 'font/woff2' };
    response.setHeader('Content-Type', types[path.extname(file)] || 'application/octet-stream');
    response.end(fs.readFileSync(file));
});

(async () => {
    await new Promise(resolve => server.listen(0, '127.0.0.1', resolve));
    const base = 'http://127.0.0.1:' + server.address().port;
    const profile = fs.mkdtempSync(path.join(os.tmpdir(), 'unisphere-gps-browser-'));
    const chrome = spawn(process.env.CHROME_PATH || 'C:/Program Files/Google/Chrome/Application/chrome.exe', [
        '--headless=new', '--disable-gpu', '--disable-extensions', '--no-proxy-server', '--no-first-run',
        '--remote-allow-origins=*', '--remote-debugging-port=0', '--user-data-dir=' + profile, 'about:blank'
    ], { windowsHide: true, stdio: 'ignore' });
    let socket;
    try {
        const portFile = path.join(profile, 'DevToolsActivePort');
        for (let i = 0; i < 100 && !fs.existsSync(portFile); i++) await delay(100);
        const port = fs.readFileSync(portFile, 'utf8').split('\n')[0];
        const tabs = await (await fetch('http://127.0.0.1:' + port + '/json')).json();
        socket = new WebSocket(tabs.find(tab => tab.type === 'page').webSocketDebuggerUrl);
        await new Promise((resolve, reject) => { socket.onopen = resolve; socket.onerror = reject; });
        let commandId = 0;
        const pending = new Map(), errors = [];
        socket.onmessage = event => {
            const message = JSON.parse(event.data);
            if (message.method === 'Runtime.exceptionThrown') errors.push(message.params.exceptionDetails.exception?.description || message.params.exceptionDetails.text);
            const waiter = pending.get(message.id);
            if (waiter) {
                pending.delete(message.id);
                if (message.error) waiter.reject(Error(message.error.message));
                else waiter.resolve(message.result);
            }
        };
        socket.onclose = () => {
            for (const waiter of pending.values()) waiter.reject(Error('Browser connection closed'));
            pending.clear();
        };
        const call = (method, params = {}) => new Promise((resolve, reject) => {
            const id = ++commandId;
            pending.set(id, { resolve, reject });
            socket.send(JSON.stringify({ id, method, params }));
        });
        async function evaluate(expression) {
            const result = await call('Runtime.evaluate', { expression, returnByValue: true, awaitPromise: true });
            if (result.exceptionDetails) throw Error(result.exceptionDetails.exception?.description || result.exceptionDetails.text);
            return result.result.value;
        }
        async function until(expression) {
            for (let i = 0; i < 150; i++) {
                if (await evaluate(expression)) return;
                await delay(40);
            }
            throw Error('Timed out waiting for ' + expression);
        }
        const position = (longitude, accuracy = 5) => call('Emulation.setGeolocationOverride', { latitude: origin.latitude, longitude, accuracy });
        await call('Runtime.enable');
        await call('Page.enable');
        await call('Network.enable');
        await call('Network.setBlockedURLs', { urls: ['*server.arcgisonline.com*', '*services.arcgisonline.com*'] });
        await call('Browser.grantPermissions', { origin: base, permissions: ['geolocation'] });
        await call('Page.addScriptToEvaluateOnNewDocument', { source: `
            sessionStorage.clear();window.testWatches=[];window.testClears=[];
            const geo=navigator.geolocation, watch=geo.watchPosition.bind(geo), clear=geo.clearWatch.bind(geo);
            geo.watchPosition=(success,failure,options)=>{const id=watch(success,failure,options);testWatches.push({id,success,failure,options});return id;};
            geo.clearWatch=id=>{testClears.push(id);clear(id);};
        ` });
        for (const culture of ['en', 'ar']) for (const width of [390, 1440]) {
            const label = culture + '/' + width;
            await call('Emulation.setDeviceMetricsOverride', { width, height: 1000, deviceScaleFactor: 1, mobile: width === 390 });
            await position(origin.longitude);
            await call('Page.navigate', { url: base + '/?culture=' + culture });
            await until('!!window.testMap && !!window.CampusLocation && !document.querySelector("#finder-search").disabled');
            check(await evaluate('testWatches.length===0'), 'No GPS prompt before explicit selection ' + label);
            await evaluate('document.querySelector("#finder-locate").click()');
            await until('CampusLocation.get()?.longitude===36.154');
            check(await evaluate('testWatches.length===1 && testWatches[0].options.enableHighAccuracy && testWatches[0].options.maximumAge===0'), 'One native fresh high-accuracy watcher ' + label);
            await position(36.1543);
            await until('CampusLocation.get()?.longitude===36.1543');
            check(await evaluate('(()=>{let marker;testMap.eachLayer(layer=>{if(layer.options.className==="finder-user-marker")marker=layer;});return marker?.getLatLng().lng===36.1543&&!document.querySelector("#navigator-location-status").hidden})()'), 'Position marker moves before choosing a destination ' + label);
            await evaluate('document.querySelector("#finder-where-to").value="building-9001";document.querySelector("#finder-where-to").dispatchEvent(new Event("change"))');
            await until('document.querySelector("#campus-finder-map").classList.contains("has-route")');
            check(await evaluate('testWatches.length===1'), 'Drawing a route reuses the watcher ' + label);
            const before = await evaluate('document.querySelector("#walking-route-distance").textContent');
            await position(36.1548);
            await until('CampusLocation.get()?.longitude===36.1548');
            check(await evaluate('document.querySelector("#walking-route-distance").textContent') !== before, 'Walking updates route progress ' + label);
            const accurateDistance = await evaluate('document.querySelector("#walking-route-distance").textContent');
            await position(36.1552, 120);
            await until('CampusLocation.get()?.accuracy===120');
            check(await evaluate('document.querySelector("#walking-route-distance").textContent') === accurateDistance, 'Inaccurate GPS does not advance the route ' + label);
            check(await evaluate('document.querySelector("#navigator-location-status").textContent.includes("120")'), 'Accuracy warning is visible ' + label);
            await position(36.1553);
            await until('CampusLocation.get()?.longitude===36.1553 && CampusLocation.get()?.accuracy===5');
            check(await evaluate('document.querySelector("#walking-route-distance").textContent') !== accurateDistance, 'Accurate fixes resume progress ' + label);
            await evaluate('window.watchCount=testWatches.length;document.querySelector("#walking-route-clear").click()');
            await position(36.1554);
            await until('CampusLocation.get()?.longitude===36.1554');
            check(await evaluate('testWatches.length===watchCount&&!document.querySelector("#campus-finder-map").classList.contains("has-route")'), 'Clearing the route retains live location ' + label);
            await evaluate('window.watchCount=testWatches.length;window.dispatchEvent(new PageTransitionEvent("pagehide",{persisted:true}));window.dispatchEvent(new PageTransitionEvent("pageshow",{persisted:true}))');
            await until('testWatches.length===watchCount+1');
            await position(36.15545);
            await until('CampusLocation.get()?.longitude===36.15545');
            await delay(150);
            check(await evaluate('!document.querySelector("#campus-finder-map").classList.contains("has-route")'), 'Background recovery does not redraw a cleared route ' + label);
            await evaluate('window.clearsBeforeManual=testClears.length');
            await evaluate('document.querySelector("#finder-pick-location").click();testMap.fire("click",{latlng:L.latLng(32.0595,36.1545)});void 0');
            check(await evaluate('CampusLocation.get()?.source==="manual"&&testClears.length===clearsBeforeManual+1'), 'Manual selection stops GPS ' + label);
            await evaluate('testWatches[0].success({coords:{latitude:31,longitude:35,accuracy:5}})');
            check(await evaluate('CampusLocation.get()?.latitude===32.0595'), 'Obsolete GPS fixes cannot overwrite manual selection ' + label);
            await evaluate('document.querySelector("#finder-locate").click()');
            await until('CampusLocation.get() && CampusLocation.get().source!=="manual"');
            await evaluate('testWatches.at(-1).failure({code:3})');
            check(await evaluate('document.querySelector("#navigator-location-status").textContent===uiText("Live location is unavailable. Waiting for GPS updates. Keep this page open or choose Use My Location to retry.")'), 'Temporary GPS error is localized ' + label);
            await position(36.1555);
            await until('CampusLocation.get()?.longitude===36.1555');
            await evaluate('window.staleFix=testWatches.at(-1).success;testWatches.at(-1).failure({code:1})');
            check(await evaluate('!document.querySelector("#finder-locate").disabled&&document.querySelector("#navigator-location-status").textContent===uiText("Location permission was denied. Allow location access and choose Use My Location to try again.")'), 'Permission denial offers a retry ' + label);
            await evaluate('CampusLocation.clear();staleFix({coords:{latitude:31,longitude:35,accuracy:5}})');
            check(await evaluate('CampusLocation.get()===null&&document.querySelector("#navigator-origin-selected").hidden'), 'Clearing location ignores pending callbacks ' + label);
            await evaluate('Object.defineProperty(window,"isSecureContext",{configurable:true,value:false});document.querySelector("#finder-locate").click()');
            check(await evaluate('document.querySelector("#navigator-location-status").textContent===uiText("Live location requires HTTPS. Open this page using a secure link.")'), 'Insecure phone URLs explain the HTTPS requirement ' + label);
            await evaluate('Object.defineProperty(window,"isSecureContext",{configurable:true,value:true});document.querySelector("#finder-locate").click()');
            await until('CampusLocation.get()!==null');
            await evaluate('window.watchCount=testWatches.length;window.documentHidden=false;Object.defineProperty(document,"hidden",{configurable:true,get:()=>window.documentHidden});documentHidden=true;document.dispatchEvent(new Event("visibilitychange"));documentHidden=false;document.dispatchEvent(new Event("visibilitychange"))');
            await until('testWatches.length===watchCount+1&&CampusLocation.get()!==null');
            check(await evaluate('testWatches.length-testClears.length===1'), 'Returning from the background resumes one watcher ' + label);
            await evaluate('document.querySelector("#navigator-planner").scrollIntoView({block:"start",behavior:"instant"})');
            const shot = await call('Page.captureScreenshot', { format: 'png' });
            fs.writeFileSync(path.join(output, culture + '-' + width + '.png'), Buffer.from(shot.data, 'base64'));
        }
        await position(origin.longitude);
        await call('Page.navigate', { url: base + '/building' });
        await until('!!window.testMap&&!!window.CampusLocation');
        await evaluate('document.querySelector("#campus-locate").click()');
        await until('CampusLocation.get()?.longitude===36.154');
        await position(36.1544);
        await until('CampusLocation.get()?.longitude===36.1544');
        check(await evaluate('testWatches.length===1&&testMap.hasLayer([...Object.values(testMap._layers)].find(layer=>layer instanceof L.CircleMarker&&layer.getLatLng().lng===36.1544))'), 'Building-detail maps also follow live movement');
        check(errors.length === 0, 'No browser exceptions: ' + errors.join('\n'));
        console.log(`${checks} native geolocation browser checks passed; ${routeRequests} fixture route requests. Screenshots: ${output}`);
    } finally {
        socket?.close();
        chrome.kill();
        server.close();
    }
})().catch(error => { console.error(error); process.exitCode = 1; server.close(); });
