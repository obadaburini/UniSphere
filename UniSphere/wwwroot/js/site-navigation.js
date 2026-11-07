(() => {
    'use strict';
    // Auth already owns its own switch/OTP flow; never record it as a back destination.
    if (document.body.classList.contains('auth-workspace') || /\/Account\/(?!Profile(?:\/|$))/i.test(location.pathname)) return;
    const key = 'unisphere:get-trail';
    const safe = value => {
        try {
            const url = new URL(value, location.href);
            if (url.origin !== location.origin || url.username || url.password) return null;
            if (/\/Account\/(?!Profile(?:\/|$))/i.test(url.pathname) || /\/(Logout|Delete|Read)(?:\/|$)/i.test(url.pathname)) return null;
            return url.pathname + url.search;
        } catch { return null; }
    };
    const current = safe(location.href);
    let trail = [];
    try { const stored = JSON.parse(sessionStorage.getItem(key) || '[]'); if (Array.isArray(stored)) trail = stored.map(safe).filter(Boolean).slice(-20); } catch { }
    const previousIndex = trail.length - 1 - (trail.at(-1) === current ? 1 : 0);
    const previous = trail[previousIndex];
    const save = values => { try { sessionStorage.setItem(key, JSON.stringify(values)); } catch { } };
    if (document.body.dataset.requestMethod === 'GET' && current && trail.at(-1) !== current) save([...trail, current].slice(-20));
    const dirty = new Set();
    let nativeSubmit = null, allowExit = false;
    const editable = form => form instanceof HTMLFormElement && form.method.toLowerCase() === 'post';
    ['input','change'].forEach(type => document.addEventListener(type, event => {
        const form = event.target.closest?.('form');
        if (editable(form)) dirty.add(form);
    }));
    document.querySelectorAll('form').forEach(form => { if (editable(form) && form.querySelector('.field-validation-error,.validation-summary-errors')) dirty.add(form); });
    document.addEventListener('submit', event => {
        const form = event.target;
        queueMicrotask(() => { nativeSubmit = !event.defaultPrevented && editable(form) ? form : null; });
    });
    ['unisphere:form-saved','unisphere:form-continue'].forEach(type => document.addEventListener(type, event => { const form = event.target.closest?.('form'); if(form) dirty.delete(form); }));
    const hasChanges = () => [...dirty].some(form => form.isConnected && form !== nativeSubmit);
    window.addEventListener('beforeunload', event => { if (!allowExit && hasChanges()) { event.preventDefault(); event.returnValue = ''; } });
    window.addEventListener('pageshow', () => { allowExit = false; nativeSubmit = null; });
    document.querySelectorAll('[data-site-back]').forEach(link => {
        if (previous && previous !== current) link.href = previous;
        link.addEventListener('click', event => {
            if (event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
            if (hasChanges() && !confirm(document.body.dataset.unsavedWarning)) { event.preventDefault(); return; }
            allowExit = true;
            // Navigate to a safe GET URL, not history.back(), which can replay a POST.
            save(previous ? trail.slice(0, previousIndex) : []);
        });
    });
})();
