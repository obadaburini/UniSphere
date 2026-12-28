const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

const source = fs.readFileSync(path.join(__dirname, '../wwwroot/js/campus-location.js'), 'utf8');
let checks = 0;
function check(value, message) {
    assert.ok(value, message);
    checks++;
}
function fixture({ secure = true, supported = true, stored = null, immediateDenial = false } = {}) {
    const window = new EventTarget();
    window.isSecureContext = secure;
    const document = new EventTarget();
    document.hidden = false;
    const watches = [], stopped = [], statuses = [], locations = [];
    const storage = new Map(stored ? [['unisphere-campus-location', JSON.stringify(stored)]] : []);
    const geolocation = supported ? {
        watchPosition(success, failure, options) {
            const id = watches.length;
            watches.push({ success, failure, options });
            if (immediateDenial) failure({ code: 1 });
            return id;
        },
        clearWatch(id) { stopped.push(id); }
    } : undefined;
    window.addEventListener('campus:location-status', event => statuses.push(event.detail));
    window.addEventListener('campus:location', event => locations.push(event.detail.location));
    vm.runInNewContext(source, {
        window, document, navigator: { geolocation }, CustomEvent,
        sessionStorage: {
            getItem: key => storage.get(key),
            setItem: (key, value) => storage.set(key, value),
            removeItem: key => storage.delete(key)
        }
    });
    return { window, document, watches, stopped, statuses, locations, storage, location: window.CampusLocation };
}
const point = (latitude = 32.059, longitude = 36.154, accuracy = 5) => ({ coords: { latitude, longitude, accuracy } });

let f = fixture();
check(f.watches.length === 0, 'Loading the service does not request permission');
check(f.location.startTracking() && f.watches.length === 1, 'Explicit start installs a live watcher before any route exists');
f.location.startTracking();
check(f.watches.length === 1, 'Repeated starts share one watcher');
check(f.watches[0].options.enableHighAccuracy && f.watches[0].options.maximumAge === 0, 'Live tracking requests fresh high-accuracy fixes');
f.watches[0].success(point());
check(f.location.get().source === 'browser', 'The first fix selects the GPS origin');
f.watches[0].success(point(32.0591, 36.1541));
check(f.location.get().latitude === 32.0591 && f.location.get().source === 'tracking', 'Walking updates the stored live origin');
f.watches[0].success(point(32.0592, 36.1542, 120));
check(f.statuses.at(-1).state === 'low-accuracy' && f.statuses.at(-1).args[0] === 120, 'Low accuracy is exposed to the interface');
f.watches[0].failure({ code: 3 });
check(f.statuses.at(-1).state === 'error' && f.stopped.length === 0, 'Temporary GPS failure keeps the watcher available for recovery');
f.watches[0].success(point(32.0593, 36.1543));
check(f.statuses.at(-1).state === 'tracking', 'Fresh fixes recover after a temporary GPS error');
f.location.set({ latitude: 32.06, longitude: 36.16 }, 'manual');
check(f.stopped[0] === 0 && f.location.get().source === 'manual', 'Manual selection stops a watcher whose ID is zero');
f.watches[0].success(point());
check(f.location.get().latitude === 32.06, 'An obsolete GPS callback cannot overwrite the manual origin');

f = fixture();
f.location.startTracking();
f.document.hidden = true;
f.document.dispatchEvent(new Event('visibilitychange'));
check(f.stopped.length === 1 && f.statuses.at(-1).state === 'paused', 'Hiding the page suspends location updates');
f.document.hidden = false;
f.document.dispatchEvent(new Event('visibilitychange'));
check(f.watches.length === 2, 'Returning to the page resumes tracking');
f.window.dispatchEvent(new Event('pageshow'));
check(f.watches.length === 2, 'Visibility and pageshow do not create duplicate watchers');
f.watches[0].success(point(31, 35));
check(f.location.get() === null, 'Suspended watcher callbacks are ignored');
f.watches[1].success(point());
f.window.dispatchEvent(new Event('pagehide'));
f.window.dispatchEvent(new Event('pageshow'));
check(f.watches.length === 3 && f.stopped.length === 2, 'Back/forward page restoration resumes a single watcher');
f.watches[2].success(point(32.0591, 36.1541));
check(f.location.get().source === 'tracking', 'Background recovery continues movement without reselecting the origin');
f.location.clear();
f.watches[2].success(point());
check(f.location.get() === null && !f.storage.has('unisphere-campus-location'), 'Clearing the location stops tracking and rejects pending fixes');
f.window.dispatchEvent(new Event('pageshow'));
check(f.watches.length === 3, 'A cleared location does not restart on pageshow');

f = fixture();
f.location.startTracking();
f.watches[0].failure({ code: 1 });
check(f.stopped.length === 1 && f.statuses.at(-1).message.includes('permission'), 'Permission denial stops tracking and explains recovery');
f.window.dispatchEvent(new Event('pageshow'));
check(f.watches.length === 1, 'Denied permission does not trigger automatic permission retries');
f = fixture({ secure: false });
check(!f.location.startTracking() && f.watches.length === 0 && f.statuses.at(-1).message.includes('HTTPS'), 'An insecure phone URL gets a specific HTTPS explanation');
f = fixture({ supported: false });
check(!f.location.startTracking() && f.statuses.at(-1).state === 'error', 'Unsupported geolocation fails visibly');
f = fixture({ immediateDenial: true });
check(!f.location.startTracking() && f.stopped[0] === 0, 'Immediate failure cannot leave a leaked watcher');
f = fixture();
f.location.startTracking();
f.watches[0].success(point(NaN, 36));
check(f.location.get() === null, 'Non-finite coordinates are rejected');
f.watches[0].success(point(32, 181));
check(f.location.get() === null, 'Out-of-range coordinates are rejected');
f = fixture({ stored: { latitude: 32, longitude: 36, source: 'manual', timestamp: Date.now() } });
check(f.location.get().source === 'manual' && f.watches.length === 0, 'A saved manual origin never starts GPS implicitly');
f = fixture({ stored: { latitude: 32, longitude: 36, source: 'browser', timestamp: Date.now() - 11 * 60 * 1000 } });
check(f.location.get() === null, 'Expired saved origins are rejected');
console.log(`${checks} location lifecycle and GPS recovery checks passed.`);
