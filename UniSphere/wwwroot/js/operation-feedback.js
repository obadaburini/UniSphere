(() => {
    'use strict';
    const root=document.getElementById('operation-feedback');if(!root)return;
    const title=root.querySelector('h2'),description=root.querySelector('p'),dismiss=root.querySelector('[data-operation-dismiss]');
    const text=window.uiText || (key=>key),tasks=new Map(),successQueue=[],busyBases=new WeakMap(),reduced=matchMedia('(prefers-reduced-motion: reduce)');
    let previousFocus,successActive=null;
    const open=()=>{if(!root.open){previousFocus=document.activeElement;root.showModal();}};
    const close=()=>{if(root.open)root.close();if(previousFocus?.isConnected)previousFocus.focus();};
    function render(){
        if(successActive)return;
        const visible=[...tasks.values()].filter(t=>t.blocking&&t.ready&&!t.dismissed);
        if(visible.length){root.classList.toggle('is-native-pending',visible.every(t=>t.nativeNavigation));root.dataset.state='loading';title.textContent=text('Loading...');description.textContent=visible.at(-1).label;dismiss.textContent=text('Hide loading');open();}
        else {root.classList.remove('is-native-pending');close();if(![...tasks.values()].some(t=>t.blocking)&&successQueue.length)showSuccess(successQueue.shift());}
    }
    function begin({label=text('Please wait while the operation completes.'),blocking=true,element=null,button=null,delay=300,nativeNavigation=false}={}){
        const key=Symbol(),task={label,blocking,element,button,nativeNavigation,ready:false,dismissed:false,originalBusy:element?.getAttribute('aria-busy')};
        if(element&&!busyBases.has(element))busyBases.set(element,element.getAttribute('aria-busy'));
        tasks.set(key,task);element?.setAttribute('aria-busy','true');
        if(button){task.spinner=document.createElement('span');task.spinner.className='us-button-spinner';task.spinner.setAttribute('aria-hidden','true');button.prepend(task.spinner);}
        task.timer=setTimeout(()=>{if(!tasks.has(key))return;task.ready=true;if(!blocking&&element){task.inline=document.createElement('span');task.inline.className='us-inline-loading';task.inline.textContent=label;task.inline.setAttribute('role','status');if(element.id==='campus-finder-map'){task.inline.dataset.mapLoading='true';element.parentElement.append(task.inline);}else element.append(task.inline);}render();},Math.max(0,delay));
        // Native navigation can suspend JS timers. CSS delays its first paint while the original POST proceeds.
        if(nativeNavigation&&blocking){task.ready=true;render();}
        let ended=false;
        return {end(){if(ended)return;ended=true;clearTimeout(task.timer);tasks.delete(key);task.spinner?.remove();task.inline?.remove();if(element&&![...tasks.values()].some(t=>t.element===element)){const base=busyBases.get(element);busyBases.delete(element);if(base==null)element.removeAttribute('aria-busy');else element.setAttribute('aria-busy',base);}render();}};
    }
    async function request(input,init={},options={}){
        const handle=begin(options),controller=new AbortController(),signal=init?.signal;
        const abort=()=>controller.abort(signal.reason);if(signal?.aborted)abort();else signal?.addEventListener('abort',abort,{once:true});
        const timer=setTimeout(()=>controller.abort(new DOMException('Operation timed out','TimeoutError')),options.timeout||90000);
        try{return await fetch(input,{...init,signal:controller.signal});}
        finally{clearTimeout(timer);signal?.removeEventListener('abort',abort);handle.end();}
    }
    const message=(element,value,tone='error')=>{if(!element)return;element.textContent=value;element.classList.remove('text-secondary','text-danger','text-success');element.classList.add('us-feedback-message');element.dataset.tone=tone;element.setAttribute('role',tone==='error'?'alert':'status');};
    async function showSuccess(item){
        successActive=item;root.classList.remove('is-native-pending');root.dataset.state='success';title.textContent=item.title;description.textContent=item.description;dismiss.textContent=text('Continue');open();
        const circle=root.querySelector('.us-operation-success'),path=circle.querySelector('path'),length=path.getTotalLength()+1;
        const animations=[];
        try{
            if(!reduced.matches&&circle.animate){animations.push(circle.animate([{transform:'scale(.65)',opacity:0},{transform:'scale(1.04)',opacity:1,offset:.7},{transform:'scale(1)',opacity:1}],{duration:450,easing:'cubic-bezier(.22,1,.36,1)'}));animations.push(path.animate([{strokeDasharray:length,strokeDashoffset:length},{strokeDasharray:length,strokeDashoffset:0}],{duration:400,delay:160,fill:'backwards',easing:'ease-out'}));}
            await new Promise(resolve=>{item.finish=resolve;item.timer=setTimeout(resolve,reduced.matches?800:1700);});
        }finally{clearTimeout(item.timer);animations.forEach(a=>a.cancel());successActive=null;close();item.resolve();render();}
    }
    function success(title,description){return new Promise(resolve=>{successQueue.push({title,description,resolve});render();});}
    const hide=()=>{if(successActive){successActive.finish?.();return;}for(const task of tasks.values())task.dismissed=true;render();};
    dismiss.addEventListener('click',hide);root.addEventListener('cancel',event=>{event.preventDefault();hide();});
    function reset(){for(const task of tasks.values()){clearTimeout(task.timer);task.spinner?.remove();task.inline?.remove();task.element?.removeAttribute('aria-busy');if(task.element)busyBases.delete(task.element);}tasks.clear();for(const item of successQueue.splice(0))item.resolve();successActive?.finish?.();close();}
    window.addEventListener('pagehide',reset);window.addEventListener('pageshow',reset);
    window.UniSphereFeedback={begin,request,message,success,get pending(){return tasks.size;}};
    // Native POSTs keep the existing response and antiforgery flow. Small actions get a button indicator first.
    document.addEventListener('DOMContentLoaded',()=>{
        const pending=new WeakSet();
        document.addEventListener('submit',event=>{
            const form=event.target;if(!(form instanceof HTMLFormElement)||event.defaultPrevented||form.method.toLowerCase()!=='post')return;
            if(form.matches('[data-profile-form],[data-report-create="true"],[data-maintenance-create="true"]')||form.querySelector('[data-otp-field]'))return;
            const action=new URL(event.submitter?.formAction||form.action,location.href);
            if(action.origin!==location.origin||!/\/(Admin|Maintenance|Account\/Profile|LostAndFound)\b/i.test(action.pathname)||/\/(Delete|Logout|SetCulture)\b/i.test(action.pathname))return;
            if(pending.has(form)){event.preventDefault();return;}
            if(!form.checkValidity()||(window.jQuery?.fn?.valid&&!window.jQuery(form).valid()))return;
            pending.add(form);const button=event.submitter;
            const handle=begin({element:form,button,label:text('Saving your changes...'),blocking:true,nativeNavigation:true});
            queueMicrotask(()=>{if(event.defaultPrevented){pending.delete(form);handle.end();}});
            window.addEventListener('pageshow',()=>{pending.delete(form);handle.end();},{once:true});
        });
    });
    document.querySelectorAll('[data-account-photo]').forEach(image=>image.addEventListener('error',()=>{image.hidden=true;},{once:true}));
})();
