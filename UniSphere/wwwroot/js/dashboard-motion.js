(() => {
    'use strict';
    const root = document.querySelector('.dashboard-v2');
    if (!root) return;
    // ISO timestamps stay meaningful without JS; enhance them to the visitor's local time.
    const locale = document.documentElement.lang || 'en';
    const formatter = new Intl.DateTimeFormat(locale, { month:'short', day:'numeric', hour:'2-digit', minute:'2-digit' });
    root.querySelectorAll('[data-dashboard-time]').forEach(element => {
        const date = new Date(element.dateTime);
        if (!Number.isNaN(date.getTime())) { element.textContent = formatter.format(date); element.title = date.toLocaleString(locale); }
    });
    const reduced = matchMedia('(prefers-reduced-motion: reduce)');
    if (reduced.matches || !Element.prototype.animate || !window.IntersectionObserver) return;
    const animations = new Set();
    const play = (element, frames, options) => {
        const animation = element.animate(frames, options);
        animations.add(animation);
        animation.finished.catch(() => {}).finally(() => animations.delete(animation));
    };
    root.querySelectorAll('.dash-kpi').forEach((element,index) => play(element,
        [{opacity:.65,transform:'translateY(8px)'},{opacity:1,transform:'translateY(0)'}],
        {duration:320,delay:index*45,easing:'cubic-bezier(.22,1,.36,1)',fill:'backwards'}));
    const observer = new IntersectionObserver(entries => {
        entries.filter(entry => entry.isIntersecting).forEach(({target}) => {
            target.querySelectorAll('[data-chart-bar]').forEach((bar,index) => play(bar,
                [{transform:'scaleY(0)'},{transform:'scaleY(1)'}],
                {duration:450,delay:index*35,easing:'cubic-bezier(.22,1,.36,1)',fill:'backwards'}));
            target.querySelectorAll('.dash-report-donut').forEach(donut => play(donut,
                [{opacity:.5,transform:'scale(.95)'},{opacity:1,transform:'scale(1)'}],
                {duration:380,easing:'cubic-bezier(.22,1,.36,1)'}));
            observer.unobserve(target);
        });
    }, {threshold:.15});
    root.querySelectorAll('.dash-week,.dash-distribution').forEach(element => observer.observe(element));
    const stop = () => { observer.disconnect(); animations.forEach(animation => animation.cancel()); animations.clear(); };
    reduced.addEventListener('change', event => { if(event.matches) stop(); });
    window.addEventListener('pagehide', stop, {once:true});
})();
