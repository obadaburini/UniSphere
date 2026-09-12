document.querySelectorAll('[data-university-number]').forEach(input => {
    input.addEventListener('input', () => { input.value = input.value.replace(/[^0-9]/g, '').slice(0, 9); });
});

document.querySelectorAll('[data-report-form]').forEach(form => {
    const image = form.querySelector('[data-image-input]');
    const filename = form.querySelector('[data-file-name]');
    const hint = form.querySelector('[data-card-hint]');
    const button = form.querySelector('[data-submit-report]');
    const spinner = form.querySelector('[data-submit-spinner]');
    const label = form.querySelector('[data-submit-text]');
    const status = form.querySelector('[data-processing-status]');
    let processing = false;
    const isCard = () => form.querySelector('input[name="IsUniversityCard"]:checked')?.value === 'true';
    const showSelection = () => {
        filename.textContent = image.files?.[0]?.name || 'No image selected';
        hint.hidden = !isCard();
    };
    image.addEventListener('change', showSelection);
    form.querySelectorAll('input[name="IsUniversityCard"]').forEach(radio => radio.addEventListener('change', showSelection));
    showSelection();

    form.addEventListener('submit', event => {
        if (processing) { event.preventDefault(); return; }
        // Do not lock the form when native or existing jQuery validation rejects it.
        if (event.defaultPrevented || !form.checkValidity()
            || (window.jQuery?.fn?.valid && !window.jQuery(form).valid())) return;
        processing = true;
        button.disabled = true;
        spinner.hidden = false;
        label.textContent = isCard() ? 'Reading university card...' : 'Saving report...';
        status.textContent = isCard() ? 'Analyzing card image. Please wait before submitting again.' : 'Saving your report. Please wait.';
        form.setAttribute('aria-busy', 'true');
    });
    window.addEventListener('pageshow', () => {
        processing = false;
        button.disabled = false;
        spinner.hidden = true;
        label.textContent = 'Save report';
        status.textContent = '';
        form.removeAttribute('aria-busy');
        showSelection();
    });
});
