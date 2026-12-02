# PolicySharp Playground

A browser-only, interactive playground for the **CedarSharp** and **DogwoodSharp** .NET libraries. It uses the actual upstream Cedar and Dogwood Rust engines, compiled to WebAssembly and statically linked into a standalone .NET 10 Blazor WebAssembly app. There is no backend, database, authentication, analytics, telemetry, or server-side policy evaluation.

**Live playground:** <https://jenolaszlo-sketch.github.io/policy-playground/>

> Browser authorization is a demonstration/local evaluation aid, **not a trusted enforcement boundary** for protected server resources. The DogwoodSharp.CedarSharp adapter is experimental and fail-closed.

This is the canonical implementation. The earlier `jenolaszlo-sketch/cedar-dogwood-wasm-playground` repository is preserved as a historical implementation; its direct Cedar-vs-adapter comparison mode was reconciled into this app rather than maintained as a second playground.

## What you can do

- **Cedar:** edit policies, schema, entities, principal, action, resource, and context; parse policies/schema, validate, and authorize. Results include Allow/Deny, a visibly distinct **Allow with policy errors**, determining policy IDs, structured diagnostics, elapsed time, and expandable raw JSON.
- **Dogwood:** edit policies, action schema, optional macro library/distincter, entities, and request; parse, validate/lower, inspect macro-expanded rules, lowered Cedar policies and augmented schema, and evaluate through the clearly labeled experimental adapter. The temporal example uses only the explicit trusted-runtime snapshot.
- **Compare:** lower a self-contained Dogwood policy set once, evaluate the same request through the experimental `DogwoodSharp.CedarSharp` adapter and directly against the lowered Cedar policy set with CedarSharp, and see whether the two decisions agree. Agreement is demonstrated per example, not as general language equivalence; temporal/provider rules require a trusted runtime and are evaluated on the Dogwood page.
- Load, edit, and reset **11 verified examples**: basic authorization, default Deny, RBAC, ownership, ABAC, forbid precedence, Allow-with-errors, Dogwood macros, lowering/evaluation, temporal authorization, and AI-agent tool authorization.
- Open **About & integrity** to inspect runtime identities and the shipped build/provenance manifest.

## Live deployment

<https://jenolaszlo-sketch.github.io/policy-playground/>

The site is deployed from `main` by `.github/workflows/playground.yml`: the workflow checks out the pinned submodules, builds both Rust staticlibs with their pinned toolchains and `--locked`, publishes the Blazor WASM app, runs a Chromium smoke test against the exact Pages artifact, and deploys with the standard GitHub Pages actions. The workflow run, deployed commit, and hosted transfer measurements are recorded in `DEPLOY01-REPORT.md`.

![PolicySharp Playground Cedar example](docs/screenshots/cedar-basic-allow.png)

## Source and dependency identity

The canonical repositories are included as read-only inputs, pinned by git submodule:

| Input | Pinned commit | Bridge toolchain |
|---|---|---|
| `external/cedar-sharp` | `a25181d17603381e42adde60613f7a49d5309a2b` | Rust 1.94.0, `wasm32-unknown-emscripten`, `--locked` |
| `external/dogwood-sharp` | `298dfd56da8f88405b16ecb67a68d021d0dce610` | Rust 1.99.1, `wasm32-unknown-emscripten`, `--locked` |

The app consumes experimental managed copies under `lib/`, derived from the proven FEAS-02 browser adaptations. `lib/PROVENANCE.md` and `lib/patches/` document every divergence; this is not a silent permanent fork. The only Rust source change is made to a copied manifest: `crate-type = ["staticlib"]`. There is no research-only panic export and the crates/toolchains are not consolidated.

`tools/build-bridges.ps1` writes `artifacts/build-identity.json`; `tools/write-integrity-manifest.ps1` embeds it in the published `playground-integrity.json`, together with the served WASM SHA-256. Runtime identity fields are always checked. Re-hashing the served WASM in the browser is explicit opt-in via `?integrity=full`.

## Prerequisites

- .NET SDK **10.0.401** (`global.json`; `rollForward: latestPatch`)
- Rust **1.94.0** and **1.99.1**, each with `wasm32-unknown-emscripten`
- PowerShell 7 (`pwsh`) for the portable scripts; Windows PowerShell also works for the documented local flow
- Python 3 for the static server/image generator
- Node.js 20+ and Playwright-core 1.65.1 for browser smoke tests

Install the Rust pieces:

```powershell
rustup toolchain install 1.94.0 --profile minimal
rustup toolchain install 1.99.1 --profile minimal
rustup target add wasm32-unknown-emscripten --toolchain 1.94.0
rustup target add wasm32-unknown-emscripten --toolchain 1.99.1
```

Clone with the pinned inputs:

```powershell
git clone --recurse-submodules <repository-url>
cd policy-playground
# If already cloned without submodules:
git submodule update --init --recursive
```

## Build and run locally

From the repository root:

```powershell
# 1. Build both Rust bridges from the pinned submodules (can take several minutes cold).
pwsh tools/build-bridges.ps1

# 2. Make a private copy of the .NET Emscripten tools with the Binaryen-117
#    compatibility filter. The installed .NET packs are never modified.
pwsh tools/prepare-emscripten-tools.ps1 -OutDir artifacts/emsdk-tools

# 3. Publish the standalone app.
dotnet publish src/PolicySharp.Playground/PolicySharp.Playground.csproj -c Release `
  -p:EmscriptenSdkToolsPath="$($PWD.Path)/artifacts/emsdk-tools/" `
  -o artifacts/publish

# 4. Add GitHub Pages files and the source/dependency identity manifest.
pwsh tools/prepare-pages.ps1 -Wwwroot artifacts/publish/wwwroot
pwsh tools/write-integrity-manifest.ps1 -Wwwroot artifacts/publish/wwwroot

# 5a. Serve at a repository-relative subpath (recommended; matches Pages).
python tools/serve.py artifacts/publish/wwwroot 5211 policy-playground
# Open http://127.0.0.1:5211/policy-playground/

# 5b. Or serve at the root.
python tools/serve.py artifacts/publish/wwwroot 5210
# Open http://127.0.0.1:5210/
```

On the original verification machine, `-p:EmscriptenSdkToolsPath=D:\temp\emsdk-tools-patched\` is the already-prepared equivalent of step 2. The override is necessary there because Emscripten 3.1.56 emits two feature flags rejected by the shipped wasm-opt 117. The Dogwood dependency also requires the csproj's `--enable-nontrapping-float-to-int` wasm-opt pass.

To verify the served WASM hash in the browser, open `?integrity=full` (for example `/policy-playground/?integrity=full`). This costs a second WASM fetch/hash; identity-only mode is the deliberate default and is not presented as full artifact verification.

## Automated verification

### Native tests

The native runner uses the **same** `PolicySharp.Playground.Core` scenario, examples, and comparison implementation as the browser. It runs **64 checks**: the preserved FEAS-02 77-key baseline, combined execution, all 11 examples, direct Cedar-vs-adapter comparison, structured errors, guard/stack-exhaustion regressions, the experimental adapter/trusted runtime, 400 repeated evaluations, and static publish layout.

Build the pinned native comparison assets (or point the properties at existing verified assets):

```powershell
rustup default 1.94.0
pwsh external/cedar-sharp/eng/Build-Native.ps1 -RuntimeIdentifier win-x64
rustup default 1.99.1
pwsh external/dogwood-sharp/eng/Build-Native.ps1 -RuntimeIdentifier win-x64

$env:CEDARSHARP_NATIVE_PATH = "$PWD/external/cedar-sharp/native/staging/win-x64/native/cedarsharp_native.dll"
$env:PLAYGROUND_TEST_OUT = "$PWD/artifacts/test-results/native"
dotnet run --project src/PolicySharp.Playground.Tests/PolicySharp.Playground.Tests.csproj -c Release `
  -p:DogwoodSharpNativeDll="$PWD/external/dogwood-sharp/artifacts/native/runtimes/win-x64/native/dogwoodsharp_bridge.dll" `
  -p:DogwoodSharpNativeManifest="$PWD/external/dogwood-sharp/artifacts/native/runtimes/win-x64/native/dogwoodsharp-native.json" `
  -- "$PWD/artifacts/publish"
```

On the original Windows machine the csproj defaults also accept the prebuilt Dogwood assets under `D:\projects\dogwood-sharp\artifacts\aot\...`; overrides are recommended for portability. Safari is not tested on that Windows host and is recorded as untested.

### Browser smoke tests

Start the subpath server, then:

```powershell
# Local defaults use D:/temp/pw and the installed system Chrome.
node tools/smoke-playground.js chromium http://127.0.0.1:5211/policy-playground/ artifacts/test-results/browser/chromium
node tools/smoke-playground.js firefox http://127.0.0.1:5211/policy-playground/ artifacts/test-results/browser/firefox
node tools/smoke-playground.js chromium http://127.0.0.1:5211/policy-playground/ artifacts/test-results/browser/full --full-integrity
```

For a portable Playwright installation:

```powershell
npm install --prefix artifacts/pw playwright-core@1.65.1
node artifacts/pw/node_modules/playwright-core/cli.js install chromium firefox
$env:PLAYWRIGHT_CORE_PATH = "$PWD/artifacts/pw/node_modules/playwright-core"
# Optional: $env:CHROME_PATH = "C:/path/to/chrome.exe"
```

The smoke suite captures page errors/failed requests, WASM encoding and transfer metrics, exercises both engines, the guard and the comparison page, and writes screenshots. It runs **14 checks** per browser. Local first-load Chromium measurement on the verified build: **21,397,202 raw WASM bytes / 3,838,288 Brotli bytes**, about **5.44 MB total first-load transfer**.

GitHub Pages serves the WASM with **gzip**, not the Brotli sibling: the live
`dotnet.native` asset is **21,398,415 raw / 6,186,727 gzip bytes**, and the measured
first-load transfer is **8,114,630 bytes (~7.74 MiB)** in Chromium and Firefox. This
is the hosted number; it is not inferred from the local Brotli server. See
`DEPLOY01-REPORT.md` for the hosted run and measurements.

## GitHub Pages deployment

The public site is live at <https://jenolaszlo-sketch.github.io/policy-playground/>.
`.github/workflows/playground.yml` runs on pushes to `main` and on manual dispatch. It:

1. checks out the pinned submodules;
2. installs the .NET `wasm-tools` workload and the two pinned Rust toolchains;
3. builds both WASM staticlibs with `--locked`;
4. prepares the private Emscripten/Binaryen compatibility tools and publishes the app;
5. writes `.nojekyll`, `404.html`, and the integrity/provenance manifest;
6. runs the Chromium smoke suite against the exact artifact that will be deployed;
7. uploads the Pages artifact and deploys it with `actions/deploy-pages`.

No secrets, backend, paid hosting, or external runtime service is involved. Pages is configured with **GitHub Actions** as its source. The absolute base href, import map, `.nojekyll`, and precompressed `.br`/`.gz` siblings are included for project-site hosting.

**Deep links use the URL fragment.** GitHub Pages serves the site root only and returns a bare HTTP 404 for every other unmatched path (a shipped `404.html` is *not* used as a fallback — verified against the live site). Routes are therefore carried in the fragment: `<https://jenolaszlo-sketch.github.io/policy-playground/#/cedar?example=cedar-ownership>`. Direct entry, refresh, browser back/forward and in-app navigation all work; `Services/HashRouting.cs` reconciles the fragment with the Blazor router and keeps the address bar on the static-host-servable root path. Fragment links are never sent to the server, so no server-side rewrite is required.

## Maintenance mode

This repository is in **maintenance mode**: the playground is published and verified, and further changes require explicit owner reactivation. Only separately authorized defect correction, security remediation and compatibility maintenance are in scope; feature expansion, dependency upgrades and new versions are not. The future `CEDAR-DOGWOOD-WASM-PLAYGROUND-01` follow-on work remains a separate commission.

![Compare page: adapter and direct lowered Cedar agree](docs/screenshots/compare-agree.png)

## More documentation

- `ARCHITECTURE.md` — execution model, integrity, guard/trap behavior, worker investigation, and recommendations for eventual reusable browser-WASM package support.
- `KNOWN-LIMITATIONS.md` — security/performance/platform qualifications.
- `IMPL01-REPORT.md` — executed evidence, measurements, canonical-repository confirmation, and terminal disposition.
- `DEPLOY01-REPORT.md` — live URL, workflow run, deployed commit, hosted transfer measurements, and deployment disposition.
- `docs/evidence/` — committed native/browser result snapshots, including hosted runs.
- `LICENSE` (Apache-2.0) and `THIRD-PARTY-NOTICES.md` — project and dependency attribution.
- Upstream libraries: [CedarSharp](https://github.com/jenolaszlo-sketch/cedar-sharp), [DogwoodSharp](https://github.com/jenolaszlo-sketch/dogwood-sharp), [Cedar](https://github.com/cedar-policy/cedar), [Dogwood](https://github.com/cedar-policy/dogwood).
