// Run with the app listening locally: node tests/UniSphere.CampusChecks/browser-checks.cjs
// Uses Chrome DevTools and built-in Node APIs; no npm packages or database fixtures.
const { spawn } = require("node:child_process");
const fs = require("node:fs");
const path = require("node:path");
const os = require("node:os");
const root = path.resolve(__dirname, "../..");
const base = process.env.UNISPHERE_CHECK_URL || "http://127.0.0.1:5188";
const browser = process.env.CHROME_PATH || "C:/Program Files/Google/Chrome/Application/chrome.exe";
const delay = ms => new Promise(resolve => setTimeout(resolve, ms));
let checks = 0;
function check(condition, label) { if (!condition) throw new Error(label); console.log("PASS: " + label); checks++; }

(async () => {
    const directory = fs.mkdtempSync(path.join(os.tmpdir(), "unisphere-browser-checks-"));
    const chrome = spawn(browser, ["--headless", "--disable-gpu", "--no-first-run", "--remote-debugging-port=0", "--user-data-dir=" + directory, "about:blank"], { windowsHide: true, stdio: "ignore" });
    let socket;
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
        const script = name => evaluate(fs.readFileSync(path.join(root, "UniSphere/wwwroot/js", name), "utf8"));
        const body = html => evaluate("document.body.innerHTML = " + JSON.stringify(html));
        for (const width of [390, 1440]) {
            await call("Emulation.setDeviceMetricsOverride", { width, height: 1000, deviceScaleFactor: 1, mobile: width < 500 });
            for (const route of ["/", "/Campus", "/Account/Login", "/Account/Register"]) {
                await call("Page.navigate", { url: base + route });
                await delay(900);
                check(await evaluate("document.documentElement.scrollWidth <= innerWidth && document.querySelectorAll('h1').length === 1"), "Responsive page: " + route + " at " + width);
                check(!await evaluate("document.body.textContent.includes('page@if')"), "No raw Razor text: " + route);
            }
        }
        await require('./outdoor-browser-checks.cjs')({call,evaluate,check,delay,base});
        await call("Page.navigate", { url: base + "/Campus/Map" }); await delay(1500);
        check(await evaluate("typeof L !== 'undefined'"), "Leaflet loads on the real Campus page");

        // DOM fixtures exercise the real client scripts, without writing sample map data to the user's database.
        await body('<button id="campus-locate" hidden>Use My Location</button><button id="campus-map-reset" hidden>Show Buildings</button><div id="campus-map" style="height:300px"></div><p id="campus-map-status"></p><script id="campus-map-data" type="application/json">[{"Name":"IT","Code":"IT","Description":"Test","Latitude":32,"Longitude":36,"buildingUrl":"/Campus/Building/1","roomsUrl":"/Campus?buildingId=1"}]</script>');
        await evaluate("window.locationCalls=0;Object.defineProperty(navigator,'geolocation',{configurable:true,value:{getCurrentPosition(success,error){window.locationCalls++;error({code:1});}}})");
        await script("campus-map.js");
        check(await evaluate("document.querySelectorAll('.leaflet-marker-icon').length === 1"), "One building marker renders");
        check(await evaluate("window.locationCalls === 0"), "Geolocation is never requested before a click");
        await evaluate("document.getElementById('campus-locate').click()");
        check(await evaluate("window.locationCalls === 1 && document.getElementById('campus-map-status').textContent.includes('denied') && !document.getElementById('campus-locate').disabled"), "Location permission denial is handled cleanly");

        const image = 'data:image/svg+xml,' + encodeURIComponent('<svg xmlns="http://www.w3.org/2000/svg" width="800" height="400"><rect width="800" height="400" fill="#e8edf1"/></svg>');
        await body('<div class="point-selector-stage" tabindex="0" style="width:600px;position:relative"><img style="width:100%;display:block" src="' + image + '"><span class="point-selector-marker" hidden></span></div><input id="X"><input id="Y"><p id="point-selector-status"></p>');
        await delay(100); await script("campus-point-selector.js");
        await evaluate("{const img=document.querySelector('.point-selector-stage img'),r=img.getBoundingClientRect();img.dispatchEvent(new MouseEvent('click',{bubbles:true,clientX:r.left+r.width*.5,clientY:r.top+r.height*.25}));}");
        check(await evaluate("document.getElementById('X').value === '0.5000' && document.getElementById('Y').value === '0.2500'"), "Point click produces normalized 50% / 25% coordinates");
        await evaluate("document.querySelector('.point-selector-stage').style.width='300px';{const img=document.querySelector('.point-selector-stage img'),r=img.getBoundingClientRect();img.dispatchEvent(new MouseEvent('click',{bubbles:true,clientX:r.left+r.width*.75,clientY:r.top+r.height*.5}));}");
        check(await evaluate("document.getElementById('X').value === '0.7500' && document.getElementById('Y').value === '0.5000'"), "Point selector remains accurate after resizing");
        await evaluate("document.querySelector('.point-selector-stage').dispatchEvent(new KeyboardEvent('keydown',{key:'ArrowRight',bubbles:true}))");
        check(await evaluate("document.getElementById('X').value === '0.7600'"), "Point selector supports keyboard positioning");

        const nodes = [{ Id: 1, Name: "Entrance", Label: "Entrance", X: .1, Y: .5, NodeType: 0 }, { Id: 2, Name: "Hallway", Label: "Hallway", X: .5, Y: .5, NodeType: 1 }, { Id: 3, Name: "C203", Label: "C203 - Lab", X: .9, Y: .5, NodeType: 3 }];
        await body('<form class="floor-route-form" action="/Campus/RoutePreview" data-viewer-id="floor-viewer-1"><input name="FloorId" value="1"><select name="StartNodeId"><option value="1">Entrance</option></select><select name="DestinationNodeId"><option value="3">C203</option></select><input type="checkbox" name="Accessible" value="true"><button type="submit">Find Route</button><p class="route-status"></p><ol class="route-steps" hidden></ol></form><section class="floor-viewer" id="floor-viewer-1" data-selected-node="3"><div class="floor-plan-stage"><img class="floor-plan-image" style="width:600px" src="' + image + '"><svg class="floor-route-layer"><polyline class="floor-route-line"></polyline></svg><div class="floor-node-layer"></div></div><p class="floor-image-status"></p><p class="floor-selected-info"></p><script class="floor-node-data" type="application/json">' + JSON.stringify(nodes) + '</script></section>');
        await delay(100);
        await evaluate("window.fetch = async (url, options) => ({ok:true,headers:{get:()=> 'application/json'},json:async()=> options.body.has('Accessible') ? {success:false,message:'No accessible route is currently available between these locations.',nodes:[]} : {success:true,message:'Route found.',nodes:[{id:1,name:'Entrance',x:.1,y:.5},{id:2,name:'Hallway',x:.5,y:.5},{id:3,name:'C203',x:.9,y:.5}]}})");
        await script("floor-plan.js");
        check(await evaluate("document.querySelectorAll('.floor-node').length === 3 && document.querySelector('[data-node-id=\"3\"]').classList.contains('selected')"), "Floor nodes render and the chosen room is highlighted");
        await evaluate("document.querySelector('.floor-route-form').requestSubmit()"); await delay(100);
        check(await evaluate("document.querySelector('.floor-route-line').getAttribute('points') === '100,500 500,500 900,500' && document.querySelectorAll('.route-start').length === 1 && document.querySelectorAll('.route-destination').length === 1"), "Server-returned route draws ordered segments and endpoint highlights");
        await evaluate("document.querySelector('[name=Accessible]').checked=true;document.querySelector('.floor-route-form').requestSubmit()"); await delay(100);
        check(await evaluate("document.querySelector('.route-status').textContent.includes('No accessible route') && document.querySelector('.floor-route-line').getAttribute('points') === ''"), "Unavailable accessible route clears the old preview");
        console.log("All " + checks + " browser checks passed.");
        await call("Browser.close");
    } finally { socket?.close(); chrome.kill(); }
})().catch(error => { console.error(error); process.exitCode = 1; });
