const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const { spawn } = require('node:child_process');

const base = process.argv[2];
if (!/^http:\/\/127\.0\.0\.1:\d+$/.test(base || '')) throw Error('Disposable fixture URL required');
const out = path.join(__dirname, 'maintenance-details-screenshots');
fs.mkdirSync(out, { recursive: true });
const delay = ms => new Promise(resolve => setTimeout(resolve, ms));

(async () => {
  const profile = fs.mkdtempSync(path.join(os.tmpdir(), 'unisphere-maintenance-detail-'));
  const chrome = spawn('C:/Program Files/Google/Chrome/Application/chrome.exe',
    ['--headless=new', '--disable-gpu', '--remote-debugging-port=0', '--user-data-dir=' + profile, 'about:blank'],
    { windowsHide: true, stdio: 'ignore' });
  let socket;
  try {
    const portFile = path.join(profile, 'DevToolsActivePort');
    let port;
    for (let i = 0; i < 100 && !port; i++) {
      try { port = fs.readFileSync(portFile, 'utf8').split('\n')[0]; }
      catch { await delay(100); }
    }
    if (!port) throw Error('Chrome DevTools did not start');
    const tabs = await (await fetch('http://127.0.0.1:' + port + '/json')).json();
    socket = new WebSocket(tabs.find(tab => tab.type === 'page').webSocketDebuggerUrl);
    await new Promise((resolve, reject) => { socket.onopen = resolve; socket.onerror = reject; });
    let id = 0;
    const pending = new Map();
    const errors = [];
    socket.onmessage = event => {
      const message = JSON.parse(event.data);
      if (pending.has(message.id)) {
        const { resolve, reject } = pending.get(message.id);
        pending.delete(message.id);
        message.error ? reject(Error(JSON.stringify(message.error))) : resolve(message.result);
      }
      if (message.method === 'Runtime.exceptionThrown') errors.push(message.params.exceptionDetails.text);
      if (message.method === 'Runtime.consoleAPICalled' && message.params.type === 'error') errors.push(message.params.args.map(x => x.value || x.description).join(' '));
    };
    const call = (method, params = {}) => new Promise((resolve, reject) => {
      const key = ++id;
      pending.set(key, { resolve, reject });
      socket.send(JSON.stringify({ id: key, method, params }));
    });
    const evaluate = async expression => {
      const result = await call('Runtime.evaluate', { expression, returnByValue: true, awaitPromise: true });
      if (result.exceptionDetails) throw Error(result.exceptionDetails.text);
      return result.result.value;
    };
    const navigate = async route => {
      await call('Page.navigate', { url: base + route });
      for (let i = 0; i < 100; i++) {
        if (await evaluate("document.readyState === 'complete'")) return;
        await delay(100);
      }
      throw Error('Navigation timeout: ' + route);
    };
    await call('Page.enable');
    await call('Runtime.enable');
    await call('Network.enable');
    await navigate('/__fixture/Student');
    const page = await (await fetch(base + '/Maintenance/Details/32', { headers: { Cookie: '' } })).status;
    console.log('Fixture available; unauthenticated status:', page);
    for (const width of [1440, 390]) {
      for (const theme of ['light', 'dark']) {
        await call('Emulation.setDeviceMetricsOverride', { width, height: width === 390 ? 844 : 900, deviceScaleFactor: 1, mobile: width === 390 });
        await evaluate("localStorage.setItem('unisphere-theme'," + JSON.stringify(theme) + ")");
        await navigate('/Maintenance/Details/32');
        await delay(350);
        const state = await evaluate("(() => ({ path: location.pathname, images: document.querySelectorAll('.maintenance-evidence-image img').length, loaded: [...document.querySelectorAll('.maintenance-evidence-image img')].every(x => x.complete && x.naturalWidth > 0), overflow: document.documentElement.scrollWidth > innerWidth + 1, main: !!document.querySelector('.maintenance-details'), timeline: !!document.querySelector('.maintenance-timeline-card') }))()");
        if (state.path !== '/Maintenance/Details/32' || state.images < 1 || !state.loaded || state.overflow || !state.main || !state.timeline) throw Error(JSON.stringify({ width, theme, state }));
        const dimensions = await evaluate("({ width: document.documentElement.scrollWidth, height: document.documentElement.scrollHeight })");
        await call('Emulation.setDeviceMetricsOverride', { width, height: Math.ceil(dimensions.height), deviceScaleFactor: 1, mobile: width === 390 });
        const shot = await call('Page.captureScreenshot', { format: 'png', captureBeyondViewport: true });
        fs.writeFileSync(path.join(out, 'maintenance-detail-' + width + '-' + theme + '.png'), Buffer.from(shot.data, 'base64'));
        console.log('PASS', width, theme, state);
      }
    }
    await call('Emulation.clearDeviceMetricsOverride');
    await navigate('/__fixture/CampusAdmin');
    await call('Network.setCookie', { name: '.AspNetCore.Culture', value: 'c=ar|uic=ar', url: base });
    for (const width of [1440, 390]) {
      await call('Emulation.setDeviceMetricsOverride', { width, height: 900, deviceScaleFactor: 1, mobile: width === 390 });
      await evaluate("localStorage.setItem('unisphere-theme','light')");
      await navigate('/Admin/Maintenance/Details/32');
      await delay(350);
      const state = await evaluate("(() => ({ path: location.pathname, dir: document.documentElement.dir, images: document.querySelectorAll('.maintenance-evidence-image img').length, loaded: [...document.querySelectorAll('.maintenance-evidence-image img')].every(x => x.complete && x.naturalWidth > 0), overflow: document.documentElement.scrollWidth > innerWidth + 1, statusForm: !!document.querySelector('.maintenance-admin-details form') }))()");
      if (state.path !== '/Admin/Maintenance/Details/32' || state.dir !== 'rtl' || state.images < 1 || !state.loaded || state.overflow || !state.statusForm) throw Error(JSON.stringify({ width, state }));
      const height = await evaluate('document.documentElement.scrollHeight');
      if (width === 390) await call('Emulation.setDeviceMetricsOverride', { width, height: Math.ceil(height), deviceScaleFactor: 1, mobile: true });
      await evaluate('scrollTo(0, 0)');
      const shot = await call('Page.captureScreenshot', { format: 'png', captureBeyondViewport: width === 390 });
      fs.writeFileSync(path.join(out, 'maintenance-admin-detail-' + width + '-ar-light.png'), Buffer.from(shot.data, 'base64'));
      console.log('PASS admin', width, state);
    }
    if (errors.length) throw Error('Browser errors: ' + errors.join('; '));
  } finally {
    socket?.close();
    chrome.kill();
  }
})().catch(error => { console.error(error); process.exitCode = 1; });
