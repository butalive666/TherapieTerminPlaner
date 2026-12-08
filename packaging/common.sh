#!/usr/bin/env bash
# Gemeinsame Werte für die Paket-Skripte.
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
PROJECT="$ROOT/src/TherapieTerminPlaner.Desktop/TherapieTerminPlaner.Desktop.csproj"
APP_NAME="TherapieTerminPlaner"   # Name der Programmdatei und der Paketdateien (bleibt für Updates gleich)
DISPLAY_NAME="Therapie Planner"   # Name, den Nutzer sehen
APP_ID="de.therapieterminplaner.app"
VERSION="${VERSION:-$(grep -oPm1 '(?<=<Version>)[^<]+' "$PROJECT" 2>/dev/null || sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$PROJECT" | head -1)}"
DIST="$ROOT/dist"
mkdir -p "$DIST"

publish() { # $1 = Runtime-ID, $2 = Zielordner
  dotnet publish "$PROJECT" -c Release -r "$1" --self-contained true \
    -p:Version="$VERSION" -p:DebugType=none -p:DebugSymbols=false -o "$2"
}
