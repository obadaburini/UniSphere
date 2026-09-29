// Real compiled Razor and real Leaflet, served locally without application/database writes.
// Run after: dotnet run --project tests/UniSphere.CampusChecks -- --ui-render
const fs = require('node:fs'), path = require('node:path'), os = require('node:os'), http = require('node:http');
const { spawn } = require('node:child_process');
const root = path.resolve(__dirname, '../..'), renders = path.join(os.tmpdir(), 'unisphere-ui-render');
const delay = ms => new Promise(r => setTimeout(r, ms));
(async () => {
    const leaflet = await (await fetch('https://unpkg.com/leaflet@1.9.4/dist/leaflet.js')).text();
    const leafletCss = await (await fetch('https://unpkg.com/leaflet@1.9.4/dist/leaflet.css')).text();
    const routes = { '/index': 'Index', '/details': 'BuildingDetails', '/create': 'BuildingForm', '/edit': 'EditBuilding' };
    const server = http.createServer((req, res) => {
        const url = new URL(req.url, 'http://localhost');
        if (routes[url.pathname]) {
            let html = fs.readFileSync(path.join(renders, (url.searchParams.get('culture') || 'en') + '-Admin-AdminCampus-' + routes[url.pathname] + '.html'), 'utf8')
                .replaceAll('http://127.0.0.1:5188/', 'http://127.0.0.1:' + server.address().port + '/')
                .replaceAll('https://unpkg.com/leaflet@1.9.4/dist/leaflet', '/fixture-leaflet').replace(/ integrity="[^"]+"/g, '');
            // Capture real map instances to assert coordinates, markers, zoom and active layers.
            html = html.replace('<script src="/js/campus-map-layers.js', '<script>window.reviewMaps=[]; const originalMap=L.map; L.map=(...args)=>{const map=originalMap(...args);reviewMaps.push(map);return map;};</script><script src="/js/campus-map-layers.js');
            res.setHeader('Content-Type', 'text/html; charset=utf-8'); res.end(html); return;
        }
        if (url.pathname === '/fixture-leaflet.js') { res.setHeader('Content-Type', 'text/javascript'); res.end(leaflet); return; }
        if (url.pathname === '/fixture-leaflet.css') { res.setHeader('Content-Type', 'text/css'); res.end(leafletCss); return; }
        const target = path.resolve(root, 'UniSphere/wwwroot', '.' + url.pathname);
        if (!target.startsWith(path.join(root, 'UniSphere/wwwroot') + path.sep) || !fs.existsSync(target) || !fs.statSync(target).isFile()) { res.writeHead(404); res.end(); return; }
        res.setHeader('Content-Type', ({ '.css': 'text/css', '.js': 'text/javascript', '.png': 'image/png', '.ico': 'image/x-icon' })[path.extname(target)] || 'application/octet-stream'); res.end(fs.readFileSync(target));
    });
    await new Promise(r => server.listen(0, '127.0.0.1', r));
    const directory = fs.mkdtempSync(path.join(os.tmpdir(), 'unisphere-admin-review-'));
    const chrome = spawn(process.env.CHROME_PATH || 'C:/Program Files/Google/Chrome/Application/chrome.exe', ['--headless', '--disable-gpu', '--no-first-run', '--remote-debugging-port=0', '--user-data-dir=' + directory, 'about:blank'], { windowsHide: true, stdio: 'ignore' });
    let socket, checks = 0;
    const check = (value, label) => { if (!value) throw new Error(label); console.log('PASS: ' + label); checks++; };
    try {
        const portFile = path.join(directory, 'DevToolsActivePort');
        for (let i = 0; i < 100 && !fs.existsSync(portFile); i++) await delay(100);
        const port = fs.readFileSync(portFile, 'utf8').split('\n')[0];
        const tabs = await (await fetch('http://127.0.0.1:' + port + '/json')).json();
        socket = new WebSocket(tabs.find(t => t.type === 'page').webSocketDebuggerUrl);
        await new Promise((r, j) => { socket.onopen = r; socket.onerror = j; });
        const pending = new Map(), errors = []; let id = 0;
        socket.onmessage = event => { const d = JSON.parse(event.data), p = pending.get(d.id); if (d.method === 'Runtime.exceptionThrown') errors.push(d.params.exceptionDetails.text); if (p) { pending.delete(d.id); d.error ? p.reject(d.error) : p.resolve(d.result); } };
        const call = (method, params = {}) => new Promise((resolve, reject) => { const n = ++id; pending.set(n, { resolve, reject }); socket.send(JSON.stringify({ id: n, method, params })); });
        const evaluate = async expression => { const r = await call('Runtime.evaluate', { expression, returnByValue: true, awaitPromise: true }); if (r.exceptionDetails) throw new Error(r.exceptionDetails.exception?.description || r.exceptionDetails.text); return r.result.value; };
        await call('Runtime.enable');
        for (const culture of ['en', 'ar']) for (const theme of ['light', 'dark']) for (const width of [390, 768, 1440]) for (const route of Object.keys(routes)) {
            errors.length = 0;
            await call('Emulation.setDeviceMetricsOverride', { width, height: 1000, deviceScaleFactor: 1, mobile: width < 500 });
            await call('Page.navigate', { url: 'http://127.0.0.1:' + server.address().port + route + '?culture=' + culture });
            let ready = false;
            for (let i = 0; i < 100; i++) { ready = await evaluate(`location.pathname===${JSON.stringify(route)} && document.readyState==='complete' && !!document.querySelector('.admin-campus')`); if (ready) break; await delay(100); }
            check(ready, `${culture}/${theme}/${width}${route} ready`);
            await evaluate(`if(document.documentElement.dataset.theme!==${JSON.stringify(theme)}) document.getElementById('theme-toggle').click()`);
            check(await evaluate(`document.documentElement.lang===${JSON.stringify(culture)} && document.documentElement.dir===${JSON.stringify(culture === 'ar' ? 'rtl' : 'ltr')}`), 'Language and direction');
            check(await evaluate('document.documentElement.scrollWidth<=innerWidth && document.querySelectorAll("h1").length===1'), 'No horizontal overflow');
            check(await evaluate(`getComputedStyle(document.querySelector('.campus-surface')).backgroundColor===getComputedStyle(document.documentElement).getPropertyValue('--surface').trim() || getComputedStyle(document.querySelector('.campus-surface')).backgroundColor===${JSON.stringify(theme === 'dark' ? 'rgb(14, 29, 46)' : 'rgb(255, 255, 255)')}`), 'Theme surface');
            if (route === '/index') {
                const links = await evaluate(`[...document.querySelectorAll('.campus-details-link')].map(a=>a.getAttribute('href')).join('|')`);
                for (const term of ['مكتبة الجامعة', 'University Library', 'zu-library', 'Library', '8G4R3564+C43', 'AliasRegression', 'FacultyRegression']) {
                    await evaluate(`document.getElementById('campus-search').value=${JSON.stringify(term)};document.getElementById('campus-search').dispatchEvent(new Event('input'))`);
                    check(await evaluate(`[...document.querySelectorAll('[data-campus-building]')].some(c=>!c.hidden) && document.getElementById('campus-no-results').hidden`), 'Search: ' + term);
                }
                await evaluate(`document.getElementById('campus-search').value='NoSuchDestination123';document.getElementById('campus-search').dispatchEvent(new Event('input'))`);
                check(await evaluate(`!document.getElementById('campus-no-results').hidden && [...document.querySelectorAll('[data-campus-building]')].every(c=>c.hidden)`), 'Visible no-results state');
                await evaluate(`document.getElementById('campus-search').value='';document.getElementById('campus-search').dispatchEvent(new Event('input'))`);
                check(await evaluate(`[...document.querySelectorAll('.campus-details-link')].map(a=>a.getAttribute('href')).join('|')`) === links, 'Search preserves Details links and card data');
            } else {
                check(await evaluate(`reviewMaps.length===1 && Object.values(reviewMaps[0]._layers).filter(l=>l instanceof L.TileLayer).every(l=>l._url.includes('World_Imagery')) && !document.querySelector('.leaflet-control-layers')`), 'Satellite only, no layer selector');
                const zoom = await evaluate('reviewMaps[0].getZoom()');
                await evaluate('reviewMaps[0].zoomIn(); void 0'); await delay(300);
                check(await evaluate('reviewMaps[0].getZoom()') > zoom, 'Zoom works');
                if (route === '/details' || route === '/edit') check(await evaluate('Object.values(reviewMaps[0]._layers).some(l=>l instanceof L.Marker)'), 'Existing marker, including inactive building');
                if (route !== '/details') {
                    check(await evaluate(`document.querySelectorAll('#Category option').length===14 && document.querySelector('input[name=__RequestVerificationToken]')!==null`), 'Category options and antiforgery');
                    if (route === '/edit') check(await evaluate(`document.getElementById('Category').value==='Library' && !document.getElementById('IsActive').checked && document.getElementById('Code').value==='zu-library'`), 'Edit preserves category, status and code');
                    await evaluate(`reviewMaps[0].fire('click',{latlng:L.latLng(32.0591,36.1558)}); void 0`);
                    check(await evaluate(`document.getElementById('Latitude').value==='32.0591000' && document.getElementById('Longitude').value==='36.1558000'`), 'Map click fills coordinate pair');
                    await evaluate(`document.getElementById('clear-building-location').click()`);
                    check(await evaluate(`!document.getElementById('Latitude').value && !document.getElementById('Longitude').value && !Object.values(reviewMaps[0]._layers).some(l=>l instanceof L.Marker)`), 'Clear coordinates removes marker');
                }
            }
            check(errors.length === 0, 'No JavaScript exceptions');
            if ((width === 390 || width === 1440) && theme === 'dark') {
                const screenshot = await call('Page.captureScreenshot', { format: 'png', captureBeyondViewport: true });
                fs.writeFileSync(path.join(directory, `${culture}-${width}-${routes[route]}.png`), Buffer.from(screenshot.data, 'base64'));
            }
        }
        console.log(`All ${checks} Admin browser checks passed. Screenshots: ${directory}`);
    } finally { socket?.close(); chrome.kill(); server.close(); }
})().catch(error => { console.error(error); process.exitCode = 1; });
