# Creates a private copy of the .NET Emscripten SDK tools with the FEAS-02 Binaryen-117
# compatibility filter. The installed .NET packs are never modified.
# .NET 10.0.15's Emscripten 3.1.56 metadata can contain --enable-bulk-memory-opt and
# --enable-call-indirect-overlong, which the shipped wasm-opt 117 rejects. Removing those
# two obsolete metadata flags is the exact local workaround used for the verified publish.
# Pass the resulting directory as -p:EmscriptenSdkToolsPath=<OutDir> on dotnet publish.
param([Parameter(Mandatory = $true)] [string] $OutDir)
$ErrorActionPreference = 'Stop'
$dotnet = (Get-Command dotnet).Source
$dotnetRoot = if ($env:DOTNET_ROOT) { $env:DOTNET_ROOT } else { Split-Path $dotnet -Parent }
# /usr/bin/dotnet is commonly a symlink; use the standard Linux root when appropriate.
if ($IsLinux -and -not (Test-Path (Join-Path $dotnetRoot 'packs')) -and (Test-Path '/usr/share/dotnet/packs')) {
    $dotnetRoot = '/usr/share/dotnet'
}
$packs = Join-Path $dotnetRoot 'packs'
$pack = Get-ChildItem $packs -Directory -Filter 'Microsoft.NET.Runtime.Emscripten.3.1.56.Sdk.*' -ErrorAction Stop |
    Sort-Object Name -Descending | Select-Object -First 1
if (-not $pack) { throw "No .NET Emscripten 3.1.56 SDK pack found under $packs" }
$versionDir = Get-ChildItem $pack.FullName -Directory | Sort-Object Name -Descending | Select-Object -First 1
$tools = Join-Path $versionDir.FullName 'tools'
if (-not (Test-Path (Join-Path $tools 'emscripten\tools\emscripten.py'))) {
    throw "Emscripten tools not found in $tools"
}
if (Test-Path $OutDir) { Remove-Item -Recurse -Force $OutDir }
New-Item -ItemType Directory -Force $OutDir | Out-Null
Copy-Item (Join-Path $tools '*') $OutDir -Recurse -Force
$script = Join-Path $OutDir 'emscripten\tools\emscripten.py'
$text = [System.IO.File]::ReadAllText($script)
$old = "settings.BINARYEN_FEATURES = ['--mvp-features'] + metadata.features"
$new = "settings.BINARYEN_FEATURES = ['--mvp-features'] + [f for f in metadata.features if f not in ('--enable-bulk-memory-opt', '--enable-call-indirect-overlong')]"
if (-not $text.Contains($old)) { throw "Expected Binaryen feature line not found in $script" }
[System.IO.File]::WriteAllText($script, $text.Replace($old, $new), [System.Text.UTF8Encoding]::new($false))
Write-Output "prepared patched Emscripten tools from $($versionDir.FullName) at $OutDir"
