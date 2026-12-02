// PolicySharp Playground: tiny JS interop surface. Clipboard only; no telemetry, no network calls.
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
    }
};
