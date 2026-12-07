# Builds installer\Output\JOCO-ROBOS-CAD-Setup-<version>.exe on a Windows developer PC.
param(
    [string]$SolidWorksInteropDir = "$env:ProgramW6432\SOLIDWORKS Corp\SOLIDWORKS\api\redist"
)
$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..')
& (Join-Path $PSScriptRoot 'Build.ps1') -SolidWorksInteropDir $SolidWorksInteropDir

$iscc = @("${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe", "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe") |
    Where-Object { Test-Path $_ } | Select-Object -First 1
if (!$iscc) { throw 'Install Inno Setup 6 first:  winget install JRSoftware.InnoSetup  (then reopen PowerShell)' }

[xml]$project = Get-Content (Join-Path $root 'src\JocoRobos.Cad\JocoRobos.Cad.csproj')
$version = ($project.Project.PropertyGroup | Where-Object { $_.Version } | Select-Object -First 1).Version
& $iscc "/DAppVersion=$version" (Join-Path $root 'installer\JocoRobosCad.iss')
if ($LASTEXITCODE -ne 0) { throw "Installer build failed: $LASTEXITCODE" }
$output = Join-Path $root "installer\Output\JOCO-ROBOS-CAD-Setup-$version.exe"
Write-Host "Built $output"
Write-Host ("SHA-256: " + (Get-FileHash $output -Algorithm SHA256).Hash.ToLowerInvariant())
Write-Host 'Publish it on https://cad.team5919.org/admin/addin: every copy with the update code is offered it.'
