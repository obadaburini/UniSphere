const {readFileSync}=require('node:fs'),vm=require('node:vm'),assert=require('node:assert/strict');
const script=readFileSync('wwwroot/js/site-navigation.js','utf8'),key='unisphere:get-trail';
let count=0;
function run({url='/Maintenance/Create',referrer='',trail=[],method='GET',fallback='/Maintenance',button=false,storageBroken=false}={}){
 const stored=new Map([[key,JSON.stringify(trail)]]),listeners={},assigned=[];
 class Anchor{}; class Form{};
 const link=button?{}:new Anchor();link.dataset={backFallback:button?fallback:undefined};link.getAttribute=()=>fallback;link.addEventListener=(name,fn)=>listeners[name]=fn;
 const location=new URL(url,'https://campus.example');location.assign=value=>assigned.push(value);
 const context={URL,location,HTMLAnchorElement:Anchor,HTMLFormElement:Form,queueMicrotask,confirm:()=>true,
 document:{referrer,body:{dataset:{requestMethod:method,unsavedWarning:'Leave?'}},addEventListener(){},querySelectorAll(selector){return selector==='[data-site-back]'?[link]:[];}},
 window:{addEventListener(){}},sessionStorage:{getItem:k=>{if(storageBroken)throw Error();return stored.get(k);},setItem:(k,v)=>{if(storageBroken)throw Error();stored.set(k,v);},removeItem:k=>stored.delete(k)}};
 vm.runInNewContext(script,context);
 const click=()=>{let prevented=false;listeners.click?.({button:0,preventDefault(){prevented=true;}});return prevented;};
 return {link,click,stored,assigned};
}
function test(name,options,expected){const r=run(options);assert.equal(r.link.href,expected,name);r.click();count++;console.log('PASS: '+name);return r;}
test('Previous internal GET including filters',{referrer:'https://campus.example/LostAndFound?filter=mine',trail:['/LostAndFound?filter=mine']},'/LostAndFound?filter=mine');
test('Direct entry ignores stale trail',{trail:['/Admin/Users']},'/Maintenance');
test('External referrer uses section fallback',{referrer:'https://outside.example',trail:['/Admin/Users']},'/Maintenance');
test('Login cannot become back destination',{referrer:'https://campus.example/Account/Login',trail:['/Account/Login']},'/Maintenance');
test('POST response does not add POST URL',{url:'/Maintenance/Create',method:'POST',referrer:'https://campus.example/Maintenance/Create',trail:['/Maintenance','/Maintenance/Create']},'/Maintenance');
test('Unrecorded POST referrer is never used',{referrer:'https://campus.example/UnknownPost',trail:['/Maintenance']},'/Maintenance');
test('Refresh retains preceding GET',{referrer:'https://campus.example/Maintenance/Create',trail:['/Campus/Directory','/Maintenance/Create']},'/Campus/Directory');
test('Actual referrer wins over stale tab tail',{referrer:'https://campus.example/Campus/Directory',trail:['/Campus/Directory','/Admin/Users']},'/Campus/Directory');
test('External fallback is rejected',{fallback:'https://outside.example/'},'/');
test('Protocol relative fallback is rejected',{fallback:'//outside.example/'},'/');
test('Storage unavailable still uses fallback',{storageBroken:true},'/Maintenance');
const b=run({url:'/Account/AccessDenied',button:true,fallback:'/',referrer:'https://campus.example/Campus/Directory',trail:['/Campus/Directory']});assert.equal(b.click(),true);assert.deepEqual(b.assigned,['/Campus/Directory']);count++;console.log('PASS: Original access-denied button navigates safely using GET');
const auth=run({url:'/Account/Login',trail:['/Admin/Users']});assert.equal(auth.stored.has(key),false);count++;console.log('PASS: Authentication clears previous session trail');
console.log('All '+count+' navigation behavior checks passed.');
