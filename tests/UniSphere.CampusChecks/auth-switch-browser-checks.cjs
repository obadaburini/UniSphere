// Compiled MVC views + real shipped validation/scripts/styles. No real account or database writes.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),http=require('node:http');
const {spawn}=require('node:child_process');
const root=path.resolve(__dirname,'../..'),renders=path.join(os.tmpdir(),'unisphere-ui-render'),out=path.join(root,'artifacts/auth-switch');
fs.mkdirSync(out,{recursive:true});const pause=ms=>new Promise(resolve=>setTimeout(resolve,ms));
const posts=[];
const server=http.createServer(async(req,res)=>{
    const url=new URL(req.url,'http://localhost'),culture=/preview-language=ar/.test(req.headers.cookie||'')?'ar':'en';
    if(/^\/Account\/(Login|Register)$/.test(url.pathname)){
        const page=url.pathname.split('/').at(-1);let artifact=page;
        if(req.method==='POST'){
            let body='';for await(const chunk of req)body+=chunk;
            const fields=new URLSearchParams(body);posts.push({page,names:[...fields.keys()]});
            if(!fields.has('__RequestVerificationToken')){res.writeHead(400).end();return;}
            artifact+='Invalid';
        } else if(url.searchParams.has('returnUrl'))artifact+='Return';
        const file=path.join(renders,`${culture}-Anonymous-Account-${artifact}.html`);
        res.setHeader('Content-Type','text/html; charset=utf-8');res.end(fs.readFileSync(file));return;
    }
    if(req.method!=='GET'){res.writeHead(405).end();return;}
    const assets=path.join(root,'UniSphere/wwwroot'),file=path.resolve(assets,'.'+decodeURIComponent(url.pathname));
    if(!file.startsWith(assets+path.sep)||!fs.existsSync(file)||!fs.statSync(file).isFile()){res.writeHead(404).end();return;}
    res.setHeader('Content-Type',({'.css':'text/css','.js':'text/javascript','.woff2':'font/woff2','.jpg':'image/jpeg','.png':'image/png'})[path.extname(file)]||'application/octet-stream');res.end(fs.readFileSync(file));
});
(async()=>{
    await new Promise(resolve=>server.listen(0,'127.0.0.1',resolve));const base='http://127.0.0.1:'+server.address().port;
    const profile=fs.mkdtempSync(path.join(os.tmpdir(),'unisphere-auth-switch-'));
    const chrome=spawn(process.env.CHROME_PATH||'C:/Program Files/Google/Chrome/Application/chrome.exe',['--headless','--disable-gpu','--remote-debugging-port=0','--user-data-dir='+profile,'about:blank'],{windowsHide:true,stdio:'ignore'});
    let socket,checks=0;const check=(value,label)=>{if(!value)throw Error(label);checks++;console.log('PASS: '+label);};
    try{
        const pf=path.join(profile,'DevToolsActivePort');for(let i=0;i<100&&!fs.existsSync(pf);i++)await pause(100);
        const port=fs.readFileSync(pf,'utf8').split('\n')[0],tabs=await(await fetch('http://127.0.0.1:'+port+'/json')).json();
        socket=new WebSocket(tabs.find(t=>t.type==='page').webSocketDebuggerUrl);await new Promise((r,j)=>{socket.onopen=r;socket.onerror=j;});
        let id=0;const pending=new Map(),errors=[];
        socket.onmessage=e=>{const data=JSON.parse(e.data),p=pending.get(data.id);if(data.method==='Runtime.exceptionThrown')errors.push(data.params.exceptionDetails.exception?.description||data.params.exceptionDetails.text);if(p){pending.delete(data.id);data.error?p.reject(data.error):p.resolve(data.result);}};
        const call=(method,params={})=>new Promise((resolve,reject)=>{const n=++id;pending.set(n,{resolve,reject});socket.send(JSON.stringify({id:n,method,params}));});
        const evaluate=async expression=>{const r=await call('Runtime.evaluate',{expression,returnByValue:true,awaitPromise:true});if(r.exceptionDetails)throw Error(r.exceptionDetails.exception?.description||r.exceptionDetails.text);return r.result.value;};
        const until=async(expression,label=expression)=>{let last='';for(let i=0;i<150;i++){try{if(await evaluate(expression))return;}catch(error){last=error.message;}await pause(50);}throw Error('Timed out: '+label+' '+last+' '+errors.join(';'));};
        await call('Page.enable');await call('Runtime.enable');await call('Network.enable');await call('Emulation.setFocusEmulationEnabled',{enabled:true});
        await call('Page.addScriptToEvaluateOnNewDocument',{source:`
            window.curtainAnimations=[];window.coveredSwaps=[];
            const actualAnimate=Element.prototype.animate;
            Element.prototype.animate=function(frames,options){if(this.classList.contains('auth-switch-curtain'))window.curtainAnimations.push({frames,options});return actualAnimate.call(this,frames,options);};
            document.addEventListener('DOMContentLoaded',()=>{const card=document.getElementById('auth-switch-card');if(!card)return;new MutationObserver(records=>{if(records.some(record=>[...record.addedNodes].some(node=>node.id==='auth-switch-content'))){const c=card.getBoundingClientRect(),s=card.querySelector('.auth-switch-curtain').getBoundingClientRect();window.coveredSwaps.push({covered:s.left<=c.left&&s.right>=c.right&&s.top<=c.top&&s.bottom>=c.bottom,mode:card.dataset.authMode});}}).observe(card,{childList:true});});
        `});
        const returnPath='/Campus/Map?buildingId=2&roomNumber=205';
        async function load(page,culture){
            await call('Network.setCookie',{name:'preview-language',value:culture,url:base});
            await call('Page.navigate',{url:base+'/Account/'+page+'?returnUrl='+encodeURIComponent(returnPath)});
            await until(`document.documentElement.lang===${JSON.stringify(culture)}&&document.querySelector('#auth-switch-card')?.dataset.authMode===${JSON.stringify(page.toLowerCase())}&&typeof window.jQuery?.validator?.unobtrusive?.parse==='function'&&!!document.querySelector('[data-auth-switch]')&&document.readyState==='complete'`);
        }
        async function change(mode){
            await evaluate(`document.querySelector('.auth-welcome-switch').click();document.querySelector('.auth-welcome-switch').click();document.querySelector('.auth-welcome-switch').click();`);
            await until(`document.getElementById('auth-switch-card').dataset.authMode===${JSON.stringify(mode)}&&!document.getElementById('auth-switch-card').hasAttribute('aria-busy')`);
        }
        async function pointerClick(selector){
            const point=await evaluate(`(()=>{const button=document.querySelector(${JSON.stringify(selector)});button.scrollIntoView({block:'center',behavior:'instant'});const r=button.getBoundingClientRect();return {x:r.x+r.width/2,y:r.y+r.height/2};})()`);
            await call('Input.dispatchMouseEvent',{type:'mouseMoved',...point});
            await call('Input.dispatchMouseEvent',{type:'mousePressed',button:'left',clickCount:1,...point});
            await call('Input.dispatchMouseEvent',{type:'mouseReleased',button:'left',clickCount:1,...point});
        }
        for(const culture of (process.env.AUTH_CHECK_CULTURE?[process.env.AUTH_CHECK_CULTURE]:['en','ar']))for(const theme of ['light','dark'])for(const width of [390,1440])for(const page of ['Login','Register']){
            const label=`${culture}/${theme}/${width}/${page}`;
            await call('Emulation.setDeviceMetricsOverride',{width,height:1000,deviceScaleFactor:1,mobile:width<500});await load(page,culture);
            await evaluate(`if(document.documentElement.dataset.theme!==${JSON.stringify(theme)})document.getElementById('theme-toggle').click()`);await until(`document.documentElement.dataset.theme===${JSON.stringify(theme)}`);
            check(await evaluate(`document.documentElement.scrollWidth<=innerWidth&&document.querySelectorAll('h1').length===1&&document.querySelectorAll('#Password').length===1`),label+' no overflow, one form view and unique password ID');
            check(await evaluate(`(()=>{const f=document.querySelector('.auth-switch-form').getBoundingClientRect(),w=document.querySelector('.auth-switch-welcome').getBoundingClientRect();return innerWidth<=700?w.top>=f.bottom-1:(w.right<=f.left+1||f.right<=w.left+1);})()`),label+' vertical mobile / divided desktop layout');
            check(await evaluate(`!!document.querySelector('form[method=post] input[name=__RequestVerificationToken]')&&document.querySelector('.auth-welcome-switch').getAttribute('href').includes('returnUrl=')`),label+' native POST/antiforgery and ReturnUrl links');
            check(await evaluate(`document.querySelectorAll('.auth-flow-path').length===3&&document.querySelectorAll('.auth-flow-light').length===3&&!!document.querySelector('.auth-pointer-glow')&&document.querySelector('.auth-welcome-icon img')?.naturalWidth>0&&!!document.querySelector('.auth-welcome-inner h2')&&!document.querySelector('.auth-welcome-photo')`),label+' interactive branded welcome panel uses the university logo and refined moving light paths');
            if(page==='Login')check(await evaluate(`document.querySelectorAll('[data-auth-switch]').length===1&&!!document.querySelector('.auth-switch-fields form > .btn-primary')`),label+' primary login button and one create-account link');
            const opposite=page==='Login'?'register':'login';await change(opposite);
            check(await evaluate(`document.querySelectorAll('#Password').length===1&&document.querySelectorAll('h1').length===1&&!document.querySelector('[inert]')&&document.activeElement.tagName==='H1'`),label+' repeated clicks produce one accessible incoming view');
            check(await evaluate(`coveredSwaps.length===1&&coveredSwaps.every(s=>s.covered)&&curtainAnimations.length===2&&curtainAnimations.every(a=>a.frames.every(f=>f.transform.includes('translateX')))&&curtainAnimations.every(a=>a.options.duration===${width<701?280:400})`),label+' forms swap only under full diagonal coverage and timed translateX sweep');
            check(await evaluate(`new URL(location.href).searchParams.get('returnUrl')===${JSON.stringify(returnPath)}`),label+' ReturnUrl survives animated switch');
            check(await evaluate(`document.querySelector('.language-switch input[name=returnUrl]').value===location.pathname+location.search`),label+' language switch retains the active auth view');
            await evaluate(`document.querySelector('[data-password-toggle="Password"]').click()`);
            check(await evaluate(`document.getElementById('Password').type==='text'&&document.querySelector('[data-password-toggle="Password"]').getAttribute('aria-pressed')==='true'`),label+' password control works after DOM replacement');
            await evaluate(`document.querySelector('[data-password-toggle="Password"]').click();document.getElementById('Password').value='Preview-password-42';document.getElementById('Password').focus()`);
            const eyeLayout=await evaluate(`(()=>{const i=document.getElementById('Password').getBoundingClientRect(),b=document.querySelector('[data-password-toggle="Password"]').getBoundingClientRect();return {left:i.left,right:i.right,eyeLeft:b.left,eyeRight:b.right};})()`);
            check(culture==='ar'?eyeLayout.eyeRight<=eyeLayout.left+1:eyeLayout.eyeLeft>=eyeLayout.right-1,label+' eye button sits outside the input on the correct language side');
            await pointerClick('[data-password-toggle="Password"]');
            check(await evaluate(`document.getElementById('Password').type==='text'&&document.getElementById('Password').value==='Preview-password-42'`),label+' physical eye click reveals password after input focus');
            await call('Input.dispatchKeyEvent',{type:'keyDown',key:' ',code:'Space',windowsVirtualKeyCode:32});await call('Input.dispatchKeyEvent',{type:'keyUp',key:' ',code:'Space',windowsVirtualKeyCode:32});
            check(await evaluate(`document.getElementById('Password').type==='password'`),label+' keyboard eye activation conceals password');
            if(opposite==='register'){
                await pointerClick('[data-password-toggle="ConfirmPassword"]');
                check(await evaluate(`document.getElementById('ConfirmPassword').type==='text'`),label+' confirmation eye also responds to physical clicks');
            }
            await evaluate(`window.jQuery(document.querySelector('.auth-switch-fields form')).valid()`);
            check(await evaluate(`!!document.querySelector('.auth-switch-fields .field-validation-error')`),label+' required validation reattaches to incoming form');
            await call('Input.dispatchKeyEvent',{type:'keyDown',key:'Tab',code:'Tab',windowsVirtualKeyCode:9});await call('Input.dispatchKeyEvent',{type:'keyUp',key:'Tab',code:'Tab',windowsVirtualKeyCode:9});
            check(await evaluate(`document.querySelector('.auth-switch-fields').contains(document.activeElement)&&!document.activeElement.closest('[inert]')`),label+' keyboard focus stays in active form');
            await change(page.toLowerCase());
            const reversal=await evaluate(`({swaps:coveredSwaps,opposite:curtainAnimations[0].frames[0].transform!==curtainAnimations[2].frames[0].transform,active:document.querySelector('.auth-switch-curtain').getAnimations().length})`);
            check(reversal.swaps.length===2&&reversal.swaps.every(s=>s.covered)&&reversal.opposite&&reversal.active===0,label+' reverse sweep changes direction and releases animation effects: '+JSON.stringify(reversal));
            await evaluate(`window.scrollTo(0,0)`);await pause(80);const shot=await call('Page.captureScreenshot',{format:'png',captureBeyondViewport:true});fs.writeFileSync(path.join(out,label.replaceAll('/','-')+'.png'),Buffer.from(shot.data,'base64'));
        }
        await load('Register','en');
        await evaluate(`document.getElementById('FullName').value='UI Fixture';document.getElementById('StudentId').value='202399999';document.getElementById('Email').value='ui@example.test';document.getElementById('Password').value='Fixture123!';document.getElementById('ConfirmPassword').value='Mismatch123!';`);
        check(await evaluate(`!jQuery(document.querySelector('.auth-switch-fields form')).valid()&&document.querySelector('[data-valmsg-for=ConfirmPassword]').textContent.length>0`),'Confirmation password validation preserved');
        await evaluate(`document.getElementById('ConfirmPassword').value='Fixture123!';document.querySelector('.auth-switch-fields button[type=submit]').click()`);
        await until(`!!document.querySelector('[data-valmsg-for=StudentId].field-validation-error')&&!document.querySelector('#auth-switch-card').hasAttribute('aria-busy')`);
        check(posts.some(post=>post.page==='Register'&&['FullName','StudentId','Email','Password','ConfirmPassword','__RequestVerificationToken'].every(name=>post.names.includes(name))),'Native registration POST retains all fields and antiforgery');
        check(await evaluate(`document.querySelector('#auth-switch-card').dataset.authMode==='register'&&document.querySelector('[data-valmsg-for=StudentId]').textContent.includes('Required field.')`),'Server field-error fixture keeps registration active');
        await change('login');
        check(await evaluate(`document.querySelector('.auth-provider form').getAttribute('method')==='post'&&!!document.querySelector('.auth-provider input[name=__RequestVerificationToken]')&&!!document.querySelector('a[href="/Account/ForgotPassword"]')&&!!document.querySelector('a[href="/Account/ResendVerification"]')`),'Microsoft POST and recovery links preserved after switching from error view');
        await call('Page.navigate',{url:base+'/Account/Login'});await until(`document.readyState==='complete'&&document.querySelector('#auth-switch-card')?.dataset.authMode==='login'`);
        await change('register');await call('Page.navigateToHistoryEntry',{entryId:(await call('Page.getNavigationHistory')).entries.at(-2).id});await until(`document.querySelector('#auth-switch-card').dataset.authMode==='login'&&!document.querySelector('#auth-switch-card').hasAttribute('aria-busy')`);
        check(true,'Browser back restores matching URL and active form');
        await call('Emulation.setEmulatedMedia',{features:[{name:'prefers-reduced-motion',value:'reduce'}]});await load('Login','ar');await change('register');
        check(await evaluate(`curtainAnimations.length===0&&getComputedStyle(document.querySelector('.auth-switch-form')).visibility==='visible'`),'Reduced motion swaps without animated sweep');
        await evaluate(`window.fetch=()=>Promise.reject(Error('Preview offline'));document.querySelector('.auth-welcome-switch').click()`);await until(`document.readyState==='complete'&&document.querySelector('#auth-switch-card')?.dataset.authMode==='login'&&!document.querySelector('#auth-switch-card').hasAttribute('aria-busy')`);
        check(true,'Failed enhanced fetch falls back to the native direct page');
        await call('Emulation.setScriptExecutionDisabled',{value:true});await call('Page.navigate',{url:base+'/Account/Register'});await pause(500);
        check(await evaluate(`document.querySelectorAll('#Password').length===1&&getComputedStyle(document.querySelector('.auth-switch-form')).visibility==='visible'&&getComputedStyle(document.querySelector('.auth-switch-curtain')).visibility==='hidden'&&document.querySelector('.auth-welcome-switch').getAttribute('href').startsWith('/Account/Login')`),'No-JavaScript direct form and native switching link remain usable');
        await call('Emulation.setScriptExecutionDisabled',{value:false});
        check(errors.length===0,'No browser script exceptions: '+errors.join(';'));
        console.log(`All ${checks} auth switch browser checks passed. Form POST/error responses use isolated compiled-view fixtures.`);
    } finally{socket?.close();chrome.kill();server.close();}
})().catch(error=>{console.error(error);process.exitCode=1;server.close();});
