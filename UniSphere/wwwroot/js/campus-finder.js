const finderText = window.uiText || ((key, ...args) => key.replace(/\{(\d+)\}/g, (m, i) => args[i] ?? m));
(() => {
    "use strict";
    const element = document.getElementById("campus-finder-map");
    if (!element) return;
    const status = document.getElementById("finder-status"), routeStatus = document.getElementById("finder-route-status"), selection = document.getElementById("finder-selection");
    const whereTo = document.getElementById("finder-where-to"), room = document.getElementById("navigator-room"), roomResult = document.getElementById("navigator-room-result");
    const locate = document.getElementById("finder-locate"), pick = document.getElementById("finder-pick-location");
    const clearLocation = document.getElementById("finder-clear-location"), clearSelection = document.getElementById("finder-clear-selection");
    const center = [32.0590, 36.1559];
    const valid = b => b && Number.isFinite(b.latitude) && Number.isFinite(b.longitude) && Math.abs(b.latitude) <= 90 && Math.abs(b.longitude) <= 180;
    const markers = new Map(), buildings = new Map();
    let map, selected, destination, userMarker, picking = false, locationRequest = 0;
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
        map.on("click", e => {
            if (!picking) return;
            locationRequest++; locate.disabled = false;
            setOrigin({ latitude:e.latlng.lat, longitude:e.latlng.lng }, "manual");
        });
    } else { status.textContent = finderText("The map could not load. You can still select a destination and check floor guidance."); }
    pick.disabled = !map;
    function roomGuidance() {
        const floorValue = document.getElementById("navigator-floor");
        if (floorValue) floorValue.textContent = "—";
        const number = room.value.trim().replace(/[٠-٩]/g, d => String(d.charCodeAt(0) - 1632)).replace(/[۰-۹]/g, d => String(d.charCodeAt(0) - 1776));
        roomResult.hidden = !number;
        room.setCustomValidity(""); room.removeAttribute("aria-invalid");
        if (!number) { roomResult.textContent = ""; return true; }
        if (!/^\d{1,3}$/.test(number) || Number(number)>499) {
            room.setCustomValidity(finderText("Enter a whole room number from 0 to 499 (maximum 3 digits).")); room.setAttribute("aria-invalid", "true");
            roomResult.textContent = finderText("Enter a whole room number from 0 to 499 (maximum 3 digits)."); return false;
        }
        const floor = Math.floor(Number(number) / 100);
        const label = [finderText("Ground Floor"), finderText("First Floor"), finderText("Second Floor"), finderText("Third Floor"), finderText("Fourth Floor")][floor] || finderText("Floor {0}", floor);
        if (floorValue && destination) floorValue.textContent = label;
        roomResult.textContent = finderText("Room {0} · {1} (based on room numbering). Navigation ends at the building; classroom location is not verified.", number, label);
        return true;
    }
    room.addEventListener("input", () => { const valid=roomGuidance(); element.dispatchEvent(new CustomEvent("campus:room-valid", {detail:valid})); });
    roomGuidance();
    function setPicking(value) { picking = value; pick.setAttribute("aria-pressed", String(value)); pick.textContent = value ? finderText("Cancel Location Selection") : finderText("Set Location Manually"); element.classList.toggle("picking-location", value); }
    function showOrigin(point) {
        if (!map || !valid(point)) return;
        if (userMarker) userMarker.setLatLng([point.latitude,point.longitude]);
        else userMarker = L.circleMarker([point.latitude,point.longitude], {color:"#fff",fillColor:"#2563eb",fillOpacity:1,weight:3,radius:9,className:"finder-user-marker"}).addTo(map).bindPopup(finderText("Your location"));
        clearLocation.hidden = false;
    }
    function setOrigin(point, source) {
        if (!valid(point) || !map) return;
        setPicking(false); showOrigin(point); window.CampusLocation?.set(point,source);
        if (valid(destination)) map.fitBounds([[point.latitude,point.longitude],[destination.latitude,destination.longitude]],{padding:[45,45],maxZoom:18});
        else map.setView([point.latitude,point.longitude],17);
        status.textContent = destination ? finderText("Calculating route...") : finderText("Starting location ready. Routing begins when a destination is selected.");
    }
    window.addEventListener("campus:location", e => { if(e.detail.location) showOrigin(e.detail.location); });
    element.addEventListener("campus:routing-status", e => { if (e.detail) showRouteStatus(e.detail); });
    pick.addEventListener("click", () => { locationRequest++; locate.disabled=false; setPicking(!picking); status.textContent=picking ? finderText("Tap the map to set your starting location.") : finderText("Location selection cancelled."); });
    clearLocation.addEventListener("click", () => { locationRequest++; setPicking(false); if(userMarker) map.removeLayer(userMarker); userMarker=null; clearLocation.hidden=true; locate.disabled=false; window.CampusLocation?.clear(); status.textContent=finderText("Your starting location has been cleared."); });
    element.addEventListener("campus:path-editing", e => { locationRequest++; setPicking(false); pick.disabled=!!e.detail; locate.disabled=!!e.detail; });
    function select(b) {
        destination=b; selection.replaceChildren(); selection.hidden=!b;
        const details = document.getElementById("navigator-details");
        if (details) details.hidden = !b;
        const code = document.getElementById("navigator-building-code");
        if (code) code.textContent = b?.code || "—";
        if(selected) selected.setStyle({color:"#176b87",fillColor:"#176b87",radius:9});
        selected=null; whereTo.value=b?.key || ""; clearSelection.hidden=!b;
        roomGuidance(); element.dispatchEvent(new CustomEvent("campus:destination",{detail:b}));
        if(!b) return;
        const body=document.createElement("div"); body.className="campus-selection-body";
        const label=document.createElement("small"); label.textContent=finderText("Selected destination");
        const heading=document.createElement("h2"); heading.dir="auto"; heading.textContent=`${b.name} · ${b.code}`;
        body.append(label,heading); selection.append(body);
        if(!valid(b)) { status.textContent=finderText("This destination has no verified map position yet."); return; }
        if(map) { selected=markers.get(b.key); selected?.setStyle({color:"#b45309",fillColor:"#f59e0b",radius:14}); selected?.openPopup(); map.stop(); map.setView([b.latitude,b.longitude],18,{animate:false}); }
        status.textContent=map ? window.CampusLocation?.get() ? finderText("Calculating route...") : finderText("Destination selected. Navigation takes you to the building.") : finderText("Destination selected. The map is unavailable; refresh to try again.");
    }
    clearSelection.addEventListener("click",()=>{room.value="";select(null);});
    whereTo.addEventListener("change",()=>select(buildings.get(whereTo.value) || null));
    document.getElementById("finder-recenter").addEventListener("click",()=>map?.setView(center,17));
    if(map) {
        locate.hidden=false;
        locate.addEventListener("click",()=> {
            clearLocation.click();
            const token=++locationRequest; locate.disabled=true; status.textContent=finderText("Requesting your location...");
            const failed=error=> { if(token!==locationRequest)return; locate.disabled=false; status.textContent=error?.code===1 ? finderText("Location permission was denied. You can set your starting point on the map instead.") : finderText("Location is unavailable. Try again or set your starting point on the map."); window.CampusLocation?.clear(status.textContent); };
            if(!navigator.geolocation || !window.isSecureContext) {failed();return;}
            try { navigator.geolocation.getCurrentPosition(p=> {if(token!==locationRequest)return; locate.disabled=false; const point={latitude:p.coords.latitude,longitude:p.coords.longitude,accuracy:p.coords.accuracy}; if(!valid(point)){failed();return;} setOrigin(point,"browser");},failed,{enableHighAccuracy:true,timeout:15000,maximumAge:0}); } catch {failed();}
        });
    }
    const saved=window.CampusLocation?.get(); if(saved) showOrigin(saved);
    async function json(url) {const response=await fetch(url);if(!response.ok)throw new Error("Unavailable");return response.json();}
    (async()=> {
        try {
            const data=await json("/Campus/Markers");
            for(const b of data) {
                buildings.set(b.key,b);
                const option=document.createElement("option"); option.value=b.key; option.textContent=`${b.services || b.name} (${b.name} — ${b.code})`; whereTo.append(option);
                if(map && valid(b)) {const label=document.createElement("span");label.textContent=b.name;markers.set(b.key,L.circleMarker([b.latitude,b.longitude],{radius:9,color:"#176b87",fillColor:"#176b87",fillOpacity:.9,weight:3,bubblingMouseEvents:false}).addTo(map).bindPopup(label).on("click",()=>select(b)));}
            }
            status.textContent=!map ? finderText("The map could not load. You can still select a destination and check floor guidance.") : data.length ? finderText("Choose a destination to get started.") : finderText("No campus destinations are available yet.");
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
