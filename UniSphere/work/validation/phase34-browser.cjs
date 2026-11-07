const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const { spawn } = require('node:child_process');

const base = process.env.UNISPHERE_MOTION_URL;
if (!/^http:\/\/127\.0\.0\.1:\d+$/.test(base || '')) throw Error('Disposable fixture URL required');
const out = path.join(__dirname, 'phase34-screenshots');
fs.mkdirSync(out, { recursive: true });
const delay = ms => new Promise(resolve => setTimeout(resolve, ms));
const check = (value, label) => { if (!value) throw Error(label); process.stdout.write(`PASS: ${label}\n`); };

(async () => {
  const profile = fs.mkdtempSync(path.join(os.tmpdir(), 'unisphere-phase34-'));
  const chrome = spawn('C:/Program Files/Google/Chrome/Application/chrome.exe', ['--headless=new', '--disable-gpu', '--remote-debugging-port=0', '--user-data-dir=' + profile, 'about:blank'], { windowsHide: true, stdio: 'ignore' });
  let socket;
  try {
    const portFile = path.join(profile, 'DevToolsActivePort');
    for (let i = 0; i < 100 && !fs.existsSync(portFile); i++) await delay(100);
    const port = fs.readFileSync(portFile, 'utf8').split('\n')[0];
    const tabs = await (await fetch(`http://127.0.0.1:${port}/json`)).json();
    socket = new WebSocket(tabs.find(tab => tab.type === 'page').webSocketDebuggerUrl);
    await new Promise((resolve, reject) => { socket.onopen = resolve; socket.onerror = reject; });
    let id = 0;
    const pending = new Map(), errors = [];
    socket.onmessage = event => {
      const message = JSON.parse(event.data);
      if (pending.has(message.id)) { const { resolve, reject } = pending.get(message.id); pending.delete(message.id); message.error ? reject(Error(JSON.stringify(message.error))) : resolve(message.result); }
      if (message.method === 'Runtime.exceptionThrown') errors.push(message.params.exceptionDetails.exception?.description || message.params.exceptionDetails.text);
    };
    const call = (method, params = {}) => new Promise((resolve, reject) => { const key = ++id; pending.set(key, { resolve, reject }); socket.send(JSON.stringify({ id: key, method, params })); });
    const evaluate = async expression => { const result = await call('Runtime.evaluate', { expression, returnByValue: true, awaitPromise: true }); if (result.exceptionDetails) throw Error(result.exceptionDetails.exception?.description || result.exceptionDetails.text); return result.result.value; };
    const wait = async expression => { for (let i = 0; i < 150; i++) { if (await evaluate(expression)) return; await delay(100); } throw Error(`Timed out: ${expression}`); };
    await call('Page.enable'); await call('Runtime.enable'); await call('Network.enable');
    await call('Network.setExtraHTTPHeaders', { headers: { 'X-Fixture-Role': 'SuperAdmin', 'X-Fixture-User': 'reporter', 'Accept-Language': 'en' } });
    await call('Emulation.setDeviceMetricsOverride', { width: 1440, height: 900, deviceScaleFactor: 1, mobile: false });
    const navigate = async route => { await call('Page.navigate', { url: base + route }); await wait("document.readyState==='complete'"); };
    const screenshot = async name => { const result = await call('Page.captureScreenshot', { format: 'png', captureBeyondViewport: name.startsWith('profile') }); fs.writeFileSync(path.join(out, name + '.png'), Buffer.from(result.data, 'base64')); };
    const dots = () => evaluate(`(() => { const links=[...document.querySelectorAll('.site-header .primary-nav a')]; const get=name=>links.find(a=>a.textContent.includes(name)); const lost=get('Lost & Found'),maintenance=get('Maintenance'); return { lost:lost?.querySelectorAll('.nav-attention-dot').length || 0, maintenance:maintenance?.querySelectorAll('.nav-attention-dot').length || 0, lostText:lost?.querySelector('.visually-hidden')?.textContent.trim(), maintenanceText:maintenance?.querySelector('.visually-hidden')?.textContent.trim(), avatar:!!document.querySelector('.account-toggle .nav-attention-dot') }; })()`);
    const state = async (lost, maintenance) => { const response = await fetch(base + `/__motion/attention?lost=${lost}&maintenance=${maintenance}`, { method: 'POST' }); check(response.ok, `Fixture state ${lost}/${maintenance}`); await navigate('/Admin'); };
    for (const [lost, maintenance, name] of [['0','0','none'], ['1','0','lost-only'], ['0','1','maintenance-only'], ['many','1','both']]) {
      await state(lost, maintenance);
      const actual = await dots();
      check(actual.lost === (lost === '0' ? 0 : 1) && actual.maintenance === (maintenance === '0' ? 0 : 1) && !actual.avatar, `Independent count-free dots: ${name}`);
      if (lost !== '0') check(!!actual.lostText, `Accessible Lost & Found label: ${name}`);
      if (maintenance !== '0') check(!!actual.maintenanceText, `Accessible maintenance label: ${name}`);
      if (name === 'both') {
        const student = await fetch(base + '/LostAndFound', { headers: { 'X-Fixture-Role': 'Student', 'X-Fixture-User': 'reporter' } });
        const html = await student.text();
        check(student.ok && !html.includes('nav-attention-dot'), 'Student navigation does not expose admin indicators');
      }
      await screenshot(`dots-${name}`);
    }
    await state('0','0'); check((await dots()).lost === 0 && (await dots()).maintenance === 0, 'Dots clear after statuses are processed');
    await navigate('/LostAndFound/Create');
    await evaluate("void window.UniSphereFeedback.success('Report submitted successfully!', 'Your report has been recorded. You can follow it in My Reports.')");
    await wait("document.querySelector('#operation-feedback')?.dataset.state==='success'");
    await delay(700);
    await screenshot('lost-found-success-animation');
    await navigate('/Maintenance/Create');
    await evaluate(`(() => { const f=document.querySelector('#maintenance-create'); const set=(name,value)=>{ const e=f.elements[name]; e.value=value; e.dispatchEvent(new Event('input',{bubbles:true})); }; set('BuildingId', [...f.elements.BuildingId.options].find(x=>x.value).value); set('Category','1'); set('Description','Browser verified maintenance report'); set('RoomNumber','701'); f.requestSubmit(); })()`);
    try { await wait("document.querySelector('#operation-feedback')?.dataset.state==='success'"); }
    catch (error) { console.error(await evaluate("({url:location.href,status:document.querySelector('[data-processing-status]')?.textContent,invalid:[...document.querySelectorAll('#maintenance-create :invalid')].map(x=>x.name),jqueryValid:window.jQuery?.fn?.valid&&window.jQuery('#maintenance-create').valid(),errors:[...document.querySelectorAll('#maintenance-create .field-validation-error')].map(x=>x.textContent),dialog:document.querySelector('#operation-feedback')?.dataset.state,jsErrors:window.__errors})")); console.error(errors); throw error; }
    check(await evaluate("document.querySelector('#operation-feedback-title').textContent.includes('maintenance')"), 'Maintenance uses shared success dialog after save');
    await delay(700);
    await screenshot('maintenance-success-animation');
    await call('Emulation.setDeviceMetricsOverride', { width: 390, height: 844, deviceScaleFactor: 1, mobile: true });
    await navigate('/Maintenance/Create');
    await evaluate(`(() => { const f=document.querySelector('#maintenance-create'); const set=(name,value)=>{ const e=f.elements[name]; e.value=value; e.dispatchEvent(new Event('input',{bubbles:true})); }; set('BuildingId', [...f.elements.BuildingId.options].find(x=>x.value).value); set('Category','2'); set('Description','Mobile verified maintenance report'); set('RoomNumber','702'); f.requestSubmit(); })()`);
    await wait("document.querySelector('#operation-feedback')?.dataset.state==='success'");
    await delay(700);
    await screenshot('maintenance-success-mobile');
    await navigate('/Admin');
    await evaluate("document.querySelector('.navbar-toggler').click()");
    await wait("document.querySelector('#navbarSupportedContent').classList.contains('show')");
    check((await dots()).maintenance === 1, 'Maintenance dot visible in mobile menu after database save');
    await screenshot('dots-mobile-maintenance');
    await call('Emulation.setEmulatedMedia', { features: [{ name: 'prefers-reduced-motion', value: 'reduce' }] });
    await navigate('/LostAndFound/Create');
    await evaluate("void window.UniSphereFeedback.success('Report submitted successfully!', 'Your report has been recorded.')");
    await wait("document.querySelector('#operation-feedback')?.dataset.state==='success'");
    check(await evaluate("document.querySelector('.us-operation-success').getAnimations().length===0"), 'Shared success animation honors reduced motion');
    await call('Emulation.setEmulatedMedia', { features: [] });
    await navigate('/Account/Profile');
    check(await evaluate("!!document.querySelector('.profile-section-nav a[href=\"#security-password-title\"]') && !!document.querySelector('#open-change-password')"), 'Profile exposes password change in settings navigation and main panel');
    await screenshot('profile-mobile');
    await call('Emulation.setDeviceMetricsOverride', { width: 1440, height: 900, deviceScaleFactor: 1, mobile: false });
    await navigate('/Account/Profile');
    await screenshot('profile-desktop');
    check(errors.length === 0, 'No uncaught JavaScript errors: ' + errors.join('; '));
  } finally { socket?.close(); chrome.kill(); }
})().catch(error => { console.error(error); process.exitCode = 1; });
