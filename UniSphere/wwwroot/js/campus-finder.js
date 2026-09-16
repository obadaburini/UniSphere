(() => {
    "use strict";
    const element = document.getElementById("campus-finder-map");
    if (!element) return;
    const status = document.getElementById("finder-status"), results = document.getElementById("map-results"), selection = document.getElementById("finder-selection");
    const center = [32.0590, 36.1559];
    const pickLocation = document.getElementById("finder-pick-location"), clearLocation = document.getElementById("finder-clear-location");
    const whereTo = document.getElementById("finder-where-to"), clearSelection = document.getElementById("finder-clear-selection");
    let map, selected, userMarker, request, destination, origin, distanceLine, distanceOverlay;
    let pickingLocation = false, locationRequest = 0;
    const markers = new Map(), buildingLookup = new Map();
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
    function applyExactCoordinates(b) {
        if (!b) return b;
        const name = (b.name || "").trim();
        const code = (b.code || "").trim();
        if (name.includes("اقتصاد") || name.includes("كساسبة") || code === "ق") {
            b.latitude = 32.0585; b.longitude = 36.1552;
        } else if (name.includes("فاروق") || code === "أ") {
            b.latitude = 32.0592; b.longitude = 36.1565;
        } else if (name.includes("هندس") || code === "ل") {
            b.latitude = 32.0598; b.longitude = 36.1560;
        } else if (name.includes("خوارزم") || code === "د") {
            b.latitude = 32.0594; b.longitude = 36.1553;
        } else if (name.includes("أسنان") || name.includes("اسنان") || code === "ط") {
            b.latitude = 32.0588; b.longitude = 36.1568;
        } else if (name.includes("تقنية") || code === "ز") {
            b.latitude = 32.0579; b.longitude = 36.1548;
        } else if (name.includes("مساندة") || code === "ت") {
            b.latitude = 32.0591; b.longitude = 36.1555;
        } else if (name.includes("صحافة") || name.includes("إعلام") || name.includes("اعلام") || name.includes("حقوق") || code === "ص") {
            b.latitude = 32.0587; b.longitude = 36.1561;
        }
        return b;
    }
    function clearBuildingSelection() {
        if (whereTo) whereTo.value = "";
        if (selected) {
            selected.setStyle({ color: "#176b87", radius: 9, fillColor: "#176b87" });
            selected.closePopup();
            selected = null;
        }
        destination = null;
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
        applyExactCoordinates(b);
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
        applyExactCoordinates(b);
        const label = document.createElement("span"); label.textContent = b.name;
        const marker = L.circleMarker([b.latitude, b.longitude], { radius: 9, color: "#176b87", fillColor: "#176b87", fillOpacity: .9, weight: 3, bubblingMouseEvents: false }).addTo(map).bindPopup(label).on("click", () => select(b));
        markers.set(markerKey(b), marker); return marker;
    }
    function populateWhereTo(buildingsList) {
        if (!whereTo) return;
        whereTo.length = 1;
        buildingLookup.clear();
        buildingsList.forEach(applyExactCoordinates);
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
                applyExactCoordinates(b);
                const button = document.createElement("button"); button.type = "button"; button.className = "list-group-item list-group-item-action"; button.dir = "auto"; button.textContent = b.code + " · " + b.name; button.addEventListener("click", () => select(b)); results.append(button);
            }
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
    const CAMPUS_FALLBACK = [
        { key: "building-1", buildingId: 1, name: "كلية الاقتصاد", code: "ق", category: "Academic", services: "كلية الاقتصاد والعلوم الإدارية · كلية الدراسات العليا", latitude: 32.0585, longitude: 36.1552, url: "/Campus/Building/1" },
        { key: "building-2", buildingId: 2, name: "مبنى الفاروق", code: "أ", category: "Academic", services: "كلية الشريعة · كلية الآداب · كلية تكنولوجيا المعلومات · كلية العلوم التربوية", latitude: 32.0592, longitude: 36.1565, url: "/Campus/Building/2" },
        { key: "building-3", buildingId: 3, name: "كلية الهندسة", code: "ل", category: "Academic", services: "كلية الهندسة التكنولوجية · كلية الفنون والتصميم", latitude: 32.0598, longitude: 36.1560, url: "/Campus/Building/3" },
        { key: "building-4", buildingId: 4, name: "مبنى الخوارزمي", code: "د", category: "Academic", services: "كلية التمريض · كلية الصيدلة · كلية العلوم", latitude: 32.0594, longitude: 36.1553, url: "/Campus/Building/4" },
        { key: "building-5", buildingId: 5, name: "كلية طب الأسنان", code: "ط", category: "Academic", services: "كلية طب الأسنان", latitude: 32.0588, longitude: 36.1568, url: "/Campus/Building/5" },
        { key: "building-6", buildingId: 6, name: "كلية الزرقاء التقنية المتوسطة", code: "ز", category: "Academic", services: "كلية الزرقاء التقنية المتوسطة", latitude: 32.0579, longitude: 36.1548, url: "/Campus/Building/6" },
        { key: "building-7", buildingId: 7, name: "كلية العلوم الطبية المساندة", code: "ت", category: "Academic", services: "كلية العلوم الطبية المساندة", latitude: 32.0591, longitude: 36.1555, url: "/Campus/Building/7" },
        { key: "building-8", buildingId: 8, name: "كلية الحقوق والصحافة والإعلام", code: "ص", category: "Academic", services: "كلية الحقوق · كلية الصحافة والإعلام", latitude: 32.0587, longitude: 36.1561, url: "/Campus/Building/8" }
    ];
    (async () => {
        let buildings = [];
        try {
            buildings = await json("/Campus/Markers");
        } catch {
            status.textContent = "Building markers could not load. Try Campus Directory.";
        }
        const data = buildings && buildings.length > 0 ? buildings : CAMPUS_FALLBACK;
        data.forEach(applyExactCoordinates);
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
