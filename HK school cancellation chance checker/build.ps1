$ErrorActionPreference = "Stop"

$compiler = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $compiler)) {
    $compiler = "C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe"
}

$outputDir = Join-Path $PSScriptRoot "dist"
New-Item -ItemType Directory -Force -Path $outputDir | Out-Null

& $compiler /nologo /target:winexe /optimize+ `
    /out:"$outputDir\KGV Chance Checker.exe" `
    /reference:System.dll `
    /reference:System.Drawing.dll `
    /reference:System.Windows.Forms.dll `
    /reference:System.Web.Extensions.dll `
    "$PSScriptRoot\KGVChanceChecker.cs"

if ($LASTEXITCODE -ne 0) {
    throw "The app did not compile."
}

Write-Host "Built: $outputDir\KGV Chance Checker.exe"
