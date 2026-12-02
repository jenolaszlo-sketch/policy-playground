# Evidence index

Final local verification for CEDAR-DOGWOOD-PLAYGROUND-IMPL-01. These are executed results, not planned CI gates.

- `build-identity.json` — output of `tools/build-bridges.ps1`: exact source commits, Rust toolchains, Cargo.lock hashes, staticlib identities and commands.
- `playground-integrity.json` — manifest generated for the final publish, including the served fingerprinted WASM SHA-256 and embedded build identity.
- `native/native-tests.txt` — console transcript: **57 passed, 0 failed, 0 skipped**, including the 77-key FEAS-02 baseline, 11 examples, guard/error/adapter/repeat checks, and static Pages/subpath checks.
- `native/native-results.json` and `native/native-report.txt` — full scenario result keys and human-readable combined-execution report.
- `browser/BROWSER-RESULTS.md` — browser matrix and first-load transfer measurements.
- `browser/*.json`, `browser/*.txt` — complete browser reports (13/13 pass in each final run) and concise logs.
- `../screenshots/` — final Chromium and Firefox captures.

The native tests used the pinned staging `cedarsharp_native.dll` and verified Dogwood native DLL + manifest. Browser tests used `tools/serve.py` against `D:\temp\pg-publish\wwwroot`, both at root and under `/policy-playground/`; the server does not mask incorrect root-absolute requests in subpath mode.

The earlier FEAS-02 commission remains in its own research repository and was not rerun as a substitute for these playground checks. Its preserved baseline is compared here by the native runner, and the browser app independently executes both engines and all major UI paths.
