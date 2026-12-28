(() => {
    const footer = document.querySelector('.home-footer');
    if (!footer || matchMedia('(prefers-reduced-motion: reduce)').matches || !('IntersectionObserver' in window)) return;

    const observer = new IntersectionObserver(entries => {
        if (!entries.some(entry => entry.isIntersecting)) return;
        footer.classList.add('is-visible');
        observer.disconnect();
    }, { threshold: 0.05 });

    observer.observe(footer);
})();
