(() => {
    'use strict';
    const form = document.getElementById('maintenance-create');
    if (!form) return;
    const building = form.querySelector('#BuildingId');
    const section = form.querySelector('#Section');
    const sectionSelect = form.querySelector('#maintenance-section-select');
    const sectionData = JSON.parse(document.getElementById('maintenance-building-sections').textContent);
    const emptySectionLabel = sectionSelect.options[0].textContent;
    const warning = document.getElementById('maintenance-similar-warning');
    const confirm = form.querySelector('#ConfirmSimilar');
    const photos = form.querySelector('#Photos');
    const previews = document.getElementById('maintenance-previews');
    const photoError = document.getElementById('maintenance-photo-error');
    let urls = [], pending, timer;
    function sectionsChanged() {
        const codes = sectionData[building.value] || [];
        section.value = '';
        sectionSelect.replaceChildren(new Option(emptySectionLabel, ''));
        codes.forEach(code => sectionSelect.add(new Option(code, code)));
        section.hidden = section.disabled = codes.length > 0;
        sectionSelect.hidden = sectionSelect.disabled = codes.length === 0;
    }
    async function checkSimilar() {
        pending?.abort();
        pending = new AbortController();
        const data = new FormData(form), query = new URLSearchParams();
        ['BuildingId', 'Section', 'Floor', 'RoomNumber', 'LocationType', 'Category'].forEach(key => query.set(key, data.get(key) || ''));
        if (!query.get('BuildingId') || !query.get('Category')) { warning.hidden = true; return; }
        try {
            const response = await fetch(`${form.dataset.similarUrl}?${query}`, { signal: pending.signal, headers: { Accept: 'application/json' } });
            if (response.ok) warning.hidden = !(await response.json()).hasSimilar;
        } catch (_) { /* The server repeats this check on submission. */ }
    }
    [building, section, sectionSelect, form.querySelector('#Floor'), form.querySelector('#RoomNumber'), form.querySelector('#LocationType'), form.querySelector('#Category')].forEach(control => {
        control.addEventListener('input', () => {
            if (control === building) sectionsChanged();
            confirm.checked = false;
            clearTimeout(timer); timer = setTimeout(checkSimilar, 350);
        });
    });
    function showPreviews() {
        urls.forEach(URL.revokeObjectURL); urls = []; previews.replaceChildren();
        const selected = [...photos.files];
        const invalid = selected.length > 3 || selected.some(file => file.size < 1 || file.size > 5 * 1024 * 1024 || !['image/jpeg','image/png','image/webp'].includes(file.type));
        photoError.hidden = !invalid;
        photos.setCustomValidity(invalid ? photoError.textContent : '');
        selected.slice(0, 3).forEach((file, index) => {
            const card = document.createElement('div'), image = document.createElement('img'), remove = document.createElement('button');
            const url = URL.createObjectURL(file); urls.push(url);
            image.src = url; image.alt = file.name; image.width = 320; image.height = 240;
            remove.type = 'button'; remove.className = 'btn btn-outline-danger btn-sm mt-2'; remove.textContent = previews.dataset.removeLabel;
            remove.addEventListener('click', () => {
                const files = new DataTransfer(); selected.filter((_, i) => i !== index).forEach(item => files.items.add(item));
                photos.files = files.files; showPreviews();
            });
            card.append(image, remove); previews.append(card);
        });
    }
    photos.addEventListener('change', showPreviews);
    window.addEventListener('pagehide', () => urls.forEach(URL.revokeObjectURL));
    let submitting = false;
    form.addEventListener('submit', event => {
        if (submitting) { event.preventDefault(); return; }
        if (!form.checkValidity() || (window.jQuery && !window.jQuery(form).valid())) return;
        submitting = true;
        form.querySelector('button[type=submit]').disabled = true;
    });
    window.addEventListener('pageshow', () => { submitting = false; showPreviews(); form.querySelector('button[type=submit]').disabled = !building.options.length || building.options.length === 1; });
})();
