// Run after --ui-transport or --transportation-migration to load isolated Razor fixtures.
// Uses Chrome DevTools and built-in Node APIs; no npm packages or database fixtures.
const { spawn } = require("node:child_process");
const fs = require("node:fs");
const path = require("node:path");
const os = require("node:os");
const root = path.resolve(__dirname, "../..");


const browser = process.env.CHROME_PATH || "C:/Program Files/Google/Chrome/Application/chrome.exe";
const delay = ms => new Promise(resolve => setTimeout(resolve, ms));
let checks = 0;
function check(condition, label) { if (!condition) throw new Error(label); console.log("PASS: " + label); checks++; }

(async () => {
    const directory = fs.mkdtempSync(path.join(os.tmpdir(), "unisphere-browser-checks-"));
    const chrome = spawn(browser, ["--headless", "--disable-gpu", "--no-first-run", "--remote-debugging-port=0", "--user-data-dir=" + directory, "about:blank"], { windowsHide: true, stdio: "ignore" });
    let socket, server;
    let stage = "launching Chrome";
    const watchdog = setTimeout(() => {
        console.error("Transportation browser check timed out while " + stage);
        socket?.close();
        chrome.kill();
        server?.close();
        process.exitCode = 1;
    }, 90000);
    try {
        const portFile = path.join(directory, "DevToolsActivePort");
        for (let i = 0; i < 100 && !fs.existsSync(portFile); i++) await delay(100);
        const port = fs.readFileSync(portFile, "utf8").split("\n")[0];
        const tabs = await (await fetch("http://127.0.0.1:" + port + "/json")).json();
        socket = new WebSocket(tabs.find(tab => tab.type === "page").webSocketDebuggerUrl);
        await new Promise((resolve, reject) => { socket.onopen = resolve; socket.onerror = reject; });
        let id = 0;
        const requests = new Map();
        socket.onmessage = event => {
            const data = JSON.parse(event.data);
            if (requests.has(data.id)) { const handler = requests.get(data.id); requests.delete(data.id); data.error ? handler.reject(data.error) : handler.resolve(data.result); }
        };
        const call = (method, params = {}) => new Promise((resolve, reject) => { const requestId = ++id; requests.set(requestId, { resolve, reject }); socket.send(JSON.stringify({ id: requestId, method, params })); });
        const evaluate = async expression => {
            const response = await call("Runtime.evaluate", { expression, returnByValue: true, awaitPromise: true });
            if (response.exceptionDetails) throw new Error(response.exceptionDetails.text + ": " + response.exceptionDetails.exception?.description);
            return response.result.value;
        };
        const publicRoot = path.resolve(root,"UniSphere/wwwroot");
        let local;
        server = require("node:http").createServer((req,res)=>{
            const url = new URL(req.url,"http://localhost").pathname;
            const page = /^\/(ar|en)-(Student|Guest)-(Home|Transportation)-Index\.html$/.test(url) ||
                /^\/(ar|en)-TransportationAdmin-AdminTransportation-(Index|EditRoute|fleet|stops|trips)\.html$/.test(url);
            const file = page ? path.join(os.tmpdir(),"unisphere-ui-render",url.slice(1)) : path.resolve(publicRoot,"."+url);
            if ((!page && !file.startsWith(publicRoot+path.sep)) || !fs.existsSync(file) || !fs.statSync(file).isFile()) {
                res.writeHead(404).end(); return;
            }
            const mime = {".html":"text/html; charset=utf-8",".js":"text/javascript",".css":"text/css",".json":"application/json"};
            res.setHeader("Content-Type",mime[path.extname(file)] || "application/octet-stream");
            if (page) {
                res.end(fs.readFileSync(file,"utf8").replaceAll("http://127.0.0.1:5188/",local+"/"));
                return;
            }
            fs.createReadStream(file).pipe(res);
        });
        await new Promise(resolve=>server.listen(0,"127.0.0.1",resolve));
        local="http://127.0.0.1:"+server.address().port;

        async function open(page, lang, width, theme) {
            stage = "loading " + page + " in " + lang;
            const url = local + "/" + lang + "-" + page + ".html";
            await call("Emulation.setDeviceMetricsOverride", { width, height: 850, deviceScaleFactor: 1, mobile: width < 768 });
            await call("Page.navigate", { url });
            for (let i = 0; i < 100; i++) {
                if (await evaluate("location.origin + location.pathname === " + JSON.stringify(url) + " && document.readyState === 'complete'")) {
                    await evaluate("document.documentElement.dataset.theme = " + JSON.stringify(theme));
                    await delay(400);
                    return;
                }
                await delay(100);
            }
            throw new Error("Page never became ready: " + page);
        }
        async function screenshot(name) {
            if (!process.env.TRANSPORT_SCREENSHOTS) return;
            const shot = await call("Page.captureScreenshot", { format: "png" });
            fs.writeFileSync(path.join(process.env.TRANSPORT_SCREENSHOTS, name + ".png"), Buffer.from(shot.data, "base64"));
        }

        for (const [lang, width, theme] of [["ar", 375, "dark"], ["en", 1440, "light"], ["en", 390, "dark"], ["ar", 1280, "light"]]) {
            await open("Student-Transportation-Index", lang, width, theme);
            check(await evaluate("document.documentElement.dir === " + JSON.stringify(lang === "ar" ? "rtl" : "ltr") +
                " && document.documentElement.dataset.theme === " + JSON.stringify(theme) +
                " && document.documentElement.scrollWidth <= document.documentElement.clientWidth"), "Student direction, theme and width " + lang + "/" + width);
            check(await evaluate("(function(){ const get=id=>document.getElementById(id); get('bus-route-toggle').click(); " +
                "const input=get('area-search'); input.value='missing area'; input.dispatchEvent(new Event('input')); " +
                "return document.activeElement===input && !get('bus-empty').hidden; })()"), "Empty search is announced");
            check(await evaluate("(function(){ const input=document.getElementById('area-search'); input.value='sahab'; " +
                "input.dispatchEvent(new Event('input')); const buttons=document.querySelectorAll('#bus-route-options button'); " +
                "if(buttons.length!==1)return false; buttons[0].click(); return document.getElementById('bus-picker').hidden " +
                "&& document.getElementById('bus-schedule').textContent.includes('07:10') " +
                "&& document.querySelectorAll('#bus-stops li').length===3; })()"), "Search selects and renders route, schedule and stops");
            check(await evaluate("Boolean(window.L && document.querySelector('#bus-map .leaflet-map-pane') " +
                "&& document.querySelector('#bus-map .transport-map-bus') && document.querySelector('#bus-map .leaflet-control-attribution').textContent.includes('OpenStreetMap'))"), "Leaflet renders the manual bus marker and attribution");
            await delay(550);
            check(await evaluate(`(() => {
                const bounds = document.getElementById('bus-map').getBoundingClientRect();
                return [...document.querySelectorAll('#bus-map .leaflet-marker-icon')].every(marker => {
                    const rect = marker.getBoundingClientRect();
                    return rect.left >= bounds.left && rect.right <= bounds.right && rect.top >= bounds.top && rect.bottom <= bounds.bottom;
                });
            })()`), "Full route includes every marker");
            check(await evaluate(`(() => {
                const bus = document.querySelector('.transport-map-bus').getBoundingClientRect();
                const stop = document.querySelector('.bus-pin').getBoundingClientRect();
                return bus.bottom <= stop.top || stop.bottom <= bus.top || bus.right <= stop.left || stop.right <= bus.left;
            })()`), "Demo bus leaves first station visible");
            check(await evaluate(`(() => {
                const get = id => document.getElementById(id);
                get('report-bus').click();
                const valid = get('bus-issue').open && get('issue-context').textContent.includes('07:10')
                    && get('issue-form').action.includes('/Transportation/ReportIssue')
                    && !!get('issue-form').querySelector('[name=__RequestVerificationToken]');
                get('issue-cancel').click();
                return valid && !get('bus-issue').open;
            })()`), "Bus report targets transportation with selected trip and antiforgery token");
            check(await evaluate("!document.getElementById('demo-start') && !!document.getElementById('closest-bus') && !!document.getElementById('location-date').textContent"), "Static demo location and update label");
            await screenshot("student-" + lang + "-" + width + "-" + theme);
            check(await evaluate(`(() => {
                const get = id => document.getElementById(id);
                const first = get('bus-stops').firstChild.textContent;
                if (document.querySelectorAll('.bus-pin').length !== 3 || !get('bus-map').querySelector('path.leaflet-interactive')) return false;
                const fit = L.Map.prototype.fitBounds;
                let count = 0;
                L.Map.prototype.fitBounds = function(...args) { count++; return fit.apply(this, args); };
                get('bus-direction').lastElementChild.click();
                const empty = !get('bus-schedule').querySelector('bdi') && get('bus-schedule').textContent.trim()
                    && !get('bus-map').querySelector('.transport-map-bus') && get('bus-stops').lastChild.textContent === first.replace('07:10','');
                get('bus-direction').firstElementChild.click();
                get('bus-stops').firstChild.querySelector('button').click();
                const selected = get('bus-map').querySelector('.bus-pin.selected') && count === 0;
                get('bus-center').click();
                return !!empty && !!selected && count === 1 && get('bus-schedule').textContent.includes('07:10');
            })()`), "Numbered markers, stop focus, return empty state, explicit refit only");
            check(await evaluate(`(() => {
                const button = document.getElementById('bus-nearest');
                const feedback = document.getElementById('nearest-result');
                Object.defineProperty(navigator, 'geolocation', {value: { getCurrentPosition: (_, reject) => reject({code:1}) }});
                button.click();
                const denied = feedback.textContent;
                navigator.geolocation.getCurrentPosition = ok => ok({coords:{latitude:31.871, longitude:36.005}});
                button.click();
                return !!denied && denied !== feedback.textContent && !!document.querySelector('#bus-stops [aria-current]');
            })()`), "Denied permission and nearest stop selection");
        }

        const selectedUrl = await evaluate("location.href");
        await call("Page.reload");
        await delay(900);
        check(await evaluate("location.href === " + JSON.stringify(selectedUrl) + " && document.querySelector('#bus-schedule')?.textContent.includes('07:10')"), "Selection survives refresh");

        async function verifyNearestStop(lang) {
            await open("Student-Transportation-Index", lang, 390, lang === "ar" ? "dark" : "light");
            const result = await evaluate(`(async () => {
                const lang = ${JSON.stringify(lang)};
                const get = id => document.getElementById(id);
                const data = JSON.parse(get('bus-data').textContent);
                const buttonLabel = get('closest-bus').textContent.trim();
                const expectedLabel = lang === 'ar' ? 'أقرب نقطة تجمع' : 'Nearest Meeting Point';
                const label = buttonLabel === expectedLabel;
                const target = data.routes.find(item => item.eligible && item.points.some(point => point.kind === 'stop'));
                const other = data.routes.find(item => item.eligible && item.id !== target?.id &&
                    item.points.some(point => point.kind === 'stop'));
                if (!target || !other || !Number.isFinite(data.gate.lat) || !Number.isFinite(data.gate.lng)) return null;
                const targetStop = target.points.find(point => point.kind === 'stop');
                const otherStop = other.points.find(point => point.kind === 'stop');
                const stopRecord = point => ({stopId:point.id,routeId:point.routeId,lat:point.lat,lng:point.lng,ar:point.ar,en:point.en});
                const buses = [
                    {busId:120,routeId:target.id,bus:'TEST-12'},
                    {busId:150,routeId:target.id,bus:'TEST-15'},
                    {busId:990,routeId:other.id,bus:'TEST-99'}
                ];
                window.fetch = async () => ({ok:true,json:async()=>({stops:[
                    {...stopRecord(targetStop),routeId:target.id},
                    {...stopRecord(otherStop),routeId:other.id}
                ],buses})});
                Object.defineProperty(navigator,'geolocation',{configurable:true,value:{
                    getCurrentPosition:success=>success({coords:{latitude:targetStop.lat,longitude:targetStop.lng}})
                }});
                get('closest-bus').click();
                await new Promise(resolve=>setTimeout(resolve,80));
                const ordinaryText = get('closest-result').textContent;
                const ordinary = ordinaryText.includes(target.name) &&
                    ordinaryText.includes(targetStop[lang === 'ar' ? 'ar' : 'en']) &&
                    ordinaryText.includes(lang === 'ar' ? 'أقرب نقطة تجمع:' : 'Nearest Meeting Point:') &&
                    ordinaryText.includes('≈') &&
                    get('closest-result').textContent.includes('TEST-12') &&
                    get('closest-result').textContent.includes('TEST-15') &&
                    !get('closest-result').textContent.includes('TEST-99') &&
                    get('bus-route-toggle').textContent.includes(target.name) &&
                    !!get('bus-map').querySelector('.transport-map-icon.nearest-stop') &&
                    !get('bus-map').querySelector('.transport-map-bus');

                window.fetch = async () => ({ok:true,json:async()=>({stops:[
                    {...stopRecord(otherStop),routeId:other.id}
                ],buses})});
                Object.defineProperty(navigator,'geolocation',{configurable:true,value:{
                    getCurrentPosition:success=>success({coords:{latitude:data.gate.lat,longitude:data.gate.lng}})
                }});
                get('closest-bus').click();
                await new Promise(resolve=>setTimeout(resolve,80));
                const universityText = get('closest-result').textContent;
                const university = universityText.includes(data.gate[lang === 'ar' ? 'ar' : 'en']) &&
                    universityText.includes(lang === 'ar' ? 'الوجهة المشتركة لجميع المسارات' : 'Shared destination across routes') &&
                    universityText.includes('≈') &&
                    get('closest-result').textContent.includes('TEST-12') &&
                    get('closest-result').textContent.includes('TEST-15') &&
                    get('closest-result').textContent.includes('TEST-99') &&
                    get('closest-result').textContent.includes(target.name) &&
                    get('closest-result').textContent.includes(other.name) &&
                    !!get('bus-map').querySelector('.transport-map-icon.nearest-stop') &&
                    !get('bus-map').querySelector('.transport-map-bus');

                window.fetch = async () => ({ok:true,json:async()=>({stops:[
                    {...stopRecord(targetStop),routeId:target.id}
                ],buses:[]})});
                Object.defineProperty(navigator,'geolocation',{configurable:true,value:{
                    getCurrentPosition:success=>success({coords:{latitude:targetStop.lat,longitude:targetStop.lng}})
                }});
                get('closest-bus').click();
                await new Promise(resolve=>setTimeout(resolve,80));
                const noBuses = get('closest-result').textContent.includes(
                    lang === 'ar' ? 'لا توجد حافلات متاحة' : 'No buses are currently available');

                Object.defineProperty(navigator,'geolocation',{configurable:true,value:{
                    getCurrentPosition:(_,failure)=>failure({code:1})
                }});
                get('closest-bus').click();
                const denied = get('closest-result').textContent.includes(
                    lang === 'ar' ? 'لم تسمح بالوصول لموقعك' : 'Location permission denied');
                return {label,ordinary,university,noBuses,denied};
            })()`);
            check(!!result?.label, "Nearest meeting point button label is localized (" + lang + ")");
            check(!!result?.ordinary, "Nearest ordinary stop returns only its route buses and highlights the stop (" + lang + ")");
            check(!!result?.university, "University gate returns buses across eligible routes (" + lang + ")");
            check(!!result?.noBuses, "Nearest route with no buses shows an empty state (" + lang + ")");
            check(!!result?.denied, "Nearest meeting point preserves geolocation-denied feedback (" + lang + ")");
        }
        await verifyNearestStop("ar");
        await verifyNearestStop("en");

        await open("Guest-Transportation-Index", "ar", 390, "dark");
        check(await evaluate(`(() => {
            const get = id => document.getElementById(id);
            get('bus-favorite').click();
            const login = get('bus-login');
            if (!login.open || !login.querySelector('a[href*="Login"]')) return false;
            login.close();
            get('report-bus').click();
            return login.open && !get('bus-issue').open;
        })()`), "Guest favorite and report prompt for login");
        await open("Student-Home-Index", "ar", 375, "light");
        check(await evaluate("!!document.querySelector('.home-service-transport') && !!document.querySelector('.mobile-service-nav a[href=\"/Transportation\"]')"), "Home keeps the mobile navigation entry");

        await open("TransportationAdmin-AdminTransportation-Index", "en", 1280, "light");
        check(await evaluate("document.querySelectorAll('.transport-tabs a').length===5 && !document.getElementById('routes').hidden " +
            "&& !document.getElementById('fleet') && document.getElementById('route-preview-map').classList.contains('leaflet-container')"), "Route preview and five admin tabs");
        await screenshot("admin-routes-en");
        await open("TransportationAdmin-AdminTransportation-stops", "ar", 1280, "light");
        check(await evaluate(`(() => {
            const get = id => document.getElementById(id);
            const map = get('route-preview-map'), rect = map.getBoundingClientRect(), fields = get('ta-stop').elements;
            const click = () => map.dispatchEvent(new MouseEvent('click',{bubbles:true,clientX:rect.left+120,clientY:rect.top+145}));
            click();
            if (fields.Latitude.value || !get('ta-stop').hidden) return false;
            get('ta-new').click(); click();
            return !!fields.Latitude.value && fields.Longitude.type === 'hidden' && !!map.querySelector('.ta-pending') && !get('ta-save').disabled;
        })()`), "Explicit placement mode with pending pin");
        const pin = await evaluate(`(() => {
            const rect = document.querySelector('.ta-pending').getBoundingClientRect();
            return {x:rect.left+15, y:rect.top+15, lat:document.getElementById('ta-stop').elements.Latitude.value};
        })()`);
        const mouse = (type, offset, buttons) => call("Input.dispatchMouseEvent",
            {type, x:pin.x+offset, y:pin.y+offset, button:"left", buttons, clickCount:1});
        await mouse("mousePressed",0,1);
        await mouse("mouseMoved",12,1);
        await mouse("mouseMoved",48,1);
        await delay(120);
        await mouse("mouseReleased",48,0);
        check(await evaluate("document.getElementById('ta-stop').elements.Latitude.value") !== pin.lat, "Drag marker updates hidden latitude");
        await screenshot("admin-dashboard-ar");
        check(await evaluate("document.getElementById('ta-cancel').click(); !document.querySelector('.ta-pending')"), "Cancel removes draft");
        check(await evaluate(`(() => {
            const pane = document.querySelector('#route-preview-map .leaflet-map-pane');
            const before = pane.style.transform;
            document.querySelector('#ta-list .bi-arrow-down').click();
            return document.querySelector('#ta-list input').value === '12' && pane.style.transform === before && !document.getElementById('ta-order-save').disabled;
        })()`), "Reorder leaves camera unchanged");
        await open("TransportationAdmin-AdminTransportation-stops", "en", 375, "dark");
        check(await evaluate("document.documentElement.scrollWidth <= document.documentElement.clientWidth"), "Mobile dashboard width");
        await screenshot("admin-mobile-en");
        await open("TransportationAdmin-AdminTransportation-EditRoute", "ar", 390, "dark");
        check(await evaluate("(function(){const get=id=>document.getElementById(id); " +
            "const map=get('route-pickup-map'); map.dispatchEvent(new MouseEvent('click',{bubbles:true,clientX:100,clientY:120})); " +
            "return !get('pickup-latitude').value && get('pickup-save').disabled;})()"), "Browsing does not place a stop");
        check(await evaluate("(function(){const get=id=>document.getElementById(id); get('pickup-new').click(); " +
            "const map=get('route-pickup-map'), rect=map.getBoundingClientRect(); " +
            "map.dispatchEvent(new MouseEvent('click',{bubbles:true,clientX:rect.left+120,clientY:rect.top+110})); " +
            "return Number.isFinite(Number(get('pickup-latitude').value)) && get('pickup-latitude').value!=='' " +
            "&& get('pickup-longitude').type==='hidden' && !get('pickup-save').disabled;})()"), "Active stop placement captures hidden coordinates");
        check(await evaluate("(function(){document.querySelector('[data-edit-stop=\"11\"]').click(); return " +
            "document.getElementById('pickup-sequence').value==='1' && document.getElementById('pickup-arabic').value.length>0;})()"), "Saved stop loads for editing and reordering");
        await screenshot("admin-stop-ar");

        await open("TransportationAdmin-AdminTransportation-fleet", "en", 1200, "light");
        check(await evaluate("(function(){const selector=document.getElementById('fleet-select'); selector.value='1'; selector.dispatchEvent(new Event('change')); " +
            "const form=document.querySelector('[data-fleet-form=\"1\"]'); const field=form.elements.DemoLatitude; " +
            "if(Number(field.value)!==31.875)return false; form.querySelector('[data-place-bus]').click(); " +
            "document.getElementById('fleet-center').click(); return !!document.querySelector('#fleet-map .transport-map-bus') " +
            "&& Number.isFinite(Number(field.value)) && field.value!=='';})()"), "Saved bus position loads and can be manually set");
        await open("TransportationAdmin-AdminTransportation-trips", "ar", 390, "light");
        check(await evaluate("!document.getElementById('trips').hidden && document.getElementById('trips').querySelectorAll('input[type=time]').length>=2 " +
            "&& document.getElementById('schedule-route-edit').getAttribute('href').endsWith('#route-schedule')"), "Trip time fields and operating-days link");
        console.log("All " + checks + " transportation browser checks passed.");
    } finally {
        clearTimeout(watchdog);
        socket?.close();
        chrome.kill();
        server?.close();
    }
})().catch(error => { console.error(error); process.exitCode = 1; });
