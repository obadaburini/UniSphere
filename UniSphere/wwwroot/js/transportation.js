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
    for (let offset = 0; offset <= 7; offset++) {
        const day = (weekday + offset) % 7;
        const options = routes.flatMap(route => {
            const days = route.days === "MondayWednesday" ? [1, 3] : [0, 2, 4];
            return days.includes(day) ? route.trips.filter(trip => Boolean(trip.returning) === returning && trip.status === "Scheduled")
                .map(trip => ({ route, trip, offset, time: trip.departure })) : [];
        }).filter(item => offset > 0 || item.time >= now).sort((a, b) => a.time.localeCompare(b.time));
        if (options.length) return options[0];
    }
    return null;
}

// Distances are in metres. User coordinates never leave the browser.
function closestPoint(points, latitude, longitude) {
    const rad = Math.PI / 180;
    let best = null;
    for (const point of points) {
        if (!Number.isFinite(point.lat) || !Number.isFinite(point.lng) ||
            Math.abs(point.lat) > 90 || Math.abs(point.lng) > 180 || (!point.lat && !point.lng)) continue;
        const a = Math.sin((latitude - point.lat) * rad / 2) ** 2 +
            Math.cos(latitude * rad) * Math.cos(point.lat * rad) * Math.sin((longitude - point.lng) * rad / 2) ** 2;
        const distance = 12742000 * Math.asin(Math.sqrt(Math.min(1, a)));
        if (!best || distance < best.distance) best = { point, distance };
    }
    return best;
}

function nearestStop(stops, university, latitude, longitude) {
    const candidates = stops.map(stop => ({ ...stop, kind: "stop" }));
    if (university) candidates.push({ ...university, kind: "university" });
    return closestPoint(candidates, latitude, longitude);
}

function busesForNearestStop(buses, nearest) {
    if (!nearest) return [];
    return buses.filter(bus => nearest.point.kind === "university" || bus.routeId === nearest.point.routeId);
}

if (typeof module !== "undefined") module.exports = Object.assign(busPath, {
    routeMatches, nextDeparture, closestPoint, nearestStop, busesForNearestStop
});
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
    const returning = () => direction.dataset.value === "FromUniversity";
    const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)");
    let roads = {}, route, trip, map, stopsLayer, busLayer, nearestLayer, line, path, position;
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
        nearestLayer = L.layerGroup().addTo(map);
        center.addEventListener("click", fit);
        full.addEventListener("click", () => expand(!shell.classList.contains("bus-expanded")));
    } else {
        shell.hidden = true;
        center.disabled = true;
        offline.textContent = text("تعذر تحميل الخريطة. تفاصيل المسار متاحة.", "Map unavailable. Route details are available.");
    }
    const login = byId("bus-login");
    function requestLogin() {
        const link = login.querySelector("a");
        const url = new URL(link.href);
        url.searchParams.set("returnUrl", location.pathname + location.search);
        link.href = url.href;
        login.showModal();
    }
    if (login) onlyFavorites.onclick = event => { event.preventDefault(); requestLogin(); };

    function expand(on) {
        shell.classList.toggle("bus-expanded", on);
        full.setAttribute("aria-pressed", String(on));
        full.querySelector("span").textContent = on ? text("تصغير", "Exit full screen") : text("ملء الشاشة", "Full screen");
    }

    function fit() {
        if (!line) return;
        if (position) map.off("moveend", position);
        position = null;
        map.stop();
        map.closePopup();
        const bounds = line.getBounds();
        if (marker) bounds.extend(marker.getLatLng());
        map.fitBounds(bounds, { paddingTopLeft: [36, 116], paddingBottomRight: [36, 85], maxZoom: 16, animate: false });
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
        for (const item of matches) {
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
        byId("bus-empty").hidden = matches.length !== 0;
        updateNext();
        return matches;
    }

    function updateNext() {
        const now = new Date();
        const local = new Intl.DateTimeFormat("en-GB", {
            timeZone: "Asia/Amman", weekday: "short", hour: "2-digit", minute: "2-digit", hourCycle: "h23"
        }).formatToParts(now);
        const get = part => local.find(item => item.type === part)?.value;
        const weekday = ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"].indexOf(get("weekday"));
        const departure = nextDeparture(route ? [route] : [], weekday, get("hour") + ":" + get("minute"), returning());
        next.hidden = !route || !trip;
        next.disabled = !departure;
        const days = text(["الأحد", "الاثنين", "الثلاثاء", "الأربعاء", "الخميس", "الجمعة", "السبت"],
            ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"]);
        next.textContent = departure
            ? text("الانطلاق التالي", "Next departure") + " · " + days[(weekday + departure.offset) % 7] + " " + departure.time + text(" بتوقيت عمّان", " Amman time")
            : text("لا توجد رحلة مجدولة.", "No scheduled trip.");
        next.onclick = departure ? () => selectRoute(departure.route, departure.trip) : null;
    }

    function paintFavorite() {
        const active = route && saved.has(route.id);
        favorite.disabled = !route;
        favorite.setAttribute("aria-pressed", String(Boolean(active)));
        favorite.querySelector("span").textContent = active ? text("إزالة من المفضلة", "Remove from favorites") : text("إضافة للمفضلة", "Add to favorites");
        favorite.querySelector("i").className = active ? "bi bi-star-fill" : "bi bi-star";
    }

    favorite.onclick = async () => {
        if (login) return requestLogin();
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
            updateOptions();
            if (onlyFavorites.checked && !enabled && selected === route) applyFilters();
        } catch {
            feedback.textContent = text("تعذر حفظ المفضلة. حاول مجددًا.", "Couldn't save the favorite. Try again.");
        } finally {
            paintFavorite();
        }
    };

    const report = byId("report-bus"), dialog = byId("bus-issue"), issueForm = byId("issue-form");
    const cancel = byId("issue-cancel"), error = byId("issue-error"), confirmed = byId("issue-confirmed");
    let submissionId;
    report.onclick = () => {
        if (login) return requestLogin();
        submissionId = crypto.randomUUID();
        if (!route) return;
        issueForm.reset();
        error.textContent = confirmed.textContent = "";
        byId("issue-context").textContent = [route.name, direction.querySelector('[aria-pressed="true"]').textContent,
            trip?.bus, trip?.departure].filter(Boolean).join(" · ");
        dialog.showModal();
        byId("issue-description").focus();
    };
    cancel.onclick = () => dialog.close();
    dialog.oncancel = event => { if (cancel.disabled) event.preventDefault(); };
    issueForm.onsubmit = async event => {
        event.preventDefault();
        if (!route || cancel.disabled) return;
        const body = new URLSearchParams(new FormData(issueForm));
        if (!body.get("description").trim()) {
            error.textContent = text("اكتب وصف المشكلة.", "Describe the issue.");
            return;
        }
        body.set("routeId", route.id);
        body.set("submissionId", submissionId);
        body.set("direction", returning() ? "FromUniversity" : "ToUniversity");
        if (trip) body.set("tripId", trip.id);
        const submit = issueForm.querySelector('[type="submit"]');
        submit.disabled = cancel.disabled = true;
        error.textContent = "";
        try {
            const response = await fetch(issueForm.action, { method: "POST", body });
            const data = response.ok && await response.json();
            if (!Number.isInteger(data.id)) throw new Error();
            confirmed.textContent = text("استلمت إدارة النقل البلاغ رقم ", "Transportation received report #") + data.id;
            dialog.close();
        } catch {
            error.textContent = text("تعذر إرسال البلاغ. تحقق من الاتصال وحاول مجددًا.", "Report failed. Check your connection and retry.");
        } finally {
            submit.disabled = cancel.disabled = false;
        }
    };

    function paintTrip() {
        report.disabled = !route;
        const summary = byId("bus-schedule");
        summary.replaceChildren();
        busLayer?.clearLayers();
        shell.classList.remove("has-demo-bus");
        byId("location-date").textContent = "";
        closestResult.textContent = "";
        focusBus.hidden = true;
        marker = null;
        byId("bus-stops").querySelectorAll("time").forEach(time => time.remove());
        if (!trip && route && returning()) {
            summary.textContent = text("لا توجد رحلة عودة مسجّلة لهذا الخط.", "No return trip is configured for this route.");
            return;
        }
        if (!trip) {
            if (!route) summary.textContent = text("لا توجد مسارات مطابقة.", "No matching routes.");
            else if (directionalTrips().length) summary.textContent = text("لا توجد رحلة متاحة لهذا الباص.","No available trip for this bus.");
            else summary.textContent = text("لا توجد مواعيد لهذا المسار.", "There are no scheduled times for this route.");
            return;
        }
        const start = trip.departure, end = trip.arrival;
        if (valid(gate)) {
            const buttons = byId("bus-stops").querySelectorAll("button");
            for (const [button, value] of [[buttons[0], start], [buttons[buttons.length - 1], end]]) {
                if (!button) continue;
                const time = document.createElement("time");
                time.textContent = value;
                button.append(time);
            }
        }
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
        if (valid(trip)) showBus(trip);
    }

    let marker;
    const closest = byId("closest-bus"), closestResult = byId("closest-result"), focusBus = byId("focus-bus");
    function locationLabel(point) {
        const updated = Date.parse(point.updated);
        const label = text("موقع تجريبي · ", "Demo location · ");
        if (!Number.isFinite(updated)) return label + text("وقت التحديث غير معروف", "Update time unknown");
        const date = new Intl.DateTimeFormat(document.documentElement.lang, {
            dateStyle:"short", timeStyle:"short", timeZone:"Asia/Amman"
        }).format(updated);
        const stale = Date.now() - updated > 86400000;
        return label + (stale ? text("موقع قديم · ", "Old location · ") : "") +
            text("آخر تحديث ", "Last updated ") + date + text(" بتوقيت عمّان"," Amman time");
    }

    function showBus(point, highlighted = false) {
        byId("location-date").textContent = point.bus + " · " + locationLabel(point);
        if (!map) return;
        busLayer.clearLayers();
        shell.classList.add("has-demo-bus");
        const icon = TransportationMap.icon(true);
        icon.options.iconAnchor = [17, 56];
        icon.options.popupAnchor = [0, -54];
        const popup = document.createElement("span");
        popup.textContent = byId("location-date").textContent;
        marker = L.marker([point.lat,point.lng], { icon, zIndexOffset:500, title:popup.textContent })
            .bindPopup(popup, {autoPan:false}).addTo(busLayer);
        marker.getElement().classList.toggle("closest", highlighted);
        focusBus.hidden = false;
    }
    focusBus.onclick = () => {
        if (!marker) return;
        if (window.matchMedia("(max-width:991px)").matches) shell.scrollIntoView({block:"center"});
        if (position) map.off("moveend", position);
        position = null;
        map.stop();
        map.panTo(marker.getLatLng(), {animate:!reduceMotion.matches, duration:0.35});
        marker.openPopup();
    };
    function highlightNearest(point) {
        if (!map) return;
        nearestLayer.clearLayers();
        if (window.matchMedia("(max-width:991px)").matches) shell.scrollIntoView({block:"center"});
        const label = text(point.ar, point.en);
        const marker = L.marker([point.lat, point.lng], {
            icon:TransportationMap.icon(false), title:label
        }).bindPopup(TransportationMap.popup(point.ar, point.en), {autoPan:false}).addTo(nearestLayer);
        marker.getElement()?.classList.add("nearest-stop");
        map.stop();
        map.panTo(marker.getLatLng(), {animate:!reduceMotion.matches, duration:0.45});
        marker.openPopup();
    }

    function renderNearestResult(nearest, target, buses) {
        const point = nearest.point;
        const summary = document.createElement("p");
        summary.className = "nearest-result-summary";
        const title = document.createElement("strong");
        title.textContent = text("أقرب نقطة تجمع: ", "Nearest Meeting Point: ") + text(point.ar, point.en);
        summary.append(title);

        const details = document.createElement("span");
        const context = point.kind === "university"
            ? text("الوجهة المشتركة لجميع المسارات", "Shared destination across routes")
            : text("المسار: ", "Route: ") + target.name;
        details.textContent = context + " · ≈ " + (nearest.distance / 1000).toFixed(2) + text(" كم", " km");
        summary.append(document.createElement("br"), details);

        const heading = document.createElement("strong");
        heading.className = "nearest-bus-heading";
        heading.textContent = point.kind === "university"
            ? text("الحافلات المتاحة إلى الجامعة:", "Available buses serving the university:")
            : text("الحافلات المتاحة على هذا المسار:", "Available buses on this route:");
        const list = document.createElement("ul");
        list.className = "nearest-bus-list";

        if (!buses.length) {
            const empty = document.createElement("p");
            empty.className = "nearest-bus-empty";
            empty.textContent = point.kind === "university"
                ? text("لا توجد حافلات متاحة على المسارات المؤهلة حاليًا.", "No buses are currently available on eligible routes.")
                : text("لا توجد حافلات متاحة على هذا المسار حاليًا.", "No buses are currently available on this route.");
            closestResult.replaceChildren(summary, heading, empty);
            return;
        }

        if (point.kind === "university") {
            const byBus = new Map();
            for (const bus of buses) {
                let entry = byBus.get(bus.busId);
                if (!entry) {
                    entry = { number: bus.bus, routes: [] };
                    byBus.set(bus.busId, entry);
                }
                const busRoute = routes.find(item => item.id === bus.routeId);
                if (busRoute && !entry.routes.includes(busRoute.name)) entry.routes.push(busRoute.name);
            }
            for (const entry of byBus.values()) {
                const item = document.createElement("li");
                const number = document.createElement("strong");
                const routeNames = document.createElement("span");
                number.textContent = entry.number;
                routeNames.textContent = text("المسارات: ", "Routes: ") + entry.routes.join("، ");
                item.append(number, routeNames);
                list.append(item);
            }
        } else {
            for (const bus of buses) {
                const item = document.createElement("li");
                item.textContent = bus.bus;
                list.append(item);
            }
        }
        closestResult.replaceChildren(summary, heading, list);
    }

    closest.onclick = () => {
        const fail = err => {
            closest.disabled = false;
            closestResult.textContent = err?.code === 1 ? text("لم تسمح بالوصول لموقعك.","Location permission denied.")
                : text("تعذر تحديد موقعك. حاول مجددًا.","Location unavailable. Try again.");
        };
        if (!navigator.geolocation) return fail();
        closest.disabled = true;
        nearestLayer?.clearLayers();
        closestResult.textContent = text("جارٍ تحديد أقرب نقطة تجمع…","Finding the nearest meeting point…");
        navigator.geolocation.getCurrentPosition(async ({coords}) => {
            try {
                const response = await fetch(document.querySelector(".student-buses").dataset.locations, {cache:"no-store"});
                if (!response.ok) throw new Error();
                const data = await response.json();
                if (!Array.isArray(data.stops) || !Array.isArray(data.buses)) throw new Error();
                const best = nearestStop(data.stops, gate, coords.latitude, coords.longitude);
                if (!best) {
                    closestResult.textContent = text("لا توجد نقاط تجمع مؤهلة بإحداثيات صالحة.","No eligible meeting points with valid coordinates were found.");
                    return;
                }
                const target = best.point.kind === "stop" ? routes.find(r => r.id === best.point.routeId) : null;
                if (best.point.kind === "stop" && !target) {
                    closestResult.textContent = text("تعذر تحديد المسار المرتبط بنقطة التجمع.","Could not identify the route associated with this meeting point.");
                    return;
                }
                const eligibleBuses = busesForNearestStop(data.buses, best);
                if (target) {
                    onlyFavorites.checked = false;
                    search.value = region.value = "";
                    selectRoute(target, null);
                } else {
                    selectRoute(null, null);
                    byId("bus-title").textContent = text("وجهة الجامعة المشتركة", "Shared university destination");
                    byId("bus-schedule").textContent = text("تخدم الجامعة جميع المسارات المؤهلة.", "All eligible routes serve the university.");
                }
                highlightNearest(best.point.kind === "university" ? gate : best.point);
                renderNearestResult(best, target, eligibleBuses);
            } catch {
                closestResult.textContent = text("تعذر تحميل المحطات والحافلات المتاحة.","Could not load stops and available buses.");
            } finally { closest.disabled = false; }
        }, fail, {timeout:10000});
    };

    const nearest = byId("bus-nearest"), result = byId("nearest-result");
    nearest.onclick = () => {
        const current = path;
        const fail = error => {
            if (current !== path) return;
            nearest.disabled = false;
            result.textContent = error?.code === 1
                ? text("لم تسمح بالوصول لموقعك. اختر محطة من القائمة.", "Location denied. Select a stop from the list.")
                : text("تعذر تحديد موقعك. حاول مجددًا.", "Location unavailable. Please try again.");
        };
        if (!navigator.geolocation || !current) return fail();
        nearest.disabled = true;
        result.textContent = text("جارٍ تحديد أقرب محطة…", "Finding nearest stop…");
        navigator.geolocation.getCurrentPosition(({ coords }) => {
            if (current !== path) return;
            const distances = current.stops.map(p => L.latLng(p.lat, p.lng).distanceTo([coords.latitude, coords.longitude]));
            const index = distances.indexOf(Math.min(...distances));
            const stop = current.stops[index];
            byId("bus-stops").children[index].querySelector("button").click();
            result.textContent = text("أقرب محطة: " + stop.ar, "Nearest stop: " + stop.en);
            nearest.disabled = false;
        }, fail, { timeout: 10000 });
    };

    function paintRoute(refit) {
        if (position) map.off("moveend", position);
        position = null;
        nearestLayer?.clearLayers();
        nearest.disabled = !route || !map;
        result.textContent = "";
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
            line = L.polyline(path.line, { color: "#1d5bd6", weight: 5, dashArray: path.approximate ? "8 8" : null }).addTo(stopsLayer);
            center.disabled = false;
        }
        for (const [index, point] of path.stops.entries()) {
            const label = text(point.ar, point.en);
            const item = document.createElement("li");
            if (map) {
                const marker = L.marker([point.lat, point.lng], { title: label, icon: TransportationMap.station(index + 1) })
                    .bindPopup(TransportationMap.popup(point.ar, point.en), { autoPan: false }).addTo(stopsLayer);
                const button = document.createElement("button");
                button.type = "button";
                button.textContent = label;
                const highlight = () => {
                    list.querySelector("[aria-current]")?.removeAttribute("aria-current");
                    element.querySelector(".bus-pin.selected")?.classList.remove("selected");
                    marker.getElement()?.classList.add("selected");
                    button.setAttribute("aria-current", "step");
                    list.scrollTop = item.offsetTop - list.clientHeight / 2;
                };
                marker.on("click", highlight);
                button.onclick = () => {
                    highlight();
                    if (position) map.off("moveend", position);
                    if (window.matchMedia("(max-width:991px)").matches) shell.scrollIntoView({ block: "center" });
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
        paintTrip();
        if (refit && map) { map.invalidateSize({ pan: false }); fit(); }
    }

    function selectRoute(item, selectedTrip) {
        const changed = item !== route;
        route = item;
        if (route) {
            const url = new URL(location.href);
            url.searchParams.set("route", route.id);
            history.replaceState(history.state, "", url);
        }
        trip = selectedTrip !== undefined ? selectedTrip : (changed ? directionalTrips()[0] : trip);
        toggle.textContent = item?.name || text("اختر مسارًا", "Choose a route");
        byId("bus-title").textContent = item ? [item.name, item.service].filter(Boolean).join(" · ") : text("لا يوجد مسار محدد", "No route selected");
        fillTrips();
        paintFavorite();
        if (changed || !item) paintRoute(true);
        else paintTrip();
        updateOptions();
    }

    function directionalTrips() {
        return route?.trips.filter(item => item.returning === returning()) || [];
    }

    function fillTrips() {
        trips.replaceChildren(...directionalTrips().map(item => {
            const option = document.createElement("option");
            option.value = item.id;
            option.textContent = item.departure + " · " + item.bus;
            option.selected = item === trip;
            return option;
        }));
        if (!trip && trips.length) {
            const placeholder = new Option(text("اختر رحلة للخط","Choose a route trip"), "", true, true);
            placeholder.disabled = true;
            trips.prepend(placeholder);
            trips.selectedIndex = 0;
        }
        byId("bus-trip-field").hidden = trips.length < 2;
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
    direction.addEventListener("click", event => {
        const choice = event.target.closest("[data-direction]");
        if (!choice || choice.getAttribute("aria-pressed") === "true") return;
        direction.dataset.value = choice.dataset.direction;
        for (const button of direction.children) button.setAttribute("aria-pressed", String(button === choice));
        trip = directionalTrips()[0];
        fillTrips();
        paintRoute(false);
        updateNext();
    });
    trips.addEventListener("change", () => {
        trip = route.trips.find(item => item.id === Number(trips.value));
        paintTrip();
    });
    setInterval(updateNext, 60000);
    const requested = Number(new URL(location.href).searchParams.get("route"));
    selectRoute(routes.find(item => item.id === requested) || routes.find(item => saved.has(item.id)) || routes[0]);
    fetch(element.dataset.roads).then(response => response.json()).then(data => {
        roads = data.routes || {};
        if (!path || !line) return;
        const points = valid(gate) ? [...route.points, gate] : route.points;
        const geometry = busPath(points, roads, returning());
        if (!geometry.approximate) {
            path.line = geometry.line;
            line.setLatLngs(path.line).setStyle({ dashArray: null });
            byId("bus-source").textContent = text("مسار تجريبي محفوظ من OSRM.", "Demo road route from OSRM.");
        }
    }).catch(() => { /* The labeled approximate geometry is already visible. */ });
})();
