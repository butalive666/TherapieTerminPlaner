#!/usr/bin/env bash
# Gemeinsame Werte für die Paket-Skripte.
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
PROJECT="$ROOT/src/TherapiePlanner.Desktop/TherapiePlanner.Desktop.csproj"
APP_NAME="TherapiePlanner"   # Name der Programmdatei und der Paketdateien
DISPLAY_NAME="Therapie Planner"   # Name, den Nutzer sehen
APP_ID="de.therapieplanner.app"
VERSION="${VERSION:-$(grep -oPm1 '(?<=<Version>)[^<]+' "$PROJECT" 2>/dev/null || sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$PROJECT" | head -1)}"
DIST="$ROOT/dist"
mkdir -p "$DIST"

publish() { # $1 = Runtime-ID, $2 = Zielordner
  dotnet publish "$PROJECT" -c Release -r "$1" --self-contained true \
    -p:Version="$VERSION" -p:DebugType=none -p:DebugSymbols=false -o "$2"
}
