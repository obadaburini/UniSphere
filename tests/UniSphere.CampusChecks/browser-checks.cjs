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

        console.log("All " + checks + " browser checks passed.");
        await call("Browser.close");
    } finally { socket?.close(); chrome.kill(); }
})().catch(error => { console.error(error); process.exitCode = 1; });
