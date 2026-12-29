const assert = require("node:assert/strict");
const element = (dataset = {}) => ({
    dataset, value: "",
    addEventListener(name, handler) { this[name] = handler; },
    setAttribute(name, value) { this[name] = value; }
});
const rows = [
    element({area:"الزرقاء Zarqa", point:"Zarqa stop", lat:"32.072", lng:"36.087"}),
    element({area:"سحاب Sahab", point:"Sahab stop", lat:"31.871", lng:"36.005"})
];
const ids = {};
global.document = {
    querySelectorAll: () => rows,
    getElementById: id => ids[id] ??= element(),
    createElement: () => element()
};
let pin, center;
global.window = global;
global.L = {
    map: () => ({ setView(coords) { center = coords; return this; } }),
    tileLayer: () => ({ on() { return this; }, addTo() {} }),
    marker(coords) {
        pin = coords;
        return { addTo() { return this; }, bindPopup() { return this; }, openPopup() { return this; }, remove() { pin = null; } };
    }
};
require("../UniSphere/wwwroot/js/transportation.js");
assert.deepEqual(pin, [32.072,36.087]);
rows[1].click();
assert.deepEqual(pin, [31.871,36.005]);
assert.deepEqual(center, pin);
const search = ids["area-search"];
for (const value of [" زرقاء ", "ZARQA"]) {
    search.value = value;
    search.input();
    assert.equal(rows[0].hidden, false);
    assert.equal(rows[1].hidden, true);
    assert.deepEqual(pin, [32.072,36.087]);
}
search.value = "unknown";
search.input();
assert.equal(pin, null);
assert.equal(ids["bus-empty"].hidden, false);
console.log("PASS bilingual filtering, selection, Leaflet calls and empty state");