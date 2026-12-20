// Boot splash label of index.html (#537: external file instead of an inline script, see boot.js). Loaded right
// after #app because it reads #hf-splash-label.
// Boot splash in the page's language (the /{locale} prefix; fr by default, like the app).
// Same text as async.loading, which App.razor shows while the session is restored.
(function () {
    if (location.pathname.split('/')[1] === 'en')
        document.getElementById('hf-splash-label').textContent = 'Loading…';
})();
