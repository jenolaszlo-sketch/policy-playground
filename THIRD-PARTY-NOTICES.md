# Third-party notices

This project bundles or links third-party components under their own licences.
Nothing here replaces or overrides those licences.

## Upstream Cedar

The Cedar policy engine (cedar-policy, cedar-policy-core, cedar-policy-formatter
and related crates, version 4.13.0) is

    Copyright Cedar Contributors
    Licensed under the Apache License, Version 2.0.

## Upstream Dogwood

The Dogwood language/syntax crates are pinned through the DogwoodSharp bridge
(`dogwood-language` / `dogwood-syntax` at upstream revision
`929f49e7305534ac61ef06cf8e47269c596dc851`) and follow that project's licence.

## Rust crates

The `wasm32-unknown-emscripten` static libraries are built with `--locked` from
the lockfiles in the pinned submodules:

- `external/cedar-sharp/native/Cargo.lock`
- `external/dogwood-sharp/native/dogwoodsharp-bridge/Cargo.lock`

Their transitive dependencies (including `rhai`, `psm`, `stacker`, `ahash`,
`serde`, `pest`/`pest_derive` and others) are licensed by their respective
authors under MIT or Apache-2.0 terms; consult each crate's distribution for
its licence text. The exact lockfile SHA-256 values are recorded in
`artifacts/build-identity.json` and embedded in the published
`playground-integrity.json`.

## .NET and toolchain components

- .NET runtime, ASP.NET Core and Blazor WebAssembly (MIT, © Microsoft Corporation)
- Emscripten toolchain (MIT, © Emscripten contributors) — used only as a build tool
- LLVM/wasm-opt (Apache-2.0 with LLVM exceptions) — used only as a build tool

## Project licences

- This repository: Apache-2.0 (`LICENSE`)
- The experimental CedarSharp and DogwoodSharp managed copies under `lib/`:
  Apache-2.0, inheriting from their canonical repositories
  (`jenolaszlo-sketch/cedar-sharp`, `jenolaszlo-sketch/dogwood-sharp`)
- `DogwoodSharp.CedarSharp` is an experimental adapter, not a qualified
  production package.

## Attribution and independence

This project is an independent technical demonstration. It is not affiliated
with, endorsed by, or a redistribution of the upstream Cedar or Dogwood
projects; those engines are linked as dependencies under their own licences.
The public playground is not a security product or a trusted authorization
enforcement boundary.
