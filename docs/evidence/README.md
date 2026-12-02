# Evidence index

## CEDAR-DOGWOOD-PLAYGROUND-IMPL-01 (historical local verification)

These are executed results for the original implementation commission, not planned CI gates.

- `build-identity.json` — output of `tools/build-bridges.ps1`: exact source commits, Rust toolchains, Cargo.lock hashes, staticlib identities and commands.
- `playground-integrity.json` — manifest generated for the final publish, including the served fingerprinted WASM SHA-256 and embedded build identity.
- `native/native-tests.txt` — console transcript: **57 passed, 0 failed, 0 skipped**, including the 77-key FEAS-02 baseline, 11 examples, guard/error/adapter/repeat checks, and static Pages/subpath checks.
- `native/native-results.json` and `native/native-report.txt` — full scenario result keys and human-readable combined-execution report.
- `browser/BROWSER-RESULTS.md` — browser matrix and first-load transfer measurements.
- `browser/*.json`, `browser/*.txt` — complete browser reports (13/13 pass in each final run) and concise logs.
- `../screenshots/` — final Chromium and Firefox captures.

The native tests used the pinned staging `cedarsharp_native.dll` and verified Dogwood native DLL + manifest. Browser tests used `tools/serve.py` against `D:\temp\pg-publish\wwwroot`, both at root and under `/policy-playground/`; the server does not mask incorrect root-absolute requests in subpath mode.

The earlier FEAS-02 commission remains in its own research repository and was not rerun as a substitute for these playground checks. Its preserved baseline is compared here by the native runner, and the browser app independently executes both engines and all major UI paths.

## POLICY-PLAYGROUND-DEPLOY-01 (deployment verification)

`deploy-01/` contains the verification of the reconciled canonical implementation
and the GitHub Pages deployment. All counts below are executed results.

- `deploy-01/native-tests.txt` — native runner transcript: **64 passed, 0 failed, 0 skipped**, including the 77-key FEAS-02 baseline, all 11 examples, the shared adapter-vs-direct-Cedar comparison, guard/error/trusted-runtime/repeat checks, and static Pages/subpath checks.
- `deploy-01/native-results.json`, `deploy-01/native-report.txt` — result keys and combined-execution report.
- `deploy-01/browser/chromium-smoke.*`, `deploy-01/browser/firefox-smoke.*` — 14/14 checks in each browser against the local subpath artifact.
- `deploy-01/hosted/chromium-smoke.*`, `deploy-01/hosted/firefox-smoke.*` — 14/14 checks against the live GitHub Pages URL.
- `deploy-01/hosted/chromium-full-integrity.*` — hosted `?integrity=full` run, also 14/14, including the served-WASM re-hash.
- `deploy-01/playground-integrity.json` — integrity/provenance manifest written for the local artifact. The hosted manifest is fetched from the live URL and its identity is recorded in `DEPLOY01-REPORT.md`.
- `../screenshots/compare-agree.png`, `../screenshots/firefox-compare.png` — comparison page captures.
- `../screenshots/hosted-home.png` — live hosted home page capture.
- `DEPLOY01-REPORT.md` (repository root) — hosted URL, workflow run, deployed commit, hosted transfer measurements, and the terminal disposition.

Hosted verification was run against the public URL after deployment, not against
the local server. Hosted WASM encoding and transfer sizes are reported separately
from the local Brotli-server numbers.
