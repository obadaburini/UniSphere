(() => {
    "use strict";

    window.CampusMapLayers = {
        initialize(map, status) {
            const isAdmin = document.getElementById("campus-path-config")?.dataset.isAdmin === "true";
            const baseLayers = {
                Satellite: L.tileLayer("https://server.arcgisonline.com/ArcGIS/rest/services/World_Imagery/MapServer/tile/{z}/{y}/{x}", {
                    maxZoom: 19,
                    attribution: 'Tiles &copy; <a href="https://services.arcgisonline.com/ArcGIS/rest/services/World_Imagery/MapServer">Esri</a> &mdash; Source: Esri, Maxar, Earthstar Geographics, and the GIS User Community'
                })
            };
            for (const [name, layer] of Object.entries(baseLayers)) {
                layer.on("tileerror", () => {
                    if (map.hasLayer(layer)) status.textContent = name + " tiles are unavailable. Please try again later. Building markers and directory links remain available.";
                });
            }
            baseLayers.Satellite.addTo(map);
            if (!isAdmin) return { baseLayers };

            const walkingNetwork = { nodes: [], edges: [], buildingConnections: new Map() };
            const walkingPaths = L.layerGroup().addTo(map);
            if (!document.getElementById("campus-path-editor"))
                L.control.layers(null, { "Walking Paths": walkingPaths }, { position: "bottomleft", collapsed: false }).addTo(map);
            window.CampusPaths.initialize(map, walkingPaths, walkingNetwork);
            return { baseLayers, walkingNetwork, walkingPaths };
        }
    };
})();
