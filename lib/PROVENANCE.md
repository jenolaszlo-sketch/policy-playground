# Vendored managed-library provenance

## Purpose

These are the experimental FEAS-02 browser-adapted copies of the real CedarSharp, DogwoodSharp, and DogwoodSharp.CedarSharp managed libraries. They are used because the canonical packages do not yet expose the qualified browser-WASM loading path needed by this playground. This is an explicit, reviewable adapter for the commission, not a silent permanent fork and not a claim that the canonical packages already ship browser support.

## Exact inputs

| Vendored project | Canonical source at pinned submodule commit | FEAS-02 source copied from |
|---|---|---|
| `lib/CedarSharp` | `external/cedar-sharp/src/CedarSharp` at `a25181d17603381e42adde60613f7a49d5309a2b` | `CedarDogwoodWasmResearch-01/feas02/managed/CedarSharp` |
| `lib/DogwoodSharp` | `external/dogwood-sharp/src/DogwoodSharp` at `298dfd56da8f88405b16ecb67a68d021d0dce610` | `CedarDogwoodWasmResearch-01/feas02/managed/DogwoodSharp` |
| `lib/DogwoodSharp.CedarSharp` | `external/dogwood-sharp/src/DogwoodSharp.CedarSharp` at the same commit | `CedarDogwoodWasmResearch-01/feas02/managed/DogwoodSharp.CedarSharp` |

FEAS-02 is already complete (disposition B) and its evidence was reused rather than repeated. The FEAS-02 native 77-key result baseline is preserved at `src/PolicySharp.Playground.Tests/testdata/feas02-native-baseline.json`.

## Reviewable differences

The complete current differences are generated with:

```powershell
git diff --no-index external/cedar-sharp/src/CedarSharp lib/CedarSharp > lib/patches/cedarsharp-feas02-browser-adapter.patch
git diff --no-index external/dogwood-sharp/src/DogwoodSharp lib/DogwoodSharp > lib/patches/dogwoodsharp-feas02-browser-adapter.patch
git diff --no-index external/dogwood-sharp/src/DogwoodSharp.CedarSharp lib/DogwoodSharp.CedarSharp > lib/patches/dogwoodsharp-cedarsharp-adapter-projectref.patch
```

(`git diff --no-index` returns 1 when differences exist; that is expected.)

The differences comprise:

- FEAS-02-marked browser-WASM loading branches in `NativeBridge.cs`, including the private `DllImport` declarations required by the Mono WASM PInvoke table;
- `BrowserAssetIntegrity.cs` in both bridge projects, with the integrity manifest renamed from `feas02-native-integrity.json` to `playground-integrity.json`;
- net10-only, non-package csproj files; the original assembly names remain `CedarSharp`, `DogwoodSharp`, and `DogwoodSharp.CedarSharp` so the adapter friend-assembly graph still works;
- playground friend assembly names (`PolicySharp.Playground`, `.Core`, `.Tests`) replacing the FEAS-02 host names;
- the adapter's project reference to the matching experimental CedarSharp copy instead of the released package;
- `lib/Directory.Build.props`, the same self-contained FEAS-02 build settings (implicit usings, nullable, latest language version, no packaging).

Public engine semantics and result diagnostics are not reimplemented by the playground. `EngineServices` adds only the mandatory input guard, UI-shaped operation wrappers, and timing/raw-response presentation.

## Native inputs

Rust sources come directly from the pinned submodules. `tools/build-bridges.ps1` copies them into ignored `artifacts/build/` and changes only the copied `Cargo.toml` from `cdylib,rlib` to `staticlib`. Builds use `cargo +1.94.0` and `cargo +1.99.1`, respectively, with `--release --target wasm32-unknown-emscripten --locked`. The FEAS-02 research-only panic export is not included.

Exact source commits, lockfile hashes, compiler versions, staticlib hashes, and commands are recorded in `artifacts/build-identity.json` and copied into the published manifest's `provenance` section.

## Updating

Do not casually edit these copies into an independent API. For a future canonical browser-supported package release, replace the vendored projects with package references and rerun the native/browser parity, guard, adapter, repeated-call, and subpath tests. Until then, re-copy from the accepted FEAS-02 source when needed and regenerate/review the patches above. Canonical repository changes, package publication, and Hufu integration are separate commissions.
