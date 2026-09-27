// Run against artifacts/lost-and-found-ui/create.html exported by the HTTP suite.
// Uses the actual Razor form, Bootstrap, jQuery validation, CSS and production script.
window.addEventListener('load', () => setTimeout(() => {
    const results = [];
    const check = (condition, name) => {
        if (!condition) throw new Error(name);
        results.push(name);
    };
    const form = document.querySelector('[data-report-form]');
    try {
        const yes = form.querySelector('#card-yes');
        const no = form.querySelector('#card-no');
        const input = form.querySelector('[data-image-input]');
        const button = form.querySelector('[data-submit-report]');
        const spinner = form.querySelector('[data-submit-spinner]');
        const hint = form.querySelector('[data-card-hint]');
        const label = form.querySelector('[data-submit-text]');
        const status = form.querySelector('[data-processing-status]');
        const filename = form.querySelector('[data-file-name]');
        check(form.querySelector('input:not([type="hidden"])') === yes, 'University-card question is first');
        check(!yes.checked && !no.checked, 'No default card answer');
        check(getComputedStyle(hint).display === 'none', 'Card hint initially hidden');
        check(input.type === 'file' && form.enctype === 'multipart/form-data', 'Native multipart upload retained');
        check(getComputedStyle(input).opacity === '0' && input.getBoundingClientRect().height > 40,
            'Styled upload overlays a usable native input');
        input.focus();
        check(document.activeElement === input && getComputedStyle(input.parentElement).outlineStyle === 'solid',
            'Upload is keyboard focusable with visible focus ring');
        check(filename.textContent === 'No image selected', 'Initial filename placeholder');
        const transfer = new DataTransfer();
        transfer.items.add(new File(['fixture'], 'card-photo.jpg', { type: 'image/jpeg' }));
        input.files = transfer.files;
        input.dispatchEvent(new Event('change', { bubbles: true }));
        check(filename.textContent === 'card-photo.jpg', 'Selected filename displayed');
        check(new FormData(form).get('Image').name === 'card-photo.jpg', 'Selected file included in form payload');
        // Exercise submission locking separately from the document-processing browser suite.
        input.value = '';
        yes.checked = true;
        yes.dispatchEvent(new Event('change', { bubbles: true }));
        const submissionFile = new DataTransfer();
        submissionFile.items.add(new File(['fixture'], 'card-photo.jpg', { type: 'image/jpeg' }));
        input.files = submissionFile.files;
        check(!hint.hidden && getComputedStyle(hint).display !== 'none', 'Yes shows card-analysis hint');
        const reporter = form.querySelector('[data-university-number]');
        reporter.value = 'abc20230118399';
        reporter.dispatchEvent(new Event('input', { bubbles: true }));
        check(reporter.value === '202301183', 'Reporter input strips letters and limits length');
        // Dispatch events without navigation; the real server submission is covered by HTTP tests.
        form.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
        check(!button.disabled && spinner.hidden, 'Invalid form does not enter processing state');
        form.querySelector('#FoundLocation').value = 'Library';
        const offices = form.querySelector('#SecurityOfficeId');
        offices.add(new Option('Fixture office', '1', true, true));
        check(form.checkValidity() && window.jQuery(form).valid(), 'Complete fixture passes both client validators: ' + [...form.querySelectorAll(':invalid')].map(x=>x.name+':'+x.validationMessage).join('; ') + JSON.stringify(window.jQuery(form).validate().errorList.map(x=>({name:x.element.name,message:x.message}))));
        const first = new Event('submit', { bubbles: true, cancelable: true });
        form.dispatchEvent(first);
        check(button.disabled && !spinner.hidden && getComputedStyle(spinner).display !== 'none', 'Valid submit disables button and shows spinner');
        check(label.textContent === 'Reading university card...' && status.textContent.includes('Analyzing card image'), 'Card analysis status shown');
        check(form.getAttribute('aria-busy') === 'true', 'Processing state announced accessibly');
        const second = new Event('submit', { bubbles: true, cancelable: true });
        form.dispatchEvent(second);
        check(second.defaultPrevented, 'Duplicate submission blocked');
        window.dispatchEvent(new Event('pageshow'));
        check(!button.disabled && spinner.hidden && !form.hasAttribute('aria-busy'), 'Back navigation resets processing state');
        no.checked = true;
        no.dispatchEvent(new Event('change', { bubbles: true }));
        check(hint.hidden, 'No hides card-analysis hint');
        form.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
        check(label.textContent === 'Saving report...', 'Normal item uses normal saving state');
        window.dispatchEvent(new Event('pageshow'));
        document.documentElement.dataset.browserChecks = 'passed';
    } catch (error) {
        document.documentElement.dataset.browserChecks = 'failed';
        results.push('FAILED: ' + error.message);
    }
    const output = document.createElement('pre');
    output.id = 'browser-check-results';
    output.textContent = results.join('\n') + '\nChecks passed: ' + results.filter(x => !x.startsWith('FAILED:')).length;
    document.body.append(output);
}, 0));
