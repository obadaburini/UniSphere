(() => {
    'use strict';
    if(!window.HTMLDialogElement)return;
    const text=window.uiText || (key=>key),reduced=matchMedia('(prefers-reduced-motion: reduce)');
    let active=false;
    document.addEventListener('click',async event=>{
        if(event.defaultPrevented||event.button!==0||event.ctrlKey||event.metaKey||event.shiftKey||event.altKey)return;
        const explicit=event.target.closest('[data-morph-details]');
        const card=event.target.closest('[data-morph-card]');if(!card)return;
        if(!explicit&&event.target.closest('a,button,input,select,textarea,form'))return;
        const link=explicit||card.querySelector('[data-morph-details]');if(!link||active)return;
        const url=new URL(link.href,location.href);if(url.origin!==location.origin)return;
        event.preventDefault();active=true;
        const focus=card.contains(document.activeElement)?document.activeElement:link,originalOverflow=document.body.style.overflow;
        const dialog=document.createElement('dialog');dialog.className='card-morph-dialog';dialog.setAttribute('aria-label',text('Details'));
        const toolbar=document.createElement('div');toolbar.className='card-morph-toolbar';
        const direct=document.createElement('a');direct.href=url.href;direct.textContent=text('Open full details');
        const close=document.createElement('button');close.type='button';close.className='btn btn-outline-secondary btn-sm';close.textContent=text('Close');toolbar.append(direct,close);
        const body=document.createElement('div');body.className='card-morph-body';body.setAttribute('aria-busy','true');
        dialog.append(toolbar,body);document.body.append(dialog);
        let closing=false,opened=false;
        const animate=async(frames,duration)=>{if(!reduced.matches&&dialog.animate)await dialog.animate(frames,{duration,easing:'cubic-bezier(.22,1,.36,1)'}).finished.catch(()=>{});};
        const geometry=()=>{const from=card.getBoundingClientRect(),to=dialog.getBoundingClientRect();return `translate(${from.left+from.width/2-to.left-to.width/2}px,${from.top+from.height/2-to.top-to.height/2}px) scale(${from.width/to.width},${from.height/to.height})`;};
        const dismiss=async()=>{
            if(closing||!opened)return;closing=true;
            await animate([{transform:'none',opacity:1},{transform:geometry(),opacity:.2}],260);
            card.style.visibility='';document.body.style.overflow=originalOverflow;dialog.close();dialog.remove();active=false;
            if(focus?.isConnected)focus.focus();else link.focus();
        };
        close.addEventListener('click',dismiss);dialog.addEventListener('cancel',e=>{e.preventDefault();dismiss();});
        dialog.addEventListener('click',e=>{if(e.target===dialog){const r=dialog.getBoundingClientRect();if(e.clientX<r.left||e.clientX>r.right||e.clientY<r.top||e.clientY>r.bottom)dismiss();}});
        card.setAttribute('aria-busy','true');
        try {
            const response=await fetch(url,{credentials:'same-origin',headers:{Accept:'text/html'}});
            if(!response.ok||response.redirected)throw Error('Details unavailable');
            const page=new DOMParser().parseFromString(await response.text(),'text/html'),main=page.querySelector('main');if(!main)throw Error('Details missing');
            main.querySelectorAll('script,iframe,object,embed').forEach(node=>node.remove());
            // The embedded map needs its own page lifecycle; keep the original map/navigation links instead.
            main.querySelector('#campus-map')?.closest('section.card')?.remove();
            page.querySelectorAll('link[rel=stylesheet]').forEach(sheet=>{
                const href=new URL(sheet.getAttribute('href'),url);if(href.origin!==location.origin)return;
                if(![...document.querySelectorAll('link[rel=stylesheet]')].some(existing=>existing.href===href.href)){const css=document.createElement('link');css.rel='stylesheet';css.href=href.href;document.head.append(css);}
            });
            body.append(...main.childNodes);body.removeAttribute('aria-busy');
            dialog.showModal();document.body.style.overflow='hidden';opened=true;
            const from=geometry();card.style.visibility='hidden';
            await animate([{transform:from,opacity:.55},{transform:'none',opacity:1}],420);close.focus();
        } catch { dialog.remove();active=false;location.assign(url.href); }
        finally {card.removeAttribute('aria-busy');}
    });
})();
