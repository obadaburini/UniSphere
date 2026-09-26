(() => {
    let saved;
    try { saved = localStorage.getItem('unisphere-theme'); } catch { /* Storage can be disabled. */ }
    const theme = saved === 'light' || saved === 'dark' ? saved :
        (window.matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light');
    document.documentElement.dataset.theme = theme;
    document.documentElement.style.colorScheme = theme;
})();
