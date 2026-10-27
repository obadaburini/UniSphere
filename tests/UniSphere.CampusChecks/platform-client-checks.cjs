const fs = require('node:fs'), vm = require('node:vm'), assert = require('node:assert/strict'), path = require('node:path');
const root = path.resolve(__dirname, '../..');
let checks = 0;
function check(condition, label) { assert.ok(condition, label); console.log('PASS: ' + label); checks++; }
for (const [hour, saved, expected] of [[5.9833,null,'dark'],[17.9833,null,'light'],[12,'dark','dark'],[10,null,'light'],[22,null,'dark'],[6,null,'light'],[18,null,'dark'],[5,null,'dark'],[17,null,'light'],[10,'dark','dark'],[22,'light','light'],[10,'invalid','light']]) {
    const context = { localStorage: {getItem:()=>saved}, Date: class {getHours(){return Math.floor(hour);} getMinutes(){return hour % 1 ? 59 : 0;}}, document:{documentElement:{dataset:{},style:{}}} };
    vm.runInNewContext(fs.readFileSync(path.join(root,'UniSphere/wwwroot/js/theme-init.js'),'utf8'),context);
    check(context.document.documentElement.dataset.theme === expected, `Task 8: ${hour}:00 saved=${saved} => ${expected}`);
}
for (const blocked of [false,true]) {
    let saved=null, hour=10, interval, click;
    const doc={documentElement:{dataset:{theme:'light'},style:{}},getElementById:id=>id==='theme-toggle'?{dataset:{lightLabel:'Light mode',darkLabel:'Dark mode'},querySelector(){return {};},getAttribute(){return '';},setAttribute(){},addEventListener:(name,fn)=>click=fn}:null};
    const context={document:doc,Date:class {getHours(){return hour;}},localStorage:{getItem(){if(blocked)throw Error('blocked');return saved;},setItem(k,v){if(blocked)throw Error('blocked');saved=v;}},setInterval:fn=>interval=fn,CustomEvent:class {},window:{dispatchEvent(){},addEventListener(){}}};
    vm.runInNewContext(fs.readFileSync(path.join(root,'UniSphere/wwwroot/js/preferences.js'),'utf8'),context);
    click(); interval(); check(doc.documentElement.dataset.theme==='dark',`Task 8: manual dark survives timer, storage blocked=${blocked}`);
    hour=22; click(); interval(); check(doc.documentElement.dataset.theme==='light',`Task 8: manual light survives nighttime, storage blocked=${blocked}`);
}
for (const language of ['en','ar']) {
    const fields = ['Password','ConfirmPassword'].map(id=>({id,type:'password',value:'Password123!'}));
    const buttons = fields.map(input=>({dataset:{passwordToggle:input.id},attrs:{},icon:{},setAttribute(k,v){this.attrs[k]=v;},querySelector(){return this.icon;},addEventListener(name,fn){this.click=fn;}}));
    const context={document:{querySelectorAll:()=>buttons,getElementById:id=>fields.find(x=>x.id===id)},window:{uiText:key=>language==='ar'?(key==='Hide password'?'إخفاء كلمة المرور':'إظهار كلمة المرور'):key}};
    vm.runInNewContext(fs.readFileSync(path.join(root,'UniSphere/wwwroot/js/account-password.js'),'utf8'),context);
    for (let i=0;i<buttons.length;i++) {
        buttons[i].click(); check(fields[i].type==='text' && buttons[i].attrs['aria-pressed']==='true',`Task 3: ${language} ${fields[i].id} shows`);
        buttons[i].click(); check(fields[i].type==='password' && fields[i].value==='Password123!' && buttons[i].attrs['aria-pressed']==='false',`Task 3: ${language} ${fields[i].id} hides without changing value`);
    }
}
console.log(`${checks} platform client checks passed.`);
