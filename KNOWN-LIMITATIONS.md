# Known limitations

## Security and authorization

- **Demo only; not an enforcement boundary.** Evaluation is browser-local and user-controlled. Do not use a browser result to protect a server resource. Production enforcement belongs in a trusted host with fail-closed checks such as `IsCleanAllow`.
- **The input guard is deliberately minimal.** The 256 KiB / bracket-depth-64 / JSON-depth-64 checks are not comprehensive denial-of-service protection. Wide expressions, large numbers of requests, memory pressure, and other expensive-but-shallow inputs are not fully bounded.
- **A native stack trap can kill the tab.** Upstream Cedar has no parser nesting limit. Inputs outside the guarded contract can exhaust the WASM stack; reload recovers but loses in-flight state. Dogwood handles its tested deep input with a depth-32 diagnostic. There is no worker/process isolation in this version.
- **Integrity is not code signing.** Identity fields are always checked; the served WASM is re-hashed only in explicit `?integrity=full` mode. The manifest and app are static files from the same origin, so this is provenance/consistency verification, not a signature or trusted publisher system.
- **The Dogwood adapter is experimental.** It is fail-closed and outside the stable qualified package path. No production qualification is claimed. Only supported trusted-runtime temporal semantics are exposed; arbitrary temporal/provider behavior is not inferred or invented.
- **Comparison is per example and self-contained only.** The Compare page demonstrates decision agreement for the specific request and example shown. It is not a language-equivalence proof, and it rejects temporal/provider lowerings that require a trusted runtime.
- **No privacy server exists.** Inputs remain in the browser, but browser extensions, local device access, screenshots, and the user's own copy actions are outside the app's control. There is no telemetry, account system, or persistent server storage.

## Compatibility and performance

- **Safari/WebKit is untested.** Verification ran on Windows with Chromium and Playwright Firefox 159.0. No Safari claim is made. No new VM or paid infrastructure was used.
- **The combined payload is substantial.** The local build measured 21,397,202 raw WASM bytes / 3,838,288 Brotli bytes and about 5.44 MB first-load transfer. The hosted GitHub Pages build serves gzip: 21,398,415 raw / 6,186,727 gzip bytes and **8,114,630 bytes (~7.74 MiB)** first-load transfer. Full-integrity mode fetches the WASM again for hashing. Slow devices/networks will take longer.
- **Both engines share one module and tab.** This is convenient for the playground but wasteful for single-engine consumers and does not isolate one engine's native failure from the other. Separate per-engine packages are recommended for eventual reusable support.
- **WASM evaluation is slower than native desktop evaluation.** FEAS-02 measured sub-millisecond browser calls for the small scenario (about 0.37 ms Cedar, 0.87 ms Dogwood, 1.85 ms adapter) versus faster native calls. These are scenario-specific measurements, not throughput guarantees.
- **Cold builds require two Rust toolchains.** The pinned versions and lockfiles are intentional and must not be consolidated. The .NET 10.0.15 Emscripten 3.1.56 / Binaryen 117 metadata mismatch needs the documented private tools filter; the Dogwood dependency needs `--enable-nontrapping-float-to-int`.
- **The managed libraries are experimental vendored adaptations, not released browser NuGet packages.** Their provenance and patches are included. There is no assertion that the canonical CedarSharp or DogwoodSharp packages already support browser-WASM consumers.

## Product and test scope

- The 11 examples are instructional fixtures derived from existing tests, not a complete policy-language tutorial or conformance suite.
- The UI provides plain text editors, not syntax highlighting, autocomplete, debugging, file upload, sharing, accounts, or persistence across reloads.
- **Routes live in the URL fragment, not the path.** GitHub Pages serves only the site root and returns a bare HTTP 404 for any other unmatched path; a shipped `404.html` is *not* used as a fallback (verified against the live site). Deep links therefore look like `/policy-playground/#/cedar` rather than `/policy-playground/cedar`. Direct entry, refresh, browser back/forward and in-app navigation were all verified with fragment routing (`Services/HashRouting.cs`); a path-based deep link is not supported by the static host.
- The GitHub Actions workflow builds and deploys the app from pinned sources and runs a Chromium smoke suite against the deployable artifact. The full native suite (64 checks) and Firefox smoke run are recorded as local evidence; they are not re-executed in CI on every deployment.
- The repository is in maintenance mode: the playground is published and verified, and further change requires explicit owner reactivation. Only separately authorized defect correction, security remediation and compatibility maintenance are in scope.
- Canonical CedarSharp and DogwoodSharp repositories were not modified. This playground does not publish NuGet packages or change Hufu/host-policy behavior.
