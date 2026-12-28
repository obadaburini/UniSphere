// MVC remains the source of each form, including antiforgery and validation metadata.
(() => {
    'use strict';
    const card=document.getElementById('auth-switch-card');
    if(!card || !window.fetch || !Element.prototype.animate)return;
    const reduced=matchMedia('(prefers-reduced-motion: reduce)'),mobile=matchMedia('(max-width:700px)');
    const curtain=card.querySelector('.auth-switch-curtain'),status=document.getElementById('auth-switch-status');
    let busy=false,animation=null,request=null,leaving=false,pointerFrame=0,pointerEvent=null;
    const supported=url=>url.origin===location.origin && /^\/Account\/(Login|Register)\/?$/i.test(url.pathname);
    function resetWelcomeMotion() {
        const welcome=card.querySelector('.auth-switch-welcome');
        if(!welcome)return;
        welcome.style.removeProperty('--pointer-left');
        welcome.style.removeProperty('--pointer-top');
    }
    function paintWelcomeMotion() {
        pointerFrame=0;
        const event=pointerEvent,welcome=card.querySelector('.auth-switch-welcome');
        if(!event || !welcome || reduced.matches || !matchMedia('(pointer:fine)').matches || !welcome.contains(event.target)){
            resetWelcomeMotion();return;
        }
        const box=welcome.getBoundingClientRect();
        const x=Math.max(0,Math.min(100,(event.clientX-box.left)/box.width*100));
        const y=Math.max(0,Math.min(100,(event.clientY-box.top)/box.height*100));
        welcome.style.setProperty('--pointer-left',`${x.toFixed(1)}%`);
        welcome.style.setProperty('--pointer-top',`${y.toFixed(1)}%`);
    }
    function restore() {
        animation?.cancel();animation=null;
        document.getElementById('auth-switch-content')?.removeAttribute('inert');
        card.classList.remove('is-switching');card.removeAttribute('aria-busy');busy=false;
        card.style.removeProperty('min-height');
        status.textContent='';
    }
    async function slide(from,to,duration) {
        if(reduced.matches || !duration)return;
        const previous=animation;
        animation=curtain.animate([{transform:`translateX(${from}%) skewX(-10deg)`},{transform:`translateX(${to}%) skewX(-10deg)`}],{
            duration,easing:'cubic-bezier(.65,0,.35,1)',fill:'forwards'
        });
        previous?.cancel();
        await animation.finished;
    }
    async function switchTo(url,push=true) {
        if(busy)return;
        busy=true;card.setAttribute('aria-busy','true');
        // Keep the card from shrinking (and clamping page scroll) beneath the moving layer.
        card.style.minHeight=card.getBoundingClientRect().height+'px';
        const current=document.getElementById('auth-switch-content');
        current.setAttribute('inert','');
        status.textContent=window.uiText?.(url.pathname.toLowerCase().endsWith('register')?'Create account':'Sign in') || '';
        request=new AbortController();
        const timeout=setTimeout(()=>request?.abort(),10000);
        try {
            const response=await fetch(url.href,{credentials:'same-origin',signal:request.signal,cache:'no-store'});
            if(!response.ok || !supported(new URL(response.url)))throw Error('Unavailable auth view');
            const page=new DOMParser().parseFromString(await response.text(),'text/html');
            const nextCard=page.getElementById('auth-switch-card'),next=page.getElementById('auth-switch-content');
            const mode=nextCard?.dataset.authMode;
            if(!next || !['login','register'].includes(mode))throw Error('Invalid auth view');
            clearTimeout(timeout);
            const forward=card.dataset.authMode==='login'?1:-1;
            const direction=document.documentElement.dir==='rtl'?-forward:forward;
            // Extend the skewed layer past every card edge, including long validation messages.
            card.style.setProperty('--auth-curtain-overhang',Math.ceil(card.getBoundingClientRect().height*.14+40)+'px');
            const duration=reduced.matches?0:mobile.matches?280:400;
            card.classList.add('is-switching');
            await slide(-direction*120,0,duration);
            // Only one form view is connected at any time; the opaque curtain covers this swap.
            current.replaceWith(document.importNode(next,true));
            const content=document.getElementById('auth-switch-content');content.setAttribute('inert','');
            card.dataset.authMode=mode;
            document.title=page.title;
            const jq=window.jQuery;
            if(jq?.validator?.unobtrusive)jq.validator.unobtrusive.parse(content);
            // The new mode may be taller; keep the diagonal layer fully covering its edges.
            card.style.setProperty('--auth-curtain-overhang',Math.ceil(card.getBoundingClientRect().height*.14+40)+'px');
            if(push)history.pushState({authSwitch:true},'',url.href);
            const languageReturn=document.querySelector('.language-switch input[name="returnUrl"]');
            if(languageReturn)languageReturn.value=url.pathname+url.search;
            await slide(0,direction*120,duration);
            restore();
            const heading=card.querySelector('h1');heading?.setAttribute('tabindex','-1');heading?.focus({preventScroll:true});
        } catch(error) {
            restore();
            if(!leaving)location.assign(url.href);
        } finally {clearTimeout(timeout);request=null;}
    }
    document.addEventListener('click',event=>{
        const link=event.target.closest('a[data-auth-switch]');
        if(!link || event.button!==0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey)return;
        const url=new URL(link.href,location.href);
        if(!supported(url))return;
        event.preventDefault();
        if(!busy)switchTo(url);
    });
    card.addEventListener('pointermove',event=>{
        pointerEvent=event;
        if(!pointerFrame)pointerFrame=requestAnimationFrame(paintWelcomeMotion);
    });
    card.addEventListener('pointerleave',()=>{pointerEvent=null;resetWelcomeMotion();});
    window.addEventListener('popstate',()=>{
        if(busy){location.reload();return;}
        const url=new URL(location.href);
        if(supported(url))switchTo(url,false);else location.reload();
    });
    reduced.addEventListener('change',()=>{if(reduced.matches){animation?.finish();resetWelcomeMotion();}});
    window.addEventListener('pagehide',()=>{leaving=true;request?.abort();restore();});
    window.addEventListener('pageshow',()=>{leaving=false;});
})();
