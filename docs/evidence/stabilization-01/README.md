# POLICY-PLAYGROUND-STABILIZATION-01 — evidence

Date: 2026-12-01 (UTC 2026-12-02)
Commission: `POLICY-PLAYGROUND-STABILIZATION-01`

## Deployed content

| Identity | Value |
|---|---|
| Deployed commit | `95b14e6` (deployment run `46878352156`, success). App content deployed by `d827e48` (run `46870037759`: build job 143421478014 11m9s + deploy job 143427929801 8s) and `47661bf` (run `46872850801`); the later runs are identical app bytes. |
| Public URL | <https://jenolaszlo-sketch.github.io/policy-playground/> |
| Deployed runtime module | `_framework/dotnet.native.<hash>.wasm`, 21 397 202 B raw, SHA-256 recorded in the shipped `playground-integrity.json` |
| Staticlib provenance | cedar `fa4b6984…` (Rust 1.94.0), dogwood `d62f466d…` (Rust 1.99.1), as recorded in `docs/evidence/deploy-01-archived-repo/README.md` |

## What changed in this commission

1. **Static navigation.** GitHub Pages serves only the site root; path-form deep
   links return HTTP 404 and the shipped `404.html` is not reliably used as a
   fallback (verified against the then-live site). Routes now live in the URL
   fragment (`#/cedar?example=…`), reconciled with the Blazor router by
   `Services/HashRouting.cs`. Verified live: direct entry, refresh, browser
   back/forward, in-app link clicks, nav clicks and example switching.
2. **Mobile responsiveness.** The topbar navigation wrapped instead of forcing
   page-level horizontal overflow. Verified live at 320, 390, 768 and 1440 px:
   no page-level horizontal overflow; code editors keep their internal scrolling.
3. **Evidence preservation.** The archived repository's deployment evidence and
   the Emscripten workaround provenance are preserved in
   `docs/evidence/deploy-01-archived-repo/`.

## Local verification (pre-deploy)

- Native suite: **64 passed, 0 failed, 0 skipped**
  (`native/`, includes the FEAS-02 77-key native baseline parity, 11 examples,
  comparison, guard, error handling, 400 repeated evaluations, static subpath
  deployment checks).
- Chromium smoke suite: **14 passed, 0 failed**
  (`browser/local-smoke-14.*`), run against the exact artifact deployed by CI.
- Viewport checks at 320/390/768/1440: no page-level overflow; 0 external
  requests; 0 console/page errors.

## Live verification (post-deploy, this repository's URL)

| Check | Result |
|---|---|
| Startup / WASM initialization | both engines load; identities on the landing page |
| Cedar / Dogwood / Compare modes | all render and operate (direct fragment URLs) |
| Examples | selectable and executable |
| Refresh | route restored from the fragment (57 ms from cache) |
| Browser back/forward | correct route restoration |
| In-app navigation | nav links and home links work |
| Direct path URL (`/cedar`) | HTTP 404, app shell still renders the route via `404.html` + absolute base href (documented) |
| Mobile 320 / 390 | no page-level horizontal overflow |
| External requests | 0 |
| Console / network errors | 0 |
| First-load transfer (GitHub Pages) | 8 116 714 B total; 6 187 026 B for the combined wasm; load 227–558 ms |
| Firefox / WebKit | not available on the verification machine (no Playwright browser cache); Chromium-only qualification retained |

## Retained qualifications

- Chromium-only browser verification in this run (earlier Firefox evidence is
  recorded in `docs/evidence/` from prior commissions; no Safari claim).
- Path-form deep links return HTTP 404 on GitHub Pages; the fragment form is
  canonical.
- No external service, telemetry or backend was introduced; verified live.
- Maintenance mode is declared in the README and KNOWN-LIMITATIONS.md.