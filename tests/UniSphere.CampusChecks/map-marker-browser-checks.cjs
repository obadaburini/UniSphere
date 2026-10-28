// Production Leaflet markers: selection declutters names without removing destinations.
module.exports = async ({ evaluate, call, check, delay, width, culture }) => {
    const first = '[data-building-key="building-1"]';
    const second = '[data-building-key="building-2"]';
    const select = key => evaluate(`document.getElementById('finder-where-to').value='${key}';document.getElementById('finder-where-to').dispatchEvent(new Event('change'));document.activeElement?.blur()`);
    check(await evaluate(`document.querySelectorAll('.campus-building-marker[role=button]').length>=2`), 'Named, keyboard-accessible building markers '+width+' '+culture);
    await select('building-1');
    await call('Input.dispatchMouseEvent', { type:'mouseMoved', x:5, y:5 });
    await delay(200);
    check(await evaluate(`document.querySelector('#campus-finder-map').classList.contains('has-destination') && getComputedStyle(document.querySelector('${first} .campus-building-name')).visibility==='visible'`), 'Selected destination keeps its full name');
    const compact = await evaluate(`(()=>{const label=document.querySelector('${second} .campus-building-label'),style=getComputedStyle(label);return {width:style.width,height:style.height,radius:style.borderRadius,name:getComputedStyle(label.querySelector('.campus-building-name')).visibility,code:getComputedStyle(label.querySelector('.campus-building-code')).display,classes:label.parentElement.className}})()`);
    check(compact.width===compact.height && compact.radius==='50%' && compact.name==='hidden' && compact.code==='none', 'Other colleges become circles with hidden names and codes: '+JSON.stringify(compact));
    // Focus lets Leaflet bring the other building into view before exercising its hit area.
    await evaluate(`document.querySelector('${second}').focus();document.querySelector('${second}').scrollIntoView({block:'center'});document.querySelector('${second}').blur()`);
    await delay(350);
    await evaluate(`window.markerAnchor=document.querySelector('${second}').style.transform`);
    const point = await evaluate(`(()=>{const r=document.querySelector('${second} .campus-building-symbol').getBoundingClientRect();return {x:r.x+r.width/2,y:r.y+r.height/2};})()`);
    await call('Input.dispatchMouseEvent', { type:'mouseMoved', ...point }); await delay(200);
    check(await evaluate(`getComputedStyle(document.querySelector('${second} .campus-building-name')).visibility==='visible' && document.querySelector('${first}').getAttribute('aria-pressed')==='true' && document.querySelector('${second}').style.transform===markerAnchor`), 'Hover reveals the other name without selecting or moving its marker');
    await call('Input.dispatchMouseEvent', { type:'mouseMoved', x:5, y:5 }); await delay(200);
    check(await evaluate(`getComputedStyle(document.querySelector('${second} .campus-building-name')).visibility==='hidden'`), 'Leaving a circle hides its college name again');
    await call('Input.dispatchKeyEvent', { type:'keyDown', key:'Tab', code:'Tab', windowsVirtualKeyCode:9 });
    await call('Input.dispatchKeyEvent', { type:'keyUp', key:'Tab', code:'Tab', windowsVirtualKeyCode:9 });
    await evaluate(`document.querySelector('${second}').focus()`); await delay(200);
    check(await evaluate(`getComputedStyle(document.querySelector('${second} .campus-building-name')).visibility==='visible'`), 'Keyboard focus reveals the college name');
    await call('Input.dispatchKeyEvent', { type:'keyDown', key:' ', code:'Space', windowsVirtualKeyCode:32 });
    await call('Input.dispatchKeyEvent', { type:'keyUp', key:' ', code:'Space', windowsVirtualKeyCode:32 });
    check(await evaluate(`document.getElementById('finder-where-to').value==='building-2' && document.querySelectorAll('.campus-building-marker[aria-pressed=true]').length===1`), 'Keyboard selection updates the destination and clears the old selection');
    await evaluate(`document.querySelector('${first}').click();document.activeElement?.blur()`);
    check(await evaluate(`document.getElementById('finder-where-to').value==='building-1' && document.querySelector('${first}').classList.contains('is-selected')`), 'Tap or click promotes a circle to the selected named destination');
    await call('Emulation.setEmulatedMedia', { features:[{name:'prefers-reduced-motion',value:'reduce'}] });
    check(await evaluate(`getComputedStyle(document.querySelector('${second} .campus-building-name')).transitionDuration==='0s'`), 'College tooltips respect reduced motion');
    await call('Emulation.setEmulatedMedia', { features:[] });
    await evaluate(`document.getElementById('finder-clear-selection').click()`);
    check(await evaluate(`!document.querySelector('#campus-finder-map').classList.contains('has-destination') && !document.querySelector('.campus-building-marker.is-selected') && getComputedStyle(document.querySelector('${second} .campus-building-name')).visibility==='visible'`), 'Clearing the destination restores all college names');
};
