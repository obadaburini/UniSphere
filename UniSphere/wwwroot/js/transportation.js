(() => {
    const rows = [...document.querySelectorAll(".bus-row")];
    const search = document.getElementById("area-search");
    const offline = document.getElementById("bus-offline");
    const map = window.L && L.map("bus-map").setView([32, 36], 9);
    if (map) {
        L.tileLayer("https://tile.openstreetmap.org/{z}/{x}/{y}.png", {
            attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>'
        }).on("tileerror", () => offline.hidden = false).addTo(map);
    } else {
        offline.hidden = false;
        document.getElementById("bus-map").hidden = true;
    }
    let marker;
    function select(row) {
        rows.forEach(item => item.setAttribute("aria-pressed", String(item === row)));
        marker?.remove();
        const label = document.getElementById("bus-point");
        label.textContent = "";
        if (!row) return;
        const { lat, lng, point } = row.dataset;
        label.textContent = point + " · " + lat + ", " + lng;
        if (!map) return;
        const coords = [Number(lat), Number(lng)];
        map.setView(coords, 15);
        const popup = document.createElement("span");
        popup.textContent = point;
        marker = L.marker(coords).addTo(map).bindPopup(popup).openPopup();
    }
    function filter() {
        const query = search.value.trim().toLowerCase();
        rows.forEach(row => row.hidden = !row.dataset.area.toLowerCase().includes(query));
        const first = rows.find(row => !row.hidden);
        document.getElementById("bus-empty").hidden = !!first;
        select(first);
    }
    rows.forEach(row => row.addEventListener("click", () => select(row)));
    search.addEventListener("input", filter);
    filter();
})();