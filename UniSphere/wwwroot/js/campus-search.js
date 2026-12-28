(() => {
    'use strict';
    const normalize = value => (value || '').normalize('NFKC')
        .replace(/[\p{M}\u0640]/gu, '').replace(/[أإآٱ]/g, 'ا').replace(/ة/g, 'ه')
        .replace(/\s+/g, ' ').trim().toUpperCase();
    const index = data => ({
        names: (data.names || []).map(normalize),
        codes: (data.codes || []).map(normalize),
        related: (data.related || []).map(normalize)
    });
    function rank(data, query) {
        if (query.length > 150) return -1;
        const term = normalize(query);
        if (!term) return 0;
        if (data.names.some(name => name.startsWith(term))) return 0;
        if ([...data.names, ...data.codes].some(value => value.includes(term))) return 1;
        if (data.related.some(value => value.includes(term))) return 2;
        const all = [...data.names, ...data.codes, ...data.related].join(' ');
        return term.split(' ').every(word => all.includes(word)) ? 2 : -1;
    }
    // Stable source order for equal scores; one result per physical destination.
    function search(entries, query) {
        const seen = new Set();
        return entries.map((entry, order) => ({ entry, order, score: rank(entry.index, query) }))
            .filter(({ entry, score }) => {
                if (score < 0 || seen.has(entry.key)) return false;
                seen.add(entry.key); return true;
            }).sort((a, b) => a.score - b.score || a.order - b.order).map(result => result.entry);
    }
    window.CampusSearch = { normalize, index, rank, search };
})();
