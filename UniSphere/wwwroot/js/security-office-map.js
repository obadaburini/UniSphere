(() => {
    "use strict";
    const element = document.getElementById("security-office-picker") || document.getElementById("security-office-location");
    if (!element) return;
    const status = document.getElementById("office-map-status");
    const text = window.uiText || (key => key);
    if (!window.L || !window.CampusMapLayers) {
        status.textContent = text("The office map could not load. Please reload the page and try again.");
        document.querySelector("[data-office-map-center]")?.setAttribute("disabled", "");
        return;
    }
    const selecting = element.hasAttribute("data-select-location");
    const latitude = selecting ? document.getElementById("Latitude") : null;
    const longitude = selecting ? document.getElementById("Longitude") : null;
    const map = L.map(element).setView([32.0590, 36.1559], 17);
    // Reuse the existing satellite layer, without CampusPaths, destinations or general markers.
    window.CampusMapLayers.initialize(map, status, { satelliteOnly: true });
    let marker;
    function show(lat, lng) {
        if (lat === "" || lng === "" || lat == null || lng == null) return;
        lat = Number(lat); lng = Number(lng);
        if (!Number.isFinite(lat) || !Number.isFinite(lng) || Math.abs(lat) > 90 || Math.abs(lng) > 180) return;
        if (marker) map.removeLayer(marker);
        marker = L.marker([lat, lng]).addTo(map);
        const label = document.createElement("span");
        label.textContent = selecting ? text("Security office") : element.dataset.officeName;
        marker.bindPopup(label).openPopup();
        map.setView([lat, lng], 18);
        if (selecting) status.textContent = text("Office location selected. Save to store these coordinates.");
    }
    if (selecting) {
        const select = point => {
            // Keep the exact map coordinates instead of rounding to a building center.
            latitude.value = String(point.lat); longitude.value = String(point.lng);
            show(latitude.value, longitude.value);
            [latitude, longitude].forEach(input => input.dispatchEvent(new Event("change", { bubbles: true })));
        };
        map.on("click", event => select(event.latlng));
        document.querySelector("[data-office-map-center]").addEventListener("click", () => select(map.getCenter()));
        show(latitude.value, longitude.value);
    } else {
        show(element.dataset.latitude, element.dataset.longitude);
        // No office collection is fetched. Closing this page destroys its single temporary marker.
    }
})();
