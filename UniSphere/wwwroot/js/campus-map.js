(() => {
    "use strict";
    const text = window.uiText || (key => key);
    const element = document.getElementById("campus-map");
    if (!element) return;
    const status = document.getElementById("campus-map-status");
    if (!window.L) { status.textContent = text("The map could not load. You can still browse the campus directory."); return; }
    const buildings = JSON.parse(document.getElementById("campus-map-data").textContent)
        .filter(b => Number.isFinite(b.Latitude) && Number.isFinite(b.Longitude) && Math.abs(b.Latitude) <= 90 && Math.abs(b.Longitude) <= 180);
    if (!buildings.length && !document.getElementById("entrance-form")) { element.hidden = true; status.textContent = text("Building coordinates are not available yet."); return; }
    const map = L.map(element, { minZoom: 13, maxZoom: 19, maxBounds: [[32.035, 36.125], [32.085, 36.185]], maxBoundsViscosity: 0.5 }).setView([32.0590, 36.1559], 17);
    element.dispatchEvent(new CustomEvent("campus:map-ready", { detail: map }));
    const satelliteOnly = element.dataset.satelliteOnly === "true";
    const campusLayers = window.CampusMapLayers.initialize(map, status, { satelliteOnly });
    const points = buildings.map(b => [b.Latitude, b.Longitude]);
    buildings.forEach(b => {
        const popup = document.createElement("div");
        const heading = document.createElement("strong"); heading.textContent = b.Name + " (" + b.Code + ")";
        const description = document.createElement("p"); description.textContent = b.Description;
        const links = document.createElement("div"); links.className = "map-popup-links";
        [[b.buildingUrl, text("View Building")]].forEach(([url, label]) => {
            const link = document.createElement("a"); link.href = url; link.textContent = label; links.append(link);
        });
        popup.append(heading, description, links);
        L.marker([b.Latitude, b.Longitude], { title: b.Name }).addTo(map).bindPopup(popup);
    });
    const fitBuildings = () => !points.length ? null : points.length === 1 ? map.setView(points[0], 17) : map.fitBounds(points, { padding: [35, 35], maxZoom: 17 });
    // Always open at Zarqa University; building positions remain their own coordinates.
    if (satelliteOnly) fitBuildings();
    const reset = document.getElementById("campus-map-reset");
    if (reset) { reset.hidden = false; reset.addEventListener("click", fitBuildings); }
    const locate = document.getElementById("campus-locate");
    let userMarker, accuracyCircle;
    if (locate && navigator.geolocation && window.isSecureContext) {
        locate.hidden = false;
        locate.addEventListener("click", () => {
            locate.disabled = true; status.textContent = text("Requesting your location...");
            window.CampusLocation?.clear(status.textContent);
            const failed = error => {
                locate.disabled = false;
                status.textContent = error.code === 1 ? text("Location permission was denied. You can still explore the campus map.") : error.code === 3 ? text("The location request timed out. Please try again.") : text("Your location is unavailable. You can still explore the campus map.");
                window.CampusLocation?.clear(status.textContent);
            };
            try {
                navigator.geolocation.getCurrentPosition(position => {
                    locate.disabled = false;
                    const { latitude, longitude, accuracy } = position.coords;
                    if (!Number.isFinite(latitude) || !Number.isFinite(longitude) || Math.abs(latitude) > 90 || Math.abs(longitude) > 180) { failed({ code: 2 }); return; }
                    if (userMarker) map.removeLayer(userMarker);
                    if (accuracyCircle) map.removeLayer(accuracyCircle);
                    userMarker = L.circleMarker([latitude, longitude], { radius: 8, color: "#ffffff", weight: 3, fillColor: "#176b87", fillOpacity: 1 }).addTo(map).bindPopup(text("Your approximate location"));
                    if (Number.isFinite(accuracy) && accuracy >= 0) accuracyCircle = L.circle([latitude, longitude], { radius: accuracy, color: "#176b87", weight: 1, fillOpacity: 0.08 }).addTo(map);
                    map.setView([latitude, longitude], 17);
                    window.CampusLocation?.set({ latitude, longitude }, "browser");
                    status.textContent = text("Your approximate location is shown. It is not continuously tracked.");
                }, failed, { enableHighAccuracy: false, timeout: 10000, maximumAge: 0 });
            } catch { failed({ code: 2 }); }
        });
    }
    status.textContent = text("Select a building marker to view its details or rooms.");
})();
