(() => {
    const stage=document.querySelector('.admin-briefcase-stage'),reduced=matchMedia('(prefers-reduced-motion: reduce)');
    if(!stage?.animate||reduced.matches)return;
    const icon=stage.querySelector('.admin-briefcase-icon'),lid=stage.querySelector('.admin-briefcase-lid'),content=stage.querySelector('[data-admin-accounts]');
    if(!icon||!lid||!content)return;
    stage.classList.add('is-opening');
    const animations=[],play=(el,frames,options)=>{const a=el.animate(frames,{easing:'cubic-bezier(.22,1,.36,1)',...options});animations.push(a);return a;};
    play(icon,[{opacity:0,transform:'translateY(10px) scale(.8)'},{opacity:1,transform:'none',offset:.25},{opacity:1,offset:.65},{opacity:0}],{duration:700});
    play(lid,[{transform:'perspective(300px) rotateX(0)'},{transform:'perspective(300px) rotateX(-135deg)'}],{duration:400,delay:180,fill:'both'});
    play(content,[{clipPath:'inset(0 42% 92% 42% round 12px)',opacity:0,transform:'translateY(20px)'},{clipPath:'inset(0 0 0 0 round 12px)',opacity:1,transform:'none'}],{duration:550,delay:320,fill:'backwards'});
    content.querySelectorAll('[data-admin-account]').forEach((card,index)=>play(card,[{opacity:0,transform:'translateY(14px)'},{opacity:1,transform:'none'}],{duration:350,delay:600+Math.min(index,8)*65,fill:'backwards'}));
    const stop=()=>{animations.forEach(a=>a.cancel());stage.classList.remove('is-opening');};
    Promise.allSettled(animations.map(a=>a.finished)).then(()=>stage.classList.remove('is-opening'));reduced.addEventListener('change',()=>{if(reduced.matches)stop();});window.addEventListener('pagehide',stop,{once:true});
})();
