// One short hero entrance; content stays visible without JS or animation support.
(() => {
    const hero = document.querySelector('.home-hero');
    const reduced = matchMedia('(prefers-reduced-motion: reduce)');
    if (!hero?.animate || reduced.matches || document.hidden) return;
    const css = getComputedStyle(document.documentElement);
    const duration = parseFloat(css.getPropertyValue('--motion-emphasis')) || 500;
    const easing = css.getPropertyValue('--motion-out').trim() || 'cubic-bezier(.22,1,.36,1)';
    const animations = new Set();
    const stop = () => { for (const animation of animations) animation.cancel(); };
    const settle = () => { if (reduced.matches || document.hidden) stop(); };
    const cleanup = () => {
        reduced.removeEventListener('change', settle);
        document.removeEventListener('visibilitychange', settle);
        window.removeEventListener('pagehide', stop);
    };
    const play = () => {
        if (reduced.matches || document.hidden || !hero.isConnected) return;
        for (const [index, line] of [...hero.querySelectorAll('.home-hero-copy h1, .home-hero-copy > p')].entries()) {
            animations.add(line.animate([
                { opacity: .7, transform: 'translateY(12px)', filter: 'blur(3px)' },
                { opacity: 1, transform: 'translateY(0)', filter: 'blur(0)' }
            ], { duration, delay: index * 40, easing }));
        }
        const photo = hero.querySelector('.home-hero-photo');
        if (photo?.complete && photo.naturalWidth > 0) {
            animations.add(photo.animate([{ transform: 'scale(1.025)' }, { transform: 'scale(1)' }], { duration, easing }));
        }
        reduced.addEventListener('change', settle);
        document.addEventListener('visibilitychange', settle);
        window.addEventListener('pagehide', stop);
        Promise.allSettled([...animations].map(animation => animation.finished)).finally(cleanup);
    };
    requestAnimationFrame(play);
})();
