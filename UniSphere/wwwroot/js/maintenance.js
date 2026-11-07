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
    const button = form.querySelector('button[type=submit]');
    const originalButton = button.innerHTML;
    const status = form.querySelector('[data-processing-status]');
    const text = window.uiText || (key => key);
    let submitting = false;
    form.addEventListener('submit', async event => {
        if (!window.fetch) return;
        event.preventDefault();
        if (submitting || !form.reportValidity() || (window.jQuery?.fn?.valid && !window.jQuery(form).valid())) return;
        submitting = true;
        button.disabled = true;
        button.innerHTML = '<span class="spinner-border spinner-border-sm" aria-hidden="true"></span> ' + text('Saving report...');
        status.textContent = text('Saving your report. Please wait.');
        form.setAttribute('aria-busy', 'true');
        let committed = false;
        try {
            const options = { method: 'POST', body: new FormData(form), credentials: 'same-origin',
                headers: { Accept: 'application/json', 'X-UniSphere-Maintenance-Report': '1' } };
            const response = window.UniSphereFeedback
                ? await window.UniSphereFeedback.request(form.action, options, { label: text('Saving your report. Please wait.'), blocking: true, element: form, timeout: 120000 })
                : await fetch(form.action, options);
            if (!response.ok || response.redirected || !response.headers.get('content-type')?.includes('application/json')) throw Error('Unexpected maintenance response');
            const result = await response.json();
            if (result.saved === true && Number.isInteger(result.id) && typeof result.redirectUrl === 'string') {
                const destination = new URL(result.redirectUrl, location.href);
                if (destination.origin !== location.origin) throw Error('Unexpected maintenance destination');
                committed = true;
                form.dispatchEvent(new CustomEvent('unisphere:form-saved', { bubbles: true }));
                form.removeAttribute('aria-busy');
                status.textContent = text('Report saved successfully.');
                if (result.created === true && window.UniSphereFeedback)
                    await window.UniSphereFeedback.success(text('Your maintenance report was submitted successfully.'), text('Your maintenance report has been recorded. You can follow it in My maintenance reports.'));
                location.assign(destination.href);
                return;
            }
            if (result.saved !== false || !result.errors) throw Error('Invalid maintenance response');
            if (result.hasSimilar === true) warning.hidden = false;
            const messages = Object.values(result.errors).flat().filter(message => typeof message === 'string' && message.trim());
            const message = messages.join(' ') || (result.hasSimilar ? text('Please review the similar issue warning before submitting.') : text('Unable to save the report. Please check the form.'));
            window.UniSphereFeedback?.message(status, message, result.hasSimilar ? 'warning' : 'error');
            if (!window.UniSphereFeedback) status.textContent = message;
            for (const [name, errors] of Object.entries(result.errors)) {
                const field = [...form.querySelectorAll('[data-valmsg-for]')].find(node => node.dataset.valmsgFor === name);
                if (field) field.textContent = errors.join(' ');
            }
            if (result.hasSimilar) warning.scrollIntoView({ block: 'center', behavior: matchMedia('(prefers-reduced-motion: reduce)').matches ? 'instant' : 'smooth' });
        } catch {
            if (committed) return;
            const message = text('The result could not be confirmed. Check My maintenance reports before trying again.');
            window.UniSphereFeedback?.message(status, message, 'error');
            if (!window.UniSphereFeedback) status.textContent = message;
        } finally {
            if (!committed) {
                submitting = false;
                button.disabled = false;
                button.innerHTML = originalButton;
                form.removeAttribute('aria-busy');
            }
        }
    });
    window.addEventListener('pageshow', () => { submitting = false; showPreviews(); button.disabled = !building.options.length || building.options.length === 1; });
})();
