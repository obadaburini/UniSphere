(() => {
    if (matchMedia('(prefers-reduced-motion: reduce)').matches) return;
    const root=document.querySelector('.dashboard-statistics'); if(!root?.animate)return;
    const animations=[];
    const reveal=()=>{
        root.querySelectorAll('[data-chart-bar]').forEach((bar,index)=>animations.push(bar.animate([{transform:'scaleY(0)'},{transform:'scaleY(1)'}],{duration:550,delay:index*70,easing:'cubic-bezier(.22,1,.36,1)'})));
        root.querySelectorAll('circle').forEach(circle=>animations.push(circle.animate([{opacity:0,strokeDasharray:'0 301.593'},{opacity:1,strokeDasharray:circle.getAttribute('stroke-dasharray')}],{duration:600,easing:'cubic-bezier(.22,1,.36,1)'})));
    };
    const observer=new IntersectionObserver(entries=>{if(entries.some(e=>e.isIntersecting)){reveal();observer.disconnect();}},{threshold:.15});observer.observe(root);
    window.addEventListener('pagehide',()=>{observer.disconnect();animations.forEach(a=>a.cancel());},{once:true});
})();
