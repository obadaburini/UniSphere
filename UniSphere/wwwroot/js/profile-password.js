(() => {
    'use strict';
    const element=document.getElementById('change-password-modal'),form=document.getElementById('change-password-form');
    if(!element||!form||!window.bootstrap)return;
    const modal=bootstrap.Modal.getOrCreateInstance(element),opener=document.getElementById('open-change-password');
    const errors=document.getElementById('password-errors'),success=document.getElementById('password-success'),submit=document.getElementById('save-password');
    const fields=[...form.querySelectorAll('input[type=password]')],buttons=[...element.querySelectorAll('button')],text=window.uiText || (key=>key);
    let busy=false;
    const clear=()=>{
        fields.forEach(field=>{field.value='';field.type='password';field.removeAttribute('aria-invalid');});
        form.querySelectorAll('[data-password-toggle]').forEach(button=>{button.setAttribute('aria-pressed','false');button.setAttribute('aria-label',text('Show password'));button.title=text('Show password');button.querySelector('i').className='bi bi-eye';});
        form.dispatchEvent(new CustomEvent('unisphere:form-continue',{bubbles:true}));
    };
    const setBusy=value=>{busy=value;buttons.forEach(button=>button.disabled=value);fields.forEach(field=>field.readOnly=value);};
    element.addEventListener('shown.bs.modal',()=>{if(!errors.hidden)errors.focus();else fields[0].focus();});
    element.addEventListener('hide.bs.modal',event=>{if(busy)event.preventDefault();});
    element.addEventListener('hidden.bs.modal',()=>{clear();errors.hidden=true;errors.textContent='';opener?.focus();});
    if(!errors.hidden)modal.show();
    form.addEventListener('submit',async event=>{
        if(!window.UniSphereFeedback)return; // Preserve the existing server POST fallback.
        event.preventDefault();if(busy||!form.reportValidity())return;
        const body=new FormData(form);errors.hidden=true;errors.textContent='';success.hidden=true;setBusy(true);
        let changed=false;
        try{
            const response=await UniSphereFeedback.request(form.action,{method:'POST',body,credentials:'same-origin',headers:{Accept:'application/json','X-UniSphere-Password':'1'}},{blocking:false,button:submit,label:text('Changing your password...')});
            if(!response.ok||response.redirected||!response.headers.get('content-type')?.includes('application/json'))throw Error('Unavailable');
            const result=await response.json();
            if(result.changed===true){changed=true;form.dispatchEvent(new CustomEvent('unisphere:form-saved',{bubbles:true}));}
            else if(result.changed===false&&result.errors){errors.hidden=false;UniSphereFeedback.message(errors,Object.values(result.errors).flat().join(' '),'error');}
            else throw Error('Unavailable');
        }catch{errors.hidden=false;UniSphereFeedback.message(errors,text('Your password could not be changed. Please try again.'),'error');}
        finally{clear();setBusy(false);}
        if(!changed){errors.focus();return;}
        await new Promise(resolve=>{element.addEventListener('hidden.bs.modal',resolve,{once:true});modal.hide();});
        success.hidden=false;UniSphereFeedback.message(success,text('Your password was changed successfully.'),'success');
        const icon=document.createElement('i');icon.className='bi bi-check-circle-fill';icon.setAttribute('aria-hidden','true');success.prepend(icon);
        await UniSphereFeedback.success(text('Your password was changed successfully.'),text('Your current session remains active.'));
    });
})();
