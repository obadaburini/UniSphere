(() => {
    'use strict';
    const key = 'unisphere:get-trail';
    // Auth already owns its own switch/OTP flow; never record it as a back destination.
    if (/\/Account\/(?!Profile(?:\/|$)|AccessDenied(?:\/|$))/i.test(location.pathname)) {
        try { sessionStorage.removeItem(key); } catch { }
        return;
    }
    const safe = value => {
        if (typeof value !== 'string' || !value.trim()) return null;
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
    const lastPreviousIndex = trail.length - 1 - (trail.at(-1) === current ? 1 : 0);
    // Direct entries must not inherit unrelated destinations from an older visit.
    const referrer = document.referrer ? safe(document.referrer) : null;
    const previous = referrer && trail.includes(referrer)
        ? (referrer === current ? trail[lastPreviousIndex] : referrer) : null;
    const previousIndex = previous ? trail.lastIndexOf(previous) : -1;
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
        const fallback = safe(link.dataset.backFallback || link.getAttribute('href')) || '/';
        const destination = previous && previous !== current ? previous : fallback;
        if (link instanceof HTMLAnchorElement) link.href = destination;
        link.addEventListener('click', event => {
            if (event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
            if (hasChanges() && !confirm(document.body.dataset.unsavedWarning)) { event.preventDefault(); return; }
            allowExit = true;
            if (!(link instanceof HTMLAnchorElement)) {
                event.preventDefault();
                location.assign(destination);
            }
            // Navigate to a safe GET URL, not history.back(), which can replay a POST.
            save(previous ? trail.slice(0, previousIndex) : []);
        });
    });
})();
