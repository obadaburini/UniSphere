(() => {
    'use strict';
    const link = document.querySelector('[data-maintenance-notifications]');
    if (!link) return;
    fetch(link.dataset.maintenanceNotifications, { headers: { Accept: 'application/json' } }).then(response => response.ok ? response.json() : null).then(data => {
        if (!data || !Number.isInteger(data.count) || data.count < 1) return;
        const badge = link.querySelector('[data-notification-count]');
        badge.textContent = data.count > 99 ? '99+' : String(data.count); badge.hidden = false;
        link.setAttribute('aria-label', `${link.getAttribute('aria-label')} (${data.count})`);
    }).catch(() => { /* The notification list remains available if count retrieval fails. */ });
})();
