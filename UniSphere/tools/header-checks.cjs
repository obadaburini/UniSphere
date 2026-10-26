// Run the existing --ui-render fixture first. No real accounts or database writes.
const fs = require('node:fs'), path = require('node:path'), os = require('node:os'), http = require('node:http');
const { spawn } = require('node:child_process');
const root = path.resolve(__dirname, '..'), renders = path.join(os.tmpdir(), 'unisphere-ui-render');
const delay = ms => new Promise(resolve => setTimeout(resolve, ms));
let checks = 0;
const check = (value, label) => { if (!value) throw Error(label); checks++; };
const server = http.createServer((req, res) => {
    const url = new URL(req.url, 'http://localhost');
    if (url.pathname === '/') {
        const name = url.searchParams.get('file') || 'en-Student-Home-Index.html';
        if (!/^[\w-]+\.html$/.test(name)) { res.writeHead(400).end(); return; }
        res.setHeader('Content-Type', 'text/html; charset=utf-8');
        res.end(fs.readFileSync(path.join(renders, name), 'utf8').replaceAll('http://127.0.0.1:5188/', '/')); return;
    }
    const file = path.resolve(root, 'wwwroot', '.' + url.pathname);
    if (!file.startsWith(path.join(root, 'wwwroot') + path.sep) || !fs.existsSync(file)) { res.writeHead(404).end(); return; }
    const ext = path.extname(file);
    res.setHeader('Content-Type', ext === '.css' ? 'text/css' : ext === '.js' ? 'text/javascript' : 'application/octet-stream');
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
        const base = 'http://127.0.0.1:' + server.address().port;
        for (const culture of ['en', 'ar']) for (const theme of ['light', 'dark']) for (const width of [1920, 1440, 1280, 1024, 768, 390, 320]) {
            await call('Emulation.setDeviceMetricsOverride', { width, height: 1000, deviceScaleFactor: 1, mobile: false });
            await call('Page.navigate', { url: base + '/?file=' + culture + '-Student-Home-Index.html' });
            for (let i = 0; i < 100; i++) { if (await evaluate('document.readyState === "complete" && !!document.querySelector("#theme-toggle")')) break; await delay(50); }
            await evaluate(`localStorage.setItem('unisphere-theme', '${theme}'); if(document.documentElement.dataset.theme!=='${theme}') document.querySelector('#theme-toggle').click(); if(innerWidth < 1200) document.querySelector('.navbar-toggler').click();`);
            await delay(400);
            const context = `${culture}/${theme}/${width}`; console.log('Checking ' + context);
            check(await evaluate('document.documentElement.scrollWidth <= innerWidth'), 'Page overflow ' + context);
            check(await evaluate(`document.documentElement.dir === '${culture === 'ar' ? 'rtl' : 'ltr'}'`), 'Direction ' + context);
            check(await evaluate(`(()=>{const buttons=document.querySelectorAll('.language-switch button');return buttons.length===1 && !buttons[0].textContent.trim() && !!buttons[0].querySelector('.bi-globe2[aria-hidden="true"]') && !!buttons[0].getAttribute('aria-label') && buttons[0].value==='${culture === 'ar' ? 'en' : 'ar'}' && buttons[0].type==='submit'})()`), 'One globe language button ' + context);
            check(await evaluate('(()=>{const l=document.querySelector(".language-switch").getBoundingClientRect(),t=document.querySelector(".theme-toggle").getBoundingClientRect();return l.width===t.width && l.height===t.height})()'), 'Matching square controls ' + context);
            check(await evaluate('!document.querySelector(".admin-nav-link") && !document.querySelector(".account-toggle").textContent.trim()'), 'Student compact identity ' + context);
            await evaluate('document.querySelector(".account-toggle").click()');
            check(await evaluate('document.querySelector(".account-toggle").getAttribute("aria-expanded")==="true"'), 'Click opens ' + context);
            check(await evaluate('(()=>{const r=document.querySelector(".account-card").getBoundingClientRect();return r.left>=0 && r.right<=innerWidth && r.width>200})()'), 'Card viewport ' + context);
            check(await evaluate('document.querySelector(".account-summary strong").textContent === "Campus Student" && document.querySelector(".account-email").textContent.includes("@")'), 'Actual fixture identity ' + context);
            if(width===390 || (width===1440 && theme==='light')) { const shot=await call('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(os.tmpdir(),`unisphere-header-${culture}-${theme}-${width}.png`),Buffer.from(shot.data,'base64')); }
            await call('Input.dispatchKeyEvent', { type: 'keyDown', key: 'Escape', code: 'Escape', windowsVirtualKeyCode: 27 });
            check(await evaluate('document.querySelector(".account-toggle").getAttribute("aria-expanded")==="false"'), 'Escape closes ' + context);
            await evaluate('document.querySelector(".account-toggle").click();document.body.click()');
            check(await evaluate('!document.querySelector(".account-card").classList.contains("show")'), 'Outside closes ' + context);
            await evaluate('document.querySelector(".account-toggle").click();document.querySelector(".account-toggle").click()');
            check(await evaluate('!document.querySelector(".account-card").classList.contains("show")'), 'Repeated tap closes ' + context);
            await evaluate('document.querySelector(".nav-item.dropdown .dropdown-toggle").click()');
            check(await evaluate('document.querySelector(".nav-item.dropdown .dropdown-menu").classList.contains("show")'), 'Campus dropdown ' + context);
            await evaluate('document.body.click();document.querySelector("#theme-toggle").click()');
            check(await evaluate(`document.querySelectorAll('#theme-toggle i').length===1 && document.querySelector('#theme-toggle i').classList.contains(document.documentElement.dataset.theme==='dark'?'bi-moon-stars':'bi-sun')`), 'Single theme icon ' + context);
            const selected = await evaluate('document.documentElement.dataset.theme');
            await call('Page.reload'); await delay(100);
            for(let i=0;i<100;i++){if(await evaluate('document.readyState==="complete" && !!document.querySelector("#theme-toggle")'))break;await delay(50);}
            check(await evaluate(`document.documentElement.dataset.theme === '${selected}'`), 'Theme persists ' + context);
        }
        await call('Page.navigate', { url: base + '/?file=en-Admin-Home-Index.html' }); await delay(400);
        check(await evaluate('!!document.querySelector(".admin-nav-link") && document.querySelector(".account-summary strong").textContent==="Campus Administrator"'), 'Admin account and access');
        await call('Emulation.setDeviceMetricsOverride', { width: 1440, height: 1000, deviceScaleFactor: 1, mobile: false });
        await evaluate('if(document.documentElement.dataset.theme!=="dark")document.querySelector("#theme-toggle").click();document.querySelector(".account-toggle").blur()');
        const move = async selector => { const r = await evaluate(`(()=>{const r=document.querySelector('${selector}').getBoundingClientRect();return {x:r.x+r.width/2,y:r.y+r.height/2}})()`); await call('Input.dispatchMouseEvent', { type: 'mouseMoved', ...r }); };
        await move('.account-toggle'); await delay(100);
        check(await evaluate('document.querySelector(".account-card").classList.contains("show")'), 'Hover opens');
        await move('.account-card'); await delay(250);
        check(await evaluate('document.querySelector(".account-card").classList.contains("show")'), 'Moving into card keeps open');
        const shot = await call('Page.captureScreenshot', { format: 'png' });
        fs.writeFileSync(path.join(os.tmpdir(), 'unisphere-header-dark.png'), Buffer.from(shot.data, 'base64'));
        await move('.brand-wordmark'); await delay(300);
        check(await evaluate('!document.querySelector(".account-card").classList.contains("show")'), 'Leaving closes');
        check(errors.length === 0, 'No JavaScript exceptions: ' + errors.join(','));
        console.log(`${checks} header browser checks passed. Screenshot: ${path.join(os.tmpdir(), 'unisphere-header-dark.png')}`);
    } finally { socket?.close(); chrome.kill(); server.close(); }
})().catch(error => { console.error(error); process.exitCode = 1; server.close(); });
