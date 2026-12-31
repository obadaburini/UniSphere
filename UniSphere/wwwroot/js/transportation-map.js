const TransportationMap = {
    create(element, center, zoom) {
        const map = L.map(element, {
            scrollWheelZoom: true,
            zoomDelta: 0.5,
            zoomSnap: 0.25,
            wheelDebounceTime: 160,
            wheelPxPerZoomLevel: 240,
            zoomControl: true
        }).setView(center, zoom);
        const tiles = L.tileLayer("https://tile.openstreetmap.org/{z}/{x}/{y}.png", {
            maxZoom: 19,
            attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>'
        }).addTo(map);
        new ResizeObserver(() => map.invalidateSize({ pan: false })).observe(element);
        return { map, tiles };
    },
    station(number) {
        const label = document.createElement("span");
        label.textContent = number;
        return L.divIcon({ className: "bus-pin", html: label, iconSize: [26, 26], iconAnchor: [13, 13] });
    },
    icon(bus) {
        const icon = document.createElement("i");
        icon.className = bus ? "bi bi-bus-front-fill" : "bi bi-geo-alt-fill";
        icon.setAttribute("aria-hidden", "true");
        return L.divIcon({ className: bus ? "transport-map-icon transport-map-bus" : "transport-map-icon",
            html: icon, iconSize: [34, 34], iconAnchor: [17, 17] });
    },
    popup(arabic, english) {
        const panel = document.createElement("div");
        for (const [lang, name] of [["ar", arabic], ["en", english]]) {
            const line = document.createElement("div");
            line.lang = lang;
            line.dir = lang === "ar" ? "rtl" : "ltr";
            line.textContent = name;
            panel.append(line);
        }
        return panel;
    }
};
