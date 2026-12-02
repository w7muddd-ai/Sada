<#
.SYNOPSIS
  Builds Sada and produces the installer.

.EXAMPLE
  ./build.ps1                    # version 1.0.0, app + installer
  ./build.ps1 -Version 1.2.0     # new release
  ./build.ps1 -SkipInstaller     # only the self-contained app in .\publish

Requirements (developer PC only — end users need nothing):
  - .NET 8 SDK           https://dotnet.microsoft.com/download/dotnet/8.0
  - Inno Setup 6         https://jrsoftware.org/isdl.php   (for the installer)
#>
param(
    [string]$Version = "1.0.0",
    [switch]$SkipInstaller
)

$ErrorActionPreference = "Stop"
$root    = $PSScriptRoot
$project = Join-Path $root "src\Sada\Sada.csproj"
$publish = Join-Path $root "publish"

Write-Host "==> Cleaning" -ForegroundColor Cyan
if (Test-Path $publish) { Remove-Item $publish -Recurse -Force }

Write-Host "==> Publishing Sada $Version (self-contained, win-x64)" -ForegroundColor Cyan
dotnet publish $project -c Release -r win-x64 --self-contained true `
    -p:Version=$Version -p:AssemblyVersion="$Version.0" -p:FileVersion="$Version.0" `
    -o $publish
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed" }

if ($SkipInstaller) {
    Write-Host "==> Done: $publish\Sada.exe" -ForegroundColor Green
    exit 0
}

Write-Host "==> Building installer" -ForegroundColor Cyan
$iscc = (Get-Command "ISCC.exe" -ErrorAction SilentlyContinue).Source
if (-not $iscc) {
    foreach ($p in @("${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe", "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe")) {
        if (Test-Path $p) { $iscc = $p; break }
    }
}
if (-not $iscc) { throw "Inno Setup 6 (ISCC.exe) not found. Install it from https://jrsoftware.org/isdl.php or use -SkipInstaller." }

& $iscc "/DAppVersion=$Version" (Join-Path $root "installer\Sada.iss")
if ($LASTEXITCODE -ne 0) { throw "Inno Setup failed" }

$setup = Join-Path $root "installer\Output\SadaSetup-$Version.exe"
Write-Host "==> Done: $setup" -ForegroundColor Green
