// Bootstrap remains responsible for click, outside-click, Escape and arrow keys.
(() => {
    const account = document.querySelector('.account-menu');
    if (!account || !window.bootstrap) return;
    const button = account.querySelector('.account-toggle');
    const dropdown = bootstrap.Dropdown.getOrCreateInstance(button);
    const hover = window.matchMedia('(hover: hover) and (pointer: fine)');
    let closeTimer;
    const cancelClose = () => clearTimeout(closeTimer);
    account.addEventListener('pointerenter', event => {
        if (!hover.matches || event.pointerType === 'touch') return;
        cancelClose();
        dropdown.show();
    });
    account.addEventListener('pointerleave', event => {
        if (!hover.matches || event.pointerType === 'touch') return;
        cancelClose();
        closeTimer = setTimeout(() => dropdown.hide(), 180);
    });
    account.addEventListener('focusin', cancelClose);
    account.addEventListener('focusout', () => {
        setTimeout(() => {
            if (!account.contains(document.activeElement)) dropdown.hide();
        }, 0);
    });
})();
