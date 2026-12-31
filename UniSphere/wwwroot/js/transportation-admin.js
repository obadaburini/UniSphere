(() => {
    "use strict";
    const el = id => document.getElementById(id);
    const text = (ar, en) => document.documentElement.lang.startsWith("ar") ? ar : en;
    const center = [32.03, 36.12];
    function visibleMap(id) {
        const element = el(id);
        if (!element || element.closest("[hidden]") || !window.L) return null;
        const result = TransportationMap.create(element, center, 11);
        if (id === "route-preview-map") result.tiles.on("tileerror", () => {
            el("ta-map-note").textContent = text("بعض أجزاء الخريطة غير متاحة.","Some tiles are unavailable.");
        });
        return result.map;
    }
    const search = el("route-search");
    if (search) {
        const menu = search.closest("details");
        const links = [...menu.querySelectorAll("a")];
        const normalize = value => value.normalize("NFKD").replace(/[\p{M}ـ]/gu, "").trim().toLowerCase();
        menu.addEventListener("toggle", () => { if (menu.open) search.focus(); });
        document.addEventListener("click", event => { if (!menu.contains(event.target)) menu.open = false; });
        search.oninput = () => {
            for (const link of links) link.hidden = !normalize(link.dataset.search).includes(normalize(search.value));
            menu.querySelector("small").hidden = links.some(link => !link.hidden);
        };
        menu.onkeydown = event => {
            if (event.key === "Escape") { menu.open = false; menu.querySelector("summary").focus(); }
            if (event.key === "Enter" && event.target === search) links.find(link => !link.hidden)?.click();
        };
    }
    const preview = visibleMap("route-preview-map");
    if (el("admin-route-data")) setupRoute(JSON.parse(el("admin-route-data").textContent));

    function setupRoute({ primary, stops, terminal, buses }) {
        const form = el("ta-stop"), list = el("ta-list"), saveOrder = el("ta-order-save");
        const note = el("ta-map-note"), toggle = el("ta-show");
        const layer = preview && L.layerGroup().addTo(preview);
        const fleet = preview && L.layerGroup().addTo(preview);
        let draft, line, moving, roads, dirty = false;
        const coords = point => [point.lat, point.lng];
        function fit() {
            const bounds = line.getBounds();
            if (toggle.checked) buses.forEach(bus => bounds.extend(coords(bus)));
            preview.fitBounds(bounds, { padding: [44, 60], maxZoom: 16, animate: false });
        }
        function draw() {
            if (!preview) return;
            layer.clearLayers();
            const points = [primary, ...stops, ...terminal];
            const nodes = points.map(coords);
            const path = roads?.[JSON.stringify(nodes)]?.forward;
            line = L.polyline(path?.length ? [nodes[0], ...path, nodes.at(-1)] : nodes, { color: "#1d5bd6", weight: 5 }).addTo(layer);
            points.forEach((point, index) => {
                const label = document.createElement("span");
                label.textContent = point.name;
                const marker = L.marker(coords(point), { title: point.name, icon: TransportationMap.station(index+1) })
                    .bindPopup(label, { autoPan: false }).addTo(layer);
                const row = list.querySelector('[data-stop="' + point.id + '"]');
                marker.on("click", () => {
                    list.querySelector(".is-current")?.classList.remove("is-current");
                    el("route-preview-map").querySelector(".is-current")?.classList.remove("is-current");
                    marker.getElement().classList.add("is-current");
                    row?.classList.add("is-current");
                });
                if (row) row.querySelector("button").onclick = () => marker.fire("click");
            });
        }
        function move(from, to) {
            if (!form?.hidden || from === to || from < 0 || to < 0 || to >= stops.length) return;
            stops.splice(to, 0, stops.splice(from, 1)[0]);
            dirty = true;
            render();
            list.children[to].querySelector("button").focus({ preventScroll: true });
        }
        function render() {
            list.replaceChildren();
            if (form) {
                saveOrder.disabled = !dirty;
                el("ta-new").disabled = dirty || !form.hidden || !preview || stops.length >= 999;
            }
            stops.forEach((point, index) => {
                const row = document.createElement("li");
                row.dataset.stop = point.id;
                function button(label, action, icon) {
                    const control = document.createElement("button");
                    control.type = "button";
                    control.title = label;
                    control.setAttribute("aria-label", label);
                    control.onclick = action;
                    if (icon) control.className = "bi bi-" + icon;
                    else control.textContent = label;
                    row.append(control);
                    return control;
                }
                button(point.name, null);
                if (form) {
                    const id = document.createElement("input");
                    id.type = "hidden"; id.name = "stopIds"; id.value = point.id;
                    row.append(id);
                    button(text("تحريك لأعلى","Move up"), () => move(index,index-1), "arrow-up").disabled = !form.hidden || !index;
                    button(text("تحريك لأسفل","Move down"), () => move(index,index+1), "arrow-down").disabled = !form.hidden || index === stops.length-1;
                    button(text("تعديل","Edit"), () => edit(point), "pencil").disabled = dirty || !form.hidden || !preview;
                    row.draggable = form.hidden;
                    row.ondragstart = event => { moving = index; event.dataTransfer.setData("text/plain", String(point.id)); };
                    row.ondragover = event => event.preventDefault();
                    row.ondrop = event => { event.preventDefault(); if (Number.isInteger(moving)) move(moving,index); moving = null; };
                    row.ondragend = () => { moving = null; };
                }
                list.append(row);
            });
            draw();
        }
        render();
        if (!preview) {
            note.textContent = text("الخريطة غير متاحة.","Map unavailable.");
            el("ta-fit").disabled = toggle.disabled = true;
            return;
        }
        preview.attributionControl.addAttribution("OSRM");
        fetch(preview.getContainer().dataset.roads).then(response => response.json()).then(data => {
            roads = data.routes;
            const nodes = [primary, ...stops, ...terminal].map(coords);
            const path = roads?.[JSON.stringify(nodes)]?.forward;
            if (path?.length) line.setLatLngs([nodes[0], ...path, nodes.at(-1)]);
        }).catch(() => { note.textContent = text("مسار تقريبي بين المحطات.","Approximate path between stops."); });
        for (const bus of buses) {
            const title = text("موقع تجريبي · ","Demo location · ") + bus.name;
            const icon = TransportationMap.icon(true);
            icon.options.iconAnchor = [17, 54];
            L.marker(coords(bus), { icon, title, zIndexOffset: 600 }).bindTooltip(title).addTo(fleet);
        }
        toggle.onchange = () => toggle.checked ? fleet.addTo(preview) : fleet.remove();
        el("ta-fit").onclick = fit;
        fit();
        if (!form) return;
        const fields = form.elements;
        const nextSequence = fields.Sequence.value;
        function capture(point) {
            if (form.hidden) return;
            const value = setCoordinates(fields.Latitude, fields.Longitude, point);
            if (draft) draft.setLatLng(value);
            else draft = draftPin(preview, value, false, capture);
            draft.getElement().classList.add("ta-pending");
            el("ta-save").disabled = false;
            el("ta-instruction").textContent = text("موقع غير محفوظ. اسحب العلامة لتعديله.","Unsaved location. Drag the pin to adjust.");
        }
        function edit(point) {
            form.reset();
            fields.Id.value = "0"; fields.Sequence.value = nextSequence;
            fields.Latitude.value = fields.Longitude.value = "";
            form.hidden = false;
            el("ta-save").disabled = true;
            el("ta-instruction").textContent = text("اضغط على الخريطة لتحديد الموقع","Click the map to choose a location");
            if (point) {
                fields.Id.value = point.id;
                fields.Sequence.value = point.sequence;
                fields.Arabic.value = point.ar;
                fields.English.value = point.en;
                capture(point);
            }
            render();
            fields.Arabic.focus({preventScroll:true});
            preview.getContainer().classList.add("transport-placing");
        }
        el("ta-new").onclick = () => edit();
        el("ta-cancel").onclick = () => {
            draft?.remove(); draft = null;
            form.hidden = true;
            preview.getContainer().classList.remove("transport-placing");
            render();
        };
        preview.on("click", event => capture(event.latlng));
    }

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
            if (active) { el("fleet-visible").checked = true; el("fleet-map").classList.remove("hide-demo"); }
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
            field("locationConfirmed").value = "true";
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
        el("fleet-visible").onchange = event => {
            el("fleet-map").classList.toggle("hide-demo", !event.target.checked);
            if (!event.target.checked) mode(false);
        };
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
