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
        const pages=['Anonymous-Account-Login','Anonymous-Account-Register','Anonymous-Account-VerifyEmail','Anonymous-Account-VerifyResetCode','Anonymous-Account-ForgotPassword','Anonymous-Account-ResetPassword','Admin-AdminDashboard-Index','Admin-AdminCampus-Index','Admin-AdminCampus-BuildingForm','Admin-AdminCampusDirectory-Index','Admin-AdminCampusDelete-Confirm','Admin-AdminUsers-Create','Admin-AdminUsers-Index','Admin-AdminLostAndFound-Setup','Admin-AdminLostAndFound-Index','Student-Home-Index','Student-Campus-Directory','Student-Campus-Building','Student-LostAndFound-Index','Student-LostAndFound-Form'];
        const navigate=async(file)=>{await call('Page.navigate',{url:base+'/?file='+file+'.html'});for(let i=0;i<100;i++){if(await evaluate('document.readyState==="complete" && !!document.querySelector("#theme-toggle") && typeof window.uiText==="function"'))break;await delay(50);}};
        if(!process.argv.includes('--modal-only')) for(const culture of ['en','ar'])for(const theme of ['light','dark'])for(const width of [390,1440]){
            await call('Emulation.setDeviceMetricsOverride',{width,height:1000,deviceScaleFactor:1,mobile:false});
            console.log('Review '+culture+'/'+theme+'/'+width);
            for(const page of pages.filter(page=>!process.argv.includes('--home-only')||page==='Student-Home-Index')){
                await navigate(culture+'-'+page);
                await evaluate(`if(document.documentElement.dataset.theme!=='${theme}')document.querySelector('#theme-toggle').click()`);
                check(await evaluate('document.documentElement.scrollWidth<=innerWidth'),'No overflow '+page+'/'+culture+'/'+width);
                check(await evaluate('document.querySelectorAll("h1").length===1'),'One page heading '+page);
                check(await evaluate(`document.documentElement.dir==='${culture==='ar'?'rtl':'ltr'}'`),'Page direction '+page);
                check(await evaluate('document.querySelectorAll(".language-switch button").length===1'),'Single language action '+page);
                if(page.includes('Account-Login'))check(await evaluate('!document.querySelector("#Identifier").placeholder.includes("202301895") && !document.querySelector("#Identifier").placeholder.includes("@")'),'Generic login placeholder');
                if(page.includes('Account-'))check(await evaluate('!document.querySelector(".account-benefits") && !!document.querySelector(".auth-brand")'),'Focused authentication shell');
                if(page==='Anonymous-Account-VerifyEmail')check(await evaluate('document.querySelector(".otp-code").autocomplete==="one-time-code" && document.querySelector(".otp-code").maxLength===6'),'Single OTP input preserves paste/autofill');
                if(page==='Anonymous-Account-Login'||page==='Admin-AdminUsers-Create'){
                    await evaluate('document.querySelector("[data-password-toggle]").click()');
                    check(await evaluate('document.querySelector("#Password").type==="text" && document.querySelector("[data-password-toggle] .bi-eye-slash")!==null'),'Reveal password');
                    await evaluate('document.querySelector("[data-password-toggle]").click()');
                    check(await evaluate('document.querySelector("#Password").type==="password"'),'Hide password');
                }
                if(width===390&&(page==='Anonymous-Account-Login'||page==='Admin-AdminUsers-Create')||width===1440&&page==='Student-Home-Index'){
                    await evaluate('Promise.all([...document.images].map(async image=>{image.loading="eager";try{await image.decode()}catch{}}))');
                    const shot=await call('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(os.tmpdir(),'unisphere-refine-'+culture+'-'+theme+'-'+width+'-'+page+'.png'),Buffer.from(shot.data,'base64'));
                }
            }
        }
        await navigate('en-Admin-AdminLostAndFound-Setup');
        await evaluate('window.acceptedDeletes=0;document.addEventListener("submit",event=>{if(event.target.matches("[data-confirm-deletion]")&&!event.defaultPrevented){window.acceptedDeletes++;event.preventDefault();}});document.querySelector("[data-confirm-deletion] button").click()');
        for(let i=0;i<100;i++){if(await evaluate('!!document.activeElement.closest("#delete-confirmation")'))break;await delay(50);}
        check(await evaluate('document.querySelector("#delete-confirmation").classList.contains("show") && window.acceptedDeletes===0'),'Delete opens dialog before POST');
        await call('Input.dispatchKeyEvent',{type:'keyDown',key:'Escape',code:'Escape',windowsVirtualKeyCode:27});for(let i=0;i<100;i++){if(await evaluate('!document.body.classList.contains("modal-open")'))break;await delay(50);}
        check(await evaluate('!document.querySelector("#delete-confirmation").classList.contains("show") && window.acceptedDeletes===0'),'Escape cancels deletion');
        await evaluate('document.querySelector("[data-confirm-deletion] button").click()');for(let i=0;i<100;i++){if(await evaluate('!!document.activeElement.closest("#delete-confirmation")'))break;await delay(50);}
        await evaluate('document.querySelector("[data-confirm-delete]").click()');await delay(350);
        check(await evaluate('window.acceptedDeletes===1 && document.querySelector("[data-confirm-deletion]").method==="post" && !!document.querySelector("[data-confirm-deletion] input[name=__RequestVerificationToken]")'),'Confirm submits original secure POST exactly once');
        check(errors.length===0,'No JavaScript exceptions: '+errors.join(','));
        console.log(checks+' refinement browser checks passed. Screenshots are in the system temporary directory.');
    } finally { socket?.close(); chrome.kill(); server.close(); }
})().catch(error => { console.error(error); process.exitCode = 1; server.close(); });
