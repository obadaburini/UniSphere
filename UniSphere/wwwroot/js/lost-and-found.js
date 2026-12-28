const reportText = window.uiText || ((key, ...args) => key.replace(/\{(\d+)\}/g, (m, i) => args[i] ?? m));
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
    const officeUnavailable = button.dataset.officeUnavailable === 'true';
    let processing = false;
    const isCard = () => form.querySelector('input[name="IsUniversityCard"]:checked')?.value === 'true';
    const showSelection = () => {
        filename.textContent = image.files?.[0]?.name || reportText("No image selected");
        hint.hidden = !isCard();
    };
    image.addEventListener('change', showSelection);
    form.querySelectorAll('input[name="IsUniversityCard"]').forEach(radio => radio.addEventListener('change', showSelection));
    showSelection();

    form.addEventListener('submit', event => {
        if (officeUnavailable) { event.preventDefault(); return; }
        if (processing) { event.preventDefault(); return; }
        // Do not lock the form when native or existing jQuery validation rejects it.
        if (event.defaultPrevented || !form.checkValidity()
            || (window.jQuery?.fn?.valid && !window.jQuery(form).valid())) return;
        processing = true;
        button.disabled = true;
        spinner.hidden = false;
        label.textContent = isCard() && image.files?.length ? reportText("Reading university card...") : reportText("Saving report...");
        status.textContent = isCard() && image.files?.length ? reportText("Analyzing card image. Please wait before submitting again.") : reportText("Saving your report. Please wait.");
        form.setAttribute('aria-busy', 'true');
    });
    window.addEventListener('pageshow', () => {
        processing = false;
        button.disabled = officeUnavailable;
        spinner.hidden = true;
        label.textContent = reportText("Save report");
        status.textContent = '';
        form.removeAttribute('aria-busy');
        showSelection();
    });
});
