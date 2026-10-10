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
    function distance(meters) {
        const value = meters < 1000 ? Math.round(meters) : Number((meters / 1000).toFixed(1));
        return text(meters < 1000 ? '{0} meters' : '{0} kilometers', new Intl.NumberFormat(culture()).format(value));
    }
    function describe(step, remaining = step.distanceMeters) {
        const amount = distance(Math.max(0, remaining));
        if (step.maneuver === 'right') return text('Turn right. Continue for {0}.', amount);
        if (step.maneuver === 'left') return text('Turn left. Continue for {0}.', amount);
        if (step.maneuver === 'uturn') return text('Turn around. Continue for {0}.', amount);
        return text('Continue {0} for {1}.', text(step.heading), amount);
    }
    function spokenStep(index, remaining) {
        const step = route.steps[index], next = route.steps[index + 1];
        const anticipation = {right:'Then turn right.', left:'Then turn left.', uturn:'Then turn around.'};
        return describe(step, remaining) + (next && anticipation[next.maneuver] ? ' ' + text(anticipation[next.maneuver]) : '');
    }
    function instruction() {
        if (!route || route.completed || !route.steps.length) return;
        const index = Math.max(0, route.steps.findLastIndex(step => step.startDistanceMeters <= route.progress));
        const step = route.steps[index], key = 'step-' + index;
        if (spoken.has(key)) return;
        speak(key, spokenStep(index, step.startDistanceMeters + step.distanceMeters - route.progress));
        if (lastKey === key) spoken.add(key);
    }
    function render() {
        if(!button)return;button.setAttribute('aria-pressed',String(enabled));
        button.title=text(enabled?'Voice On':'Voice Off');button.setAttribute('aria-label',button.title);
        button.querySelector('span').textContent=button.title;
        button.querySelector('i').className='bi '+(enabled?'bi-volume-up':'bi-volume-mute');
    }
    return {
        describe, distance,
        initialize(control,status) {
            button=control;feedback=status;if(!button)return;
            if(!synth || typeof SpeechSynthesisUtterance==='undefined'){button.disabled=true;button.title=text('Voice is unavailable. Follow the visual directions.');return;}
            try{enabled=localStorage.getItem('unisphere-campus-voice')==='on';}catch{}
            render();button.addEventListener('click',()=>{
                enabled=!enabled;try{localStorage.setItem('unisphere-campus-voice',enabled?'on':'off');}catch{}
                synth.cancel();lastKey='';lastTime=-Infinity;render();
                if(enabled) { if(route) { spoken.clear(); instruction(); } else speak('enabled',text('Voice On'),true); }
            });
            window.addEventListener('pagehide',()=>synth.cancel());
            document.addEventListener('visibilitychange',()=>{if(document.hidden)synth.cancel();});
        },
        begin(points,lengths,quiet=false,steps=[]) {
            route={steps,progress:0,total:lengths.at(-1),completed:false};spoken.clear();lastKey='';off=false;
            if(!quiet && steps.length) {
                speak('step-0',text('Walking route: {0}. {1}',distance(route.total),spokenStep(0, steps[0].distanceMeters)),true);
                if(lastKey==='step-0')spoken.add('step-0');
            }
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
