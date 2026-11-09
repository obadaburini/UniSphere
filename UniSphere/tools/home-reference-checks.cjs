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
        const out=path.join(root,'artifacts/home-reference');fs.mkdirSync(out,{recursive:true});
        const waitFor=async expression=>{for(let i=0;i<100;i++){if(await evaluate(expression))return;await delay(30);}throw Error('Timed out: '+expression);};
        for(const culture of ['ar','en'])for(const theme of ['light','dark'])for(const width of [1536,1280,768,390]) {
            const height=1024;
            await call('Emulation.setDeviceMetricsOverride',{width,height,deviceScaleFactor:1,mobile:false});
            await call('Page.navigate',{url:base+'/?file='+culture+'-Student-Home-Index.html'});
            await waitFor('document.readyState==="complete" && !!document.querySelector(".home-page")');
            await evaluate(`document.documentElement.dataset.theme='${theme}';localStorage.setItem('unisphere-theme','${theme}');`);
            await evaluate('Promise.all([...document.querySelectorAll(".home-page *")].flatMap(el=>el.getAnimations()).map(a=>a.finished.catch(()=>{})))');
            const label=culture+'/'+theme+'/'+width;
            check(await evaluate('document.documentElement.scrollWidth<=innerWidth'),'No page overflow '+label);
            check(await evaluate('document.querySelectorAll(".home-service").length===3 && document.querySelectorAll(".home-service-actions a").length===6'),'Three service cards and original six actions '+label);
            check(await evaluate('!document.querySelector(".home-campus-banner a,.home-campus-banner button") && !!document.querySelector(".home-campus-banner p")'),'Banner has description without buttons '+label);
            check(await evaluate('!document.querySelector(".home-footer img,.home-footer svg")'),'No university drawing or decoration in footer '+label);
            check(await evaluate('[...document.querySelectorAll(".home-service-art")].every(el=>el.getBoundingClientRect().width<=68)'),'Only small service icons '+label);
            check(await evaluate('document.querySelector(".home-hero-photo").naturalWidth>0 && document.querySelector(".home-campus-banner img").naturalWidth>0'),'Existing university photos load '+label);
            check(await evaluate('[...document.querySelectorAll(".home-service-button")].every(el=>el.getBoundingClientRect().height>=44)'),'Accessible action sizes '+label);
            check(await evaluate('[...document.querySelectorAll(".home-service-button")].every(el=>el.scrollWidth<=el.clientWidth+1)'),'Button labels fit '+label);
            if(width===1536||width===390) {await evaluate('scrollTo(0,0)');const shot=await call('Page.captureScreenshot',{format:'png',captureBeyondViewport:true});fs.writeFileSync(path.join(out,`${culture}-${theme}-${width}.png`),Buffer.from(shot.data,'base64'));}
        }
        await call('Emulation.setDeviceMetricsOverride',{width:390,height:900,deviceScaleFactor:1,mobile:false});
        await evaluate('document.querySelector(".navbar-toggler").click()');await delay(350);
        check(await evaluate('document.querySelector(".navbar-toggler").getAttribute("aria-expanded")==="true"'),'Mobile navbar opens');
        await evaluate('document.querySelector("#account-toggle").click()');await delay(300);
        check(await evaluate('document.querySelector("#account-toggle").getAttribute("aria-expanded")==="true"'),'Account menu works');
        await evaluate('document.querySelector("#theme-toggle").click()');await delay(350);
        check(await evaluate('document.documentElement.dataset.theme==="light"'),'Theme toggle still works');
        await call('Page.navigate',{url:base+'/?file=ar-Anonymous-Home-Index.html'});
        await waitFor('document.readyState==="complete" && !!document.querySelector(".home-page")');
        check(await evaluate('!!document.querySelector("a[href$=Login]") && !!document.querySelector("a[href$=Register]")'),'Anonymous login/register links preserved');
        check(errors.length===0,'No JavaScript errors: '+errors.join(','));
        console.log(`${checks} home browser checks passed. Screenshots: ${out}`);
    } finally {socket?.close();chrome.kill();server.close();}
})().catch(error=>{console.error(error);process.exitCode=1;server.close();});