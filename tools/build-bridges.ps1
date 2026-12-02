# Builds both Rust bridges from the pinned submodules (external/cedar-sharp,
# external/dogwood-sharp) into artifacts/native as wasm32-unknown-emscripten staticlibs,
# each with its own pinned Rust toolchain, exactly as proven in FEAS-02:
#   - cedar bridge:  rust 1.94.0, --locked, crate-type patched to staticlib
#   - dogwood bridge: rust 1.99.1, --locked, crate-type patched to staticlib
# Also writes artifacts/build-identity.json (source commits, lock hashes, toolchain
# versions, staticlib SHA-256, exact commands) consumed by write-integrity-manifest.ps1.
#
# Canonical repositories are never modified: sources are copied to artifacts/build and
# patched there. Override CARGO_TARGET_DIR (env) to reuse a warm cargo cache.
param(
    [string]$OutDir = "$PSScriptRoot\..\artifacts\native",
    [string]$BuildDir = "$PSScriptRoot\..\artifacts\build"
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$env:PATH = "$env:USERPROFILE\.cargo\bin;$env:PATH"
$cedarSrc = "$repo\external\cedar-sharp\native"
$dogwoodSrc = "$repo\external\dogwood-sharp\native\dogwoodsharp-bridge"
foreach ($p in $cedarSrc, $dogwoodSrc) { if (-not (Test-Path $p)) { throw "missing pinned source: $p (run: git submodule update --init)" } }

New-Item -ItemType Directory -Force $OutDir, $BuildDir | Out-Null
$cedarBuild = "$BuildDir\cedar-native"
$dogwoodBuild = "$BuildDir\dogwood-bridge"
foreach ($pair in @(@($cedarSrc, $cedarBuild), @($dogwoodSrc, $dogwoodBuild))) {
    $src, $dst = $pair
    if (Test-Path $dst) { Remove-Item -Recurse -Force $dst }
    New-Item -ItemType Directory -Force $dst | Out-Null
    Get-ChildItem -LiteralPath $src -File -Recurse | Where-Object { $_.FullName -notmatch '\\target\\' } |
        ForEach-Object {
            $rel = $_.FullName.Substring($src.Length).TrimStart('\', '/')
            $target = Join-Path $dst $rel
            New-Item -ItemType Directory -Force (Split-Path $target -Parent) | Out-Null
            Copy-Item $_.FullName $target
        }
    # the only patch: staticlib instead of cdylib,rlib (wasm has no dynamic loading)
    $toml = "$dst\Cargo.toml"
    $text = Get-Content $toml -Raw
    $patched = $text -replace 'crate-type = \["cdylib", "rlib"\]', 'crate-type = ["staticlib"]'
    if ($patched -eq $text) { throw "crate-type patch did not apply in $toml" }
    Set-Content $toml $patched -NoNewline
}

$cedarTarget = if ($env:CARGO_TARGET_DIR) { $env:CARGO_TARGET_DIR } else { "$BuildDir\target-cedar" }
$dogwoodTarget = if ($env:DOGWOOD_CARGO_TARGET_DIR) { $env:DOGWOOD_CARGO_TARGET_DIR } else { "$BuildDir\target-dogwood" }

Push-Location $cedarBuild
$env:CARGO_TARGET_DIR = $cedarTarget
cargo +1.94.0 build --release --target wasm32-unknown-emscripten --locked
if ($LASTEXITCODE -ne 0) { throw "cedar bridge build failed" }
Copy-Item "$cedarTarget\wasm32-unknown-emscripten\release\libcedarsharp_native.a" "$OutDir\libcedarsharp_native.a" -Force
$cedarRust = (rustc +1.94.0 --version).Trim()
$cedarLock = (Get-FileHash "$cedarBuild\Cargo.lock" -Algorithm SHA256).Hash.ToLowerInvariant()
Pop-Location

Push-Location $dogwoodBuild
$env:CARGO_TARGET_DIR = $dogwoodTarget
cargo +1.99.1 build --release --target wasm32-unknown-emscripten --locked
if ($LASTEXITCODE -ne 0) { throw "dogwood bridge build failed" }
Copy-Item "$dogwoodTarget\wasm32-unknown-emscripten\release\libdogwoodsharp_bridge.a" "$OutDir\libdogwoodsharp_bridge.a" -Force
$dogwoodRust = (rustc +1.99.1 --version).Trim()
$dogwoodLock = (Get-FileHash "$dogwoodBuild\Cargo.lock" -Algorithm SHA256).Hash.ToLowerInvariant()
Pop-Location

$identity = [ordered]@{
    builtAtUtc       = (Get-Date).ToUniversalTime().ToString('o')
    dotnetSdk        = (dotnet --version).Trim()
    cedarsharp       = [ordered]@{
        sourceRepo     = 'https://github.com/jenolaszlo-sketch/cedar-sharp.git'
        sourceCommit   = (git -C "$repo\external\cedar-sharp" rev-parse HEAD).Trim()
        cratePath      = 'native'
        rustToolchain  = '1.94.0'
        rustcVersion   = $cedarRust
        cargoLockSha256= $cedarLock
        buildCommand   = 'cargo +1.94.0 build --release --target wasm32-unknown-emscripten --locked'
        patch          = 'crate-type = ["staticlib"] (applied to the copied manifest only)'
        staticlib      = 'artifacts/native/libcedarsharp_native.a'
        staticlibSha256= (Get-FileHash "$OutDir\libcedarsharp_native.a" -Algorithm SHA256).Hash.ToLowerInvariant()
        staticlibBytes = (Get-Item "$OutDir\libcedarsharp_native.a").Length
    }
    dogwoodsharp     = [ordered]@{
        sourceRepo     = 'https://github.com/jenolaszlo-sketch/dogwood-sharp.git'
        sourceCommit   = (git -C "$repo\external\dogwood-sharp" rev-parse HEAD).Trim()
        cratePath      = 'native/dogwoodsharp-bridge'
        rustToolchain  = '1.99.1'
        rustcVersion   = $dogwoodRust
        cargoLockSha256= $dogwoodLock
        buildCommand   = 'cargo +1.99.1 build --release --target wasm32-unknown-emscripten --locked'
        patch          = 'crate-type = ["staticlib"] (applied to the copied manifest only)'
        staticlib      = 'artifacts/native/libdogwoodsharp_bridge.a'
        staticlibSha256= (Get-FileHash "$OutDir\libdogwoodsharp_bridge.a" -Algorithm SHA256).Hash.ToLowerInvariant()
        staticlibBytes = (Get-Item "$OutDir\libdogwoodsharp_bridge.a").Length
    }
}
$identity | ConvertTo-Json -Depth 6 | Set-Content "$repo\artifacts\build-identity.json" -Encoding UTF8
Write-Output "built staticlibs into $OutDir"
Get-ChildItem $OutDir | Select-Object Name, Length
Write-Output "build identity: $repo\artifacts\build-identity.json"
