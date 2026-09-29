(() => {
    "use strict";
    const input = document.getElementById("campus-search");
    if (!input) return;
    const cards = [...document.querySelectorAll("[data-campus-building]")];
    const normalize = value => value.normalize("NFKC").replace(/[\u0640\u064b-\u065f]/g, "").toLocaleLowerCase().replace(/\s+/g, " ").trim();
    const entries = cards.map(card => [card, normalize(card.dataset.search)]);
    function filter() {
        const term = normalize(input.value);
        let visible = 0;
        for (const [card, value] of entries) {
            card.hidden = !value.includes(term);
            if (!card.hidden) visible++;
        }
        document.getElementById("campus-no-results").hidden = visible !== 0 || cards.length === 0;
        document.getElementById("campus-search-count").textContent = (window.uiText || (key => key))("Matching locations") + ": " + visible;
    }
    input.addEventListener("input", filter);
    window.addEventListener("pageshow", filter);
    filter();
})();
