const routeText = window.uiText || ((key, ...args) => key.replace(/\{(\d+)\}/g, (m, i) => args[i] ?? m));
(() => {
    "use strict";
    window.CampusRouting = {
        initialize(map) {
            const element = map.getContainer(), panel = document.getElementById("campus-walking-route");
            if (!panel) return;
            panel.hidden = false;
            const calculate = document.getElementById("walking-route-calculate");
            const clearButton = document.getElementById("walking-route-clear"), status = document.getElementById("walking-route-status");
            const name = document.getElementById("walking-route-destination");
            const overlay = L.layerGroup().addTo(map);
            const mapShell = element.closest(".navigator-map-shell");
            const loading = document.createElement("div");
            loading.className = "navigator-route-loading";
            loading.setAttribute("role", "status");
            loading.hidden = true;
            const loadingCard = document.createElement("div");
            loadingCard.className = "navigator-route-loading-card";
            const loadingIcon = document.createElement("i");
            loadingIcon.className = "bi bi-sign-turn-right";
            loadingIcon.setAttribute("aria-hidden", "true");
            const loadingText = document.createElement("span");
            loadingText.className = "navigator-route-loading-text";
            loadingText.textContent = routeText("Calculating route...");
            loadingCard.append(loadingIcon, loadingText);
            loading.append(loadingCard);
            mapShell?.append(loading);
            const reducedMotion = window.matchMedia("(prefers-reduced-motion: reduce)");
            let routeReveal = null;
            function finishRouteReveal() {
                const animation = routeReveal;
                routeReveal = null;
                // Restore each element's original styles on completion or interruption.
                animation?.revert();
            }
            function revealRoute(layers, entrance) {
                finishRouteReveal();
                if (reducedMotion.matches || !window.gsap) return;
                // Animate only the painted strokes; routing and GPS retain the full geometry.
                const strokes = [];
                for (const layer of layers) {
                    const path = layer?.getElement();
                    if (!path?.getTotalLength) continue;
                    const length = path.getTotalLength();
                    if (!Number.isFinite(length) || length <= 0) continue;
                    strokes.push({ path, length });
                }
                if (!strokes.length) return;
                routeReveal = gsap.timeline({ onComplete: finishRouteReveal });
                for (const { path, length } of strokes) routeReveal.fromTo(path,
                    { strokeDasharray: `${length} ${length}`, strokeDashoffset: length },
                    { strokeDashoffset: 0, duration: 1, ease: "power1.inOut" }, 0);
                // Animate the label, preserving Leaflet's marker positioning transform.
                if (entrance) routeReveal.from(entrance, { opacity: 0, y: 6, duration: .25, ease: "power3.out" }, .85);
            }
            map.on("movestart zoomstart", finishRouteReveal);
            reducedMotion.addEventListener("change", finishRouteReveal);
            const options = document.getElementById("walking-route-options");
            const accessibility = document.getElementById("walking-route-accessibility");
            let preferredMode = "fastest";
            let destination, request, generation = 0, editing = false;
            let timer = null, loadingTimer = null, lastKey = null, busy = false, retry = false, lastLocation=null;
            function hideLoading() {
                clearTimeout(loadingTimer);
                loadingTimer = null;
                loading.hidden = true;
            }
            let offEpisode=false, lastReroute=0;
            const voice=window.CampusVoice;
            voice?.initialize(document.getElementById("navigator-voice"),document.getElementById("navigator-voice-status"));
            const distanceLabel = document.getElementById("walking-route-distance"), timeLabel = document.getElementById("walking-route-time");
            const formatDistance = meters => meters < 1000 ? routeText("{0} m", Math.round(meters)) : routeText("{0} km", (meters / 1000).toFixed(1));
            const gapMessage = meters => routeText("The blue route starts about {0} m from your location. No walking path is mapped across that gap.", Math.round(meters));
            function metrics() {
                const meters = navigation ? Math.max(0, navigation.total - navigation.progress) : null;
                const distance = meters === null ? "—" : formatDistance(meters);
                const seconds = meters === null ? null : navigation.total > 0 ? navigation.duration * meters / navigation.total : 0;
                const eta = navigation?.completed ? routeText("Arrived") : seconds === null ? "—" : seconds < 60 ? routeText("< 1 min") : routeText("{0} min", Math.round(seconds / 60));
                if (distanceLabel && distanceLabel.textContent !== distance) distanceLabel.textContent = distance;
                if (timeLabel && timeLabel.textContent !== eta) timeLabel.textContent = eta;
                element.dispatchEvent(new CustomEvent("campus:route", { detail: meters === null ? null : { distance, eta, remainingMeters: meters } }));
            }
            const offRouteMeters = 30, arrivalMeters = 15, maxAccuracyMeters = 40;
            let navigation = null, watcher = null, watchGeneration = 0;
            function stopTracking() {
                watchGeneration++;
                if (watcher !== null) navigator.geolocation.clearWatch(watcher);
                watcher = null;
            }
            function renderProgress() {
                const n = navigation;
                // The first GPS fix often repeats the origin; keep the introduction playing.
                if (routeReveal && n.progress === 0 && !n.completed) return;
                finishRouteReveal();
                let i = 0;
                while (i < n.lengths.length - 2 && n.lengths[i + 1] <= n.progress) i++;
                const a = n.points[i], b = n.points[i + 1] || a;
                const length = (n.lengths[i + 1] || 0) - n.lengths[i];
                const t = length > 0 ? (n.progress - n.lengths[i]) / length : 0;
                const split = [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t];
                n.traveled.setLatLngs(n.progress > 0 || n.completed ? [...n.points.slice(0, i + 1), split] : []);
                n.remaining.setLatLngs(n.completed ? [] : [split, ...n.points.slice(i + 1)]);
            }
            function progress(location) {
                const n = navigation;
                if (!n || n.completed) return;
                if (Number.isFinite(location.accuracy) && location.accuracy > maxAccuracyMeters) {
                    status.textContent = routeText("GPS accuracy is low. Waiting for a more accurate location before updating route progress.");
                    return;
                }
                const point = [location.latitude, location.longitude];
                const scale = Math.cos(location.latitude * Math.PI / 180);
                let nearest = { distance: Infinity, along: 0 };
                for (let i = 0; i < n.points.length - 1; i++) {
                    const a = n.points[i], b = n.points[i + 1];
                    const dx = (b[1] - a[1]) * scale, dy = b[0] - a[0];
                    const squared = dx * dx + dy * dy;
                    const t = squared ? Math.max(0, Math.min(1, ((point[1] - a[1]) * scale * dx + (point[0] - a[0]) * dy) / squared)) : 0;
                    const snapped = [a[0] + t * dy, a[1] + t * (b[1] - a[1])];
                    const distance = map.distance(point, snapped);
                    if (distance < nearest.distance) nearest = { distance, along: n.lengths[i] + t * (n.lengths[i + 1] - n.lengths[i]) };
                }
                if (n.points.length === 1) nearest = { distance: map.distance(point, n.points[0]), along: 0 };
                const distanceToStart = map.distance(point, n.points[0]);
                if (n.progress === 0 && n.startOffset > arrivalMeters && distanceToStart > arrivalMeters && distanceToStart <= n.startOffset + 15) {
                    status.textContent = gapMessage(distanceToStart);
                    panel.dataset.navigationState = "approaching";
                    element.dispatchEvent(new CustomEvent("campus:routing-status", { detail: status.textContent }));
                    return;
                }
                if (nearest.distance > offRouteMeters) {
                    status.textContent = routeText("You are off the walking route. Return to the saved path or choose Recalculate Route from your current location.");
                    panel.dataset.navigationState = "off-route";
                    retry = true; controls();
                    if(!offEpisode){offEpisode=true;voice?.offRoute();}
                    if(Date.now()-lastReroute>15000){lastReroute=Date.now();schedule(true,true);}
                    return;
                }
                offEpisode=false;
                if (nearest.along - n.progress >= 2) n.progress = nearest.along;
                // Require proximity to the end AND progress near the end (important for loops).
                n.completed = n.total - nearest.along <= arrivalMeters && map.distance(point, n.points.at(-1)) <= arrivalMeters;
                if (n.completed) { n.progress = n.total; stopTracking(); }
                voice?.update(n.progress,n.completed);
                renderProgress();
                metrics(); retry = false; controls();
                panel.dataset.navigationState = n.completed ? "arrived" : "navigating";
                const message = n.completed ? routeText("You have arrived") : routeText("Follow the blue walking route.");
                if (status.textContent !== message) status.textContent = message;
            }
            function startTracking() {
                if (!navigator.geolocation?.watchPosition || !window.isSecureContext) {
                    status.textContent += routeText(" Live navigation requires browser location access over HTTPS.");
                    retry = true; controls();
                    return;
                }
                const token = ++watchGeneration;
                const failed = error => {
                    if (token !== watchGeneration || !navigation) return;
                    status.textContent = error?.code === 1 ? routeText("Location permission was denied. Allow location access and choose Recalculate Route to resume navigation.") :
                        routeText("Live location is unavailable. Route progress is paused until GPS updates resume.");
                    if (error?.code === 1) stopTracking();
                    retry = true; controls();
                };
                try {
                    watcher = navigator.geolocation.watchPosition(position => {
                        if (token !== watchGeneration || !navigation) return;
                        const { latitude, longitude, accuracy } = position.coords;
                        window.CampusLocation?.set({ latitude, longitude, accuracy }, "tracking");
                    }, failed, { enableHighAccuracy: true, timeout: 15000, maximumAge: 0 });
                } catch { failed(); }
            }
            function sameLocation(location = window.CampusLocation?.get()) {
                return location && Number.isFinite(destination?.latitude) && Number.isFinite(destination?.longitude) && map.distance([location.latitude, location.longitude], [destination.latitude, destination.longitude]) < 1;
            }
            function controls() {
                panel.hidden = !navigation && !busy && !retry;
                calculate.disabled = busy || editing || sameLocation() || !(destination?.buildingId || destination?.isSecurityOffice) || !window.CampusLocation?.get();
                calculate.hidden = !retry || editing;
                clearButton.hidden = !navigation && !busy;
            }
            function clear(message, keepVoice=false) {
                finishRouteReveal();
                hideLoading();
                element.classList.remove("has-route");
                clearTimeout(timer); timer = null; lastKey = null; busy = false; retry = false;
                stopTracking(); navigation = null; if(!keepVoice)voice?.stop();
                calculate.textContent = routeText("Recalculate Route");
                delete panel.dataset.navigationState;
                document.getElementById("walking-route-steps")?.replaceChildren();
                generation++; request?.abort(); overlay.clearLayers(); options?.replaceChildren(); if (accessibility) accessibility.textContent = "";
                status.textContent = message;
                metrics(); controls();
                element.dispatchEvent(new CustomEvent("campus:routing-status", { detail: status.textContent }));
            }
            function schedule(force = false, rerouting=false, showLoading=false) {
                const location = window.CampusLocation?.get();
                if (editing) return;
                const roomField = document.getElementById("navigator-room");
                if(roomField?.validity.valid===false){clear(roomField.validationMessage || routeText(window.CampusRoomInput?.invalidMessage || "Enter a valid room or section code."));return;}
                if (!(destination?.buildingId || destination?.isSecurityOffice) || !location) {
                    clear(destination ? routeText("Use My Location or set your starting location manually.") : routeText("Choose a destination.")); return;
                }
                if (sameLocation(location)) {
                    clear(element.dataset.sameLocation);
                    return;
                }
                if (destination.isSecurityOffice && !destination.hasWalkingAccess) { clear(routeText(destination.accessMessage)); return; }
                const roomKey = encodeURIComponent(roomField?.value.trim() || "");
                const destinationKey = destination.key || "building-" + destination.buildingId;
                const key = [destinationKey, roomKey, location.latitude, location.longitude, location.source === "manual"].join(":");
                if(!force && !retry && lastKey?.split(':')[0]===String(destinationKey) && lastKey?.split(':')[1]===roomKey && lastLocation?.source===location.source && map.distance([lastLocation.latitude,lastLocation.longitude],[location.latitude,location.longitude])<5)return;
                if (key === lastKey && busy) return;
                if (!rerouting) offEpisode = false;
                clear(routeText(rerouting ? "You are off route. Recalculating route." : "Calculating route..."),rerouting); lastKey = key; lastLocation=location; busy = true; controls();
                if (showLoading && mapShell) loadingTimer = setTimeout(() => {
                    loadingTimer = null;
                    if (busy) loading.hidden = false;
                }, 350);
                timer = setTimeout(() => { timer = null; route(); }, 100);
            }
            async function json(url, signal) {
                const response = await fetch(url, { signal, cache: "no-store" });
                const data = await response.json().catch(() => { throw new Error(routeText("Campus routing is unavailable. Please try again.")); });
                if (!response.ok) throw new Error(data.message || routeText("Campus routing is unavailable. Please try again."));
                return data;
            }
            async function route() {
                if (editing || !(destination?.buildingId || destination?.isSecurityOffice)) return;
                const location = window.CampusLocation?.get();
                if (!location) { clear(routeText("Use My Location or set your starting location manually.")); return; }
                const current = generation; request = new AbortController();
                const url = new URL(panel.dataset.routeUrl, window.location.href);
                url.searchParams.set("destination", destination.key || "building-" + destination.buildingId);
                url.searchParams.set("latitude", location.latitude);
                url.searchParams.set("longitude", location.longitude);
                const room=document.getElementById("navigator-room")?.value;
                if(room && !destination.isSecurityOffice)url.searchParams.set("roomNumber",room);
                try {
                    const result = await json(url, request.signal);
                    if (current !== generation) return;
                    const show = (mode) => {
                        preferredMode = mode;
                        const selected = mode === "stepFree" && result.stepFreeRoute ? result.stepFreeRoute : result;
                        stopTracking(); finishRouteReveal(); overlay.clearLayers();
                        retry = false; displayRoute(selected, location); controls();
                        if (accessibility) accessibility.textContent = routeText(selected.includesStairs ? "Includes stairs" : "Step-free") +
                            (!result.stepFreeAvailable ? " — " + routeText("No step-free route is available to this destination.") : "");
                        for (const button of options?.children || []) button.setAttribute("aria-pressed", String(button.dataset.mode === (mode === "stepFree" && result.stepFreeRoute ? "stepFree" : "fastest")));
                    };
                    options?.replaceChildren();
                    const choices = [["fastest", result.includesStairs ? "Fastest Route" : "Fastest Route (step-free)", result]];
                    if (result.stepFreeRoute) choices.push(["stepFree", "Step-Free Route", result.stepFreeRoute]);
                    for (const [mode, label, choice] of choices) {
                        const button = document.createElement("button");
                        button.type = "button"; button.className = "btn btn-sm btn-outline-primary"; button.dataset.mode = mode;
                        button.textContent = routeText(label) + " · " + formatDistance(choice.totalDistanceMeters) +
                            " · " + routeText("{0} min", Math.max(1, Math.round(choice.durationSeconds / 60)));
                        button.addEventListener("click", () => show(mode)); options?.append(button);
                    }
                    // Keep a step-free preference during GPS rerouting; never silently switch to stairs.
                    if (preferredMode === "stepFree" && !result.stepFreeAvailable) {
                        stopTracking(); voice?.stop(); navigation = null; overlay.clearLayers(); metrics();
                        if (accessibility) accessibility.textContent = routeText("No step-free route is available to this destination.");
                        status.textContent = routeText("Choose a route to continue."); retry = true;
                    } else show(preferredMode === "stepFree" && result.stepFreeAvailable ? "stepFree" : "fastest");
                } catch (error) {
                    if (current === generation && error.name !== "AbortError") {
                        const message = error.message;
                        const isAdmin = document.getElementById("campus-path-config")?.dataset.isAdmin === "true";
                        status.textContent = isAdmin ? message : /near your location|nearest is/i.test(message) ? routeText("Your starting location is too far from a campus walking path. Choose a closer location and try again.") :
                            /connect|starting node|walking node|graph|valid points/i.test(message) ? routeText("No walking route is available from this location to your destination. Try another starting location.") : message;
                        retry = true;
                        element.dispatchEvent(new CustomEvent("campus:routing-status", { detail: status.textContent }));
                    }
                } finally {
                    if (current === generation) { hideLoading(); busy = false; controls(); }
                }
            }
            function displayRoute(result, location) {
                const points = result.points.map(n => [n.latitude, n.longitude]);
                if (!points.length || points.some(p => !Number.isFinite(p[0]) || !Number.isFinite(p[1]))) throw new Error(routeText("The saved walking route has no valid points."));
                const lengths = [0];
                if (!Array.isArray(result.segmentDistancesMeters) || result.segmentDistancesMeters.length !== points.length - 1 || result.segmentDistancesMeters.some(d => !Number.isFinite(d) || d <= 0)) throw new Error(routeText("Routed step distances are unavailable. Recalculate the route."));
                for (const distance of result.segmentDistancesMeters) lengths.push(lengths.at(-1) + distance);
                if (Math.abs(lengths.at(-1) - result.totalDistanceMeters) > 0.01) throw new Error(routeText("Routed step distances are unavailable. Recalculate the route."));
                const outline = points.length > 1 ? L.polyline(points, { color: "#fff", weight: 9, opacity: .95, interactive: false, noClip: true }).addTo(overlay) : null;
                navigation = { points, lengths, steps: result.steps || [], duration: result.durationSeconds, total: result.totalDistanceMeters,
                    startOffset: Number.isFinite(result.startOffsetMeters) ? Math.max(0, result.startOffsetMeters) : 0, progress: 0, completed: false,
                    traveled: L.polyline([], { color: "#6b7280", weight: 5, opacity: 1, interactive: false, className: "campus-route-traveled" }).addTo(overlay),
                    remaining: L.polyline(points, { color: "#008cff", weight: 5, opacity: 1, interactive: false, noClip: true, className: "campus-route-line" }).addTo(overlay) };
                L.circleMarker(points[0], { radius: 5, color: "#fff", weight: 2, fillColor: "#516783", fillOpacity: 1, interactive: false }).addTo(overlay);
                const entranceLabel = document.createElement("span"); entranceLabel.className = "campus-entrance-label";
                const entranceIcon = document.createElement("span");
                entranceIcon.className = "campus-entrance-icon";
                entranceIcon.innerHTML = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M4 21h16M6 21V3h12v18M10 3v18m4-10v2"/></svg>';
                const entranceDetails = document.createElement("span"); entranceDetails.className = "campus-entrance-details";
                const buildingName = document.createElement("strong"); buildingName.className = "campus-entrance-building"; buildingName.dir = "auto";
                buildingName.textContent = destination?.name || result.destinationName;
                const entranceName = document.createElement("small"); entranceName.dir = "auto";
                entranceName.textContent = result.destinationEntranceId ? result.requestedSectionCode ? routeText("Entrance {0}",result.requestedSectionCode) : routeText("Destination entrance") : routeText("Walking route end");
                entranceDetails.append(buildingName,entranceName);
                entranceLabel.append(entranceIcon,entranceDetails);
                L.marker(points[points.length - 1], { icon:L.divIcon({className:"campus-entrance-marker",html:entranceLabel,iconSize:[18,18],iconAnchor:[9,9]}),
                    keyboard:false,interactive:false,zIndexOffset:1000 }).addTo(overlay);
                name.textContent = destination?.name || result.destinationName;
                status.textContent = navigation.startOffset > arrivalMeters ? gapMessage(navigation.startOffset) :
                    location.source === "manual" ? routeText("Route from your selected location. Choose Use My Location for live guidance.") : routeText("Follow the blue walking route.");
                element.dispatchEvent(new CustomEvent("campus:routing-status", { detail: status.textContent }));
                metrics();
                const bounds = [...points, [location.latitude, location.longitude]];
                if (Number.isFinite(destination.latitude) && Number.isFinite(destination.longitude)) bounds.push([destination.latitude, destination.longitude]);
                map.fitBounds(bounds, { padding: [45, 45], maxZoom: 18, animate: false });
                revealRoute([outline, navigation.remaining], entranceLabel);
                calculate.textContent = routeText("Recalculate Route");
                panel.dataset.navigationState = "navigating";
                element.classList.add("has-route");
                voice?.begin(points,lengths,offEpisode,result.steps || []);
                const instructions = document.getElementById("walking-route-steps");
                instructions?.replaceChildren();
                for (const step of result.steps || []) { const item = document.createElement("li"); item.textContent = voice.describe(step); instructions?.append(item); }
                if (location.source !== "manual") startTracking();
            }
            window.addEventListener("campus:location", event => {
                if (event.detail.location?.source === "tracking") {
                    progress(event.detail.location); controls(); return;
                }
                if (event.detail.location) schedule();
                else clear(event.detail.message || routeText("Set your starting location."));
            });
            element.addEventListener("campus:destination", event => {
                if (destination?.key && destination.key === event.detail?.key) { if (retry) schedule(); return; }
                destination = event.detail;
                name.textContent = destination?.name || routeText("Choose a destination");
                const note = panel.querySelector(".campus-route-note");
                if (note) note.textContent = routeText(destination?.isSecurityOffice ? destination.accessMessage : "Walking estimates end at the campus path near your building.");
                schedule();
            });
            element.addEventListener("campus:room-valid", () => schedule());
            element.addEventListener("campus:path-editing", event => {
                editing = event.detail;
                clear(editing ? routeText("Routing is paused while walking paths are being edited.") : routeText("Walking path editing finished."));
                if (!editing) schedule();
            });
            element.addEventListener("campus:paths-changed", () => {
                clear(routeText("Walking paths changed.")); if (!editing) schedule();
            });
            calculate.addEventListener("click", () => schedule(true, false, true));
            clearButton.addEventListener("click", () => { if (destination?.isSecurityOffice) element.dispatchEvent(new CustomEvent("campus:clear-office")); clear(routeText("Route cleared. Select a destination or update your location to start again.")); });
            const suspend = () => { finishRouteReveal(); voice?.stop(); stopTracking(); if (busy) clear(routeText("Navigation paused. Update your location to resume.")); };
            window.addEventListener("pagehide", suspend);
            window.addEventListener("pageshow", event => { if (event.persisted && navigation && !navigation.completed) { voice?.begin(navigation.points,navigation.lengths,true,navigation.steps); if(window.CampusLocation?.get()?.source !== "manual") startTracking(); } });
            map.on("unload", suspend);
            controls();
        }
    };
})();
