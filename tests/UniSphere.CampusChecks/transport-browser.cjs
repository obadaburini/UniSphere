// Run after --transportation-migration to load isolated Razor fixtures.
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
        const publicRoot = path.resolve(root,"UniSphere/wwwroot");
        let local;
        const server = require("node:http").createServer((req,res)=>{
            const url = new URL(req.url,"http://localhost").pathname;
            const page = /^\/(ar|en)-Student-(Home|Transportation)-Index\.html$/.test(url) ||
                /^\/(ar|en)-TransportationAdmin-AdminTransportation-(Index|EditRoute)\.html$/.test(url);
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
        server.unref();
        local="http://127.0.0.1:"+server.address().port;
        for (const [lang,width,theme] of [["ar",375,"dark"],["en",1440,"light"],["en",360,"light"],["ar",1280,"dark"],["en",1200,"dark"],["ar",1200,"light"]]){
            await call("Emulation.setDeviceMetricsOverride",{width,height:850,deviceScaleFactor:1,mobile:width<768});
            for (const page of ["Home","Transportation"]){
                const url=local+"/"+lang+"-Student-"+page+"-Index.html";
                await call("Page.navigate",{url});
                for(let i=0;i<100;i++){
                    await delay(150);
                    if(await evaluate('location.href==='+JSON.stringify(url)+' && document.readyState!=="loading" && '+(page==="Home"?'!!document.querySelector(".home-service-transport")':'document.querySelector("#bus-source")?.textContent.includes("OSRM")'))) break;
                }
                await evaluate('document.documentElement.dataset.theme="'+theme+'"');
                const layout=await evaluate(`(() => {
                    const nav=document.querySelector(innerWidth<768?".mobile-service-nav a[href='/Transportation']":".primary-nav a[href='/Transportation']");
                    const card=document.querySelector(".home-service-transport a[href='/Transportation']");
                    return [document.documentElement.dir,document.documentElement.scrollWidth,document.documentElement.clientWidth,nav?.offsetWidth,nav?.innerText,card?.offsetWidth,document.querySelector("#bus-source")?.textContent];
                })()`);
                console.log(page,width,layout);
                check(layout[1]===layout[2],"no horizontal overflow"); check(layout[0]===(lang==="ar"?"rtl":"ltr") && layout[3]>0 && layout[4].trim().replace(/\s+/g," ")===(lang==="ar"?"خدمة الباصات":"Transportation"),"localized navigation");
                if(page==="Home"){check(layout[5]>0,"visible service link");continue;}
                const result=await evaluate(`(() => {
                    const rows=[...document.querySelectorAll(".bus-row")], dir=document.querySelector("#bus-direction");
                    const map=document.querySelector("#bus-map");
                    if(!map.querySelector("img[src*=arcgisonline]"))return "satellite";
                    if(!document.querySelector(".primary-nav .active[href='/Transportation']"))return "active tab";
                    if(rows.length!==8) return "route count "+rows.length;
                    for(const value of ["ToUniversity","FromUniversity"]){
                        dir.value=value;dir.dispatchEvent(new Event("change"));
                        for(const row of rows){
                            row.click();
                            const time=row.querySelector("[data-return]");
                            if(time.textContent!==(value==="ToUniversity"?time.dataset.outbound:time.dataset.return))return "schedule";
                            const markers=[...map.querySelectorAll(".leaflet-marker-icon")];
                            const lines=map.querySelectorAll(".leaflet-overlay-pane path");
                            if(markers.length!==3 || lines.length!==1 || lines[0].getAttribute("stroke")!=="#087bff" || lines[0].hasAttribute("stroke-dasharray")) return "layers";
                            const bounds=map.getBoundingClientRect();
                            for(const m of markers){
                                const r=m.getBoundingClientRect();
                                if(r.left<bounds.left-1||r.right>bounds.right+1||r.top<bounds.top-1||r.bottom>bounds.bottom+1)return "bounds "+JSON.stringify([r,bounds]);
                            }
                            if(!document.querySelector("#bus-distance").innerText.match(/[0-9]+[.][0-9]/))return "distance";
                            if(!markers[value==="ToUniversity"?2:0].querySelector(".bi-mortarboard")) return "order";
                        }
                    }
                    const search=document.querySelector("#area-search");
                    for(const query of ["سحاب","SAHAB","missing",""]){
                        search.value=query;search.dispatchEvent(new Event("input"));
                        if(rows.filter(r=>!r.hidden).length!==(query==="missing"?0:query?1:8))return "filter";
                    }
                    const original=rows[0].dataset.nodes;
                    const edited=JSON.parse(original);
                    edited[0].lat+=0.01;
                    rows[0].dataset.nodes=JSON.stringify(edited);
                    rows[0].click();
                    if(!map.querySelector(".leaflet-overlay-pane path[stroke-dasharray]") ||
                        !/تقريبي|Approximate/.test(document.querySelector("#bus-source").textContent)) return "approximation";
                    rows[0].dataset.nodes=original;
                    rows[0].click();
                    map.querySelector(".leaflet-marker-icon").click();
                    if(!map.querySelector(".leaflet-popup [lang=ar]")||!map.querySelector(".leaflet-popup [lang=en]"))return "popup";
                    map.querySelectorAll(".leaflet-control-layers-selector")[1].click();
                    document.querySelector("#bus-full").click();
                    document.querySelector("#bus-center").click();
                    return document.querySelector("#bus-shell").classList.contains("bus-expanded")?"ok":"fullscreen";
                })()`);
                check(result==="ok","16 route selections, markers, fit, distance, search, popup and fullscreen: "+result);
                const playback = await evaluate(`(async () => {
                    const get = id => document.getElementById(id);
                    const wait = ms => new Promise(resolve => setTimeout(resolve, ms));
                    const rows = [...document.querySelectorAll(".bus-row")];
                    const bus = () => document.querySelector(".demo-bus");
                    get("bus-full").click();
                    get("bus-next").click();
                    if (!get("bus-next").textContent.includes(document.querySelector(".bus-row[aria-pressed=true] strong").textContent)) return "next";
                    rows[0].click();
                    get("bus-favorite").click();
                    if (!rows[0].classList.contains("is-favorite")) return "favorite";
                    get("bus-favorite").click();
                    get("bus-show").click();
                    get("demo-start").click();
                    const origin = bus().style.transform;
                    // At low zoom, multiple simulated seconds may round to one map pixel.
                    for (let i = 0; i < 50 && (get("demo-progress").value < .02 || origin === bus().style.transform); i++)
                        await wait(100);
                    get("demo-pause").click();
                    const paused = get("demo-progress").value;
                    if (!(paused > 0) || origin === bus().style.transform || get("demo-update").textContent === "—") return "movement " + JSON.stringify([paused,origin,bus().style.transform,get("demo-update").textContent]);
                    if (!get("demo-eta").textContent.startsWith(rows[0].querySelectorAll("[data-return]")[1].textContent)) return "eta";
                    await wait(120);
                    if (paused !== get("demo-progress").value) return "pause";
                    get("demo-start").click();
                    for(let i=0;i<20 && paused >= get("demo-progress").value;i++) await wait(100);
                    if (paused >= get("demo-progress").value) return "resume";
                    get("demo-reset").click();
                    if (bus() || get("demo-progress").value) return "reset";
                    get("demo-start").click();
                    rows[1].click();
                    if (bus() || get("demo-progress").value) return "switch";
                    get("demo-start").click();
                    get("bus-direction").value = "ToUniversity";
                    get("bus-direction").dispatchEvent(new Event("change"));
                    if (bus()) return "direction";
                    get("demo-start").click();
                    window.dispatchEvent(new Event("pagehide"));
                    if (bus()) return "pagehide";
                    // Accelerate a fixture only, to exercise the final animation frame.
                    rows[0].dataset.minutes = "1";
                    rows[0].click();
                    get("demo-start").click();
                    for (let i=0; i<40 && get("demo-progress").value < 1; i++) await wait(100);
                    const target = document.querySelector(".bus-gate").getBoundingClientRect();
                    const actual = bus().getBoundingClientRect();
                    const delta = Math.hypot(target.x + target.width/2 - actual.x - actual.width/2,
                        target.y + target.height/2 - actual.y - actual.height/2);
                    return get("demo-progress").value===1 && delta < 2 && get("demo-pause").disabled ? "ok" : "arrival " + delta;
                })()`);
                check(playback === "ok", "next trip, favorite, animation, ETA, pause, resume, reset and cleanup: " + playback);
                check(await evaluate('!!document.querySelector("#bus-map img[src*=openstreetmap]")'),"street layer");
            }
        }
        for (const [lang,width,theme] of [["ar",390,"dark"],["ar",768,"light"],["ar",1440,"dark"],
            ["en",390,"light"],["en",768,"dark"],["en",1440,"light"]]) {
            await call("Emulation.setDeviceMetricsOverride",{width,height:850,deviceScaleFactor:1,mobile:width<768});
            for (const page of ["Index","EditRoute"]) {
                const url=local+"/"+lang+"-TransportationAdmin-AdminTransportation-"+page+".html";
                const mapSelector=page==="Index"?"#route-create-map":"#route-pickup-map";
                await call("Page.navigate",{url});
                for(let i=0;i<100;i++){
                    await delay(150);
                    if(await evaluate(`location.href===${JSON.stringify(url)} && !!document.querySelector(${JSON.stringify(mapSelector+".leaflet-container")})`)) break;
                }
                await evaluate('document.documentElement.dataset.theme="'+theme+'"');
                const layout=await evaluate(`(() => [document.documentElement.dir,document.documentElement.scrollWidth,
                    document.documentElement.clientWidth,getComputedStyle(document.documentElement).getPropertyValue("--text-muted").trim()])()`);
                check(layout[1]===layout[2],"admin route UI has no overflow at "+width+"px ("+lang+")");
                check(layout[0]===(lang==="ar"?"rtl":"ltr") && layout[3].length>0,
                    "admin route UI has localized direction and theme tokens ("+lang+", "+theme+")");
                if (page==="Index") {
                    const selected=await evaluate(`(() => {
                        const map=document.getElementById("route-create-map"), rect=map.getBoundingClientRect();
                        map.dispatchEvent(new MouseEvent("click",{bubbles:true,clientX:rect.left+rect.width/2,
                            clientY:rect.top+rect.height/2}));
                        return [document.getElementById("new-route-latitude").value,
                            document.getElementById("new-route-longitude").value,
                            document.getElementById("create-route-submit").disabled,
                            map.querySelectorAll(".leaflet-overlay-pane path").length];
                    })()`);
                    check(selected[0]!=="" && selected[1]!=="" && !selected[2] && selected[3]===1,
                        "create-route map click selects and marks the primary pickup ("+lang+")");
                    continue;
                }
                const editor=await evaluate(`(() => {
                    const map=document.getElementById("route-pickup-map"), rect=map.getBoundingClientRect();
                    map.dispatchEvent(new MouseEvent("click",{bubbles:true,clientX:rect.left+rect.width/2,
                        clientY:rect.top+rect.height/2}));
                    const current=[document.getElementById("primary-pickup-latitude").value,
                        document.getElementById("primary-pickup-longitude").value];
                    document.querySelector("[data-edit-stop='11']").click();
                    document.getElementById("pickup-primary-select").click();
                    const primaryRetained=current[0]===document.getElementById("primary-pickup-latitude").value &&
                        current[1]===document.getElementById("primary-pickup-longitude").value;
                    document.querySelector("[data-edit-stop='11']").click();
                    const bounds=map.getBoundingClientRect();
                    map.dispatchEvent(new MouseEvent("click",{bubbles:true,clientX:bounds.left+bounds.width*.7,
                        clientY:bounds.top+bounds.height*.65}));
                    const row=document.querySelector('[data-stop-id="11"] .transport-stop-select span');
                    const deleteId=document.querySelector('[data-stop-id="11"] form input[name="id"]')?.value;
                    const markerCount=map.querySelectorAll(".leaflet-marker-icon").length;
                    return [primaryRetained,Number(document.getElementById("pickup-latitude").value),
                        Number(document.getElementById("pickup-longitude").value),row?.textContent,
                        deleteId,markerCount,map.querySelectorAll(".leaflet-overlay-pane path").length,
                        document.querySelector("#primary-pickup-summary").textContent,
                        current[0],current[1]];
                })()`);
                check(editor[0] && editor[1] !== 0 && editor[2] !== 0 &&
                    editor[3].includes(editor[1].toFixed(5)) && editor[3].includes(editor[2].toFixed(5)),
                    "primary selection retains its position and moving an extra marker syncs its list ("+lang+")");
                check(editor[4]==="11" && editor[5]===1 && editor[6]===1 &&
                    editor[7].includes(Number(editor[8]).toFixed(5)) && editor[7].includes(Number(editor[9]).toFixed(5)),
                    "primary marker is distinct and stop deletion targets the matching list item ("+lang+")");
            }
        }
        server.close();
        socket.close();

    } finally { socket?.close(); chrome.kill(); }
})().catch(error => { console.error(error); process.exitCode = 1; });
