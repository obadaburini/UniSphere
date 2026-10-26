// node tests/UniSphere.CampusPathChecks/browser-checks.cjs
// Isolated DOM/API fixtures with real production scripts and Leaflet; no application database.
const fs = require('node:fs');
const path = require('node:path');
const os = require('node:os');
const http = require('node:http');
const { spawn } = require('node:child_process');
const root = path.resolve(__dirname, '../..');
const delay = ms => new Promise(resolve => setTimeout(resolve, ms));
(async () => {
    const leafletFile = async name => {
        for (const base of ['https://unpkg.com/leaflet@1.9.4/dist/', 'https://cdn.jsdelivr.net/npm/leaflet@1.9.4/dist/']) {
            try { const response = await fetch(base + name); if (response.ok) return response.text(); } catch { /* Try the mirror. */ }
        }
        throw new Error('Leaflet test dependency is unavailable.');
    };
    const leaflet = await leafletFile('leaflet.js');
    const css = await leafletFile('leaflet.css');
    const server = http.createServer((req, res) => { res.setHeader('Content-Type', 'text/html'); res.end('<!doctype html><style>' + css + '</style><body></body>'); });
    await new Promise(resolve => server.listen(0, '127.0.0.1', resolve));
    const directory = fs.mkdtempSync(path.join(os.tmpdir(), 'unisphere-routing-browser-'));
    const chrome = spawn(process.env.CHROME_PATH || 'C:/Program Files/Google/Chrome/Application/chrome.exe', ['--headless', '--disable-gpu', '--no-first-run', '--remote-debugging-port=0', '--user-data-dir=' + directory, 'about:blank'], { windowsHide: true, stdio: 'ignore' });
    let socket, checks = 0;
    try {
        const portFile = path.join(directory, 'DevToolsActivePort');
        let port;
        for (let i = 0; i < 100 && !port; i++) {
            try { if (fs.existsSync(portFile)) port = fs.readFileSync(portFile, 'utf8').split('\n')[0]; }
            catch (error) { if (error.code !== 'EBUSY') throw error; }
            if (!port) await delay(200);
        }
        if (!port) throw new Error('Chrome DevTools did not become ready.');
        const tabs = await (await fetch('http://127.0.0.1:' + port + '/json')).json();
        socket = new WebSocket(tabs.find(tab => tab.type === 'page').webSocketDebuggerUrl);
        await new Promise((resolve, reject) => { socket.onopen = resolve; socket.onerror = reject; });
        let id = 0;
        const requests = new Map();
        socket.onmessage = event => { const data = JSON.parse(event.data); const handler = requests.get(data.id); if (handler) { requests.delete(data.id); data.error ? handler.reject(data.error) : handler.resolve(data.result); } };
        const call = (method, params = {}) => new Promise((resolve, reject) => { const requestId = ++id; requests.set(requestId, { resolve, reject }); socket.send(JSON.stringify({ id: requestId, method, params })); });
        const evaluate = async expression => {
            const result = await call('Runtime.evaluate', { expression, returnByValue: true, awaitPromise: true });
            if (result.exceptionDetails) throw new Error(result.exceptionDetails.exception?.description || result.exceptionDetails.text);
            return result.result.value;
        };
        const check = (value, label) => { if (!value) throw new Error(label); console.log('PASS ' + label); checks++; };
        const waitFor = async expression => { const until = Date.now() + 5000; while (Date.now() < until) { if (await evaluate(expression)) return; await delay(50); } throw new Error('Timed out waiting for: ' + expression); };
        const script = name => evaluate('(()=>{' + fs.readFileSync(path.join(root, 'UniSphere/wwwroot/js', name), 'utf8') + '})()');
        if (process.argv.includes('--mobile')) await call('Emulation.setDeviceMetricsOverride', { width: 390, height: 844, deviceScaleFactor: 3, mobile: true });
        await call('Page.navigate', { url: 'http://127.0.0.1:' + server.address().port }); await delay(300);
        await evaluate(leaflet);
        // Avoid dependence on remote map tiles while exercising the actual layer controls.
        await evaluate(`L.TileLayer.prototype.getTileUrl = () => 'data:image/gif;base64,R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7';`);
        for (const name of ['campus-location.js', 'campus-paths.js', 'campus-map-layers.js']) await script(name);
        await script('campus-room-input.js');
        await require('../UniSphere.CampusChecks/campus-distance-browser-checks.cjs')({ evaluate, check, delay });
        await evaluate(`auditMap.remove(); CampusLocation.clear(); document.body.innerHTML =
            '<select id="finder-where-to"><option value="">Choose</option></select><input id="navigator-room"><p id="navigator-room-result"></p><button id="finder-clear-selection"></button>' +
            '<button id="finder-recenter">Recenter</button><button id="finder-locate">Set My Location</button><button id="finder-pick-location">Choose Location on Map</button><button id="finder-clear-location">Clear Location</button>' +
            '<p id="finder-status"></p><p id="finder-route-status" hidden></p><div id="campus-finder-map" data-destination="building-1" style="height:450px"></div><div id="finder-selection"></div>' +
            '<section id="campus-walking-route" data-walking-speed="1.4" data-route-url="/CampusRouting/Route"><div id="walking-route-options"></div><p id="walking-route-accessibility"></p><button id="walking-route-calculate">Calculate</button><button id="walking-route-clear">Clear</button><p id="walking-route-status"></p><p id="walking-route-destination"></p><span id="walking-route-distance"></span><span id="walking-route-time"></span></section>' +
            '<script id="campus-path-config" data-list-url="/CampusPaths/List"><\/script>';
            window.originalMap = L.map; L.map = (...args) => window.routingMap = originalMap(...args);
            window.routeCalls = []; window.routeError = null; window.pathPosts = [];
            window.building = { key:"building-1", code:"أ / ب", buildingId:1, name:'Destination', latitude:32.062, longitude:36.15, url:'/Campus/Building/1', campusWalkingRouteUrl:'/Campus/Map?destination=building-1&walkingRoute=true' };
            window.edge = {id:1,start:{id:1,latitude:32.0601,longitude:36.15},end:{id:2,latitude:32.061,longitude:36.151},distanceMeters:140};
            // The saved graph bends east; there is no edge directly north to the building.
            window.lastNode = {id:3,latitude:32.0619,longitude:36.15};
            window.savedEdges = [edge,{id:2,start:edge.end,end:lastNode,distanceMeters:140}];
            window.fetch = async (input, options) => {
                const url = new URL(input, location.href);
                let data;
                if (url.pathname === '/CampusRouting/Route') {
                    routeCalls.push(url.href);
                    if (routeError) return {ok:false,json:async()=>({message:routeError})};
                    data = {points:window.singlePointRoute ? [lastNode] : [edge.start,edge.end,lastNode],destinationName:'Destination',startNodeId:1,destinationNodeId:3,startOffsetMeters:window.routeStartOffset ?? 11,destinationOffsetMeters:11,totalDistanceMeters:window.singlePointRoute ? 0 : 280,segmentDistancesMeters:window.singlePointRoute ? [] : [140,140],steps:[],durationSeconds:window.singlePointRoute ? 0 : 200,includesStairs:!!window.stairRoute,stepFreeAvailable:!window.noStepFree};
                    if (window.stairRoute && !window.noStepFree) data.stepFreeRoute = {...data,points:[edge.start,lastNode],totalDistanceMeters:350,segmentDistancesMeters:[350],steps:[],durationSeconds:250,includesStairs:false};
                } else if (url.pathname === '/CampusPaths/List') data = savedEdges;
                else if (url.pathname === '/CampusPaths/ValidateNetwork') data = {activeNodeCount:4,activeEdgeCount:2,isFullyConnected:false,inactiveEndpointEdgeIds:[],components:[{id:1,nodes:[edge.start,edge.end,lastNode],edgeIds:[1,2]},{id:2,nodes:[{id:99,latitude:32.063,longitude:36.152}],edgeIds:[]}]};
                else if (options?.method === 'POST') { pathPosts.push({url:url.pathname,options}); data = {...edge,networkEdges:[edge]}; }
                else data = url.pathname.includes('Markers') ? [building] : building;
                const response = {ok:true,headers:{get:()=> 'application/json'},json:async()=>data};
                if (window.deferRoutes && url.pathname === '/CampusRouting/Route') return new Promise(resolve => window.pendingRoutes.push({url:url.href, signal:options.signal, finish:()=>resolve(response)}));
                return response;
            }; void 0;`);
        await evaluate(`window.watchStarts = 0; window.watchStops = 0; navigator.geolocation.watchPosition = (success, failure) => { watchStarts++; window.gpsUpdate = success; window.gpsFailure = failure; return 0; }; navigator.geolocation.clearWatch = () => watchStops++;`);
        await script('campus-room-input.js'); await script('campus-routing.js'); await script('campus-finder.js'); await delay(200);
        check(await evaluate('routeCalls.length === 0 && document.getElementById("walking-route-calculate").disabled && !document.getElementById("campus-path-editor")'), 'Student requires location and has no path editor');
        // Hold the first draw briefly so slow/headless machines can inspect its initial frames.
        await evaluate(`window.routeDrawAnimations = () => document.getAnimations().filter(a => a.effect.getKeyframes().some(frame => frame.strokeDashoffset !== undefined));
        window.originalAnimate = Element.prototype.animate; Element.prototype.animate = function(frames, options) {
            const animation = originalAnimate.call(this, frames, options);
            if (frames[0]?.strokeDashoffset) { animation.pause(); animation.currentTime = 80; }
            return animation;
        };`);
        await evaluate('document.getElementById("finder-locate").click(); locationSuccess({coords:{latitude:32.06,longitude:36.15}});'); await delay(200);
        check(await evaluate('CampusLocation.get().latitude === 32.06 && JSON.parse(sessionStorage.getItem("unisphere-campus-location")).source === "browser"'), 'Browser coordinates stored in shared and same-tab state');
        check(await evaluate('new URL(routeCalls.at(-1)).searchParams.get("latitude") === "32.06" && new URL(routeCalls.at(-1)).searchParams.get("longitude") === "36.15" && new URL(routeCalls.at(-1)).searchParams.get("destination") === "building-1"'), 'Campus Walking Route sends browser coordinates and selected building');
        check(await evaluate('document.querySelectorAll(".finder-user-marker").length === 1 && document.querySelectorAll(".campus-route-line").length === 1'), 'Student marker remains visible with walking route');
        check(await evaluate(`(() => {
            const path = document.querySelector('.campus-route-line');
            window.revealAnimation = path.getAnimations()[0];
            window.revealOffset = parseFloat(getComputedStyle(path).strokeDashoffset);
            const valid = revealAnimation?.playState === 'paused' && revealOffset > 0 &&
                revealOffset < path.getTotalLength() && routeDrawAnimations().length === 2;
            Element.prototype.animate = originalAnimate;
            routeDrawAnimations().forEach(animation => animation.play());
            return valid;
        })()`), 'Blue route and white outline progressively draw together from the route start');
        await delay(120);
        check(await evaluate(`parseFloat(getComputedStyle(document.querySelector('.campus-route-line')).strokeDashoffset) < revealOffset`), 'Visible route grows toward the destination over real browser frames');
        await delay(800);
        check(await evaluate(`document.querySelector('.campus-route-line').getAnimations().length === 0 && getComputedStyle(document.querySelector('.campus-route-line')).strokeDasharray === 'none'`), 'Completed reveal leaves a solid route with no animation or dash styles');
        await call('Emulation.setEmulatedMedia', {features:[{name:'prefers-reduced-motion',value:'reduce'}]});
        await evaluate(`CampusLocation.set({latitude:32.06,longitude:36.15}, 'manual')`); await delay(180);
        check(await evaluate(`!!document.querySelector('.campus-route-line') && routeDrawAnimations().length === 0`), 'Reduced motion renders the full route immediately');
        await call('Emulation.setEmulatedMedia', {features:[{name:'prefers-reduced-motion',value:'no-preference'}]});
        await evaluate(`CampusLocation.set({latitude:32.06,longitude:36.15}, 'browser')`); await delay(180);
        check(await evaluate(`document.querySelector('.campus-route-line').getAnimations().length === 1`), 'A newly calculated route starts its own reveal');
        await evaluate(`gpsUpdate({coords:{latitude:edge.start.latitude,longitude:edge.start.longitude,accuracy:5}})`);
        check(await evaluate(`document.querySelector('.campus-route-line').getAnimations().length === 1`), 'Initial GPS fix at the route start does not interrupt the reveal');
        await evaluate(`routingMap.fire('movestart'); void 0;`);
        check(await evaluate(`routeDrawAnimations().length === 0 && getComputedStyle(document.querySelector('.campus-route-line')).strokeDasharray === 'none'`), 'Map interaction finishes the reveal without leaving a dashed or hidden route');
        check(await evaluate('document.getElementById("finder-route-status").textContent.includes("Follow the blue walking route.") && !document.getElementById("finder-route-status").hidden'), 'Phone controls show route outcome above the map');
        check(await evaluate(`(() => {
            let route;
            routingMap.eachLayer(layer => { if (layer.options?.className === 'campus-route-line') route = layer; });
            const points = route.getLatLngs();
            return !route.options.dashArray && JSON.stringify(points.map(p => [p.lat,p.lng])) === JSON.stringify([edge.start,edge.end,lastNode].map(p => [p.latitude,p.longitude])) &&
                points.slice(1).every((p,i) => savedEdges.some(e => e.start.latitude === points[i].lat && e.start.longitude === points[i].lng && e.end.latitude === p.lat && e.end.longitude === p.lng));
        })()`), 'Solid route bends through ordered server nodes and every segment follows a saved edge');
        check(await evaluate('document.querySelectorAll(".finder-distance-line").length === 0 && !document.body.textContent.includes("straight line") && !document.body.textContent.includes("Estimated walking time")'), 'No direct origin-to-building line or straight-line estimate in walking mode');
        check(await evaluate(`document.getElementById("walking-route-distance").textContent === "280 m" && document.getElementById("walking-route-time").textContent === "3 min" && !document.body.textContent.includes("Starts at node")`), "Routed edge weights provide distance and ETA without debug values");
        check(await evaluate('[[32.06,36.15],[32.0601,36.15],[32.061,36.151],[32.0619,36.15],[32.062,36.15]].every(p => routingMap.getBounds().contains(p))'), 'Map fits student, every route point, and destination');
        await evaluate('routeStartOffset = 60; CampusLocation.set({latitude:32.0595,longitude:36.15,accuracy:5}, "browser")'); await delay(180);
        check(await evaluate('document.getElementById("walking-route-status").textContent.includes("No walking path is mapped across that gap") && document.getElementById("walking-route-distance").textContent === "280 m"'), 'Unmapped approach stays outside route distance and ETA');
        await evaluate('window.callsBeforeApproach = routeCalls.length; gpsUpdate({coords:{latitude:32.0595,longitude:36.15,accuracy:5}})');
        check(await evaluate('routeCalls.length === callsBeforeApproach && document.getElementById("campus-walking-route").dataset.navigationState === "approaching"'), 'GPS off the mapped path does not endlessly recalculate while approaching its start');
        await evaluate('routeStartOffset = 11; CampusLocation.set({latitude:32.06,longitude:36.15,accuracy:5}, "browser")'); await delay(180);
        await evaluate('window.routeLine = () => { let line; routingMap.eachLayer(layer => { if (layer.options?.className === "campus-route-line") line = layer; }); return line; }; CampusLocation.set({latitude:32.06,longitude:36.15}, "manual")'); await delay(180);
        await evaluate('window.manualGeometry = JSON.stringify(routeLine().getLatLngs()); window.manualUrl = routeCalls.at(-1); CampusLocation.set({latitude:32.06,longitude:36.15,accuracy:5}, "browser")'); await delay(180);
        check(await evaluate('new URL(manualUrl).searchParams.get("latitude") === new URL(routeCalls.at(-1)).searchParams.get("latitude") && JSON.stringify(routeLine().getLatLngs()) === manualGeometry'), 'Manual and GPS origins at the same coordinates produce the same route geometry');
        check(await evaluate(`!document.querySelector('.leaflet-control-layers') && !document.querySelector('.campus-walking-path') && (() => { const tiles=[]; routingMap.eachLayer(l => { if (l instanceof L.TileLayer) tiles.push(l); }); return tiles.length === 1 && tiles[0]._url.includes('World_Imagery'); })()`), 'Student sees Satellite only, no switch and no walking network');
        await delay(350);
        await evaluate(`window.initialCalls = routeCalls.length; window.initialZoom = routingMap.getZoom(); window.initialCenter = routingMap.getCenter();
            window.routeLine = () => { let line; routingMap.eachLayer(l => { if(l.options?.className === 'campus-route-line') line=l; }); return line; };
            window.traveledLine = () => { let line; routingMap.eachLayer(l => { if(l.options?.className === 'campus-route-traveled') line=l; }); return line; };
            gpsUpdate({coords:{latitude:32.061,longitude:36.151,accuracy:5}}); window.confirmedPath = JSON.stringify(traveledLine().getLatLngs());`);
        check(await evaluate(`routeCalls.length === initialCalls && traveledLine().getLatLngs().length >= 2 && routeLine().options.color === '#008cff' && traveledLine().options.color === '#6b7280'`), 'GPS splits route blue/gray without requesting another route');
        check(await evaluate(`routeLine().getElement().getAnimations().length === 0`), 'Live walking progress finishes the introduction before updating route geometry');
        check(await evaluate(`parseInt(document.getElementById('walking-route-distance').textContent) < 150 && document.getElementById('walking-route-time').textContent === '2 min' && document.getElementById('walking-route-calculate').hidden`), 'Remaining distance and ETA decrease and normal navigation hides recalculation');
        check(await evaluate(`routingMap.getZoom() === initialZoom && routingMap.getCenter().equals(initialCenter) && (() => { let marker; routingMap.eachLayer(l => { if(l.options?.className === 'finder-user-marker') marker=l; }); return marker.getLatLng().equals([32.061,36.151]); })()`), 'GPS moves student marker without camera jumps');
        await evaluate(`gpsUpdate({coords:{latitude:32.0609,longitude:36.1509,accuracy:5}})`);
        check(await evaluate(`JSON.stringify(traveledLine().getLatLngs()) === confirmedPath`), 'Backward GPS jitter preserves furthest progress');
        await evaluate(`gpsUpdate({coords:{latitude:32.065,longitude:36.155,accuracy:5}})`);
        check(await evaluate(`document.getElementById('walking-route-status').textContent.includes('You are off route. Recalculating route.')`), 'Off-route GPS warns and automatically schedules recalculation');
        await evaluate(`document.getElementById('walking-route-calculate').click()`); await delay(180);
        check(await evaluate(`new URL(routeCalls.at(-1)).searchParams.get('latitude') === '32.065' && routeCalls.length === initialCalls + 1`), 'Automatic recalculation uses latest GPS position');
        await evaluate(`gpsUpdate({coords:{latitude:32.0619,longitude:36.15,accuracy:100}})`);
        check(await evaluate(`document.getElementById('walking-route-status').textContent.includes('accuracy is low') && traveledLine().getLatLngs().length === 0`), 'Poor GPS accuracy cannot falsely complete route');
        await evaluate(`gpsUpdate({coords:{latitude:32.0619,longitude:36.15,accuracy:5}})`);
        check(await evaluate(`document.getElementById('walking-route-status').textContent.includes('You have arrived') && routeLine().getLatLngs().length === 0 && traveledLine().getLatLngs().length >= 3 && watchStops >= 2`), 'Arrival completes gray route and stops GPS watcher including watch ID zero');
        check(await evaluate(`document.getElementById('walking-route-distance').textContent === '0 m' && document.getElementById('walking-route-time').textContent === 'Arrived'`), 'Arrival metrics show zero meters and Arrived');
        await evaluate(`document.getElementById('walking-route-calculate').click()`); await delay(180);
        await evaluate(`window.stopsBefore = watchStops; document.getElementById('walking-route-clear').click(); gpsUpdate({coords:{latitude:32.061,longitude:36.151,accuracy:5}})`);
        check(await evaluate(`watchStops === stopsBefore + 1 && !document.querySelector('.campus-route-line') && document.getElementById('walking-route-status').textContent.includes('Route cleared')`), 'Clear stops tracking and ignores queued GPS callbacks');
        await evaluate(`window.singlePointRoute = true; document.getElementById('walking-route-calculate').click()`); await delay(180);
        await evaluate(`gpsUpdate({coords:{latitude:32.0619,longitude:36.15,accuracy:5}})`);
        check(await evaluate(`document.getElementById('walking-route-status').textContent.includes('You have arrived') && routeLine().getLatLngs().length === 0`), 'Single-node route completes without invalid coordinates');
        await evaluate(`window.singlePointRoute = false; document.getElementById('walking-route-calculate').click()`); await delay(180);
        await evaluate(`window.stopsBefore = watchStops; window.dispatchEvent(new PageTransitionEvent('pagehide'))`);
        check(await evaluate(`watchStops === stopsBefore + 1`), 'Page exit stops active geolocation watcher');
        await evaluate(`window.dispatchEvent(new PageTransitionEvent('pageshow', {persisted:true})); gpsFailure({code:1})`);
        check(await evaluate(`watchStops === stopsBefore + 2 && document.getElementById('walking-route-status').textContent.includes('Location permission was denied')`), 'Restored page restarts tracking and permission denial stops watcher with guidance');
        check(await evaluate('Array.from(document.querySelectorAll("#finder-selection a[target=_blank]")).length === 0'), 'Navigator has no external map handoff');
        await evaluate(`window.callsBefore = routeCalls.length; window.watchesBefore = watchStarts; document.getElementById('finder-pick-location').click(); routingMap.fire('click',{latlng:L.latLng(32.0602,36.15)}); void 0;`); await delay(200);
        check(await evaluate(`CampusLocation.get().source === 'manual' && new URL(routeCalls.at(-1)).searchParams.get('latitude') === '32.0602' && routeCalls.length === callsBefore + 1 && watchStarts === watchesBefore`), 'Destination first plus manual map click automatically routes without starting GPS');
        await evaluate(`document.getElementById('finder-pick-location').click(); routingMap.fire('click',{latlng:L.latLng(32.0603,36.15)}); void 0;`); await delay(200);
        await waitFor(`routeCalls.length === callsBefore + 2 && new URL(routeCalls.at(-1)).searchParams.get('latitude') === '32.0603' && document.getElementById('walking-route-distance').textContent.endsWith(' m')`);
        check(await evaluate(`routeCalls.length === callsBefore + 2 && new URL(routeCalls.at(-1)).searchParams.get('latitude') === '32.0603' && document.getElementById('walking-route-distance').textContent.endsWith(' m')`), 'Changing manual origin automatically refreshes route and metrics');
        await evaluate(`window.sendDestination = d => { routingMap.getContainer().dispatchEvent(new CustomEvent('campus:destination',{detail:d})); }; sendDestination(null); window.callsBefore = routeCalls.length; document.getElementById('finder-pick-location').click(); routingMap.fire('click',{latlng:L.latLng(32.0604,36.15)}); void 0;`); await delay(200);
        check(await evaluate(`routeCalls.length === callsBefore`), 'Origin alone does not request a route');
        await evaluate(`sendDestination(building); sendDestination(building); CampusLocation.set({latitude:32.0604,longitude:36.15},'manual');`); await delay(200);
        check(await evaluate(`routeCalls.length === callsBefore + 1`), 'Location first plus repeated destination and location triggers produces one request');
        await evaluate(`sendDestination({...building,buildingId:2,name:'Second building'});`); await delay(200);
        check(await evaluate(`new URL(routeCalls.at(-1)).searchParams.get('destination') === 'building-2'`), 'Changing destination automatically recalculates');
        await evaluate(`window.deferRoutes = true; window.pendingRoutes = []; sendDestination({...building,buildingId:3});`); await delay(200);
        await evaluate(`sendDestination({...building,buildingId:3}); document.getElementById('walking-route-calculate').click();`); await delay(200);
        check(await evaluate(`pendingRoutes.length === 1 && document.getElementById('walking-route-status').textContent === 'Calculating route...'`), 'Pending duplicate requests are suppressed with inline calculating status');
        await evaluate(`sendDestination({...building,buildingId:4});`); await delay(200);
        check(await evaluate(`pendingRoutes.length === 2 && pendingRoutes[0].signal.aborted`), 'New destination aborts the superseded request');
        await evaluate(`pendingRoutes[1].finish();`); await delay(50);
        await evaluate(`window.latestGeometry = JSON.stringify(routeLine().getLatLngs()); document.getElementById('walking-route-destination').textContent = 'Latest destination'; pendingRoutes[0].finish();`); await delay(50);
        check(await evaluate(`document.getElementById('walking-route-destination').textContent === 'Latest destination' && JSON.stringify(routeLine().getLatLngs()) === latestGeometry`), 'Late response cannot replace newer destination or route');
        await evaluate(`sendDestination({...building,buildingId:5});`); await delay(200);
        await evaluate(`document.getElementById('walking-route-clear').click(); pendingRoutes[2].finish();`); await delay(50);
        check(await evaluate(`!document.querySelector('.campus-route-line') && document.getElementById('walking-route-status').textContent.includes('Route cleared')`), 'Clear cancels pending routing and ignores its late response');
        await evaluate(`window.deferRoutes = false; sendDestination(building);`); await delay(200);
        check(await evaluate('document.querySelectorAll("#walking-route-options button").length === 1 && document.getElementById("walking-route-accessibility").textContent === "Step-free"'), 'Fastest step-free route has one clear choice');
        await evaluate('window.stairRoute = true; document.getElementById("walking-route-calculate").click()'); await delay(180);
        check(await evaluate('document.querySelectorAll("#walking-route-options button").length === 2 && document.getElementById("walking-route-accessibility").textContent === "Includes stairs"'), 'Stair route offers fastest and separate step-free choice');
        await evaluate('document.querySelector("#walking-route-options [data-mode=stepFree]").click()');
        check(await evaluate('routeLine().getLatLngs().length === 2 && document.getElementById("walking-route-accessibility").textContent === "Step-free" && document.querySelector("#walking-route-options [data-mode=stepFree]").getAttribute("aria-pressed") === "true"'), 'Selecting step-free changes navigation geometry and accessible selection');
        await evaluate('window.noStepFree = true; document.getElementById("walking-route-calculate").click()'); await delay(180);
        check(await evaluate('!document.querySelector(".campus-route-line") && document.getElementById("walking-route-accessibility").textContent.includes("No step-free route")'), 'Recalculation never silently replaces step-free preference with stairs');
        await evaluate('document.querySelector("#walking-route-options [data-mode=fastest]").click()');
        check(await evaluate('!!document.querySelector(".campus-route-line") && document.getElementById("walking-route-accessibility").textContent.includes("No step-free route")'), 'Unavailable step-free route still allows explicit fastest selection');
        await evaluate('window.stairRoute = false; window.noStepFree = false; document.getElementById("walking-route-calculate").click()'); await delay(180);
        for (const message of ['No walking route is available. The saved paths do not connect.', 'No active walking node is near your location. You must be within 100 m of the campus walking graph.']) {
            await evaluate('routeError = ' + JSON.stringify(message) + ';document.getElementById("walking-route-calculate").click()'); await delay(180);
            check(await evaluate('document.getElementById("walking-route-status").textContent.length > 0 && ' + 'document.querySelectorAll(".campus-route-line").length === 0 && document.querySelectorAll(".finder-user-marker").length === 1'), 'Server error clears route and preserves student marker: ' + message);
            check(await evaluate('document.getElementById("finder-route-status").textContent === document.getElementById("walking-route-status").textContent'), 'Phone controls show route failure beside location controls');
            check(await evaluate('document.querySelectorAll(".finder-distance-line").length === 0 && !document.querySelector(".finder-distance-overlay") && document.getElementById("walking-route-distance").textContent === "\u2014"'), 'Route failure never falls back to a direct line or stale distance');
        }
        await evaluate('routeError = null; window.callsBeforeRetry = routeCalls.length; const point = CampusLocation.get(); CampusLocation.set(point, point.source);'); await delay(180);
        check(await evaluate('routeCalls.length === callsBeforeRetry + 1 && !!document.querySelector(".campus-route-line")'), 'Same-location update retries a failed route');
        await require('./section-browser-checks.cjs')({ evaluate, check, delay });
        await evaluate('document.getElementById("finder-locate").click();locationFailure({code:1})');
        check(await evaluate('!CampusLocation.get() && document.getElementById("walking-route-status").textContent.includes("permission was denied") && document.getElementById("walking-route-calculate").disabled'), 'Permission denial clears routing state and shows clear message');
        await evaluate(`document.body.insertAdjacentHTML('beforeend', '<section id="campus-path-editor" data-stairs-url="/CampusPaths/SetStairs" data-create-url="/CampusPaths/Create" data-delete-url="/CampusPaths/Delete" data-validate-url="/CampusPaths/ValidateNetwork"><input name="__RequestVerificationToken" value="fixture-token"><button id="path-edit"></button><button id="path-save"></button><button id="path-cancel"></button><button id="path-stairs"></button><button id="path-delete"></button><button id="path-toggle"></button><button id="path-validate"></button><button id="path-validation-clear"></button><p id="path-snap-status"></p><div id="path-validation-results"></div><p id="path-status"></p></section>');
            document.getElementById('campus-path-config').dataset.isAdmin = 'true'; history.replaceState(null, '', '?manageRoutes=true');
            window.adminLayers = CampusMapLayers.initialize(routingMap, document.getElementById('finder-status'));
            window.adminNetwork = adminLayers.walkingNetwork; window.adminPaths = adminLayers.walkingPaths; void 0;`); await delay(180);
        check(await evaluate('document.getElementById("path-edit").getAttribute("aria-pressed") === "true" && document.getElementById("path-save").hidden === false'), 'Task 1 dashboard URL opens existing editor directly in edit mode');
        await evaluate('document.getElementById("path-edit").click(); history.replaceState(null, "", "/");');
        check(await evaluate('!document.querySelector(".leaflet-control-layers-base") && routingMap.hasLayer(adminLayers.baseLayers.Satellite) && routingMap.hasLayer(adminPaths)'), 'Admin Satellite only with full walking paths');
        await evaluate('document.getElementById("path-toggle").click()');
        check(await evaluate('!routingMap.hasLayer(adminPaths)'), 'Admin Walking Paths panel toggles network');
        await evaluate('document.getElementById("path-toggle").click()');
        await evaluate('document.getElementById("path-validate").click()'); await delay(180);
        check(await evaluate('pathPosts.length === 0 && document.getElementById("path-validation-results").textContent.includes("2 connected components") && document.getElementById("path-validation-results").textContent.includes("ISOLATED NODE") && document.querySelectorAll(".campus-network-node").length === 4'), 'Admin validation reports components and visibly marks isolated nodes without writes');
        await evaluate('document.querySelector("#path-validation-results button:last-child").click()');
        check(await evaluate('routingMap.getBounds().contains([32.063,36.152])'), 'Component list focuses its nodes on map');
        await evaluate('document.getElementById("path-edit").click();routingMap.fire("mousemove",{latlng:L.latLng(32.0601,36.15)});void 0');
        check(await evaluate('document.getElementById("path-snap-status").textContent.includes("Snapped to node 1")'), 'Admin hover shows existing node snap');
        await evaluate('routingMap.fire("mousemove",{latlng:L.latLng(32.06055,36.15051)});void 0');
        check(await evaluate('document.getElementById("path-snap-status").textContent.includes("Snapped to edge 1")'), 'Admin hover shows near-edge snap and shared junction feedback');
        await evaluate('document.getElementById("path-edit").click()');
        await evaluate('document.getElementById("path-edit").click();routingMap.fire("click",{latlng:L.latLng(32.0601,36.15)});routingMap.fire("click",{latlng:L.latLng(32.061,36.151)});void 0');
        check(await evaluate('!document.getElementById("path-save").disabled && document.getElementById("walking-route-status").textContent.includes("paused")'), 'Admin editing selects endpoints and pauses routing');
        check(await evaluate('document.getElementById("finder-pick-location").disabled && document.getElementById("finder-locate").disabled && !CampusLocation.get()'), 'Admin editing disables student location actions without changing origin');
        await evaluate('document.getElementById("path-cancel").click()');
        check(await evaluate('document.getElementById("path-save").disabled && document.getElementById("path-status").textContent.includes("cancelled")'), 'Admin Cancel Selection clears preview');
        await evaluate('routingMap.fire("click",{latlng:L.latLng(32.0601,36.15)});routingMap.fire("click",{latlng:L.latLng(32.061,36.151)});void 0');
        await evaluate('document.getElementById("path-save").click()'); await delay(180);
        check(await evaluate('pathPosts.length === 1 && pathPosts[0].options.headers.RequestVerificationToken === "fixture-token" && document.getElementById("path-status").textContent.includes("Segment saved")'), 'Admin saves path with antiforgery token');
        check(await evaluate('adminNetwork.edges.length === 1 && adminPaths.getLayers().length === 1 && document.getElementById("path-validation-results").hidden && document.querySelectorAll(".campus-network-node").length === 0'), 'Save replaces client graph with server split result and clears stale validation');
        await evaluate('adminPaths.getLayers()[0].fire("click"); document.getElementById("path-stairs").click()'); await delay(180);
        check(await evaluate('pathPosts.at(-1).url === "/CampusPaths/SetStairs" && pathPosts.at(-1).options.headers.RequestVerificationToken === "fixture-token" && document.getElementById("path-stairs").textContent === "Mark as non-stairs" && !!adminPaths.getLayers()[0].options.dashArray'), 'Admin map marks selected edge as stairs with antiforgery protection');
        await evaluate('document.getElementById("path-stairs").click()'); await delay(180);
        check(await evaluate('document.getElementById("path-stairs").textContent === "Mark as stairs" && !adminPaths.getLayers()[0].options.dashArray'), 'Admin map unmarks stairs without losing path selection');
        await evaluate(`routingMap.eachLayer(layer => { if (layer.options?.className === 'campus-walking-path' && layer.options.interactive) layer.fire('click'); }); window.confirm = () => true; document.getElementById('path-delete').click();`); await delay(180);
        check(await evaluate('pathPosts.at(-1).url === "/CampusPaths/Delete" && document.getElementById("path-status").textContent.includes("Segment deleted")'), 'Admin deletes selected path');
        await evaluate(`document.body.insertAdjacentHTML('beforeend', '<div id="campus-map" style="height:300px"></div><form id="entrance-form"><input id="entrance-id" value="0"><input id="entrance-name"><select id="entrance-node"><option value=""></option><option value="1">1</option></select><input id="entrance-active" type="checkbox" checked><button type="button" id="entrance-new">New</button></form><button class="entrance-edit" data-id="9" data-name="West entrance" data-node="1" data-active="false">Edit</button><script id="campus-entrance-nodes" type="application/json">[{"Id":1,"Latitude":32.06,"Longitude":36.15}]<\\/script>');
            window.entranceMap = originalMap('campus-map').setView([32.06,36.15],17); void 0;`);
        await script('campus-entrances.js');
        await evaluate('document.getElementById("campus-map").dispatchEvent(new CustomEvent("campus:map-ready",{detail:entranceMap})); entranceMap.eachLayer(layer => layer.fire("click")); void 0;');
        check(await evaluate('document.getElementById("entrance-node").value === "1"'), 'Admin selects entrance graph location on the map without typing coordinates');
        await evaluate('document.querySelector(".entrance-edit").click()');
        check(await evaluate('document.getElementById("entrance-id").value === "9" && document.getElementById("entrance-name").value === "West entrance" && !document.getElementById("entrance-active").checked'), 'Admin loads entrance for editing and activation');
        await evaluate('document.querySelector(".entrance-edit").removeAttribute("data-name"); document.querySelector(".entrance-edit").click()');
        check(await evaluate('document.getElementById("entrance-name").value === "" && document.getElementById("entrance-form").checkValidity()'), 'Unnamed entrance edit stays empty and can be submitted');
        await evaluate('document.getElementById("entrance-new").click()');
        check(await evaluate('document.getElementById("entrance-id").value === "0" && document.getElementById("entrance-name").value === ""'), 'Add entrance resets edit form');
        console.log(checks + ' isolated browser checks passed.');
        await call('Browser.close');
    } finally { socket?.close(); chrome.kill(); server.close(); }
})().catch(error => { console.error(error); process.exitCode = 1; });
