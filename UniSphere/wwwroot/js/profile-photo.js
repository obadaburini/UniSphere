(() => {
    'use strict';
    const form=document.querySelector('[data-profile-form]');if(!form)return;
    const text=window.uiText||(key=>key),input=form.querySelector('[name=ProfilePhoto]'),remove=form.querySelector('[data-remove-profile-photo]'),removed=form.querySelector('[name=RemoveProfilePhoto]');
    const avatar=document.querySelector('.profile-avatar'),button=form.querySelector('button[type=submit]');
    const status=Object.assign(document.createElement('p'),{className:'profile-feedback'});status.setAttribute('role','status');status.setAttribute('aria-live','polite');form.append(status);
    let image=avatar.querySelector('[data-profile-photo]'),url,busy=false;
    const feedback=(value,tone='error')=>window.UniSphereFeedback?.message(status,value,tone) || (status.textContent=value);
    const revoke=()=>{if(url)URL.revokeObjectURL(url);url=null;};
    image?.addEventListener('error',()=>{image.hidden=true;});
    input.addEventListener('change',()=>{
        input.setCustomValidity('');const file=input.files?.[0];
        const filename=form.querySelector('.profile-file-name');if(filename)filename.textContent=file?.name||'';
        if(!file)return;
        if(file.size<=0||file.size>5*1024*1024||!['image/jpeg','image/png','image/webp'].includes(file.type)){
            const message=text('Choose a JPG, PNG, or WebP image up to 5 MB.');input.setCustomValidity(message);feedback(message);return;
        }
        revoke();url=URL.createObjectURL(file);removed.value='false';
        if(!image){image=document.createElement('img');image.alt='';image.dataset.profilePhoto='';avatar.append(image);}
        image.onload=()=>{input.setCustomValidity('');};
        image.onerror=()=>{image.hidden=true;const message=text('This photo could not be decoded. Export a new JPEG or PNG and try again.');input.setCustomValidity(message);feedback(message);};
        image.src=url;image.hidden=false;remove.hidden=false;
        if(!matchMedia('(prefers-reduced-motion: reduce)').matches&&image.animate)image.animate([{opacity:.3,transform:'scale(.94)'},{opacity:1,transform:'scale(1)'}],{duration:250,easing:'ease-out'});
        feedback(text('Photo preview. Save changes to keep it.'),'warning');
    });
    remove.addEventListener('click',()=>{revoke();input.value='';const filename=form.querySelector('.profile-file-name');if(filename)filename.textContent='';input.setCustomValidity('');removed.value='true';if(image)image.hidden=true;remove.hidden=true;feedback(text('Save changes to remove your photo.'),'warning');});
    if(window.fetch)form.addEventListener('submit',async event=>{
        event.preventDefault();if(busy||!form.reportValidity()||(window.jQuery?.fn?.valid&&!window.jQuery(form).valid()))return;
        const body=new FormData(form);busy=true;button.disabled=true;
        try{
            const init={method:'POST',body,credentials:'same-origin',headers:{Accept:'application/json','X-UniSphere-Profile':'1'}};
            const response=window.UniSphereFeedback?await window.UniSphereFeedback.request(form.action,init,{label:text('Updating your profile...'),blocking:true,element:form,button}):await fetch(form.action,init);
            if(!response.ok||response.redirected||!response.headers.get('content-type')?.includes('application/json'))throw Error('Profile response unavailable');
            const result=await response.json();
            if(result.saved===true&&typeof result.redirectUrl==='string'){
                const destination=new URL(result.redirectUrl,location.href);if(destination.origin!==location.origin)throw Error('Invalid destination');
                form.dispatchEvent(new CustomEvent('unisphere:form-saved',{bubbles:true}));
                feedback(text('Your profile was updated successfully.'),'success');location.assign(destination.href);return;
            }
            if(result.saved!==false||!result.errors)throw Error('Invalid response');
            feedback(Object.values(result.errors).flat().join(' '));
            for(const [name,messages]of Object.entries(result.errors)){const field=[...form.querySelectorAll('[data-valmsg-for]')].find(el=>el.dataset.valmsgFor===name);if(field)field.textContent=messages.join(' ');}
        }catch{feedback(text('Your profile could not be saved. Please try again.'));}
        finally{busy=false;button.disabled=false;}
    });
    window.addEventListener('pagehide',revoke);
})();
