// Public API reference of /{locale}/developers/api (Features/Developers/ApiDocsPage.razor, #557): mounts the Scalar
// API Reference on the contract served next to the app (developers/houseflow-api.openapi.json).
//
// The bundle (@scalar/api-reference, pinned in package.json, copied to wwwroot/lib/scalar by `npm run build:scalar`)
// is SELF-HOSTED and only loaded when this page asks for it: nothing leaves the origin of the site (CSP, RGPD: no CDN,
// no proxy, no telemetry, no third-party font). The colours come from the HouseFlow design tokens (CSS variables), so
// the reference follows the light / dark theme of the site; the dark flag below only drives what Scalar paints itself
// (code highlighting).
(function () {
    const BUNDLE = 'lib/scalar/standalone.js';
    const CONTRACT = 'developers/houseflow-api.openapi.json';

    // Scalar variables mapped on the design tokens (Styles/app.input.css). Declared on the elements the Scalar themes
    // use (.light-mode / .dark-mode, and the sidebar blocks that redefine them), after the theme.
    const CUSTOM_CSS = [
        '.scalar-app, .scalar-api-reference, .light-mode, .dark-mode, .light-mode .t-doc__sidebar, .dark-mode .t-doc__sidebar, .light-mode .scalar-card, .dark-mode .scalar-card {',
        '  --scalar-font: var(--font-sans, "Instrument Sans", system-ui, sans-serif);',
        '  --scalar-font-code: ui-monospace, SFMono-Regular, Menlo, Consolas, monospace;',
        '  --scalar-background-1: var(--background);',
        '  --scalar-background-2: var(--card);',
        '  --scalar-background-3: var(--segment);',
        '  --scalar-background-accent: var(--primary-soft);',
        '  --scalar-color-1: var(--foreground);',
        '  --scalar-color-2: var(--muted-foreground);',
        '  --scalar-color-3: var(--muted-foreground);',
        '  --scalar-color-accent: var(--primary-text);',
        '  --scalar-border-color: var(--border);',
        '  --scalar-color-green: var(--ok);',
        '  --scalar-color-red: var(--late);',
        '  --scalar-color-orange: var(--due);',
        '  --scalar-color-blue: var(--primary-text);',
        '  --scalar-button-1: var(--primary);',
        '  --scalar-button-1-color: var(--primary-foreground, #fff);',
        '  --scalar-button-1-hover: var(--primary-hover);',
        '  --scalar-sidebar-background-1: var(--background);',
        '  --scalar-sidebar-color-1: var(--foreground);',
        '  --scalar-sidebar-color-2: var(--muted-foreground);',
        '  --scalar-sidebar-border-color: var(--border);',
        '  --scalar-sidebar-item-hover-background: var(--accent);',
        '  --scalar-sidebar-item-hover-color: var(--foreground);',
        '  --scalar-sidebar-item-active-background: var(--primary-soft);',
        '  --scalar-sidebar-color-active: var(--primary-text);',
        '  --scalar-sidebar-search-background: var(--card);',
        '  --scalar-sidebar-search-border-color: var(--border);',
        '  --scalar-sidebar-search-color: var(--muted-foreground);',
        '}',
        // « Powered by Scalar »: a link to scalar.com in the sidebar footer, not wanted on the page (the licence notice ships in lib/scalar/LICENSE).
        '.scalar-app div:has(> a[href*="utm_source=powered-by"]) { display: none !important; }'
    ].join('\n');

    let current = null; // { app, container, observer, config }

    function isDark() {
        return document.documentElement.classList.contains('dark');
    }

    function loadBundle() {
        if (window.Scalar && typeof window.Scalar.createApiReference === 'function') return Promise.resolve();
        return new Promise(function (resolve, reject) {
            const script = document.createElement('script');
            script.src = BUNDLE; // relative to <base href>: same origin
            script.onload = function () {
                if (window.Scalar && typeof window.Scalar.createApiReference === 'function') resolve();
                else reject(new Error('Scalar bundle loaded without createApiReference'));
            };
            script.onerror = function () { reject(new Error('Scalar bundle could not be loaded')); };
            document.head.appendChild(script);
        });
    }

    function configuration(contract, dark) {
        return {
            content: contract,
            layout: 'modern',
            // The theme is the site's: colours through the tokens (customCss), the dark flag follows the <html> class.
            theme: 'default',
            customCss: CUSTOM_CSS,
            darkMode: dark,
            forceDarkModeState: dark ? 'dark' : 'light',
            hideDarkModeToggle: true,
            // Nothing third-party: no font from Scalar's CDN, no proxy (« Try it » is off), no telemetry, no AI agent,
            // no Scalar MCP link, no Open API Client, no developer tools / toolbar.
            withDefaultFonts: false,
            telemetry: false,
            persistAuth: false,
            hideClientButton: true,
            hideTestRequestButton: true,
            hideOpenInAiLinks: true,
            showDeveloperTools: 'never',
            showToolbar: 'never',
            agent: { disabled: true },
            mcp: { disabled: true },
            // The contract is downloadable from the page itself (link above the reference).
            documentDownloadType: 'none',
            hiddenClients: true,
            setPageTitle: function () { return document.title; }
        };
    }

    function unmount() {
        if (!current) return;
        try { current.observer.disconnect(); } catch (e) { }
        try { current.app.destroy(); } catch (e) { }
        if (current.container) current.container.textContent = '';
        current = null;
    }

    window.hf = window.hf || {};
    window.hf.apiReference = {
        // Resolves once the reference is mounted; rejects when the bundle or the contract cannot be loaded (the page then
        // shows its error message, the narrative sections and the download link stay).
        mount: function (container) {
            unmount();
            return Promise.all([
                loadBundle(),
                fetch(CONTRACT, { credentials: 'omit' }).then(function (response) {
                    if (!response.ok) throw new Error('Contract not available (' + response.status + ')');
                    return response.json();
                })
            ]).then(function (loaded) {
                const contract = loaded[1];
                const app = window.Scalar.createApiReference(container, configuration(contract, isDark()));
                // Follows the theme chosen on the site (hf.applyTheme toggles the class of <html>).
                // Only a change of the dark flag matters: Scalar itself writes classes on <html>, an unconditional
                // update would loop.
                let dark = isDark();
                const observer = new MutationObserver(function () {
                    if (!current || isDark() === dark) return;
                    dark = isDark();
                    current.app.updateConfiguration(configuration(contract, dark));
                });
                observer.observe(document.documentElement, { attributes: true, attributeFilter: ['class'] });
                current = { app: app, container: container, observer: observer };
            });
        },
        unmount: unmount
    };
})();
