// Real exported Razor cards and project CSS, exercised at different browser widths.
window.addEventListener('load', () => {
    const results = [];
    const check = (value, message) => {
        if (!value) throw new Error(message);
        results.push(message);
    };
    try {
        const filterButton = document.querySelector('.section-title-row .dropdown-toggle');
        if (filterButton) {
            filterButton.click();
            const menu = filterButton.nextElementSibling;
            check(menu.classList.contains('show') && filterButton.getAttribute('aria-expanded') === 'true', 'Filter dropdown opens');
            check([...menu.querySelectorAll('a')].map(link => link.textContent.trim()).join('|') === 'All Items|My Reports|University Cards|Other Items', 'Exactly four filter options');
            check(menu.querySelectorAll('[aria-current="page"]').length === 1, 'Active filter identified');
            filterButton.click();
            check(!menu.classList.contains('show'), 'Filter dropdown closes');
        }
        const originals = [...document.querySelectorAll('.lf-card')];
        const grid = originals[0].parentElement.parentElement;
        for (let i = originals.length; i < 6; i++) grid.append(originals[i % originals.length].parentElement.cloneNode(true));
        const cards = [...grid.querySelectorAll('.lf-card')];
        cards[2].querySelectorAll('dd').forEach(field => { field.textContent = 'Very long summary value '.repeat(40); });
        // Delivered Admin reports omit the delivery action but must keep their size.
        cards[3].querySelector('form[action*="/Delivered/"]')?.remove();
        const heights = cards.map(card => card.getBoundingClientRect().height);
        check(Math.max(...heights) - Math.min(...heights) < 2, 'Normal, university and long-text cards have equal height');
        check(Math.max(...heights) < 560, 'Cards remain compact (under 560px)');
        check(cards.every(card => !card.querySelector('.lf-description')), 'Descriptions do not appear in list cards');
        check(cards.every(card => card.querySelector('.lf-media, .lf-private').getBoundingClientRect().height === 144), 'Image and privacy placeholder use matching 144px height');
        const tops = cards.map(card => Math.round(card.getBoundingClientRect().top));
        const columns = tops.filter(top => top === tops[0]).length;
        const expected = innerWidth >= 1200 ? 3 : innerWidth >= 768 ? 2 : 1;
        check(columns === expected, `Responsive grid: ${columns} columns at ${innerWidth}px`);
        check(document.documentElement.scrollWidth <= innerWidth, 'No horizontal page overflow');
        const offsets = cards.map(card => card.getBoundingClientRect().bottom - card.querySelector('.lf-card-actions').getBoundingClientRect().bottom);
        check(Math.max(...offsets) - Math.min(...offsets) < 2, 'Action rows align at card bottoms');
        const value = cards[2].querySelector('dd');
        check(getComputedStyle(value).textOverflow === 'ellipsis' && value.scrollWidth > value.clientWidth, 'Long summary text is visually truncated');
        document.documentElement.dataset.cardChecks = 'passed';
    } catch (error) {
        document.documentElement.dataset.cardChecks = 'failed';
        results.push('FAILED: ' + error.message);
    }
    const output = document.createElement('pre');
    output.id = 'card-check-results';
    output.textContent = results.join('\n');
    document.body.append(output);
});
