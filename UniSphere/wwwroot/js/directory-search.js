(() => {
    'use strict';
    const input = document.getElementById('directory-search');
    const results = document.getElementById('directory-results');
    const status = document.getElementById('directory-search-status');
    if (!input || !results || !status) return;
    const form = input.form;
    let timer, controller, revision = 0;

    async function search(version) {
        controller = new AbortController();
        const url = new URL(form.action || location.href);
        url.searchParams.set('search', input.value);
        results.setAttribute('aria-busy', 'true');
        try {
            const response = await fetch(url, { signal: controller.signal });
            if (!response.ok) throw new Error('Search failed');
            const page = new DOMParser().parseFromString(await response.text(), 'text/html');
            const next = page.getElementById('directory-results');
            if (!next) throw new Error('Missing results');
            if (version !== revision) return;
            results.replaceChildren(...next.childNodes);
            status.textContent = status.dataset.countLabel + ': ' + results.querySelectorAll('.directory-card').length;
            history.replaceState(history.state, '', url);
        } catch (error) {
            if (error.name !== 'AbortError' && version === revision) {
                status.textContent = status.dataset.errorLabel;
                status.classList.remove('visually-hidden');
            }
        } finally {
            if (version === revision) results.setAttribute('aria-busy', 'false');
        }
    }

    function schedule(immediate = false) {
        clearTimeout(timer);
        controller?.abort();
        const version = ++revision;
        status.textContent = '';
        status.classList.add('visually-hidden');
        if (immediate) search(version);
        else timer = setTimeout(() => search(version), 180);
    }
    input.addEventListener('input', event => {
        if (!event.isComposing) schedule();
    });
    input.addEventListener('compositionend', () => schedule());
    form.addEventListener('submit', event => {
        event.preventDefault();
        schedule(true);
    });
})();
