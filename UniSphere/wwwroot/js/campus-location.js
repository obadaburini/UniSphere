(() => {
    "use strict";
    // Same-tab, short-lived state carries a selected location through existing building links.
    const key = "unisphere-campus-location", maxAge = 10 * 60 * 1000;
    let current = null;
    const valid = point => point && Number.isFinite(point.latitude) && Number.isFinite(point.longitude) &&
        Math.abs(point.latitude) <= 90 && Math.abs(point.longitude) <= 180 && Number.isFinite(point.timestamp) &&
        Date.now() - point.timestamp >= 0 && Date.now() - point.timestamp < maxAge;
    try { current = JSON.parse(sessionStorage.getItem(key)); } catch { /* Storage is optional. */ }
    function publish(message) { window.dispatchEvent(new CustomEvent("campus:location", { detail: { location: current, message } })); }
    window.CampusLocation = {
        get() { if (!valid(current)) current = null; return current ? { ...current } : null; },
        set(point, source = "browser") {
            const next = { latitude: point.latitude, longitude: point.longitude, accuracy: point.accuracy, source, timestamp: Date.now() };
            if (!valid(next)) return;
            current = next;
            try { sessionStorage.setItem(key, JSON.stringify(current)); } catch { /* Keep page state when storage is blocked. */ }
            publish();
        },
        clear(message = "Use My Location or set your starting location manually.") {
            current = null;
            try { sessionStorage.removeItem(key); } catch { /* Storage is optional. */ }
            publish(message);
        }
    };
})();
