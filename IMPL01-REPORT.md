# CEDAR-DOGWOOD-PLAYGROUND-IMPL-01 — Implementation report

**Date:** 2026-12-01  
**Local repository:** `C:\Users\Laszlos\source\repos\policy-playground` (branch `main`)  
**Intended public URL:** <https://jenolaszlo-sketch.github.io/policy-playground/>

## Terminal disposition

**B — FEASIBLE WITH EXPLICIT QUALIFICATIONS** (same qualitative bucket as the prerequisite FEAS-02 commission, carried forward because the playground uses the same experimental adapters and the same pinned sources/builds).

All deliverables were implemented locally and exercised. No activation of public deployment or NuGet publication was performed.

---

## Scope implemented

- **PolicySharp.Playground** — standalone .NET 10 Blazor WebAssembly app (`src/PolicySharp.Playground`).
- **PolicySharp.Playground.Core** — shared guard, FEAS-02 parity scenario, 11 verified examples (`src/PolicySharp.Playground.Core`).
- **PolicySharp.Playground.Tests** — native win-x64 test runner asserting the 77-key baseline, 11 examples, guard/error/adapter/repeat/Page checks (`src/PolicySharp.Playground.Tests`).
- **Vendored managed libraries** (`lib/`) — FEAS-02 experimental copies with provenance (`lib/PROVENANCE.md`, `lib/patches/`).
- **Pinned submodules** (`external/`) — `external/cedar-sharp` at `a25181d17603381e42adde60613f7a49d5309a2b`; `external/dogwood-sharp` at `298dfd56da8f88405b16ecb67a68d021d0dce610`.
- **Rust staticlibs** built from pinned sources (`tools/build-bridges.ps1`) into `artifacts/native/`.
- **Private Emscripten tools** for the Binaryen-117 flag workaround (`tools/prepare-emscripten-tools.ps1`).
- **Published static app** with fingerprint import map, `.nojekyll`, `404.html`, `playground-integrity.json`, Brotli `.br` siblings (`D:\temp\pg-publish\wwwroot`).
- **11 editable/resettable examples** derived only from existing test fixtures.
- **Native verification** — 57 checks passed (77-key baseline, combined execution, 11 examples, guard/stack regressions, error/adapter, 400 repeats, Pages/subpath layout).
- **Browser smoke tests** — 13/13 checks passed in four final runs:
  - Chromium root (`/`) — 13 PASS, 5.44 MB transfer
  - Chromium subpath (`/policy-playground/`) — 13 PASS, 5.44 MB transfer
  - Chromium full-integrity (`?integrity=full`) — 13 PASS, 9.28 MB transfer
  - Firefox subpath (`/policy-playground/`) — 13 PASS, 5.45 MB transfer
- **Screenshots** captured for both browsers (`docs/screenshots/`).
- **Documentation** — README, ARCHITECTURE, KNOWN-LIMITATIONS, BROWSER-RESULTS, evidence index.
- **Prepared GitHub Actions workflow** — manual dispatch, builds pinned inputs, runs native+Chromium+Firefox tests, deploys to Pages (`/.github/workflows/playground.yml`).
- **Canonical repositories unchanged** — verified.

---

## Measured evidence

| Metric | Value |
|---|---|
| Combined native WASM (raw) | 21,397,202 bytes |
| Combined native WASM (Brotli) | 3,838,288 bytes |
| First-load transfer (identity mode) | ~5.44 MB |
| First-load transfer (full integrity) | ~9.28 MB |
| Cedar browser eval (avg) | 0.37 ms (FEAS-02 comparable) |
| Dogwood browser eval (avg) | 0.87 ms |
| Adapter browser eval (avg) | 1.85 ms |
| Native repeat (400 calls) | ~80 ms total |

---

## Canonical repositories

- `C:\Users\Laszlos\source\repos\CedarSharp` — `git status` clean (only pre-existing user modifications: `docs/verification.md`, `src/CedarSharp/CedarText.cs`, `tests/CedarSharp.Tests/Program.cs`); no submodule changes pushed.
- `D:\projects\dogwood-sharp` — `git status` shows owner-side concurrent worktrees/publication changes unrelated to this commission; the pinned commit `298dfd56da8f88405b16ecb67a68d021d0dce610` is unmodified. No new worktrees, no pushes, no NuGet publication.
- `policy-playground` local repository commits only the playground source/tests/docs/tools.

---

## Qualifications preserved from FEAS-02

- Demo-only browser evaluation; not a trusted enforcement boundary.
- Input guard is minimal, not comprehensive DoS protection.
- Stack exhaustion trap possible with unguarded deep Cedar input; tab reload recovers.
- Worker isolation investigated and deferred (Mono WASM main-thread only; payload duplication).
- DogwoodSharp.CedarSharp adapter is experimental and fail-closed; no temporal semantics beyond the pinned trusted-runtime example.
- Safari/WebKit untested (Windows host).
- Integrity identity-only is the default; full WASM re-hash is explicit opt-in.

---

## Files delivered (local)

```
policy-playground/
├── src/
│   ├── PolicySharp.Playground/           # Blazor WASM app
│   ├── PolicySharp.Playground.Core/      # guard, scenario, 11 examples
│   └── PolicySharp.Playground.Tests/     # native parity + examples + guard + adapter + repeat + deploy
├── lib/
│   ├── CedarSharp/
│   ├── DogwoodSharp/
│   ├── DogwoodSharp.CedarSharp/
│   ├── PROVENANCE.md
│   └── patches/*.patch
├── external/
│   ├── cedar-sharp/                      # submodule at a25181d
│   └── dogwood-sharp/                    # submodule at 298dfd5
├── artifacts/
│   ├── native/                           # libcedarsharp_native.a, libdogwoodsharp_bridge.a
│   ├── build-identity.json
│   └── test-results/
├── tools/
│   ├── build-bridges.ps1
│   ├── prepare-emscripten-tools.ps1
│   ├── write-integrity-manifest.ps1
│   ├── prepare-pages.ps1
│   ├── serve.py
│   ├── generate-images.py
│   └── smoke-playground.js
├── docs/
│   ├── screenshots/                      # 6 PNGs (Chromium + Firefox)
│   └── evidence/
│       ├── browser/                      # 4 final JSON + TXT reports + BROWSER-RESULTS.md
│       ├── native/                       # native-tests.txt, native-results.json, native-report.txt
│       ├── build-identity.json
│       ├── playground-integrity.json
│       └── README.md
├── README.md
├── ARCHITECTURE.md
├── KNOWN-LIMITATIONS.md
├── IMPL01-REPORT.md
├── global.json
├── .gitignore
├── .github/workflows/playground.yml
└── wwwroot/ (in app project)             # .nojekyll, favicon, og-image, import-map index.html
```

---

## Stop condition

All mandatory deliverables produced and verified locally. No public deployment activation, no NuGet publication, no canonical-repository modifications, no pinned-dependency changes. The commission is complete.