// A single, gentle photo entrance. The image is visible even if animation is unavailable.
(() => {
    const photo = document.querySelector('.home-hero-photo');
    const reduced = matchMedia('(prefers-reduced-motion: reduce)');
    if (!photo?.animate || reduced.matches) return;
    const play = () => {
        if (reduced.matches || document.hidden || !photo.isConnected) return;
        const entrance = photo.animate([{ transform: 'scale(1.045)' }, { transform: 'scale(1)' }], {
            duration: 1400, easing: 'cubic-bezier(.22,1,.36,1)'
        });
        const settle = () => { if (reduced.matches || document.hidden) entrance.cancel(); };
        reduced.addEventListener('change', settle);
        document.addEventListener('visibilitychange', settle);
        entrance.finished.catch(() => {}).finally(() => {
            reduced.removeEventListener('change', settle);
            document.removeEventListener('visibilitychange', settle);
        });
    };
    photo.decode().then(() => requestAnimationFrame(play)).catch(() => {});
})();
