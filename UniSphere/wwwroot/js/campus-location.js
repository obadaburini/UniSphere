(() => {
    "use strict";
    // Same-tab, short-lived state carries a selected location through existing building links.
    const key = "unisphere-campus-location", maxAge = 10 * 60 * 1000;
    let current = null;
    let watcher = null, watchGeneration = 0, trackingRequested = false;
    const valid = point => point && Number.isFinite(point.latitude) && Number.isFinite(point.longitude) &&
        Math.abs(point.latitude) <= 90 && Math.abs(point.longitude) <= 180 && Number.isFinite(point.timestamp) &&
        Date.now() - point.timestamp >= 0 && Date.now() - point.timestamp < maxAge;
    try { current = JSON.parse(sessionStorage.getItem(key)); } catch { /* Storage is optional. */ }
    function publish(message) { window.dispatchEvent(new CustomEvent("campus:location", { detail: { location: current, message } })); }
    function trackingStatus(state, message = "", ...args) {
        window.dispatchEvent(new CustomEvent("campus:location-status", { detail: { state, message, args } }));
    }
    function stopWatch() {
        watchGeneration++;
        if (watcher !== null) navigator.geolocation?.clearWatch(watcher);
        watcher = null;
    }
    function stopTracking() {
        trackingRequested = false;
        stopWatch();
        trackingStatus("stopped");
    }
    function startTracking(resuming = false) {
        if (!window.isSecureContext) {
            trackingStatus("error", "Live location requires HTTPS. Open this page using a secure link.");
            return false;
        }
        if (!navigator.geolocation?.watchPosition) {
            trackingStatus("error", "This browser does not support live location.");
            return false;
        }
        trackingRequested = true;
        if (watcher !== null || document.hidden) return true;
        const token = ++watchGeneration;
        let firstFix = true;
        trackingStatus("requesting", "Requesting your location...");
        const failed = error => {
            if (token !== watchGeneration) return;
            if (error?.code === 1) {
                trackingRequested = false;
                stopWatch();
                trackingStatus("error", "Location permission was denied. Allow location access and choose Use My Location to try again.");
            } else {
                trackingStatus("error", "Live location is unavailable. Waiting for GPS updates. Keep this page open or choose Use My Location to retry.");
            }
        };
        try {
            const watchId = navigator.geolocation.watchPosition(position => {
                if (token !== watchGeneration) return;
                const point = position?.coords;
                const source = firstFix && (!resuming || !valid(current)) ? "browser" : "tracking";
                if (!point || !window.CampusLocation.set(point, source) || token !== watchGeneration) return;
                firstFix = false;
                const accuracy = point.accuracy;
                if (Number.isFinite(accuracy) && accuracy >= 0) {
                    trackingStatus(accuracy > 40 ? "low-accuracy" : "tracking",
                        accuracy > 40 ? "Location accuracy is low (about {0} m). Route progress waits for a more accurate location." : "Live location is active. Accuracy is about {0} m.", Math.round(accuracy));
                } else trackingStatus("tracking", "Live location is active.");
            }, failed, { enableHighAccuracy: true, timeout: 15000, maximumAge: 0 });
            if (token !== watchGeneration) {
                navigator.geolocation.clearWatch(watchId);
                return false;
            }
            watcher = watchId;
        } catch { failed(); }
        return watcher !== null;
    }
    window.CampusLocation = {
        get() { if (!valid(current)) current = null; return current ? { ...current } : null; },
        set(point, source = "browser") {
            const next = { latitude: point.latitude, longitude: point.longitude, accuracy: point.accuracy, source, timestamp: Date.now() };
            if (!valid(next)) return false;
            if (source === "manual") stopTracking();
            current = next;
            try { sessionStorage.setItem(key, JSON.stringify(current)); } catch { /* Keep page state when storage is blocked. */ }
            publish();
            return true;
        },
        startTracking,
        stopTracking,
        clear(message = "Use My Location or set your starting location manually.") {
            stopTracking();
            current = null;
            try { sessionStorage.removeItem(key); } catch { /* Storage is optional. */ }
            publish(message);
        }
    };
    function suspend() {
        if (!trackingRequested) return;
        stopWatch();
        trackingStatus("paused", "Live location is paused while this page is hidden. Return to this page to resume.");
    }
    document.addEventListener("visibilitychange", () => {
        if (document.hidden) suspend();
        else if (trackingRequested) startTracking(true);
    });
    window.addEventListener("pagehide", suspend);
    window.addEventListener("pageshow", () => { if (trackingRequested) startTracking(true); });
})();
