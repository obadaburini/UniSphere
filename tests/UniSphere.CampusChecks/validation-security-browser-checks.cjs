// Exercise the shipped libraries in Chrome with artificial messages, without application startup.
const fs = require('node:fs'), path = require('node:path'), os = require('node:os');
const { pathToFileURL } = require('node:url');
const { spawnSync } = require('node:child_process');
const root = path.resolve(__dirname, '../..'), scratch = fs.mkdtempSync(path.join(os.tmpdir(), 'unisphere-validation-security-'));
const source = p => pathToFileURL(path.join(root, 'UniSphere/wwwroot', p)).href;
const scripts = ['lib/jquery/dist/jquery.min.js', 'lib/jquery-validation/dist/jquery.validate.min.js',
    'js/validation-security.js', 'lib/jquery-validation-unobtrusive/jquery.validate.unobtrusive.min.js'];
const html = `<!doctype html><html><meta charset="utf-8"><body>
<form id="probe"><input id="field" name="field" data-val="true" data-val-required="Required field."><span data-valmsg-for="field" data-valmsg-replace="true"></span></form>
${scripts.map(p => `<script src="${source(p)}"></script>`).join('')}
<pre id="results"></pre><script>
let checks=0; const check=(v,label)=>{if(!v)throw Error(label);checks++;};
try {
    check($.validator.defaults.escapeHtml===true,'HTML escaping must be enabled before unobtrusive parsing');
    $.validator.unobtrusive.parse(document);
    const form=$('#probe'), input=$('#field'), validator=form.validate();
    validator.settings.ignore='';
    check(form.valid()===false,'Empty required field rejected');
    check(document.querySelector('[data-valmsg-for]').textContent.includes('Required field.'),'Normal required message preserved');
    input.val('Valid value'); check(form.valid()===true,'Valid form accepted');
    validator.showErrors({field:'<img src="missing-test-image" onerror="document.body.dataset.executed=String(1)">'});
    check(!document.querySelector('[data-valmsg-for] img'),'Dynamic message cannot create an HTML element');
    check(document.querySelector('[data-valmsg-for]').textContent.includes('<img'),'Message is displayed as text');
    validator.showErrors({field:'<svg onload="document.body.dataset.executed=String(1)">'});
    check(!document.querySelector('[data-valmsg-for] svg'),'Updating an existing label also escapes markup');
    validator.resetForm(); input.val('Valid again'); check(form.valid()===true,'Normal validation recovers after custom errors');
    setTimeout(()=>{try { check(!document.body.dataset.executed,'No error handler executed'); document.getElementById('results').textContent='PASS '+checks; }
        catch(e){document.getElementById('results').textContent='FAIL '+e.message;}},100);
} catch(e) { document.getElementById('results').textContent='FAIL '+e.message; }
</script></body></html>`;
const file = path.join(scratch, 'probe.html'); fs.writeFileSync(file, html);
const result = spawnSync(process.env.CHROME_PATH || 'C:/Program Files/Google/Chrome/Application/chrome.exe',
    ['--headless', '--disable-gpu', '--no-first-run', '--allow-file-access-from-files', '--virtual-time-budget=1000',
        '--user-data-dir=' + path.join(scratch, 'profile'), '--dump-dom', pathToFileURL(file).href],
    { encoding: 'utf8', windowsHide: true, timeout: 30000, maxBuffer: 5 * 1024 * 1024 });
if (result.error) throw result.error;
const match = result.stdout.match(/<pre id="results">(PASS \d+|FAIL [^<]*)<\/pre>/);
if (result.status !== 0 || !match || !match[1].startsWith('PASS')) throw Error(match?.[1] || 'Browser probe did not complete');
console.log(match[1] + ' validation browser checks; required fields, unobtrusive validation and HTML escaping work.');
