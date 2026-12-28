(() => {
    "use strict";
    window.CampusPaths = {
        initialize(map, paths, network) {
            const element = map.getContainer();
            const editor = element.id === "campus-finder-map" ? document.getElementById("campus-path-editor") : null;
            const config = document.getElementById("campus-path-config");
            if (config?.dataset.isAdmin !== "true") return;
            const status = editor?.querySelector("#path-status");
            const edit = editor?.querySelector("#path-edit"), save = editor?.querySelector("#path-save");
            const cancel = editor?.querySelector("#path-cancel"), remove = editor?.querySelector("#path-delete");
            const stairs = editor?.querySelector("#path-stairs");
            const text = window.uiText || ((key, ...args) => key.replace(/\{(\d+)\}/g, (match, i) => args[i] ?? match));
            const toggle = editor?.querySelector("#path-toggle");
            const validate = editor?.querySelector("#path-validate"), clearValidation = editor?.querySelector("#path-validation-clear");
            const validationResults = editor?.querySelector("#path-validation-results"), snapStatus = editor?.querySelector("#path-snap-status");
            const preview = L.layerGroup().addTo(map);
            const diagnostics = L.layerGroup().addTo(map), snapPreview = L.layerGroup().addTo(map);
            let validation = null;
            let knownNodes = [];
            let edges = [], points = [], selected = null, editing = false, busy = false, ready = false;
            const say = message => { if (status) status.textContent = text(message); };
            const savedStyle = { color: "#176b87", weight: 5, opacity: 1, className: "campus-walking-path" };
            function controls() {
                if (!editor) return;
                edit.disabled = busy || !ready; edit.textContent = text(editing ? "Exit Edit Mode" : "Edit Walking Paths");
                edit.setAttribute("aria-pressed", String(editing));
                save.hidden = cancel.hidden = !editing; remove.hidden = !editing || selected === null;
                const editingPanel = editor.querySelector("#path-editing-panel"), validationPanel = editor.querySelector("#path-validation-panel");
                if (editingPanel) editingPanel.hidden = !editing;
                if (validationPanel) validationPanel.hidden = !validation;
                const endpoints = editor.querySelector("#path-endpoints");
                if (endpoints) endpoints.textContent = points.length ? points.map((p, i) => text(i ? "End: {0}" : "Start: {0}", p.lat.toFixed(6) + ", " + p.lng.toFixed(6))).join(" · ") : text("Select a start point on the map.");
                if (stairs) {
                    stairs.hidden = !editing || selected === null;
                    stairs.disabled = busy;
                    stairs.textContent = text(edges.find(e => e.id === selected)?.isStairs ? "Mark as non-stairs" : "Mark as stairs");
                }
                save.disabled = busy || points.length !== 2; cancel.disabled = busy;
                remove.disabled = busy || selected === null; toggle.disabled = busy || !ready;
                toggle.textContent = text(map.hasLayer(paths) ? "Hide Walking Paths" : "Show Walking Paths");
                toggle.setAttribute("aria-pressed", String(map.hasLayer(paths)));
                if (validate) validate.disabled = busy || !ready;
                if (clearValidation) { clearValidation.hidden = !validation; clearValidation.disabled = busy; }
            }
            function clear() { points = []; selected = null; preview.clearLayers(); snapPreview.clearLayers(); if (snapStatus) snapStatus.textContent = ""; }
            const componentColor = id => "hsl(" + ((id * 137.508) % 360) + ", 75%, 35%)";
            function resetValidation() {
                validation = null; diagnostics.clearLayers();
                if (validationResults) { validationResults.hidden = true; validationResults.replaceChildren(); }
            }
            function render() {
                paths.clearLayers(); diagnostics.clearLayers();
                const nodes = new Map(knownNodes.map(n => [n.id, n]));
                const components = new Map();
                for (const component of validation?.components || []) {
                    for (const id of component.edgeIds) components.set(id, component);
                    for (const node of component.nodes) {
                        nodes.set(node.id, node);
                        L.circleMarker([node.latitude, node.longitude], { radius: component.edgeIds.length ? 5 : 10, color: componentColor(component.id), weight: 3, fillColor: "#fff", fillOpacity: 1, bubblingMouseEvents: true, className: "campus-network-node" })
                            .addTo(diagnostics).bindTooltip(text("Component {0} · Node {1}", component.id, node.id) + (component.edgeIds.length ? "" : " · " + text("ISOLATED")));
                    }
                }
                for (const edge of edges) {
                    nodes.set(edge.start.id, edge.start); nodes.set(edge.end.id, edge.end);
                    const line = L.polyline([[edge.start.latitude, edge.start.longitude], [edge.end.latitude, edge.end.longitude]],
                        { ...savedStyle, dashArray: edge.isStairs ? "7 5" : null, color: edge.id === selected ? "#b45309" : components.has(edge.id) ? componentColor(components.get(edge.id).id) : savedStyle.color, interactive: editing || !!validation, bubblingMouseEvents: false }).addTo(paths);
                    if (components.has(edge.id)) line.bindTooltip(text("Component {0} · Edge {1}", components.get(edge.id).id, edge.id));
                    line.on("click", () => {
                        if (!editing || busy) return;
                        clear(); selected = edge.id; render(); controls();
                        say(text("Segment selected ({0} m). You can delete it or click the map to start another segment.", Math.round(edge.distanceMeters)));
                    });
                }
                network.nodes = [...nodes.values()];
                network.edges = edges.map(e => ({ id: e.id, from: e.start.id, to: e.end.id, distanceMeters: e.distanceMeters }));
            }
            function snap(clicked) {
                const nearest = network.nodes.map(n => ({ point: L.latLng(n.latitude, n.longitude), distance: map.distance(clicked, [n.latitude, n.longitude]), label: text("Snapped to node {0}", n.id), id: n.id }))
                    .filter(n => n.distance <= 3).sort((a, b) => a.distance - b.distance || a.id - b.id)[0];
                if (nearest) return nearest;
                const scale = Math.cos(clicked.lat * Math.PI / 180);
                const candidates = edges.map(edge => {
                    const dx = (edge.end.longitude - edge.start.longitude) * scale, dy = edge.end.latitude - edge.start.latitude;
                    const length = dx * dx + dy * dy;
                    const t = length ? Math.max(0, Math.min(1, (((clicked.lng - edge.start.longitude) * scale) * dx + (clicked.lat - edge.start.latitude) * dy) / length)) : 0;
                    const point = L.latLng(edge.start.latitude + t * dy, edge.start.longitude + t * (edge.end.longitude - edge.start.longitude));
                    return { point, distance: map.distance(clicked, point), label: text("Snapped to edge {0} — shared junction on save", edge.id), id: edge.id };
                }).filter(p => p.distance <= 3).sort((a, b) => a.distance - b.distance || a.id - b.id);
                return candidates[0] || { point: clicked, label: text("New endpoint (not snapped)") };
            }
            function showSnap(candidate) {
                snapPreview.clearLayers();
                if (snapStatus) snapStatus.textContent = candidate.label;
                if (candidate.distance !== undefined) L.circleMarker(candidate.point, { radius: 12, color: "#15803d", weight: 3, fillOpacity: .15, interactive: false }).addTo(snapPreview);
            }
            async function request(url, body) {
                const options = body === undefined ? {} : {
                    method: "POST", headers: { "Content-Type": "application/json", "RequestVerificationToken": editor.querySelector('input[name="__RequestVerificationToken"]').value },
                    body: JSON.stringify(body)
                };
                const response = await fetch(url, { ...options, credentials: "same-origin" });
                if (response.redirected) throw new Error("Your session expired or access was denied. Reload the page.");
                if (!response.ok) {
                    const error = await response.json().catch(() => null);
                    throw new Error(error?.message || "Walking paths could not be updated. Reload the page and try again.");
                }
                return response.headers.get("content-type")?.includes("application/json") ? response.json() : null;
            }
            map.on("overlayadd overlayremove", controls);
            if (editor) {
                clearValidation?.addEventListener("click", () => { resetValidation(); render(); controls(); });
                validate?.addEventListener("click", async () => {
                    if (busy || !ready) return;
                    busy = true; controls(); say("Checking saved walking network...");
                    try {
                        validation = await request(editor.dataset.validateUrl);
                        knownNodes = validation.components.flatMap(component => component.nodes);
                        validationResults.replaceChildren(); validationResults.hidden = false;
                        const summary = document.createElement("p");
                        summary.textContent = text("{0} active nodes, {1} active edges, {2} connected components. {3} No data was changed.",
                            validation.activeNodeCount, validation.activeEdgeCount, validation.components.length,
                            text(validation.isFullyConnected ? "The graph is fully connected." : validation.components.length ? "The graph is disconnected." : "The graph is empty."));
                        validationResults.append(summary);
                        for (const component of validation.components) {
                            const button = document.createElement("button"); button.type = "button"; button.className = "btn btn-sm btn-outline-secondary d-block mb-1";
                            button.style.borderLeft = "6px solid " + componentColor(component.id);
                            button.textContent = text("Component {0}: nodes [{1}]; edges [{2}]", component.id, component.nodes.map(n => n.id).join(", "), component.edgeIds.join(", ")) + (component.edgeIds.length === 0 ? " — " + text("ISOLATED NODE") : component.edgeIds.length === 1 ? " — " + text("single-edge component") : "");
                            button.addEventListener("click", () => map.fitBounds(component.nodes.map(n => [n.latitude, n.longitude]), { padding: [45, 45], maxZoom: 19 }));
                            validationResults.append(button);
                        }
                        if (validation.inactiveEndpointEdgeIds.length) {
                            const warning = document.createElement("p"); warning.textContent = text("Active edges excluded from routing because an endpoint is inactive: {0}", validation.inactiveEndpointEdgeIds.join(", ")); validationResults.append(warning);
                        }
                        map.addLayer(paths); render(); say("Validation complete. Select a component to locate it on the map.");
                    } catch (error) { say(error.message); }
                    finally { busy = false; controls(); }
                });
                edit.addEventListener("click", () => {
                    if (busy || !ready) return;
                    editing = !editing; clear();
                    element.classList.toggle("editing-walking-paths", editing);
                    element.dispatchEvent(new CustomEvent("campus:path-editing", { detail: editing }));
                    const pick = document.getElementById("finder-pick-location");
                    if (editing && pick?.getAttribute("aria-pressed") === "true") pick.click();
                    if (pick) pick.disabled = editing;
                    if (editing) map.addLayer(paths);
                    render(); controls(); say(editing ? "Click a start point, then an end point. Green rings show snapping within 3 meters to a node or edge. Crossings become shared junctions on save." : "Walking path editing is off.");
                });
                cancel.addEventListener("click", () => { if (busy) return; clear(); render(); controls(); say("Selection cancelled. Click a start point."); });
                toggle.addEventListener("click", () => { if (map.hasLayer(paths)) map.removeLayer(paths); else map.addLayer(paths); controls(); });
                map.on("mousemove", event => { if (editing && !busy) showSnap(snap(event.latlng)); });
                map.on("mouseout", () => snapPreview.clearLayers());
                map.on("click", event => {
                    if (!editing || busy) return;
                    if (points.length === 2 || selected !== null) clear();
                    map.addLayer(paths);
                    const clicked = event.latlng;
                    const candidate = snap(clicked), point = candidate.point;
                    showSnap(candidate);
                    if (points.length && map.distance(points[0], point) <= 3) { say("Choose an end point more than 3 meters from the start."); return; }
                    points.push(point);
                    L.circleMarker(point, { radius: 8, color: "#fff", weight: 3, fillColor: candidate.distance !== undefined ? "#15803d" : "#b45309", fillOpacity: 1, interactive: false }).addTo(preview);
                    if (points.length === 2) L.polyline(points, { color: "#b45309", weight: 4, dashArray: "8 6", interactive: false }).addTo(preview);
                    render(); controls(); say(points.length === 1 ? "Start selected. Click the end point." : "Preview ready. Save Segment to store this walking path.");
                });
                save.addEventListener("click", async () => {
                    if (busy || points.length !== 2) return;
                    busy = true; controls();
                    try {
                        const edge = await request(editor.dataset.createUrl, { startLatitude: points[0].lat, startLongitude: points[0].lng, endLatitude: points[1].lat, endLongitude: points[1].lng });
                        edges = edge.networkEdges || [...edges.filter(e => e.id !== edge.id), edge]; resetValidation(); clear(); render();
                        element.dispatchEvent(new CustomEvent("campus:paths-changed"));
                        say("Segment saved. Intersections use shared nodes. Validate Walking Network to check connectivity.");
                    } catch (error) { say(error.message); }
                    finally { busy = false; controls(); }
                });
                stairs?.addEventListener("click", async () => {
                    const edge = edges.find(e => e.id === selected);
                    if (busy || !edge) return;
                    busy = true; controls();
                    try {
                        await request(editor.dataset.stairsUrl + "?id=" + edge.id + "&isStairs=" + !edge.isStairs, {});
                        edge.isStairs = !edge.isStairs; render();
                        say(text(edge.isStairs ? "Includes stairs" : "Step-free"));
                        element.dispatchEvent(new CustomEvent("campus:paths-changed"));
                    } catch (error) { say(error.message); }
                    finally { busy = false; controls(); }
                });
                remove.addEventListener("click", async () => {
                    if (busy || selected === null || !window.confirm("Delete this walking segment? It will no longer be an active path.")) return;
                    busy = true; controls();
                    try {
                        await request(editor.dataset.deleteUrl + "?id=" + selected, {});
                        edges = edges.filter(e => e.id !== selected); resetValidation(); clear(); render(); say("Segment deleted. Shared nodes were preserved.");
                        element.dispatchEvent(new CustomEvent("campus:paths-changed"));
                    } catch (error) { say(error.message); }
                    finally { busy = false; controls(); }
                });
            }
            // Admin snapping also needs isolated active nodes, which public edge data omits.
            Promise.all([request(config.dataset.listUrl), editor?.dataset.validateUrl ? request(editor.dataset.validateUrl) : Promise.resolve(null)]).then(([data, snapshot]) => {
                edges = data; knownNodes = snapshot?.components.flatMap(component => component.nodes) || [];
                render(); ready = true; controls(); say(text("Walking paths loaded. Choose Edit Walking Paths to add or delete segments."));
                if (editor && new URLSearchParams(window.location.search).get("manageRoutes") === "true") { edit.click(); editor.scrollIntoView({ block: "start" }); }
            }).catch(() => {
                say("Walking paths could not load. Reload the page to retry. The campus map remains available.");
            });
        }
    };
})();
