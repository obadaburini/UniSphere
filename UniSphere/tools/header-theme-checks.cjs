const assert = require('node:assert/strict'), fs = require('node:fs'), vm = require('node:vm'), path = require('node:path');
let checks = 0;
function fixture(hour, saved, blocked = false) {
    let currentHour = hour, interval;
    const root = { dataset: {}, style: {} }, attributes = {}, listeners = {}, icon = {};
    const button = { dataset: { lightLabel: 'Light mode', darkLabel: 'Dark mode' }, setAttribute: (k, v) => attributes[k] = v,
        getAttribute: k => attributes[k], querySelector: () => icon, addEventListener: (k, fn) => listeners[k] = fn };
    const storage = { value: saved, getItem() { if (blocked) throw Error('blocked'); return this.value; }, setItem(k, v) { if (blocked) throw Error('blocked'); this.value = v; } };
    const context = vm.createContext({ Date: class { getHours() { return currentHour; } }, localStorage: storage,
        document: { documentElement: root, getElementById: id => id === 'theme-toggle' ? button : { textContent: '{}' } },
        window: { dispatchEvent() {}, addEventListener: (k, fn) => listeners[k] = fn }, CustomEvent: class {}, setInterval: fn => interval = fn });
    const run = name => vm.runInContext(fs.readFileSync(path.join(__dirname, '../wwwroot/js/', name), 'utf8'), context);
    run('theme-init.js'); run('preferences.js');
    return { root, attributes, storage, icon, listeners, tick: h => { currentHour = h; interval(); } };
}
const check = (a, b) => { assert.equal(a, b); checks++; };
for (const [hour, expected] of [[0, 'dark'], [5, 'dark'], [6, 'light'], [17, 'light'], [18, 'dark'], [23, 'dark']]) {
    const f = fixture(hour, null); check(f.root.dataset.theme, expected); check(f.icon.className, expected === 'dark' ? 'bi bi-moon-stars' : 'bi bi-sun');
}
let f = fixture(5, null); f.tick(6); check(f.root.dataset.theme, 'light'); f.tick(18); check(f.root.dataset.theme, 'dark');
f = fixture(12, null); f.listeners.click(); check(f.storage.value, 'dark'); check(f.attributes['aria-label'], 'Light mode');
f.tick(13); check(f.root.dataset.theme, 'dark'); check(fixture(12, f.storage.value).root.dataset.theme, 'dark');
f.listeners.click(); check(f.storage.value, 'light'); check(f.attributes['aria-label'], 'Dark mode'); f.tick(23); check(f.root.dataset.theme, 'light');
f = fixture(12, null, true); f.listeners.click(); f.tick(13); check(f.root.dataset.theme, 'dark');
f.listeners.storage({ key: 'unisphere-theme', newValue: 'light' }); check(f.root.dataset.theme, 'light');
f.listeners.storage({ key: 'unisphere-theme', newValue: null }); check(f.root.dataset.theme, 'light');
console.log(`${checks} clock boundary, persistence, storage and accessible theme checks passed.`);
