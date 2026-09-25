const fs = require('node:fs');
const path = require('node:path');

module.exports = async ({ evaluate, check, delay }) => {
    const html = '<form id="campus-finder-search"><input id="map-search"><button>Search</button></form><div id="map-results"></div><button id="finder-recenter">Recenter</button><button id="finder-locate">My Location</button><button id="finder-pick-location">Set My Location</button><button id="finder-clear-location" hidden>Clear</button><p id="finder-status"></p><div id="campus-finder-map" data-destination="building-9001" style="height:400px"></div><div id="finder-selection" hidden></div>';
    await evaluate('document.body.innerHTML=' + JSON.stringify(html));
    const fixtures = [
        {key:'building-9001',buildingId:9001,name:'Building One',code:'ل',category:'Academic',services:'Engineering',latitude:32.06,longitude:36.15,url:'/Campus/Building/9001'},
        {key:'building-9002',buildingId:9002,name:'Building Two',code:'ت',category:'Academic',services:'Sciences',latitude:32.062,longitude:36.15,url:'/Campus/Building/9002'},
        {key:'building-9003',buildingId:9003,name:'Unpositioned',code:'ص',category:'Academic',services:'Media',latitude:null,longitude:null,url:'/Campus/Building/9003'},
        {key:'room-9004',buildingId:9002,name:'105 · Registered room',code:'ت',category:'Room',services:'Building Two · First Floor',latitude:32.062,longitude:36.15,url:'/Campus/Location/9004'}
    ];
    await evaluate('window.distanceFixtures=' + JSON.stringify(fixtures) + ';window.auditOriginalMap=L.map;L.map=(...args)=>window.auditMap=window.auditOriginalMap(...args);window.locationCalls=0;Object.defineProperty(navigator,"geolocation",{configurable:true,value:{getCurrentPosition(success,error){window.locationCalls++;window.locationSuccess=success;window.locationFailure=error;}}});window.fetch=async url=>({ok:true,json:async()=>url.includes("Markers")?window.distanceFixtures.slice(0,2):url.includes("Destination")?window.distanceFixtures[0]:window.distanceFixtures.slice(1)});void 0');
    await evaluate(fs.readFileSync(path.resolve(__dirname,'../../UniSphere/wwwroot/js/campus-finder.js'),'utf8'));
    await delay(100);
    check(await evaluate('window.locationCalls===0 && document.getElementById("finder-distance-panel").textContent.includes("Set your location")'), 'Location requires explicit user action');
    await evaluate('document.getElementById("finder-pick-location").click();window.auditMap.fire("click",{latlng:L.latLng(32.059,36.15)});void 0');
    check(await evaluate('document.querySelectorAll(".finder-user-marker").length===1 && document.querySelectorAll(".finder-distance-line").length===1 && document.getElementById("finder-distance-panel").textContent.includes("111 meters")'), 'Manual location draws a user marker and correct straight-line distance');
    check(await evaluate('document.querySelector(".finder-distance-overlay").textContent===document.getElementById("finder-distance-panel").textContent && document.querySelector(".finder-distance-overlay").textContent.includes("~ 2 minutes")'), 'Distance and estimated walking time match in map overlay and information panel');
    await evaluate('document.getElementById("map-search").value="fixture";document.getElementById("campus-finder-search").requestSubmit()'); await delay(50);
    await evaluate('document.querySelectorAll("#map-results button")[0].click()');
    check(await evaluate('document.getElementById("finder-distance-panel").textContent.includes("334 meters") && document.querySelectorAll(".finder-distance-line").length===1'), 'Selecting another building replaces the line and updates distance');
    await evaluate('document.getElementById("finder-pick-location").click();window.auditMap.fire("click",{latlng:L.latLng(32.061,36.15)});void 0');
    check(await evaluate('document.getElementById("finder-distance-panel").textContent.includes("111 meters")'), 'Moving the user location recalculates distance');
    await evaluate('document.querySelectorAll("#map-results button")[2].click()');
    check(await evaluate('document.querySelector("#finder-selection a").textContent==="View Room" && document.getElementById("finder-distance-panel").textContent.includes("111 meters")'), 'Room selection uses its building coordinates and retains the room details link');
    await evaluate('document.querySelectorAll("#map-results button")[1].click()');
    check(await evaluate('document.querySelectorAll(".finder-distance-line").length===0 && document.querySelector(".finder-distance-overlay").hidden && document.getElementById("finder-distance-panel").textContent.includes("unavailable")'), 'Unpositioned building clears old distance and never invents coordinates');
    await evaluate('document.getElementById("finder-locate").click();window.locationFailure({code:1})');
    check(await evaluate('document.getElementById("finder-status").textContent.includes("Location permission was denied") && document.getElementById("finder-status").textContent.includes("Use My Location again") && !document.getElementById("finder-locate").disabled'), 'Location permission denial explains how to retry');
    await evaluate('document.querySelectorAll("#map-results button")[0].click();document.getElementById("finder-locate").click();window.locationSuccess({coords:{latitude:32.06,longitude:36.15}})');
    check(await evaluate('document.getElementById("finder-distance-panel").textContent.includes("222 meters")'), 'Browser location success recalculates the selected building distance');
    await evaluate('document.getElementById("finder-locate").click();document.getElementById("finder-pick-location").click();window.auditMap.fire("click",{latlng:L.latLng(32.061,36.15)});window.locationSuccess({coords:{latitude:31,longitude:35}});void 0');
    check(await evaluate('document.getElementById("finder-distance-panel").textContent.includes("111 meters")'), 'Late browser location response cannot override a newer manual selection');
    await evaluate('document.getElementById("finder-clear-location").click()');
    check(await evaluate('document.querySelectorAll(".finder-distance-line,.finder-user-marker").length===0 && document.querySelector(".finder-distance-overlay").hidden'), 'Clear location removes the marker, line, and distance overlay');
    await evaluate('L.map=window.auditOriginalMap;void 0');
};
