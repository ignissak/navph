param(
    [switch]$Clean,
    [switch]$VerboseLog
)

$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$name = 'GDD_Vampire_Disco'

if (-not (Get-Command xelatex -ErrorAction SilentlyContinue)) {
    throw 'xelatex not found. Install MiKTeX and make sure it is on PATH.'
}

# Two passes so references and the table of contents settle.
foreach ($pass in 1..2) {
    $out = xelatex -interaction=nonstopmode -halt-on-error -file-line-error "$name.tex"
    if ($VerboseLog) { $out | Out-Host }
    if ($LASTEXITCODE -ne 0) {
        $out | Select-String -Pattern '^\S+:\d+:|^!' | Out-Host
        throw "xelatex failed (pass $pass), see $name.log"
    }
}

if ($Clean) {
    foreach ($ext in 'aux', 'log', 'out', 'toc', 'lof', 'lot', 'synctex.gz') {
        Remove-Item "$name.$ext" -ErrorAction SilentlyContinue
    }
}

Write-Host "Built $PSScriptRoot\$name.pdf"
