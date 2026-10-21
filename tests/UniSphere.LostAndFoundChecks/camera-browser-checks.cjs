// Run after the disposable-database HTTP suite exports its real Razor pages.
const fs = require('node:fs'), path = require('node:path'), os = require('node:os'), http = require('node:http');
const { spawn } = require('node:child_process');
const root = path.resolve(__dirname, '../..'), output = path.join(root, 'artifacts/lost-and-found-ui');
const delay = ms => new Promise(resolve => setTimeout(resolve, ms));
(async () => {
 const server = http.createServer((req, res) => {
  const url = new URL(req.url, 'http://localhost');
  if (['/create', '/create-ar', '/legacy', '/student-cards', '/admin-cards', '/admin-details', '/admin-details-ar'].includes(url.pathname)) {
   const name = url.pathname === '/legacy' ? 'create' : url.pathname.slice(1);
   let html = fs.readFileSync(path.join(output, name + '.html'), 'utf8').replace(/file:\/\/\/[^"<>]*\/UniSphere\/wwwroot\//g, '/');
   html = html.replace(/<script src="file:[^"]*\/(BrowserChecks|CardLayoutChecks)\.js"><\/script>/g, (_, test) =>
    url.pathname === '/legacy' || url.pathname.endsWith('-cards') ? `<script src="/checks/${test}.js"></script>` : '');
   res.setHeader('Content-Type', 'text/html; charset=utf-8'); res.end(html); return;
  }
  if (['/admin-dashboard','/admin-building-form','/admin-directory'].includes(url.pathname)) {
   const page={'/admin-dashboard':'Admin-AdminDashboard-Index.html','/admin-building-form':'Admin-AdminCampus-BuildingForm.html','/admin-directory':'Admin-AdminCampusDirectory-Index.html'}[url.pathname];
   const culture=url.searchParams.get('culture')||'en';
   const html=fs.readFileSync(path.join(os.tmpdir(),'unisphere-ui-render',culture+'-'+page),'utf8');
   res.setHeader('Content-Type','text/html; charset=utf-8');res.end(html);return;
  }
  let file;
  if (url.pathname.startsWith('/checks/')) file = path.join(__dirname, path.basename(url.pathname));
  else if (url.pathname.includes('/CardImage/') || url.pathname.startsWith('/uploads/')) file = path.join(root, 'UniSphere/wwwroot/images/campus/zarqa-campus-view.jpg');
  else file = path.resolve(root, 'UniSphere/wwwroot', '.' + url.pathname);
  if (!file.startsWith(root + path.sep) || !fs.existsSync(file) || !fs.statSync(file).isFile()) { res.writeHead(404); res.end(); return; }
  res.setHeader('Content-Type', ({ '.css': 'text/css', '.js': 'text/javascript', '.jpg': 'image/jpeg' })[path.extname(file)] || 'application/octet-stream');
  res.end(fs.readFileSync(file));
 });
 await new Promise(resolve => server.listen(0, '127.0.0.1', resolve));
 const profile = fs.mkdtempSync(path.join(os.tmpdir(), 'unisphere-camera-'));
 const chrome = spawn(process.env.CHROME_PATH || 'C:/Program Files/Google/Chrome/Application/chrome.exe',
  ['--headless', '--disable-gpu', '--no-first-run', '--use-fake-ui-for-media-stream', '--use-fake-device-for-media-stream', '--remote-debugging-port=0', '--user-data-dir=' + profile, 'about:blank'], { windowsHide: true, stdio: 'ignore' });
 let socket, checks = 0;
 const check = (condition, name) => { if (!condition) throw Error(name); checks++; console.log('PASS ' + name); };
 try {
  const portFile = path.join(profile, 'DevToolsActivePort');
  for (let i = 0; i < 100 && !fs.existsSync(portFile); i++) await delay(100);
  const port = fs.readFileSync(portFile, 'utf8').split('\n')[0];
  const tabs = await (await fetch('http://127.0.0.1:' + port + '/json')).json();
  socket = new WebSocket(tabs.find(tab => tab.type === 'page').webSocketDebuggerUrl);
  await new Promise((resolve, reject) => { socket.onopen = resolve; socket.onerror = reject; });
  let id = 0; const pending = new Map();
  socket.onmessage = event => { const value = JSON.parse(event.data), promise = pending.get(value.id); if (promise) { pending.delete(value.id); value.error ? promise.reject(value.error) : promise.resolve(value.result); } };
  const call = (method, params = {}) => new Promise((resolve, reject) => { pending.set(++id, { resolve, reject }); socket.send(JSON.stringify({ id, method, params })); });
  const evaluate = async expression => { const result = await call('Runtime.evaluate', { expression, returnByValue: true, awaitPromise: true }); if (result.exceptionDetails) throw Error(result.exceptionDetails.exception?.description || result.exceptionDetails.text); return result.result.value; };
  const waitFor = async expression => { for (let i = 0; i < 300; i++) { if (await evaluate(expression)) return; await delay(100); } throw Error('Timed out: ' + expression + ' Status: ' + await evaluate('document.querySelector("[data-camera-status]")?.textContent')); };
  await call('Page.enable');
  await call('Page.addScriptToEvaluateOnNewDocument', { source: `
    window.cameraTest = { streams: [], requests: [], workers:0, deny: false, defer: false, blank:false };
    const NativeWorker=window.Worker;window.Worker=class extends NativeWorker{constructor(...args){super(...args);cameraTest.workers++;}};
    cameraTest.frame = document.createElement('canvas');cameraTest.frame.width=1280;cameraTest.frame.height=960;
    cameraTest.draw = () => {
     const c=cameraTest.frame.getContext('2d');c.fillStyle='#473522';c.fillRect(0,0,1280,960);
     if(cameraTest.blank)return;
     c.fillStyle='#dce7ea';c.beginPath();c.moveTo(200,220);c.lineTo(1080,170);c.lineTo(1100,730);c.lineTo(170,790);c.closePath();c.fill();
     c.fillStyle='#314653';c.fillRect(245,380,170,280);c.font='bold 34px sans-serif';
     c.fillText('SYNTHETIC TEST DOCUMENT',470,290);
     for(let y=390;y<690;y+=70)c.fillText('SAMPLE TEXT FOR FOCUS',480,y);
    };cameraTest.draw();
    navigator.mediaDevices.getUserMedia = async constraints => {
     cameraTest.requests.push(constraints);
     if(cameraTest.deny) throw new DOMException('Fixture denial','NotAllowedError');
     cameraTest.draw(); const stream = cameraTest.frame.captureStream(10); cameraTest.streams.push(stream);
     if(cameraTest.defer) return new Promise(resolve=>cameraTest.release=()=>resolve(stream));
     return stream;
    };
    navigator.mediaDevices.enumerateDevices = async()=>[{kind:'videoinput'},{kind:'videoinput'}];
  ` });
  const navigate = async route => {
   await call('Page.navigate', { url: 'http://127.0.0.1:' + server.address().port + route });
   await waitFor(`location.pathname===${JSON.stringify(route.split('?')[0])} && document.readyState==='complete' && !!document.getElementById('theme-toggle')`);
  };
  const click = selector => evaluate(`document.querySelector(${JSON.stringify(selector)}).click()`);
  const stopped = () => evaluate('cameraTest.streams.every(s=>s.getTracks().every(t=>t.readyState==="ended"))');
  const screenshot = async name => { await evaluate('window.scrollTo(0,0)'); await delay(350); const result = await call('Page.captureScreenshot', { format: 'png' }); fs.writeFileSync(path.join(output, name + '.png'), Buffer.from(result.data, 'base64')); };
  for (const width of [390, 768, 1440]) {
   await call('Emulation.setDeviceMetricsOverride', { width, height: 900, deviceScaleFactor: 1, mobile: width < 500 });
   for(const culture of ['en','ar']) for(const theme of ['light','dark']) {
    for(const route of ['/admin-dashboard?culture='+culture,'/admin-building-form?culture='+culture,'/admin-directory?culture='+culture,culture==='ar'?'/admin-details-ar':'/admin-details']) {
     await navigate(route);await evaluate(`document.documentElement.dataset.theme=${JSON.stringify(theme)}`);
     check(await evaluate('document.body.classList.contains("admin-workspace") && document.documentElement.scrollWidth<=innerWidth'), 'Admin layout scoped and no overflow: '+route+' '+width+' '+theme);
     if(route.startsWith('/admin-directory'))check(await evaluate('document.querySelectorAll("form[action*=CampusDirectory]").length===3'), 'Building directory retains code, faculty and alias management');
     if(route.startsWith('/admin-dashboard')) {
      check(await evaluate('document.querySelectorAll(".admin-dashboard-card").length===2 && [...document.querySelectorAll(".admin-dashboard-card")].every(card=>card.querySelectorAll("a.btn").length===1)'),'Dashboard has two focused management actions');
      if(width===390 || width===1440)await screenshot('admin-dashboard-'+culture+'-'+theme+'-'+width);
     }
     if(route.startsWith('/admin-details')) {
      const draft=await evaluate('document.querySelector("[data-contact-message]").value');
      const teams=await evaluate(`document.querySelector('a[href^="https://teams.microsoft.com/l/chat/"]').href`);
      check(new URL(teams).searchParams.get('message')===draft && draft.includes('Owner name') && (culture==='ar'?draft.startsWith('مرحباً'):draft.startsWith('Hello')), 'Teams localized draft round-trips from safely encoded link');
      await evaluate('Object.defineProperty(navigator,"clipboard",{configurable:true,value:{writeText:async text=>{window.copiedMessage=text;}}})');await click('[data-copy-message]');
      check(await evaluate('window.copiedMessage===document.querySelector("[data-contact-message]").value'),'Copy Message copies exact draft');
      await evaluate('navigator.clipboard.writeText=async()=>{throw Error("denied")}');await click('[data-copy-message]');
      check(await evaluate('document.activeElement===document.querySelector("[data-contact-message]") && document.activeElement.selectionEnd===document.activeElement.value.length'),'Clipboard denial selects message for manual copy');
      if(width===390 || width===1440)await screenshot('admin-details-'+culture+'-'+theme+'-'+width);
     }
    }
   }
   if(process.argv.includes('--admin-only'))continue;
   for (const route of ['/legacy', '/student-cards', '/admin-cards', '/admin-details']) {
    await navigate(route);
    if (route === '/legacy') { await waitFor('!!document.documentElement.dataset.browserChecks'); check(await evaluate('document.documentElement.dataset.browserChecks==="passed"'), 'Existing upload/validation browser suite at ' + width + ': ' + await evaluate('document.getElementById("browser-check-results")?.textContent')); }
    if (route.endsWith('-cards')) { await waitFor('!!document.documentElement.dataset.cardChecks'); check(await evaluate('document.documentElement.dataset.cardChecks==="passed"'), 'Existing card layout suite ' + route + ' at ' + width); }
    if (route === '/admin-details') {
     check(await evaluate('document.querySelector(".lf-detail-image").getBoundingClientRect().height<=320 && document.querySelector(".lf-detail-media").getBoundingClientRect().width<=560 && getComputedStyle(document.querySelector(".lf-detail-image")).objectFit==="contain"'), 'Admin image bounded at ' + width);
     check(await evaluate(`!!document.querySelector('a[href^="https://teams.microsoft.com/l/chat/"]') && !document.querySelector('a[href^=mailto]')`), 'Admin Teams action present without mailto');
    }
    check(await evaluate('document.documentElement.scrollWidth<=innerWidth'), 'No page overflow: ' + route + ' ' + width);
   }
   for (const culture of ['en', 'ar']) for (const theme of ['light', 'dark']) {
    await navigate(culture === 'ar' ? '/create-ar' : '/create');
    await evaluate(`document.documentElement.dataset.theme=${JSON.stringify(theme)}`);
    check(await evaluate(`document.documentElement.dir===${JSON.stringify(culture === 'ar' ? 'rtl' : 'ltr')}`), 'Actual Razor direction: ' + culture);
    for (const card of [false, true]) {
     await click(card ? '#card-yes' : '#card-no'); await click('[data-camera-open]');
     await waitFor('document.querySelector("[data-camera-video]").readyState>=2');
     check(await evaluate(`document.querySelector('[data-card-guide]').hidden===${!card}`), 'Correct camera mode: ' + card);
     check(await evaluate('!document.querySelector("[data-camera-capture]").disabled'), 'Manual capture available regardless of readiness');
     check(await evaluate('document.querySelector("[data-camera-dialog]").scrollWidth<=innerWidth'), 'Camera fits viewport ' + width);
     check(await evaluate('document.activeElement.closest("dialog")!==null'), 'Focus contained in modal');
     if (card) {
      check(await evaluate('getComputedStyle(document.querySelector("[data-card-guide]")).backgroundColor==="rgba(0, 0, 0, 0)" && document.querySelectorAll(".lf-guide-fields>div").length===3 && document.querySelector(".lf-guide-portrait").children.length===0'), 'Transparent guide; three fields; empty photo outline');
      check(await evaluate('getComputedStyle(document.querySelector(".lf-guide-brand")).opacity<1 && !document.querySelector(".lf-guide-fields").textContent.includes("Faculty")'), 'Subtle brand guides and no Faculty guide');
      const last = await evaluate('cameraTest.requests.at(-1)'); check(last.audio === false && last.video.facingMode.ideal === 'environment', 'Rear camera preferred; no microphone');
      if (width === 390 || width === 1440) await screenshot(`camera-${culture}-${theme}-${width}`);
     }
     await click('[data-camera-capture]'); await waitFor('!document.querySelector("[data-review-controls]").hidden');
     check(await stopped(), 'Tracks stop at preview');
     check(await evaluate('document.querySelector("[data-camera-preview]").src.startsWith("blob:")'), 'Preview uses in-memory Blob');
     await click('[data-camera-retake]'); await waitFor('document.querySelector("[data-camera-video]").readyState>=2');
     check(await evaluate('document.querySelector("[data-review-controls]").hidden'), 'Retake returns to live mode');
     await click('[data-camera-capture]'); await waitFor('!document.querySelector("[data-review-controls]").hidden');
     await click('[data-camera-use]');
     check(await evaluate('!document.querySelector("[data-camera-dialog]").open && new FormData(document.querySelector("[data-report-form]")).get("Image").type==="image/jpeg" && document.querySelector("[data-image-input]").files[0].size>100'), 'Accepted camera JPEG uses existing multipart Image field');
     check(await stopped(), 'Tracks stopped after acceptance');
     check(await evaluate('!document.querySelector("[data-selected-photo]").hidden'), 'Accepted photo shown on form');
    }
   }
  }
  if(process.argv.includes('--admin-only')){console.log(checks+' Admin browser checks passed.');return;}
  await navigate('/create'); await click('#card-yes');
  // Exercise actual worker detection and automatic capture with a synthetic video stream.
  await evaluate('cameraTest.blank=true;cameraTest.draw()');
  await click('[data-camera-open]'); await waitFor('document.querySelector("[data-camera-video]").readyState>=2');
  await delay(2200);
  check(await evaluate('document.querySelector("[data-review-controls]").hidden && document.querySelector("[data-camera-status]").textContent.includes("Searching")'), 'Absent card does not auto-capture');
  await evaluate('cameraTest.blank=false;cameraTest.draw()');
  await waitFor('document.querySelector("[data-corner-layer] polygon").getAttribute("points")!==""');
  check(await evaluate('getComputedStyle(document.querySelector(".lf-lock-corner")).transitionDuration!=="0s"'), 'Detected corners move with smoothing and CSS transitions');
  await waitFor('!document.querySelector("[data-review-controls]").hidden');
  const automaticPreview = await evaluate('document.querySelector("[data-camera-preview]").src');
  await delay(1600);
  check(await evaluate(`document.querySelector('[data-camera-preview]').src===${JSON.stringify(automaticPreview)}`) && await stopped(), 'Auto-capture occurs once and releases camera');
  check(await evaluate('Math.abs(document.querySelector("[data-camera-preview]").naturalWidth/document.querySelector("[data-camera-preview]").naturalHeight-1.586)<.01'), 'Automatic preview is a rectified landscape card');
  await click('[data-camera-use]');
  // Uploads must preserve the entire image and never invoke the document worker.
  await navigate('/create');await click('#card-yes');
  const uploadSynthetic = async blank => {
   await evaluate(`cameraTest.blank=${blank};cameraTest.draw();new Promise(resolve=>cameraTest.frame.toBlob(blob=>{const dt=new DataTransfer();dt.items.add(new File([blob],'document.png',{type:'image/png'}));const input=document.querySelector('[data-image-input]');input.files=dt.files;input.dispatchEvent(new Event('change',{bubbles:true}));resolve();},'image/png'))`);
  };
  await uploadSynthetic(false);await waitFor('!document.querySelector("[data-review-controls]").hidden');
  check(await evaluate('cameraTest.workers===0 && document.querySelector("[data-image-input]").files.length===0 && document.querySelector("[data-camera-preview]").naturalWidth===1280 && document.querySelector("[data-camera-preview]").naturalHeight===960'), 'Upload preserves full image and background without a detection worker');
  check(await evaluate(`(()=>{const c=document.createElement('canvas');c.width=1280;c.height=960;const x=c.getContext('2d');x.drawImage(document.querySelector('[data-camera-preview]'),0,0);const p=x.getImageData(0,0,1,1).data;return Math.abs(p[0]-71)<5 && Math.abs(p[1]-53)<5;})()`), 'Uploaded background pixels survive JPEG normalization');
  await click('[data-camera-retake]');
  check(await evaluate('!document.querySelector("[data-camera-dialog]").open && document.querySelector("[data-image-input]").files.length===0'), 'Choose Another discards unaccepted upload');
  await uploadSynthetic(false);await waitFor('!document.querySelector("[data-review-controls]").hidden');await click('[data-camera-use]');
  check(await evaluate('document.querySelector("[data-image-input]").files[0].type==="image/jpeg"'), 'Processed upload accepted as JPEG for existing OCR form');
  await uploadSynthetic(true);await waitFor('!document.querySelector("[data-review-controls]").hidden');
  check(await evaluate('cameraTest.workers===0 && document.querySelector("[data-camera-preview]").naturalWidth===1280'), 'Upload without detectable edges is accepted for preview and existing OCR');
  await click('[data-camera-close]');await evaluate('cameraTest.blank=false;cameraTest.draw()');
  await navigate('/create');await click('#card-no');await uploadSynthetic(false);
  check(await evaluate('cameraTest.workers===0 && !document.querySelector("[data-camera-dialog]").open && document.querySelector("[data-image-input]").files[0].type==="image/png"'), 'Normal upload remains unprocessed and does not open card preview');
  await click('[data-camera-open]');await waitFor('document.querySelector("[data-camera-video]").readyState>=2');await delay(1800);
  check(await evaluate('cameraTest.workers===0 && document.querySelector("[data-review-controls]").hidden'), 'Normal camera never detects or automatically captures');await click('[data-camera-close]');
  await evaluate('Object.defineProperty(window,"isSecureContext",{configurable:true,value:false});true');await click('[data-camera-open]');
  await waitFor('document.querySelector("[data-camera-status]").textContent.includes("HTTPS")');
  check(await stopped(), 'Insecure context explains HTTPS requirement and leaves camera stopped');
  await call('Emulation.setDeviceMetricsOverride',{width:844,height:390,deviceScaleFactor:1,mobile:true});
  await navigate('/create');await click('#card-yes');await click('[data-camera-open]');await waitFor('document.querySelector("[data-camera-video]").readyState>=2');
  check(await evaluate('(()=>{const s=document.querySelector("[data-camera-stage]").getBoundingClientRect(),g=document.querySelector("[data-card-guide]").getBoundingClientRect();return g.top>=s.top && g.bottom<=s.bottom && g.left>=s.left && g.right<=s.right && document.querySelector("dialog").scrollWidth<=innerWidth;})()'), 'Card guide fits short landscape camera region without overflow');
  await evaluate('document.querySelector("[data-camera-capture]").scrollIntoView({block:"center"})');
  check(await evaluate('document.querySelector("[data-camera-capture]").getBoundingClientRect().bottom<=innerHeight'), 'Landscape shutter remains reachable by dialog scrolling');await click('[data-camera-close]');
  await call('Emulation.setDeviceMetricsOverride',{width:1440,height:900,deviceScaleFactor:1,mobile:false});
  await navigate('/create'); await click('#card-yes');
  await click('[data-camera-open]'); await waitFor('document.querySelector("[data-camera-video]").readyState>=2');
  await waitFor('!document.querySelector("[data-camera-switch]").hidden'); await click('[data-camera-switch]');
  await waitFor('cameraTest.requests.length===2 && document.querySelector("[data-camera-video]").readyState>=2');
  check(await evaluate('cameraTest.streams[0].getTracks().every(t=>t.readyState==="ended") && cameraTest.requests[1].video.facingMode.ideal==="user"'), 'Camera switch releases previous tracks');
  await click('[data-camera-close]'); check(await stopped(), 'Close releases tracks');
  await evaluate('cameraTest.defer=true'); await click('[data-camera-open]'); await waitFor('typeof cameraTest.release==="function"');
  await click('[data-camera-close]'); await evaluate('cameraTest.release()'); await delay(100);
  check(await stopped(), 'Permission result arriving after close releases tracks');
  await evaluate('cameraTest.defer=false;cameraTest.deny=true'); await click('[data-camera-open]');
  await waitFor('document.querySelector("[data-camera-status]").textContent.includes("denied")');
  check(await evaluate('!document.querySelector("[data-camera-native]").hidden && !document.querySelector("[data-camera-capture]").hidden'), 'Permission denial retains fallback and manual control');
  await click('[data-camera-close]'); await evaluate('cameraTest.deny=false'); await click('[data-camera-open]');
  await waitFor('document.querySelector("[data-camera-video]").readyState>=2');
  await evaluate('document.querySelector("[data-camera-dialog]").dispatchEvent(new Event("cancel",{cancelable:true}))'); check(await stopped(), 'Cancel releases tracks');
  await click('[data-camera-open]'); await waitFor('document.querySelector("[data-camera-video]").readyState>=2');
  await evaluate('window.dispatchEvent(new Event("pagehide"))'); check(await stopped(), 'Navigation cleanup releases tracks');
  await click('[data-camera-open]'); await waitFor('document.querySelector("[data-camera-video]").readyState>=2');
  await evaluate('Object.defineProperty(document,"hidden",{configurable:true,value:true});document.dispatchEvent(new Event("visibilitychange"))');
  check(await stopped(), 'Backgrounding releases tracks');
  console.log(checks + ' camera/responsive checks passed. Screenshots: ' + output);
 } finally { socket?.close(); chrome.kill(); await new Promise(resolve => server.close(resolve)); }
})().catch(error => { console.error(error); process.exitCode = 1; });
