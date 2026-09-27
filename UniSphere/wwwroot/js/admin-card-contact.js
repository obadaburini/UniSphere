(() => {
    const contact = document.querySelector('[data-card-contact]');
    if (!contact) return;
    const button = contact.querySelector('[data-copy-message]');
    const message = contact.querySelector('[data-contact-message]');
    const status = contact.querySelector('[data-copy-status]');
    button.addEventListener('click', async () => {
        try {
            if (!navigator.clipboard?.writeText) throw Error('Clipboard unavailable');
            await navigator.clipboard.writeText(message.value);
            status.textContent = button.dataset.copied;
        } catch {
            message.focus(); message.select();
            status.textContent = button.dataset.copyFailed;
        }
    });
})();
