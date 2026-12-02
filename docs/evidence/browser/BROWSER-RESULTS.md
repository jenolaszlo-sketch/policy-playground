# Browser verification results

Executed locally on Windows against the published static site. Each run completed the same 13 checks: both native identities, metadata/OG image, Brotli + transfer metrics, Cedar clean Allow/raw JSON, editing/reset, Allow-with-errors, parse errors, guard rejection, forbid precedence, Dogwood parse/lowering/adapter, temporal trusted runtime, disclosures, and absence of uncaught errors/failed requests.

| Run | Browser | Result | First-load transfer | First-load encoded body | First-load decoded body |
|---|---|---:|---:|---:|---:|
| `chromium-subpath` | Chromium 158.0.8127.88, `/policy-playground/` | **13/13 PASS** | 5,441,767 B | 5,424,967 B | 26,364,506 B |
| `chromium-root` | Chromium 158.0.8127.88, `/` | **13/13 PASS** | 5,441,767 B | 5,424,967 B | 26,364,506 B |
| `chromium-full-integrity` | Chromium 158.0.8127.88, `?integrity=full` | **13/13 PASS** | 9,280,355 B | 9,263,255 B | 47,761,708 B |
| `firefox-subpath` | Firefox 159.0 (Playwright build 1572), `/policy-playground/` | **13/13 PASS** | 5,454,542 B | 5,438,416 B | 26,415,984 B |

The combined native module in every identity-mode run was served with `Content-Encoding: br`: **21,397,202 decoded bytes / 3,838,288 encoded bytes**. TransferSize also includes per-resource overhead, hence the small difference from encodedBodySize. The full-integrity run's extra compressed WASM fetch accounts for its larger transfer; its About page confirms full mode and its Cedar identity carries the served-WASM hash (`a35a16d41991…`) instead of the staticlib provenance hash.

The JSON reports contain individual checks, all requests, console logs, and per-resource PerformanceResourceTiming entries. The `.txt` files are the concise check/log output. No page errors, request failures, crashes, or HTTP 4xx/5xx responses occurred in these final runs.

**Safari/WebKit: untested.** The verification host is Windows; no Safari result is inferred from Chromium/Firefox. Earlier failed attempts (missing fingerprint import map and a textarea binding defect) were corrected and are not hidden; the files here are the final passing runs on the corrected publish.

Screenshots are in `docs/screenshots/` (`home`, Cedar clean Allow, Cedar Allow-with-errors, Dogwood lowering, Dogwood temporal evaluation, and Firefox home).
