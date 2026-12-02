# POLICY-PLAYGROUND-DEPLOY-01 — deployment report

## Terminal disposition

**A — deployed and verified.** The reconciled canonical playground is publicly served
from GitHub Pages, and the live URL passed the 14-check browser suite in both
Chromium and Firefox. Safari/WebKit remains untested on this Windows host; that
qualification is stated in the README and known-limitations documents and does not
change the disposition for the required browsers.

## Canonical repository and reconciliation

| Item | Result |
|---|---|
| Canonical repository | <https://github.com/jenolaszlo-sketch/policy-playground> (public) |
| Canonical local copy | `C:\Users\Laszlos\source\repos\policy-playground` |
| Branch | `main` |
| Prior implementation | `jenolaszlo-sketch/cedar-dogwood-wasm-playground` (preserved, archived) |
| Reconciliation | The prior repository's Cedar/Dogwood/Compare pages were reviewed. The canonical implementation already contained the pinned submodules, 11 examples, guard/error evidence, and browser/native harnesses. Its direct-Cedar-vs-adapter comparison was ported into `PolicySharp.Playground.Core/Comparison.cs` so the app and native tests execute identical logic; the prior repository was not maintained as a second playground. |

The earlier repository remains recoverable as a GitHub repository. Its Pages
deployment is superseded; it is archived rather than deleted.

## Public URL and workflow

| Item | Result |
|---|---|
| Public URL | <https://jenolaszlo-sketch.github.io/policy-playground/> |
| Pages source | GitHub Actions (`build_type=workflow`) |
| Workflow | `.github/workflows/playground.yml` |
| Successful deployment run | `46818315577` — <https://github.com/jenolaszlo-sketch/policy-playground/actions/runs/46818315577> |
| Deployed commit | `653c8fd207bf4c04a9dd50940af13dbcf3c7f87b` |
| Deployment environment | `github-pages` |
| Concurrency | `policy-playground-pages`, `cancel-in-progress: false` |

The workflow builds both Rust staticlibs from the pinned submodules with their
pinned toolchains and `--locked`, installs the .NET `wasm-tools` workload, prepares
the private Emscripten/Binaryen compatibility tools, publishes the standalone app,
runs the Chromium smoke suite against the exact Pages artifact, writes
`.nojekyll`/`404.html`/`playground-integrity.json`, and deploys with
`actions/upload-pages-artifact@v3` + `actions/deploy-pages@v4`.

No backend, database, secrets, paid hosting, telemetry, or external runtime service
is used.

## Deployed source identity

| Input | Pin |
|---|---|
| CedarSharp submodule | `a25181d17603381e42adde60613f7a49d5309a2b` |
| DogwoodSharp submodule | `298dfd56da8f88405b16ecb67a68d021d0dce610` |
| Cedar bridge toolchain | Rust 1.94.0, `wasm32-unknown-emscripten`, `--locked` |
| Dogwood bridge toolchain | Rust 1.99.1, `wasm32-unknown-emscripten`, `--locked` |
| .NET SDK | 10.0.401 |
| Blazor WebAssembly package | 10.0.12 |

The published `playground-integrity.json` embeds the build identity and the
fingerprinted combined `dotnet.native.<hash>.wasm` SHA-256. Identity fields are
always checked at load; re-hashing the served WASM is explicit `?integrity=full`
opt-in.

## Verification

### Local, against the final source

- Native runner: **64 passed, 0 failed, 0 skipped** (`docs/evidence/deploy-01/native-tests.txt`).
- Chromium subpath smoke: **14/14**.
- Firefox subpath smoke: **14/14**.
- Local first-load Chromium transfer: **5,447,754 bytes**; WASM **3,838,288 Brotli /
  21,397,202 raw bytes** (local server negotiates Brotli).

### Hosted, against the public URL

The deployment run completed `build` in 16m31s and `deploy` in 16s. The live site
was then tested directly at <https://jenolaszlo-sketch.github.io/policy-playground/>:

- Chromium: **14/14 passed**.
- Firefox: **14/14 passed**.
- Chromium `?integrity=full`: **14/14 passed**, including the served-WASM re-hash.

Hosted WASM asset: `_framework/dotnet.native.0tzym19yt7.wasm`, **21,398,415 bytes**,
SHA-256 `3c8c33b9768feccf826404d13e7b16cd687e3c95847b9a8fd0b59f53b6cb67a9`.
GitHub Pages served it as `Content-Encoding: gzip`, **6,186,727 transfer bytes**.
It did **not** serve the Brotli sibling. Total first-load transfer on the live site
was **8,114,630 bytes (~7.74 MiB)** in both browsers, versus 5,447,754 bytes on the
local Brotli server. The hosted payload is therefore about 2.67 MB larger than the
local measurement.

The hosted fingerprint (`0tzym19yt7`) and SHA-256 differ from the local build
(`n7d78dcgd9`, `a35a16d4…`), although the submodule commits, lockfiles, Rust
toolchains, .NET SDK and package versions are the same. Builds are pinned and
rebuildable, but this report does **not** claim byte-identical reproducibility across
build environments.

Deep links (`/cedar`, `/dogwood`, `/compare`, `/about`) return HTTP 404 with
`404.html` before Blazor routes them. Each hosted run recorded exactly four such
expected fallbacks and no missing assets, failed requests, page errors, or other
HTTP errors.

## Security and operating boundary

- Evaluation is entirely browser-local and user-controlled. It is **not a trusted
  enforcement boundary**; a browser result must not protect a server resource.
- The DogwoodSharp.CedarSharp adapter is experimental and fail-closed. Only
  self-contained lowerings are compared; temporal/provider rules require the
  explicit trusted runtime and are evaluated on the Dogwood page.
- The mandatory input guard is deliberately minimal and is not comprehensive
  denial-of-service protection. A native stack trap can still terminate the tab.
- Integrity/provenance is consistency evidence, not code signing. Manifest and app
  are static files from the same origin.
- GitHub Pages serves deep links through `404.html` with HTTP 404 before client-side
  routing; only one-level SPA routes are supported.

## Final repository state

- `main` contains the implementation, comparison mode, deployment workflow,
  attribution, deployment evidence, and this report.
- `docs/evidence/deploy-01/` holds the native/browser results and integrity manifest.
- The old `cedar-dogwood-wasm-playground` repository is archived with a pointer to
  the canonical repository.
- Canonical CedarSharp and DogwoodSharp repositories were not modified. No NuGet
  package was published and no Hufu/host-policy behavior was changed.
