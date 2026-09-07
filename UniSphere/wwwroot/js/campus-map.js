(() => {
    "use strict";
    const element = document.getElementById("campus-map");
    if (!element) return;
    const status = document.getElementById("campus-map-status");
    if (!window.L) { status.textContent = "The map could not load. You can still browse rooms below."; return; }
    const buildings = JSON.parse(document.getElementById("campus-map-data").textContent);
    const map = L.map(element);
    L.tileLayer("https://tile.openstreetmap.org/{z}/{x}/{y}.png", {
        maxZoom: 19,
        attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors'
    }).on("tileerror", () => { status.textContent = "Map tiles are unavailable. Building markers and room links remain available."; }).addTo(map);
    const points = [];
    buildings.forEach(b => {
        const point = [b.Latitude, b.Longitude];
        points.push(point);
        const popup = document.createElement("div");
        const heading = document.createElement("strong");
        heading.textContent = `${b.Name} (${b.Code})`;
        const description = document.createElement("p");
        description.textContent = b.Description;
        const link = document.createElement("a");
        link.href = b.url;
        link.textContent = "View Rooms";
        popup.append(heading, description, link);
        L.marker(point, { title: b.Name }).addTo(map).bindPopup(popup);
    });
    if (points.length === 1) map.setView(points[0], 17);
    else map.fitBounds(points, { padding: [35, 35], maxZoom: 17 });
    status.textContent = "Select a building marker to view its rooms.";
})();
