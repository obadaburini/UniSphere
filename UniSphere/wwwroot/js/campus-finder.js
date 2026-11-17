const finderText = window.uiText || ((key, ...args) => key.replace(/\{(\d+)\}/g, (m, i) => args[i] ?? m));
(() => {
    "use strict";
    const element = document.getElementById("campus-finder-map");
    if (!element) return;
    const status = document.getElementById("finder-status"), routeStatus = document.getElementById("finder-route-status"), selection = document.getElementById("finder-selection");
    const whereTo = document.getElementById("finder-where-to"), room = document.getElementById("navigator-room"), roomResult = document.getElementById("navigator-room-result");
    const locate = document.getElementById("finder-locate"), pick = document.getElementById("finder-pick-location");
    const originNote = document.getElementById("navigator-origin-selected"), originCoordinates = document.getElementById("navigator-origin-coordinates");
    const locationStatus = document.getElementById("navigator-location-status");
    const clearLocation = document.getElementById("finder-clear-location"), clearSelection = document.getElementById("finder-clear-selection");
    const center = [32.0590, 36.1559];
    const valid = b => b && Number.isFinite(b.latitude) && Number.isFinite(b.longitude) && Math.abs(b.latitude) <= 90 && Math.abs(b.longitude) <= 180;
    const markers = new Map(), buildings = new Map();
    let officeMarker, officeOption;
    let map, selected, destination, userMarker, picking = false, editing = false;
    const destinationSearch = window.CampusNavigationSearch?.initialize(b => select(b));
    function markerState(marker, active) {
        const node = marker?.getElement();
        if (!node) return;
        node.classList.toggle("is-selected", active);
        node.setAttribute("aria-pressed", String(active));
        marker.setZIndexOffset(active ? 1200 : 0);
    }
    function positionLabels() {
        if (!map) return;
        for (const marker of markers.values()) {
            const point = map.latLngToContainerPoint(marker.getLatLng()), node = marker.getElement();
            node?.classList.toggle("label-to-right", point.x < 115);
            node?.classList.toggle("label-to-left", point.x > map.getSize().x - 115);
        }
    }
    function buildingMarker(b) {
        const label = document.createElement("span"); label.className = "campus-building-label";
        const icon = document.createElement("span"); icon.className = "campus-building-symbol";
        const glyph = document.createElement("i");
        glyph.className = "bi " + (/^bi-[a-z0-9-]+$/.test(b.iconClass || "") ? b.iconClass : "bi-building");
        glyph.setAttribute("aria-hidden", "true"); icon.append(glyph);
        const name = document.createElement("span"); name.className = "campus-building-name"; name.dir = "auto"; name.textContent = b.name;
        const code = document.createElement("bdi"); code.className = "campus-building-code"; code.textContent = b.code;
        if (!b.code || b.code.length > 12) code.hidden = true;
        label.append(icon, name, code);
        const marker = L.marker([b.latitude, b.longitude], { icon:L.divIcon({ className:"campus-building-marker", html:label, iconSize:[44,44], iconAnchor:[22,22] }),
            keyboard:true, bubblingMouseEvents:false });
        marker.on("add", () => {
            const node = marker.getElement(); node.dataset.buildingKey = b.key;
            node.setAttribute("aria-label", b.name + (b.code ? " · " + b.code : "")); node.setAttribute("aria-pressed", "false");
            node.addEventListener("keydown", event => { if (event.key === " ") { event.preventDefault(); event.stopPropagation(); select(b); } });
            node.addEventListener("focus", () => marker.setZIndexOffset(1400));
            node.addEventListener("blur", () => marker.setZIndexOffset(selected === marker ? 1200 : 0));
        });
        marker.on("mouseover", () => { marker.getElement()?.classList.add("is-hovered"); marker.setZIndexOffset(1400); });
        marker.on("mouseout", () => { marker.getElement()?.classList.remove("is-hovered"); marker.setZIndexOffset(selected === marker ? 1200 : 0); });
        marker.on("click", () => select(b));
        return marker.addTo(map);
    }
    function showRouteStatus(message) {
        if (routeStatus) { routeStatus.textContent = message; routeStatus.hidden = !message; }
        status.textContent = message;
    }
    if (window.L) {
        map = L.map(element).setView(center, 17);
        window.CampusMapLayers.initialize(map, status);
        try {
            if (!window.CampusRouting?.initialize) throw new Error("CampusRouting is unavailable");
            window.CampusRouting.initialize(map);
        } catch { showRouteStatus(finderText("Campus routing is unavailable. Please try again.")); }
        window.CampusNavigationUi?.initialize(map);
        map.on("zoomend moveend resize", positionLabels);
        map.on("click", e => {
            if (!picking) return;
            locate.disabled = false;
            setOrigin({ latitude:e.latlng.lat, longitude:e.latlng.lng }, "manual");
        });
    } else { status.textContent = finderText("The map could not load. You can still select a destination and check floor guidance."); }
    pick.disabled = locate.disabled = !map;
    function roomGuidance() {
        if (destination?.isSecurityOffice) { room.setCustomValidity(""); room.removeAttribute("aria-invalid"); roomResult.hidden = true; return true; }
        const floorValue = document.getElementById("navigator-floor");
        if (floorValue) floorValue.textContent = "—";
        const input = window.CampusRoomInput.parse(room.value);
        roomResult.hidden = !room.value.trim();
        room.setCustomValidity(""); room.removeAttribute("aria-invalid");
        if (!room.value.trim()) { roomResult.textContent = ""; return true; }
        function invalid(message) { room.setCustomValidity(finderText(message)); room.setAttribute("aria-invalid", "true"); roomResult.textContent = finderText(message); return false; }
        if (!input) return invalid(window.CampusRoomInput.invalidMessage);
        const codes = [...new Set((destination?.code || "").split("/").filter(c => c.trim()).map(window.CampusRoomInput.normalizeCode))];
        if (destination && input.sectionCode && !codes.includes(input.sectionCode)) return invalid(window.CampusRoomInput.wrongBuildingMessage);
        if (input.roomNumber === null) { roomResult.textContent = finderText("Section {0}. Navigation uses entrances verified for this section.", input.sectionCode); return true; }
        const number = input.roomNumber;
        const floor = Math.floor(Number(number) / 100);
        const label = [finderText("Ground Floor"), finderText("First Floor"), finderText("Second Floor"), finderText("Third Floor"), finderText("Fourth Floor")][floor] || finderText("Floor {0}", floor);
        if (floorValue && destination) floorValue.textContent = label;
        if (destination && !input.sectionCode && codes.length > 1) return invalid(window.CampusRoomInput.missingSectionMessage);
        roomResult.textContent = finderText("Room {0} · {1}", number, label);
        return true;
    }
    room.addEventListener("input", () => { const valid=roomGuidance(); element.dispatchEvent(new CustomEvent("campus:room-valid", {detail:valid})); });
    roomGuidance();
    function setPicking(value) { picking = value; pick.setAttribute("aria-pressed", String(value)); element.classList.toggle("picking-location", value); }
    function showOrigin(point) {
        if (!map || !valid(point)) return;
        if (userMarker) userMarker.setLatLng([point.latitude,point.longitude]);
        else userMarker = L.circleMarker([point.latitude,point.longitude], {color:"#fff",fillColor:"#2563eb",fillOpacity:1,weight:3,radius:9,className:"finder-user-marker"}).addTo(map)
            .bindTooltip(finderText("Your location"),{permanent:true,direction:"right",offset:[12,0],className:"campus-location-tooltip"});
        const format = new Intl.NumberFormat(document.documentElement.lang || undefined, { minimumFractionDigits:5, maximumFractionDigits:5 });
        originCoordinates.textContent = [point.latitude, point.longitude].map(value => format.format(value)).join(", ");
        originNote.hidden = false;
        clearLocation.hidden = false;
    }
    function setOrigin(point, source) {
        if (!valid(point) || !map) return;
        setPicking(false); showOrigin(point); window.CampusLocation?.set(point,source);
        if (valid(destination)) map.fitBounds([[point.latitude,point.longitude],[destination.latitude,destination.longitude]],{padding:[45,45],maxZoom:18});
        else map.setView([point.latitude,point.longitude],17);
        status.textContent = destination ? finderText("Calculating route...") : finderText("Starting location ready. Routing begins when a destination is selected.");
    }
    window.addEventListener("campus:location", e => {
        const point = e.detail.location;
        if (point) {
            showOrigin(point);
            if (map && point.source === "browser") {
                setPicking(false);
                if (valid(destination)) map.fitBounds([[point.latitude, point.longitude], [destination.latitude, destination.longitude]], { padding:[45,45], maxZoom:18 });
                else map.setView([point.latitude, point.longitude], 17);
            }
        } else {
            if (userMarker) map?.removeLayer(userMarker);
            userMarker = null;
            clearLocation.hidden = true;
            originCoordinates.textContent = "";
            originNote.hidden = true;
        }
    });
    window.addEventListener("campus:location-status", event => {
        const { state, message, args } = event.detail;
        locate.disabled = !map || editing || state === "requesting";
        if (locationStatus) {
            locationStatus.textContent = message ? finderText(message, ...args) : "";
            locationStatus.hidden = !message;
        }
    });
    element.addEventListener("campus:routing-status", e => { if (e.detail) showRouteStatus(e.detail); });
    pick.addEventListener("click", () => {
        setPicking(!picking);
        if (picking) window.CampusLocation?.stopTracking();
        else if (["browser", "tracking"].includes(window.CampusLocation?.get()?.source)) window.CampusLocation.startTracking();
        status.textContent = picking ? finderText("Tap the map to set your starting location.") : finderText("Location selection cancelled.");
    });
    clearLocation.addEventListener("click", () => { setPicking(false); if(userMarker) map.removeLayer(userMarker); userMarker=null; clearLocation.hidden=true; locate.disabled=false; window.CampusLocation?.clear(); status.textContent=finderText("Your starting location has been cleared."); });
    element.addEventListener("campus:path-editing", e => { editing=!!e.detail; setPicking(false); pick.disabled=editing; locate.disabled=editing; });
    function select(b) {
        destinationSearch?.selected(b);
        if (officeMarker) { map?.removeLayer(officeMarker); officeMarker = null; }
        if (officeOption) { officeOption.remove(); officeOption = null; }
        if (b?.isSecurityOffice) {
            officeOption = document.createElement("option"); officeOption.value = b.key; officeOption.textContent = b.name; whereTo.append(officeOption);
            if (map && valid(b)) officeMarker = buildingMarker(b);
        } else if (destination?.isSecurityOffice) {
            const url = new URL(window.location.href); url.searchParams.delete("destination"); window.history.replaceState(null,"",url);
        }
        room.disabled = !!b?.isSecurityOffice; room.parentElement.hidden = !!b?.isSecurityOffice;
        const guide = document.querySelector(".navigator-guide"); if (guide) guide.hidden = !!b?.isSecurityOffice;
        destination=b; selection.replaceChildren(); selection.hidden=!b;
        element.classList.toggle("has-destination", !!b);
        const details = document.getElementById("navigator-details");
        if (details) details.hidden = !b || !!b.isSecurityOffice;
        const code = document.getElementById("navigator-building-code");
        if (code) code.textContent = b?.code || "—";
        if(selected) markerState(selected, false);
        selected=null; whereTo.value=b?.key || ""; clearSelection.hidden=!b;
        const validRoom = roomGuidance(); element.dispatchEvent(new CustomEvent("campus:room-valid",{detail:validRoom})); element.dispatchEvent(new CustomEvent("campus:destination",{detail:b}));
        if(!b) { positionLabels(); return; }
        const body=document.createElement("div"); body.className="campus-selection-body";
        const label=document.createElement("small"); label.textContent=finderText("Selected destination");
        const heading=document.createElement("h2"); heading.dir="auto"; heading.textContent=`${b.name} · ${b.code}`;
        if (b.isSecurityOffice) {
            heading.textContent = b.name;
            const info = document.createElement("p"); info.dir = "auto"; info.textContent = [b.faculty, b.roomCode].filter(Boolean).join(" / ");
            const note = document.createElement("p"); note.className = "small text-secondary"; note.textContent = finderText(b.accessMessage);
            body.append(label,heading,info,note);
        } else {
            body.append(label,heading);
            if (typeof b.imagePath === "string" && /^\/(?!\/)/.test(b.imagePath) && !/[\\\s]/.test(b.imagePath)) {
                const photo = document.createElement("img"); photo.className = "campus-selection-photo";
                photo.src = b.imagePath; photo.alt = b.name; photo.loading = "lazy";
                photo.addEventListener("error", () => { photo.hidden = true; }, { once: true });
                body.append(photo);
            }
            if (Array.isArray(b.colleges) && b.colleges.length) {
                const title = document.createElement("h3"); title.className = "campus-colleges-title";
                title.textContent = finderText("Colleges");
                const list = document.createElement("ul"); list.className = "campus-colleges";
                b.colleges.forEach(college => {
                    const item = document.createElement("li"), glyph = document.createElement("i"), name = document.createElement("span");
                    glyph.className = "bi " + (/^bi-[a-z0-9-]+$/.test(college.iconClass || "") ? college.iconClass : "bi-mortarboard");
                    glyph.setAttribute("aria-hidden", "true"); name.textContent = college.name; name.dir = "auto";
                    item.append(glyph, name); list.append(item);
                });
                body.append(title, list);
            }
            if (valid(b)) {
                const navigate = document.createElement("button"); navigate.type = "button";
                navigate.className = "btn btn-outline-primary campus-selection-navigate";
                navigate.textContent = finderText("Show route");
                navigate.addEventListener("click", () => {
                    const show = document.getElementById("navigator-show-route");
                    if (show && !show.disabled) show.click();
                    else { document.getElementById("navigator-planner").open = true; document.getElementById("finder-locate").focus(); }
                });
                body.append(navigate);
            }
        }
        selection.append(body);
        if(!valid(b)) { status.textContent=finderText("This destination has no verified map position yet."); return; }
        if(map) { selected=b.isSecurityOffice ? officeMarker : markers.get(b.key); markerState(selected, true); map.stop(); map.setView([b.latitude,b.longitude],18,{animate:false}); positionLabels(); }
        if (b.isSecurityOffice && !b.hasWalkingAccess) { status.textContent = finderText(b.accessMessage); return; }
        status.textContent=map ? window.CampusLocation?.get() ? finderText("Calculating route...") : finderText(b.isSecurityOffice ? b.accessMessage : "Destination selected. Navigation takes you to the building.") : finderText("Destination selected. The map is unavailable; refresh to try again.");
    }
    clearSelection.addEventListener("click",()=>{room.value="";select(null);});
    element.addEventListener("campus:clear-office", () => { if (destination?.isSecurityOffice) select(null); });
    window.addEventListener("pagehide", () => { if (destination?.isSecurityOffice) select(null); });
    whereTo.addEventListener("change",()=>select(buildings.get(whereTo.value) || null));
    document.getElementById("finder-recenter").addEventListener("click",()=>map?.setView(center,17));
    if(map) {
        locate.addEventListener("click",()=> {
            clearLocation.click();
            window.CampusLocation?.startTracking();
        });
    }
    const saved=window.CampusLocation?.get();
    if (saved) {
        showOrigin(saved);
        if (map && saved.source !== "manual") window.CampusLocation.startTracking();
    }
    async function json(url) {const response=window.UniSphereFeedback ? await window.UniSphereFeedback.request(url,{}, {blocking:false,element,label:finderText("Loading campus destinations...")}) : await fetch(url);if(!response.ok)throw new Error("Unavailable");return response.json();}
    (async()=> {
        try {
            const data=await json("/Campus/Markers");
            for(const b of data) {
                buildings.set(b.key,b);
                const option=document.createElement("option"); option.value=b.key; option.textContent=`${b.services || b.name} (${b.name} — ${b.code})`; whereTo.append(option);
                if(map && valid(b)) markers.set(b.key, buildingMarker(b));
            }
            destinationSearch?.setItems(data);
            status.textContent=!map ? finderText("The map could not load. You can still select a destination and check floor guidance.") : data.length ? finderText("Choose a destination to get started.") : finderText("No campus destinations are available yet.");
            positionLabels();
            if(element.dataset.destination) select(await json("/Campus/Destination?key="+encodeURIComponent(element.dataset.destination)));
            else if(element.dataset.code) {
                const norm=s=>{const code=s.replace(/ـ/g,"").trim().toUpperCase();return ({A:"أ",B:"ب",D:"د",H:"ه",L:"ل",S:"ص",Q:"ق","ا":"أ","إ":"أ","آ":"أ"})[code] || code;};
                const match=data.find(b=>b.code.split("/").some(c=>norm(c)===norm(element.dataset.code)));
                if(match)select(match);
                else status.textContent=finderText("That building code is unavailable. Choose a destination from the list.");
            }
        } catch {status.textContent=finderText("Campus destinations could not load. Please refresh or try the Directory.");}
    })();
})();
