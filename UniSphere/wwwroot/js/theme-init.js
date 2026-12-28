(() => {
    let saved;
    try { saved = localStorage.getItem('unisphere-theme'); } catch { /* Storage can be disabled. */ }
    const hour = new Date().getHours();
    const theme = saved === 'light' || saved === 'dark' ? saved : (hour >= 6 && hour < 18 ? 'light' : 'dark');
    document.documentElement.dataset.theme = theme;
    document.documentElement.style.colorScheme = theme;
})();
