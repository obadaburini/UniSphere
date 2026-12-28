window.campusGoogleReady = () => window.dispatchEvent(new Event("campus:google-ready"));
window.gm_authFailure = () => window.dispatchEvent(new Event("campus:google-unavailable"));
