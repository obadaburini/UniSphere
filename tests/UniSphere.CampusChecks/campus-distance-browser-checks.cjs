// Navigator regression checks: isolated DOM/API fixtures, production script, real Leaflet.
const fs=require('node:fs');const path=require('node:path');
module.exports=async({evaluate,check,delay})=>{
 const html='<select id="finder-where-to"><option value="">Choose</option></select><input id="navigator-room"><p id="navigator-room-result"></p><button id="navigator-start">Start Navigation</button><button id="finder-clear-selection"></button><button id="finder-recenter"></button><button id="finder-locate"></button><button id="finder-pick-location"></button><button id="finder-clear-location"></button><p id="finder-status"></p><div id="campus-finder-map" data-destination="building-9001" style="height:400px"></div><div id="finder-selection"></div>';
 await evaluate('document.body.innerHTML='+JSON.stringify(html));
 const fixtures=[{key:'building-9001',buildingId:9001,name:'مبنى الفاروق',code:'أ / ب',services:'كلية الآداب · كلية تكنولوجيا المعلومات',latitude:32.060526,longitude:36.156108},{key:'building-9002',buildingId:9002,name:'مبنى الخوارزمي',code:'د / هـ',services:'كلية التمريض · كلية الصيدلة · كلية العلوم',latitude:32.058942,longitude:36.155241},{key:'building-9003',buildingId:9003,name:'Unpositioned',code:'X',latitude:null,longitude:null}];
 await evaluate('window.distanceFixtures='+JSON.stringify(fixtures)+';window.auditOriginalMap=L.map;L.map=(...args)=>window.auditMap=window.auditOriginalMap(...args);window.locationCalls=0;Object.defineProperty(navigator,"geolocation",{configurable:true,value:{getCurrentPosition(success,error){window.locationCalls++;window.locationSuccess=success;window.locationFailure=error;}}});window.fetch=async url=>({ok:true,json:async()=>url.includes("Markers")?distanceFixtures:distanceFixtures[0]});void 0');
 await evaluate(fs.readFileSync(path.resolve(__dirname,'../../UniSphere/wwwroot/js/campus-finder.js'),'utf8'));await delay(150);
 check(await evaluate('locationCalls===0 && document.getElementById("finder-where-to").value==="building-9001" && auditMap.getCenter().equals([32.060526,36.156108])'),'Directory preselects Farouq and focuses its verified point without requesting location');
 check(await evaluate('document.querySelectorAll("#finder-where-to option").length===4'),'One destination per physical building, no faculty duplicates');
 await evaluate('document.getElementById("finder-where-to").value="building-9002";document.getElementById("finder-where-to").dispatchEvent(new Event("change"));document.getElementById("navigator-room").value="205";document.getElementById("navigator-room").dispatchEvent(new Event("input"));');
 await delay(400);
 check(await evaluate('document.getElementById("navigator-room-result").textContent.includes("Room 205 · Second Floor") && auditMap.distance(auditMap.getCenter(),[32.058942,36.155241]) < 2'),'Khwarizmi 205 derives Second Floor and keeps building coordinates');
 for(const [value,label] of [['0','Ground Floor'],['99','Ground Floor'],['100','First Floor'],['199','First Floor'],['٢٠٥','Second Floor'],['315','Third Floor'],['9999','Floor 99']]){
  await evaluate('document.getElementById("navigator-room").value='+JSON.stringify(value)+';document.getElementById("navigator-room").dispatchEvent(new Event("input"));');
  check(await evaluate('document.getElementById("navigator-room-result").textContent.includes('+JSON.stringify(label)+')'),'Floor convention '+value);
 }
 for(const invalid of ['-1','2.5','1e2','abc']){await evaluate('document.getElementById("navigator-room").value='+JSON.stringify(invalid)+';document.getElementById("navigator-room").dispatchEvent(new Event("input"));');check(await evaluate('!document.getElementById("navigator-room").checkValidity()'),'Reject invalid room '+invalid);}
 await evaluate('document.getElementById("navigator-room").value="";document.getElementById("navigator-room").dispatchEvent(new Event("input"));document.getElementById("navigator-start").click();');
 check(await evaluate('document.getElementById("navigator-room-result").hidden && document.getElementById("finder-status").textContent.includes("starting point")'),'Empty room supports normal building navigation and missing origin has guidance');
 await evaluate('document.getElementById("finder-locate").click();locationFailure({code:1});');
 check(await evaluate('document.getElementById("finder-status").textContent.includes("permission was denied") && !document.getElementById("finder-pick-location").disabled'),'Denied location leaves manual starting point available');
 await evaluate('document.getElementById("finder-pick-location").click();auditMap.fire("click",{latlng:L.latLng(32.059,36.15)});window.starts=0;document.getElementById("campus-finder-map").addEventListener("campus:start",()=>starts++);document.getElementById("navigator-start").click();');
 check(await evaluate('starts===1 && CampusLocation.get().latitude===32.059 && document.querySelectorAll(".finder-user-marker").length===1'),'Manual origin and explicit Start Navigation work with room empty');
 await evaluate('document.getElementById("finder-locate").click();document.getElementById("finder-pick-location").click();auditMap.fire("click",{latlng:L.latLng(32.061,36.15)});locationSuccess({coords:{latitude:31,longitude:35}});');
 check(await evaluate('CampusLocation.get().latitude===32.061'),'Late GPS response cannot replace a newer manual origin');
 check(await evaluate('!document.querySelector("a[target=_blank]") && !document.querySelector("#campus-finder-search")'),'No external handoff or duplicate search');
 await evaluate('document.getElementById("finder-where-to").value="building-9003";document.getElementById("finder-where-to").dispatchEvent(new Event("change"));document.getElementById("navigator-start").click();');
 check(await evaluate('starts===1 && document.getElementById("finder-status").textContent.includes("no verified")'),'Unpositioned building remains selectable without inventing a route');
};
