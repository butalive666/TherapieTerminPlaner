#!/usr/bin/env bash
# Erstellt eigenständige Programmordner für Windows, macOS und Linux im Ordner ./publish
set -e
ROOT="$(cd "$(dirname "$0")" && pwd)"
mkdir -p "$ROOT/publish" "$ROOT/dist"
cd "$ROOT/src/TherapieTerminPlaner.Desktop"
for rid in ${@:-win-x64 osx-x64 osx-arm64 linux-x64}; do
  mkdir -p "$ROOT/publish/$rid"
  dotnet publish -c Release -r "$rid" --self-contained true -o "$ROOT/publish/$rid"
done
echo "Fertig. Programmordner liegen in: $ROOT/publish"
