(() => {
    "use strict";
    const element = document.getElementById("campus-map"), form = document.getElementById("entrance-form");
    if (!element || !form) return;
    const node = document.getElementById("entrance-node"), name = document.getElementById("entrance-name");
    const id = document.getElementById("entrance-id"), active = document.getElementById("entrance-active");
    let markers = new Map(), map;
    const highlight = () => {
        for (const [key, marker] of markers) marker.setStyle({ fillColor: key === Number(node.value) ? "#b45309" : "#176b87" });
    };
    element.addEventListener("campus:map-ready", event => {
        map = event.detail;
        const url = document.getElementById("campus-entrances")?.dataset.pathsUrl;
        if (url) fetch(url, { credentials: "same-origin" }).then(response => {
            if (!response.ok) throw new Error();
            return response.json();
        }).then(edges => {
            for (const edge of edges) L.polyline([[edge.start.latitude, edge.start.longitude], [edge.end.latitude, edge.end.longitude]],
                { color: "#176b87", weight: 4, interactive: false, dashArray: edge.isStairs ? "7 5" : null }).addTo(map).bringToBack();
        }).catch(() => { /* Node selection remains available if the path overlay cannot load. */ });
        const nodes = JSON.parse(document.getElementById("campus-entrance-nodes").textContent);
        for (const n of nodes) {
            const marker = L.circleMarker([n.Latitude, n.Longitude], { radius: 8, color: "#fff", weight: 2, fillColor: "#176b87", fillOpacity: 1 })
                .addTo(map).bindTooltip(String(n.Id));
            marker.on("click", () => { node.value = n.Id; highlight(); });
            markers.set(n.Id, marker);
        }
    });
    node.addEventListener("change", highlight);
    document.getElementById("entrance-new").addEventListener("click", () => {
        form.reset(); id.value = "0"; highlight(); name.focus();
    });
    for (const button of document.querySelectorAll(".entrance-edit")) button.addEventListener("click", () => {
        id.value = button.dataset.id; name.value = button.dataset.name || "";
        node.value = button.dataset.node; active.checked = button.dataset.active === "true";
        const sections = JSON.parse(button.dataset.sections || "[]");
        for (const input of form.querySelectorAll(".entrance-section")) input.checked = sections.includes(input.value);
        highlight();
        const marker = markers.get(Number(node.value));
        if (marker) map.setView(marker.getLatLng(), 19);
        name.focus();
    });
})();
