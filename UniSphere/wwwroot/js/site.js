// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Keep each existing destructive POST action and antiforgery token intact.
(() => {
    const element = document.getElementById('delete-confirmation');
    if (!element || !window.bootstrap) return;
    const modal = bootstrap.Modal.getOrCreateInstance(element);
    const confirm = element.querySelector('[data-confirm-delete]');
    let pending, submitter, origin, approved;
    document.addEventListener('submit', event => {
        const form = event.target;
        if (!form.matches('form[data-confirm-deletion]')) return;
        if (approved === form) { approved = null; return; }
        event.preventDefault();
        pending = form;
        submitter = event.submitter;
        origin = document.activeElement;
        confirm.disabled = false;
        modal.show();
    });
    confirm.addEventListener('click', () => {
        if (!pending) return;
        const form = pending, button = submitter;
        pending = null;
        approved = form;
        confirm.disabled = true;
        modal.hide();
        form.requestSubmit(button || undefined);
        approved = null;
    });
    element.addEventListener('hidden.bs.modal', () => {
        pending = null;
        if (origin?.isConnected) origin.focus();
    });
})();
