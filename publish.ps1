# Erstellt eigenständige Programmordner für Windows, macOS und Linux im Ordner .\publish
# (Installationspakete wie Setup.exe, .dmg und .deb erzeugen die Skripte im Ordner packaging; Ausgabe in .\dist)
$ErrorActionPreference = "Stop"
$PublishRoot = Join-Path $PSScriptRoot "publish"
$DistRoot = Join-Path $PSScriptRoot "dist"
New-Item -ItemType Directory -Force -Path $PublishRoot, $DistRoot | Out-Null
Set-Location (Join-Path $PSScriptRoot "src\TherapieTerminPlaner.Desktop")
$rids = if ($args.Count -gt 0) { $args } else { @("win-x64", "osx-x64", "osx-arm64", "linux-x64") }
foreach ($rid in $rids) {
    $target = Join-Path $PublishRoot $rid
    New-Item -ItemType Directory -Force -Path $target | Out-Null
    dotnet publish -c Release -r $rid --self-contained true -o $target
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish für $rid ist fehlgeschlagen." }
}
Write-Host "Fertig. Programmordner liegen in: $PublishRoot"
