// Campus Finder replaces the visible routing workflow; reusable indoor scripts are checked separately.
module.exports = async ({call, evaluate, check, delay, base}) => {
    await call("Page.navigate", {url: base + "/Campus/Map"}); await delay(1500);
    check(await evaluate("typeof L !== 'undefined' && document.querySelector('#campus-finder-map .leaflet-pane') !== null"), "Campus Finder opens the Zarqa campus map");
    check(await evaluate("!document.querySelector('[name=StartNodeId]') && !document.querySelector('[name=DestinationNodeId]')"), "Campus map has no From / To routing workflow");
    await evaluate("document.getElementById('map-search').value='Pharmacy';document.getElementById('campus-finder-search').requestSubmit()"); await delay(650);
    check(await evaluate("document.querySelectorAll('#map-results button').length > 0"), "Map search finds Pharmacy building");
    await evaluate("document.querySelector('#map-results button').click()");
    check(await evaluate("!document.getElementById('finder-selection').hidden && document.querySelector('#finder-selection a').getAttribute('href').startsWith('/Campus/Building/')"), "Search selection links to a real building");
    // Start fixtures in a fresh document so the previous navigation page's window
    // location listeners cannot update elements belonging to the fixture.
    await call("Page.navigate", {url: base + "/Campus"}); await delay(1000);
    await require('./campus-distance-browser-checks.cjs')({evaluate,check,delay});
    // Isolated DOM fixture uses real Leaflet and the production picker; it does not save coordinates.
    await evaluate("document.body.innerHTML='<div id=\"building-location-picker\" style=\"height:300px\"></div><input id=\"Latitude\" value=\"32.05903\"><input id=\"Longitude\" value=\"36.1559\"><p id=\"picker-status\"></p><button id=\"clear-building-location\">Clear</button>';window.originalMap=L.map;L.map=(...args)=>window.pickerTestMap=window.originalMap(...args)");
    await evaluate(require('node:fs').readFileSync(require('node:path').resolve(__dirname,'../../UniSphere/wwwroot/js/building-location-picker.js'),'utf8'));
    check(await evaluate("document.querySelectorAll('.leaflet-marker-icon').length===1"), "Coordinate picker loads stored coordinates");
    await evaluate("window.pickerTestMap.fire('click',{latlng:L.latLng(32.0601234,36.1545678)});void 0");
    check(await evaluate("document.getElementById('Latitude').value==='32.0601234' && document.getElementById('Longitude').value==='36.1545678' && document.getElementById('picker-status').textContent.includes('Save Changes')"), "Map click populates both building coordinates");
    await evaluate("document.getElementById('clear-building-location').click()");
    check(await evaluate("document.getElementById('Latitude').value==='' && document.getElementById('Longitude').value==='' && document.querySelectorAll('.leaflet-marker-icon').length===0"), "Coordinate picker clears both fields and marker");
    for (const [code, number, floor] of [['أ','105','First Floor'],['ب','205','Second Floor'],['د','305','Third Floor'],['هـ','101','First Floor'],['ل','207','Second Floor'],['ق','315','Third Floor'],['ط','105','First Floor']]) {
        await call("Page.navigate", {url:base+'/Campus/FindRoom?code='+encodeURIComponent(code)+'&roomNumber='+number}); await delay(300);
        check(await evaluate("document.body.textContent.includes("+JSON.stringify(floor)+") && document.body.textContent.includes('Room "+number+"') && document.querySelector('a[href*=\"destination=building-\"]') !== null"), 'Room Finder browser result: '+code+' + '+number);
    }
    if (process.env.UNISPHERE_CAMPUS_ONLY !== '1') {
        await call("Page.navigate", {url:base+'/Home/LostFound'}); await delay(300);
        check(await evaluate("document.querySelector('h1').textContent === 'Lost & Found' && document.body.textContent.includes('COMING SOON') && !document.querySelector('main form')"), "Lost & Found is Coming Soon without fake forms");
    }
};
