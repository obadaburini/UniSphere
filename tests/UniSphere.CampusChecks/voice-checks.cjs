// No microphone or network required: real guidance module with a deterministic speech boundary.
const fs=require('node:fs'),vm=require('node:vm'),assert=require('node:assert/strict'),path=require('node:path');
let checks=0;const check=(ok,name)=>{assert.ok(ok,name);checks++;console.log('PASS '+name)};
const xml=fs.readFileSync(path.join(__dirname,'../../UniSphere/Resources/SharedResource.ar.resx'),'utf8');
const arabic=new Map([...xml.matchAll(/<data name="([^"]+)"[^>]*>\s*<value>([\s\S]*?)<\/value>/g)].map(m=>[m[1],m[2]]));
for(const key of ['Turn right. Continue for {0}.','Turn left. Continue for {0}.','Turn around. Continue for {0}.','Then turn right.','Then turn left.','Then turn around.'])check(/[\u0600-\u06ff]/.test(arabic.get(key))&&!arabic.get(key).includes('???'),'UTF-8 Arabic voice resource: '+key);
for(const lang of ['en','ar']){
 let now=10000,cancelled=0;const utterances=[],events={};
 const button={disabled:false,attrs:{},children:{span:{},i:{}},setAttribute(k,v){this.attrs[k]=v},querySelector(k){return this.children[k]},addEventListener(k,f){events[k]=f}};
 const context={console,Set,Math,Date:{now:()=>now},localStorage:{getItem:()=>null,setItem(){}},SpeechSynthesisUtterance:function(text){this.text=text},document:{hidden:false,documentElement:{lang},getElementById:()=>({textContent:JSON.stringify({en:{},ar:Object.fromEntries(arabic)})}),addEventListener(){}},window:{addEventListener(){},speechSynthesis:{cancel(){cancelled++},speak(u){utterances.push(u)},getVoices:()=>[{lang:'en-US'},{lang:'ar-SA'}]},uiText:(s,...args)=>(lang==='ar'?(arabic.get(s)||s):s).replace(/\{(\d+)\}/g,(m,i)=>args[i]??m)}};
 vm.createContext(context);vm.runInContext(fs.readFileSync(path.join(__dirname,'../../UniSphere/wwwroot/js/campus-voice.js'),'utf8'),context);
 const voice=context.window.CampusVoice,points=[[32,36],[32.001,36],[32.001,36.001],[32.002,36.001]],lengths=[0,111,205,316],steps=[{startDistanceMeters:0,distanceMeters:111,maneuver:"continue",heading:"north"},{startDistanceMeters:111,distanceMeters:94,maneuver:"right",heading:"east"},{startDistanceMeters:205,distanceMeters:111,maneuver:"left",heading:"north"}];
 voice.initialize(button,{});voice.begin(points,lengths,false,steps);voice.update(80,false);check(utterances.length===0,lang+' disabled means silent');
 events.click();check(button.attrs['aria-pressed']==='true',lang+' opt in');now+=6000;voice.begin(points,lengths,false,steps);
 check(utterances.at(-1).lang===(lang==='ar'?'ar-SA':'en-US')&&utterances.at(-1).voice.lang.startsWith(lang),lang+' speech language/voice matches site');
 check(utterances.at(-1).text.includes(new Intl.NumberFormat(lang).format(316)),lang+' route summary speaks routed total 316 meters');
 check(utterances.at(-1).text.includes(lang==='ar'?arabic.get('Then turn right.'):'Then turn right.'),lang+' first step previews next routed turn');
 check(lang==='en'||/[\u0600-\u06ff]/.test(utterances.at(-1).text),'Arabic resources provide actual Arabic speech');
 now+=6000;voice.update(111,false);check(utterances.at(-1).text.startsWith(lang==='ar'?arabic.get('Turn right. Continue for {0}.').replace('{0}',arabic.get('{0} meters').replace('{0}',new Intl.NumberFormat('ar').format(94))):'Turn right. Continue for 94 meters.'),lang+' right turn uses routed step distance');
 let count=utterances.length;for(let i=0;i<50;i++){now+=1000;voice.update(112,false)}check(utterances.length===count,lang+' no repeated GPS speech');
 now+=6000;voice.update(205,false);check(utterances.at(-1).text===(lang==='ar'?arabic.get('Turn left. Continue for {0}.').replace('{0}',arabic.get('{0} meters').replace('{0}',new Intl.NumberFormat('ar').format(111))):'Turn left. Continue for 111 meters.'),lang+' subsequent left turn');
 voice.offRoute();count=utterances.length;for(let i=0;i<20;i++){now+=1000;voice.offRoute()}check(utterances.length===count,lang+' one off-route warning per event');
 voice.begin(points,lengths,true,steps);check(utterances.length===count,lang+' automatic reroute does not repeat warning');
 voice.update(180,false);count=utterances.length;now+=6000;voice.offRoute();check(utterances.length===count+1,lang+' a new off-route episode can speak');
 voice.update(316,true);count=utterances.length;voice.update(316,true);voice.update(316,true);check(utterances.length===count,lang+' arrival spoken once');
 check(utterances.at(-1).text===(lang==='ar'?arabic.get('You have arrived at your destination'):'You have arrived at your destination'),lang+' localized arrival');
 events.click();count=utterances.length;now+=6000;voice.begin(points,lengths,false,steps);voice.offRoute();voice.update(316,true);check(utterances.length===count&&button.attrs['aria-pressed']==='false'&&cancelled>0,lang+' mute cancels speech and remains silent');
 events.click();context.document.hidden=true;count=utterances.length;voice.begin(points,lengths,false,steps);voice.offRoute();check(utterances.length===count,lang+' background page is silent');
}
// Exercise a stale English global translator, as well as late/mobile voice lists.
for(const initialVoices of [[],[{lang:'en-US'}]]) {
 let now=10000,voices=initialVoices;const utterances=[],events={},feedback={};
 const button={setAttribute(){},querySelector(){return {}},addEventListener(k,f){events[k]=f}};
 const document={hidden:false,documentElement:{lang:'en'},addEventListener(){},
  getElementById:()=>({textContent:JSON.stringify({en:{},ar:Object.fromEntries(arabic)})})};
 const context={document,localStorage:{getItem:()=>null,setItem(){}},Date:{now:()=>now},
  SpeechSynthesisUtterance:function(text){this.text=text},window:{uiText:key=>key,addEventListener(){},
   speechSynthesis:{cancel(){},getVoices:()=>voices,speak:u=>utterances.push(u)}}};
 vm.createContext(context);vm.runInContext(fs.readFileSync(path.join(__dirname,'../../UniSphere/wwwroot/js/campus-voice.js'),'utf8'),context);
 const voice=context.window.CampusVoice;
 voice.initialize(button,feedback);events.click();
 document.documentElement.lang='AR-jo';now+=6000;
 voice.begin([[32,36],[32.001,36]],[0,110],false,[{startDistanceMeters:0,distanceMeters:110,maneuver:"continue",heading:"north"}]);
 check(utterances.at(-1).text.includes(arabic.get('north')) && utterances.at(-1).text.includes(new Intl.NumberFormat('ar').format(110)),'language switch overrides stale English translator');
 check(utterances.at(-1).lang==='ar-JO'&&!utterances.at(-1).voice,'missing Arabic voice retains Arabic locale without English voice');
 check(feedback.textContent===arabic.get('Voice is unavailable. Follow the visual directions.'),'missing voice has Arabic visual fallback');
 voices=[{lang:'en-US'},{lang:'ar-SA'},{lang:'ar-JO'}];
 voice.offRoute();
 check(utterances.at(-1).voice===voices[2]&&utterances.at(-1).text===arabic.get('You are off route. Recalculating route.'),'late voice list prefers exact Arabic locale');
 check(feedback.textContent==='','available voice clears limitation');
 document.documentElement.lang='en';voice.update(110,true);
 check(utterances.at(-1).lang==='en-US'&&utterances.at(-1).text==='You have arrived at your destination','switch back resolves English text and voice');
 document.documentElement.lang='ar';now+=6000;voice.begin([[0,0],[0.00001,0]],[0,1],false,[{startDistanceMeters:0,distanceMeters:1,maneuver:"continue",heading:"north"}]);
 check(utterances.at(-1).text.includes(arabic.get('north')),'short route speaks Arabic straight instruction');
 utterances.at(-1).onerror({error:'language-unavailable'});
 check(feedback.textContent===arabic.get('Voice is unavailable. Follow the visual directions.'),'speech engine error is localized');
 for(const [points,key] of [[[[0,0],[0.001,0],[0.001,0.001]],'Turn right'],[[[0,0],[0.001,0],[0.001,-0.001]],'Turn left']]){
  voice.begin(points,[0,111,222],true,[{startDistanceMeters:0,distanceMeters:111,maneuver:"continue",heading:"north"},{startDistanceMeters:111,distanceMeters:111,maneuver:key === "Turn right" ? "right" : "left",heading:"east"}]);now+=6000;voice.update(111,false);
  check(utterances.at(-1).text.includes(arabic.get(key==='Turn right'?'Turn right. Continue for {0}.':'Turn left. Continue for {0}.').split('{0}')[0]),'immediate '+key+' is Arabic');
 }
}
console.log(checks+' voice checks passed. Real installed voices still require device testing.');
