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
        const out=path.join(root,'artifacts','profile-layout');fs.mkdirSync(out,{recursive:true});
        for(const culture of ['ar','en']) for(const theme of ['light','dark']) for(const width of [1440,768,390,320]) for(const page of ['Profile','ChangeEmail','ConfirmEmailChange']) {
            await call('Emulation.setDeviceMetricsOverride',{width,height:1000,deviceScaleFactor:1,mobile:false});
            await call('Page.navigate',{url:base+'/?file='+culture+'-Student-Account-'+page+'.html'});
            for(let i=0;i<100;i++){if(await evaluate('document.readyState==="complete" && !!document.querySelector(".profile-page")'))break;await delay(30);}
            await evaluate(`document.documentElement.dataset.theme='${theme}'; localStorage.setItem('unisphere-theme','${theme}');`);
            await delay(50);
            const label=`${culture}/${theme}/${width}/${page}`;
            check(await evaluate('document.documentElement.scrollWidth<=innerWidth'),'No horizontal overflow '+label);
            check(await evaluate('(()=>{const p=document.querySelector(".profile-page").getBoundingClientRect();return p.left>=0&&p.right<=innerWidth})()'),'Profile stays in viewport '+label);
            if(page==='Profile') {
                check(await evaluate('(()=>{const a=document.querySelector(".profile-avatar").getBoundingClientRect(), b=document.querySelector(".profile-identity-copy").getBoundingClientRect();return a.right<=b.left||b.right<=a.left})()'),'Avatar and name never overlap '+label);
                check(await evaluate('[...document.links].some(a=>a.pathname==="/Account/ChangeEmail")'),'Student can find email change '+label);
                if(width===1440||width===390){const shot=await call('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(out,`${culture}-${theme}-${width}.png`),Buffer.from(shot.data,'base64'));}
            }
        }
        await call('Emulation.setDeviceMetricsOverride',{width:1440,height:1000,deviceScaleFactor:1,mobile:false});
        await call('Page.navigate',{url:base+'/?file=ar-Student-Account-Profile.html'});await delay(300);
        await evaluate('document.querySelector("#open-change-password").click()');await delay(400);
        check(await evaluate('document.querySelector("#change-password-modal").classList.contains("show")'),'Password dialog still opens');
        await evaluate('document.querySelector("#change-password-modal [data-bs-dismiss]").click()');await delay(400);
        await call('DOM.getDocument');const node=await call('DOM.querySelector',{nodeId:(await call('DOM.getDocument')).root.nodeId,selector:'#ProfilePhoto'});
        await call('DOM.setFileInputFiles',{nodeId:node.nodeId,files:[path.join(root,'wwwroot/images/campus/user-supplied/khwarizmi-building.jpg')]});await delay(200);
        check(await evaluate('document.querySelector(".profile-file-name").textContent==="khwarizmi-building.jpg" && !document.querySelector("[data-profile-photo]").hidden'),'Photo preview and selected filename work');
        check(errors.length===0,'No JavaScript exceptions: '+errors.join(','));
        console.log(`${checks} profile layout/browser checks passed. Screenshots: ${out}`);
    } finally { socket?.close(); chrome.kill(); server.close(); }
})().catch(error=>{console.error(error);process.exitCode=1;server.close();});
