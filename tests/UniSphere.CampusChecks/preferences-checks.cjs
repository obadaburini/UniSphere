// Isolated checks for first-visit preference behavior and storage restrictions.
const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const path = require('node:path');
const source = name => fs.readFileSync(path.join(__dirname, '../../UniSphere/wwwroot/js', name), 'utf8');
function fixture(saved, dark, blocked = false) {
    const root = { dataset: {}, style: {} }, listeners = {}, media = {}, attributes = {};
    const storage = { value: saved, getItem() { if (blocked) throw Error('denied'); return this.value; }, setItem(_, value) { if (blocked) throw Error('denied'); this.value = value; } };
    const button = { setAttribute: (key, value) => attributes[key] = value, addEventListener: (key, fn) => listeners[key] = fn };
    const window = { matchMedia: () => ({ matches: dark, addEventListener: (_, fn) => media.change = fn }), dispatchEvent() {}, addEventListener: (name, fn) => listeners[name] = fn };
    const context = vm.createContext({ window, localStorage: storage, document: { documentElement: root,
        getElementById: id => id === 'theme-toggle' ? button : { textContent: '{"Hello {0}":"مرحبًا {0}"}' } }, CustomEvent: class {} });
    vm.runInContext(source('theme-init.js'), context);
    vm.runInContext(source('preferences.js'), context);
    return { root, listeners, media, attributes, storage, window };
}
let f = fixture(null, true);
assert.equal(f.root.dataset.theme, 'dark');
assert.equal(f.attributes['aria-pressed'], 'true');
f.media.change({ matches: false }); assert.equal(f.root.dataset.theme, 'light');
f.listeners.click(); assert.equal(f.storage.value, 'dark');
f.media.change({ matches: false }); assert.equal(f.root.dataset.theme, 'dark');
assert.equal(f.window.uiText('Hello {0}', 'طالب'), 'مرحبًا طالب');
assert.equal(f.window.uiText('unknown'), 'unknown');
f = fixture('light', true); assert.equal(f.root.dataset.theme, 'light');
f = fixture('invalid', false); assert.equal(f.root.dataset.theme, 'light');
f = fixture(null, true, true); f.listeners.click(); assert.equal(f.root.dataset.theme, 'light');
assert.equal(f.root.style.colorScheme, 'light');
console.log('11 preference checks passed.');
