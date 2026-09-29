const mapText = window.uiText || ((key, ...args) => key.replace(/\{(\d+)\}/g, (m, i) => args[i] ?? m));
(() => {
    "use strict";

    window.CampusMapLayers = {
        initialize(map, status, options = {}) {
            const isAdmin = document.getElementById("campus-path-config")?.dataset.isAdmin === "true";
            const baseLayers = {
                Satellite: L.tileLayer("https://server.arcgisonline.com/ArcGIS/rest/services/World_Imagery/MapServer/tile/{z}/{y}/{x}", {
                    maxZoom: 19,
                    attribution: 'Tiles &copy; <a href="https://services.arcgisonline.com/ArcGIS/rest/services/World_Imagery/MapServer">Esri</a> &mdash; Source: Esri, Maxar, Earthstar Geographics, and the GIS User Community'
                })
            };
            for (const [name, layer] of Object.entries(baseLayers)) {
                layer.on("tileerror", () => {
                    if (map.hasLayer(layer)) status.textContent = mapText("Map tiles are unavailable. Building markers and navigation remain available.");
                });
            }
            baseLayers.Satellite.addTo(map);
            let googleAdded = false;
            const addGoogle = () => {
                if (options.satelliteOnly || isAdmin || googleAdded || !window.google?.maps?.Map || !L.gridLayer.googleMutant) return;
                googleAdded = true;
                const road = L.gridLayer.googleMutant({ type: "roadmap", maxZoom: 21 });
                const satellite = L.gridLayer.googleMutant({ type: "hybrid", maxZoom: 21 });
                map.removeLayer(baseLayers.Satellite);
                road.addTo(map);
                L.control.layers({ [mapText("Google Map")]: road, [mapText("Google Satellite")]: satellite, [mapText("Satellite fallback")]: baseLayers.Satellite }, null, { position: "bottomleft" }).addTo(map);
                window.addEventListener("campus:google-unavailable", () => {
                    map.removeLayer(road); map.removeLayer(satellite);
                    baseLayers.Satellite.addTo(map);
                    status.textContent = mapText("Google Maps is unavailable. The campus satellite map and navigation remain available.");
                });
            };
            window.addEventListener("campus:google-ready", addGoogle);
            addGoogle();
            if (!isAdmin) return { baseLayers };

            const walkingNetwork = { nodes: [], edges: [], buildingConnections: new Map() };
            const walkingPaths = L.layerGroup().addTo(map);
            if (!document.getElementById("campus-path-editor"))
                L.control.layers(null, { [mapText("Walking Paths")]: walkingPaths }, { position: "bottomleft", collapsed: false }).addTo(map);
            window.CampusPaths.initialize(map, walkingPaths, walkingNetwork);
            return { baseLayers, walkingNetwork, walkingPaths };
        }
    };
})();
