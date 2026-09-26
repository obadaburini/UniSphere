(() => {
    "use strict";
    const text = window.uiText || (key => key);
    const icons = ["box-arrow-in-right", "dash", "signpost-split", "door-open", "chevron-double-up", "arrows-vertical", "box-arrow-right"];
    const types = [text("Entrance"), text("Hallway"), text("Junction"), text("Room"), text("Stairs"), text("Elevator"), text("Exit")];
    document.querySelectorAll(".floor-viewer").forEach(viewer => {
        const data = viewer.querySelector(".floor-node-data");
        if (!data) return;
        const nodes = JSON.parse(data.textContent);
        const layer = viewer.querySelector(".floor-node-layer");
        const image = viewer.querySelector(".floor-plan-image");
        const info = viewer.querySelector(".floor-selected-info");
        const route = document.querySelector('.floor-route-form[data-viewer-id="' + viewer.id + '"]');
        const buttons = new Map();
        nodes.forEach(n => {
            if (!Number.isFinite(n.X) || !Number.isFinite(n.Y) || n.X < 0 || n.X > 1 || n.Y < 0 || n.Y > 1) return;
            const button = document.createElement("button");
            button.type = "button";
            button.className = "floor-node node-type-" + n.NodeType;
            button.dataset.nodeId = n.Id;
            button.style.left = (n.X * 100) + "%"; button.style.top = (n.Y * 100) + "%";
            button.title = n.Label + " - " + (types[n.NodeType] || text("Point"));
            button.setAttribute("aria-label", button.title);
            const icon = document.createElement("i"); icon.className = "bi bi-" + (icons[n.NodeType] || "geo-alt"); icon.setAttribute("aria-hidden", "true");
            button.append(icon);
            button.addEventListener("click", () => {
                buttons.forEach(b => { b.classList.remove("selected"); b.setAttribute("aria-pressed", "false"); });
                button.classList.add("selected"); button.setAttribute("aria-pressed", "true");
                info.textContent = n.Label + " - " + (types[n.NodeType] || text("Point"));
                if (route) {
                    const select = route.querySelector(n.NodeType === 3 ? "[name=DestinationNodeId]" : "[name=StartNodeId]");
                    if ([...select.options].some(option => option.value === String(n.Id))) {
                        select.value = n.Id; select.dispatchEvent(new Event("change", { bubbles: true }));
                    }
                }
            });
            button.setAttribute("aria-pressed", "false");
            if (String(n.Id) === viewer.dataset.selectedNode) { button.classList.add("selected"); button.setAttribute("aria-pressed", "true"); info.textContent = n.Label; }
            layer.append(button); buttons.set(n.Id, button);
        });
        function imageFailed() {
            layer.hidden = true; viewer.querySelector(".floor-route-layer").hidden = true;
            viewer.querySelector(".floor-image-status").textContent = text("This floor plan image could not load. The room directory is still available.");
            if (route) { route.querySelector("button[type=submit]").disabled = true; }
        }
        image.addEventListener("error", imageFailed);
        if (image.complete && image.naturalWidth === 0) imageFailed();
        if (!route) return;
        const status = route.querySelector(".route-status");
        const steps = route.querySelector(".route-steps");
        const submit = route.querySelector("button[type=submit]");
        const line = viewer.querySelector(".floor-route-line");
        let request, version = 0;
        const clearRoute = () => {
            line.setAttribute("points", ""); steps.replaceChildren(); steps.hidden = true;
            buttons.forEach(b => b.classList.remove("on-route", "route-start", "route-destination"));
        };
        route.addEventListener("change", () => {
            version++; request?.abort(); clearRoute(); status.textContent = ""; submit.disabled = image.naturalWidth === 0;
        });
        route.addEventListener("submit", async event => {
            event.preventDefault();
            if (!route.reportValidity()) return;
            request?.abort(); request = new AbortController(); const current = ++version;
            clearRoute(); submit.disabled = true; status.textContent = text("Finding a route...");
            try {
                const response = await fetch(route.action, { method: "POST", body: new FormData(route), signal: request.signal, headers: { Accept: "application/json" } });
                if (!response.headers.get("content-type")?.includes("application/json")) throw new Error(text("The route could not be loaded. Refresh the page and try again."));
                const result = await response.json();
                if (version !== current) return;
                if (!response.ok) throw new Error(result.message || text("Check your starting point and destination."));
                status.textContent = result.message;
                if (!result.success) return;
                if (!result.nodes.every(n => buttons.has(n.id) && Number.isFinite(n.x) && Number.isFinite(n.y) && n.x >= 0 && n.x <= 1 && n.y >= 0 && n.y <= 1)) throw new Error(text("This route is no longer available on the current floor plan. Refresh the page."));
                line.setAttribute("points", result.nodes.map(n => (n.x * 1000) + "," + (n.y * 1000)).join(" "));
                result.nodes.forEach((n, i) => {
                    const button = buttons.get(n.id); button.classList.add("on-route");
                    if (i === 0) button.classList.add("route-start");
                    if (i === result.nodes.length - 1) button.classList.add("route-destination");
                    const li = document.createElement("li"); li.textContent = n.name + (i === 0 ? text(" (start)") : "") + (i === result.nodes.length - 1 ? text(" (destination)") : ""); steps.append(li);
                });
                steps.hidden = false;
                status.textContent += text(" Start: green. Destination: orange. Path: teal.");
            } catch (error) {
                if (error.name !== "AbortError" && version === current) { clearRoute(); status.textContent = error.message || text("The route could not be loaded. Please try again."); }
            } finally { if (version === current) submit.disabled = image.naturalWidth === 0; }
        });
    });
})();
