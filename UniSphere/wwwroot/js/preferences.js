(() => {
    const catalog = JSON.parse(document.getElementById('ui-translations')?.textContent || '{}');
    window.uiText = (key, ...args) => (catalog[key] ?? key).replace(/\{(\d+)\}/g, (match, index) => args[index] ?? match);
    const toggle = document.getElementById('theme-toggle');
    let manualTheme = null;
    const root = document.documentElement;
    const reducedMotion = window.matchMedia?.('(prefers-reduced-motion: reduce)');
    let activeTransition = null, themeRequest = 0;
    const stopTransition = () => {
        themeRequest++;
        activeTransition?.skipTransition();
        activeTransition = null;
        delete root.dataset.themeTransition;
    };
    const apply = theme => {
        document.documentElement.dataset.theme = theme;
        document.documentElement.style.colorScheme = theme;
        toggle?.setAttribute('aria-pressed', String(theme === 'dark'));
        if (toggle) {
            toggle.setAttribute('aria-label', theme === 'dark' ? toggle.dataset.lightLabel : toggle.dataset.darkLabel);
            toggle.title = toggle.getAttribute('aria-label');
        }
        window.dispatchEvent(new CustomEvent('unisphere:theme', { detail: theme }));
    };
    const animateTheme = theme => {
        stopTransition();
        if (!document.startViewTransition || reducedMotion?.matches || !toggle) { apply(theme); return; }
        const request = themeRequest;
        const bounds = toggle.getBoundingClientRect();
        const x = bounds.left + bounds.width / 2, y = bounds.top + bounds.height / 2;
        const radius = Math.hypot(Math.max(x, innerWidth - x), Math.max(y, innerHeight - y));
        root.style.setProperty('--theme-reveal-x', `${x}px`);
        root.style.setProperty('--theme-reveal-y', `${y}px`);
        root.style.setProperty('--theme-reveal-radius', `${Math.ceil(radius)}px`);
        root.dataset.themeTransition = 'true';
        try {
            const transition = document.startViewTransition(() => {
                if (request === themeRequest) apply(theme);
            });
            activeTransition = transition;
            // Skipped snapshots (including rapid clicks) must never reject unhandled.
            transition.ready.catch(() => {});
            transition.finished.catch(() => {}).finally(() => {
                if (request === themeRequest) {
                    activeTransition = null;
                    delete root.dataset.themeTransition;
                }
            });
        } catch { stopTransition(); apply(theme); }
    };
    apply(document.documentElement.dataset.theme);
    toggle?.addEventListener('click', () => {
        const theme = (manualTheme || root.dataset.theme) === 'dark' ? 'light' : 'dark';
        manualTheme = theme;
        try { localStorage.setItem('unisphere-theme', theme); } catch { }
        animateTheme(theme);
    });
    const defaultTheme = () => new Date().getHours() >= 6 && new Date().getHours() < 18 ? 'light' : 'dark';
    setInterval(() => {
        let saved; try { saved = localStorage.getItem('unisphere-theme'); } catch { }
        if (!manualTheme && saved !== 'light' && saved !== 'dark') apply(defaultTheme());
    }, 60000);
    window.addEventListener('storage', event => {
        if (event.key === 'unisphere-theme') {
            stopTransition();
            manualTheme = event.newValue === 'dark' || event.newValue === 'light' ? event.newValue : null;
            apply(manualTheme || defaultTheme());
        }
    });
    reducedMotion?.addEventListener('change', () => {
        stopTransition();
        apply(manualTheme || root.dataset.theme);
    });
    window.addEventListener('pagehide', () => {
        stopTransition();
        apply(manualTheme || root.dataset.theme);
    });
})();
