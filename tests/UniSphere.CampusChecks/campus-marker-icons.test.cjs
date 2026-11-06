// Execute the real finder script against a minimal DOM/Leaflet fixture; no network/dependencies.
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
class Element {
    constructor(tag = 'div') { this.tagName = tag; this.children = []; this.dataset = {}; this.attributes = {}; this.listeners = {}; this.value = ''; this.hidden = false; this.parentElement = null; this.classes = new Set(); this.classList = { toggle: (key, on) => on ? this.classes.add(key) : this.classes.delete(key), add: key => this.classes.add(key), remove: key => this.classes.delete(key), contains: key => this.classes.has(key) }; }
    append(...nodes) { this.children.push(...nodes); }
    replaceChildren(...nodes) { this.children = nodes; }
    setAttribute(key, value) { this.attributes[key] = value; }
    removeAttribute(key) { delete this.attributes[key]; }
    addEventListener(key, handler) { this.listeners[key] = handler; }
    dispatchEvent(event) { this.listeners[event.type]?.(event); }
    setCustomValidity(value) { this.validationMessage = value; }
    click() { this.listeners.click?.({}); }
}
(async () => {
    const ids = ['campus-finder-map', 'finder-status', 'finder-route-status', 'finder-selection', 'finder-where-to', 'navigator-room', 'navigator-room-result', 'finder-locate', 'finder-pick-location', 'finder-clear-location', 'finder-clear-selection', 'navigator-floor', 'navigator-details', 'navigator-building-code', 'finder-recenter'];
    const nodes = Object.fromEntries(ids.map(id => [id, new Element()]));
    const roomField = new Element('div');
    nodes['navigator-room'].parentElement = roomField;
    const roomGuide = new Element('details');
    const document = {
        documentElement: { lang: "en" },
        getElementById: id => nodes[id] || null,
        createElement: tag => new Element(tag),
        querySelector: selector => selector === '.navigator-guide' ? roomGuide : null
    };
    const data = [
        { key: 'mosque', name: 'مسجد الجامعة', code: 'M', iconClass: 'bi-moon-stars', latitude: 32.058, longitude: 36.152 },
        { key: 'clinic', name: 'Shared academic building', code: 'H', iconClass: 'bi-building', latitude: 32.060, longitude: 36.154, collegeCount: 2, colleges: [{name:'Faculty of Arts',iconClass:'bi-book'}, {name:'<script>unsafe name</script>',iconClass:'bad" onclick="bad()'}], imagePath:'/images/campus/example.jpg' },
        { key: 'unknown', name: '<img src=x onerror=alert(1)>', code: 'X', iconClass: 'bad" onclick="bad()', latitude: 32.061, longitude: 36.155 },
        { key: 'unpositioned', name: 'No position', code: '', iconClass: 'bi-book', latitude: null, longitude: null }
    ];
    const markers = [], views = [], events = [];
    const map = { setView: (...args) => { views.push(args); return map; }, on() {}, stop() {}, getSize: () => ({ x: 900 }), latLngToContainerPoint: () => ({ x: 400 }) };
    const L = { map: () => map, divIcon: options => options, marker: (point, options) => {
        const marker = { point, options, element: new Element(), handlers: {}, on(key, handler) { this.handlers[key] = handler; }, getElement() { return this.element; }, getLatLng() { return point; }, setZIndexOffset(value) { this.zIndex = value; }, addTo() { markers.push(this); this.handlers.add(); return this; } };
        return marker;
    } };
    const originalDispatch = nodes['campus-finder-map'].dispatchEvent.bind(nodes['campus-finder-map']);
    nodes['campus-finder-map'].dispatchEvent = event => { events.push(event); originalDispatch(event); };
    const window = { L, addEventListener() {}, CampusMapLayers: { initialize() {} }, CampusRouting: { initialize() {} }, CampusRoomInput: { parse: () => ({ sectionCode: null, roomNumber: null }), normalizeCode: value => value }, CampusLocation: { get: () => null } };
    const context = { window, document, L, navigator: {}, CustomEvent: class { constructor(type, options) { this.type = type; this.detail = options.detail; } }, fetch: async () => ({ ok: true, json: async () => data }), console };
    vm.runInNewContext(fs.readFileSync(path.join(__dirname, '../../UniSphere/wwwroot/js/campus-finder.js'), 'utf8'), context);
    await new Promise(resolve => setImmediate(resolve));
    assert.equal(markers.length, 3, 'Only positioned locations produce markers');
    for (let index = 0; index < markers.length; index++) {
        const marker = markers[index], label = marker.options.icon.html, glyph = label.children[0].children[0];
        assert.deepEqual(Array.from(marker.point), [data[index].latitude, data[index].longitude], 'Marker coordinates are unchanged');
        assert.equal(glyph.tagName, 'i');
        assert.equal(glyph.attributes['aria-hidden'], 'true');
        assert.equal(glyph.className, 'bi ' + (index === 2 ? 'bi-building' : data[index].iconClass));
        assert.equal(label.children[1].textContent, data[index].name, 'Names use text content, not HTML');
        assert.equal(label.children[1].dir, 'auto');
        assert.equal(marker.options.icon.iconSize.join(','), '44,44');
        assert.equal(marker.options.icon.iconAnchor.join(','), '22,22');
    }
    markers[0].handlers.click();
    assert.equal(nodes['finder-where-to'].value, 'mosque');
    assert.equal(markers[0].element.attributes['aria-pressed'], 'true');
    assert.equal(roomField.hidden, false, 'The actual room-field wrapper remains visible for ordinary destinations');
    assert.equal(nodes['navigator-room'].disabled, false);
    assert.equal(events.findLast(event => event.type === 'campus:destination').detail, data[0]);
    assert.equal(views.at(-1)[0].join(','), '32.058,36.152');
    nodes['finder-where-to'].value = 'clinic'; nodes['finder-where-to'].listeners.change();
    assert.equal(markers[0].element.attributes['aria-pressed'], 'false');
    assert.equal(markers[1].element.attributes['aria-pressed'], 'true');
    assert.equal(events.findLast(event => event.type === 'campus:destination').detail, data[1]);
    const sharedLabel=markers[1].options.icon.html;
    assert.equal(sharedLabel.children.length,3,'Multi-college markers have no numeric badge');
    assert.equal(markers[0].options.icon.html.children.length,3,'Single/no college destinations have no badge');
    const panel=nodes['finder-selection'].children[0];
    const collegeList=panel.children.find(child=>child.className==='campus-colleges');
    assert.equal(collegeList.children.length,2);
    assert.equal(collegeList.children[1].children[0].className,'bi bi-mortarboard','Invalid college glyph falls back safely');
    assert.equal(collegeList.children[1].children[1].textContent,'<script>unsafe name</script>','College labels never become HTML');
    assert.equal(panel.children.find(child=>child.tagName==='img').src,data[1].imagePath);
    markers[1].handlers.mouseover(); assert.equal(markers[1].element.classList.contains('is-hovered'), true);
    markers[1].handlers.mouseout(); assert.equal(markers[1].element.classList.contains('is-hovered'), false);
    nodes['finder-clear-selection'].click(); assert.equal(nodes['finder-where-to'].value, '');
    assert.equal(markers[1].element.attributes['aria-pressed'], 'false');
    assert.equal(roomField.hidden, false, 'Clearing a destination keeps the room-field wrapper available');
    console.log('PASS: Real finder script preserves coordinates, marker sizing/count, safe labels, Arabic/English text, click/selection, routing destination events, hover and clear interactions. Category glyphs and unsafe-class fallback verified.');
})().catch(error => { console.error(error); process.exitCode = 1; });
