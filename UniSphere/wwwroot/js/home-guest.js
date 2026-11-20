(() => {
    'use strict';
    const dialog = document.getElementById('guest-service-dialog');
    if (typeof dialog?.showModal !== 'function') return;

    const authLinks = [...dialog.querySelectorAll('a')];
    document.getElementById('services').addEventListener('click', event => {
        const link = event.target.closest('a[aria-haspopup="dialog"]');
        if (!link || dialog.open || event.button !== 0 ||
            event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) return;

        const service = new URL(link.href);
        if (service.origin !== location.origin) return;
        for (const authLink of authLinks) {
            const destination = new URL(authLink.href);
            destination.searchParams.set('returnUrl', service.pathname);
            authLink.href = destination.href;
        }

        event.preventDefault();
        dialog.showModal();
        dialog.addEventListener('close', () => link.focus({ preventScroll: true }), { once: true });
    });
})();
