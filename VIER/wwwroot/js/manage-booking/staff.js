(() => {
    const root = document.documentElement;
    const mobile = window.matchMedia('(max-width: 760px)');

    function readPreference(key) {
        try { return localStorage.getItem(key); } catch { return null; }
    }
    function savePreference(key, value) {
        try { localStorage.setItem(key, value); } catch { /* Still applies on this page. */ }
    }

    let collapsed = readPreference('vier-booking-sidebar') === 'closed';
    root.classList.add('staff-js');
    root.dataset.theme = readPreference('vier-booking-theme') === 'dark' ? 'dark' : 'light';
    root.classList.toggle('sidebar-closed', collapsed && !mobile.matches);

    document.addEventListener('DOMContentLoaded', () => {
        const sidebar = document.querySelector('#staff-sidebar');
        const toggle = sidebar.querySelector('.sidebar-toggle');
        const openMenu = document.querySelector('.mobile-menu');
        const workArea = document.querySelector('.staff-main');
        const theme = document.querySelector('.theme-toggle');
        let drawerOpen = false;

        function syncNavigation() {
            const narrow = mobile.matches;
            const expanded = narrow ? drawerOpen : !collapsed;
            root.classList.toggle('sidebar-closed', !narrow && collapsed);
            root.classList.toggle('nav-open', narrow && drawerOpen);
            sidebar.inert = narrow && !drawerOpen;
            workArea.inert = narrow && drawerOpen;
            openMenu.setAttribute('aria-expanded', String(narrow && drawerOpen));
            toggle.setAttribute('aria-expanded', String(expanded));
            const label = narrow ? 'Close navigation' : expanded ? 'Collapse sidebar' : 'Expand sidebar';
            toggle.setAttribute('aria-label', label);
            toggle.title = label;
        }

        function setDrawer(open) {
            drawerOpen = open;
            syncNavigation();
            (open ? toggle : openMenu).focus();
        }

        function syncTheme() {
            const dark = root.dataset.theme === 'dark';
            const label = dark ? 'Switch to light mode' : 'Switch to dark mode';
            theme.querySelector('.theme-toggle-label').textContent = dark ? 'Light mode' : 'Dark mode';
            theme.setAttribute('aria-label', label);
            theme.title = label;
        }

        syncTheme();
        syncNavigation();
        requestAnimationFrame(() => root.classList.add('sidebar-ready'));
        theme.addEventListener('click', () => {
            root.dataset.theme = root.dataset.theme === 'dark' ? 'light' : 'dark';
            savePreference('vier-booking-theme', root.dataset.theme);
            syncTheme();
        });
        toggle.addEventListener('click', () => {
            if (mobile.matches) {
                setDrawer(false);
            } else {
                collapsed = !collapsed;
                savePreference('vier-booking-sidebar', collapsed ? 'closed' : 'open');
                syncNavigation();
            }
        });
        openMenu.addEventListener('click', () => setDrawer(true));
        document.querySelector('[data-close-menu]').addEventListener('click', () => setDrawer(false));
        document.addEventListener('keydown', event => {
            if (!drawerOpen) return;
            if (event.key === 'Escape') setDrawer(false);
            if (event.key === 'Tab') {
                const stops = Array.from(sidebar.querySelectorAll('a, button, input'))
                    .filter(element => element.getClientRects().length > 0);
                const first = stops[0], last = stops[stops.length - 1];
                if (event.shiftKey && document.activeElement === first) {
                    event.preventDefault();
                    last.focus();
                } else if (!event.shiftKey && document.activeElement === last) {
                    event.preventDefault();
                    first.focus();
                }
            }
        });
        mobile.addEventListener('change', () => {
            drawerOpen = false;
            syncNavigation();
            if (mobile.matches && sidebar.contains(document.activeElement)) openMenu.focus();
        });
    });
})();
