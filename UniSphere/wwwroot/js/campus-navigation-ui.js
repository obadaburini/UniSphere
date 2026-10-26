window.CampusNavigationUi = {
    initialize(map) {
        const workspace=document.querySelector('.navigator-workspace'),button=document.getElementById('navigator-fullscreen');
        const select=document.getElementById('finder-where-to'),mobile=matchMedia('(max-width:600px)'),wide=matchMedia('(min-width:901px)');
        const routePanel=document.getElementById('campus-walking-route');
        function placeRoutePanel() {
            if(!routePanel)return;
            if(wide.matches)workspace.querySelector('.navigator-controls').insertBefore(routePanel,document.getElementById('finder-selection'));
            else workspace.querySelector('.navigator-main').insertBefore(routePanel,workspace.querySelector('.navigator-support'));
            requestAnimationFrame(()=>map.invalidateSize({pan:false}));
        }
        wide.addEventListener('change',placeRoutePanel);placeRoutePanel();
        const text=window.uiText || (key=>key);let previousFocus;
        function fullscreen(active) {
            if(active)previousFocus=document.activeElement;
            workspace.classList.toggle('navigator-fullscreen',active);document.body.classList.toggle('navigator-expanded',active);
            button.setAttribute('aria-pressed',String(active));button.setAttribute('aria-label',text(active?'Exit Full Screen':'Full Screen'));
            button.querySelector('span').textContent=text(active?'Exit Full Screen':'Full Screen');
            button.querySelector('i').className='bi '+(active?'bi-fullscreen-exit':'bi-arrows-fullscreen');
            if(active)button.focus();else previousFocus?.focus();
            requestAnimationFrame(()=>map.invalidateSize({pan:false}));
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
        const observer=new ResizeObserver(()=>map.invalidateSize({pan:false,debounceMoveend:true}));observer.observe(map.getContainer());
        function collapse(){select.size=1;select.classList.remove('navigator-select-open');}
        select.addEventListener('pointerdown',event=>{
            if(mobile.matches && select.size<=1){event.preventDefault();select.size=Math.min(5,Math.max(2,select.options.length));select.classList.add('navigator-select-open');select.focus();}
        });
        select.addEventListener('change',collapse);select.addEventListener('blur',collapse);
        select.addEventListener('keydown',event=>{if(event.key==='Escape'){collapse();event.stopPropagation();}});
        mobile.addEventListener('change',collapse);
        map.getContainer().addEventListener('campus:path-editing',event=>{button.disabled=!!event.detail;if(event.detail)fullscreen(false);});
        window.addEventListener('pagehide',()=>{observer.disconnect();document.body.classList.remove('navigator-expanded');});
        window.addEventListener('pageshow',event=>{if(event.persisted){observer.observe(map.getContainer());document.body.classList.toggle('navigator-expanded',workspace.classList.contains('navigator-fullscreen'));map.invalidateSize({pan:false});}});
    }
};
