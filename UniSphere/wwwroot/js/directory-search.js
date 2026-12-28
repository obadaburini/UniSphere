(() => {
    'use strict';
    const input = document.getElementById('directory-search');
    const results = document.getElementById('directory-results');
    const status = document.getElementById('directory-search-status');
    if (!input || !results || !status || !window.CampusSearch) return;
    const form = input.form;
    let entries = [], unavailable = false;
    const index = () => {
        entries = [...results.querySelectorAll('[data-directory-search]')]
            .map((card, key) => ({ card, key, index: window.CampusSearch.index(JSON.parse(card.dataset.directorySearch)) }));
    };
    function filter() {
        const matches = window.CampusSearch.search(entries, input.value);
        const grid = results.querySelector('.directory-grid');
        for (const { card } of entries) card.hidden = true;
        for (const { card } of matches) {
            card.hidden = false;
            grid.append(card);
        }
        const count = matches.length;
        const empty = results.querySelector('[data-directory-empty]');
        if (empty) empty.hidden = count !== 0;
        status.classList.add('visually-hidden');
        status.textContent = status.dataset.countLabel + ': ' + count;
        const url = new URL(location.href);
        if (input.value) url.searchParams.set('search', input.value);
        else url.searchParams.delete('search');
        history.replaceState(history.state, '', url);
    }
    // A bookmarked server-filtered page needs the complete catalog once, so
    // clearing or changing the query can also reveal previously omitted cards.
    async function loadCatalog() {
        if (!new URL(location.href).searchParams.get('search')) return;
        const url = new URL(location.href);
        url.searchParams.delete('search');
        results.setAttribute('aria-busy', 'true');
        try {
            const response = await fetch(url, { credentials: 'same-origin' });
            if (!response.ok || response.redirected) throw new Error('Catalog unavailable');
            const page = new DOMParser().parseFromString(await response.text(), 'text/html');
            const next = page.getElementById('directory-results');
            if (!next) throw new Error('Missing catalog');
            results.replaceChildren(...next.childNodes);
            index();
            filter();
        } catch {
            unavailable = true;
            status.textContent = status.dataset.errorLabel;
            status.classList.remove('visually-hidden');
        } finally {
            results.setAttribute('aria-busy', 'false');
        }
    }
    index();
    // Start before filtering updates the address bar.
    const catalog = loadCatalog();
    filter();
    input.addEventListener('input', event => { if (!event.isComposing) filter(); });
    input.addEventListener('compositionend', filter);
    form.addEventListener('submit', async event => {
        if (unavailable) return; // Keep the server-side search as a fallback.
        event.preventDefault();
        await catalog;
        if (unavailable) { form.submit(); return; }
        filter();
    });
    results.addEventListener('click', event => {
        if (!event.target.closest('[data-directory-empty] a') || unavailable) return;
        event.preventDefault();
        input.value = '';
        filter();
        input.focus();
    });
})();
