# Deployment evidence from the archived repository (provenance)

CEDAR-DOGWOOD-WASM-DEPLOY-01 was commissioned against
jenolaszlo-sketch/cedar-dogwood-wasm-playground (baseline 7e5de50). That
repository was archived by the owner mid-commission and this repository became
the sole authoritative implementation and deployment target; its comparison mode
was reconciled here (commit 28c51d6). The archived repository is preserved as
historical provenance and must not be reactivated.

## Contents

- `browser/archived-repo-live-verification.log` — the live verification run
  against the deployed canonical playground (all Cedar/Dogwood/Compare surfaces,
  10 examples, engine identities, metrics, zero console/network errors).
- `browser/archived-repo-live-landing.png`, `.../live-mobile.png` —
  screenshots of the live deployment (landing and the mobile overflow finding).
- `patches/emscripten-binaryen-feature-filter.patch` — the original one-line
  Emscripten `BINARYEN_FEATURES` filter, never pushed to the archived
  repository. `tools/prepare-emscripten-tools.ps1` in this repository implements
  the same filter reproducibly (private tools copy; the installed .NET packs are
  never modified) — see README.md "Build and run locally" and KNOWN-LIMITATIONS.md.

## Applicability of the Emscripten workaround

Applies only when the .NET 10.0.15 wasm SDK is used: its bundled Emscripten
3.1.56 passes `--enable-bulk-memory-opt` and `--enable-call-indirect-overlong`
to its own wasm-opt 117, which rejects them. The filter removes exactly those two
obsolete metadata flags; it changes no application behaviour and the emitted
runtime module is byte-identical with and without it.