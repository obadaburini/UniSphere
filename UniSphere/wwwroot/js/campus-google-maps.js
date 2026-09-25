window.appendCampusGoogleMapsActions = function (container, googleMaps, campusWalkingRouteUrl) {
    if (!container || (!googleMaps && !campusWalkingRouteUrl)) {
        return;
    }

    const wrapper = document.createElement("div");
    wrapper.className = "action-toolbar campus-destination-actions mt-2";

    if (googleMaps?.directionsUrl) {
        const directionsLink = document.createElement("a");
        directionsLink.href = googleMaps.directionsUrl;
        directionsLink.target = "_blank";
        directionsLink.rel = "noopener noreferrer";
        directionsLink.className = "btn btn-sm btn-link campus-external-link";
        directionsLink.textContent = "Google Maps directions";

        wrapper.appendChild(directionsLink);
    }

    if (googleMaps?.locationUrl) {
        const locationLink = document.createElement("a");
        locationLink.href = googleMaps.locationUrl;
        locationLink.target = "_blank";
        locationLink.rel = "noopener noreferrer";
        locationLink.className = "btn btn-sm btn-link campus-external-link";
        locationLink.textContent = "Open in Google Maps";

        wrapper.appendChild(locationLink);
    }

    if (campusWalkingRouteUrl) {
        const routeLink = document.createElement("a");
        routeLink.href = campusWalkingRouteUrl;
        routeLink.className = "btn btn-sm btn-primary";
        routeLink.textContent = "Navigate on Campus";
        wrapper.prepend(routeLink);
    }
    container.appendChild(wrapper);
};
