(() => {
    "use strict";
    const element = document.getElementById("campus-finder-map");
    if (!element) return;
    const status = document.getElementById("finder-status"), results = document.getElementById("map-results"), selection = document.getElementById("finder-selection");
    const center = [32.0590, 36.1559];
    const pickLocation = document.getElementById("finder-pick-location"), clearLocation = document.getElementById("finder-clear-location");
    const whereTo = document.getElementById("finder-where-to"), clearSelection = document.getElementById("finder-clear-selection");
    const walkingRoute = document.getElementById("campus-walking-route");
    let graphDistance = null;
    let map, campusLayers, selected, userMarker, request, destination, origin, distanceLine, distanceOverlay;
    let pickingLocation = false, locationRequest = 0;
    const markers = new Map(), buildingLookup = new Map();
    if (window.L) {
        map = L.map(element).setView(center, 17);
        campusLayers = window.CampusMapLayers.initialize(map, status);
        window.CampusRouting?.initialize(map);
        const distanceControl = L.control({ position: "topright" });
        distanceControl.onAdd = () => {
            distanceOverlay = L.DomUtil.create("div", "finder-distance-overlay");
            distanceOverlay.setAttribute("aria-label", "Distance to selected building");
            distanceOverlay.hidden = true;
            L.DomEvent.disableClickPropagation(distanceOverlay);
            return distanceOverlay;
        };
        if (!walkingRoute) distanceControl.addTo(map);
        map.on("click", event => {
            if (!pickingLocation || element.classList.contains("editing-walking-paths")) return;
            locationRequest++; // Ignore any older browser location request after a manual selection.
            document.getElementById("finder-locate").disabled = false;
            setOrigin({ latitude: event.latlng.lat, longitude: event.latlng.lng }, "Your selected location");
        });
    } else { element.hidden = true; status.textContent = "The map could not load. Search and building details remain available."; }
    pickLocation.disabled = !map;
    const valid = b => b != null && Number.isFinite(b.latitude) && Number.isFinite(b.longitude) && Math.abs(b.latitude) <= 90 && Math.abs(b.longitude) <= 180;
    const markerKey = b => "building-" + b.buildingId;
    function setPicking(value) {
        pickingLocation = value;
        pickLocation.setAttribute("aria-pressed", String(value));
        pickLocation.textContent = value ? "Cancel Location Selection" : "Set Location Manually";
        element.classList.toggle("picking-location", value);
    }
    function updateDistance() {
        if (distanceLine) { map.removeLayer(distanceLine); distanceLine = null; }
        if (distanceOverlay) { distanceOverlay.hidden = true; distanceOverlay.replaceChildren(); }
        const panel = document.getElementById("finder-distance-panel");
        if (!panel) return;
        panel.replaceChildren();
        // The walking-route renderer owns the path and distance on the campus map.
        // Never substitute an origin-to-building estimate, including on route failure.
        if (walkingRoute) {
            if (!graphDistance) { panel.textContent = "Use Campus Walking Route to calculate a route on saved paths."; return; }
            for (const container of [panel, distanceOverlay].filter(Boolean)) {
                const heading = document.createElement("strong");
                heading.textContent = "Walking distance on saved paths: " + graphDistance;
                const note = document.createElement("small");
                note.textContent = "Gaps from your location and to the building are not included.";
                container.append(heading, note); container.hidden = false;
            }
            return;
        }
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
    element.addEventListener("campus:route", event => {
        graphDistance = event.detail?.distance ?? null;
        updateDistance();
    });
    function setOrigin(point, label, source = "manual", persist = true) {
        if (!valid(point) || !map) return;
        origin = point; setPicking(false);
        if (userMarker) map.removeLayer(userMarker);
        userMarker = L.circleMarker([point.latitude, point.longitude], { color: "#ffffff", fillColor: "#2563eb", fillOpacity: 1, weight: 3, radius: 9, bubblingMouseEvents: false, className: "finder-user-marker" }).addTo(map).bindPopup(label);
        clearLocation.hidden = false; updateDistance();
        if (destination && valid(destination)) map.fitBounds([[point.latitude, point.longitude], [destination.latitude, destination.longitude]], { padding: [45, 45], maxZoom: 18 });
        else map.setView([point.latitude, point.longitude], 17);
        status.textContent = source === "manual" ? "Starting location set on the map." : "Your location is ready.";
        if (persist) window.CampusLocation?.set(point, source);
    }
    window.addEventListener("campus:location", event => {
        const point = event.detail.location;
        if (point?.source !== "tracking" || !valid(point) || !map) return;
        origin = point;
        if (userMarker) userMarker.setLatLng([point.latitude, point.longitude]);
        else userMarker = L.circleMarker([point.latitude, point.longitude], { color: "#fff", fillColor: "#2563eb", fillOpacity: 1, weight: 3, radius: 9, className: "finder-user-marker" }).addTo(map).bindPopup("Your current browser location");
        clearLocation.hidden = false;
        // Keep the chosen camera/zoom during GPS updates.
    });
    pickLocation.addEventListener("click", () => {
        if (element.classList.contains("editing-walking-paths")) return;
        locationRequest++; document.getElementById("finder-locate").disabled = false;
        setPicking(!pickingLocation);
        status.textContent = pickingLocation ? "Click on the map to set your starting location." : "Location selection cancelled.";
    });
    element.addEventListener("campus:path-editing", event => {
        locationRequest++;
        setPicking(false);
        document.getElementById("finder-locate").disabled = event.detail;
    });
    clearLocation.addEventListener("click", () => {
        locationRequest++; origin = null; setPicking(false);
        if (userMarker) { map.removeLayer(userMarker); userMarker = null; }
        clearLocation.hidden = true; document.getElementById("finder-locate").disabled = false;
        updateDistance(); status.textContent = "Your location has been cleared.";
        window.CampusLocation?.clear();
    });
    function clearBuildingSelection() {
        if (whereTo) whereTo.value = "";
        if (selected) {
            selected.setStyle({ color: "#176b87", radius: 9, fillColor: "#176b87" });
            selected.closePopup();
            selected = null;
        }
        destination = null;
        element.dispatchEvent(new CustomEvent("campus:destination", { detail: null }));
        selection.hidden = true;
        selection.replaceChildren();
        if (distanceLine) { map?.removeLayer(distanceLine); distanceLine = null; }
        if (distanceOverlay) { distanceOverlay.hidden = true; distanceOverlay.replaceChildren(); }
        if (clearSelection) clearSelection.hidden = true;
        map?.setView(center, 17);
        status.textContent = "Selection cleared. Select a building marker or search campus.";
    }
    if (clearSelection) clearSelection.addEventListener("click", clearBuildingSelection);
    function select(b) {
        destination = b;
        element.dispatchEvent(new CustomEvent("campus:destination", { detail: b }));
        selection.hidden = false; selection.replaceChildren();
        const body = document.createElement("div"); body.className = "campus-selection-body";
        const heading = document.createElement("h2"); heading.className = "h4"; heading.dir = "auto"; heading.textContent = b.name + " · " + b.code;
        const detail = document.createElement("p"); detail.dir = "auto"; detail.textContent = b.services;
        const link = document.createElement("a"); link.href = b.url; link.className = "btn btn-sm btn-outline-secondary"; link.textContent = b.category === "Room" ? "View Room" : "View Building";
        const distancePanel = document.createElement("div"); distancePanel.id = "finder-distance-panel"; distancePanel.className = "finder-distance-panel"; distancePanel.setAttribute("role", "status");
        body.append(heading, detail); if (!walkingRoute) body.append(distancePanel); body.append(link); selection.append(body);
        if (b.category === "Room") {
            const buildingLink = document.createElement("a"); buildingLink.href = "/Campus/Building/" + b.buildingId; buildingLink.className = "btn btn-outline-primary ms-2"; buildingLink.textContent = "View Building"; body.append(buildingLink);
        }
        window.appendCampusGoogleMapsActions(body, b.googleMaps, walkingRoute ? null : b.campusWalkingRouteUrl);
        if (selected) selected.setStyle({ color: "#176b87", radius: 9, fillColor: "#176b87" });
        selected = null;
        updateDistance();
        if (whereTo && b) {
            const key = markerKey(b);
            const id = String(b.buildingId || "");
            const matchingOption = Array.from(whereTo.options).find(o =>
                o.value === key ||
                o.value === id ||
                o.dataset.key === key ||
                o.dataset.id === id
            );
            if (matchingOption) {
                whereTo.value = matchingOption.value;
            }
        }
        if (clearSelection) clearSelection.hidden = false;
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
        const marker = L.circleMarker([b.latitude, b.longitude], { radius: 9, color: "#176b87", fillColor: "#176b87", fillOpacity: .9, weight: 3, bubblingMouseEvents: false, className: "campus-building-marker" }).addTo(map).bindPopup(label).on("click", () => select(b));
        markers.set(markerKey(b), marker); return marker;
    }
    function populateWhereTo(buildingsList) {
        if (!whereTo) return;
        whereTo.length = 1;
        buildingLookup.clear();
        const sorted = [...buildingsList].sort((a, b) => (a.name || "").localeCompare(b.name || "", "ar"));
        for (const b of sorted) {
            const key = markerKey(b);
            buildingLookup.set(key, b);
            if (b.buildingId != null) buildingLookup.set(String(b.buildingId), b);
            if (valid(b)) buildingLookup.set(`${b.latitude},${b.longitude}`, b);

            const opt = document.createElement("option");
            opt.value = key;
            opt.textContent = b.code ? `${b.name} (${b.code})` : b.name;
            opt.dataset.key = key;
            if (b.buildingId != null) opt.dataset.id = String(b.buildingId);
            if (valid(b)) {
                opt.dataset.lat = String(b.latitude);
                opt.dataset.lng = String(b.longitude);
            }
            whereTo.appendChild(opt);

            if (b.services) {
                const faculties = b.services.split(" · ").map(s => s.trim()).filter(Boolean);
                for (const f of faculties) {
                    if (f.toLowerCase() === (b.name || "").toLowerCase()) continue;
                    const fOpt = document.createElement("option");
                    fOpt.value = key;
                    fOpt.textContent = `${f} (${b.name})`;
                    fOpt.dataset.key = key;
                    if (b.buildingId != null) fOpt.dataset.id = String(b.buildingId);
                    if (valid(b)) {
                        fOpt.dataset.lat = String(b.latitude);
                        fOpt.dataset.lng = String(b.longitude);
                    }
                    whereTo.appendChild(fOpt);
                }
            }
        }
    }
    if (whereTo) {
        whereTo.addEventListener("change", () => {
            const val = whereTo.value;
            if (!val) {
                clearBuildingSelection();
                return;
            }
            const opt = whereTo.selectedOptions?.[0];
            let target = buildingLookup.get(val);
            if (!target && opt) {
                if (opt.dataset.key) target = buildingLookup.get(opt.dataset.key);
                if (!target && opt.dataset.id) target = buildingLookup.get(opt.dataset.id) || buildingLookup.get("building-" + opt.dataset.id);
                if (!target && opt.dataset.lat && opt.dataset.lng) target = buildingLookup.get(`${opt.dataset.lat},${opt.dataset.lng}`);
            }
            if (target) {
                select(target);
            }
        });
    }
    async function json(url, signal) { const response = await fetch(url, { signal }); if (!response.ok) throw new Error("Request failed"); return response.json(); }
    document.getElementById("campus-finder-search").addEventListener("submit", async event => {
        event.preventDefault(); request?.abort(); request = new AbortController();
        try {
            const buildings = await json("/Campus/Suggestions?search=" + encodeURIComponent(document.getElementById("map-search").value), request.signal);
            results.replaceChildren();
            for (const b of buildings) {
                const button = document.createElement("button"); button.type = "button"; button.className = "list-group-item list-group-item-action"; button.dir = "auto"; button.textContent = b.code + " · " + b.name; button.addEventListener("click", () => select(b)); results.append(button);
            }
            status.textContent = buildings.length ? "Select a building or room from the search results." : "No matching buildings or rooms found.";
        } catch (error) { if (error.name !== "AbortError") status.textContent = "Campus search is unavailable. Please try again."; }
    });
    document.getElementById("finder-recenter").addEventListener("click", () => map?.setView(center, 17));
    const locate = document.getElementById("finder-locate");
    if (map) {
        locate.hidden = false;
        locate.addEventListener("click", () => {
            clearLocation.click();
            const requestId = ++locationRequest;
            locate.disabled = true;
            status.textContent = "Requesting your location...";
            window.CampusLocation?.clear(status.textContent);
            const failed = error => {
                if (requestId !== locationRequest) return;
                locate.disabled = false;
                status.textContent = error?.code === 1 ? "Location permission was denied. Allow location access in your browser and choose Use My Location again." :
                    error?.code === 3 ? "Your location request timed out. Choose Use My Location to try again." :
                    "Your location is unavailable. Use a secure HTTPS connection and enable device location, then try again.";
                window.CampusLocation?.clear(status.textContent);
            };
            if (!navigator.geolocation || !window.isSecureContext) { failed(); return; }
            try { navigator.geolocation.getCurrentPosition(position => {
                if (requestId !== locationRequest) return;
                locate.disabled = false;
                const p = { latitude: position.coords.latitude, longitude: position.coords.longitude, accuracy: position.coords.accuracy };
                if (!valid(p)) { failed(); return; }
                setOrigin(p, "Your current browser location", "browser");
            }, failed, { enableHighAccuracy: true, timeout: 15000, maximumAge: 0 }); } catch { failed(); }
        });
    }
    const savedLocation = window.CampusLocation?.get();
    if (map && savedLocation) setOrigin(savedLocation, savedLocation.source === "manual" ? "Your selected map location" : "Your last browser location", savedLocation.source, false);
    (async () => {
        let buildings = [];
        try {
            buildings = await json("/Campus/Markers");
        } catch {
            status.textContent = "Building markers could not load. Try Campus Directory.";
        }
        const data = buildings || [];
        if (map) {
            data.filter(valid).forEach(addMarker);
            status.textContent = data.length ? "Select a building marker or search campus." : "Explore Zarqa University. Building positions have not been configured yet.";
        }
        populateWhereTo(data);
        if (element.dataset.destination) {
            try {
                select(await json("/Campus/Destination?key=" + encodeURIComponent(element.dataset.destination)));
            } catch {
                status.textContent = "This building is no longer available. Search for another building.";
            }
        }
    })();
})();
