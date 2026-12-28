// Only move the highlight. Bootstrap continues to own the dropdowns and links.
(() => {
    const nav = document.querySelector('.primary-nav');
    if (!nav) return;
    const links = [...nav.querySelectorAll(':scope > .nav-item > .nav-link')];
    const current = links.find(link => link.classList.contains('active'));
    current?.setAttribute('aria-current', 'page');
    let hovered = null;
    const target = () => links.find(link => link === document.activeElement) || hovered || current;
    let paint = 0;
    const move = (link, immediate = false) => {
        cancelAnimationFrame(paint);
        paint = requestAnimationFrame(() => render(link, immediate));
    };
    const render = (link, immediate = false) => {
        const bounds = link?.getBoundingClientRect(), parent = nav.getBoundingClientRect();
        if (immediate) nav.classList.add('nav-measuring');
        links.forEach(item => item.classList.toggle('nav-highlighted', item === link));
        nav.style.setProperty('--nav-visible', link ? '1' : '0');
        if (link) {
            nav.style.setProperty('--nav-x', `${bounds.left - parent.left}px`);
            nav.style.setProperty('--nav-y', `${bounds.top - parent.top}px`);
            nav.style.setProperty('--nav-width', `${bounds.width}px`);
            nav.style.setProperty('--nav-height', `${bounds.height}px`);
        }
        if (immediate) { void nav.offsetWidth; nav.classList.remove('nav-measuring'); }
    };
    links.forEach(link => {
        link.addEventListener('pointerenter', event => {
            if (event.pointerType === 'touch') return;
            hovered = link;
            move(target());
        });
    });
    nav.addEventListener('pointerleave', () => { hovered = null; move(target()); });
    nav.addEventListener('focusin', () => move(target()));
    nav.addEventListener('focusout', () => requestAnimationFrame(() => move(target())));
    nav.classList.add('nav-enhanced');
    render(current, true);
    const resize = new ResizeObserver(() => move(target(), true));
    resize.observe(nav);
    links.forEach(link => resize.observe(link));
    document.fonts?.ready.then(() => move(target(), true));
    document.getElementById('navbarSupportedContent')?.addEventListener('shown.bs.collapse', () => move(target(), true));
})();

// The reveal zone is the viewport's top edge, regardless of document scroll.
(() => {
    const header = document.querySelector('.site-header');
    if (!header) return;
    const touchLayout = matchMedia('(hover: none), (pointer: coarse)');
    let previousY = window.scrollY;
    let edgeIntent = false, frame = 0;
    const engaged = () => header.matches(':hover') || !!header.querySelector(':focus-visible')
        || !!header.querySelector('.dropdown-menu.show, .navbar-collapse.show');
    const show = () => header.classList.remove('header-hidden');
    const hide = () => { if (!engaged() && !edgeIntent) header.classList.add('header-hidden'); };
    window.addEventListener('scroll', () => {
        if (frame) return;
        frame = requestAnimationFrame(() => {
            const y = window.scrollY;
            if (y < 32 || engaged() || edgeIntent || (touchLayout.matches && y < previousY - 2)) show();
            else if (y > previousY + 2) hide();
            previousY = y;
            frame = 0;
        });
    }, { passive: true });
    document.addEventListener('pointermove', event => {
        if (event.pointerType === 'touch') return;
        edgeIntent = event.clientY <= 24;
        if (edgeIntent) show();
        else if (window.scrollY > 100 && !engaged()) hide();
    }, { passive: true });
    document.addEventListener('pointerout', event => { if (!event.relatedTarget) edgeIntent = false; });
    header.addEventListener('pointerleave', () => { if (window.scrollY > 100) hide(); });
    header.addEventListener('focusin', show);
    header.addEventListener('focusout', () => requestAnimationFrame(() => { if (window.scrollY > 100) hide(); }));
    header.addEventListener('shown.bs.collapse', show);
    window.addEventListener('pageshow', () => { previousY = window.scrollY; show(); });
})();
