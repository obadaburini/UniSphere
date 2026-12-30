(() => {
    "use strict";
    const el = id => document.getElementById(id);
    const text = (ar, en) => document.documentElement.lang.startsWith("ar") ? ar : en;
    const center = [32.03, 36.12];
    const routes = JSON.parse(el("admin-route-data")?.textContent || "[]");
    function visibleMap(id) {
        const element = el(id);
        return element && !element.closest("[hidden]") && window.L ? TransportationMap.create(element, center, 11).map : null;
    }
    function linkRoute(select, link, changed = () => {}) {
        if (!select?.length) return;
        function update() {
            if (link) link.href = select.selectedOptions[0].dataset.url;
            changed(select.value);
        }
        select.addEventListener("change", update);
        update();
    }
    const preview = visibleMap("route-preview-map");
    const layers = preview && L.layerGroup().addTo(preview);
    linkRoute(el("admin-route-select"), el("admin-route-edit"), value => {
        const route = routes.find(item => item.id === Number(value));
        const status = el("admin-route-status");
        status.textContent = route.active ? status.dataset.active : status.dataset.inactive;
        if (!preview) return;
        layers.clearLayers();
        const line = L.polyline(route.points.map(point => [point.lat, point.lng]), { color: "#137be8", weight: 5 }).addTo(layers);
        for (const point of route.points) {
            const label = document.createElement("span");
            label.textContent = point.name;
            L.marker([point.lat, point.lng], { icon: TransportationMap.icon(false), title: point.name }).bindPopup(label).addTo(layers);
        }
        preview.fitBounds(line.getBounds(), { padding: [34, 34], maxZoom: 15, animate: false });
    });
    linkRoute(el("stop-route-select"), el("stop-route-edit"));
    linkRoute(el("schedule-route-select"), el("schedule-route-edit"), value => {
        for (const item of document.querySelectorAll("[data-schedule-route]")) {
            const id = item.dataset.scheduleRoute;
            item.hidden = id !== "0" && id !== value;
            if (id === "0") item.querySelector("[name=BusRouteId]").value = value;
        }
    });

    function setCoordinates(lat, lng, point) {
        lat.value = point.lat.toFixed(7);
        lng.value = L.Util.wrapNum(point.lng, [-180, 180], true).toFixed(7);
        return [Number(lat.value), Number(lng.value)];
    }
    function draftPin(map, point, bus, capture) {
        const marker = L.marker(point, { draggable: true, icon: TransportationMap.icon(bus), zIndexOffset: 1000 }).addTo(map);
        marker.on("dragend", () => capture(marker.getLatLng()));
        return marker;
    }
    const disclosure = el("route-create");
    if (disclosure) {
        let map, marker;
        disclosure.addEventListener("toggle", () => {
            if (!disclosure.open || map) return;
            map = visibleMap("route-create-map");
            if (!map) return;
            function capture(point) {
                const coords = setCoordinates(el("new-route-latitude"), el("new-route-longitude"), point);
                if (marker) marker.setLatLng(coords);
                else marker = draftPin(map, coords, false, capture);
                el("create-route-submit").disabled = false;
                el("route-create-map-status").textContent = text("تم تحديد أول محطة.", "Primary pickup selected.");
            }
            map.on("click", event => capture(event.latlng));
            el("route-create-center").onclick = () => capture(map.getCenter());
        });
    }

    const fleetMap = visibleMap("fleet-map");
    const dropdown = el("fleet-select");
    if (dropdown && !dropdown.closest("[hidden]")) {
        const status = el("fleet-status"), useCenter = el("fleet-center");
        const forms = [...document.querySelectorAll("[data-fleet-form]")];
        let form, placing = false, marker;
        const field = name => form.elements.namedItem(name);
        function mode(active) {
            placing = active;
            form.querySelector("[data-place-bus]").setAttribute("aria-pressed", String(active));
            useCenter.disabled = !active;
            if (marker) marker.dragging[active ? "enable" : "disable"]();
            el("fleet-map").classList.toggle("transport-placing", active);
            status.textContent = !fleetMap ? text("الخريطة غير متاحة.", "The map is unavailable.") : active
                ? text("انقر على الخريطة أو اسحب العلامة لتحديد الموقع.", "Click the map or drag the pin to set the demo location.")
                : text("فعّل تحديد الموقع لتحريك علامة الباص.", "Enable location editing to move the bus marker.");
        }
        function capture(point) {
            if (!placing) return;
            const coords = setCoordinates(field("DemoLatitude"), field("DemoLongitude"), point);
            if (marker) marker.setLatLng(coords);
            else marker = draftPin(fleetMap, coords, true, capture);
            status.textContent = text("تم تحديد الموقع. احفظ الباص لتثبيته.", "Location selected. Save the bus to keep it.");
        }
        function selectBus() {
            marker?.remove();
            marker = null;
            forms.forEach(item => { item.hidden = item.dataset.fleetForm !== dropdown.value; });
            form = forms.find(item => !item.hidden);
            if (fleetMap && field("DemoLatitude").value && field("DemoLongitude").value) {
                const point = [Number(field("DemoLatitude").value), Number(field("DemoLongitude").value)];
                marker = draftPin(fleetMap, point, true, capture);
                fleetMap.panTo(point, { duration: 0.4 });
            }
            mode(false);
        }
        for (const item of forms) {
            const button = item.querySelector("[data-place-bus]");
            button.disabled = !fleetMap;
            button.onclick = () => mode(!placing);
            item.querySelector("[data-clear-bus]").onclick = () => {
                field("DemoLatitude").value = field("DemoLongitude").value = "";
                marker?.remove();
                marker = null;
                status.textContent = text("تم مسح الموقع من النموذج. احفظ الباص لتأكيده.", "Location cleared from the form. Save the bus to confirm.");
            };
        }
        fleetMap?.on("click", event => capture(event.latlng));
        useCenter.onclick = () => capture(fleetMap.getCenter());
        dropdown.onchange = selectBus;
        selectBus();
    }

    const config = window.routePickupEditor;
    const map = config && visibleMap("route-pickup-map");
    if (map) {
        const form = el("pickup-point-form");
        const id = el("pickup-id"), lat = el("pickup-latitude"), lng = el("pickup-longitude");
        const arabic = el("pickup-arabic"), english = el("pickup-english"), sequence = el("pickup-sequence");
        const status = el("pickup-coordinate-status"), save = el("pickup-save"), newStop = el("pickup-new");
        const primaryLat = el("primary-pickup-latitude"), primaryLng = el("primary-pickup-longitude");
        const primaryButton = el("pickup-primary-mode"), useCenter = el("pickup-center");
        const points = [config.primary, ...config.stops];
        let mode = "browse", draft;
        const line = L.polyline(points.map(point => [point.lat, point.lng]), { color: "#137be8", weight: 5 }).addTo(map);
        map.fitBounds(line.getBounds(), { padding: [35, 35], maxZoom: 15, animate: false });

        function setMode(next) {
            draft?.remove();
            draft = null;
            mode = next;
            el("route-pickup-map").classList.toggle("transport-placing", mode !== "browse");
            primaryButton.setAttribute("aria-pressed", String(mode === "primary"));
            newStop.setAttribute("aria-pressed", String(mode === "stop" && id.value === "0"));
            useCenter.disabled = mode === "browse";
            status.textContent = mode === "browse" ? text("وضع تصفّح الخريطة.", "Browsing the map.")
                : text("انقر لتحديد الموقع أو اسحب العلامة.", "Click to place the pin or drag it to adjust.");
        }
        function capture(point) {
            if (mode === "browse") return;
            const primary = mode === "primary";
            const coords = setCoordinates(primary ? primaryLat : lat, primary ? primaryLng : lng, point);
            if (draft) draft.setLatLng(coords);
            else draft = draftPin(map, coords, false, capture);
            if (!primary) save.disabled = false;
            status.textContent = text("تم تحديد الموقع. احفظ التغييرات لتثبيته.", "Location selected. Save your changes to keep it.");
        }
        function editStop(point) {
            id.value = point?.id ?? 0;
            arabic.value = point?.ar ?? "";
            english.value = point?.en ?? "";
            sequence.value = point?.sequence ?? sequence.dataset.next;
            lat.value = lng.value = "";
            save.disabled = true;
            setMode("stop");
            if (point) {
                capture(L.latLng(point.lat, point.lng));
                map.panTo([point.lat, point.lng], { duration: 0.4 });
            }
            arabic.focus({ preventScroll: true });
        }
        function editPrimary() {
            setMode("primary");
            const point = L.latLng(Number(primaryLat.value), Number(primaryLng.value));
            capture(point);
            map.panTo(point, { duration: 0.4 });
            el("route-pickup-map").scrollIntoView({ block: "nearest" });
        }
        for (const point of points) {
            L.marker([point.lat, point.lng], { icon: TransportationMap.icon(false), title: text(point.ar, point.en) })
                .bindPopup(TransportationMap.popup(point.ar, point.en)).addTo(map);
        }
        document.querySelectorAll("[data-edit-stop]").forEach(button => {
            button.onclick = () => editStop(config.stops.find(point => point.id === Number(button.dataset.editStop)));
        });
        primaryButton.onclick = el("pickup-primary-select").onclick = editPrimary;
        newStop.onclick = () => editStop();
        el("pickup-browse").onclick = () => setMode("browse");
        useCenter.onclick = () => capture(map.getCenter());
        map.on("click", event => capture(event.latlng));
        form.addEventListener("submit", event => {
            if (!lat.value || !lng.value) {
                event.preventDefault();
                status.textContent = text("حدد موقع المحطة قبل الحفظ.", "Select the stop location before saving.");
            }
        });
        setMode("browse");
    }

    document.addEventListener("submit", event => {
        if (event.defaultPrevented || !event.target.closest(".transport-admin-section")) return;
        if (event.target.dataset.submitting) {
            event.preventDefault();
            return;
        }
        event.target.dataset.submitting = "true";
        event.submitter?.setAttribute("aria-busy", "true");
    });
    window.addEventListener("pageshow", event => {
        if (!event.persisted) return;
        document.querySelectorAll("[data-submitting]").forEach(form => delete form.dataset.submitting);
        document.querySelectorAll("[aria-busy=true]").forEach(button => button.removeAttribute("aria-busy"));
    });
})();
