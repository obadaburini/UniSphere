// UI verification with the app listening locally: node tests/UniSphere.CampusChecks/browser-checks.cjs
// Uses Chrome DevTools and built-in Node APIs; no npm packages or database fixtures.
const { spawn } = require("node:child_process");
const fs = require("node:fs");
const path = require("node:path");
const os = require("node:os");
const root = path.resolve(__dirname, "../..");
const base = process.env.UNISPHERE_CHECK_URL || "http://127.0.0.1:5188";
const campusOnly = process.env.UNISPHERE_CAMPUS_ONLY === "1";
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

        const routes = ["/", "/Campus", "/Campus/FindRoom", "/Campus/Directory", "/Campus/Map", "/Campus/Reference", "/Account/Login", "/Account/Register"].filter(route => !campusOnly || route.startsWith('/Campus'));
        const campusHtml = await (await fetch(base + "/Campus")).text();
        const campusLinks = [...campusHtml.matchAll(/href="(\/Campus\/(?:Building|Floor|Location)\/\d+)"/g)].map(m => m[1]);
        for (const link of [...new Set(campusLinks)].slice(0, 3)) {
            routes.push(link);
            const html = await (await fetch(base + link)).text();
            routes.push(...[...html.matchAll(/href="(\/Campus\/(?:Building|Floor|Location)\/\d+)"/g)].map(m=>m[1]).slice(0,3));
        }
        const distinctRoutes = [...new Set(routes)];
        for (const width of [390, 768, 1024, 1440]) {
            await call("Emulation.setDeviceMetricsOverride", {width, height: 1000, deviceScaleFactor: 1, mobile: width < 500});
            for (const route of distinctRoutes) {
                await call("Page.navigate", {url:base + route}); await delay(650);
                check(await evaluate("document.documentElement.scrollWidth <= innerWidth && innerWidth <= "+width+" && document.querySelectorAll('h1').length === 1"), "Layout " + route + " at " + width);
                check(await evaluate("document.querySelector('.product-footer') !== null"), "Shared footer " + route);
                if (route === '/Campus/Map') {
                    check(await evaluate(`!document.querySelector('.leaflet-control-layers-base') && (() => { const map = document.getElementById('campus-finder-map').getBoundingClientRect(); const panel = document.querySelector('.campus-navigation-panel').getBoundingClientRect(); return ${width} <= 900 ? panel.top >= map.bottom - 1 && map.height >= 320 : panel.left >= map.right; })()`), 'Campus map and navigation panel remain unobstructed at ' + width);
                }
                if (route === "/") {
                    check(await evaluate("document.querySelectorAll('.landing-services .service-card').length === 2"), "Campus and Lost & Found services");
                    check(await evaluate("document.querySelector('a[href=\"/Trips\"]') === null"), "Transportation hidden on Home");
                    check(await evaluate("document.querySelector('.landing-copy a').href.includes('/Campus/FindRoom')"), "Home prioritizes Room Finder");
                    if (width < 1200) {
                        await evaluate("document.querySelector('.navbar-toggler').click()"); await delay(400);
                        check(await evaluate("document.querySelector('.navbar-collapse').classList.contains('show')"), "Mobile menu opens at " + width);
                        await evaluate("document.querySelector('.navbar-toggler').click()"); await delay(400);
                        check(await evaluate("!document.querySelector('.navbar-collapse').classList.contains('show')"), "Mobile menu closes at " + width);
                    }
                    check(await evaluate("!document.querySelector('.admin-nav-link') && !document.querySelector('.account-menu')"), "Anonymous navigation hides privileged controls");
                    const heights = await evaluate("[...document.querySelectorAll('.landing-services .service-card')].map(x=>Math.round(x.getBoundingClientRect().height))");
                    if (width >= 768) check(Math.max(...heights)-Math.min(...heights)<=1, "Service card heights match");
                }
                if (/\/Campus\/(Building|Floor|Location)\//.test(route)) {
                    check(await evaluate("document.querySelector('.page-back')?.getAttribute('href')?.startsWith('/Campus') && document.querySelector('[aria-current=page]') !== null"), "Explicit campus back link and breadcrumb");
                }
                if ((route === "/" || route === "/Campus") && (width === 390 || width === 1440)) {
                    const metrics = await call("Page.getLayoutMetrics");
                    const shot = await call("Page.captureScreenshot", {format:"png", captureBeyondViewport:true, clip:{x:0,y:0,width:width,height:metrics.cssContentSize.height,scale:1}});
                    fs.writeFileSync(path.join(directory,(route === "/" ? "home" : "campus") + "-" + width + ".png"),Buffer.from(shot.data,"base64"));
                }
            }
        }
        for (const route of ["/Buses", "/BusRoutes", "/Stations", "/Trips", "/Admin/Dashboard", "/Admin/Campus", "/Trips/MyTrips"]) {
            const response=await fetch(base+route,{redirect:"manual"});
            check(route.startsWith("/Admin") ? response.status===302 && response.headers.get("location").includes("/Account/Login") : response.status===404, "Feature gate / authentication: "+route);
        }

        const renders = path.join(os.tmpdir(), "unisphere-ui-render");
        if (fs.existsSync(renders)) {
            const files = fs.readFileSync(path.join(renders, "manifest.txt"), "utf8").trim().split(/\r?\n/).filter(f=>f.endsWith(".html") && (!campusOnly || f.includes('Campus')));
            await call("Page.navigate", {url:base}); await delay(500);
            const frameId = (await call("Page.getFrameTree")).frameTree.frame.id;
            for (const width of [390,768,1024,1440]) {
                await call("Emulation.setDeviceMetricsOverride",{width,height:1000,deviceScaleFactor:1,mobile:width<500});
                for (const file of files) {
                    await call("Page.setDocumentContent",{frameId,html:fs.readFileSync(path.join(renders,file),"utf8")}); await delay(150);
                    check(await evaluate("document.documentElement.scrollWidth <= innerWidth && innerWidth <= "+width+" && document.querySelectorAll('h1').length === 1"), "Role fixture layout: "+file+" at "+width);
                    if (/^(Student|Admin)-Campus-Map\.html$/.test(file) && (width === 390 || width === 1440)) {
                        const metrics = await call('Page.getLayoutMetrics');
                        const shot = await call('Page.captureScreenshot', {format:'png', captureBeyondViewport:true, clip:{x:0,y:0,width,height:metrics.cssContentSize.height,scale:1}});
                        fs.writeFileSync(path.join(directory,file.replace('.html','-')+width+'.png'),Buffer.from(shot.data,'base64'));
                    }
                    if (file.includes("Home-Index")) {
                        if(width<1200){await evaluate("document.querySelector('.navbar-toggler').click()");await delay(350);}
                        await evaluate("document.querySelector('.account-toggle').click()");await delay(100);
                        check(await evaluate("document.querySelector('.account-menu .dropdown-menu').classList.contains('show') && document.documentElement.scrollWidth <= innerWidth"), "Account dropdown opens without overflow: "+file+" at "+width);
                    }
                    if(file==="Admin-Trips-Details.html" && (width===390||width===1440)){
                        const metrics=await call("Page.getLayoutMetrics");
                        const shot=await call("Page.captureScreenshot",{format:"png",captureBeyondViewport:true,clip:{x:0,y:0,width,height:metrics.cssContentSize.height,scale:1}});
                        fs.writeFileSync(path.join(directory,"trip-admin-"+width+".png"),Buffer.from(shot.data,"base64"));
                    }
                }
            }
        }
        console.log("Screenshots: " + directory);
        console.log("All " + checks + " browser checks passed.");
        await call("Browser.close");
    } finally { socket?.close(); chrome.kill(); }
})().catch(error => { console.error(error); process.exitCode = 1; });
