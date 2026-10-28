// A single entrance; every control remains usable while it plays.
(() => {
    const hero = document.querySelector('.home-hero');
    if (!hero || !window.gsap) return;
    const media = gsap.matchMedia();
    media.add('(prefers-reduced-motion: no-preference)', () => {
        const entrance = gsap.timeline({ defaults: { duration: .75, ease: 'power3.out' } });
        entrance.from('.home-hero-photo', { scale: 1.12, duration: 1.8 }, 0)
            .from('.home-hero h1', { y: 32, scale: .94, opacity: 0, filter: 'blur(6px)', clipPath: 'inset(0 0 100% 0)', duration: .9 }, .06)
            .from('.home-hero h2', { y: 24, opacity: 0, filter: 'blur(4px)' }, .22)
            .from('.home-hero-copy > p', { y: 18, opacity: 0, filter: 'blur(3px)', duration: .65 }, .36)
            .from('.home-actions .btn', { y: 18, scale: .94, opacity: 0, stagger: .1, duration: .55 }, .48)
            .from('.home-photo-caption', { opacity: 0, y: 8, duration: .45 }, .7);
        const finish = () => entrance.progress(1);
        const onVisibility = () => { if (document.hidden) finish(); };
        // A keyboard user never has to wait for a focused action to appear.
        hero.addEventListener('focusin', finish);
        document.addEventListener('visibilitychange', onVisibility);
        window.addEventListener('pagehide', finish);
        return () => {
            hero.removeEventListener('focusin', finish);
            document.removeEventListener('visibilitychange', onVisibility);
            window.removeEventListener('pagehide', finish);
        };
    }, hero);
})();
