// Real Leaflet marker DOM and production CSS: test expansion without moving saved coordinates.
module.exports=async({evaluate,call,check,delay,width,culture})=>{
    const label = `[data-building-key="building-1"] .campus-building-label`;
    const scale = `new DOMMatrix(getComputedStyle(document.querySelector(${JSON.stringify(label)})).transform).a`;
    check(await evaluate(`document.querySelectorAll('.campus-building-marker[role=button]').length===2 && document.querySelectorAll('.campus-building-name').length===2`),'Named building markers replace generic dots '+width+' '+culture);
    await evaluate(`window.markerAnchor=document.querySelector('[data-building-key="building-1"]').style.transform;`);
    const point=await evaluate(`(()=>{const r=document.querySelector(${JSON.stringify(label)}).getBoundingClientRect();return {x:r.x+r.width/2,y:r.y+r.height/2};})()`);
    const compact=await evaluate(scale);
    await call('Input.dispatchMouseEvent',{type:'mouseMoved',x:point.x,y:point.y});await delay(230);
    check(await evaluate(scale)>compact+.1,'Hover expands unselected college name '+width+' '+culture);
    await call('Input.dispatchMouseEvent',{type:'mouseMoved',x:5,y:90});await delay(150);
    check(await evaluate(scale)<.9,'Leaving restores compact unselected name '+width+' '+culture);
    check(await evaluate(`document.querySelector('[data-building-key="building-1"]').style.transform===markerAnchor && document.querySelectorAll('.campus-building-marker[aria-pressed=true]').length===0`),'Hover never changes coordinates or selects a destination');
    await call('Input.dispatchKeyEvent',{type:'keyDown',key:'Tab',code:'Tab',windowsVirtualKeyCode:9});
    await call('Input.dispatchKeyEvent',{type:'keyUp',key:'Tab',code:'Tab',windowsVirtualKeyCode:9});
    await evaluate(`document.querySelector('[data-building-key="building-1"]').focus()`);await delay(230);
    check(await evaluate(scale)>.99,'Keyboard focus also expands name');
    await call('Input.dispatchKeyEvent',{type:'keyDown',key:' ',code:'Space',windowsVirtualKeyCode:32});
    await call('Input.dispatchKeyEvent',{type:'keyUp',key:' ',code:'Space',windowsVirtualKeyCode:32});await delay(120);
    check(await evaluate(`document.querySelector('[data-building-key="building-1"]').getAttribute('aria-pressed')==='true' && document.getElementById('finder-where-to').value==='building-1'`),'Space selects building and keeps its label expanded');
    await evaluate(`document.querySelector('[data-building-key="building-2"]').click()`);await delay(230);
    check(await evaluate(`document.querySelectorAll('.campus-building-marker[aria-pressed=true]').length===1 && document.querySelector('[data-building-key="building-2"]').classList.contains('is-selected') && !document.querySelector('[data-building-key="building-1"]').classList.contains('is-selected')`),'Tap/click promotes new college and clears previous selection');
    check(await evaluate(`document.getElementById('campus-walking-route').parentElement.classList.contains('${width>900?'navigator-controls':'navigator-main'}')`),'Route information stays outside the map at '+width);
    await call('Emulation.setEmulatedMedia',{features:[{name:'prefers-reduced-motion',value:'reduce'}]});
    check(await evaluate(`getComputedStyle(document.querySelector(${JSON.stringify(label)})).transitionDuration==='0s'`),'Marker expansion respects reduced motion');
    check(await evaluate(`getComputedStyle(document.querySelector('.campus-building-marker.is-selected .campus-building-label')).transitionDuration==='0s'`),'Selected marker also respects reduced motion');
    await call('Emulation.setEmulatedMedia',{features:[{name:'prefers-reduced-motion',value:'no-preference'}]});
    await evaluate('document.activeElement?.blur()');
};
