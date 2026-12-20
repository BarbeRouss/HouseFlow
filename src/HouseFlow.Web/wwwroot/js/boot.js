// Boot script of index.html, loaded synchronously in <head> before app.js (#537: no inline script left but the
// import map, so the Content-Security-Policy needs no 'unsafe-inline' for scripts). It must stay synchronous and
// run before first paint: theme class, favicon and <html lang> are set here to avoid any flash.
// Apply the persisted theme before Blazor boots to avoid a flash of the
// wrong theme. Mirrors next-themes: attribute="class" on <html>, values
// light | dark | system (system resolves via prefers-color-scheme).
(function () {
    try {
        var stored = localStorage.getItem('houseflow_theme') || 'system';
        var isDark = stored === 'dark' ||
            (stored === 'system' && window.matchMedia('(prefers-color-scheme: dark)').matches);
        var el = document.documentElement;
        el.classList.remove('light', 'dark');
        el.classList.add(isDark ? 'dark' : 'light');
        document.getElementById('hf-theme-color').content = isDark ? '#121117' : '#f7f5f1';
    } catch (e) { }
})();
// Boot favicon: the fixed « ok » icon on public pages (P01–P04, P14, P15), « none » elsewhere
// until the global status is known (never green before the data). Same rule as AppIconService.
(function () {
    var parts = location.pathname.split('/').filter(Boolean);
    if (parts[0] === 'fr' || parts[0] === 'en') parts.shift();
    var publicPage = parts.length === 0 ||
        ['login', 'register', 'invitations', 'privacy', 'terms'].indexOf(parts[0]) >= 0;
    if (publicPage) document.getElementById('hf-favicon').href = 'icons/favicon-ok.svg';
})();
// <html lang> from the /{locale} prefix (fr by default, like the app); LocaleBoundary keeps it
// in step on later navigations.
document.documentElement.lang = location.pathname.split('/')[1] === 'en' ? 'en' : 'fr';
