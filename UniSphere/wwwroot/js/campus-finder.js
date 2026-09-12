(() => {
    "use strict";
    const element = document.getElementById("campus-finder-map");
    if (!element) return;
    const status = document.getElementById("finder-status"), results = document.getElementById("map-results"), selection = document.getElementById("finder-selection");
    const center = [32.05903, 36.15590];
    const pickLocation = document.getElementById("finder-pick-location"), clearLocation = document.getElementById("finder-clear-location");
    let map, selected, userMarker, request, destination, origin, distanceLine, distanceOverlay;
    let pickingLocation = false, locationRequest = 0;
    const markers = new Map();
    if (window.L) {
        map = L.map(element).setView(center, 17);
        L.tileLayer("https://tile.openstreetmap.org/{z}/{x}/{y}.png", { maxZoom: 19, attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors' }).on("tileerror", () => { status.textContent = "Map tiles are unavailable. You can still search and view building details."; }).addTo(map);
        const distanceControl = L.control({ position: "topright" });
        distanceControl.onAdd = () => {
            distanceOverlay = L.DomUtil.create("div", "finder-distance-overlay");
            distanceOverlay.setAttribute("aria-label", "Distance to selected building");
            distanceOverlay.hidden = true;
            L.DomEvent.disableClickPropagation(distanceOverlay);
            return distanceOverlay;
        };
        distanceControl.addTo(map);
        map.on("click", event => {
            if (!pickingLocation) return;
            locationRequest++; // Ignore any older browser location request after a manual selection.
            document.getElementById("finder-locate").disabled = false;
            setOrigin({ latitude: event.latlng.lat, longitude: event.latlng.lng }, "Your selected location");
        });
    } else { element.hidden = true; status.textContent = "The map could not load. Search and building details remain available."; }
    pickLocation.disabled = !map;
    const valid = b => Number.isFinite(b.latitude) && Number.isFinite(b.longitude) && Math.abs(b.latitude) <= 90 && Math.abs(b.longitude) <= 180;
    const markerKey = b => "building-" + b.buildingId;
    function setPicking(value) {
        pickingLocation = value;
        pickLocation.setAttribute("aria-pressed", String(value));
        pickLocation.textContent = value ? "Cancel Location Selection" : "Set My Location on Map";
        element.classList.toggle("picking-location", value);
    }
    function updateDistance() {
        if (distanceLine) { map.removeLayer(distanceLine); distanceLine = null; }
        if (distanceOverlay) { distanceOverlay.hidden = true; distanceOverlay.replaceChildren(); }
        const panel = document.getElementById("finder-distance-panel");
        if (!panel) return;
        panel.replaceChildren();
        if (!valid(destination)) { panel.textContent = "Distance is unavailable until this building's location is configured."; return; }
        if (!origin || !map) { panel.textContent = "Set your location to see the distance to this building."; return; }
        const start = [origin.latitude, origin.longitude], end = [destination.latitude, destination.longitude];
        // Leaflet's geodesic distance keeps this entirely in the browser; no routing provider is required.
        const meters = map.distance(start, end);
        const distance = meters < 1000 ? Math.round(meters) + " meters" : (meters / 1000).toFixed(2) + " km";
        const minutes = Math.max(1, Math.ceil(meters / 80));
        const distanceText = "Distance: " + distance + " (straight line)";
        const timeText = "Estimated walking time: ~ " + minutes + (minutes === 1 ? " minute" : " minutes");
        for (const container of [panel, distanceOverlay]) {
            const heading = document.createElement("strong"); heading.textContent = distanceText;
            const time = document.createElement("div"); time.textContent = timeText;
            const note = document.createElement("small"); note.textContent = "Approx. 80 m/min; actual walking paths may be longer.";
            container.append(heading, time, note); container.hidden = false;
        }
        distanceLine = L.polyline([start, end], { color: "#2563eb", weight: 3, dashArray: "8 8", interactive: false, className: "finder-distance-line" }).addTo(map);
    }
    function setOrigin(point, label) {
        if (!valid(point) || !map) return;
        origin = point; setPicking(false);
        if (userMarker) map.removeLayer(userMarker);
        userMarker = L.circleMarker([point.latitude, point.longitude], { color: "#ffffff", fillColor: "#2563eb", fillOpacity: 1, weight: 3, radius: 9, bubblingMouseEvents: false, className: "finder-user-marker" }).addTo(map).bindPopup(label);
        clearLocation.hidden = false; updateDistance();
        if (destination && valid(destination)) map.fitBounds([[point.latitude, point.longitude], [destination.latitude, destination.longitude]], { padding: [45, 45], maxZoom: 18 });
        else map.setView([point.latitude, point.longitude], 17);
        status.textContent = "Your location is set. Select a building or room to see its distance.";
    }
    pickLocation.addEventListener("click", () => {
        setPicking(!pickingLocation);
        status.textContent = pickingLocation ? "Click your current location on the map." : "Location selection cancelled.";
    });
    clearLocation.addEventListener("click", () => {
        locationRequest++; origin = null; setPicking(false);
        if (userMarker) { map.removeLayer(userMarker); userMarker = null; }
        clearLocation.hidden = true; document.getElementById("finder-locate").disabled = false;
        updateDistance(); status.textContent = "Your location has been cleared.";
    });
    function select(b) {
        destination = b;
        selection.hidden = false; selection.replaceChildren();
        const body = document.createElement("div"); body.className = "card-body";
        const heading = document.createElement("h2"); heading.className = "h4"; heading.dir = "auto"; heading.textContent = b.name + " · " + b.code;
        const detail = document.createElement("p"); detail.dir = "auto"; detail.textContent = b.services;
        const link = document.createElement("a"); link.href = b.url; link.className = "btn btn-primary"; link.textContent = b.category === "Room" ? "View Room" : "View Building";
        const distancePanel = document.createElement("div"); distancePanel.id = "finder-distance-panel"; distancePanel.className = "finder-distance-panel"; distancePanel.setAttribute("role", "status");
        body.append(heading, detail, distancePanel, link); selection.append(body);
        if (b.category === "Room") {
            const buildingLink = document.createElement("a"); buildingLink.href = "/Campus/Building/" + b.buildingId; buildingLink.className = "btn btn-outline-primary ms-2"; buildingLink.textContent = "View Building"; body.append(buildingLink);
        }
        if (selected) selected.setStyle({ color: "#176b87", radius: 9, fillColor: "#176b87" });
        selected = null;
        updateDistance();
        if (!valid(b)) { status.textContent = "This building has not been positioned on the campus map yet."; return; }
        if (map) {
            let marker = markers.get(markerKey(b));
            if (!marker) { marker = addMarker(b); }
            selected = marker; marker.setStyle({ color: "#b45309", fillColor: "#f59e0b", radius: 14 }); marker.openPopup(); map.setView([b.latitude, b.longitude], 18);
            status.textContent = "Building selected. The marker shows the building location, not an exact classroom.";
            if (origin) map.fitBounds([[origin.latitude, origin.longitude], [b.latitude, b.longitude]], { padding: [45, 45], maxZoom: 18 });
        }
    }
    function addMarker(b) {
        const label = document.createElement("span"); label.textContent = b.name;
        const marker = L.circleMarker([b.latitude, b.longitude], { radius: 9, color: "#176b87", fillColor: "#176b87", fillOpacity: .9, weight: 3, bubblingMouseEvents: false }).addTo(map).bindPopup(label).on("click", () => select(b));
        markers.set(markerKey(b), marker); return marker;
    }
    async function json(url, signal) { const response = await fetch(url, { signal }); if (!response.ok) throw new Error("Request failed"); return response.json(); }
    document.getElementById("campus-finder-search").addEventListener("submit", async event => {
        event.preventDefault(); request?.abort(); request = new AbortController();
        try {
            const buildings = await json("/Campus/Suggestions?search=" + encodeURIComponent(document.getElementById("map-search").value), request.signal);
            results.replaceChildren();
            for (const b of buildings) { const button = document.createElement("button"); button.type = "button"; button.className = "list-group-item list-group-item-action"; button.dir = "auto"; button.textContent = b.code + " · " + b.name; button.addEventListener("click", () => select(b)); results.append(button); }
            status.textContent = buildings.length ? "Select a building or room from the search results." : "No matching buildings or rooms found.";
        } catch (error) { if (error.name !== "AbortError") status.textContent = "Campus search is unavailable. Please try again."; }
    });
    document.getElementById("finder-recenter").addEventListener("click", () => map?.setView(center, 17));
    const locate = document.getElementById("finder-locate");
    if (map && navigator.geolocation && window.isSecureContext) {
        locate.hidden = false;
        locate.addEventListener("click", () => {
            const requestId = ++locationRequest;
            locate.disabled = true;
            const failed = () => {
                if (requestId !== locationRequest) return;
                locate.disabled = false; status.textContent = "Your location is unavailable or permission was denied. Use Set My Location on Map instead.";
            };
            try { navigator.geolocation.getCurrentPosition(position => {
                if (requestId !== locationRequest) return;
                locate.disabled = false;
                const p = { latitude: position.coords.latitude, longitude: position.coords.longitude };
                if (!valid(p)) { status.textContent = "Your location is unavailable."; return; }
                setOrigin(p, "Your approximate location");
            }, failed, { timeout: 10000, maximumAge: 0 }); } catch { failed(); }
        });
    }
    (async () => {
        try { const buildings = await json("/Campus/Markers"); if (map) { buildings.filter(valid).forEach(addMarker); status.textContent = buildings.length ? "Select a building marker or search campus." : "Explore Zarqa University. Building positions have not been configured yet."; } }
        catch { status.textContent = "Building markers could not load. Try Campus Directory."; }
        if (element.dataset.destination) { try { select(await json("/Campus/Destination?key=" + encodeURIComponent(element.dataset.destination))); } catch { status.textContent = "This building is no longer available. Search for another building."; } }
    })();
})();
