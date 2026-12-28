(() => {
    'use strict';
    const initialize = () => document.querySelectorAll('[data-otp-field]').forEach(field => {
        if (field.dataset.otpReady) return;
        const source = field.querySelector('input[name="Code"]');
        const error = field.querySelector('[data-valmsg-for="Code"]');
        const label = field.querySelector('label');
        const row = field.querySelector('.otp-digits');
        if (!source || !error || !row) return;
        const digits = [...row.querySelectorAll('.otp-digit')];
        if (digits.length !== 6) return;
        const normalize = value => value.replace(/[\u0660-\u0669]/g, d => String(d.charCodeAt(0) - 0x0660)).replace(/[\u06f0-\u06f9]/g, d => String(d.charCodeAt(0) - 0x06f0)).replace(/[^0-9]/g, '');
        let pending = false;
        const sync = () => {
            source.value = digits.map(input => input.value).join('');
            source.dispatchEvent(new Event('input', { bubbles: true }));
            source.dispatchEvent(new Event('change', { bubbles: true }));
            if (!pending && digits.every(input => /^[0-9]$/.test(input.value))) queueMicrotask(() => {
                if (!pending) source.form.requestSubmit(source.form.querySelector('button[type="submit"]'));
            });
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
            input.type = 'text'; input.inputMode = 'numeric'; input.maxLength = 6;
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
        field.classList.add('otp-enhanced');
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
        const reduced = matchMedia('(prefers-reduced-motion: reduce)');
        const status = field.querySelector('[data-otp-status]');
        const indicator = field.querySelector('.otp-result');
        const pause = ms => new Promise(resolve => setTimeout(resolve, ms));
        const motion = async (element, frames, options) => {
            if (reduced.matches) return;
            const animation = element.animate(frames, options);
            await animation.finished.catch(() => {});
        };
        // Both outcomes share the same geometry and timeline. Boxes stay opaque until overlapping.
        const showResult = async verified => {
            indicator.querySelectorAll('path').forEach(path => path.getAnimations().forEach(animation => animation.cancel()));
            field.dataset.outcome = verified ? 'success' : 'error';
            const bounds = row.getBoundingClientRect();
            const offsets = digits.map(input => {
                const box = input.getBoundingClientRect();
                return bounds.left + bounds.width / 2 - box.left - box.width / 2;
            });
            digits.forEach(input => input.blur());
            await Promise.all(digits.map((input, index) => motion(input, [
                { transform: 'translateX(0) rotate(0deg)', color: 'var(--text)', offset: 0 },
                { transform: 'translateX(0) rotate(0deg)', color: 'transparent', offset: .18 },
                { transform: 'translateX(' + offsets[index] + 'px) rotate(' + (index % 2 ? 7 : -7) + 'deg) scale(.94)', opacity: 1, offset: .82 },
                { transform: 'translateX(' + offsets[index] + 'px) rotate(0deg) scale(1)', color: 'transparent', opacity: 1 }
            ], { duration: 620, easing: 'cubic-bezier(.65,0,.25,1)', fill: 'forwards' })));
            indicator.dataset.visible = 'true';
            digits.forEach(input => input.style.opacity = '0');
            await motion(indicator, [{ transform: 'scale(.94)' }, { transform: 'scale(1.09)', offset: .55 }, { transform: 'scale(1)' }], { duration: 360, easing: 'cubic-bezier(.22,1,.36,1)' });
            const paths = [...indicator.querySelectorAll(verified ? '.otp-check' : '.otp-cross')];
            await Promise.all(paths.map((path, index) => {
                const length = path.getTotalLength() + 1;
                return motion(path, [{ strokeDasharray: length, strokeDashoffset: length }, { strokeDasharray: length, strokeDashoffset: 0 }], { duration: 280, delay: index * 65, easing: 'ease-out', fill: 'forwards' });
            }));
            status.textContent = verified ? field.dataset.successText : error.textContent;
            if (!verified) await motion(indicator, [{ transform: 'translateX(0)' }, { transform: 'translateX(-4px)' }, { transform: 'translateX(4px)' }, { transform: 'translateX(-2px)' }, { transform: 'translateX(0)' }], { duration: 260, easing: 'ease-out' });
            await pause(reduced.matches ? 150 : verified ? 500 : 850);
            if (!verified) {
                indicator.dataset.visible = 'false';
                digits.forEach(input => { input.value = ''; input.style.opacity = ''; });
                source.value = '';
                await Promise.all(digits.map((input, index) => {
                    input.getAnimations().forEach(animation => animation.cancel());
                    return motion(input, [{ transform: 'translateX(' + offsets[index] + 'px) scale(.94)', opacity: 0 }, { transform: 'translateX(0) scale(1)', opacity: 1 }], { duration: 380, easing: 'cubic-bezier(.22,1,.36,1)' });
                }));
                delete field.dataset.outcome;
                status.textContent = '';
                digits.forEach(input => input.setAttribute('aria-invalid', 'true'));
            }
        };
        form.addEventListener('submit', async event => {
            if (pending) { event.preventDefault(); return; }
            if (event.submitter?.formNoValidate) return; // Resend keeps its existing POST flow.
            event.preventDefault();
            if (pending || !digits.every(input => /^[0-9]$/.test(input.value)) || !form.reportValidity() || (window.jQuery && !window.jQuery(form).valid())) return;
            pending = true;
            field.classList.add('otp-pending');
            status.textContent = field.dataset.pendingText;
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
                    field.classList.remove('otp-pending');
                    field.classList.add('otp-verified');
                    await showResult(true);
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
                field.classList.remove('otp-pending');
                if (result.errors.Code?.length) await showResult(false);
                else status.textContent = '';
                digits[0].focus();
            } catch {
                // Never replay a possibly consumed OTP after an uncertain network response.
                error.textContent = window.uiText?.('Something went wrong. Please try again.') || (document.documentElement.lang === 'ar' ? 'تعذر إتمام الطلب. حاول مرة أخرى.' : 'Unable to complete the request. Please try again.');
                status.textContent = '';
                updateError();
            } finally {
                if (!field.classList.contains('otp-verified')) {
                    field.classList.remove('otp-pending');
                    pending = false;
                    buttons.forEach(button => { button.disabled = false; });
                    digits.forEach(input => { input.readOnly = false; });
                    form.removeAttribute('aria-busy');
                }
            }
        });
        digits[0].focus();
        source.form.addEventListener('reset', () => setTimeout(() => { digits.forEach(input => { input.value = ''; }); sync(); }, 0));
    });
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', initialize, { once: true });
    else initialize();
})();
