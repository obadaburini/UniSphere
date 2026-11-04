// Run after --ui-render or --ui-home. Uses compiled Razor fixtures and local assets.
const fs = require('node:fs'), path = require('node:path'), os = require('node:os'), http = require('node:http');
const { spawn } = require('node:child_process');
const root = path.resolve(__dirname, '../..');
const renders = path.join(os.tmpdir(), 'unisphere-ui-render');
const output = fs.mkdtempSync(path.join(os.tmpdir(), 'unisphere-home-footer-captures-'));
const pause = ms => new Promise(resolve => setTimeout(resolve, ms));
const server = http.createServer((request, response) => {
    const url = new URL(request.url, 'http://localhost');
    let file;
    if (url.pathname === '/') file = path.join(renders, (url.searchParams.get('culture') === 'ar' ? 'ar' : 'en') + '-Student-Home-Index.html');
    else {
        const assets = path.join(root, 'UniSphere/wwwroot');
        file = path.resolve(assets, '.' + decodeURIComponent(url.pathname));
        if (!file.startsWith(assets + path.sep)) { response.writeHead(404).end(); return; }
    }
    if (!fs.existsSync(file) || !fs.statSync(file).isFile()) { response.writeHead(404).end(); return; }
    response.setHeader('Content-Type', ({ '.html': 'text/html; charset=utf-8', '.css': 'text/css', '.js': 'text/javascript', '.jpg': 'image/jpeg', '.woff2': 'font/woff2' })[path.extname(file)] || 'application/octet-stream');
    response.end(fs.readFileSync(file));
});
(async () => {
    await new Promise(resolve => server.listen(0, '127.0.0.1', resolve));
    const profile = fs.mkdtempSync(path.join(os.tmpdir(), 'unisphere-home-footer-'));
    const chrome = spawn(process.env.CHROME_PATH || 'C:/Program Files/Google/Chrome/Application/chrome.exe', [
        '--headless', '--disable-gpu', '--remote-debugging-port=0', '--user-data-dir=' + profile, 'about:blank'
    ], { windowsHide: true, stdio: 'ignore' });
    let socket;
    let checks = 0;
    const check = (condition, label) => { if (!condition) throw new Error(label); checks++; console.log('PASS: ' + label); };
    try {
        const portFile = path.join(profile, 'DevToolsActivePort');
        for (let i = 0; i < 100 && !fs.existsSync(portFile); i++) await pause(100);
        const port = fs.readFileSync(portFile, 'utf8').split('\n')[0];
        const tabs = await (await fetch('http://127.0.0.1:' + port + '/json')).json();
        socket = new WebSocket(tabs.find(tab => tab.type === 'page').webSocketDebuggerUrl);
        await new Promise((resolve, reject) => { socket.onopen = resolve; socket.onerror = reject; });
        let sequence = 0;
        const pending = new Map(), errors = [];
        socket.onmessage = event => {
            const message = JSON.parse(event.data), handler = pending.get(message.id);
            if (message.method === 'Runtime.exceptionThrown') errors.push(message.params.exceptionDetails.text);
            if (handler) { pending.delete(message.id); message.error ? handler.reject(message.error) : handler.resolve(message.result); }
        };
        const call = (method, params = {}) => new Promise((resolve, reject) => {
            const id = ++sequence; pending.set(id, { resolve, reject }); socket.send(JSON.stringify({ id, method, params }));
        });
        const evaluate = async expression => {
            const result = await call('Runtime.evaluate', { expression, returnByValue: true, awaitPromise: true });
            if (result.exceptionDetails) throw new Error(result.exceptionDetails.exception?.description || result.exceptionDetails.text);
            return result.result.value;
        };
        await call('Runtime.enable');
        await call('Page.enable');
        await call('Emulation.setFocusEmulationEnabled', { enabled: true });
        await call('Page.addScriptToEvaluateOnNewDocument', { source: `
            window.homeAnimationCalls=[];
            window.homeFooterAnimationStarts=0;
            const originalAnimate=Element.prototype.animate;
            Element.prototype.animate=function(frames, options){
                if(this.matches('.home-hero-photo,.home-hero-copy h1,.home-hero-copy > p'))window.homeAnimationCalls.push({options,frames});
                return originalAnimate.call(this,frames,options);
            };
            document.addEventListener('animationstart',event=>{
                if(event.target.matches('.home-footer-column'))window.homeFooterAnimationStarts++;
            });
        ` });
        for (const culture of ['ar', 'en']) for (const theme of ['light', 'dark']) for (const width of [390, 768, 1440]) {
            const label = `${culture}/${theme}/${width}`;
            await call('Emulation.setDeviceMetricsOverride', { width, height: 1000, deviceScaleFactor: 1, mobile: width < 500 });
            await call('Page.navigate', { url: `http://127.0.0.1:${server.address().port}/?culture=${culture}` });
            for (let attempt = 0; attempt < 120; attempt++) {
                if (await evaluate(`!!document.querySelector('.home-project-credits') && window.homeAnimationCalls?.length>=2 && getComputedStyle(document.querySelector('.home-footer-main')).display==='grid'`)) break;
                await pause(100);
            }
            await evaluate(`document.documentElement.dataset.theme=${JSON.stringify(theme)}`);
            await pause(100);
            check(await evaluate('document.documentElement.scrollWidth<=innerWidth'), label + ' no horizontal overflow');
            check(await evaluate(`document.documentElement.dir===${JSON.stringify(culture === 'ar' ? 'rtl' : 'ltr')}`), label + ' correct reading direction');
            check(await evaluate(`!document.querySelector('a[href="#services"],.home-footer-more') && document.querySelectorAll('.home-footer-link-grid a').length===4`), label + ' visible quick links without redundant services/menu buttons');
            check(await evaluate(`(()=>{
                const columns=[...document.querySelectorAll('.home-footer-brand,.home-footer-links,.home-project-team,.home-project-supervisor')];
                const rows=new Set(columns.map(column=>Math.round(column.getBoundingClientRect().top)));
                const expectedRows=innerWidth<=600?4:innerWidth<=991?2:1;
                const order=columns.map(column=>column.getBoundingClientRect().left);
                const correctOrder=document.documentElement.dir==='rtl'
                    ? order.every((left,index)=>index===0||left<order[index-1])
                    : order.every((left,index)=>index===0||left>order[index-1]);
                return columns.length===4 && rows.size===expectedRows
                    && (innerWidth<=991||correctOrder)
                    && getComputedStyle(document.querySelector('.home-footer > .container')).borderRadius==='24px'
                    && !document.querySelector('.home-footer-link-grid i');
            })()`), label + ' four footer columns, responsive order, rounded panel, and no detached arrows');
            check(await evaluate(`['/Campus/Directory','/Campus/Map','/LostAndFound','/Maintenance'].every(path=>[...document.querySelectorAll('.home-footer-link-grid a')].some(link=>new URL(link.href).pathname===path))`), label + ' service links keep their real destinations');
            check(await evaluate(`document.querySelectorAll('.home-team-list li').length===5 && [...document.querySelectorAll('.home-team-id bdi')].map(x=>x.textContent).join(',')==='202301183,202301895,202302566,202302161,202302891'`), label + ' five exact team university numbers');
            check(await evaluate(`document.querySelector('.home-project-supervisor').textContent.includes('Dr Reem Aldebes') && [...document.querySelectorAll('.home-team-id bdi')].every(x=>getComputedStyle(x).direction==='ltr')`), label + ' supervisor and readable number direction');
            check(await evaluate(`[...document.querySelectorAll('.home-footer-link-grid a')].every(x=>x.getBoundingClientRect().height>=44)`), label + ' accessible link targets');
            check(await evaluate(`window.homeAnimationCalls.length>=2 && window.homeAnimationCalls.every(x=>x.options.duration<=500 && (x.options.delay||0)<=40)`), label + ' short coordinated hero entrance');
            await evaluate(`document.scrollingElement.scrollTop=document.scrollingElement.scrollHeight`);
            for(let attempt=0;attempt<30;attempt++) {
                if(await evaluate(`document.querySelector('.home-footer').classList.contains('is-visible')`)) break;
                await pause(50);
            }
            await pause(620);
            check(await evaluate(`(()=>{
                const columns=[...document.querySelectorAll('.home-footer-column')];
                const timing=columns.map(column=>{
                    const style=getComputedStyle(column);
                    return [parseFloat(style.animationDuration),parseFloat(style.animationDelay)];
                });
                return timing.length===4 && timing.every(([duration,delay],index)=>
                    Math.abs(duration-.4)<.01 && Math.abs(delay-index*.06)<.01)
                    && window.homeFooterAnimationStarts===4;
            })()`), label + ' footer entrance runs once for 400ms with 60ms column staggering');
            const screenshot = await call('Page.captureScreenshot', { format: 'png', captureBeyondViewport: false });
            fs.writeFileSync(path.join(output, `${culture}-${theme}-${width}-footer.png`), Buffer.from(screenshot.data, 'base64'));
            await evaluate(`document.querySelector('.home-footer-link-grid a').focus()`);
            const pressKey = async key => {
                const code = key === 'Tab' ? 9 : 13;
                await call('Input.dispatchKeyEvent', { type: 'keyDown', key, code: key, windowsVirtualKeyCode: code });
                await call('Input.dispatchKeyEvent', { type: 'keyUp', key, code: key, windowsVirtualKeyCode: code });
            };
            await pressKey('Tab');
            await pause(200);
            check(await evaluate(`document.activeElement===document.querySelectorAll('.home-footer-link-grid a')[1]
                && new DOMMatrix(getComputedStyle(document.activeElement,'::after').transform).a>.99`), label + ' keyboard focus reveals the directional service underline');
            for(let index=0;index<4;index++) await pressKey('Tab');
            check(await evaluate(`document.activeElement===document.querySelector('.home-footer-top')
                && document.querySelector('.home-footer-top').getAttribute('href')==='#page-top'`), label + ' back-to-top link is reachable by keyboard');
            await pressKey('Enter');
            for(let attempt=0;attempt<15;attempt++) {
                if(await evaluate(`window.scrollY<=1 && location.hash==='#page-top'`)) break;
                await pause(100);
            }
            check(await evaluate(`window.scrollY<=1 && location.hash==='#page-top'`), label + ' keyboard activation smoothly returns to the page top');
            if(culture==='en' && theme==='dark' && width===1440) {
                await evaluate(`document.scrollingElement.scrollTop=0;document.scrollingElement.scrollTop=document.scrollingElement.scrollHeight`);
                await pause(100);
                check(await evaluate(`window.homeFooterAnimationStarts===4`), label + ' footer entrance does not replay after scrolling away and back');
            }
        }
        await call('Emulation.setEmulatedMedia', { features: [{ name: 'prefers-reduced-motion', value: 'reduce' }] });
        await call('Page.navigate', { url: `http://127.0.0.1:${server.address().port}/?culture=ar` });
        for (let attempt = 0; attempt < 100; attempt++) {
            if (await evaluate(`document.querySelector('.home-hero-copy') && typeof window.uiText==='function'`)) break;
            await pause(100);
        }
        await evaluate(`document.scrollingElement.scrollTop=document.scrollingElement.scrollHeight`);
        await pause(150);
        check(await evaluate(`window.homeAnimationCalls.length===0
            && !document.querySelector('.home-footer').classList.contains('is-visible')
            && getComputedStyle(document.querySelector('.home-hero-copy h1')).opacity==='1'
            && [...document.querySelectorAll('.home-footer-column')].every(column=>getComputedStyle(column).opacity==='1')
            && getComputedStyle(document.documentElement).scrollBehavior==='auto'`), 'Reduced motion skips entrance and smooth scrolling while preserving visible content');
        check(errors.length === 0, 'No browser script exceptions');
        console.log(`All ${checks} home footer/browser checks passed. Screenshots: ${output}`);
    } finally { socket?.close(); chrome.kill(); server.close(); }
})().catch(error => { console.error(error); process.exitCode = 1; server.close(); });
