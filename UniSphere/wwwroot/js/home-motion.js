// Word-sized spans retain logical DOM order for Arabic and English; the source is always visible without JS.
(() => {
    'use strict';
    const hero=document.querySelector('.home-hero'),reduced=matchMedia('(prefers-reduced-motion: reduce)');
    if(!hero?.animate||reduced.matches)return;
    const heading=hero.querySelector('h1'),description=hero.querySelector('.home-hero-copy > p');if(!heading)return;
    const source=heading.textContent.trim(),animations=[],words=[];
    heading.setAttribute('aria-label',source);
    const walker=document.createTreeWalker(heading,NodeFilter.SHOW_TEXT),nodes=[];
    while(walker.nextNode())nodes.push(walker.currentNode);
    nodes.forEach(node=>{
        const fragment=document.createDocumentFragment();
        node.textContent.split(/(\s+)/).filter(Boolean).forEach(word=>{
            if(/^\s+$/.test(word)){fragment.append(document.createTextNode(word));return;}
            const span=document.createElement('span');span.className='home-title-word';span.textContent=word;span.setAttribute('aria-hidden','true');fragment.append(span);words.push(span);
        });node.replaceWith(fragment);
    });
    const options={duration:400,easing:'cubic-bezier(.22,1,.36,1)',fill:'backwards'};
    const enter=(el,delay,frames)=>{if(el)animations.push(el.animate(frames||[{opacity:0,transform:'translateY(12px)'},{opacity:1,transform:'translateY(0)'}],{...options,delay}));};
    words.forEach((span,i)=>enter(span,i*85));
    const after=(words.length-1)*85+400;enter(description,after);
    // These are the existing home actions; do not add duplicate hero buttons.
    hero.closest('.home-page').querySelectorAll('.home-service-actions a').forEach((button,i)=>enter(button,after+400+i*65));
    const photo=hero.querySelector('.home-hero-photo');enter(photo,0,[{transform:'scale(1.035)'},{transform:'scale(1)'}]);
    const stop=()=>animations.forEach(a=>a.cancel());reduced.addEventListener('change',()=>{if(reduced.matches)stop();});window.addEventListener('pagehide',stop,{once:true});
})();
