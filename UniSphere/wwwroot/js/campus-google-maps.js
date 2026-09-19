window.appendCampusGoogleMapsActions = function (container, googleMaps) {
    if (!container || !googleMaps) {
        return;
    }

    const wrapper = document.createElement("div");
    wrapper.className = "action-toolbar mt-3";

    if (googleMaps.directionsUrl) {
        const directionsLink = document.createElement("a");
        directionsLink.href = googleMaps.directionsUrl;
        directionsLink.target = "_blank";
        directionsLink.rel = "noopener noreferrer";
        directionsLink.className = "btn btn-primary";
        directionsLink.textContent = "Get Directions";

        wrapper.appendChild(directionsLink);
    }

    if (googleMaps.locationUrl) {
        const locationLink = document.createElement("a");
        locationLink.href = googleMaps.locationUrl;
        locationLink.target = "_blank";
        locationLink.rel = "noopener noreferrer";
        locationLink.className = "btn btn-outline-primary";
        locationLink.textContent = "Open in Google Maps";

        wrapper.appendChild(locationLink);
    }

    container.appendChild(wrapper);
};