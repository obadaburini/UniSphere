/* Guidance follows the saved walking geometry and measured route progress. */
window.CampusVoice = (() => {
    const catalogs = JSON.parse(document.getElementById('campus-voice-translations')?.textContent || '{}');
    const text = (key,...args) => (catalogs[culture()]?.[key] ?? window.uiText?.(key) ?? key)
        .replace(/\{(\d+)\}/g,(m,i)=>args[i]??m);
    const synth = window.speechSynthesis;
    let enabled=false, button, feedback, route=null, lastTime=-Infinity, lastKey='', off=false;
    let spoken=new Set();
    const culture=()=>/^ar(?:-|$)/i.test(document.documentElement.lang)?'ar':'en';
    function speak(key,message,urgent=false) {
        if(!enabled || !synth || typeof SpeechSynthesisUtterance==='undefined' || document.hidden) return;
        if(key===lastKey || (!urgent && Date.now()-lastTime<5000))return;
        lastKey=key;lastTime=Date.now();synth.cancel();
        const utterance=new SpeechSynthesisUtterance(message),language=culture();
        utterance.lang=language==='ar'?'ar-JO':'en-US';
        const voices=synth.getVoices();
        const normalize=lang=>lang.replace(/_/g,'-').toLowerCase();
        const voice=voices.find(v=>normalize(v.lang)===utterance.lang.toLowerCase()) || voices.find(v=>normalize(v.lang).split('-')[0]===language);
        // Voice lists may populate asynchronously on desktop and mobile. Query on every
        // instruction, and never select an English voice to read Arabic text.
        if(voice){utterance.voice=voice;utterance.lang=voice.lang.replace(/_/g,'-');}
        if(feedback)feedback.textContent=language==='ar' && !voice?text('Voice is unavailable. Follow the visual directions.') : '';
        utterance.rate=1;
        utterance.onerror=e=>{if(!['canceled','interrupted'].includes(e.error) && feedback)feedback.textContent=text('Voice is unavailable. Follow the visual directions.');};
        try{synth.speak(utterance);}catch{if(feedback)feedback.textContent=text('Voice is unavailable. Follow the visual directions.');}
    }
    function turns(points,lengths) {
        const bearing=(a,b)=>Math.atan2((b[1]-a[1])*Math.cos((a[0]+b[0])*Math.PI/360),b[0]-a[0])*180/Math.PI;
        const actions=[];
        for(let i=1;i<points.length-1;i++) {
            if(lengths[i]-lengths[i-1]<3 || lengths[i+1]-lengths[i]<3)continue;
            const change=((bearing(points[i],points[i+1])-bearing(points[i-1],points[i])+540)%360)-180;
            if(Math.abs(change)>=30 && Math.abs(change)<160)actions.push({at:lengths[i],direction:change>0?'right':'left',index:i});
        }
        return actions;
    }
    function instruction() {
        if(!route || route.completed)return;
        const next=route.actions.find(a=>a.at>=route.progress-3),remaining=next?next.at-route.progress:route.total-route.progress;
        if(next && remaining<=40) {
            const key='turn-'+next.index;if(spoken.has(key))return;
            const message=remaining<=10?text(next.direction==='right'?'Turn right':'Turn left'):text(next.direction==='right'?'In {0} meters, turn right':'In {0} meters, turn left',Math.max(10,Math.round(remaining/10)*10));
            speak(key,message);if(lastKey===key)spoken.add(key);
        }
    }
    function render() {
        if(!button)return;button.setAttribute('aria-pressed',String(enabled));
        button.title=text(enabled?'Voice On':'Voice Off');button.setAttribute('aria-label',button.title);
        button.querySelector('span').textContent=button.title;
        button.querySelector('i').className='bi '+(enabled?'bi-volume-up':'bi-volume-mute');
    }
    return {
        turns,
        initialize(control,status) {
            button=control;feedback=status;if(!button)return;
            if(!synth || typeof SpeechSynthesisUtterance==='undefined'){button.disabled=true;button.title=text('Voice is unavailable. Follow the visual directions.');return;}
            try{enabled=localStorage.getItem('unisphere-campus-voice')==='on';}catch{}
            render();button.addEventListener('click',()=>{
                enabled=!enabled;try{localStorage.setItem('unisphere-campus-voice',enabled?'on':'off');}catch{}
                synth.cancel();lastKey='';lastTime=-Infinity;render();
                if(enabled)speak('enabled',text('Voice On'),true);
            });
            window.addEventListener('pagehide',()=>synth.cancel());
            document.addEventListener('visibilitychange',()=>{if(document.hidden)synth.cancel();});
        },
        begin(points,lengths,quiet=false) {
            route={actions:turns(points,lengths),progress:0,total:lengths.at(-1),completed:false};spoken.clear();lastKey='';off=false;
            const distance=Math.round((route.actions[0]?.at??route.total)/10)*10;
            if(!quiet)speak('begin',distance>=10?text('Continue for {0} meters',distance):text('Continue straight'));
        },
        update(progress,completed) {
            if(!route)return;route.progress=progress;
            if(completed && !route.completed){route.completed=true;speak('arrived',text('You have arrived at your destination'),true);return;}
            if(!completed){if(off && lastKey==='off-route')lastKey='';off=false;instruction();}
        },
        offRoute(){if(off)return;off=true;speak('off-route',text('You are off route. Recalculating route.'),true);},
        stop(){route=null;spoken.clear();synth?.cancel();lastKey='';}
    };
})();
