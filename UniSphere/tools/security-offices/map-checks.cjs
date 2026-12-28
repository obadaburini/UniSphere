const fs = require('node:fs'), path = require('node:path'), vm = require('node:vm'), assert = require('node:assert/strict');
const root = path.resolve(__dirname, '../..');
let checks = 0;
const check = (value, label) => { assert.ok(value, label); checks++; };
function fixture(selecting, lat = '', lng = '', available = true) {
    const state = { markers:[], removed:[], events:{}, dispatched:0, layerOptions:null };
    const elements = {
        Latitude:{ value:lat, dispatchEvent(){state.dispatched++;} }, Longitude:{value:lng,dispatchEvent(){state.dispatched++;}},
        'office-map-status':{textContent:''}
    };
    const center = { addEventListener(type, callback){state.center=callback;}, setAttribute(name){state.disabled=name;} };
    const element = { dataset:{latitude:lat,longitude:lng,officeName:'<img src=x onerror=alert(1)>'},hasAttribute:()=>selecting };
    elements[selecting ? 'security-office-picker' : 'security-office-location'] = element;
    const map = { setView(point){state.point=point;return this;},on(type,callback){state.events[type]=callback;},removeLayer(marker){state.removed.push(marker);},getCenter(){return {lat:32.059,lng:36.1559};} };
    const L = {
        map(){state.maps=(state.maps||0)+1;return map;},
        marker(point){const marker={point,addTo(){return this;},bindPopup(label){this.label=label;return this;},openPopup(){return this;}};state.markers.push(marker);return marker;}
    };
    const context = vm.createContext({document:{getElementById:id=>elements[id]||null,querySelector:()=>center,createElement:()=>({textContent:''})},window:{L:available?L:undefined,CampusMapLayers:{initialize(map,status,options){state.layerOptions=options;}}},L,Event:class{},Number});
    vm.runInContext(fs.readFileSync(path.join(root,'wwwroot/js/security-office-map.js'),'utf8'),context);
    return {state,elements};
}
let f = fixture(true);
check(f.state.markers.length===0,'No fabricated office coordinate on new form');
f.state.events.click({latlng:{lat:32.059123456789,lng:36.155987654321}});
check(f.elements.Latitude.value==='32.059123456789' && f.elements.Longitude.value==='36.155987654321','Picker preserves exact clicked coordinate');
check(f.state.markers.length===1 && f.state.dispatched===2,'Click shows marker and updates both fields');
f.state.events.click({latlng:{lat:32.06,lng:36.156}});
check(f.state.removed.length===1 && f.state.markers.length-f.state.removed.length===1,'Moving selection leaves only one marker');
f.state.center();check(f.elements.Latitude.value==='32.059','Keyboard map-center selection works');
f=fixture(true,'32.059','36.1559');check(f.state.markers.length===1,'Edit restores stored location');
f=fixture(false,'32.059123456789','36.155987654321');
check(f.state.maps===1 && f.state.markers.length===1 && !f.state.events.click,'Details has one read-only temporary marker');
check(f.state.layerOptions.satelliteOnly===true,'Office uses existing satellite map layer');
check(f.state.markers[0].label.textContent.startsWith('<img') && !('innerHTML' in f.state.markers[0].label),'Office name is popup text, never executable markup');
for(const coordinates of [['',''],['NaN','36'],['91','36'],['32','181']]) check(fixture(false,...coordinates).state.markers.length===0,'Invalid coordinates do not create a marker');
f=fixture(true,'','',false);check(f.state.disabled==='disabled' && f.elements['office-map-status'].textContent.includes('could not load'),'Map failure shows recovery message and disables picker action');
for(const file of ['wwwroot/js/campus-map.js','wwwroot/js/campus-finder.js','Services/CampusDirectory.cs','Services/CampusRoutingService.cs']) check(!fs.readFileSync(path.join(root,file),'utf8').includes('SecurityOffice'),'No office integration into general map/directory: '+file);
const catalog=JSON.parse(fs.readFileSync(path.join(root,'tools/security-office-translations.json'),'utf8'));
for(const [key,translation] of Object.entries(catalog)) check(/[\u0600-\u06ff]/.test(translation),'Arabic text exists: '+key);
const css=fs.readFileSync(path.join(root,'wwwroot/css/security-offices.css'),'utf8');
check(css.includes('var(--surface-2)') && css.includes('border-block') && css.includes('@media(max-width:575px)'),'Owned office chrome uses theme tokens, logical directions and mobile rules');
// Browser back/forward restoration must never enable submission when no office is available.
for (const unavailable of [true, false]) {
    const events = {}, formEvents = {};
    const button = {dataset:{officeUnavailable:String(unavailable)},disabled:unavailable};
    const image = {files:[],addEventListener(){}};
    const controls = {'[data-image-input]':image,'[data-file-name]':{},'[data-card-hint]':{},'[data-submit-report]':button,'[data-submit-spinner]':{},'[data-submit-text]':{},'[data-processing-status]':{}};
    const form = {querySelector:selector=>controls[selector]||null,querySelectorAll:()=>[],addEventListener:(type,fn)=>formEvents[type]=fn,removeAttribute(){},checkValidity:()=>true};
    const context = vm.createContext({document:{querySelectorAll:selector=>selector==='[data-report-form]'?[form]:[]},window:{addEventListener:(type,fn)=>events[type]=fn}});
    vm.runInContext(fs.readFileSync(path.join(root,'wwwroot/js/lost-and-found.js'),'utf8'),context);
    events.pageshow();
    check(button.disabled===unavailable,'pageshow respects office availability: '+unavailable);
    if (unavailable) { let prevented=false;formEvents.submit({preventDefault(){prevented=true;}});check(prevented,'Submission without an office stays blocked after page restoration'); }
}
console.log(`${checks} office map interaction, isolation and localization checks passed.`);
