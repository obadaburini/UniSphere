// Geometry keys include every ordered waypoint. Never reuse a road after a coordinate edit.
function busPath(nodes, roads, returning) {
    const coords = nodes.map(p => [p.lat, p.lng]);
    const candidate = roads[JSON.stringify(coords)]?.[returning ? "reverse" : "forward"];
    const stops = returning ? [...nodes].reverse() : nodes;
    if (returning) coords.reverse();
    const near = (a, b) => Math.hypot(a[0] - b[0], a[1] - b[1]) < 0.002;
    const road = Array.isArray(candidate) && candidate.length >= 2 &&
        candidate.every(p => Array.isArray(p) && p.length === 2 && p.every(Number.isFinite)
            && Math.abs(p[0]) <= 90 && Math.abs(p[1]) <= 180) &&
        near(candidate[0], coords[0]) && near(candidate.at(-1), coords.at(-1)) ? candidate : null;
    const line = road?.length ? [coords[0], ...road, coords.at(-1)] : coords;
    return { stops, line, approximate: !road?.length };
}

if (typeof module !== "undefined") module.exports = busPath;
else (() => {
    "use strict";
    const byId = id => document.getElementById(id);
    const text = (ar, en) => document.documentElement.lang === "ar" ? ar : en;
    const rows = [...document.querySelectorAll(".bus-row")];
    const search = byId("area-search"), direction = byId("bus-direction");
    const element = byId("bus-map"), shell = byId("bus-shell");
    const gate = JSON.parse(element.dataset.gate);
    const status = byId("bus-offline"), full = byId("bus-full");
    const validGate = Number.isFinite(gate.lat) && Number.isFinite(gate.lng) && Math.abs(gate.lat) <= 90 && Math.abs(gate.lng) <= 180;
    let roads = {}, selected, map, group, bounds;

    if (window.L && validGate) {
        map = L.map(element, { zoomAnimation: false }).setView([gate.lat, gate.lng], 13);
        const { baseLayers } = CampusMapLayers.initialize(map, status, { satelliteOnly: true });
        const street = L.tileLayer("https://tile.openstreetmap.org/{z}/{x}/{y}.png", {
            maxZoom: 19, attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>'
        });
        L.control.layers({
            [text("القمر الصناعي", "Satellite")]: baseLayers.Satellite,
            [text("الشوارع", "Street")]: street
        }, null, { position: "bottomleft", collapsed: false }).addTo(map);
        map.attributionControl.addAttribution('OSRM · <a href="https://www.openstreetmap.org/copyright">© OpenStreetMap contributors</a>');
        for (const layer of [street, baseLayers.Satellite]) {
            layer.on("tileerror", () => {
                if (map.hasLayer(layer)) status.textContent = text("تعذّر تحميل بعض أجزاء الخريطة.", "Some map tiles are unavailable.");
            });
            layer.on("tileload", () => { if (map.hasLayer(layer)) status.textContent = ""; });
        }
        group = L.layerGroup().addTo(map);
        byId("bus-center").addEventListener("click", fit);
        full.addEventListener("click", () => expand(!shell.classList.contains("bus-expanded")));
        document.addEventListener("keydown", event => {
            if (event.key === "Escape" && shell.classList.contains("bus-expanded")) expand(false);
        });
        new ResizeObserver(fit).observe(element);
    } else {
        shell.hidden = true;
        status.textContent = text("تعذر تحميل الخريطة أو إحداثيات البوابة.", "Map or entrance coordinates unavailable.");
    }

    function expand(on) {
        shell.classList.toggle("bus-expanded", on);
        full.setAttribute("aria-pressed", String(on));
        full.querySelector("span").textContent = on ? text("تصغير", "Exit full screen") : text("ملء الشاشة", "Full Screen");
        fit();
    }

    function fit() {
        map.invalidateSize({ pan: false });
        if (bounds) map.fitBounds(bounds, { paddingTopLeft: [35, 65], paddingBottomRight: [35, 80], maxZoom: 16, animate: false });
    }

    function marker(point, index, count) {
        const label = document.createElement("span");
        const kind = point === gate ? "gate" : index === 0 || index === count - 1 ? "pickup" : "stop";
        label.className = "campus-building-label bus-" + kind;
        const symbol = document.createElement("i");
        symbol.className = "bi " + (point === gate ? "bi-mortarboard" :
            index === 0 || index === count - 1 ? "bi-bus-front" : "bi-geo-alt");
        label.append(symbol);
        const popup = document.createElement("div");
        for (const lang of ["ar", "en"]) {
            const name = document.createElement("div");
            name.dir = lang === "ar" ? "rtl" : "ltr";
            name.lang = lang;
            name.textContent = point[lang];
            popup.append(name);
        }
        L.marker([point.lat, point.lng], {
            title: text(point.ar, point.en),
            icon: L.divIcon({ className: "campus-building-marker", html: label, iconSize: [44,44], iconAnchor: [22,22] })
        }).bindPopup(popup).addTo(group);
    }

    const simulation = createBusSimulation(map, text);
    const favorite = byId("bus-favorite"), show = byId("bus-show"), next = byId("bus-next");
    const storageKey = "unisphere.favoriteBusRoute";
    let saved;
    try { saved = localStorage.getItem(storageKey); } catch { favorite.hidden = true; }

    function paintFavorite() {
        const active = !!selected && selected.dataset.route === saved;
        favorite.setAttribute("aria-pressed", String(active));
        favorite.querySelector("i").className = active ? "bi bi-star-fill" : "bi bi-star";
        for (const row of rows) row.classList.toggle("is-favorite", row.dataset.route === saved);
    }
    favorite.onclick = () => {
        const id = selected.dataset.route;
        try {
            if (id === saved) localStorage.removeItem(storageKey);
            else localStorage.setItem(storageKey, id);
            saved = id === saved ? null : id;
            paintFavorite();
        } catch { favorite.hidden = true; }
    };
    show.onclick = () => {
        fit();
        shell.scrollIntoView({ block: "center" });
    };

    const amman = new Intl.DateTimeFormat("en-GB", { timeZone: "Asia/Amman", hour: "2-digit", minute: "2-digit", hourCycle: "h23" });
    function updateNext() {
        const now = amman.format(new Date());
        const options = rows.filter(r => !r.hidden && r.dataset.status === "Scheduled")
            .map(row => ({ row, time: row.querySelector("[data-return]").textContent }))
            .sort((a,b) => a.time.localeCompare(b.time));
        const trip = options.find(o => o.time >= now) || options[0];
        next.hidden = !rows.some(r => !r.hidden);
        next.disabled = !trip;
        next.textContent = trip ? text("الرحلة التالية", "Next trip") +
            (trip.time < now ? text(" غدًا", " tomorrow") : "") + " · " + trip.time + " · " +
            trip.row.querySelector("strong").textContent : text("لا توجد رحلة مجدولة", "No scheduled trip");
        next.onclick = trip ? () => {
            select(trip.row);
            trip.row.scrollIntoView({ block: "nearest" });
        } : null;
    }

    function select(row) {
        simulation.configure(null);
        selected = row;
        rows.forEach(item => item.setAttribute("aria-pressed", String(item === row)));
        group?.clearLayers();
        bounds = null;
        const summary = byId("bus-point"), distance = byId("bus-distance"), source = byId("bus-source");
        summary.textContent = distance.textContent = source.textContent = "";
        favorite.disabled = !row;
        show.disabled = !row || !map;
        paintFavorite();
        byId("bus-title").textContent = row?.querySelector("strong").textContent || "—";
        byId("bus-schedule").textContent = "";
        if (!row || !validGate) return;
        const [start, end] = [...row.querySelectorAll("[data-return]")].map(el => el.textContent);
        byId("bus-schedule").textContent = start + " – " + end + (end < start ? " (+1)" : "")
            + " · " + row.dataset.minutes + text(" دقيقة", " min") + " · " + row.querySelector(".bus-status").textContent;
        const returning = direction.value === "FromUniversity";
        const path = busPath([...JSON.parse(row.dataset.nodes), gate], roads, returning);
        summary.textContent = path.stops.map(p => text(p.ar, p.en)).join(text(" ← ", " → "));
        source.textContent = path.approximate
            ? text("مسار تجريبي تقريبي بخطوط مستقيمة، لا يتبع الطرق.", "Approximate demo only. Straight segments do not follow roads.")
            : text("مسار تجريبي محفوظ من OSRM مع وصلات تقريبية للنقاط.", "Demo road route from OSRM with approximate endpoint connections.");
        source.classList.toggle("fw-bold", path.approximate);
        if (!map) return;
        const route = L.polyline(path.line, {
            color: "#087bff", weight: 5, dashArray: path.approximate ? "8 9" : null
        }).addTo(group);
        bounds = route.getBounds();
        const meters = path.line.reduce((sum, p, i, line) => i ? sum + map.distance(line[i-1], p) : 0, 0);
        distance.textContent = " · " + text("حوالي ", "Est. ") + (meters / 1000).toFixed(1) + text(" كم", " km");
        fit();
        path.stops.forEach((p, i) => marker(p, i, path.stops.length));
        if (row.dataset.status !== "Cancelled") simulation.configure(path.line, Number(row.dataset.minutes), start);
    }

    function filter() {
        const query = search.value.trim().toLowerCase();
        rows.forEach(row => row.hidden = !row.dataset.area.toLowerCase().includes(query));
        const first = rows.find(row => !row.hidden);
        byId("bus-empty").hidden = !!first;
        updateNext();
        select(rows.find(row => !row.hidden && saved === row.dataset.route) || first);
    }

    for (const time of document.querySelectorAll("[data-return]")) time.dataset.outbound = time.textContent;
    direction.addEventListener("change", () => {
        const returning = direction.value === "FromUniversity";
        byId("return-note").hidden = !returning;
        for (const time of document.querySelectorAll("[data-return]"))
            time.textContent = returning ? time.dataset.return : time.dataset.outbound;
        updateNext();
        select(selected);
    });
    rows.forEach(row => row.addEventListener("click", () => select(row)));
    search.addEventListener("input", filter);
    setInterval(updateNext, 60000);
    filter();
    fetch(element.dataset.roads).then(response => response.json()).then(data => {
        roads = data.routes || {};
        select(selected);
    }).catch(() => { /* The labeled approximate route is already visible. */ });
})();