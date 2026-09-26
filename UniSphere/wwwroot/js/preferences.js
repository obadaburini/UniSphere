(() => {
    const catalog = JSON.parse(document.getElementById('ui-translations')?.textContent || '{}');
    window.uiText = (key, ...args) => (catalog[key] ?? key).replace(/\{(\d+)\}/g, (match, index) => args[index] ?? match);
    const toggle = document.getElementById('theme-toggle');
    const apply = theme => {
        document.documentElement.dataset.theme = theme;
        document.documentElement.style.colorScheme = theme;
        toggle?.setAttribute('aria-pressed', String(theme === 'dark'));
        window.dispatchEvent(new CustomEvent('unisphere:theme', { detail: theme }));
    };
    apply(document.documentElement.dataset.theme);
    toggle?.addEventListener('click', () => {
        const theme = document.documentElement.dataset.theme === 'dark' ? 'light' : 'dark';
        try { localStorage.setItem('unisphere-theme', theme); } catch { }
        apply(theme);
    });
    window.matchMedia('(prefers-color-scheme: dark)').addEventListener('change', event => {
        try { if (localStorage.getItem('unisphere-theme')) return; } catch { }
        apply(event.matches ? 'dark' : 'light');
    });
    window.addEventListener('storage', event => {
        if (event.key === 'unisphere-theme') apply(event.newValue === 'dark' ? 'dark' : 'light');
    });
})();
