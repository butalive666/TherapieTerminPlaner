# Erstellt für Windows: einen Installer (Setup .exe, Inno Setup) und eine portable .zip.
# Aufruf: powershell -ExecutionPolicy Bypass -File packaging\windows\build-windows.ps1
$ErrorActionPreference = "Stop"
$Root = Resolve-Path (Join-Path $PSScriptRoot "..\..")
$Project = Join-Path $Root "src\TherapieTerminPlaner.Desktop\TherapieTerminPlaner.Desktop.csproj"
$AppName = "TherapieTerminPlaner"
$Version = if ($env:VERSION) { $env:VERSION } else { ([xml](Get-Content $Project)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1 }
$Dist = Join-Path $Root "dist"
$Work = Join-Path $Root "build\windows"
$Files = Join-Path $Work "files"

if (Test-Path $Work) { Remove-Item $Work -Recurse -Force }
New-Item -ItemType Directory -Force -Path $Dist, $Files | Out-Null

dotnet publish $Project -c Release -r win-x64 --self-contained true `
    -p:Version=$Version -p:DebugType=none -p:DebugSymbols=false -o $Files
if ($LASTEXITCODE -ne 0) { throw "dotnet publish ist fehlgeschlagen." }

# Portable .zip
$Zip = Join-Path $Dist "$AppName-$Version-Windows-x64-portable.zip"
if (Test-Path $Zip) { Remove-Item $Zip }
Compress-Archive -Path (Join-Path $Files "*") -DestinationPath $Zip
Write-Host "Fertig: $Zip"

# Installer mit Inno Setup (https://jrsoftware.org/isinfo.php)
$Iscc = @(
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $Iscc) {
    Write-Warning "Inno Setup 6 ist nicht installiert. Es wurde nur die .zip erstellt. Download: https://jrsoftware.org/isdl.php"
    return
}
& $Iscc "/DAppVersion=$Version" "/DSourceDir=$Files" "/DOutputDir=$Dist" "/DRootDir=$Root" (Join-Path $PSScriptRoot "installer.iss")
if ($LASTEXITCODE -ne 0) { throw "Inno Setup ist fehlgeschlagen." }
Write-Host "Fertig: Installer in $Dist"
