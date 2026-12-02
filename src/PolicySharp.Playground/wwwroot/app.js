// PolicySharp Playground: tiny JS interop surface. Clipboard and fragment routing only;
// no telemetry, no network calls, no dependencies.
window.pg = {
    copy: async function (text) {
        try { await navigator.clipboard.writeText(text); }
        catch (e) {
            // fallback: select a temporary textarea so the user can copy manually
            var ta = document.createElement('textarea');
            ta.value = text; document.body.appendChild(ta); ta.select();
            try { document.execCommand('copy'); } catch (e2) { }
            document.body.removeChild(ta);
        }
    },

    // Fragment routing: GitHub Pages serves index.html only for the site root and returns a
    // bare 404 (no custom 404 page) for every other unmatched path, so routes are carried in
    // the URL fragment (#/cedar?example=ownership). Direct entry, refresh and browser
    // back/forward therefore all work on a static host.
    hashRoute: function () {
        var h = window.location.hash || '';
        if (h.indexOf('#/') === 0) { return decodeURIComponent(h.substring(2)); }
        return '';
    },
    setHashRoute: function (route) {
        // Normalize to <site root>#/<route>: the Blazor router rewrites the address bar to the
        // path form after a client-side navigation; putting the route back into the fragment
        // keeps the address bar on the static-host-servable root path, so reload always works.
        var basePath = new URL(document.baseURI).pathname;
        var desired = route ? ('#/' + route) : '';
        if ((window.location.pathname + window.location.search + window.location.hash) !== basePath + desired) {
            window.history.replaceState(window.history.state, '', basePath + desired);
        }
    },
    onHashChange: function (ref) {
        window.addEventListener('hashchange', function () { ref.invokeMethodAsync('HashChanged'); });
    },
    // In-app links: route clicks on fragment hrefs through the Blazor router. Plain anchors
    // with href="#/..." keep the URL shareable; the browser's own fragment navigation does not
    // reliably drive the Blazor router, so primary clicks are handled here (modified clicks
    // keep their default behaviour).
    onLinkClick: function (ref) {
        document.addEventListener('click', function (e) {
            var a = (e.target && e.target.closest) ? e.target.closest('a[href^="#/"]') : null;
            if (!a) { return; }
            if (e.ctrlKey || e.metaKey || e.shiftKey || e.altKey || e.button !== 0) { return; }
            e.preventDefault();
            ref.invokeMethodAsync('NavigateFromLink', decodeURIComponent(a.getAttribute('href').substring(2)));
        });
    }
};
