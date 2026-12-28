const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const { spawn } = require('node:child_process');

const base = process.env.UNISPHERE_MOTION_URL;
if (!/^http:\/\/127\.0\.0\.1:\d+$/.test(base || '')) throw Error('Disposable fixture URL required');
const out = path.join(__dirname, 'dashboard-separation-screenshots');
fs.mkdirSync(out, { recursive: true });
const delay = ms => new Promise(resolve => setTimeout(resolve, ms));

(async () => {
  const profile = fs.mkdtempSync(path.join(os.tmpdir(), 'unisphere-dashboard-check-'));
  const chrome = spawn('C:/Program Files/Google/Chrome/Application/chrome.exe', [
    '--headless=new', '--disable-gpu', '--remote-debugging-port=0',
    '--user-data-dir=' + profile, 'about:blank'
  ], { windowsHide: true, stdio: 'ignore' });
  let socket;
  try {
    const portFile = path.join(profile, 'DevToolsActivePort');
    for (let i = 0; i < 100 && !fs.existsSync(portFile); i++) await delay(100);
    const port = fs.readFileSync(portFile, 'utf8').split('\n')[0];
    const tabs = await (await fetch(`http://127.0.0.1:${port}/json`)).json();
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
      if (message.method === 'Runtime.exceptionThrown') errors.push(message.params.exceptionDetails.exception?.description || message.params.exceptionDetails.text);
    };
    const call = (method, params = {}) => new Promise((resolve, reject) => {
      const key = ++id;
      pending.set(key, { resolve, reject });
      socket.send(JSON.stringify({ id: key, method, params }));
    });
    const evaluate = async expression => {
      const result = await call('Runtime.evaluate', { expression, returnByValue: true, awaitPromise: true });
      if (result.exceptionDetails) throw Error(result.exceptionDetails.exception?.description || result.exceptionDetails.text);
      return result.result.value;
    };
    const check = (value, label) => { if (!value) throw Error(label); process.stdout.write(`PASS: ${label}\n`); };
    const wait = async expression => {
      for (let i = 0; i < 100; i++) { if (await evaluate(expression)) return; await delay(100); }
      throw Error(`Timed out: ${expression}`);
    };
    await call('Page.enable');
    await call('Runtime.enable');
    await call('Network.enable');
    await call('Network.setExtraHTTPHeaders', { headers: { 'X-Fixture-Role': 'SuperAdmin', 'X-Fixture-User': 'reporter', 'Accept-Language': 'ar' } });
    const navigate = async route => {
      await call('Page.navigate', { url: base + route });
      await wait("document.readyState==='complete'");
    };
    let currentWidth = 1440;
    const screenshot = async name => {
      const result = await call('Page.captureScreenshot', { format: 'png', captureBeyondViewport: currentWidth < 600 });
      fs.writeFileSync(path.join(out, name + '.png'), Buffer.from(result.data, 'base64'));
    };
    let maintenanceLink;
    for (const width of [1440, 390]) for (const theme of ['light', 'dark']) {
      currentWidth = width;
      await call('Emulation.setDeviceMetricsOverride', { width, height: width === 390 ? 844 : 1000, deviceScaleFactor: 1, mobile: width === 390 });
      await call('Page.addScriptToEvaluateOnNewDocument', { source: `localStorage.setItem('unisphere-theme','${theme}')` });
      await navigate('/Admin');
      await wait("!!document.querySelector('.dashboard-v2')");
      await delay(250);
      const dashboard = await evaluate(`(() => {
        const lost = document.querySelector('.dash-latest');
        const maintenance = document.querySelector('.dash-notifications');
        return {
          lostTitle: lost?.querySelector('h2')?.textContent.trim(),
          maintenanceTitle: maintenance?.querySelector('h2')?.textContent.trim(),
          lostLinks: [...lost.querySelectorAll('li a')].map(a => a.getAttribute('href')),
          maintenanceLinks: [...maintenance.querySelectorAll('li a')].map(a => a.getAttribute('href')),
          lostTimes: [...lost.querySelectorAll('li time')].map(t => t.dateTime),
          maintenanceTimes: [...maintenance.querySelectorAll('li time')].map(t => t.dateTime),
          headerRadius: getComputedStyle(document.querySelector('.site-header')).borderRadius,
          headerBlur: getComputedStyle(document.querySelector('.site-header')).backdropFilter,
          bell: !!document.querySelector('.site-header .bi-bell,[data-notification-count]'),
          overflow: document.documentElement.scrollWidth > innerWidth + 1,
          cursor: getComputedStyle(document.body).cursor
        };
      })()`);
      check(dashboard.lostTitle.includes('المفقودات والموجودات') && dashboard.maintenanceTitle.includes('الصيانة'), `Section labels ${width}/${theme}`);
      check(dashboard.lostLinks.length >= 2 && dashboard.lostLinks.every(x => x.includes('/Admin/LostAndFound/Details/')), `Lost and found only ${width}/${theme}`);
      check(dashboard.maintenanceLinks.length >= 1 && dashboard.maintenanceLinks.every(x => x.includes('/Admin/Maintenance/Details/')), `Maintenance only ${width}/${theme}`);
      check(JSON.stringify(dashboard.lostTimes) === JSON.stringify([...dashboard.lostTimes].sort().reverse()) && JSON.stringify(dashboard.maintenanceTimes) === JSON.stringify([...dashboard.maintenanceTimes].sort().reverse()), `Newest first ${width}/${theme}`);
      check(!dashboard.bell && !dashboard.overflow && dashboard.headerRadius !== '0px' && dashboard.headerBlur !== 'none' && dashboard.cursor !== 'none', `Header, cursor and viewport ${width}/${theme}`);
      if (width === 1440 && theme === 'light') {
        maintenanceLink = dashboard.maintenanceLinks[0];
        for (const link of [...dashboard.lostLinks, ...dashboard.maintenanceLinks]) {
          const response = await fetch(base + link, { headers: { 'X-Fixture-Role': 'SuperAdmin', 'X-Fixture-User': 'reporter' }, redirect: 'manual' });
          check(response.status === 200, `Details route ${link}`);
        }
        const denied = await fetch(base + '/Admin', { headers: { 'X-Fixture-Role': 'Student', 'X-Fixture-User': 'reporter' }, redirect: 'manual' });
        check(denied.status === 403 || denied.status === 302, 'Dashboard requires admin role');
      }
      await screenshot(`after-dashboard-${width}-${theme}`);
      if (width === 390) {
        await evaluate("document.querySelector('.navbar-toggler').click()");
        await wait("document.querySelector('#navbarSupportedContent').classList.contains('show')");
        check(await evaluate("!!document.querySelector('#navbarSupportedContent .account-toggle')"), `Mobile navigation opens ${theme}`);
      } else {
        await evaluate("document.querySelector('#account-toggle').click()");
        await wait("document.querySelector('#account-card').classList.contains('show')");
        check(await evaluate("!!document.querySelector('#account-card a[href*=Profile]')"), `Account menu opens ${theme}`);
      }
    }
    await call('Emulation.setDeviceMetricsOverride', { width: 1440, height: 1000, deviceScaleFactor: 1, mobile: false });
    currentWidth = 1440;
    await navigate(maintenanceLink);
    check(await evaluate("!!document.querySelector('.maintenance-admin-details') && !document.querySelector('#maintenance-note-heading')"), 'Maintenance details are compact and note form removed');
    await screenshot('after-maintenance-details');
    await navigate('/Account/Profile');
    check(await evaluate("!!document.querySelector('.profile-main > .profile-password #open-change-password')"), 'Password change action is prominent in profile');
    await screenshot('after-profile');
    check(errors.length === 0, 'No uncaught JavaScript exceptions: ' + errors.join('; '));
  } finally { socket?.close(); chrome.kill(); }
})().catch(error => { console.error(error); process.exitCode = 1; });
