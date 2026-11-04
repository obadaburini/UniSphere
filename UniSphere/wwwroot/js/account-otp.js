(() => {
    'use strict';
    const initialize = () => document.querySelectorAll('[data-otp-field]').forEach(field => {
        if (field.dataset.otpReady) return;
        const source = field.querySelector('input[name="Code"]');
        const error = field.querySelector('[data-valmsg-for="Code"]');
        const label = field.querySelector('label');
        const row = field.querySelector('.otp-digits');
        if (!source || !error || !row || row.children.length !== 6) return;
        const digits = [...row.querySelectorAll('.otp-digit')];
        const normalize = value => value.replace(/[٠-٩۰-۹]/g, digit => String(digit.charCodeAt(0) % 16)).replace(/[^0-9]/g, '');
        const sync = () => {
            source.value = digits.map(input => input.value).join('');
            source.dispatchEvent(new Event('input', { bubbles: true }));
            source.dispatchEvent(new Event('change', { bubbles: true }));
        };
        const animate = input => {
            input.classList.remove('otp-entered');
            void input.offsetWidth;
            input.classList.add('otp-entered');
        };
        const fill = (value, start) => {
            const code = normalize(value).slice(0, 6);
            if (code.length === 6) start = 0;
            [...code].forEach((digit, offset) => {
                if (start + offset < 6) { digits[start + offset].value = digit; animate(digits[start + offset]); }
            });
            sync();
            digits[Math.min(start + code.length, 5)].focus();
        };
        for (let index = 0; index < 6; index++) {
            const input = digits[index];
            input.type = 'text'; input.inputMode = 'numeric'; input.maxLength = 1;
            input.autocomplete = index === 0 ? 'one-time-code' : 'off';
            input.className = 'otp-digit'; input.id = 'otp-digit-' + index;
            input.setAttribute('aria-label', label.textContent.trim() + ' ' + (index + 1) + ' / 6');
            input.setAttribute('aria-describedby', error.id);
            input.addEventListener('focus', () => input.select());
            input.addEventListener('input', () => {
                const value = normalize(input.value);
                input.value = value.slice(0, 1);
                if (value) fill(value, index); else sync();
            });
            input.addEventListener('paste', event => {
                event.preventDefault(); fill(event.clipboardData.getData('text'), index);
            });
            input.addEventListener('keydown', event => {
                if (event.key === 'Backspace') {
                    event.preventDefault();
                    const target = input.value || index === 0 ? input : digits[index - 1];
                    target.value = ''; target.focus(); sync();
                } else if (event.key === 'ArrowLeft' || event.key === 'ArrowRight') {
                    event.preventDefault(); digits[Math.max(0, Math.min(5, index + (event.key === 'ArrowLeft' ? -1 : 1)))].focus();
                } else if (event.key === 'Enter') {
                    event.preventDefault(); source.form.requestSubmit(source.form.querySelector('button[type="submit"]'));
                }
            });
        }
        field.dataset.otpReady = 'true';
        source.tabIndex = -1; source.setAttribute('aria-hidden', 'true');
        label.htmlFor = digits[0].id;
        [...normalize(source.value).slice(0, 6)].forEach((digit, index) => { digits[index].value = digit; });
        source.addEventListener('focus', () => (digits.find(input => !input.value) || digits[0]).focus());
        source.addEventListener('invalid', () => digits.find(input => !input.value)?.focus());
        // Also support browser autofill delivered to the original one-time-code field.
        source.addEventListener('input', event => { if (event.isTrusted) fill(source.value, 0); });
        const updateError = () => {
            const invalid = Boolean(error.textContent.trim());
            row.setAttribute('aria-invalid', String(invalid));
            digits.forEach(input => input.setAttribute('aria-invalid', String(invalid)));
            row.classList.toggle('otp-rejected', invalid);
        };
        new MutationObserver(updateError).observe(error, { childList: true, subtree: true, characterData: true });
        updateError();
        const form = source.form;
        let pending = false;
        const success = document.createElement('div');
        success.className = 'otp-success';
        success.setAttribute('role', 'status');
        const check = document.createElement('i');
        check.className = 'bi bi-check-lg';
        check.setAttribute('aria-hidden', 'true');
        success.append(check);
        row.append(success);
        form.addEventListener('submit', async event => {
            if (event.submitter?.formNoValidate) return; // Resend keeps its existing POST flow.
            event.preventDefault();
            if (pending || !form.reportValidity() || (window.jQuery && !window.jQuery(form).valid())) return;
            pending = true;
            const buttons = [...form.querySelectorAll('button[type="submit"]')];
            const body = new FormData(form); // Includes Code, identifier and the antiforgery token.
            buttons.forEach(button => { button.disabled = true; });
            digits.forEach(input => { input.readOnly = true; });
            form.setAttribute('aria-busy', 'true');
            try {
                const response = await fetch(form.action, {
                    method: 'POST', body, credentials: 'same-origin',
                    headers: { 'Accept': 'application/json', 'X-UniSphere-Otp': '1' }
                });
                if (!response.ok || response.redirected || !response.headers.get('content-type')?.includes('application/json')) throw Error('Unexpected OTP response');
                const result = await response.json();
                if (result.verified === true && typeof result.redirectUrl === 'string') {
                    const destination = new URL(result.redirectUrl, location.href);
                    if (destination.origin !== location.origin) throw Error('Invalid destination');
                    row.setAttribute('aria-invalid', 'false');
                    row.classList.remove('otp-rejected');
                    error.textContent = '';
                    error.classList.remove('field-validation-error');
                    const bounds = row.getBoundingClientRect();
                    digits.forEach(input => {
                        const box = input.getBoundingClientRect();
                        input.style.setProperty('--otp-merge-x', (bounds.x + bounds.width / 2 - box.x - box.width / 2) + 'px');
                        input.readOnly = true; input.blur();
                    });
                    const announcement = document.createElement('span');
                    announcement.className = 'visually-hidden';
                    announcement.textContent = document.documentElement.lang === 'ar' ? 'تم التحقق من الرمز بنجاح' : 'Code verified successfully';
                    success.append(announcement);
                    field.classList.add('otp-verified');
                    // The reset grant remains in TempData until this single navigation.
                    await new Promise(resolve => setTimeout(resolve, matchMedia('(prefers-reduced-motion: reduce)').matches ? 150 : 1000));
                    location.assign(destination.href);
                    return;
                }
                if (result.verified !== false || !result.errors) throw Error('Invalid OTP response');
                for (const [name, messages] of Object.entries(result.errors)) {
                    const target = [...form.querySelectorAll('[data-valmsg-for]')].find(span => span.dataset.valmsgFor === name);
                    if (target) {
                        target.textContent = messages.join(' ');
                        target.classList.toggle('field-validation-error', messages.length > 0);
                    } else if (messages.length) {
                        const summary = form.querySelector('[data-valmsg-summary]');
                        if (summary) { summary.textContent = messages.join(' '); summary.classList.remove('validation-summary-valid'); }
                    }
                }
                updateError();
                row.classList.remove('otp-rejected'); void row.offsetWidth; row.classList.add('otp-rejected');
                digits[0].focus();
            } catch {
                // Never replay a possibly consumed OTP after an uncertain network response.
                error.textContent = window.uiText?.('Something went wrong. Please try again.') || (document.documentElement.lang === 'ar' ? 'تعذر إتمام الطلب. حاول مرة أخرى.' : 'Unable to complete the request. Please try again.');
                updateError();
            } finally {
                if (!field.classList.contains('otp-verified')) {
                    pending = false;
                    buttons.forEach(button => { button.disabled = false; });
                    digits.forEach(input => { input.readOnly = false; });
                    form.removeAttribute('aria-busy');
                }
            }
        });
        source.form.addEventListener('reset', () => setTimeout(() => { digits.forEach(input => { input.value = ''; }); sync(); }, 0));
    });
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', initialize, { once: true });
    else initialize();
})();
