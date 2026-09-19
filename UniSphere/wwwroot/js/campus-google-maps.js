(() => {
    "use strict";
    window.appendCampusGoogleMapsActions = (container, links) => {
        if (!links) {
            const message = document.createElement("p"); message.className = "small text-secondary mt-3";
            message.textContent = "This building has not been positioned on the campus map yet.";
            container.append(message); return;
        }
        const actions = document.createElement("div"); actions.className = "action-toolbar mt-3";
        for (const [url, label, icon, style] of [
            [links.directionsUrl, "Get Directions", "bi-signpost-2", "btn-primary"],
            [links.locationUrl, "Open in Google Maps", "bi-box-arrow-up-right", "btn-outline-primary"]
        ]) {
            const link = document.createElement("a"); link.href = url; link.target = "_blank";
            link.rel = "noopener noreferrer"; link.className = "btn " + style;
            const glyph = document.createElement("i"); glyph.className = "bi " + icon; glyph.setAttribute("aria-hidden", "true");
            const hint = document.createElement("span"); hint.className = "visually-hidden"; hint.textContent = " (opens in a new tab)";
            link.append(glyph, " " + label, hint); actions.append(link);
        }
        const note = document.createElement("p"); note.className = "small text-secondary mt-2";
        note.textContent = "Google Maps opens the building location, not an individual room.";
        container.append(actions, note);
    };
})();
