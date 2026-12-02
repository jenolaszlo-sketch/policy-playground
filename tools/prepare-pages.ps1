# GitHub Pages static-site additions: disable Jekyll (required for _framework) and provide
# the SPA fallback used for direct navigation to /cedar, /dogwood, or /about.
param([Parameter(Mandatory = $true)] [string] $Wwwroot)
$ErrorActionPreference = 'Stop'
$index = Join-Path $Wwwroot 'index.html'
if (-not (Test-Path $index)) { throw "missing $index" }
[System.IO.File]::WriteAllBytes((Join-Path $Wwwroot '.nojekyll'), [byte[]]@())
Copy-Item $index (Join-Path $Wwwroot '404.html') -Force
Write-Output "prepared .nojekyll and 404.html under $Wwwroot"
