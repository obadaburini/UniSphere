(() => {
    'use strict';
    const text=window.uiText || (key=>key), reduced=matchMedia('(prefers-reduced-motion: reduce)');
    const card=document.querySelector('[data-created-report="true"]');
    if(card?.animate && !reduced.matches) card.animate([{opacity:0,transform:'translateY(22px) scale(.95)'},{opacity:1,transform:'translateY(0) scale(1)'}],{duration:550,easing:'cubic-bezier(.22,1,.36,1)'});
    const form=document.querySelector('[data-report-create="true"]'); if(!form || !window.fetch)return;
    const button=form.querySelector('button[type=submit]');if(!button)return;
    const original=button.innerHTML;
    let busy=false;
    const status=form.querySelector('[data-processing-status]') || Object.assign(document.createElement('p'),{className:'report-feedback'});
    status.setAttribute('role','status');status.setAttribute('aria-live','polite');if(!status.parentNode)form.append(status);
    const destination=value=>{const url=new URL(value,location.href);if(url.origin!==location.origin)throw Error('Unexpected report destination');return url;};
    form.addEventListener('submit',async event=>{
        if(event.defaultPrevented)return;
        event.preventDefault();
        if(busy||!form.reportValidity()||(window.jQuery?.fn?.valid&&!window.jQuery(form).valid()))return;
        busy=true;const body=new FormData(form);button.disabled=true;form.setAttribute('aria-busy','true');
        button.innerHTML='<span class="spinner-border spinner-border-sm" aria-hidden="true"></span> ';button.append(document.createTextNode(text('Saving report...')));
        status.textContent=text('Saving your report. Please wait.');
        let committed=false;
        try {
            const init={method:'POST',body,credentials:'same-origin',headers:{Accept:'application/json','X-UniSphere-Report':'1'}};
            const response=window.UniSphereFeedback ? await window.UniSphereFeedback.request(form.action,init,{label:text('Saving your report. Please wait.'),blocking:true,element:form,timeout:120000}) : await fetch(form.action,init);
            if(!response.ok||response.redirected||!response.headers.get('content-type')?.includes('application/json'))throw Error('Unexpected report response');
            const result=await response.json();
            if(result.saved===true && Number.isInteger(result.id) && typeof result.redirectUrl==='string') {
                const url=destination(result.redirectUrl);committed=true;
                form.dispatchEvent(new CustomEvent('unisphere:form-saved',{bubbles:true}));
                form.removeAttribute('aria-busy');
                status.textContent=text('Report saved successfully.');
                if(window.UniSphereFeedback) await window.UniSphereFeedback.success(text('Report submitted successfully!'),text('Your report has been recorded. You can follow it in My Reports.'));
                location.assign(url.href);return;
            }
            if(typeof result.reviewUrl==='string'){const next=destination(result.reviewUrl);form.dispatchEvent(new CustomEvent('unisphere:form-continue',{bubbles:true}));location.assign(next.href);return;}
            if(result.saved!==false||!result.errors)throw Error('Invalid report result');
            const messages=Object.values(result.errors).flat().filter(m=>typeof m==='string'&&m.trim());
            status.textContent=messages.join(' ')||text('Unable to save the report. Please check the form.');
            window.UniSphereFeedback?.message(status,status.textContent,'error');status.setAttribute('role','alert');
            for(const [name,errors] of Object.entries(result.errors)) {
                const field=[...form.querySelectorAll('[data-valmsg-for]')].find(node=>node.dataset.valmsgFor===name);
                if(field){field.textContent=errors.join(' ');field.classList.toggle('field-validation-error',errors.length>0);}
            }
        } catch {
            if(committed){status.textContent=text('Report saved successfully.');return;}
            status.textContent=text('The result could not be confirmed. Check My Reports before trying again.');window.UniSphereFeedback?.message(status,status.textContent,'error');status.setAttribute('role','alert');
        } finally {
            if(!committed){busy=false;button.disabled=false;button.innerHTML=original;form.removeAttribute('aria-busy');}
        }
    });
})();
