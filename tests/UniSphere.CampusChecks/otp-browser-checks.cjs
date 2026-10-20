// Run --ui-render first. This serves fixture Razor HTML, never the real auth backend.
// Actual browser + bundled jQuery Validation reproduce the original anchor defect.
const fs = require('node:fs'), path = require('node:path'), os = require('node:os');
const http = require('node:http'), {spawn} = require('node:child_process');
const root = path.resolve(__dirname, '../..'), renders = path.join(os.tmpdir(), 'unisphere-ui-render');
const delay = ms => new Promise(resolve => setTimeout(resolve, ms));
(async () => {
  const server = http.createServer((req, res) => {
    if(req.method !== 'GET') { res.writeHead(405); res.end(); return; }
    const url = new URL(req.url, 'http://fixture.local');
    const match = /^\/(en|ar)\/(VerifyEmail|VerifyResetCode|Login|Register)$/.exec(url.pathname);
    const file = match ? path.join(renders, `${match[1]}-Anonymous-Account-${match[2]}.html`)
      : path.resolve(root, 'UniSphere/wwwroot', '.' + decodeURIComponent(url.pathname));
    if(!match && !file.startsWith(path.join(root, 'UniSphere/wwwroot') + path.sep)) {res.writeHead(404);res.end();return;}
    if(!fs.existsSync(file)) {res.writeHead(404);res.end();return;}
    res.setHeader('Content-Type', match ? 'text/html; charset=utf-8' : file.endsWith('.js') ? 'text/javascript' : 'text/css');
    res.end(fs.readFileSync(file));
  });
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve));
  const profile = fs.mkdtempSync(path.join(os.tmpdir(), 'unisphere-otp-browser-'));
  const chrome = spawn(process.env.CHROME_PATH || 'C:/Program Files/Google/Chrome/Application/chrome.exe',
    ['--headless', '--disable-gpu', '--no-first-run', '--remote-debugging-port=0', '--user-data-dir=' + profile, 'about:blank'], {windowsHide:true, stdio:'ignore'});
  let socket, checks = 0;
  function check(ok, label) {if(!ok) throw Error(label); console.log('PASS: '+label); checks++;}
  try {
    const portFile = path.join(profile, 'DevToolsActivePort'); let port;
    for(let i=0;i<100&&!port;i++){try{const p=fs.readFileSync(portFile,'utf8').split('\n')[0];if(/^\d+$/.test(p))port=p;}catch{}if(!port)await delay(100);}
    if(!port)throw Error('Chrome did not start');
    const tabs = await (await fetch(`http://127.0.0.1:${port}/json`)).json();
    socket = new WebSocket(tabs.find(tab=>tab.type==='page').webSocketDebuggerUrl);
    await new Promise((resolve,reject)=>{socket.onopen=resolve;socket.onerror=reject;});
    let id=0;const pending=new Map();socket.onmessage=event=>{const d=JSON.parse(event.data),p=pending.get(d.id);if(p){pending.delete(d.id);d.error?p.reject(d.error):p.resolve(d.result);}};
    const call=(method,params={})=>new Promise((resolve,reject)=>{pending.set(++id,{resolve,reject});socket.send(JSON.stringify({id,method,params}));});
    const evaluate=async expression=>{const r=await call('Runtime.evaluate',{expression,returnByValue:true,awaitPromise:true});if(r.exceptionDetails)throw Error(r.exceptionDetails.exception?.description);return r.result.value;};
    await call('Network.enable');
    await call('Network.setBlockedURLs',{urls:['https://*']});
    for(const lang of ['en','ar'])for(const page of ['VerifyEmail','VerifyResetCode']) {
      await call('Page.navigate',{url:`http://127.0.0.1:${server.address().port}/${lang}/${page}`});
      let ready=false;for(let i=0;i<100&&!ready;i++){ready=await evaluate(`!!(window.jQuery && jQuery.validator && document.querySelector('#Code') && jQuery(document.getElementById('Code').form).data('validator'))`);if(!ready)await delay(50);}
      check(ready,`${lang}/${page}: actual unobtrusive validator loaded`);
      await evaluate(`document.getElementById('Identifier').value='12345678';`);
      for(const [value,expected,label] of [['123456',true,'six digits'],['012345',true,'leading zero'],['000000',true,'all zero digits'],['12345',false,'five digits'],['1234567',false,'seven digits'],['12a456',false,'letters'],[' 12345',false,'whitespace'],['',false,'empty']]) {
        const result=await evaluate(`(()=>{const field=document.getElementById('Code');field.value=${JSON.stringify(value)};return jQuery(field).valid();})()`);
        check(result===expected,`${lang}/${page}: ${label} ${expected?'accepted':'rejected'}`);
      }
      check(await evaluate(`(()=>{const field=document.getElementById('Code');field.value='123456';const validator=jQuery(field.form).data('validator');return !jQuery.validator.methods.regex.call(validator,field.value,field,'\\\\A[0-9]{6}\\\\z') && jQuery(field.form).valid();})()`),`${lang}/${page}: old .NET anchors rejected valid input; repaired form accepts it`);
      check(await evaluate(`(()=>{const form=document.getElementById('Code').form;let submitted=false;form.addEventListener('submit',event=>{event.preventDefault();submitted=jQuery(form).valid();},{once:true});form.requestSubmit();return submitted;})()`),`${lang}/${page}: valid code passes submit validation without a backend request`);
    }
    for(const lang of ['en','ar'])for(const page of ['Login','Register']) {
      await call('Page.navigate',{url:`http://127.0.0.1:${server.address().port}/${lang}/${page}`});
      let found=false;for(let i=0;i<100&&!found;i++){found=await evaluate(`Array.from(document.querySelectorAll('a')).some(a=>a.getAttribute('href')==='/Account/ResendVerification' && a.textContent.trim()===${JSON.stringify(lang==='ar'?'تفعيل الحساب':'Activate account')})`);if(!found)await delay(50);}
      check(found,`${lang}/${page}: account activation link available`);
    }
    console.log(`All ${checks} OTP browser checks passed. No emails sent and no real auth backend contacted.`);
  } finally {
    socket?.close();chrome.kill();await new Promise(resolve=>server.close(resolve));
  }
})().catch(error=>{console.error(error);process.exitCode=1;});
