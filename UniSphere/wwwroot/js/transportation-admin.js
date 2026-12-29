(() => {
    "use strict";
    const ar = document.documentElement.lang === "ar";
    const tiles = () => L.tileLayer("https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png", {
        maxZoom: 19,
        attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>'
    });

    const createElement = document.getElementById("route-create-map");
    if (createElement && window.L) {
        const createForm = createElement.closest("form");
        const createLat = document.getElementById("new-route-latitude");
        const createLng = document.getElementById("new-route-longitude");
        const createSave = document.getElementById("create-route-submit");
        const createStatus = document.getElementById("route-create-map-status");
        const createMap = L.map(createElement).setView([31.95, 35.91], 10);
        tiles().addTo(createMap);
        let createMarker;
        createMap.on("click", event => {
            createLat.value = event.latlng.lat;
            createLng.value = event.latlng.lng;
            if (createMarker) createMarker.setLatLng(event.latlng);
            else createMarker = L.circleMarker(event.latlng, { radius: 9, color: "#075cbb", weight: 3, fillColor: "#54a6ff", fillOpacity: .95 }).addTo(createMap);
            createStatus.textContent = `${event.latlng.lat.toFixed(6)}, ${event.latlng.lng.toFixed(6)}`;
            createSave.disabled = false;
        });
        createForm.addEventListener("submit", event => {
            if (!createLat.value || !createLng.value || (Number(createLat.value) === 0 && Number(createLng.value) === 0)) {
                event.preventDefault();
                window.alert(ar ? "حدد موقع أول نقطة على الخريطة." : "Select the primary pickup location on the map.");
            }
        });
        new ResizeObserver(() => createMap.invalidateSize()).observe(createElement);
    }

    const config = window.routePickupEditor;
    const element = document.getElementById("route-pickup-map");
    if (!config || !element || !window.L) return;
    const form = document.getElementById("pickup-point-form");
    const id = document.getElementById("pickup-id");
    const lat = document.getElementById("pickup-latitude");
    const lng = document.getElementById("pickup-longitude");
    const arabic = document.getElementById("pickup-arabic");
    const english = document.getElementById("pickup-english");
    const status = document.getElementById("pickup-coordinate-status");
    const save = document.getElementById("pickup-save");
    const primaryLat = document.getElementById("primary-pickup-latitude");
    const primaryLng = document.getElementById("primary-pickup-longitude");
    const primaryArabic = document.querySelector('[name="PickupAr"]');
    const primaryEnglish = document.querySelector('[name="PickupEn"]');
    const primarySummary = document.getElementById("primary-pickup-summary");
    const map = L.map(element).setView([config.primary.lat, config.primary.lng], 11);
    tiles().addTo(map);
    const markers = new Map();
    let mode = "primary";
    let draftMarker;
    let activeMarker = L.circleMarker([config.primary.lat, config.primary.lng], {
        radius: 10, color: "#9b271f", weight: 3, fillColor: "#ed6a5a", fillOpacity: 1
    }).addTo(map).bindTooltip(ar ? config.primary.ar : config.primary.en);
    const updatePrimarySummary = () => {
        primarySummary.textContent = `${ar ? primaryArabic.value : primaryEnglish.value} · ${Number(primaryLat.value).toFixed(5)}, ${Number(primaryLng.value).toFixed(5)}`;
        activeMarker.setTooltipContent(ar ? primaryArabic.value : primaryEnglish.value);
    };
    const selectPrimary = () => {
        if (id.value === "0" && draftMarker) {
            map.removeLayer(draftMarker);
            draftMarker = null;
            document.getElementById("pickup-draft-row")?.remove();
        }
        mode = "primary";
        id.value = "0";
        primaryMarker.setLatLng([Number(primaryLat.value), Number(primaryLng.value)]);
        updatePrimarySummary();
        status.textContent = `${Number(primaryLat.value).toFixed(6)}, ${Number(primaryLng.value).toFixed(6)}`;
        activeMarker = primaryMarker;
        map.panTo([Number(primaryLat.value), Number(primaryLng.value)]);
    };
    const primaryMarker = activeMarker;
    primaryMarker.on("click", selectPrimary);
    const pointName = point => ar ? point.ar : point.en;
    const setPosition = (point, marker) => {
        lat.value = point.lat;
        lng.value = point.lng;
        marker.setLatLng([point.lat, point.lng]);
        if (id.value !== "0") {
            const coordinates = document.querySelector(`[data-stop-id="${id.value}"] .transport-stop-select span`);
            if (coordinates) coordinates.textContent = `${Number(point.lat).toFixed(5)}, ${Number(point.lng).toFixed(5)}`;
        }
        status.textContent = `${Number(point.lat).toFixed(6)}, ${Number(point.lng).toFixed(6)}`;
        save.disabled = false;
    };
    const startEdit = point => {
        if (draftMarker) {
            map.removeLayer(draftMarker);
            draftMarker = null;
            document.getElementById("pickup-draft-row")?.remove();
        }
        mode = "stop";
        id.value = point.id;
        arabic.value = point.ar;
        english.value = point.en;
        activeMarker = markers.get(point.id);
        setPosition(point, activeMarker);
        map.panTo([point.lat, point.lng]);
    };
    for (const point of config.stops) {
        const marker = L.marker([point.lat, point.lng]).addTo(map).bindTooltip(pointName(point));
        marker.on("click", () => startEdit(point));
        markers.set(point.id, marker);
    }
    document.querySelectorAll("[data-edit-stop]").forEach(button => {
        button.addEventListener("click", () => {
            const point = config.stops.find(item => item.id === Number(button.dataset.editStop));
            if (point) startEdit(point);
        });
    });
    document.getElementById("pickup-primary-mode").addEventListener("click", selectPrimary);
    document.getElementById("pickup-primary-select").addEventListener("click", selectPrimary);
    [primaryArabic, primaryEnglish].forEach(input => input.addEventListener("input", updatePrimarySummary));
    [arabic, english].forEach(input => input.addEventListener("input", () => {
        if (mode !== "stop") return;
        if (activeMarker) activeMarker.setTooltipContent(ar ? arabic.value : english.value);
        const draftName = document.querySelector("#pickup-draft-row strong");
        if (draftName) draftName.textContent = ar ? arabic.value : english.value;
        if (id.value !== "0") {
            const row = document.querySelector(`[data-stop-id="${id.value}"] .transport-stop-select strong`);
            if (row) row.textContent = ar ? arabic.value : english.value;
        }
    }));
    document.getElementById("pickup-new").addEventListener("click", () => {
        if (draftMarker) map.removeLayer(draftMarker);
        document.getElementById("pickup-draft-row")?.remove();
        draftMarker = null;
        mode = "stop";
        id.value = "0";
        arabic.value = english.value = "";
        lat.value = lng.value = "";
        activeMarker = null;
        save.disabled = true;
        status.textContent = ar ? "انقر على الخريطة لتحديد موقع نقطة إضافية." : "Click the map to set an additional pickup point.";
    });
    map.on("click", event => {
        if (mode === "primary") {
            primaryLat.value = event.latlng.lat;
            primaryLng.value = event.latlng.lng;
            primaryMarker.setLatLng(event.latlng);
            updatePrimarySummary();
            status.textContent = `${event.latlng.lat.toFixed(6)}, ${event.latlng.lng.toFixed(6)}`;
            return;
        }
        if (id.value === "0" && !arabic.value.trim() && !english.value.trim()) {
            const name = window.prompt(config.labels.namePrompt);
            if (name === null) return;
            arabic.value = english.value = name.trim();
        }
        const point = { lat: event.latlng.lat, lng: event.latlng.lng };
        if (activeMarker) activeMarker.setLatLng(event.latlng);
        else {
            activeMarker = L.marker(event.latlng).addTo(map);
            draftMarker = activeMarker;
        }
        setPosition(point, activeMarker);
        if (id.value === "0") {
            let row = document.getElementById("pickup-draft-row");
            if (!row) {
                row = document.createElement("li");
                row.id = "pickup-draft-row";
                row.className = "transport-draft-row";
                row.innerHTML = "<span><strong></strong><small></small></span>";
                document.getElementById("pickup-point-list").append(row);
            }
            row.querySelector("strong").textContent = ar ? arabic.value : english.value;
            row.querySelector("small").textContent = `${Number(point.lat).toFixed(5)}, ${Number(point.lng).toFixed(5)} · ${ar ? "غير محفوظة" : "unsaved"}`;
        }
    });
    form.addEventListener("submit", event => {
        if (!lat.value || !lng.value || !arabic.value.trim() || !english.value.trim()) {
            event.preventDefault();
            window.alert(ar ? "أدخل الاسمين وحدد الموقع على الخريطة." : "Enter both names and select a location on the map.");
        }
    });
    const bounds = L.latLngBounds([[config.primary.lat, config.primary.lng], ...config.stops.map(point => [point.lat, point.lng])]);
    if (bounds.isValid()) map.fitBounds(bounds.pad(0.2), { maxZoom: 14 });
    new ResizeObserver(() => map.invalidateSize()).observe(element);
})();
