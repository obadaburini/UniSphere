(() => {
    "use strict";
    const text = window.uiText || (key => key);
    const element = document.getElementById("building-location-picker");
    if (!element) return;
    const latitude = document.getElementById("Latitude"), longitude = document.getElementById("Longitude"), status = document.getElementById("picker-status");
    if (!window.L) { status.textContent = text("The map could not load. Enter verified coordinates in the fields below."); return; }
    const map = L.map(element).setView([32.0590, 36.1559], 17);
    window.CampusMapLayers.initialize(map, status, { satelliteOnly: true });
    let marker;
    function update() {
        if (marker) { map.removeLayer(marker); marker = null; }
        if (!latitude.value.trim() || !longitude.value.trim()) return;
        const lat = Number(latitude.value), lng = Number(longitude.value);
        if (!Number.isFinite(lat) || !Number.isFinite(lng) || Math.abs(lat) > 90 || Math.abs(lng) > 180) return;
        marker = L.marker([lat, lng]).addTo(map); map.setView([lat, lng], 18);
    }
    map.on("click", event => {
        latitude.value = event.latlng.lat.toFixed(7); longitude.value = event.latlng.lng.toFixed(7);
        [latitude, longitude].forEach(input => input.dispatchEvent(new Event("change", { bubbles: true })));
        update(); status.textContent = text("Building location selected. Save Changes to store these coordinates.");
    });
    [latitude, longitude].forEach(input => input.addEventListener("change", update));
    document.getElementById("clear-building-location").addEventListener("click", () => { latitude.value = ""; longitude.value = ""; update(); status.textContent = text("Coordinates cleared. Save Changes to apply."); });
    update();
})();
