# Architecture

## 1. Process and execution model

`PolicySharp.Playground` is a standalone .NET 10 Blazor WebAssembly static application. It has no server project and makes no evaluation requests to a backend.

```text
Browser UI (Cedar / Dogwood / Compare pages)
        |
        v
EngineServices                         src/PolicySharp.Playground/Services
        |
        | mandatory PlaygroundInputGuard on every user-controlled input
        v
PolicySharp.Playground.Core            examples + FEAS-02 parity scenario + guard
        |                               + direct-vs-adapter comparison
        |
        v
Experimental managed library copies     lib/CedarSharp, lib/DogwoodSharp,
        |                               lib/DogwoodSharp.CedarSharp
        v
Private browser DllImport bridge declarations
        |
        v
cedarsharp_native + dogwoodsharp_bridge Rust staticlibs
  (separate pinned Rust 1.94.0 / 1.99.1 builds, --locked)
        |
        v
Single statically linked _framework/dotnet.native.<hash>.wasm
```

Both engines execute in the same Mono/Blazor WASM module and browser tab. The native test runner calls the same Core code against the pinned desktop libraries, which provides the comparison baseline and combined-execution coverage.

The bridge libraries need their FEAS-02 browser branch because the .NET WASM PInvoke export table is generated from `DllImport` declarations. `NativeLibrary.Load`/`GetExport` alone cannot resolve these statically linked exports. No raw pointers become public playground API; buffer ownership and UTF-8 conversion remain inside the library bridges.

## 2. Managed-source provenance

The `lib/` copies preserve assembly names and the adapter's `InternalsVisibleTo` relationship. Their differences from the pinned submodules are contained in reviewable patches:

- browser platform detection and direct bridge declarations;
- browser integrity manifest handling;
- net10-only, non-package project files and playground friend assembly names;
- the adapter's project reference to the matching experimental CedarSharp copy.

The integrity manifest name is `playground-integrity.json`. `lib/PROVENANCE.md` records the exact source locations and rationale. These copies are a commissioned experimental adapter, not an upstream package replacement or an unmarked permanent fork.

Rust sources are copied out of the pinned submodules at build time. Only the copied `Cargo.toml` changes from `cdylib,rlib` to `staticlib`; canonical sources and lockfiles are never edited. FEAS-02's research-only panic export is not used.

## 3. Integrity and identity model

There are three distinct things, deliberately not conflated:

1. **Runtime identity checks (always on).** Each bridge checks ABI, engine/bridge versions, Rust version, target and features in `playground-integrity.json`, then checks the identity returned by the loaded native engine itself.
2. **Served-artifact hash check (explicit full mode).** The manifest stores SHA-256 for the fingerprinted `dotnet.native.*.wasm`. `?integrity=full` prefetches that asset and hashes it in the browser before bridge initialization. Default identity mode does not claim this extra check. Full mode cost in the measured build is about 3.84 MB of additional compressed WASM transfer and hashing time.
3. **Source/build provenance.** `artifacts/build-identity.json` records submodule commits, Cargo.lock hashes, Rust compiler versions, staticlib sizes/hashes, .NET SDK, and exact build commands. It is embedded in the published manifest as provenance; a staticlib hash is not represented as a served-WASM hash.

Blazor WASM cannot synchronously wait for an HTTP request. `Program.cs` therefore prefetches the manifest (and WASM only in full mode) asynchronously and registers the bytes through the libraries' internal synchronous asset-fetch seam. The base URI comes from `NavigationManager.BaseUri`, so subpath hosting uses the same code as root hosting.

This model detects accidental identity/manifest mismatches and optionally a changed served module. It is not a signature/trust system: anyone who can replace both static site files and the manifest can replace the app. Trusted production enforcement remains a server-side responsibility.

## 4. Input guard and failure behavior

`EngineServices` calls `PlaygroundInputGuard` before every native operation, for every user-controlled policy/schema/entity/context/scope/trusted-runtime field:

- maximum 256 KiB UTF-8 bytes per text input;
- maximum bracket depth 64 for policy/schema-like text, with comments and strings skipped;
- maximum JSON depth 64, using System.Text.Json's non-recursive reader limit.

There is no normal-application guard bypass and no test hook in the UI. Rejection returns a visible guard result without a native call. Malformed but accepted inputs return library diagnostics or contained managed exceptions; they are never converted into an authorization success.

The guard is minimal, not comprehensive DoS protection. FEAS-02 demonstrated that upstream Cedar recursion can exhaust the roughly 5 MiB WASM stack at about 500 nested parentheses. Such a trap can terminate the tab with `Maximum call stack size exceeded`; reloading recovers, but in-flight state is lost. Dogwood instead returns a depth-32 diagnostic for deeply nested input. Guard tests cover the dangerous shapes so the normal app rejects them first.

## 5. Web Worker isolation investigation

**Decision: deferred; no worker implementation is claimed.**

A useful worker design would compile and run the complete Mono runtime and both managed engines inside a dedicated Web Worker, with asynchronous request/response messaging and a way to terminate/recreate the worker after a native trap. It would not be a small move of the existing `EngineServices` calls:

- this Blazor WASM build runs the Mono runtime and renderer on the main thread; the proven synchronous bridge path assumes that runtime instance;
- a second runtime would duplicate the 21.40 MB raw / 3.84 MB Brotli native module and managed assemblies, plus initialization memory/time;
- Blazor component state, `HttpClient` prefetching and JS interop would need a host/worker protocol and lifecycle rather than direct calls;
- shared-memory/threading would require cross-origin isolation headers that GitHub Pages does not provide, while a single-worker postMessage design does not need them;
- terminating a worker is a plausible containment boundary for stack exhaustion, but not for all CPU/memory exhaustion and not for malicious main-page script.

Recommendation: evaluate worker isolation only as a separate qualified packaging experiment with cold-load/memory measurements and trap-recovery tests. Do not describe the current tab-local model as trap-isolated.

## 6. Dogwood adapter and temporal data

Dogwood parse/validate/lower are direct DogwoodSharp operations. Evaluation is explicitly labeled experimental because `DogwoodSharp.CedarSharp` builds an immutable per-rule Cedar bundle from the native operation-4 export and evaluates through CedarSharp.

The adapter fails closed on malformed requests, validation failures, native failures, unknown policy identities, or missing trusted bindings. Only an error-free Allow sets `Authorized`. Temporal and provider values come only from `DogwoodTrustedRuntime`; the playground does not infer them from request context or claim support for arbitrary temporal semantics. Example 10 mirrors the pinned trusted-runtime fixture and its `r2t` distincter.

The Compare page uses the same Core operation as the native test runner. It lowers a self-contained Dogwood bundle once, evaluates the identical request through `DogwoodCedarAuthorizer` and directly through CedarSharp against the lowered `CedarPolicyText`, and reports decision agreement plus both diagnostic sets. It deliberately rejects non-self-contained (temporal/provider) lowerings: those require a trusted runtime and are evaluated on the Dogwood page. Agreement is per request, not a language-equivalence proof.

## 7. Static deployment

The publish uses `<base href="./"/>`, the .NET fingerprint placeholder, and an import map. `.nojekyll` prevents Jekyll from excluding `_framework`; `404.html` provides one-level SPA-route fallback; the Python test server reproduces Pages' precompressed `.br`/`.gz` negotiation and refuses to mask root-absolute asset requests during subpath tests.

The project base is `/policy-playground/`. OG metadata deliberately uses the final absolute project URL so LinkedIn can resolve `og:image`. The GitHub Actions workflow builds both staticlibs from the pinned submodules, publishes, runs the Chromium smoke suite against the exact Pages artifact, and deploys it with `actions/deploy-pages`. GitHub Pages serves deep links such as `/policy-playground/cedar` through `404.html` with HTTP 404 while the Blazor app boots and routes; the hosted smoke run distinguishes that expected fallback from a missing asset. Hosted WASM encoding and transfer size are measured from the real URL, not inferred from the local Brotli server.

## 8. Recommendations for reusable browser-WASM package support

1. **Move the browser branch upstream deliberately.** Add a supported `browser-wasm` RID/load path to CedarSharp and DogwoodSharp, retaining the desktop verification behavior and public API. Keep the adapter experimental until independently qualified.
2. **Package a build workload, not a prelinked `dotnet.native.wasm`.** Ship per-engine staticlibs, identity manifests, MSBuild `.props/.targets` for `NativeFileReference`/`EmccExportedFunction`, and documented Emscripten/Binaryen compatibility settings. Application-level linking avoids hiding the app's runtime version and other native dependencies.
3. **Define an asynchronous host initialization contract.** Replace the research sync-fetch seam with a supported host prefetch/registration API, and make identity-only vs full-hash modes explicit in package documentation.
4. **Offer separate engine packages and an opt-in combined meta-package.** Separate Cedar/Dogwood modules would substantially reduce payload for single-engine consumers; the combined app proves coexistence but should not force 21 MB on every consumer.
5. **Add a small input-limits policy API.** Size/depth limits should be configurable by the host with safe playground defaults. Document that parser traps remain possible outside guarded inputs and evaluate worker isolation separately.
6. **Publish reproducible consumer tests.** Include native-vs-WASM parity, subpath static hosting, Brotli, repeated calls, malformed responses, missing exports/manifests, trim/AOT analyzer checks where applicable, and Chromium/Firefox/WebKit coverage. Do not qualify Safari from Windows-only evidence.
7. **Resolve toolchain compatibility upstream.** Track the Emscripten metadata/Binaryen flag issue and the rhai nontrapping-float requirement as explicit versioned build contracts, rather than relying on a machine-local tools directory.
