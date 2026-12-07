// SIMS UI Quality Gate 01 – presentation-only responsive sidebar behavior.
// No authentication, permissions, form or business logic is changed.
(() => {
    'use strict';
    const sidebar = document.getElementById('simsSidebar');
    const opener = document.getElementById('simsMenuOpen');
    const closer = document.getElementById('simsSidebarClose');
    const overlay = document.getElementById('simsOverlay');
    if (!sidebar || !opener || !closer || !overlay) return;

    const mobileQuery = window.matchMedia('(max-width: 980px)');
    const isOpen = () => sidebar.classList.contains('is-open');
    const focusableSelector = 'a[href], button:not([disabled]), input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])';

    const close = (returnFocus = false) => {
        const wasOpen = isOpen();
        if (wasOpen && returnFocus && mobileQuery.matches) opener.focus();
        sidebar.classList.remove('is-open');
        overlay.hidden = true;
        document.body.classList.remove('sims-nav-open');
        opener.setAttribute('aria-expanded', 'false');
    };

    const open = () => {
        if (!mobileQuery.matches) return;
        sidebar.classList.add('is-open');
        overlay.hidden = false;
        document.body.classList.add('sims-nav-open');
        opener.setAttribute('aria-expanded', 'true');
        closer.focus({ preventScroll: true });
    };

    opener.addEventListener('click', open);
    closer.addEventListener('click', () => close(true));
    overlay.addEventListener('click', () => close(true));
    document.addEventListener('keydown', (event) => {
        if (!isOpen() || !mobileQuery.matches) return;
        if (event.key === 'Escape') { event.preventDefault(); close(true); return; }
        if (event.key !== 'Tab') return;
        const elements = Array.from(sidebar.querySelectorAll(focusableSelector))
            .filter(el => el.getClientRects().length > 0);
        if (!elements.length) return;
        const first = elements[0];
        const last = elements[elements.length - 1];
        if (event.shiftKey && document.activeElement === first) {
            event.preventDefault(); last.focus();
        } else if (!event.shiftKey && document.activeElement === last) {
            event.preventDefault(); first.focus();
        } else if (!sidebar.contains(document.activeElement)) {
            event.preventDefault(); first.focus();
        }
    });
    sidebar.addEventListener('click', (event) => {
        if (mobileQuery.matches && event.target.closest('a')) close(true);
    });
    const onViewportChange = () => {
        if (mobileQuery.matches && sidebar.contains(document.activeElement)) opener.focus();
        close();
    };
    onViewportChange();
    if (mobileQuery.addEventListener) mobileQuery.addEventListener('change', onViewportChange);
    else mobileQuery.addListener(onViewportChange);
})();
