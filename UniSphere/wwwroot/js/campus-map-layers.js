(() => {
    "use strict";

    window.CampusMapLayers = {
        initialize(map, status) {
            const baseLayers = {
                Map: L.tileLayer("https://tile.openstreetmap.org/{z}/{x}/{y}.png", {
                    maxZoom: 19,
                    attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors'
                }),
                Satellite: L.tileLayer("https://server.arcgisonline.com/ArcGIS/rest/services/World_Imagery/MapServer/tile/{z}/{y}/{x}", {
                    maxZoom: 19,
                    attribution: 'Tiles &copy; <a href="https://services.arcgisonline.com/ArcGIS/rest/services/World_Imagery/MapServer">Esri</a> &mdash; Source: Esri, Maxar, Earthstar Geographics, and the GIS User Community'
                })
            };
            for (const [name, layer] of Object.entries(baseLayers)) {
                layer.on("tileerror", () => {
                    if (map.hasLayer(layer)) status.textContent = name + " tiles are unavailable. Try the other map layer. Building markers and directory links remain available.";
                });
            }
            baseLayers.Map.addTo(map);
            L.control.layers(baseLayers, null, { position: "bottomleft", collapsed: false }).addTo(map);
            map.on("baselayerchange", event => {
                status.textContent = event.name + " view selected. Select a building marker to view its details.";
            });

            // Future pedestrian data: nodes { id, latitude, longitude }, edges
            // { from, to, distanceMeters }, and buildingId -> nearest node id.
            // Populate from surveyed paths before adding Dijkstra/A* routing.
            const walkingNetwork = { nodes: [], edges: [], buildingConnections: new Map() };
            // Add future L.polyline(...) instances to this group, independently
            // of base tiles, building markers, and the finder's straight-line estimate.
            const walkingPaths = L.layerGroup().addTo(map);
            return { baseLayers, walkingNetwork, walkingPaths };
        }
    };
})();
