# Post-publish step: writes wwwroot/playground-integrity.json.
# - assets: SHA-256 of the served fingerprinted dotnet.native.*.wasm. The browser re-hashes
#   this only in explicit ?integrity=full mode; identity fields are always checked.
# - cedarsharp/dogwoodsharp: pinned identity fields verified by the experimental bridges.
# - provenance: the complete artifacts/build-identity.json produced by build-bridges.ps1
#   (source commits, lockfile hashes, Rust versions, staticlib hashes and exact commands).
param(
    [Parameter(Mandatory = $true)] [string] $Wwwroot,
    [string] $BuildIdentity
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
if ([string]::IsNullOrWhiteSpace($BuildIdentity)) { $BuildIdentity = Join-Path $repo 'artifacts\build-identity.json' }

function Get-Sha256Hex([string] $Path) {
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}

$identity = Get-Content -LiteralPath $BuildIdentity -Raw | ConvertFrom-Json
$wasmName = Get-ChildItem (Join-Path $Wwwroot '_framework') -File |
    Where-Object { $_.Name -match '^dotnet\.native\..+\.wasm$' }
if (@($wasmName).Count -ne 1) { throw "expected exactly one dotnet.native.*.wasm under $Wwwroot\_framework" }
$wasmRel = "_framework/$($wasmName.Name)"

foreach ($section in 'cedarsharp', 'dogwoodsharp') {
    $relative = $identity.$section.staticlib
    $staticlib = Join-Path $repo $relative
    $actual = Get-Sha256Hex $staticlib
    if ($actual -ne $identity.$section.staticlibSha256) {
        throw "$section staticlib hash differs from $BuildIdentity"
    }
}

$manifest = [ordered]@{
    manifestVersion = 1
    kind = 'policysharp-playground-browser-integrity'
    note = 'Identity fields are always verified. The served wasm SHA-256 is re-hashed only in explicit full mode. Provenance records the source/build identity; it is not represented as a served-asset verification.'
    generatedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    dotnetSdk = $identity.dotnetSdk
    publishCommand = 'dotnet publish src/PolicySharp.Playground/PolicySharp.Playground.csproj -c Release -o <publish-dir> (add the documented EmscriptenSdkToolsPath override when required)'
    assets = @{ $wasmRel = @{ sha256 = Get-Sha256Hex $wasmName.FullName; bytes = $wasmName.Length } }
    cedarsharp = [ordered]@{
        rid = 'browser-wasm'; target = 'wasm32-unknown-emscripten'
        abiVersion = 1; sdkVersion = '4.13.0'; bridgeVersion = '0.1.0'; rustVersion = '1.94.0'
        features = @('datetime', 'decimal', 'ipaddr')
    }
    dogwoodsharp = [ordered]@{
        manifestVersion = 1; rid = 'browser-wasm'; file = 'libdogwoodsharp_bridge'
        sha256 = $identity.dogwoodsharp.staticlibSha256
        cargoLockSha256 = $identity.dogwoodsharp.cargoLockSha256
        abiVersion = 1; bridgeVersion = '0.1.0'
        dogwoodRevision = '929f49e7305534ac61ef06cf8e47269c596dc851'
        dogwoodVersion = '1.1.2'; cedarVersion = '4.11.0'; rustVersion = '1.99.1'
        target = 'wasm32-unknown-emscripten'
        dogwoodFeatures = @(); cedarFeatures = @('datetime', 'decimal', 'ipaddr')
    }
    provenance = $identity
}
$out = Join-Path $Wwwroot 'playground-integrity.json'
[System.IO.File]::WriteAllText($out, ($manifest | ConvertTo-Json -Depth 10), [System.Text.UTF8Encoding]::new($false))
Write-Output "wrote $out"
Write-Output "$wasmRel sha256 = $($manifest.assets.$wasmRel.sha256) ($($wasmName.Length) bytes)"
Write-Output "cedar staticlib sha256   = $($identity.cedarsharp.staticlibSha256)"
Write-Output "dogwood staticlib sha256 = $($identity.dogwoodsharp.staticlibSha256)"
