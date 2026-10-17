const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),http=require('node:http'),{spawn}=require('node:child_process');
const root=path.resolve(__dirname,'../..'),renders=path.join(os.tmpdir(),'unisphere-ui-render');
const delay=ms=>new Promise(r=>setTimeout(r,ms));
(async()=>{
 const server=http.createServer((req,res)=>{
  const url=new URL(req.url,'http://localhost'),lang=url.searchParams.get('culture')==='ar'?'ar':'en';
  const page={'/Account/LoginUnverified':'Anonymous-Account-LoginUnverified','/Account/RegisterUnverified':'Anonymous-Account-RegisterUnverified','/Account/Login':'Anonymous-Account-Login','/Account/Register':'Anonymous-Account-Register','/Account/ForgotPassword':'Anonymous-Account-ForgotPassword','/Account/ResendVerification':'Anonymous-Account-ResendVerification','/Account/ResetPassword':'Anonymous-Account-ResetPassword','/Account/AuthNotice':'Anonymous-Account-AuthNotice','/Account/VerifyEmail':'Anonymous-Account-VerifyEmail','/Account/VerifyResetCode':'Anonymous-Account-VerifyResetCode','/Admin/Dashboard':'Admin-AdminDashboard-Index','/Admin/LostAndFound':'Admin-AdminLostAndFound-Index','/':'Anonymous-Home-Index','/Campus/Directory':'Student-Campus-Directory','/Campus/Map':'Student-Campus-Map','/LostAndFound':'Student-LostAndFound-Index'}[url.pathname];
  const file=page?path.join(renders,`${lang}-${page}.html`):path.join(root,'UniSphere/wwwroot',decodeURIComponent(url.pathname));
  if(!fs.existsSync(file)){res.writeHead(404);res.end();return;}
  res.setHeader('Content-Type',page?'text/html; charset=utf-8':file.endsWith('.js')?'text/javascript':file.endsWith('.css')?'text/css':'application/octet-stream');res.end(fs.readFileSync(file));
 });
 await new Promise(r=>server.listen(0,'127.0.0.1',r));
 const directory=fs.mkdtempSync(path.join(os.tmpdir(),'unisphere-platform-browser-'));
 const chrome=spawn(process.env.CHROME_PATH||'C:/Program Files/Google/Chrome/Application/chrome.exe',['--headless','--disable-gpu','--no-first-run','--remote-debugging-port=0','--user-data-dir='+directory,'about:blank'],{windowsHide:true,stdio:'ignore'});
 let socket,checks=0;
 try{
  const portFile=path.join(directory,'DevToolsActivePort');for(let i=0;i<100&&!fs.existsSync(portFile);i++)await delay(100);
  let port;
  for(let i=0;i<100&&!port;i++){try{const candidate=fs.readFileSync(portFile,'utf8').split('\n')[0];if(/^\d+$/.test(candidate))port=candidate;}catch{}if(!port)await delay(100);}
  if(!port)throw Error('Chrome debugging port did not become readable');
  const tabs=await(await fetch(`http://127.0.0.1:${port}/json`)).json();
  socket=new WebSocket(tabs.find(t=>t.type==='page').webSocketDebuggerUrl);await new Promise((r,j)=>{socket.onopen=r;socket.onerror=j});
  let id=0;const pending=new Map();socket.onmessage=e=>{const d=JSON.parse(e.data),p=pending.get(d.id);if(p){pending.delete(d.id);d.error?p.reject(d.error):p.resolve(d.result)}};
  const call=(method,params={})=>new Promise((r,j)=>{pending.set(++id,{resolve:r,reject:j});socket.send(JSON.stringify({id,method,params}))});
  const evaluate=async expression=>{const r=await call('Runtime.evaluate',{expression,returnByValue:true,awaitPromise:true});if(r.exceptionDetails)throw Error(r.exceptionDetails.exception?.description);return r.result.value};
  function check(ok,name){if(!ok)throw Error(name);console.log('PASS: '+name);checks++;}
  const screenshots=path.join(os.tmpdir(),'unisphere-polish-preview');fs.mkdirSync(screenshots,{recursive:true});
  async function capture(name,width,lang,theme) {
   if(process.env.PLATFORM_SCREENSHOTS!=='1')return;
   await delay(250);
   const result=await call('Page.captureScreenshot',{format:'png',captureBeyondViewport:false});
   fs.writeFileSync(path.join(screenshots,`${name}-${width}-${lang}-${theme}.png`),Buffer.from(result.data,'base64'));
  }
  for(const width of [1440,390])for(const lang of ['en','ar'])for(const theme of ['light','dark']){
   await call('Emulation.setDeviceMetricsOverride',{width,height:1000,deviceScaleFactor:1,mobile:width===390});
   for(const page of ['Login','Register','LoginUnverified','RegisterUnverified','ForgotPassword','ResendVerification','ResetPassword','AuthNotice','VerifyEmail','VerifyResetCode']){
    await call('Page.navigate',{url:`http://127.0.0.1:${server.address().port}/Account/${page}?culture=${lang}`});
    for(let i=0;i<100;i++){if(await evaluate('!!window.uiText && document.readyState === "complete"'))break;await delay(50);}
    await evaluate(`document.documentElement.dataset.theme=${JSON.stringify(theme)};document.documentElement.style.colorScheme=${JSON.stringify(theme)};`);
    await capture(page,width,lang,theme);
    if(page.endsWith('Unverified')) {
     check(await evaluate(`!!document.querySelector('.verification-recovery a[href="/Account/ResendVerification?identifier=202301895"]')`),page+' prefilled resend action visible');
     check(await evaluate(`document.querySelector('.verification-recovery a').textContent.trim()==='${lang==='ar'?'إرسال رمز تفعيل جديد':'Send New Verification Code'}'`),page+' resend action localized');
     check(await evaluate(`document.querySelector('[role="alert"]').textContent.includes('${lang==='ar'?(page==='LoginUnverified'?'حسابك غير مفعّل بعد.':'يوجد حساب بهذا الرقم الجامعي'): (page==='LoginUnverified'?'Your account has not been verified yet.':'An account already exists for this Student ID')}')`),page+' localized explanation visible');
    }
    if(['Login','Register','ForgotPassword'].includes(page)) {
     const expected=page==='Register'||page==='VerificationRequested'?'/Account/ResendVerification':page==='ResetRequested'?'/Account/ForgotPassword':null;
     check(await evaluate(expected?`!!document.querySelector('a[href="${expected}"]:not(.btn-primary)')`:`!document.querySelector('a[href="/Account/ResendVerification"]') && !!document.querySelector('a[href="/Account/${page==='Login'?'ForgotPassword':'Login'}"]')`),page+' contextual secondary retry navigation');
    }
    for(const field of ['Register','ResetPassword'].includes(page)?['Password','ConfirmPassword']:page==='Login'?['Password']:[]){
     await evaluate(`document.getElementById('${field}').value='Password123!';document.querySelector('[data-password-toggle="${field}"]').focus();`);
     await call('Page.bringToFront');
     await call('Input.dispatchKeyEvent',{type:'rawKeyDown',key:' ',code:'Space',windowsVirtualKeyCode:32});await call('Input.dispatchKeyEvent',{type:'keyUp',key:' ',code:'Space',windowsVirtualKeyCode:32});
     if(await evaluate(`document.getElementById('${field}').type`) !== 'text') console.log(await evaluate(`JSON.stringify({type:document.getElementById('${field}').type,focus:document.activeElement?.outerHTML,resources:performance.getEntriesByType('resource').filter(r=>r.name.includes('account-password')).map(r=>({url:r.name,size:r.transferSize}))})`));
     check(await evaluate(`document.getElementById('${field}').type==='text' && document.querySelector('[data-password-toggle="${field}"]').getAttribute('aria-pressed')==='true'`),`${width}px ${lang} ${theme} ${page} ${field} keyboard reveal`);
     await evaluate(`document.querySelector('[data-password-toggle="${field}"]').click()`);
     check(await evaluate(`document.getElementById('${field}').type==='password' && document.getElementById('${field}').value==='Password123!'`),'Hide keeps password value and validation field');
    }
    check(await evaluate(`document.documentElement.dir==='${lang==='ar'?'rtl':'ltr'}' && document.documentElement.scrollWidth <= innerWidth+2`),`${page} ${lang} ${theme} ${width}px direction and no horizontal overflow`);
    check(await evaluate('!!document.getElementById("theme-toggle") && !!document.querySelector(".language-switch") && !!document.querySelector(".account-benefits .bi-briefcase")'),'Shared controls and Lost & Found panel visible');
    check(await evaluate('!document.querySelector(".site-header, .navbar") && document.querySelectorAll("#theme-toggle").length===1'),'Auth has no global navbar or duplicate controls');
    if(page==='Register'){
     check(await evaluate(`document.getElementById('StudentId').value='123x';!document.getElementById('StudentId').checkValidity()`),'Nonnumeric Student ID fails browser validation');
     check(await evaluate(`document.getElementById('StudentId').value='202301183';document.getElementById('StudentId').checkValidity() && !!document.querySelector('input[name="Email"]') && !document.getElementById('student-email-suffix')`),'Numeric StudentId and separate email have no fixed domain suffix');
     check(await evaluate(`document.getElementById('Email').value='student@example.com';document.getElementById('Email').checkValidity()`),'Entered real email accepted');
    }
    if(['Login','ForgotPassword','ResendVerification'].includes(page)){
     check(await evaluate(`document.getElementById('Identifier').value='202301183';document.getElementById('Identifier').checkValidity()`),'Numeric student identifier accepted');
     check(await evaluate(`document.getElementById('Identifier').value='student@example.com';document.getElementById('Identifier').checkValidity()`),'Email identifier accepted');
    }
    if(['VerifyEmail','VerifyResetCode'].includes(page)){
     check(await evaluate(`document.getElementById('Code').value='012345';document.getElementById('Code').checkValidity() && document.getElementById('Code').value==='012345'`),'Complete OTP paste preserves leading zero');
     check(await evaluate(`document.getElementById('Code').value='12345';!document.getElementById('Code').checkValidity()`),'Short OTP rejected');
     check(await evaluate(`document.querySelectorAll('form:not(.language-switch) input[name="__RequestVerificationToken"]').length===1 && document.getElementById('Code').getAttribute('inputmode')==='numeric' && !!document.querySelector('button[formaction][formnovalidate]')`),'OTP verification and resend share antiforgery and current identifier');
    }
   }
   for(const path of ['/', '/Campus/Directory', '/Campus/Map', '/LostAndFound', '/Admin/Dashboard']) {
    await call('Page.navigate',{url:`http://127.0.0.1:${server.address().port}${path}?culture=${lang}`});
    for(let i=0;i<100;i++){if(await evaluate('document.readyState === "complete" && !!window.uiText'))break;await delay(50);}
    await evaluate(`document.documentElement.dataset.theme=${JSON.stringify(theme)}`);
    await capture(path.replaceAll('/','-')||'Home',width,lang,theme);
    check(await evaluate('document.documentElement.scrollWidth <= innerWidth+2'),`${path} ${lang} ${theme} ${width}px no overflow`);
    if(path==='/Admin/Dashboard')check(await evaluate('(()=>{const a=[...document.querySelectorAll(".admin-campus-actions a")],t=a[0].getBoundingClientRect(),b=a[1].getBoundingClientRect();return a[0].getAttribute("href")==="/Admin/Campus" && a[1].getAttribute("href").includes("manageRoutes=true") && b.top>t.bottom && Math.abs(t.left-b.left)<1 && Math.abs(t.width-b.width)<1;})()'),'Campus Management above Manage Routes with equal aligned widths');
   }
  }
  for(const saved of ['dark','light']) {
   await evaluate(`localStorage.setItem('unisphere-theme','${saved}')`);
   for(const path of ['/Account/Login','/Account/Register','/','/Campus/Directory','/Campus/Map','/LostAndFound','/Admin/Dashboard']) {
    await call('Page.navigate',{url:`http://127.0.0.1:${server.address().port}${path}`});
    for(let i=0;i<100;i++){if(await evaluate('document.readyState === "complete" && !!window.uiText'))break;await delay(50);}
    check(await evaluate(`document.documentElement.dataset.theme==='${saved}'`),`Saved ${saved} retained on ${path}`);
   }
  }
  console.log(`${checks} platform browser checks passed.`);
 }finally{socket?.close();chrome.kill();await new Promise(r=>server.close(r));}
})().catch(e=>{console.error(e);process.exitCode=1});
