(() => {
    const catalog = JSON.parse(document.getElementById('ui-translations')?.textContent || '{}');
    window.uiText = (key, ...args) => (catalog[key] ?? key).replace(/\{(\d+)\}/g, (match, index) => args[index] ?? match);
    const toggle = document.getElementById('theme-toggle');
    let manualTheme = null;
    const apply = theme => {
        document.documentElement.dataset.theme = theme;
        document.documentElement.style.colorScheme = theme;
        toggle?.setAttribute('aria-pressed', String(theme === 'dark'));
        if (toggle) {
            toggle.querySelector('i').className = theme === 'dark' ? 'bi bi-moon-stars' : 'bi bi-sun';
            toggle.setAttribute('aria-label', theme === 'dark' ? toggle.dataset.lightLabel : toggle.dataset.darkLabel);
            toggle.title = toggle.getAttribute('aria-label');
        }
        window.dispatchEvent(new CustomEvent('unisphere:theme', { detail: theme }));
    };
    apply(document.documentElement.dataset.theme);
    toggle?.addEventListener('click', () => {
        const theme = document.documentElement.dataset.theme === 'dark' ? 'light' : 'dark';
        manualTheme = theme;
        try { localStorage.setItem('unisphere-theme', theme); } catch { }
        apply(theme);
    });
    const defaultTheme = () => new Date().getHours() >= 6 && new Date().getHours() < 18 ? 'light' : 'dark';
    setInterval(() => {
        let saved; try { saved = localStorage.getItem('unisphere-theme'); } catch { }
        if (!manualTheme && saved !== 'light' && saved !== 'dark') apply(defaultTheme());
    }, 60000);
    window.addEventListener('storage', event => {
        if (event.key === 'unisphere-theme') {
            manualTheme = event.newValue === 'dark' || event.newValue === 'light' ? event.newValue : null;
            apply(manualTheme || defaultTheme());
        }
    });
})();
