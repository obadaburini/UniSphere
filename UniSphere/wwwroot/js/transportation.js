// Geometry keys include every ordered waypoint. An edited stop falls back to straight segments.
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
    return { stops, line: road ? [coords[0], ...road, coords.at(-1)] : coords, approximate: !road };
}

function routeMatches(route, query, area, favoritesOnly, favorites) {
    const normalize = value => value.toLowerCase().normalize("NFKD").replace(/[\p{M}\u0640]/gu, "").trim();
    return (!area || route.area === area) && (!favoritesOnly || favorites.has(route.id)) &&
        normalize(route.search).includes(normalize(query));
}

function nextDeparture(routes, weekday, now, returning) {
    for (let offset = 0; offset < 7; offset++) {
        const day = (weekday + offset) % 7;
        const options = routes.flatMap(route => {
            const days = route.days === "MondayWednesday" ? [1, 3] : [0, 2, 4];
            return days.includes(day) ? route.trips.filter(trip => trip.status === "Scheduled")
                .map(trip => ({ route, trip, offset, time: returning ? trip.backDeparture : trip.departure })) : [];
        }).filter(item => offset > 0 || item.time >= now).sort((a, b) => a.time.localeCompare(b.time));
        if (options.length) return options[0];
    }
    return null;
}

if (typeof module !== "undefined") module.exports = Object.assign(busPath, { routeMatches, nextDeparture });
else (() => {
    "use strict";
    const byId = id => document.getElementById(id);
    const text = (ar, en) => document.documentElement.lang.startsWith("ar") ? ar : en;
    const { routes, gate, favorites } = JSON.parse(byId("bus-data").textContent);
    const saved = new Set(favorites);
    const region = byId("bus-region"), onlyFavorites = byId("bus-only-favorites"), search = byId("area-search");
    const toggle = byId("bus-route-toggle"), picker = byId("bus-picker"), options = byId("bus-route-options");
    const direction = byId("bus-direction"), trips = byId("bus-trip"), next = byId("bus-next");
    const form = byId("bus-favorite-form"), favorite = byId("bus-favorite"), feedback = byId("bus-feedback");
    const element = byId("bus-map"), shell = byId("bus-shell"), full = byId("bus-full"), center = byId("bus-center");
    const offline = byId("bus-offline");
    const valid = point => Number.isFinite(point.lat) && Number.isFinite(point.lng) &&
        Math.abs(point.lat) <= 90 && Math.abs(point.lng) <= 180;
    const returning = () => direction.value === "FromUniversity";
    const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)");
    let roads = {}, route, trip, map, stopsLayer, busLayer, line, path, position;
    if (window.L) {
        const result = TransportationMap.create(element, valid(gate) ? [gate.lat, gate.lng] : [32.03, 36.12], 11);
        map = result.map;
        result.tiles.on("tileerror", () => { offline.textContent = text("بعض بلاطات الخريطة غير متاحة.", "Some map tiles are unavailable."); });
        result.tiles.on("load", () => {
            if (element.querySelector(".leaflet-tile-loaded")) offline.textContent = "";
        });
        map.attributionControl.addAttribution("OSRM");
        stopsLayer = L.layerGroup().addTo(map);
        busLayer = L.layerGroup().addTo(map);
        center.addEventListener("click", fit);
        full.addEventListener("click", () => expand(!shell.classList.contains("bus-expanded")));
    } else {
        shell.hidden = true;
        center.disabled = true;
        offline.textContent = text("تعذر تحميل الخريطة. تفاصيل المسار متاحة.", "Map unavailable. Route details are available.");
    }
    const simulation = createBusSimulation(map, text);

    function expand(on) {
        shell.classList.toggle("bus-expanded", on);
        full.setAttribute("aria-pressed", String(on));
        full.querySelector("span").textContent = on ? text("تصغير", "Exit full screen") : text("ملء الشاشة", "Full screen");
    }

    function fit() {
        if (line) map.fitBounds(line.getBounds(), { padding: [46, 52], maxZoom: 16, animate: !reduceMotion.matches, duration: 0.45 });
    }

    function setPicker(open, restoreFocus = false) {
        toggle.setAttribute("aria-expanded", String(open));
        picker.hidden = !open;
        if (open) search.focus();
        else if (restoreFocus) toggle.focus();
    }

    function matchingRoutes() {
        const regionNames = { Amman: "Amman عمان عمّان", Zarqa: "Zarqa الزرقاء", Mafraq: "Mafraq المفرق" };
        return routes.filter(item => routeMatches({ ...item, search: item.search + " " + (regionNames[item.area] || "") },
            search.value, region.value, onlyFavorites.checked, saved));
    }

    function updateOptions() {
        const matches = matchingRoutes();
        options.replaceChildren();
        const visible = matches.slice(0, 14);
        for (const item of visible) {
            const button = document.createElement("button");
            button.type = "button";
            button.textContent = item.name;
            button.classList.toggle("is-selected", item === route);
            button.setAttribute("aria-pressed", String(item === route));
            button.onclick = () => {
                search.value = "";
                selectRoute(item);
                setPicker(false, true);
            };
            options.append(button);
        }
        if (matches.length > visible.length) {
            const message = document.createElement("small");
            message.textContent = text("ضيّق البحث لعرض المزيد من المسارات.", "Narrow your search to find more routes.");
            options.append(message);
        }
        byId("bus-empty").hidden = matches.length !== 0;
        updateNext(matches);
        return matches;
    }

    function updateNext(matches = matchingRoutes()) {
        const now = new Date();
        const local = new Intl.DateTimeFormat("en-GB", {
            timeZone: "Asia/Amman", weekday: "short", hour: "2-digit", minute: "2-digit", hourCycle: "h23"
        }).formatToParts(now);
        const get = part => local.find(item => item.type === part)?.value;
        const weekday = ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"].indexOf(get("weekday"));
        const departure = nextDeparture(matches, weekday, get("hour") + ":" + get("minute"), returning());
        next.hidden = !matches.length;
        next.disabled = !departure;
        const days = text(["الأحد", "الاثنين", "الثلاثاء", "الأربعاء", "الخميس", "الجمعة", "السبت"],
            ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"]);
        next.textContent = departure
            ? text("الانطلاق التالي", "Next departure") + " · " + days[(weekday + departure.offset) % 7] + " " + departure.time + " · " + departure.route.name
            : text("لا توجد رحلة مجدولة.", "No scheduled trip.");
        next.onclick = departure ? () => selectRoute(departure.route, departure.trip) : null;
    }

    function paintFavorite() {
        const active = route && saved.has(route.id);
        favorite.disabled = !route;
        favorite.setAttribute("aria-pressed", String(Boolean(active)));
        favorite.querySelector("i").className = active ? "bi bi-star-fill" : "bi bi-star";
    }

    favorite.onclick = async () => {
        const selected = route;
        if (!selected) return;
        const enabled = !saved.has(selected.id);
        favorite.disabled = true;
        feedback.textContent = text("جارٍ الحفظ…", "Saving…");
        try {
            const body = new URLSearchParams(new FormData(form));
            body.set("routeId", selected.id);
            body.set("enabled", enabled);
            const response = await fetch(form.action, { method: "POST", body });
            if (!response.ok || (await response.json()).enabled !== enabled) throw new Error();
            if (enabled) saved.add(selected.id);
            else saved.delete(selected.id);
            feedback.textContent = enabled ? text("أُضيف للمفضلة.", "Added to favorites.") : text("أُزيل من المفضلة.", "Removed from favorites.");
            applyFilters();
        } catch {
            feedback.textContent = text("تعذر حفظ المفضلة. حاول مجددًا.", "Couldn't save the favorite. Try again.");
        } finally {
            paintFavorite();
        }
    };

    function paintTrip() {
        const summary = byId("bus-schedule");
        summary.replaceChildren();
        busLayer?.clearLayers();
        simulation.configure(null);
        if (!trip) {
            if (route) summary.textContent = text("لا توجد مواعيد لهذا المسار.", "There are no scheduled times for this route.");
            return;
        }
        const start = returning() ? trip.backDeparture : trip.departure;
        const end = returning() ? trip.backArrival : trip.arrival;
        for (const [label, value, className] of [
            [text("الباص", "Bus"), trip.bus], [text("الانطلاق", "Departure"), start],
            [text("الوصول", "Arrival"), end + (end < start ? " (+1)" : "")],
            [text("المدة", "Duration"), trip.minutes + text(" دقيقة", " min")],
            [text("الحالة", "Status"), trip.label, "badge bus-status status-" + trip.status]
        ]) {
            const pair = document.createElement("div");
            const caption = document.createElement("span");
            const metric = document.createElement("bdi");
            caption.textContent = label;
            metric.textContent = value;
            if (className) metric.className = className;
            pair.append(caption, metric);
            summary.append(pair);
        }
        if (map && valid(trip)) {
            L.marker([trip.lat, trip.lng], { icon: TransportationMap.icon(true), zIndexOffset: 500,
                title: text("موقع الباص التجريبي", "Demo bus location") })
                .bindPopup(TransportationMap.popup("موقع الباص التجريبي " + trip.bus, "Demo bus location " + trip.bus))
                .addTo(busLayer);
        }
        if (trip.status !== "Cancelled") simulation.configure(path?.line, trip.minutes, start);
    }

    function paintRoute(refit) {
        stopsLayer?.clearLayers();
        line = path = null;
        const list = byId("bus-stops");
        list.replaceChildren();
        byId("bus-stop-count").textContent = "0";
        byId("bus-source").textContent = "";
        center.disabled = true;
        if (!route) { paintTrip(); return; }
        const points = valid(gate) ? [...route.points, gate] : route.points;
        path = busPath(points, roads, returning());
        byId("bus-stop-count").textContent = String(path.stops.length);
        byId("bus-source").textContent = path.approximate
            ? text("مسار تجريبي تقريبي بخطوط مستقيمة.", "Approximate demo route using straight segments.")
            : text("مسار تجريبي محفوظ من OSRM.", "Demo road route from OSRM.");
        if (map) {
            line = L.polyline(path.line, { color: "#137be8", weight: 5, dashArray: path.approximate ? "8 8" : null }).addTo(stopsLayer);
            center.disabled = false;
        }
        for (const point of path.stops) {
            const label = text(point.ar, point.en);
            const item = document.createElement("li");
            if (map) {
                const marker = L.marker([point.lat, point.lng], { title: label, icon: TransportationMap.icon(false) })
                    .bindPopup(TransportationMap.popup(point.ar, point.en), { autoPan: false }).addTo(stopsLayer);
                const button = document.createElement("button");
                button.type = "button";
                button.textContent = label;
                button.onclick = () => {
                    if (position) map.off("moveend", position);
                    map.stop();
                    position = () => { marker.openPopup(); position = null; };
                    if (map.getCenter().equals(marker.getLatLng())) position();
                    else {
                        map.once("moveend", position);
                        map.panTo(marker.getLatLng(), { animate: !reduceMotion.matches, duration: 0.45 });
                    }
                };
                item.append(button);
            } else item.textContent = label;
            list.append(item);
        }
        if (refit && map) {
            if (position) map.off("moveend", position);
            position = null;
            fit();
        }
        paintTrip();
    }

    function selectRoute(item, selectedTrip) {
        const changed = item !== route;
        route = item;
        trip = selectedTrip || (changed ? item?.trips[0] : trip);
        toggle.textContent = item?.name || text("اختر مسارًا", "Choose a route");
        byId("bus-title").textContent = item?.name || text("لا يوجد مسار محدد", "No route selected");
        fillTrips();
        paintFavorite();
        if (changed) paintRoute(true);
        else paintTrip();
        updateOptions();
    }

    function fillTrips() {
        trips.replaceChildren(...(route?.trips || []).map(item => {
            const option = document.createElement("option");
            option.value = item.id;
            option.textContent = (returning() ? item.backDeparture : item.departure) + " · " + item.bus;
            option.selected = item === trip;
            return option;
        }));
        byId("bus-trip-field").hidden = !trips.length;
    }

    function applyFilters() {
        const matches = updateOptions();
        if (!matches.includes(route)) selectRoute(matches[0]);
    }

    toggle.onclick = () => setPicker(picker.hidden);
    picker.addEventListener("keydown", event => {
        if (event.key === "ArrowDown" && event.target === search) {
            event.preventDefault();
            options.querySelector("button")?.focus();
        }
        if (event.key === "Enter" && event.target === search) options.querySelector("button")?.click();
    });
    document.addEventListener("click", event => { if (!event.target.closest(".transport-picker")) setPicker(false); });
    document.addEventListener("keydown", event => {
        if (event.key !== "Escape") return;
        if (!picker.hidden) setPicker(false, true);
        else if (shell.classList.contains("bus-expanded")) expand(false);
    });
    search.addEventListener("input", updateOptions);
    region.addEventListener("change", applyFilters);
    onlyFavorites.addEventListener("change", applyFilters);
    direction.addEventListener("change", () => {
        byId("return-note").hidden = !returning();
        fillTrips();
        paintRoute(false);
        updateNext();
    });
    trips.addEventListener("change", () => {
        trip = route.trips.find(item => item.id === Number(trips.value));
        paintTrip();
    });
    setInterval(updateNext, 60000);
    selectRoute(routes.find(item => saved.has(item.id)) || routes[0]);
    fetch(element.dataset.roads).then(response => response.json()).then(data => {
        roads = data.routes || {};
        if (route && !byId("demo-start").disabled && byId("demo-progress").value === 0) paintRoute(false);
    }).catch(() => { /* The labeled approximate geometry is already visible. */ });
})();
