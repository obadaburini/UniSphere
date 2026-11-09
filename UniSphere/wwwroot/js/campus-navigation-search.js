window.CampusNavigationSearch = {
    initialize(onSelect) {
        'use strict';
        const input = document.getElementById('finder-search');
        const results = document.getElementById('finder-search-results');
        const status = document.getElementById('finder-search-status');
        const text = window.uiText || (key => key);
        if (!input || !results || !status || !window.CampusSearch) return null;
        let entries = [];
        function close() { results.hidden = true; input.setAttribute('aria-expanded', 'false'); }
        function render() {
            if (input.disabled) return;
            const matches = window.CampusSearch.search(entries, input.value);
            results.replaceChildren();
            for (const { item } of matches) {
                const button = document.createElement('button');
                button.type = 'button'; button.className = 'finder-search-result'; button.dir = 'auto';
                button.dataset.destinationKey = item.key;
                const name = document.createElement('strong'); name.textContent = item.name;
                const info = document.createElement('small'); info.textContent = [item.code, item.services].filter(Boolean).join(' · ');
                button.append(name, info);
                button.addEventListener('click', () => { onSelect(item); close(); input.focus(); close(); });
                results.append(button);
            }
            if (!matches.length) {
                const empty = document.createElement('p');
                empty.className = 'finder-search-empty'; empty.textContent = results.dataset.empty;
                results.append(empty);
            }
            status.textContent = matches.length ? text('Matching locations') + ': ' + matches.length : results.dataset.empty;
            results.hidden = false; input.setAttribute('aria-expanded', 'true');
        }
        input.addEventListener('input', event => { if (!event.isComposing) render(); });
        input.addEventListener('compositionend', render);
        input.addEventListener('focus', render);
        input.addEventListener('keydown', event => {
            if (event.key === 'Escape') { close(); event.stopPropagation(); }
            if (event.key === 'ArrowDown') { event.preventDefault(); render(); results.querySelector('button')?.focus(); }
            if (event.key === 'Enter' && !results.hidden) { event.preventDefault(); results.querySelector('button')?.click(); }
        });
        results.addEventListener('keydown', event => {
            const buttons = [...results.querySelectorAll('button')];
            const current = buttons.indexOf(document.activeElement);
            if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
                event.preventDefault();
                const next = current + (event.key === 'ArrowDown' ? 1 : -1);
                if (next < 0) input.focus(); else buttons[Math.min(next, buttons.length - 1)]?.focus();
            }
            if (event.key === 'Escape') { event.stopPropagation(); input.focus(); close(); }
        });
        document.addEventListener('click', event => { if (event.target !== input && !results.contains(event.target)) close(); });
        return {
            setItems(items) {
                entries = items.map(item => ({ key: item.key, item, index: window.CampusSearch.index(item.searchData || { names: [item.name], codes: [item.code], related: [item.services] }) }));
                input.disabled = false;
                if (document.activeElement === input) render();
            },
            selected(item) { input.value = item?.name || ''; close(); }
        };
    }
};
