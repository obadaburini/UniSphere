window.CampusNavigationUi = {
    initialize(map) {
        const workspace=document.querySelector('.navigator-workspace'),button=document.getElementById('navigator-fullscreen');
        const select=document.getElementById('finder-where-to'),mobile=matchMedia('(max-width:600px)'),wide=matchMedia('(min-width:901px)');
        const planner=document.getElementById('navigator-planner'),summary=planner?.querySelector('summary');
        let resizeFrame;
        const resize=()=>{cancelAnimationFrame(resizeFrame);resizeFrame=requestAnimationFrame(()=>map.invalidateSize({pan:false,debounceMoveend:true}));};
        function layout() {
            if(planner && wide.matches)planner.open=true;
            if(summary)summary.tabIndex=wide.matches ? -1 : 0;
            resize();
        }
        summary?.addEventListener('click',event=>{if(wide.matches)event.preventDefault();});
        planner?.addEventListener('toggle',()=>{if(wide.matches && !planner.open)planner.open=true;resize();});
        document.querySelector('.navigator-guide')?.addEventListener('toggle',resize);
        wide.addEventListener('change',layout);layout();
        // Delegate to the existing location and routing controls; do not duplicate GPS or routing.
        const start=document.getElementById('navigator-start'),showRoute=document.getElementById('navigator-show-route');
        const locate=document.getElementById('finder-locate'),pick=document.getElementById('finder-pick-location');
        const calculate=document.getElementById('walking-route-calculate'),room=document.getElementById('navigator-room');
        let editing=false;
        function syncPlanner() {
            const origin=window.CampusLocation?.get();
            if(start) {
                start.value=origin ? (origin.source==='manual' ? 'manual' : 'browser') : pick?.getAttribute('aria-pressed')==='true' ? 'manual' : '';
                start.disabled=editing;
            }
            if(showRoute)showRoute.disabled=editing || !select.value || !origin || !!calculate?.disabled;
        }
        start?.addEventListener('change',()=>{
            if(start.value==='browser')locate?.click();
            else if(start.value==='manual' && pick?.getAttribute('aria-pressed')!=='true')pick?.click();
            else if(!start.value)document.getElementById('finder-clear-location')?.click();
        });
        showRoute?.addEventListener('click',()=>{if(room?.reportValidity()!==false)calculate?.click();});
        window.addEventListener('campus:location',syncPlanner);
        map.getContainer().addEventListener('campus:destination',()=>queueMicrotask(syncPlanner));
        map.getContainer().addEventListener('campus:room-valid',()=>queueMicrotask(syncPlanner));
        map.getContainer().addEventListener('campus:path-editing',event=>{editing=!!event.detail;syncPlanner();});
        const controlsObserver=new MutationObserver(syncPlanner);
        if(calculate)controlsObserver.observe(calculate,{attributes:true,attributeFilter:['disabled']});
        if(pick)controlsObserver.observe(pick,{attributes:true,attributeFilter:['aria-pressed']});
        syncPlanner();
        const text=window.uiText || (key=>key);let previousFocus;
        function fullscreen(active) {
            if(active)previousFocus=document.activeElement;
            workspace.classList.toggle('navigator-fullscreen',active);document.body.classList.toggle('navigator-expanded',active);
            button.setAttribute('aria-pressed',String(active));button.setAttribute('aria-label',text(active?'Exit Full Screen':'Full Screen'));
            button.querySelector('span').textContent=text(active?'Exit Full Screen':'Full Screen');
            button.querySelector('i').className='bi '+(active?'bi-fullscreen-exit':'bi-arrows-fullscreen');
            if(active)button.focus();else previousFocus?.focus();
            resize();
        }
        button.addEventListener('click',()=>fullscreen(!workspace.classList.contains('navigator-fullscreen')));
        document.addEventListener('keydown',event=>{if(event.key==='Escape' && workspace.classList.contains('navigator-fullscreen')){event.preventDefault();fullscreen(false);}});
        document.addEventListener('keydown',event=>{
            if(event.key!=='Tab' || !workspace.classList.contains('navigator-fullscreen'))return;
            const items=[...workspace.querySelectorAll('button:not(:disabled),select,input,a[href],[tabindex="0"]')].filter(el=>el.getClientRects().length && !el.closest('[hidden]'));
            const first=items[0],last=items.at(-1);
            if(event.shiftKey && (document.activeElement===first || !workspace.contains(document.activeElement))){event.preventDefault();last?.focus();}
            else if(!event.shiftKey && (document.activeElement===last || !workspace.contains(document.activeElement))){event.preventDefault();first?.focus();}
        });
        const observer=new ResizeObserver(resize);observer.observe(map.getContainer());observer.observe(workspace);
        function collapse(){select.size=1;select.classList.remove('navigator-select-open');}
        select.addEventListener('pointerdown',event=>{
            if(mobile.matches && select.size<=1){event.preventDefault();select.size=Math.min(5,Math.max(2,select.options.length));select.classList.add('navigator-select-open');select.focus();}
        });
        select.addEventListener('change',collapse);select.addEventListener('blur',collapse);
        select.addEventListener('keydown',event=>{if(event.key==='Escape'){collapse();event.stopPropagation();}});
        mobile.addEventListener('change',collapse);
        map.getContainer().addEventListener('campus:path-editing',event=>{button.disabled=!!event.detail;if(event.detail)fullscreen(false);});
        window.addEventListener('pagehide',()=>{observer.disconnect();controlsObserver.disconnect();cancelAnimationFrame(resizeFrame);document.body.classList.remove('navigator-expanded');});
        window.addEventListener('pageshow',event=>{if(event.persisted){observer.observe(map.getContainer());observer.observe(workspace);if(calculate)controlsObserver.observe(calculate,{attributes:true,attributeFilter:['disabled']});if(pick)controlsObserver.observe(pick,{attributes:true,attributeFilter:['aria-pressed']});document.body.classList.toggle('navigator-expanded',workspace.classList.contains('navigator-fullscreen'));layout();syncPlanner();}});
    }
};
